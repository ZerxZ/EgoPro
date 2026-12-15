using EgoPro.Domain;
using EraScript.Attributes;
using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>记录场景中已登场的角色。时长只属于本组，身份、外观、表情和站位跨组延续。</summary>
internal sealed class StoryCast(IReadOnlyDictionary<string, string> speakers)
{
    private readonly Dictionary<string, StoryActor> _actors = new(StringComparer.Ordinal);

    internal bool Speak(string id, string expression)
    {
        if (!_actors.TryGetValue(id, out var actor) || actor.Expression == expression) return false;
        _actors[id] = actor with { Expression = expression };
        return true;
    }

    internal void Apply(EraStageCue cue)
    {
        if (!_actors.TryGetValue(cue.Target, out var actor))
            throw new InvalidDataException($"角色未登场 {cue.Target}");
        if (!ContentIds.Valid(cue.Preset)) throw new InvalidDataException($"角色演出键无效 {cue.Preset}");
        _actors[cue.Target] = cue.Effect switch
        {
            EraKojoStageEffect.MoveCharacter when StoryDirections.IsSlot(cue.Preset) =>
                actor with { Position = cue.Preset, Seconds = cue.Seconds },
            EraKojoStageEffect.ChangeExpression =>
                actor with { Expression = cue.Preset, BlendSeconds = cue.Seconds },
            EraKojoStageEffect.ChangeAppearance =>
                actor with { Appearance = cue.Preset, BlendSeconds = cue.Seconds },
            _ => throw new InvalidDataException($"角色演出或站位无效 {cue.Target} {cue.Preset}")
        };
    }

    internal void Update(StageRequest request)
    {
        if (request.Effect == EraKojoStageEffect.HideAll)
        {
            _actors.Clear();
            return;
        }
        string id = request.Actor;
        if (!speakers.ContainsKey(id)) throw new InvalidDataException($"未知舞台角色 {id}");
        if (request.Effect == EraKojoStageEffect.HideCharacter)
        {
            _actors.Remove(id);
            return;
        }

        var previous = _actors.GetValueOrDefault(id);
        string position = request.Position ?? previous?.Position ?? "center";
        if (!StoryDirections.IsSlot(position)) throw new InvalidDataException($"@SHOW 站位无效 {position}");
        string expression = request.Expression ?? previous?.Expression ?? "normal";
        if (!ContentIds.Valid(expression)) throw new InvalidDataException($"表情键无效 {expression}");
        _actors[id] = new(id, expression, position, 0) { Appearance = previous?.Appearance ?? "default" };
    }

    internal StoryActor[] CompleteCast()
    {
        var cast = _actors.Values.ToArray();
        if (cast.DistinctBy(actor => actor.Position).Count() != cast.Length)
            throw new InvalidDataException("多名角色不能占据同一站位，请用并行 @MOVE 换位");
        foreach (var actor in cast)
            if (actor.Seconds != 0 || actor.BlendSeconds != 0)
                _actors[actor.Id] = actor with { Seconds = 0, BlendSeconds = 0 };
        return cast;
    }
}
