using EgoGui.Core;

namespace EgoGui.Markup;

/// <summary>
/// Canonical, language-neutral UI Blueprint IR shared by:
/// 1. Visual drag-and-drop UI Designer (EgoGui.Designer),
/// 2. Runtime hot-reload HTML/UXML/CSS runner (EgoBlueprintRunner),
/// 3. Multi-target code generator (EgoGui.Codegen -> C# / EraScript / Lua / .egox / .html / .uxml).
/// </summary>
public sealed class EgoUiBlueprint
{
    public string Name { get; set; } = "UntitledView";
    public string Namespace { get; set; } = "GeneratedUi";
    public EgoBlueprintNode Root { get; set; } = new() { Tag = "div", Id = "root" };
    public List<EgoCssRule> Styles { get; } = [];
    public List<EgoBlueprintProp> Props { get; } = [];
}

public sealed class EgoBlueprintProp
{
    public string Name { get; set; } = string.Empty;
    public string TypeName { get; set; } = "string";
    public string DefaultValue { get; set; } = "\"\"";
}

public sealed class EgoBlueprintNode
{
    public string Tag { get; set; } = "div";
    public string Id { get; set; } = string.Empty;
    public List<string> Classes { get; } = [];
    public string? Text { get; set; }
    public string? TextBinding { get; set; }
    public string? ValueBinding { get; set; }
    public string? Source { get; set; }
    public string? OnClick { get; set; }
    public Dictionary<string, string> InlineStyles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<EgoBlueprintNode> Children { get; } = [];

    public static string NormalizeTag(string rawTag) => rawTag.Trim().ToLowerInvariant() switch
    {
        "visualelement" or "box" or "panel" or "div" => "div",
        "row" => "row",
        "column" or "col" => "column",
        "grid" => "grid",
        "scrollview" or "scroll" => "scroll",
        "label" or "span" or "p" or "text" => "span",
        "button" => "button",
        "image" or "img" => "img",
        "progressbar" or "progress" => "progress",
        "input" or "textfield" => "input",
        "slider" => "slider",
        "toggle" or "checkbox" => "toggle",
        var other => other,
    };
}

public sealed class EgoCssRule
{
    public string Selector { get; set; } = string.Empty;
    public string? PseudoClass { get; set; }
    public Dictionary<string, string> Declarations { get; } = new(StringComparer.OrdinalIgnoreCase);
}
