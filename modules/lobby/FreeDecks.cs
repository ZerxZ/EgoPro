using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.Profiles;

namespace EgoPro.Lobby;

public sealed record RecipeEntry(Deck Deck, int[] Side, bool Local, int[] Pickups)
{
    public bool External { get; init; }
    public bool Complete => Deck.ValidDuelSize(Deck.Main, Deck.Extra);
    public bool Playable => !External && Complete;

    // 玩家自选几张就展示几张。没有自选时保留原封面，优先各取一种额外和主卡。
    public int[] CoverIds
    {
        get
        {
            if (Pickups.Length > 0) return [.. Pickups.Take(3)];
            if (Deck.Cover == 0) return [.. Side.Take(1)];
            int extra = Deck.Extra.FirstOrDefault(id => id != Deck.Cover);
            return [.. Deck.Main.Concat(Deck.Extra).Prepend(extra).Prepend(Deck.Cover)
                .Where(id => id > 0).Distinct().Take(3)];
        }
    }
}

/// <summary>预组只读。局内修改留在草稿，只有显式保存的合规配方才能进入选牌和房间。</summary>
public sealed class FreeDecks
{
    private readonly Dictionary<string, DeckDraft> _drafts = new(StringComparer.Ordinal);
    private readonly StoryWorkshop _personal;

    private readonly Prologue _story;
    private readonly Func<bool> _editing;
    private Dictionary<string, RecipeEntry> _recipes;
    private readonly CardBook _package;
    private DraftPool _pool;
    private Dictionary<int, CardData> _localCards = [];
    private readonly RecipeFiles _files;
    private readonly int _readErrors;
    private readonly StoryPack _pack;
    public CardRelations Relations { get; }
    public CatalogPreferences Catalog { get; }
    public WorkshopTables Tables { get; }
    public DeckDraft? Current { get; private set; }
    public bool Personal { get; private set; }
    public StoryStock? Stock => Personal && Current is { } draft
        ? StoryStock.For(_story.ActiveDeck, _story.Current!, draft) : null;
    public IReadOnlyCollection<RecipeEntry> Recipes => _recipes.Values;
    public Deck[] Playable => [.. Recipes.Where(r => r.Playable).Select(r => r.Deck)];
    // 可装备牌组沿用选牌与对局的顺序，仍需编辑或逐局确认来源的配方仅追加在末尾。
    public IEnumerable<RecipeEntry> Loadout => Recipes.Where(r => r.Playable).Concat(Recipes.Where(r => !r.Playable));
    public bool IsLocal(string id) => _recipes.GetValueOrDefault(id)?.Local == true;
    public bool HasChanges(string id) => _drafts.GetValueOrDefault(id)?.Dirty == true;
    public IEnumerable<DeckDraft> ClientDrafts => _drafts.Values.Where(d =>
        d.Dirty && d.Source.Id.StartsWith("client:", StringComparison.Ordinal));
    public bool HasUnsavedDrafts => _drafts.Values.Any(d => d.Dirty) || _personal.Dirty;
    public int Unavailable { get; private set; }
    public IReadOnlyList<CardData> LocalCards { get; private set; } = [];
    public CardData? LocalCard(int id) => _localCards.GetValueOrDefault(id);

    internal FreeDecks(Prologue story, string directory, Func<bool> editing)
    {
        _story = story;
        _editing = editing;
        _pack = story.Pack;
        _package = story.Cards;
        Relations = new CardRelations(_package.All);
        _pool = BuildPool(CardCatalog.InDeckOrder(_package.All));
        _personal = new StoryWorkshop(StreetTable.BuildPool(_package));
        _files = new RecipeFiles(directory);
        Tables = new WorkshopTables(_files);
        Catalog = new CatalogPreferences(_files, story.Cards);
        _recipes = _pack.PlayDecks.ToDictionary(d => d.Id, d => new RecipeEntry(d, [], false, []), StringComparer.Ordinal);
        try
        {
            foreach (var (title, text) in _files.ReadAll())
            {
                var draft = Blank(_pool);
                if (draft.ImportYdk(text) != null || !_recipes.TryAdd(LocalId(title), Snapshot(title, draft)))
                    Unavailable++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Unavailable++; _readErrors = 1; }
    }

    private DraftPool BuildPool(IEnumerable<CardData> sorted) => new(sorted.Select((c, i) =>
        new DraftCard(c.Id, c.Name, c.Limit, CardBook.IsExtra(c), c.AlsoCode, i, External: !_package.Contains(c.Id))));

    /// <summary>仅为本次工坊追加一份卡库。包内卡和住民扩展优先，默认对局与故事库存始终使用原卡表。</summary>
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
        var recipes = RecheckRecipes(next, out int unavailable);
        var commitStory = _personal.PrepareMount(BuildPool(sorted.Where(card => card.AddonId == null)));
        DeckDraft.ReplaceLocalPool(_drafts.Values, _pool, next);
        commitStory();
        _pool = next;
        _localCards = index;
        LocalCards = ordered;
        _recipes = recipes;
        Unavailable = unavailable;
    }

