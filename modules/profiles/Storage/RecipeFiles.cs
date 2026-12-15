using System.Text;
using EgoPro.Domain;

namespace EgoPro.Profiles;

/// <summary>仅管理当前档案根下的自由牌组和查卡偏好。外部修改过的配方须重新载入后再保存。</summary>
public sealed class RecipeFiles(string directory)
{
    private readonly string _root = Path.Combine(directory, "decks");
    private readonly Dictionary<string, byte[]> _originals = new(StringComparer.OrdinalIgnoreCase);
    private string Preferences => Path.Combine(_root, "catalog.prefs");

    // 卡表只读。无文件时使用包内规则，已有文件损坏则由工坊提示。
    public string? ReadLimitFile(int maxBytes)
    {
        var path = new FileInfo(Path.Combine(_root, "lflist.conf"));
        if (path.LinkTarget != null || path.Directory?.LinkTarget != null)
            throw new InvalidDataException("不能通过链接读取卡表");
        if (!path.Exists) return null;
        using var file = path.Open(FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length <= 0 || file.Length > maxBytes) throw new InvalidDataException("卡表大小无效");
        var data = new byte[file.Length];
        file.ReadExactly(data);
        return new UTF8Encoding(false, true).GetString(data);
    }

    public static bool ValidName(string name) =>
        name is { Length: > 0 and <= 36 } && name.Trim() == name && !name.EndsWith('.') &&
        !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) &&
        name.Split('.')[0].TrimEnd().ToUpperInvariant() is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
        !System.Text.RegularExpressions.Regex.IsMatch(name, @"^(COM|LPT)[1-9¹²³] *(\.|$)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public IEnumerable<(string Title, string Text)> ReadAll()
    {
        if (!Directory.Exists(_root)) yield break;
        foreach (var file in new DirectoryInfo(_root).EnumerateFiles("*.ydk").OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            string title = Path.GetFileNameWithoutExtension(file.Name);
            if (!ValidName(title) || file.LinkTarget != null || _originals.ContainsKey(title)) continue;
            var bytes = Read(file.FullName);
            if (bytes == null) continue;
            _originals.Add(title, bytes);
            yield return (title, Encoding.UTF8.GetString(bytes));
        }
    }

    // 换库时复核同一份已读原文。不要把磁盘上的新改动当作当前草稿的保存基线。
    public IEnumerable<string> Titles => _originals.Keys;
    public bool Contains(string title) => _originals.ContainsKey(title);
    public string Original(string title) => Encoding.UTF8.GetString(_originals[title]);

    public void Save(string title, string text, bool replace)
    {
        if (!ValidName(title)) throw new CampaignException("error.recipe_name");
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, title + ".ydk");
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        if (!replace && (File.Exists(path) || _originals.ContainsKey(title)))
            throw new CampaignException("error.recipe_exists");
        if (replace && (!_originals.TryGetValue(title, out var previous) || !previous.AsSpan().SequenceEqual(Read(path))))
            throw new CampaignException("error.stale");
        var data = Encoding.UTF8.GetBytes(text);
        AtomicFile.Write(path, data, replace);
        _originals[title] = data;
    }

    public string[] ReadPreferences() => Read(Preferences) is { } data ? Encoding.UTF8.GetString(data).Split('\n') : [];

    public void SavePreferences(IEnumerable<string> lines)
    {
        Directory.CreateDirectory(_root);
        AtomicFile.Write(Preferences, Encoding.UTF8.GetBytes(string.Join('\n', lines)), true);
    }

    private static byte[]? Read(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length is <= 0 or > 65536) return null;
            var buffer = new byte[file.Length];
            file.ReadExactly(buffer);
            return buffer;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
