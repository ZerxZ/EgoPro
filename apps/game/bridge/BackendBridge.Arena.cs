using EgoPro.Lobby;
using Items = Godot.Collections.Array;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private bool InArena(long revision) => _desk?.Area == Area.Arena && _desk.Revision == revision;

    public bool Watch(long revision, string[] people, string[] decks, bool open = false)
    {
        if (!InArena(revision)) return false;
        var seats = _desk!.Arena.Select(people, decks);
        if (seats.IsEmpty) return false;
        _arena?.Dispose();
        _arena = new ArenaFeed(_files!.Sources, _desk.Workshop.Playable, _matchClock);
        _arena.Start(seats, open);
        return true;
    }

    public Map ReadPublicFrame(long revision) =>
        !_matchClock.Suspended && InArena(revision) && _arena?.Read() is { } next
            ? ArenaPresenter.Show(next, _desk!.Story, _files!) : new();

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
        var view = new ScoutPresenter(_desk!.Story);
        foreach (var seat in _arena.Hands)
            result.Add(view.Show(seat, includeDecks ? _arena.Recipes[seat.Seat] : null));
        return result;
    }

    public Map WatchStatus(long revision) =>
        !_matchClock.Suspended && InArena(revision) && _arena?.Status is { } status ? ArenaPresenter.Status(status) : new();
}
