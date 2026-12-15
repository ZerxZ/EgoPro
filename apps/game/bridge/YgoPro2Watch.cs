using EgoPro.Duel;
using EgoPro.Lobby;
using EgoPro.Profiles;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>本页的单一来源。目录读取与脚本执行分开，换目录或退回大厅即失效。</summary>
internal sealed class YgoPro2Watch
{
    private CancellationTokenSource? _stop;
    private Task<YgoPro2Decks>? _pending;
    private readonly WorkshopArtQueue _art = new(false);
    private readonly HashSet<int> _covers = [];
    public YgoPro2Decks? Current { get; private set; }
    public bool Selected { get; private set; }
    public static bool Desktop => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ||
        OperatingSystem.IsLinux() && !OperatingSystem.IsAndroid();

    public static string Suggested(string profiles)
    {
        if (!Desktop) return "";
        var configured = LocalSourcePreferences.Read(profiles)?.FirstOrDefault(s => s.Client == "ygopro2" && s.Enabled);
        if (configured is { Path.Length: > 0 }) return configured.Path;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YGOPro2");
    }

    public Map Request(string action, string path)
    {
        if (action == "clear") { Clear(); return new(); }
        if (action == "load")
        {
            Clear();
            Selected = true;
            if (!Desktop || path.Length > 4096) return Error("arena.local_invalid");
            _stop = new();
            var token = _stop.Token;
            _pending = Task.Run(() => YgoPro2Decks.Load(path, token), token);
        }
        else if (action != "poll") return Error("error.stale");
        if (_pending is not { } job) return Error("error.stale");
        if (!job.IsCompleted) return new() { ["state"] = "loading" };
        _pending = null;
        _stop!.Dispose();
        _stop = null;
        if (!job.IsCompletedSuccessfully)
        {
            _ = job.Exception;
            return Error("arena.local_invalid");
        }
        if (job.Result.Decks.Count == 0) return Error("arena.local_empty");
        Current = job.Result;
        var entries = new Items();
        foreach (var deck in Current.Decks)
        {
            var covers = new RecipeEntry(deck, [], false, []).CoverIds;
            _covers.UnionWith(covers);
            entries.Add(new Map
            {
                ["id"] = deck.Id, ["name"] = deck.Name, ["source"] = "ygopro2", ["bot"] = deck.Tag.Length != 0,
                ["index"] = entries.Count, ["external"] = true,
                ["tag"] = deck.Tag.Length == 0 ? "YGOPro2 · deck" : "YGOPro2 · WindBot",
                ["badge"] = deck.Tag.Length == 0 ? "YGOPro2" : "WindBot", ["cover_ids"] = covers,
                ["main_count"] = deck.Main.Length, ["extra_count"] = deck.Extra.Length,
                ["art"] = "", ["description"] = "", ["accent"] = deck.Accent
            });
        }
        return new() { ["state"] = "ready", ["decks"] = entries, ["directory"] = Current.Root,
            ["skipped"] = Current.Skipped };

        static Map Error(string key) => new() { ["error"] = key };
    }

    public Map PollArt(int[] keys) => Current != null && keys.Length <= 128
        ? _art.Poll(Current.Card, Current.Catalog, keys) : new();

    public EgoPro.Cards.CardData? Cover(int id) => _covers.Contains(id) ? Current?.Card(id) : null;

    public void Clear()
    {
        if (_pending is { } job && _stop is { } stop)
        {
            stop.Cancel();
            _ = job.ContinueWith(done =>
            {
                _ = done.Exception;
                stop.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        _pending = null;
        _stop = null;
        Selected = false;
        Current = null;
        _covers.Clear();
        _art.Reset();
    }

    public void Close()
    {
        Clear();
        _art.Close();
    }
}
