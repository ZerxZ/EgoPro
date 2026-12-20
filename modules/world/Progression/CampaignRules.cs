using System.Collections.Frozen;
using EgoPro.Domain;
using EgoPro.Profiles;
using EgoPro.Decks;
using EgoPro.Economy;

namespace EgoPro.World;

/// <summary>打开故事包时冻结开局和日常规则，后续操作只使用此快照。</summary>
internal sealed class CampaignRules
{
    private readonly Dictionary<string, StarterDeal> _deals;
    private readonly FrozenSet<int> _packageMainCards;
    private readonly FamilyDeckCatalog _familyDecks;
    private readonly Dictionary<string, Activity> _activities = new(StringComparer.Ordinal);
    private readonly HashSet<string> _replies = new(StringComparer.Ordinal);
    private readonly string _packId;
    private readonly StoryPack _pack;
    private readonly StreetChallenge? _challenge;
    public BoosterCatalog Shop { get; }
    public string? DefaultBooster { get; }
    public PersonalBoxes Boxes { get; }
    public SingleMarket Singles { get; }
    public CardShowcase Display { get; }
    public ShopCustomers Customers { get; }
    public ShopRoster Roster { get; }
    public WarehouseService Warehouse { get; }
    public ShopGoods Goods { get; }
    public ShopSupplies Supplies { get; }
    public ResidentWallet Wallet { get; }
    public ApartmentRent Rent { get; }
    public DistrictVisits? District { get; }
    public DeckRetail Retail { get; }
    public DraftPool? StoryCards { get; }

    public CampaignRules(StoryPack pack, DraftPool? cards)
    {
        if (string.IsNullOrWhiteSpace(pack.Id) || pack.StartingDp < 0 || pack.Activities is null || pack.Replies is null)
            throw new CampaignException("error.pack");
        _packId = pack.Id;
        _pack = pack;
        _challenge = pack.Challenge;
        Shop = new BoosterCatalog(pack);
        DefaultBooster = pack.Booster?.Id;
        Retail = new DeckRetail(pack.Retail);
        if (_challenge != null && (string.IsNullOrWhiteSpace(_challenge.Id) || _challenge.RewardDp <= 0 ||
                                   _challenge.PersonalRewardDp <= 0))
            throw new CampaignException("error.pack");
        StoryCards = cards;
        _deals = StarterDeal.Build(pack);
        Boxes = new PersonalBoxes(pack);
        Singles = new SingleMarket(pack);
        _packageMainCards = cards == null ? BuildPackageMainCards(pack) : FrozenSet<int>.Empty;
        _familyDecks = new FamilyDeckCatalog(pack, cards, _packageMainCards);
        Display = new CardShowcase(Singles);
        Goods = new ShopGoods(pack, Shop, Retail);
        Warehouse = new WarehouseService(pack, Shop, Retail, Goods, Singles, Display);
        Supplies = new ShopSupplies(new ShopRestock(pack, Shop, Retail, Goods, Singles, Display));
        Wallet = new ResidentWallet(pack);
        Customers = new ShopCustomers(pack, Goods, Wallet);
        Roster = new ShopRoster(pack);
        Rent = new ApartmentRent(pack, Wallet);
        District = pack.DistrictRoutes.Length == 0 ? null : new DistrictVisits(pack.DistrictRoutes,
            pack.Apartments.Length > 0, _challenge?.RivalId, pack.Outings, pack.Neighbors);
        foreach (var activity in pack.Activities)
            if (string.IsNullOrWhiteSpace(activity?.Id) || !_activities.TryAdd(activity.Id, activity))
                throw new CampaignException("error.pack");
        foreach (var reply in pack.Replies)
            if (string.IsNullOrWhiteSpace(reply?.Id) || !_replies.Add(reply.Id))
                throw new CampaignException("error.pack");
    }

    public Duelist Create(string name, EraGender gender, string deckId, Registration? registration)
    {
        string normalized = DuelistName.Normalize(name) ?? throw new CampaignException("error.name");
        if (!Enum.IsDefined(gender)) throw new CampaignException("error.gender");
        if (deckId is null || !_deals.TryGetValue(deckId, out var deal))
            throw new CampaignException("error.deck");
        var start = EstateRules.Register(_pack, registration);
        return new Duelist(Guid.NewGuid(), normalized, gender, deckId, deal.RivalDecks, 1, start.Cash, [])
        {
            Wallets = Wallet.Initial,
            Estate = EstateRules.Inherit(_pack, start),
            Journal = ShopJournal.Empty with { Funds = new(start.Cash) }
        };
    }

    public Duelist Visit(Duelist profile, string activityId, out Activity activity)
    {
        if (activityId is null || !_activities.TryGetValue(activityId, out var resolved))
            throw new CampaignException("error.activity");
        activity = resolved;
        if (profile.CompletedToday.Contains(activityId)) throw new CampaignException("error.completed");
        if (District?.Busy(profile, activityId) == true) throw new CampaignException("error.staff_busy");
        if (District != null && !District.OnSite(profile, activity))
            throw new CampaignException("error.not_here");
        return profile with
        {
            Dp = new Balance(profile.Dp, profile.Home.Price(activity)).Settle(),
            Home = profile.Home.UseGift(activity),
            CompletedToday = [.. profile.CompletedToday, activityId],
            Discovered = profile.Discovered.Contains(activityId) ? profile.Discovered : [.. profile.Discovered, activityId]
        };
    }

