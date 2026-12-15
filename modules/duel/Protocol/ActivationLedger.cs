using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

// 按传统核心确认的顺序保留每次发动。一次发动不意味着效果已结算，也不推断能否再次发动。
internal sealed class ActivationLedger
{
    private readonly Lock _gate = new();
    private readonly List<EffectActivation> _used = [];
    private readonly ActivationPositions _positions = new();
    private readonly Dictionary<byte, EffectActivation> _pending = [];
    private int _self = -1;

    public event Action<int, EffectActivation>? Confirmed;

    public ImmutableArray<EffectActivation> Snapshot()
    {
        lock (_gate) return [.. _used];
    }

    public (ImmutableArray<EffectActivation> Activations, ImmutableArray<CardIdentity> Instances) Capture()
    {
        lock (_gate) return ([.. _used], _positions.Capture());
    }

    public void Observe(ReadOnlySpan<byte> packet)
    {
        if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg) return;
        var body = packet[2..];
        lock (_gate)
        {
            switch ((GameMessage)packet[1])
            {
                case GameMessage.Start:
                    _self = body is [0 or 1, ..] ? body[0] : -1;
                    _positions.Start(_self, body);
                    goto case GameMessage.NewTurn;
                case GameMessage.NewTurn:
                    _used.Clear();
                    _pending.Clear();
                    _positions.NewTurn();
                    break;
                case GameMessage.Chaining:
                    if (body.Length == 16) Begin(body);
                    else _pending.Clear();
                    break;
                case GameMessage.Chained:
                    if (body.Length != 1) _pending.Clear();
                    else if (_pending.Remove(body[0], out var effect))
                    {
                        if (effect.Index >= 0) _used.Add(effect);
                        Confirmed?.Invoke(body[0], effect);
                        if (effect.Index >= 0) _positions.Confirm(effect.Instance);
                    }
                    break;
                case GameMessage.ChainEnd:
                    _pending.Clear();
                    break;
                default:
                    _positions.Observe((GameMessage)packet[1], body);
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
        if (code <= 0 || _self is not (0 or 1) || body[8] > 1 || link == 0) return;
        // 通用描述也会形成真实连锁。只播确认的卡面，不对实例或效果序号打勾。
        if ((description >> 4) != code)
        {
            _pending[link] = new EffectActivation(body[8] == _self ? "A" : "B", code, -1);
            return;
        }
        // [4..8] 是卡片此刻所在位置，[8..11] 是触发时的控制者与位置，支付费用还可能再次移卡。
        long instance = _positions.Bind(body[4..8], code);
        _pending[link] = new EffectActivation(body[8] == _self ? "A" : "B", code, (int)(description & 15), instance);
    }
}
