using EgoPro.Domain;
using EgoPro.Profiles;

namespace EgoPro.Journey;

public sealed partial class Reading
{
    private readonly ReadingStore? _store = directory is null ? null : new(directory, pack.Id, lobby);
    private ReadingSave _save = new(null, []);
    private Guid? _owner;
    private int _day;
    private string _version = "";
    private int _readThrough;

    public bool Resumed { get; private set; }
    public int Beat { get; private set; }
    public bool AutoPlay { get; private set; }
    public bool Saved { get; private set; } = true;
    public bool RequiresSettlement => Activity is not null && Index == Count - 1;
    public bool CanSkipRead => Index < SkipTarget;
    private int SkipTarget => Math.Min(_readThrough, Activity is null ? Count : Count - 1);

    public Page Open(string scene, Activity? activity = null, Duelist? visitor = null)
    {
        var save = Load(visitor);
        OpenScene(scene, activity, save);
        return Page.Dialogue;
    }

    internal bool TryResume(Duelist visitor, Func<ReadingPosition, bool> eligible)
    {
        var save = Load(visitor);
        if (save.Position is not { } mark || mark.Day != visitor.Day ||
            string.IsNullOrEmpty(mark.Scene) || !pack.Scenes.TryGetValue(mark.Scene, out var lines) ||
            lines.Length == 0 || !Matches(mark, mark.Scene, lines, save) || !eligible(mark)) return false;

        var activity = pack.Activities.FirstOrDefault(a => a.Id == mark.Activity);
        OpenScene(mark.Scene, activity, save);
        return true;
    }

    private ReadingSave Load(Duelist? visitor)
    {
        if (_owner != visitor?.Id) _save = new(null, []);
        _owner = visitor?.Id;
        _day = visitor?.Day ?? 0;
        return _store?.Load(_owner) ?? _save;
    }

    private void OpenScene(string scene, Activity? activity, ReadingSave save)
    {
        if (!pack.Scenes.TryGetValue(scene, out var lines) || lines.Length == 0) throw new InvalidDataException(scene);
        Scene = scene;
        _open = true;
        Activity = activity;
        _save = save;
        _version = ReadingVersion.Compute(scene, lines);
        int read = save.ReadThrough.GetValueOrDefault(_version);
        _readThrough = read >= 0 && read <= lines.Length ? read : 0;
        AutoPlay = false;
        Index = 0;
        Beat = 0;
        Resumed = false;
        if (_store is not null && save.Position is { } mark && mark.Activity == activity?.Id && mark.Day == _day &&
            Matches(mark, scene, lines, save))
        {
            Index = mark.Index;
            Beat = mark.Beat;
            Resumed = true;
        }
        // 刚打开第一句还没有阅读进度。避免只浏览了一次档案就改变下次进入的页面。
        Saved = true;
        if (!Resumed && save.Position is not null) SavePosition(closed: true);
    }

    private static bool Matches(ReadingPosition mark, string scene, StoryLine[] lines, ReadingSave save)
    {
        if (mark.Scene != scene || mark.Index < 0 || mark.Index >= lines.Length || mark.Version != ReadingVersion.Compute(scene, lines))
            return false;
        int read = save.ReadThrough.GetValueOrDefault(mark.Version);
        bool settlement = mark.Activity is not null && mark.Index == lines.Length - 1;
        if (mark.Beat < 0 || mark.Beat >= BeatCount(lines[mark.Index], settlement)) return false;
        return (read > 0 || mark.Beat > 0) && read >= mark.Index && read <= lines.Length;
    }

    public bool Handle(string action, string value = "")
    {
        switch (action)
        {
            case "advance": return Next();
            case "advance_auto": return Next(autoPlay: true);
            case "skip_read": return SkipRead();
            case "rewind": return Rewind(value);
            case "skip" when Activity is null:
                Close();
                return false;
            default: throw new CampaignException("error.intent");
        }
    }

    /// <summary>仅接受当前句的下一拍。句内推进不标记已读，不触发结算。</summary>
    public void RecordBeat(int index)
    {
        if (!_open || index != Beat + 1 || index >= BeatCount(Current, RequiresSettlement))
            throw new CampaignException("error.intent");
        Beat = index;
        SavePosition();
    }

    public bool Next(bool autoPlay = false)
    {
        if (autoPlay && RequiresSettlement) throw new CampaignException("error.intent");
        if (Index + 1 >= Count)
        {
            _readThrough = Count;
            Close();
            return false;
        }
        Index++;
        Beat = 0;
        _readThrough = Math.Max(_readThrough, Index);
        AutoPlay = autoPlay && !RequiresSettlement;
        Resumed = false;
        SavePosition();
        return true;
    }

    public bool SkipRead()
    {
        if (!CanSkipRead) throw new CampaignException("error.intent");
        if (SkipTarget == Count)
        {
            Close();
            return false;
        }
        Index = SkipTarget;
        Beat = 0;
        AutoPlay = false;
        Resumed = false;
        SavePosition();
        return true;
    }

    public void Close()
    {
        _open = false;
        Beat = 0;
        AutoPlay = false;
        SavePosition(closed: true);
    }

    private void SavePosition(bool closed = false)
    {
        _save.ReadThrough[_version] = _readThrough;
        _save = _save with { Position = closed ? null : new(Scene, _version, Index, _day, Activity?.Id, Beat) };
        Saved = _store?.TryWrite(_owner, _save) ?? true;
    }
}
