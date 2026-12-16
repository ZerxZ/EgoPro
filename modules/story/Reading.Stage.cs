using EgoPro.Domain;

namespace EgoPro.Journey;

public sealed record ReadingStage(string? Background, StoryCamera? Camera, StoryActor[]? Cast);

public sealed partial class Reading
{
    public string? Background => Stage.Background;

    /// <summary>独立恢复三个通道最近的目标值。续读包含已显示的拍，回退从目标句开头重新演出。</summary>
    public ReadingStage Stage
    {
        get
        {
            string? background = null;
            StoryCamera? camera = null;
            StoryActor[]? cast = null;
            for (int i = Index; i >= 0; i--)
            {
                var beats = pack.Scenes[Scene][i].Beats;
                int end = i < Index ? beats.Length : Math.Min(Beat + (Resumed || Beat > 0 ? 1 : 0), beats.Length);
                for (int j = end - 1; j >= 0; j--)
                {
                    var directions = beats[j].Directions;
                    for (int k = directions.Length - 1; k >= 0; k--)
                    {
                        var direction = directions[k];
                        background ??= direction.Scene?.Background;
                        camera ??= direction.Camera;
                        cast ??= direction.Cast;
                        if (background != null && camera != null && cast != null)
                            return new(background, camera, cast);
                    }
                }
            }
            return new(background, camera, cast);
        }
    }

    public bool UsesScenePortrait(string id) => pack.Rivals.Any(r => r.Id == id);

    public string RolePortrait(string id) =>
        pack.Rivals.FirstOrDefault(r => r.Id == id)?.Portrait ??
        pack.Residents.FirstOrDefault(r => r.Id == id)?.Portrait ?? "";
}
