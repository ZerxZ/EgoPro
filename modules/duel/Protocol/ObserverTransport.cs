using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Net;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>观众只发送入座握手。过滤发生在 AgentDuelSession 之前，避免误收询问时自动回复。</summary>
internal sealed class ObserverTransport : INetworkTransport
{
    private readonly InMemoryNetworkTransport _connection;
    private readonly SpectatorTrace _trace;
    private readonly TurnPhase _phase = new();
    public bool AwaitingPhase => _phase.Pending;
    public PileKnowledge Piles { get; } = new();
    public long OpenChainId { get; private set; }
    public ImmutableArray<DuelCue> Cues { get; private set; } = [];
    public void AcknowledgeCues() => Cues = [];
    private readonly record struct Delivery(byte[]? Packet, SpectatorVoice? Voice, ImmutableArray<SeatCards> Seats,
        ImmutableArray<DuelCue> Cues = default, long Chain = 0, bool Pause = false, bool Closed = false, Exception? Error = null);

    private readonly ConcurrentQueue<Delivery>? _timeline;
    private readonly ResolutionTrace? _resolution;
    private long _queuedChain;
    private DuelCue? _strike;

    private readonly LocalHands? _hands;
#if DEBUG
    private readonly DisconnectExercise? _exercise;
#endif
    private ImmutableArray<SeatCards> _queuedSeats = [];
    public ImmutableArray<SeatCards> Seats { get; private set; } = [];

    public ObserverTransport(InMemoryNetworkTransport connection, SpectatorTrace trace, bool playback = false,
        LocalHands? hands = null)
    {
        _connection = connection;
        _trace = trace;
        _hands = hands;
#if DEBUG
        _exercise = DisconnectExercise.Attach(this);
#endif
        if (playback)
        {
            _timeline = new();
            _resolution = new(spectator: true);
        }
        connection.DataReceived += Receive;
        connection.Disconnected += DisconnectedFromRoom;
    }

    public event Action? Connected
    {
        add => _connection.Connected += value;
        remove => _connection.Connected -= value;
    }

    public event Action<Exception?>? Disconnected;
    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _connection.IsConnected;
    public IPAddress RemoteIPAddress => _connection.RemoteIPAddress;
    public bool IsMessageFramed => true;
    public void BeginReceive() => _connection.BeginReceive();
    public void Close(Exception? error = null) => _connection.Close(error);

