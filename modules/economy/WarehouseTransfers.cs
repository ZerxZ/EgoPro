using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>在已核定的数量内转移实物，进货只结一次款，搬运不改销量、销价历史和收据。</summary>
internal static class WarehouseTransfers
{
    internal static Duelist Pack(Duelist player, BoosterCatalog catalog, PackRetail retail,
        string id, string action, int count)
    {
        if (action is "warehouse_buy" or "warehouse_deliver")
            player = catalog.BuyOrder(player, id, count);
        if (action == "warehouse_deliver") return retail.Trade(player, id, "list", count);

        var stored = player.Warehouse.Packs;
        var old = stored.FirstOrDefault(p => p.Id == id);
        int delta = action is "warehouse_take" or "warehouse_list" ? -count : count;
        var next = new WarehousePack(id, (old?.Count ?? 0) + delta);
        player = player with { Warehouse = player.Warehouse with { Packs = Save(stored, old, next, next.Count) } };
        if (action == "warehouse_recall")
        {
            var shelf = player.PackShelf;
            var line = shelf.First(p => p.Id == id);
            var revised = line with { Quantity = line.Quantity - count, Price = line.Quantity == count ? 0 : line.Price };
            return player with { PackShelf = revised is { Quantity: 0, Sold: 0 }
                ? shelf.Remove(line) : shelf.Replace(line, revised) };
        }
        var stock = catalog.Stock(player, id);
        var batch = stock.Specification ?? catalog.Current(id) ?? throw new CampaignException("error.intent");
        stock = BoosterArchive.WithHistory(stock, batch) with { Sealed = stock.Sealed - delta, Specification = batch };
        player = catalog.ReplaceStock(player, id, stock);
        return action == "warehouse_list" ? retail.Trade(player, id, "list", count) : player;
    }

    internal static Duelist Box(Duelist player, RetailProduct batch, string action, int count)
    {
        string id = batch.DeckId;
        var stock = player.Warehouse;
        var previous = stock.Box(id);
        var shelf = player.Retail;
        var line = shelf.For(id);
        var stored = previous ?? new WarehouseBox(id, 0, 0, batch);
        // 个人寄存优先上架和撤回，保持与 DeckRetail 成交顺序一致。
        int personal = action switch
        {
            "warehouse_deposit" or "warehouse_take" => count,
            "warehouse_list" => Math.Min(stored.Personal, count),
            "warehouse_recall" => Math.Min(line.Consigned, count),
            _ => 0
        };
        if (action is "warehouse_buy" or "warehouse_deliver")
            player = player with { Dp = new Balance(player.Dp, -checked(batch.Cost * count)).Settle() };
        if (action is "warehouse_deposit" or "warehouse_take")
        {
            var box = player.Boxes.First(b => b.DeckId == id);
            var updated = box with { Sealed = box.Sealed + (action == "warehouse_take" ? count : -count) };
            player = player with { Boxes = player.Boxes.Replace(box, updated) };
        }
        if (action is "warehouse_list" or "warehouse_deliver" or "warehouse_recall")
        {
            int sign = action == "warehouse_recall" ? -1 : 1;
            int quantity = checked(line.Quantity + count * sign);
            var updated = line with
            {
                Quantity = quantity, Consigned = line.Consigned + personal * sign,
                Price = quantity == 0 ? 0 : line.Price == 0 && sign > 0 ? batch.Standard : line.Price,
                Batch = quantity == 0 ? null : batch
            };
            var lines = shelf.Lines;
            if (updated is { Quantity: 0, Sold: 0 }) lines = lines.Remove(line);
            else lines = lines.Contains(line) ? lines.Replace(line, updated) : lines.Add(updated);
            player = player with { Retail = shelf with { Lines = lines } };
        }
        if (action == "warehouse_deliver") return player;
        int direction = action is "warehouse_take" or "warehouse_list" ? -1 : 1;
        var next = stored with { Count = stored.Count + count * direction, Personal = stored.Personal + personal * direction };
        return player with { Warehouse = stock with { Boxes = Save(stock.Boxes, previous, next, next.Count) } };
    }

    internal static Duelist Single(Duelist player, SingleMarket market, CardShowcase display,
        int code, string action, int count)
    {
        if (action is "warehouse_buy" or "warehouse_deliver")
            player = market.Confirm(player, market.Quote(player, SingleAction.Buy, code, count, ""));
        if (action == "warehouse_recall")
        {
            var cabinet = player.Showcase;
            var selected = cabinet.Slots.Where(s => s.Code == code).OrderByDescending(s => s.Slot).Take(count);
            player = player with { Showcase = cabinet with { Slots = cabinet.Slots.RemoveRange(selected) } };
        }
        if (action != "warehouse_deliver")
            player = AdjustSingle(player, code, action is "warehouse_take" or "warehouse_list" ? -count : count);
        return action is "warehouse_list" or "warehouse_deliver"
            ? display.ListBatch(player, [new DisplayLine(code, count)]).Updated : player;
    }

    internal static Duelist AdjustSingle(Duelist player, int code, int delta)
    {
        var stored = player.Warehouse.Singles;
        var old = stored.FirstOrDefault(s => s.Code == code);
        var next = new WarehouseSingle(code, (old?.Count ?? 0) + delta);
        return player with { Warehouse = player.Warehouse with { Singles = Save(stored, old, next, next.Count) } };
    }

    private static ImmutableArray<T> Save<T>(ImmutableArray<T> items, T? old, T next, int count) where T : class =>
        old == null ? items.Add(next) : count == 0 ? items.Remove(old) : items.Replace(old, next);
}
