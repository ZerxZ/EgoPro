using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

/// <summary>
/// 辅助读取 <c>EraConfigGenerator</c> 之外的整数列表（如卡组卡密列表、指定素材卡号列表）。
/// </summary>
internal static class ErcIntListHelper
{
    public static void ApplyIntList(List<int> target, CollectionOp op, EraExpr expr)
    {
        var items = ReadInts(expr);
        switch (op)
        {
            case CollectionOp.Set:
                target.Clear();
                target.AddRange(items);
                break;
            case CollectionOp.Add:
                target.AddRange(items);
                break;
            case CollectionOp.Remove:
                foreach (int v in items)
                    target.Remove(v);
                break;
        }
    }

    public static List<int> ReadInts(EraExpr expr)
    {
        if (TryReadSingleInt(expr, out int single))
            return [single];
        if (expr is not ArrayLiteralExpr arr)
            return [];

        var list = new List<int>(arr.Elements.Count);
        foreach (ArrayElement el in arr.Elements)
        {
            if (!el.IsSpread && TryReadSingleInt(el.Expression, out int iv))
                list.Add(iv);
        }
        return list;
    }

    public static bool TryReadSingleInt(EraExpr expr, out int value)
    {
        if (EraConfigAstReader.TryReadInt(expr, out value))
            return true;
        if (expr is StringLiteralExpr s && TryParseLongOrHex(s.Value, out long parsed))
        {
            value = (int)parsed;
            return true;
        }
        value = 0;
        return false;
    }

    public static bool TryParseLongOrHex(string raw, out long value)
    {
        string s = raw.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return long.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}

// =============================================================================
// 1. Project & Multi-City Roguelike Open-World Configs
// =============================================================================

[EraConfig("game", BuiltIn = true, KeyOptional = true, AllowExtends = false, Description = "声明 EgoPro 游戏工程全局元数据配置块。")]
public sealed partial class EgoProjectErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    [EraConfigField(Aliases = ["id"])]
    public string ProjectId { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "EgoPro";

    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "Creator";

    [EraConfigField(Aliases = ["desc"])]
    public string Description { get; set; } = "";

    public string StartCity { get; set; } = "city_starlight";
    public string StartDistrict { get; set; } = "dist_starlight_city";
    public string StartRoom { get; set; } = "city_hall";
    public string DefaultPlayerDeck { get; set; } = "builtin:ego_resonance";
    public string DefaultBotDeck { get; set; } = "builtin:vanguard_leon";
    public string DefaultLocale { get; set; } = "zh-CN";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraProjectDef ToDef()
    {
        string id = !string.IsNullOrWhiteSpace(ProjectId) ? ProjectId : (!string.IsNullOrWhiteSpace(Key) ? Key : "egopro_starlight");
        return new EraProjectDef(
            Id: id,
            Title: Title,
            Version: Version,
            Author: Author,
            Description: Description,
            StartCityId: StartCity,
            StartDistrictId: StartDistrict,
            StartRoomId: StartRoom,
            DefaultPlayerDeckId: DefaultPlayerDeck,
            DefaultBotDeckId: DefaultBotDeck,
            DefaultLocale: DefaultLocale,
            SourceFile: SourceFile);
    }
}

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

// =============================================================================
// 2. Character, Card, Deck & Story Event Configs
// =============================================================================

[EraConfig("chara", BuiltIn = true, Description = "声明角色或卡灵档案配置块（严格遵循四性别规范）。")]
public sealed partial class EgoCharaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["call_name"])]
    public string ShortName { get; set; } = "";

    public string Monogram { get; set; } = "";
    public string Title { get; set; } = "决斗者";

    [EraConfigField(Symbolic = true)]
    public string Gender { get; set; } = "genderless";

    public string Avatar { get; set; } = "";

    [EraConfigField(Aliases = ["color"])]
    public string Accent { get; set; } = "#38E1FF";

    public string Deck { get; set; } = "builtin:starlight_aria";
    public string DeckName { get; set; } = "星光魔导";
    public string HomeCity { get; set; } = "city_starlight";
    public string HomeDistrict { get; set; } = "dist_starlight_city";
    public string HomeRoom { get; set; } = "starlight_duel_hall";
    public int Favor { get; set; } = 20;
    public int Mood { get; set; } = 78;
    public bool IsSpirit { get; set; }
    public int CardCode { get; set; }
    public string UnlockHint { get; set; } = "";
    public string Personality { get; set; } = "温和理性";

    [EraConfigField(Aliases = ["desc", "description"])]
    public string Bio { get; set; } = "";

    [EraConfigField(IsArray = true, Symbolic = true, RecurseSymbolicObject = true, AllowRemoveVerb = true)]
    [EraConfigMapVerb("set_talent", KeyParam = "key", ValueParam = "value", OptionalBoolDefault = true, SymbolicValue = true)]
    public Dictionary<string, object?> Talents { get; set; } = new(StringComparer.Ordinal);

    public string Outfit { get; set; } = "日常常服";
    public string Kojo { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCharaDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        string name = string.IsNullOrWhiteSpace(Name) ? id : Name;
        string shortName = string.IsNullOrWhiteSpace(ShortName) ? name : ShortName;
        string mono = !string.IsNullOrWhiteSpace(Monogram) ? Monogram : (shortName.Length > 0 ? shortName[..1] : "?");
        EraGender gender = EraGenderRules.Parse(Gender, EraGender.Genderless);

        var talentList = new List<string>(Talents.Count);
        foreach (var (tk, tv) in Talents)
        {
            if (tv is false) continue;
            talentList.Add(tk);
        }

        return new EraCharaDef(
            Id: id,
            Name: name,
            ShortName: shortName,
            Monogram: mono,
            Title: Title,
            Gender: gender,
            AvatarKey: string.IsNullOrWhiteSpace(Avatar) ? id : Avatar,
            AccentHex: Accent,
            PreferredDeckId: Deck,
            PreferredDeckName: DeckName,
            HomeCityId: HomeCity,
            HomeDistrictId: HomeDistrict,
            HomeRoomId: HomeRoom,
            StartFavor: Math.Clamp(Favor, 0, 100),
            StartMood: Math.Clamp(Mood, 0, 100),
            IsCardSpirit: IsSpirit,
            LinkedCardCode: CardCode,
            UnlockHint: UnlockHint,
            Personality: Personality,
            Bio: Bio,
            Talents: talentList,
            OutfitLabel: Outfit,
            KojoScript: Kojo,
            SourceFile: SourceFile);
    }
}

