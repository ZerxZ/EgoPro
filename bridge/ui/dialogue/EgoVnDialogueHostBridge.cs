using EgoGui.Widgets;
using EgoPro.Backend.Scripting;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 轻量 Godot 桥接适配助手：将后端纯 C# 原生 <see cref="EraVnTheaterEngine"/>（由 EraScript <c>.erk</c>/<c>.ers</c> 驱动，零第三方对话库）
/// 产出的 <see cref="EraVnLineState"/> 无缝映射为 EgoGui 的 <see cref="EgoDialogueLine"/>、<see cref="EgoDialogueResponse"/> 与 <see cref="EgoDialogueSessionController"/>，
/// 供 <see cref="EgoDialogueBalloon"/>、<see cref="EgoDialogueSpatialBubble"/>、<see cref="EgoDialogueResponsesMenu"/>、<see cref="EgoDialogueBacklogView"/> 与 <see cref="EgoDialogueDebuggerView"/> 渲染。
/// </summary>
public static class EgoVnDialogueHostBridge
{
    public const string DefaultVnErkRelativePath = "scripts/kojo/starlight_vn_theater.erk";

    /// <summary>
    /// 根据当前聚焦角色解析最匹配的 EraScript <c>.erk</c> 口上/剧场剧本与候选事件列表：
    /// 优先加载角色专属 <c>KojoScript</c>（如 Mod 角色 <c>mods/ryugu_sisters/scripts/kojo/ryugu_sisters.erk</c>），
    /// 并按 <c>vn_theater_&lt;id&gt; | world_talk_&lt;id&gt; | vn_theater | start</c> 顺序查找入口事件。
    /// </summary>
    public static (string SourceOrPath, bool IsFilePath) ResolveVnErkSourceForTarget(
        BackendBridge? bridge,
        EgoPro.Backend.TargetNpcSnapshot? focusedTarget,
        out string preferredEvents)
    {
        preferredEvents = "vn_theater";
        if (focusedTarget is not null && !string.IsNullOrWhiteSpace(focusedTarget.Id))
        {
            string id = focusedTarget.Id.Trim();
            // 1. Character explicitly binds a custom .erk script (e.g. Mod characters like ryugu_aori/aone/aoya)
            if (!string.IsNullOrWhiteSpace(focusedTarget.KojoScript) &&
                !(string.Equals(id, "aria", StringComparison.OrdinalIgnoreCase) &&
                  focusedTarget.KojoScript.EndsWith("starlight_world.erk", StringComparison.OrdinalIgnoreCase)))
            {
                string? kojoPath = bridge?.Service?.ResolveVnTheaterScriptPath(focusedTarget.KojoScript);
                if (!string.IsNullOrWhiteSpace(kojoPath))
                {
                    preferredEvents = $"vn_theater_{id}|world_talk_{id}|vn_theater|start";
                    return (kojoPath, true);
                }
            }

            // 2. Base character (non-aria) with dedicated world_talk_<id> kojo in scripts/kojo/starlight_world.erk
            if (!string.Equals(id, "aria", StringComparison.OrdinalIgnoreCase))
            {
                string? worldKojoPath = bridge?.Service?.ResolveVnTheaterScriptPath("scripts/kojo/starlight_world.erk");
                if (!string.IsNullOrWhiteSpace(worldKojoPath) && System.IO.File.Exists(worldKojoPath))
                {
                    try
                    {
                        string text = System.IO.File.ReadAllText(worldKojoPath);
                        if (text.Contains($"\"world_talk_{id}\"", StringComparison.OrdinalIgnoreCase) ||
                            text.Contains($"\"vn_theater_{id}\"", StringComparison.OrdinalIgnoreCase))
                        {
                            preferredEvents = $"vn_theater_{id}|world_talk_{id}|world_talk_default";
                            return (worldKojoPath, true);
                        }
                    }
                    catch { }
                }
            }
        }

        return ResolveVnErkSource(bridge, DefaultVnErkRelativePath);
    }

