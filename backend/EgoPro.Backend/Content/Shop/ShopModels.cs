using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend.Content;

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
