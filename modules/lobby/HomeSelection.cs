using EgoPro.Domain;

namespace EgoPro.Lobby;

// 值班顺序、自由试手和当前角色跨启动保留。故事档案只记录自己的牌组。
public sealed class HomeSelection
{
    private readonly string _file;
    private readonly StoryPack _pack;
    private string[] _cast;
    public Guid Profile { get; private set; }
    private readonly FreeDecks _library;
    private string _selected;
    public Deck Deck => _library.Playable.FirstOrDefault(d => d.Id == _selected)
        ?? _pack.FreeDecks.FirstOrDefault() ?? _pack.Decks[0];
    public IReadOnlyList<Resident> Roster { get; }
    public IReadOnlyList<string> Cast => Array.AsReadOnly(_cast);

    public HomeSelection(StoryPack pack, string directory, FreeDecks library)
    {
        _pack = pack;
        _file = Path.Combine(directory, "home.prefs");
        var saved = File.Exists(_file) && new FileInfo(_file).Length < 4096 ? File.ReadAllLines(_file) : [];
        Profile = Guid.TryParseExact(saved.ElementAtOrDefault(0), "N", out var id) ? id : Guid.Empty;
        _library = library;
        _selected = saved.ElementAtOrDefault(1) ?? "";
        // 用引导剧本确定首组，扩展包的文件名排序不能抢走默认站位。
        var first = pack.Scenes.GetValueOrDefault(pack.Welcome)?.FirstOrDefault()?.SpeakerId;
        string? family = pack.Residents.FirstOrDefault(r => r.Id == first)?.FamilyId ?? pack.Residents.FirstOrDefault()?.FamilyId;
        Roster = pack.Residents.OrderByDescending(r => r.FamilyId == family).ThenBy(r => r.FamilyId, StringComparer.Ordinal).ToArray();
        var previous = saved.Skip(2).ToArray();
        _cast = Valid(previous) ? previous : Roster.Where(r => r.FamilyId == family).Take(3).Select(r => r.Id).ToArray();
    }

    private bool Valid(string[] ids) => ids.Length is >= 1 and <= 3 && ids.Distinct().Count() == ids.Length
        && ids.All(id => _pack.Residents.Any(r => r.Id == id));

    public void Show(string[] ids)
    {
        if (!Valid(ids)) throw new CampaignException("error.intent");
        Save(Profile, Deck, ids);
        _cast = [.. ids];
    }

    public void Choose(string id)
    {
        var deck = _library.Playable.SingleOrDefault(x => x.Id == id) ?? throw new CampaignException("error.deck");
        Save(Profile, deck, _cast);
        _selected = deck.Id;
    }

    public void Remember(Guid id)
    {
        if (id == Profile) return;
        Profile = id;
        // 档案已经写入成功，偏好写入失败不能让上一条操作重放。
        try { Save(id, Deck, _cast); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void Save(Guid profile, Deck deck, string[] ids)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        string temporary = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temporary, [profile.ToString("N"), deck.Id, .. ids]);
            File.Move(temporary, _file, true);
        }
        finally { File.Delete(temporary); }
    }
}
