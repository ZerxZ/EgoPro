using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
