using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>传统核心只公开带叠放素材的去向。全零是匿名占位，不能让 Agent 把它写到原生侧 0 的第一个格子。</summary>
internal static class SetCardShuffle
{
    public static bool PrepareForAgent(Span<byte> packet)
    {
        if (packet is not [_, _, (byte)CardLocation.MonsterZone or (byte)CardLocation.SpellZone,
                >= 2 and <= 5, <= 1, ..] || packet.Length != 4 + 8 * packet[3]) return false;

        int size = 4 * packet[3];
        var sources = packet.Slice(4, size);
        var destinations = packet[(4 + size)..];
        byte side = sources[0], row = packet[2];
        int vacant = 0;
        for (int i = 0; i < size; i += 4)
        {
            var cell = sources.Slice(i, 4);
            if (!Covered(cell, side, row) || (vacant & (1 << cell[2])) != 0) return false;
            vacant |= 1 << cell[2];
        }
        for (int i = 0; i < size; i += 4)
        {
            var cell = destinations.Slice(i, 4);
            if (cell is [0, 0, 0, 0]) continue;
            if (!Covered(cell, side, row) || (vacant & (1 << cell[2])) == 0) return false;
            vacant &= ~(1 << cell[2]);
        }
        // 仅复用剩余格的里侧朝向。Agent 会清空卡号，实例追踪仍在原始消息上失效。
        int next = 0;
        for (int i = 0; i < size; i += 4)
        {
            if ((vacant & (1 << sources[i + 2])) == 0) continue;
            while (destinations[next + 1] != 0) next += 4;
            sources.Slice(i, 4).CopyTo(destinations[next..]);
            next += 4;
        }
        return true;
    }

    private static bool Covered(ReadOnlySpan<byte> cell, byte side, byte row) =>
        cell[0] == side && cell[1] == row && cell[2] <= 4 && (CardPosition)cell[3] is
            CardPosition.FaceDownAttack or CardPosition.FaceDownDefence or CardPosition.FaceDown;
}
