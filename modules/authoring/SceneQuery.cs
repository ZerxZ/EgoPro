using EgoPro.Domain;

namespace EgoPro.Authoring;

/// <summary>按编译后的稳定 ID 找到完整场景。角色同名、活动与场景同名都不影响结果。</summary>
public sealed record SceneQuery(string? Rival = null, string? Activity = null,
    string? Reply = null, string? Scene = null, string? Resident = null)
{
    public string[] Select(StoryPack pack)
    {
        var entries = pack.Scenes.AsEnumerable();
        if (Scene is not null)
        {
            if (!pack.Scenes.ContainsKey(Scene)) throw new InvalidDataException($"找不到场景 {Scene}");
            entries = entries.Where(pair => pair.Key == Scene);
        }
        if (Activity is not null)
        {
            var item = pack.Activities.SingleOrDefault(a => a.Id == Activity)
                ?? throw new InvalidDataException($"找不到活动 {Activity}");
            entries = entries.Where(pair => pair.Key == item.Scene);
        }
        if (Reply is not null)
        {
            var item = pack.Replies.SingleOrDefault(a => a.Id == Reply)
                ?? throw new InvalidDataException($"找不到回信 {Reply}");
            entries = entries.Where(pair => pair.Key == item.Scene);
        }
        if (Rival is not null)
        {
            if (!pack.Rivals.Any(r => r.Id == Rival)) throw new InvalidDataException($"找不到角色 {Rival}");
            entries = entries.Where(pair => pair.Value.Any(line => line.SpeakerIds.Contains(Rival)));
        }
        if (Resident is not null)
        {
            if (!pack.Residents.Any(r => r.Id == Resident)) throw new InvalidDataException($"找不到住民 {Resident}");
            entries = entries.Where(pair => pair.Value.Any(line => line.SpeakerIds.Contains(Resident)));
        }
        return entries.Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray();
    }
}
