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

    // 只采信作者声明的伙伴、附加卡名与系列字段，不从翻译后的效果文推断规则。
    public static int[] Related(CardData card, IEnumerable<CardData> pool) =>
        [.. pool.Where(other => card.Id != other.Id && (References(card, other) || References(other, card)
            || card.AlsoCode > 0 && card.AlsoCode == other.AlsoCode || SharesSeries(card.Setcode, other.Setcode)))
            .Select(c => c.Id).Order()];

    private static bool References(CardData a, CardData b) =>
        a.First == b.Id || a.Second == b.Id || a.AlsoCode == b.Id;

    private static bool SharesSeries(long a, long b)
    {
        for (ulong x = (ulong)a; x != 0; x >>= 16)
            for (ulong y = (ulong)b; y != 0; y >>= 16)
                if ((x & 0xfff) != 0 && (x & 0xfff) == (y & 0xfff)) return true;
        return false;
    }
}
