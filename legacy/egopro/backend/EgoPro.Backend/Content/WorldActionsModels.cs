using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 行动分类页签定义（来自 <c>data/actions/*.erc</c> 或 <c>World.register_command_category</c>）。
/// </summary>
public sealed record EraCommandCategoryDef(
    string Id,
    string Label,
    string IconKey = "star",
    string AccentHex = "#38E1FF",
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 行动按钮定义（来自 <c>data/actions/*.erc</c> 或 <c>World.register_command</c>）。
/// 核心行动（<c>[100]~[500]</c>）与 Mod 剧本行动（<c>[600+]</c>）在同一声明式配置模型下 100% 同权可配。
/// </summary>
public sealed record EraCommandDef(
    string Id,
    int Code,
    string CategoryId,
    string Label,
    string Subtitle,
    string IconKey = "sparkles",
    string AccentHex = "#38E1FF",
    bool IsHighlight = false,
    bool RequireNpc = false,
    bool RequireShop = false,
    bool RequireSleep = false,
    int MinStamina = 0,
    int MinDp = 0,
    string ScriptHook = "",
    int SortOrder = 50,
    string SourceFile = "",
    IReadOnlyList<string>? ExtraCategories = null,
    bool ShowInRadial = false,
    string ActionKey = "",
    string TargetParam = "")
{
    public IReadOnlyList<string> ResolvedExtraCategories => ExtraCategories ?? [];
}
