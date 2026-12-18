using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>主包沿用个人库存，其余商品按 ID 独立记账。停售只关闭交易，不移除已持有的卡。</summary>
public sealed class BoosterCatalog
{
    private readonly string? _primary;
    private readonly Dictionary<string, BoosterShop> _shops = new(StringComparer.Ordinal);

    public BoosterCatalog(StoryPack pack)
    {
        _primary = pack.Booster?.Id;
        if (pack.ExtraBoosters == null) throw new CampaignException("error.pack");
        foreach (var product in pack.Boosters)
        {
            var shop = new BoosterShop(product);
            if (!_shops.TryAdd(product.Id, shop)) throw new CampaignException("error.pack");
        }
    }

    internal IEnumerable<string> ProductIds => _shops.Keys;
    internal PackSpecification? Current(string id) => _shops.GetValueOrDefault(id)?.Specification;

    public PackInventory Stock(Duelist player, string productId) =>
        FindStock(player, productId) ?? throw new CampaignException("error.intent");

    internal PackInventory? FindStock(Duelist player, string productId)
    {
        if (string.IsNullOrWhiteSpace(productId)) throw new CampaignException("error.intent");
        if (productId == _primary || _primary == null && productId == MainId(player.Inventory))
            return player.Inventory;
        var saved = player.Supplements.FirstOrDefault(entry => entry.Id == productId);
        if (saved != null) return saved.Inventory;
        return _shops.ContainsKey(productId) ? PackInventory.Empty : null;
    }

    public Booster Product(Duelist player, string productId)
    {
        var current = OnSale(productId);
        return (Stock(player, productId).Specification ?? current.Specification).Product();
    }

    public PackInventory Grant(Duelist player)
    {
        if (_primary == null) return player.Inventory;
        var shop = Offer(player.Inventory, _primary);
        return KeepBatch(player, shop.Grant(player.Inventory), shop.Specification);
    }

    public Duelist BuySealed(Duelist player, string productId, int count = 1) =>
        Settle(player, productId, (shop, account) => shop.BuySealed(account, count));

    internal Duelist BuyOrder(Duelist player, string productId, int count) =>
        Settle(player, productId, (shop, account) => shop.BuyOrder(account, count));

    public Duelist Open(Duelist player, string productId, bool fromStock, Func<int, string> cardName, int count = 1)
    {
        var result = Settle(player, productId, (shop, account) => shop.Open(account, fromStock, cardName, count));
        _ = result.LooseCards();
        return result;
    }

    private BoosterShop OnSale(string id) => id != null && _shops.TryGetValue(id, out var shop)
        ? shop : throw new CampaignException("error.intent");

    private BoosterShop Offer(PackInventory stock, string id)
    {
        var shop = OnSale(id);
        return stock.Specification is { } frozen && !ReferenceEquals(shop.Specification, frozen)
            ? new BoosterShop(frozen.Product()) : shop;
    }

    private Duelist Settle(Duelist player, string id, Func<BoosterShop, Duelist, Duelist> apply)
    {
        var stock = Stock(player, id);
        var shop = Offer(stock, id);
        // 单包交易只读本包计数。结果写回对应商品，不覆盖默认包的首胜赠包或收据。
        var result = apply(shop, id == _primary ? player : player with { Inventory = stock });
        var updated = KeepBatch(player, result.Inventory, shop.Specification);
        return ReplaceStock(player with { Dp = result.Dp }, id, updated);
    }

    // 个人最后一包拆完时，陈列品仍须按原批次撤回。进货和首胜赠包都要给撤回预留数量空间。
    private static PackInventory KeepBatch(Duelist player, PackInventory stock, PackSpecification batch)
    {
        int listed = player.PackShelf.FirstOrDefault(p => p.Id == batch.Id)?.Quantity ?? 0;
        int stored = player.Warehouse.PackCount(batch.Id);
        if (listed > int.MaxValue - stored) throw new CampaignException("error.limit");
        listed += stored;
        if (listed == 0) return stock;
        if (stock.Sealed > int.MaxValue - listed) throw new CampaignException("error.limit");
        return stock.Specification == null ? stock with { Specification = batch } : stock;
    }

    internal Duelist ReplaceStock(Duelist player, string id, PackInventory stock)
    {
        if (id == _primary || _primary == null && id == MainId(player.Inventory))
            return player with { Inventory = stock };
        var lines = player.Supplements;
        var previous = lines.FirstOrDefault(entry => entry.Id == id);
        if (BoosterArchive.Empty(stock))
            return previous == null ? player : player with { Supplements = lines.Remove(previous) };
        var row = new Supplement(id, stock);
        return player with { Supplements = previous == null ? lines.Add(row) : lines.Replace(previous, row) };
    }

    public bool Valid(Duelist player)
    {
        if (player.Inventory is not { } main || player.Supplements.IsDefault || player.PackShelf.IsDefault) return false;
        string? primary = _primary ?? MainId(main);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var receipts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (primary == null)
        {
            if (!BoosterArchive.Empty(main)) return false;
        }
        else if (!Accept(primary, main, _shops.GetValueOrDefault(primary)?.Specification)) return false;

        foreach (var entry in player.Supplements)
            if (entry?.Inventory == null || BoosterArchive.Empty(entry.Inventory) ||
                !Accept(entry.Id, entry.Inventory, null)) return false;
        return true;

        bool Accept(string id, PackInventory stock, PackSpecification? previous)
        {
            int listed = player.PackShelf.FirstOrDefault(p => p?.Id == id)?.Quantity ?? 0;
            int stored = player.Warehouse.PackCount(id);
            if (listed > int.MaxValue - stored) return false;
            listed += stored;
            return !string.IsNullOrWhiteSpace(id) && seen.Add(id) && BoosterArchive.Valid(stock, id, previous, listed) &&
                   (stock.Last == null || receipts.Add(stock.Last.Id));
        }
    }

    private static string? MainId(PackInventory stock) => stock.Specification?.Id ?? stock.Last?.PackId;
}
