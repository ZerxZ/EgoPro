using EraScript.Attributes;

namespace EgoPro.Cards;

[EraConfig("card")]
public sealed partial class CardData
{
    [EraConfigKey] public string Key { get; set; } = "";
    [EraConfigField(Localized = true)] public string Name { get; set; } = "";
    [EraConfigField(Localized = true)] public string Materials { get; set; } = "";
    [EraConfigField(Localized = true)] public string Restriction { get; set; } = "";
    [EraConfigField(IsArray = true, Localized = true)] public List<string> Effects { get; set; } = [];
    [EraIgnore] public string Desc { get; internal set; } = "";
    [EraConfigField(Localized = true)] public string Requirement { get; set; } = "";
    [EraConfigField(Localized = true)] public string Resolution { get; set; } = "";
    public string Gender { get; set; } = "genderless";
    public int Id { get; set; }
    public string Print { get; set; } = "";
    public string Credit { get; set; } = "";
    [EraIgnore] public string? AddonId { get; internal set; }
    public int Limit { get; set; } = 3;
    public int First { get; set; }
    public int Second { get; set; }
    public int AlsoCode { get; set; }
    public string Ability { get; set; } = "";
    // 仅用于搭档智能保护。未声明时，不假定发动效果会保留己方场上的卡。
    public bool KeepsField { get; set; }
    // 单效果卡的固定发动费用，0 表示未声明。实际支付仍由 OCG Lua 决定。
    public int ActivationLpCost { get; set; }
    // 支付发动时当前 LP 的一半（向下取整）。与正的固定费用互斥。
    public bool ActivationLpHalf { get; set; }
    public int Ot { get; set; }
    public long Setcode { get; set; }
    public int Type { get; set; }
    public int LeftScale { get; set; }
    public int RightScale { get; set; }
    [EraConfigField(Localized = true)] public string PendulumEffect { get; set; } = "";
    public int LinkMarkers { get; set; }
    public int Race { get; set; }
    public int Attribute { get; set; }
    public int Level { get; set; }
    public int Atk { get; set; }
    public int Def { get; set; }

    [EraIgnore]
    public string Format => Type switch
    {
        var t when (t & 2) != 0 => "spell",
        var t when (t & 4) != 0 => "trap",
        var t when (t & 0x4000000) != 0 => "link",
        var t when (t & 0x800000) != 0 => "rank",
        _ => "monster"
    };
}
