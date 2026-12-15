using System.Text;
using EgoPro.Domain;
using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>在关闭脚本 VM 前生成纯数据。每句只占一个剧情索引，停顿不影响场景进度。</summary>
internal static class StoryPresentation
{
    internal static StoryLine Compile(string name, string speakerId, EraDialoguePlan plan)
    {
        string visible = plan.VisibleText;
        if (string.IsNullOrWhiteSpace(visible)) throw new InvalidDataException("发言缺少可见台词");
        var beats = new List<StoryBeat>();
        var text = new StringBuilder();
        bool clear = false;
        void EndBeat(double? seconds)
        {
            beats.Add(new StoryBeat(text.ToString(), seconds, clear));
            text.Clear();
            clear = false;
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
                case EraDialogueStepKind.Clear:
                    text.Clear();
                    clear = true;
                    break;
            }
        }

        if (text.Length != 0 || clear) EndBeat(0);
        return new StoryLine(name, visible, speakerId)
        {
            Beats = beats.ToArray(),
            Speed = plan.Speed,
            SpeakerIds = plan.SpeakerIds.Count == 0 ? [speakerId] : plan.SpeakerIds.ToArray(),
            IncludeInBacklog = plan.IncludeInBacklog
        };
    }
}
