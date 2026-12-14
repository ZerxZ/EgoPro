namespace EgoPro.Duel.Protocol;

/// <summary>传输线程只登记席位与时间。由房间循环取样并通知，不依赖前端消费或演出速度。</summary>
internal sealed class RoomProgress
{
    private readonly Lock _sync = new();
    private readonly TimeProvider _clock;
    private readonly long?[] _pending;
    private readonly Action<SpectatorProgress>? _publish;
    private long _lastActivity, _lastPublication, _sequence;
    private long _observedEvent = -1;
    private bool _changed = true;

    public SeatMeter[] Seats { get; }
    public string Session { get; } = Guid.NewGuid().ToString("N");

    public RoomProgress(int count, Action<SpectatorProgress>? publish, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _publish = publish;
        _pending = new long?[count];
        Seats = Enumerable.Range(0, count).Select(i => new SeatMeter(i, Record)).ToArray();
        _lastActivity = _clock.GetTimestamp();
    }

    private void Record(int seat, bool waiting)
    {
        lock (_sync)
        {
            _lastActivity = _clock.GetTimestamp();
            _pending[seat] = waiting ? _lastActivity : null;
            _changed = true;
        }
    }

    // 真人思考期间可能同时有另一席猜拳。恢复监测时仍保留该席待答状态，不把阅读时间归给 AI。
    public void ResumeAfterInput()
    {
        lock (_sync)
        {
            _lastActivity = _clock.GetTimestamp();
            for (int i = 0; i < _pending.Length; i++)
                if (_pending[i].HasValue) _pending[i] = _lastActivity;
            _changed = true;
        }
    }

    // 请求与匹配答复可能在两次采样之间都已完成。其活跃时间仍计入等待，心跳包不计。
    public SpectatorProgress Sample(long? observerEvent = null)
    {
        SpectatorProgress snapshot;
        bool notify;
        lock (_sync)
        {
            long now = _clock.GetTimestamp();
            if (observerEvent.HasValue && observerEvent.Value != _observedEvent)
            {
                _observedEvent = observerEvent.Value;
                _lastActivity = now;
                _changed = true;
            }
            long oldest = _pending.Min() ?? _lastActivity;
            notify = _changed || _clock.GetElapsedTime(_lastPublication, now).TotalMilliseconds >= 200;
            if (notify)
            {
                _sequence++;
                _changed = false;
                _lastPublication = now;
            }
            snapshot = new SpectatorProgress(Session, _sequence,
                [.. Enumerable.Range(0, _pending.Length).Where(i => _pending[i].HasValue)],
                _clock.GetElapsedTime(oldest, now));
        }
        if (notify) _publish?.Invoke(snapshot);
        return snapshot;
    }
}
