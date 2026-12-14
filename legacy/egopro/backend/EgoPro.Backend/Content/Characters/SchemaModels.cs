using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 角色编辑器分类目录项（来自 <c>data/schema/*.erc</c> 的 <c>chara_category</c> / <c>talent_category</c> / <c>ability_group</c> 块）。
/// </summary>
public sealed record EraSchemaCategoryDef(
    string Id,
    string Domain,
    string Label,
    string ShortBadge,
    string Description,
    string AccentHex = "#38E1FF",
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 角色特质（<c>talent</c>）完整元数据定义（来自 <c>data/schema/*.erc</c> 或任意 Mod <c>.erc</c> 中的 <c>talent("key")</c> 块）。
/// </summary>
public sealed record EraTalentSchemaDef(
    string Key,
    string CategoryKey,
    string Name,
    string Description,
    string Kind,
    int Min = 0,
    int Max = 1,
    int DefaultInt = 0,
    string DefaultEnum = "",
    IReadOnlyList<string>? Values = null,
    IReadOnlyDictionary<string, string>? Labels = null,
    bool HideWhenDefault = true,
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 角色 0–9 级能力（<c>ability</c>）定义（来自 <c>data/schema/*.erc</c> 的 <c>ability("key")</c> 块）。
/// </summary>
public sealed record EraAbilitySchemaDef(
    string Key,
    string GroupKey,
    string Name,
    string Description,
    int MaxLevel = 9,
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 角色基础数值池 / 经验 / 刻印 / 日程槽位 / 标准表情定义（来自 <c>data/schema/*.erc</c> 的 <c>chara_stat("key")</c> 块）。
/// </summary>
public sealed record EraStatSchemaDef(
    string Key,
    string Domain,
    string Name,
    string Description,
    int DefaultValue = 0,
    int MaxValue = 999999,
    string DefaultPlace = "",
    int SortOrder = 0,
    string SourceFile = "");
