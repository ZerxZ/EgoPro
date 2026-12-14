using System.Text.RegularExpressions;
using EgoGui.Core;

namespace EgoGui.Diagrams;

public enum EgoUmlNodeKind : byte
{
    Class = 0,
    Interface = 1,
    State = 2,
    StartEnd = 3,
    Entity = 4,
}

public sealed class EgoUmlNode
{
    public required string Id { get; init; }
    public string Title { get; set; } = string.Empty;
    public string Stereotype { get; set; } = string.Empty;
    public EgoUmlNodeKind Kind { get; set; } = EgoUmlNodeKind.State;
    public List<string> Fields { get; } = [];
    public List<string> Methods { get; } = [];
    public int Layer { get; set; }
    public int OrderInLayer { get; set; }
    public EgoRect Bounds { get; set; }
}

public sealed record EgoUmlEdge(string FromId, string ToId, string Label, string ArrowKind);

public sealed class EgoUmlDiagram
{
    public string Title { get; set; } = "UML Diagram";
    public List<EgoUmlNode> Nodes { get; } = [];
    public List<EgoUmlEdge> Edges { get; } = [];
    public EgoVec2 TotalSize { get; set; } = new(600f, 400f);

    public EgoUmlNode GetOrAddNode(string id, EgoUmlNodeKind defaultKind = EgoUmlNodeKind.State)
    {
        var existing = Nodes.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.Ordinal));
        if (existing is not null)
            return existing;

        var created = new EgoUmlNode
        {
            Id = id,
            Title = id == "[*]" ? "●" : id,
            Kind = id == "[*]" ? EgoUmlNodeKind.StartEnd : defaultKind,
        };
        Nodes.Add(created);
        return created;
    }
}

/// <summary>
/// Pure C# zero-dependency UML parser, layered auto-layout engine, and <see cref="EgoUi"/> renderer.
/// Supports PlantUML (.puml/.uml) as well as automatic diagram extraction from EraScript (.erk / .erc).
/// </summary>
public static partial class EgoUmlDiagramEngine
{
    [GeneratedRegex(@"^(class|interface|enum|state|entity)\s+""?([A-Za-z0-9_\u4e00-\u9fa5\-]+)""?(?:\s+as\s+([A-Za-z0-9_]+))?(?:\s*<<([^>]+)>>)?\s*(\{)?$", RegexOptions.IgnoreCase)]
    private static partial Regex BlockHeaderRegex();

    [GeneratedRegex(@"^(\[\*\]|[A-Za-z0-9_\u4e00-\u9fa5\-]+)\s*(<\|--|--\|>|\.\.>|\.\.-|-->|->|--\*|--o|--)\s*(\[\*\]|[A-Za-z0-9_\u4e00-\u9fa5\-]+)(?:\s*:\s*(.+))?$")]
    private static partial Regex EdgeLineRegex();

    [GeneratedRegex(@"^@EVENT\s*\(?""?([A-Za-z0-9_\-]+)""?\)?", RegexOptions.IgnoreCase)]
    private static partial Regex ErkEventRegex();

