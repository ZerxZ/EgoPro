using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol;

namespace EgoPro.Duel.Tests;

public sealed class ProtocolTests
{
    [Theory]
    [InlineData("FaceUpAttack", false, "MonsterZone", true)]
    [InlineData("FaceUpDefence", false, "MonsterZone", true)]
    [InlineData("FaceDownDefence", false, "MonsterZone", false)]
    [InlineData("FaceUpAttack", true, "MonsterZone", false)]
    [InlineData("FaceUpAttack", false, "Hand", false)]
    [InlineData("Unknown", false, "MonsterZone", false)]
    public void OnlyPublicFacesCanRevealIdentityAndStats(string position, bool hidden, string location, bool visible)
    {
        var card = new AgentCardView(0, 90000301, "known", location, 2, position, hidden, 1400, 1000, 4, 0, "private");
        var original = new[] { card };
        var side = new AgentFieldSideView(8000, 35, 1, 4, 0, 0, 0, [card], original, [], [], [], []);
        var projected = PublicBoard.VisibleSide(side);
        original[0] = card with { Code = 90000302 };
        var shown = Assert.Single(projected.Monsters);
        Assert.Equal(1, projected.HandCount);
        Assert.Equal(2, shown.Zone);
        Assert.Equal(!visible, shown.FaceDown);
        Assert.Equal(visible ? (90000301, 1400, 1000) : (0, 0, 0), (shown.Code, shown.Attack, shown.Defense));
        Assert.Equal(position.EndsWith("Defence", StringComparison.Ordinal), shown.Defending);
    }

