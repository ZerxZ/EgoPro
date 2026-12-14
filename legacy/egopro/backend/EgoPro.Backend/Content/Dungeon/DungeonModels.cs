using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 肉鸽迷宫遗物定义（来自 <c>data/dungeon/*.erc</c> 的 <c>dungeon_relic("id")</c> 块）。
/// </summary>
public sealed record EraDungeonRelicDef(
    string Id,
    string Name,
    string Description,
    string IconKey = "gem",
    string AccentHex = "#E6C682",
    int Price = 160,
    int MaxLpBonus = 0,
    int PostWinHeal = 0,
    int StartHandBonus = 0,
    float DpBonusMultiplier = 0f,
    string SourceFile = "",
    string ShortTag = "");

/// <summary>
/// 外置 EraScript 肉鸽迷宫未知奇遇定义（来自 <c>data/dungeon/*.erc</c> 的 <c>dungeon_mystery("id")</c> 块）。
/// </summary>
public sealed record EraDungeonMysteryDef(
    string Id,
    string Title,
    string Body,
    string OptionALabel,
    string OptionBLabel,
    string OptionCLabel = "",
    string SourceFile = "",
    string OptionADesc = "",
    string OptionBDesc = "",
    string OptionCDesc = "");

/// <summary>
/// 外置 EraScript 肉鸽迷宫敌方决斗者定义（来自 <c>data/dungeon/*.erc</c> 的 <c>dungeon_enemy("id")</c> 块）。
/// </summary>
public sealed record EraDungeonEnemyDef(
    string Id,
    string Tier,
    string Name,
    string NodeTitle,
    string BotDeckId,
    string SourceFile = "");
