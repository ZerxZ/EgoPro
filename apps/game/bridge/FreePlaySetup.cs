using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 一次进入备战只读取一次文件快照。出战仍使用宿主持有的配方，界面只能指定席位顺序。
internal sealed class FreePlaySetup
{
    private readonly Dictionary<string, Deck> _decks = new(StringComparer.Ordinal);
    private readonly MatchScripts _scripts = new();
    private string[] _pending = [];
    private int _mode;

    public void Cancel()
    {
        _pending = [];
        _scripts.Cancel();
    }

    public void Clear()
    {
        Cancel();
        _decks.Clear();
    }

    public Map Build(FrontDesk desk, PackFiles files, IReadOnlyList<LocalDeckEntry> clients)
    {
        Clear();
        var library = desk.Workshop;
        var rows = new Items();
        var unavailable = new List<Map>();
        foreach (var recipe in library.Loadout.Where(entry => entry.Complete && (!entry.External || YgoPro2Watch.Desktop)))
        {
            var addon = recipe.Local ? null : files.DeckAddon(recipe.Deck.Id);
            Append(recipe, recipe.Local ? "personal" : addon == null ? "base" : "mod", addon);
        }
        foreach (var item in clients)
        {
            string? issue = item.Error.Length != 0 ? $"recipe.clients_{item.Error}" : null;
            var recipe = issue != null ? null :
                library.ClientMatchRecipe(item.LibraryId, item.Title, item.Ydk, item.BotKey, out issue);
            if (recipe != null)
            {
                Append(recipe, item.Client, null, item.IsBot);
                continue;
            }
            unavailable.Add(new Map
            {
                ["id"] = item.LibraryId, ["name"] = item.Title, ["source"] = item.Client, ["bot"] = item.IsBot,
                ["main_count"] = item.Main, ["extra_count"] = item.Extra, ["cover_ids"] = item.CoverIds,
                ["issue"] = issue ?? "prep.blocked", ["missing"] = item.Missing, ["external"] = true, ["accent"] = "7996a8"
            });
        }
        foreach (var entry in library.Loadout.Where(entry => !entry.Complete))
        {
            var row = Presenter.DeckSummary(desk.Story, entry.Deck);
            row["source"] = "personal";
            row["external"] = entry.External;
            row["cover_ids"] = entry.CoverIds;
            row["issue"] = "error.draft_size";
            unavailable.Add(row);
        }
        // 不可出战的文件也保留来源和原因，只进展示列表，不注册到本局配方表。
        foreach (var row in unavailable)
        {
            row["index"] = rows.Count;
            rows.Add(row);
        }
        return new() { ["decks"] = rows };

        void Append(RecipeEntry recipe, string source, string? addon, bool bot = false)
        {
            var deck = recipe.Deck;
            if (!_decks.TryAdd(deck.Id, deck)) return;
            var row = Presenter.DeckSummary(desk.Story, deck);
            row["source"] = source;
            row["addon"] = addon ?? "";
            row["bot"] = bot;
            row["portrait_cover"] = desk.Story.Cards.FullArt(deck.Cover) != null;
            row["cover_ids"] = recipe.CoverIds;
            row["external"] = deck.Main.Concat(deck.Extra).Any(id => library.LocalCard(id) != null);
            row["index"] = rows.Count;
            rows.Add(row);
        }
    }

    public Map Confirm(FreeDecks library, LocalCardMount mount, string[] lineup, int mode, string action, int index)
    {
        if (action == "trial_cancel") { Cancel(); return new(); }
        if (action == "trial_sources")
        {
            Cancel();
            if (!Valid(lineup, mode)) return Stale();
            _pending = [.. lineup];
            _mode = mode;
        }
        if (!Matches(lineup, mode)) return Stale();
        if (action == "trial_poll") return _scripts.Handle(library, mount, action, index, []);
        if (action is not ("trial_sources" or "trial_prepare")) return Stale();
        var ids = ExternalIds(library, lineup);
        if (ids.Length == 0) return Stale();
        var result = _scripts.Handle(library, mount, action, index, ids);
        if (action == "trial_sources") result["teams"] = lineup.Select(id => _decks[id].Name).ToArray();
        return result;
    }

    public bool TryTake(FreeDecks library, string[] lineup, int mode, out Deck[] decks, out LocalDuelSource? source)
    {
        decks = [];
        source = null;
        if (!Valid(lineup, mode)) return false;
        if (ExternalIds(library, lineup).Length > 0 &&
            (!Matches(lineup, mode) || !_scripts.TryTake(out source) || source == null)) return false;
        decks = [.. lineup.Distinct().Select(id => _decks[id])];
        Cancel();
        return true;
    }

    private bool Matches(string[] lineup, int mode) =>
        _pending.Length > 0 && _mode == mode && _pending.SequenceEqual(lineup);

    private bool Valid(string[] lineup, int mode) =>
        (lineup.Length == 2 || lineup.Length == 4 && Enum.IsDefined((PartnerMode)mode)) && lineup.All(_decks.ContainsKey);

    private int[] ExternalIds(FreeDecks library, string[] lineup) => [.. lineup.Distinct()
        .Select(id => _decks[id]).SelectMany(deck => deck.Main.Concat(deck.Extra))
        .Where(id => library.LocalCard(id) != null).Distinct()];

    private static Map Stale() => new() { ["error"] = "error.stale" };
}
