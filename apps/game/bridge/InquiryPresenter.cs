using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

internal static class InquiryPresenter
{
    internal static Map Show(Prologue game, PackFiles files, InquiryView view, SingleOffer stock, Duelist player)
    {
        var item = view.Item;
        var person = ShopJournalPresenter.Customer(game, files, item.Buyer);
        var words = game.Pack.Texts;
        var slot = view.Listing;
        var (status, action) = view switch
        {
            { Fulfilled: true } => ("fulfilled", ""),
            { Sale: not null } => ("other", ""),
            { Present: false } => ("away", ""),
            _ when slot != null => (slot.Price > view.Budget ? "expensive" : "ready", "show"),
            _ when view.Budget < view.Minimum => ("short", ""),
            _ when player.Showcase.Slots.Length >= Showcase.Capacity => ("full", ""),
            _ when stock.Available > 0 => ("spare", "list"),
            _ when stock.Limit <= 0 => ("funds", ""),
            _ when stock.Reserved > 0 => ("reserved", "buy"),
            _ => ("missing", "buy")
        };
        string line = view.Fulfilled ? "thanks" : view.Practiced ? "practice"
            : item.Buyer == "harbor_collector" ? "album" : "ask";
        string label = !view.Recorded ? "new" : view.Fulfilled ? "paid" : "note";
        return new Map
        {
            ["id"] = item.Buyer, ["buyer"] = person["name"], ["portrait"] = person["portrait"],
            ["code"] = item.Code, ["budget"] = view.Budget, ["available"] = stock.Available,
            ["active"] = view.Active, ["slot"] = slot?.Slot ?? 0, ["sold"] = view.Sale != null,
            ["label"] = words["inquiry." + label],
            ["message"] = words["inquiry." + line].Replace("{card}", game.Cards[item.Code].Name),
            ["status"] = words["inquiry." + status].Replace("{price}", (view.Sale?.Price ?? slot?.Price ?? stock.UnitPrice).ToString())
                .Replace("{slot}", slot?.Slot.ToString()).Replace("{time}", DistrictPresenter.Clock(item.Minute)),
            ["action"] = view.Recorded ? action : "ask"
        };
    }
}
