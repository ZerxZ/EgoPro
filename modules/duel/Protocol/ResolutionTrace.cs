using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>按席位收件顺序追踪公开过程。观众不接入真人席的卡片实例账本。</summary>
internal sealed class ResolutionTrace(bool spectator = false)
{
    private const int ReasonDestroy = 0x1;
    private const int ReasonRule = 0x400;
    private readonly PublicFieldFaces _faces = new();
    private readonly List<DuelCue> _events = [];
    private readonly List<DuelCue> _targets = [];
    private readonly Dictionary<int, EffectActivation?> _chain = [];
    private readonly HashSet<int> _voided = [];
    private readonly List<int> _finished = [];
    // 同一帧可以先改写 LP 再伤害。按协议原始双方记账，双打换手不换 LP。
    private readonly int?[] _life = new int?[2];
    private int _self = -1;
    private int _building;
    private EffectActivation? _announcement;
    private (string Zone, int Slot) _origin = ("", -1);
    private int _resolving;
    private long _sequence;

    public long OpenChainId { get; private set; }
    public ChainResponse? ResponseTo { get; private set; }
    public EffectActivation? ResolvingEffect =>
        _building == 0 && _resolving > 0 ? _chain.GetValueOrDefault(_resolving) : null;
    private int CurrentLink => _building != 0 ? _building : _resolving;

    public ImmutableArray<DuelCue> Drain(bool holdResolve = false)
    {
        if (_events.Count == 0 || holdResolve && _events is [{ Kind: "resolve" }]) return [];
        ImmutableArray<DuelCue> result = [.. _events];
        _events.Clear();
        return result;
    }

    private string Team(byte player) => player == _self ? "A" : "B";

    public void Confirm(int link, EffectActivation effect)
    {
        if (link != _building || OpenChainId == 0) return;
        _chain[link] = effect;
        ChainStep("activate", link);
        // 对象可能在上一次快照后离场或翻面。冻结公开事件，不回查当前场格。
        if (!spectator) ResponseTo = new(_events[^1], [.. _targets]);
        _events.AddRange(_targets);
        _targets.Clear();
        _building = 0;
    }

