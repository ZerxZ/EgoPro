using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class SinglePresenter
{
    internal static Map Show(Prologue story, Duelist player, bool refresh = false)
    {
        var counter = story.Singles!;
        var result = new Map { ["dp"] = player.Dp, ["target"] = counter.Target };
        if (counter.Pending is { } pending) result["pending"] = Receipt(pending);
        if (counter.Completed is { } done) result["done"] = Receipt(done);
        if (counter.Display.Pending is { } checkout) result["pending"] = Sale(checkout);
        if (counter.Display.Completed is { } sale) result["done"] = Sale(sale);
        // 每次同步可用量与展柜，以免上架后的卡仍显示为可卖。卡文与卡图只在进入时发送。
        var cards = new Map();
        var rows = new Items();
        foreach (var offer in counter.Offers())
        {
            int id = offer.Code;
            if (!refresh && !cards.ContainsKey(id)) cards[id] = CardPreview.Show(story, id);
            rows.Add(new Map
            {
                ["key"] = offer.Key, ["code"] = id, ["mode"] = Mode(offer.Action),
                ["rarity"] = offer.Rarity, ["price"] = offer.UnitPrice, ["owned"] = offer.Owned,
                ["market"] = offer.Market,
                ["reserved"] = offer.Reserved, ["available"] = offer.Available, ["limit"] = offer.Limit,
                ["day"] = offer.Day, ["remaining"] = offer.Remaining, ["disabled"] = offer.Limit == 0
            });
        }
        var slots = new Items();
        foreach (var (card, offer, canSell) in counter.Display.Shelf(player))
        {
            if (!refresh && !cards.ContainsKey(card.Code)) cards[card.Code] = CardPreview.Show(story, card.Code);
            slots.Add(new Map
            {
                ["slot"] = card.Slot, ["code"] = card.Code, ["price"] = card.Price,
                ["low"] = offer.Low, ["market"] = offer.Market, ["premium"] = offer.Premium,
                ["budget"] = offer.Budget, ["served"] = offer.Served, ["can_sell"] = canSell,
                ["tier"] = card.Tier.ToString().ToLowerInvariant()
            });
        }
        result["shelf"] = new Map
        {
            ["day"] = player.Day, ["sold"] = player.Showcase.Sold, ["revenue"] = player.Showcase.Revenue,
            ["slots"] = slots
        };
        result["rows"] = rows;
        if (!refresh) result["cards"] = cards;
        return result;

        Map Receipt(SingleQuote q) => new()
        {
            ["mode"] = Mode(q.Action), ["code"] = q.Code, ["name"] = story.Cards[q.Code].Name,
            ["count"] = q.Count, ["price"] = q.UnitPrice, ["total"] = q.Total,
            ["before"] = q.Before, ["after"] = q.After
        };

        Map Sale(DisplayCheckout q) => new()
        {
            ["mode"] = "checkout", ["code"] = q.Code, ["name"] = story.Cards[q.Code].Name,
            ["count"] = 1, ["price"] = q.UnitPrice, ["total"] = q.UnitPrice,
            ["before"] = q.Before, ["after"] = q.After, ["slot"] = q.Slot
        };
    }

    private static string Mode(SingleAction action) => action.ToString().ToLowerInvariant();
}
