using System.Globalization;

namespace EgoPro.Duel;

/// <summary>从已校验的标准数据库推导同一客户端的公共资源根目录，不向上搜索其他安装。</summary>
internal sealed record LocalClientFiles(string Client, string Database, string Root, string Locale)
{
    internal static LocalClientFiles Resolve(string client, string path)
    {
        if (client is not ("mdpro" or "ygopro" or "ygopro2") ||
            !(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ||
              (OperatingSystem.IsLinux() && !OperatingSystem.IsAndroid())))
            throw new InvalidDataException("仅支持已确认的桌面客户端目录");
        string database = LocalCardSource.Resolve(path, client).Database;
        var folder = new DirectoryInfo(Path.GetDirectoryName(database)!);
        string root = client switch
        {
            "mdpro" => folder.Parent!.Parent!.FullName,  // Data/locales/<语言>/cards.cdb
            "ygopro2" => folder.Parent!.FullName,        // cdb/cards.cdb
            _ => folder.FullName
        };
        return new(client, database, root, folder.FullName);
    }

    internal static string Subfolder(params string[] parts)
    {
        string full = LocalCardDatabase.LocalPath(Path.Combine(parts), out bool directory);
        return directory ? full : throw new InvalidDataException();
    }

    internal static bool Number(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

    internal static bool Unreadable(Exception ex) =>
        ex is IOException or InvalidDataException or ArgumentException or NotSupportedException or UnauthorizedAccessException;

    // 父目录已经逐段校验，只打开内部指定文件或直接枚举到的普通文件。
    internal static FileStream Open(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
            throw new InvalidDataException("不支持目录链接或设备");
        return File.OpenRead(path);
    }
}
