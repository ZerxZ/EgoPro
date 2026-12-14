using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

public sealed class SpecialPromptTests
{
    private const byte Game = (byte)StocMessage.GameMsg;
    private const byte Response = (byte)CtosMessage.Response;
    private const byte Monster = (byte)CardLocation.MonsterZone;
    private const byte Hand = (byte)CardLocation.Hand;

    [Theory]
    [InlineData(GameMessage.SortChain, "sort_chain")]
    [InlineData(GameMessage.SortCard, "sort_card")]
    public async Task OrderIsExplicitAndEncodedByOriginalPosition(GameMessage opcode, string type)
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)opcode, 0, 3,
            7, 0, 0, 0, 0, Hand, 0, 7, 0, 0, 0, 0, Hand, 1, 8, 0, 0, 0, 1, Hand, 2]);
        Assert.Equal(type, ask.Type);
        Assert.Equal([7, 7, 0], ask.Choices.Take(3).Select(c => c.Code));
        Assert.Equal("keep_order", ask.Choices[^1].Kind);
        Assert.Null(wire.Reply(2, 2, 1));
        Assert.Null(wire.Reply(1, 2));
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(2, 0, 1)!).Success);
        Assert.Equal(new byte[] { Response, 1, 2, 0 }, Assert.Single(wire.Sent));

        var retry = wire.Ask([Game, (byte)GameMessage.Retry]);
        Assert.Equal(type, retry.Type);
        Assert.True((await wire.Reply(retry.Choices[^1].Index)!).Success);
        Assert.Equal(new byte[] { Response, 255, 255, 255, 255 }, wire.Sent[1]);
    }

    [Fact]
    public async Task CountersRespectEachSourceAndNeverSpendAStaleTicket()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)GameMessage.SelectCounter, 0, 1, 128, 44, 1, 3,
            7, 0, 0, 0, 0, Monster, 0, 127, 0, 7, 0, 0, 0, 0, Monster, 1, 45, 1,
            8, 0, 0, 0, 0, Monster, 2, 80, 0]);
        Assert.Equal((0x8001, 300, 300), (ask.CounterType, ask.Min, ask.Max));
        Assert.Equal([127, 301, 80], ask.Choices.Select(c => c.Value));
        Assert.Null(wire.Reply(0, 1, 2));
        Assert.Null(wire.Reply([.. Enumerable.Repeat(0, 128), .. Enumerable.Repeat(1, 172)]));
        int[] picks = [.. Enumerable.Repeat(1, 280), .. Enumerable.Repeat(0, 18), 2, 2];
        Assert.False((await wire.ReplyWithStaleId(picks)).Success);
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(picks)!).Success);
        Assert.Equal(new byte[] { Response, 18, 0, 24, 1, 2, 0 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public async Task DoubleTributeCountsWithoutSelectingTwoCards()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)GameMessage.SelectTribute, 0, 0, 2, 2, 2,
            7, 0, 0, 0, 0, Monster, 0, 2, 8, 0, 0, 0, 0, Monster, 1, 1]);
        Assert.Equal([2, 1], ask.Choices.Select(c => c.Value));
        Assert.False((await wire.Reply(1)!).Success);
        Assert.True((await wire.Reply(0)!).Success);
        Assert.Equal(new byte[] { Response, 1, 0 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public async Task SumUsesFixedAndAlternateValuesWithoutSendingInvalidCombinations()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)GameMessage.SelectSum, 0, 0, 7, 0, 0, 0, 1, 2, 1,
            6, 0, 0, 0, 0, Monster, 0, 3, 0, 0, 0, 2,
            7, 0, 0, 0, 0, Monster, 1, 1, 0, 4, 0, 8, 0, 0, 0, 0, Monster, 2, 2, 0, 0, 0]);
        Assert.Equal(new SumRequirement(true, 7, 3, 3), ask.Sum);
        Assert.Equal((1, 4, 1), (ask.Choices[0].Value, ask.Choices[0].Alternative, ask.Choices[0].Slot));
        Assert.False((await wire.Reply(0, 1)!).Success);
        Assert.True((await wire.Reply(0)!).Success);
        Assert.Equal(new byte[] { Response, 2, 0, 0 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public async Task IncrementalSelectionSeparatesRemovalAndFinishAndHidesPrivateTargets()
    {
        using var wire = new PromptWire();
        byte[] packet = [Game, (byte)GameMessage.SelectUnselect, 0, 1, 0, 1, 2, 1,
            7, 0, 0, 0, 1, (byte)CardLocation.Removed, 2, 0, 1, 8, 0, 0, 0, 0, Monster, 3, 0];
        var ask = wire.Ask(packet);
        Assert.False(ask.Multi);
        Assert.Equal(("B", "Removed", 2, 0, ""), (ask.Choices[0].Side, ask.Choices[0].Zone,
            ask.Choices[0].Slot, ask.Choices[0].Code, ask.Choices[0].Label));
        Assert.Equal(("unselect_card", 3), (ask.Choices[1].Kind, ask.Choices[1].Slot));
        Assert.Null(wire.Reply(0, 1));
        Assert.True((await wire.Reply(1)!).Success);
        Assert.Equal(new byte[] { Response, 1, 1 }, Assert.Single(wire.Sent));
        var next = wire.Ask(packet);
        Assert.True((await wire.Reply(next.Choices.Single(c => c.Kind == "finish").Index)!).Success);
        Assert.Equal(new byte[] { Response, 255, 255, 255, 255 }, wire.Sent[1]);
    }

    [Theory]
    [InlineData("Removed")]
    [InlineData("Grave")]
    public void PublicPilesRejectHiddenAndUnknownCards(string zone)
    {
        var card = new AgentCardView(1, 11, "known", zone, 0, "FaceUpAttack", false, 1, 2, 3, 0, "text");
        var publicCards = PlayerBoard.PublicPile([card, card with { IsHidden = true },
            card with { Position = "FaceDownDefence" }, card with { Position = "Unknown" },
            card with { Location = "Hand" }, card with { Code = 0 }], zone);
        Assert.Equal(11, Assert.Single(publicCards));
    }

    private sealed class PromptWire : IDisposable
    {
        private readonly PlayerBoard _board = new();
        private readonly InMemoryNetworkTransport _host;
        private readonly PlayerConnection _link;
        private readonly AgentDuelSession _session;
        private PlayerPrompt _prompt = null!;
        private long _id;
        public readonly List<byte[]> Sent = [];

        public PromptWire()
        {
            (var client, _host) = InMemoryNetworkTransport.CreatePair();
            _host.DataReceived += data => { if (data[0] == Response) Sent.Add(data); };
            _host.BeginReceive();
            _link = new PlayerConnection(client, _board);
            _session = new AgentDuelSession("test", Guid.Empty, "Human", "local", "", _link,
                () => EmptyNamedCardRepository.Instance, 0x1362, joinAsObserver: false, extendedJoinGame: true);
            _session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false);
        }

        public PlayerPrompt Ask(byte[] packet)
        {
            _host.BeginSend(packet);
            var view = _session.GetObservation(AgentObservationDetail.Full);
            _id = Assert.IsType<AgentPendingPrompt>(view.PendingPrompt).PromptId;
            return _prompt = Assert.IsType<PlayerPrompt>(_board.Capture(view, 1, 1, null).Prompt);
        }

        public Task<AgentActionResult>? Reply(params int[] picks) =>
            _link.Reply(_session, _id, _prompt, picks, CancellationToken.None);

        public Task<AgentActionResult> ReplyWithStaleId(int[] picks) =>
            _link.Reply(_session, _id + 1, _prompt, picks, CancellationToken.None)!;

        public void Dispose()
        {
            _session.Dispose();
            _host.Dispose();
        }
    }
}
