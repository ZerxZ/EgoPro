using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal sealed class StagePresenter(Reading reading, PackFiles files)
{
    internal void Write(Map view)
    {
        var stage = reading.Stage;
        if (stage.Background != null) view["stage_background"] = files.StageBackground(stage.Background)!;
        if (stage.Camera != null) view["camera"] = Camera(stage.Camera);
        if (stage.Cast != null) view["stage_cast"] = Cast(stage.Cast);
        bool staged = stage.Background != null || stage.Camera != null || stage.Cast != null ||
            reading.Current.Beats.Any(b => b.Directions.Length != 0);
        if (reading.Portrait.Length > 0)
        {
            string image = files.Portrait(reading.Portrait, reading.Current.Expression);
            if (staged) view["stage_actor"] = image;
            else view["background"] = image;
        }
        if (!staged) return;
        view["speaker_id"] = reading.Current.SpeakerId;
        // 显式构图接管人物绘制。若背景仍是主讲人的整幅插画，退场时会露出第二个角色。
        if (stage.Cast != null || reading.Current.Beats.Any(b => b.Directions.Any(d => d.Cast != null)))
            view["background"] = PackFiles.Root + "art/scenes/harbor.png";
    }

    internal Items Groups(IEnumerable<StoryDirection> directions)
    {
        var groups = new Items();
        foreach (var direction in directions)
        {
            var group = new Map();
            if (direction.Scene is { } scene)
            {
                group["background"] = files.StageBackground(scene.Background)!;
                group["transition"] = scene.Transition;
                group["fade"] = scene.Seconds;
            }
            if (direction.Motion is { } motion)
            {
                group["motion"] = motion.Preset;
                group["seconds"] = motion.Seconds;
            }
            if (direction.Camera is { } camera) group["camera"] = Camera(camera);
            if (direction.Cast is { } cast) group["cast"] = Cast(cast);
            groups.Add(group);
        }
        return groups;
    }

    private static Map Camera(StoryCamera shot) => new()
    {
        ["anchor"] = shot.Anchor, ["zoom"] = shot.Zoom, ["seconds"] = shot.Seconds
    };

    private Items Cast(StoryActor[] cast)
    {
        var actors = new Items();
        foreach (var actor in cast)
        {
            var portrait = reading.RolePortrait(actor.Id);
            actors.Add(new Map
            {
                ["id"] = actor.Id, ["position"] = actor.Position, ["seconds"] = actor.Seconds,
                ["illustration"] = reading.UsesScenePortrait(actor.Id),
                ["texture"] = files.Portrait(portrait, actor.Expression, actor.Appearance),
                ["appearance"] = actor.Appearance, ["expression"] = actor.Expression, ["blend"] = actor.BlendSeconds
            });
        }
        return actors;
    }
}
