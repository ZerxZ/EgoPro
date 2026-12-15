using EgoPro.Cards;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>后台仅解析文件。只有当前页面持有效票据轮询时，才在主线程把完整结果交给工坊。</summary>
internal sealed class LocalCardMount
{
    private const int PageSize = 12;
    private CancellationTokenSource? _cancel;
    private Task<IReadOnlyList<CardData>>? _pending;
    private LocalCardSearch? _index;
    private readonly WorkshopArtQueue _art = new();
    private string _path = "";
    private bool _failed;
    private int _skipped;

    public void Cancel()
    {
        _art.Cancel();
        if (_pending == null) return;
        _cancel!.Cancel();
        _cancel.Dispose();
        _cancel = null;
        _pending = null;
        _path = "";
    }

    public void Close()
    {
        Cancel();
        _art.Close();
    }

    public Map PollArt(FreeDecks decks, int[] keys) =>
        _index == null || keys.Length > 128 ? new() : _art.Poll(decks, _path, keys);

    public Map Request(FrontDesk desk, string action, int code, string zone, string text)
    {
        var library = desk.Workshop;
        switch (action)
        {
            case "local_mount" when _index == null && _pending == null:
                _path = text;
                _failed = false;
                _cancel = new();
                var token = _cancel.Token;
                _pending = Task.Run(() => Read(text, token), token);
                break;
            case "local_cancel":
                Cancel();
                _failed = false;
                break;
            case "local_card" when library.LocalCard(code) is { } card:
                return WorkshopPresenter.Local(desk, card);
            case "local_search" when _index != null:
                var matches = _index.Find(zone, text);
                var pages = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
                var page = Math.Clamp(code, 0, pages - 1);
                var rows = new Items();
                for (int i = page * PageSize; i < Math.Min((page + 1) * PageSize, matches.Count); i++)
                    rows.Add(WorkshopPresenter.Local(desk, matches[i]));
                return new Map { ["total"] = matches.Count, ["pages"] = pages, ["page"] = page, ["cards"] = rows };
            case "local_state": break;
            default: return new Map { ["error"] = "error.stale" };
        }
        bool mounted = false;
        if (action == "local_state" && _pending is { IsCompleted: true } job)
        {
            if (job.IsFaulted) _ = job.Exception;
            var cards = job.IsCompletedSuccessfully ? job.Result : [];
            _pending = null;
            _cancel!.Dispose();
            _cancel = null;
            try
            {
                library.MountLocal(cards);
                _skipped = cards.Count - library.LocalCards.Count;
                _index = new(library.LocalCards);
                mounted = true;
            }
            catch (InvalidDataException) { _failed = true; _path = ""; }
        }
        var status = new Map
        {
            ["state"] = _index != null ? "ready" : _pending != null ? "loading" : _failed ? "error" : "empty",
            ["total"] = library.LocalCards.Count, ["skipped"] = _skipped
        };
        if (mounted) status["draft"] = WorkshopPresenter.Snapshot(library);
        return status;
    }

    private static IReadOnlyList<CardData> Read(string path, CancellationToken token)
    {
        try { return LocalCardDatabase.Load(path, token); }
        catch (Exception ex) when (ex is InvalidDataException or OperationCanceledException) { return []; }
    }
}
