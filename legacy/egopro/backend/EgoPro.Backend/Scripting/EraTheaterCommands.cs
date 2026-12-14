using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>剧场的指令和旧函数名共用一份签名。每次挂起与恢复都经当前会话处理。</summary>
[EraKojoLibrary]
[EraKojoMetaKey("MIN_DP", "min_dp", Targets = EraKojoMetaTarget.Choice,
    ValueIsExpression = true, IncludeInChoiceCompletions = true,
    Detail = "显示所需 DP，余额不足时锁定。不会扣款。")]
[EraKojoMetaKey("MIN_STAMINA", "min_stamina", Targets = EraKojoMetaTarget.Choice,
    ValueIsExpression = true, IncludeInChoiceCompletions = true,
    Detail = "显示所需体力，体力不足时锁定。不会消耗体力。")]
internal sealed partial class EraTheaterCommands(
    IEraWorldScriptHost host, Action<EraVnStageCue> publish, Action<string> mark,
    Func<double, CancellationToken, ValueTask<bool>> wait)
{
    [EraKojoCommand("CAST", Detail = "按 vn_scene ID 更换同台角色，继续当前剧情")]
    public bool StageCast(string sceneId)
    {
        publish(new("stage_cast", sceneId));
        return true;
    }

    [EraKojoCommand("SHOW_CG", Detail = "显示画廊中的 CG，可指定字幕")]
    public bool ShowCg(string id, string caption = "")
    {
        bool shown = host.ShowStoryCg(id, caption);
        publish(new("show_cg", id));
        return shown;
    }

    [EraKojoCommand("HIDE_CG", Detail = "收起当前 CG")]
    public bool HideCg()
    {
        host.HideStoryCg();
        publish(new("hide_cg", ""));
        return true;
    }

    [EraKojoCommand("CUE", Detail = "发出一次性演出标记，恢复进度时不重发")]
    public bool Cue(string id)
    {
        if (!string.IsNullOrWhiteSpace(id)) mark(id.Trim());
        return true;
    }

    [EraKojoCommand("WAIT", Detail = "等待指定秒数，最长 30 秒，不推进游戏时间")]
    public ValueTask<bool> WaitAsync(double seconds = 0.25, CancellationToken ct = default) =>
        wait(seconds, ct);
}
