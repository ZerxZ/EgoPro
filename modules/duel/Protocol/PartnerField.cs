using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>搭档保护只需要我方场格占用。低七位是怪兽区，高八位是魔陷区，不保存卡号。</summary>
internal sealed class PartnerField
{
    private const byte Monster = (byte)CardLocation.MonsterZone, Spell = (byte)CardLocation.SpellZone;
    private const int MonsterSlots = 7, SpellSlots = 8;
    private const int Monsters = (1 << MonsterSlots) - 1;
    private const int Spells = ((1 << SpellSlots) - 1) << MonsterSlots;
    private const int All = Monsters | Spells;
    private int _side = -1;
    private int _cells = All;

    public bool Occupied => _cells != 0;
    public bool HasMonsters => (_cells & Monsters) != 0;
    public bool HasFieldSpell => (_cells & Cell(Spell, 5)) != 0;

    public bool IsFriendly(byte side, byte zone) => (_side < 0 || side == _side) && zone is Monster or Spell;

    public void Observe(GameMessage message, ReadOnlySpan<byte> body)
    {
        if (_side < 0 && message != GameMessage.Start) return;
        switch (message)
        {
            case GameMessage.Start:
                // 原生侧号由本席的 Start 决定。换持牌席和切回合都不会清场或换边。
                _side = body is [<= 1, ..] ? body[0] : -1;
                _cells = _side < 0 ? All : 0;
                break;
            case GameMessage.Move when body.Length >= 12:
                // 超量素材的 location 带 Overlay 位，移除素材不能清掉宿主所在格。
                _cells &= ~FriendlyCell(body[4..]);
                _cells |= FriendlyCell(body[8..]);
                break;
            case GameMessage.Swap when body.Length == 16:
                // 原位交换控制，两处仍各有一张。涉及改换场格的交换由核心发两次 Move。
                _cells |= FriendlyCell(body[4..]) | FriendlyCell(body[12..]);
                break;
            case GameMessage.Set or GameMessage.PosChange when body.Length >= 8:
                _cells |= FriendlyCell(body[4..]);
                break;
            case GameMessage.UpdateCard when body.Length >= 3 && IsFriendly(body[0], body[1]):
                int cell = FriendlyCell(body);
                var block = body[3..];
                if (TryBlock(ref block, out bool occupied) && block.IsEmpty && !occupied)
                    _cells &= ~cell;
                else
                    _cells |= cell;
                break;
            case GameMessage.UpdateData when body.Length >= 2 && IsFriendly(body[0], body[1]):
                int row = body[1] == Monster ? Monsters : Spells;
                _cells = (_cells & ~row) | Refresh(body[1], body[2..], row);
                break;
            case GameMessage.ReloadField:
                _cells = Reload(body);
                break;
        }
    }

    private int FriendlyCell(ReadOnlySpan<byte> location) =>
        location[0] == _side ? Cell(location[1], location[2]) : 0;

    private static int Cell(byte zone, int slot) => zone switch
    {
        Monster when slot < MonsterSlots => 1 << slot,
        Spell when slot < SpellSlots => 1 << (MonsterSlots + slot),
        _ => 0
    };

    // 一次刷新覆盖整行。截断时整行先按可能占用处理，避免半条快照放行消耗提案。
    private static int Refresh(byte zone, ReadOnlySpan<byte> blocks, int uncertain)
    {
        int next = 0, count = zone == Monster ? MonsterSlots : SpellSlots;
        for (int slot = 0; slot < count; ++slot)
        {
            if (!TryBlock(ref blocks, out bool occupied)) return uncertain;
            if (occupied) next |= Cell(zone, slot);
        }
        return blocks.IsEmpty ? next : uncertain;
    }

    private static bool TryBlock(ref ReadOnlySpan<byte> blocks, out bool occupied)
    {
        occupied = false;
        if (blocks.Length < 4) return false;
        int length = BinaryPrimitives.ReadInt32LittleEndian(blocks);
        if (length > blocks.Length || length != 4 && length < 8) return false;
        occupied = length > 4; // 8 字节的掩码块也代表有卡。
        blocks = blocks[length..];
        return true;
    }

    // 传统核心 query_field_info：规则、双方 LP 与场格、每侧六个计数，最后是连锁。
    private int Reload(ReadOnlySpan<byte> body)
    {
        int offset = 1, next = 0;
        for (int side = 0; side < 2; ++side)
        {
            offset += 4;
            for (int slot = 0; slot < MonsterSlots + SpellSlots; ++slot)
            {
                if (offset >= body.Length || body[offset] > 1) return All;
                if (body[offset++] == 0) continue;
                if (side == _side) next |= 1 << slot;
                offset += slot < MonsterSlots ? 2 : 1; // 表示形式，怪兽另带叠放数量
            }
            offset += 6;
        }
        return offset < body.Length && body.Length == offset + 1 + body[offset] * 15 ? next : All;
    }
}
