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

    public CampaignRules(StoryPack pack)
    {
        if (string.IsNullOrWhiteSpace(pack.Id) || pack.StartingDp < 0 || pack.Activities is null || pack.Replies is null)
            throw new CampaignException("error.pack");
        _packId = pack.Id;
        _startingDp = pack.StartingDp;
        _deals = StarterDeal.Build(pack);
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
