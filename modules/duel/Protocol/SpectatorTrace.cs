using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>来自单独观众连接的公开事件。只有下一回合开始时才把上一回合计为完整回合。</summary>
internal sealed class SpectatorTrace(bool tag)
{
    public TurnOrder Turns { get; } = new(tag);
    private int _start, _turns, _summons, _chains, _attacks, _empty;
    private volatile int _prompts;
    private bool _acted, _end;
    private volatile bool _error;
    private int? _reason;
    private int _drawCards;
    private int _drawTurn;
    private readonly Dictionary<byte, int> _speakers = [];

    // 此函数先于 AgentDuelSession 执行。误发到观众连接的私有包不交给上游自动处理。
    public bool Accept(byte[] packet) => Accept(packet, out _);

    public bool Accept(byte[] packet, out SpectatorVoice? voice)
    {
        voice = null;
        if (SeatMeter.Identify(packet) != Question.None)
        {
            _prompts++;
            return false;
        }
        if (packet is [(byte)StocMessage.DuelEnd, ..]) _end = true;
        if (packet is [(byte)StocMessage.Chat, (byte)PlayerType.Observer, 0, ..] or [(byte)StocMessage.ErrorMsg, ..])
            _error = true;
        // 录像含完整牌序和回复，聊天室和旁路消息同样不进入观察会话。
        if (packet is not [(byte)StocMessage.GameMsg, var op, ..])
            return packet.Length > 0 && (StocMessage)packet[0] is StocMessage.JoinGame or StocMessage.TypeChange
                or StocMessage.DuelStart or StocMessage.DuelEnd;
        switch ((GameMessage)op)
        {
            case GameMessage.Start:
                if (++_start != 1 || packet.Length != 20 || packet[2] is not (0x10 or 0x11)) _error = true;
                else Turns.Start(packet[2] == 0x11);
                break;
            case GameMessage.TagSwap:
                if (!tag || _start != 1 || !TagSwapIsPublic(packet)) _error = true;
                else
                {
                    Turns.Swap(packet[2]);
                    // 倒置牌库时原生核心会写入牌顶。观察端重建区域只需三处数量。
                    packet.AsSpan(7).Clear();
                }
                break;
            case GameMessage.NewTurn:
                if (_start != 1 || packet.Length != 3 || packet[2] > 1)
                {
                    _error = true;
                    break;
                }
                Turns.BeginTurn(packet[2]);
                _speakers.Clear();
                if (_turns > 0 && !_acted) _empty++;
                _turns++;
                _acted = false;
                break;
            case GameMessage.NewPhase:
                // 开局发牌、效果抽牌都不会触发抽卡阶段台词。
                if (packet is [_, _, (byte)DuelPhase.Draw, 0] && _drawTurn != _turns)
                {
                    int actor = Turns.Holder();
                    if (actor < 0) break;
                    _drawTurn = _turns;
                    voice = new(actor, _turns, "draw");
                }
                break;
            case GameMessage.Summoned or GameMessage.SpSummoned or GameMessage.FlipSummoned:
                _summons++;
                _acted = true;
                break;
            case GameMessage.Chaining:
                // 只记触发时的控制者和连锁序号，不保留描述、卡号或当前位置。
                if (packet.Length != 18 || packet[17] == 0) _speakers.Clear();
                else _speakers[packet[17]] = Turns.Holder(packet[10]);
                break;
            case GameMessage.Chained:
                if (packet.Length != 3) _speakers.Clear();
                else if (_speakers.Remove(packet[2], out int seat) && seat >= 0)
                    voice = new(seat, _turns, packet[2] == 1 ? "activate" : "chain");
                _chains++;
                _acted = true;
                break;
            case GameMessage.ChainEnd:
                _speakers.Clear();
                break;
            case GameMessage.Attack:
                _attacks++;
                _acted = true;
                break;
            case GameMessage.Battle:
                // 只由 ResolutionTrace 投影交锋。攻击次数已在宣言时计入，原始攻防数据不转发。
                return false;
            case GameMessage.Draw:
                if (!DrawIsPublic(packet)) _error = true;
                else
                {
                    _drawCards += packet[3];
                    packet.AsSpan(4).Clear();
                }
                break;
            case GameMessage.SwapGraveDeck:
                if (packet is not [_, _, <= 1]) _error = true;
                break;
            case GameMessage.ShuffleSetCard:
                if (!SetCardShuffle.PrepareForAgent(packet)) _error = true;
                break;
            case GameMessage.Swap:
                if (!PublicFieldFaces.PrepareSwapForAgent(packet)) _error = true;
                else _acted = true;
                break;
            case GameMessage.Move:
                if (packet.Length != 18) _error = true;
                else
                {
                    if (packet[11] is (byte)CardLocation.MonsterZone or (byte)CardLocation.SpellZone)
                        _acted = true;
                    if (packet[11] is (byte)CardLocation.Hand or (byte)CardLocation.Deck || !PublicFieldFaces.FaceUp(packet[13]))
                        packet.AsSpan(2, 4).Clear();
                }
                break;
            case GameMessage.PosChange:
                if (packet.Length != 11) _error = true;
                else if (!PublicFieldFaces.FaceUp(packet[10])) packet.AsSpan(2, 4).Clear();
                _acted = true;
                break;
            case GameMessage.Set:
                _acted = true;
                break;
            case GameMessage.Win:
                if (packet.Length != 4 || packet[2] > 2 || _reason.HasValue) _error = true;
                else _reason = packet[3];
                break;
        }
        if (_error || _prompts != 0) return false;
        // 只放行构建公开盘面所需的消息。战报计数已在上面完成，不转发提示、确认手牌或自定义载荷。
        return (GameMessage)op switch
        {
            GameMessage.UpdateData or GameMessage.UpdateCard => packet.Length >= 4 &&
                (CardLocation)packet[3] is CardLocation.MonsterZone or CardLocation.SpellZone,
            GameMessage.Start or GameMessage.TagSwap or GameMessage.NewTurn or GameMessage.NewPhase or
            GameMessage.Draw or GameMessage.Damage or GameMessage.PayLpCost or GameMessage.Recover or
            GameMessage.LpUpdate or GameMessage.Move or GameMessage.PosChange or GameMessage.ShuffleSetCard or
            GameMessage.SwapGraveDeck or GameMessage.Swap or GameMessage.Win => true,
            _ => false
        };
    }

