using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript EgoAlterSphere 场地地块定义（来自 <c>data/altersphere/*.erc</c> 的 <c>field_tile("id")</c> 块，零 JSON 配置）。
/// </summary>
public sealed record EraFieldTileDef(
    string Id,
    string Name,
    string Subtitle,
    string AttributeKey,
    string FacilityKindKey,
    string AccentHex,
    string IconKey,
    IReadOnlyList<string> Tags,
    int BaseDpYield,
    int BaseRepYield,
    int BaseProsperity,
    int HazardLevel,
    string DuelFieldHookId,
    string DuelFieldSummary,
    IReadOnlyList<string> AttractedCharacterIds,
    IReadOnlyList<string> PreferredTimeSlots,
    string Description = "",
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript EgoAlterSphere 跨场地相邻反应定义（来自 <c>data/altersphere/*.erc</c> 的 <c>field_reaction("id")</c> 块，零 JSON 配置）。
/// </summary>
public sealed record EraFieldReactionDef(
    string Id,
    string Name,
    string KindKey,
    int Priority,
    string RequiredTagA,
    string RequiredTagB,
    string AccentHex,
    string Description,
    string DuelRuleId,
    string DuelRuleSummary,
    string ExplorationEffectSummary,
    int DpBonusDelta,
    int RepBonusDelta,
    int ProsperityBonusDelta,
    int HazardDelta,
    IReadOnlyList<string> AttractedCharacterTags,
    bool RestrictsGraveyard = false,
    bool AcceleratesFusion = false,
    bool AppliesWaterPressure = false,
    bool FlipsPolarityCost = false,
    bool RotatesStormState = false,
    bool EnablesMutantFusion = false,
    string SourceFile = "");
