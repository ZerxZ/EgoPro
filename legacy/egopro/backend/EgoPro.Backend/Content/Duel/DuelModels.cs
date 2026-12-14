using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 决斗赌约规则定义（来自 <c>data/duel/*.erc</c> 的 <c>duel_wager("id")</c> 块）。
/// </summary>
public sealed record EraDuelWagerDef(
    string Id,
    string KindKey,
    string Label,
    string ShortBadge,
    string AccentHex,
    string RewardSummary,
    string RiskSummary,
    int WinDpBonus = 0,
    int WinRepBonus = 0,
    int WinFavorBonus = 0,
    int LoseDpPenalty = 0,
    int LoseStaminaPenalty = 0,
    int LoseSpiritPenalty = 0,
    bool GrantsBonusCardOnWin = false,
    string WinCardRarity = "R",
    bool BoostsSpiritUnlock = false,
    IReadOnlyList<string>? Aliases = null,
    int SortOrder = 0,
    string SourceFile = "")
{
    public IReadOnlyList<string> ResolvedAliases => Aliases ?? [];
}

/// <summary>
/// 外置 EraScript 卡灵决斗绑定定义（来自 <c>data/duel/*.erc</c> 的 <c>card_spirit("id")</c> 块）。
/// </summary>
public sealed record EraCardSpiritDef(
    string Id,
    int CardCode,
    string DisplayName,
    string Archetype,
    string AccentHex = "#38E1FF",
    string LinkedNpcId = "",
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 指定素材召唤连携定义（来自 <c>data/duel/*.erc</c> 的 <c>material_combo("id")</c> 块）。
/// </summary>
public sealed record EraMaterialComboDef(
    string Id,
    int TargetCardCode,
    IReadOnlyList<int> MaterialCodes,
    string ComboTitle,
    string AccentHex,
    string SpeakerName,
    string KojoLine,
    string SourceFile = "");