    [Fact]
    public void OnlyAnAnswerOfTheExpectedKindClosesAQuestion()
    {
        var seat = new SeatMeter(3);
        seat.ObserveRequest([(byte)StocMessage.SelectHand]);
        seat.ObserveAnswer([(byte)CtosMessage.Response]);
        Assert.Equal("Hand", seat.Snapshot().Pending);
        seat.ObserveAnswer([(byte)CtosMessage.HandResult]);
        seat.ObserveRequest([(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd]);
        seat.ObserveAnswer([(byte)CtosMessage.Response]);
        seat.ObserveRequest([(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
        Assert.Equal(new SeatReport(3, 3, 2, 1, 2, "Action"), seat.Snapshot());
        seat.ObserveAnswer([(byte)CtosMessage.Response]);
        seat.ObserveAnswer([(byte)CtosMessage.Response]);
        Assert.False(seat.ReceivedEnd);
        seat.ObserveRequest([(byte)StocMessage.DuelEnd]);
        Assert.True(seat.ReceivedEnd);
        Assert.Equal(new SeatReport(3, 3, 3, 1, 2, "None"), seat.Snapshot());
    }

    [Fact]
    public void SwappingWithAFaceDownCardPreservesItsCoverAndInvalidWinsCannotSettle()
    {
        const byte stoc = (byte)StocMessage.GameMsg;
        const byte field = (byte)CardLocation.MonsterZone;
        const byte down = (byte)CardPosition.FaceDownDefence;
        const byte up = (byte)CardPosition.FaceUpAttack;
        var trace = new SpectatorTrace(false);
        byte[] swap = [stoc, (byte)GameMessage.Swap, 9, 8, 7, 6, 0, field, 0, down, 5, 4, 3, 2, 1, field, 3, up];
        Assert.True(trace.Accept(swap));
        Assert.All(swap[2..6], b => Assert.Equal(0, b));
        Assert.Equal(up, swap[9]);
        Assert.Equal(new byte[] { 5, 4, 3, 2 }, swap[10..14]);
        Assert.Equal(down, swap[17]);
        Assert.False(new SpectatorTrace(false).Accept([stoc, (byte)GameMessage.Win, 255, 1]));
        Assert.True(trace.Accept([stoc, (byte)GameMessage.Win, 0, 1]));
        Assert.False(trace.Accept([stoc, (byte)GameMessage.Win, 1, 1]));
    }

    [Fact]
    public void DrawFramesCannotExposeHiddenCardsToObservers()
    {
        const byte stoc = (byte)StocMessage.GameMsg;
        const byte draw = (byte)GameMessage.Draw;
        Assert.True(SpectatorTrace.DrawIsPublic([stoc, draw, 0, 1, 0, 0, 0, 0]));
        Assert.True(SpectatorTrace.DrawIsPublic([stoc, draw, 0, 1, 1, 0, 0, 128]));
        Assert.False(SpectatorTrace.DrawIsPublic([stoc, draw, 0, 1, 1, 0, 0, 0]));
        Assert.False(SpectatorTrace.DrawIsPublic([stoc, draw, 0, 1]));
    }

    [Theory]
    [InlineData(0x10, false)]
    [InlineData(0x11, false)]
    [InlineData(0x10, true)]
    [InlineData(0x11, true)]
    public void TurnHistoryUsesLobbyIdentityAndActualHandoffs(byte start, bool swapBeforeTurn)
    {
        const byte stoc = (byte)StocMessage.GameMsg;
        var trace = new SpectatorTrace(true);
        Assert.True(trace.Accept([stoc, (byte)GameMessage.Start, start, 5, .. new byte[16]]));
        int[] rotation = start == 0x10 ? [0, 2, 1, 3] : [2, 0, 3, 1];
        Assert.Equal(start == 0x10 ? "A" : "B", trace.Turns.FirstTeam);
        for (int turn = 1; turn <= 8; turn++)
        {
            byte side = (byte)((turn - 1) % 2);
            byte[] swap = [stoc, (byte)GameMessage.TagSwap, side, .. new byte[8]];
            if (turn > 1 && swapBeforeTurn) Assert.True(trace.Accept(swap));
            Assert.True(trace.Accept([stoc, (byte)GameMessage.NewTurn, side]));
            if (turn > 1 && !swapBeforeTurn) Assert.True(trace.Accept(swap));
        }
        for (int turn = 1; turn <= 8; turn++)
        {
            int expected = rotation[(turn - 1) % 4];
            Assert.Equal(expected, trace.Turns.Actor(turn, expected < 2 ? "A" : "B"));
        }
        // 同一回合再次交接时，不能靠回合序号推测。
        Assert.True(trace.Accept([stoc, (byte)GameMessage.TagSwap, 1, .. new byte[8]]));
        Assert.Equal(rotation[3] ^ 1, trace.Turns.Actor(8, rotation[3] < 2 ? "A" : "B"));
    }

    [Fact]
    public void HiddenProgressAndSimultaneousQuestionsUseTheOldestOutstandingSeat()
    {
        var time = new ManualClock();
        var room = new RoomProgress(4, null, time);
        room.Sample(5);
        time.Advance(10);
        room.Seats[0].ObserveRequest([(byte)StocMessage.SelectHand]);
        time.Advance(2);
        room.Seats[2].ObserveRequest([(byte)StocMessage.SelectHand]);
        time.Advance(1);
        var both = room.Sample(5);
        Assert.Equal([0, 2], both.WaitingSeats.ToArray());
        Assert.Equal(TimeSpan.FromSeconds(3), both.WaitTime);
        room.Seats[0].ObserveAnswer([(byte)CtosMessage.HandResult]);
        time.Advance(11);
        room.Seats[2].ObserveAnswer([(byte)CtosMessage.Response]);
        var stalled = room.Sample(6);
        Assert.Equal([2], stalled.WaitingSeats.ToArray());
        Assert.Equal(TimeSpan.FromSeconds(12), stalled.WaitTime);
        room.ResumeAfterInput();
        var resumed = room.Sample(6);
        Assert.Equal([2], resumed.WaitingSeats.ToArray());
        Assert.Equal(TimeSpan.Zero, resumed.WaitTime);
        room.Seats[2].ObserveAnswer([(byte)CtosMessage.HandResult]);
        time.Advance(7);
        room.Seats[3].ObserveRequest([(byte)StocMessage.GameMsg, (byte)GameMessage.SelectIdleCmd]);
        room.Seats[3].ObserveAnswer([(byte)CtosMessage.Response]);
        time.Advance(1);
        var protocol = room.Sample(6);
        Assert.Empty(protocol.WaitingSeats);
        Assert.Equal(TimeSpan.FromSeconds(1), protocol.WaitTime);
    }

    [Fact]
    public void ObserverDropsReplayAndPromptsBeforeTheClientCanAutoReply()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var observer = new ObserverTransport(client, new SpectatorTrace(true));
        using var host = server;
        var received = new List<byte[]>();
        observer.DataReceived += received.Add;
        observer.BeginReceive();
        host.BeginSend([(byte)StocMessage.DuelStart]);
        host.BeginSend([(byte)StocMessage.Replay, 1]);
        host.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.ConfirmCards, 0]);
        host.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.UpdateCard, 0, (byte)CardLocation.Hand]);
        host.BeginSend([(byte)StocMessage.GameMsg, (byte)GameMessage.SortChain, 0]);
        Assert.Equal([(byte)StocMessage.DuelStart], Assert.Single(received));
        Assert.Throws<InvalidOperationException>(() => observer.BeginSend([(byte)CtosMessage.Response]));
        byte[] swap = [(byte)StocMessage.GameMsg, (byte)GameMessage.TagSwap, 0, 30, 1, 0, 1,
            1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 128];
        Assert.True(SpectatorTrace.TagSwapIsPublic(swap));
        var trace = new SpectatorTrace(true);
        Assert.True(trace.Accept([(byte)StocMessage.GameMsg, (byte)GameMessage.Start, 0x10, 5, .. new byte[16]]));
        Assert.True(trace.Accept(swap));
        Assert.All(swap[7..], b => Assert.Equal(0, b));
        swap[11] = 1;
        Assert.False(SpectatorTrace.TagSwapIsPublic(swap));
        Assert.False(SpectatorTrace.TagSwapIsPublic(swap.AsSpan(0, 11)));
    }

}

internal sealed class ManualClock : TimeProvider
{
    private long _seconds;
    public override long TimestampFrequency => 1;
    public override long GetTimestamp() => _seconds;
    public void Advance(long seconds) => _seconds += seconds;
}
