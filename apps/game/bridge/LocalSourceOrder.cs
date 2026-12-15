using EgoPro.Duel;
using EgoPro.Profiles;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>编辑中的顺序独立于已保存顺序。只将文件名、状态和统计传给工坊。</summary>
internal sealed class LocalSourceOrder(string directory, bool android)
{
    private readonly Dictionary<LocalSourcePreference, LocalCardReport> _reports = [];
    private List<LocalSourcePreference>? _rows;
    private IReadOnlyList<LocalSourcePreference>? _saved;
    public bool Configured => _saved != null;
    public bool FirstVisit { get; set; } = true;
    public bool Editing => _rows != null;
    public int Issues => _reports.Values.Count(r => r.Status is "missing" or "limit");

    public void Read() => _saved = LocalSourcePreferences.Read(directory, android);
    public void Discard() => _rows = null;

    public LocalSourcePreference[] Active() => (_rows ?? _saved ?? []).Where(r => r.Enabled).ToArray();

    public Map Edit(string command, int index, string path)
    {
        if (command == "open")
        {
            _rows = _saved?.ToList() ?? LocalSourcePreferences.Defaults(android);
            return View();
        }
        if (_rows == null) return new() { ["error"] = "error.stale" };
        if (command == "add")
        {
            if (_rows.Count == LocalSourcePreferences.Maximum) return View("workshop.sources_max");
            if (path.Length == 0 || !LocalSourcePreferences.Valid([.. _rows, new("", path, true)], android))
                return View("workshop.sources_invalid");
            // 添加单独卡库时，不强制同时授权 YGOProMobile。
            if (android && _rows is [{ Path: "" } mobile]) _rows[0] = mobile with { Enabled = false };
            _rows.Add(new("", path, true));
        }
        else if (command == "none")
        {
            for (int i = 0; i < _rows.Count; i++) _rows[i] = _rows[i] with { Enabled = false };
        }
        else if ((uint)index < _rows.Count)
        {
            var row = _rows[index];
            switch (command)
            {
                case "directory" when row.Client != "" && path.Length > 0:
                    var updated = _rows.ToArray();
                    updated[index] = row with { Path = path, Enabled = true };
                    if (!LocalSourcePreferences.Valid(updated, android)) return View("workshop.sources_invalid");
                    _rows[index] = updated[index];
                    break;
                case "reset" when row.Client != "":
                    _rows[index] = row with { Path = "", Enabled = row.Enabled && !android };
                    break;
                case "toggle": _rows[index] = row with { Enabled = !row.Enabled }; break;
                case "remove" when row.Client.Length == 0: _rows.RemoveAt(index); break;
                case "up" when index > 0:
                case "down" when index + 1 < _rows.Count:
                    int target = command == "up" ? index - 1 : index + 1;
                    (_rows[index], _rows[target]) = (_rows[target], row);
                    break;
                default: return View("error.stale");
            }
        }
        else return View("error.stale");
        return View();
    }

    public void Record(LocalCardCollection collection)
    {
        _reports.Clear();
        var rows = Active();
        for (int i = 0; i < rows.Length; i++) _reports[rows[i]] = collection.Reports[i];
    }

    public void Save()
    {
        if (_rows == null) return;
        LocalSourcePreferences.Write(directory, _rows, android);
        if (android)
        {
            var old = (_saved ?? []).Select(r => r.Path);
            var next = _rows.Select(r => r.Path);
            AndroidCardStorage.Remember(next, old.Except(next));
        }
        _saved = _rows;
        Discard();
    }

    public Map View(string error = "")
    {
        var items = new Items();
        bool showCounts = _rows == null || _saved?.SequenceEqual(_rows) == true || error.Length > 0;
        foreach (var row in _rows ?? _saved ?? [])
        {
            _reports.TryGetValue(row, out var report);
            var path = android ? Uri.UnescapeDataString(row.Path[(row.Path.LastIndexOf('/') + 1)..]) : row.Path;
            if (android) path = path[(path.IndexOf(':') + 1)..];
            var basename = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            var parent = Path.GetFileName(Path.GetDirectoryName(path));
            items.Add(new Map
            {
                ["client"] = row.Client, ["enabled"] = row.Enabled,
                ["assigned"] = row.Path.Length > 0,
                ["label"] = string.IsNullOrEmpty(parent) ? basename : parent + " / " + basename,
                ["status"] = !row.Enabled ? "off" : showCounts ? report?.Status ?? "pending" : "pending",
                ["count"] = report?.Count ?? 0, ["added"] = report?.Added ?? 0
            });
        }
        var view = new Map { ["rows"] = items, ["configured"] = Configured };
        if (error.Length > 0) view["error"] = error;
        return view;
    }
}
