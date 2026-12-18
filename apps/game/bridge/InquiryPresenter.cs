using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

internal static class InquiryPresenter
{
    internal static Map Summary(IReadOnlyList<InquiryView> views) => new()
    {
        ["total"] = views.Count,
        ["recorded"] = views.Count(v => v.Recorded && !v.Fulfilled),
        ["arrived"] = views.Count(v => v.Arrived),
        ["ready"] = views.Count(v => v.ReadyToDeliver),
        ["unrecorded"] = views.Count(v => !v.Recorded)
    };

    internal static Map Show(Prologue game, PackFiles files, InquiryView view, SingleOffer stock, Duelist player)
    {
        var item = view.Item;
        var person = ShopJournalPresenter.Customer(game, files, item.Buyer);
        var words = game.Pack.Texts;
        var slot = view.Listing;
        var visit = !view.Present && !view.Fulfilled ? game.NextShopVisit(item.Buyer) : null;
        string visitText = visit is { } next
            ? (next.Day == player.Day
                ? words["inquiry.visit_today"].Replace("{time}", DistrictPresenter.Clock(next.Minute))
                : words["inquiry.visit_day"].Replace("{day}", next.Day.ToString())
                    .Replace("{time}", DistrictPresenter.Clock(next.Minute)))
            : "";
        string when = view.CarriedOver
            ? words["inquiry.from_day"].Replace("{day}", item.Day.ToString())
                .Replace("{time}", DistrictPresenter.Clock(item.Minute))
            : DistrictPresenter.Clock(item.Minute);
        var (status, action) = Status(view, stock, player, slot);
        string line = view.Fulfilled ? "thanks"
            : view.CarriedOver && view.Arrived && view.Present ? "arrived_line"
            : view.CarriedOver ? "waiting"
            : view.Practiced ? "practice"
            : item.Buyer == "harbor_collector" ? "album" : "ask";
        string label = !view.Recorded ? "new"
            : view.Fulfilled ? "paid"
            : view.Arrived ? "arrived" : "note";
        return new Map
        {
            ["id"] = item.Buyer, ["buyer"] = person["name"], ["portrait"] = person["portrait"],
            ["code"] = item.Code, ["budget"] = view.Budget, ["available"] = stock.Available,
            ["warehouse"] = view.Warehouse, ["day"] = item.Day, ["when"] = when,
            ["recorded"] = view.Recorded, ["present"] = view.Present, ["active"] = view.Active,
            ["arrived"] = view.Arrived, ["ready"] = view.ReadyToDeliver, ["carried_over"] = view.CarriedOver,
            ["fulfilled"] = view.Fulfilled, ["can_abandon"] = view.Recorded && !view.Fulfilled,
            ["next_visit"] = visitText, ["slot"] = slot?.Slot ?? 0, ["sold"] = view.Sale != null,
            ["label"] = words["inquiry." + label],
            ["message"] = words["inquiry." + line].Replace("{card}", game.Cards[item.Code].Name),
            ["status"] = words["inquiry." + status]
                .Replace("{price}", (view.Sale?.Price ?? slot?.Price ?? stock.UnitPrice).ToString())
                .Replace("{slot}", slot?.Slot.ToString())
                .Replace("{time}", DistrictPresenter.Clock(item.Minute))
                .Replace("{when}", when)
                .Replace("{day}", item.Day.ToString())
                .Replace("{warehouse}", view.Warehouse.ToString())
                .Replace("{visit}", visitText),
            ["action"] = view.Recorded ? action : "ask"
        };
    }

    private static (string Status, string Action) Status(InquiryView view, SingleOffer stock, Duelist player, DisplaySlot? slot)
    {
        if (view.Fulfilled) return ("fulfilled", "");
        if (view.Sale != null) return ("other", "");
        if (view.Recorded && !view.Present)
        {
            if (slot != null)
                return view.Budget > 0 && slot.Price > view.Budget
                    ? ("arrived_expensive_away", "show")
                    : ("arrived_away", "show");
            if (stock.Available > 0)
                return player.Showcase.Slots.Length >= Showcase.Capacity
                    ? ("full", "")
                    : ("arrived_spare_away", "list");
            if (view.Warehouse > 0) return ("warehouse_away", "");
            return stock.Limit > 0 ? ("away", "buy") : ("away", "");
        }
        if (slot != null) return (slot.Price > view.Budget ? "expensive" : "ready", "show");
        if (view.Budget < view.Minimum) return ("short", "");
        if (player.Showcase.Slots.Length >= Showcase.Capacity) return ("full", "");
        if (stock.Available > 0) return ("spare", "list");
        if (view.Warehouse > 0) return ("warehouse", "");
        if (stock.Limit <= 0) return ("funds", "");
        if (stock.Reserved > 0) return ("reserved", "buy");
        return ("missing", "buy");
    }
}