    [GeneratedRegex(@"^@CHOICE\s+""([^""]+)""\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ErkChoiceRegex();

    [GeneratedRegex(@"^(chara|location|item|talent|deck)\s+([A-Za-z0-9_\-]+)\s*\{", RegexOptions.IgnoreCase)]
    private static partial Regex ErcBlockRegex();

    public static EgoUmlDiagram ParsePlantUml(string source)
    {
        var diagram = new EgoUmlDiagram();
        if (string.IsNullOrWhiteSpace(source))
            return diagram;

        var lines = source.Replace("\r", "").Split('\n');
        EgoUmlNode? openBlock = null;
        var startEndCounter = 0;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('\'') || line.StartsWith("//", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("@startuml", StringComparison.OrdinalIgnoreCase))
            {
                var rest = line["@startuml".Length..].Trim();
                if (!string.IsNullOrEmpty(rest)) diagram.Title = rest;
                continue;
            }
            if (line.StartsWith("@enduml", StringComparison.OrdinalIgnoreCase)) break;
            if (line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            {
                diagram.Title = line["title ".Length..].Trim();
                continue;
            }

            if (openBlock is not null)
            {
                if (line == "}") { openBlock = null; continue; }
                if (line.Contains('(') && line.Contains(')')) openBlock.Methods.Add(line);
                else if (line != "--" && line != "==") openBlock.Fields.Add(line);
                continue;
            }

            var bm = BlockHeaderRegex().Match(line);
            if (bm.Success)
            {
                var kindWord = bm.Groups[1].Value.ToLowerInvariant();
                var title = bm.Groups[2].Value;
                var id = bm.Groups[3].Success ? bm.Groups[3].Value : title;
                var stereo = bm.Groups[4].Success ? bm.Groups[4].Value : string.Empty;
                var kind = kindWord switch
                {
                    "interface" => EgoUmlNodeKind.Interface,
                    "state" => EgoUmlNodeKind.State,
                    "entity" => EgoUmlNodeKind.Entity,
                    _ => EgoUmlNodeKind.Class,
                };
                var node = diagram.GetOrAddNode(id, kind);
                node.Title = title;
                node.Kind = kind;
                if (!string.IsNullOrEmpty(stereo)) node.Stereotype = stereo;
                else if (kind == EgoUmlNodeKind.Interface) node.Stereotype = "interface";
                else if (kindWord == "enum") node.Stereotype = "enum";
                if (bm.Groups[5].Success) openBlock = node;
                continue;
            }

            var em = EdgeLineRegex().Match(line);
            if (em.Success)
            {
                var rawFrom = em.Groups[1].Value;
                var arrow = em.Groups[2].Value;
                var rawTo = em.Groups[3].Value;
                var label = em.Groups[4].Success ? em.Groups[4].Value.Trim() : string.Empty;
                var fromId = rawFrom == "[*]" ? $"__start_{++startEndCounter}" : rawFrom;
                var toId = rawTo == "[*]" ? $"__end_{++startEndCounter}" : rawTo;

                var fromNode = diagram.GetOrAddNode(fromId, rawFrom == "[*]" ? EgoUmlNodeKind.StartEnd : EgoUmlNodeKind.State);
                if (rawFrom == "[*]") { fromNode.Kind = EgoUmlNodeKind.StartEnd; fromNode.Title = "●"; }
                var toNode = diagram.GetOrAddNode(toId, rawTo == "[*]" ? EgoUmlNodeKind.StartEnd : EgoUmlNodeKind.State);
                if (rawTo == "[*]") { toNode.Kind = EgoUmlNodeKind.StartEnd; toNode.Title = "◎"; }

                diagram.Edges.Add(arrow == "<|--"
                    ? new EgoUmlEdge(toId, fromId, label, arrow)
                    : new EgoUmlEdge(fromId, toId, label, arrow));
            }
        }

        ComputeAutoLayout(diagram);
        return diagram;
    }

    public static EgoUmlDiagram FromEraKojo(string erkSource, string title = "口上剧情分支 UML")
    {
        var diagram = new EgoUmlDiagram { Title = title };
        if (string.IsNullOrWhiteSpace(erkSource)) return diagram;

        var entry = diagram.GetOrAddNode("__entry", EgoUmlNodeKind.StartEnd);
        entry.Title = "●";
        EgoUmlNode? currentEvent = null;
        var choiceIdx = 0;

        foreach (var raw in erkSource.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            var evMatch = ErkEventRegex().Match(line);
            if (evMatch.Success)
            {
                currentEvent = diagram.GetOrAddNode(evMatch.Groups[1].Value, EgoUmlNodeKind.State);
                currentEvent.Stereotype = "EVENT";
                diagram.Edges.Add(new EgoUmlEdge(entry.Id, currentEvent.Id, "触发", "-->"));
                continue;
            }
            if (currentEvent is null) continue;

            if (line.StartsWith("@DO", StringComparison.OrdinalIgnoreCase))
            {
                currentEvent.Methods.Add(line);
            }
            else
            {
                var cm = ErkChoiceRegex().Match(line);
                if (cm.Success)
                {
                    var cid = cm.Groups[1].Value;
                    var clbl = cm.Groups[2].Value;
                    var target = diagram.GetOrAddNode($"{currentEvent.Id}_{cid}_{++choiceIdx}", EgoUmlNodeKind.State);
                    target.Title = cid;
                    target.Stereotype = "CHOICE";
                    target.Fields.Add(clbl);
                    diagram.Edges.Add(new EgoUmlEdge(currentEvent.Id, target.Id, clbl, "-->"));
                }
            }
        }

        ComputeAutoLayout(diagram);
        return diagram;
    }

    public static EgoUmlDiagram FromEraConfig(string ercSource, string title = "世界数据实体 UML")
    {
        var diagram = new EgoUmlDiagram { Title = title };
        if (string.IsNullOrWhiteSpace(ercSource)) return diagram;

        EgoUmlNode? cur = null;
        var braceDepth = 0;
        foreach (var raw in ercSource.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
            if (cur is null)
            {
                var m = ErcBlockRegex().Match(line);
                if (m.Success)
                {
                    cur = diagram.GetOrAddNode(m.Groups[2].Value, EgoUmlNodeKind.Entity);
                    cur.Stereotype = m.Groups[1].Value.ToLowerInvariant();
                    braceDepth = 1;
                }
                continue;
            }

            foreach (var ch in line)
            {
                if (ch == '{') braceDepth++;
                else if (ch == '}') braceDepth--;
            }
            if (braceDepth <= 0) { cur = null; braceDepth = 0; continue; }

            if (line.Contains('=') && cur.Fields.Count < 8)
                cur.Fields.Add(line);
        }

        ComputeAutoLayout(diagram);
        return diagram;
    }

    public static void ComputeAutoLayout(EgoUmlDiagram diagram)
    {
        if (diagram.Nodes.Count == 0)
        {
            diagram.TotalSize = new EgoVec2(320f, 200f);
            return;
        }

        var inDegree = new Dictionary<string, int>(StringComparer.Ordinal);
        var adj = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var n in diagram.Nodes) { inDegree[n.Id] = 0; adj[n.Id] = []; n.Layer = 0; }

        foreach (var e in diagram.Edges)
        {
            if (adj.ContainsKey(e.FromId) && inDegree.ContainsKey(e.ToId) && e.FromId != e.ToId)
            {
                adj[e.FromId].Add(e.ToId);
                inDegree[e.ToId]++;
            }
        }

        var queue = new Queue<string>(diagram.Nodes.Where(n => inDegree[n.Id] == 0).Select(n => n.Id));
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var byId = diagram.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);

        while (queue.Count > 0)
        {
            var u = queue.Dequeue();
            if (!visited.Add(u)) continue;
            var uLayer = byId[u].Layer;
            foreach (var v in adj[u])
            {
                byId[v].Layer = Math.Max(byId[v].Layer, uLayer + 1);
                if (--inDegree[v] <= 0) queue.Enqueue(v);
            }
        }

        var layers = diagram.Nodes.GroupBy(n => n.Layer).OrderBy(g => g.Key).ToList();
        float curY = 24f, maxW = 320f;
        foreach (var group in layers)
        {
            float curX = 28f, rowH = 0f;
            var order = 0;
            foreach (var n in group)
            {
                n.OrderInLayer = order++;
                var (nw, nh) = MeasureNodeBox(n);
                n.Bounds = new EgoRect(curX, curY, nw, nh);
                curX += nw + 36f;
                rowH = MathF.Max(rowH, nh);
            }
            maxW = MathF.Max(maxW, curX + 28f);
            curY += rowH + 56f;
        }

        diagram.TotalSize = new EgoVec2(maxW, curY + 24f);
    }

