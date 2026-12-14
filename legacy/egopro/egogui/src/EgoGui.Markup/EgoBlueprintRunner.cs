using EgoGui.Core;

namespace EgoGui.Markup;

/// <summary>
/// Executes a parsed <see cref="EgoUiBlueprint"/> directly onto L1 <see cref="EgoUi"/> (zero VDOM!).
/// Powers live hot-reload for Modders, Designers, and EgoProMaker.
/// </summary>
public static class EgoBlueprintRunner
{
    public static void Render(
        EgoUi ui,
        EgoUiBlueprint blueprint,
        IReadOnlyDictionary<string, object?>? bindings = null,
        Action<string>? onEvent = null)
    {
        RenderNode(ui, blueprint, blueprint.Root, bindings, onEvent);
    }

    private static void RenderNode(
        EgoUi ui,
        EgoUiBlueprint blueprint,
        EgoBlueprintNode node,
        IReadOnlyDictionary<string, object?>? bindings,
        Action<string>? onEvent)
    {
        var style = ResolveNodeStyle(blueprint, node, ui.Theme);
        var id = string.IsNullOrEmpty(node.Id) ? ReadOnlySpan<char>.Empty : node.Id.AsSpan();
        var text = ResolveText(node, bindings);

        switch (node.Tag)
        {
            case "span":
            {
                var leaf = ui.Label(id, text);
                ui.Arena.Get(leaf.NodeIndex).Style = style;
                break;
            }
            case "button":
            {
                var btn = ui.Button(id, text);
                ref var n = ref ui.Arena.Get(btn.NodeIndex);
                MergeStyleOnto(ref n.Style, style, node, blueprint);
                if (btn.Clicked() && !string.IsNullOrEmpty(node.OnClick))
                    onEvent?.Invoke(node.OnClick);
                break;
            }
            case "progress":
            {
                var val = ResolveFloat(node.ValueBinding, bindings, 0.5f);
                var bar = ui.ProgressBar(id, val);
                MergeStyleOnto(ref ui.Arena.Get(bar.NodeIndex).Style, style, node, blueprint);
                break;
            }
            case "img":
            {
                var img = ui.Image(id, 1UL);
                ui.Arena.Get(img.NodeIndex).Style = style;
                break;
            }
            default:
            {
                var scope = node.Tag == "scroll" ? ui.Scroll(id) : ui.Div(id);
                using (scope)
                {
                    ui.Arena.Get(scope.NodeIndex).Style = style;
                    for (var i = 0; i < node.Children.Count; i++)
                        RenderNode(ui, blueprint, node.Children[i], bindings, onEvent);
                }
                break;
            }
        }
    }

    private static EgoNodeStyle ResolveNodeStyle(EgoUiBlueprint blueprint, EgoBlueprintNode node, EgoThemeVars theme)
    {
        var style = EgoNodeStyle.Default;
        if (node.Tag == "row")
            style.FlexDirection = EgoFlexDirection.Row;
        else if (node.Tag == "grid")
            style.Display = EgoDisplay.Grid;
        else if (node.Tag == "scroll")
            style.Overflow = EgoOverflow.Scroll;

        // Apply matching CSS rules in cascade order (tag -> .class -> #id)
        foreach (var rule in blueprint.Styles)
        {
            if (!MatchesSelector(rule.Selector, node)) continue;
            var isHover = string.Equals(rule.PseudoClass, "hover", StringComparison.OrdinalIgnoreCase);
            var isActive = string.Equals(rule.PseudoClass, "active", StringComparison.OrdinalIgnoreCase);
            EgoMarkupParser.ApplyCssDeclarations(ref style, rule.Declarations, theme, isHover, isActive);
        }

        if (node.InlineStyles.Count > 0)
            EgoMarkupParser.ApplyCssDeclarations(ref style, node.InlineStyles, theme);

        return style;
    }

    private static void MergeStyleOnto(ref EgoNodeStyle target, in EgoNodeStyle computed, EgoBlueprintNode node, EgoUiBlueprint bp)
    {
        // Keep button defaults unless explicitly overridden by CSS/inline declarations
        if (computed.Width.IsDefined) target.Width = computed.Width;
        if (computed.Height.IsDefined) target.Height = computed.Height;
        if (computed.FlexGrow > 0f) target.FlexGrow = computed.FlexGrow;
        if (computed.AlignSelf != EgoAlign.Auto) target.AlignSelf = computed.AlignSelf;
        if (computed.Background.A > 0) target.Background = computed.Background;
        if (computed.HoverBackground.A > 0) target.HoverBackground = computed.HoverBackground;
        if (computed.ActiveBackground.A > 0) target.ActiveBackground = computed.ActiveBackground;
        if (computed.BorderWidth > 0f) { target.BorderWidth = computed.BorderWidth; target.BorderColor = computed.BorderColor; }
        if (!computed.Radius.IsZero) target.Radius = computed.Radius;
        if (!computed.Chamfer.IsZero) target.Chamfer = computed.Chamfer;
        _ = node;
        _ = bp;
    }

    private static bool MatchesSelector(string selector, EgoBlueprintNode node)
    {
        if (string.IsNullOrEmpty(selector)) return false;
        if (selector[0] == '#')
            return string.Equals(node.Id, selector[1..], StringComparison.Ordinal);
        if (selector[0] == '.')
        {
            var cls = selector[1..];
            for (var i = 0; i < node.Classes.Count; i++)
                if (string.Equals(node.Classes[i], cls, StringComparison.Ordinal))
                    return true;
            return false;
        }
        return string.Equals(node.Tag, EgoBlueprintNode.NormalizeTag(selector), StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveText(EgoBlueprintNode node, IReadOnlyDictionary<string, object?>? bindings)
    {
        if (!string.IsNullOrEmpty(node.TextBinding) && bindings is not null &&
            bindings.TryGetValue(node.TextBinding, out var val) && val is not null)
            return val.ToString() ?? string.Empty;
        return node.Text ?? node.TextBinding ?? string.Empty;
    }

    private static float ResolveFloat(string? key, IReadOnlyDictionary<string, object?>? bindings, float fallback)
    {
        if (!string.IsNullOrEmpty(key) && bindings is not null && bindings.TryGetValue(key, out var val))
        {
            if (val is float f) return f;
            if (val is double d) return (float)d;
            if (val is int i) return i;
        }
        return fallback;
    }
}
