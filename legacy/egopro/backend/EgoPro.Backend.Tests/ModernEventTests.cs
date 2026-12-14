using EgoPro.Backend.Duel.Modern;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Tests;

public sealed class ModernEventTests
{
    private static byte[] Packet(GameMessage kind, Action<BinaryWriter> payload)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write((byte)kind);
        payload(writer);
        return buffer.ToArray();
    }

    [Theory]
    [InlineData(GameMessage.Draw)]
    [InlineData(GameMessage.TagSwap)]
    public void PublicBitFollowsPositionRatherThanCardId(GameMessage kind)
    {
        const uint card = 90000001;
        var modern = Packet(kind, w =>
        {
            w.Write((byte)1);
            if (kind == GameMessage.TagSwap) { w.Write(30); w.Write(1); w.Write(0); }
            w.Write(kind == GameMessage.Draw ? 2 : 1);
            if (kind == GameMessage.TagSwap) w.Write(0);
            w.Write(card | 0x80000000); w.Write(8);
            w.Write(card); w.Write(1);
        });
        var classic = Packet(kind, w =>
        {
            w.Write((byte)1);
            if (kind == GameMessage.TagSwap) w.Write(new byte[] { 30, 1, 0, 1, 0, 0, 0, 0 });
            else w.Write((byte)2);
            w.Write(card);
            w.Write(card | 0x80000000);
        });
        Assert.Equal(classic, ModernEvents.Translate(modern));
    }

    [Fact]
    public void SwapDoesNotBroadcastAnOpponentsSetCard()
    {
        var modern = Packet(GameMessage.Swap, w =>
        {
            w.Write(90000001); w.Write((byte)1); w.Write((byte)4); w.Write(0); w.Write(8);
            w.Write(90000002); w.Write((byte)1); w.Write((byte)4); w.Write(2); w.Write(4);
        });
        var classic = Packet(GameMessage.Swap, w =>
        {
            w.Write(0); w.Write(new byte[] { 1, 4, 0, 8 });
            w.Write(90000002); w.Write(new byte[] { 1, 4, 2, 4 });
        });
        Assert.Equal(classic, ModernEvents.Translate(modern));
    }

    [Theory]
    [InlineData(1, true, "Default")]
    [InlineData(2, true, "Default")]
    [InlineData(3, true, "Default")]
    [InlineData(4, true, "Others")]
    [InlineData(5, false, "Default")]
    [InlineData(11, false, "Others")]
    [InlineData(200, false, "Team")]
    [InlineData(201, false, "Everyone")]
    public void HintKeepsCardCodesAndZoneBitsSeparateFromDescriptions(byte type, bool description, string audience)
    {
        const uint code = 90000001;
        ulong value = description ? ((ulong)code << 20) | 3 : code;
        var modern = Packet(GameMessage.Hint, w => { w.Write(type); w.Write((byte)1); w.Write(value); });
        var classic = Packet(GameMessage.Hint, w =>
        {
            w.Write(type);
            w.Write((byte)1);
            w.Write(description ? (code << 4) | 3 : code);
        });
        var message = ModernEvents.Translate(modern);
        Assert.Equal(classic, message);
        Assert.Equal(audience, ModernRoomEvents.Recipients(message).ToString());
    }

    [Theory]
    [InlineData(200, 4)]
    [InlineData(201, 132)]
    public void KcgChangesOnlyRefreshTheHostCardWithoutCreatingAWinner(byte type, byte location)
    {
        var frame = Packet((GameMessage)type, w =>
        {
            w.Write(90000002); w.Write((byte)1); w.Write(location); w.Write(2); w.Write(1);
        });
        Assert.Equal(((byte)1, (byte)4, (byte)2), ModernRoomEvents.RefreshTarget(frame));
        Assert.Empty(ModernEvents.Translate(frame));
        frame[6] = (byte)CardLocation.Deck;
        Assert.Null(ModernRoomEvents.RefreshTarget(frame));
    }

    [Fact]
    public void TruncatedFrameDoesNotProducePartialPrompt()
    {
        var frames = new Queue<byte[]>();
        Assert.Throws<InvalidDataException>(() => ModernFrames.Enqueue([8, 0, 0, 0, 11], frames));
        Assert.Empty(frames);
    }

    [Fact]
    public void KcgExtensionTailStaysInsideItsOwnFrame()
    {
        var frames = new Queue<byte[]>();
        ModernFrames.Enqueue([4, 0, 0, 0, 41, 4, 0, 1, 2, 0, 0, 0, 40, 0], frames);
        Assert.Equal(new byte[] { 41, 4, 0 }, ModernEvents.Translate(frames.Dequeue()));
        Assert.Equal(new byte[] { 40, 0 }, ModernEvents.Translate(frames.Dequeue()));
    }

    [Theory]
    [InlineData("ocgcore_kcg", "kcg")]
    [InlineData("edo_ocg", "edo")]
    [InlineData("ego_ocg", "native")]
    [InlineData("unknown", "native")]
    public void OnlyManagedCoreIsDeveloperOnly(string input, string expected) =>
        Assert.Equal(expected, DuelBackendService.ResolveOcgEngine(input, developerMode: false));
}
