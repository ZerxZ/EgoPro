using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("field_tile", Description = "声明 EgoAlterSphere 可自由改图的场地魔法地块配置块（零 JSON）。")]
public sealed partial class EgoFieldTileErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";

    [EraConfigField(Aliases = ["attr"], Symbolic = true)]
    public string Attribute { get; set; } = "light";

    [EraConfigField(Aliases = ["facility"], Symbolic = true)]
    public string FacilityKind { get; set; } = "sanctuary";

    public string Accent { get; set; } = "#38E1FF";
    public string Icon { get; set; } = "map";

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> Tags { get; set; } = [];

    [EraConfigField(Aliases = ["dp_yield"])]
    public int BaseDpYield { get; set; } = 60;

    [EraConfigField(Aliases = ["rep_yield"])]
    public int BaseRepYield { get; set; } = 8;

    [EraConfigField(Aliases = ["prosperity"])]
    public int BaseProsperity { get; set; } = 14;

    public int HazardLevel { get; set; } = 1;
    public string DuelFieldHook { get; set; } = "";
    public string DuelFieldSummary { get; set; } = "";

    [EraConfigField(Aliases = ["attracted_charas"], AllowRemoveVerb = true)]
    public List<string> AttractedCharacters { get; set; } = [];

    [EraConfigField(Aliases = ["time_slots"], AllowRemoveVerb = true)]
    public List<string> PreferredTimeSlots { get; set; } = [];

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraFieldTileDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraFieldTileDef(
            Id: id.Trim(),
            Name: string.IsNullOrWhiteSpace(Name) ? id.Trim() : Name.Trim(),
            Subtitle: Subtitle.Trim(),
            AttributeKey: string.IsNullOrWhiteSpace(Attribute) ? "light" : Attribute.Trim(),
            FacilityKindKey: string.IsNullOrWhiteSpace(FacilityKind) ? "sanctuary" : FacilityKind.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#38E1FF" : Accent.Trim(),
            IconKey: string.IsNullOrWhiteSpace(Icon) ? "map" : Icon.Trim(),
            Tags: Tags.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            BaseDpYield: BaseDpYield,
            BaseRepYield: BaseRepYield,
            BaseProsperity: BaseProsperity,
            HazardLevel: HazardLevel,
            DuelFieldHookId: string.IsNullOrWhiteSpace(DuelFieldHook) ? $"field_{id.Trim()}" : DuelFieldHook.Trim(),
            DuelFieldSummary: DuelFieldSummary.Trim(),
            AttractedCharacterIds: AttractedCharacters.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            PreferredTimeSlots: PreferredTimeSlots.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Description: Desc.Trim(),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("field_reaction", Description = "声明 EgoAlterSphere 跨场地正交相邻融合/冲突反应规则配置块（零 JSON）。")]
public sealed partial class EgoFieldReactionErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "fusion";

    public int Priority { get; set; } = 50;

    [EraConfigField(Aliases = ["tag_a"])]
    public string RequiredTagA { get; set; } = "";

    [EraConfigField(Aliases = ["tag_b"])]
    public string RequiredTagB { get; set; } = "";

    public string Accent { get; set; } = "#FBBF24";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public string DuelRuleId { get; set; } = "";
    public string DuelRuleSummary { get; set; } = "";
    public string ExplorationSummary { get; set; } = "";
    public int DpBonusDelta { get; set; }
    public int RepBonusDelta { get; set; }
    public int ProsperityBonusDelta { get; set; }
    public int HazardDelta { get; set; }

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> AttractedTags { get; set; } = [];

    public bool RestrictsGraveyard { get; set; }
    public bool AcceleratesFusion { get; set; }
    public bool AppliesWaterPressure { get; set; }
    public bool FlipsPolarityCost { get; set; }
    public bool RotatesStormState { get; set; }
    public bool EnablesMutantFusion { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraFieldReactionDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(RequiredTagA) || string.IsNullOrWhiteSpace(RequiredTagB))
            return null;
        return new EraFieldReactionDef(
            Id: id.Trim(),
            Name: string.IsNullOrWhiteSpace(Name) ? id.Trim() : Name.Trim(),
            KindKey: string.IsNullOrWhiteSpace(Kind) ? "fusion" : Kind.Trim(),
            Priority: Priority,
            RequiredTagA: RequiredTagA.Trim(),
            RequiredTagB: RequiredTagB.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#FBBF24" : Accent.Trim(),
            Description: Desc.Trim(),
            DuelRuleId: string.IsNullOrWhiteSpace(DuelRuleId) ? $"rule_{id.Trim()}" : DuelRuleId.Trim(),
            DuelRuleSummary: DuelRuleSummary.Trim(),
            ExplorationEffectSummary: ExplorationSummary.Trim(),
            DpBonusDelta: DpBonusDelta,
            RepBonusDelta: RepBonusDelta,
            ProsperityBonusDelta: ProsperityBonusDelta,
            HazardDelta: HazardDelta,
            AttractedCharacterTags: AttractedTags.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RestrictsGraveyard: RestrictsGraveyard,
            AcceleratesFusion: AcceleratesFusion,
            AppliesWaterPressure: AppliesWaterPressure,
            FlipsPolarityCost: FlipsPolarityCost,
            RotatesStormState: RotatesStormState,
            EnablesMutantFusion: EnablesMutantFusion,
            SourceFile: SourceFile);
    }
}