[EraConfig("card", Description = "声明原创或 Mod 卡片定义块（默认怪兽性别为无性别）。")]
public sealed partial class EgoCardErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public int Id { get; set; }
    public int Ot { get; set; } = 4;
    public long Setcode { get; set; }
    public int Type { get; set; } = 0x11;
    public int Level { get; set; }
    public int Race { get; set; }
    public int Attribute { get; set; }

    [EraConfigField(Aliases = ["attack"])]
    public int Atk { get; set; }

    [EraConfigField(Aliases = ["defense"])]
    public int Def { get; set; }

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Gender { get; set; } = "genderless";

    public string Script { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public int ResolvedId
    {
        get
        {
            if (Id > 0) return Id;
            string clean = Key.StartsWith("c", StringComparison.OrdinalIgnoreCase) && Key.Length > 1 ? Key[1..] : Key;
            return int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        }
    }

    public EraCardDef? ToDef()
    {
        int id = ResolvedId;
        if (id <= 0) return null;
        return new EraCardDef(
            Id: id,
            Ot: Ot,
            Setcode: Setcode,
            Type: Type,
            Level: Level,
            Race: Race,
            Attribute: Attribute,
            Attack: Atk,
            Defense: Def,
            Name: string.IsNullOrWhiteSpace(Name) ? $"Card #{id}" : Name,
            Desc: Desc,
            Gender: EraGenderRules.Parse(Gender, EraGender.Genderless),
            EffectScriptFile: Script,
            SourceFile: SourceFile);
    }
}

[EraConfig("deck", Description = "声明初始卡组或 NPC 预设构筑配置块。")]
public sealed partial class EgoDeckErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "";

    public string ShortTag { get; set; } = "+600DP";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int BonusDp { get; set; } = 600;
    public string Accent { get; set; } = "#38E1FF";

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Main { get; set; } = [];

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Extra { get; set; } = [];

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Side { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public void ApplyIntListEntries(IEnumerable<ConfigEntry> entries)
    {
        foreach (ConfigEntry e in entries)
        {
            switch (e.Key)
            {
                case "main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Set, e.Value); break;
                case "add_main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Add, e.Value); break;
                case "remove_main": ErcIntListHelper.ApplyIntList(Main, CollectionOp.Remove, e.Value); break;
                case "extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Set, e.Value); break;
                case "add_extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Add, e.Value); break;
                case "remove_extra": ErcIntListHelper.ApplyIntList(Extra, CollectionOp.Remove, e.Value); break;
                case "side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Set, e.Value); break;
                case "add_side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Add, e.Value); break;
                case "remove_side": ErcIntListHelper.ApplyIntList(Side, CollectionOp.Remove, e.Value); break;
            }
        }
    }

    public EraStarterDeckDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraStarterDeckDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            ShortTag: ShortTag,
            Description: Desc,
            BonusStartDp: Math.Max(0, BonusDp),
            AccentHex: Accent,
            MainCardCodes: [.. Main],
            ExtraCardCodes: [.. Extra],
            SideCardCodes: [.. Side],
            SourceFile: SourceFile);
    }
}

[EraConfig("story_event", Description = "声明开放世界剧情事件触发挂钩配置块。")]
public sealed partial class EgoStoryEventErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string City { get; set; } = "";
    public string District { get; set; } = "";
    public string Room { get; set; } = "";
    public string Trigger { get; set; } = "enter_room";
    public string RequireFlag { get; set; } = "";
    public int RequireFavor { get; set; }

    [EraConfigField(Aliases = ["script_fn"])]
    public string Handler { get; set; } = "";

    public string Desc { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraStoryEventDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraStoryEventDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            CityId: City,
            DistrictId: District,
            RoomId: Room,
            Trigger: Trigger,
            RequiredFlag: RequireFlag,
            RequiredFavor: RequireFavor,
            ScriptFunction: Handler,
            Description: Desc,
            SourceFile: SourceFile);
    }
}

// =============================================================================
// 3. Exploration Commands & Storytellers
// =============================================================================

[EraConfig("command_category", Description = "声明探索界面行动分类页签配置块。")]
public sealed partial class EgoCommandCategoryErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Label { get; set; } = "";

    public string Icon { get; set; } = "star";
    public string Accent { get; set; } = "#38E1FF";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCommandCategoryDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraCommandCategoryDef(
            Id: id,
            Label: string.IsNullOrWhiteSpace(Label) ? id : Label,
            IconKey: Icon,
            AccentHex: Accent,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("command", Description = "声明探索界面行动按钮配置块（核心指令与 Mod 指令同权）。")]
