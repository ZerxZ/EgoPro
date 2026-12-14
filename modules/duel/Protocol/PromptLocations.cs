using System.Buffers.Binary;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>补足结构化候选缺少的位置与表示形式。只读真人连接收到的原生 OCGCore 协议。</summary>
internal sealed class PromptLocations
{
    private volatile byte[] _message = [];
    private int _self;

    public ReadOnlySpan<byte> Message => _message;

    public void Observe(byte[] packet)
    {
        if (packet is not [(byte)StocMessage.GameMsg, var op, ..]) return;
        if (op == (byte)GameMessage.Start && packet.Length >= 3) _self = packet[2] & 0x0f;
        if (SeatMeter.Identify(packet) == Question.Action && op != (byte)GameMessage.Retry)
            _message = packet[1..];
    }

    public (string Side, string Zone, int Slot, string Position) Resolve(AgentLegalActionChoice choice, int count)
    {
        var m = _message;
        int i = choice.ActionIndex;
        if (choice.Kind is "cancel" or "finish" or "pass_chain" || m.Length < 2)
            return ("", "", -1, "");
        var op = (GameMessage)m[0];
        if (op is GameMessage.SelectPosition && m.Length >= 7 && i < BitOperations.PopCount(m[6]))
            return ("A", "", -1, ((CardPosition)(1 << NthBit(m[6], i))).ToString());
        if (op is GameMessage.SelectPlace or GameMessage.SelectDisfield && m.Length >= 7)
        {
            // 每侧 16 位，前 7 位为怪兽区，第 8 位保留，后 8 位为魔陷区。
            uint available = ~BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(3)) & 0xff7fff7f;
            if (i >= BitOperations.PopCount(available)) return ("", "", -1, "");
            int bit = NthBit(available, i);
            return (bit < 16 ? "A" : "B", (bit & 8) == 0 ? "MonsterZone" : "SpellZone", bit & 7, "");
        }

        // m[0] 是 MSG。指向候选中的 controller / location / sequence 三字节。
        int offset = op switch
        {
            GameMessage.SelectCard or GameMessage.SelectTribute => 10 + i * 8,
            GameMessage.SelectUnselect when m.Length >= 7 => 11 + i * 8 + (i >= m[6] ? 1 : 0),
            // 可放弃连锁时上游在动作表首位追加一项 pass_chain。
            GameMessage.SelectChain when m.Length >= 3 => 18 + (i + m[2] - count) * 14,
            GameMessage.SelectSum when m.Length >= 10 => 15 + (i + m[9]) * 11,
            GameMessage.SelectCounter => 11 + i * 9,
            GameMessage.SortCard or GameMessage.SortChain => 7 + i * 7,
            GameMessage.SelectEffectYn => 6,
            _ => -1
        };
        if (offset >= 0 && offset + 2 < m.Length)
            return (m[offset] == _self ? "A" : "B", ((CardLocation)m[offset + 1]).ToString(), m[offset + 2], "");

        // 主要阶段与战斗阶段的主动操作，Zone 本身就是协议枚举和下标。
        string? zone = choice.Zone;
        int open = zone?.IndexOf('[') ?? -1;
        if (zone != null && open > 0 && zone.EndsWith(']') &&
            Enum.TryParse<CardLocation>(zone.AsSpan(0, open), out var location) &&
            int.TryParse(zone.AsSpan(open + 1, zone.Length - open - 2), out int slot))
            return ("A", location.ToString(), slot, "");
        return ("", "", -1, "");
    }

    private static int NthBit(uint bits, int index)
    {
        while (index-- > 0) bits &= bits - 1;
        return BitOperations.TrailingZeroCount(bits);
    }
}
