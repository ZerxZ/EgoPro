using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>仅从获准席位各自的收包中提取本人的手牌和主卡组张数。每局独立，随播放帧冻结。</summary>
internal sealed class LocalHands(int count, bool partnerOnly)
{
    private readonly Lock _sync = new();
    private readonly int[] _sides = [-1, -1, -1, -1];
    private ImmutableArray<SeatCards> _snapshot = (count, partnerOnly) switch
    {
        (4, true) => [Unknown(1)],
        (4, false) => [Unknown(0), Unknown(1), Unknown(2), Unknown(3)],
        (2, false) => [Unknown(0), Unknown(1)],
        _ => []
    };

    private static SeatCards Unknown(int seat) => new(seat, [], -1, false);

    // 持牌席仍确定，但不能再按原位置增删。等完整手牌或重新装载场面后再恢复。
    private static SeatCards LostHand(SeatCards cards) => cards with { Hand = [], Seen = false, Remaining = -1 };

    public ImmutableArray<SeatCards> Snapshot()
    {
        lock (_sync) return _snapshot;
    }

    public void Observe(int seat, byte[] packet)
    {
        if (packet is not [(byte)StocMessage.GameMsg, var op, ..]) return;
        lock (_sync)
        {
            int index = partnerOnly ? 0 : seat;
            if ((uint)index >= _snapshot.Length || _snapshot[index].Seat != seat) return;
            var before = _snapshot[index];
            var after = Apply(before, (GameMessage)op, packet.AsSpan(2));
            if (before.Active != after.Active || before.Seen != after.Seen || before.Remaining != after.Remaining ||
                !before.Hand.AsSpan().SequenceEqual(after.Hand.AsSpan()))
                _snapshot = _snapshot.SetItem(index, after);
        }
    }

    private SeatCards Apply(SeatCards cards, GameMessage op, ReadOnlySpan<byte> body)
    {
        int seat = cards.Seat;
        if (op == GameMessage.Start)
        {
            _sides[seat] = -1;
            if (body.Length != 18 || body[0] > 1) return Unknown(seat);
            // Start 给的是本席所在的原生侧。后攻搭档先持牌，首次交接才换入后攻首席。
            _sides[seat] = body[0];
            if (count == 4 && seat % 2 != body[0]) return Unknown(seat);
            int deck = BinaryPrimitives.ReadUInt16LittleEndian(body[(10 + 4 * body[0])..]);
            return new(seat, [], deck, true);
        }

        int side = _sides[seat];
        if (side < 0) return cards;
        if (op == GameMessage.TagSwap && count == 4)
        {
            if (!body.IsEmpty && body[0] == 1 - side) return cards;
            if (body.Length < 9 || body[0] != side || body[3] > body[2] || body.Length != 9 + 4 * (body[2] + body[4]))
            {
                // 无从判定交接次数。即便后续收到完整手牌，也不能将其分给旧持牌人。
                _sides[seat] = -1;
                return Unknown(seat);
            }
            if (cards.Active) return cards with { Active = false };
            // 跳过四字节牌顶，仅取紧接着的手牌，末尾的额外卡组不读取。
            return new(seat, ReadCodes(body.Slice(9, body[4] * 4)), body[1], true);
        }
        if (!cards.Active) return cards;
        if (op == GameMessage.ReloadField) return Reload(cards, side, body);
        if (op == GameMessage.Move) return body.Length == 16 ? Move(cards, side, body) : LostHand(cards);
        if (body.IsEmpty || body[0] > 1)
            return op is GameMessage.Draw or GameMessage.ShuffleHand ? LostHand(cards) : cards;
        if (body[0] != side) return cards;

        switch (op)
        {
            case GameMessage.Draw:
                if (!cards.Seen || body.Length < 2 || body.Length != 2 + body[1] * 4 ||
                    cards.Hand.Length + body[1] > byte.MaxValue) return LostHand(cards);
                return cards with
                {
                    Hand = cards.Hand.AddRange(ReadCodes(body[2..])),
                    Remaining = Math.Max(-1, cards.Remaining - body[1])
                };
            case GameMessage.ShuffleHand:
                if (body.Length < 2 || body.Length != 2 + body[1] * 4)
                    return cards with { Hand = [.. new int[cards.Hand.Length]] };
                return cards with { Hand = ReadCodes(body[2..]), Seen = true };
            case GameMessage.UpdateData when body is [_, (byte)CardLocation.Hand, ..]:
                return Refresh(cards, side, body[2..]);
            case GameMessage.UpdateCard when body is [_, (byte)CardLocation.Hand, var slot, ..]
                                             && slot < cards.Hand.Length:
                var block = body[3..];
                if (TryReadBlock(ref block, side, slot, out int? code) && block.IsEmpty && code.HasValue)
                    return cards with { Hand = cards.Hand.SetItem(slot, code.Value) };
                break;
            case GameMessage.SwapGraveDeck:
                // 交换时墓地的额外怪兽另行归位。该消息不带主卡组张数，不能按墓地总量猜。
                return cards with { Remaining = -1 };
        }
        return cards;
    }

