using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

/// <summary>
/// 外部 EraScript 游戏工程元数据（来自 <c>data/project.erc</c> 的 <c>game &lt;id&gt; { ... }</c> 块）。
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
    string SourceFile = "");

/// <summary>
/// 开放世界城市格子节点定义（来自 <c>data/world/*.erc</c> 的 <c>city("id")</c> 块）。
/// 不受 3×3 九宫格限制：支持无限延伸的整数格子坐标 <c>(GridX, GridY)</c> 与显式正交连线 <c>Links</c>。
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
/// 城市内的无限扩展格子节点定义（来自 <c>data/world/*.erc</c> 的 <c>district("id")</c> 块）。
/// 不限制在 3×3 九宫格：每座城市可无限扩展任意行列 <c>(GridX, GridY)</c> 格子节点与正交连线 <c>Links</c>。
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
/// 片区内的无限扩展房间格子节点定义（来自 <c>data/world/*.erc</c> 的 <c>room("id")</c> 块）。
/// 不限制在 3×3 瓷砖：每个片区可自由放置任意行列 <c>(GridX, GridY)</c> 格子房间节点与正交路径 <c>Links</c>。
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
/// 角色 / 卡灵档案定义（来自 <c>data/characters/*.erc</c> 的 <c>chara &lt;id&gt; { ... }</c> 块）。
/// 严格遵循四性别体系（<see cref="EraGender"/>），且可由外部 Mod 通过同名 <c>id</c> 覆盖扩展。
/// </summary>
public sealed record EraCharaDef(
    string Id,
    string Name,
    string ShortName,
    string Monogram,
    string Title,
    EraGender Gender,
    string AvatarKey,
    string AccentHex,
    string PreferredDeckId,
    string PreferredDeckName,
    string HomeCityId,
    string HomeDistrictId,
    string HomeRoomId,
    int StartFavor = 20,
    int StartMood = 78,
    bool IsCardSpirit = false,
    int LinkedCardCode = 0,
    string UnlockHint = "",
    string Personality = "",
    string Bio = "",
    IReadOnlyList<string>? Talents = null,
    string OutfitLabel = "日常便装",
    string KojoScript = "",
    string SourceFile = "");

/// <summary>
/// 原创 / Mod 卡片定义（来自 <c>data/cards/*.erc</c> 的 <c>card &lt;id&gt; { ... }</c> 块）。
/// 遵循 AGENTS.md 第 3.5 节：全部怪兽卡片默认性别为 <see cref="EraGender.Genderless"/>。
/// </summary>
public sealed record EraCardDef(
    int Id,
    int Ot,
    long Setcode,
    int Type,
    int Level,
    int Race,
    int Attribute,
    int Attack,
    int Defense,
    string Name,
    string Desc,
    EraGender Gender = EraGender.Genderless,
    string EffectScriptFile = "",
    string SourceFile = "")
{
    public DiyCardEntry ToDiyCardEntry() => new()
    {
        Id = Id,
        Ot = Ot,
        Setcode = Setcode,
        Type = Type,
        Level = Level,
        Race = Race,
        Attribute = Attribute,
        Attack = Attack,
        Defense = Defense,
        Name = Name,
        Desc = Desc,
    };
}

/// <summary>
/// 初始构筑 / 预设卡组定义（来自 <c>data/cards/*.erc</c> 的 <c>deck &lt;id&gt; { ... }</c> 块）。
/// </summary>
public sealed record EraStarterDeckDef(
    string Id,
    string Title,
    string ShortTag,
    string Description,
    int BonusStartDp,
    string AccentHex,
    IReadOnlyList<int> MainCardCodes,
    IReadOnlyList<int> ExtraCardCodes,
    IReadOnlyList<int> SideCardCodes,
    string SourceFile = "");

