using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
