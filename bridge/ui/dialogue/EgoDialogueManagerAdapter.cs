using System.Globalization;
using System.IO;
using DialogueManagerRuntime;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Scripting;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Godot Bridge Adapter connecting <c>addons/dialogue_manager</c> (<see cref="DialogueManagerRuntime.DialogueLine"/> /
/// <see cref="DialogueManagerRuntime.DialogueResponse"/>) and <see cref="BackendBridge"/> live Era world state
/// directly into EgoGui's pure-C# Visual Novel &amp; Galgame engine (<see cref="EgoDialogueState"/>).
/// </summary>
public static class EgoDialogueManagerAdapter
{
    /// <summary>
    /// Converts a live Godot Dialogue Manager <see cref="DialogueLine"/> (including its <c>Speeds</c>,
    /// <c>InlineMutations</c>, <c>Tags</c>, <c>ConcurrentLines</c>, and <c>Responses</c>) into an
    /// EgoGui <see cref="EgoDialogueLine"/> for native zero-GC Galgame / NVL rendering.
    /// </summary>
    public static EgoDialogueLine FromGodotDialogueLine(
        DialogueLine godotLine,
        string? accentHexOverride = null,
        string? timestamp = null,
        string? thoughtText = null)
    {
        ArgumentNullException.ThrowIfNull(godotLine);

        var tags = new List<string>(godotLine.Tags.Count);
        foreach (string t in godotLine.Tags)
            tags.Add(t);

        var responses = new List<EgoDialogueResponse>(godotLine.Responses.Count);
        for (int i = 0; i < godotLine.Responses.Count; i++)
            responses.Add(FromGodotDialogueResponse(godotLine.Responses[i], i));

        // Parse any remaining BBCode/VN formatting in Text while preserving Godot Dialogue Manager's Speeds/InlineMutations
        var parsed = EgoDialogueParser.ParseLine(
            rawText: godotLine.Text ?? "",
            id: godotLine.Id ?? "",
            nextId: godotLine.NextId ?? "",
            character: godotLine.Character ?? "",
            accentHex: !string.IsNullOrWhiteSpace(accentHexOverride) ? accentHexOverride : ResolveDefaultSpeakerAccent(godotLine.Character),
            timestamp: timestamp ?? "",
            thoughtText: thoughtText ?? "",
            staticId: godotLine.StaticId ?? "",
            responses: responses);

        // Merge DialogueManagerRuntime's pre-compiled speeds & inline_mutations if present
        var mergedSpeeds = new Dictionary<int, float>(parsed.Speeds);
        foreach (var kv in godotLine.Speeds)
        {
            if (int.TryParse(kv.Key.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) &&
                float.TryParse(kv.Value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out float spd))
            {
                mergedSpeeds[idx] = spd;
            }
        }

        var mergedMutations = new List<EgoDialogueInlineMutation>(parsed.InlineMutations);
        foreach (Godot.Collections.Array entry in godotLine.InlineMutations)
        {
            if (entry.Count >= 2 && int.TryParse(entry[0].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int charIdx))
            {
                string expr = entry[1].ToString();
                mergedMutations.Add(new EgoDialogueInlineMutation(charIdx, "do", expr));
            }
        }

        var mergedTags = new List<string>(parsed.Tags);
        foreach (string t in tags)
        {
            if (!mergedTags.Contains(t, StringComparer.OrdinalIgnoreCase))
                mergedTags.Add(t);
        }

        var concurrent = new List<EgoDialogueLine>(godotLine.ConcurrentLines.Count);
        foreach (DialogueLine cl in godotLine.ConcurrentLines)
            concurrent.Add(FromGodotDialogueLine(cl));

        return new EgoDialogueLine
        {
            Id = parsed.Id,
            Type = string.Equals(godotLine.Type, "mutation", StringComparison.OrdinalIgnoreCase)
                ? EgoDialogueLineType.Mutation
                : EgoDialogueLineType.Dialogue,
            NextId = parsed.NextId,
            Character = parsed.Character,
            RawText = godotLine.Text ?? "",
            PlainText = parsed.PlainText,
            Spans = parsed.Spans,
            ThoughtText = parsed.ThoughtText,
            Timestamp = parsed.Timestamp,
            StaticId = parsed.StaticId,
            AccentHex = parsed.AccentHex,
            Speeds = mergedSpeeds,
            InlineMutations = mergedMutations,
            Responses = responses,
            ConcurrentLines = concurrent,
            Time = !string.IsNullOrEmpty(godotLine.Time) ? godotLine.Time : parsed.Time,
            Tags = mergedTags,
        };
    }

    public static EgoDialogueResponse FromGodotDialogueResponse(DialogueResponse godotResp, int index = 0)
    {
        ArgumentNullException.ThrowIfNull(godotResp);
        var tags = new List<string>(godotResp.Tags.Count);
        foreach (string t in godotResp.Tags)
            tags.Add(t);

        return new EgoDialogueResponse
        {
            Id = $"resp_{index}",
            NextId = godotResp.NextId ?? "",
            IsAllowed = godotResp.IsAllowed,
            ConditionAsText = godotResp.ConditionAsText ?? "",
            Text = godotResp.Text ?? "",
            StaticId = godotResp.StaticId ?? "",
            Tags = tags,
        };
    }

    /// <summary>
    /// Loads and compiles an external <c>.dialogue</c> file from the mounted project / <c>res://</c> directory
    /// into EgoGui's pure-C# <see cref="EgoDialogueScript"/> (works in both Godot runtime and headless tests).
    /// </summary>
    public static EgoDialogueScript LoadProjectDialogueScript(BackendBridge? bridge, string relativePath = "data/dialogue/starlight_vn_theater.dialogue")
    {
        string? content = null;

        // 1. Check external mounted project root first (BYOD / Mod override!)
        string? projectRoot = bridge?.Workspace?.GameRoot;
        if (!string.IsNullOrWhiteSpace(projectRoot))
        {
            string full = Path.Combine(projectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full))
                content = File.ReadAllText(full);
        }

        // 2. Fallback to Godot res:// path
        if (string.IsNullOrWhiteSpace(content))
        {
            string resPath = "res://" + relativePath.TrimStart('/');
            if (Godot.FileAccess.FileExists(resPath))
            {
                using var fa = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
                if (fa is not null)
                    content = fa.GetAsText();
            }
        }

        // 3. Safe built-in Starlight City fallback
        if (string.IsNullOrWhiteSpace(content))
        {
            content = """
~ start
星辉导师·艾莉亚: 欢迎来到[color=#F5C451]星辉城[/color]的 VN 互动剧场，[b]{{player_name}}[/b]！ [#mood=smile]
- 聊聊卡组构筑
	星辉导师·艾莉亚: 先手稳住手牌资源，再寻找展开契机哦！ [#mood=confident]
	=> END
- 稍后再来
	=> END
""";
        }

        return EgoDialogueScript.Compile(content);
    }

    public static IEgoDialogueStateHost CreateEraWorldStateHost(BackendBridge? bridge, ExplorationEgoUiState uiState) =>
        new EraWorldDialogueStateHost(bridge, uiState);

    public static string ResolveDefaultSpeakerAccent(string? speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
            return "#38E1FF";
        if (speaker.Contains("玩家", StringComparison.Ordinal))
            return "#67E8F9";
        if (speaker.Contains("艾莉亚", StringComparison.Ordinal) || speaker.Contains("星辉", StringComparison.Ordinal))
            return "#F5C451";
        if (speaker.Contains("莲", StringComparison.Ordinal))
            return "#F472B6";
        if (speaker.Contains("米拉", StringComparison.Ordinal))
            return "#A78BFA";
        return "#38E1FF";
    }

    /// <summary>
    /// Live <see cref="IEgoDialogueStateHost"/> binding <c>.dialogue</c> variables and <c>do</c> mutations
    /// directly onto EgoPro's pure-C# <see cref="EraRpgWorldService"/> via <see cref="BackendBridge"/>.
    /// </summary>
    private sealed class EraWorldDialogueStateHost(BackendBridge? bridge, ExplorationEgoUiState uiState) : IEgoDialogueStateHost
    {
        private readonly Dictionary<string, object?> _localVars = new(StringComparer.OrdinalIgnoreCase);

        public bool TryGetVariable(string name, out object? value)
        {
            if (_localVars.TryGetValue(name, out value))
                return true;

            ExplorationUiSnapshot? snap = uiState.Snapshot ?? bridge?.GetExplorationSnapshot();
            if (snap is null)
            {
                value = null;
                return false;
            }

            switch (name.Trim().ToLowerInvariant())
            {
                case "player_name" or "player":
                    value = snap.PlayerName;
                    return true;
                case "dp" or "money":
                    value = snap.DpCoins;
                    return true;
                case "rep" or "reputation":
                    value = snap.Reputation;
                    return true;
                case "stamina":
                    value = snap.Stamina;
                    return true;
                case "spirit":
                    value = snap.Spirit;
                    return true;
                case "day":
                    value = snap.Day;
                    return true;
                case "room" or "room_name":
                    value = snap.RoomName;
                    return true;
                case "district" or "district_name":
                    value = snap.DistrictName;
                    return true;
                case "target" or "target_name":
                    value = snap.FocusedTarget?.Name ?? "";
                    return true;
                case "favor" or "favorability":
                    value = snap.FocusedTarget?.Favorability ?? 0;
                    return true;
                default:
                    value = null;
                    return false;
            }
        }

        public void SetVariable(string name, object? value)
        {
            _localVars[name] = value;
        }

        public void ExecuteAction(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                return;

            string trimmed = expression.Trim();
            int lp = trimmed.IndexOf('(');
            int rp = trimmed.LastIndexOf(')');
            if (lp <= 0 || rp <= lp)
                return;

            string func = trimmed[..lp].Trim().ToLowerInvariant();
            string argsRaw = trimmed[(lp + 1)..rp].Trim();
            string[] args = SplitSimpleArgs(argsRaw);

            IEraWorldScriptHost? host = bridge?.Service?.RpgWorld;

            switch (func)
            {
                case "add_dp" when args.Length >= 1 && int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int deltaDp):
                    host?.AddDp(deltaDp, "VN剧场");
                    uiState.ShowToast(deltaDp >= 0 ? $"剧场奖励：+{deltaDp} DP" : $"消费 {Math.Abs(deltaDp)} DP", 2.4f);
                    if (bridge is not null)
                        uiState.ApplySnapshot(bridge.GetExplorationSnapshot());
                    break;

                case "add_favor" when args.Length >= 2 && int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int deltaFav):
                    string npcId = Unquote(args[0]);
                    host?.AddCharaFavor(npcId, deltaFav);
                    uiState.ShowToast($"剧场互动：好感度 {(deltaFav >= 0 ? "+" : "")}{deltaFav}", 2.4f);
                    if (bridge is not null)
                        uiState.ApplySnapshot(bridge.GetExplorationSnapshot());
                    break;

                case "toast" when args.Length >= 1:
                    uiState.ShowToast(Unquote(args[0]), 3.0f);
                    break;

                case "narrate" when args.Length >= 1:
                    host?.EmitStoryNarration(Unquote(args[0]));
                    break;

                case "say" when args.Length >= 2:
                    host?.EmitStorySay(Unquote(args[0]), Unquote(args[1]));
                    break;
            }
        }

        public string ResolveSpeakerAccentHex(string characterName)
        {
            ExplorationUiSnapshot? snap = uiState.Snapshot;
            if (snap is not null)
            {
                for (int i = 0; i < snap.PresentNpcs.Count; i++)
                {
                    TargetNpcSnapshot npc = snap.PresentNpcs[i];
                    if (characterName.Contains(npc.ShortName, StringComparison.OrdinalIgnoreCase) ||
                        characterName.Contains(npc.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        return npc.AccentHex;
                    }
                }
            }
            return ResolveDefaultSpeakerAccent(characterName);
        }

        private static string[] SplitSimpleArgs(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return [];
            var list = new List<string>();
            bool inQuotes = false;
            int start = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '"' || ch == '\'') inQuotes = !inQuotes;
                else if (ch == ',' && !inQuotes)
                {
                    list.Add(raw[start..i].Trim());
                    start = i + 1;
                }
            }
            list.Add(raw[start..].Trim());
            return list.ToArray();
        }

        private static string Unquote(string s)
        {
            string t = s.Trim();
            if (t.Length >= 2 && ((t[0] == '"' && t[^1] == '"') || (t[0] == '\'' && t[^1] == '\'')))
                return t[1..^1];
            return t;
        }
    }
}
