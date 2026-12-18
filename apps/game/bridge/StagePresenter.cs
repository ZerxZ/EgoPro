using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal sealed class StagePresenter(Reading reading, PackFiles files, bool visiting)
{
    // 在客厅交谈时只替换默认会面背景。去旧港等明确的剧情转场仍由 ERK 控制。
    private string Background(string scene) => visiting && scene == "card_shop"
        ? "res://features/world/city/lounge.tres" : files.StageBackground(scene)!;

    internal void Write(Map view)
    {
        var stage = reading.Stage;
        if (stage.Background != null) view["stage_background"] = Background(stage.Background);
        else if (reading.OutingPlace is { } place) view["stage_background"] = DistrictPresenter.Background(files, place);
        if (stage.Camera != null) view["camera"] = Camera(stage.Camera);
        if (stage.Cast != null) view["stage_cast"] = Cast(stage.Cast);
        bool staged = view.ContainsKey("stage_background") || stage.Camera != null || stage.Cast != null ||
            reading.Current.Beats.Any(b => b.Directions.Length != 0);
        if (stage.Cast == null && reading.Portrait is { Length: > 0 } portrait)
        {
            var image = files.Portrait(portrait, reading.Current.Expression);
            if (IsIllustration(reading.Current.SpeakerId, image))
                view[staged ? "stage_actor" : "background"] = image;
            else
            {
                view["portrait"] = image;
                view["portrait_id"] = reading.Current.SpeakerId;
            }
        }
        if (!staged) return;
        view["speaker_id"] = reading.Current.SpeakerId;
    }

    // 只有回退到宿敌横幅时才裁切分镜。表情和换装图使用完整透明立绘。
    private bool IsIllustration(string id, string image) =>
        reading.UsesScenePortrait(id) && image.Contains("/scenes/", StringComparison.Ordinal);

    internal Items Groups(IEnumerable<StoryDirection> directions)
    {
        var groups = new Items();
        foreach (var direction in directions)
        {
            var group = new Map();
            if (direction.Scene is { } scene)
            {
                group["background"] = Background(scene.Background);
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
            var image = files.Portrait(portrait, actor.Expression, actor.Appearance);
            actors.Add(new Map
            {
                ["id"] = actor.Id, ["position"] = actor.Position, ["seconds"] = actor.Seconds,
                ["illustration"] = IsIllustration(actor.Id, image), ["texture"] = image,
                ["appearance"] = actor.Appearance, ["expression"] = actor.Expression, ["blend"] = actor.BlendSeconds
            });
        }
        return actors;
    }
}
