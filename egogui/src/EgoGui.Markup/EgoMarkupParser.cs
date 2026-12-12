using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using EgoGui.Core;

namespace EgoGui.Markup;

/// <summary>
/// Parses unified HTML / Unity UXML / .egox components and modern CSS / .ess stylesheets
/// into a canonical <see cref="EgoUiBlueprint"/>.
/// </summary>
public static partial class EgoMarkupParser
{
    public static EgoUiBlueprint ParseEgox(string source, string fallbackName = "EgoView")
    {
        var blueprint = new EgoUiBlueprint { Name = fallbackName };
        var styleBlocks = new List<string>();

        // Extract <style>...</style> blocks cleanly before XML parsing so CSS symbols don't need XML escaping
        var withoutStyles = StyleBlockRegex().Replace(source, m =>
        {
            styleBlocks.Add(m.Groups[1].Value);
            return string.Empty;
        });

        var trimmed = withoutStyles.Trim();
        XDocument doc;
        try
        {
            doc = ParseXmlWithDirectives(trimmed);
        }
        catch
        {
            // Wrap multi-root HTML fragments automatically
            doc = ParseXmlWithDirectives($"<div>{trimmed}</div>");
        }

        var rootEl = doc.Root!;
        if (string.Equals(rootEl.Name.LocalName, "component", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rootEl.Name.LocalName, "UXML", StringComparison.OrdinalIgnoreCase))
        {
            var nameAttr = rootEl.Attribute("name")?.Value;
            if (!string.IsNullOrWhiteSpace(nameAttr))
                blueprint.Name = nameAttr.Trim();

            var namespaceAttr = rootEl.Attribute("namespace")?.Value;
            if (!string.IsNullOrWhiteSpace(namespaceAttr))
                blueprint.Namespace = namespaceAttr.Trim();

            var propsAttr = rootEl.Attribute("props")?.Value;
            if (!string.IsNullOrWhiteSpace(propsAttr))
                ParsePropsDeclaration(propsAttr, blueprint.Props);

            var firstContent = rootEl.Elements()
                .FirstOrDefault(e => !string.Equals(e.Name.LocalName, "Style", StringComparison.OrdinalIgnoreCase));

            blueprint.Root = firstContent is not null
                ? ParseElement(firstContent)
                : new EgoBlueprintNode { Tag = "div", Id = "root" };
        }
        else
        {
            blueprint.Root = ParseElement(rootEl);
        }

        foreach (var css in styleBlocks)
            ParseStylesheet(css, blueprint.Styles);

        return blueprint;
    }

    public static void ParseStylesheet(string css, List<EgoCssRule> target)
    {
        if (string.IsNullOrWhiteSpace(css))
            return;

        // Strip /* ... */ comments
        var clean = CssCommentRegex().Replace(css, string.Empty);

        var idx = 0;
        while (idx < clean.Length)
        {
            var openBrace = clean.IndexOf('{', idx);
            if (openBrace < 0) break;
            var closeBrace = clean.IndexOf('}', openBrace + 1);
            if (closeBrace < 0) break;

            var rawSelectors = clean[idx..openBrace].Trim();
            var body = clean[(openBrace + 1)..closeBrace];
            idx = closeBrace + 1;

            if (string.IsNullOrWhiteSpace(rawSelectors)) continue;

            foreach (var rawSel in rawSelectors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string sel = rawSel;
                string? pseudo = null;
                var colon = rawSel.IndexOf(':');
                if (colon >= 0)
                {
                    sel = rawSel[..colon].Trim();
                    pseudo = rawSel[(colon + 1)..].Trim().ToLowerInvariant();
                }

                var rule = new EgoCssRule { Selector = sel, PseudoClass = pseudo };
                ParseDeclarations(body, rule.Declarations);
                target.Add(rule);
            }
        }
    }

