using EraScript.Attributes;

namespace EgoPro.Backend.Content;

public sealed record EraUiThemeDef(string Id, string Name, string Subtitle, bool IsLight,
    IReadOnlyDictionary<string, string> Colors, int SortOrder);

public sealed record EraUiEntryDef(string Id, string Kind, string Label, string Detail, string Art,
    string Action, int SortOrder);

[EraConfig("ui_theme", Description = "界面主题。颜色表采用 #RRGGBB 或 #RRGGBBAA。")]
public sealed partial class EgoUiThemeErcConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public bool IsLight { get; set; }
    public int? Order { get; set; }
    public Dictionary<string, string> Colors { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public EraUiThemeDef ToDef(int order) => new(Key, string.IsNullOrWhiteSpace(Name) ? Key : Name, Subtitle,
        IsLight, new Dictionary<string, string>(Colors, StringComparer.OrdinalIgnoreCase), Order ?? order);
}

[EraConfig("ui_entry", Description = "界面文案、立绘与功能入口。使用稳定 ID 覆盖，不执行任意指令。")]
public sealed partial class EgoUiEntryErcConfig
{
    [EraConfigKey] public string Key { get; set; } = "";
    public string? Extends { get; set; }
    public string Kind { get; set; } = "";
    public string Label { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Art { get; set; } = "";
    public string Action { get; set; } = "";
    public bool Hidden { get; set; }
    public int? Order { get; set; }

    public EraUiEntryDef ToDef(int order) => new(Key, Kind, Label, Detail, Art, Action, Order ?? order);
}
