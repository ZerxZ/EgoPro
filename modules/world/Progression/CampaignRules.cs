using EgoPro.Domain;
using EgoPro.Profiles;
using EgoPro.Decks;
using EgoPro.Economy;

namespace EgoPro.World;

/// <summary>打开故事包时冻结开局和日常规则，后续操作只使用此快照。</summary>
internal sealed class CampaignRules
{
    private readonly Dictionary<string, StarterDeal> _deals;
    private readonly Dictionary<string, int> _changes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _replies = new(StringComparer.Ordinal);
    private readonly string _packId;
    private readonly int _startingDp;
    private readonly StreetChallenge? _challenge;
    public BoosterCatalog Shop { get; }
    public string? DefaultBooster { get; }
    public PersonalBoxes Boxes { get; }
    public SingleMarket Singles { get; }
    public CardShowcase Display { get; }
    public DeckRetail Retail { get; }
    public DraftPool? StoryCards { get; }

    public CampaignRules(StoryPack pack, DraftPool? cards)
    {
        if (string.IsNullOrWhiteSpace(pack.Id) || pack.StartingDp < 0 || pack.Activities is null || pack.Replies is null)
            throw new CampaignException("error.pack");
        _packId = pack.Id;
        _startingDp = pack.StartingDp;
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
        Display = new CardShowcase(Singles);
        foreach (var activity in pack.Activities)
            if (string.IsNullOrWhiteSpace(activity?.Id) || !_changes.TryAdd(activity.Id, activity.DpChange))
                throw new CampaignException("error.pack");
        foreach (var reply in pack.Replies)
            if (string.IsNullOrWhiteSpace(reply?.Id) || !_replies.Add(reply.Id))
                throw new CampaignException("error.pack");
    }

    public Duelist Create(string name, EraGender gender, string deckId)
    {
        string normalized = DuelistName.Normalize(name) ?? throw new CampaignException("error.name");
        if (!Enum.IsDefined(gender)) throw new CampaignException("error.gender");
        if (deckId is null || !_deals.TryGetValue(deckId, out var deal))
            throw new CampaignException("error.deck");
        return new Duelist(Guid.NewGuid(), normalized, gender, deckId, deal.RivalDecks, 1, _startingDp, []);
    }

    public Duelist Visit(Duelist profile, string activityId)
    {
        if (activityId is null || !_changes.TryGetValue(activityId, out int delta))
            throw new CampaignException("error.activity");
        if (profile.CompletedToday.Contains(activityId)) throw new CampaignException("error.completed");
        return profile with
        {
            Dp = new Balance(profile.Dp, delta).Settle(),
            CompletedToday = [.. profile.CompletedToday, activityId],
            Discovered = profile.Discovered.Contains(activityId) ? profile.Discovered : [.. profile.Discovered, activityId]
        };
    }

    public Duelist SubmitReply(Duelist profile, string replyId)
    {
        if (profile.ReplyId.Length != 0 || !Unlocked(profile, replyId))
            throw new CampaignException("error.reply");
        return profile with { ReplyId = replyId };
    }

    public Duelist SetStoryDeck(Duelist profile, StoryDeck deck, DraftPool mounted)
    {
        if (StoryCards == null) throw new CampaignException("error.pack");
        if (StoryStock.Check(_deals[profile.DeckId].Cards[0], profile, deck, StoryCards, mounted) is { } problem)
            throw new CampaignException(problem);
        return profile with { StoryDeck = deck };
    }

    public Duelist RecordChallenge(Duelist profile, string challengeId, string session, ChallengeOutcome outcome,
        int turns, bool personal, bool local)
    {
        bool borrowedWon = profile.Challenge?.Won == true;
        bool personalWon = profile.Challenge?.PersonalWon == true;
        bool victory = outcome == ChallengeOutcome.Win;
        var record = new ChallengeRecord(challengeId, session, outcome, turns, borrowedWon || (!personal && victory))
        {
            Personal = personal,
            Local = local,
            PersonalWon = personalWon || (personal && victory)
        };
        if (_challenge == null || !ValidChallenge(record)) throw new CampaignException("error.intent");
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
        return p with { RivalDecks = deal.RivalDecks };
    }

    private bool ValidProgress(Duelist profile)
    {
        if (profile.Inventory == null || !DeckRetail.Valid(profile.Retail, profile.Day) ||
            profile.Retail.Lines.Any(line => !Boxes.HasRecipe(line.DeckId))) return false;
        if (!Shop.Valid(profile) || !Boxes.Valid(profile) || !Singles.Valid(profile) || !Display.Valid(profile)) return false;
        try { _ = profile.LooseCards(); }
        catch (CampaignException) { return false; }
        if (profile.StoryDeck is { } deck && (StoryCards == null ||
            StoryStock.Check(_deals[profile.DeckId].Cards[0], profile, deck, StoryCards) != null)) return false;
        if (profile.Challenge is { } record && !ValidChallenge(record)) return false;
        if (profile.Discovered is null || profile.CompletedToday is null || profile.ReplyId is null)
            return false;
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in profile.Discovered)
            if (id is null || !_changes.ContainsKey(id) || !known.Add(id))
                return false;
        // 每个当天活动必须是已发现的线索，且当天最多领取一次。
        foreach (string id in profile.CompletedToday)
            if (!known.Remove(id)) return false;
        return profile.ReplyId.Length == 0 || Unlocked(profile, profile.ReplyId);
    }

    private bool Unlocked(Duelist profile, string replyId) =>
        _replies.Contains(replyId) && profile.Discovered.Length == _changes.Count;
}