    private static XDocument ParseXmlWithDirectives(string xml)
    {
        var nt = new NameTable();
        var nsmgr = new XmlNamespaceManager(nt);
        nsmgr.AddNamespace("on", "urn:egogui:on");
        nsmgr.AddNamespace("class", "urn:egogui:class");
        nsmgr.AddNamespace("bind", "urn:egogui:bind");
        nsmgr.AddNamespace("ui", "UnityEngine.UIElements");

        var ctx = new XmlParserContext(nt, nsmgr, null, XmlSpace.Preserve);
        var settings = new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment };
        using var reader = XmlReader.Create(new StringReader(xml), settings, ctx);
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static EgoBlueprintNode ParseElement(XElement el)
    {
        var node = new EgoBlueprintNode
        {
            Tag = EgoBlueprintNode.NormalizeTag(el.Name.LocalName),
        };

        foreach (var attr in el.Attributes())
        {
            var key = attr.Name.LocalName;
            var val = attr.Value.Trim();

            if (string.Equals(key, "id", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "name", StringComparison.OrdinalIgnoreCase))
            {
                node.Id = val;
            }
            else if (string.Equals(key, "class", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cls in val.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    node.Classes.Add(cls);
            }
            else if (string.Equals(key, "style", StringComparison.OrdinalIgnoreCase))
            {
                ParseDeclarations(val, node.InlineStyles);
            }
            else if (string.Equals(key, "text", StringComparison.OrdinalIgnoreCase))
            {
                AssignTextOrBinding(node, val);
            }
            else if (string.Equals(key, "value", StringComparison.OrdinalIgnoreCase))
            {
                node.ValueBinding = UnwrapBinding(val) ?? val;
            }
            else if (string.Equals(key, "src", StringComparison.OrdinalIgnoreCase))
            {
                node.Source = UnwrapBinding(val) ?? val;
            }
            else if (string.Equals(key, "onclick", StringComparison.OrdinalIgnoreCase) ||
                     (attr.Name.NamespaceName == "urn:egogui:on" && string.Equals(key, "click", StringComparison.OrdinalIgnoreCase)))
            {
                node.OnClick = UnwrapBinding(val) ?? val;
            }
            else
            {
                node.Attributes[key] = val;
            }
        }

        // Handle direct text inside <span>Hello</span> or <button>{btnLabel}</button>
        var directText = string.Concat(el.Nodes().OfType<XText>().Select(t => t.Value)).Trim();
        if (!string.IsNullOrEmpty(directText) && node.Text is null && node.TextBinding is null)
            AssignTextOrBinding(node, directText);

        foreach (var childEl in el.Elements())
        {
            if (string.Equals(childEl.Name.LocalName, "Style", StringComparison.OrdinalIgnoreCase))
                continue;
            node.Children.Add(ParseElement(childEl));
        }

        return node;
    }

    private static void AssignTextOrBinding(EgoBlueprintNode node, string val)
    {
        var binding = UnwrapBinding(val);
        if (binding is not null)
            node.TextBinding = binding;
        else
            node.Text = val;
    }

    private static string? UnwrapBinding(string val)
    {
        if (val.Length >= 3 && val[0] == '{' && val[^1] == '}')
            return val[1..^1].Trim();
        return null;
    }

    private static void ParseDeclarations(string body, Dictionary<string, string> dict)
    {
        foreach (var decl in body.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = decl.IndexOf(':');
            if (colon <= 0) continue;
            var prop = decl[..colon].Trim();
            var val = decl[(colon + 1)..].Trim();
            if (!string.IsNullOrEmpty(prop) && !string.IsNullOrEmpty(val))
                dict[prop] = val;
        }
    }

    private static void ParsePropsDeclaration(string raw, List<EgoBlueprintProp> props)
    {
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var segs = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length >= 2)
                props.Add(new EgoBlueprintProp { TypeName = segs[0], Name = segs[1] });
            else if (segs.Length == 1)
                props.Add(new EgoBlueprintProp { TypeName = "string", Name = segs[0] });
        }
    }

    public static void ApplyCssDeclarations(
        ref EgoNodeStyle style,
        IReadOnlyDictionary<string, string> decls,
        EgoThemeVars theme,
        bool isHoverRule = false,
        bool isActiveRule = false)
    {
        foreach (var (prop, rawVal) in decls)
        {
            var p = prop.ToLowerInvariant();
            var v = rawVal.Trim();

            if (isHoverRule)
            {
                if (p is "background" or "background-color")
                    style.HoverBackground = ResolveColor(v, theme);
                continue;
            }
            if (isActiveRule)
            {
                if (p is "background" or "background-color")
                    style.ActiveBackground = ResolveColor(v, theme);
                continue;
            }

            switch (p)
            {
                case "display":
                    style.Display = v.ToLowerInvariant() switch
                    {
                        "grid" => EgoDisplay.Grid,
                        "none" => EgoDisplay.None,
                        _ => EgoDisplay.Flex,
                    };
                    break;
                case "flex-direction":
                    style.FlexDirection = v.Equals("row", StringComparison.OrdinalIgnoreCase)
                        ? EgoFlexDirection.Row
                        : EgoFlexDirection.Column;
                    break;
                case "flex-wrap":
                    style.FlexWrap = v.Equals("wrap", StringComparison.OrdinalIgnoreCase)
                        ? EgoFlexWrap.Wrap
                        : EgoFlexWrap.NoWrap;
                    break;
                case "justify-content":
                    style.JustifyContent = v.ToLowerInvariant() switch
                    {
                        "center" => EgoJustify.Center,
                        "flex-end" or "end" => EgoJustify.End,
                        "space-between" => EgoJustify.SpaceBetween,
                        "space-around" => EgoJustify.SpaceAround,
                        "space-evenly" => EgoJustify.SpaceEvenly,
                        _ => EgoJustify.Start,
                    };
                    break;
                case "align-items":
                    style.AlignItems = ParseAlign(v);
                    break;
                case "align-self":
                    style.AlignSelf = ParseAlign(v);
                    break;
                case "flex-grow":
                    if (TryParseFloat(v, out var grow)) style.FlexGrow = grow;
                    break;
                case "flex-shrink":
                    if (TryParseFloat(v, out var shrink)) style.FlexShrink = shrink;
                    break;
                case "gap":
                    if (TryParsePx(v, theme, out var gap)) style.Gap = gap;
                    break;
                case "row-gap":
                    if (TryParsePx(v, theme, out var rg)) style.RowGap = rg;
                    break;
                case "column-gap":
                    if (TryParsePx(v, theme, out var cg)) style.ColumnGap = cg;
                    break;
                case "grid-template-columns":
                    style.GridColumns = ParseGridTemplate(v);
                    break;
                case "width":
                    style.Width = ParseLength(v, theme);
                    break;
                case "height":
                    style.Height = ParseLength(v, theme);
                    break;
                case "min-width":
                    style.MinWidth = ParseLength(v, theme);
                    break;
                case "min-height":
                    style.MinHeight = ParseLength(v, theme);
                    break;
                case "padding":
                    style.Padding = ParseEdges(v, theme);
                    break;
                case "margin":
                    style.Margin = ParseEdges(v, theme);
                    break;
                case "position":
                    style.Position = v.ToLowerInvariant() switch
                    {
                        "absolute" => EgoPosition.Absolute,
                        "fixed" => EgoPosition.Fixed,
                        "sticky" => EgoPosition.Sticky,
                        _ => EgoPosition.Relative,
                    };
                    break;
                case "top": style.InsetTop = ParseLength(v, theme); break;
                case "left": style.InsetLeft = ParseLength(v, theme); break;
                case "right": style.InsetRight = ParseLength(v, theme); break;
                case "bottom": style.InsetBottom = ParseLength(v, theme); break;
                case "z-index":
                    if (int.TryParse(v, out var z)) style.ZIndex = z;
                    break;
                case "overflow":
                    style.Overflow = v.ToLowerInvariant() switch
                    {
                        "hidden" => EgoOverflow.Hidden,
                        "scroll" or "auto" => EgoOverflow.Scroll,
                        _ => EgoOverflow.Visible,
                    };
                    break;
                case "background":
                case "background-color":
                    style.Background = ResolveColor(v, theme);
                    break;
                case "color":
                    style.TextColor = ResolveColor(v, theme);
                    break;
                case "border-color":
                    style.BorderColor = ResolveColor(v, theme);
                    break;
                case "border-width":
                    if (TryParsePx(v, theme, out var bw)) style.BorderWidth = bw;
                    break;
                case "border":
                    ParseShorthandBorder(v, theme, ref style);
                    break;
                case "border-radius":
                    style.Radius = ParseCorners(v, theme);
                    break;
                case "chamfer":
                    style.Chamfer = ParseCorners(v, theme);
                    break;
                case "font-size":
                    if (TryParsePx(v, theme, out var fs)) style.FontSize = fs;
                    break;
                case "font-weight":
                    style.Bold = v.Equals("bold", StringComparison.OrdinalIgnoreCase) ||
                                 (int.TryParse(v, out var fw) && fw >= 600);
                    break;
            }
        }
    }

    public static EgoGridTemplate ParseGridTemplate(string value)
    {
        var v = value.Trim().ToLowerInvariant();
        var autoFillMatch = AutoFillRegex().Match(v);
        if (autoFillMatch.Success && TryParseFloat(autoFillMatch.Groups[1].Value, out var minW))
            return EgoGridTemplate.AutoFill(minW);

        var repeatMatch = RepeatCountRegex().Match(v);
        if (repeatMatch.Success && int.TryParse(repeatMatch.Groups[1].Value, out var count))
        {
            var track = ParseSingleTrack(repeatMatch.Groups[2].Value);
            var tpl = new EgoGridTemplate();
            for (var i = 0; i < Math.Clamp(count, 1, 12); i++)
                tpl.Add(track);
            return tpl;
        }

        var result = new EgoGridTemplate();
        foreach (var tok in v.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            result.Add(ParseSingleTrack(tok));
        return result;
    }

    private static EgoGridTrack ParseSingleTrack(string tok)
    {
        tok = tok.Trim().ToLowerInvariant();
        if (tok.EndsWith("fr", StringComparison.Ordinal) && TryParseFloat(tok[..^2], out var fr))
            return EgoGridTrack.Fr(fr);
        if (tok.EndsWith("px", StringComparison.Ordinal) && TryParseFloat(tok[..^2], out var px))
            return EgoGridTrack.Px(px);
        if (tok.EndsWith('%') && TryParseFloat(tok[..^1], out var pct))
            return EgoGridTrack.Percent(pct);
        return EgoGridTrack.Auto;
    }

    private static EgoAlign ParseAlign(string v) => v.ToLowerInvariant() switch
    {
        "flex-start" or "start" => EgoAlign.Start,
        "center" => EgoAlign.Center,
        "flex-end" or "end" => EgoAlign.End,
        "stretch" => EgoAlign.Stretch,
        _ => EgoAlign.Auto,
    };

    private static EgoColor ResolveColor(string raw, EgoThemeVars theme)
    {
        if (raw.StartsWith("var(", StringComparison.OrdinalIgnoreCase) && raw.EndsWith(')'))
        {
            var inner = raw[4..^1].Trim();
            var comma = inner.IndexOf(',');
            var varName = comma >= 0 ? inner[..comma].Trim() : inner;
            var fallback = comma >= 0 ? EgoColor.FromHex(inner[(comma + 1)..].Trim()) : EgoColor.Transparent;
            return theme.GetColor(varName, fallback);
        }
        return EgoColor.FromHex(raw);
    }

    private static EgoLength ParseLength(string raw, EgoThemeVars theme)
    {
        raw = raw.Trim();
        if (raw.Equals("auto", StringComparison.OrdinalIgnoreCase))
            return EgoLength.Auto;
        if (raw.EndsWith('%') && TryParseFloat(raw[..^1], out var pct))
            return EgoLength.Percent(pct);
        if (TryParsePx(raw, theme, out var px))
            return EgoLength.Px(px);
        return EgoLength.Auto;
    }

    private static EgoEdges ParseEdges(string raw, EgoThemeVars theme)
    {
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1 && TryParsePx(parts[0], theme, out var a))
            return EgoEdges.All(a);
        if (parts.Length == 2 && TryParsePx(parts[0], theme, out var v) && TryParsePx(parts[1], theme, out var h))
            return EgoEdges.Symmetric(v, h);
        if (parts.Length >= 4 &&
            TryParsePx(parts[0], theme, out var t) &&
            TryParsePx(parts[1], theme, out var r) &&
            TryParsePx(parts[2], theme, out var b) &&
            TryParsePx(parts[3], theme, out var l))
            return new EgoEdges(t, r, b, l);
        return EgoEdges.Zero;
    }

    private static EgoCornerRadii ParseCorners(string raw, EgoThemeVars theme)
    {
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1 && TryParsePx(parts[0], theme, out var a))
            return EgoCornerRadii.All(a);
        if (parts.Length >= 4 &&
            TryParsePx(parts[0], theme, out var tl) &&
            TryParsePx(parts[1], theme, out var tr) &&
            TryParsePx(parts[2], theme, out var br) &&
            TryParsePx(parts[3], theme, out var bl))
            return new EgoCornerRadii(tl, tr, br, bl);
        return EgoCornerRadii.Zero;
    }

    private static void ParseShorthandBorder(string raw, EgoThemeVars theme, ref EgoNodeStyle style)
    {
        foreach (var tok in raw.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (tok.StartsWith('#') || tok.StartsWith("var(", StringComparison.OrdinalIgnoreCase))
                style.BorderColor = ResolveColor(tok, theme);
            else if (TryParsePx(tok, theme, out var w))
                style.BorderWidth = w;
        }
    }

    private static bool TryParsePx(string raw, EgoThemeVars theme, out float px)
    {
        raw = raw.Trim();
        if (raw.StartsWith("var(", StringComparison.OrdinalIgnoreCase) && raw.EndsWith(')'))
        {
            var varName = raw[4..^1].Trim();
            px = theme.GetNumber(varName, 0f);
            return true;
        }
        if (raw.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            raw = raw[..^2];
        return TryParseFloat(raw, out px);
    }

    private static bool TryParseFloat(string s, out float value) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    [GeneratedRegex(@"<style[^>]*>([\s\S]*?)</style>", RegexOptions.IgnoreCase)]
    private static partial Regex StyleBlockRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex CssCommentRegex();

    [GeneratedRegex(@"repeat\(\s*auto-fill\s*,\s*minmax\(\s*([0-9.]+)px\s*,\s*1fr\s*\)\s*\)")]
    private static partial Regex AutoFillRegex();

    [GeneratedRegex(@"repeat\(\s*(\d+)\s*,\s*([^)]+)\)")]
    private static partial Regex RepeatCountRegex();
}
