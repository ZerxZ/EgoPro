using System.Globalization;

namespace EgoGui.Widgets;

/// <summary>
/// Game-state &amp; mutation bridge for <see cref="EgoDialogueScriptRunner"/> (analogous to Godot Dialogue Manager's
/// <c>extra_game_states</c> autoload/object resolver, 100% reflection-free &amp; NativeAOT-safe!).
/// </summary>
public interface IEgoDialogueStateHost
{
    bool TryGetVariable(string name, out object? value);
    void SetVariable(string name, object? value);
    void ExecuteAction(string expression);
    string ResolveSpeakerAccentHex(string characterName) => "#38E1FF";
}

/// <summary>
/// Built-in dictionary-backed <see cref="IEgoDialogueStateHost"/> with optional custom action hook.
/// </summary>
public sealed class EgoDialogueMemoryState : IEgoDialogueStateHost
{
    private readonly Dictionary<string, object?> _vars = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _speakerAccents = new(StringComparer.OrdinalIgnoreCase);

    public Action<string>? OnAction { get; set; }
    public List<string> ExecutedActions { get; } = [];

    public void Set(string name, object? value) => _vars[name] = value;
    public object? Get(string name) => _vars.TryGetValue(name, out object? v) ? v : null;
    public void SetSpeakerAccent(string speaker, string accentHex) => _speakerAccents[speaker] = accentHex;

    public bool TryGetVariable(string name, out object? value) => _vars.TryGetValue(name, out value);
    public void SetVariable(string name, object? value) => _vars[name] = value;

    public void ExecuteAction(string expression)
    {
        ExecutedActions.Add(expression);
        OnAction?.Invoke(expression);
    }

    public string ResolveSpeakerAccentHex(string characterName) =>
        _speakerAccents.TryGetValue(characterName, out string? hex) ? hex : "#38E1FF";
}

/// <summary>
/// Compiled pure-C# representation of a Godot Dialogue Manager <c>.dialogue</c> script:
/// supports <c>~ cue</c> labels, <c>Character: text [#tags]</c>, <c>- Response [if cond]</c> nested branches,
/// <c>=&gt; cue</c> / <c>=&gt; END</c>, <c>if / elif / else</c>, <c>set var = expr</c>, <c>do func()</c>,
/// and <c>%weight</c> weighted random siblings.
/// </summary>
public sealed class EgoDialogueScript
{
    internal enum NodeKind : byte
    {
        Dialogue = 0,
        Response = 1,
        Goto = 2,
        Mutation = 3,
        Condition = 4,
    }

    internal sealed class ScriptNode
    {
        public string Id = "";
        public int Indent;
        public NodeKind Kind;
        public string Character = "";
        public string Text = "";
        public string Condition = "";
        public string MutationKind = "";
        public string MutationExpr = "";
        public string GotoTarget = "";
        public float Weight = 1f;
        public bool IsWeightedRandom;
        public string StaticId = "";
        public string NextId = "";
        public string NextIdIfFalse = "";
        public List<string> ResponseIds = [];
        public List<string> RandomSiblingIds = [];
    }

