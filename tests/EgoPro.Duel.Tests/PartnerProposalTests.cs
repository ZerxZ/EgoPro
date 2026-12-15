using EgoPro.Cards;
using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

public sealed class PartnerProposalTests
{
    private const byte Game = (byte)StocMessage.GameMsg, Response = (byte)CtosMessage.Response;
    private static PlayerChoice Friendly(int index, string kind = "card", int weight = 1) =>
        new(index, kind, "", 90000301, "MonsterZone", "", "A", index, "", weight);

    [Theory]
    [InlineData(0, GameMessage.SelectCard)]
    [InlineData(1, GameMessage.SelectCard)]
    [InlineData(0, GameMessage.SelectTribute)]
    [InlineData(1, GameMessage.SelectTribute)]
    public void OnlyTheCurrentlyControlledMonsterCanBeApprovedAfterASwap(byte self, GameMessage message)
    {
        byte other = (byte)(1 - self);
        bool tribute = message == GameMessage.SelectTribute;
        string kind = tribute ? "tribute_card" : "card";
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var guard = new PartnerGuard(client);
        var locations = new PromptLocations();
        int reviewed = 0, sent = 0;
        guard.DataReceived += locations.Observe;
        guard.Review += packet => { reviewed++; locations.Observe(packet); };
        remote.DataReceived += _ => sent++;
        remote.BeginReceive();
        guard.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, self]);
        // 两侧各一只怪兽，均在中央列。Swap 带交换前位置，询问带交换后位置。
        remote.BeginSend([Game, (byte)GameMessage.Swap,
            7, 0, 0, 0, self, 4, 2, 1, 9, 0, 0, 0, other, 4, 2, 1]);
        byte[] ask = [Game, (byte)message, self, 0, 1, 1, 2,
            7, 0, 0, 0, other, 4, 2, 1, 9, 0, 0, 0, self, 4, 2, 1];
        remote.BeginSend(ask);
        byte[] lost = [Response, 1, 0];
        guard.BeginSend(lost);
        // 失去控制的 7 号不能再按我方场卡同意。解放仍须手选。
        Assert.Equal(tribute ? 1 : 0, reviewed);
        Assert.Equal(tribute ? 0 : 1, sent);
        var prompt = Project();
        Assert.Equal("B", prompt.Choices[0].Side);
        Assert.Empty(guard.Propose(prompt));
        Assert.Equal(tribute, guard.ClaimAnswer(lost));

        remote.BeginSend(ask);
        byte[] acquired = [Response, 1, 1];
        guard.BeginSend(acquired);
        Assert.Equal(tribute ? 2 : 1, reviewed);
        Assert.Equal(tribute ? 0 : 1, sent);
        prompt = Project();
        Assert.Equal(("A", 2, 9), (prompt.Choices[1].Side, prompt.Choices[1].Slot, prompt.Choices[1].Code));
        Assert.Equal<int>([1], guard.Propose(prompt));
        Assert.False(PartnerPolicy.CanProceed(prompt.Choices[1], new CardData { Id = 9, Type = 0x21, KeepsField = true }));
        Assert.True(guard.ClaimAnswer(acquired));

        PlayerPrompt Project() => PlayerQuestions.Project(new AgentPendingPrompt(1,
            tribute ? "select_tribute" : "select_card", "", false, 1, 1, false, "",
            [new(0, kind, "", 7), new(1, kind, "", 9)]), locations.Message, 1, choice =>
            {
                var (side, zone, slot, position) = locations.Resolve(choice, 2);
                return new PlayerChoice(choice.ActionIndex, kind, "", choice.CardCode!.Value, zone, "", side, slot, position);
            });
    }

    [Fact]
    public void SameNameCardsRequireTheWholeOrderedProposalAndOneReply()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var guard = new PartnerGuard(client);
        int delivered = 0;
        guard.Review += _ => delivered++;
        remote.BeginReceive();
        guard.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, 1]);
        remote.BeginSend([Game, (byte)GameMessage.SelectCard, 1, 0, 2, 2, 2,
            1, 0, 0, 0, 1, 4, 0, 1, 1, 0, 0, 0, 1, 4, 1, 1]);
        byte[] response = [Response, 2, 1, 0];
        guard.BeginSend(response);
        Assert.Equal(1, delivered);
        var prompt = new PlayerPrompt(7, "select_card", false, 2, 2, true, [Friendly(0), Friendly(1)]);
        Assert.Equal<int>([1, 0], guard.Propose(prompt));
        Assert.Empty(guard.Propose(prompt with { Choices = [Friendly(0), Friendly(1) with { Code = 0 }] }));
        Assert.Empty(guard.Propose(prompt with { Choices = [Friendly(0), Friendly(1) with { Side = "B" }] }));
        Assert.Empty(guard.Propose(prompt with { Choices = [Friendly(0), Friendly(1) with { Slot = 0 }] }));
        Assert.True(guard.ClaimAnswer(response));
        Assert.False(guard.Manual);
        Assert.Empty(guard.Propose(prompt));
        Assert.False(guard.ClaimAnswer(response));
    }

    [Fact]
    public void FixedTunerIsNotAnOptionalPickAndAWeightedTributeMayCountTwice()
    {
        var prompt = new PlayerPrompt(4, "select_sum", false, 1, 1, true,
            [Friendly(0, "sum_card", 3), Friendly(1, "sum_card", 4)], Sum: new(true, 7, [new(3)]));
        Assert.Equal<int>([1], PartnerSelection.Resolve(GameMessage.SelectSum, prompt, [2, 0, 1]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectSum, prompt, [2, 0, 0]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectSum, prompt, [2, 1, 1]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectSum, prompt, [2, 0]));
        var tribute = new PlayerPrompt(5, "select_tribute", true, 2, 2, true,
            [Friendly(0, "tribute_card"), Friendly(1, "tribute_card", 2)]);
        Assert.Equal<int>([1], PartnerSelection.Resolve(GameMessage.SelectTribute, tribute, [1, 1]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectTribute, tribute, [1, 0]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectTribute, tribute, [2, 0, 0]));
        Assert.Empty(PartnerSelection.Resolve(GameMessage.SelectTribute, tribute, [1, 2]));
    }

    [Fact]
    public void EmptyBoardDoesNotAuthorizePayingSharedLp()
    {
        Assert.True(PartnerGuard.RequiresReview(GameMessage.SelectIdleCmd, 5, false));
        Assert.True(PartnerGuard.RequiresReview(GameMessage.SelectBattleCmd, 0, false));
        Assert.True(PartnerGuard.RequiresReview(GameMessage.SelectEffectYn, 1, false));
        Assert.True(PartnerGuard.RequiresReview(GameMessage.SelectYesNo, 1, false));
        Assert.True(PartnerGuard.RequiresReview(GameMessage.SelectChain, 0, false));
        Assert.False(PartnerGuard.RequiresReview(GameMessage.SelectChain, -1, false));
        var card = new CardData { Id = 90000339, Type = 2, KeepsField = true, ActivationLpCost = 800 };
        var action = Friendly(0, "activate") with { Code = card.Id, Zone = "Hand" };
        Assert.False(PartnerPolicy.CanProceed(action, card));
        card.ActivationLpCost = 0;
        Assert.True(PartnerPolicy.CanProceed(action, card));
        card.ActivationLpHalf = true;
        Assert.False(PartnerPolicy.CanProceed(action, card));
        var estimate = Assert.IsType<PartnerLpPreview>(PartnerPolicy.Estimate(action, card, 6601));
        Assert.Equal((3300, 3301), (estimate.Amount, estimate.After));
        Assert.Null(PartnerPolicy.Estimate(action with { Kind = "card" }, card, 6601));
        Assert.Null(PartnerPolicy.Estimate(action with { Side = "B" }, card, 6601));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IdleAndBattleUseTheCardControllerEvenInTheSameColumn(byte self)
    {
        byte other = (byte)(1 - self);
        var locations = new PromptLocations();
        locations.Observe([Game, (byte)GameMessage.Start, self]);
        locations.Observe([Game, (byte)GameMessage.SelectIdleCmd, self, 1, 1, 0, 0, 0, self, 2, 0,
            0, 0, 0, 0, 1, 2, 0, 0, 0, other, 4, 2, 0, 0, 0, 0, 1, 1, 0]);
        Assert.Equal(("B", "MonsterZone", 2, ""), locations.Resolve(new AgentLegalActionChoice(1,"activate",""), 4));
        locations.Observe([Game, (byte)GameMessage.SelectBattleCmd, self, 1,
            2, 0, 0, 0, other, 4, 2, 0, 0, 0, 0, 1, 3, 0, 0, 0, self, 4, 2, 1, 1, 1]);
        Assert.Equal(("B", "MonsterZone", 2, ""), locations.Resolve(new AgentLegalActionChoice(0,"activate",""), 4));
        Assert.Equal(("A", "MonsterZone", 2, ""), locations.Resolve(new AgentLegalActionChoice(1,"attack",""), 4));
        Assert.Equal(("", "", -1, ""), locations.Resolve(new AgentLegalActionChoice(2,"to_m2",""), 4));
    }
}
