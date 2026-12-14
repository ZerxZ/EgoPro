using EgoPro.Backend.Duel.Modern;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.NativeApi.Edo;

namespace EgoPro.Backend.Tests;

public sealed class ModernFrameMoveTests
{
    [Fact]
    public void RemoveCardsUsesOriginalIndicesAndDetachesMaterialsBeforeHosts()
    {
        var frames = new Queue<byte[]>();
        ModernFrames.Enqueue(Batch(
            [
                (byte)EdoMessageType.RemoveCards, 5, 0, 0, 0,
                1, 0x04, 2, 0, 0, 0, 1, 0, 0, 0,
                1, 0x84, 2, 0, 0, 0, 0, 0, 0, 0,
                0, 0x02, 1, 0, 0, 0, 8, 0, 0, 0,
                1, 0x84, 2, 0, 0, 0, 3, 0, 0, 0,
                0, 0x02, 4, 0, 0, 0, 8, 0, 0, 0
            ],
            [(byte)GameMessage.RockPaperScissors, 1]), frames);

        AssertMove(frames, [1, 0x84, 2, 3]);
        AssertMove(frames, [1, 0x84, 2, 0]);
        AssertMove(frames, [1, 0x04, 2, 1]);
        AssertMove(frames, [0, 0x02, 4, 8]);
        AssertMove(frames, [0, 0x02, 1, 8]);
        Assert.True(new ModernPrompts().TryTranslate(frames.Dequeue(), out var prompt));
        Assert.Equal(new byte[] { (byte)GameMessage.RockPaperScissors, 1 }, prompt);
        Assert.Empty(frames);
    }

    [Fact]
    public void GraveSwapRedirectsOnlyMarkedCardsInFinalExtraDeckOrder()
    {
        var frames = new Queue<byte[]>();
        // 原墓地 0、2、9 回额外。每移走一张，后续墓地序号减一，额外区序号加一。
        ModernFrames.Enqueue(Batch(
            [(byte)GameMessage.SwapGraveDeck, 1, 6, 0, 0, 0, 2, 0, 0, 0, 0x05, 0x02],
            [(byte)GameMessage.ShuffleDeck, 1]), frames);
        AssertMove(frames, [1, 0x10, 0, 5], [1, 0x40, 6, 8], 0x40);
        AssertMove(frames, [1, 0x10, 1, 5], [1, 0x40, 7, 8], 0x40);
        AssertMove(frames, [1, 0x10, 7, 5], [1, 0x40, 8, 8], 0x40);
        Assert.Equal(new byte[] { (byte)GameMessage.SwapGraveDeck, 1 }, ModernEvents.Translate(frames.Dequeue()));
        Assert.Equal(new byte[] { (byte)GameMessage.ShuffleDeck, 1 }, ModernEvents.Translate(frames.Dequeue()));
        Assert.Empty(frames);
    }

    [Fact]
    public void EmptyRemovalAndUnmarkedGraveDoNotInventMoves()
    {
        var frames = new Queue<byte[]>();
        ModernFrames.Enqueue(Batch(
            [(byte)EdoMessageType.RemoveCards, 0, 0, 0, 0],
            [(byte)GameMessage.SwapGraveDeck, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0]), frames);
        Assert.Equal(new byte[] { (byte)GameMessage.SwapGraveDeck, 0 }, ModernEvents.Translate(Assert.Single(frames)));
    }

    [Fact]
    public void InvalidPayloadsCannotQueuePartialMovesOrConsumeTheNextFrame()
    {
        byte[][] malformed =
        [
            [190, 1, 0, 0, 0, 1, 4, 2, 0, 0, 0, 1, 0, 0],
            [190, 0, 0, 0, 0, 0],
            [190, 2, 0, 0, 0, 0, 4, 1, 0, 0, 0, 1, 0, 0, 0, 0, 4, 0, 1, 0, 0, 1, 0, 0, 0],
            [35, 1, 2, 0, 0, 0, 2, 0, 0, 0, 1],
            [35, 1, 2, 0, 0, 0, 0, 0, 0, 0, 1],
            [35, 1, 254, 0, 0, 0, 1, 0, 0, 0, 3]
        ];
        foreach (byte[] frame in malformed)
        {
            var frames = new Queue<byte[]>();
            Assert.Throws<InvalidDataException>(() => ModernFrames.Enqueue(Batch(frame, [40, 0]), frames));
            Assert.Empty(frames);
        }
    }

    private static void AssertMove(Queue<byte[]> frames, byte[] from, byte[]? to = null, byte reason = 0)
    {
        byte[] frame = frames.Dequeue();
        Assert.Equal(29, frame.Length);
        byte[] expected = [(byte)GameMessage.Move, 0, 0, 0, 0, .. from, .. to ?? new byte[4], reason, 0, 0, 0];
        Assert.Equal(expected, ModernEvents.Translate(frame));
    }

    private static byte[] Batch(params byte[][] frames)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        foreach (var frame in frames)
        {
            writer.Write(frame.Length);
            writer.Write(frame);
        }
        return buffer.ToArray();
    }
}
