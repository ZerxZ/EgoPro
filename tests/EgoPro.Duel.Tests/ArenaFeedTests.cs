using EgoPro.Content;
using EgoPro.Duel.Protocol;
using EgoPro.Game;
using EgoPro.Lobby;
using System.Collections.Immutable;
using Xunit;

namespace EgoPro.Duel.Tests;

// 与其他原生测试同一测试类，避免外部进程级的脚本注册与后台房间争用。
public sealed partial class NativeArenaTests
{
    [Fact]
    public async Task StopDiscardsFramesAndNextMatchOnlyReadsItsOwnSession()
    {
        using var feed = CreateFeed();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(110));
        feed.Start(Lineup("astral_mecha", "astral_mecha", "lyra_magica", "chrono_dragon"), open: true);
        var first = await Next();
        Assert.NotNull(first.Frame);
        Assert.Null(first.Report);
        Assert.Equal(4, feed.Hands.Length);
        feed.Stop();
        Assert.Empty(feed.Hands);
        Assert.Empty(feed.Recipes);
        Assert.Null(feed.Read());
        Assert.Null(feed.Status);
        var selected = Lineup("chrono_dragon", "astral_mecha");
        feed.Start(selected);
        SpectatorFrame? previous = null;
        while (true)
        {
            var update = await Next();
            Assert.Empty(feed.Hands);
            Assert.Empty(feed.Recipes);
            var snapshot = update.Frame;
            var result = update.Report;
            if (snapshot != null)
            {
                Assert.Null(result);
                Assert.NotEqual(first.Frame.Session, snapshot.Session);
                if (previous != null)
                {
                    Assert.Equal(previous.Session, snapshot.Session);
                    Assert.True(previous.Sequence < snapshot.Sequence);
                }
                previous = snapshot;
                continue;
            }
            Assert.NotNull(previous);
            Assert.NotNull(result);
            Assert.Equal(2, result.Seats.Count);
            Assert.Equal(previous.Session, result.Session);
            Assert.Equal(previous.Turn, result.Turns);
            Assert.Equal(selected, update.Seats);
            Assert.Null(feed.Read());
            break;
        }

