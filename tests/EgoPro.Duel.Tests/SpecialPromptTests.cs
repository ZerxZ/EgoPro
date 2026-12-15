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
    [InlineData(0, false, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    [InlineData(2, true, false)]
    public async Task ChainWindowUsesTimingAndNeverOffersPassForForcedEffects(int special, bool forced, bool free)
    {
        using var wire = new PromptWire();
        var ask = wire.Ask(ChainPacket((byte)special, forced));
        Assert.Equal(free, ask.FreeChainWindow);
        Assert.Equal(!forced, ask.CanCancel);
        Assert.Equal(!forced, ask.Choices.Any(c => c.Kind == "pass_chain"));
        Assert.Equal([1, 3], ask.Choices.Where(c => c.Kind == "chain_activate").Select(c => c.Slot));
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(0)!).Success);
        Assert.Equal(forced ? new byte[] { Response, 0, 0, 0, 0 }
            : new byte[] { Response, 255, 255, 255, 255 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public void UnknownChainLayoutDoesNotAdvertiseAFreeWindow()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([.. ChainPacket(0, false), 0]);
        Assert.Null(ask.FreeChainWindow);
        Assert.Empty(wire.Sent);
    }

    private static byte[] ChainPacket(byte special, bool forced) =>
    [
        Game, (byte)GameMessage.SelectChain, 0, 2, special, 0, 0, 0, 0, 0, 0, 0, 0,
        0, (byte)(forced ? 1 : 0), 7, 0, 0, 0, 0, Monster, 1, 0, 0, 0, 0, 0,
        0, 0, 7, 0, 0, 0, 0, Monster, 3, 0, 0, 0, 0, 0
    ];

    [Fact]
    public void CardSelectionOnlyCarriesTheCurrentRecognizedPurpose()
    {
        var source = new PromptLocations();
        byte[] choice = [Game, (byte)GameMessage.SelectCard, 0, 0, 1, 1, 1, 7, 0, 0, 0, 0, Hand, 0, 0];
        source.Observe([Game, (byte)GameMessage.Hint, 3, 0, 0xfa, 1, 0, 0]); // 506
        source.Observe(choice);
        Assert.Equal("add", source.Purpose);
        source.Observe([Game, (byte)GameMessage.Retry]);
        Assert.Equal("add", source.Purpose);
        source.Observe(choice);
        Assert.Empty(source.Purpose);
        source.Observe([Game, (byte)GameMessage.Hint, 3, 0, 0xff, 0xff, 0xff, 0xff]);
        source.Observe(choice);
        Assert.Empty(source.Purpose);
    }

    [Fact]
    public async Task AttackTargetUsesTheOriginalIndexAndKeepsFaceDownDefendersPrivate()
    {
        using var wire = new PromptWire();
        wire.Observe([Game, (byte)GameMessage.NewPhase, (byte)DuelPhase.BattleStart, 0]);
        wire.Observe([Game, (byte)GameMessage.Hint, 3, 0, 0x25, 2, 0, 0]); // 549
        var ask = wire.Ask([Game, (byte)GameMessage.SelectCard, 0, 2, 1, 1, 2,
            7, 0, 0, 0, 1, Monster, 4, 8, 7, 0, 0, 0, 1, Monster, 1, 8]);
        Assert.Equal("attack", ask.Purpose);
        Assert.True(ask.CanCancel);
        Assert.Equal([4, 1], ask.Choices.Take(2).Select(c => c.Slot));
        Assert.All(ask.Choices.Take(2), c => Assert.Equal(("B", 0, "", ""), (c.Side, c.Code, c.Label, c.Effect)));
        Assert.Equal("cancel", ask.Choices[^1].Kind);
        Assert.False((await wire.ReplyWithStaleId([1])).Success);
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(ask.Choices[^1].Index)!).Success);
        Assert.Equal(new byte[] { Response, 255, 255, 255, 255 }, Assert.Single(wire.Sent));

        var retry = wire.Ask([Game, (byte)GameMessage.Retry]);
        Assert.Equal("attack", retry.Purpose);
        Assert.True((await wire.Reply(retry.Choices.Single(c => c.Slot == 1).Index)!).Success);
        Assert.Equal(new byte[] { Response, 1, 1 }, wire.Sent[1]);
    }

    [Fact]
    public void BattleHintsAreSeatSpecificAndDoNotApplyToOrdinaryEffects()
    {
        var source = new PromptLocations();
        byte[] hint = [Game, (byte)GameMessage.Hint, 3, 1, 0x25, 2, 0, 0];
        byte[] choice = [Game, (byte)GameMessage.SelectCard, 1, 0, 1, 1, 1, 7, 0, 0, 0, 0, Monster, 5, 1];
        source.Observe([Game, (byte)GameMessage.Start, 1]);
        source.Observe([Game, (byte)GameMessage.NewPhase, (byte)DuelPhase.BattleStep, 0]);
        source.Observe([Game, (byte)GameMessage.Hint, 3, 0, 0x25, 2, 0, 0]);
        source.Observe(choice);
        Assert.Empty(source.Purpose);
        source.Observe(hint);
        source.Observe(choice);
        Assert.Equal("attack", source.Purpose);
        source.Observe(choice);
        Assert.Empty(source.Purpose);
        source.Observe(hint);
        source.Observe([.. choice[..^3], Hand, 0, 0]);
        Assert.Empty(source.Purpose);
        source.Observe([Game, (byte)GameMessage.SelectYesNo, 1, 31, 0, 0, 0]);
        Assert.Equal("direct_attack", source.Purpose);
        source.Observe([Game, (byte)GameMessage.SelectEffectYn, 1, 7, 0, 0, 0, 0, Monster, 3, 1, 31, 0, 0, 0]);
        Assert.Equal("direct_attack", source.Purpose);
        source.Observe([Game, (byte)GameMessage.SelectYesNo, 1, 30, 0, 0, 0]);
        Assert.Equal("attack_replay", source.Purpose);
        source.Observe([Game, (byte)GameMessage.SelectYesNo, 1, 31, 0, 0, 1]);
        Assert.Empty(source.Purpose);
        source.Observe([Game, (byte)GameMessage.NewTurn, 0]);
        source.Observe([Game, (byte)GameMessage.SelectYesNo, 1, 31, 0, 0, 0]);
        Assert.Empty(source.Purpose);
    }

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
        Assert.Equal(new MaterialValue(3), Assert.Single(ask.Sum!.Fixed));
        Assert.Equal((true, 7, 3, 3), (ask.Sum.Exact, ask.Sum.Target, ask.Sum.FixedMin, ask.Sum.FixedMax));
        Assert.Equal((1, 4, 1), (ask.Choices[0].Value, ask.Choices[0].Alternative, ask.Choices[0].Slot));
        Assert.Equal<int>([0], ask.AnalyzeSum([]).Selectable);
        Assert.Equal<int>([4, 7], ask.AnalyzeSum([0]).Totals);
        Assert.False(ask.AnalyzeSum([1]).HasCompletion);
        Assert.Null(wire.Reply(0, 1));
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(0)!).Success);
        Assert.Equal(new byte[] { Response, 2, 0, 0 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public async Task LockedAlternateCanSatisfyTheTargetWithoutAnOptionalPick()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)GameMessage.SelectSum, 0, 0, 6, 0, 0, 0, 0, 1, 1,
            6, 0, 0, 0, 0, Monster, 0, 6, 0, 2, 0, 1,
            7, 0, 0, 0, 0, Monster, 1, 4, 0, 0, 0]);
        var state = ask.AnalyzeSum([]);
        Assert.True(state.CanSubmit);
        Assert.Equal<int>([2, 6], state.Totals);
        Assert.Equal<int>([0], state.Selectable);
        Assert.True((await wire.Reply()!).Success);
        Assert.Equal(new byte[] { Response, 1, 0 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public async Task AtLeastUsesTheCoreLowerAndUpperBoundsAndRejectsRedundantCards()
    {
        using var wire = new PromptWire();
        var ask = wire.Ask([Game, (byte)GameMessage.SelectSum, 1, 0, 8, 0, 0, 0, 0, 0, 1,
            6, 0, 0, 0, 0, Monster, 0, 2, 0, 9, 0, 2,
            7, 0, 0, 0, 0, Monster, 1, 6, 0, 0, 0, 8, 0, 0, 0, 0, Monster, 2, 1, 0, 0, 0]);
        // 2+1 不够，9+1 又可移去 1。传统核心按上下界接收这组双值，不能按单条取值组合误拦。
        Assert.True(ask.AnalyzeSum([1]).CanSubmit);
        Assert.Empty(ask.AnalyzeSum([0]).Selectable);
        Assert.Null(wire.Reply(0, 1));
        Assert.Empty(wire.Sent);
        Assert.True((await wire.Reply(1)!).Success);
        Assert.Equal(new byte[] { Response, 2, 0, 1 }, Assert.Single(wire.Sent));
    }

    [Fact]
    public void LargeDualValuesKeepAccurateConfirmationEvenWhenDisplayedSumsAreAbbreviated()
    {
        int[] deltas = [1, 2, 4, 8, 16, 64];
        int[] all = [0, 1, 2, 3, 4, 5];
        var ask = new PlayerPrompt(1, "select_sum", false, 1, 6, true,
            [.. deltas.Select((d, i) => new PlayerChoice(i, "sum_card", "", 0, "", "", "", i, "", 1, 1 + d))],
            Sum: new SumRequirement(true, 71, []));
        var state = ask.AnalyzeSum(all);
        Assert.True(state.TotalsTruncated);
        Assert.True(state.CanSubmit);
        Assert.Equal<int>([6, 71, 101], state.Totals);
        var gap = ask with { Sum = new SumRequirement(true, 49, []) };
        Assert.False(gap.AnalyzeSum(all).CanSubmit);
        Assert.False(ask.AnalyzeSum([1, 1]).CanSubmit);
        Assert.False(ask.AnalyzeSum([8]).CanSubmit);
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

        public void Observe(byte[] packet) => _host.BeginSend(packet);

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
