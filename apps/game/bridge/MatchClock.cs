namespace EgoPro.Game;

/// <summary>仅为对局的单调计时扣除系统挂起区间。播放暂停、查牌、窗口失焦都不改变它。</summary>
internal sealed class MatchClock(TimeProvider source) : TimeProvider
{
    private readonly Lock _sync = new();
    private long? _pausedAt;
    private long _excluded;

    public override long TimestampFrequency => source.TimestampFrequency;

    public bool Suspended
    {
        get { lock (_sync) return _pausedAt.HasValue; }
        set
        {
            lock (_sync)
            {
                if (value) _pausedAt ??= source.GetTimestamp();
                else if (_pausedAt is long start)
                {
                    _excluded += source.GetTimestamp() - start;
                    _pausedAt = null;
                }
            }
        }
    }

    public override long GetTimestamp()
    {
        lock (_sync) return (_pausedAt ?? source.GetTimestamp()) - _excluded;
    }
}
