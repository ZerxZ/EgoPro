using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("schema_category", Aliases = ["chara_category", "talent_category", "ability_group"], Description = "声明角色编辑器归类目录项配置块。")]
public sealed partial class EgoSchemaCategoryErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Domain { get; set; } = "chara";

    public string Label { get; set; } = "";
    public string ShortBadge { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public string Accent { get; set; } = "#38E1FF";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraSchemaCategoryDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraSchemaCategoryDef(
            Id: Key,
            Domain: Domain.Trim().ToLowerInvariant(),
            Label: string.IsNullOrWhiteSpace(Label) ? Key : Label,
            ShortBadge: string.IsNullOrWhiteSpace(ShortBadge) ? Label : ShortBadge,
            Description: Desc,
            AccentHex: Accent,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("talent", BuiltIn = true, Description = "声明角色素質/特质 Schema 配置块（支持 bool / graded / enum 三形态）。")]
[EraConfigCompositeVerb("set_range", "min", "max", Description = "设置 graded 特质最小/最大取值范围")]

public sealed partial class EgoTalentErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Name { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Category { get; set; } = "mind";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int? Order { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "bool";

    public int? Min { get; set; }
    public int? Max { get; set; }

    [EraConfigField(Symbolic = true)]
    public object? Default { get; set; }

    [EraConfigField(Symbolic = true, AllowRemoveVerb = true)]
    public List<string> Values { get; set; } = [];

    public Dictionary<string, string> Labels { get; set; } = new(StringComparer.Ordinal);
    public bool Hidden { get; set; }
    public bool? HideDefault { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraTalentSchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        string normKind = (Kind ?? "").Trim().ToLowerInvariant() switch
        {
            "graded" or "int" => "graded",
            "enum" => "enum",
            "bool" => "bool",
            _ => Values.Count > 0 ? "enum" : ((Min.HasValue || Max.HasValue) ? "graded" : "bool"),
        };

        int defInt = Default switch
        {
            int iv => iv,
            long lv => (int)lv,
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pv) => pv,
            _ => 0,
        };
        string defEnum = Default switch
        {
            string s => s,
            _ => Values.Count > 0 ? Values[0] : "",
        };
        bool hideWhenDefault = HideDefault ?? (normKind != "enum");

        return new EraTalentSchemaDef(
            Key: Key,
            CategoryKey: string.IsNullOrWhiteSpace(Category) ? "mind" : Category,
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            Kind: normKind,
            Min: Min ?? 0,
            Max: Max ?? (normKind == "graded" ? 1 : 1),
            DefaultInt: defInt,
            DefaultEnum: defEnum,
            Values: Values.Count > 0 ? [.. Values] : null,
            Labels: Labels.Count > 0 ? new Dictionary<string, string>(Labels, StringComparer.Ordinal) : null,
            HideWhenDefault: hideWhenDefault,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("ability", Description = "声明角色 0-9 级能力元数据配置块。")]
public sealed partial class EgoAbilitySchemaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Group { get; set; } = "duel_abl";

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int MaxLevel { get; set; } = 9;
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraAbilitySchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraAbilitySchemaDef(
            Key: Key,
            GroupKey: Group,
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            MaxLevel: Math.Max(1, MaxLevel),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("chara_stat", Description = "声明角色基础数值池/经验/刻印/标准表情/日程槽位配置块。")]
public sealed partial class EgoStatSchemaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Domain { get; set; } = "base";

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int DefaultVal { get; set; }
    public int MaxVal { get; set; } = 999999;
    public string DefaultPlace { get; set; } = "";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraStatSchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraStatSchemaDef(
            Key: Key,
            Domain: Domain.Trim().ToLowerInvariant(),
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            DefaultValue: DefaultVal,
            MaxValue: MaxVal,
            DefaultPlace: DefaultPlace,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}
