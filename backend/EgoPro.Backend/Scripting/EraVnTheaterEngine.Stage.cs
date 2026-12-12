using EraScript;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

public sealed partial class EraVnTheaterEngine
{
    private void PublishCue(ActiveSession session, EraVnStageCue cue)
    {
        if (!session.Playback.Replaying)
        {
            StageCueEmitted?.Invoke(cue);
            return;
        }

        // 恢复时只还原持续存在的舞台状态，略过旧转场、短音效和提示。
        if (cue.Kind is "bg" or "bgm" or "camera_zoom" or "stage_cast")
            session.RestoredStage[cue.Kind] = cue;
        else if (cue.Kind is "show_cg" or "hide_cg")
            session.RestoredStage["cg"] = cue;
    }

    private ValueTask<int> HandleStageCue(
        ActiveSession session,
        string kind,
        LuaFunctionExecutionContext ctx,
        bool forwardToast = false)
    {
        string value = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? s) ? s : "";
        if (forwardToast && !string.IsNullOrWhiteSpace(value))
            session.Playback.Host.EmitStoryToast(value);

        PublishCue(session, new EraVnStageCue(kind, value));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleCameraZoomCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        double scale = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<double>(out double d) ? d : 1.0;
        PublishCue(session, new EraVnStageCue("camera_zoom", "", scale));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleShowCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        string caption = ctx.HasArgument(1) && ctx.GetArgument(1).TryRead<string>(out string? cap) ? cap : "";
        bool ok = session.Playback.Host.ShowStoryCg(cgId, caption);
        PublishCue(session, new EraVnStageCue("show_cg", cgId));
        return ValueTask.FromResult(ctx.Return(ok));
    }

    private ValueTask<int> HandleHideCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        session.Playback.Host.HideStoryCg();
        PublishCue(session, new EraVnStageCue("hide_cg", ""));
        return ValueTask.FromResult(ctx.Return(true));
    }

    private ValueTask<int> HandleUnlockCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        bool ok = session.Playback.Host.UnlockStoryCg(cgId);
        return ValueTask.FromResult(ctx.Return(ok));
    }

    private ValueTask<int> HandleHasCgCue(ActiveSession session, LuaFunctionExecutionContext ctx)
    {
        string cgId = ctx.HasArgument(0) && ctx.GetArgument(0).TryRead<string>(out string? id) ? id : "";
        bool has = session.Playback.Host.HasStoryCg(cgId);
        return ValueTask.FromResult(ctx.Return(has));
    }

    private ValueTask<int> HandleTranslateLookup(LuaFunctionExecutionContext context, CancellationToken ct)
    {
        string key = context.HasArgument(0) && context.GetArgument(0).TryRead<string>(out string? k) ? k : "";
        string? fallback = context.HasArgument(1) && context.GetArgument(1).TryRead<string>(out string? fb) ? fb : null;
        return ValueTask.FromResult(context.Return(_localization.Translate(key, fallback)));
    }

    private ValueTask<int> HandleCurrentLocaleLookup(LuaFunctionExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(context.Return(_localization.ActiveLocale));

    private (string Key, string Name, string AccentHex) ResolveSpeaker(ActiveSession session, LuaValue speaker)
    {
        string key = "";
        string name = "";
        string accent = "";

        if (speaker.TryRead<LuaTable>(out LuaTable? tbl) && tbl is not null)
        {
            if (tbl["key"].TryRead<string>(out string? k) && !string.IsNullOrWhiteSpace(k)) key = k;
            if (tbl["name"].TryRead<string>(out string? n) && !string.IsNullOrWhiteSpace(n)) name = n;
            if (tbl["accent"].TryRead<string>(out string? a) && !string.IsNullOrWhiteSpace(a)) accent = a;
        }
        else if (speaker.TryRead<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
        {
            key = s;
            name = s is "player" or "self"
                ? (string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName)
                : s;
        }

        if (string.IsNullOrWhiteSpace(accent))
        {
            if (!string.IsNullOrWhiteSpace(key) && session.SpeakerAccents.TryGetValue(key, out string? mapped))
                accent = mapped;
            else if (!string.IsNullOrWhiteSpace(name) && session.SpeakerAccents.TryGetValue(name, out string? mappedByName))
                accent = mappedByName;
            else
                accent = "#38E1FF";
        }

        return (key, name, accent);
    }
}
