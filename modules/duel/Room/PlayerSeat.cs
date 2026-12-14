using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel.Cards;
using EgoPro.Duel.Protocol;
using YGOProSharp.AgentBridge;
using YdkDeckData = YGOProSharp.Core.YdkDeckData;
using YGOProSharp.Protocol;

namespace EgoPro.Duel.Room;

/// <summary>真人席独立收发。每次向界面发出的询问有单独票据，核心要求重选时也换票。</summary>
internal sealed class PlayerSeat(ChannelReader<PlayerReply> replies, Action<PlayerFrame> publish)
{
    private readonly PlayerBoard _board = new();
    private PlayerConnection? _connection;
    private long _sequence;
    private long _ticket;
    private long _event = -1;
    private long? _lastSubmitted;

    public AgentDuelSession Join(string id, InMemoryNetworkTransport transport, ArenaCatalog catalog, uint version)
    {
        _connection = new PlayerConnection(transport, _board);
        var session = new AgentDuelSession(id, Guid.Empty, "决斗者", "local", "", _connection,
            () => catalog.Named, version, joinAsObserver: false, extendedJoinGame: true);
        session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false);
        return session;
    }

    public static async Task ReadyAsync(AgentDuelSession session, Deck deck, CancellationToken token)
    {
        if (!await session.WaitUntilJoinedAsync(TimeSpan.FromSeconds(8), token))
            throw new TimeoutException("真人席未入座");
        var sent = session.SubmitDeck(new YdkDeckData(deck.Name, deck.Main, deck.Extra, [], []));
        if (!sent.Ok) throw new InvalidDataException(sent.Message);
        var ready = await session.SetReadyAsync(true, startIfHost: true, cancellationToken: token);
        if (!ready.Ok) throw new InvalidDataException(ready.Message);
    }

    public async Task<bool> StepAsync(AgentDuelSession session, CancellationToken token)
    {
        var state = session.GetObservation(AgentObservationDetail.None);
        if (state.State == AgentSessionState.Disconnected)
            throw new InvalidDataException("真人席在终场前断线");
        if (state.State != AgentSessionState.InDuel) return false;
        if (state.LastEventSeq == _event && !state.HasPendingAction) return false;

        var view = session.GetObservation(AgentObservationDetail.Full);
        _event = view.LastEventSeq;
        var prompt = view.PendingPrompt;
        // MSG_RETRY 会恢复原生询问。即使中间一次快照已取走错误文本，也要标明要求重选。
        string? error = prompt != null && (prompt.PromptId == _lastSubmitted ||
            state.LastError != null || view.LastError != null) ? "error.choice" : null;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            long ticket = prompt == null ? 0 : ++_ticket;
            var frame = _board.Capture(view, ++_sequence, ticket, error);
            publish(frame);
            if (prompt is null) return false;

            var reply = await ReadAsync(view.SessionId, ticket, token);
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

    private async Task<int[]> ReadAsync(string session, long ticket, CancellationToken token)
    {
        while (true)
        {
            var reply = await replies.ReadAsync(token);
            if (reply.Session == session && reply.PromptId == ticket)
                return [.. reply.Indices];
        }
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
        publish(_board.Capture(view, ++_sequence, 0, null));
        return report with { Winner = winner, TeamALp = view.SelfSide.LifePoints, TeamBLp = view.OpponentSide.LifePoints };
    }
}
