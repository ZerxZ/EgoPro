using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel.Cards;
using EgoPro.Duel.Protocol;
using YGOProSharp.AgentBridge;
using YdkDeckData = YGOProSharp.Core.YdkDeckData;
using YGOProSharp.Protocol;

namespace EgoPro.Duel.Room;

/// <summary>真人席独立收发。每次向界面发出的询问有单独票据，核心要求重选时也换票。</summary>
internal sealed class PlayerSeat(ChannelReader<PlayerReply> replies, Action<PlayerFrame> publish,
    PartnerMode? mode = null, PlayerSeat? owner = null)
{
    public PartnerMode? Mode => mode;
    public PlayerSeat PartnerSeat() => new(replies, publish, mode, this);
    private readonly PlayerBoard _board = new(mode.HasValue);
    private PartnerGuard? _guard;
    private ArenaCatalog? _catalog;
    private PlayerConnection? _connection;
    private long _sequence;
    private long _ticket;
    private long _event = -1;
    private long? _lastSubmitted;

    public AgentDuelSession Join(string id, InMemoryNetworkTransport transport, ArenaCatalog catalog, uint version,
        LocalHands? hands = null, PartnerGuard? guard = null)
    {
        _connection = new PlayerConnection(transport, _board, hands, guard);
        _guard = guard;
        _catalog = catalog;
        var session = new AgentDuelSession(id, Guid.Empty, owner == null ? "决斗者" : "搭档", "local", "", _connection,
            () => catalog.Named, version, joinAsObserver: false, extendedJoinGame: true);
        session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false);
        return session;
    }

    public static async Task ReadyAsync(AgentDuelSession session, Deck deck, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var sent = session.SubmitDeck(new YdkDeckData(deck.Name, deck.Main, deck.Extra, [], []));
        if (!sent.Ok) throw new InvalidDataException(sent.Message);
        var ready = await session.SetReadyAsync(true, startIfHost: true, cancellationToken: token);
        if (!ready.Ok) throw new InvalidDataException(ready.Message);
    }

    public async Task<bool> StepAsync(AgentDuelSession session, PlayerInput input, CancellationToken token)
    {
        ReadCheckpoints(session, token);
        var state = session.GetObservation(AgentObservationDetail.None);
        if (state.State == AgentSessionState.Disconnected)
            throw new DuelDisconnectedException();
        if (state.State != AgentSessionState.InDuel) return false;
        if (state.LastEventSeq == _event && !state.HasPendingAction) return false;

        var view = session.GetObservation(AgentObservationDetail.Full);
        _event = view.LastEventSeq;
        if (_board.AwaitingTurn(view)) return false;
        var prompt = view.PendingPrompt;
        // MSG_RETRY 会恢复原生询问。即使中间一次快照已取走错误文本，也要标明要求重选。
        string? error = prompt != null && (prompt.PromptId == _lastSubmitted ||
            state.LastError != null || view.LastError != null) ? "error.choice" : null;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            long ticket = prompt == null ? 0 : ++(owner ?? this)._ticket;
            var frame = Capture(view, ticket, error);
            var (automatic, cost) = PartnerPolicy.Review(frame, _catalog!.Book);
            if (cost != null) frame = frame with { SharedCost = cost };
            if (!automatic && (owner == null || prompt != null)) publish(frame);
            if (prompt is null) return false;

            int[]? reply = automatic ? [frame.Suggested] : await input.ReadAsync(replies, view.SessionId, ticket, token);
            if (reply == null || input.Closed) return true;
            var submission = _connection!.Reply(session, prompt.PromptId, frame.Prompt!, reply, token);
            if (submission == null)
            {
                error = "error.choice";
                continue;
            }
            var result = await submission;
            if (result.Success || result.StopReason is "stale_prompt" or "no_open_prompt")
            {
                if (result.Success) _lastSubmitted = prompt.PromptId;
                _event = -1;
                return true;
            }
            error = "error.choice";
        }
    }

    private PlayerFrame Capture(AgentObservation view, long ticket, string? error)
    {
        var team = owner ?? this;
        var frame = _board.Capture(view, ++team._sequence, ticket, error);
        // 共享演出只从 A1 送出一次。A2 独有的询问必须使用自己的候选和协议位置。
        if (owner != null && frame.Prompt == null) return frame;
        var partner = _connection!.Partner;
        if (owner != null)
            frame = frame with
            {
                Opening = null, Cues = [], Reviewing = _guard != null, Manual = _guard?.Manual == true,
                Proposal = error == null && _guard != null ? _guard.Propose(frame.Prompt!) : []
            };
        if (owner == null && frame.LocalSeat == 1)
            frame = frame with { Hand = partner is { Active: true } p ? p.Hand : [], Extra = [] };
        return frame with { Partner = partner };
    }

    private void ReadCheckpoints(AgentDuelSession session, CancellationToken token)
    {
        while (_connection!.Advance())
        {
            token.ThrowIfCancellationRequested();
            var view = session.GetObservation(AgentObservationDetail.Full);
            if (view.HasPendingAction) break;
            if (view.State != AgentSessionState.InDuel || _board.AwaitingTurn(view)) continue;
            _event = view.LastEventSeq;
            var frame = Capture(view, 0, null);
            if (owner == null) publish(frame);
        }
    }

    public bool ReceivedEnd(AgentDuelSession session, CancellationToken token)
    {
        ReadCheckpoints(session, token);
        return session.GetObservation(AgentObservationDetail.None).State == AgentSessionState.DuelEnded;
    }

    // 真人固定为大厅 A 队，结算再用本人视角核对公开终场。
    public DuelReport Finish(AgentObservation view, DuelReport report)
    {
        var winner = view.DuelResult switch
        {
            "Victory" => Outcome.TeamA,
            "Defeat" => Outcome.TeamB,
            "Draw" => Outcome.Draw,
            _ => throw new InvalidDataException("真人席未收到终场结果")
        };
        publish(Capture(view, 0, null));
        return report with { Winner = winner, TeamALp = view.SelfSide.LifePoints, TeamBLp = view.OpponentSide.LifePoints };
    }
}