    public void BeginSend(byte[] data)
    {
        RequireHandshake(data);
        _connection.BeginSend(data);
    }

    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        RequireHandshake(data.Span);
        return _connection.SendAsync(data, cancellationToken);
    }

    private static void RequireHandshake(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty || (CtosMessage)data[0] is not
            (CtosMessage.PlayerInfo or CtosMessage.JoinGame or CtosMessage.HsToObserver))
            throw new InvalidOperationException("观战连接不能提交操作");
    }

    private void Receive(byte[] packet)
    {
        ReleaseStrike(packet);
        // Swap 的原朝向、当时的目标格必须在 AgentBridge 适配和任何后续移动之前读取。
        _resolution?.Observe(packet);
        bool accepted = _trace.Accept(packet, out var voice);
        if (_timeline is null || _resolution is null ||
            packet is not [(byte)StocMessage.GameMsg or (byte)StocMessage.DuelEnd, ..])
        {
            if (accepted) DataReceived?.Invoke(packet);
            return;
        }
        var op = packet.Length >= 2 ? (GameMessage)packet[1] : default;
        // 处理刚开始就可能收到持续无效。等第一条公开后果或处理结束，再把有效的处理提示插在后果前。
        var cues = _resolution.Drain(holdResolve: !accepted && op is not (GameMessage.ChainSolved or GameMessage.ChainEnd));
        if (!cues.IsEmpty && cues[0].Kind == "resolve")
        {
            var step = cues[0];
            _timeline.Enqueue(new(null, null, _queuedSeats, [step], step.ChainId, Pause: true));
            cues = cues.RemoveAt(0);
        }
        bool phase = op == GameMessage.NewPhase && packet is [_, _, not (byte)DuelPhase.Draw, _];
        bool pause = voice.HasValue || !cues.IsEmpty || phase ||
            op is GameMessage.Summoned or GameMessage.SpSummoned or GameMessage.FlipSummoned;
        bool closedChain = _queuedChain != 0 && _resolution.OpenChainId == 0;
        if (closedChain || !cues.IsEmpty) _queuedChain = _resolution.OpenChainId;
        // 房间先通知持牌席，再通知观众。洗手、查询只用于对齐播放位置，原包不进队列或 Agent。
        bool refresh = !accepted && !pause && !closedChain;
        if (refresh && (_hands is null || !HandRefresh(packet))) return;
        var seats = _hands?.Snapshot() ?? [];
        if (refresh && seats == _queuedSeats) return;
        _queuedSeats = seats;
        // 只暂存已脱敏的交锋，下一包即使是被过滤掉的 Waiting 也必须立即放行。
        if (cues is [{ Kind: "strike" }])
        {
            _strike = cues[0];
            return;
        }
        _timeline.Enqueue(new(accepted ? packet : null, voice, seats, cues, _queuedChain, pause || refresh));
#if DEBUG
        _exercise?.OnVoice(voice);
#endif
    }

    private void ReleaseStrike(ReadOnlySpan<byte> following = default)
    {
        if (_strike is not { } strike) return;
        _strike = null;
        var confirmed = _resolution!.ConfirmStrike(strike, following);
        _timeline!.Enqueue(new(null, null, _queuedSeats, [confirmed], _queuedChain, Pause: true));
    }

    private static bool HandRefresh(ReadOnlySpan<byte> packet) => packet is
        [_, (byte)GameMessage.ReloadField, ..] or
        [_, (byte)GameMessage.ShuffleHand, <= 1, _, ..] or
        [_, (byte)GameMessage.UpdateData or (byte)GameMessage.UpdateCard, <= 1, (byte)CardLocation.Hand, ..];

    private void DisconnectedFromRoom(Exception? error)
    {
        ReleaseStrike();
        // 房间发送 DuelEnd 后立即断开。断开通知也要排在已收到的发言、Win 和 DuelEnd 之后。
        if (_timeline is null) Disconnected?.Invoke(error);
        else _timeline.Enqueue(new(null, null, [], Closed: true, Error: error));
    }

    // AgentBridge 每次 Update 会吃完整个缓冲区。只对需要画面的观战分段，
    // 每次送到公开演出、阶段、发言或明牌刷新处为止，避免下一个结果覆盖事件发生时的场面。
    public SpectatorVoice? Advance()
    {
        if (_timeline is null) return null;
        while (true)
        {
#if DEBUG
            if (_exercise?.HoldClose == true && _timeline.TryPeek(out var next) && next.Closed) return null;
#endif
            if (!_timeline.TryDequeue(out var update)) return null;
            if (update.Closed)
            {
                Disconnected?.Invoke(update.Error);
                return null;
            }
            Seats = update.Seats;
            OpenChainId = update.Chain;
            if (!update.Cues.IsDefaultOrEmpty) Cues = Cues.IsEmpty ? update.Cues : Cues.AddRange(update.Cues);
            if (update.Packet != null)
            {
                // 依据回放取出的包，不能读已经提前收到下一回合的 SpectatorTrace。
                _phase.Observe(update.Packet);
                Piles.Observe(update.Packet);
                DataReceived?.Invoke(update.Packet);
            }
            if (update.Pause) return update.Voice;
        }
    }

    public void Dispose()
    {
        _connection.DataReceived -= Receive;
        _connection.Disconnected -= DisconnectedFromRoom;
        _connection.Dispose();
    }
}