    public Duelist FileMatchNote(Duelist profile)
    {
        if (_challenge == null || !_challenge.HasNote(profile) || profile.Challenge is not { } last ||
            !ValidChallenge(last) || !_activities.ContainsKey(_challenge.ClueActivity))
            throw new CampaignException("error.intent");
        return profile with { Discovered = [.. profile.Discovered, _challenge.ClueActivity] };
    }

    public Duelist SubmitReply(Duelist profile, string replyId)
    {
        if (profile.ReplyId.Length != 0 || !Unlocked(profile, replyId))
            throw new CampaignException("error.reply");
        return profile with { ReplyId = replyId, PendingReplyDay = profile.Day };
    }

    public Duelist SetStoryDeck(Duelist profile, StoryDeck deck, DraftPool mounted)
    {
        if (StoryCards == null) throw new CampaignException("error.pack");
        if (StoryStock.Check(_deals[profile.DeckId].Cards[0], profile, deck, StoryCards, mounted) is { } problem)
            throw new CampaignException(problem);
        return profile with { StoryDeck = deck };
    }

    public Duelist RecordChallenge(Duelist profile, string challengeId, string session, ChallengeOutcome outcome,
        int turns, bool personal, bool local, string? rival)
    {
        bool borrowedWon = profile.Challenge?.Won == true;
        bool personalWon = profile.Challenge?.PersonalWon == true;
        bool victory = outcome == ChallengeOutcome.Win;
        var record = new ChallengeRecord(challengeId, session, outcome, turns, borrowedWon || (!personal && victory))
        {
            RivalId = rival ?? _challenge?.RivalId ?? "",
            Personal = personal,
            Local = local,
            PersonalWon = personalWon || (personal && victory)
        };
        if (_challenge == null || !ValidChallenge(record) || !profile.RivalDecks.ContainsKey(record.RivalId)) throw new CampaignException("error.intent");
        if (string.Equals(profile.Challenge?.Session, session, StringComparison.OrdinalIgnoreCase))
            throw new CampaignException("error.stale");
        bool firstWin = victory && !(personal ? personalWon : borrowedWon);
        int reward = firstWin ? (personal ? _challenge.PersonalRewardDp : _challenge.RewardDp) : 0;
        return profile with
        {
            Challenge = record,
            Dp = new Balance(profile.Dp, reward).Settle(),
            Inventory = firstWin && !personal && DefaultBooster != null ? Shop.Grant(profile) : profile.Inventory
        };
    }

    private bool ValidChallenge(ChallengeRecord record) =>
        _challenge != null && record.ChallengeId == _challenge.Id && record.Turns > 0 &&
        record.RivalId != null && (record.RivalId == "" || _pack.Rivals.Any(r => r.Id == record.RivalId)) &&
        (!record.Local || record.Personal) &&
        Enum.IsDefined(record.Outcome) && (record.Outcome != ChallengeOutcome.Win ||
                                          (record.Personal ? record.PersonalWon : record.Won)) &&
        record.Session is { Length: 32 } && Guid.TryParseExact(record.Session, "N", out var id) && id != Guid.Empty;

    public SaveDocument Capture(Duelist profile) => new(_packId, profile, _deals[profile.DeckId].Cards);

    public Duelist Validate(Guid id, SaveDocument? save)
    {
        if (save?.PackId != _packId || save.Profile is not { } p || id == Guid.Empty || p.Id != id ||
            p.Name is null || p.Name != DuelistName.Normalize(p.Name) || !Enum.IsDefined(p.Gender) ||
            p.Day < 1 || p.Dp < 0 || p.DeckId is null || !_deals.TryGetValue(p.DeckId, out var deal) ||
            !deal.Matches(p.RivalDecks, save.Cards) || !ValidProgress(p))
            throw new CampaignException("error.profile");
        return Wallet.Open(p) with
        {
            RivalDecks = deal.RivalDecks,
            Estate = p.Estate ?? EstateRules.Inherit(_pack, EstateRules.Register(_pack, null))
        };
    }

    public RoomDesign? NormalizeRoom(Duelist player, string room, RoomDesign? design)
    {
        if (design is null) return null;
        var family = !design.Items.IsDefault && design.Items.Length <= RoomDesign.ItemLimit &&
            design.Items.Any(item => item?.Id != null && item.Id.StartsWith("memory.", StringComparison.Ordinal))
            ? ProjectFamily(player)
            : null;
        return design.NormalizeFor(room, _deals[player.DeckId].Cards[0], family);
    }

    private bool IsPackageMainCard(int code) =>
        code > 0 && (StoryCards?.IsPackageMain(code) ?? _packageMainCards.Contains(code));