    public void Observe(ReadOnlySpan<byte> packet, ReadOnlySpan<byte> following = default)
    {
        if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg) return;
        var body = packet[2..];
        var message = (GameMessage)packet[1];
        if (message == GameMessage.Start)
        {
            _self = spectator
                ? body.Length == 18 && body[0] is 0x10 or 0x11 ? body[0] & 1 : -1
                : body is [0 or 1, ..] ? body[0] : -1;
            _sequence = 0;
            _events.Clear();
            ClearChain();
            Array.Clear(_life);
            if (body.Length == 18)
            {
                _life[0] = KnownLife(BinaryPrimitives.ReadInt32LittleEndian(body[2..]));
                _life[1] = KnownLife(BinaryPrimitives.ReadInt32LittleEndian(body[6..]));
            }
        }
        if (_self < 0) return;
        _faces.Observe(message, body);
        switch (message)
        {
            case GameMessage.Chaining:
                ResponseTo = null;
                // 费用在 Chaining 和 Chained 之间就可能触发一次快照。确认前不展示发动卡号。
                _building = body.Length == 16 && body[8] <= 1 ? body[15] : 0;
                if (_building > 0 && OpenChainId == 0) OpenChainId = ++_sequence;
                _origin = _building > 0 && PublicFieldFaces.IsField(body[8..11])
                    ? (((CardLocation)body[9]).ToString(), body[10]) : ("", -1);
                _announcement = spectator && _building > 0 ? AnnouncedEffect(body) : null;
                _targets.Clear();
                break;
            case GameMessage.BecomeTarget:
                Targets(body);
                break;
            case GameMessage.Chained:
                // 真人席已由实例账本确认。观众只认房间广播的连锁确认，不能把询问当成发动。
                if (body.Length == 1 && _building > 0 && body[0] == _building)
                {
                    if (_announcement is { } effect) Confirm(_building, effect);
                    else _chain[_building] = null;
                }
                else if (body.Length == 1 && body[0] != _building) break;
                _building = 0;
                _announcement = null;
                _targets.Clear();
                break;
            case GameMessage.ChainSolving:
                ResponseTo = null;
                // 旧核心仍会进入失效环的处理步骤。发动无效时还可能跳过 ChainSolved。
                _resolving = body.Length == 1 && _chain.ContainsKey(body[0]) && !_voided.Contains(body[0])
                    ? body[0] : 0;
                if (_resolving != 0 && (spectator || _chain.Count > 1)) ChainStep("resolve", _resolving);
                break;
            case GameMessage.ChainNegated or GameMessage.ChainDisabled when body.Length == 1:
                if (!_chain.ContainsKey(body[0]) || !_voided.Add(body[0])) break;
                if (_resolving == body[0])
                {
                    // 持续无效可能在开始处理后才由核心报告，尚未送出的正常处理不应播放。
                    _events.RemoveAll(c => c.Kind == "resolve" && c.Link == _resolving && c.ChainId == OpenChainId);
                    _resolving = 0;
                }
                ChainStep(message == GameMessage.ChainNegated ? "negated" : "disabled", body[0]);
                break;
            case GameMessage.ChainSolved:
                if (_resolving != 0 && body.Length == 1 && body[0] == _resolving && !_finished.Contains(_resolving))
                    _finished.Add(_resolving);
                if (body.Length != 1 || body[0] == _resolving) _resolving = 0;
                break;
            case GameMessage.ReloadField or GameMessage.Win:
                Array.Clear(_life);
                ClearChain();
                break;
            case GameMessage.ChainEnd or GameMessage.NewTurn:
                ClearChain();
                break;
            case GameMessage.Move when body.Length == 16:
                if (body[5] == body[9])
                    Control(body, body[8..], body[11]);
                else Depart(body);
                break;
            case GameMessage.Swap when body.Length == 16:
                // 同区交换保留卡片各自的表示形式。包中另一个位置的朝向属于另一张卡。
                Control(body, body[12..], body[7]);
                Control(body[8..], body[4..], body[15]);
                break;
            case GameMessage.Attack when body.Length == 8:
                Combat("attack", body[..4], body[4..]);
                break;
            case GameMessage.Battle when body.Length == 26:
                // 经典 MSG_BATTLE 每方为位置 4、攻防 8、判毁 1。判毁不等于已离场。
                // 只有本包确认交锋，不能从宣言、进入伤害步骤或扣血推断命中。
                Combat("strike", body[..13], body[13..], following);
                break;
            case GameMessage.Damage or GameMessage.PayLpCost or GameMessage.Recover or GameMessage.LpUpdate:
                LifeChange(message, body);
                break;
        }
    }

    private static int? KnownLife(long value) => value is >= 0 and <= int.MaxValue ? (int)value : null;

    private void LifeChange(GameMessage message, ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty || body[0] > 1)
        {
            Array.Clear(_life);
            return;
        }
        byte side = body[0];
        int amount = body.Length == 5 ? BinaryPrimitives.ReadInt32LittleEndian(body[1..]) : -1;
        if (amount < 0)
        {
            _life[side] = null;
            return;
        }
        if (message == GameMessage.LpUpdate)
        {
            _life[side] = amount;
            return;
        }
        if (amount == 0) return;
        var kind = message switch { GameMessage.Damage => "damage", GameMessage.Recover => "recover", _ => "cost" };
        int? before = _life[side];
        if (before is int lp)
            _life[side] = message == GameMessage.Recover ? KnownLife((long)lp + amount) : Math.Max(0, lp - amount);
        Consequence(new(kind, Team(side), Amount: amount)
        {
            Depleted = message == GameMessage.Damage && Depletes(before, amount)
        });
    }

    private static bool Depletes(int? before, int amount) => before is > 0 && amount >= before.Value;

    // MSG_DAMAGE 不带原因。只看紧邻的完整伤害包，反伤不为攻击方蓄势，LP 留给伤害本帧更新。
    public DuelCue ConfirmStrike(DuelCue strike, ReadOnlySpan<byte> following)
    {
        if (strike.Kind != "strike" || following is not
            [(byte)StocMessage.GameMsg, (byte)GameMessage.Damage, 0 or 1, _, _, _, _]) return strike;
        byte side = following[2];
        if (strike.DestinationSide != Team(side) || strike.Side == strike.DestinationSide) return strike;
        return strike with { FinalBlow = Depletes(_life[side], BinaryPrimitives.ReadInt32LittleEndian(following[3..])) };
    }

    private void Combat(string kind, ReadOnlySpan<byte> attacker, ReadOnlySpan<byte> defender,
        ReadOnlySpan<byte> following = default)
    {
        static bool Monster(ReadOnlySpan<byte> loc) =>
            loc[0] <= 1 && loc[1] == (byte)CardLocation.MonsterZone && loc[2] < 7;

        // 直攻的整段防守方数据为零。位置无效时不能误导为直攻。
        bool direct = !defender.ContainsAnyExcept((byte)0);
        if (!Monster(attacker) || !direct && !Monster(defender)) return;
        // 攻击对象可能在宣言后改变或翻开。两次都取当下公开的场格，绝不回填早先的宣言。
        var cue = new DuelCue(kind, Team(attacker[0]), "MonsterZone", attacker[2], _faces.At(attacker),
            TargetSlot: direct ? -1 : defender[2], DestinationSide: direct ? Team((byte)(1 - attacker[0])) : Team(defender[0]),
            TargetCode: direct ? 0 : _faces.At(defender))
        {
            TargetDefending = (CardPosition)defender[3] is CardPosition.FaceUpDefence or CardPosition.FaceDownDefence
        };
        Consequence(ConfirmStrike(cue, following));
    }

    // MSG_CHAINING 由房间向全员公开。触发位置只允许场格，不保存手牌序号、私有区域或描述文本。
    private EffectActivation AnnouncedEffect(ReadOnlySpan<byte> body)
    {
        int code = Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(body));
        uint description = BinaryPrimitives.ReadUInt32LittleEndian(body[11..]);
        int index = code > 0 && description >> 4 == code ? (int)(description & 15) : -1;
        return new(Team(body[8]), code, index);
    }

    private void ClearChain()
    {
        ResponseTo = null;
        OpenChainId = 0;
        _building = _resolving = 0;
        _announcement = null;
        _origin = ("", -1);
        _chain.Clear();
        _voided.Clear();
        _finished.Clear();
        _targets.Clear();
    }

    private void ChainStep(string kind, int link)
    {
        var (zone, slot) = kind == "activate" ? _origin : ("", -1);
        if (_chain.TryGetValue(link, out var entry) && entry is { } effect)
            _events.Add(new(kind, effect.Side, zone, slot, effect.Code, link, Activation: effect, ChainId: OpenChainId)
            {
                ResolvingLink = _resolving,
                FinishedLinks = [.. _finished]
            });
    }

    private void Consequence(DuelCue cue) =>
        _events.Add(CurrentLink == 0 ? cue : cue with { Link = CurrentLink, ChainId = OpenChainId });

    private void Targets(ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty || body.Length != 1 + body[0] * 4) return;
        for (int i = 1; i < body.Length; i += 4)
        {
            if (!PublicFieldFaces.IsField(body[i..])) continue;
            var target = new DuelCue("target", Team(body[i]), ((CardLocation)body[i+1]).ToString(), body[i+2],
                _faces.At(body[i..]), Link: CurrentLink, ChainId: OpenChainId);
            if (_building > 0) _targets.Add(target);
            else if (_resolving > 0) _events.Add(target);
        }
    }

    private void Control(ReadOnlySpan<byte> card, ReadOnlySpan<byte> to, byte finalPosition)
    {
        var from = card[4..];
        if (!PublicFieldFaces.IsField(from) || !PublicFieldFaces.IsField(to) ||
            from[0] == to[0] || from[1] != to[1]) return;
        // 两端都公开时才显示消息自身的卡号。不能从旧场格补回未知卡或里侧卡。
        int code = PublicFieldFaces.FaceUp(finalPosition) ? PublicFieldFaces.Visible(card, from[3]) : 0;
        string zone = ((CardLocation)from[1]).ToString();
        Consequence(new("control", Team(from[0]), zone, from[2], code, Destination: zone,
            TargetSlot: to[2], DestinationSide: Team(to[0]))
        {
            TargetDefending = (CardPosition)finalPosition is CardPosition.FaceUpDefence or CardPosition.FaceDownDefence
        });
    }

    private void Depart(ReadOnlySpan<byte> body)
    {
        if (!PublicFieldFaces.IsField(body[4..]) || PublicFieldFaces.IsField(body[8..])) return;
        var source = (CardLocation)body[5];
        var dest = (CardLocation)body[9];
        int reason = BinaryPrimitives.ReadInt32LittleEndian(body[12..]);
        bool broken = (reason & ReasonDestroy) != 0;
        // 传统核心在整条链末用 REASON_RULE 清理通常魔陷。被效果送墓和支付代价要保留。
        if (source == CardLocation.SpellZone && dest == CardLocation.Grave && reason == ReasonRule) return;
        int code = PublicFieldFaces.FaceUp(body[7]) ? BinaryPrimitives.ReadInt32LittleEndian(body) : 0;
        string zone = dest is CardLocation.Grave or CardLocation.Hand or CardLocation.Removed
            or CardLocation.Deck or CardLocation.Extra ? dest.ToString() : "";
        Consequence(new(broken ? "destroy" : "depart", Team(body[4]), source.ToString(), body[6],
            Math.Max(0, code), Destination: zone, DestinationSide: zone.Length > 0 && body[8] <= 1 ? Team(body[8]) : ""));
    }
}
