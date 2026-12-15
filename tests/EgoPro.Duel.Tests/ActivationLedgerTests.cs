using System.Buffers.Binary;
using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

public sealed class ActivationLedgerTests
{
    private const byte Message = (byte)StocMessage.GameMsg;
    private const int Code = 90000305;

    [Fact]
    public void OnlyConfirmedLinksMarkTheCorrespondingSideAndEffectUntilNextTurn()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 1]);
        ledger.Observe(Begin(1, 0, 1));
        ledger.Observe([Message, (byte)GameMessage.Chained, 2]);
        Assert.Empty(ledger.Snapshot());
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        Assert.Equal(new EffectActivation("A", Code, 0), Assert.Single(ledger.Snapshot()));

        ledger.Observe(Begin(0, 0, 2));
        ledger.Observe([Message, (byte)GameMessage.Chained, 2]);
        ledger.Observe(Begin(1, 1, 3));
        ledger.Observe([Message, (byte)GameMessage.Chained, 3]);
        ledger.Observe([Message, (byte)GameMessage.ChainEnd]);
        var marks = ledger.Snapshot();
        Assert.Equal(3, marks.Length);
        Assert.Contains(new EffectActivation("B", Code, 0), marks);
        Assert.Contains(new EffectActivation("A", Code, 1), marks);
        ledger.Observe([Message, (byte)GameMessage.NewTurn, 0]);
        Assert.Empty(ledger.Snapshot());
    }

    [Fact]
    public void AbandonedOrUnrelatedDescriptionsCannotMarkAFutureLink()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 0]);
        ledger.Observe(Begin(0, 1, 1));
        ledger.Observe([Message, (byte)GameMessage.ChainEnd]);
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        var unrelated = Begin(0, 1, 2);
        BinaryPrimitives.WriteUInt32LittleEndian(unrelated.AsSpan(13), 42);
        EffectActivation? announced = null;
        ledger.Confirmed += (_, effect) => announced = effect;
        ledger.Observe(unrelated);
        Assert.Null(announced);
        ledger.Observe([Message, (byte)GameMessage.Chained, 2]);
        Assert.Equal(new EffectActivation("A", Code, -1), announced);
        Assert.Empty(ledger.Snapshot());
    }

    [Fact]
    public void RepeatedActivationsKeepTheirHistoryWithoutMarkingAnotherCopyOrAReplacement()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 0]);
        foreach (byte slot in new byte[] { 0, 0, 1 })
        {
            ledger.Observe(Begin(0, 0, 1, CardLocation.MonsterZone, slot));
            ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
            ledger.Observe([Message, (byte)GameMessage.ChainEnd]);
        }
        var (log, cards) = ledger.Capture();
        Assert.Equal(3, log.Length);
        Assert.Equal(2, cards.Length);
        Assert.True(log[0].Instance > 0);
        Assert.Equal(log[0].Instance, log[1].Instance);
        Assert.NotEqual(log[0].Instance, log[2].Instance);

        Move(ledger, 0, CardLocation.Hand, 0, CardLocation.MonsterZone, 0);
        Assert.Equal(new CardIdentity("A", "MonsterZone", 1, Code, log[2].Instance),
            Assert.Single(ledger.Capture().Instances));
        ledger.Observe(Begin(0, 0, 1, CardLocation.MonsterZone));
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        Assert.NotEqual(log[0].Instance, ledger.Snapshot()[3].Instance);
        ledger.Observe([Message, (byte)GameMessage.NewTurn, 1]);
        Assert.Empty(ledger.Capture().Instances);
    }

    [Fact]
    public void CostCanMoveTheAnnouncedCardBeforeConfirmationAndPileSlotsStayCompact()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 1]);
        ledger.Observe(Begin(1, 0, 1, CardLocation.Hand, 2));
        Move(ledger, 1, CardLocation.Hand, 0, CardLocation.Deck, 0, code: 0);
        Move(ledger, 1, CardLocation.Hand, 1, CardLocation.Grave, 2);
        Assert.Empty(ledger.Capture().Instances);
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        Move(ledger, 1, CardLocation.Grave, 0, CardLocation.Removed, 0);
        var (log, cards) = ledger.Capture();
        var activation = Assert.Single(log);
        Assert.True(activation.Instance > 0);
        Assert.Equal(new CardIdentity("A", "Grave", 1, Code, activation.Instance), Assert.Single(cards));
        ledger.Observe([Message, (byte)GameMessage.SwapGraveDeck, 1]);
        Assert.Empty(ledger.Capture().Instances);
        Assert.Single(ledger.Snapshot());
    }

    [Fact]
    public void TriggeringPlayerIsIndependentOfCurrentControllerAndSwappingSidesPreservesIdentity()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 1]);
        ledger.Observe(Begin(1, 1, 1, CardLocation.MonsterZone, 3, current: 0));
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        var (log, cards) = ledger.Capture();
        var activation = Assert.Single(log);
        Assert.Equal("A", activation.Side);
        Assert.Equal(new CardIdentity("B", "MonsterZone", 3, Code, activation.Instance), Assert.Single(cards));
        ledger.Observe([Message, (byte)GameMessage.Swap,
            .. Card(0, CardLocation.MonsterZone, 3), .. Card(1, CardLocation.MonsterZone, 2)]);
        Assert.Equal(new CardIdentity("A", "MonsterZone", 2, Code, activation.Instance),
            Assert.Single(ledger.Capture().Instances));
        ledger.Observe([Message, (byte)GameMessage.PosChange,
            .. Card(1, CardLocation.MonsterZone, 2), (byte)CardPosition.FaceDownDefence]);
        Assert.Empty(ledger.Capture().Instances);
    }

    [Fact]
    public void MixedSwapsKeepOnlyTheFaceUpInstanceEvenWhenBothCopiesHaveTheSameCode()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 0]);
        ledger.Observe(Begin(0, 0, 1, CardLocation.MonsterZone, 2));
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        ledger.Observe(Begin(1, 1, 2, CardLocation.MonsterZone, 3));
        ledger.Observe([Message, (byte)GameMessage.Chained, 2]);
        var (log, before) = ledger.Capture();
        Assert.Equal(2, before.Length);
        Assert.NotEqual(log[0].Instance, log[1].Instance);

        var left = Card(0, CardLocation.MonsterZone, 2);
        var right = Card(1, CardLocation.MonsterZone, 3);
        left[7] = (byte)CardPosition.FaceDownDefence;
        ledger.Observe([Message, (byte)GameMessage.Swap, .. left, .. right]);
        Assert.Equal(new CardIdentity("A", "MonsterZone", 2, Code, log[1].Instance),
            Assert.Single(ledger.Capture().Instances));

        // 同一对场格再次交换，公开印记跟随原实例返回，盖卡的旧印记不能复活。
        left[7] = (byte)CardPosition.FaceUpAttack;
        right[7] = (byte)CardPosition.FaceDownDefence;
        ledger.Observe([Message, (byte)GameMessage.Swap, .. left, .. right]);
        Assert.Equal(new CardIdentity("B", "MonsterZone", 3, Code, log[1].Instance),
            Assert.Single(ledger.Capture().Instances));
    }

    [Fact]
    public void OpposingHandSlotsArePrivateAndShufflingBreaksTheLinkEvenForTheSameCode()
    {
        var ledger = new ActivationLedger();
        ledger.Observe([Message, (byte)GameMessage.Start, 0]);
        ledger.Observe(Begin(1, 0, 1, CardLocation.Hand, 1));
        ledger.Observe([Message, (byte)GameMessage.Chained, 1]);
        Assert.Empty(ledger.Capture().Instances);
        ledger.Observe([Message, (byte)GameMessage.ShuffleHand, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0]);
        Move(ledger, 1, CardLocation.Hand, 1, CardLocation.Grave, 0);
        Assert.Empty(ledger.Capture().Instances);
        Assert.Single(ledger.Snapshot());
    }

    private static byte[] Card(byte player, CardLocation zone, byte slot, int code = Code)
    {
        var card = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(card, code);
        card[4] = player;
        card[5] = (byte)zone;
        card[6] = slot;
        card[7] = (byte)CardPosition.FaceUpAttack;
        return card;
    }

    private static void Move(ActivationLedger ledger, byte player, CardLocation from, byte source,
        CardLocation to, byte destination, int code = Code) =>
        ledger.Observe([Message, (byte)GameMessage.Move, .. Card(player, from, source, code),
            player, (byte)to, destination, (byte)CardPosition.FaceUpAttack, 0, 0, 0, 0]);

    private static byte[] Begin(byte controller, int index, byte link, CardLocation zone = 0, byte slot = 0,
        byte? current = null)
    {
        var packet = new byte[18];
        packet[0] = Message;
        packet[1] = (byte)GameMessage.Chaining;
        Card(current ?? controller, zone, slot).CopyTo(packet, 2);
        packet[10] = controller;
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(13), Code * 16 + index);
        packet[17] = link;
        return packet;
    }
}
