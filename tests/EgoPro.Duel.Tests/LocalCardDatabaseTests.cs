using Microsoft.Data.Sqlite;
using Xunit;

namespace EgoPro.Duel.Tests;

public sealed class LocalCardDatabaseTests : IDisposable
{
    // 特殊字符应按文件名原样打开，不能变成 SQLite URI 的参数或目录。
    private readonly string _file = Path.Combine(AppContext.BaseDirectory, $"试库 #%2F-{Guid.NewGuid():N}.cdb");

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
        var cards = LocalCardDatabase.Load(_file, CancellationToken.None);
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

    private void Create(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _file, Pooling = false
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
    }

    public void Dispose()
    {
        File.Delete(_file);
        File.Delete(_file + "-wal");
        File.Delete(_file + "-shm");
        File.Delete(_file + "-journal");
    }
}