    // 原生协议抽卡帧为 STOC、MSG、队伍、数量和卡号数组。最高位只用于已公开的抽卡。
    internal static bool DrawIsPublic(ReadOnlySpan<byte> packet) =>
        packet.Length >= 4 && packet[2] <= 1 && PublicCodes(packet[4..], packet[3]);

    // 交接时额外与手牌紧随 4 字节的牌顶信息。两区均只允许未知或显式公开的卡。
    internal static bool TagSwapIsPublic(ReadOnlySpan<byte> packet) =>
        packet.Length >= 11 && packet[2] <= 1 && packet[5] <= packet[4] &&
        PublicCodes(packet[11..], packet[4] + packet[6]);

    private static bool PublicCodes(ReadOnlySpan<byte> codes, int count)
    {
        if (codes.Length != count * 4) return false;
        for (int i = 0; i < codes.Length; i += 4)
        {
            uint code = BinaryPrimitives.ReadUInt32LittleEndian(codes[i..]);
            if (code != 0 && (code & 0x80000000u) == 0) return false;
        }
        return true;
    }

    public static void ValidateView(AgentObservation view)
    {
        if (view.HasPendingAction || view.PendingPrompt != null || view.OwnSubmittedDeckList is { Count: > 0 })
            throw new InvalidDataException("观众收到参赛席位数据");
        if (view.State is AgentSessionState.InDuel or AgentSessionState.DuelEnded && !view.IsObserver)
            throw new InvalidDataException("观众占用了参赛席位");
        if (Leaks(view.SelfSide) || Leaks(view.OpponentSide))
            throw new InvalidDataException("隐藏卡片含有公开身份");
    }

    public void Check(AgentObservation view)
    {
        if (_error || _prompts != 0) throw new InvalidDataException("观众连接出现异常帧或操作询问");
        ValidateView(view);
    }

    private static bool Leaks(AgentFieldSideView side) =>
        side.Hand.Concat(side.MonsterZone).Concat(side.SpellZone).Any(c => c.IsHidden && c.Code > 0);

    public DuelReport Finish(AgentObservation view, SeatReport[] seats)
    {
        ValidateView(view);
        if (_start != 1 || !_end || _drawCards == 0 || _turns == 0 || _prompts != 0 || _error ||
            _turns != view.TurnCount || Turns.Actor(_turns, view.CurrentTurnOwner == "self" ? "A" : "B") < 0 ||
            view.State != AgentSessionState.DuelEnded || _reason is not (1 or 2 or >= 0x10))
            throw new InvalidDataException($"未收到正常终场 start={_start} end={_end} turn={_turns} reason={_reason} prompts={_prompts} error={_error}");
        if (seats.Any(s => s.Requests != s.Replies || s.Pending != "None"))
            throw new InvalidDataException("终场仍有未完成的席位询问");
        var outcome = view.DuelResult switch
        {
            "Victory" => Outcome.TeamA,
            "Defeat" => Outcome.TeamB,
            "Draw" => Outcome.Draw,
            _ => throw new InvalidDataException("观众没有收到胜负信息")
        };
        return new DuelReport(view.SessionId, outcome, _reason.Value, _turns, view.SelfSide.LifePoints,
            view.OpponentSide.LifePoints, _summons, _chains, _attacks, _empty, _turns - 1, _drawCards, _prompts, seats,
            Turns.FirstTeam);
    }
}
