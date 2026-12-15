namespace EgoPro.Duel;

/// <summary>仅解析用户指定的本地工坊来源。插画目录可缺失，读图时另行检查路径。</summary>
public sealed record LocalCardSource(string Client, string Database, IReadOnlyList<string> ArtFolders)
{
    private static readonly string[] Languages = ["zh-CN", "zh-TW", "en-US", "ja-JP"];

    public static LocalCardSource Resolve(string path, string client = "")
    {
        if (client is not ("" or "mdpro" or "ygopro" or "ygopro2"))
            throw new InvalidDataException("不支持的本地卡库来源");
        try
        {
            string selected = LocalCardDatabase.LocalPath(path == "" ? DefaultRoot(client) : path, out bool directory);
            if (!directory)
                return client == "" ? FromFile(selected) : throw new InvalidDataException("请选择对应客户端的目录");

            // 仅在约定位置缺失时继续尝试。拒绝绕过有链接、正在写入或超限的首选库。
            foreach (var (kind, relative) in Candidates(client))
            {
                try
                {
                    string database = LocalCardDatabase.LocalFile(Path.Combine(selected, relative));
                    return Create(kind, selected, database);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            }
            throw new InvalidDataException("所选目录中没有对应的标准卡库");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidDataException("无法打开本地卡库，请检查所选文件或目录");
        }
    }

    // 授权由宿主复验。只接受系统签发的单个文档 ID，保留其编码，绝不转换为磁盘路径。
    internal static LocalCardSource ResolveDocument(string path, string client)
    {
        if (client is not ("" or "ygopromobile") || path is not { Length: > 0 and <= 4096 } ||
            path.Any(char.IsWhiteSpace) || path.Any(char.IsControl) ||
            path.Split('/', 6) is not ["content:", "", var provider, var kind, var encoded] ||
            provider.Length == 0 || provider.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')) ||
            (kind != "tree" && (client != "" || kind != "document")))
            throw new InvalidDataException("请选择授权的卡库目录或文档");

        for (int i = 0; i < encoded.Length; i++)
            if (encoded[i] == '%' && !Uri.IsHexEncoding(encoded, i))
                throw new InvalidDataException("文档标识无效");
        string id = Uri.UnescapeDataString(encoded);
        if (string.IsNullOrWhiteSpace(id) || id.Any(char.IsControl) || id.AsSpan().ContainsAny("#?\\") ||
            id.Contains("//", StringComparison.Ordinal) || id.Split([':', '/']).Any(part => part is "." or ".."))
            throw new InvalidDataException("文档标识无效");
        return kind == "tree"
            ? new("ygopromobile", path + "#cards.cdb", [path + "#pics", path + "#pics.zip"])
            : new("file", path, []);
    }

    private static string DefaultRoot(string client) => client switch
    {
        "mdpro" when OperatingSystem.IsWindows() =>
            Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, "Game", "MDPro3"),
        "ygopro" or "ygopro2" => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            client == "ygopro" ? "YGOPro" : "YGOPro2"),
        _ => throw new InvalidDataException("请选择本机卡库或客户端目录")
    };

    private static IEnumerable<(string Client, string Relative)> Candidates(string client)
    {
        if (client is "" or "mdpro")
            foreach (string language in Languages)
                yield return ("mdpro", Path.Combine("Data", "locales", language, "cards.cdb"));
        if (client is "" or "ygopro2") yield return ("ygopro2", Path.Combine("cdb", "cards.cdb"));
        if (client is "" or "ygopro") yield return ("ygopro", "cards.cdb");
    }

    // 手选文件时保留该语言版本，不因高优先级的同名库存在而换库。
    private static LocalCardSource FromFile(string database)
    {
        foreach (var (kind, relative) in Candidates(""))
        {
            if (!database.EndsWith(Path.DirectorySeparatorChar + relative, StringComparison.OrdinalIgnoreCase)) continue;
            string root = Path.TrimEndingDirectorySeparator(database[..^relative.Length]);
            // 独立分发的 cards.cdb + pics 与 YGOPro 同名，单选时需要额外标志。
            if (kind == "ygopro" && !Marker(Path.Combine(root, "YGOPro.exe"), false) &&
                !Marker(Path.Combine(root, "textures"), true)) break;
            return Create(kind, root, database);
        }
        return Create("file", Path.GetDirectoryName(database)!, database);
    }

    private static bool Marker(string path, bool directory)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) == 0 &&
                attributes.HasFlag(FileAttributes.Directory) == directory;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static LocalCardSource Create(string client, string root, string database)
    {
        string[] folders = client switch
        {
            "mdpro" => [Path.Combine(root, "Picture", "Art2"), Path.Combine(root, "Picture", "Art")],
            "ygopro2" => [Path.Combine(root, "picture", "card"), Path.Combine(root, "picture", "cardIn8thEdition")],
            _ => [Path.Combine(root, "pics")]
        };
        return new(client, database, folders);
    }
}
