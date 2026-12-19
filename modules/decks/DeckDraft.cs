using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Decks;

/// <summary>自由预组的临时编辑会话。已验快照可撤销，原预组与故事配方始终独立。</summary>
public sealed class DeckDraft
{
    private const int UndoLimit = 64;
    private IReadOnlyDictionary<int, DraftCard> _pool;
    private DraftLimits _limits;
    private Deck _source;
    private DraftRecipe _original;
    private readonly List<DraftRecipe> _history;
    private int _cursor;
    private DraftRecipe Current => _history[_cursor];

    internal IReadOnlyDictionary<int, DraftCard> Cards => _pool;
    public DraftCard? MissingCard(int id) => _pool.GetValueOrDefault(id) is { Missing: true } card ? card : null;
    public int Unavailable => Main.Concat(Extra).Concat(Side).Distinct().Count(id => _pool[id].Missing);
    public Deck Source => Copy(_source);
    public IReadOnlyList<int> Main => Current.Main;
    public IReadOnlyList<int> Extra => Current.Extra;
    public IReadOnlyList<int> Side => Current.Side;
    public IReadOnlyList<int> Pickups => Current.Pickups;
    public int Cover => Pickups.Count > 0 ? Pickups[0] :
        Main.Contains(_source.Cover) || Extra.Contains(_source.Cover) ? _source.Cover : Main.Concat(Extra).FirstOrDefault();
    public bool CanUndo => _cursor > 0;
    public bool CanRedo => _cursor < _history.Count - 1;
    public bool Dirty => !_original.SameAs(Current);
    public LimitTable? Table => _limits.Table;
    public IReadOnlyDictionary<int, int> EffectiveLimits => _limits.Effective;
    public int[] BlockedCards => _limits.Blocked(Current);
    public int Violations => _limits.Violations(Current);
    public bool HasExternal => Main.Any(IsExternal) || Extra.Any(IsExternal) || Side.Any(IsExternal);
    // 卡号不同的异画也会消耗同名额度。预览复用实际构筑校验，不写历史或递增票据。
    public string? CheckAddition(int code, bool side)
    {
        if (!_pool.TryGetValue(code, out var card) || card.Missing) return "error.draft_card";
        string zone = side ? "side" : card.Extra ? "extra" : "main";
        return Check(Current.Replace(zone, Current.Cards(zone).Add(code)), false);
    }

    // 试手只抽主卡副本。任何分区含外部卡都不能把这副牌交给本体的原生房间。
    public bool CanDraw => Deck.ValidDuelSize(Main, Extra) && Violations == 0 && Unavailable == 0;
    public bool CanPractice => !HasExternal && CanDraw;
    public IReadOnlyList<LimitRow> ReadLimits() => _limits.Rows(Current);
    public long Revision { get; private set; }

    public DeckDraft(Deck source, IEnumerable<DraftCard> pool, IEnumerable<int>? side = null,
        IEnumerable<int>? pickups = null, bool arrangePreset = false)
        : this(source, new DraftPool(pool), side, pickups, arrangePreset) { }

    public DeckDraft(Deck source, DraftPool pool, IEnumerable<int>? side = null,
        IEnumerable<int>? pickups = null, bool arrangePreset = false)
    {
        _pool = pool.Cards;
        _limits = new(_pool, null);
        _source = Copy(source);
        _original = new([.. _source.Main], [.. _source.Extra], [.. side ?? []]) { Pickups = [.. pickups ?? []] };
        if (_original.Validate(_pool) is { } error) throw new InvalidDataException(error);
        // 预组的首次整理是编辑起点，不写回内容包，也不产生未保存标记或撤销步骤。
        if (arrangePreset) _original = Arrange(_original);
        _history = [_original];
    }

    private bool IsExternal(int code) => _pool[code].External;

    public void ExtendPool(DraftPool expanded)
    {
        expanded.ValidateExtension(_pool);
        BindPool(expanded, new(expanded.Cards, Table));
    }

