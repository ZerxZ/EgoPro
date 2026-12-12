using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