    public FamilyView ProjectFamily(Duelist player) =>
        FamilyStory.Project(player, _deals[player.DeckId].Cards[0].Main, IsPackageMainCard, _familyDecks.Resolve);

    public Duelist ActFamily(Duelist player, string action)
    {
        if (District == null) throw new CampaignException("error.intent");
        return FamilyStory.Act(player, action, _deals[player.DeckId].Cards[0].Main, IsPackageMainCard, _familyDecks.Resolve);
    }

    private static FrozenSet<int> BuildPackageMainCards(StoryPack pack)
    {
        var extra = new HashSet<int>();
        foreach (var deck in pack.PlayDecks)
            if (deck?.Extra != null) extra.UnionWith(deck.Extra);

        var main = new HashSet<int>(pack.BaseCardCodes);
        foreach (var deck in pack.ShopDecks)
            if (deck?.Main != null) main.UnionWith(deck.Main);
        foreach (var booster in pack.Boosters)
        {
            main.UnionWith(booster.Common);
            main.UnionWith(booster.Rare);
            main.UnionWith(booster.Super);
            main.UnionWith(booster.Ultra);
        }
        foreach (var single in pack.SinglePrices)
            main.Add(single.Code);
        main.RemoveWhere(code => code <= 0 || extra.Contains(code));
        return main.ToFrozenSet();
    }

    private bool ValidProgress(Duelist profile)
    {
        if (!DistrictVisits.Valid(profile.Clock) || !Rent.Valid(profile) || profile.Home is not { Valid: true }) return false;
        if (profile.Clock.Place is "harbor" or "cafe" && District?.OpenToVisitors(profile.Clock.Place) != true) return false;
        if (!Household.Valid(profile, _pack.DistrictRoutes)) return false;
        if (!FamilyStory.Valid(profile, _pack.DistrictRoutes.Length > 0,
            _deals[profile.DeckId].Cards[0].Main, IsPackageMainCard, _familyDecks.Resolve)) return false;
        if (profile.RoomDesigns is null || profile.RoomDesigns.Count > HomeDay.Positions.Length) return false;
        foreach (var (room, design) in profile.RoomDesigns)
            if (design == null || NormalizeRoom(profile, room, design) != design || design.IsDefault()) return false;
        if (profile.Clock.Place == "apartment" && District?.CanVisitApartments(profile) != true) return false;
        if (profile.Inventory == null || !DeckRetail.Valid(profile.Retail, profile.Day) ||
            profile.Retail.Lines.Any(line => !Boxes.HasRecipe(line.DeckId))) return false;
        if (!Wallet.Valid(profile) || !EstateRules.Valid(profile.Estate) || !Warehouse.Valid(profile)) return false;
        if (!Shop.Valid(profile) || !Goods.Packs.Valid(profile) || !Boxes.Valid(profile)
            || !Singles.Valid(profile) || !Display.Valid(profile) || !Goods.Builds.Valid(profile)) return false;
        if (StoryCards != null && profile.BuiltDecks.Any(item => !StoryStock.ValidBox(item.Recipe, StoryCards))) return false;
        if (!ShopLedger.Valid(profile, DistrictVisits.ValidMinute) || !Roster.Valid(profile)) return false;
        if (!Customers.ValidInquiry(profile, DistrictVisits.ValidMinute)) return false;
        if (profile.MorePractice.IsDefault || profile.MoreYesterday.IsDefault || profile.MoreTomorrow.IsDefault) return false;
        if ((profile.Appointments.Any() || profile.Previous.Any() || profile.Upcoming.Any()) &&
            District?.ValidPractice(profile) != true)
            return false;
        if (District != null ? !District.ValidMemories(profile) || !District.ValidLeisure(profile) :
            profile.LastPracticeScene != null || profile.OutingMemories is not { IsEmpty: true } ||
            profile.IdleVisits is not { IsEmpty: true }) return false;
        try { _ = profile.LooseCards(); }
        catch (CampaignException) { return false; }
        if (profile.StoryDeck is { } deck && (StoryCards == null ||
            StoryStock.Check(_deals[profile.DeckId].Cards[0], profile, deck, StoryCards) != null)) return false;
        if (profile.Challenge is { } record && !ValidChallenge(record)) return false;
        if (profile.Discovered is null || profile.CompletedToday is null || profile.ReplyId is null)
            return false;
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in profile.Discovered)
            if (id is null || !_activities.ContainsKey(id) || !known.Add(id))
                return false;
        // 每个当天活动必须是已发现的线索，且当天最多领取一次。
        foreach (string id in profile.CompletedToday)
            if (!known.Remove(id)) return false;
        return profile.ReplyId.Length == 0
            ? profile.PendingReplyDay == 0
            : profile.PendingReplyDay >= 0 && profile.PendingReplyDay <= profile.Day && Unlocked(profile, profile.ReplyId);
    }

    private bool Unlocked(Duelist profile, string replyId) =>
        _replies.Contains(replyId) && profile.Discovered.Length == _activities.Count;
}
