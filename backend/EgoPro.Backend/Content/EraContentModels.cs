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
    string SourceFile = "");

/// <summary>
/// 开放世界城市格子节点定义（来自 <c>data/world/*.erc</c> 的 <c>city("id")</c> 块）。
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
/// 角色 / 卡灵档案定义（来自 <c>data/characters/*.erc</c> 的 <c>chara("id")</c> 块）。
/// 严格遵循四性别体系（<see cref="EraGender"/>），且可由外部 Mod 通过同名 <c>id</c> 增量覆盖扩展。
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
/// 原创 / Mod 卡片定义（来自 <c>data/cards/*.erc</c> 的 <c>card("id")</c> 块）。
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
/// 初始构筑 / 预设卡组定义（来自 <c>data/cards/*.erc</c> 的 <c>deck("id")</c> 块）。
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
/// 剧情事件挂钩定义（来自 <c>data/world/*.erc</c> 或 <c>data/story/*.erc</c> 的 <c>story_event("id")</c> 块）。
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

/// <summary>
/// 外置 EraScript 叙事司仪（Storyteller）配置定义（来自 <c>data/storytellers/*.erc</c>）。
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
/// 外置 EraScript 动态都市电报/事件模板定义（来自 <c>data/storytellers/*.erc</c>）。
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
    string SourceFile = "",
    string PoiKind = "",
    int RewardCardMin = 0,
    int RewardCardMax = 0,
    string RewardRarity = "SR",
    float DurationSeconds = 220f);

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

/// <summary>
/// 外置 EraScript 卡店补充包定义（来自 <c>data/shop/*.erc</c> 的 <c>shop_pack("id")</c> / <c>booster_pack("id")</c> 块）。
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

/// <summary>
/// 外置 EraScript 决斗赌约规则定义（来自 <c>data/duel/*.erc</c> 的 <c>duel_wager("id")</c> 块）。
/// </summary>
public sealed record EraDuelWagerDef(
    string Id,
    string KindKey,
    string Label,
    string ShortBadge,
    string AccentHex,
    string RewardSummary,
    string RiskSummary,
    int WinDpBonus = 0,
    int WinRepBonus = 0,
    int WinFavorBonus = 0,
    int LoseDpPenalty = 0,
    int LoseStaminaPenalty = 0,
    int LoseSpiritPenalty = 0,
    bool GrantsBonusCardOnWin = false,
    string WinCardRarity = "R",
    bool BoostsSpiritUnlock = false,
    IReadOnlyList<string>? Aliases = null,
    int SortOrder = 0,
    string SourceFile = "")
{
    public IReadOnlyList<string> ResolvedAliases => Aliases ?? [];
}

