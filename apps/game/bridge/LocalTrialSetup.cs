using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

internal sealed class LocalTrialSetup
{
    private readonly MatchScripts _scripts = new();
    private DeckDraft? _draft;
    private long _revision;

    public void Cancel()
    {
        _scripts.Cancel();
        _draft = null;
    }

    public Map Handle(FrontDesk desk, LocalCardMount? mount, string action, int index)
    {
        var workshop = desk.Workshop;
        var draft = workshop.Current!;
        if (action == "trial_cancel") { Cancel(); return new(); }
        if (!draft.CanDraw || !draft.HasExternal ||
            workshop.Personal && (draft.Dirty || workshop.Stock is not { CanPlay: true }))
            return new() { ["error"] = "error.intent" };
        if (action == "trial_poll")
        {
            if (_draft != draft || _revision != draft.Revision) return new() { ["error"] = "error.stale" };
            return _scripts.Handle(workshop, mount, action, index, []);
        }
        _draft = draft;
        _revision = draft.Revision;
        int[] ids = [.. draft.Main.Concat(draft.Extra).Where(id => workshop.LocalCard(id) != null).Distinct()];
        return _scripts.Handle(workshop, mount, action, index, ids);
    }

    public LocalDuelSource? Take(FrontDesk desk)
    {
        if (desk.Area != Area.Workshop || _draft == null || _draft != desk.Workshop.Current ||
            _revision != _draft.Revision || !_scripts.TryTake(out var source)) throw new CampaignException("error.stale");
        _draft = null;
        return source;
    }
}
