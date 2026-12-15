using System.Text;
using EgoPro.Domain;
using EraScript.Attributes;
using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>在关闭脚本 VM 前生成纯数据。每句只占一个剧情索引，停顿不影响场景进度。</summary>
internal static class StoryPresentation
{
    internal static StoryLine Compile(SceneTexts.Speech original, EraDialoguePlan plan, string source,
        StoryDirections stage, IReadOnlyList<StageRequest> leading)
    {
        var (speakerId, name, expression, sourcePlan) = original;
        string visible = plan.VisibleText;
        if (string.IsNullOrWhiteSpace(visible)) throw new InvalidDataException("发言缺少可见台词");
        var beats = new List<StoryBeat>();
        if (!ContentIds.Valid(expression)) throw new InvalidDataException($"表情键无效 {expression}");
        var directions = stage.BeginLine(speakerId, expression, leading);
        var text = new StringBuilder();
        bool clear = false;
        StoryVoice? voice = null;
        bool stopVoice = false;
        void EndBeat(double? seconds)
        {
            beats.Add(new StoryBeat(text.ToString(), seconds, clear) {
                Voice = voice, StopVoice = stopVoice, Directions = directions.Count == 0 ? [] : directions.ToArray()
            });
            directions.Clear();
            voice = null;
            stopVoice = false;
            text.Clear();
            clear = false;
        }

        void ApplyAction(EraInlineAction action)
        {
            switch (action.Effect)
            {
                case EraKojoStageEffect.Voice:
                    voice = new StoryVoice(source, action.Arguments[0]);
                    stopVoice = false;
                    break;
                case EraKojoStageEffect.StopVoice:
                    voice = null;
                    stopVoice = true;
                    break;
                case EraKojoStageEffect.ClearDialogue:
                    clear = true;
                    break;
                default:
                    throw new InvalidDataException($"当前对话页不支持行内演出 @{action.Directive}");
            }
        }

        foreach (var step in plan.Steps)
        {
            switch (step.Kind)
            {
                case EraDialogueStepKind.Text:
                    text.Append(step.Value);
                    break;
                case EraDialogueStepKind.Delay:
                    EndBeat(step.Seconds);
                    break;
                case EraDialogueStepKind.Confirm:
                    EndBeat(null);
                    break;
                case EraDialogueStepKind.Stage or EraDialogueStepKind.Parallel:
                    // 文字先显示完，下一次显示前才切换音轨。相邻语音指令只保留最后一个状态。
                    if (text.Length != 0) EndBeat(0);
                    var cues = new List<StageRequest>();
                    foreach (var action in step.StageActions)
                    {
                        if (StageRequest.Read(action) is { } request) cues.Add(request);
                        else ApplyAction(action);
                    }
                    if (cues.Count != 0) directions.Add(stage.Group(speakerId, cues));
                    break;
                case EraDialogueStepKind.Clear:
                    text.Clear();
                    clear = true;
                    break;
            }
        }

        if (text.Length != 0 || clear || voice != null || stopVoice || directions.Count != 0) EndBeat(0);
        return new StoryLine(plan.DisplayName ?? name, visible, speakerId)
        {
            Expression = expression,
            ContentKey = EraDialogueCursor.ContentKey(sourcePlan, speakerId),
            OriginalText = sourcePlan.VisibleText == visible ? null : sourcePlan.VisibleText,
            Voice = plan.VoiceKey is { } key ? new StoryVoice(source, key) : null,
            AutoPlaySeconds = plan.AutoPlaySeconds,
            Beats = beats.ToArray(),
            Speed = plan.Speed,
            SpeakerIds = plan.SpeakerIds.Count == 0 ? [speakerId] : plan.SpeakerIds.ToArray(),
            IncludeInBacklog = plan.IncludeInBacklog
        };
    }
}
