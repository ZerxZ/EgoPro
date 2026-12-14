using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 开放世界城市格子节点定义（来自 <c>data/world/**/*.erc</c> 的 <c>city("id")</c> 块）。
/// </summary>
public sealed record EraCityDef(
    string CityId,
    string Name,
    string Subtitle,
    string RegionTag,
    string AccentHex,
    string IconKey,
    int TravelMinutes,
    string Description,
    int SortOrder = 0,
    string SourceFile = "",
    float NodeX = 0.5f,
    float NodeY = 0.5f,
    IReadOnlyList<string>? Links = null,
    int GridX = 1,
    int GridY = 1)
{
    public float ResolvedNodeX => Math.Clamp(NodeX, 0.06f, 0.94f);
    public float ResolvedNodeY => Math.Clamp(NodeY, 0.08f, 0.92f);
    public IReadOnlyList<string> ResolvedLinks => Links ?? [];
}

/// <summary>
/// 城市内的无限扩展格子节点定义（来自 <c>data/world/**/*.erc</c> 的 <c>district("id")</c> 块）。
/// </summary>
public sealed record EraDistrictDef(
    string DistrictId,
    string CityId,
    string Name,
    string Subtitle,
    string AccentHex,
    string BackgroundKey,
    int GridX,
    int GridY,
    string EntryRoomId,
    int SortOrder = 0,
    string SourceFile = "",
    float NodeX = -1f,
    float NodeY = -1f,
    IReadOnlyList<string>? Links = null)
{
    public float ResolvedNodeX => NodeX >= 0f
        ? Math.Clamp(NodeX, 0.06f, 0.94f)
        : Math.Clamp((GridX + 0.5f) / 4f, 0.08f, 0.92f);

    public float ResolvedNodeY => NodeY >= 0f
        ? Math.Clamp(NodeY, 0.08f, 0.92f)
        : Math.Clamp((GridY + 0.5f) / 3f, 0.10f, 0.90f);

    public IReadOnlyList<string> ResolvedLinks => Links ?? [];
}

/// <summary>
/// 片区内的无限扩展房间格子节点定义（来自 <c>data/world/**/*.erc</c> 的 <c>room("id")</c> 块）。
/// </summary>
public sealed record EraRoomDef(
    string RoomId,
    string DistrictId,
    string Name,
    string Description,
    int GridX,
    int GridY,
    string MarkerGlyph,
    bool CanSleep = false,
    bool HasShop = false,
    bool IsTransitHub = false,
    string SourceFile = "",
    float NodeX = -1f,
    float NodeY = -1f,
    IReadOnlyList<string>? Links = null,
    string PoiKind = "")
{
    public float ResolvedNodeX => NodeX >= 0f
        ? Math.Clamp(NodeX, 0.08f, 0.92f)
        : Math.Clamp((GridX + 0.5f) / 3f, 0.10f, 0.90f);

    public float ResolvedNodeY => NodeY >= 0f
        ? Math.Clamp(NodeY, 0.10f, 0.90f)
        : Math.Clamp((GridY + 0.5f) / 3f, 0.12f, 0.88f);

    public IReadOnlyList<string> ResolvedLinks => Links ?? [];
}

/// <summary>
/// 外置 EraScript 每日肉鸽街区词缀定义（来自 <c>data/world/biome_affixes.erc</c> 的 <c>biome_affix("id")</c> 块）。
/// </summary>
public sealed record EraBiomeAffixDef(
    string Id,
    string Tag,
    string AccentHex = "#FBBF24",
    int DpBonusPercent = 0,
    int RepBonusPercent = 0,
    int FavorBonusPercent = 0,
    int StaminaDiscount = 0,
    int SortOrder = 0,
    string SourceFile = "");
