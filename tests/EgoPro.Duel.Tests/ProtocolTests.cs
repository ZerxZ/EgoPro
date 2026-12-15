using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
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
    public void OnlyTheAuthorizedTimelineSeesHandReorderingBeforeTheNextDraw()
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var host = server;
        var trace = new SpectatorTrace(false);
        var hands = new LocalHands(2, false);
        var observer = new ObserverTransport(client, trace, playback: true, hands: hands);
        using var session = new AgentDuelSession("shuffle", Guid.Empty, "test", "local", "", observer,
            () => EmptyNamedCardRepository.Instance, 0x1362, joinAsObserver: true, extendedJoinGame: true);
        var local = new List<LocalWatchFrame>();
        var visible = new List<SpectatorFrame>();
        var projection = new WatchProjection(observer, trace.Turns, visible.Add, local.Add);
        var forwarded = new List<GameMessage>();
        observer.DataReceived += data => forwarded.Add((GameMessage)data[1]);
        byte[] start = [game, (byte)GameMessage.Start, 0, 5, .. new byte[8], 40, 0, 0, 0, 40, 0, 0, 0];
        hands.Observe(0, start);
        start[2] = 0x10;
        host.BeginSend(start);
        hands.Observe(0, [game, (byte)GameMessage.Draw, 0, 2, 11, 0, 0, 0, 22, 0, 0, 0]);
        host.BeginSend([game, (byte)GameMessage.Draw, 0, 2, .. new byte[8]]);
        host.BeginSend([game, (byte)GameMessage.NewTurn, 0]);
        host.BeginSend([game, (byte)GameMessage.NewPhase, (byte)DuelPhase.Draw, 0]);
        hands.Observe(0, [game, (byte)GameMessage.ShuffleHand, 0, 2, 22, 0, 0, 0, 11, 0, 0, 0]);
        host.BeginSend([game, (byte)GameMessage.ShuffleHand, 0, 2, .. new byte[8]]);
        host.BeginSend([game, (byte)GameMessage.UpdateData, 0, (byte)CardLocation.Hand]);
        host.BeginSend([game, (byte)GameMessage.DeckTop, 0, 0, 99, 0, 0, 128]);
        hands.Observe(0, [game, (byte)GameMessage.Draw, 0, 1, 33, 0, 0, 0]);
        host.BeginSend([game, (byte)GameMessage.Draw, 0, 1, .. new byte[4]]);

        for (int i = 0; i < 4; i++)
        {
            var voice = observer.Advance();
            projection.Present(session.GetObservation(AgentObservationDetail.Minimal), voice);
        }
        Assert.Equal([1L, 2L], visible.Select(frame => frame.Sequence));
        Assert.Equal([1L, 1L, 2L], local.Select(frame => frame.Board.Sequence));
        Assert.Single(local[0].Board.Voices);
        Assert.Empty(local[1].Board.Voices);
        Assert.Equal([11, 22], local[0].Seats[0].Hand.ToArray());
        Assert.Equal([22, 11], local[1].Seats[0].Hand.ToArray());
        Assert.Equal([22, 11, 33], local[2].Seats[0].Hand.ToArray());
        Assert.Equal([GameMessage.Start, GameMessage.Draw, GameMessage.NewTurn, GameMessage.NewPhase,
            GameMessage.Draw], forwarded);
    }

    [Fact]
    public void GraveExchangeAfterGoingSecondDoesNotInventExtraDeckCounts()
    {
        const byte game = (byte)StocMessage.GameMsg;
        var piles = new PileKnowledge();
        SpectatorSide side = new(8000, 3, 6, 4, 25, 0, [], []);
        piles.Observe([game, (byte)GameMessage.Start, 0x11, 5, .. new byte[16]]);
        piles.Observe([game, (byte)GameMessage.SwapGraveDeck, 1]);
        Assert.Equal(side with { DeckCount = -1, ExtraCount = -1 }, piles.Project(0, side));
        Assert.Same(side, piles.Project(1, side));
        piles.Observe([game, (byte)GameMessage.SwapGraveDeck, 1]);
        piles.Observe([game, (byte)GameMessage.TagSwap, 1, 35, 0, 0, 0, .. new byte[4]]);
        Assert.Equal(side with { GraveCount = -1 }, piles.Project(0, side));
        piles.Observe([game, (byte)GameMessage.Start, 0x10, 5, .. new byte[16]]);
        Assert.Same(side, piles.Project(0, side));
    }

    [Fact]
    public void SpectatorDisconnectCannotOvertakeQueuedWinAndDuelEnd()
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var observer = new ObserverTransport(client, new SpectatorTrace(false), playback: true);
        using var host = server;
        var session = new YGOClient(observer);
        var received = new List<string>();
        session.PacketReceivedRaw += data => received.Add(data.Span[0] == game
            ? ((GameMessage)data.Span[1]).ToString() : ((StocMessage)data.Span[0]).ToString());
        session.Disconnected += _ => received.Add("closed");

        // 服务端结束时，观察者还没消费上一次抽卡口上。
        host.BeginSend([game, (byte)GameMessage.Start, 0x10, 5, .. new byte[16]]);
        host.BeginSend([game, (byte)GameMessage.NewTurn, 0]);
        Assert.Null(observer.Advance());
        Assert.True(observer.AwaitingPhase);
        host.BeginSend([game, (byte)GameMessage.NewPhase, (byte)DuelPhase.Draw, 0]);
        host.BeginSend([game, (byte)GameMessage.Win, 0, 1]);
        host.BeginSend([(byte)StocMessage.DuelEnd]);
        host.Close();

        Assert.Equal(new SpectatorVoice(0, 1, "draw"), observer.Advance());
        session.Update();
        Assert.False(observer.AwaitingPhase);
        Assert.Equal(["Start", "NewTurn", "NewPhase"], received);
        Assert.Null(observer.Advance());
        session.Update();
        Assert.Equal(["Start", "NewTurn", "NewPhase", "Win", "DuelEnd", "closed"], received);
    }

    [Fact]
    public void EarlySpectatorDisconnectStillReachesTheSessionWithoutInventingAnEnding()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var observer = new ObserverTransport(client, new SpectatorTrace(false), playback: true);
        using var host = server;
        var session = new YGOClient(observer);
        session.PacketReceivedRaw += _ => Assert.Fail("Unexpected room data");
        host.Close();
        Assert.Null(observer.Advance());
        session.Update();
        Assert.False(session.IsConnected);
    }

    [Fact]
    public void SpectatorSpeechWaitsForPublicConfirmationAndRetainsTheOriginalHolder()
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var observer = new ObserverTransport(client, new SpectatorTrace(true), playback: true);
        using var host = server;
        var delivered = new List<GameMessage>();
        observer.DataReceived += data => delivered.Add((GameMessage)data[1]);
        observer.BeginReceive();
        byte[] draw = [game, (byte)GameMessage.NewPhase, (byte)DuelPhase.Draw, 0];
        byte[] Begin(byte controller, byte link) =>
            [game, (byte)GameMessage.Chaining, 1, 2, 3, 4, .. new byte[4], controller, .. new byte[6], link];

        // 两回合在同一次轮询前全部到达。B1 先手，A2 在交给 A1 前响应。
        host.BeginSend([game, (byte)GameMessage.Start, 0x11, 5, .. new byte[16]]);
        host.BeginSend([game, (byte)GameMessage.NewTurn, 0]);
        host.BeginSend(draw);
        host.BeginSend(draw);
        host.BeginSend([game, (byte)GameMessage.Draw, 0, 1, 0, 0, 0, 0]);
        host.BeginSend(Begin(0, 1));
        host.BeginSend([game, (byte)GameMessage.Chained, 1]);
        host.BeginSend(Begin(1, 2));
        host.BeginSend([game, (byte)GameMessage.Chained, 2]);
        host.BeginSend([game, (byte)GameMessage.Chained, 2]);
        host.BeginSend(Begin(0, 3));
        host.BeginSend([game, (byte)GameMessage.ChainEnd]);
        host.BeginSend([game, (byte)GameMessage.Chained, 3]);
        host.BeginSend([game, (byte)GameMessage.NewTurn, 1]);
        host.BeginSend([game, (byte)GameMessage.TagSwap, 1, .. new byte[8]]);
        host.BeginSend(draw);

        Assert.Equal(new SpectatorVoice(2, 1, "draw"), observer.Advance());
        Assert.Equal([GameMessage.Start, GameMessage.NewTurn, GameMessage.NewPhase], delivered);
        Assert.Equal(new SpectatorVoice(2, 1, "activate"), observer.Advance());
        Assert.Equal(new SpectatorVoice(1, 1, "chain"), observer.Advance());
        Assert.Equal(new SpectatorVoice(0, 2, "draw"), observer.Advance());
        Assert.Null(observer.Advance());
        Assert.DoesNotContain(GameMessage.Chaining, delivered);
        Assert.DoesNotContain(GameMessage.Chained, delivered);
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
