using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>真人席收件顺序。只保留已公开的过程，绝不把选牌候选或未公开的卡号带进战报。</summary>
internal sealed class ResolutionTrace
{
    private const int ReasonDestroy = 0x1;
    private const int ReasonRule = 0x400;
    private readonly PublicFieldFaces _faces = new();
    private readonly List<DuelCue> _events = [];
    private readonly List<DuelCue> _targets = [];
    private readonly Dictionary<int, EffectActivation?> _chain = [];
    private readonly HashSet<int> _voided = [];
    private readonly List<int> _finished = [];
    private int _self = -1;
    private int _building;
    private int _resolving;
    private long _sequence;

    public long OpenChainId { get; private set; }
    public EffectActivation? ResolvingEffect =>
        _building == 0 && _resolving > 0 ? _chain.GetValueOrDefault(_resolving) : null;
    private int CurrentLink => _building != 0 ? _building : _resolving;

    public ImmutableArray<DuelCue> Drain()
    {
        if (_events.Count == 0) return [];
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
        _events.AddRange(_targets);
        _targets.Clear();
        _building = 0;
    }

    public void Observe(ReadOnlySpan<byte> packet)
    {
        if (packet.Length < 2 || packet[0] != (byte)StocMessage.GameMsg) return;
        var body = packet[2..];
        var message = (GameMessage)packet[1];
        if (message == GameMessage.Start)
        {
            _self = body is [0 or 1, ..] ? body[0] : -1;
            _sequence = 0;
            _events.Clear();
            ClearChain();
        }
        if (_self < 0) return;
        _faces.Observe(message, body);
        switch (message)
        {
            case GameMessage.Chaining:
                // 费用在 Chaining 和 Chained 之间就可能触发一次快照。先分配序号，不读取发动卡号。
                _building = body.Length == 16 && body[8] <= 1 ? body[15] : 0;
                if (_building > 0 && OpenChainId == 0) OpenChainId = ++_sequence;
                _targets.Clear();
                break;
            case GameMessage.BecomeTarget:
                Targets(body);
                break;
            case GameMessage.Chained:
                // 能匹配描述的环已由账本调用 Confirm。其余环只记编号，不猜测卡名或效果。
                if (body.Length == 1 && _building > 0 && body[0] == _building) _chain[_building] = null;
                else if (body.Length == 1 && body[0] != _building) break;
                _building = 0;
                _targets.Clear();
                break;
            case GameMessage.ChainSolving:
                // 旧核心仍会进入失效环的处理步骤。发动无效时还可能跳过 ChainSolved。
                _resolving = body.Length == 1 && _chain.ContainsKey(body[0]) && !_voided.Contains(body[0])
                    ? body[0] : 0;
                if (_resolving != 0 && _chain.Count > 1) ChainStep("resolve", _resolving);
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
            case GameMessage.ChainEnd or GameMessage.NewTurn or GameMessage.ReloadField or GameMessage.Win:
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
            case GameMessage.Attack when body.Length == 8 && body[0] < 2 &&
                body[1] == (byte)CardLocation.MonsterZone && body[2] < 7:
                int target = body[4] == 1 - body[0] && body[5] == (byte)CardLocation.MonsterZone && body[6] < 7
                    ? body[6] : -1;
                Consequence(new("attack", Team(body[0]), "MonsterZone", body[2], _faces.At(body),
                    TargetSlot: target, TargetCode: target < 0 ? 0 : _faces.At(body[4..])));
                break;
            case GameMessage.Damage or GameMessage.PayLpCost or GameMessage.Recover when body.Length == 5 && body[0] < 2:
                var kind = message switch { GameMessage.Damage => "damage", GameMessage.Recover => "recover", _ => "cost" };
                int amount = BinaryPrimitives.ReadInt32LittleEndian(body[1..]);
                if (amount > 0) Consequence(new(kind, Team(body[0]), Amount: amount));
                break;
        }
    }

    private void ClearChain()
    {
        OpenChainId = 0;
        _building = _resolving = 0;
        _chain.Clear();
        _voided.Clear();
        _finished.Clear();
        _targets.Clear();
    }

    private void ChainStep(string kind, int link)
    {
        if (_chain.TryGetValue(link, out var entry) && entry is { } effect)
            _events.Add(new(kind, effect.Side, Code: effect.Code, Link: link, Activation: effect, ChainId: OpenChainId)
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
