using EgoPro.Lobby;
using EgoPro.Duel;
using Items = Godot.Collections.Array;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private readonly YgoPro2Watch _watchSource = new();
    private bool InArena(long revision) => _desk?.Area == Area.Arena && _desk.Revision == revision;

    public Map WatchCatalog(long revision, string action, string path)
    {
        if (!InArena(revision)) return new() { ["error"] = "error.stale" };
        if (action is "load" or "clear")
        {
            _freePlay.Cancel();
            _arena?.Dispose();
            _arena = null;
        }
        return _watchSource.Request(action, path);
    }

    public Map ReadWatchArt(long revision, int[] keys)
    {
        if (!InArena(revision)) return new();
        if (_watchSource.Selected) return _watchSource.PollArt(keys);
        return _localCards?.PollArt(_desk!.Workshop, keys) ?? new();
    }

    public Map ReadWatchCover(long revision, int code)
    {
        if (!InArena(revision)) return new();
        if (_watchSource.Selected)
            return _watchSource.Cover(code) is { } card ? CardPreview.Show(_desk!.Story, card, true) : new();
        return LibraryCover(code);
    }

    public Map ConfirmWatch(long page, string[] lineup, bool open, string action, int index) =>
        InArena(page) && !_watchSource.Selected && _localCards != null
            ? _freePlay.Confirm(_desk!.Workshop, _localCards, lineup, open ? 1 : 0, action, index)
            : new() { ["error"] = "error.stale" };

    public bool Watch(long revision, string[] people, string[] decks, bool open = false, string confirmedDirectory = "")
    {
        if (!InArena(revision)) return false;
        var catalog = _watchSource.Current;
        if (_watchSource.Selected && catalog == null || confirmedDirectory != (catalog?.Root ?? "")) return false;
        LocalDuelSource? source = null;
        var choices = catalog?.Decks ?? _desk!.Workshop.Playable;
        if (catalog == null && YgoPro2Watch.Desktop)
        {
            if (!_freePlay.TryTake(_desk!.Workshop, decks, open ? 1 : 0, out var selected, out source)) return false;
            choices = selected;
        }
        var seats = _desk!.Arena.Select(people, decks, choices);
        if (seats.IsEmpty) return false;
        _arena?.Dispose();
        _arena = catalog == null ? new ArenaFeed(_files!.Sources, choices.ToArray(), _matchClock, source)
            : new ArenaFeed(catalog, seats, _matchClock);
        _arena.Start(seats, open);
        return true;
    }

    public Map ReadPublicFrame(long revision) =>
        !_matchClock.Suspended && InArena(revision) && _arena?.Read() is { } next
            ? ArenaPresenter.Show(next, _desk!.Story, _files!, _arena.Source, _arena.Mixed) : new();

    public Map ReadWatchFrame(long revision)
    {
        var frame = ReadPublicFrame(revision);
        if (frame.Count != 0 && _arena is { Hands.IsEmpty: false }) frame["hands"] = Scout(false);
        return frame;
    }

    public Items ReadScout(long revision) => InArena(revision) ? Scout(true) : new();

    private Items Scout(bool includeDecks)
    {
        var result = new Items();
        if (_arena == null || _arena.Recipes.Length == 0) return result;
        var view = new ScoutPresenter(_desk!.Story, _arena.Source, _arena.Mixed);
        foreach (var seat in _arena.Hands)
            result.Add(view.Show(seat, includeDecks ? _arena.Recipes[seat.Seat] : null));
        return result;
    }

    public Map WatchStatus(long revision) =>
        !_matchClock.Suspended && InArena(revision) && _arena?.Status is { } status ? ArenaPresenter.Status(status) : new();
}
