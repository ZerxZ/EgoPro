using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外置 EraScript 卡组外观配件定义（来自 <c>data/cosmetics/*.erc</c> 的 <c>cosmetic("id")</c> 块）。
/// <paramref name="Kind"/> 取值为 <c>case</c> / <c>protector</c> / <c>field</c> / <c>mate</c>。
/// </summary>
public sealed record EraCosmeticDef(
    string Id,
    int NumericId,
    string Kind,
    string Name,
    string AccentHex = "#56CFE1",
    string TexturePath = "",
    int SortOrder = 0,
    string SourceFile = "");
