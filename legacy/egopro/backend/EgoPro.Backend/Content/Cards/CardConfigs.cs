using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("card", Description = "声明原创或 Mod 卡片定义块（默认怪兽性别为无性别）。")]
public sealed partial class EgoCardErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public int Id { get; set; }
    public int Ot { get; set; } = 4;
    public long Setcode { get; set; }
    public int Type { get; set; } = 0x11;
    public int Level { get; set; }
    public int Race { get; set; }
    public int Attribute { get; set; }

    [EraConfigField(Aliases = ["attack"])]
    public int Atk { get; set; }

    [EraConfigField(Aliases = ["defense"])]
    public int Def { get; set; }

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Gender { get; set; } = "genderless";

    public string Script { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public int ResolvedId
    {
        get
        {
            if (Id > 0) return Id;
            string clean = Key.StartsWith("c", StringComparison.OrdinalIgnoreCase) && Key.Length > 1 ? Key[1..] : Key;
            return int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        }
    }

    public EraCardDef? ToDef()
    {
        int id = ResolvedId;
        if (id <= 0) return null;
        return new EraCardDef(
            Id: id,
            Ot: Ot,
            Setcode: Setcode,
            Type: Type,
            Level: Level,
            Race: Race,
            Attribute: Attribute,
            Attack: Atk,
            Defense: Def,
            Name: string.IsNullOrWhiteSpace(Name) ? $"Card #{id}" : Name,
            Desc: Desc,
            Gender: EraGenderRules.Parse(Gender, EraGender.Genderless),
            EffectScriptFile: Script,
            SourceFile: SourceFile);
    }
}

[EraConfig("deck", Description = "声明初始卡组或 NPC 预设构筑配置块。")]
public sealed partial class EgoDeckErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "";

    public string ShortTag { get; set; } = "+600DP";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int BonusDp { get; set; } = 600;
    public string Accent { get; set; } = "#38E1FF";

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Main { get; set; } = [];

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Extra { get; set; } = [];

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Side { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public void ApplyIntListEntries(IEnumerable<ConfigEntry> entries)
    {
        foreach (ConfigEntry e in entries)
        {
            switch (e.Key)
            {
                case "main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Set, e.Value); break;
                case "add_main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Add, e.Value); break;
                case "remove_main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Remove, e.Value); break;
                case "extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Set, e.Value); break;
                case "add_extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Add, e.Value); break;
                case "remove_extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Remove, e.Value); break;
                case "side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Set, e.Value); break;
                case "add_side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Add, e.Value); break;
                case "remove_side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Remove, e.Value); break;
            }
        }
    }

    public EraStarterDeckDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraStarterDeckDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            ShortTag: ShortTag,
            Description: Desc,
            BonusStartDp: Math.Max(0, BonusDp),
            AccentHex: Accent,
            MainCardCodes: [.. Main],
            ExtraCardCodes: [.. Extra],
            SideCardCodes: [.. Side],
            SourceFile: SourceFile);
    }
}
