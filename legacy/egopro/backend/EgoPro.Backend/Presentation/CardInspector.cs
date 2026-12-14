using EgoPro.Backend.Content;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Presentation;

public readonly record struct CardInspectorData(int Type, int Attribute, int Race, int Level, int BaseLevel,
    int LinkMarker, int LeftScale, int RightScale, string Gender);

/// <summary>仅解码已公开的卡片字段。输入来自当前决斗视图，不查询隐藏卡片。</summary>
public static class CardInspector
{
    private static readonly (CardType Mask, string Id)[] Subtypes =
    [
        (CardType.Fusion, "fusion"), (CardType.Ritual, "ritual"), (CardType.Synchro, "synchro"),
        (CardType.Xyz, "xyz"), (CardType.Pendulum, "pendulum"), (CardType.Link, "link"), (CardType.Tuner, "tuner")
    ];

    private static readonly (CardLinkMarker Mask, string Icon)[] Markers =
    [
        (CardLinkMarker.TopLeft, "↖"), (CardLinkMarker.Top, "↑"), (CardLinkMarker.TopRight, "↗"),
        (CardLinkMarker.Left, "←"), (CardLinkMarker.Right, "→"),
        (CardLinkMarker.BottomLeft, "↙"), (CardLinkMarker.Bottom, "↓"), (CardLinkMarker.BottomRight, "↘")
    ];

    public static string AttributeLabel(EraGameContentSnapshot content, int mask) =>
        content.UiText("duel.card.attribute." + (Enum.GetName((CardAttribute)mask)?.ToLowerInvariant() ?? "unknown"));

    public static string Describe(EraGameContentSnapshot content, CardInspectorData card)
    {
        bool Has(CardType type) => (card.Type & (int)type) != 0;
        string Text(string suffix) => content.UiText("duel.card." + suffix);
        if (!Has(CardType.Monster))
        {
            if (Has(CardType.Spell))
                return Text(Has(CardType.QuickPlay) ? "spell.quick" : Has(CardType.Continuous) ? "spell.continuous"
                    : Has(CardType.Equip) ? "spell.equip" : Has(CardType.Field) ? "spell.field"
                    : Has(CardType.Ritual) ? "spell.ritual" : "spell.normal");
            if (Has(CardType.Trap))
                return Text(Has(CardType.Continuous) ? "trap.continuous" : Has(CardType.Counter) ? "trap.counter" : "trap.normal");
            return Text("other");
        }

        var tags = new List<string>();
        foreach (var (mask, id) in Subtypes)
            if (Has(mask)) tags.Add(Text(id));
        if (Has(CardType.Effect)) tags.Add(Text("effect"));
        else if (Has(CardType.Normal)) tags.Add(Text("normal"));

        string rank;
        if (Has(CardType.Link))
        {
            string arrows = string.Concat(Markers.Where(m => (card.LinkMarker & (int)m.Mask) != 0).Select(m => m.Icon));
            rank = content.FormatText("duel.card.link_rating", ("level", card.Level),
                ("arrows", arrows.Length == 0 ? "" : $"[{arrows}]")).TrimEnd();
        }
        else
        {
            bool changed = card.BaseLevel > 0 && card.Level > 0 && card.BaseLevel != card.Level;
            rank = content.FormatText(changed ? "duel.card.original" : "duel.card.level",
                ("symbol", Has(CardType.Xyz) ? "☆" : "★"), ("level", card.Level), ("base", card.BaseLevel));
            if (Has(CardType.Pendulum))
                rank += content.FormatText("duel.card.scale", ("left", card.LeftScale), ("right", card.RightScale));
        }

        return content.FormatText("duel.card.meta", ("attribute", AttributeLabel(content, card.Attribute)),
            ("race", Text("race." + (Enum.GetName((CardRace)card.Race)?.ToLowerInvariant() ?? "unknown"))),
            ("subtype", tags.Count > 0 ? string.Join("/", tags) : Text("monster")), ("rank", rank),
            ("gender", string.IsNullOrEmpty(card.Gender) ? Text("genderless") : card.Gender));
    }
}