        async Task<ArenaUpdate> Next()
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (feed.Read() is { } next)
                {
                    Assert.Null(next.Fault);
                    return next;
                }
                await Task.Delay(10, timeout.Token);
            }
        }
    }

    [Fact]
    public async Task InvalidCatalogProducesOnlyALocalizableErrorAndDisposeRejectsRestart()
    {
        using var feed = new ArenaFeed(new Dictionary<string, string>(), []);
        Assert.Null(feed.Read());
        var selected = Lineup("unknown", "unknown");
        feed.Start(selected);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            if (feed.Read() is { } update)
            {
                Assert.Null(update.Frame);
                Assert.Null(update.Report);
                Assert.Equal("error.arena_protocol", update.Fault?.Key);
                Assert.Null(update.Fault?.Last);
                break;
            }
            await Task.Delay(5, timeout.Token);
        }
        feed.Dispose();
        Assert.Null(feed.Read());
        Assert.Throws<ObjectDisposedException>(() => feed.Start(selected));
    }

    [Fact]
    public void InterruptedPlayerKeepsPublicCardsButLosesSetIdentitiesAndPrivateChoices()
    {
        SpectatorCard set = new(0, 90000101, 1600, 800, true, true);
        SpectatorCard visible = new(1, 90000102, 2400, 1600, false, false);
        SpectatorSide side = new(16000, 4, 33, 3, 0, 0, [set, visible], [set]);
        var board = new SpectatorFrame("current", 9, 3, "Main1", "A", side, side, 1, "A")
            { Voices = [new(1, 3, "draw")] };
        var frame = new PlayerFrame(board, [set.Code], null, "private", [], [], [set.Code], [], [], [])
        {
            LocalSeat = 1, OpponentSeat = 2, Proposal = [3], Partner = new(1, [set.Code], 33, true)
        };
        var fault = PlayerFault.Capture(new DuelDisconnectedException(), frame);
        Assert.Equal(("error.arena_disconnected", 1, 2), (fault.Key, fault.LocalSeat, fault.OpponentSeat));
        Assert.NotNull(fault.Last);
        Assert.Empty(fault.Last.Voices);
        foreach (var team in new[] { fault.Last.TeamA, fault.Last.TeamB })
        {
            Assert.Equal(visible, team.Monsters[1]);
            Assert.Equal(4, team.HandCount);
            Assert.Equal(new SpectatorCard(0, 0, 0, 0, true, true), team.Monsters[0]);
            Assert.Equal(team.Monsters[0], Assert.Single(team.Spells));
        }
        Assert.Null(PlayerFault.Capture(new IOException("private"), frame with { Board = board with { Turn = 0 } }).Last);
    }

    [Fact]
    public void SuspensionExcludesOnlySystemDowntimeAndFailureRevokesPrivatePlayback()
    {
        var source = new ManualClock();
        var clock = new MatchClock(source);
        var playback = new ArenaPlayback(Lineup("mirror", "mirror"), clock);
        var room = new RoomProgress(2, playback.Progress, clock);
        room.Seats[1].ObserveRequest([(byte)YGOProSharp.Protocol.Enums.StocMessage.SelectHand]);
        room.Sample();
        source.Advance(3);
        clock.Suspended = true;
        source.Advance(180);
        clock.Suspended = true;
        Assert.False(playback.TryExpire());
        Assert.Equal(3, playback.Status.Seconds);
        clock.Suspended = false;
        source.Advance(2);
        clock.Suspended = false;
        var progress = room.Sample();
        Assert.Equal(TimeSpan.FromSeconds(5), progress.WaitTime);
        Assert.Equal([1], progress.WaitingSeats.ToArray());
        Assert.Equal(5, playback.Status.Seconds);

        SpectatorSide side = new(8000, 1, 39, 0, 0, 0, [], []);
        SpectatorFrame board = new(room.Session, 1, 1, "Draw", "A", side, side, 0, "A");
        playback.PublishLocal(new(board, [new SeatCards(1, [90000001], 39, true)]));
        source.Advance(15);
        Assert.True(playback.TryExpire());
        Assert.True(playback.Interrupted);
        var failure = playback.Read()!;
        Assert.Equal(board, failure.Fault!.Last);
        Assert.True(failure.Hands.IsDefaultOrEmpty);
        Assert.Null(failure.Report);
        Assert.Null(playback.Read());
    }

    [Fact]
    public void LostRoomHeartbeatPreemptsPausedFramesWithoutBlamingAStaleSeat()
    {
        var clock = new ManualClock();
        var playback = new ArenaPlayback(Lineup("mirror", "mirror"), clock);
        SpectatorSide side = new(8000, 5, 35, 0, 0, 0, [], []);
        SpectatorFrame board = new("room", 1, 1, "Main1", "A", side, side, 0, "A");
        playback.Publish(board);
        clock.Advance(10);
        playback.Progress(new("room", 2, [1], TimeSpan.FromSeconds(1)));
        clock.Advance(6);
        Assert.False(playback.TryExpire());
        Assert.Equal(7, playback.Status.Seconds);
        clock.Advance(9);
        Assert.True(playback.TryExpire());
        Assert.False(playback.TryExpire());
        playback.Publish(board with { Sequence = 2 });
        playback.Fail(new SpectatorBotException(1));
        var fault = playback.Read()!.Fault!;
        Assert.Equal("error.arena_protocol_timeout", fault.Key);
        Assert.Equal(15, fault.Seconds);
        Assert.Empty(fault.Waiting);
        Assert.Equal(board, fault.Last);
        Assert.Null(playback.Read());
    }

    [Fact]
    public void PlaybackAndSeatWaitAreIndependentAndFailureKeepsOnlyLastPublicBoard()
    {
        var playback = new ArenaPlayback(Lineup("mirror", "mirror"));
        SpectatorSide side = new(8000, 5, 35, 0, 0, 0, [], []);
        SpectatorFrame first = new("room", 1, 1, "Main1", "A", side, side, 0, "A");
        var waiting = new SpectatorProgress("room", 9, [1], TimeSpan.FromSeconds(3));
        playback.Publish(first);
        playback.Progress(waiting);
        Assert.Equal("playback", playback.Status.State);
        Assert.Equal([1], playback.Status.Waiting.ToArray());
        Assert.Equal(3, playback.Status.Seconds);
        Assert.Equal(first, playback.Read()?.Frame);
        Assert.Equal("ai", playback.Status.State);
        Assert.Equal([1], playback.Status.Waiting.ToArray());
        Assert.Equal(3, playback.Status.Seconds);
        Assert.Null(playback.Read());
        playback.Progress(waiting with { WaitingSeats = [] });
        Assert.Equal("protocol", playback.Status.State);

        var last = first with { Sequence = ArenaPlayback.Capacity + 2 };
        for (int i = 2; i <= last.Sequence; i++) playback.Publish(first with { Sequence = i });
        Assert.Equal(ArenaPlayback.Capacity, playback.Status.Buffered);
        Assert.Equal(3, playback.Read()?.Frame?.Sequence);
        playback.Fail(new SpectatorTimeoutException(waiting, "private-data", 1));
        Assert.Equal("fault", playback.Status.State);
        var update = playback.Read()!;
        Assert.Equal("error.arena_ai_timeout", update.Fault!.Key);
        Assert.Equal(last, update.Fault.Last);
        Assert.Equal([1], update.Fault.Waiting.ToArray());
        Assert.Null(update.Report);
        Assert.Null(playback.Read());
    }

    private static ImmutableArray<ArenaSeat> Lineup(params string[] decks) =>
        [.. decks.Select((id, i) => new ArenaSeat(i, new ArenaDuelist($"ai{i}", $"AI {i}", ""), id, id))];

    private static ArenaFeed CreateFeed()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "starcity");
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText);
        return new ArenaFeed(files, DeckReader.Read(files));
    }
}
