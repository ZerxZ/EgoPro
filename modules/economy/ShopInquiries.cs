using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record InquiryView(ShopInquiry Item, bool Recorded, bool Present, bool Practiced,
    int Budget, int Minimum, DisplaySlot? Listing, ShopEntry? Sale)
{
    public int Available { get; init; }
    public int Warehouse { get; init; }
    public bool CarriedOver { get; init; }
    public bool Active => Recorded && Present && Sale == null;
    public bool Fulfilled => Sale?.Buyer == Item.Buyer;
    /// <summary>真实到货：已记下且未成交、今日未触及同号日限，且展柜、个人闲置或 B1 仓库至少一处有现货。</summary>
    public bool Arrived => Recorded && Sale == null && (Listing != null || Available > 0 || Warehouse > 0);
    public bool ReadyToDeliver => Active && Listing != null && Listing.Price <= Budget;
}

public sealed partial class ShopCustomers
{
    private bool Prefers(Duelist player, ShopCustomer visitor, int code) => visitor.Preference == "deck"
        ? player.RivalDecks.TryGetValue(visitor.Id, out var deck) && _decks.GetValueOrDefault(deck)?.Contains(code) == true
        : _prices.GetValueOrDefault(code)?.Rarity == visitor.Preference;

    private static bool Practiced(Duelist player, string id) =>
        player.Appointments.Concat(player.Previous).Any(b => b.RivalId == id && b.State == PracticeState.Attended);

    private static int Ceiling(Duelist player, ShopCustomer visitor, int code, int market)
    {
        var offer = CardShowcase.Today(market, code, player.Day, false);
        return Math.Min(visitor.Remaining, visitor.Id == "harbor_collector" ? offer.Budget : offer.Premium);
    }

    private static int Copies(Duelist player, string buyer, int code) =>
        player.Journal.Collection.FirstOrDefault(c => c.Buyer == buyer && c.Code == code)?.Count ?? 0;

    private int SpareCopies(Duelist player, int code, Dictionary<int, int> loose, Dictionary<int, int> assigned)
    {
        int initial = _initial.TryGetValue(player.DeckId, out var deck) ? deck.GetValueOrDefault(code) : 0;
        int reserved = Math.Max(0, assigned.GetValueOrDefault(code) - initial);
        return Math.Max(0, loose.GetValueOrDefault(code) - reserved);
    }

    private static Dictionary<string, (ShopInquiry Item, int Order)> PendingRequests(Duelist player)
    {
        var journal = player.Journal;
        var result = new Dictionary<string, (ShopInquiry, int)>(StringComparer.Ordinal);
        if (journal.Inquiries.IsDefaultOrEmpty) return result;
        for (int i = 0; i < journal.Inquiries.Length; i++)
        {
            var item = journal.Inquiries[i];
            bool fulfilled = journal.Today.Any(e => e.Buyer == item.Buyer && e.Code == item.Code && e.Price > 0);
            if (!fulfilled) result.TryAdd(item.Buyer, (item, i));
        }
        return result;
    }

    // 仅在柜台提出建议。未记下的询价不影响自动挑选，也不从对局胜负推断购买意愿。
    public ImmutableArray<InquiryView> Inquiries(Duelist player, IEnumerable<string> present,
        Func<int, int>? spareOverride = null)
    {
        var journal = player.Journal;
        HashSet<string> here = player.Clock.Place == "shop" ? present.ToHashSet(StringComparer.Ordinal) : [];
        var loose = player.LooseCards();
        Dictionary<int, int> assigned = player.StoryDeck is { } deck
            ? deck.Main.Concat(deck.Extra).Concat(deck.Side).CountBy(c => c).ToDictionary()
            : [];
        var listed = player.Showcase.Slots.GroupBy(c => c.Code).ToDictionary(g => g.Key, g => g.First().Market);
        var result = ImmutableArray.CreateBuilder<InquiryView>();
        var recordedBuyers = new HashSet<string>(StringComparer.Ordinal);

        if (!journal.Inquiries.IsDefaultOrEmpty)
        {
            foreach (var saved in journal.Inquiries)
            {
                recordedBuyers.Add(saved.Buyer);
                var sale = journal.Today.FirstOrDefault(e => e.Code == saved.Code && e.Price > 0);
                var visitor = Visitors(player, [saved.Buyer]).FirstOrDefault();
                result.Add(View(saved, recorded: true, visitor, sale));
            }
        }

        if (here.Count > 0)
        {
            var served = journal.Today.Where(e => e.Price > 0).Select(e => e.Code).ToHashSet();
            foreach (var visitor in Visitors(player, here)
                         .Where(v => !recordedBuyers.Contains(v.Id))
                         .OrderByDescending(v => Practiced(player, v.Id))
                         .ThenByDescending(v => v.Id == "harbor_collector")
                         .ThenBy(v => v.Id, StringComparer.Ordinal))
            {
                var group = _prices.Keys.Where(code => Prefers(player, visitor, code) && !served.Contains(code)
                    && Copies(player, visitor.Id, code) < ShopLedger.CollectionLimit && visitor.Remaining >= Market(code))
                    .GroupBy(code => (listed.ContainsKey(code), Spare(code) > 0,
                        Ceiling(player, visitor, code, Market(code)) > Market(code)))
                    .MaxBy(bucket => bucket.Key);
                if (group == null) continue;
                // 同一天重开不重掷，在同一优先级的卡中按日期轮换。
                var cards = group.Order().ToArray();
                var item = new ShopInquiry(visitor.Id, cards[(player.Day - 1) % cards.Length],
                    player.Clock.Minute, player.Day);
                result.Add(View(item, recorded: false, visitor, sale: null));
            }
        }

        return result.ToImmutable();

        int Market(int code) => listed.GetValueOrDefault(code, _prices[code].Buy);
        int Spare(int code) => spareOverride != null ? spareOverride(code) : SpareCopies(player, code, loose, assigned);

        InquiryView View(ShopInquiry item, bool recorded, ShopCustomer? buyer, ShopEntry? sale)
        {
            var slot = player.Showcase.Slots.Where(c => c.Code == item.Code)
                .OrderBy(c => c.Price).ThenBy(c => c.Slot).FirstOrDefault();
            int market = slot?.Market ?? _prices[item.Code].Buy;
            int budget = buyer == null ? 0 : Ceiling(player, buyer, item.Code, market);
            int minimum = CardShowcase.Today(market, item.Code, player.Day, false).Low;
            return new(item, recorded, buyer != null && here.Contains(item.Buyer),
                Practiced(player, item.Buyer), budget, minimum, slot, sale)
            {
                Available = Spare(item.Code),
                Warehouse = player.Warehouse.SingleCount(item.Code),
                CarriedOver = recorded && item.Day < player.Day
            };
        }
    }

