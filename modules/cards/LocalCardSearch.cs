namespace EgoPro.Cards;

/// <summary>已挂载的只读目录。翻页复用上一条查询的命中顺序，不复制卡文。</summary>
public sealed class LocalCardSearch(IReadOnlyList<CardData> cards)
{
    private string _kind = "", _query = "";
    private IReadOnlyList<CardData>? _results;
    private CatalogFilter? _filter;
    private IReadOnlyDictionary<int, int>? _limits;
    private IReadOnlyList<CardData>? _filtered;
    private Func<CardData, string>? _traits;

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
            return query.Length == 0 || (number && CodeContains(card.Id, query))
                || card.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (card.Effects.Count > 0 && card.Effects[0].Contains(query, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>输入已按 CardCatalog 排序且卡号唯一。翻页只读上次命中，不生成卡图或复制效果文本。</summary>
    public IReadOnlyList<CardData> Find(CatalogFilter filter, IReadOnlyDictionary<int, int> limits,
        Func<CardData, string> translatedTraits)
    {
        if (_filter == filter && ReferenceEquals(limits, _limits) && _traits == translatedTraits && _filtered != null)
            return _filtered;
        string query = filter.Query;
        bool number = query.Length > 0 && query.All(char.IsAsciiDigit);
        var matches = cards.Where(Matches);
        _filtered = filter.Sort switch
        {
            "id" => matches.OrderBy(c => c.Id).ToArray(),
            "name" => matches.OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Id).ToArray(),
            "level" => matches.OrderByDescending(c => c.Level).ThenBy(c => c.Id).ToArray(),
            "atk" => matches.OrderByDescending(c => c.Atk).ThenBy(c => c.Id).ToArray(),
            "def" => matches.OrderByDescending(c => c.Def).ThenBy(c => c.Id).ToArray(),
            _ => filter == new CatalogFilter() ? cards : matches.ToArray()
        };
        _filter = filter;
        _limits = limits;
        _traits = translatedTraits;
        return _filtered;

        bool Matches(CardData card)
        {
            if (!filter.Accepts(card, limits)) return false;
            if (query.Length == 0 || Has(card.Name) || number && CodeContains(card.Id, query)) return true;
            if (Has(card.Desc) || Has(card.PendulumEffect) || Has(card.Materials)
                || Has(card.Requirement) || Has(card.Resolution) || Has(card.Restriction)) return true;
            foreach (string effect in card.Effects)
                if (Has(effect)) return true;
            return Has(translatedTraits(card));
        }

        bool Has(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private static bool CodeContains(int id, string query)
    {
        Span<char> digits = stackalloc char[11];
        return id.TryFormat(digits, out int length, "D8") && digits[..length].IndexOf(query.AsSpan()) >= 0;
    }
}