    internal Dictionary<string, ScriptNode> Nodes { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, string> Cues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string FirstLineId { get; internal set; } = "";

    public IReadOnlyCollection<string> CueNames => Cues.Keys;

    public static EgoDialogueScript Compile(string source)
    {
        var script = new EgoDialogueScript();
        if (string.IsNullOrEmpty(source))
            return script;

        string[] rawLines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var parsedEntries = new List<(int LineNo, int Indent, string Content)>();

        for (int i = 0; i < rawLines.Length; i++)
        {
            string raw = rawLines[i];
            string trimmed = raw.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                continue;
            int indent = CountIndentLevel(raw);
            parsedEntries.Add((i + 1, indent, trimmed));
        }

        // Pass 1: Build flat node list + cue table
        var nodeOrder = new List<ScriptNode>();
        string? pendingCue = null;

        for (int idx = 0; idx < parsedEntries.Count; idx++)
        {
            var (lineNo, indent, content) = parsedEntries[idx];

            // ~ cue_title
            if (content.StartsWith("~ ", StringComparison.Ordinal) || content.StartsWith("~\t", StringComparison.Ordinal))
            {
                pendingCue = content[1..].Trim();
                continue;
            }

            string nodeId = lineNo.ToString(CultureInfo.InvariantCulture);
            var node = ParseSingleStatement(nodeId, indent, content);
            script.Nodes[nodeId] = node;
            nodeOrder.Add(node);

            if (pendingCue is not null)
            {
                script.Cues[pendingCue] = nodeId;
                pendingCue = null;
            }
            if (string.IsNullOrEmpty(script.FirstLineId))
                script.FirstLineId = nodeId;
        }

        // Pass 2: Link indentation-scoped control flow (responses, if/elif/else, sequential next_id, weighted randoms)
        for (int i = 0; i < nodeOrder.Count; i++)
        {
            ScriptNode cur = nodeOrder[i];

            if (cur.Kind == NodeKind.Condition)
            {
                // True branch = first child with indent > cur.Indent
                if (i + 1 < nodeOrder.Count && nodeOrder[i + 1].Indent > cur.Indent)
                    cur.NextId = nodeOrder[i + 1].Id;
                else
                    cur.NextId = FindNextSiblingOrAncestorNext(nodeOrder, i, cur.Indent);

                // False branch = next sibling at same indent (elif/else or next statement)
                cur.NextIdIfFalse = FindNextAfterBlock(nodeOrder, i, cur.Indent);
                continue;
            }

            if (cur.Kind == NodeKind.Response)
            {
                // First indented child inside response option, or exit response block
                if (i + 1 < nodeOrder.Count && nodeOrder[i + 1].Indent > cur.Indent)
                    cur.NextId = nodeOrder[i + 1].Id;
                else
                    cur.NextId = FindNextAfterResponseGroup(nodeOrder, i, cur.Indent);
                continue;
            }

            if (cur.Kind == NodeKind.Goto)
                continue;

            // Dialogue or Mutation: attach immediate Response group if following at same indent!
            if (cur.Kind == NodeKind.Dialogue)
            {
                int scan = i + 1;
                while (scan < nodeOrder.Count)
                {
                    ScriptNode cand = nodeOrder[scan];
                    if (cand.Indent == cur.Indent && cand.Kind == NodeKind.Response)
                    {
                        cur.ResponseIds.Add(cand.Id);
                        // Skip this response's indented children
                        scan++;
                        while (scan < nodeOrder.Count && nodeOrder[scan].Indent > cur.Indent)
                            scan++;
                    }
                    else
                    {
                        break;
                    }
                }

                // Group consecutive weighted random siblings (% ...)
                if (cur.IsWeightedRandom && cur.RandomSiblingIds.Count == 0)
                {
                    int rScan = i;
                    var group = new List<ScriptNode>();
                    while (rScan < nodeOrder.Count && nodeOrder[rScan].Indent == cur.Indent && nodeOrder[rScan].IsWeightedRandom)
                    {
                        group.Add(nodeOrder[rScan]);
                        rScan++;
                    }
                    if (group.Count > 1)
                    {
                        string afterGroup = rScan < nodeOrder.Count && nodeOrder[rScan].Indent <= cur.Indent
                            ? FindNextSiblingOrAncestorNext(nodeOrder, rScan - 1, cur.Indent)
                            : "";
                        foreach (ScriptNode gn in group)
                        {
                            gn.RandomSiblingIds = group.Select(static x => x.Id).ToList();
                            gn.NextId = afterGroup;
                        }
                        continue;
                    }
                }
            }

            if (cur.ResponseIds.Count > 0)
            {
                cur.NextId = "";
            }
            else
            {
                cur.NextId = FindNextSiblingOrAncestorNext(nodeOrder, i, cur.Indent);
            }
        }

        return script;
    }

    private static string FindNextAfterBlock(List<ScriptNode> list, int idx, int blockIndent)
    {
        for (int j = idx + 1; j < list.Count; j++)
        {
            if (list[j].Indent <= blockIndent)
                return list[j].Id;
        }
        return "";
    }

    private static string FindNextAfterResponseGroup(List<ScriptNode> list, int idx, int respIndent)
    {
        int j = idx + 1;
        while (j < list.Count)
        {
            if (list[j].Indent > respIndent) { j++; continue; }
            if (list[j].Indent == respIndent && list[j].Kind == NodeKind.Response) { j++; continue; }
            return list[j].Id;
        }
        return "";
    }

    private static string FindNextSiblingOrAncestorNext(List<ScriptNode> list, int idx, int curIndent)
    {
        for (int j = idx + 1; j < list.Count; j++)
        {
            ScriptNode next = list[j];
            if (next.Indent > curIndent)
                continue;

            // If we exited an if/elif/else branch, skip remaining sibling elif/else blocks at same level!
            if (next.Kind == NodeKind.Condition &&
                (string.Equals(next.MutationKind, "elif", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(next.MutationKind, "else", StringComparison.OrdinalIgnoreCase)))
            {
                curIndent = next.Indent;
                continue;
            }

            // If we exited a Response child block back to a sibling Response, skip all remaining sibling responses!
            if (next.Kind == NodeKind.Response && next.Indent < curIndent)
            {
                int respIndent = next.Indent;
                while (j < list.Count && (list[j].Indent > respIndent || (list[j].Indent == respIndent && list[j].Kind == NodeKind.Response)))
                    j++;
                return j < list.Count ? list[j].Id : "";
            }

            return next.Id;
        }
        return "";
    }

    private static int CountIndentLevel(string raw)
    {
        int spaces = 0;
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] == '\t') spaces += 4;
            else if (raw[i] == ' ') spaces += 1;
            else break;
        }
        return spaces / 2;
    }

    private static ScriptNode ParseSingleStatement(string id, int indent, string content)
    {
        // Extract optional [ID:static_key]
        string staticId = "";
        int idTagIdx = content.IndexOf("[ID:", StringComparison.Ordinal);
        if (idTagIdx >= 0)
        {
            int idEnd = content.IndexOf(']', idTagIdx + 4);
            if (idEnd > idTagIdx + 4)
            {
                staticId = content[(idTagIdx + 4)..idEnd].Trim();
                content = (content[..idTagIdx] + content[(idEnd + 1)..]).Trim();
            }
        }

        // => cue / => END
        if (content.StartsWith("=>", StringComparison.Ordinal))
        {
            string target = content.StartsWith("=><", StringComparison.Ordinal)
                ? content[3..].Trim()
                : content[2..].Trim();
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Goto, GotoTarget = target, StaticId = staticId };
        }

        // - Response option [if cond] [=> target]
        if (content.StartsWith("- ", StringComparison.Ordinal))
        {
            string body = content[2..].Trim();
            string cond = "";
            string inlineGoto = "";

            int gotoIdx = body.IndexOf("=>", StringComparison.Ordinal);
            if (gotoIdx >= 0)
            {
                inlineGoto = body[(gotoIdx + 2)..].Trim();
                body = body[..gotoIdx].Trim();
            }

            int ifIdx = body.IndexOf("[if ", StringComparison.OrdinalIgnoreCase);
            if (ifIdx >= 0)
            {
                int ifEnd = body.IndexOf(']', ifIdx + 4);
                if (ifEnd > ifIdx + 4)
                {
                    cond = body[(ifIdx + 4)..ifEnd].Trim().TrimEnd('/').Trim();
                    body = (body[..ifIdx] + body[(ifEnd + 1)..]).Trim();
                }
            }

            return new ScriptNode
            {
                Id = id,
                Indent = indent,
                Kind = NodeKind.Response,
                Text = body,
                Condition = cond,
                GotoTarget = inlineGoto,
                StaticId = staticId,
            };
        }

        // if / elif / else
        if (content.StartsWith("if ", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Condition, MutationKind = "if", Condition = content[3..].Trim().TrimEnd(':').Trim() };
        }
        if (content.StartsWith("elif ", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Condition, MutationKind = "elif", Condition = content[5..].Trim().TrimEnd(':').Trim() };
        }
        if (string.Equals(content, "else", StringComparison.OrdinalIgnoreCase) || string.Equals(content, "else:", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Condition, MutationKind = "else", Condition = "true" };
        }

        // set / do / do! mutations
        if (content.StartsWith("set ", StringComparison.OrdinalIgnoreCase))
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Mutation, MutationKind = "set", MutationExpr = content[4..].Trim() };
        if (content.StartsWith("do! ", StringComparison.OrdinalIgnoreCase))
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Mutation, MutationKind = "do!", MutationExpr = content[4..].Trim() };
        if (content.StartsWith("do ", StringComparison.OrdinalIgnoreCase))
            return new ScriptNode { Id = id, Indent = indent, Kind = NodeKind.Mutation, MutationKind = "do", MutationExpr = content[3..].Trim() };

        // Optional weighted random prefix (% or %2.5 )
        bool isRandom = false;
        float weight = 1f;
        if (content.StartsWith('%'))
        {
            int sp = content.IndexOf(' ');
            if (sp > 0)
            {
                isRandom = true;
                string wStr = content[1..sp].Trim();
                if (wStr.Length > 0 && float.TryParse(wStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedW))
                    weight = MathF.Max(0.01f, parsedW);
                content = content[(sp + 1)..].Trim();
            }
        }

        // Character: Dialogue text (ignore colons inside [tags] or URLs like res://)
        string speaker = "";
        string dialogueText = content;
        int colonIdx = FindSpeakerColon(content);
        if (colonIdx > 0)
        {
            speaker = content[..colonIdx].Trim();
            dialogueText = content[(colonIdx + 1)..].Trim();
        }

        return new ScriptNode
        {
            Id = id,
            Indent = indent,
            Kind = NodeKind.Dialogue,
            Character = speaker,
            Text = dialogueText,
            IsWeightedRandom = isRandom,
            Weight = weight,
            StaticId = staticId,
        };
    }

    private static int FindSpeakerColon(string line)
    {
        int bracketDepth = 0;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '[') { bracketDepth++; continue; }
            if (c == ']') { bracketDepth = Math.Max(0, bracketDepth - 1); continue; }
            if (bracketDepth > 0) continue;
            if (c == ':' || c == '：')
            {
                // Ignore "res://" or "http://"
                if (c == ':' && i + 2 < line.Length && line[i + 1] == '/' && line[i + 2] == '/')
                    return -1;
                string candidate = line[..i].Trim();
                if (candidate.Length is > 0 and <= 24 && !candidate.Contains('，') && !candidate.Contains('。'))
                    return i;
                return -1;
            }
        }
        return -1;
    }
}

