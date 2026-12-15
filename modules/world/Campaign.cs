using EgoPro.Domain;
using EgoPro.Decks;
using EgoPro.Profiles;

namespace EgoPro.World;

/// <summary>一个本地世界会话。只有档案落盘成功时才替换当前决斗者。</summary>
public sealed class Campaign
{
    private readonly CampaignRules _rules;
    private readonly ProfileStore _store;
    private SavedProfile? _current;

    public Campaign(StoryPack pack, string directory, DraftPool? cards = null)
    {
        _rules = new CampaignRules(pack, cards);
        _store = new ProfileStore(directory, _rules.Capture, _rules.Validate);
    }

    public Duelist? Current => _current?.Snapshot();
    public DraftPool StoryCards => _rules.StoryCards ?? throw new CampaignException("error.pack");
    public Duelist[] List() => _store.List();
    public void Close() => _current = null;

    public Duelist Create(string name, EraGender gender, string deckId)
    {
        var duelist = _rules.Create(name, gender, deckId);
        return Select(_store.Write(duelist, previous: null));
    }

    public Duelist Resume(Guid id) => Select(_store.Read(id));

    public Duelist Visit(string activityId)
    {
        var before = RequireCurrent();
        return Select(_store.Write(_rules.Visit(before.Profile, activityId), before));
    }

    public Duelist SubmitReply(string replyId)
    {
        var before = RequireCurrent();
        return Select(_store.Write(_rules.SubmitReply(before.Profile, replyId), before));
    }

    public Duelist BuySealedBooster()
    {
        var before = RequireCurrent();
        return Select(_store.Write(_rules.Shop.BuySealed(before.Profile), before));
    }

    public Duelist OpenBooster(bool fromStock, Func<int, string> cardName)
    {
        var before = RequireCurrent();
        var next = _rules.Shop.Open(before.Profile, fromStock, cardName);
        if (!ReferenceEquals(_current, before)) throw new CampaignException("error.stale");
        return Select(_store.Write(next, before));
    }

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
        int turns, bool personal = false, bool local = false)
    {
        var before = RequireCurrent();
        if (before.Profile.Id != profileId) throw new CampaignException("error.stale");
        var next = _rules.RecordChallenge(before.Profile, challengeId, session, outcome, turns, personal, local);
        return Select(_store.Write(next, before));
    }

    public Duelist NextDay()
    {
        var before = RequireCurrent();
        var profile = before.Profile;
        if (profile.Day == int.MaxValue) throw new CampaignException("error.limit");
        var next = profile with { Day = checked(profile.Day + 1), CompletedToday = [] };
        return Select(_store.Write(next, before));
    }

    private SavedProfile RequireCurrent() => _current ?? throw new CampaignException("error.no_profile");

    private Duelist Select(SavedProfile saved)
    {
        _current = saved;
        return saved.Snapshot();
    }
}
