using EgoPro.Cards;
using EgoPro.Journey;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class WorkshopPresenter
{
    public static Items Pool(Prologue run)
    {
        var result = new Items();
        foreach (var card in CardCatalog.InDeckOrder(run.Cards.All))
        {
            var item = CardPreview.Show(run, card.Id);
            Describe(item, run, card);
            item["sort_rank"] = result.Count;
            result.Add(item);
        }
        return result;
    }

    private static void Describe(Map item, Prologue run, CardData card)
    {
        var kind = card.Format is "spell" or "trap" ? card.Format : "monster";
        item["kind"] = kind;
        item["kind_text"] = run.Pack.Texts["workshop.stat_" + kind];
        item["limit"] = card.Limit;
        item["extra"] = CardBook.IsExtra(card);
    }

    internal static Map Local(FrontDesk desk, CardData card)
    {
        var draft = desk.Workshop.Current!;
        var view = CardPreview.Show(desk.Story, card, true);
        Describe(view, desk.Story, card);
        view["external"] = true;
        view["placeholder"] = PackFiles.Root + "art/scenes/tide_slate.png";
        view["limit"] = draft.EffectiveLimits.GetValueOrDefault(card.Id, card.Limit);
        view["base_limit"] = card.Limit;
        view["copies"] = draft.Main.Concat(draft.Extra).Concat(draft.Side).Count(id => id == card.Id);
        view["add_error"] = draft.CheckAddition(card.Id, false) ?? "";
        view["side_error"] = draft.CheckAddition(card.Id, true) ?? "";
        return view;
    }

    public static Map AddPreferences(Map view, CatalogPreferences catalog)
    {
        view["favorites"] = catalog.Favorites;
        view["searches"] = catalog.Searches;
        return view;
    }

    public static Map Library(FreeDecks library, Prologue run)
    {
        var entries = new Items();
        foreach (var entry in library.Recipes.OrderByDescending(r => r.Local))
        {
            var deck = entry.Deck;
            entries.Add(new Map
            {
                ["id"] = deck.Id, ["name"] = deck.Name, ["local"] = entry.Local,
                ["main"] = deck.Main.Length, ["extra"] = deck.Extra.Length, ["side"] = entry.Side.Length,
                ["ready"] = entry.Playable, ["dirty"] = library.HasChanges(deck.Id),
                ["covers"] = entry.Pickups.Select(code => Presenter.CardArt(run.Cards,code)).ToArray(),
                ["art"] = deck.Cover == 0 ? "" : Presenter.CardArt(run.Cards, deck.Cover)
            });
        }
        return new Map { ["entries"] = entries, ["unavailable"] = library.Unavailable,
            ["blank_dirty"] = library.HasChanges("blank") };
    }

    public static Map Limits(FreeDecks library, string baseTitle, bool changed)
    {
        var draft = library.Current!;
        var rows = new Items();
        foreach (var row in draft.ReadLimits())
        {
            var item = new Map { ["id"] = row.Id, ["limit"] = row.Limit, ["copies"] = row.Copies };
            if (library.LocalCard(row.Id) is { } local) item["name"] = local.Name;
            rows.Add(item);
        }
        var tables = library.Tables;
        var result = new Map
        {
            ["tables"] = tables.Names.Prepend(baseTitle).ToArray(), ["selected"] = tables.IndexOf(draft),
            ["whitelist"] = draft.Table?.Whitelist == true, ["rows"] = rows, ["file_error"] = tables.FileError
        };
        if (changed) result["draft"] = Snapshot(library);
        return result;
    }

    public static Map Snapshot(FreeDecks library, bool includeLimits = true)
    {
        var draft = library.Current!;
        var source = draft.Source;
        var view = new Map
        {
            ["revision"] = draft.Revision, ["name"] = source.Name, ["id"] = source.Id,
            ["local"] = library.IsLocal(source.Id), ["external"] = draft.HasExternal,
            ["mounted"] = library.LocalCards.Count > 0,
            ["table"] = draft.Table?.Name ?? "", ["violations"] = draft.Violations,
            ["blocked"] = draft.BlockedCards,
            ["pickups"] = draft.Pickups.ToArray(),
            ["main"] = draft.Main.ToArray(), ["extra"] = draft.Extra.ToArray(), ["side"] = draft.Side.ToArray(),
            ["undo"] = draft.CanUndo, ["redo"] = draft.CanRedo, ["dirty"] = draft.Dirty, ["ready"] = draft.CanPractice
        };
        if (includeLimits)
        {
            var limits = new Map();
            // 白名单可能覆盖几万张外部卡。仅下发包内限制，外部卡按需查当前限额。
            foreach (var (id, cap) in draft.EffectiveLimits)
                if (library.LocalCard(id) == null) limits[id] = cap;
            view["limits"] = limits;
        }
        return view;
    }
}
