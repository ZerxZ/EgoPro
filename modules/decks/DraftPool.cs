namespace EgoPro.Decks;

public sealed record DraftCard(int Id, string Name, int Limit, bool Extra, int AlsoCode,
    int SortRank = 0, bool External = false);

/// <summary>同一会话的草稿共用只读卡号索引。外部卡加入后仅替换索引，不重建草稿。</summary>
public sealed class DraftPool
{
    internal IReadOnlyDictionary<int, DraftCard> Cards { get; }
    private readonly int _packageCount;

    public DraftPool(IEnumerable<DraftCard> cards)
    {
        Cards = cards.ToDictionary(c => c.Id);
        _packageCount = Cards.Values.Count(c => !c.External);
    }

    internal void ValidateExtension(IReadOnlyDictionary<int, DraftCard> original)
    {
        // 仅能追加本地卡，已有卡只允许改变其在全池中的排序序号。
        if (_packageCount != original.Values.Count(c => !c.External))
            throw new InvalidDataException("不能修改包内卡池");
        foreach (var (id, card) in original)
            if (!Cards.TryGetValue(id, out var item) || item != (card with { SortRank = item.SortRank }))
                throw new InvalidDataException("不能替换已有卡片");
    }
}
