using EgoPro.Domain;
using EraScript.Attributes;

namespace EgoPro.Content;

/// <summary>每个场景独立计算目标构图。同组移动全部生效后再检查占位，允许两人交换位置。</summary>
internal sealed class StoryDirections(IReadOnlyDictionary<string, string> speakers)
{
    private readonly StoryCast _cast = new(speakers);

    internal static bool IsSlot(string key) => key is "left" or "center" or "right";
    internal static bool IsMotion(string key) => key is "nod" or "shake";
    internal static bool IsTransition(string key) => key is "fade" or "cut" or "wipe_left" or "wipe_right" or "fade_black";

    internal List<StoryDirection> BeginLine(string speaker, string expression, IReadOnlyList<StageRequest> leading)
    {
        // 句首显式指定的表情优先，其他发言按台词表情更新已经登场的主讲人。
        bool changed = !leading.Any(request => request.SetsExpression(speaker)) && _cast.Speak(speaker, expression);
        var groups = new List<StoryDirection>();
        foreach (var request in leading)
        {
            groups.Add(CompileGroup(speaker, [request], changed));
            changed = false;
        }
        if (changed) groups.Add(new(null, null) { Cast = _cast.CompleteCast() });
        return groups;
    }

    internal StoryDirection Group(string speaker, IEnumerable<StageRequest> requests) =>
        CompileGroup(speaker, requests, false);

    private StoryDirection CompileGroup(string speaker, IEnumerable<StageRequest> requests, bool castChanged)
    {
        StoryScene? scene = null;
        StoryMotion? motion = null;
        StoryCamera? camera = null;
        foreach (var request in requests)
        {
            if (request.Cue is not { } cue)
            {
                _cast.Update(request);
                castChanged = true;
                continue;
            }

            if (cue.Seconds > 30) throw new InvalidDataException("单次演出最多 30 秒");
            switch (cue.Effect)
            {
                case EraKojoStageEffect.ChangeScene:
                    if (!ContentIds.Valid(cue.Target) || !IsTransition(cue.Preset))
                        throw new InvalidDataException($"场景或切换方式无效 {cue.Target} {cue.Preset}");
                    scene = new(cue.Target, cue.Preset, cue.Seconds);
                    break;
                case EraKojoStageEffect.AnimateCharacter:
                    if (cue.Target != speaker || !IsMotion(cue.Preset))
                        throw new InvalidDataException($"只支持主讲人 {speaker} 的 nod 和 shake 动作");
                    motion = new(cue.Preset, cue.Seconds);
                    break;
                case EraKojoStageEffect.FrameCamera:
                    if (cue.Camera is not { Zoom: >= 1 and <= 2 } shot || !IsSlot(shot.Anchor))
                        throw new InvalidDataException("镜头焦点须为 left、center 或 right，倍率为 1 到 2");
                    camera = new(shot.Anchor, shot.Zoom, cue.Seconds);
                    break;
                case EraKojoStageEffect.MoveCharacter or EraKojoStageEffect.ChangeExpression
                    or EraKojoStageEffect.ChangeAppearance:
                    _cast.Apply(cue);
                    castChanged = true;
                    break;
                default: throw new InvalidDataException($"未知演出 {cue.Effect}");
            }
        }

        return new(scene, motion) { Camera = camera, Cast = castChanged ? _cast.CompleteCast() : null };
    }
}
