using System.Text;

namespace EgoPro.Profiles;

public sealed record LocalSourcePreference(string Client, string Path, bool Enabled);

/// <summary>桌面目录与 Android 授权来源分开保存。客户端路径留空时恢复默认定位。</summary>
public static class LocalSourcePreferences
{
    public const int Maximum = 16;
    private const int MaxPath = 4096;
    private const int MaxBytes = Maximum * (MaxPath * 3 + 16);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static List<LocalSourcePreference> Defaults(bool android = false) => android
        ? [new("ygopromobile", "", true)]
        : [new("mdpro", "", true), new("ygopro", "", true), new("ygopro2", "", true)];

    public static IReadOnlyList<LocalSourcePreference>? Read(string directory, bool android = false)
    {
        try
        {
            var file = PreferenceFile(directory, android);
            if (!file.Exists) return null;
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length is <= 0 or > MaxBytes) return null;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var lines = Utf8.GetString(bytes).Split('\n', Maximum + 2);
            if (lines[0] != $"sources/1\t{lines.Length - 1}") return null;
            var sources = new List<LocalSourcePreference>();
            foreach (var line in lines.AsSpan(1))
            {
                if (line.Split('\t', 4) is not [var client, var path, var enabled] || enabled is not ("0" or "1"))
                    return null;
                sources.Add(new(client, path, enabled == "1"));
            }
            return Valid(sources, android) ? sources.AsReadOnly() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                   or ArgumentException or NotSupportedException) { return null; }
    }

    public static void Write(string directory, IReadOnlyList<LocalSourcePreference> sources, bool android = false)
    {
        if (!Valid(sources, android)) throw new InvalidDataException("卡库来源偏好无效");
        var text = new StringBuilder($"sources/1\t{sources.Count}");
        foreach (var source in sources)
            text.Append('\n').Append(source.Client).Append('\t').Append(source.Path)
                .Append('\t').Append(source.Enabled ? '1' : '0');
        var file = PreferenceFile(directory, android);
        file.Directory!.Create();
        AtomicFile.Write(file.FullName, Utf8.GetBytes(text.ToString()), replace: true);
    }

    private static FileInfo PreferenceFile(string directory, bool android)
    {
        var file = new FileInfo(Path.Combine(directory, android ? "local-sources-android.prefs" : "local-sources.prefs"));
        if (file.Directory!.LinkTarget != null || file.LinkTarget != null)
            throw new InvalidDataException("不能通过链接访问卡库偏好");
        return file;
    }

    public static bool Valid(IReadOnlyList<LocalSourcePreference> sources, bool android = false)
    {
        if (sources is not { Count: > 0 and <= Maximum }) return false;
        var required = Defaults(android).Select(s => s.Client).ToHashSet(StringComparer.Ordinal);
        var paths = new HashSet<string>(!android && OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        try
        {
            foreach (var source in sources)
            {
                if (source is not { Client: not null, Path: { Length: <= MaxPath } path }) return false;
                bool client = source.Client.Length > 0;
                if (client && !required.Remove(source.Client)) return false;
                if (client && path.Length == 0) continue;
                if (path.Length == 0 || path.Any(char.IsControl)) return false;
                _ = Utf8.GetByteCount(path);
                if (android)
                {
                    if (DocumentKey(path, client) is not { } key || !paths.Add(key)) return false;
                }
                else
                {
                    if (!LocalPath(path)) return false;
                    string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (client && full.EndsWith(".cdb", StringComparison.OrdinalIgnoreCase)) return false;
                    if (!paths.Add(full)) return false;
                }
            }
            return required.Count == 0;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException
                                   or UnauthorizedAccessException) { return false; }
    }

    // 保留系统签发的 URI 原文。只解码一个文档 ID 做检查和去重，不能把它拼成本机路径。
    private static string? DocumentKey(string path, bool client)
    {
        if (path.Any(char.IsWhiteSpace) ||
            path.Split('/', 6) is not ["content:", "", var provider, var kind, var encoded] ||
            provider is not ("com.android.externalstorage.documents" or "com.android.providers.downloads.documents") ||
            (kind != "tree" && (client || kind != "document"))) return null;
        for (int i = 0; i < encoded.Length; i++)
            if (encoded[i] == '%' && !Uri.IsHexEncoding(encoded, i)) return null;
        string id = Uri.UnescapeDataString(encoded);
        if (string.IsNullOrWhiteSpace(id) || id.Any(char.IsControl) || id.AsSpan().ContainsAny("#?\\") ||
            id.StartsWith('/') || id.EndsWith('/') || id.Contains("//", StringComparison.Ordinal)) return null;
        // 无效 UTF-8 字节和二次转义不能留给下一层再次解码。
        for (int i = 0; i < id.Length; i++)
            if (id[i] == '%' && Uri.IsHexEncoding(id, i)) return null;
        foreach (var part in id.Split([':', '/']))
            if (part is "." or "..") return null;
        return $"{provider}/{kind}/{id}";
    }

    // 离线磁盘上的记录仍有效。实际读库前由来源解析器逐级检查文件类型与链接。
    private static bool LocalPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith("//", StringComparison.Ordinal)
            || path.StartsWith(@"\\", StringComparison.Ordinal))
            return false;
        string root = Path.GetPathRoot(path)!;
        if (root.Length > 3 || new DriveInfo(root).DriveType == DriveType.Network)
            return false;
        var parts = path[root.Length..].Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        foreach (var part in parts)
        {
            if (part.Length > 255 || part.EndsWith('.') || part.EndsWith(' ') || part.AsSpan().ContainsAny("<>:\"|?*")) return false;
            string stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem is "CON" or "NUL" or "PRN" or "AUX" or "CONIN$" or "CONOUT$" ||
                stem.Length == 4 && (stem[..3] is "COM" or "LPT") && "123456789¹²³".Contains(stem[3])) return false;
        }
        return true;
    }
}
