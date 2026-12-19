using EgoPro.Domain;
using EgoPro.Decks;
using EgoPro.Economy;
using EgoPro.Profiles;

namespace EgoPro.World;

/// <summary>一个本地世界会话。只有档案落盘成功时才替换当前决斗者。</summary>
public sealed partial class Campaign
{
    private readonly CampaignRules _rules;
    private readonly ProfileStore _store;
    private readonly Checkout _checkout;
    private CheckoutQuote? _pendingOrder;
    private SingleQuote? _pendingSingle;
    private SavedProfile? _current;

    public Campaign(StoryPack pack, string directory, DraftPool? cards = null)
    {
        _rules = new CampaignRules(pack, cards);
        _checkout = new Checkout(_rules.Shop, _rules.Boxes);
        _store = new ProfileStore(directory, _rules.Capture, _rules.Validate);
    }

    public Duelist? Current => _current?.Snapshot();
    public DraftPool StoryCards => _rules.StoryCards ?? throw new CampaignException("error.pack");
    public Duelist[] List() => _store.List();
    public void Close()
    {
        _current = null;
        _pendingOrder = null;
        _pendingSingle = null;
    }

    public Duelist Create(string name, EraGender gender, string deckId, Registration? registration = null)
    {
        var duelist = _rules.Create(name, gender, deckId, registration);
        return Select(_store.Write(duelist, previous: null));
    }

    public Duelist Resume(Guid id) => Select(_store.Read(id));

    public Duelist Visit(string activityId, bool protectDraft = false)
    {
        var before = RequireCurrent();
        var prior = before.Profile;
        var after = _rules.Visit(prior, activityId, out var activity);
        // 活动与营业、雇员结算只写一次。最晚一档留给玩家自己决定何时休息。
        if (activity.UsesPeriod && _rules.District != null && DistrictVisits.Next(prior.Clock.Minute) is int next)
        {
            string? companion = _rules.District.Companion(prior, activityId);
            int delta = prior.Home.Price(activity);
            var settled = FinishPeriod(delta < 0 ? after : after with { Dp = prior.Dp }, protectDraft, companion);
            if (delta > 0) settled = settled with { Dp = new Balance(settled.Dp, delta).Settle() };
            after = _rules.District.AdvanceLeisure(
                settled with { Clock = settled.Clock with { Minute = next } }, companion);
        }
        return Select(_store.Write(after, before));
    }

    public void FileMatchNote()
    {
        var before = RequireCurrent();
        var next = _rules.FileMatchNote(before.Profile);
        Select(_store.Write(next, before));
    }

    public Duelist SubmitReply(string replyId)
    {
        var before = RequireCurrent();
        return Select(_store.Write(_rules.SubmitReply(before.Profile, replyId), before));
    }

    public void OpenReply()
    {
        var before = RequireCurrent();
        var player = before.Profile;
        if (player.PendingReplyDay <= 0 || player.PendingReplyDay >= player.Day || player.ReplyId.Length == 0)
            throw new CampaignException("error.reply");
        Select(_store.Write(player with { PendingReplyDay = 0 }, before));
    }

    public Duelist TradeDeck(string deckId, RetailAction action)
    {
        var before = RequireCurrent();
        var next = action == RetailAction.Sell
            ? _rules.Goods.Trade(before.Profile, Merchandise.Box, deckId, "sell", 1)
            : _rules.Retail.Trade(before.Profile, deckId, action);
        if (action == RetailAction.Unlist) next = ShopSupplies.Withdraw(next, Merchandise.Box, deckId);
        if (action == RetailAction.Restock) next = ShopStatement.RecordTrade(before.Profile, next, wholesale: true);
        return Select(_store.Write(next, before));
    }

    public IEnumerable<PackOffer> PackOffers() => _rules.Goods.Packs.Offers(RequireCurrent().Profile);
    public IEnumerable<BuiltDeckOffer> BuiltOffers() => _rules.Goods.Builds.Offers(RequireCurrent().Profile);