    /// <summary>
    /// 按外置项目目录（BYOD / Mod 覆盖）→ 仓库/工作目录 → Godot <c>res://</c> → 内置原创兜底的优先级
    /// 解析 EraScript <c>.erk</c> 剧场剧本。
    /// </summary>
    public static (string SourceOrPath, bool IsFilePath) ResolveVnErkSource(
        BackendBridge? bridge,
        string relativePath = DefaultVnErkRelativePath)
    {
        // 1. Backend workspace / mounted BYOD project / local filesystem
        string? resolvedPath = bridge?.Service?.ResolveVnTheaterScriptPath(relativePath);
        if (!string.IsNullOrWhiteSpace(resolvedPath))
            return (resolvedPath, true);

        // 2. Exported .pck / Godot res:// fallback
        string resPath = "res://" + relativePath.TrimStart('/');
        if (Godot.FileAccess.FileExists(resPath))
        {
            using var fa = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
            if (fa is not null)
            {
                string text = fa.GetAsText();
                if (!string.IsNullOrWhiteSpace(text))
                    return (text, false);
            }
        }

        // 3. Safe 100% original Starlight City EraScript (.erk) fallback
        const string fallbackErk = """
@EVENT("vn_theater", PRIORITY: 200)
@KOJO vn_theater_start
    aria.smile: 欢迎来到[color=#F5C451]星辉城[/color]的互动剧场，[b]${player_name}[/b]！
    @CHOICE "deck" 聊聊卡组构筑
        aria.confident: 先手稳住资源曲线，再寻找展开契机哦！
        @RETURN true
    @CHOICE "bye" 稍后再来
        @RETURN true
""";
        return (fallbackErk, false);
    }

    /// <summary>
    /// 将 <see cref="EraVnLineState"/>（含 <c>@CHOICE [WHEN/LOCK/REASON]</c> 选项列表与 <c>also_say</c> 并发台词）转换为
    /// <see cref="EgoDialogueLine"/>，自动解析 EraScript <c>[-]</c>/<c>[&gt;]</c>/<c>[br]</c>/<c>[clear]</c>/<c>[shake]</c>/<c>[flash]</c>
    /// 以及 <c>[color]</c>/<c>[ruby]</c>/<c>[wave]</c>/<c>[speed]</c> 标签。
    /// </summary>
    public static EgoDialogueLine ToEgoDialogueLine(EraVnLineState vn, string? stablePromptLineId = null)
    {
        List<EgoDialogueResponse>? responses = null;
        if (vn.Choices.Count > 0)
        {
            responses = new List<EgoDialogueResponse>(vn.Choices.Count);
            for (int i = 0; i < vn.Choices.Count; i++)
            {
                EraVnChoiceOption c = vn.Choices[i];
                var tags = new List<string>(2);
                if (!c.IsAllowed)
                    tags.Add("show_if=true");
                if (!string.IsNullOrWhiteSpace(c.AccentHex))
                    tags.Add($"accent={c.AccentHex}");

                responses.Add(new EgoDialogueResponse
                {
                    Id = c.Id,
                    // Empty NextId so EgoDialogueState.SelectResponse routes strictly via ResponseSelected
                    // into EraVnTheaterEngine.SelectChoiceAsync without double-triggering AdvanceRequested.
                    NextId = "",
                    IsAllowed = c.IsAllowed,
                    ConditionAsText = c.LockReason,
                    Text = c.Label,
                    StaticId = $"erk_choice_{vn.Seq}_{c.Id}",
                    Tags = tags,
                });
            }
        }

        List<EgoDialogueLine>? concurrentLines = null;
        if (vn.ConcurrentLines is { Count: > 0 })
        {
            concurrentLines = new List<EgoDialogueLine>(vn.ConcurrentLines.Count);
            for (int i = 0; i < vn.ConcurrentLines.Count; i++)
            {
                EraVnConcurrentLine co = vn.ConcurrentLines[i];
                List<string>? coTags = !string.IsNullOrWhiteSpace(co.Expression) &&
                                       !string.Equals(co.Expression, "normal", StringComparison.OrdinalIgnoreCase)
                    ? [$"mood={co.Expression}"]
                    : null;
                string coId = $"erk_vn_{vn.Seq}_co_{i}";
                concurrentLines.Add(EgoDialogueParser.ParseLine(
                    rawText: co.RawText,
                    id: coId,
                    character: co.SpeakerName,
                    accentHex: string.IsNullOrWhiteSpace(co.AccentHex) ? ResolveDefaultSpeakerAccent(co.SpeakerName) : co.AccentHex,
                    timestamp: vn.Timestamp,
                    staticId: coId,
                    extraTags: coTags,
                    speakerKey: co.SpeakerKey));
            }
        }

        List<string>? extraTags = null;
        if (!string.IsNullOrWhiteSpace(vn.Expression) &&
            !string.Equals(vn.Expression, "normal", StringComparison.OrdinalIgnoreCase))
        {
            extraTags = [$"mood={vn.Expression}"];
        }

        string lineId = vn.IsChoicePromptUpdate && !string.IsNullOrEmpty(stablePromptLineId)
            ? stablePromptLineId
            : $"erk_vn_{vn.Seq}";
        string accentHex = string.IsNullOrWhiteSpace(vn.AccentHex)
            ? ResolveDefaultSpeakerAccent(vn.SpeakerName)
            : vn.AccentHex;

        return EgoDialogueParser.ParseLine(
            rawText: vn.RawText,
            id: lineId,
            nextId: "",
            character: vn.SpeakerName,
            accentHex: accentHex,
            timestamp: vn.Timestamp,
            thoughtText: vn.ThoughtText,
            staticId: lineId,
            responses: responses,
            extraTags: extraTags,
            speakerKey: vn.SpeakerKey,
            concurrentLines: concurrentLines);
    }