    public InquiryView? Inquiry(Duelist player, IEnumerable<string> present, string? buyer = null,
        Func<int, int>? spareOverride = null)
    {
        var all = Inquiries(player, present, spareOverride);
        return string.IsNullOrEmpty(buyer) ? all.FirstOrDefault() : all.FirstOrDefault(v => v.Item.Buyer == buyer);
    }

    /// <summary>换日时清掉今日已成交或已达收藏上限的求购，其余未成交需求跨日保留。</summary>
    public ImmutableArray<ShopInquiry> CarryOverInquiries(Duelist player)
    {
        var journal = player.Journal;
        if (journal.Inquiries.IsDefaultOrEmpty) return [];
        var kept = ImmutableArray.CreateBuilder<ShopInquiry>();
        foreach (var item in journal.Inquiries)
        {
            bool fulfilled = journal.Today.Any(e => e.Buyer == item.Buyer && e.Code == item.Code && e.Price > 0);
            if (fulfilled || Copies(player, item.Buyer, item.Code) >= ShopLedger.CollectionLimit) continue;
            kept.Add(item);
        }
        return kept.ToImmutable();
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
        if (!view.Active || !player.Journal.Inquiries.Contains(view.Item) ||
            !player.Showcase.Slots.Contains(card) || card.Code != view.Item.Code ||
            !_customers.TryGetValue(view.Item.Buyer, out var route))
            throw new CampaignException("error.intent");
        var live = Visitors(player, [view.Item.Buyer]).FirstOrDefault()
            ?? throw new CampaignException("error.stale");
        int ceiling = Ceiling(player, live, card.Code, card.Market);
        if (card.Price > view.Budget || card.Price > ceiling ||
            card.Price > ResidentWallet.ShoppingCash(player, route))
            throw new CampaignException("error.intent");
        return CardShowcase.Checkout(Wallet.Open(player), card, view.Item.Buyer, manual: true);
    }

    public bool ValidInquiry(Duelist player, Func<int, bool>? validMinute = null)
    {
        var journal = player.Journal;
        if (journal.Inquiries.IsDefault || journal.Inquiries.Length > _customers.Count) return false;
        var byBuyer = new Dictionary<string, ShopInquiry>(StringComparer.Ordinal);
        foreach (var item in journal.Inquiries)
        {
            if (item == null || string.IsNullOrEmpty(item.Buyer) ||
                !_customers.TryGetValue(item.Buyer, out var route) ||
                !byBuyer.TryAdd(item.Buyer, item) ||
                !_prices.ContainsKey(item.Code) ||
                item.Day < 1 || item.Day > player.Day ||
                validMinute != null && !validMinute(item.Minute) ||
                item.Day == player.Day && item.Minute > player.Clock.Minute ||
                !Prefers(player, new ShopCustomer(route.Id, route.Preference, route.Budget, route.Budget), item.Code))
                return false;
            int copies = Copies(player, item.Buyer, item.Code);
            foreach (var row in journal.Today)
            {
                if (row.Code != item.Code || row.Price <= 0) continue;
                if (item.Day == player.Day && row.Minute < item.Minute) return false;
                if (row.Buyer == item.Buyer) copies--;
            }
            if (copies >= ShopLedger.CollectionLimit ||
                journal.Today.Where(row => row.Buyer == item.Buyer).Sum(row => (long)row.Price) > route.Budget)
                return false;
        }
        foreach (var row in journal.Today)
        {
            if (row.Outcome != ShopOutcome.Manual || row.Buyer == "") continue;
            if (!byBuyer.TryGetValue(row.Buyer, out var match) || match.Code != row.Code) return false;
        }
        return true;
    }
}