/// <summary>
/// Stateless-friendly Dialogue Manager Runtime Runner for <see cref="EgoDialogueScript"/>:
/// mirrors Godot Dialogue Manager's <c>get_next_dialogue_line(key)</c>, evaluating conditions, mutations,
/// random siblings, variable interpolations, and branching responses with zero reflection!
/// </summary>
public sealed class EgoDialogueScriptRunner
{
    private readonly EgoDialogueScript _script;
    private readonly IEgoDialogueStateHost _state;
    private readonly Random _rng;

    public event Action<string>? PassedCue;
    public event Action<string, string>? Mutated;

    public EgoDialogueScriptRunner(EgoDialogueScript script, IEgoDialogueStateHost? state = null, int? seed = null)
    {
        _script = script;
        _state = state ?? new EgoDialogueMemoryState();
        _rng = seed.HasValue ? new Random(seed.Value) : Random.Shared;
    }

    public EgoDialogueLine? GetNextDialogueLine(string cueOrLineId = "")
    {
        string curId = ResolveEntryId(cueOrLineId);
        int guard = 0;

        while (!string.IsNullOrEmpty(curId) && guard++ < 512)
        {
            if (string.Equals(curId, "END", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(curId, "END!", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!_script.Nodes.TryGetValue(curId, out EgoDialogueScript.ScriptNode? node))
                return null;

            switch (node.Kind)
            {
                case EgoDialogueScript.NodeKind.Goto:
                    if (string.Equals(node.GotoTarget, "END", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(node.GotoTarget, "END!", StringComparison.OrdinalIgnoreCase))
                    {
                        return null;
                    }
                    PassedCue?.Invoke(node.GotoTarget);
                    curId = ResolveEntryId(node.GotoTarget);
                    continue;

                case EgoDialogueScript.NodeKind.Mutation:
                    ExecuteMutation(node.MutationKind, node.MutationExpr);
                    curId = node.NextId;
                    continue;

                case EgoDialogueScript.NodeKind.Condition:
                    bool condOk = EvaluateCondition(node.Condition);
                    curId = condOk ? node.NextId : node.NextIdIfFalse;
                    continue;

                case EgoDialogueScript.NodeKind.Response:
                    curId = !string.IsNullOrEmpty(node.GotoTarget) ? ResolveEntryId(node.GotoTarget) : node.NextId;
                    continue;

                case EgoDialogueScript.NodeKind.Dialogue:
                    if (node.RandomSiblingIds.Count > 1)
                        node = PickWeightedSibling(node);

                    var responses = new List<EgoDialogueResponse>(node.ResponseIds.Count);
                    foreach (string rid in node.ResponseIds)
                    {
                        if (!_script.Nodes.TryGetValue(rid, out EgoDialogueScript.ScriptNode? rNode))
                            continue;
                        bool allowed = string.IsNullOrEmpty(rNode.Condition) || EvaluateCondition(rNode.Condition);
                        var parsedResp = EgoDialogueParser.ParseInline(rNode.Text, ResolveVariableString, EvaluateCondition, _rng);
                        responses.Add(new EgoDialogueResponse
                        {
                            Id = rNode.Id,
                            NextId = !string.IsNullOrEmpty(rNode.GotoTarget) ? ResolveEntryId(rNode.GotoTarget) : rNode.NextId,
                            IsAllowed = allowed,
                            ConditionAsText = rNode.Condition,
                            Text = parsedResp.PlainText,
                            StaticId = string.IsNullOrEmpty(rNode.StaticId) ? $"resp_{rNode.Id}" : rNode.StaticId,
                            Tags = parsedResp.Tags,
                        });
                    }

                    string speaker = ResolveSpeakerInterpolations(node.Character);
                    string accent = _state.ResolveSpeakerAccentHex(speaker);

                    return EgoDialogueParser.ParseLine(
                        rawText: node.Text,
                        id: node.Id,
                        nextId: node.NextId,
                        character: speaker,
                        accentHex: accent,
                        staticId: string.IsNullOrEmpty(node.StaticId) ? $"line_{node.Id}" : node.StaticId,
                        responses: responses,
                        variableResolver: ResolveVariableString,
                        conditionEvaluator: EvaluateCondition,
                        rng: _rng);
            }
        }

        return null;
    }

    public void ExecuteMutation(string kind, string expr)
    {
        Mutated?.Invoke(kind, expr);
        if (string.Equals(kind, "set", StringComparison.OrdinalIgnoreCase))
        {
            ApplySetAssignment(expr);
        }
        else if (!string.Equals(kind, "wait", StringComparison.OrdinalIgnoreCase))
        {
            _state.ExecuteAction(expr);
        }
    }

    private string ResolveEntryId(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return _script.FirstLineId;
        string trimmed = key.Trim();
        if (_script.Cues.TryGetValue(trimmed, out string? cueLineId))
        {
            PassedCue?.Invoke(trimmed);
            return cueLineId;
        }
        return trimmed;
    }

    private EgoDialogueScript.ScriptNode PickWeightedSibling(EgoDialogueScript.ScriptNode head)
    {
        float total = 0f;
        var candidates = new List<EgoDialogueScript.ScriptNode>(head.RandomSiblingIds.Count);
        foreach (string sid in head.RandomSiblingIds)
        {
            if (_script.Nodes.TryGetValue(sid, out EgoDialogueScript.ScriptNode? n))
            {
                candidates.Add(n);
                total += n.Weight;
            }
        }
        if (candidates.Count == 0) return head;
        float roll = (float)_rng.NextDouble() * MathF.Max(0.01f, total);
        float acc = 0f;
        foreach (var cand in candidates)
        {
            acc += cand.Weight;
            if (roll <= acc) return cand;
        }
        return candidates[^1];
    }

    private string ResolveSpeakerInterpolations(string speaker)
    {
        if (string.IsNullOrEmpty(speaker) || !speaker.Contains("{{", StringComparison.Ordinal))
            return speaker;
        return EgoDialogueParser.ParseInline(speaker, ResolveVariableString, EvaluateCondition, _rng).PlainText;
    }

    private string? ResolveVariableString(string key)
    {
        if (!_state.TryGetVariable(key, out object? val) || val is null)
            return null;
        return Convert.ToString(val, CultureInfo.InvariantCulture);
    }

    private void ApplySetAssignment(string expr)
    {
        string[] ops = ["+=", "-=", "="];
        foreach (string op in ops)
        {
            int idx = expr.IndexOf(op, StringComparison.Ordinal);
            if (idx <= 0) continue;
            string lhs = expr[..idx].Trim();
            string rhsRaw = expr[(idx + op.Length)..].Trim();
            object? rhsVal = ParseLiteralOrVar(rhsRaw);

            if (op == "=")
            {
                _state.SetVariable(lhs, rhsVal);
            }
            else
            {
                _state.TryGetVariable(lhs, out object? cur);
                double a = ToDouble(cur);
                double b = ToDouble(rhsVal);
                double next = op == "+=" ? (a + b) : (a - b);
                _state.SetVariable(lhs, Math.Abs(next - Math.Round(next)) < 0.0001 ? (object)(int)Math.Round(next) : next);
            }
            return;
        }
    }

    public bool EvaluateCondition(string expr)
    {
        if (string.IsNullOrWhiteSpace(expr)) return true;
        string trimmed = expr.Trim();

        // Logical OR
        int orIdx = FindLogicalOperator(trimmed, " or ", "||");
        if (orIdx >= 0)
        {
            int opLen = trimmed[orIdx..].StartsWith("||", StringComparison.Ordinal) ? 2 : 4;
            return EvaluateCondition(trimmed[..orIdx]) || EvaluateCondition(trimmed[(orIdx + opLen)..]);
        }

        // Logical AND
        int andIdx = FindLogicalOperator(trimmed, " and ", "&&");
        if (andIdx >= 0)
        {
            int opLen = trimmed[andIdx..].StartsWith("&&", StringComparison.Ordinal) ? 2 : 5;
            return EvaluateCondition(trimmed[..andIdx]) && EvaluateCondition(trimmed[(andIdx + opLen)..]);
        }

        // Logical NOT
        if (trimmed.StartsWith("not ", StringComparison.OrdinalIgnoreCase))
            return !EvaluateCondition(trimmed[4..]);
        if (trimmed.StartsWith('!'))
            return !EvaluateCondition(trimmed[1..]);

        // Comparisons
        string[] cmpOps = ["==", "!=", ">=", "<=", ">", "<"];
        foreach (string op in cmpOps)
        {
            int idx = trimmed.IndexOf(op, StringComparison.Ordinal);
            if (idx <= 0) continue;
            object? left = ParseLiteralOrVar(trimmed[..idx].Trim());
            object? right = ParseLiteralOrVar(trimmed[(idx + op.Length)..].Trim());
            return CompareValues(left, right, op);
        }

        object? single = ParseLiteralOrVar(trimmed);
        return IsTruthy(single);
    }

    private static int FindLogicalOperator(string s, string wordOp, string symOp)
    {
        int i1 = s.IndexOf(wordOp, StringComparison.OrdinalIgnoreCase);
        int i2 = s.IndexOf(symOp, StringComparison.Ordinal);
        if (i1 < 0) return i2;
        if (i2 < 0) return i1;
        return Math.Min(i1, i2);
    }

    private object? ParseLiteralOrVar(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        if ((token.StartsWith('"') && token.EndsWith('"')) || (token.StartsWith('\'') && token.EndsWith('\'')))
            return token.Length >= 2 ? token[1..^1] : "";
        if (string.Equals(token, "true", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(token, "false", StringComparison.OrdinalIgnoreCase)) return false;
        if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv)) return iv;
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv)) return dv;
        return _state.TryGetVariable(token, out object? v) ? v : null;
    }