/// <summary>
/// 剧情事件挂钩定义（来自 <c>data/world/*.erc</c> 或 <c>data/story/*.erc</c> 的 <c>story_event &lt;id&gt; { ... }</c> 块）。
/// </summary>
public sealed record EraStoryEventDef(
    string Id,
    string Title,
    string CityId,
    string DistrictId,
    string RoomId,
    string Trigger,
    string RequiredFlag,
    int RequiredFavor,
    string ScriptFunction,
    string Description,
    string SourceFile = "");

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
/// 外置 EraScript 行动按钮定义（来自 <c>data/actions/*.erc</c> 或 <c>World.register_command</c>），
/// 点击后直接派发到对应的 EraScript <c>ScriptHook</c> 函数，支持 Mod 无限新增交互按钮。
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
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 叙事司仪（Storyteller）配置定义（来自 <c>data/storytellers/*.erc</c> 或 <c>Story.register_storyteller</c>）。
/// </summary>
public sealed record EraStorytellerDef(
    string Id,
    string Name,
    string ShortLabel,
    string Subtitle,
    string AccentHex = "#38E1FF",
    float BaseIntervalSeconds = 46f,
    float IntervalVarianceSeconds = 10f,
    int WeightRaid = 20,
    int WeightDropPod = 24,
    int WeightCaravan = 20,
    int WeightLeagueBounty = 18,
    int WeightMediation = 18,
    int WeightResonance = 16,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 动态都市电报/事件模板定义（来自 <c>data/storytellers/*.erc</c> 或 <c>Story.register_incident_template</c>）。
/// </summary>
public sealed record EraIncidentTemplateDef(
    string Id,
    string Kind,
    string Title,
    string ShortLabel,
    string Body,
    string Urgency = "neutral_gold",
    string AccentHex = "#38E1FF",
    IReadOnlyList<string>? Actors = null,
    int RewardDp = 160,
    int RewardReputation = 8,
    bool RequiresDuel = false,
    string BotDeckId = "builtin:vanguard_leon",
    string ActionLabel = "前往处理",
    string ScriptHook = "",
    string SourceFile = "");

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
    string SourceFile = "");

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
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 肉鸽迷宫敌方牌手定义（来自 <c>data/dungeon/*.erc</c> 的 <c>dungeon_enemy("id")</c> 块）。
/// </summary>
public sealed record EraDungeonEnemyDef(
    string Id,
    string Tier,
    string Name,
    string NodeTitle,
    string BotDeckId,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 卡店补充包定义（来自 <c>data/shop/*.erc</c> 的 <c>shop_pack("id")</c> 块）。
/// </summary>
public sealed record EraShopPackDef(
    string Id,
    string Name,
    string Subtitle,
    int Cost,
    int CardsPerPack = 5,
    string GuaranteedMinRarity = "R",
    string AccentHex = "#38BDF8",
    int DefaultQuota = 8,
    string PoolTag = "general",
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 卡店星级规模定义（来自 <c>data/shop/*.erc</c> 的 <c>shop_tier("id")</c> 块）。
/// </summary>
public sealed record EraShopTierDef(
    string Id,
    int Level,
    string Title,
    int ShelfCapacity,
    int MaxCustomers,
    int UpgradeCost,
    int RequiredReputation,
    float PriceToleranceBonus,
    string PerkSummary,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 卡店装潢与专项设施升级树定义（来自 <c>data/shop/*.erc</c> 的 <c>shop_facility("id")</c> 块）。
/// </summary>
public sealed record EraShopFacilityDef(
    string Id,
    string Name,
    string Category,
    string Subtitle,
    string IconKey = "sparkles",
    string AccentHex = "#38BDF8",
    int MaxLevel = 3,
    int BaseCost = 280,
    int CostStep = 340,
    int EffectPerLevel = 6,
    string EffectUnit = "%",
    int UnlockShopLevel = 1,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 卡店顾客画像定义（来自 <c>data/shop/*.erc</c> 的 <c>shop_customer("id")</c> 块）。
/// </summary>
public sealed record EraShopCustomerDef(
    string Id,
    string Label,
    string AccentHex,
    string HairHex,
    string CloakHex,
    float BaseWillingMult,
    float MaxWillingMult,
    float PatienceSeconds,
    string BotDeckId,
    IReadOnlyList<string> Names,
    IReadOnlyList<string> BrowseLines,
    string SourceFile = "");

/// <summary>
/// 一次完整编译加载后的外部 EraScript 内容快照（本体 <c>data/</c> + 按序合并的全部已启用 <c>mods/*/data/</c>）。
/// </summary>
public sealed class EraGameContentSnapshot
{
    public EraProjectDef? Project { get; init; }
    public IReadOnlyList<EraCityDef> Cities { get; init; } = [];
    public IReadOnlyList<EraDistrictDef> Districts { get; init; } = [];
    public IReadOnlyList<EraRoomDef> Rooms { get; init; } = [];
    public IReadOnlyList<EraCharaDef> Characters { get; init; } = [];
    public IReadOnlyList<EraCardDef> Cards { get; init; } = [];
    public IReadOnlyList<EraStarterDeckDef> StarterDecks { get; init; } = [];
    public IReadOnlyList<EraStoryEventDef> StoryEvents { get; init; } = [];
    public IReadOnlyList<EraCommandCategoryDef> CommandCategories { get; init; } = [];
    public IReadOnlyList<EraCommandDef> Commands { get; init; } = [];
    public IReadOnlyList<EraStorytellerDef> Storytellers { get; init; } = [];
    public IReadOnlyList<EraIncidentTemplateDef> IncidentTemplates { get; init; } = [];
    public IReadOnlyList<EraDungeonRelicDef> DungeonRelics { get; init; } = [];
    public IReadOnlyList<EraDungeonMysteryDef> DungeonMysteries { get; init; } = [];
    public IReadOnlyList<EraDungeonEnemyDef> DungeonEnemies { get; init; } = [];
    public IReadOnlyList<EraShopPackDef> ShopPacks { get; init; } = [];
    public IReadOnlyList<EraShopTierDef> ShopTiers { get; init; } = [];
    public IReadOnlyList<EraShopFacilityDef> ShopFacilities { get; init; } = [];
    public IReadOnlyList<EraShopCustomerDef> ShopCustomers { get; init; } = [];
    public IReadOnlyList<string> LoadedFiles { get; init; } = [];
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    public bool HasWorldContent => Cities.Count > 0 && Districts.Count > 0 && Rooms.Count > 0;
    public bool HasCardContent => Cards.Count > 0;
    public bool HasCharacterContent => Characters.Count > 0;
}
