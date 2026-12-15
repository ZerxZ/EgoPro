using Microsoft.Data.Sqlite;
using Xunit;

namespace EgoPro.Duel.Tests;

public sealed class LocalCardDatabaseTests : IDisposable
{
    // 特殊字符应按文件名原样打开，不能变成 SQLite URI 的参数或目录。
    private readonly string _file = Path.Combine(AppContext.BaseDirectory, $"试库 #%2F-{Guid.NewGuid():N}.cdb");
    private string Root => _file + "-client";

    [Fact]
    public void MdProUsesLanguagePriorityButPreservesExplicitFile()
    {
        string japanese = "";
        foreach (string language in new[] { "ja-JP", "en-US", "zh-TW", "zh-CN" })
        {
            string path = Place(Path.Combine("Data", "locales", language, "cards.cdb"));
            if (language == "ja-JP") japanese = path;
            Assert.Equal(path, LocalCardSource.Resolve(Root, "mdpro").Database);
        }
        var source = LocalCardSource.Resolve(japanese);
        Assert.Equal(("mdpro", japanese), (source.Client, source.Database));
        Assert.Equal(new[] { Path.Combine(Root, "Picture", "Art2"), Path.Combine(Root, "Picture", "Art") },
            source.ArtFolders);
        Assert.Equal(source.ArtFolders, LocalCardSource.Resolve(Root).ArtFolders);
        Assert.False(Directory.Exists(Path.Combine(Root, "Picture")));
    }

    [Fact]
    public void RecognizesBothYgoLayoutsAndDistinguishesStandaloneFiles()
    {
        string first = Place("cards.cdb");
        Directory.CreateDirectory(Path.Combine(Root, "pics"));
        var file = LocalCardSource.Resolve(first);
        Assert.Equal("file", file.Client);
        Assert.Equal(Path.Combine(Root, "pics"), Assert.Single(file.ArtFolders));
        Assert.Equal("ygopro", LocalCardSource.Resolve(Root).Client);
        Directory.CreateDirectory(Path.Combine(Root, "textures"));
        Assert.Equal("ygopro", LocalCardSource.Resolve(first).Client);
        Assert.Equal("file", LocalCardSource.Resolve(Place("other.CDB")).Client);

        string second = Place(Path.Combine("cdb", "cards.cdb"));
        Assert.Equal(first, LocalCardSource.Resolve(Root, "ygopro").Database);
        foreach (var source in new[] { LocalCardSource.Resolve(Root, "ygopro2"), LocalCardSource.Resolve(second) })
        {
            Assert.Equal(("ygopro2", second), (source.Client, source.Database));
            Assert.Equal(new[] { Path.Combine(Root, "picture", "card"), Path.Combine(Root, "picture", "cardIn8thEdition") },
                source.ArtFolders);
        }
    }