    private static bool CompareValues(object? a, object? b, string op)
    {
        if (IsNumeric(a) && IsNumeric(b))
        {
            double da = ToDouble(a), db = ToDouble(b);
            return op switch
            {
                "==" => Math.Abs(da - db) < 0.0001,
                "!=" => Math.Abs(da - db) >= 0.0001,
                ">=" => da >= db,
                "<=" => da <= db,
                ">" => da > db,
                "<" => da < db,
                _ => false,
            };
        }
        string sa = Convert.ToString(a, CultureInfo.InvariantCulture) ?? "";
        string sb = Convert.ToString(b, CultureInfo.InvariantCulture) ?? "";
        return op switch
        {
            "==" => string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase),
            "!=" => !string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    private static bool IsNumeric(object? v) => v is int or long or float or double or decimal;

    private static double ToDouble(object? v) => v switch
    {
        null => 0.0,
        bool b => b ? 1.0 : 0.0,
        int i => i,
        long l => l,
        float f => f,
        double d => d,
        decimal m => (double)m,
        string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) => p,
        _ => 0.0,
    };

    private static bool IsTruthy(object? v) => v switch
    {
        null => false,
        bool b => b,
        int i => i != 0,
        long l => l != 0,
        float f => MathF.Abs(f) > 0.0001f,
        double d => Math.Abs(d) > 0.0001,
        string s => s.Length > 0 && !string.Equals(s, "false", StringComparison.OrdinalIgnoreCase),
        _ => true,
    };
}