    // 未打开的个人配方没有草稿引用。缺库时仅隐藏，挂回卡库后按当前卡种、别名和限张重新验证。
    private Dictionary<string, RecipeEntry> RecheckRecipes(DraftPool pool, out int unavailable)
    {
        var loaded = _recipes.Where(pair => !pair.Value.External).ToDictionary(StringComparer.Ordinal);
        unavailable = _readErrors;
        foreach (string title in _files.Titles)
        {
            string id = LocalId(title);
            if (loaded.ContainsKey(id)) continue;
            var draft = Blank(pool);
            if (draft.ImportYdk(_files.Original(title)) == null) loaded.Add(id, Snapshot(title, draft));
            else unavailable++;
        }
        return loaded;
    }

    private static string LocalId(string name) => "local:" + name;
    private DeckDraft Blank(DraftPool pool, string? title = null) => new(new Deck("draft:" + Guid.NewGuid().ToString("N"),
        title ?? _pack.Texts["recipe.untitled"], "", "", "69a5d3", 0, [], [], []), pool);

    private RecipeEntry Snapshot(string name, DeckDraft draft)
    {
        var deck = new Deck(LocalId(name), name, _pack.Texts["recipe.local"],
            _pack.Texts["recipe.summary"].Replace("{count}", draft.Side.Count.ToString()),
            "69a5d3", draft.Pickups.FirstOrDefault(draft.Main.Concat(draft.Extra).FirstOrDefault()), [.. draft.Main], [.. draft.Extra], []);
        return new RecipeEntry(deck, [.. draft.Side], true, [.. draft.Pickups]) { External = draft.HasExternal };
    }

    internal void ClearSelection()
    {
        Current = null;
        Personal = false;
    }

    internal Area OpenPersonal()
    {
        if (_story is not { Screen: Page.Challenge, Table: { Active: null } table, Current: { } player })
            throw new CampaignException("error.intent");
        var draft = _personal.Open(player.Id, table);
        Personal = true;
        Current = draft;
        return Area.Workshop;
    }

    internal void StartPersonal(StreetTable table) => _personal.Start(table);

    internal DeckDraft? StoryDraft(Guid player) => _personal.DraftFor(player) is { Dirty: true } draft ? draft : null;

    internal bool HasStoryDraft(Guid player) => StoryDraft(player) != null;

    internal void ProtectShopDraft(Prologue story)
    {
        if (story.Screen is not (Page.Retail or Page.Singles) ||
            _personal.DraftFor(story.Current!.Id) is not { Dirty: true } draft) return;
        story.Singles?.ProtectDraft(story.ActiveDeck, draft);
        story.Retail?.ProtectDraft();
    }

    // 故事编辑中允许从个人配方复制三区，不切换草稿所有者，也不写回原 YDK。
    public bool CanImport(RecipeEntry entry) => entry.Local && entry.Deck.Main
        .Concat(entry.Deck.Extra).Concat(entry.Side)
        .All(id => _localCards.ContainsKey(id) || _package.Contains(id) && _package[id].AddonId == null);

    private void SelectFree(DeckDraft draft)
    {
        Personal = false;
        Current = draft;
    }

    internal Area Open(string id)
    {
        if (!_drafts.TryGetValue(id, out var draft))
        {
            if (!_recipes.TryGetValue(id, out var source)) throw new CampaignException("error.deck");
            _drafts[id] = draft = new DeckDraft(source.Deck, _pool, source.Side, source.Pickups, arrangePreset: !source.Local);
        }
        SelectFree(draft);
        return Area.Workshop;
    }

    // 备战读磁盘配方快照，不创建编辑槽，不把尚未保存的操作带进房间。
    public RecipeEntry? ClientMatchRecipe(string id, string name, string ydk, string botKey, out string? issue)
    {
        issue = "error.deck";
        if (!id.StartsWith("client:", StringComparison.Ordinal)) return null;
        var draft = Blank(_pool, name);
        issue = draft.ImportYdk(ydk);
        if (issue != null) return null;
        if (!draft.CanDraw)
        {
            issue = draft.Unavailable > 0 ? "error.draft_card" :
                draft.Violations > 0 ? "error.rules_conflict" : "error.draft_size";
            return null;
        }
        var recipe = Snapshot(name, draft);
        return recipe with { Deck = recipe.Deck with { Id = id, Tag = botKey }, Local = false };
    }

