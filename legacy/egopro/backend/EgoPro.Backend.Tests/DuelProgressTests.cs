using System.Text.Json;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend.Tests;

public sealed class DuelProgressTests
{
    private sealed class ManualClock : TimeProvider
    {
        private long _now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _now;
        public void Advance(long milliseconds) => _now += milliseconds;
    }

    [Fact]
    public void ConcurrentHandsStayIndependentAndHeartbeatsCannotHideMissingReply()
    {
        var clock = new ManualClock();
        var progress = new DuelProgressTracker("test", "native", true, true, false, clock);
        DuelSeatTransport.ReadRequest(progress, 0, [(byte)StocMessage.SelectHand]);
        DuelSeatTransport.ReadRequest(progress, 2, [(byte)StocMessage.SelectHand]);
        DuelSeatTransport.ReadReply(progress, 0, [(byte)CtosMessage.HandResult, 1]);
        clock.Advance(11_999);
        DuelSeatTransport.ReadRequest(progress, 2, [(byte)StocMessage.TimeLimit]);
        DuelSeatTransport.ReadReply(progress, 2, [(byte)CtosMessage.TimeConfirm]);
        DuelSeatTransport.ReadReply(progress, 2, [(byte)CtosMessage.Response, 1]);
        DuelSeatTransport.ReadReply(progress, 2, [(byte)CtosMessage.UpdateDeck]);
        Assert.False(progress.Snapshot().IsStalled);
        clock.Advance(1);
        var stalled = progress.Snapshot();
        Assert.True(stalled.IsStalled);
        Assert.Equal("windbot", stalled.WaitingFor);
        Assert.Equal(1, stalled.Seats[0].Replies);
        Assert.Equal("Hand", stalled.Seats[2].Pending);
        Assert.Equal(0, stalled.Seats[2].Replies);
        Assert.Equal(12_000, stalled.Seats[2].WaitingMs);
        Assert.Equal(0, stalled.LastReplySlot);
        Assert.Equal(12_000, stalled.LastReplyAgeMs);
        DuelSeatTransport.ReadReply(progress, 2, [(byte)CtosMessage.HandResult, 3]);
        Assert.False(progress.Snapshot().IsStalled);
        Assert.Equal(1, progress.Snapshot().Seats[2].Replies);
        Assert.Equal(0, stalled.Seats[2].Replies);
    }

    [Fact]
    public void ActionBodiesAndTypesAreNeverIncludedInDiagnostics()
    {
        string Sample(GameMessage action, byte privateData)
        {
            var clock = new ManualClock();
            var progress = new DuelProgressTracker("test", "native", true, true, false, clock);
            DuelSeatTransport.ReadRequest(progress, 3, []);
            DuelSeatTransport.ReadRequest(progress, 3, [(byte)StocMessage.GameMsg]);
            DuelSeatTransport.ReadRequest(progress, 3, [(byte)StocMessage.GameMsg, (byte)GameMessage.Waiting]);
            DuelSeatTransport.ReadRequest(progress, 3, [(byte)StocMessage.GameMsg, (byte)action, privateData]);
            var request = progress.Snapshot();
            Assert.Equal("Action", request.Seats[3].Pending);
            DuelSeatTransport.ReadReply(progress, 3, [(byte)CtosMessage.Response, privateData]);
            DuelSeatTransport.ReadRequest(progress, 3, [(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
            var retry = progress.Snapshot();
            Assert.Equal(2, retry.Seats[3].Requests);
            Assert.Equal(1, retry.Seats[3].Retries);
            Assert.Equal(1, retry.Seats[3].Replies);
            return JsonSerializer.Serialize(new[] { request, retry }) + request.Describe() + retry.Describe();
        }
        Assert.Equal(Sample(GameMessage.SelectChain, 0x11), Sample(GameMessage.SelectCard, 0xA3));
    }

    [Fact]
    public void OnlyPlaybackBeforeThisPromptDelaysManualInput()
    {
        var clock = new ManualClock();
        var progress = new DuelProgressTracker("test", "native", false, false, false, clock);
        progress.Observe(AgentSessionState.InDuel, 2);
        progress.Request(0, DuelRequestKind.Action, false);
        Assert.Equal("dispatch", progress.Snapshot().WaitingFor);
        progress.Present(15);
        progress.Present(16);
        Assert.Equal(16, progress.ExposePrompt(7));
        progress.Present(17);
        progress.Acknowledge(14);
        progress.Acknowledge(18);
        Assert.Equal(0, progress.LastAck);
        clock.Advance(12_000);
        Assert.True(progress.Snapshot().IsPlaybackDelayed);
        Assert.False(progress.Snapshot().IsStalled);
        Assert.Equal("presentation", progress.Snapshot().WaitingFor);
        progress.Acknowledge(15);
        Assert.False(progress.Snapshot().IsPlaybackDelayed);
        clock.Advance(12_000);
        progress.Acknowledge(15);
        Assert.True(progress.Snapshot().IsPlaybackDelayed);
        progress.Acknowledge(16);
        clock.Advance(60_000);
        Assert.Equal("local", progress.Snapshot().WaitingFor);
        Assert.False(progress.Snapshot().IsStalled);
        Assert.True(progress.Snapshot().IsPlaybackDelayed);
        progress.Acknowledge(17);
        Assert.False(progress.Snapshot().IsPlaybackDelayed);
        progress.Reply(0, DuelRequestKind.Action);
        Assert.Equal(0, progress.Snapshot().LocalPromptId);
        Assert.Equal("room", progress.Snapshot().WaitingFor);
    }

    [Fact]
    public void SpectatorPlaybackCanLagBehindAnAlreadyCompletedRoom()
    {
        var clock = new ManualClock();
        var progress = new DuelProgressTracker("test", "edo", true, true, false, clock);
        progress.Present(100);
        clock.Advance(10_000);
        progress.Present(101);
        progress.Observe(AgentSessionState.DuelEnded, 12);
        clock.Advance(2_000);
        var sample = progress.Snapshot();
        Assert.Equal("ended", sample.WaitingFor);
        Assert.True(sample.IsPlaybackDelayed);
        Assert.False(sample.IsStalled);
        progress.Acknowledge(101);
        Assert.False(progress.Snapshot().IsPlaybackDelayed);
    }

    [Fact]
    public void PollingDoesNotResetStallClockAndNormalEndSuppressesDisconnectionWarning()
    {
        var clock = new ManualClock();
        var progress = new DuelProgressTracker("test", "edo", false, false, true, clock);
        progress.Observe(AgentSessionState.InDuel, 1);
        progress.Request(1, DuelRequestKind.TurnOrder, false);
        Assert.Equal("dummy", progress.Snapshot().WaitingFor);
        progress.Reply(1, DuelRequestKind.TurnOrder);
        clock.Advance(13_000);
        progress.Observe(AgentSessionState.InDuel, 1);
        Assert.True(progress.Snapshot().IsStalled);
        progress.Observe(AgentSessionState.SideDecking, 1);
        clock.Advance(120_000);
        Assert.False(progress.Snapshot().IsStalled);
        progress.Disconnect(1);
        Assert.Equal("disconnected", progress.Snapshot().WaitingFor);
        progress.Observe(AgentSessionState.DuelEnded, 1);
        clock.Advance(13_000);
        Assert.False(progress.Snapshot().IsStalled);
    }
}
