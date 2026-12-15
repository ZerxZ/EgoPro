using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 仅在逐局确认之后冻结一个安装的卡库与脚本。调用者负责绑定草稿版本或席位阵容。
internal sealed class MatchScripts
{
    private CancellationTokenSource? _cancel;
    private Task<LocalDuelSource>? _pending;
    private LocalDuelSource? _prepared;
    private bool _ready;

    public void Cancel()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        _pending = null;
        _prepared = null;
        _ready = false;
    }

    public Map Handle(FreeDecks workshop, LocalCardMount? mount, string action, int index, int[] ids)
    {
        if (action == "trial_poll")
        {
            if (_pending is not { } job) return Error("error.stale");
            if (!job.IsCompleted) return Loading();
            _pending = null;
            if (!job.IsCompletedSuccessfully)
            {
                return Error(job.Exception?.GetBaseException() is LocalDuelScriptException
                    ? "trial.scripts" : "trial.mismatch");
            }
            _prepared = job.Result;
            _ready = true;
            return new Map { ["state"] = "ready" };
        }

        Cancel();
        var sources = mount?.Sources ?? [];
        static bool Desktop(string client) => client is "mdpro" or "ygopro" or "ygopro2";
        if (action == "trial_sources")
        {
            var rows = new Items();
            for (int i = 0; i < sources.Length && ids.Length > 0; i++)
            {
                var (client, path) = sources[i];
                if (!Desktop(client)) continue;
                rows.Add(new Map
                {
                    ["index"] = i, ["client"] = client, ["directory"] = path,
                    ["missing"] = ids.Count(id => !mount!.Series(i, id).HasValue),
                    ["series"] = ids.Count(id => mount!.Series(i, id) is { } value && value != workshop.LocalCard(id)!.Setcode)
                });
            }
            return new Map { ["sources"] = rows, ["count"] = ids.Length, ["story"] = workshop.Personal };
        }
        if (action != "trial_prepare") return Error("error.intent");
        if (ids.Length == 0)
        {
            _ready = true;
            return new Map { ["state"] = "ready" };
        }
        if ((uint)index >= (uint)sources.Length || !Desktop(sources[index].Client)) return Error("error.intent");
        var series = new Dictionary<int, long>();
        foreach (int id in ids)
        {
            if (mount!.Series(index, id) is not { } value) return Error("trial.mismatch");
            series.Add(id, value);
        }
        var selected = sources[index];
        var cards = workshop.LocalCards;
        _cancel = new();
        var token = _cancel.Token;
        _pending = Task.Run(() => LocalDuelSource.Load(selected.Client, selected.Path, cards, ids, token, series), token);
        return Loading();

        static Map Error(string key) => new() { ["error"] = key };
        static Map Loading() => new() { ["state"] = "loading" };
    }

    public bool TryTake(out LocalDuelSource? source)
    {
        source = _prepared;
        var ready = _ready;
        Cancel();
        return ready;
    }
}