public sealed partial class EgoCommandErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public int? Code { get; set; }
    public string Category { get; set; } = "all";

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> ExtraCategories { get; set; } = [];

    [EraConfigField(Aliases = ["name"])]
    public string Label { get; set; } = "";

    public string Subtitle { get; set; } = "";
    public string Icon { get; set; } = "sparkles";
    public string Accent { get; set; } = "#38E1FF";
    public bool Highlight { get; set; }
    public bool RequireNpc { get; set; }
    public bool RequireShop { get; set; }
    public bool RequireSleep { get; set; }
    public int MinStamina { get; set; }
    public int MinDp { get; set; }

    [EraConfigField(Aliases = ["handler"])]
    public string ScriptHook { get; set; } = "";

    public string ActionKey { get; set; } = "";
    public string TargetParam { get; set; } = "";
    public bool ShowInRadial { get; set; }
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public int ResolvedCode(int fallbackIndex) => Code ?? (700 + fallbackIndex);

    public EraCommandDef? ToDef(int fallbackIndex)
    {
        string id = !string.IsNullOrWhiteSpace(Id) ? Id : Key;
        int code = ResolvedCode(fallbackIndex);
        if (string.IsNullOrWhiteSpace(id) && code <= 0) return null;
        string cleanId = string.IsNullOrWhiteSpace(id) ? $"cmd_{code}" : id;
        return new EraCommandDef(
            Id: cleanId,
            Code: code,
            CategoryId: Category,
            Label: string.IsNullOrWhiteSpace(Label) ? cleanId : Label,
            Subtitle: Subtitle,
            IconKey: Icon,
            AccentHex: Accent,
            IsHighlight: Highlight,
            RequireNpc: RequireNpc,
            RequireShop: RequireShop,
            RequireSleep: RequireSleep,
            MinStamina: MinStamina,
            MinDp: MinDp,
            ScriptHook: ScriptHook,
            SortOrder: Order ?? (20 + fallbackIndex),
            SourceFile: SourceFile,
            ExtraCategories: [.. ExtraCategories],
            ShowInRadial: ShowInRadial,
            ActionKey: ActionKey,
            TargetParam: TargetParam);
    }
}

[EraConfig("storyteller", Description = "声明都市叙事司仪节奏与事件权重配置块。")]
public sealed partial class EgoStorytellerErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ShortLabel { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Accent { get; set; } = "#38E1FF";
    public double BaseInterval { get; set; } = 46.0;
    public double Variance { get; set; } = 10.0;
    public int WeightRaid { get; set; } = 20;
    public int WeightDropPod { get; set; } = 24;
    public int WeightCaravan { get; set; } = 20;
    public int WeightBounty { get; set; } = 18;
    public int WeightMediation { get; set; } = 18;
    public int WeightResonance { get; set; } = 16;

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraStorytellerDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        string name = string.IsNullOrWhiteSpace(Name) ? id : Name;
        return new EraStorytellerDef(
            Id: id,
            Name: name,
            ShortLabel: string.IsNullOrWhiteSpace(ShortLabel) ? name : ShortLabel,
            Subtitle: Subtitle,
            AccentHex: Accent,
            BaseIntervalSeconds: (float)BaseInterval,
            IntervalVarianceSeconds: (float)Variance,
            WeightRaid: WeightRaid,
            WeightDropPod: WeightDropPod,
            WeightCaravan: WeightCaravan,
            WeightLeagueBounty: WeightBounty,
            WeightMediation: WeightMediation,
            WeightResonance: WeightResonance,
            SourceFile: SourceFile);
    }
}

[EraConfig("incident_template", Description = "声明动态都市电报/事件模板配置块。")]
public sealed partial class EgoIncidentTemplateErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "drop_pod";
    public string Title { get; set; } = "";
    public string ShortLabel { get; set; } = "";
    public string Body { get; set; } = "";
    public string Urgency { get; set; } = "neutral_gold";
    public string Accent { get; set; } = "#38E1FF";

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> Actors { get; set; } = [];

    public int RewardDp { get; set; } = 160;
    public int RewardRep { get; set; } = 8;
    public bool RequiresDuel { get; set; }
    public string BotDeck { get; set; } = "builtin:vanguard_leon";
    public string ActionLabel { get; set; } = "前往处理";
    public string ScriptHook { get; set; } = "";
    public string PoiKind { get; set; } = "";
    public int RewardCardMin { get; set; }
    public int RewardCardMax { get; set; }
    public string RewardRarity { get; set; } = "SR";
    public double Duration { get; set; } = 220.0;

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraIncidentTemplateDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraIncidentTemplateDef(
            Id: id,
            Kind: Kind,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            ShortLabel: string.IsNullOrWhiteSpace(ShortLabel) ? id : ShortLabel,
            Body: Body,
            Urgency: Urgency,
            AccentHex: Accent,
            Actors: [.. Actors],
            RewardDp: RewardDp,
            RewardReputation: RewardRep,
            RequiresDuel: RequiresDuel,
            BotDeckId: BotDeck,
            ActionLabel: ActionLabel,
            ScriptHook: ScriptHook,
            SourceFile: SourceFile,
            PoiKind: PoiKind,
            RewardCardMin: RewardCardMin,
            RewardCardMax: RewardCardMax,
            RewardRarity: RewardRarity,
            DurationSeconds: (float)Duration);
    }
}

// =============================================================================
// 4. Roguelike Dungeon Tower & Flagship Card Shop Configs
// =============================================================================