    private static SeatCards Move(SeatCards cards, int side, ReadOnlySpan<byte> body)
    {
        if (!cards.Seen) return cards;
        var from = body[4] == side ? (CardLocation)body[5] : 0;
        var to = body[8] == side ? (CardLocation)body[9] : 0;
        int remaining = cards.Remaining;
        if (remaining >= 0 && from != to)
        {
            if (from == CardLocation.Deck) remaining--;
            if (to == CardLocation.Deck) remaining++;
        }
        var hand = cards.Hand;
        if (from == CardLocation.Hand)
        {
            if (body[6] >= hand.Length) return LostHand(cards);
            hand = hand.RemoveAt(body[6]);
        }
        if (to == CardLocation.Hand)
        {
            if (body[10] > hand.Length || hand.Length == byte.MaxValue) return LostHand(cards);
            hand = hand.Insert(body[10], Code(body));
        }
        return cards with { Hand = hand, Remaining = remaining };
    }

    // 传统核心的 ReloadField 只提供数量。即使张数相同，旧手牌也不能沿用。
    private static SeatCards Reload(SeatCards cards, int side, ReadOnlySpan<byte> body)
    {
        int offset = 1, deck = 0, hand = 0;
        for (int player = 0; player < 2; player++)
        {
            offset += 4; // LP
            for (int slot = 0; slot < 15; slot++)
            {
                if (offset >= body.Length || body[offset] > 1) return LostHand(cards);
                if (body[offset++] != 0) offset += slot < 7 ? 2 : 1;
            }
            if (offset + 6 > body.Length) return LostHand(cards);
            if (player == side) (deck, hand) = (body[offset], body[offset + 1]);
            offset += 6;
        }
        if (offset >= body.Length || body.Length != offset + 1 + body[offset] * 15) return LostHand(cards);
        return new(cards.Seat, [.. new int[hand]], deck, true);
    }

    private static int Code(ReadOnlySpan<byte> raw) => BinaryPrimitives.ReadInt32LittleEndian(raw) & int.MaxValue;

    private static ImmutableArray<int> ReadCodes(ReadOnlySpan<byte> raw)
    {
        var hand = ImmutableArray.CreateBuilder<int>(raw.Length / 4);
        for (int i = 0; i < raw.Length; i += 4) hand.Add(Code(raw[i..]));
        return hand.MoveToImmutable();
    }

    private static SeatCards Refresh(SeatCards cards, int side, ReadOnlySpan<byte> blocks)
    {
        Span<int> codes = stackalloc int[byte.MaxValue];
        int size = 0;
        while (!blocks.IsEmpty)
        {
            if (size == codes.Length || !TryReadBlock(ref blocks, side, size, out int? code)) return cards;
            codes[size++] = code ?? -1;
        }
        // 缺字段只表示该槽未更新。手牌数量改变时无法证明槽位对应，显式的 0 也绝不回填。
        for (int i = 0; i < size; i++)
            if (codes[i] == -1) codes[i] = size == cards.Hand.Length ? cards.Hand[i] : 0;
        if (cards.Seen && codes[..size].SequenceEqual(cards.Hand.AsSpan())) return cards;
        return cards with { Hand = [.. codes[..size]], Seen = true };
    }

    // 每块长度包含自身。若查询仅刷新了其他字段，保留原槽位已知卡号。
    private static bool TryReadBlock(ref ReadOnlySpan<byte> blocks, int side, int slot, out int? code)
    {
        code = null;
        if (blocks.Length < 4) return false;
        int length = BinaryPrimitives.ReadInt32LittleEndian(blocks);
        if (length < 8 || length > blocks.Length || length % 4 != 0) return false;
        var flags = (Query)BinaryPrimitives.ReadInt32LittleEndian(blocks[4..]);
        if ((flags & Query.Code) != 0)
        {
            if (length < 12) return false;
            code = Code(blocks[8..]);
        }
        if ((flags & Query.Position) != 0)
        {
            int offset = code.HasValue ? 12 : 8;
            if (length < offset + 4 || blocks[offset] != side || blocks[offset + 1] != (byte)CardLocation.Hand ||
                blocks[offset + 2] != slot) return false;
        }
        blocks = blocks[length..];
        return true;
    }
}
