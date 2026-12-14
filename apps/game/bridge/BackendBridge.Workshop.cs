using EgoPro.Domain;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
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
                case "recipes": return WorkshopPresenter.Library(library, _desk.Story);
                case "favorite" or "search":
                    return library.Catalog.Edit(action, code, text) is { } problem ? Error(problem)
                        : WorkshopPresenter.AddPreferences(new Map(), library.Catalog);
                case "export": return new Map { ["ydk"] = draft.ExportYdk() };
                case "ydke": return new Map { ["ydk"] = draft.ExportYdke() };
                case "draw": return draft.CanPractice ? new Map { ["hand"] = library.Draw().ToArray() }
                        : Error("error.draft_size");
                default:
                    var error = library.Edit(revision, action, code, zone, text);
                    return error == null ? WorkshopPresenter.Snapshot(library) : Error(error);
            }
        }
        catch (CampaignException ex) { return Error(ex.Key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Error("error.io"); }

        static Map Error(string key) => new() { ["error"] = key };
    }
}
