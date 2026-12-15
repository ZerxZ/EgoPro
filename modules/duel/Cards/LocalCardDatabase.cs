using System.Runtime.InteropServices;
using EgoPro.Cards;
using Microsoft.Data.Sqlite;
using SQLitePCL;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel;

/// <summary>只读用户指定的独立卡库。工坊只取可构筑卡，本局数据另含衍生物。</summary>
public static class LocalCardDatabase
{
    private const int MaxBytes = 64 * 1024 * 1024;
    private const int MaxRows = 50_000;
    private const int MaxText = 16 * 1024 * 1024;

    public static IReadOnlyList<CardData> Load(string path, CancellationToken token) =>
        Load(path, token, null);

    internal static IReadOnlyList<CardData> LoadForPlay(string path, LocalEffectText effects, CancellationToken token) =>
        Load(path, token, effects);

    private static IReadOnlyList<CardData> Load(string path, CancellationToken token, LocalEffectText? effects)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            string file = LocalFile(path);
            // 阻止本机写入者在读取期间替换卡库。immutable 避免 SQLite 创建 WAL 或共享内存文件。
            using var lease = File.OpenRead(file);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = new Uri(file).AbsoluteUri + "?immutable=1",
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Private,
                Pooling = false
            }.ToString());
            connection.Open();
            return Read(connection, token, effects);
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException
                                   or ArgumentException or NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            // 系统与 SQLite 错误可能夹带本机路径或数据库内容。
            throw new InvalidDataException("无法读取本地卡库，请检查文件和表结构");
        }
    }

    /// <summary>从授权文档的独立快照读库，不为 SQLite 创建临时文件或缓存连接。</summary>
    public static IReadOnlyList<CardData> LoadBytes(byte[] data, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (data is not { Length: >= 100 and <= MaxBytes } || !data.AsSpan().StartsWith("SQLite format 3\0"u8))
            throw new InvalidDataException("卡库格式无效或超过 64 MiB");

        // SQLite 内存库不能打开 WAL 格式。仅在快照副本上切换读写版本，保留原始文档。
        if (data[18] == 2 && data[19] == 2)
        {
            data = (byte[])data.Clone();
            data[18] = data[19] = 1;
        }
        var buffer = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            using var connection = new SqliteConnection("Data Source=:memory:;Cache=Private;Pooling=False");
            connection.Open();
            int status = raw.sqlite3_deserialize(connection.Handle!, "main", buffer.AddrOfPinnedObject(),
                data.Length, data.Length, raw.SQLITE_DESERIALIZE_READONLY);
            if (status != raw.SQLITE_OK) throw new InvalidDataException("无法打开卡库快照");
            return Read(connection, token);
        }
        catch (SqliteException)
        {
            token.ThrowIfCancellationRequested();
            throw new InvalidDataException("无法读取卡库快照，请检查文件和表结构");
        }
        // SQLite 借用固定缓冲区。先关闭连接再解除固定，不把托管内存交给 SQLite 释放。
        finally { buffer.Free(); }
    }

    private static IReadOnlyList<CardData> Read(SqliteConnection connection, CancellationToken token, LocalEffectText? effects = null)
    {
        var handle = connection.Handle!;
        raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_LENGTH, 64 * 1024);
        using var cancellation = token.Register(() => raw.sqlite3_interrupt(handle));
        token.ThrowIfCancellationRequested();
        CheckSchema(connection);
        var cards = ReadData(connection, token);
        ReadTexts(connection, cards, effects, token);
        var pool = cards.Values.Where(c => Supported(c) && (effects != null || !IsToken(c))).ToArray();
        token.ThrowIfCancellationRequested();
        return pool.Length > 0 ? pool : throw new InvalidDataException("卡库没有可构筑的卡片");
    }

    internal static string LocalFile(string path)
    {
        string full = LocalPath(path, out bool directory);
        return directory ? throw new InvalidDataException("请选择本机的 .cdb 文件") : full;
    }

    // 目录定位和实际读库均逐段复验，不能先用 File.Exists 穿过未检查的父目录。
    internal static string LocalPath(string path, out bool directory)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.StartsWith("//", StringComparison.Ordinal) || path.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException("请选择本机的卡库或客户端目录");
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        string root = Path.GetPathRoot(full)!;
        if (root.Length > 3 || full.AsSpan(root.Length).Contains(':') ||
            new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
            throw new InvalidDataException("仅支持本机磁盘上的卡库");

        // 从根向下检查，避免先访问指向网络共享的目录链接。
        string current = root;
        FileAttributes attributes = FileAttributes.Directory;
        foreach (string part in full[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            attributes = File.GetAttributes(current);
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                throw new InvalidDataException("卡库路径不能经过链接或设备");
        }
        directory = (attributes & FileAttributes.Directory) != 0;
        if (directory) return full;
        if (!Path.GetExtension(path).Equals(".cdb", StringComparison.OrdinalIgnoreCase) ||
            !Path.GetExtension(full).Equals(".cdb", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择本机的 .cdb 文件");
        if (new FileInfo(full).Length is <= 0 or > MaxBytes)
            throw new InvalidDataException("卡库为空或超过 64 MiB");
        if (File.Exists(full + "-wal") || File.Exists(full + "-journal"))
            throw new InvalidDataException("请关闭写入卡库的程序后重新选择文件");
        return full;
    }

    private static void CheckSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA query_only=ON; PRAGMA temp_store=MEMORY;";
        command.ExecuteNonQuery();
        // 排除视图、虚拟表和计算列。固定查询只读取物理列，不接受库内定义的表达式。
        command.CommandText = """
            SELECT COUNT(*) FROM pragma_table_list()
            WHERE [schema]='main' AND type='table' AND name COLLATE NOCASE IN ('datas','texts')
              AND NOT EXISTS (SELECT 1 FROM main.sqlite_schema WHERE type='trigger')
              AND NOT EXISTS (SELECT 1 FROM pragma_table_xinfo('datas') WHERE hidden<>0)
              AND NOT EXISTS (SELECT 1 FROM pragma_table_xinfo('texts') WHERE hidden<>0)
            """;
        if (command.ExecuteScalar() is not 2L)
            throw new InvalidDataException("仅支持常规 datas、texts 卡库表");
    }

    private static Dictionary<int, CardData> ReadData(SqliteConnection connection, CancellationToken token)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, ot, alias, setcode, type, level, race, attribute, atk, def FROM main.datas NOT INDEXED";
        using var rows = command.ExecuteReader();
        var cards = new Dictionary<int, CardData>();
        while (rows.Read())
        {
            token.ThrowIfCancellationRequested();
            if (cards.Count >= MaxRows) throw new InvalidDataException("卡库超过 50000 条");
            int id = Number(rows, 0), alias = Number(rows, 2), type = Number(rows, 4);
            int level = Number(rows, 5), defense = Number(rows, 9);
            bool link = (type & (int)CardType.Link) != 0;
            if (id <= 0 || alias < 0 || id == alias || cards.ContainsKey(id))
                throw new InvalidDataException("卡库编号或别名无效");
            cards.Add(id, new CardData
            {
                Key = $"c{id}", Id = id, Ot = Number(rows, 1), AlsoCode = alias, Setcode = Integer(rows, 3),
                Type = type, Level = level & 0xff, LeftScale = level >> 24 & 0xff, RightScale = level >> 16 & 0xff,
                Race = Number(rows, 6), Attribute = Number(rows, 7), Atk = Number(rows, 8),
                Def = link ? 0 : defense, LinkMarkers = link ? defense : 0
            });
        }
        return cards;
    }

    // 分两次线性扫描，避免缺少索引的连接放大查询开销，或因内连接悄悄丢掉没有卡文的行。
    private static void ReadTexts(SqliteConnection connection, Dictionary<int, CardData> cards,
        LocalEffectText? effects, CancellationToken token)
    {
        using var command = connection.CreateCommand();
        string optional = effects?.Columns(connection, cards) ?? "";
        command.CommandText = $"SELECT id, name, [desc]{optional} FROM main.texts NOT INDEXED";
        using var rows = command.ExecuteReader();
        int remaining = cards.Count, budget = MaxText;
        while (rows.Read())
        {
            token.ThrowIfCancellationRequested();
            if (!cards.TryGetValue(Number(rows, 0), out var card) || card.Name.Length != 0)
                throw new InvalidDataException("卡库文本编号重复或没有对应卡片");
            string name = Text(rows, 1);
            string desc = rows.IsDBNull(2) ? "" : Text(rows, 2);
            budget -= name.Length + desc.Length;
            if (string.IsNullOrWhiteSpace(name) || name.Length > 256 || name.Any(char.IsControl) ||
                desc.Length > 8192 || desc.Contains('\0') || budget < 0)
                throw new InvalidDataException("卡库文本无效或超出长度限制");
            card.Name = name;
            if (desc.Length > 0) card.Effects.Add(desc);
            if (optional.Length > 0) effects!.Read(card.Id, rows, ref budget);
            remaining--;
        }
        if (remaining != 0) throw new InvalidDataException("卡库缺少对应卡文");
    }

    private static string Text(SqliteDataReader row, int i) =>
        !row.IsDBNull(i) && row.GetFieldType(i) == typeof(string)
            ? row.GetString(i) : throw new InvalidDataException("卡库文本字段类型无效");

    private static long Integer(SqliteDataReader row, int i) =>
        !row.IsDBNull(i) && row.GetFieldType(i) == typeof(long)
            ? row.GetInt64(i) : throw new InvalidDataException("卡库数值字段类型无效");

    private static int Number(SqliteDataReader row, int i)
    {
        long value = Integer(row, i);
        return value is >= int.MinValue and <= uint.MaxValue
            ? unchecked((int)value) : throw new InvalidDataException("卡库数值超出范围");
    }

    // 仅接纳常规 OCG 卡种。技能、行动卡等扩展高位与衍生物不进入自由构筑。
    private static bool Supported(CardData card) =>
        (card.Type & 7) is 1 or 2 or 4 && card.Type is > 0 and < 0x8000000;

    internal static bool IsToken(CardData card) => (card.Type & (int)CardType.Token) != 0;
}
