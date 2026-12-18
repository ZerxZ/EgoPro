using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class WarehousePresenter
{
    internal static Map Show(Prologue game, bool protectDraft)
    {
        var view = game.WarehouseView(protectDraft);
        var items = new Items();
        foreach (var item in view.Items)
        {
            var limits = new Map();
            foreach (var (action, count) in item.Limits) limits[action] = count;
            bool known = game.Cards.Contains(item.Cover);
            items.Add(new Map
            {
                ["id"] = item.Id, ["kind"] = item.Kind.ToString().ToLowerInvariant(),
                ["name"] = item.Name.Length > 0 ? item.Name : known ? game.Cards[item.Cover].Name : item.Cover.ToString(),
                ["art"] = known ? Presenter.CardArt(game.Cards, item.Cover) : PackFiles.Root + "art/scenes/tide_slate.png",
                ["personal"] = item.Personal, ["stored"] = item.Stored, ["reclaimable"] = item.Reclaimable,
                ["shelf"] = item.Shelf, ["stack"] = item.Stack, ["space"] = item.Space, ["cost"] = item.Cost,
                ["can_buy"] = item.Cost > 0, ["limits"] = limits
            });
        }
        return new Map
        {
            ["rows"] = view.Rows, ["max_rows"] = WarehouseStock.MaxRows, ["per_row"] = WarehouseStock.PerRow,
            ["used"] = view.Used, ["capacity"] = view.Rows * WarehouseStock.PerRow,
            ["expand_cost"] = WarehouseStock.ExpandCost, ["can_expand"] = view.CanExpand, ["items"] = items
        };
    }
}
