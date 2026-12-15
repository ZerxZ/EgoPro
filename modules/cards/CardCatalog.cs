namespace EgoPro.Cards;

public static class CardCatalog
{
    // 依次归类怪兽、魔法、陷阱。类别相同时按等级和攻守降序，连接怪兽不比较守备。
    public static IEnumerable<CardData> InDeckOrder(IEnumerable<CardData> cards) =>
        cards.OrderBy(c => Group(c.Type)).ThenByDescending(c => c.Level)
            .ThenByDescending(c => c.Atk).ThenByDescending(c => (c.Type & 0x4000000) != 0 ? -2 : c.Def)
            .ThenBy(c => c.Attribute).ThenBy(c => c.Race).ThenBy(c => c.Id);

    private static int Group(int type)
    {
        if ((type & 1) != 0)
        {
            if ((type & 0x4000000) != 0) return 7;
            if ((type & 0x800000) != 0) return 6;
            if ((type & 0x2000) != 0) return 5;
            if ((type & 0x40) != 0) return 4;
            if ((type & 0x80) != 0) return 3;
            if ((type & 0x1000000) != 0) return 2;
            return (type & 0x20) != 0 ? 1 : 0;
        }
        if ((type & 2) != 0)
        {
            if ((type & 0x10000) != 0) return 11;
            if ((type & 0x20000) != 0) return 12;
            if ((type & 0x40000) != 0) return 13;
            if ((type & 0x80000) != 0) return 14;
            return (type & 0x80) != 0 ? 15 : 10;
        }
        return (type & 0x20000) != 0 ? 21 : (type & 0x100000) != 0 ? 22 : 20;
    }

    // 单张查询入口。批量生成工坊卡池时直接复用同一个 CardRelations。
    public static int[] Related(CardData card, IEnumerable<CardData> pool) =>
        new CardRelations(pool).Related(card);
}

/// <summary>按本次装载的卡池建立关联索引。只读声明字段，不从翻译后的卡文推断关系。</summary>
public sealed class CardRelations
{
    private readonly HashSet<int> _ids = [];
    private readonly Dictionary<int, List<int>> _partners = [];
    private readonly Dictionary<int, List<int>> _aliases = [];
    private readonly Dictionary<int, List<int>> _series = [];

    public CardRelations(IEnumerable<CardData> cards)
    {
        foreach (var card in cards)
        {
            _ids.Add(card.Id);
            Index(_partners, card.First, card.Id);
            Index(_partners, card.Second, card.Id);
            Index(_aliases, card.AlsoCode, card.Id);
            foreach (int series in Series(card.Setcode)) Index(_series, series, card.Id);
        }
    }

    public int[] Related(CardData card)
    {
        var matches = new HashSet<int>();
        if (_ids.Contains(card.First)) matches.Add(card.First);
        if (_ids.Contains(card.Second)) matches.Add(card.Second);
        if (_ids.Contains(card.AlsoCode)) matches.Add(card.AlsoCode);
        if (_partners.TryGetValue(card.Id, out var partners)) matches.UnionWith(partners);
        if (_aliases.TryGetValue(card.Id, out var aliases)) matches.UnionWith(aliases);
        // 即使原卡未装载，共用同一附加卡名的卡仍然互相关联。
        if (_aliases.TryGetValue(card.AlsoCode, out var shared)) matches.UnionWith(shared);
        foreach (int series in Series(card.Setcode))
            if (_series.TryGetValue(series, out var members)) matches.UnionWith(members);
        matches.Remove(card.Id);
        var result = matches.ToArray();
        Array.Sort(result);
        return result;
    }

    private static void Index(Dictionary<int, List<int>> index, int key, int id)
    {
        if (key <= 0) return;
        if (!index.TryGetValue(key, out var members)) index.Add(key, members = []);
        members.Add(id);
    }

    // 每个 16 位字段的低 12 位表示基础系列，高 4 位是子系列标记。
    private static IEnumerable<int> Series(long packed)
    {
        for (ulong bits = unchecked((ulong)packed); bits != 0; bits >>= 16)
        {
            int series = (int)(bits & 0xfff);
            if (series != 0) yield return series;
        }
    }
}