[EraConfig("dungeon_relic", Description = "声明肉鸽迷宫遗物配置块。")]
public sealed partial class EgoDungeonRelicErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ShortTag { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public string Icon { get; set; } = "gem";
    public string Accent { get; set; } = "#E6C682";
    public int Price { get; set; } = 160;
    public int MaxLpBonus { get; set; }
    public int PostWinHeal { get; set; }
    public int StartHandBonus { get; set; }
    public double DpMult { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraDungeonRelicDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonRelicDef(
            Id: id,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Description: Desc,
            IconKey: Icon,
            AccentHex: Accent,
            Price: Price,
            MaxLpBonus: MaxLpBonus,
            PostWinHeal: PostWinHeal,
            StartHandBonus: StartHandBonus,
            DpBonusMultiplier: (float)DpMult,
            SourceFile: SourceFile,
            ShortTag: ShortTag);
    }
}

[EraConfig("dungeon_mystery", Description = "声明肉鸽迷宫未知奇遇事件配置块。")]
public sealed partial class EgoDungeonMysteryErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string OptionA { get; set; } = "";
    public string OptionADesc { get; set; } = "";
    public string OptionB { get; set; } = "";
    public string OptionBDesc { get; set; } = "";
    public string OptionC { get; set; } = "";
    public string OptionCDesc { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraDungeonMysteryDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonMysteryDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            Body: Body,
            OptionALabel: OptionA,
            OptionBLabel: OptionB,
            OptionCLabel: OptionC,
            SourceFile: SourceFile,
            OptionADesc: OptionADesc,
            OptionBDesc: OptionBDesc,
            OptionCDesc: OptionCDesc);
    }
}

[EraConfig("dungeon_enemy", Description = "声明肉鸽迷宫敌方决斗者配置块。")]
public sealed partial class EgoDungeonEnemyErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Tier { get; set; } = "normal";

    public string Name { get; set; } = "";
    public string Title { get; set; } = "常规决斗室";
    public string Deck { get; set; } = "builtin:vanguard_leon";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraDungeonEnemyDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDungeonEnemyDef(
            Id: id,
            Tier: Tier,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            NodeTitle: Title,
            BotDeckId: Deck,
            SourceFile: SourceFile);
    }
}

[EraConfig("shop_pack", Aliases = ["booster_pack", "card_pack"], Description = "声明卡店批发补充包配置块。")]
public sealed partial class EgoShopPackErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public int Cost { get; set; } = 80;
    public int CardsPerPack { get; set; } = 5;

    [EraConfigField(Symbolic = true)]
    public string MinRarity { get; set; } = "R";

    public string Accent { get; set; } = "#38BDF8";
    public int DefaultQuota { get; set; } = 8;
    public string PoolTag { get; set; } = "general";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraShopPackDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopPackDef(
            Id: id,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Subtitle: Subtitle,
            Cost: Cost,
            CardsPerPack: CardsPerPack,
            GuaranteedMinRarity: MinRarity,
            AccentHex: Accent,
            DefaultQuota: DefaultQuota,
            PoolTag: PoolTag,
            SourceFile: SourceFile);
    }
}

[EraConfig("shop_tier", Description = "声明卡店星级扩建蓝图配置块。")]
public sealed partial class EgoShopTierErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public int? Level { get; set; }
    public string Title { get; set; } = "";
    public int ShelfCapacity { get; set; } = 4;
    public int MaxCustomers { get; set; } = 3;
    public int UpgradeCost { get; set; }
    public int RequiredRep { get; set; }
    public double PriceTolerance { get; set; }
    public string Perk { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public int ResolvedLevel(int fallbackLevel) => Level ?? fallbackLevel;

    public EraShopTierDef? ToDef(int fallbackLevel)
    {
        int level = ResolvedLevel(fallbackLevel);
        if (level <= 0) return null;
        string id = !string.IsNullOrWhiteSpace(Id) ? Id : (!string.IsNullOrWhiteSpace(Key) ? Key : $"tier_{level}");
        return new EraShopTierDef(
            Id: id,
            Level: level,
            Title: string.IsNullOrWhiteSpace(Title) ? $"Lv.{level} 星辉卡店" : Title,
            ShelfCapacity: ShelfCapacity,
            MaxCustomers: MaxCustomers,
            UpgradeCost: UpgradeCost,
            RequiredReputation: RequiredRep,
            PriceToleranceBonus: (float)PriceTolerance,
            PerkSummary: Perk,
            SourceFile: SourceFile);
    }
}

[EraConfig("shop_facility", Description = "声明卡店装潢与专项经营设施配置块。")]
public sealed partial class EgoShopFacilityErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "店铺设施";
    public string Subtitle { get; set; } = "";
    public string Icon { get; set; } = "sparkles";
    public string Accent { get; set; } = "#38BDF8";
    public int MaxLevel { get; set; } = 3;
    public int BaseCost { get; set; } = 280;
    public int CostStep { get; set; } = 340;
    public int EffectPerLevel { get; set; } = 6;
    public string EffectUnit { get; set; } = "%";
    public int UnlockShopLevel { get; set; } = 1;

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraShopFacilityDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopFacilityDef(
            Id: id,
            Name: string.IsNullOrWhiteSpace(Name) ? id : Name,
            Category: Category,
            Subtitle: Subtitle,
            IconKey: Icon,
            AccentHex: Accent,
            MaxLevel: MaxLevel,
            BaseCost: BaseCost,
            CostStep: CostStep,
            EffectPerLevel: EffectPerLevel,
            EffectUnit: EffectUnit,
            UnlockShopLevel: UnlockShopLevel,
            SourceFile: SourceFile);
    }
}

