using System.Buffers.Binary;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using Tag = YGOProSharp.EgoOcg.Protocol.EgoTlvQueryTag;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>把 EDO/KCG 的卡片 TLV 转成 Server、WindBot 与 AgentBridge 的定序查询记录。</summary>
internal static partial class ModernQueries
{
    public static int Single(ReadOnlySpan<byte> modern, Span<byte> destination, int player, int location, int sequence)
    {
        var input = new QueryInput(modern);
        var output = new ClassicBuffer(destination);
        if (modern.IsEmpty)
            output.Word(4);
        else
            Card(ref input, ref output, player, location, sequence);
        input.RequireEnd();
        return output.Length;
    }

    public static int Zone(ReadOnlySpan<byte> modern, Span<byte> destination, int player, int location)
    {
        if (modern.IsEmpty) return 0;
        var input = new QueryInput(modern);
        if (input.Word() != modern.Length - 4)
            throw new InvalidDataException("OCG query location length mismatch.");
        var output = new ClassicBuffer(destination);
        int sequence = 0;
        while (!input.Remaining.IsEmpty)
            Card(ref input, ref output, player, location, sequence++);
        return output.Length;
    }

    private static void Card(ref QueryInput input, ref ClassicBuffer output, int player, int location, int sequence)
    {
        // IsHidden 位于尾部。先读完整条，再按旧协议的位序写入，避免把隐藏属性写入输出。
        ReadOnlySpan<byte> source = input.Remaining;
        Span<Range> fields = stackalloc Range[24];
        uint flags = 0;
        bool hidden = false;
        while (true)
        {
            int length = input.Short();
            if (length == 0 && source.Length == input.Remaining.Length + 2)
            {
                output.Word(4); // 空槽仍占一个序号
                return;
            }
            if (length < sizeof(uint)) throw new InvalidDataException("Invalid OCG query tag length.");
            Tag tag = (Tag)input.Word();
            int offset = source.Length - input.Remaining.Length;
            var value = input.Take(length - sizeof(uint));
            if (tag == Tag.End)
            {
                RequireSize(value, 0);
                break;
            }
            if (tag is Tag.IsHidden or Tag.IsPublic)
            {
                RequireSize(value, 1);
                if (tag == Tag.IsHidden) hidden |= value[0] != 0;
                continue;
            }
            // Cover 和未来的扩展字段没有旧协议数据字。无装备目标时旧核清除对应标志。
            uint bit = (uint)tag;
            if (bit > (uint)Tag.Link || !BitOperations.IsPow2(bit)) continue;
            if (tag == Tag.EquipCard && value.Length == 10 && value[1] == 0) continue;
            if ((flags & bit) != 0) throw new InvalidDataException("Duplicate OCG query field.");
            fields[BitOperations.TrailingZeroCount(bit)] = offset..(offset + value.Length);
            flags |= bit;
        }

        // 常规里侧卡仍给持有席完整数据，Server 按位置给其他席位脱敏。隐藏效果对持有者也生效。
        // Server 的可见性探测单独请求 Position，缺失此字段时它可能把场上的隐藏卡视为公开。
        if (hidden)
        {
            bool hasPosition = (flags & (uint)Tag.Position) != 0;
            output.Word(hasPosition ? 12u : 8u);
            output.Word(hasPosition ? (uint)Tag.Position : 0u);
            if (hasPosition)
                output.Word(PackLocation((uint)player, (uint)location, (uint)sequence, (uint)CardPosition.FaceDownDefence));
            return;
        }
        int start = output.Length;
        output.Word(0);
        output.Word(flags);
        for (uint bits = flags; bits != 0; bits &= bits - 1)
        {
            int index = BitOperations.TrailingZeroCount(bits);
            var value = source[fields[index]];
            var tag = (Tag)(1u << index);
            switch (tag)
            {
                case Tag.Position:
                    RequireSize(value, 4);
                    // 两个核心只给出表示形式，控制席、区域和序号来自查询本身。
                    output.Word(PackLocation((uint)player, (uint)location, (uint)sequence, BinaryPrimitives.ReadUInt32LittleEndian(value)));
                    break;
                case Tag.Owner:
                    RequireSize(value, 1);
                    output.Word(value[0]);
                    break;
                case Tag.Race:
                    RequireSize(value, 8);
                    output.Bytes(value[..4]); // 旧客户端仅能表示种族掩码低 32 位
                    break;
                case Tag.Status:
                    RequireSize(value, 4);
                    const EgoCardStatus visible = EgoCardStatus.Disabled | EgoCardStatus.Forbidden | EgoCardStatus.ProcComplete;
                    output.Word(BinaryPrimitives.ReadUInt32LittleEndian(value) & (uint)visible);
                    break;
                case Tag.ReasonCard or Tag.EquipCard:
                    RequireSize(value, 10);
                    output.Word(new QueryInput(value).Location());
                    break;
                case Tag.TargetCard or Tag.OverlayCard or Tag.Counters:
                    WriteList(ref output, value, tag == Tag.TargetCard);
                    break;
                default:
                    RequireSize(value, tag == Tag.Link ? 8 : 4);
                    output.Bytes(value);
                    break;
            }
        }
        output.SetWord(start, (uint)(output.Length - start));
    }

    private static void WriteList(ref ClassicBuffer output, ReadOnlySpan<byte> value, bool locations)
    {
        var list = new QueryInput(value);
        uint count = list.Word();
        int width = locations ? 10 : 4;
        if ((ulong)count * (uint)width != (ulong)list.Remaining.Length)
            throw new InvalidDataException("Invalid OCG query list size.");
        output.Word(count);
        if (!locations)
            output.Bytes(list.Remaining);
        else
            while (!list.Remaining.IsEmpty) output.Word(list.Location());
    }

    private static void RequireSize(ReadOnlySpan<byte> value, int expected)
    {
        if (value.Length != expected) throw new InvalidDataException($"OCG query expected {expected} bytes, got {value.Length}.");
    }
}