    /// <summary>Renders the UML diagram directly inside an <see cref="EgoUi"/> container using L1 absolute nodes.</summary>
    public static void Render(EgoUi ui, ReadOnlySpan<char> id, EgoUmlDiagram diagram)
    {
        using var canvas = ui.Div(id).Grow(1f).Bg(EgoColor.FromHex("#0B0E15")).Radius(8f).Overflow(EgoOverflow.Scroll);
        ui.Label("uml_title", $"UML: {diagram.Title} ({diagram.Nodes.Count} 节点 / {diagram.Edges.Count} 连线)")
            .Bold().FontSize(13f).Color(EgoColor.FromHex("#E9C46A"));

        for (var i = 0; i < diagram.Nodes.Count; i++)
        {
            var n = diagram.Nodes[i];
            var accent = n.Kind switch
            {
                EgoUmlNodeKind.Interface => EgoColor.FromHex("#2A9D8F"),
                EgoUmlNodeKind.Class => EgoColor.FromHex("#4EA8DE"),
                EgoUmlNodeKind.Entity => EgoColor.FromHex("#E9C46A"),
                _ => EgoColor.FromHex("#E76F51"),
            };

            using (ui.Key(n.Id))
            using (ui.Column("node")
                .Position(EgoPosition.Absolute)
                .Inset(n.Bounds.Y + 24f, n.Bounds.X)
                .Size(n.Bounds.Width, n.Bounds.Height)
                .Pad(6f).Gap(3f)
                .Bg(EgoColor.FromHex("#1A2336"))
                .Border(1.5f, accent)
                .Radius(7f))
            {
                if (!string.IsNullOrEmpty(n.Stereotype))
                    ui.Label("stereo", $"«{n.Stereotype}»").FontSize(11f).Color(accent);
                ui.Label("title", n.Title).Bold().FontSize(13f);
                for (var f = 0; f < Math.Min(3, n.Fields.Count); f++)
                    ui.Label($"f{f}", n.Fields[f]).FontSize(11f).Color(EgoColor.FromHex("#9FB0CC"));
            }
        }
    }

    private static (float Width, float Height) MeasureNodeBox(EgoUmlNode n)
    {
        if (n.Kind == EgoUmlNodeKind.StartEnd) return (44f, 36f);
        var maxChars = Math.Max(n.Title.Length + 2, n.Stereotype.Length + 4);
        foreach (var f in n.Fields) maxChars = Math.Max(maxChars, Math.Min(28, f.Length));
        var w = Math.Clamp(maxChars * 9f + 26f, 148f, 260f);
        var h = MathF.Max(46f, (string.IsNullOrEmpty(n.Stereotype) ? 30f : 44f) + Math.Min(3, n.Fields.Count) * 18f + 10f);
        return (w, h);
    }
}
