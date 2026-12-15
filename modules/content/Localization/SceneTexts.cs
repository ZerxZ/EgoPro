using EraScript.Ast;
using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>仅为可见文字分段生成词条。译文不返回指令解析器，句中动作和等待顺序由原计划确定。</summary>
internal sealed class SceneTexts
{
    internal sealed record Speech(string Actor, string Name, string Expression, EraDialoguePlan Plan);
    private readonly Func<string, string> _translate;
    private readonly string[] _keys;
    internal IEnumerable<KojoTextDecl> Named { get; }

    internal SceneTexts(string path, IEnumerable<KojoTextDecl> named, Speech[] lines, StoryLocalization languages)
    {
        var texts = named.ToArray();
        var values = texts.ToDictionary(item => "text." + item.Key, item => item.Text, StringComparer.Ordinal);
        _keys = lines.Select(line => StoryLocalization.LineKey(line.Plan, line.Actor)).ToArray();
        // 带变量的片段可用同一个 ID 产出不同内容。以原始计划区分它们，缺少 ID 时也能稳定提取。
        var repeated = _keys.GroupBy(key => key, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Plan.Id != null && repeated.Contains(_keys[i]))
                _keys[i] += "." + EraDialogueCursor.ContentKey(line.Plan, line.Actor)[..16];
            if (line.Plan.DisplayName is { } caption) values[$"line.{_keys[i]}.speaker"] = caption;
            int part = 0;
            foreach (var step in line.Plan.Steps)
                if (step.Kind == EraDialogueStepKind.Text) values[$"line.{_keys[i]}.{++part}"] = step.Value;
        }

        _translate = languages.Bind(path, values);
        Named = texts.Select(item => item with { Text = _translate("text." + item.Key) });
    }

    internal EraDialoguePlan Translate(EraDialoguePlan original, int index)
    {
        int part = 0;
        var steps = original.Steps.Select(step => step.Kind == EraDialogueStepKind.Text
            ? step with { Value = _translate($"line.{_keys[index]}.{++part}") }
            : step).ToArray();
        string? caption = original.DisplayName == null ? null : _translate($"line.{_keys[index]}.speaker");
        return original with { Steps = steps, DisplayName = caption };
    }
}
