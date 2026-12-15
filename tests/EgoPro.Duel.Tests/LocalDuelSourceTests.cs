using System.IO.Compression;
using System.Text;
using System.Threading.Channels;
using EgoPro.Cards;
using EgoPro.Content;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EgoPro.Duel.Tests;

public sealed class LocalDuelSourceTests : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"duel-client-{Guid.NewGuid():N}");
    private static readonly string[] Libraries = ["constant.lua", "utility.lua", "procedure.lua"];

    [Fact]
    public async Task FreePlayRequiresAPlayerAndRejectsAnUnconfirmedCard()
    {
        var mounted = CreatePool("cards.cdb");
        var folder = Directory.CreateDirectory(Path.Combine(_root, "script")).FullName;
        foreach (var library in Libraries) File.WriteAllText(Path.Combine(folder, library), "-- library");
        File.WriteAllText(Path.Combine(folder, "c90000300.lua"), "function c90000300.initial_effect(c) end");
        var files = LocalTrialPlayTests.Package();
        var deck = DeckReader.Read(files).Single(d => d.Id == "ryugu_oath");
        var mixed = deck with { Main = [.. deck.Main.SkipLast(1), 90000300] };
        var unconfirmed = LocalDuelSource.Load("ygopro", _root, mounted, []);
        Assert.Throws<InvalidDataException>(() => NativeArena.ForFreePlay(files, [mixed], unconfirmed));
        Assert.Throws<InvalidDataException>(() => NativeArena.ForMixedWatch(files, [mixed], unconfirmed));
        var source = LocalDuelSource.Load("ygopro", _root, mounted, [90000300]);
        var arena = NativeArena.ForFreePlay(files, [mixed], source);
        string[] pair = [mixed.Id, mixed.Id];
        await Assert.ThrowsAsync<InvalidOperationException>(() => arena.WatchAsync(pair));
        await Assert.ThrowsAsync<InvalidOperationException>(() => arena.WatchLocalAsync(pair, _ => { }));

        var trial = new NativeArena(files, [mixed], localTrial: source);
        var replies = Channel.CreateUnbounded<PlayerReply>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            trial.PlayTagAsync([.. pair, .. pair], PartnerMode.Share, replies.Reader, _ => { }));

        var watch = NativeArena.ForMixedWatch(files, [mixed], source);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            watch.PlayAsync(mixed.Id, mixed.Id, replies.Reader, _ => { }));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            watch.PlayTagAsync([.. pair, .. pair], PartnerMode.Independent, replies.Reader, _ => { }));
        Assert.Throws<InvalidDataException>(() => NativeArena.ForLocalWatch(source, [mixed]));
    }

    [Fact]
    public void LooseScriptsUseNativeAliasAndFreezeOnlyKnownCardFiles()
    {
        var mounted = CreatePool("cards.cdb", prompts: true);
        var folder = Directory.CreateDirectory(Path.Combine(_root, "script")).FullName;
        foreach (var library in Libraries) File.WriteAllText(Path.Combine(folder, library), "-- library");
        File.WriteAllText(Path.Combine(folder, "extra.lua"), "-- private");
        File.WriteAllText(Path.Combine(folder, "c90000999.lua"), "-- unknown id");
        string script = Path.Combine(folder, "c90000300.lua");
        const string first = "c:CopyEffect(90000305, 0, 0)\n-- c90000304.unrelated";
        File.WriteAllText(script, first);
        File.WriteAllText(Path.Combine(folder, "c90000305.lua"), "Duel.LoadScript('c90000306.lua')");
        File.WriteAllText(Path.Combine(folder, "c90000306.lua"), "c90000300.initial_effect(c)");
        // 同一库另一张卡脚本损坏，不得为本局无关卡打开文件。
        File.WriteAllText(Path.Combine(folder, "c90000304.lua"), "\u001bLua");
        var catalog = LocalCardCollection.Load([("ygopro", _root)], CancellationToken.None);
        long series = catalog.Series(0, 90000301)!.Value;
        Assert.Null(catalog.Series(0, 90000302)); // 衍生物不能从卡池投入
        var print = mounted.Single(card => card.Id == 90000301);
        print.Setcode = series + 1; // 另一版本的显示卡文优先，系列归属以确认的安装为准
        Assert.Throws<InvalidDataException>(() => LocalDuelSource.Load("ygopro", _root, mounted, [print.Id]));
        var trial = LocalDuelSource.Load("ygopro", _root, mounted, [print.Id, 90000303],
            series: new Dictionary<int, long> { [print.Id] = series });
        Assert.Equal(series, trial.Card(print.Id)!.Setcode);
        print.Setcode = series;
        File.WriteAllText(script, "-- replacement");
        Assert.DoesNotContain(mounted, card => card.Id == 90000302);
        Assert.Contains(trial.Cards, card => card.Id == 90000302);
        Assert.DoesNotContain(90000302, trial.Selected);
        Assert.Empty(mounted.Single(card => card.Id == 90000300).Effects);
        var choices = trial.EffectStrings(90000300);
        Assert.Equal(("选择目标", "", "返回手牌"), (choices[0], choices[1], choices[15]));
        Assert.Empty(trial.EffectStrings(90000304));
        foreach (var library in Libraries)
            Assert.True(trial.Scripts.TryGetScript("./script/" + library, out _));
        Assert.True(trial.Scripts.TryGetScript("./script/c90000300.lua", out var original));
        Assert.Equal(first, Encoding.UTF8.GetString(original));
        Assert.True(trial.Scripts.TryGetScript("c90000305.lua", out _));
        Assert.True(trial.Scripts.TryGetScript("c90000306.lua", out _));
        Assert.False(trial.Scripts.TryGetScript("c90000304.lua", out _));
        foreach (string forbidden in new[] { "extra.lua", "c90000999.lua", "../c90000300.lua",
                     "./script/../script/c90000300.lua", "/script/c90000300.lua", script })
            Assert.False(trial.Scripts.TryGetScript(forbidden, out _));

        Assert.Throws<LocalDuelScriptException>(() => LocalDuelSource.Load("ygopro", _root, mounted, [90000304]));
        mounted.Single(card => card.Id == 90000301).Atk++;
        Assert.Throws<InvalidDataException>(() => LocalDuelSource.Load("ygopro", _root, mounted, [90000301]));
        Assert.Throws<InvalidDataException>(() => LocalDuelSource.Load("ygopro", _root, mounted, [90000302]));
    }

    [Fact]
    public void ArchiveRejectsMissingAliasBytecodeAndDuplicateEntries()
    {
        var mounted = CreatePool("cdb/cards.cdb");
        var folder = Directory.CreateDirectory(Path.Combine(_root, "data")).FullName;
        string zip = Path.Combine(folder, "script.zip");
        void Archive(params string[] scripts)
        {
            using var file = File.Create(zip);
            using var archive = new ZipArchive(file, ZipArchiveMode.Create);
            void Write(string name, string data)
            {
                using var output = archive.CreateEntry(name).Open();
                output.Write(Encoding.UTF8.GetBytes(data));
            }
            foreach (string library in Libraries) Write("script/" + library, "-- library");
            Write("script/../c90000300.lua", "-- outside");
            Write("script/c90000301.lua", "-- alternate art");
            foreach (string script in scripts) Write("script/c90000300.lua", script);
        }

        LocalDuelSource Load() => LocalDuelSource.Load("ygopro2", _root, mounted, [90000301]);
        Archive();
        var error = Assert.Throws<LocalDuelScriptException>(Load);
        Assert.DoesNotContain(_root, error.Message);
        Archive("\u001bLua");
        Assert.Throws<LocalDuelScriptException>(Load);
        Archive("-- first", "-- second");
        Assert.Throws<LocalDuelScriptException>(Load);
        Archive("-- accepted");
        var trial = Load();
        Assert.Empty(trial.EffectStrings(90000300));
        Assert.True(trial.Scripts.TryGetScript("./script/c90000300.lua", out var data));
        Assert.Equal("-- accepted", Encoding.UTF8.GetString(data));
        Assert.False(trial.Scripts.TryGetScript("script/../c90000300.lua", out _));
        Assert.Throws<OperationCanceledException>(() =>
            LocalDuelSource.Load("ygopro2", _root, mounted, [], new CancellationToken(true)));
    }

    private IReadOnlyList<CardData> CreatePool(string relative, bool prompts = false)
    {
        string path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder
               { DataSource = path, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE datas(id INTEGER,ot INTEGER,alias INTEGER,setcode INTEGER,type INTEGER,level INTEGER,
                                   race INTEGER,attribute INTEGER,atk INTEGER,def INTEGER);
                CREATE TABLE texts(id INTEGER,name TEXT,[desc] TEXT);
                INSERT INTO datas VALUES (90000300,3,0,0,0x21,4,1,1,0,0),(90000301,3,90000300,0,0x21,4,1,1,0,0),
                    (90000302,3,0,0,0x4011,1,1,1,0,0),(90000303,3,0,0,0x11,1,1,1,0,0),
                    (90000304,3,0,0,0x1000011,1,1,1,0,0),(90000305,3,0,0,0x21,1,1,1,0,0),
                    (90000306,3,0,0,0x21,1,1,1,0,0);
                INSERT INTO texts SELECT id,'测试卡','' FROM datas;
                """;
            if (prompts)
                command.CommandText += """
                    ALTER TABLE texts ADD COLUMN str16 TEXT;
                    ALTER TABLE texts ADD COLUMN str1 TEXT;
                    UPDATE texts SET str1='选择目标', str16='返回手牌' WHERE id IN (90000300, 90000304);
                    """;
            command.ExecuteNonQuery();
        }
        return LocalCardDatabase.Load(path, default);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
