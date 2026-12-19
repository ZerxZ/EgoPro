using EgoPro.Domain;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    public Map ReadLibrary(long page, string action, int code, string zone, string text)
    {
        if (_desk is not { Area: Area.Loadout } || _desk.Revision != page || _files == null || _localCards == null)
            return new() { ["error"] = "error.stale" };
        if (action is "local_sources" or "local_state" or "local_cancel" or "local_card" ||
            action == "local_search" && zone is "" or "monster" or "spell" or "trap" or "all")
            return _localCards.Request(_desk, action, code, zone, text);
        if (action != "list") return new() { ["error"] = "error.intent" };
        if (_localCards.Loading)
        {
            var status = _localCards.Request(_desk, "local_state", 0, "", "");
            if (_localCards.Loading) return new() { ["loading"] = true };
            if (status.ContainsKey("error")) return status;
        }
        return _loadout.Poll(_desk, _files, _localCards);
    }

    public Map ReadLibraryCover(long page, int code)
    {
        if (_desk is not { Area: Area.Loadout or Area.Duel } || _desk.Revision != page) return new();
        return LibraryCover(code);
    }

    private Map LibraryCover(int code)
    {
        if (_desk == null) return new();
        if (_desk.Story.Cards.Contains(code)) return CardPreview.Show(_desk.Story, code);
        return _desk.Workshop.LocalCard(code) is { } card ? CardPreview.Show(_desk.Story, card, true) : new();
    }

    public Map ReadStoryCatalog(long page)
    {
        if (_desk is not { Area: Area.Story or Area.Loadout } || _desk.Revision != page || _files == null ||
            _localCards is not { Loading: true }) return new();
        var result = _localCards.Request(_desk, "local_state", 0, "", "");
        if (_localCards.Loading) return new() { ["loading_cards"] = true };
        if (_desk.Area == Area.Story && (result.ContainsKey("error") || _desk.Workshop.LocalCards.Count == 0)) return new();
        return LobbyPresenter.Build(_desk, _files);
    }

    public Map ReadWorkshopArt(long page, int[] keys) =>
        _desk != null && (_desk.Area is Area.Workshop or Area.Loadout ||
            _desk.Area == Area.Duel && (_desk.LocalTrial || FreeDuel) || _desk.Area == Area.Story && _desk.Story.Screen is
                EgoPro.Journey.Page.City or EgoPro.Journey.Page.Replay or EgoPro.Journey.Page.Practice or EgoPro.Journey.Page.Challenge)
            && _desk.Revision == page && _localCards != null
            ? _localCards.PollArt(_desk.Workshop, keys) : new();

    public Map EditDraft(long page, long revision, string action, int code, string zone, string text)
    {
        if (_desk?.Area != Area.Workshop || _desk.Revision != page ||
            _desk.Workshop.Current is not { } draft || draft.Revision != revision)
            return Error("error.stale");
        var library = _desk.Workshop;
        if (library.Personal && action is "limits" or "limit_select" or "limit_import")
            return Error("error.intent");
        try
        {
            switch (action)
            {
                case "local_card" when library.Personal && draft.MissingCard(code) is { } missing:
                    return WorkshopPresenter.Missing(_desk, missing);
                case "local_start" when _localCards == null: return new Map { ["state"] = "unsupported" };
                case "local_state" or "local_start" or "local_sources" or "local_cancel" or "local_search" or "local_card":
                    return _localCards?.Request(_desk, action, code, zone, text) ?? Error("error.stale");
                case "trial_sources" or "trial_prepare" or "trial_poll" or "trial_cancel":
                    return _trialSetup.Handle(_desk, _localCards, action, code);
                case "decks_start" or "decks_poll" or "decks_open" or "decks_cancel":
                    return _localCards == null || Godot.OS.GetName() == "Android" ? Error("error.local_decks") :
                        _localRecipes.Handle(library, _localCards, action, code, text);
                case "recipes": return WorkshopPresenter.Library(library, _files!);
                case "stock" when library.Stock is { } stock:
                    return new Map { ["available"] = stock.AvailableFor(draft) };
                case "related":
                    var cards = _desk.Story.Cards;
                    if (!cards.Contains(code) || (library.Personal && cards[code].AddonId != null)) return Error("error.draft_card");
                    var related = library.Relations.Related(cards[code]);
                    return new Map { ["ids"] = library.Personal ? related.Where(id => cards.Contains(id) && cards[id].AddonId == null).ToArray() : related };
                case "limits" or "limit_select" or "limit_import":
                    if (action != "limits" && library.Edit(revision, action, code, zone, text) is { } issue)
                        return Error(issue);
                    return WorkshopPresenter.Limits(library, _desk.Story.Pack.Texts["workshop.rules_base"], action != "limits");
                case "favorite" or "search":
                    return library.Catalog.Edit(action, code, text) is { } problem ? Error(problem)
                        : WorkshopPresenter.AddPreferences(new Map(), library.Catalog);
                case "export": return new Map { ["ydk"] = draft.ExportYdk() };
                case "ydke": return new Map { ["ydk"] = draft.ExportYdke() };
                case "draw" when draft.Violations > 0: return Error("error.rules_conflict");
                case "draw": return draft.CanDraw ? new Map { ["hand"] = library.Draw().ToArray() }
                        : Error("error.draft_size");
                default:
                    var error = library.Edit(revision, action, code, zone, text, out var line);
                    if (error == null) return WorkshopPresenter.Snapshot(library, action is "open" or "new");
                    var rejection = Error(error);
                    if (line > 0) rejection["line"] = line;
                    return rejection;
            }
        }
        catch (CampaignException ex) { return Error(ex.Key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Error("error.io"); }

        static Map Error(string key) => new() { ["error"] = key };
    }
}