    /// <summary>同一工坊的所有草稿先校验、再同时换库。保留各自的限表、编辑位置和原始配方。</summary>
    public static void ReplaceLocalPool(IEnumerable<DeckDraft> drafts, DraftPool previous, DraftPool next) =>
        PreparePoolChange(drafts, previous, next)();

    // 自由配方和各角色的编辑历史全部验证成功后才在同一主线程提交。
    public static Action PreparePoolChange(IEnumerable<DeckDraft> drafts, DraftPool previous, DraftPool next)
    {
        var all = drafts.ToArray();
        var referenced = new HashSet<int>();
        foreach (var draft in all)
        {
            if (!ReferenceEquals(draft._pool, previous.Cards))
                throw new InvalidOperationException("草稿与卡库不属于同一会话");
            referenced.Add(draft._source.Cover);
            // 撤销上限可能已挤掉初始配方。重置和重做都必须继续可用。
            foreach (var recipe in draft._history.Append(draft._original))
            {
                referenced.UnionWith(recipe.Main);
                referenced.UnionWith(recipe.Extra);
                referenced.UnionWith(recipe.Side);
                referenced.UnionWith(recipe.Pickups);
            }
        }
        next.ValidateReplacement(previous, referenced);
        if (referenced.Any(id => previous.Cards.GetValueOrDefault(id)?.Missing == true))
            foreach (var draft in all)
                if (draft._history.Append(draft._original).Any(r => r.Validate(next.Cards) != null))
                    throw new InvalidOperationException("已存卡组的同名限制与当前卡库冲突");
        var prepared = all.Select(draft => (Draft: draft, Limits: new DraftLimits(next.Cards, draft.Table))).ToArray();
        return () =>
        {
            foreach (var (draft, limits) in prepared) draft.BindPool(next, limits);
        };
    }

    private void BindPool(DraftPool pool, DraftLimits limits)
    {
        _limits = limits;
        _pool = pool.Cards;
        Revision++;
    }

    private static Deck Copy(Deck deck) => deck with
    {
        Main = [.. deck.Main], Extra = [.. deck.Extra], RivalDeckIds = [.. deck.RivalDeckIds]
    };

    public string? Edit(string action, int code, string zone, int? index = null)
    {
        switch (action)
        {
            case "undo" when CanUndo: _cursor--; break;
            case "redo" when CanRedo: _cursor++; break;
            case "reset": return Commit(_original);
            case "clear": return Commit(new([], [], []));
            case "sort": return Commit(Arrange(Current));
            case "pickup":
                var picks = Current.Pickups;
                if (picks.Contains(code)) picks = picks.Remove(code);
                else
                {
                    if (!Main.Contains(code) && !Extra.Contains(code)) return "error.draft_card";
                    if (picks.Length == 3) picks = picks.RemoveAt(0);
                    picks = picks.Add(code);
                }
                return Commit(Current with { Pickups = picks });
            case "shuffle":
                var shuffled = Main.ToArray();
                Random.Shared.Shuffle(shuffled);
                return Commit(Current with { Main = [.. shuffled] });
            case "add" or "remove" or "duplicate":
                if (!_pool.TryGetValue(code, out var card) || card.Missing && action != "remove") return "error.draft_card";
                if (action == "add" && zone == "auto") zone = card.Extra ? "extra" : "main";
                var cards = Current.Cards(zone);
                if (cards.IsDefault) return "error.draft_zone";
                var i = index ?? cards.IndexOf(code);
                if (action != "add" && ((uint)i >= cards.Length || cards[i] != code)) return "error.draft_card";
                if (action == "duplicate") return Commit(Current.Replace(zone, cards.Insert(i + 1, code)));
                var changed = action == "add" ? Insert(cards, code) : cards.RemoveAt(i);
                return Commit(Current.Replace(zone, changed));
            default: return "error.draft_action";
        }
        Revision++;
        return null;
    }

