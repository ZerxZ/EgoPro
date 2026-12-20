using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private readonly FreePlaySetup _freePlay = new();
    private LocalDuelSource? _freeSource;
    private bool FreeDuel => _desk is { Area: Area.Duel, FamilyPractice: null, Borrowed: null, TrialDeck: null, LocalTrial: false };

    public Map FreeCatalog(long page)
    {
        if (_files == null || _seat != null || _arena != null ||
            !(InDuel(page) && FreeDuel || InArena(page) && !_watchSource.Selected)) return new();
        if (_localCards == null || !YgoPro2Watch.Desktop) return _freePlay.Build(_desk!, _files, []);
        var catalog = _localCards.Request(_desk!, "local_state", 0, "", "");
        if (_localCards.Loading) return new() { ["loading"] = true };
        var state = _loadout.ReadFiles(_desk!, _localCards);
        if (state.ContainsKey("loading")) return state;
        var result = _freePlay.Build(_desk!, _files, _loadout.Entries);
        if (catalog.ContainsKey("error") || catalog.TryGetValue("issues", out var issues) && issues.AsInt32() > 0)
            result["issue"] = "library.source_error";
        else if (state.ContainsKey("issue")) result["issue"] = state["issue"];
        return result;
    }

    public Map ConfirmFreePlay(long page, string[] lineup, int mode, string action, int index) =>
        InDuel(page) && FreeDuel && _localCards != null
            ? _freePlay.Confirm(_desk!.Workshop, _localCards, lineup, mode, action, index)
            : new() { ["error"] = "error.stale" };

    public bool StartFreePlay(long page, string[] lineup, int mode)
    {
        if (!InDuel(page) || !FreeDuel || _files == null ||
            !_freePlay.TryTake(_desk!.Workshop, lineup, mode, out var decks, out var source)) return false;
        StopDuel();
        _freeSource = source;
        var partner = lineup.Length == 4 ? (PartnerMode)mode : PartnerMode.Independent;
        _seat = new PlayerFeed(_files.Sources, decks, lineup, partner, _matchClock, freeSource: source);
        return true;
    }
}
