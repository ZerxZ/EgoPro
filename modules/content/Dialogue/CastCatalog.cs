using EgoPro.Content.Schema;
using EgoPro.Domain;

namespace EgoPro.Content;

/// <summary>共享发言人表，宿敌席位与可选住民分别登记。</summary>
internal sealed class CastCatalog
{
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    public List<Rival> Rivals { get; } = [];
    public List<Resident> Residents { get; } = [];
    public List<(string Id, string Name)> Speakers { get; } = [];

    public void AddRival(string path, RivalConfig rival)
    {
        Register(path, rival.Key, rival.Name, rival.Portrait);
        Rivals.Add(new Rival(rival.Key, rival.Name, rival.Portrait));
    }

    public void AddResident(string path, ResidentConfig resident, ResidentKeepsake? keepsake)
    {
        Register(path, resident.Key, resident.Name, resident.Portrait);
        if (string.IsNullOrWhiteSpace(resident.Family) || string.IsNullOrWhiteSpace(resident.Role)
            || string.IsNullOrWhiteSpace(resident.Greeting) || !ContentIds.Valid(resident.Scene))
            throw new InvalidDataException($"{path} 住民须提供家族、身份、问候和独立对话场景 ID");
        Residents.Add(new Resident(resident.Key, resident.Name, resident.Portrait,
            resident.Family, resident.Role, resident.Scene, resident.Greeting) { Keepsake = keepsake });
    }

    private void Register(string path, string id, string name, string portrait)
    {
        if (!ContentIds.Valid(id) || id is "self" or "player" or "name" or "deck")
            throw new InvalidDataException($"{path} 发言人 ID {id} 无效或保留");
        if (string.IsNullOrWhiteSpace(name) || !ContentIds.Valid(portrait))
            throw new InvalidDataException($"{path} 角色须提供姓名和不带扩展名的立绘 ID");
        if (!_paths.TryAdd(id, path))
            throw new InvalidDataException($"{path} 发言人 ID {id} 与 {_paths[id]} 重复");
        Speakers.Add((id, name));
    }

    public void CheckScenes(IReadOnlyDictionary<string, StoryLine[]> scenes, HashSet<string> reserved)
    {
        foreach (var actor in Residents)
        {
            if (!scenes.TryGetValue(actor.Scene, out var lines)
                || !lines.Any(line => line.SpeakerId == actor.Id && !string.IsNullOrWhiteSpace(line.Text)))
                throw new InvalidDataException($"{_paths[actor.Id]} 缺少 {actor.Id} 本人的对话 {actor.Scene}");
            if (!reserved.Add(actor.Scene))
                throw new InvalidDataException($"{_paths[actor.Id]} 对话场景 {actor.Scene} 已被占用");
        }
    }
}
