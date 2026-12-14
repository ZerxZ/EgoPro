using EraScript.Attributes;

namespace EgoPro.Cards;

[EraConfig("card")]
public sealed partial class CardData
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Materials { get; set; } = "";
    public string Restriction { get; set; } = "";
    [EraConfigField(IsArray = true)] public List<string> Effects { get; set; } = [];
    [EraIgnore] public string Desc { get; internal set; } = "";
    public string Requirement { get; set; } = "";
    public string Resolution { get; set; } = "";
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
    public int Ot { get; set; }
    public long Setcode { get; set; }
    public int Type { get; set; }
    public int LeftScale { get; set; }
    public int RightScale { get; set; }
    public string PendulumEffect { get; set; } = "";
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
