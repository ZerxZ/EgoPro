using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