    public Duelist TradeGoods(Merchandise kind, string id, string action, int count = 1)
    {
        var before = RequireCurrent();
        var next = _rules.Goods.Trade(before.Profile, kind, id, action, count);
        if (action == "unlist") next = ShopSupplies.Withdraw(next, kind, id);
        return Select(_store.Write(next, before));
    }

    public BoxQuote QuoteBox(string deckId, bool opening) => _rules.Boxes.Quote(RequireCurrent().Profile, deckId, opening);

    public Duelist ConfirmBox(BoxQuote quote)
    {
        var before = RequireCurrent();
        return CommitCardTrade(before, _rules.Boxes.Confirm(before.Profile, quote));
    }

    public CheckoutQuote QuoteOrder(IEnumerable<CartLine> lines)
    {
        var before = RequireCurrent();
        CancelSingle();
        _pendingOrder = null;
        var quote = _checkout.Quote(before.Profile, lines);
        if (!ReferenceEquals(_current, before)) throw new CampaignException("error.stale");
        return _pendingOrder = quote;
    }

    public void CancelOrder() => _pendingOrder = null;

    public Duelist ConfirmOrder(CheckoutQuote quote)
    {
        var before = RequireCurrent();
        if (quote == null || !ReferenceEquals(quote, _pendingOrder)) throw new CampaignException("error.stale");
        return CommitCardTrade(before, _checkout.Confirm(before.Profile, quote));
    }

    public IReadOnlyDictionary<int, SingleAvailability> SingleAvailability() =>
        _rules.Singles.Availability(RequireCurrent().Profile);

    public SingleAvailability SingleAvailability(int code) => _rules.Singles.Availability(RequireCurrent().Profile, code);

    public SingleQuote QuoteSingle(SingleAction action, int code, int count, string ticket = "")
    {
        var before = RequireCurrent();
        CancelOrder();
        CancelSingle();
        return _pendingSingle = _rules.Singles.Quote(before.Profile, action, code, count, ticket);
    }

    public void CancelSingle() => _pendingSingle = null;

    public Duelist ConfirmSingle(SingleQuote quote)
    {
        var before = RequireCurrent();
        if (quote == null || !ReferenceEquals(_pendingSingle, quote)) throw new CampaignException("error.stale");
        return CommitCardTrade(before, _rules.Singles.Confirm(before.Profile, quote));
    }

    public DisplayOffer DisplayOffer(int code) => _rules.Display.Offer(RequireCurrent().Profile, code);

    public Duelist ListSingle(int slot, int code, DisplayTier tier) =>
        ChangeDisplay(player => _rules.Display.List(player, slot, code, tier));

    public int ListSingles(IReadOnlyList<DisplayLine> lines)
    {
        var before = RequireCurrent();
        var (next, firstSlot) = _rules.Display.ListBatch(before.Profile, lines);
        Select(_store.Write(next, before));
        return firstSlot;
    }

    public Duelist PriceDisplayed(int slot, DisplayTier tier) =>
        ChangeDisplay(player => _rules.Display.ChangePrice(player, slot, tier));

    public Duelist UnlistSingle(int slot) => ChangeDisplay(player =>
    {
        var next = _rules.Display.Unlist(player, slot);
        int code = player.Showcase.Slots.First(s => s.Slot == slot).Code;
        return ShopSupplies.Withdraw(next, Merchandise.Single, code: code);
    });

    public const string CounterBuyer = "@counter";

    public Duelist SellDisplayed(int slot, string buyer = "") => ChangeDisplay(player =>
    {
        if (player.Showcase.Slots.FirstOrDefault(c => c.Slot == slot) is { } card)
        {
            if (buyer != CounterBuyer)
            {
                if (ActiveInquiryFor(player, card, buyer) is { } view)
                    return _rules.Customers.Deliver(player, card, view);
                if (buyer.Length > 0) throw new CampaignException("error.stale");
            }
        }
        else if (buyer.Length > 0 && buyer != CounterBuyer) throw new CampaignException("error.stale");
        return _rules.Display.Sell(player, slot);
    });