    /// <summary>
    /// Creates an <see cref="IEgoDialogueBackend"/> adapter around <see cref="EraVnTheaterEngine"/>
    /// so <see cref="EgoDialogueSessionController"/> can drive EraScript <c>.erk</c>/<c>.ers</c> sessions directly.
    /// </summary>
    public static IEgoDialogueBackend CreateBackendAdapter(
        EraVnTheaterEngine engine,
        Func<EgoDialogueInlineMutation, CancellationToken, ValueTask>? inlineDirectiveHandler = null)
        => new EraVnBackendAdapter(engine, inlineDirectiveHandler);

    public static string ResolveDefaultSpeakerAccent(string? speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
            return "#38E1FF";
        if (speaker.Contains("决斗者", StringComparison.Ordinal) || speaker.Contains("玩家", StringComparison.Ordinal))
            return "#67E8F9";
        if (speaker.Contains("涂山清芷", StringComparison.Ordinal) || speaker.Contains("清芷", StringComparison.Ordinal))
            return "#34D399";
        if (speaker.Contains("涂山绯樱", StringComparison.Ordinal) || speaker.Contains("绯樱", StringComparison.Ordinal))
            return "#FB7185";
        if (speaker.Contains("涂山若桃", StringComparison.Ordinal) || speaker.Contains("若桃", StringComparison.Ordinal))
            return "#FBBF24";
        if (speaker.Contains("艾莉亚", StringComparison.Ordinal) || speaker.Contains("星辉", StringComparison.Ordinal))
            return "#F5C451";
        if (speaker.Contains("莲", StringComparison.Ordinal))
            return "#F472B6";
        if (speaker.Contains("米拉", StringComparison.Ordinal))
            return "#A78BFA";
        return "#38E1FF";
    }

    private sealed class EraVnBackendAdapter(
        EraVnTheaterEngine engine,
        Func<EgoDialogueInlineMutation, CancellationToken, ValueTask>? inlineHandler) : IEgoDialogueBackend
    {
        public bool IsActive => engine.IsActive;
        public Task AdvanceAsync(CancellationToken ct = default) => engine.AdvanceAsync(ct);
        public Task SelectChoiceAsync(string choiceId, CancellationToken ct = default) => engine.SelectChoiceAsync(choiceId, ct);
        public ValueTask ExecuteInlineDirectiveAsync(EgoDialogueInlineMutation directive, CancellationToken ct = default)
            => inlineHandler is not null ? inlineHandler(directive, ct) : ValueTask.CompletedTask;
        public void Stop() => engine.Stop();
    }
}
