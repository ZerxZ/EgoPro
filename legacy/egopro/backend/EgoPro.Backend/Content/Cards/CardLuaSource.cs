using System.Text;

namespace EgoPro.Backend.Content;

/// <summary>在注册时拼接同一个脚本包内的具名片段。普通 OCG 脚本逐字保留，无需 Lua 文件访问。</summary>
internal static class CardLuaSource
{
    private const string Header = "-- @egopro ";

    internal static string Read(string path)
    {
        string source = File.ReadAllText(path, Encoding.UTF8);
        if (!source.StartsWith(Header, StringComparison.Ordinal)) return source;

        int end = source.IndexOf('\n');
        if (end < 0) throw new InvalidDataException($"卡片脚本只有声明 {path}");
        string root = Path.Combine(Path.GetDirectoryName(path)!, "lib");
        var result = new StringBuilder();
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string part in source[Header.Length..end].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Length > 40 || part.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_') || !loaded.Add(part))
                throw new InvalidDataException($"无效或重复的卡片片段 {part} ({path})");
            string file = Path.Combine(root, part + ".lua");
            if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"卡片片段不可用 {file}");
            result.AppendLine(File.ReadAllText(file, Encoding.UTF8));
        }
        if (loaded.Count == 0) throw new InvalidDataException($"卡片脚本没有指定片段 {path}");
        return result.Append(source.AsSpan(end + 1)).ToString();
    }
}
