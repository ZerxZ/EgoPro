using System.Threading.Channels;
using EgoPro.Content;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class LocalWatchTests(ITestOutputHelper log)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MixedWatchKeepsSeatsSeparateAndMasksThePublicBoard(bool tag)
    {
        string? client = Environment.GetEnvironmentVariable("EGOPRO_TEST_MIXED_WATCH");
        if (string.IsNullOrWhiteSpace(client)) return;
        Assert.True(client is "mdpro" or "ygopro" or "ygopro2");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var files = LocalTrialPlayTests.Package();
        var decks = DeckReader.Read(files);
        var addon = decks.Single(d => d.Id == "ryugu_oath");
        var partner = decks.Single(d => d.Id == "astral_mecha");
        var cards = LocalCardDatabase.Load(LocalCardSource.Resolve("", client).Database, limit.Token);
        // 仅取公共预组。A1 在龙宫包内构筑中加入外部卡，A2 用内置牌，B 队复用同一外部配方。
        var preset = LocalDeckLibrary.Load([(client, "")], cards, limit.Token).Single(d => d.BotKey == "AI_DarkMagician");
        var recipe = WindBotDecks.Read(preset.Ydk);
        var rival = partner with { Id = "client:bot", Tag = preset.BotKey, Main = recipe.Main,
            Extra = recipe.Extra, Cover = recipe.Main[0] };
        var mixed = addon with { Id = "mixed", Main = [.. addon.Main, rival.Main[0]] };
        var source = LocalDuelSource.Load(client, "", cards, rival.Main.Concat(rival.Extra), limit.Token);
        var arena = NativeArena.ForMixedWatch(files, tag ? [mixed, partner, rival] : [mixed, rival], source);
        SpectatorFrame? last = null;
        bool sawPrivateCards = false;
        void Check(SpectatorFrame frame)
        {
            CheckBoard(frame);
            last = frame;
        }

        var result = tag
            ? await arena.WatchLocalAsync([mixed.Id, partner.Id, rival.Id, rival.Id], frame =>
            {
                Check(frame.Board);
                if (frame.Seats.IsEmpty) return;
                Assert.Equal([0, 1, 2, 3], frame.Seats.Select(seat => seat.Seat));
                sawPrivateCards |= frame.Seats.Any(seat => !seat.Hand.IsEmpty);
            }, limit.Token)
            : await arena.WatchAsync([mixed.Id, rival.Id], limit.Token, Check);
        CheckResult(result, tag ? 4 : 2);
        Assert.Equal(tag, sawPrivateCards);
        Assert.NotNull(last);
        Assert.Equal((result.Session, result.TeamALp, result.TeamBLp), (last.Session, last.TeamA.Lp, last.TeamB.Lp));
    }

    [Fact]
    public async Task YgoPro2PresetsPlaySingleAndTagWithoutPackCards()
    {
        string? path = Environment.GetEnvironmentVariable("EGOPRO_YGOPRO2_WATCH");
        if (string.IsNullOrWhiteSpace(path)) return;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(110));
        var library = YgoPro2Decks.Load(path, limit.Token);
        log.WriteLine($"cards={library.Catalog.Cards.Count} decks={library.Decks.Count} skipped={library.Skipped}");
        var decks = new[] { "AI_BlueEyes", "AI_OldSchool", "AI_DarkMagician", "AI_CyberDragon" }
            .Select(stem => library.Decks.Single(d => d.Tag == stem)).ToArray();
        var ids = decks.Select(d => d.Id).ToArray();
        var sourceCards = library.Prepare(ids, limit.Token);
        var arena = NativeArena.ForLocalWatch(sourceCards, decks);
        Assert.Equal(sourceCards.Cards.Count, arena.CardCount);
        int foreign = library.Catalog.Cards.First(c => !sourceCards.Selected.Contains(c.Id)).Id;
        var invalid = decks[0] with { Main = [foreign, .. decks[0].Main.Skip(1)] };
        Assert.Throws<InvalidDataException>(() => NativeArena.ForLocalWatch(sourceCards, [invalid]));
        var replies = Channel.CreateUnbounded<PlayerReply>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            arena.PlayTagAsync(ids, PartnerMode.Independent, replies.Reader, _ => { }, limit.Token));
        var single = await arena.WatchAsync([ids[0], ids[2]], limit.Token, CheckBoard);
        CheckResult(single, 2);
        bool receivedHands = false;
        var tag = await arena.WatchLocalAsync(ids, frame =>
        {
            CheckBoard(frame.Board);
            receivedHands |= !frame.Seats.IsEmpty;
        }, limit.Token);
        CheckResult(tag, 4);
        Assert.True(receivedHands);
        Assert.NotEqual(single.Session, tag.Session);
    }

    private static void CheckBoard(SpectatorFrame frame)
    {
        foreach (var side in new[] { frame.TeamA, frame.TeamB })
            foreach (var card in side.Monsters.Concat(side.Spells))
                if (card.FaceDown) Assert.True(card.Code == 0 && card.Attack == 0 && card.Defense == 0);
    }

    private void CheckResult(DuelReport report, int seats)
    {
        log.WriteLine($"seats={seats} turns={report.Turns} winner={report.Winner} lp={report.TeamALp}/{report.TeamBLp} " +
            $"summons={report.Summons} chains={report.Chains} attacks={report.Attacks} retries={report.Seats.Sum(s => s.Retries)}");
        Assert.Equal(0, report.SpectatorPrompts);
        Assert.Equal(Enumerable.Range(0, seats), report.Seats.Select(seat => seat.Seat));
        Assert.True(report.Seats.Sum(s => s.Actions) > 0);
        Assert.All(report.Seats, s => Assert.Equal(s.Requests, s.Replies));
    }
}
