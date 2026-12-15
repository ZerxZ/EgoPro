using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>补足结构化候选缺少的位置与表示形式。只读真人连接收到的原生 OCGCore 协议。</summary>
internal sealed class PromptLocations
{
    private volatile byte[] _message = [];
    private int _self;
    private ImmutableArray<ClassicIdleCard> _idle = [];
    private string _nextPurpose = "";
    public string Purpose { get; private set; } = "";

    public ReadOnlySpan<byte> Message => _message;

    public void Observe(byte[] packet)
    {
        if (packet is not [(byte)StocMessage.GameMsg, var op, ..]) return;
        // 只映射本席 HINT_SELECTMSG 已知的选卡目的，绝不显示原始提示、卡号或任意脚本字符串。
        if (op == (byte)GameMessage.Hint && packet.Length >= 8 && packet[2] == 3)
        {
            _nextPurpose = BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(4)) switch
            {
                502 => "destroy", 503 => "banish", 505 => "return", 506 => "add",
                509 => "special", 511 => "fusion", 512 => "synchro", 513 => "xyz",
                514 => "target", 533 => "link", _ => ""
            };
            return;
        }
        if (op is (byte)GameMessage.Start or (byte)GameMessage.NewTurn) _nextPurpose = "";
        if (op == (byte)GameMessage.Start && packet.Length >= 3) _self = packet[2] & 0x0f;
        if (SeatMeter.Identify(packet) == Question.Action && op != (byte)GameMessage.Retry)
        {
            Purpose = (GameMessage)op is GameMessage.SelectCard or GameMessage.SelectSum ? _nextPurpose : "";
            _nextPurpose = "";
            _message = packet[1..];
            _idle = [];
            if (op == (byte)GameMessage.SelectIdleCmd)
            {
                using var reader = new BinaryReader(new MemoryStream(_message, 1, _message.Length - 1, false));
                if (ClassicIdlePrompt.TryRead(reader, out _, out var cards)) _idle = cards;
            }
        }
    }

    public (string Side, string Zone, int Slot, string Position) Resolve(AgentLegalActionChoice choice, int count)
    {
        var m = _message;
        int i = choice.ActionIndex;
        if (choice.Kind is "cancel" or "finish" or "pass_chain" || m.Length < 2)
            return ("", "", -1, "");
        var op = (GameMessage)m[0];
        // 主动操作的 Zone 文本没有控制方。交换控制后，同一列的两张卡不能都落在我方。
        if (op == GameMessage.SelectIdleCmd)
        {
            if ((uint)i >= _idle.Length) return ("", "", -1, "");
            var card = _idle[i];
            return (card.Controller == _self ? "A" : "B", card.Location.ToString(), card.Sequence, "");
        }
        if (op == GameMessage.SelectBattleCmd)
        {
            if (m.Length < 4 || i < 0) return ("", "", -1, "");
            int attacks = 3 + m[2] * 11;
            if (attacks >= m.Length || i >= m[2] + m[attacks]) return ("", "", -1, "");
            int index = i < m[2] ? 7 + i * 11 : attacks + 5 + (i - m[2]) * 8;
            if (index + 2 >= m.Length) return ("", "", -1, "");
            return (m[index] == _self ? "A" : "B", ((CardLocation)m[index + 1]).ToString(), m[index + 2], "");
        }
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

        return ("", "", -1, "");
    }

    private static int NthBit(uint bits, int index)
    {
        while (index-- > 0) bits &= bits - 1;
        return BitOperations.TrailingZeroCount(bits);
    }
}
