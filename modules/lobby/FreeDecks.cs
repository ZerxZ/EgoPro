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
    private readonly CardBook _package;
    private DraftPool _pool;
    private Dictionary<int, CardData> _localCards = [];
    private readonly RecipeFiles _files;
    private readonly StoryPack _pack;
    public CardRelations Relations { get; }
    public CatalogPreferences Catalog { get; }
    public WorkshopTables Tables { get; }
    public DeckDraft? Current { get; private set; }
    public IReadOnlyCollection<RecipeEntry> Recipes => _recipes.Values;
    public Deck[] Playable => [.. Recipes.Where(r => r.Playable).Select(r => r.Deck)];
    public bool IsLocal(string id) => _recipes.GetValueOrDefault(id)?.Local == true;
    public bool HasChanges(string id) => _drafts.GetValueOrDefault(id)?.Dirty == true;
    public bool HasUnsavedDrafts => _drafts.Values.Any(d => d.Dirty);
    public int Unavailable { get; private set; }
    public IReadOnlyList<CardData> LocalCards { get; private set; } = [];
    public CardData? LocalCard(int id) => _localCards.GetValueOrDefault(id);

    internal FreeDecks(Prologue story, string directory)
    {
        _pack = story.Pack;
        _package = story.Cards;
        Relations = new CardRelations(_package.All);
        _pool = BuildPool(CardCatalog.InDeckOrder(_package.All));
        _files = new RecipeFiles(directory);
        Tables = new WorkshopTables(_files);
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

    private DraftPool BuildPool(IEnumerable<CardData> sorted) => new(sorted.Select((c, i) =>
        new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode, i, External: !_package.Contains(c.Id))));

    /// <summary>仅为本次工坊追加一份卡库。包内卡和住民扩展优先，独立对局与故事始终使用原卡表。</summary>
    public void MountLocal(IReadOnlyList<CardData> cards)
    {
        if (_localCards.Count != 0) throw new InvalidOperationException("本次会话已载入本地卡库");
        ReplaceLocal(cards);
    }

    /// <summary>按来源优先级取首张可用的同号卡。空列表卸载，替换失败时沿用原卡库和所有草稿。</summary>
    public void ReplaceLocal(IReadOnlyList<CardData> cards)
    {
        if (cards.Count == 0 && _localCards.Count == 0) return;
        var index = new Dictionary<int, CardData>();
        foreach (var card in cards)
        {
            if (_package.Contains(card.Id) || card.Id <= 0 || string.IsNullOrWhiteSpace(card.Name)
                || card.Limit is < 0 or > 3 || (card.Type & 7) is not (1 or 2 or 4)) continue;
            index.TryAdd(card.Id, card);
        }
        if (cards.Count != 0 && index.Count == 0) throw new InvalidDataException("本地卡库没有可追加的卡片");

        var sorted = CardCatalog.InDeckOrder(_package.All.Concat(index.Values)).ToArray();
        var next = BuildPool(sorted);
        var ordered = Array.AsReadOnly(sorted.Where(c => index.ContainsKey(c.Id)).ToArray());
        DeckDraft.ReplaceLocalPool(_drafts.Values, _pool, next);
        _pool = next;
        _localCards = index;
        LocalCards = ordered;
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
        if (Current is { HasExternal: true }) throw new CampaignException("error.external_export");
        if (Current is not { CanPractice: true } draft) throw new CampaignException("error.draft_size");
        return PracticeHand.Deal(draft.Source with { Main = [.. draft.Main] }, Random.Shared);
    }

    private string? Save(DeckDraft draft, string title)
    {
        if (draft.HasExternal) return "error.external_export";
        if (draft.Violations > 0) return "error.rules_conflict";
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
            case "limit_select": return Tables.Select(draft, code);
            case "limit_import": return Tables.Import(draft, text);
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
