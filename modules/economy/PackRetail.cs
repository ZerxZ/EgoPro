using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record PackOffer(string Id, string Name, int Cover, int Available, int Quantity, int Standard,
    int Premium, int Price, int Budget, int Sold, long Revenue, bool Served);

/// <summary>店主把密封包移出个人库存后才可标价。到店与自动接客共享同一款商品的当日成交记录。</summary>
public sealed class PackRetail(BoosterCatalog catalog)
{
    public IEnumerable<PackOffer> Offers(Duelist player)
    {
        var listed = player.PackShelf.ToDictionary(p => p.Id, StringComparer.Ordinal);
        foreach (var id in catalog.ProductIds.Union(listed.Keys, StringComparer.Ordinal))
            yield return Offer(player, id, listed.GetValueOrDefault(id));
    }

    private PackOffer Offer(Duelist player, string id, PackListing? line)
    {
        var current = catalog.Current(id);
        var stock = catalog.FindStock(player, id);
        var batch = stock?.Specification ?? current;
        if (batch == null && line == null) throw new CampaignException("error.intent");
        int cover = batch?.Cover ?? line!.Cover;
        var (standard, premium) = Prices(batch?.Price ?? line!.Cost);
        // 封面卡号决定轮换顺序。撤架、补货和读档不能刷新同日报价。
        int budget = ((player.Day ^ cover) & 1) == 0 ? standard : premium;
        return new PackOffer(id, batch?.Name ?? line!.Name, cover, current == null ? 0 : stock!.Sealed,
            line?.Quantity ?? 0, standard, premium, line?.Price ?? 0, budget, line?.Sold ?? 0,
            line?.Revenue ?? 0, line?.LastSaleDay == player.Day);
    }

    internal static (int Standard, int Premium) Prices(int cost)
    {
        long standard = Math.Max(cost + 1L, (cost * 5L + 2) / 4);
        long premium = Math.Max(standard + 1L, (cost * 3L + 1) / 2);
        return ((int)Math.Min(int.MaxValue, standard), (int)Math.Min(int.MaxValue, premium));
    }

    public Duelist Trade(Duelist player, string id, string action, int count = 1)
    {
        if (string.IsNullOrWhiteSpace(id) || count is < 1 or > CartLine.MaxCount || action != "list" && count != 1)
            throw new CampaignException("error.intent");
        var shelf = player.PackShelf;
        var old = shelf.FirstOrDefault(p => p.Id == id);
        var offer = Offer(player, id, old);
        if (action != "list" && offer.Quantity == 0) throw new CampaignException("error.intent");
        var stock = catalog.Stock(player, id);
        PackListing next;
        switch (action)
        {
            case "list":
                if (count > offer.Available) throw new CampaignException("error.intent");
                var batch = stock.Specification ?? catalog.Current(id)!;
                if (offer.Quantity > int.MaxValue - count || offer.Premium <= offer.Standard)
                    throw new CampaignException("error.limit");
                stock = BoosterArchive.WithHistory(stock, batch) with
                {
                    Sealed = stock.Sealed - count, Specification = batch
                };
                next = new PackListing(id, batch.Name, batch.Cover, batch.Price, offer.Quantity + count,
                    offer.Quantity == 0 ? offer.Standard : offer.Price, offer.Sold, offer.Revenue, old?.LastSaleDay ?? 0);
                break;
            case "unlist":
                if (stock.Sealed > int.MaxValue - offer.Quantity) throw new CampaignException("error.limit");
                stock = stock with { Sealed = stock.Sealed + offer.Quantity };
                next = old! with { Quantity = 0, Price = 0 };
                break;
            case "standard":
            case "premium":
                next = old! with { Price = action == "standard" ? offer.Standard : offer.Premium };
                break;
            case "sell":
            case "auto":
                if (offer.Served || action == "sell" && offer.Price > offer.Budget)
                    throw new CampaignException("error.intent");
                if (offer.Sold == int.MaxValue || offer.Revenue > long.MaxValue - offer.Price)
                    throw new CampaignException("error.limit");
                player = player with { Dp = new Balance(player.Dp, offer.Price).Settle() };
                next = old! with
                {
                    Quantity = offer.Quantity - 1, Price = offer.Quantity == 1 ? 0 : offer.Price,
                    Sold = offer.Sold + 1, Revenue = offer.Revenue + offer.Price, LastSaleDay = player.Day
                };
                if (next.Quantity == 0 && stock.Sealed == 0 && player.Warehouse.PackCount(id) == 0)
                    stock = stock with { Specification = null };
                break;
            default:
                throw new CampaignException("error.intent");
        }

        if (old == null) shelf = shelf.Add(next);
        else if (next.Quantity == 0 && next.Sold == 0) shelf = shelf.Remove(old);
        else shelf = shelf.Replace(old, next);
        return catalog.ReplaceStock(player with { PackShelf = shelf }, id, stock);
    }

    public bool Valid(Duelist player)
    {
        if (player.PackShelf.IsDefault) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in player.PackShelf)
        {
            if (string.IsNullOrWhiteSpace(line?.Id) || !seen.Add(line.Id) || string.IsNullOrWhiteSpace(line.Name) ||
                line.Cover <= 0 || line.Cost <= 0 || line.Quantity < 0 || line.Sold < 0 ||
                line.Sold > line.LastSaleDay || line.LastSaleDay > player.Day ||
                line.Sold == 0 && line.LastSaleDay != 0 || line.Revenue < 2L * line.Sold ||
                line.Revenue > (long)line.Sold * int.MaxValue) return false;
            if (line.Quantity == 0)
            {
                if (line.Price != 0 || line.Sold == 0) return false;
                continue;
            }

            var stock = catalog.FindStock(player, line.Id);
            if (stock?.Specification is not { } batch || batch.Id != line.Id || batch.Name != line.Name ||
                batch.Cover != line.Cover || batch.Price != line.Cost || stock.Sealed > int.MaxValue - line.Quantity)
                return false;
            var (standard, premium) = Prices(line.Cost);
            if (premium <= standard || line.Price != standard && line.Price != premium) return false;
        }
        return true;
    }
}
