using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class SinglePresenter
{
    // 进店时只解析路径。调价、上架和收款时复用，不预载所有表情纹理。
    internal static Map Visitor(PackFiles files, Prologue story)
    {
        var pictures = new Map();
        pictures["remote"] = story.Neighborhood is { } district &&
            !district.Visitors.Any(v => v.Id == "harbor_collector" && v.Place == "shop");
        foreach (var face in new[] { "normal", "surprised", "happy", "proud", "shy", "smile", "serious" })
            pictures[face] = files.Portrait("harbor_collector", face);
        return pictures;
    }

    internal static Map Show(Prologue story, Duelist player, PackFiles files, bool refresh = false)
    {
        var counter = story.Singles!;
        var result = new Map { ["dp"] = player.Dp, ["target"] = counter.Target };
        result["till"] = ShopJournalPresenter.Summary(player);
        if (counter.Pending is { } pending) result["pending"] = Receipt(pending);
        if (counter.Completed is { } done) result["done"] = Receipt(done);
        if (counter.Display.Pending is { } checkout) result["pending"] = Sale(checkout);
        if (counter.Display.Completed is { } sale) result["done"] = Sale(sale);
        // 每次同步可用量与展柜，以免上架后的卡仍显示为可卖。卡文与卡图只在进入时发送。
        var cards = new Map();
        var rows = new Items();
        var grades = new Dictionary<int, string>();
        var buyOffers = new Dictionary<int, SingleOffer>();
        foreach (var offer in counter.Offers())
        {
            int id = offer.Code;
            if (offer.Action == SingleAction.Buy) buyOffers[id] = offer;
            if (offer.Rarity.Length > 0) grades[id] = offer.Rarity;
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
        var inquiries = counter.Inquiries;
        var primary = counter.Inquiry;
        var inquiryList = new Items();
        var primaryMap = new Map();
        foreach (var view in inquiries)
        {
            if (!buyOffers.TryGetValue(view.Item.Code, out var offer)) continue;
            var mapped = InquiryPresenter.Show(story, files, view, offer, player);
            inquiryList.Add(mapped);
            if (primary != null && view.Item.Buyer == primary.Item.Buyer) primaryMap = mapped;
        }
        result["inquiry"] = primaryMap;
        result["inquiries"] = inquiryList;
        result["selected_inquiry"] = counter.SelectedInquiry;
        result["arrivals"] = InquiryPresenter.Summary(inquiries);
        var slots = new Items();
        var counterOffers = inquiries.Any(v => v.Active) ? CardShowcase.ListedOffers(player) : null;
        foreach (var (card, offer, canSell, buyer) in counter.Display.ShelfFor(player))
        {
            if (!refresh && !cards.ContainsKey(card.Code)) cards[card.Code] = CardPreview.Show(story, card.Code);
            slots.Add(new Map
            {
                ["slot"] = card.Slot, ["code"] = card.Code, ["price"] = card.Price,
                ["rarity"] = grades.GetValueOrDefault(card.Code, ""),
                ["low"] = offer.Low, ["market"] = offer.Market, ["premium"] = offer.Premium,
                ["budget"] = offer.Budget, ["served"] = offer.Served, ["can_sell"] = canSell,
                ["default_buyer"] = buyer.Length > 0 ? buyer : DisplayCounter.CounterBuyer,
                ["counter_budget"] = counterOffers?[card.Code].Budget ?? offer.Budget,
                ["fits"] = DisplayCounter.Fits(player, card.Price),
                ["tier"] = card.Tier.ToString().ToLowerInvariant()
            });
        }
        result["shelf"] = new Map
        {
            ["day"] = player.Day, ["sold"] = player.Showcase.Sold, ["revenue"] = player.Showcase.Revenue,
            ["slots"] = slots, ["capacity"] = Showcase.Capacity, ["listed"] = counter.Display.FirstListedSlot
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
            ["before"] = q.Before, ["after"] = q.After, ["slot"] = q.Slot, ["buyer_id"] = q.Buyer,
            ["buyer"] = q.Buyer.Length == 0 ? "" : ShopJournalPresenter.Customer(story, files, q.Buyer)["name"].AsString()
        };
    }

    private static string Mode(SingleAction action) => action.ToString().ToLowerInvariant();
}
