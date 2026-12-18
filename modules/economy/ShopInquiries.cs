using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record InquiryView(ShopInquiry Item, bool Recorded, bool Present, bool Practiced,
    int Budget, int Minimum, DisplaySlot? Listing, ShopEntry? Sale)
{
    public bool Active => Recorded && Present && Sale == null;
    public bool Fulfilled => Sale?.Buyer == Item.Buyer;
}

public sealed partial class ShopCustomers
{
    private bool Prefers(Duelist player, ShopCustomer visitor, int code) => visitor.Preference == "deck"
        ? player.RivalDecks.TryGetValue(visitor.Id, out var deck) && _decks.GetValueOrDefault(deck)?.Contains(code) == true
        : _prices.GetValueOrDefault(code)?.Rarity == visitor.Preference;

    private static bool Practiced(Duelist player, string id) =>
        player.Practice is { State: PracticeState.Attended } today && today.RivalId == id ||
        player.YesterdayPractice is { State: PracticeState.Attended } prior && prior.RivalId == id;

    private static int Ceiling(Duelist player, ShopCustomer visitor, int code, int market)
    {
        var offer = CardShowcase.Today(market, code, player.Day, false);
        return Math.Min(visitor.Remaining, visitor.Id == "harbor_collector" ? offer.Budget : offer.Premium);
    }

    private static int Copies(Duelist player, string buyer, int code) =>
        player.Journal.Collection.FirstOrDefault(c => c.Buyer == buyer && c.Code == code)?.Count ?? 0;

    // 仅在柜台提出建议。未记下的询价不影响自动挑选，也不从对局胜负推断购买意愿。
    public InquiryView? Inquiry(Duelist player, IEnumerable<string> present)
    {
        var journal = player.Journal;
        var here = player.Clock.Place == "shop" ? present.ToHashSet() : [];
        if (journal.Inquiry is { } saved)
        {
            var sale = journal.Today.FirstOrDefault(e => e.Code == saved.Code && e.Price > 0);
            var visitor = Visitors(player, [saved.Buyer]).FirstOrDefault();
            return View(saved, visitor, sale);
        }
        if (here.Count == 0) return null;
        var served = journal.Today.Where(e => e.Price > 0).Select(e => e.Code).ToHashSet();
        var listed = player.Showcase.Slots.GroupBy(c => c.Code).ToDictionary(g => g.Key, g => g.First().Market);
        var spare = player.LooseCards();
        foreach (var visitor in Visitors(player, here).OrderByDescending(v => Practiced(player, v.Id))
                     .ThenByDescending(v => v.Id == "harbor_collector").ThenBy(v => v.Id, StringComparer.Ordinal))
        {
            var group = _prices.Keys.Where(code => Prefers(player, visitor, code) && !served.Contains(code)
                && Copies(player, visitor.Id, code) < ShopLedger.CollectionLimit && visitor.Remaining >= Market(code))
                .GroupBy(code => (listed.ContainsKey(code), spare.GetValueOrDefault(code) > 0,
                    Ceiling(player, visitor, code, Market(code)) > Market(code)))
                .MaxBy(bucket => bucket.Key);
            if (group == null) continue;
            // 同一天重开不重掷，在同一优先级的卡中按日期轮换。
            var cards = group.Order().ToArray();
            return View(new ShopInquiry(visitor.Id, cards[(player.Day - 1) % cards.Length], player.Clock.Minute), visitor, null);
        }
        return null;

        int Market(int code) => listed.GetValueOrDefault(code, _prices[code].Buy);

        InquiryView View(ShopInquiry item, ShopCustomer? buyer, ShopEntry? sale)
        {
            var slot = player.Showcase.Slots.Where(c => c.Code == item.Code)
                .OrderBy(c => c.Price).ThenBy(c => c.Slot).FirstOrDefault();
            int market = slot?.Market ?? _prices[item.Code].Buy;
            int budget = buyer == null ? 0 : Ceiling(player, buyer, item.Code, market);
            int minimum = CardShowcase.Today(market, item.Code, player.Day, false).Low;
            return new(item, journal.Inquiry != null, buyer != null && here.Contains(item.Buyer),
                Practiced(player, item.Buyer), budget, minimum, slot, sale);
        }
    }

    private static DisplaySlot? FindRequested(Duelist player, ShopCustomer visitor, int code)
    {
        var shelf = player.Showcase;
        if (shelf.Sales.Any(s => s.Code == code && s.LastSaleDay == player.Day) ||
            Copies(player, visitor.Id, code) >= ShopLedger.CollectionLimit) return null;
        var card = shelf.Slots.Where(c => c.Code == code).OrderBy(c => c.Price).ThenBy(c => c.Slot).FirstOrDefault();
        if (card == null || card.Price > Ceiling(player, visitor, code, card.Market) ||
            !new Balance(player.Dp, card.Price).CanSettle || shelf.Sold == long.MaxValue ||
            shelf.Revenue > long.MaxValue - card.Price) return null;
        return card;
    }

    public Duelist Deliver(Duelist player, DisplaySlot card, InquiryView view)
    {
        if (!view.Active || view.Item != player.Journal.Inquiry || card.Code != view.Item.Code ||
            card.Price > view.Budget) throw new CampaignException("error.intent");
        return CardShowcase.Checkout(player, card, view.Item.Buyer, manual: true);
    }

    public bool ValidInquiry(Duelist player)
    {
        var journal = player.Journal;
        if (journal.Inquiry is not { } item) return !journal.Today.Any(e => e.Outcome == ShopOutcome.Manual && e.Buyer != "");
        if (string.IsNullOrEmpty(item.Buyer) || !_customers.TryGetValue(item.Buyer, out var route) ||
            !_prices.ContainsKey(item.Code) || item.Minute > player.Clock.Minute ||
            !Prefers(player, new ShopCustomer(route.Id, route.Preference, route.Budget, route.Budget), item.Code))
            return false;
        int copies = Copies(player, item.Buyer, item.Code);
        foreach (var row in journal.Today)
        {
            if (row.Outcome == ShopOutcome.Manual && row.Buyer != "" &&
                (row.Buyer != item.Buyer || row.Code != item.Code)) return false;
            if (row.Code != item.Code) continue;
            if (row.Minute < item.Minute) return false;
            if (row.Buyer == item.Buyer) copies--;
        }
        return copies < ShopLedger.CollectionLimit &&
            journal.Today.Where(row => row.Buyer == item.Buyer).Sum(row => (long)row.Price) <= route.Budget;
    }
}
