using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class CartPresenter
{
    internal static Map Show(Prologue story, Duelist player)
    {
        var cart = story.Cart!;
        var lines = new Items();
        long total = 0;
        int count = 0, selected = 0;
        foreach (var item in cart.Items)
        {
            count += item.Line.Count;
            if (item.Selected)
            {
                selected += item.Line.Count;
                total += item.Subtotal;
            }
            lines.Add(new Map
            {
                ["key"] = item.Key, ["id"] = item.Line.Id, ["box"] = item.Line.Box,
                ["name"] = item.Name, ["art"] = Presenter.CardArt(story.Cards, item.Cover),
                ["price"] = item.Price, ["count"] = item.Line.Count, ["subtotal"] = item.Subtotal,
                ["selected"] = item.Selected
            });
        }
        int before = cart.Before ?? player.Dp;
        return new Map
        {
            ["lines"] = lines, ["count"] = count, ["max"] = CartLine.MaxCount,
            ["selected"] = selected, ["all"] = count > 0 && selected == count,
            ["total"] = total, ["dp"] = before, ["after"] = before - total,
            ["phase"] = cart.Paid ? "paid" : cart.Locked ? "confirm" : "edit"
        };
    }
}