    private Duelist ChangeDisplay(Func<Duelist, Duelist> apply)
    {
        var before = RequireCurrent();
        var next = apply(before.Profile);
        if (ReferenceEquals(next, before.Profile)) return before.Snapshot();
        return Select(_store.Write(next, before));
    }

    public const int TestFunds = 999_999;

    public Duelist AddTestFunds()
    {
        var before = RequireCurrent();
        var current = before.Profile;
        var next = current with { Dp = new Balance(current.Dp, TestFunds).Settle() };
        return Select(_store.Write(next, before));
    }

    public BoosterCatalog Boosters => _rules.Shop;

    private string DefaultBooster => _rules.DefaultBooster ?? throw new CampaignException("error.intent");

    public Duelist BuySealedBooster(int count = 1) => BuySealedBooster(DefaultBooster, count);

    public Duelist BuySealedBooster(string productId, int count = 1)
    {
        var before = RequireCurrent();
        return CommitCardTrade(before, _rules.Shop.BuySealed(before.Profile, productId, count));
    }

    public Duelist OpenBooster(bool fromStock, Func<int, string> cardName, int count = 1) =>
        OpenBooster(DefaultBooster, fromStock, cardName, count);

    public Duelist OpenBooster(string productId, bool fromStock, Func<int, string> cardName, int count = 1)
    {
        var before = RequireCurrent();
        var next = _rules.Shop.Open(before.Profile, productId, fromStock, cardName, count) with
        {
            RecentBox = "", RecentPack = productId
        };
        if (!ReferenceEquals(_current, before)) throw new CampaignException("error.stale");
        return CommitCardTrade(before, next);
    }

    private Duelist CommitCardTrade(SavedProfile before, Duelist next) =>
        Select(_store.Write(ShopStatement.RecordTrade(before.Profile, next), before));

    public Duelist SaveStoryDeck(Guid profileId, DeckDraft draft, DraftPool? mounted = null)
    {
        var before = RequireCurrent();
        if (before.Profile.Id != profileId || draft.Source.Id != StoryStock.DeckId(profileId))
            throw new CampaignException("error.stale");
        if (mounted == null && draft.HasExternal) throw new CampaignException("error.external_export");
        if (draft.Violations > 0) throw new CampaignException("error.rules_conflict");
        var next = _rules.SetStoryDeck(before.Profile, StoryStock.Capture(draft), mounted ?? StoryCards);
        return Select(_store.Write(next, before));
    }

    public Duelist RecordChallenge(Guid profileId, string challengeId, string session, ChallengeOutcome outcome,
        int turns, bool personal = false, bool local = false, string? rival = null)
    {
        var before = RequireCurrent();
        if (before.Profile.Id != profileId) throw new CampaignException("error.stale");
        var next = _rules.RecordChallenge(before.Profile, challengeId, session, outcome, turns, personal, local, rival);
        return Select(_store.Write(next, before));
    }

    public Duelist NextDay(bool protectDraft = false)
    {
        var before = RequireCurrent();
        var profile = before.Profile;
        if (profile.Day == int.MaxValue) throw new CampaignException("error.limit");
        var closed = CloseForNight(profile, protectDraft);
        var settled = _rules.Wallet.NextMorning(_rules.Rent.CloseNight(closed));
        var next = FamilyStory.NextDay(settled.AdvancePracticeDay() with
        {
            Day = profile.Day + 1, CompletedToday = [], Clock = new(), Home = profile.Home.NextMorning(),
            Journal = settled.Journal with { YesterdayFunds = profile.Journal.Funds, Funds = new(settled.Dp) },
        });
        if (_rules.District != null) next = _rules.District.AdvanceLeisure(next);
        return Select(_store.Write(next, before));
    }

    private SavedProfile RequireCurrent() => _current ?? throw new CampaignException("error.no_profile");

    private Duelist Select(SavedProfile saved)
    {
        _pendingOrder = null;
        _pendingSingle = null;
        _current = saved;
        return saved.Snapshot();
    }
}
