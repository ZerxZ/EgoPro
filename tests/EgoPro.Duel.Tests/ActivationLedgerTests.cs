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
        ledger.Observe(unrelated);
        ledger.Observe([Message, (byte)GameMessage.Chained, 2]);
        Assert.Empty(ledger.Snapshot());
    }

    private static byte[] Begin(byte controller, int index, byte link)
    {
        var packet = new byte[18];
        packet[0] = Message;
        packet[1] = (byte)GameMessage.Chaining;
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(2), Code);
        packet[10] = controller;
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(13), Code * 16 + index);
        packet[17] = link;
        return packet;
    }
}
