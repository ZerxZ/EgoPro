using EraScript.Attributes;
using EraScript.Kojo;
using EraScript.Runtime;

namespace EgoPro.Content;

/// <summary>独立指令挂到下一次发言。仅保留参数值，播放时不再访问 VM。</summary>
internal sealed class SceneDirections
{
    private readonly Dictionary<int, List<StageRequest>> _leading = [];

    public bool HasCommands => _leading.Count != 0;
    public bool HasTrailing(int count) => _leading.ContainsKey(count);
    public IReadOnlyList<StageRequest> ForLine(int index) => _leading.GetValueOrDefault(index) ?? [];

    public void Install(EraRuntime vm)
    {
        void Queue(StageRequest request)
        {
            int index = vm.SayHistory.Count;
            if (!_leading.TryGetValue(index, out var group)) _leading[index] = group = [];
            group.Add(request);
        }
        new EraSceneCommands(cue => Queue(new(cue.Effect, Cue: cue))).InstallToBackend(vm.Backend);
        new Cast(Queue).InstallToBackend(vm.Backend);
    }

    private sealed class Cast(Action<StageRequest> queue) : EraCastCommands
    {
        public override void Show(string actor, string? expression, string? position) =>
            queue(new(EraKojoStageEffect.ShowCharacter, actor, expression, position));

        public override void Hide(string actor) => queue(new(EraKojoStageEffect.HideCharacter, actor));
        public override void HideAll() => queue(new(EraKojoStageEffect.HideAll));
    }
}

internal readonly record struct StageRequest(EraKojoStageEffect Effect, string Actor = "",
    string? Expression = null, string? Position = null, EraStageCue? Cue = null)
{
    internal bool SetsExpression(string speaker) => Effect switch
    {
        EraKojoStageEffect.ShowCharacter => Actor == speaker && Expression != null,
        EraKojoStageEffect.ChangeExpression => Cue?.Target == speaker,
        _ => false
    };

    internal static StageRequest? Read(EraInlineAction action)
    {
        if (action.Cue is { } cue) return new(action.Effect, Cue: cue);
        if (action.Effect is not (EraKojoStageEffect.ShowCharacter or EraKojoStageEffect.HideCharacter
            or EraKojoStageEffect.HideAll)) return null;
        var args = action.Arguments;
        return new(action.Effect, args.FirstOrDefault() ?? "", args.ElementAtOrDefault(1), args.ElementAtOrDefault(2));
    }
}
