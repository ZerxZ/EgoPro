using EgoPro.Cards;
using EgoPro.Journey;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class WorkshopPresenter
{
    public static Items Pool(Prologue run, bool personal)
    {
        var result = new Items();
        var sources = personal ? run.Sources(run.Current!).ToLookup(entry => entry.Code, entry => entry.Source) : null;
        var prices = personal ? run.Pack.SinglePrices.ToDictionary(item => item.Code) : null;
        foreach (var card in CardCatalog.InDeckOrder(run.Cards.All))
        {
            if (personal && card.AddonId != null) continue;
            var item = CardPreview.Show(run, card.Id);
            Describe(item, run, card);
            if (sources != null)
            {
                var offers = new Items();
                if (prices!.TryGetValue(card.Id, out var single))
                    offers.Add(new Map
                    {
                        ["kind"] = "single", ["id"] = card.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["name"] = card.Name, ["price"] = single.Buy, ["quantity"] = 0, ["rarity"] = single.Rarity
                    });
                foreach (var source in sources[card.Id])
                    offers.Add(new Map
                    {
                        ["kind"] = source.Copies > 0 ? "box" : "pack",
                        ["id"] = source.Id, ["name"] = source.Name, ["price"] = source.Price,
                        ["quantity"] = source.Sealed, ["copies"] = source.Copies, ["rarity"] = source.Rarity
                    });
                item["sources"] = offers;
            }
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

    internal static Map Local(FrontDesk desk, CardData card, bool actions = true)
    {
        var view = CardPreview.Show(desk.Story, card, true);
        Describe(view, desk.Story, card);
        view["external"] = true;
        view["placeholder"] = PackFiles.Root + "art/scenes/tide_slate.png";
        view["base_limit"] = card.Limit;
        if (desk.Area == Area.Loadout)
        {
            view["limit"] = card.Limit;
            view["copies"] = 0;
            return view;
        }
        var draft = desk.Workshop.Current!;
        view["limit"] = draft.EffectiveLimits.GetValueOrDefault(card.Id, card.Limit);
        // 右栏按草稿统一标记张数，只有独立浏览器需要逐张预演加入主、副卡组的结果。
        if (desk.Workshop.Personal)
        {
            view["owned"] = card.Limit;
            view["sources"] = new Items();
        }
        if (!actions) return view;
        view["copies"] = draft.Main.Concat(draft.Extra).Concat(draft.Side).Count(id => id == card.Id);
        view["add_error"] = draft.CheckAddition(card.Id, false) ?? "";
        view["side_error"] = draft.CheckAddition(card.Id, true) ?? "";
        return view;
    }

    internal static Map Missing(FrontDesk desk, EgoPro.Decks.DraftCard missing)
    {
        var card = new CardData
        {
            Id = missing.Id, Name = missing.Name, Limit = missing.Limit, AlsoCode = missing.AlsoCode,
            Type = missing.Extra ? 0x41 : 0, Atk = -1, Def = -1,
            Effects = [desk.Story.Pack.Texts["trial.unloaded"]]
        };
        var view = Local(desk, card);
        view["unavailable"] = true;
        view["owned"] = 0;
        view["class_text"] = view["stats"] = "";
        view["tags"] = Array.Empty<string>();
        return view;
    }

    public static Map AddPreferences(Map view, CatalogPreferences catalog)
    {
        view["favorites"] = catalog.Favorites;
        view["searches"] = catalog.Searches;
        return view;
    }

    public static Map Library(FreeDecks library, PackFiles files)
    {
        var entries = new Items();
        foreach (var entry in library.Recipes.OrderByDescending(r => r.Local))
        {
            if (library.Personal && !library.CanImport(entry)) continue;
            var deck = entry.Deck;
            entries.Add(new Map
            {
                ["id"] = deck.Id, ["name"] = deck.Name, ["local"] = entry.Local,
                ["addon"] = entry.Local ? "" : files.DeckAddon(deck.Id) ?? "",
                ["main"] = deck.Main.Length, ["extra"] = deck.Extra.Length, ["side"] = entry.Side.Length,
                ["complete"] = entry.Complete, ["external"] = entry.External, ["dirty"] = library.HasChanges(deck.Id),
                ["cover_ids"] = entry.CoverIds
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
            ["mounted"] = library.LocalCards.Count > 0, ["unavailable"] = draft.Unavailable,
            ["table"] = draft.Table?.Name ?? "", ["violations"] = draft.Violations,
            ["blocked"] = draft.BlockedCards,
            ["pickups"] = draft.Pickups.ToArray(),
            ["main"] = draft.Main.ToArray(), ["extra"] = draft.Extra.ToArray(), ["side"] = draft.Side.ToArray(),
            ["undo"] = draft.CanUndo, ["redo"] = draft.CanRedo, ["dirty"] = draft.Dirty, ["ready"] = draft.CanPractice, ["drawable"] = draft.CanDraw
        };
        if (library.Stock is { } stock)
        {
            var owned = new Map();
            var missing = new Map();
            foreach (var (id, count) in stock.Owned) owned[id] = count;
            foreach (var (id, count) in stock.Missing) missing[id] = count;
            view["owned"] = owned;
            view["missing"] = missing;
            view["shortage"] = stock.Shortage;
            view["ready"] = view["drawable"] = stock.CanPlay;
            view["local"] = true;
        }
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
