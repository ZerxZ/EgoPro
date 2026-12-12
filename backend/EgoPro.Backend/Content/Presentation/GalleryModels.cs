using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript CG 图鉴与事件 CG 条目定义（来自 <c>data/cg/*.erc</c> 或 <c>mods/&lt;id&gt;/data/cg/*.erc</c> 的 <c>cg("id")</c> 块）。
/// </summary>
public sealed record EraCgDef(
    string Id,
    string Title,
    string Subtitle,
    string Category,
    string CharacterId,
    string CharacterLabel,
    string ImagePath,
    string ThumbnailPath,
    string Description,
    string UnlockHint,
    string AccentHex = "#38E1FF",
    bool UnlockedByDefault = false,
    bool SafeForStream = true,
    int SortOrder = 0,
    string SourceFile = "",
    string ModId = "");
