using EgoPro.Cards;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Duel.Tests;

public sealed class LocalDeckLibraryTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(AppContext.BaseDirectory, $"recipes-{Guid.NewGuid():N}");

    private void Place(string name, string text)
    {
        string file = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    [Fact]
    public void ConfirmedBotsUsePublicNamesPriorityAndPartitionedCardCounts()
    {
        Place("Data/locales/zh-CN/cards.cdb", "fixture");
        Place("Data/locales/zh-CN/bot.conf", "!龙骑\nName=龙 Deck='Alpha A' Dialog=friend\n");
        Place("Data/Windbot/Decks/AI_Alpha A.ydk", "#created by bot\n#main\n2\n1\n1\n#extra\n3\n!side\n4\n");
        Place("cards.cdb", "fixture");
        Place("WindBot/Decks/Same.ydk", "#main\n1\n1\n2\n#extra\n3\n!side\n4");
        Place("WindBot/Decks/Different.ydk", "#main\n1\n1\n2\n#extra\n4\n!side\n3");
        Place("deck/Private.ydk", "#main\n1");
        Place("cdb/cards.cdb", "fixture");
        Place("config/bot.conf", "!测试\nName=AI Deck=Different");
        CardData[] cards = [new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 }, new() { Id = 4 }];
        Assert.Empty(LocalDeckLibrary.Load([("", _root)], cards));
        var entries = LocalDeckLibrary.Load([("mdpro", _root), ("ygopro2", _root), ("ygopro", _root)], cards);
        Assert.Equal(2, entries.Count);
        Assert.Equal(("mdpro", "龙骑 (Alpha A)", 3, 1, 1), (entries[0].Client, entries[0].Title,
            entries[0].Main, entries[0].Extra, entries[0].Side));
        Assert.Equal("#main\n2\n1\n1\n#extra\n3\n!side\n4\n", entries[0].Ydk);
        Assert.Equal(new[] { 2, 3, 1 }, entries[0].CoverIds);
        Assert.Equal(("ygopro2", "测试 (Different)"), (entries[1].Client, entries[1].Title));
    }

    [Fact]
    public void LibraryPreservesEachConfirmedFileAcrossClientsAndSourceReordering()
    {
        const string recipe = "#created by test\n#main\n1\n2\n#extra\n3\n!side\n4";
        Place("md/Data/locales/zh-CN/cards.cdb", "fixture");
        Place("md/Deck/Same.ydk", recipe);
        Place("md/Data/Windbot/Decks/Same.ydk", recipe);
        Place("md/Data/Deck/Outside.ydk", recipe);
        Place("yg/cards.cdb", "fixture");
        Place("yg/deck/Same.YDK", recipe);
        Place("yg/deck/backup/Outside.ydk", recipe);
        Place("yg/Players/Private.ydk", recipe);
        Place("yg2/cdb/cards.cdb", "fixture");
        Place("yg2/WindBot/Decks/Same.ydk", recipe);
        Place("other/cards.cdb", "fixture");
        Place("other/deck/Same.ydk", recipe);
        (string Client, string Path)[] sources = [
            ("mdpro", Path.Combine(_root, "md")), ("ygopro", Path.Combine(_root, "yg")),
            ("ygopro2", Path.Combine(_root, "yg2")), ("ygopro", Path.Combine(_root, "other")),
            ("ygopro", Path.Combine(_root, "yg")), ("", Path.Combine(_root, "other"))
        ];
        CardData[] cards = [new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 }, new() { Id = 4 }];
        var decks = LocalDeckLibrary.LoadForLibrary(sources, cards);
        Assert.Equal(new[] { ("mdpro", false), ("mdpro", true), ("ygopro", false), ("ygopro2", true),
            ("ygopro", false) }, decks.Select(d => (d.Client, d.IsBot)));
        Assert.All(decks, deck =>
        {
            Assert.Equal("Same", deck.Title);
            Assert.Equal(deck.IsBot ? "Same" : "", deck.BotKey);
            Assert.Matches($"^client:{deck.Client}:[0-9a-f]{{64}}$", deck.LibraryId);
            Assert.Equal(new[] { 1, 3, 2 }, deck.CoverIds);
            Assert.Equal("#main\n1\n2\n#extra\n3\n!side\n4\n", deck.Ydk);
        });
        Assert.Equal(decks.Count, decks.Select(d => d.LibraryId).Distinct().Count());
        var reordered = LocalDeckLibrary.LoadForLibrary([.. sources.Reverse()], cards);
        Assert.Equal(decks.Select(d => d.LibraryId).Order(), reordered.Select(d => d.LibraryId).Order());
    }

    [Fact]
    public void LibraryRetainsUnavailableDecksWithoutReturningPartialRecipes()
    {
        Place("cdb/cards.cdb", "fixture");
        Place("deck/Broken.ydk", "#main\ninvalid");
        Place("deck/Missing.ydk", "#main\n1\n2");
        Place("deck/Ready.ydk", "#main\n1");
        (string Client, string Path)[] sources = [("ygopro2", _root)];
        var decks = LocalDeckLibrary.LoadForLibrary(sources, [new() { Id = 1 }]);
        Assert.Equal(new[] { "invalid", "missing", "" }, decks.Select(d => d.Error));
        Assert.All(decks.Take(2), deck => Assert.Empty(deck.Ydk));
        Assert.Equal(1, decks[1].Missing);
        Assert.Equal(3, decks.Select(d => d.LibraryId).Distinct().Count());
        Assert.Throws<OperationCanceledException>(() =>
            LocalDeckLibrary.LoadForLibrary(sources, [], new CancellationToken(true)));
    }

    [Fact]
    public void ClientLibraryAcceptsMdproExtensionsAndEmptyPickupsWhileRejectingMalformedTags()
    {
        Place("md/Data/locales/zh-CN/cards.cdb", "fixture");
        Place("md/Deck/Extended.ydk",
            "#created by MDPro3\n#main\n1\n2\n#extra\n3\n!side\n4\n#pickup\n#2\n#0\n#0\n#case\n#1080001\n##1080001\n###user1\n");
        Place("md/Deck/EmptyCover.ydk",
            "#created by MDPro3\n#main\n1\n2\n#extra\n3\n!side\n#pickup\n#0\n#0\n#0\n#protector\n#1070001\n");
        Place("md/Deck/BadPickup.ydk", "#main\n1\n2\n!side\n4\n#pickup\n#4\n");
        Place("md/Deck/BadTag.ydk", "#main\n1\n2\n#unknown\n#1\n");

        CardData[] cards = [new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 }, new() { Id = 4 }];
        var decks = LocalDeckLibrary.LoadForLibrary([("mdpro", Path.Combine(_root, "md"))], cards)
            .ToDictionary(d => d.Title);
        Assert.Equal("invalid", decks["BadPickup"].Error);
        Assert.Equal("invalid", decks["BadTag"].Error);
        Assert.Equal("", decks["Extended"].Error);
        Assert.Equal(new[] { 2 }, decks["Extended"].CoverIds);
        Assert.Equal("#main\n1\n2\n#extra\n3\n!side\n4\n#pickup\n#2\n", decks["Extended"].Ydk);
        Assert.Equal("", decks["EmptyCover"].Error);
        Assert.Equal(new[] { 1, 3, 2 }, decks["EmptyCover"].CoverIds);
    }

    [Fact]
    public void IncompleteOrMalformedBotRecipesNeverReturnPartialDecks()
    {
        Place("cards.cdb", "fixture");
        Place("WindBot/Decks/Bad.ydk", "#main\n1\n-1");
        Place("WindBot/Decks/Missing.ydk", "#main\n1\n2\n2\n#extra\n3");
        Place("WindBot/Decks/Oversized.ydk", "#main\n" + string.Concat(Enumerable.Repeat("1\n", 61)));
        var entries = LocalDeckLibrary.Load([("ygopro", _root)], [new() { Id = 1 }]);
        Assert.Equal(new[] { "invalid", "missing", "invalid" }, entries.Select(e => e.Error));
        Assert.Equal(3, entries[1].Missing);
        Assert.All(entries, e => Assert.Empty(e.Ydk));
        Assert.Throws<OperationCanceledException>(() =>
            LocalDeckLibrary.Load([("ygopro", _root)], [], new CancellationToken(true)));
    }

    [Fact]
    public void StructureDecksUseOnlyResolvablePrintsAndRejectConflictingCards()
    {
        Place("Data/YdkIds.txt", "101 51\n100 51\n200 52\n201 52\n300 53\n");
        Place("Data/StructureDecks/7.json", """
            {"structure_id":7,"focus":{"ids":[53]},"contents":{"m":{"ids":[51,51]},"e":{"ids":[52]},"s":{"ids":[53]}}}
            """);
        Place("Data/StructureDecks/8.json", """{"structure_id":7}""");
        Place("Data/Players/Private.json", "{}");
        CardData[] cards = [new() { Id = 101, AlsoCode = 100 }, new() { Id = 100 }, new() { Id = 200 },
            new() { Id = 300, Name = "样例" }];
        var decks = LocalDeckLibrary.LoadMaster(_root, cards);
        Assert.Equal(2, decks.Count);
        Assert.Equal("7 · 样例", decks[0].Title);
        Assert.Equal("#main\n100\n100\n#extra\n200\n!side\n300\n", decks[0].Ydk);
        Assert.Equal("invalid", decks[1].Error);
        var conflict = LocalDeckLibrary.LoadMaster(Path.Combine(_root, "Data"), [.. cards, new() { Id = 201 }])[0];
        Assert.Equal(("ambiguous", 1, ""), (conflict.Error, conflict.Missing, conflict.Ydk));
        var missing = LocalDeckLibrary.LoadMaster(_root, [cards[2]])[0];
        Assert.Equal(("missing", 3, ""), (missing.Error, missing.Missing, missing.Ydk));
    }

    // 显式指定 YgoMaster 路径后才接触本机三个客户端的公共文件。仅输出汇总，不记录卡号、路径或卡文。
    [Fact]
    public void ReadOnlyConfiguredPublicRecipes()
    {
        string? folder = Environment.GetEnvironmentVariable("EGOPRO_MASTER_DECKS");
        if (string.IsNullOrWhiteSpace(folder)) return;
        (string Client, string Path)[] clients = [("mdpro", ""), ("ygopro", ""), ("ygopro2", "")];
        var cards = LocalCardCollection.Load(clients, default).Cards;
        var bots = LocalDeckLibrary.Load(clients, cards);
        var structures = LocalDeckLibrary.LoadMaster(folder, cards);
        foreach (var group in bots.Concat(structures).GroupBy(entry => entry.Client))
            output.WriteLine($"{group.Key}  {group.Count(entry => entry.Error == "")}/{group.Count()}");
        Assert.Contains(bots, entry => entry.Error == "" && entry.Main >= 40);
        Assert.Contains(structures, entry => entry.Error == "" && entry.Main >= 40);
        Assert.DoesNotContain(bots.Concat(structures), entry => entry.Error == "invalid");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
