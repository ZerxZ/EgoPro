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
    private readonly record struct Delivery(byte[]? Packet, SpectatorVoice? Voice, ImmutableArray<SeatCards> Seats,
        bool Closed = false, Exception? Error = null);

    private readonly ConcurrentQueue<Delivery>? _timeline;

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
        if (playback) _timeline = new();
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
        bool accepted = _trace.Accept(packet, out var voice);
        if (_timeline is null || packet is not [(byte)StocMessage.GameMsg or (byte)StocMessage.DuelEnd, ..])
        {
            if (accepted) DataReceived?.Invoke(packet);
            return;
        }
        // 房间先通知持牌席，再通知观众。洗手、查询只用于对齐播放位置，原包不进队列或 Agent。
        if (!accepted && voice is null && (_hands is null || !HandRefresh(packet))) return;
        var seats = _hands?.Snapshot() ?? [];
        if (!accepted && voice is null && seats == _queuedSeats) return;
        _queuedSeats = seats;
        _timeline.Enqueue(new(accepted ? packet : null, voice, seats));
#if DEBUG
        _exercise?.OnVoice(voice);
#endif
    }

    private static bool HandRefresh(ReadOnlySpan<byte> packet) => packet is
        [_, (byte)GameMessage.ReloadField, ..] or
        [_, (byte)GameMessage.ShuffleHand, <= 1, _, ..] or
        [_, (byte)GameMessage.UpdateData or (byte)GameMessage.UpdateCard, <= 1, (byte)CardLocation.Hand, ..];

    private void DisconnectedFromRoom(Exception? error)
    {
        // 房间发送 DuelEnd 后立即断开。断开通知也要排在已收到的发言、Win 和 DuelEnd 之后。
        if (_timeline is null) Disconnected?.Invoke(error);
        else _timeline.Enqueue(new(null, null, [], Closed: true, Error: error));
    }

    // AgentBridge 每次 Update 会吃完整个缓冲区。只对需要画面的观战分段，
    // 每次送到发言或明牌刷新处为止，防止下一次抽卡覆盖刚洗好的手牌。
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
            if (update.Packet != null)
            {
                // 依据回放取出的包，不能读已经提前收到下一回合的 SpectatorTrace。
                _phase.Observe(update.Packet);
                Piles.Observe(update.Packet);
                DataReceived?.Invoke(update.Packet);
            }
            if (update.Voice.HasValue || update.Packet is null) return update.Voice;
        }
    }

    public void Dispose()
    {
        _connection.DataReceived -= Receive;
        _connection.Disconnected -= DisconnectedFromRoom;
        _connection.Dispose();
    }
}
