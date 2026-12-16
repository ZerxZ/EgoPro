using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>按货号管理盒装预组。每天每款只有一位买家，进货与调价不刷新购买机会。</summary>
public sealed class DeckRetail
{
    private readonly Dictionary<string, RetailProduct> _products = new(StringComparer.Ordinal);

    public DeckRetail(RetailProduct[] products)
    {
        if (products == null) throw new CampaignException("error.pack");
        foreach (var product in products)
            if (string.IsNullOrWhiteSpace(product?.DeckId) || !ValidPrices(product) || !_products.TryAdd(product.DeckId, product))
                throw new CampaignException("error.pack");
    }

    private static bool ValidPrices(RetailProduct product) =>
        product.Cost > 0 && product.Standard > product.Cost && product.Premium > product.Standard;

    public static int Budget(RetailProduct product, int day)
    {
        // 货号决定奇偶日顺序，不依赖进程哈希、商品排序或随机数状态。
        int parity = day;
        foreach (char c in product.DeckId) parity ^= c;
        return (parity & 1) == 0 ? product.Premium : product.Standard;
    }

    public Duelist Trade(Duelist player, string deckId, RetailAction action)
    {
        if (deckId == null || !_products.TryGetValue(deckId, out var current))
            throw new CampaignException("error.intent");

        var stock = player.Retail;
        var line = stock.For(deckId);
        var product = line.Batch ?? current;
        if (action != RetailAction.Restock && line.Quantity == 0) throw new CampaignException("error.intent");
        var updated = action switch
        {
            RetailAction.Restock => line.Quantity == int.MaxValue ? throw new CampaignException("error.limit")
                : line with { Quantity = line.Quantity + 1, Batch = product },
            RetailAction.Standard => line with { Price = product.Standard },
            RetailAction.Premium => line with { Price = product.Premium },
            RetailAction.Unlist => line with { Price = 0 },
            RetailAction.Sell when line.Price > 0 && line.LastSaleDay < player.Day &&
                                   line.Price <= Budget(product, player.Day) => line with
            {
                Quantity = line.Quantity - 1,
                Price = line.Quantity == 1 ? 0 : line.Price,
                Batch = line.Quantity == 1 ? null : product,
                LastSaleDay = player.Day,
                Sold = line.Sold + 1,
                Revenue = line.Revenue + line.Price,
                SoldCost = line.SoldCost + product.Cost
            },
            _ => throw new CampaignException("error.intent")
        };
        if (updated == line) throw new CampaignException("error.intent");

        int received = action == RetailAction.Sell ? line.Price : 0;
        int delta = action == RetailAction.Restock ? -product.Cost : received;
        int balance = new Balance(player.Dp, delta).Settle();
        if (stock.Revenue > long.MaxValue - received) throw new CampaignException("error.limit");
        int index = stock.Lines.IndexOf(line);
        var lines = index < 0 ? stock.Lines.Add(updated) : stock.Lines.SetItem(index, updated);
        long profit = stock.Profit + (received == 0 ? 0 : received - product.Cost);
        return player with { Dp = balance, Retail = new RetailStock(lines, stock.Revenue + received, profit) };
    }

    public static bool Valid(RetailStock? stock, int day)
    {
        if (stock == null || stock.Lines.IsDefault || stock.Profit < 0 || stock.Revenue < stock.Profit) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        long revenue = stock.Revenue, cost = stock.Revenue - stock.Profit;
        foreach (var line in stock.Lines)
        {
            if (string.IsNullOrWhiteSpace(line?.DeckId) || !seen.Add(line.DeckId) || !ValidStock(line) ||
                line.LastSaleDay > day || line.Sold < 0 || line.Sold > line.LastSaleDay ||
                line.Sold == 0 && line.LastSaleDay != 0 || line.SoldCost < line.Sold ||
                line.Revenue < 0 || line.Revenue > (long)line.Sold * int.MaxValue ||
                line.Revenue - line.Sold < line.SoldCost)
                return false;
            // 以历史成交额逐项核销，不受商品调价或停售影响。
            revenue -= line.Revenue;
            cost -= line.SoldCost;
            if (revenue < 0 || cost < 0) return false;
        }
        return revenue == 0 && cost == 0;
    }

    private static bool ValidStock(RetailLine line)
    {
        if (line.Quantity == 0) return line.Batch == null && line.Price == 0 && line.Sold > 0;
        return line.Quantity > 0 && line.Batch is { } batch && batch.DeckId == line.DeckId && ValidPrices(batch) &&
               (line.Price == 0 || line.Price == batch.Standard || line.Price == batch.Premium);
    }
}
