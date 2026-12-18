using EgoPro.Domain;

namespace EgoPro.Decks;

/// <summary>本体卡按开局、拆包与拆组副本计数，挂载的外部卡按卡库限额使用。两者都在三个分区合计。</summary>
public sealed class StoryStock
{
    public IReadOnlyDictionary<int, int> Owned { get; }
    public IReadOnlyDictionary<int, int> Missing { get; }
    public int Shortage => Missing.Values.Sum();
    public bool CanPlay { get; }

    private StoryStock(IEnumerable<int> starting, Duelist player, IEnumerable<int> assigned, bool legal)
    {
        var owned = player.LooseCards();
        foreach (var (code, copies) in starting.CountBy(id => id))
        {
            long total = (long)owned.GetValueOrDefault(code) + copies;
            owned[code] = (int)Math.Min(int.MaxValue, total);
        }
        var missing = new Dictionary<int, int>();
        foreach (var (code, copies) in assigned.CountBy(id => id))
        {
            int shortage = copies - owned.GetValueOrDefault(code);
            if (shortage > 0) missing.Add(code, shortage);
        }
        Owned = owned;
        Missing = missing;
        CanPlay = legal && missing.Count == 0;
    }

    // 库存快捷加卡还要满足同名限额和目标分区容量。仅在打开清单时按当前草稿计算。
    public int[] AvailableFor(DeckDraft draft)
    {
        var used = draft.Main.Concat(draft.Extra).Concat(draft.Side).CountBy(id => id).ToDictionary();
        return Owned.Where(pair => pair.Value > used.GetValueOrDefault(pair.Key) &&
            draft.CheckAddition(pair.Key, false) == null).Select(pair => pair.Key).ToArray();
    }

    public static string DeckId(Guid owner) => $"story:{owner:N}";

    // 角色持有量始终以初始配方为准，城市试抽和街区出战都从这里读取保存后的主卡和额外。
    public static Deck Recipe(Deck starter, Duelist player)
    {
        if (starter.Id != player.DeckId) throw new CampaignException("error.stale");
        var saved = player.StoryDeck;
        int[] main = saved == null ? [.. starter.Main] : [.. saved.Main];
        int[] extra = saved == null ? [.. starter.Extra] : [.. saved.Extra];
        int cover = saved?.Pickups.FirstOrDefault() ?? 0;
        if (cover == 0) cover = main.Contains(starter.Cover) || extra.Contains(starter.Cover) ? starter.Cover : main[0];
        return starter with
        {
            Id = DeckId(player.Id), Main = main, Extra = extra, Cover = cover, RivalDeckIds = []
        };
    }

    public static StoryStock For(Deck starter, Duelist player, DeckDraft draft)
    {
        if (starter.Id != player.DeckId || draft.Source.Id != DeckId(player.Id))
            throw new CampaignException("error.stale");
        var assigned = draft.Main.Concat(draft.Extra).Concat(draft.Side);
        return new(starter.Main.Concat(starter.Extra), player,
            assigned.Where(id => draft.Cards[id] is not { External: true, Missing: false }), draft.CanDraw);
    }

    private static StoryCardRule Rule(DraftCard card) => new(card.Id, card.Limit, card.Extra, card.AlsoCode);

    public static bool ValidBox(StoryDeck deck, DraftPool core) =>
        deck.External.IsEmpty && new DraftRecipe(deck.Main, deck.Extra, deck.Side)
            { Pickups = deck.Pickups }.Validate(core.Cards) == null;

    public static StoryDeck Capture(DeckDraft draft)
    {
        var cards = draft.Main.Concat(draft.Extra).Concat(draft.Side).Distinct().Select(id => draft.Cards[id])
            .Where(c => c.External).ToArray();
        if (cards.Any(c => c.Missing)) throw new CampaignException("error.external_export");
        return new([.. draft.Main], [.. draft.Extra], [.. draft.Side], [.. draft.Pickups])
        {
            External = [.. cards.Select(Rule)]
        };
    }

    /// <summary>只给读档和编辑提供占位卡，不能凭占位卡获得出战或重新保存权限。</summary>
    public static DraftPool RestorePool(DraftPool core, StoryDeck? deck)
    {
        if (deck == null || deck.External.IsEmpty) return core;
        var missing = deck.External.Select(c => new DraftCard(c.Id, $"#{c.Id}", c.Limit, c.Extra, c.AlsoCode,
            int.MaxValue, External: true, Missing: true));
        return new DraftPool(core.Cards.Values.Concat(missing));
    }

    // 本体的名称、分区、别名和上限以世界快照为准。外部来源只可追加卡号。
    public static void RequireBase(DraftPool core, DraftPool mounted)
    {
        if (ReferenceEquals(core, mounted)) return;
        try { mounted.ValidateExtension(core.Cards, packageOnly: true); }
        catch (InvalidDataException) { throw new CampaignException("error.external_export"); }
    }

    // 读档不需要本机卡库。保存、挂载和开局必须另传当前卡库，重新核对构筑规则和真实卡名。
    public static string? Check(SavedDeck starter, Duelist player, StoryDeck deck, DraftPool core, DraftPool? mounted = null)
    {
        if (starter.Id != player.DeckId) return "error.stale";
        if (deck.Main.IsDefault || deck.Extra.IsDefault || deck.Side.IsDefault || deck.Pickups.IsDefault ||
            !Deck.ValidDuelSize(deck.Main, deck.Extra) || deck.Side.Length > DraftRecipe.SideLimit)
            return "error.draft_size";
        var all = deck.Main.Concat(deck.Extra).Concat(deck.Side);
        var required = all.Where(id => !core.Cards.ContainsKey(id)).ToHashSet();
        if (deck.External.IsDefault || deck.External.Length != required.Count) return "error.draft_card";
        if (mounted != null) RequireBase(core, mounted);
        foreach (var rule in deck.External)
        {
            if (rule.Id <= 0 || !required.Remove(rule.Id) || rule.Limit is < 1 or > 3 ||
                rule.AlsoCode < 0 || rule.AlsoCode == rule.Id) return "error.draft_card";
            if (mounted != null && (!mounted.Cards.TryGetValue(rule.Id, out var card) ||
                !card.External || card.Missing || Rule(card) != rule)) return "error.external_export";
        }
        var pool = mounted ?? RestorePool(core, deck);
        var recipe = new DraftRecipe(deck.Main, deck.Extra, deck.Side) { Pickups = deck.Pickups };
        if (recipe.Validate(pool.Cards) is { } problem) return problem;
        if (deck.Pickups.Any(id => !deck.Main.Contains(id) && !deck.Extra.Contains(id))) return "error.draft_card";
        var stock = new StoryStock(starter.Main.Concat(starter.Extra), player,
            all.Where(core.Cards.ContainsKey), true);
        return stock.CanPlay ? null : "error.story_missing";
    }
}
