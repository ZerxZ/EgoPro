using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private bool InArena(long revision) => _desk?.Area == Area.Arena && _desk.Revision == revision;

    public bool Watch(long revision, string[] people, string[] decks)
    {
        if (!InArena(revision)) return false;
        var seats = _desk!.Arena.Select(people, decks);
        if (seats.IsEmpty) return false;
        _arena?.Dispose();
        _arena = new ArenaFeed(_files!.Sources, _desk.Workshop.Playable);
        _arena.Start(seats);
        return true;
    }

    public Map ReadPublicFrame(long revision) =>
        InArena(revision) && _arena?.Read() is { } next
            ? ArenaPresenter.Show(next, _desk!.Story, _files!) : new();

    public Map WatchStatus(long revision) =>
        InArena(revision) && _arena?.Status is { } status ? ArenaPresenter.Status(status) : new();
}