[EraConfig("shop_customer", Description = "声明卡店顾客原型画像配置块。")]
public sealed partial class EgoShopCustomerErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Accent { get; set; } = "#38BDF8";
    public string Hair { get; set; } = "#FDE047";
    public string Cloak { get; set; } = "#1E3A8A";
    public double BaseMult { get; set; } = 0.96;
    public double MaxMult { get; set; } = 1.24;
    public double Patience { get; set; } = 45.0;
    public string BotDeck { get; set; } = "builtin:vanguard_leon";

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> Names { get; set; } = [];

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> BrowseLines { get; set; } = [];

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraShopCustomerDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraShopCustomerDef(
            Id: id,
            Label: string.IsNullOrWhiteSpace(Label) ? id : Label,
            AccentHex: Accent,
            HairHex: Hair,
            CloakHex: Cloak,
            BaseWillingMult: (float)BaseMult,
            MaxWillingMult: (float)MaxMult,
            PatienceSeconds: (float)Patience,
            BotDeckId: BotDeck,
            Names: [.. Names],
            BrowseLines: [.. BrowseLines],
            SourceFile: SourceFile);
    }
}

// =============================================================================
// 5. Duel Wagers, Card Spirits, Material Combos & Cosmetics
// =============================================================================

[EraConfig("duel_wager", Description = "声明探索模式赛前决斗赌约规则配置块。")]
public sealed partial class EgoDuelWagerErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "friendly";

    public string Label { get; set; } = "";
    public string ShortBadge { get; set; } = "";
    public string Accent { get; set; } = "#38E1FF";
    public string RewardSummary { get; set; } = "";
    public string RiskSummary { get; set; } = "";
    public int WinDp { get; set; }
    public int WinRep { get; set; }
    public int WinFavor { get; set; }
    public int LoseDp { get; set; }
    public int LoseStamina { get; set; }
    public int LoseSpirit { get; set; }
    public bool GrantsCard { get; set; }

    [EraConfigField(Symbolic = true)]
    public string CardRarity { get; set; } = "R";

    public bool BoostsSpiritUnlock { get; set; }

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> Aliases { get; set; } = [];

    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraDuelWagerDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraDuelWagerDef(
            Id: id,
            KindKey: string.IsNullOrWhiteSpace(Kind) ? id : Kind,
            Label: string.IsNullOrWhiteSpace(Label) ? id : Label,
            ShortBadge: ShortBadge,
            AccentHex: Accent,
            RewardSummary: RewardSummary,
            RiskSummary: RiskSummary,
            WinDpBonus: WinDp,
            WinRepBonus: WinRep,
            WinFavorBonus: WinFavor,
            LoseDpPenalty: LoseDp,
            LoseStaminaPenalty: LoseStamina,
            LoseSpiritPenalty: LoseSpirit,
            GrantsBonusCardOnWin: GrantsCard,
            WinCardRarity: CardRarity,
            BoostsSpiritUnlock: BoostsSpiritUnlock,
            Aliases: [.. Aliases],
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("card_spirit", Description = "声明卡号与卡灵人格/角色绑定配置块。")]
public sealed partial class EgoCardSpiritErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public int CardCode { get; set; }

    [EraConfigField(Aliases = ["name"])]
    public string DisplayName { get; set; } = "";

    [EraConfigField(Symbolic = true, Aliases = ["personality"])]
    public string Archetype { get; set; } = "elegant";

    public string Accent { get; set; } = "#38E1FF";
    public string LinkedNpc { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCardSpiritDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || CardCode <= 0) return null;
        return new EraCardSpiritDef(
            Id: id,
            CardCode: CardCode,
            DisplayName: string.IsNullOrWhiteSpace(DisplayName) ? id : DisplayName,
            Archetype: Archetype,
            AccentHex: Accent,
            LinkedNpcId: LinkedNpc,
            SourceFile: SourceFile);
    }
}

[EraConfig("material_combo", Description = "声明决斗中指定素材召唤连携演出规则配置块。")]
public sealed partial class EgoMaterialComboErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public int TargetCard { get; set; }

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> Materials { get; set; } = [];

    [EraConfigField(Aliases = ["title"])]
    public string ComboTitle { get; set; } = "";

    public string Accent { get; set; } = "#E6C682";
    public string Speaker { get; set; } = "";
    public string KojoLine { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public void ApplyIntListEntries(IEnumerable<ConfigEntry> entries)
    {
        foreach (ConfigEntry e in entries)
        {
            switch (e.Key)
            {
                case "materials" or "required_materials":
                    ErcIntListHelper.ApplyIntList(Materials, CollectionOp.Set, e.Value);
                    break;
                case "add_materials":
                    ErcIntListHelper.ApplyIntList(Materials, CollectionOp.Add, e.Value);
                    break;
                case "remove_materials":
                    ErcIntListHelper.ApplyIntList(Materials, CollectionOp.Remove, e.Value);
                    break;
            }
        }
    }

    public EraMaterialComboDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || TargetCard <= 0 || Materials.Count == 0) return null;
        return new EraMaterialComboDef(
            Id: id,
            TargetCardCode: TargetCard,
            MaterialCodes: [.. Materials],
            ComboTitle: ComboTitle,
            AccentHex: Accent,
            SpeakerName: Speaker,
            KojoLine: KojoLine,
            SourceFile: SourceFile);
    }
}

[EraConfig("cosmetic", Description = "声明卡组外观配件（卡盒/卡套/场地/桌宠）配置块。")]
public sealed partial class EgoCosmeticErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public int NumericId { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "case";

