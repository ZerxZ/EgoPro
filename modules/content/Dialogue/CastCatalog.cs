using EgoPro.Content.Schema;
using EgoPro.Domain;

namespace EgoPro.Content;

/// <summary>共享发言人表，宿敌席位与可选住民分别登记。</summary>
internal sealed class CastCatalog
{
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    public List<Rival> Rivals { get; } = [];
    private readonly List<(ResidentConfig Actor, string FamilyId, ResidentKeepsake? Card)> _residents = [];
    public List<(string Id, string Name, string SourceName)> Speakers { get; } = [];

    public void AddRival(string path, RivalConfig rival, string displayName)
    {
        Register(path, rival.Key, rival.Name, rival.Portrait, displayName);
        Rivals.Add(new Rival(rival.Key, displayName, rival.Portrait));
    }

    public void AddResident(string path, ResidentConfig resident, ResidentKeepsake? keepsake, ResidentConfig display)
    {
        Register(path, resident.Key, resident.Name, resident.Portrait, display.Name);
        if (string.IsNullOrWhiteSpace(resident.Family) || string.IsNullOrWhiteSpace(resident.Role)
            || !ContentIds.Valid(resident.Scene))
            throw new InvalidDataException($"{path} 住民须提供家族、身份和独立对话场景 ID");
        _residents.Add((display, resident.Family, keepsake));
    }

    private void Register(string path, string id, string name, string portrait, string displayName)
    {
        if (!ContentIds.Valid(id) || id is "self" or "player" or "name" or "deck")
            throw new InvalidDataException($"{path} 发言人 ID {id} 无效或保留");
        if (string.IsNullOrWhiteSpace(name) || !ContentIds.Valid(portrait))
            throw new InvalidDataException($"{path} 角色须提供姓名和不带扩展名的立绘 ID");
        if (!_paths.TryAdd(id, path))
            throw new InvalidDataException($"{path} 发言人 ID {id} 与 {_paths[id]} 重复");
        Speakers.Add((id, displayName, name));
    }

    public string DuelSpeaker(string path)
    {
        var matches = _paths.Where(p => path == $"scripts/duel/{Path.GetFileNameWithoutExtension(p.Value)}.erk")
            .Select(p => p.Key).ToArray();
        return matches is [var speaker] ? speaker :
            throw new InvalidDataException($"{path} 需与唯一的宿敌或住民 ERC 同名");
    }

    public Resident[] ResolveResidents(IReadOnlyDictionary<string, CompiledScene> scenes, HashSet<string> reserved)
    {
        var residents = new List<Resident>();
        foreach (var (actor, familyId, card) in _residents)
        {
            if (!scenes.TryGetValue(actor.Scene, out var scene)
                || !scene.Lines.Any(line => line.SpeakerIds.Contains(actor.Key) && !string.IsNullOrWhiteSpace(line.Text)))
                throw new InvalidDataException($"{_paths[actor.Key]} 缺少 {actor.Key} 本人的对话 {actor.Scene}");
            if (!reserved.Add(actor.Scene))
                throw new InvalidDataException($"{_paths[actor.Key]} 对话场景 {actor.Scene} 已被占用");

            residents.Add(new Resident(actor.Key, actor.Name, actor.Portrait, actor.Family, actor.Role,
                actor.Scene, scene.RequireText("greeting"))
            {
                FamilyId = familyId,
                Keepsake = KeepsakeCatalog.BindInscription(card, scene)
            });
        }
        return [.. residents];
    }
}
