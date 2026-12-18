using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>按一笔真实成交补一件。所有步骤只构造新快照，补货失败时保留成交后的原档案。</summary>
public sealed class ShopRestock(StoryPack pack, BoosterCatalog catalog, DeckRetail retail, ShopGoods goods,
    SingleMarket singles, CardShowcase display)
{
    private readonly Dictionary<string, RetailProduct> _boxes = pack.Retail.ToDictionary(p => p.DeckId, StringComparer.Ordinal);

    public (Duelist Player, RefillStatus Status, int Cost) Replace(Duelist player, ShopEntry entry, int availableDp,
        bool protectDraft)
    {
        if (entry.Outcome is not (ShopOutcome.Manual or ShopOutcome.Auto) || entry.Target < 1 ||
            entry.Refill == RefillStatus.Canceled)
            return (player, RefillStatus.Canceled, 0);
        if (entry.Kind != Merchandise.Single && string.IsNullOrWhiteSpace(entry.Product))
            return (player, RefillStatus.Unavailable, 0);

        int budget = Math.Min(availableDp, player.Dp);
        try
        {
            return entry.Kind switch
            {
                Merchandise.Pack => RefillPack(player, entry, budget),
                Merchandise.Box => RefillBox(player, entry, budget),
                Merchandise.Single => RefillSingle(player, entry, budget, protectDraft),
                Merchandise.Built => RefillBuild(player, entry, protectDraft),
                _ => (player, RefillStatus.Unavailable, 0)
            };
        }
        catch (CampaignException ex) when (ex.Key is "error.intent" or "error.limit" or "error.story_missing")
        {
            // 复用柜台的售卖资格、配方占用与上限校验。坏档等非交易错误仍由上层处理。
            return (player, ex.Key == "error.story_missing" ? RefillStatus.Missing : RefillStatus.Unavailable, 0);
        }
    }

    private (Duelist, RefillStatus, int) RefillPack(Duelist player, ShopEntry entry, int budget)
    {
        string id = entry.Product;
        int quantity = player.PackShelf.FirstOrDefault(line => line.Id == id)?.Quantity ?? 0;
        if (quantity >= entry.Target) return (player, RefillStatus.Filled, 0);
        if (catalog.Current(id) is not { } current) return (player, RefillStatus.Unavailable, 0);
        if (player.Warehouse.PackCount(id) > 0)
        {
            var moved = WarehouseTransfers.Pack(player, catalog, goods.Packs, id, "warehouse_list", 1);
            if (quantity == 0 && entry.Premium) moved = goods.Packs.Trade(moved, id, "premium");
            return (moved, RefillStatus.FromWarehouse, 0);
        }
        int cost = (catalog.Stock(player, id).Specification ?? current).Price;
        if (cost > budget) return (player, RefillStatus.Budget, 0);

        // 购入的一包随即转为陈列，既不拆封，也不取用既有个人库存。
        var purchased = catalog.BuySealed(player, id);
        var listed = goods.Packs.Trade(purchased, id, "list");
        if (quantity == 0 && entry.Premium) listed = goods.Packs.Trade(listed, id, "premium");
        return (listed, RefillStatus.Done, cost);
    }

    private (Duelist, RefillStatus, int) RefillBox(Duelist player, ShopEntry entry, int budget)
    {
        string id = entry.Product;
        var line = player.Retail.For(id);
        if (line.Quantity > 0 && line.Price == 0) return (player, RefillStatus.Canceled, 0);
        if (line.Quantity >= entry.Target) return (player, RefillStatus.Filled, 0);
        if (!_boxes.TryGetValue(id, out var current)) return (player, RefillStatus.Unavailable, 0);
        if (player.Warehouse.Box(id) is { } box)
        {
            var moved = WarehouseTransfers.Box(player, box.Batch, "warehouse_list", 1);
            if (line.Quantity == 0 && entry.Premium) moved = retail.Trade(moved, id, RetailAction.Premium);
            return (moved, RefillStatus.FromWarehouse, 0);
        }
        int cost = (line.Batch ?? current).Cost;
        if (cost > budget) return (player, RefillStatus.Budget, 0);
        var listed = retail.Trade(player, id, RetailAction.Restock);
        if (line.Quantity == 0)
            listed = retail.Trade(listed, id, entry.Premium ? RetailAction.Premium : RetailAction.Standard);
        return (listed, RefillStatus.Done, cost);
    }

    private (Duelist, RefillStatus, int) RefillSingle(Duelist player, ShopEntry entry, int budget, bool protectDraft)
    {
        var slots = player.Showcase.Slots;
        if (slots.Count(s => s.Code == entry.Code) >= entry.Target) return (player, RefillStatus.Filled, 0);
        bool fromStock = player.Warehouse.SingleCount(entry.Code) > 0;
        if (!fromStock && protectDraft) return (player, RefillStatus.Draft, 0);
        if (!singles.IsOriginal(entry.Code) || slots.Length == Showcase.Capacity)
            return (player, RefillStatus.Unavailable, 0);
        int slot = entry.Slot;
        if (slot is < 1 or > Showcase.Capacity || slots.Any(s => s.Slot == slot))
        {
            var occupied = slots.Select(s => s.Slot).ToHashSet();
            slot = Enumerable.Range(1, Showcase.Capacity).First(n => !occupied.Contains(n));
        }
        int cost = 0;
        if (fromStock)
            player = WarehouseTransfers.AdjustSingle(player, entry.Code, -1);
        else if (singles.Availability(player, entry.Code).Available == 0)
        {
            if (budget == 0) return (player, RefillStatus.Missing, 0);
            cost = singles.MarketPrice(entry.Code);
            if (cost > budget) return (player, RefillStatus.Budget, 0);
            player = singles.Confirm(player, singles.Quote(player, SingleAction.Buy, entry.Code, 1, ""));
        }
        return (display.List(player, slot, entry.Code, entry.Tier),
            fromStock ? RefillStatus.FromWarehouse : RefillStatus.Done, cost);
    }

    private (Duelist, RefillStatus, int) RefillBuild(Duelist player, ShopEntry entry, bool protectDraft)
    {
        string id = entry.Product;
        int quantity = player.BuiltDecks.FirstOrDefault(line => line.Id == id)?.Quantity ?? 0;
        if (quantity >= entry.Target) return (player, RefillStatus.Filled, 0);
        if (protectDraft) return (player, RefillStatus.Draft, 0);
        // 上架入口只允许与当前保存的三区配方一致、且有整副剩余副本的商品。
        var listed = goods.Builds.Trade(player, id, "list");
        if (quantity == 0 && entry.Premium) listed = goods.Builds.Trade(listed, id, "premium");
        return (listed, RefillStatus.Done, 0);
    }
}
