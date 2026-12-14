using System.Collections.Concurrent;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Backend.Tests;

/// <summary>使用真实的内存传输、AgentDuelSession 和 STOC / CTOS 帧，测试不依赖外部卡库。</summary>
public sealed class LocalDuelWireTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ObserverAndPlayerSeeTheSameTagOrderBeforeAndAfterSwap(bool selfFirst)
    {
        var tracker = new DuelClientPacketTracker();
        void Send(GameMessage kind, byte side)
        {
            tracker.ProcessPacket([(byte)StocMessage.GameMsg, (byte)kind, side, 0, 0, 0, 0, 0, 0, 0, 0],
                _ => [], (_, _) => "");
        }
        foreach (int type in new[] { 0x10, 0 })
        {
            Send(GameMessage.Start, (byte)(type | (selfFirst ? 0 : 1)));
            int[] sequence = selfFirst ? [0, 2, 1, 3] : [2, 0, 3, 1];
            for (int turn = 1; turn <= 8; turn++)
            {
                byte rawSide = (byte)((turn - 1) % 2);
                bool self = (rawSide == 0) == selfFirst;
                int expected = sequence[(turn - 1) % 4];
                if (turn > 1 && type == 0) Send(GameMessage.TagSwap, rawSide);
                Send(GameMessage.NewTurn, rawSide);
                Assert.Equal(expected, tracker.GetTagSeat(turn, self));
                if (turn > 1 && type != 0) Send(GameMessage.TagSwap, rawSide);
                Assert.Equal(expected, tracker.GetTagSeat(turn, self));
            }
            // 同回合再次交接时，实际换手通知覆盖默认顺序。
            Send(GameMessage.TagSwap, 1);
            Assert.Equal(sequence[3] ^ 1, tracker.GetTagSeat(8, !selfFirst));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SortWaitsForPlayerAndKeepsOriginalKindAcrossRetry(bool chain)
    {
        using var wire = new PlayerWire();
        GameMessage kind = chain ? GameMessage.SortChain : GameMessage.SortCard;
        AgentPendingPrompt prompt = wire.Ask(Frame(kind, count: 3));
        Assert.Equal("sort_card", prompt.PromptType);
        Assert.Equal(3, prompt.MaxSelect);
        Assert.Equal(chain, wire.Tracker.GetLatestSortCard()!.IsChainSort);
        Assert.Empty(wire.Responses);
        int[]? ranks = DuelSortResponse.ToRanks([2, 0, 1], prompt.MaxSelect);
        Assert.NotNull(ranks);
        Assert.True((await wire.Session.SubmitActionAsync(null, ranks, prompt.PromptId, waitSettleMs: 20)).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 1, 2, 0 }, Assert.Single(wire.Responses));

        AgentPendingPrompt retry = wire.Ask([(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
        Assert.Equal(prompt.PromptId, retry.PromptId);
        Assert.Equal(chain, wire.Tracker.GetLatestSortCard()!.IsChainSort);
        Assert.True((await wire.Session.SubmitActionAsync(0, expectedPromptId: retry.PromptId, waitSettleMs: 20)).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 255, 255, 255, 255 }, wire.Responses.Last());
    }

    [Fact]
    public async Task ManualDistributionRetryAndDefaultAllocationUseIndependentReplies()
    {
        using var wire = new PlayerWire();
        AgentPendingPrompt prompt = wire.Ask(Frame(GameMessage.SelectCounter, 3, 300, 127, 301, 80));
        Assert.Equal("select_counter", prompt.PromptType);
        Assert.Equal(0x8001, wire.Tracker.GetLatestSelectCounter()!.CounterType);
        Assert.Null(wire.Submit(prompt, [127, 170, 2]));
        Assert.Null(wire.Submit(prompt, [128, 172, 0]));
        Assert.Null(wire.Submit(prompt, [0, 301, -1]));
        Assert.Null(wire.Submit(prompt, [0, 300]));
        Assert.Null(wire.Submit(prompt, []));
        Assert.Null(wire.Submit(prompt, null, 3));
        Assert.Null(wire.Submit(prompt, null, -1));
        Assert.Empty(wire.Responses);
        Assert.True((await wire.Submit(prompt, [11, 258, 31])!).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 11, 0, 2, 1, 31, 0 }, Assert.Single(wire.Responses));

        AgentPendingPrompt retry = wire.Ask([(byte)StocMessage.GameMsg, (byte)GameMessage.Retry]);
        Assert.True((await wire.Submit(retry, null, 2)!).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 127, 0, 93, 0, 80, 0 }, wire.Responses.Last());
        AgentPendingPrompt next = wire.Ask(Frame(GameMessage.SelectCounter, 3, 300, 127, 301, 80));
        Assert.Null(wire.Submit(prompt, [11, 258, 31]));
        Assert.True((await wire.Submit(next, [0, 300, 0])!).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 0, 0, 44, 1, 0, 0 }, wire.Responses.Last());
        Assert.Equal(3, wire.Responses.Count);
    }

    [Fact]
    public async Task ConcurrentCountersConsumeOneTicketAndNeverOverwriteAnotherSeat()
    {
        using var left = new PlayerWire();
        using var right = new PlayerWire();
        AgentPendingPrompt a = left.Ask(Frame(GameMessage.SelectCounter, 2, 3, 4, 4));
        AgentPendingPrompt b = right.Ask(Frame(GameMessage.SelectCounter, 2, 3, 4, 4));
        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
        {
            var result = i % 2 == 0 ? left.Submit(a, [1, 2]) : right.Submit(b, [2, 1]);
            return result is not null && (await result).Success;
        }));
        Assert.Equal(2, (await Task.WhenAll(tasks)).Count(ok => ok));
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 1, 0, 2, 0 }, Assert.Single(left.Responses));
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 2, 0, 1, 0 }, Assert.Single(right.Responses));
    }

    [Fact]
    public async Task UnsignedCountsStayIntactAndImpossibleOrCancelledSubmissionsDoNotSend()
    {
        using var wire = new PlayerWire();
        AgentPendingPrompt unsigned = wire.Ask(Frame(GameMessage.SelectCounter, 1, 40000, 45000));
        Assert.Equal(45000, Assert.Single(wire.Tracker.GetLatestSelectCounter()!.Cards).MaxCounters);
        Assert.Throws<OperationCanceledException>(() =>
        {
            _ = wire.Submit(unsigned, [40000], ct: new CancellationToken(canceled: true));
        });
        Assert.Empty(wire.Responses);
        Assert.True((await wire.Submit(unsigned, [40000])!).Success);
        Assert.Equal(new byte[] { (byte)CtosMessage.Response, 0x40, 0x9C }, Assert.Single(wire.Responses));
        AgentPendingPrompt empty = wire.Ask(Frame(GameMessage.SelectCounter, 0, 1));
        Assert.Null(wire.Submit(empty, []));
        Assert.Null(wire.Submit(empty, null, 0));
        AgentPendingPrompt impossible = wire.Ask(Frame(GameMessage.SelectCounter, 2, 4, 1, 2));
        Assert.Null(wire.Submit(impossible, null, 0));
        AgentPendingPrompt oversized = wire.Ask(Frame(GameMessage.SelectCounter, 33, 1, new ushort[33]));
        Assert.Null(wire.Submit(oversized, null, 0));
        Assert.Single(wire.Responses);
        Assert.Null(DuelSortResponse.ToRanks(Enumerable.Range(0, 65).ToArray(), 65));
    }

    [Fact]
    public void TruncatedRequestClearsMetadataInsteadOfReusingAnEarlierPrompt()
    {
        var tracker = new DuelClientPacketTracker();
        foreach (GameMessage kind in new[] { GameMessage.SelectCounter, GameMessage.SortChain })
        {
            byte[] frame = Frame(kind, 2, 4, 1, 3);
            tracker.ProcessPacket(frame, _ => [], (_, _) => "");
            tracker.ProcessPacket(frame[..^1], _ => [], (_, _) => "");
            Assert.Null(tracker.GetLatestSelectCounter());
            Assert.Null(tracker.GetLatestSortCard());
        }
    }

    private static byte[] Frame(GameMessage kind, byte count, ushort required = 0, params ushort[] limits)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write((byte)StocMessage.GameMsg);
        writer.Write((byte)kind);
        writer.Write((byte)0);
        if (kind == GameMessage.SelectCounter)
        {
            writer.Write((ushort)0x8001);
            writer.Write(required);
        }
        writer.Write(count);
        for (byte i = 0; i < count; i++)
        {
            writer.Write(90000001 + i);
            writer.Write((byte)(i % 2));
            writer.Write((byte)4);
            writer.Write(i);
            if (kind == GameMessage.SelectCounter) writer.Write(limits[i]);
        }
        return buffer.ToArray();
    }

    private sealed class PlayerWire : IDisposable
    {
        private readonly InMemoryNetworkTransport _server;
        private readonly LocalPlayerDuelTransport _player;
        public readonly AgentDuelSession Session;
        public readonly DuelClientPacketTracker Tracker = new();
        public readonly ConcurrentQueue<byte[]> Responses = new();

        public PlayerWire()
        {
            (var client, _server) = InMemoryNetworkTransport.CreatePair();
            _server.DataReceived += packet =>
            {
                if (packet[0] == (byte)CtosMessage.Response) Responses.Enqueue(packet);
            };
            _server.BeginReceive();
            client.DataReceived += packet => Tracker.ProcessPacket(packet, _ => [], (_, _) => "");
            _player = new LocalPlayerDuelTransport(client);
            Session = new AgentDuelSession(Guid.NewGuid().ToString(), Guid.Empty, "Player", "local", "",
                _player, () => EmptyNamedCardRepository.Instance);
        }

        public AgentPendingPrompt Ask(byte[] packet)
        {
            _server.BeginSend(packet);
            return Assert.IsType<AgentPendingPrompt>(Session.GetPendingPrompt());
        }

        public Task<AgentActionResult>? Submit(AgentPendingPrompt prompt, int[]? amounts, int? start = null,
            CancellationToken ct = default) =>
            _player.TrySubmitCounters(Session, prompt, Tracker.GetLatestSelectCounter(), start, amounts, ct);

        public void Dispose()
        {
            Session.Dispose();
            _player.Dispose();
            _server.Dispose();
        }
    }
}
