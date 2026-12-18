using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record WarehouseView(int Rows, int Used, bool CanExpand, IReadOnlyList<WarehouseItem> Items);

public sealed record WarehouseItem(Merchandise Kind, string Product, string Name, int Cover,
    int Personal, int Stored, int Reclaimable, int Shelf, int Stack, int Space, int Cost,
    IReadOnlyDictionary<string, int> Limits)
{
    public string Id => Kind == Merchandise.Single ? $"single:{Cover}" : $"{Kind.ToString().ToLowerInvariant()}:{Product}";
}

/// <summary>前端限量与实际提交共用同一份计算，不接受页面报价、库存或批次。</summary>
internal sealed class WarehouseCatalog(StoryPack pack, BoosterCatalog packs, DeckRetail retail, SingleMarket singles)
{
    private readonly Dictionary<int, int> _prices = pack.SinglePrices.ToDictionary(p => p.Code, p => p.Buy);

    internal WarehouseView View(Duelist player, bool protectDraft)
    {
        var stock = player.Warehouse;
        int used = stock.UsedSlots();
        int remaining = stock.Rows * WarehouseStock.PerRow - used;
        var items = new List<WarehouseItem>();
        foreach (var id in packs.ProductIds.Union(stock.Packs.Select(p => p.Id))
                     .Union(player.PackShelf.Select(p => p.Id)).Union(player.Packs()
                         .Where(p => p.Specification != null).Select(p => p.Specification!.Id)))
        {
            var current = packs.Current(id);
            var held = packs.FindStock(player, id);
            var product = held?.Specification ?? current;
            if (product == null) continue;
            int shelf = player.PackShelf.FirstOrDefault(p => p.Id == id)?.Quantity ?? 0;
            int personal = held?.Sealed ?? 0;
            int stored = stock.PackCount(id);
            Add(Merchandise.Pack, id, product.Name, product.Cover, personal,
                stored, stored, shelf, WarehouseStock.PackStack, current == null ? 0 : product.Price,
                int.MaxValue - shelf, int.MaxValue - shelf - stored - personal);
        }
        foreach (var deck in pack.ShopDecks)
        {
            var current = retail.Current(deck.Id);
            var shelf = player.Retail.For(deck.Id);
            var box = stock.Box(deck.Id);
            int personal = player.Boxes.FirstOrDefault(b => b.DeckId == deck.Id)?.Sealed ?? 0;
            if (current == null && box == null && shelf.Quantity == 0) continue;
            var product = shelf.Batch ?? box?.Batch ?? current;
            Add(Merchandise.Box, deck.Id, deck.Name, deck.Cover, personal, box?.Count ?? 0, box?.Personal ?? 0,
                shelf.Quantity, WarehouseStock.BoxStack, current == null ? 0 : product!.Cost,
                int.MaxValue - shelf.Quantity, int.MaxValue);
        }
        var listed = player.Showcase.Slots.CountBy(s => s.Code).ToDictionary();
        var cards = singles.Availability(player);
        foreach (int code in cards.Keys.Union(stock.Singles.Select(s => s.Code)).Union(listed.Keys))
        {
            if (!singles.IsOriginal(code)) continue;
            int amount = stock.SingleCount(code);
            int personal = cards.GetValueOrDefault(code)?.Available ?? 0;
            int bought = player.SingleAccounts.FirstOrDefault(s => s.Code == code)?.Bought ?? 0;
            Add(Merchandise.Single, "", "", code, personal, amount, amount, listed.GetValueOrDefault(code),
                WarehouseStock.SingleStack, _prices.GetValueOrDefault(code),
                Showcase.Capacity - player.Showcase.Slots.Length, int.MaxValue - bought);
        }
        return new WarehouseView(stock.Rows, used, stock.Rows < WarehouseStock.MaxRows &&
            player.Dp >= WarehouseStock.ExpandCost, items);

        void Add(Merchandise kind, string id, string name, int cover, int personal, int stored, int reclaimable,
            int shelf, int stack, int cost, int availableShelf, int availablePurchase)
        {
            int space = (remaining + WarehouseStock.Slots(stored, stack)) * stack - stored;
            int buy = cost > 0 ? Math.Min(player.Dp / cost, availablePurchase) : 0;
            int toShelf = cost > 0 ? availableShelf : 0;
            int deposit = protectDraft && kind == Merchandise.Single ? 0 : personal;
            var limits = new Dictionary<string, int>
            {
                ["warehouse_buy"] = Limit(buy, space),
                ["warehouse_deliver"] = Limit(buy, toShelf),
                ["warehouse_deposit"] = Limit(deposit, space),
                ["warehouse_take"] = Limit(reclaimable, CartLine.MaxCount),
                ["warehouse_list"] = Limit(stored, toShelf),
                ["warehouse_recall"] = Limit(shelf, space)
            };
            items.Add(new(kind, id, name, cover, personal, stored, reclaimable, shelf, stack, space, cost, limits));
        }
    }

    private static int Limit(int first, int second) => Math.Clamp(Math.Min(first, second), 0, CartLine.MaxCount);
}