/// <summary>
/// 外置 EraScript 卡灵决斗绑定定义（来自 <c>data/duel/*.erc</c> 的 <c>card_spirit("id")</c> 块）。
/// </summary>
public sealed record EraCardSpiritDef(
    string Id,
    int CardCode,
    string DisplayName,
    string Archetype,
    string AccentHex = "#38E1FF",
    string LinkedNpcId = "",
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 指定素材召唤连携定义（来自 <c>data/duel/*.erc</c> 的 <c>material_combo("id")</c> 块）。
/// </summary>
public sealed record EraMaterialComboDef(
    string Id,
    int TargetCardCode,
    IReadOnlyList<int> MaterialCodes,
    string ComboTitle,
    string AccentHex,
    string SpeakerName,
    string KojoLine,
    string SourceFile = "");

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

/// <summary>
/// 外置 EraScript 大厅单人模式传送门定义（来自 <c>data/solo/*.erc</c> 的 <c>solo_gate("id")</c> 块）。
/// </summary>
public sealed record EraSoloGateDef(
    string Id,
    string Title,
    string CategoryTag,
    string ShortSubtitle,
    string Overview,
    string AccentTopHex = "#103E56",
    string AccentBotHex = "#08162A",
    int CoverCardCode = 0,
    string PlayerDeckId = "",
    string BotDeckId = "",
    IReadOnlyList<int>? FeaturedCardCodes = null,
    bool IsExternalEraScript = false,
    bool HasNewAlert = false,
    string ModeKey = "single_1v1",
    int SortOrder = 0,
    string SourceFile = "")
{
    public IReadOnlyList<int> ResolvedFeaturedCards => FeaturedCardCodes ?? [];
}

/// <summary>
/// 外置 EraScript 大厅单人模式章节关卡节点定义（来自 <c>data/solo/*.erc</c> 的 <c>solo_node("id")</c> 块）。
/// </summary>
public sealed record EraSoloNodeDef(
    string Id,
    string GateId,
    string KindLabel,
    string NodeKind,
    string Glyph,
    int DifficultyStars,
    string Title,
    string Summary,
    string RewardLabel,
    int RewardDp = 0,
    string RewardPackId = "",
    int RewardCardCode = 0,
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript 大厅日常/里程碑任务定义（来自 <c>data/missions/*.erc</c> 的 <c>mission("id")</c> 块）。
/// </summary>
public sealed record EraMissionDef(
    string Id,
    string Category,
    string Title,
    int Target,
    string RewardGlyph,
    string RewardText,
    string RightMeta,
    int InitialProgress = 0,
    int RewardDp = 0,
    string RewardPackId = "",
    int RewardCardCode = 0,
    int SortOrder = 0,
    string SourceFile = "");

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

/// <summary>
/// 外置 EraScript EgoAlterSphere 场地地块定义（来自 <c>data/altersphere/*.erc</c> 的 <c>field_tile("id")</c> 块，零 JSON 配置）。
/// </summary>
public sealed record EraFieldTileDef(
    string Id,
    string Name,
    string Subtitle,
    string AttributeKey,
    string FacilityKindKey,
    string AccentHex,
    string IconKey,
    IReadOnlyList<string> Tags,
    int BaseDpYield,
    int BaseRepYield,
    int BaseProsperity,
    int HazardLevel,
    string DuelFieldHookId,
    string DuelFieldSummary,
    IReadOnlyList<string> AttractedCharacterIds,
    IReadOnlyList<string> PreferredTimeSlots,
    string Description = "",
    int SortOrder = 0,
    string SourceFile = "");

/// <summary>
/// 外置 EraScript EgoAlterSphere 跨场地相邻反应定义（来自 <c>data/altersphere/*.erc</c> 的 <c>field_reaction("id")</c> 块，零 JSON 配置）。
/// </summary>
public sealed record EraFieldReactionDef(
    string Id,
    string Name,
    string KindKey,
    int Priority,
    string RequiredTagA,
    string RequiredTagB,
    string AccentHex,
    string Description,
    string DuelRuleId,
    string DuelRuleSummary,
    string ExplorationEffectSummary,
    int DpBonusDelta,
    int RepBonusDelta,
    int ProsperityBonusDelta,
    int HazardDelta,
    IReadOnlyList<string> AttractedCharacterTags,
    bool RestrictsGraveyard = false,
    bool AcceleratesFusion = false,
    bool AppliesWaterPressure = false,
    bool FlipsPolarityCost = false,
    bool RotatesStormState = false,
    bool EnablesMutantFusion = false,
    string SourceFile = "");

/// <summary>
/// 一次完整编译加载后的外部 EraScript 内容快照（本体 <c>data/</c> + 按序增量合并的全部已启用 <c>mods/*/data/</c>）。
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
    public IReadOnlyList<EraCgDef> Cgs { get; init; } = [];
    public IReadOnlyList<EraFieldTileDef> FieldTiles { get; init; } = [];
    public IReadOnlyList<EraFieldReactionDef> FieldReactions { get; init; } = [];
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
    public IReadOnlyList<EraBiomeAffixDef> BiomeAffixes { get; init; } = [];
    public IReadOnlyList<EraDuelWagerDef> DuelWagers { get; init; } = [];
    public IReadOnlyList<EraCardSpiritDef> CardSpirits { get; init; } = [];
    public IReadOnlyList<EraMaterialComboDef> MaterialCombos { get; init; } = [];
    public IReadOnlyList<EraCosmeticDef> Cosmetics { get; init; } = [];
    public IReadOnlyList<EraSoloGateDef> SoloGates { get; init; } = [];
    public IReadOnlyList<EraSoloNodeDef> SoloNodes { get; init; } = [];
    public IReadOnlyList<EraUiThemeDef> UiThemes { get; init; } = [];
    public IReadOnlyList<EraUiEntryDef> UiEntries { get; init; } = [];
    public IReadOnlyList<EraMissionDef> Missions { get; init; } = [];
    public IReadOnlyList<EraSchemaCategoryDef> SchemaCategories { get; init; } = [];
    public IReadOnlyList<EraTalentSchemaDef> TalentSchemas { get; init; } = [];
    public IReadOnlyList<EraAbilitySchemaDef> AbilitySchemas { get; init; } = [];
    public IReadOnlyList<EraStatSchemaDef> StatSchemas { get; init; } = [];
    public IReadOnlyList<string> LoadedFiles { get; init; } = [];
    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    public bool HasWorldContent => Cities.Count > 0 && Districts.Count > 0 && Rooms.Count > 0;
    public bool HasCardContent => Cards.Count > 0;
    public bool HasCharacterContent => Characters.Count > 0;
}
