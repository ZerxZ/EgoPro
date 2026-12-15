using EgoPro.Domain;

namespace EgoPro.Content;

/// <summary>从剧本引用和绑定后的演出数据中列出需要实际核对的图像。</summary>
public static class StoryArtwork
{
    /// <summary>客户端与工作台共用。每套实际用到的非默认外观必须具备中性表情。</summary>
    public static IEnumerable<(string Portrait, string BaseImage)> RequiredLooks(StoryPack pack)
    {
        var portraits = pack.Residents.Select(r => (r.Id, r.Portrait)).Concat(pack.Rivals.Select(r => (r.Id, r.Portrait)))
            .ToDictionary(r => r.Id, r => r.Portrait, StringComparer.Ordinal);
        return Directions(pack).SelectMany(d => d.Cast ?? []).Where(a => a.Appearance != "default")
            .Select(a => (portraits[a.Id], StoryPortraits.Image(portraits[a.Id], a.Appearance, "normal"))).Distinct();
    }

    public static IEnumerable<StoryBackdrop> Backgrounds(StoryPack pack) =>
        pack.Backdrops.Concat(Directions(pack).Select(d => d.Scene).OfType<StoryScene>()
            .Select(scene => new StoryBackdrop(scene.Background, "剧本绑定", 0))).DistinctBy(b => b.Key);

    private static IEnumerable<StoryDirection> Directions(StoryPack pack) =>
        pack.Scenes.Values.SelectMany(lines => lines).SelectMany(l => l.Beats).SelectMany(b => b.Directions);
}
