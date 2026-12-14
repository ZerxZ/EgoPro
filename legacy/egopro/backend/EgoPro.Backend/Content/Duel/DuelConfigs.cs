using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
