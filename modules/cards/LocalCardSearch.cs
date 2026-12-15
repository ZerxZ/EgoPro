namespace EgoPro.Cards;

/// <summary>已挂载的只读目录。翻页复用上一条查询的命中顺序，不复制卡文。</summary>
public sealed class LocalCardSearch(IReadOnlyList<CardData> cards)
{
    private string _kind = "", _query = "";
    private IReadOnlyList<CardData>? _results;

    public IReadOnlyList<CardData> Find(string kind, string query)
    {
        query = query.Trim();
        if (kind == _kind && query == _query) return _results ?? cards;
        if (query.Length > 128 || kind is not ("" or "monster" or "spell" or "trap")) return [];
        bool number = query.Length > 0 && query.All(char.IsAsciiDigit);
        _kind = kind;
        _query = query;
        _results = kind == "" && query == "" ? cards : cards.Where(Matches).ToArray();
        return _results;

        bool Matches(CardData card)
        {
            if (kind != "" && kind != (card.Format is "spell" or "trap" ? card.Format : "monster")) return false;
            return query.Length == 0 || (number && card.Id.ToString("D8").Contains(query, StringComparison.Ordinal))
                || card.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (card.Effects.Count > 0 && card.Effects[0].Contains(query, StringComparison.OrdinalIgnoreCase));
        }
    }
}
