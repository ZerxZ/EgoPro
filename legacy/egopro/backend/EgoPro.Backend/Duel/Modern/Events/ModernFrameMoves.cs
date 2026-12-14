using System.Buffers.Binary;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>将批量改动拆成现代格式的匿名 Move，随后与普通移动共用事件转换和服务器可见性处理。</summary>
internal static class ModernFrameMoves
{
    private readonly record struct Location(byte Player, byte Zone, byte Sequence, byte Position)
    {
        internal const int Size = 2 + 2 * sizeof(uint);

        internal void Write(Span<byte> destination)
        {
            destination[0] = Player;
            destination[1] = Zone;
            BinaryPrimitives.WriteUInt32LittleEndian(destination[2..], Sequence);
            BinaryPrimitives.WriteUInt32LittleEndian(destination[6..], Position);
        }
    }

    internal static void RemoveCards(ReadOnlySpan<byte> frame, Queue<byte[]> frames)
    {
        var input = new ProtocolCursor(frame);
        input.Copy(1);
        byte count = input.Narrow();
        if (input.Remaining != count * Location.Size)
            throw new InvalidDataException("Invalid MSG_REMOVE_CARDS location count.");

        // 核心在整批移除前记录位置。旧客户端每移走一张就重排序号，须先移素材、再移宿主。
        Span<Location> cards = stackalloc Location[count];
        for (int i = 0; i < count; i++)
            cards[i] = new Location(ReadPlayer(ref input), input.Byte(), input.Narrow(), input.Narrow());
        cards.Sort(static (a, b) => (b.Zone, b.Player, b.Sequence, b.Position)
            .CompareTo((a.Zone, a.Player, a.Sequence, a.Position)));
        foreach (var card in cards)
            frames.Enqueue(Move(card, default, 0));
    }

    internal static void ReturnExtraCards(ReadOnlySpan<byte> frame, Queue<byte[]> frames)
    {
        var input = new ProtocolCursor(frame);
        input.Copy(1);
        byte player = ReadPlayer(ref input);
        int extra = input.Narrow(); // 额外卡组原有的里侧卡数量
        uint length = input.UInt32();
        if (length != input.Remaining || length > (byte.MaxValue + 1) / 8)
            throw new InvalidDataException("Invalid MSG_SWAP_GRAVE_DECK bitmap length.");
        var bitmap = input.Take((int)length);
        int count = 0;
        foreach (byte bits in bitmap) count += BitOperations.PopCount((uint)bits);
        if (extra + count > byte.MaxValue)
            throw new InvalidDataException("Extra deck exceeds classic card count.");

        // 位图按原墓地序号从低位起排列。先移出回额外的卡，余下的墓地才与主卡组互换。
        // 正序插入与核心最终的额外区序号一致，Server 可在每次 Move 后直接刷新该序号。
        int moved = 0;
        for (int index = 0; index < bitmap.Length * 8; index++)
        {
            if ((bitmap[index / 8] & (1 << (index % 8))) == 0) continue;
            var from = new Location(player, (byte)CardLocation.Grave, (byte)(index - moved), (byte)CardPosition.FaceUp);
            var to = new Location(player, (byte)CardLocation.Extra, (byte)(extra + moved), (byte)CardPosition.FaceDownDefence);
            frames.Enqueue(Move(from, to, EgoReason.Effect));
            moved++;
        }
    }

    private static byte ReadPlayer(ref ProtocolCursor input)
    {
        byte player = input.Byte();
        return player <= 1 ? player : throw new InvalidDataException("Invalid OCG player.");
    }

    private static byte[] Move(Location from, Location to, EgoReason reason)
    {
        // 队列里的帧含 MSG，不含外层长度。两类批量事件都没有卡号，保持为零。
        var frame = new byte[1 + sizeof(uint) + 2 * Location.Size + sizeof(uint)];
        frame[0] = (byte)GameMessage.Move;
        from.Write(frame.AsSpan(5));
        to.Write(frame.AsSpan(5 + Location.Size));
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(^4), (uint)reason);
        return frame;
    }
}