    public string Name { get; set; } = "";
    public string Accent { get; set; } = "#56CFE1";
    public string TexturePath { get; set; } = "";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraCosmeticDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraCosmeticDef(
            Id: Key,
            NumericId: NumericId,
            Kind: Kind.Trim().ToLowerInvariant(),
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            AccentHex: Accent,
            TexturePath: TexturePath,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

// =============================================================================
// 6. Lobby Solo Mode Gates, Nodes & Missions
// =============================================================================

[EraConfig("solo_gate", Description = "声明大厅单人模式篇章传送门配置块。")]
public sealed partial class EgoSoloGateErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string CategoryTag { get; set; } = "";
    public string ShortSubtitle { get; set; } = "";
    public string Overview { get; set; } = "";
    public string AccentTop { get; set; } = "#103E56";
    public string AccentBot { get; set; } = "#08162A";
    public int CoverCard { get; set; }
    public string PlayerDeck { get; set; } = "";
    public string BotDeck { get; set; } = "";

    [EraConfigField(IsArray = true, AllowRemoveVerb = true)]
    public List<int> FeaturedCards { get; set; } = [];

    public bool IsExternalEraScript { get; set; }
    public bool HasNewAlert { get; set; }
    public string ModeKey { get; set; } = "single_1v1";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public void ApplyIntListEntries(IEnumerable<ConfigEntry> entries)
    {
        foreach (ConfigEntry e in entries)
        {
            switch (e.Key)
            {
                case "featured_cards":
                    ErcIntListHelper.ApplyIntList(FeaturedCards, CollectionOp.Set, e.Value);
                    break;
                case "add_featured_cards":
                    ErcIntListHelper.ApplyIntList(FeaturedCards, CollectionOp.Add, e.Value);
                    break;
                case "remove_featured_cards":
                    ErcIntListHelper.ApplyIntList(FeaturedCards, CollectionOp.Remove, e.Value);
                    break;
            }
        }
    }

    public EraSoloGateDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraSoloGateDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            CategoryTag: CategoryTag,
            ShortSubtitle: ShortSubtitle,
            Overview: Overview,
            AccentTopHex: AccentTop,
            AccentBotHex: AccentBot,
            CoverCardCode: CoverCard,
            PlayerDeckId: PlayerDeck,
            BotDeckId: BotDeck,
            FeaturedCardCodes: [.. FeaturedCards],
            IsExternalEraScript: IsExternalEraScript,
            HasNewAlert: HasNewAlert,
            ModeKey: ModeKey,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("solo_node", Description = "声明大厅单人模式篇章章节关卡节点配置块。")]
public sealed partial class EgoSoloNodeErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Gate { get; set; } = "";
    public string KindLabel { get; set; } = "决斗";

    [EraConfigField(Symbolic = true)]
    public string NodeKind { get; set; } = "duel";

    public string Glyph { get; set; } = "⚔";
    public int Stars { get; set; } = 1;
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string RewardLabel { get; set; } = "";
    public int RewardDp { get; set; }
    public string RewardPack { get; set; } = "";
    public int RewardCard { get; set; }
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraSoloNodeDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(Gate)) return null;
        return new EraSoloNodeDef(
            Id: id,
            GateId: Gate,
            KindLabel: KindLabel,
            NodeKind: NodeKind,
            Glyph: Glyph,
            DifficultyStars: Math.Clamp(Stars, 1, 5),
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            Summary: Summary,
            RewardLabel: RewardLabel,
            RewardDp: Math.Max(0, RewardDp),
            RewardPackId: RewardPack,
            RewardCardCode: Math.Max(0, RewardCard),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("mission", Description = "声明大厅日常与里程碑挑战任务配置块。")]