    // 外部文件各自拥有草稿，独立于新建槽与出战清单。打开本身不产生撤销记录。
    internal Area OpenClient(string id, string title, string ydk)
    {
        if (!id.StartsWith("client:", StringComparison.Ordinal) || !RecipeFiles.ValidName(title))
            throw new CampaignException("error.deck");
        if (!_drafts.TryGetValue(id, out var draft))
        {
            var imported = Blank(_pool, title);
            if (imported.ImportYdk(ydk) is { } problem) throw new CampaignException(problem);
            var deck = Snapshot(title, imported).Deck with { Id = id };
            draft = new DeckDraft(deck, _pool, imported.Side, imported.Pickups);
            _drafts.Add(id, draft);
        }
        SelectFree(draft);
        return Area.Workshop;
    }

    internal Area ReturnToLibrary()
    {
        // 未编辑的文件下次重读，不让看过的牌组长期占用卡库引用。
        foreach (var id in _drafts.Keys.Where(id => id.StartsWith("client:", StringComparison.Ordinal) && !HasChanges(id)).ToArray())
            _drafts.Remove(id);
        return Area.Loadout;
    }

    internal Area OpenBlank()
    {
        long previous = Current?.Revision ?? 0;
        if (!_drafts.TryGetValue("blank", out var blank)) _drafts["blank"] = blank = Blank(_pool);
        SelectFree(blank);
        blank.RenewTicket(previous);
        return Area.Workshop;
    }

    /// <summary>外部配方只读。故事角色直接导入并保留撤销，其他配方校验成功后才占用新建槽。</summary>
    public string? OpenImported(long revision, string title, string ydk)
    {
        if (!_editing()) return "error.intent";
        if (Current?.Revision != revision) return "error.stale";
        if (Personal) return Edit(revision, "import", 0, "", ydk);
        if (_drafts.TryGetValue("blank", out var blank) && blank.Dirty) return "error.blank_busy";
        title = title.Trim();
        if (!RecipeFiles.ValidName(title)) return "error.recipe_name";
        var imported = Blank(_pool, title);
        if (imported.ImportYdk(ydk) is { } problem) return problem;
        imported.RenewTicket(Math.Max(revision, blank?.Revision ?? 0));
        _drafts["blank"] = imported;
        SelectFree(imported);
        return null;
    }

    public IReadOnlyList<int> Draw()
    {
        if (Stock is { Shortage: > 0 }) throw new CampaignException("error.story_missing");
        if (Current is not { CanDraw: true } draft) throw new CampaignException("error.draft_size");
        return PracticeHand.Deal(draft.Source with { Main = [.. draft.Main] }, Random.Shared);
    }

    private string? Save(DeckDraft draft, string title)
    {
        if (draft.Violations > 0) return "error.rules_conflict";
        title = title.Trim();
        if (!RecipeFiles.ValidName(title)) return "error.recipe_name";
        if (draft.Main.Count + draft.Extra.Count + draft.Side.Count == 0) return "error.recipe_empty";
        var source = draft.Source;
        bool replace = IsLocal(source.Id) && source.Name == title;
        if (!replace && (_files.Contains(title) || Recipes.Any(r => r.Deck.Name.Equals(title, StringComparison.OrdinalIgnoreCase))))
            return "error.recipe_exists";
        var saved = Snapshot(title, draft);
        _files.Save(title, draft.ExportYdk(), replace);
        _recipes[saved.Deck.Id] = saved;
        _drafts.Remove(source.Id);
        draft.MarkSaved(saved.Deck);
        _drafts[saved.Deck.Id] = draft;
        return null;
    }

    public string? Edit(long revision, string action, int code, string zone, string text) =>
        Edit(revision, action, code, zone, text, out _);

    public string? Edit(long revision, string action, int code, string zone, string text, out int errorLine)
    {
        errorLine = 0;
        if (Current is not { } draft || draft.Revision != revision) return "error.stale";
        if (Personal)
        {
            if (_story.Screen != Page.Challenge || _story.Table is not { Active: null } table ||
                _story.Current is not { } player || !_personal.Owns(player.Id, draft))
                return "error.stale";
            if (action is "limit_select" or "limit_import" or "new") return "error.intent";
            if (action == "open")
                return _recipes.TryGetValue(text, out var entry) && CanImport(entry)
                    ? draft.ImportDeck(entry.Deck, entry.Side, entry.Pickups) : "error.deck";
            if (action == "save")
            {
                _personal.Save(table, draft);
                return null;
            }
        }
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
                OpenBlank();
                return null;
            case "save":
                var error = Save(draft, text);
                if (error == null && _drafts.GetValueOrDefault("blank") == draft) _drafts.Remove("blank");
                return error;
            case "import": return draft.ImportYdk(text, out errorLine);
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
