using EgoPro.Cards;
using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

public sealed class PartnerGuardTests
{
    private const byte Game = (byte)StocMessage.GameMsg;
    private const byte Response = (byte)CtosMessage.Response;

    [Fact]
    public void OnlyTheSubmitterGetsRetryAndASecondReplyIsIgnored()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var bot = new PartnerGuard(client);
        int received = 0, reviewed = 0, botRetries = 0;
        remote.DataReceived += _ => received++;
        bot.Review += _ => reviewed++;
        bot.DataReceived += packet => { if (packet[1] == (byte)GameMessage.Retry) botRetries++; };
        byte[] decline = [Response, 0, 0, 0, 0];
        byte[] response = [Response, 1, 0, 0, 0];
        byte[] retry = [Game, (byte)GameMessage.Retry];
        remote.BeginReceive();
        bot.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, 0]);
        remote.BeginSend([Game, (byte)GameMessage.SelectEffectYn, 0]);
        bot.BeginSend(decline);
        bot.BeginSend(decline);
        Assert.Equal(1, received);
        remote.BeginSend(retry);
        bot.BeginSend(decline);
        Assert.Equal(2, received);
        Assert.Equal(1, botRetries);
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 0, 2, 0, 0, 0, 8, 1, 0]);
        remote.BeginSend([Game, (byte)GameMessage.SelectEffectYn, 0]);
        bot.BeginSend(response);
        Assert.Equal(1, reviewed);
        Assert.Equal(2, received);
        Assert.True(bot.ClaimAnswer(response));
        Assert.False(bot.ClaimAnswer(response));
        remote.BeginSend(retry);
        Assert.Equal(2, reviewed);
        Assert.Equal(1, botRetries);
        Assert.True(bot.ClaimAnswer(response));
    }

    [Fact]
    public void ChangingAProposalKeepsFollowUpWithPlayerUntilTheChainEnds()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var bot = new PartnerGuard(client);
        List<GameMessage> reviewed = [];
        List<byte[]> sent = [];
        bot.Review += packet => reviewed.Add((GameMessage)packet[1]);
        remote.DataReceived += sent.Add;
        remote.BeginReceive();
        bot.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, 1]);
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 1, 2, 0, 0, 1, 4, 1, 0]);
        byte[] decide = [Game, (byte)GameMessage.SelectIdleCmd, 1];
        byte[] activate = [Response, 5, 0, 0, 0];
        byte[] respond = [Response, 0, 0, 0, 0];
        // 自动处理的选择提示不应污染下一题。
        remote.BeginSend([Game, (byte)GameMessage.Hint, 3, 1, 246, 1, 0, 0]);
        remote.BeginSend([Game, (byte)GameMessage.SelectYesNo, 1, 30, 0, 0, 0]);
        bot.BeginSend([Response, 1, 0, 0, 0]);
        Assert.Single(sent);
        remote.BeginSend(decide);
        bot.BeginSend(activate);
        Assert.True(bot.ClaimAnswer(respond));
        Assert.True(bot.Manual);
        remote.BeginSend([Game, (byte)GameMessage.Hint, 3, 1, 1, 2, 0, 0]);
        remote.BeginSend([Game, (byte)GameMessage.SelectCard, 1]);
        bot.BeginSend(respond);
        Assert.Single(sent);
        Assert.True(bot.ClaimAnswer([Response, 1, 0]));
        Assert.Equal([GameMessage.SelectIdleCmd, GameMessage.Hint, GameMessage.SelectCard], reviewed);
        remote.BeginSend([Game, (byte)GameMessage.ChainEnd]);
        Assert.False(bot.Manual);
        remote.BeginSend(decide);
        bot.BeginSend([Response, 7, 0, 0, 0]);
        Assert.Equal(2, sent.Count);
    }

    [Fact]
    public void GuardProtectsSharedSlotsAcrossTurnHandoffsAndControlChanges()
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var bot = new PartnerGuard(client);
        int sent = 0, reviewed = 0;
        remote.DataReceived += _ => sent++;
        bot.Review += _ => reviewed++;
        remote.BeginReceive();
        bot.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, 1]);
        remote.BeginSend([Game, (byte)GameMessage.Set, 0, 0, 0, 0, 1, 8, 5, 8]);
        remote.BeginSend([Game, (byte)GameMessage.NewTurn, 1]);
        remote.BeginSend([Game, (byte)GameMessage.TagSwap, 1, 35, 0, 0, 5, .. new byte[24]]);
        Check(4, true); // 可能覆盖我方场地
        Check(0, false); // 只有场地卡，场上没有可解放的怪兽
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 1, 8, 5, 8, 1, 16, 0, 1, 0, 0, 0, 0]);
        Check(4, false);
        // 对手怪兽转入我方，随后交换双方怪兽。移除其素材时宿主仍占格。
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 0, 4, 1, 1, 1, 4, 6, 1, 0, 0, 0, 0]);
        Check(0, true);
        remote.BeginSend([Game, (byte)GameMessage.Swap, 0, 0, 0, 0, 1, 4, 6, 1, 0, 0, 0, 0, 0, 4, 2, 1]);
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 1, 132, 6, 0, 0, 16, 0, 1, 0, 0, 0, 0]);
        Check(0, true);
        remote.BeginSend([Game, (byte)GameMessage.Move, 0, 0, 0, 0, 1, 4, 6, 1, 0, 4, 3, 1, 0, 0, 0, 0]);
        Check(0, false);

        void Check(byte command, bool protect)
        {
            int beforeSent = sent, beforeReview = reviewed;
            remote.BeginSend([Game, (byte)GameMessage.SelectIdleCmd, 1]);
            byte[] action = [Response, command, 0, 0, 0];
            bot.BeginSend(action);
            Assert.Equal(beforeReview + (protect ? 1 : 0), reviewed);
            Assert.Equal(beforeSent + (protect ? 0 : 1), sent);
            Assert.Equal(protect, bot.ClaimAnswer(action));
        }
    }

    [Fact]
    public void ReloadReplacesTheRightSideEvenWithMaterialsAndAnActiveChain()
    {
        // 原生 0 侧最后一个怪兽格叠放两张，1 侧只有场地卡。末尾一环。
        byte[] reload = [5, .. new byte[4 + 6], 1, 1, 2, .. new byte[8 + 6],
            .. new byte[4 + 7 + 5], 1, 8, .. new byte[2 + 6], 1, .. new byte[15]];
        var field = new PartnerField();
        field.Observe(GameMessage.Start, [0]);
        field.Observe(GameMessage.Swap, [0, 0, 0, 0, 1, 4, 2, 1, 0, 0, 0, 0, 0, 4, 3, 1]);
        Assert.True(field.HasMonsters);
        field.Observe(GameMessage.Set, [0, 0, 0, 0, 0, 8, 5, 8]);
        field.Observe(GameMessage.ReloadField, reload);
        Assert.True(field.HasMonsters);
        Assert.False(field.HasFieldSpell);
        field.Observe(GameMessage.Start, [1]);
        Assert.False(field.Occupied);
        field.Observe(GameMessage.ReloadField, reload);
        Assert.False(field.HasMonsters);
        Assert.True(field.HasFieldSpell);
        field.Observe(GameMessage.ReloadField, reload.AsSpan(0, reload.Length - 1));
        Assert.True(field.HasMonsters); // 截断时保守拦下，完整重载再恢复
        field.Observe(GameMessage.ReloadField, [5, .. new byte[2 * (4 + 7 + 8 + 6)], 0]);
        Assert.False(field.Occupied);
    }

    [Fact]
    public void QueryUpdatesKeepMaskedSlotsAndNeverPartiallyApplyATruncatedRow()
    {
        var field = new PartnerField();
        field.Observe(GameMessage.Start, [0]);
        field.Observe(GameMessage.UpdateCard, [1, 4, 0, 8, 0, 0, 0, 0, 0, 0, 0]);
        Assert.False(field.Occupied);
        field.Observe(GameMessage.UpdateCard, [0, 4, 0, 8, 0, 0, 0, 0, 0, 0, 0]);
        Assert.True(field.HasMonsters);
        field.Observe(GameMessage.UpdateData, [0, 4, 4, 0, 0, 0, 12, 0, 0, 0]);
        Assert.True(field.HasMonsters);
        byte[] empty = [4, 0, 0, 0];
        field.Observe(GameMessage.UpdateData, [0, 8, .. empty, .. empty, .. empty, .. empty, .. empty,
            8, 0, 0, 0, 0, 0, 0, 0, .. empty, .. empty]);
        field.Observe(GameMessage.UpdateData, [0, 4, .. empty, .. empty, .. empty, .. empty, .. empty, .. empty, .. empty]);
        Assert.False(field.HasMonsters);
        Assert.True(field.HasFieldSpell);
        field.Observe(GameMessage.UpdateCard, [0, 8, 5, .. empty]);
        Assert.False(field.Occupied);
    }

    [Fact]
    public void SafeEffectDoesNotAuthorizePayingWithTheSameMonster()
    {
        var card = new CardData { Id = 90000314, Level = 4, Type = 0x21, KeepsField = true };
        var action = new PlayerChoice(0, "activate", "", card.Id, "Hand", "", "A", 0, "");
        Assert.True(PartnerPolicy.CanProceed(action, card));
        Assert.True(PartnerPolicy.CanProceed(action with { Kind = "summon" }, card));
        Assert.False(PartnerPolicy.CanProceed(action with { Zone = "SpellZone" }, card));
        Assert.False(PartnerPolicy.CanProceed(action with { Kind = "tribute_card", Zone = "MonsterZone" }, card));
        card.Level = 6;
        card.KeepsField = false;
        Assert.False(PartnerPolicy.CanProceed(action, card));
        Assert.False(PartnerPolicy.CanProceed(action with { Kind = "summon" }, card));
    }

    [Fact]
    public void SearchSpellInHandDoesNotAuthorizeSpendingTheSetCopy()
    {
        var card = new CardData { Id = 90000319, Type = 0x2, KeepsField = true };
        var action = new PlayerChoice(0, "activate", "", card.Id, "Hand", "", "A", 0, "");
        Assert.True(PartnerPolicy.CanProceed(action, card));
        Assert.False(PartnerPolicy.CanProceed(action with { Zone = "SpellZone" }, card));
        card.Type = 0x80002;
        Assert.False(PartnerPolicy.CanProceed(action, card));
        card.Type = 0x2;
        card.KeepsField = false;
        Assert.False(PartnerPolicy.CanProceed(action, card));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(132)]
    public void OnlySelectedFriendlyFieldCardsRequireConsent(byte zone)
    {
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var remote = server;
        using var bot = new PartnerGuard(client);
        int received = 0, reviewed = 0;
        remote.DataReceived += _ => received++;
        bot.Review += _ => reviewed++;
        remote.BeginReceive();
        bot.BeginReceive();
        remote.BeginSend([Game, (byte)GameMessage.Start, 1]);
        byte[] ask = [Game, (byte)GameMessage.SelectCard, 1, 1, 1, 1, 2,
            1, 0, 0, 0, 0, zone, 0, 0, 2, 0, 0, 0, 1, zone, 1, 0];
        remote.BeginSend(ask);
        bot.BeginSend([Response, 1, 0]);
        remote.BeginSend(ask);
        bot.BeginSend([Response, 1, 1]);
        Assert.Equal(1, received);
        Assert.Equal(1, reviewed);
    }
}
