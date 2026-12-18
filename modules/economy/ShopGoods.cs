using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record GoodsChoice(Merchandise Kind, string Id, int Price, int Quantity, bool Premium);

/// <summary>货架统一报给顾客，库存移动和同款日限仍由各自商品负责。</summary>
public sealed class ShopGoods(StoryPack pack, BoosterCatalog catalog, DeckRetail retail)
{
    public PackRetail Packs { get; } = new(catalog);
    public BuiltDeckRetail Builds { get; } = new(pack);
    private readonly HashSet<string> _boxes = pack.Retail.Select(p => p.DeckId).ToHashSet(StringComparer.Ordinal);

    internal bool HasDailyHold(Duelist player) =>
        player.BuiltDecks.Any(p => p.Price > 0 && p.LastSaleDay == player.Day) ||
        player.Retail.Lines.Any(p => p.Price > 0 && p.LastSaleDay == player.Day && _boxes.Contains(p.DeckId)) ||
        player.PackShelf.Any(p => p.Price > 0 && p.LastSaleDay == player.Day);

    internal IEnumerable<GoodsChoice> Listed(Duelist player)
    {
        foreach (var build in player.BuiltDecks)
            if (build.Price > 0 && build.LastSaleDay < player.Day)
                yield return new(Merchandise.Built, build.Id, build.Price, build.Quantity, build.Price == build.Premium);
        foreach (var line in player.Retail.Lines)
            if (line.Price > 0 && line.LastSaleDay < player.Day && _boxes.Contains(line.DeckId))
                yield return new(Merchandise.Box, line.DeckId, line.Price, line.Quantity, line.Price == line.Batch!.Premium);
        foreach (var line in player.PackShelf)
            if (line.Price > 0 && line.LastSaleDay < player.Day)
                yield return new(Merchandise.Pack, line.Id, line.Price, line.Quantity,
                    line.Price == PackRetail.Prices(line.Cost).Premium);
    }

    public Duelist Trade(Duelist player, Merchandise kind, string id, string action, int count)
    {
        if (action == "sell" && count == 1) return Sell(player, kind, id, "");
        if (action is not ("list" or "unlist" or "standard" or "premium") ||
            action != "list" && count != 1) throw new CampaignException("error.intent");
        return kind switch
        {
            Merchandise.Pack => Packs.Trade(player, id, action, count),
            Merchandise.Built => Builds.Trade(player, id, action, count),
            _ => throw new CampaignException("error.intent")
        };
    }

    internal Duelist Sell(Duelist player, Merchandise kind, string id, string buyer)
    {
        bool automatic = buyer.Length > 0;
        var sale = Listed(player).FirstOrDefault(p => p.Kind == kind && p.Id == id)
            ?? throw new CampaignException("error.intent");
        string action = automatic ? "auto" : "sell";
        var next = kind switch
        {
            Merchandise.Pack => Packs.Trade(player, id, action),
            Merchandise.Built => Builds.Trade(player, id, action),
            Merchandise.Box => retail.Trade(player, id, RetailAction.Sell, automatic),
            _ => throw new CampaignException("error.intent")
        };
        if (automatic) next = ResidentWallet.Transfer(next, buyer, -sale.Price);
        var row = new ShopEntry(player.Clock.Minute, buyer, automatic ? ShopOutcome.Auto : ShopOutcome.Manual,
            Price: sale.Price) { Kind = kind, Product = id, Target = sale.Quantity, Premium = sale.Premium };
        return next with { Journal = player.Journal with { Today = player.Journal.Today.Add(row) } };
    }

    // 在售量不包含已售出的一份，用累计销售记录核对两日流水，避免回看时依赖当前价格。
    internal static bool ValidReceipts(Duelist player)
    {
        var sales = new Dictionary<(Merchandise, string), (int Sold, long Revenue, int Day)>();
        foreach (var line in player.PackShelf)
            sales[(Merchandise.Pack, line.Id)] = (line.Sold, line.Revenue, line.LastSaleDay);
        foreach (var line in player.Retail.Lines)
            sales[(Merchandise.Box, line.DeckId)] = (line.Sold, line.Revenue, line.LastSaleDay);
        foreach (var line in player.BuiltDecks)
            sales[(Merchandise.Built, line.Id)] = (line.Sold, line.Revenue, line.LastSaleDay);
        return ValidDay(player.Journal.Today, player.Day) && ValidDay(player.Journal.Yesterday, player.Day - 1);

        bool ValidDay(IEnumerable<ShopEntry> entries, int day)
        {
            var seen = new HashSet<(Merchandise, string)>();
            foreach (var item in entries)
            {
                if (item.Kind == Merchandise.Single) continue;
                var key = (item.Kind, item.Product);
                if (!seen.Add(key) || !sales.TryGetValue(key, out var sale) || sale.Day < day ||
                    sale.Sold <= 0 || sale.Revenue < item.Price || sale.Sold == 1 && sale.Revenue != item.Price)
                    return false;
                sales[key] = (sale.Sold - 1, sale.Revenue - item.Price, sale.Day);
            }
            return true;
        }
    }
}
