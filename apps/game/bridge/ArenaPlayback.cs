using System.Collections.Immutable;
using EgoPro.Duel;
using EgoPro.Lobby;

namespace EgoPro.Game;

internal sealed record ArenaStatus(string State, ImmutableArray<int> Waiting, int Seconds, int Buffered);
internal sealed record ArenaFault(string Key, ImmutableArray<int> Waiting, int Seconds, SpectatorFrame? Last);
internal sealed record ArenaUpdate(SpectatorFrame? Frame = null, DuelReport? Report = null,
    ImmutableArray<ArenaSeat> Seats = default, ArenaFault? Fault = null, ImmutableArray<SeatCards> Hands = default);

/// <summary>原生进度不占用播放帧。暂停只停止消费，故障优先于未播放的帧，正常结算排在最后。</summary>
internal sealed class ArenaPlayback(ImmutableArray<ArenaSeat> seats, TimeProvider clock)
{
    public ArenaPlayback(ImmutableArray<ArenaSeat> seats) : this(seats, TimeProvider.System) { }

    // 每次发动、处理和移动都独立切帧。为长局保留约百回合的空间，按实际入队量分配。
    internal const int Capacity = 4096;
    private readonly Lock _sync = new();
    private readonly Queue<ArenaUpdate> _frames = new();
    private readonly long _started = clock.GetTimestamp();
    private long _lastSignal = clock.GetTimestamp();
    private SpectatorProgress? _progress;
    private SpectatorFrame? _last;
    private ArenaUpdate? _ending;
    private bool _finished;
    public bool Interrupted { get { lock (_sync) return _ending?.Fault != null; } }

    public ArenaStatus Status
    {
        get
        {
            lock (_sync)
            {
                if (_ending?.Fault is { } fault)
                    return new("fault", fault.Waiting, fault.Seconds, 0);
                if (_finished)
                    return new("playback", [], 0, _frames.Count);
                var waiting = _progress?.WaitingSeats ?? [];
                var elapsed = (_progress?.WaitTime ?? TimeSpan.Zero) + clock.GetElapsedTime(_lastSignal);
                var state = _frames.Count > 0 ? "playback" : waiting.IsEmpty ? "protocol" : "ai";
                return new(state, waiting, (int)elapsed.TotalSeconds, _frames.Count);
            }
        }
    }

    public void Progress(SpectatorProgress progress)
    {
        lock (_sync)
        {
            if (_finished) return;
            _progress = progress;
            _lastSignal = clock.GetTimestamp();
        }
    }

    // 房间正常每 200 ms 发布进度。同步原生调用若阻塞，房间自己的 12 秒检查也可能无法执行。
    // 由观战主线程轮询兜底，不将最后一次采样中的待答席判为故障来源。
    public bool TryExpire()
    {
        lock (_sync)
        {
            if (_finished) return false;
            var elapsed = clock.GetElapsedTime(_lastSignal);
            if (elapsed < TimeSpan.FromSeconds(15)) return false;
            Interrupt(new("error.arena_protocol_timeout", [], (int)elapsed.TotalSeconds, _last));
            return true;
        }
    }

    public void Publish(SpectatorFrame frame) => Enqueue(frame, []);
    public void PublishLocal(LocalWatchFrame frame) => Enqueue(frame.Board, frame.Seats);

    private void Enqueue(SpectatorFrame frame, ImmutableArray<SeatCards> hands)
    {
        lock (_sync)
        {
            if (_finished) return;
            _lastSignal = clock.GetTimestamp();
            if (_frames.Count == Capacity) _frames.Dequeue();
            _frames.Enqueue(new(Frame: frame, Hands: hands));
            _last = frame;
        }
    }

    public void Finish(DuelReport report)
    {
        lock (_sync)
        {
            if (_finished) return;
            _finished = true;
            _ending = new(Report: report, Seats: seats);
        }
    }

    public void Fail(Exception error)
    {
        lock (_sync)
        {
            if (_finished) return;
            // 不转发异常消息、脚本、录像、选项或客户端原始帧。
            ArenaFault fault = error switch
            {
                SpectatorTimeoutException timeout => new(timeout.WaitingSeats.IsEmpty
                    ? "error.arena_protocol_timeout" : "error.arena_ai_timeout",
                    timeout.WaitingSeats, (int)timeout.WaitTime.TotalSeconds, _last),
                SpectatorBotException bot => new("error.arena_bot", [bot.Seat], 0, _last),
                LocalDuelScriptException => new("trial.scripts", [], 0, _last),
                DuelDisconnectedException => new("error.arena_disconnected", [], 0, _last),
                TimeoutException => new("error.arena_protocol_timeout", [], (int)clock.GetElapsedTime(_started).TotalSeconds, _last),
                InvalidDataException => new("error.arena_protocol", [], 0, _last),
                _ => new("error.arena", [], 0, _last)
            };
            Interrupt(fault);
        }
    }

    private void Interrupt(ArenaFault fault)
    {
        _finished = true;
        _frames.Clear();
        _ending = new(Fault: fault);
    }

    public ArenaUpdate? Read()
    {
        lock (_sync)
        {
            if (_frames.TryDequeue(out var frame)) return frame;
            var ending = _ending;
            _ending = null;
            return ending;
        }
    }
}
