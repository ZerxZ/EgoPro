namespace EgoPro.Backend;

/// <summary>用户挂载的 DataEditorY 卡面资源索引。只记录路径，不打开或复制素材。</summary>
public sealed class CardSkinCatalog
{
    private const int MaxRoots = 64;
    private const int MaxEntries = 8192;
    private const int MaxDepth = 6;
    private static readonly string[] Layouts =
        [Path.Join("resources", "yugioh-card", "yugioh"), Path.Join("yugioh-card", "yugioh"), "yugioh", ""];

    private readonly string _mount;
    private readonly Dictionary<string, string> _files;

    private CardSkinCatalog(string mount, string root, Dictionary<string, string> files)
    {
        _mount = mount;
        Root = root;
        _files = files;
        PngCount = files.Keys.Count(name => name.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        SvgCount = files.Keys.Count(name => name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase));
        Woff2Count = files.Keys.Count(name => name.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase));
    }

    public string Root { get; }
    public int Count => _files.Count;
    public int PngCount { get; }
    public int SvgCount { get; }
    public int Woff2Count { get; }
    public int ImageCount => PngCount + SvgCount;
    public int FontCount => Woff2Count;

    /// <summary>按挂载顺序选择第一个有素材的目录，避免混用不同版本的图层和字体。</summary>
    public static CardSkinCatalog? Discover(IEnumerable<string> roots, bool requireFrames = false)
    {
        int remaining = MaxEntries;
        foreach (string input in roots.Take(MaxRoots))
        {
            if (string.IsNullOrWhiteSpace(input)) continue;
            string mount;
            try { mount = Path.TrimEndingDirectorySeparator(Path.GetFullPath(input)); }
            catch (Exception e) when (IsPathError(e)) { continue; }

            foreach (string layout in Layouts)
            {
                if (remaining == 0) return null;
                string root = Path.Combine(mount, layout);
                if (!IsPlainPath(mount, root, directory: true)) continue;
                // 普通外部数据源也可能带有 image/ 和 font/。自动挂载仅识别包含卡框的包。
                if (requireFrames && !IsPlainPath(mount, Path.Combine(root, "image", "card"), directory: true)) continue;
                var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Scan(root, "image", images: true, files, MaxDepth, ref remaining);
                Scan(root, "font", images: false, files, MaxDepth, ref remaining);
                if (requireFrames && !files.Keys.Any(name => name.StartsWith("image/card/card-", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))) continue;
                if (files.Count > 0) return new CardSkinCatalog(mount, root, files);
            }
        }
        return null;
    }

    /// <summary>只匹配索引内的相对名称。查找时文件消失、路径改成链接或属性不可读时返回 null。</summary>
    public string? Find(string relativeName)
    {
        if (string.IsNullOrWhiteSpace(relativeName) ||
            !_files.TryGetValue(relativeName.Replace('\\', '/'), out string? path))
            return null;
        return IsPlainPath(_mount, path, directory: false) ? path : null;
    }

    private static void Scan(string root, string relative, bool images, Dictionary<string, string> files,
        int depth, ref int remaining)
    {
        if (remaining == 0 || depth == 0) return;
        try
        {
            var folder = new DirectoryInfo(Path.Combine(root, relative));
            if ((folder.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                return;
            // 手动限制枚举的总条目数，空目录、链接和非素材文件也计入预算。
            foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
            {
                if (remaining == 0) break;
                remaining--;
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0 || !IsValidName(item.Name)) continue;
                string key = $"{relative}/{item.Name}";
                if (item is DirectoryInfo)
                    Scan(root, key, images, files, depth - 1, ref remaining);
                else if (images ? item.Extension.ToLowerInvariant() is ".png" or ".svg"
                               : item.Extension.Equals(".woff2", StringComparison.OrdinalIgnoreCase))
                    files.TryAdd(key, item.FullName);
            }
        }
        catch (Exception e) when (IsPathError(e)) { /* 目录被移除或无权限，保留其余可用素材。 */ }
    }

    // 仅接受枚举所得的单段名称，跨平台排除 Windows 分隔符、设备流及有歧义的尾缀。
    private static bool IsValidName(string name) =>
        !name.StartsWith('.') && !name.EndsWith('.') && !name.EndsWith(' ') &&
        name.AsSpan().IndexOfAny("<>:\"/\\|?*") < 0 && !name.Any(char.IsControl);

    // 仅由已构造的目录或索引中的绝对路径调用。从挂载点逐段检查，避免跨入中途的链接。
    private static bool IsPlainPath(string mount, string path, bool directory)
    {
        try
        {
            if (!IsPlain(mount, directory: true)) return false;
            if (path == mount) return directory;
            string current = mount;
            foreach (string part in Path.GetRelativePath(mount, path).Split(Path.DirectorySeparatorChar))
            {
                current = Path.Combine(current, part);
                if (!IsPlain(current, directory || current != path)) return false;
            }
            return true;
        }
        catch (Exception e) when (IsPathError(e)) { return false; }
    }

    private static bool IsPlain(string path, bool directory) =>
        (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) ==
        (directory ? FileAttributes.Directory : 0);

    private static bool IsPathError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
