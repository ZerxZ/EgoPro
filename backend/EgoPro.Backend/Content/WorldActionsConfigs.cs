using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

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
