using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.Profiles;

namespace EgoPro.Lobby;

public sealed record RecipeEntry(Deck Deck, int[] Side, bool Local, int[] Pickups)
{
    public bool Playable => Deck.ValidDuelSize(Deck.Main, Deck.Extra);
}

/// <summary>预组只读。局内修改留在草稿，只有显式保存的合规配方才能进入选牌和房间。</summary>
public sealed class FreeDecks
{
    private readonly Dictionary<string, DeckDraft> _drafts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RecipeEntry> _recipes;
    private readonly DraftCard[] _pool;
    private readonly RecipeFiles _files;
    private readonly StoryPack _pack;
    public CatalogPreferences Catalog { get; }
    public DeckDraft? Current { get; private set; }
    public IReadOnlyCollection<RecipeEntry> Recipes => _recipes.Values;
    public Deck[] Playable => [.. Recipes.Where(r => r.Playable).Select(r => r.Deck)];
    public bool IsLocal(string id) => _recipes.GetValueOrDefault(id)?.Local == true;
    public bool HasChanges(string id) => _drafts.GetValueOrDefault(id)?.Dirty == true;
    public bool HasUnsavedDrafts => _drafts.Values.Any(d => d.Dirty);
    public int Unavailable { get; private set; }

    internal FreeDecks(Prologue story, string directory)
    {
        _pack = story.Pack;
        _pool = [.. CardCatalog.InDeckOrder(story.Cards.All).Select((c, i) =>
            new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode, i))];
        _files = new RecipeFiles(directory);
        Catalog = new CatalogPreferences(_files, story.Cards);
        _recipes = _pack.PlayDecks.ToDictionary(d => d.Id, d => new RecipeEntry(d, [], false, []), StringComparer.Ordinal);
        try
        {
            foreach (var (title, text) in _files.ReadAll())
            {
                var draft = Blank();
                if (draft.ImportYdk(text) != null || !_recipes.TryAdd(LocalId(title), Snapshot(title, draft)))
                    Unavailable++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Unavailable++; }
    }

    private static string LocalId(string name) => "local:" + name;
    private DeckDraft Blank() => new(new Deck("draft:" + Guid.NewGuid().ToString("N"),
        _pack.Texts["recipe.untitled"], "", "", "69a5d3", 0, [], [], []), _pool);

    private RecipeEntry Snapshot(string name, DeckDraft draft)
    {
        var deck = new Deck(LocalId(name), name, _pack.Texts["recipe.local"],
            _pack.Texts["recipe.summary"].Replace("{count}", draft.Side.Count.ToString()),
            "69a5d3", draft.Pickups.FirstOrDefault(draft.Main.Concat(draft.Extra).FirstOrDefault()), [.. draft.Main], [.. draft.Extra], []);
        return new RecipeEntry(deck, [.. draft.Side], true, [.. draft.Pickups]);
    }

    internal void ClearSelection() => Current = null;

    internal Area Open(string id)
    {
        if (!_drafts.TryGetValue(id, out var draft))
        {
            if (!_recipes.TryGetValue(id, out var source)) throw new CampaignException("error.deck");
            _drafts[id] = draft = new DeckDraft(source.Deck, _pool, source.Side, source.Pickups, arrangePreset: !source.Local);
        }
        Current = draft;
        return Area.Workshop;
    }

    public IReadOnlyList<int> Draw()
    {
        if (Current is not { CanPractice: true } draft) throw new CampaignException("error.draft_size");
        return PracticeHand.Deal(draft.Source with { Main = [.. draft.Main] }, Random.Shared);
    }

    private string? Save(DeckDraft draft, string title)
    {
        title = title.Trim();
        if (!RecipeFiles.ValidName(title)) return "error.recipe_name";
        if (draft.Main.Count + draft.Extra.Count + draft.Side.Count == 0) return "error.recipe_empty";
        var source = draft.Source;
        bool replace = IsLocal(source.Id) && source.Name == title;
        if (!replace && Recipes.Any(r => r.Deck.Name.Equals(title, StringComparison.OrdinalIgnoreCase)))
            return "error.recipe_exists";
        var saved = Snapshot(title, draft);
        _files.Save(title, draft.ExportYdk(), replace);
        _recipes[saved.Deck.Id] = saved;
        _drafts.Remove(source.Id);
        draft.MarkSaved(saved.Deck);
        _drafts[saved.Deck.Id] = draft;
        return null;
    }

    public string? Edit(long revision, string action, int code, string zone, string text)
    {
        if (Current is not { } draft || draft.Revision != revision) return "error.stale";
        switch (action)
        {
            case "open":
                if (!_recipes.ContainsKey(text) && !_drafts.ContainsKey(text)) return "error.deck";
                Open(text);
                Current!.RenewTicket(revision);
                return null;
            case "new":
                if (!_drafts.TryGetValue("blank", out var blank)) _drafts["blank"] = blank = Blank();
                Current = blank;
                blank.RenewTicket(revision);
                return null;
            case "save":
                var error = Save(draft, text);
                if (error == null && _drafts.GetValueOrDefault("blank") == draft) _drafts.Remove("blank");
                return error;
            case "import": return draft.ImportYdk(text);
            case "move":
                string[] origin = text.Split(':', 2);
                return origin.Length == 1 ? draft.Move(code, text, zone) :
                    int.TryParse(origin[1], out int offset) ? draft.Move(code, origin[0], zone, offset) : "error.draft_zone";
            case "reorder": return int.TryParse(text, out int target) ? draft.Reorder(zone, code, target) : "error.draft_zone";
            case "duplicate":
            case "remove" when text.Length != 0:
                return int.TryParse(text, out int index) ? draft.Edit(action, code, zone, index) : "error.draft_zone";
            default: return draft.Edit(action, code, zone);
        }
    }
}
