using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("city", Description = "声明开放世界城市格子节点配置块。")]
public sealed partial class EgoCityErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";

    [EraConfigField(Aliases = ["region_tag"])]
    public string Region { get; set; } = "开放都市";

    public string Accent { get; set; } = "#38E1FF";
    public string Icon { get; set; } = "compass";
    public int TravelMinutes { get; set; } = 30;

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int? Order { get; set; }
    public int? GridX { get; set; }
    public int? GridY { get; set; }

    [EraConfigField(Aliases = ["x"])]
    public double? NodeX { get; set; }

    [EraConfigField(Aliases = ["y"])]
    public double? NodeY { get; set; }

    [EraConfigField(Aliases = ["connections"], AllowRemoveVerb = true)]
    public List<string> Links { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCityDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        int ord = Order ?? fallbackOrder;
        int defaultGx = ord switch { 0 => 1, 1 => 2, 2 => 1, _ => ord % 4 };
        int defaultGy = ord switch { 0 => 1, 1 => 1, 2 => 0, _ => ord / 4 };
        int gx = GridX ?? defaultGx;
        int gy = GridY ?? defaultGy;
        float nx = NodeX.HasValue ? (float)NodeX.Value : (gx + 0.5f) / 3f;
        float ny = NodeY.HasValue ? (float)NodeY.Value : (gy + 0.5f) / 2f;

        return new EraCityDef(
            CityId: id,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Subtitle: Subtitle,
            RegionTag: Region,
            AccentHex: Accent,
            IconKey: Icon,
            TravelMinutes: Math.Clamp(TravelMinutes, 0, 180),
            Description: Desc,
            SortOrder: ord,
            SourceFile: SourceFile,
            NodeX: Math.Clamp(nx, 0.06f, 0.94f),
            NodeY: Math.Clamp(ny, 0.08f, 0.92f),
            Links: Links.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            GridX: gx,
            GridY: gy);
    }
}

[EraConfig("district", Description = "声明城市内的片区格子节点配置块。")]
public sealed partial class EgoDistrictErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string City { get; set; } = "city_starlight";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Accent { get; set; } = "#38E1FF";
    public string Background { get; set; } = "";
    public int? GridX { get; set; }
    public int? GridY { get; set; }
    public string EntryRoom { get; set; } = "";
    public int? Order { get; set; }

    [EraConfigField(Aliases = ["x"])]
    public double? NodeX { get; set; }

    [EraConfigField(Aliases = ["y"])]
    public double? NodeY { get; set; }

    [EraConfigField(Aliases = ["connections"], AllowRemoveVerb = true)]
    public List<string> Links { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraDistrictDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        int ord = Order ?? fallbackOrder;
        int gx = GridX ?? (ord % 3);
        int gy = GridY ?? ((ord / 3) % 3);
        return new EraDistrictDef(
            DistrictId: id,
            CityId: City,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Subtitle: Subtitle,
            AccentHex: Accent,
            BackgroundKey: string.IsNullOrWhiteSpace(Background) ? id : Background,
            GridX: gx,
            GridY: gy,
            EntryRoomId: EntryRoom,
            SortOrder: ord,
            SourceFile: SourceFile,
            NodeX: NodeX.HasValue ? (float)NodeX.Value : -1f,
            NodeY: NodeY.HasValue ? (float)NodeY.Value : -1f,
            Links: Links.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }
}

[EraConfig("room", Description = "声明片区内的房间格子节点配置块。")]
public sealed partial class EgoRoomErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string District { get; set; } = "dist_starlight_city";
    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int GridX { get; set; } = 1;
    public int GridY { get; set; } = 1;
    public string Marker { get; set; } = ".";
    public bool CanSleep { get; set; }
    public bool HasShop { get; set; }
    public bool IsTransitHub { get; set; }

    [EraConfigField(Aliases = ["poi"], Symbolic = true)]
    public string PoiKind { get; set; } = "";

    [EraConfigField(Aliases = ["x"])]
    public double? NodeX { get; set; }

    [EraConfigField(Aliases = ["y"])]
    public double? NodeY { get; set; }

    [EraConfigField(Aliases = ["connections"], AllowRemoveVerb = true)]
    public List<string> Links { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraRoomDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraRoomDef(
            RoomId: id,
            DistrictId: District,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Description: Desc,
            GridX: GridX,
            GridY: GridY,
            MarkerGlyph: Marker,
            CanSleep: CanSleep,
            HasShop: HasShop,
            IsTransitHub: IsTransitHub,
            SourceFile: SourceFile,
            NodeX: NodeX.HasValue ? (float)NodeX.Value : -1f,
            NodeY: NodeY.HasValue ? (float)NodeY.Value : -1f,
            Links: Links.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            PoiKind: PoiKind);
    }
}

[EraConfig("biome_affix", Description = "声明每日肉鸽街区词缀配置块。")]
public sealed partial class EgoBiomeAffixErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["label", "name"])]
    public string Tag { get; set; } = "";

    public string Accent { get; set; } = "#FBBF24";
    public int DpBonusPct { get; set; }
    public int RepBonusPct { get; set; }
    public int FavorBonusPct { get; set; }
    public int StaminaDiscount { get; set; }
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraBiomeAffixDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(Tag)) return null;
        return new EraBiomeAffixDef(
            Id: id,
            Tag: Tag,
            AccentHex: Accent,
            DpBonusPercent: DpBonusPct,
            RepBonusPercent: RepBonusPct,
            FavorBonusPercent: FavorBonusPct,
            StaminaDiscount: StaminaDiscount,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}
