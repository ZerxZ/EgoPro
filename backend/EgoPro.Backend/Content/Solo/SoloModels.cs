using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 大厅单人模式传送门定义（来自 <c>data/solo/*.erc</c> 的 <c>solo_gate("id")</c> 块）。
/// </summary>
public sealed record EraSoloGateDef(
    string Id,
    string Title,
    string CategoryTag,
    string ShortSubtitle,
    string Overview,
    string AccentTopHex = "#103E56",
    string AccentBotHex = "#08162A",
    int CoverCardCode = 0,
    string PlayerDeckId = "",
    string BotDeckId = "",
    IReadOnlyList<int>? FeaturedCardCodes = null,
    bool IsExternalEraScript = false,
    bool HasNewAlert = false,
    string ModeKey = "single_1v1",
    int SortOrder = 0,
    string SourceFile = "")
{
    public IReadOnlyList<int> ResolvedFeaturedCards => FeaturedCardCodes ?? [];
}

/// <summary>
/// 外置 EraScript 大厅单人模式章节关卡节点定义（来自 <c>data/solo/*.erc</c> 的 <c>solo_node("id")</c> 块）。
/// </summary>
public sealed record EraSoloNodeDef(
    string Id,
    string GateId,
    string KindLabel,
    string NodeKind,
    string Glyph,
    int DifficultyStars,
    string Title,
    string Summary,
    string RewardLabel,
    int RewardDp = 0,
    string RewardPackId = "",
    int RewardCardCode = 0,
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 大厅日常/里程碑任务定义（来自 <c>data/missions/*.erc</c> 的 <c>mission("id")</c> 块）。
/// </summary>
public sealed record EraMissionDef(
    string Id,
    string Category,
    string Title,
    int Target,
    string RewardGlyph,
    string RewardText,
    string RightMeta,
    int InitialProgress = 0,
    int RewardDp = 0,
    string RewardPackId = "",
    int RewardCardCode = 0,
    int SortOrder = 0,
    string SourceFile = "");
