using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外部 EraScript 游戏工程元数据（来自 <c>data/project.erc</c> 的 <c>game("id")</c> 块）。
/// </summary>
public sealed record EraProjectDef(
    string Id,
    string Title,
    string Version,
    string Author,
    string Description,
    string StartCityId,
    string StartDistrictId,
    string StartRoomId,
    string DefaultPlayerDeckId,
    string DefaultBotDeckId,
    string DefaultLocale = "zh-CN",
    string SourceFile = "",
    string StoryStarterDeckId = "");
