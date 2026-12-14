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
            var kind = card.Format is "spell" or "trap" ? card.Format : "monster";
            item["kind"] = kind;
            item["kind_text"] = run.Pack.Texts["workshop.stat_" + kind];
            item["sort_rank"] = result.Count;
            item["limit"] = card.Limit;
            item["extra"] = CardBook.IsExtra(card);
            item["related"] = CardCatalog.Related(card, run.Cards.All);
            result.Add(item);
        }
        return result;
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

    public static Map Snapshot(FreeDecks library)
    {
        var draft = library.Current!;
        var source = draft.Source;
        return new Map
        {
            ["revision"] = draft.Revision, ["name"] = source.Name, ["id"] = source.Id,
            ["local"] = library.IsLocal(source.Id),
            ["pickups"] = draft.Pickups.ToArray(),
            ["main"] = draft.Main.ToArray(), ["extra"] = draft.Extra.ToArray(), ["side"] = draft.Side.ToArray(),
            ["undo"] = draft.CanUndo, ["redo"] = draft.CanRedo, ["dirty"] = draft.Dirty, ["ready"] = draft.CanPractice
        };
    }
}
