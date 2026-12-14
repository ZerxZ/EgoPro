using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 剧情事件挂钩定义（来自 <c>data/world/**/*.erc</c> 或 <c>data/story/*.erc</c> 的 <c>story_event("id")</c> 块）。
/// </summary>
public sealed record EraStoryEventDef(
    string Id,
    string Title,
    string CityId,
    string DistrictId,
    string RoomId,
    string Trigger,
    string RequiredFlag,
    int RequiredFavor,
    string ScriptFunction,
    string Description,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 叙事司仪（Storyteller）配置定义（来自 <c>data/storytellers/*.erc</c>）。
/// </summary>
public sealed record EraStorytellerDef(
    string Id,
    string Name,
    string ShortLabel,
    string Subtitle,
    string AccentHex = "#38E1FF",
    float BaseIntervalSeconds = 46f,
    float IntervalVarianceSeconds = 10f,
    int WeightRaid = 20,
    int WeightDropPod = 24,
    int WeightCaravan = 20,
    int WeightLeagueBounty = 18,
    int WeightMediation = 18,
    int WeightResonance = 16,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 动态都市电报/事件模板定义（来自 <c>data/storytellers/*.erc</c>）。
/// </summary>
public sealed record EraIncidentTemplateDef(
    string Id,
    string Kind,
    string Title,
    string ShortLabel,
    string Body,
    string Urgency = "neutral_gold",
    string AccentHex = "#38E1FF",
    IReadOnlyList<string>? Actors = null,
    int RewardDp = 160,
    int RewardReputation = 8,
    bool RequiresDuel = false,
    string BotDeckId = "builtin:vanguard_leon",
    string ActionLabel = "前往处理",
    string ScriptHook = "",
    string SourceFile = "",
    string PoiKind = "",
    int RewardCardMin = 0,
    int RewardCardMax = 0,
    string RewardRarity = "SR",
    float DurationSeconds = 220f);
