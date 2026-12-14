using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

// 只处理本席收到的传统核心公开连锁包。记的是发动历史，不推断结算成功或能否再次发动。
internal sealed class ActivationLedger
{
    private readonly Lock _gate = new();
    private readonly HashSet<EffectActivation> _used = [];
    private readonly Dictionary<byte, EffectActivation> _pending = [];
    private int _self = -1;

    public ImmutableArray<EffectActivation> Snapshot()
    {
        lock (_gate) return [.. _used];
    }

    public void Observe(ReadOnlySpan<byte> packet)
    {
        if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg) return;
        var body = packet[2..];
        lock (_gate)
        {
            switch ((GameMessage)packet[1])
            {
                case GameMessage.Start when body.Length > 0:
                    _self = body[0] & 0x0f;
                    goto case GameMessage.NewTurn;
                case GameMessage.NewTurn:
                    _used.Clear();
                    _pending.Clear();
                    break;
                case GameMessage.Chaining when body.Length == 16:
                    Begin(body);
                    break;
                case GameMessage.Chained when body.Length == 1:
                    if (_pending.Remove(body[0], out var effect)) _used.Add(effect);
                    break;
                case GameMessage.ChainEnd:
                    _pending.Clear();
                    break;
            }
        }
    }

    private void Begin(ReadOnlySpan<byte> body)
    {
        byte link = body[15];
        _pending.Remove(link);
        int code = BinaryPrimitives.ReadInt32LittleEndian(body);
        uint description = BinaryPrimitives.ReadUInt32LittleEndian(body[11..]);
        if (code <= 0 || (description >> 4) != code || _self is not (0 or 1) || body[8] > 1 || link == 0) return;
        _pending[link] = new EffectActivation(body[8] == _self ? "A" : "B", code, (int)(description & 15));
    }
}