    private (int Rank, int Id) OrderKey(int id) => (_pool[id].SortRank, id);

    private DraftRecipe Arrange(DraftRecipe recipe) => recipe with
    {
        Main = [.. recipe.Main.OrderBy(OrderKey)],
        Extra = [.. recipe.Extra.OrderBy(OrderKey)],
        Side = [.. recipe.Side.OrderBy(OrderKey)]
    };

    private ImmutableArray<int> Insert(ImmutableArray<int> cards, int code)
    {
        // 已整理的分区把新卡放到同名副本之后。用户拖过顺序或洗过牌时保留其排法。
        var key = OrderKey(code);
        int at = cards.Length;
        for (int i = 0; i < cards.Length; i++)
        {
            var current = OrderKey(cards[i]);
            if (i > 0 && current.CompareTo(OrderKey(cards[i - 1])) < 0) return cards.Add(code);
            if (at == cards.Length && current.CompareTo(key) > 0) at = i;
        }
        return cards.Insert(at, code);
    }

    public string? Reorder(string zone, int from, int to)
    {
        var cards = Current.Cards(zone);
        if (cards.IsDefault || (uint)from >= cards.Length || (uint)to >= cards.Length) return "error.draft_zone";
        return Commit(Current.Replace(zone, cards.RemoveAt(from).Insert(to, cards[from])));
    }

    public string? Move(int code, string from, string to, int? index = null)
    {
        var source = Current.Cards(from);
        var target = Current.Cards(to);
        if (from == to || source.IsDefault || target.IsDefault) return "error.draft_zone";
        int i = index ?? source.IndexOf(code);
        if ((uint)i >= source.Length || source[i] != code) return "error.draft_card";
        return Commit(Current.Replace(from, source.RemoveAt(i)).Replace(to, Insert(target, code)));
    }

    public void MarkSaved(Deck deck)
    {
        if (!Main.SequenceEqual(deck.Main) || !Extra.SequenceEqual(deck.Extra))
            throw new ArgumentException("保存配方与当前草稿不一致", nameof(deck));
        _original = Current;
        _source = Copy(deck);
        Revision++;
    }

    public void RenewTicket(long previous) => Revision = Math.Max(Revision, previous) + 1;

    public void SelectTable(LimitTable? table)
    {
        if (ReferenceEquals(Table, table)) return;
        _limits = new(_pool, table);
        Revision++;
    }

    public string ExportYdk() => DraftYdk.Write(Current);
    public string ExportYdke() => DraftYdk.Encode(Current);

    public string? ImportDeck(Deck deck, int[] side, int[] pickups) =>
        Commit(new([.. deck.Main], [.. deck.Extra], [.. side]) { Pickups = [.. pickups] }, importing: true);

    public string? ImportYdk(string text) => ImportYdk(text, out _);

    public string? ImportYdk(string text, out int errorLine) =>
        DraftYdk.Read(text, out var parsed, out errorLine) is { } error ? error : Commit(parsed, importing: true);

    private string? Commit(DraftRecipe next, bool importing = false)
    {
        if (next.Pickups.Length != 0)
            next = next with { Pickups = [.. next.Pickups.Where(id => next.Main.Contains(id) || next.Extra.Contains(id))] };
        if (importing && next.Main.Concat(next.Extra).Concat(next.Side).Any(id => MissingCard(id) != null))
            return "error.draft_card";
        if (Check(next, importing) is { } error) return error;
        if (next.SameAs(Current)) return null;
        if (CanRedo) _history.RemoveRange(_cursor + 1, _history.Count - _cursor - 1);
        _history.Add(next);
        if (_history.Count > UndoLimit + 1) _history.RemoveAt(0);
        _cursor = _history.Count - 1;
        Revision++;
        return null;
    }

    private string? Check(DraftRecipe next, bool importing) =>
        next.Validate(_pool) ?? (_limits.Accepts(next, importing ? null : Current) ? null : "error.draft_limit");
}
