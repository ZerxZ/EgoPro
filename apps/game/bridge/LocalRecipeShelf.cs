using EgoPro.Cards;
using EgoPro.Duel;
using EgoPro.Lobby;
using EgoPro.Profiles;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 文件和原文只留在宿主。界面用当前目录内的序号打开，不提交文件名或卡表。
internal sealed class LocalRecipeShelf
{
    private CancellationTokenSource? _cancel;
    private Task<IReadOnlyList<LocalDeckEntry>>? _task;
    private IReadOnlyList<LocalDeckEntry> _entries = [];
    private IReadOnlyList<CardData>? _pool;
    private long _revision;

    public void Cancel()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        _task = null;
        _entries = [];
        _pool = null;
    }

    public Map Handle(FreeDecks library, LocalCardMount mount, string action, int index, string path)
    {
        var current = library.Current!;
        if (action == "decks_cancel") { Cancel(); return new(); }
        if (action == "decks_start")
        {
            Cancel();
            if (library.LocalCards.Count == 0 || path.Length > 4096) return Error("error.local_decks");
            var cards = _pool = library.LocalCards;
            _revision = current.Revision;
            var sources = mount.Sources;
            _cancel = new();
            var token = _cancel.Token;
            _task = Task.Run(() => path.Length == 0 ? LocalDeckLibrary.Load(sources, cards, token)
                : LocalDeckLibrary.LoadMaster(path, cards, token), token);
            return new Map { ["state"] = "loading" };
        }
        if (_pool != library.LocalCards || current.Revision != _revision) return Error("error.stale");
        if (action == "decks_poll" && _task is { } task)
        {
            if (!task.IsCompleted) return new Map { ["state"] = "loading" };
            _task = null;
            if (!task.IsCompletedSuccessfully)
            {
                _ = task.Exception;
                return Error("error.local_decks");
            }
            _entries = task.Result;
            var rows = new Items();
            foreach (var item in _entries)
                rows.Add(new Map
                {
                    ["index"] = rows.Count, ["name"] = item.Title, ["client"] = item.Client,
                    ["main"] = item.Main, ["extra"] = item.Extra, ["side"] = item.Side,
                    ["error"] = item.Error, ["missing"] = item.Missing, ["cover_ids"] = item.CoverIds
                });
            return new Map { ["state"] = "ready", ["entries"] = rows };
        }
        if (action != "decks_open" || (uint)index >= (uint)_entries.Count) return Error("error.stale");
        var entry = _entries[index];
        if (entry.Error.Length > 0) return Error("error.local_decks");
        if (library.OpenImported(_revision, DraftTitle(entry, index), entry.Ydk) is { } issue) return Error(issue);
        Cancel();
        return WorkshopPresenter.Snapshot(library);

        static Map Error(string key) => new() { ["error"] = key };
    }

    internal static string DraftTitle(LocalDeckEntry entry, int index)
    {
        var title = new string(entry.Title.Where(c => !char.IsControl(c) && !"<>:\"/\\|?*".Contains(c)).Take(36).ToArray())
            .Trim().TrimEnd('.').TrimEnd();
        if (title.Length > 0 && char.IsHighSurrogate(title[^1])) title = title[..^1];
        return RecipeFiles.ValidName(title) ? title : $"{entry.Client} {index + 1}";
    }
}
