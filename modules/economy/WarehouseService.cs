using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>地下室库存以角色档为边界。先复验当下可搬数量，再生成单次提交的快照。</summary>
public sealed class WarehouseService(StoryPack pack, BoosterCatalog shop, DeckRetail retail, ShopGoods goods,
    SingleMarket singles, CardShowcase display)
{
    private readonly WarehouseCatalog _catalog = new(pack, shop, retail, singles);
    private readonly HashSet<string> _decks = pack.ShopDecks.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);

    public WarehouseView View(Duelist player, bool protectDraft = false) => _catalog.View(player, protectDraft);

    public Duelist Move(Duelist player, string action, string key, int count, bool protectDraft)
    {
        if (count is < 1 or > CartLine.MaxCount || string.IsNullOrEmpty(action)) throw new CampaignException("error.intent");
        if (action == "warehouse_expand")
        {
            if (count != 1 || key != "") throw new CampaignException("error.intent");
            if (player.Warehouse.Rows >= WarehouseStock.MaxRows) throw new CampaignException("error.limit");
            return ShopStatement.PayForImprovement(player, WarehouseStock.ExpandCost) with
            {
                Warehouse = player.Warehouse with { Rows = player.Warehouse.Rows + 1 }
            };
        }

        var item = View(player, protectDraft).Items.FirstOrDefault(i => i.Id == key);
        if (item == null || !item.Limits.TryGetValue(action, out int limit)) throw new CampaignException("error.intent");
        if (action == "warehouse_deposit" && protectDraft && item.Kind == Merchandise.Single)
            throw new CampaignException("error.warehouse_draft");
        if (action is "warehouse_buy" or "warehouse_deposit" or "warehouse_recall" && count > item.Space)
            throw new CampaignException("error.warehouse_full");
        if (action is "warehouse_buy" or "warehouse_deliver" && (long)count * item.Cost > player.Dp)
            throw new CampaignException("error.dp");
        if (count > limit) throw new CampaignException("error.warehouse_stock");

        string id = item.Product;
        var updated = item.Kind switch
        {
            Merchandise.Pack => WarehouseTransfers.Pack(player, shop, goods.Packs, id, action, count),
            Merchandise.Box => WarehouseTransfers.Box(player, player.Retail.For(id).Batch ??
                player.Warehouse.Box(id)?.Batch ?? retail.Current(id) ?? throw new CampaignException("error.intent"), action, count),
            Merchandise.Single => WarehouseTransfers.Single(player, singles, display, item.Cover, action, count),
            _ => throw new CampaignException("error.intent")
        };
        if (action == "warehouse_recall")
            return ShopSupplies.Withdraw(updated, item.Kind, id, item.Kind == Merchandise.Single ? item.Cover : 0);
        return ShopStatement.RecordTrade(player, updated, wholesale: true);
    }

    public bool Valid(Duelist player)
    {
        var stock = player.Warehouse;
        if (stock == null || stock.Rows is < WarehouseStock.InitialRows or > WarehouseStock.MaxRows ||
            stock.Packs.IsDefault || stock.Boxes.IsDefault || stock.Singles.IsDefault ||
            player.Inventory == null || player.Supplements.IsDefault || player.Supplements.Any(s => s == null) ||
            player.Boxes.IsDefault || player.Retail == null || player.Retail.Lines.IsDefault) return false;
        int capacity = stock.Rows * WarehouseStock.PerRow;
        if ((long)stock.Packs.Length + stock.Boxes.Length + stock.Singles.Length > capacity) return false;

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in stock.Packs)
            if (string.IsNullOrWhiteSpace(item?.Id) || !ids.Add(item.Id) ||
                item.Count <= 0 || item.Count > capacity * WarehouseStock.PackStack ||
                shop.FindStock(player, item.Id)?.Specification?.Id != item.Id) return false;

        ids.Clear();
        foreach (var item in stock.Boxes)
        {
            if (string.IsNullOrWhiteSpace(item?.Id) || !ids.Add(item.Id) || !_decks.Contains(item.Id) ||
                item.Count <= 0 || item.Count > capacity * WarehouseStock.BoxStack ||
                item.Batch?.DeckId != item.Id || !DeckRetail.ValidPrices(item.Batch) ||
                player.Retail.For(item.Id).Batch is { } batch && batch != item.Batch ||
                item.Personal < 0 || item.Personal > item.Count ||
                item.Personal > 0 && !player.Boxes.Any(b => b?.DeckId == item.Id)) return false;
        }

        var codes = new HashSet<int>();
        foreach (var item in stock.Singles)
            if (item == null || !singles.IsOriginal(item.Code) || !codes.Add(item.Code) ||
                item.Count <= 0 || item.Count > capacity * WarehouseStock.SingleStack) return false;
        // 散卡总量与构筑占用由 LooseCards / StoryStock 对同一份快照核销。
        return stock.UsedSlots() <= capacity;
    }
}
