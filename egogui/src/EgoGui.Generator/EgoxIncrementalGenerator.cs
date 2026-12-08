using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace EgoGui.Generator;

/// <summary>
/// Roslyn Incremental Source Generator that compiles <c>*.egox</c> single-file components
/// (HTML + UXML + React Props/Events + Scoped CSS) at build time into zero-GC L1 <c>EgoUi</c> C# partial classes.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EgoxIncrementalGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor ParseErrorDiagnostic = new(
        id: "EGOGUI001",
        title: "Invalid .egox component markup",
        messageFormat: "Failed to parse .egox component '{0}': {1}",
        category: "EgoGui.Generator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly Regex StyleBlockRegex = new(@"<style[^>]*>([\s\S]*?)</style>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CssCommentRegex = new(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);
    private static readonly Regex AutoFillRegex = new(@"repeat\(\s*auto-fill\s*,\s*minmax\(\s*([0-9.]+)px\s*,\s*1fr\s*\)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RepeatFrRegex = new(@"repeat\(\s*(\d+)\s*,\s*1fr\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var egoxFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".egox", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => (Path: file.Path, Content: file.GetText(ct)?.ToString() ?? string.Empty));

        var rootNamespace = context.AnalyzerConfigOptionsProvider
            .Select(static (opts, _) =>
                opts.GlobalOptions.TryGetValue("build_property.RootNamespace", out var ns) && !string.IsNullOrWhiteSpace(ns)
                    ? ns
                    : "GeneratedUi");

        var combined = egoxFiles.Combine(rootNamespace);

        context.RegisterSourceOutput(combined, static (spc, item) =>
        {
            var ((path, content), defaultNs) = item;
            if (string.IsNullOrWhiteSpace(content))
                return;

            var fileName = Path.GetFileNameWithoutExtension(path);
            try
            {
                var (componentName, source) = GenerateFromEgox(content, fileName, defaultNs);
                spc.AddSource($"{componentName}.egox.g.cs", SourceText.From(source, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                spc.ReportDiagnostic(Diagnostic.Create(ParseErrorDiagnostic, Location.None, path, ex.Message));
            }
        });
    }

    private static (string ComponentName, string Source) GenerateFromEgox(string egox, string fallbackName, string defaultNs)
    {
        var styleBlocks = new List<string>();
        var withoutStyles = StyleBlockRegex.Replace(egox, m =>
        {
            styleBlocks.Add(m.Groups[1].Value);
            return string.Empty;
        }).Trim();

        var doc = ParseXml(withoutStyles);
        var rootEl = doc.Root ?? throw new InvalidOperationException("Missing root element.");

        var componentName = fallbackName;
        var ns = defaultNs;
        var props = new List<(string TypeName, string Name)>();
        XElement bodyEl = rootEl;

        if (string.Equals(rootEl.Name.LocalName, "component", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rootEl.Name.LocalName, "UXML", StringComparison.OrdinalIgnoreCase))
        {
            var nameAttr = rootEl.Attribute("name")?.Value;
            if (!string.IsNullOrWhiteSpace(nameAttr))
                componentName = nameAttr!.Trim();

            var nsAttr = rootEl.Attribute("namespace")?.Value;
            if (!string.IsNullOrWhiteSpace(nsAttr))
                ns = nsAttr!.Trim();

            var propsAttr = rootEl.Attribute("props")?.Value;
            if (!string.IsNullOrWhiteSpace(propsAttr))
            {
                foreach (var part in propsAttr!.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var segs = part.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (segs.Length >= 2)
                        props.Add((segs[0], segs[1]));
                    else if (segs.Length == 1)
                        props.Add(("string", segs[0]));
                }
            }

            bodyEl = rootEl.Elements().FirstOrDefault(e => !string.Equals(e.Name.LocalName, "Style", StringComparison.OrdinalIgnoreCase))
                ?? new XElement("div");
        }

        var cssRules = ParseCss(styleBlocks);
        var events = new List<string>();
        var eventSet = new HashSet<string>(StringComparer.Ordinal);

        var sb = new StringBuilder(1536);
        sb.AppendLine("// <auto-generated> Compiled AOT from .egox by EgoGui.Generator (0 VDOM, 0 runtime XML parse). </auto-generated>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using EgoGui.Core;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns};");
        sb.AppendLine();

        if (props.Count > 0)
        {
            sb.AppendLine($"public readonly record struct {componentName}Props(");
            for (var i = 0; i < props.Count; i++)
            {
                var comma = i + 1 < props.Count ? "," : ");";
                sb.AppendLine($"    {props[i].TypeName} {ToPascal(props[i].Name)}{comma}");
            }
            sb.AppendLine();
        }

        sb.AppendLine($"public partial class {componentName}");
        sb.AppendLine("{");
        var sig = props.Count > 0 ? $"EgoUi ui, in {componentName}Props props" : "EgoUi ui";
        sb.AppendLine($"    public void Render({sig})");
        sb.AppendLine("    {");
        EmitElement(sb, bodyEl, cssRules, props, events, eventSet, indent: 2);
        sb.AppendLine("    }");

        foreach (var ev in events)
        {
            sb.AppendLine();
            sb.AppendLine($"    partial void On{ToPascal(ev)}();");
        }

        sb.AppendLine("}");
        return (componentName, sb.ToString());
    }

    private static void EmitElement(
        StringBuilder sb,
        XElement el,
        List<CssRule> rules,
        List<(string TypeName, string Name)> props,
        List<string> events,
        HashSet<string> eventSet,
        int indent)
    {
        var pad = new string(' ', indent * 4);
        var tag = NormalizeTag(el.Name.LocalName);
        var id = el.Attribute("id")?.Value ?? el.Attribute("name")?.Value ?? tag;
        var classes = (el.Attribute("class")?.Value ?? string.Empty)
            .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var decls = ResolveDecls(tag, id, classes, el.Attribute("style")?.Value, rules);
        var chain = BuildFluentChain(decls, tag);

        var onClickAttr = el.Attributes().FirstOrDefault(a =>
            string.Equals(a.Name.LocalName, "onclick", StringComparison.OrdinalIgnoreCase) ||
            (a.Name.NamespaceName == "urn:egogui:on" && string.Equals(a.Name.LocalName, "click", StringComparison.OrdinalIgnoreCase)));
        var onClick = onClickAttr is not null ? UnwrapBinding(onClickAttr.Value.Trim()) ?? onClickAttr.Value.Trim() : null;
        if (!string.IsNullOrEmpty(onClick) && eventSet.Add(onClick!))
            events.Add(onClick!);

        var rawText = el.Attribute("text")?.Value
            ?? string.Concat(el.Nodes().OfType<XText>().Select(t => t.Value)).Trim();

        switch (tag)
        {
            case "span":
            {
                var expr = BuildTextExpr(rawText);
                sb.AppendLine($"{pad}ui.Label(\"{Escape(id)}\", {expr}){chain};");
                break;
            }
            case "button":
            {
                var expr = BuildTextExpr(string.IsNullOrEmpty(rawText) ? "Button" : rawText);
                if (!string.IsNullOrEmpty(onClick))
                {
                    sb.AppendLine($"{pad}if (ui.Button(\"{Escape(id)}\", {expr}){chain}.Clicked())");
                    sb.AppendLine($"{pad}    On{ToPascal(onClick!)}();");
                }
                else
                {
                    sb.AppendLine($"{pad}ui.Button(\"{Escape(id)}\", {expr}){chain};");
                }
                break;
            }
            case "progress":
            {
                var rawVal = el.Attribute("value")?.Value.Trim() ?? "0.5";
                var b = UnwrapBinding(rawVal);
                var valExpr = b is not null ? $"props.{ToPascal(b)}" : $"{rawVal}f";
                sb.AppendLine($"{pad}ui.ProgressBar(\"{Escape(id)}\", {valExpr}){chain};");
                break;
            }
            case "img":
            {
                var rawSrc = el.Attribute("src")?.Value.Trim() ?? string.Empty;
                var b = UnwrapBinding(rawSrc);
                var srcExpr = b is not null && props.Any(p => p.Name.Equals(b, StringComparison.OrdinalIgnoreCase))
                    ? $"props.{ToPascal(b)}"
                    : "1UL";
                sb.AppendLine($"{pad}ui.Image(\"{Escape(id)}\", {srcExpr}){chain};");
                break;
            }
            default:
            {
                var ctor = BuildContainerCtor(tag, id, decls);
                sb.AppendLine($"{pad}using ({ctor}{chain})");
                sb.AppendLine($"{pad}{{");
                foreach (var child in el.Elements())
                {
                    if (string.Equals(child.Name.LocalName, "Style", StringComparison.OrdinalIgnoreCase))
                        continue;
                    EmitElement(sb, child, rules, props, events, eventSet, indent + 1);
                }
                sb.AppendLine($"{pad}}}");
                break;
            }
        }
    }

    private static string BuildContainerCtor(string tag, string id, Dictionary<string, string> decls)
    {
        var idLit = $"\"{Escape(id)}\"";
        if (tag == "scroll") return $"ui.Scroll({idLit})";
        if (tag == "row") return $"ui.Row({idLit})";
        if (tag == "column") return $"ui.Column({idLit})";

        if (tag == "grid" || (decls.TryGetValue("display", out var disp) && disp.Equals("grid", StringComparison.OrdinalIgnoreCase)))
        {
            if (decls.TryGetValue("grid-template-columns", out var gtc))
            {
                var autoM = AutoFillRegex.Match(gtc);
                if (autoM.Success)
                    return $"ui.Grid({idLit}, EgoGridTemplate.AutoFill({autoM.Groups[1].Value}f))";
                var repM = RepeatFrRegex.Match(gtc);
                if (repM.Success)
                    return $"ui.Grid({idLit}, EgoGridTemplate.RepeatFr({repM.Groups[1].Value}))";
            }
            return $"ui.Grid({idLit}, EgoGridTemplate.RepeatFr(2))";
        }

        return $"ui.Div({idLit})";
    }

    private static string BuildFluentChain(Dictionary<string, string> decls, string tag)
    {
        var sb = new StringBuilder();
        foreach (var kv in decls)
        {
            var k = kv.Key.ToLowerInvariant();
            var v = kv.Value.Trim();
            switch (k)
            {
                case "flex-direction":
                    sb.Append(v.Equals("row", StringComparison.OrdinalIgnoreCase) ? ".Row()" : ".Column()");
                    break;
                case "flex-wrap" when v.Equals("wrap", StringComparison.OrdinalIgnoreCase):
                    sb.Append(".Wrap()");
                    break;
                case "gap":
                    if (TryPx(v, out var g)) sb.Append($".Gap({g}f)");
                    break;
                case "padding":
                    if (TryPx(v.Split(' ')[0], out var p)) sb.Append($".Pad({p}f)");
                    break;
                case "flex-grow":
                    if (TryPx(v, out var gr)) sb.Append($".Grow({gr}f)");
                    break;
                case "width" when !v.EndsWith("%", StringComparison.Ordinal):
                    if (TryPx(v, out var w)) sb.Append($".Width({w}f)");
                    break;
                case "height" when !v.EndsWith("%", StringComparison.Ordinal):
                    if (TryPx(v, out var h)) sb.Append($".Height({h}f)");
                    break;
                case "border-radius":
                    if (TryPx(v.Split(' ')[0], out var r)) sb.Append($".Radius({r}f)");
                    break;
                case "chamfer":
                {
                    var parts = v.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 4 && TryPx(parts[0], out var tl) && TryPx(parts[1], out var tr) && TryPx(parts[2], out var br) && TryPx(parts[3], out var bl))
                        sb.Append($".Chamfer({tl}f, {tr}f, {br}f, {bl}f)");
                    break;
                }
                case "background":
                case "background-color":
                    if (v.StartsWith("#", StringComparison.Ordinal))
                        sb.Append($".Bg(EgoColor.FromHex(\"{v}\"))");
                    else if (v.StartsWith("var(", StringComparison.OrdinalIgnoreCase) && v.EndsWith(")", StringComparison.Ordinal))
                    {
                        var varName = v.Substring(4, v.Length - 5).Split(',')[0].Trim();
                        sb.Append($".Bg(ui.Theme.GetColor(\"{Escape(varName)}\"))");
                    }
                    break;
                case "font-size" when tag is "span" or "button":
                    if (TryPx(v, out var fs)) sb.Append($".FontSize({fs}f)");
                    break;
                case "font-weight" when tag is "span" or "button" && v.Equals("bold", StringComparison.OrdinalIgnoreCase):
                    sb.Append(".Bold()");
                    break;
                case "font-family" when tag is "span" or "button" && v.IndexOf("mono", StringComparison.OrdinalIgnoreCase) >= 0:
                    sb.Append(".Monospace()");
                    break;
                case "opacity":
                    if (TryPx(v, out var op)) sb.Append($".Opacity({op}f)");
                    break;
                case "hover-scale":
                    if (TryPx(v, out var hs)) sb.Append($".HoverScale({hs}f)");
                    break;
                case "active-scale":
                    if (TryPx(v, out var acts)) sb.Append($".ActiveScale({acts}f)");
                    break;
                case "transition":
                {
                    var parts = v.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 1 && TrySeconds(parts[0], out var sec))
                    {
                        var ease = parts.Length >= 2 ? MapCssEase(parts[1]) : "EgoEase.OutCubic";
                        sb.Append($".Transition({sec}f, {ease})");
                    }
                    break;
                }
            }
        }
        return sb.ToString();
    }

    private static string BuildTextExpr(string raw)
    {
        var b = UnwrapBinding(raw);
        return b is not null ? $"props.{ToPascal(b)}" : $"\"{Escape(raw)}\"";
    }

    private static XDocument ParseXml(string xml)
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

    private sealed class CssRule
    {
        public string Selector = string.Empty;
        public string? Pseudo;
        public Dictionary<string, string> Decls = new(StringComparer.OrdinalIgnoreCase);
    }

    private static List<CssRule> ParseCss(List<string> blocks)
    {
        var list = new List<CssRule>();
        foreach (var block in blocks)
        {
            var clean = CssCommentRegex.Replace(block, string.Empty);
            var idx = 0;
            while (idx < clean.Length)
            {
                var open = clean.IndexOf('{', idx);
                if (open < 0) break;
                var close = clean.IndexOf('}', open + 1);
                if (close < 0) break;

                var selPart = clean.Substring(idx, open - idx).Trim();
                var body = clean.Substring(open + 1, close - open - 1);
                idx = close + 1;

                foreach (var rawSel in selPart.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var s = rawSel.Trim();
                    string? pseudo = null;
                    var colon = s.IndexOf(':');
                    if (colon >= 0)
                    {
                        pseudo = s.Substring(colon + 1).Trim();
                        s = s.Substring(0, colon).Trim();
                    }
                    var rule = new CssRule { Selector = s, Pseudo = pseudo };
                    ParseDecls(body, rule.Decls);
                    list.Add(rule);
                }
            }
        }
        return list;
    }

    private static Dictionary<string, string> ResolveDecls(string tag, string id, string[] classes, string? inlineStyle, List<CssRule> rules)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rules)
        {
            if (!string.IsNullOrEmpty(r.Pseudo)) continue;
            var match = r.Selector.StartsWith("#", StringComparison.Ordinal)
                ? string.Equals(r.Selector.Substring(1), id, StringComparison.Ordinal)
                : r.Selector.StartsWith(".", StringComparison.Ordinal)
                    ? Array.IndexOf(classes, r.Selector.Substring(1)) >= 0
                    : string.Equals(NormalizeTag(r.Selector), tag, StringComparison.OrdinalIgnoreCase);

            if (!match) continue;
            foreach (var kv in r.Decls)
                merged[kv.Key] = kv.Value;
        }
        if (!string.IsNullOrWhiteSpace(inlineStyle))
            ParseDecls(inlineStyle!, merged);
        return merged;
    }

    private static void ParseDecls(string body, Dictionary<string, string> dst)
    {
        foreach (var d in body.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var c = d.IndexOf(':');
            if (c <= 0) continue;
            var k = d.Substring(0, c).Trim();
            var v = d.Substring(c + 1).Trim();
            if (k.Length > 0 && v.Length > 0) dst[k] = v;
        }
    }

    private static string NormalizeTag(string raw) => raw.Trim().ToLowerInvariant() switch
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
        var other => other,
    };

    private static string? UnwrapBinding(string s) =>
        s.Length >= 3 && s[0] == '{' && s[s.Length - 1] == '}' ? s.Substring(1, s.Length - 2).Trim() : null;

    private static bool TryPx(string raw, out string formatted)
    {
        var s = raw.EndsWith("px", StringComparison.OrdinalIgnoreCase) ? raw.Substring(0, raw.Length - 2).Trim() : raw.Trim();
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
        {
            formatted = val.ToString(CultureInfo.InvariantCulture);
            return true;
        }
        formatted = "0";
        return false;
    }

    private static bool TrySeconds(string raw, out string formatted)
    {
        var s = raw.Trim();
        var isMs = s.EndsWith("ms", StringComparison.OrdinalIgnoreCase);
        if (isMs) s = s.Substring(0, s.Length - 2).Trim();
        else if (s.EndsWith("s", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 1).Trim();
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
        {
            if (isMs) val *= 0.001f;
            formatted = val.ToString(CultureInfo.InvariantCulture);
            return true;
        }
        formatted = "0.16";
        return false;
    }

    private static string MapCssEase(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "linear" => "EgoEase.Linear",
        "ease-in" => "EgoEase.InCubic",
        "ease-out" => "EgoEase.OutCubic",
        "ease-in-out" => "EgoEase.InOutCubic",
        "back" or "out-back" => "EgoEase.OutBack",
        "bounce" or "out-bounce" => "EgoEase.OutBounce",
        "elastic" or "out-elastic" => "EgoEase.OutElastic",
        "expo" or "out-expo" => "EgoEase.OutExpo",
        _ => "EgoEase.OutCubic",
    };

    private static string ToPascal(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        var up = true;
        foreach (var ch in raw)
        {
            if (ch is '_' or '-' or ' ') { up = true; continue; }
            sb.Append(up ? char.ToUpperInvariant(ch) : ch);
            up = false;
        }
        return sb.Length > 0 ? sb.ToString() : "Unnamed";
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
