using System.Collections.Frozen;
using System.Globalization;

namespace EgoPro.Backend;

/// <summary>卡片声明和插画按同一套 Mod 顺序覆盖。索引只记录本地路径，不打开图像或修改外部挂载。</summary>
internal sealed class WorkspaceCardArt
{
    private static long s_generation;
    private static readonly string[] Formats = [".png", ".webp", ".jpg", ".jpeg"];
    private readonly FrozenDictionary<int, string> _paths;

    public static WorkspaceCardArt Empty { get; } = new([]);
    public long Generation { get; } = Interlocked.Increment(ref s_generation);
    public string? Find(int code) => _paths.GetValueOrDefault(code);

    private WorkspaceCardArt(Dictionary<int, string> paths) => _paths = paths.ToFrozenDictionary();

    public static WorkspaceCardArt Read(EgoProWorkspaceLocator workspace)
    {
        Dictionary<int, string> paths = [];
        Overlay(paths, workspace.DataRoot);
        foreach (string mod in workspace.EnumerateOrderedEnabledModDirectories())
            Overlay(paths, Path.Combine(mod, "data"));
        return new(paths);
    }

    private static void Overlay(Dictionary<int, string> paths, string root)
    {
        string art = Path.Combine(root, "cards", "art");
        if (!Directory.Exists(art)) return;
        try
        {
            // 对同一个编号，先读低优先格式，最后由 PNG 覆盖。跳过临时文件与链接。
            foreach (string file in Directory.EnumerateFiles(art).Where(IsCardImage)
                .OrderByDescending(FormatIndex).ThenBy(p => p, StringComparer.Ordinal))
            {
                var info = new FileInfo(file);
                if (info.Exists && info.Length > 0 && !info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    paths[Code(file)] = file;
            }
        }
        catch (IOException) { /* 热载期间目录可以被移除。 */ }
        catch (UnauthorizedAccessException) { /* 只读挂载不可访问时沿用低层资源。 */ }
    }

    private static int FormatIndex(string path) => Array.IndexOf(Formats, Path.GetExtension(path).ToLowerInvariant());

    private static int Code(string path) =>
        int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture,
            out int code) ? code : 0;

    public static bool IsCardImage(string path)
    {
        if (FormatIndex(path) < 0 || Code(path) <= 0) return false;
        string? dir = Path.GetDirectoryName(path);
        return dir is not null && Path.GetFileName(dir).Equals("art", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.GetFileName(Path.GetDirectoryName(dir)), "cards", StringComparison.OrdinalIgnoreCase);
    }
}
