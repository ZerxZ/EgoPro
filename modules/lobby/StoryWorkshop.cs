using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Journey;

namespace EgoPro.Lobby;

/// <summary>各角色独立的撤销历史，只有已挂载且复核过的卡可用于存盘与出战。</summary>
internal sealed class StoryWorkshop
{
    private sealed record Session(DeckDraft Draft, DraftPool Pool);
    private readonly Dictionary<Guid, Session> _sessions = [];
    private DraftPool _verified;

    public StoryWorkshop(DraftPool pool) => _verified = pool;

    public bool Dirty => _sessions.Values.Any(s => s.Draft.Dirty);
    public DeckDraft? DraftFor(Guid player) => _sessions.GetValueOrDefault(player)?.Draft;

    public bool Owns(Guid player, DeckDraft draft) => _sessions.GetValueOrDefault(player)?.Draft == draft;

    public DeckDraft Open(Guid player, StreetTable table)
    {
        if (_sessions.TryGetValue(player, out var current)) return current.Draft;
        // 冷启动时外库可能还在后台读取，不能因为缺少卡文而清空玩家已存的三个分区。
        var draft = table.EditPersonal();
        var (next, apply) = Prepare(_verified, new Session(draft, table.PersonalPool));
        apply();
        _sessions.Add(player, next);
        return draft;
    }

    private static (Session Next, Action Apply) Prepare(DraftPool verified, Session current)
    {
        (Session, Action) Bind(DraftPool pool) => (current with { Pool = pool },
            DeckDraft.PreparePoolChange([current.Draft], current.Pool, pool));

        try { return Bind(verified.WithMissingFrom(current.Pool)); }
        catch (InvalidOperationException) when (current.Pool.HasPlaceholders)
        {
            // 真实卡名补齐后才发现同名超限时，只保留此角色的旧占位。已经在用的真卡仍须完整校验。
            return Bind(verified.WithMissingFrom(current.Pool, keepPlaceholders: true));
        }
    }

    public Action PrepareMount(DraftPool verified)
    {
        var pending = new List<Action>();
        foreach (var (player, session) in _sessions)
        {
            var (next, apply) = Prepare(verified, session);
            pending.Add(() =>
            {
                apply();
                _sessions[player] = next;
            });
        }
        return () =>
        {
            foreach (var apply in pending) apply();
            _verified = verified;
        };
    }

    public void Save(StreetTable table, DeckDraft draft)
    {
        if (draft.Unavailable > 0) throw new CampaignException("error.external_export");
        table.SavePersonal(draft, _verified);
    }

    public void Start(StreetTable table) => table.StartPersonal(_verified);
}
