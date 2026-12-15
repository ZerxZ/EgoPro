using EgoPro.Domain;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    public Map ReadWorkshopArt(long page, int[] keys) =>
        _desk?.Area == Area.Workshop && _desk.Revision == page && _localCards != null
            ? _localCards.PollArt(_desk.Workshop, keys) : new();

    public Map EditDraft(long page, long revision, string action, int code, string zone, string text)
    {
        if (_desk?.Area != Area.Workshop || _desk.Revision != page ||
            _desk.Workshop.Current is not { } draft || draft.Revision != revision)
            return Error("error.stale");
        var library = _desk.Workshop;
        try
        {
            switch (action)
            {
                case "local_start" when _localCards == null: return new Map { ["state"] = "unsupported" };
                case "local_state" or "local_start" or "local_sources" or "local_cancel" or "local_search" or "local_card":
                    return _localCards?.Request(_desk, action, code, zone, text) ?? Error("error.stale");
                case "recipes": return WorkshopPresenter.Library(library, _desk.Story);
                case "related":
                    var cards = _desk.Story.Cards;
                    return cards.Contains(code) ? new Map { ["ids"] = library.Relations.Related(cards[code]) }
                        : Error("error.draft_card");
                case "limits" or "limit_select" or "limit_import":
                    if (action != "limits" && library.Edit(revision, action, code, zone, text) is { } issue)
                        return Error(issue);
                    return WorkshopPresenter.Limits(library, _desk.Story.Pack.Texts["workshop.rules_base"], action != "limits");
                case "favorite" or "search":
                    return library.Catalog.Edit(action, code, text) is { } problem ? Error(problem)
                        : WorkshopPresenter.AddPreferences(new Map(), library.Catalog);
                case "export": return new Map { ["ydk"] = draft.ExportYdk() };
                case "ydke": return new Map { ["ydk"] = draft.ExportYdke() };
                case "draw" when draft.HasExternal: return Error("error.external_export");
                case "draw" when draft.Violations > 0: return Error("error.rules_conflict");
                case "draw": return draft.CanPractice ? new Map { ["hand"] = library.Draw().ToArray() }
                        : Error("error.draft_size");
                default:
                    var error = library.Edit(revision, action, code, zone, text);
                    return error == null ? WorkshopPresenter.Snapshot(library, action is "open" or "new") : Error(error);
            }
        }
        catch (CampaignException ex) { return Error(ex.Key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Error("error.io"); }

        static Map Error(string key) => new() { ["error"] = key };
    }
}