    [Fact]
    public void RejectsUnknownSourcesMissingLayoutsAndBusyFilesWithoutLeakingPaths()
    {
        string nested = Place(Path.Combine("unrelated", "cards.cdb"));
        foreach (string path in new[] { "", Root, Path.GetFileName(nested), new Uri(nested).AbsoluteUri,
                     @"\\example.invalid\share\cards.cdb", Place("cards.zip"), Path.Combine(Root, "missing.cdb") })
        {
            var error = Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(path));
            Assert.DoesNotContain(Root, error.ToString());
        }
        string database = Place("cards.cdb");
        Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(Root, "unknown"));
        Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(Root, "ygopro2"));
        foreach (string client in new[] { "mdpro", "ygopro", "ygopro2" })
            Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(database, client));
        Place("cards.cdb-wal");
        Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(database));
        Assert.Throws<InvalidDataException>(() => LocalCardSource.Resolve(Root));
    }

    [Fact]
    public void DocumentReaderUsesOnlyGrantedUrisAndLeavesWalSnapshotUntouched()
    {
        const string tree = "content://com.android.externalstorage.documents/tree/primary%3AGame%2FYGOProMobile";
        const string file = "content://com.android.providers.downloads.documents/document/123";
        byte[] source = File.ReadAllBytes(Create("""
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0);
            INSERT INTO texts VALUES (201,'移动卡库','');
            """));
        byte[] original = (byte[])source.Clone();
        byte[] extra = File.ReadAllBytes(Create("""
            INSERT INTO datas VALUES (202,3,0,0,2,0,0,0,0,0);
            INSERT INTO texts VALUES (202,'独立库','');
            """, "extra.cdb"));
        var calls = new List<string>();
        var result = LocalCardCollection.Load(
            [("ygopromobile", tree), ("", tree.Replace("%3A", "%3a")), ("", file)],
            CancellationToken.None, (uri, _) =>
            {
                calls.Add(uri);
                return uri == file ? extra : source;
            });
        Assert.Equal(new[] { tree + "#cards.cdb", file }, calls);
        Assert.Equal(new[] { "ok", "duplicate", "ok" }, result.Reports.Select(r => r.Status));
        Assert.Equal(new[] { tree + "#pics", tree + "#pics.zip" }, result.ArtFolders(201));
        Assert.Empty(result.ArtFolders(202));
        Assert.Equal("独立库", Assert.Single(result.Cards, c => c.Id == 202).Name);
        Assert.Equal(original, source);
        Assert.Throws<OperationCanceledException>(() => LocalCardDatabase.LoadBytes(source, new CancellationToken(true)));
    }

    [Fact]
    public void DocumentModeRejectsMixedAccessAndIsolatesLostPermissions()
    {
        const string tree = "content://com.android.externalstorage.documents/tree/primary%3Atest";
        const string file = "content://com.android.providers.downloads.documents/document/123";
        Create("""
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0);
            INSERT INTO texts VALUES (201,'桌面','');
            """);
        var calls = new List<string>();
        var result = LocalCardCollection.Load(
            [("", _file), ("ygopro", tree), ("ygopromobile", file), ("", tree + "#pics"),
                ("", tree + "%2F.."), ("", tree), ("", file)], CancellationToken.None, (uri, _) =>
            {
                calls.Add(uri);
                if (uri == file) return [];
                throw new UnauthorizedAccessException();
            });
        Assert.Equal(new[] { tree + "#cards.cdb", file }, calls);
        Assert.Empty(result.Cards);
        Assert.All(result.Reports, report => Assert.Equal("missing", report.Status));
        Assert.Empty(LocalCardCollection.Load([("", tree), ("ygopromobile", file)], CancellationToken.None).Cards);
    }

    // 路径测试只需要非空普通文件。实际 SQLite 表结构在下方单独验证。
    private string Place(string relative)
    {
        string path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [1]);
        return path;
    }

    [Fact]
    public void ReorderingSourcesChangesBothTextAndArtPriorityOnlyForSharedCards()
    {
        string first = Create("""
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0),(202,3,0,0,2,0,0,0,0,0),(203,1,0,0,0x4011,1,4,1,0,0);
            INSERT INTO texts VALUES (201,'甲','甲效果'),(202,'魔法',''),(203,'衍生物','');
            """, Path.Combine("甲", "cards.cdb"));
        string second = Create("""
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0),(203,3,0,0,4,0,0,0,0,0);
            INSERT INTO texts VALUES (201,'乙','乙效果'),(203,'陷阱','');
            """, Path.Combine("乙", "cards.cdb"));
        string a = Path.Combine(Root, "甲", "pics"), b = Path.Combine(Root, "乙", "pics");
        var forward = LocalCardCollection.Load([("", first), ("", second)], CancellationToken.None);
        var reverse = LocalCardCollection.Load([("", second), ("", first)], CancellationToken.None);

        Assert.Equal(3, forward.Cards.Count);
        Assert.Equal(new LocalCardReport("ok", 2, 2), forward.Reports[0]);
        Assert.Equal(new LocalCardReport("ok", 2, 1), forward.Reports[1]);
        Assert.Equal("甲效果", Assert.Single(Assert.Single(forward.Cards, c => c.Id == 201).Effects));
        Assert.Equal("乙效果", Assert.Single(Assert.Single(reverse.Cards, c => c.Id == 201).Effects));
        Assert.Equal(new[] { a, b }, forward.ArtFolders(201));
        Assert.Equal(new[] { b, a }, reverse.ArtFolders(201));
        Assert.Equal(a, Assert.Single(forward.ArtFolders(202)));
        Assert.Equal(b, Assert.Single(forward.ArtFolders(203)));
        Assert.Equal("陷阱", Assert.Single(forward.Cards, c => c.Id == 203).Name);
        Assert.Empty(forward.ArtFolders(204));
    }

    [Fact]
    public void FailedAndRepeatedDatabasesStayIsolatedWhileDistinctCopiesProvideFallbackArt()
    {
        const string sql = """
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0);
            INSERT INTO texts VALUES (201,'共用','');
            """;
        string first = Create(sql, Path.Combine("甲", "cards.cdb"));
        string bad = Create(sql + " DELETE FROM texts;", Path.Combine("乙", "bad.cdb"));
        string other = Create(sql, Path.Combine("丙", "other.cdb"));
        var result = LocalCardCollection.Load(
            [("", bad), ("", Path.Combine(Root, "甲")), ("", first), ("", other)], CancellationToken.None);
        Assert.Equal(new LocalCardReport[]
        {
            new("missing", 0, 0), new("ok", 1, 1), new("duplicate", 1, 0), new("ok", 1, 0)
        }, result.Reports);
        Assert.Single(result.Cards);
        Assert.Equal(new[] { Path.Combine(Root, "甲", "pics"), Path.Combine(Root, "丙", "pics") },
            result.ArtFolders(201));

        var failed = LocalCardCollection.Load([("", bad), ("", _file)], CancellationToken.None);
        Assert.Empty(failed.Cards);
        Assert.Empty(failed.ArtFolders(201));
        Assert.Equal(2, failed.Reports.Count);
        Assert.All(failed.Reports, report => Assert.Equal("missing", report.Status));
    }

    [Fact]
    public void CollectionHonorsCancellationAndDoesNotImportBeyondTheSourceLimit()
    {
        Create("""
            INSERT INTO datas VALUES (201,3,0,0,1,1,1,1,0,0);
            INSERT INTO texts VALUES (201,'超限','');
            """);
        var sources = Enumerable.Repeat(("", Path.Combine(Root, "missing.cdb")), 16).Append(("", _file)).ToArray();
        Assert.Throws<OperationCanceledException>(() => LocalCardCollection.Load(sources, new CancellationToken(true)));
        var result = LocalCardCollection.Load(sources, CancellationToken.None);
        Assert.Equal(sources.Length, result.Reports.Count);
        Assert.Equal(new LocalCardReport("limit", 0, 0), result.Reports[^1]);
        Assert.Empty(result.Cards);
    }

    [Fact]
    public void ReadOnlySnapshotPreservesPackedFieldsAndSkipsNonDeckCards()
    {
        Create("""
            INSERT INTO datas VALUES (90000201,3,90000202,0x123456789ABCDEF,0x1000021,0x02070005,32,8,2100,1800);
            INSERT INTO datas VALUES (90000202,4,0,0,0x4000021,2,4,1,-2,0x041);
            INSERT INTO datas VALUES (90000203,1,0,0,0x4011,1,4,1,0,0);
            INSERT INTO datas VALUES (90000204,1,0,0,0x8000002,0,0,0,0,0);
            INSERT INTO texts VALUES (90000202,'试验二号',NULL);
            INSERT INTO texts VALUES (90000203,'衍生物','');
            INSERT INTO texts VALUES (90000204,'场外技能','');
            INSERT INTO texts VALUES (90000201,'试验一号','①前段' || char(10) || '②后段');
            """);
        var before = File.ReadAllBytes(_file);
        var modified = File.GetLastWriteTimeUtc(_file);
        var source = LocalCardSource.Resolve(_file);
        Assert.Equal("file", source.Client);
        var cards = LocalCardDatabase.Load(source.Database, CancellationToken.None);
        Assert.Equal(2, cards.Count);
        var first = Assert.Single(cards, c => c.Id == 90000201);
        Assert.Equal(("c90000201", "试验一号", 3, 90000202, 3), (first.Key, first.Name, first.Ot, first.AlsoCode, first.Limit));
        Assert.Equal(0x123456789ABCDEFL, first.Setcode);
        Assert.Equal((0x1000021, 5, 2, 7), (first.Type, first.Level, first.LeftScale, first.RightScale));
        Assert.Equal((32, 8, 2100, 1800, 0), (first.Race, first.Attribute, first.Atk, first.Def, first.LinkMarkers));
        Assert.Equal("①前段\n②后段", Assert.Single(first.Effects));
        var link = Assert.Single(cards, c => c.Id == 90000202);
        Assert.Equal(("link", -2, 0, 0x041), (link.Format, link.Atk, link.Def, link.LinkMarkers));
        Assert.Empty(link.Effects);
        Assert.Equal(modified, File.GetLastWriteTimeUtc(_file));
        Assert.Equal(before, File.ReadAllBytes(_file));
        Assert.False(File.Exists(_file + "-wal"));
        Assert.False(File.Exists(_file + "-shm"));
        Assert.False(File.Exists(_file + "-journal"));
    }

    [Theory]
    [InlineData("DROP TABLE texts; CREATE VIEW texts AS SELECT id, '不可载入' AS name, '' AS [desc] FROM datas;")]
    [InlineData("ALTER TABLE texts ADD COLUMN unsafe AS (length(name));")]
    [InlineData("INSERT INTO datas VALUES (90000201,3,0,0,1,2,1,1,0,0);")]
    [InlineData("INSERT INTO texts VALUES (90000200,'重复行','');")]
    [InlineData("UPDATE datas SET level='无效数字';")]
    [InlineData("UPDATE texts SET [desc]=printf('%09000d',1);")]
    public void InvalidInputRejectsWholeDatabaseWithoutEchoingPrivateData(string invalidSql)
    {
        Create("""
            INSERT INTO datas VALUES (90000200,3,0,0,1,1,1,1,0,0);
            INSERT INTO texts VALUES (90000200,'本地名字','本地信息');
            """ + invalidSql);
        var error = Assert.Throws<InvalidDataException>(() => LocalCardDatabase.Load(_file, CancellationToken.None));
        Assert.Throws<InvalidDataException>(() => LocalCardDatabase.LoadBytes(File.ReadAllBytes(_file), CancellationToken.None));
        Assert.DoesNotContain(_file, error.ToString());
        Assert.DoesNotContain("本地名字", error.ToString());
        Assert.DoesNotContain("本地信息", error.ToString());
    }

    [Fact]
    public void RejectsIndirectPathsAndCancellationDoesNotCreateFiles()
    {
        Assert.Throws<OperationCanceledException>(() => LocalCardDatabase.Load(_file, new CancellationToken(true)));
        foreach (var path in new[] { _file, Path.GetFileName(_file), new Uri(_file).AbsoluteUri,
                     @"\\example.invalid\share\cards.cdb", "https://example.invalid/cards.cdb", _file + ".zip" })
            Assert.Throws<InvalidDataException>(() => LocalCardDatabase.Load(path, CancellationToken.None));
        Assert.False(File.Exists(_file));
    }

    private string Create(string sql, string? relative = null)
    {
        string path = relative == null ? _file : Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE datas(id INTEGER,ot INTEGER,alias INTEGER,setcode INTEGER,type INTEGER,level INTEGER,
                               race INTEGER,attribute INTEGER,atk INTEGER,def INTEGER);
            CREATE TABLE texts(id INTEGER,name TEXT,[desc] TEXT);
            """ + sql;
        command.ExecuteNonQuery();
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        File.Delete(_file);
        File.Delete(_file + "-wal");
        File.Delete(_file + "-shm");
        File.Delete(_file + "-journal");
    }
}
