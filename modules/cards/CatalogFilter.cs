namespace EgoPro.Cards;

/// <summary>工坊完整卡池的筛选条件。保留未指定与显式输入零的区别。</summary>
public readonly record struct CardRange(int? Minimum = null, int? Maximum = null)
{
    public bool Active => Minimum.HasValue || Maximum.HasValue;
    public bool Contains(int value) => value >= (Minimum ?? 0) && value <= (Maximum ?? int.MaxValue);
}

public sealed record CatalogFilter(string Query = "", string Sort = "rank", int Limit = -1,
    string Type = "", int? Attribute = null, int? Race = null, CardRange Level = default,
    CardRange Attack = default, CardRange Defense = default, CardRange Scale = default)
{
    public static string Frame(CardData card) => card.Format switch
    {
        "monster" when (card.Type & 0x2000) != 0 => "synchro",
        "monster" when (card.Type & 0x40) != 0 => "fusion",
        "monster" when (card.Type & 0x80) != 0 => "ritual",
        "monster" when (card.Type & 0x10) != 0 => "normal",
        _ => card.Format
    };

    internal bool Accepts(CardData card, IReadOnlyDictionary<int, int> limits)
    {
        if (Limit >= 0 && limits.GetValueOrDefault(card.Id, card.Limit) != Limit) return false;
        bool pendulum = (card.Type & 0x1000000) != 0;
        bool monster = card.Format is not ("spell" or "trap");
        if (Type switch
        {
            "" => false, "pendulum" => !pendulum, "monster" => !monster, _ => Frame(card) != Type
        }) return false;
        if (!monster)
            return Attribute == null && Race == null && !Level.Active && !Attack.Active && !Defense.Active && !Scale.Active;
        if (Attribute.HasValue && Attribute != card.Attribute || Race.HasValue && Race != card.Race) return false;
        if (Level.Active && !Level.Contains(card.Level) || Attack.Active && !Attack.Contains(card.Atk)) return false;
        if (Defense.Active && (card.Format == "link" || !Defense.Contains(card.Def))) return false;
        return !Scale.Active || pendulum && (Scale.Contains(card.LeftScale) || Scale.Contains(card.RightScale));
    }
}
