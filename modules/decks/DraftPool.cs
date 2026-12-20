namespace EgoPro.Decks;

public sealed record DraftCard(int Id, string Name, int Limit, bool Extra, int AlsoCode,
    int SortRank = 0, bool External = false, bool Missing = false);

/// <summary>同一会话的草稿共用只读卡号索引。外部卡加入后仅替换索引，不重建草稿。</summary>
public sealed class DraftPool
{
    internal IReadOnlyDictionary<int, DraftCard> Cards { get; }
    private readonly int _packageCount;
    public bool HasPlaceholders { get; }

    public IEnumerable<DraftCard> PackageCards =>
        Cards.Values.Where(c => !c.External && !c.Missing);

    public bool IsPackageMain(int code) =>
        Cards.TryGetValue(code, out var card) && !card.External && !card.Extra;

    public DraftPool(IEnumerable<DraftCard> cards)
    {
        Cards = cards.ToDictionary(c => c.Id);
        _packageCount = Cards.Values.Count(c => !c.External);
        HasPlaceholders = Cards.Values.Any(c => c.Missing);
    }

    // 缺库读档保留的占位卡不允许加入新牌组。重新挂载时同号的真实卡必须通过历史校验。
    public DraftPool WithMissingFrom(DraftPool previous, bool keepPlaceholders = false)
    {
        if (!previous.HasPlaceholders) return this;
        var missing = previous.Cards.Values.Where(c => c.Missing &&
            (keepPlaceholders || !Cards.TryGetValue(c.Id, out var next) || !SameRules(c, next))).ToDictionary(c => c.Id);
        if (missing.Count == 0) return this;
        return new DraftPool(Cards.Values.Where(c => !missing.ContainsKey(c.Id)).Concat(missing.Values));
    }

    internal void ValidateExtension(IReadOnlyDictionary<int, DraftCard> original, bool packageOnly = false)
    {
        // 包内卡只允许改变其在全池中的排序序号。追加模式还必须保留全部旧卡。
        if (_packageCount != original.Values.Count(c => !c.External))
            throw new InvalidDataException("不能修改包内卡池");
        foreach (var (id, card) in original)
        {
            if (packageOnly && card.External) continue;
            if (!Cards.TryGetValue(id, out var item) || item != (card with { SortRank = item.SortRank }))
                throw new InvalidDataException("不能替换已有卡片");
        }
    }

    private static bool SameRules(DraftCard old, DraftCard next) => next.External &&
        old.Extra == next.Extra && old.Limit == next.Limit && old.AlsoCode == next.AlsoCode;

    internal void ValidateReplacement(DraftPool previous, IEnumerable<int> references)
    {
        ValidateExtension(previous.Cards, packageOnly: true);
        foreach (int id in references)
        {
            if (!previous.Cards.TryGetValue(id, out var old) || !old.External) continue;
            // 与 DraftRecipe 的同名比较一致，卡图、卡文和排序变化不影响构筑。
            if (!Cards.TryGetValue(id, out var next) || !SameRules(old, next) ||
                (!old.Missing && !StringComparer.OrdinalIgnoreCase.Equals(old.Name.Trim().Normalize(), next.Name.Trim().Normalize())))
                throw new InvalidOperationException("草稿或编辑历史中仍有卡片依赖原卡库");
        }
    }
}
