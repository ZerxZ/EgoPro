using EgoPro.Cards;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>工坊只提交当前编辑票据对应的完整导入结果。配置和卡库替换前始终保留旧索引。</summary>
internal sealed class LocalCardMount(string directory, bool android)
{
    private const int PageSize = 12;
    private readonly LocalSourceOrder _order = new(directory, android);
    private readonly WorkshopArtQueue _art = new(android);
    private CancellationTokenSource? _cancel;
    private Task<LocalCardCollection>? _pending;
    private LocalCardSearch? _index;
    private LocalCardCollection? _catalog;
    private string _client = "";
    private int _skipped;
    private bool _attempted;
    private bool _deferred;

    public void Cancel()
    {
        _order.Discard();
        _art.Cancel();
        StopReading();
    }

    private void StopReading()
    {
        _cancel?.Cancel();
        _cancel?.Dispose();
        _cancel = null;
        _pending = null;
    }

    public void Close()
    {
        Cancel();
        _art.Close();
    }

    public Map PollArt(FreeDecks decks, int[] keys) =>
        _catalog == null || keys.Length > 128 ? new() : _art.Poll(decks, _catalog, keys);

    public Map Request(FrontDesk desk, string action, int code, string zone, string text)
    {
        var library = desk.Workshop;
        switch (action)
        {
            case "local_start":
                if (_order.FirstVisit)
                {
                    _order.Read();
                    _order.FirstVisit = false;
                    if (!_order.Configured) return new() { ["state"] = "setup" };
                }
                if (!_attempted && _order.Configured && _pending == null && _order.Active().Length > 0)
                    return Start();
                break;
            case "local_sources":
                if (zone == "stop") { StopReading(); return _order.View(); }
                if (_pending != null) return new() { ["error"] = "error.stale" };
                if (zone == "apply" && _order.Editing) return Start();
                var view = _order.Edit(zone, code, text);
                view["deferred"] = _deferred;
                return view;
            case "local_cancel": StopReading(); _order.Discard(); break;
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
            case "local_state" when _pending is { IsCompleted: true } job:
                _pending = null;
                _cancel!.Dispose();
                _cancel = null;
                _attempted = true;
                if (!job.IsCompletedSuccessfully)
                {
                    _ = job.Exception;
                    return _order.View("workshop.local_invalid");
                }
                return Commit(desk, job.Result);
            case "local_state": break;
            default: return new Map { ["error"] = "error.stale" };
        }
        return Status(library);
    }

    private Map Start()
    {
        var sources = _order.Active().Select(s => (s.Client, s.Path)).ToArray();
        if (android && sources.Any(s => s.Path.Length == 0))
            return _order.View("workshop.sources_authorize");
        _cancel = new();
        var token = _cancel.Token;
        _pending = Task.Run(() => LocalCardCollection.Load(sources, token,
            android ? AndroidCardStorage.ReadDatabase : null), token);
        return new() { ["state"] = "loading" };
    }

    private Map Commit(FrontDesk desk, LocalCardCollection catalog)
    {
        var library = desk.Workshop;
        _order.Record(catalog);
        if (catalog.Reports.Count > 0 && !catalog.Cards.Any(card => !desk.Story.Cards.Contains(card.Id)))
            return _order.View("workshop.local_invalid");
        var clients = _order.Active();
        var active = clients.Where((_, i) => catalog.Reports[i].Status == "ok").ToArray();
        try
        {
            _order.Save();
            library.ReplaceLocal(catalog.Cards);
        }
        catch (InvalidOperationException)
        {
            // 现有牌组或历史仍引用旧卡，此时不能只换画像或卡文。
            _deferred = true;
            return Status(library);
        }
        catch (InvalidDataException) { return _order.View("workshop.local_invalid"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return _order.View("error.io");
        }
        _art.Reset();
        _deferred = false;
        _skipped = catalog.Cards.Count - library.LocalCards.Count;
        _index = library.LocalCards.Count == 0 ? null : new(library.LocalCards);
        _catalog = _index == null ? null : catalog;
        _client = active.Length == 1 && active[0].Client != "" ? active[0].Client : "file";
        var status = Status(library);
        status["draft"] = WorkshopPresenter.Snapshot(library);
        return status;
    }

    private Map Status(FreeDecks library) => new()
    {
        ["state"] = _pending != null ? "loading" : _index != null ? "ready" : "empty",
        ["total"] = library.LocalCards.Count, ["skipped"] = _skipped, ["client"] = _client,
        ["issues"] = _order.Issues, ["deferred"] = _deferred
    };
}