public sealed partial class EgoMissionErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Category { get; set; } = "daily";

    public string Title { get; set; } = "";
    public int Target { get; set; } = 1;
    public int InitialProgress { get; set; }
    public string RewardGlyph { get; set; } = "✦";
    public string RewardText { get; set; } = "";
    public string RightMeta { get; set; } = "";
    public int RewardDp { get; set; }
    public string RewardPack { get; set; } = "";
    public int RewardCard { get; set; }
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraMissionDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraMissionDef(
            Id: id,
            Category: Category,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            Target: Math.Max(1, Target),
            RewardGlyph: RewardGlyph,
            RewardText: RewardText,
            RightMeta: RightMeta,
            InitialProgress: Math.Max(0, InitialProgress),
            RewardDp: Math.Max(0, RewardDp),
            RewardPackId: RewardPack,
            RewardCardCode: Math.Max(0, RewardCard),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

// =============================================================================
// 7. Character Schema Metadata Configs (Categories, Abilities, Base/Exp/Mark/Schedule)
// =============================================================================

[EraConfig("schema_category", Aliases = ["chara_category", "talent_category", "ability_group"], Description = "声明角色编辑器归类目录项配置块。")]
public sealed partial class EgoSchemaCategoryErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Domain { get; set; } = "chara";

    public string Label { get; set; } = "";
    public string ShortBadge { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public string Accent { get; set; } = "#38E1FF";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraSchemaCategoryDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraSchemaCategoryDef(
            Id: Key,
            Domain: Domain.Trim().ToLowerInvariant(),
            Label: string.IsNullOrWhiteSpace(Label) ? Key : Label,
            ShortBadge: string.IsNullOrWhiteSpace(ShortBadge) ? Label : ShortBadge,
            Description: Desc,
            AccentHex: Accent,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("talent", BuiltIn = true, Description = "声明角色素質/特质 Schema 配置块（支持 bool / graded / enum 三形态）。")]
[EraConfigCompositeVerb("set_range", "min", "max", Description = "设置 graded 特质最小/最大取值范围")]
public sealed partial class EgoTalentErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Name { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Category { get; set; } = "mind";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int? Order { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "bool";

    public int? Min { get; set; }
    public int? Max { get; set; }

    [EraConfigField(Symbolic = true)]
    public object? Default { get; set; }

    [EraConfigField(Symbolic = true, AllowRemoveVerb = true)]
    public List<string> Values { get; set; } = [];

    public Dictionary<string, string> Labels { get; set; } = new(StringComparer.Ordinal);
    public bool Hidden { get; set; }
    public bool? HideDefault { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraTalentSchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        string normKind = (Kind ?? "").Trim().ToLowerInvariant() switch
        {
            "graded" or "int" => "graded",
            "enum" => "enum",
            "bool" => "bool",
            _ => Values.Count > 0 ? "enum" : ((Min.HasValue || Max.HasValue) ? "graded" : "bool"),
        };

        int defInt = Default switch
        {
            int iv => iv,
            long lv => (int)lv,
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pv) => pv,
            _ => 0,
        };
        string defEnum = Default switch
        {
            string s => s,
            _ => Values.Count > 0 ? Values[0] : "",
        };
        bool hideWhenDefault = HideDefault ?? (normKind != "enum");

        return new EraTalentSchemaDef(
            Key: Key,
            CategoryKey: string.IsNullOrWhiteSpace(Category) ? "mind" : Category,
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            Kind: normKind,
            Min: Min ?? 0,
            Max: Max ?? (normKind == "graded" ? 1 : 1),
            DefaultInt: defInt,
            DefaultEnum: defEnum,
            Values: Values.Count > 0 ? [.. Values] : null,
            Labels: Labels.Count > 0 ? new Dictionary<string, string>(Labels, StringComparer.Ordinal) : null,
            HideWhenDefault: hideWhenDefault,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("ability", Description = "声明角色 0-9 级能力元数据配置块。")]
public sealed partial class EgoAbilitySchemaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Group { get; set; } = "duel_abl";

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int MaxLevel { get; set; } = 9;
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraAbilitySchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraAbilitySchemaDef(
            Key: Key,
            GroupKey: Group,
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            MaxLevel: Math.Max(1, MaxLevel),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("chara_stat", Description = "声明角色基础数值池/经验/刻印/标准表情/日程槽位配置块。")]
public sealed partial class EgoStatSchemaErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }

    [EraConfigField(Symbolic = true)]
    public string Domain { get; set; } = "base";

    public string Name { get; set; } = "";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int DefaultVal { get; set; }
    public int MaxVal { get; set; } = 999999;
    public string DefaultPlace { get; set; } = "";
    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraStatSchemaDef? ToDef(int fallbackOrder)
    {
        if (string.IsNullOrWhiteSpace(Key)) return null;
        return new EraStatSchemaDef(
            Key: Key,
            Domain: Domain.Trim().ToLowerInvariant(),
            Name: string.IsNullOrWhiteSpace(Name) ? Key : Name,
            Description: Desc,
            DefaultValue: DefaultVal,
            MaxValue: MaxVal,
            DefaultPlace: DefaultPlace,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

// =============================================================================
// 11. Event CG & Gallery Catalog Configs (data/cg/*.erc & mods/*/data/cg/*.erc)
// =============================================================================

[EraConfig("cg", Description = "声明事件 CG 与鉴赏室图鉴条目配置块。")]
public sealed partial class EgoCgErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Category { get; set; } = "story";

    [EraConfigField(Aliases = ["character_id", "chara"])]
    public string Character { get; set; } = "";

    public string CharacterLabel { get; set; } = "";

    [EraConfigField(Aliases = ["path", "image_path", "file"])]
    public string Image { get; set; } = "";

    [EraConfigField(Aliases = ["thumb", "thumbnail_path"])]
    public string Thumbnail { get; set; } = "";

    [EraConfigField(Aliases = ["description", "summary"])]
    public string Desc { get; set; } = "";

    [EraConfigField(Aliases = ["hint"])]
    public string UnlockHint { get; set; } = "";

    public string Accent { get; set; } = "#38E1FF";

    [EraConfigField(Aliases = ["unlocked", "default_unlocked"])]
    public bool UnlockedByDefault { get; set; }

    [EraConfigField(Aliases = ["safe"])]
    public bool SafeForStream { get; set; } = true;

    public int? Order { get; set; }
    public string ModId { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCgDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraCgDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            Subtitle: Subtitle,
            Category: string.IsNullOrWhiteSpace(Category) ? "story" : Category.Trim().ToLowerInvariant(),
            CharacterId: Character.Trim(),
            CharacterLabel: CharacterLabel.Trim(),
            ImagePath: Image.Trim(),
            ThumbnailPath: string.IsNullOrWhiteSpace(Thumbnail) ? Image.Trim() : Thumbnail.Trim(),
            Description: Desc.Trim(),
            UnlockHint: UnlockHint.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#38E1FF" : Accent.Trim(),
            UnlockedByDefault: UnlockedByDefault,
            SafeForStream: SafeForStream,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile,
            ModId: ModId.Trim());
    }
}

// =============================================================================
// 12. EgoAlterSphere Field Tile & Cross-Field Reaction Configs (data/altersphere/*.erc)
// =============================================================================

[EraConfig("field_tile", Description = "声明 EgoAlterSphere 可自由改图的场地魔法地块配置块（零 JSON）。")]
public sealed partial class EgoFieldTileErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";

    [EraConfigField(Aliases = ["attr"], Symbolic = true)]
    public string Attribute { get; set; } = "light";

    [EraConfigField(Aliases = ["facility"], Symbolic = true)]
    public string FacilityKind { get; set; } = "sanctuary";

    public string Accent { get; set; } = "#38E1FF";
    public string Icon { get; set; } = "map";

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> Tags { get; set; } = [];

    [EraConfigField(Aliases = ["dp_yield"])]
    public int BaseDpYield { get; set; } = 60;

    [EraConfigField(Aliases = ["rep_yield"])]
    public int BaseRepYield { get; set; } = 8;

    [EraConfigField(Aliases = ["prosperity"])]
    public int BaseProsperity { get; set; } = 14;

    public int HazardLevel { get; set; } = 1;
    public string DuelFieldHook { get; set; } = "";
    public string DuelFieldSummary { get; set; } = "";

    [EraConfigField(Aliases = ["attracted_charas"], AllowRemoveVerb = true)]
    public List<string> AttractedCharacters { get; set; } = [];

    [EraConfigField(Aliases = ["time_slots"], AllowRemoveVerb = true)]
    public List<string> PreferredTimeSlots { get; set; } = [];

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public int? Order { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraFieldTileDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraFieldTileDef(
            Id: id.Trim(),
            Name: string.IsNullOrWhiteSpace(Name) ? id.Trim() : Name.Trim(),
            Subtitle: Subtitle.Trim(),
            AttributeKey: string.IsNullOrWhiteSpace(Attribute) ? "light" : Attribute.Trim(),
            FacilityKindKey: string.IsNullOrWhiteSpace(FacilityKind) ? "sanctuary" : FacilityKind.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#38E1FF" : Accent.Trim(),
            IconKey: string.IsNullOrWhiteSpace(Icon) ? "map" : Icon.Trim(),
            Tags: Tags.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            BaseDpYield: BaseDpYield,
            BaseRepYield: BaseRepYield,
            BaseProsperity: BaseProsperity,
            HazardLevel: HazardLevel,
            DuelFieldHookId: string.IsNullOrWhiteSpace(DuelFieldHook) ? $"field_{id.Trim()}" : DuelFieldHook.Trim(),
            DuelFieldSummary: DuelFieldSummary.Trim(),
            AttractedCharacterIds: AttractedCharacters.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            PreferredTimeSlots: PreferredTimeSlots.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Description: Desc.Trim(),
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile);
    }
}

[EraConfig("field_reaction", Description = "声明 EgoAlterSphere 跨场地正交相邻融合/冲突反应规则配置块（零 JSON）。")]
public sealed partial class EgoFieldReactionErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Kind { get; set; } = "fusion";

    public int Priority { get; set; } = 50;

    [EraConfigField(Aliases = ["tag_a"])]
    public string RequiredTagA { get; set; } = "";

    [EraConfigField(Aliases = ["tag_b"])]
    public string RequiredTagB { get; set; } = "";

    public string Accent { get; set; } = "#FBBF24";

    [EraConfigField(Aliases = ["description"])]
    public string Desc { get; set; } = "";

    public string DuelRuleId { get; set; } = "";
    public string DuelRuleSummary { get; set; } = "";
    public string ExplorationSummary { get; set; } = "";
    public int DpBonusDelta { get; set; }
    public int RepBonusDelta { get; set; }
    public int ProsperityBonusDelta { get; set; }
    public int HazardDelta { get; set; }

    [EraConfigField(AllowRemoveVerb = true)]
    public List<string> AttractedTags { get; set; } = [];

    public bool RestrictsGraveyard { get; set; }
    public bool AcceleratesFusion { get; set; }
    public bool AppliesWaterPressure { get; set; }
    public bool FlipsPolarityCost { get; set; }
    public bool RotatesStormState { get; set; }
    public bool EnablesMutantFusion { get; set; }

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraFieldReactionDef? ToDef()
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(RequiredTagA) || string.IsNullOrWhiteSpace(RequiredTagB))
            return null;
        return new EraFieldReactionDef(
            Id: id.Trim(),
            Name: string.IsNullOrWhiteSpace(Name) ? id.Trim() : Name.Trim(),
            KindKey: string.IsNullOrWhiteSpace(Kind) ? "fusion" : Kind.Trim(),
            Priority: Priority,
            RequiredTagA: RequiredTagA.Trim(),
            RequiredTagB: RequiredTagB.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#FBBF24" : Accent.Trim(),
            Description: Desc.Trim(),
            DuelRuleId: string.IsNullOrWhiteSpace(DuelRuleId) ? $"rule_{id.Trim()}" : DuelRuleId.Trim(),
            DuelRuleSummary: DuelRuleSummary.Trim(),
            ExplorationEffectSummary: ExplorationSummary.Trim(),
            DpBonusDelta: DpBonusDelta,
            RepBonusDelta: RepBonusDelta,
            ProsperityBonusDelta: ProsperityBonusDelta,
            HazardDelta: HazardDelta,
            AttractedCharacterTags: AttractedTags.Where(static s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            RestrictsGraveyard: RestrictsGraveyard,
            AcceleratesFusion: AcceleratesFusion,
            AppliesWaterPressure: AppliesWaterPressure,
            FlipsPolarityCost: FlipsPolarityCost,
            RotatesStormState: RotatesStormState,
            EnablesMutantFusion: EnablesMutantFusion,
            SourceFile: SourceFile);
    }
}
