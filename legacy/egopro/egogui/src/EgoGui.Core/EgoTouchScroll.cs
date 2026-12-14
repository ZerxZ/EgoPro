namespace EgoGui.Core;

/// <summary>使用画布坐标跟踪一根手指，拖动距离与滚轮步长无关。</summary>
public sealed class EgoTouchScroll
{
    private EgoVec2 _previous;
    private EgoVec2 _pending;
    private EgoVec2 _sample;
    private EgoVec2 _velocity;
    private ulong _sampleTime;
    private ulong _lastMove;

    public EgoVec2 Origin { get; private set; }
    public bool Dragging { get; private set; }
    public bool Active => Dragging || _pending != default || _velocity != default;

    public void Begin(EgoVec2 origin, ulong nowMs)
    {
        Cancel();
        _previous = Origin = origin;
        _sampleTime = _lastMove = nowMs;
    }

    public void Cancel()
    {
        Dragging = false;
        _pending = _velocity = _sample = default;
    }

    public void Move(EgoVec2 point, ulong nowMs)
    {
        Dragging = true;
        EgoVec2 delta = point - _previous;
        _previous = point;
        _pending += delta;
        if (delta == default) return;

        // Android 常在同一帧投递数次位移。先合并采样，避免用相同时间戳重复计算速度。
        if (nowMs - _lastMove > 90)
        {
            _sample = _velocity = default;
            _sampleTime = nowMs;
        }
        _lastMove = nowMs;
        _sample += delta;
        ulong elapsed = nowMs - _sampleTime;
        if (elapsed < 6) return;
        EgoVec2 speed = _sample * (1000f / elapsed);
        float weight = 1f - MathF.Exp(-0.045f * elapsed);
        _velocity = new(Blend(_velocity.X, speed.X, weight), Blend(_velocity.Y, speed.Y, weight));
        _sample = default;
        _sampleTime = nowMs;
    }

    private static float Blend(float previous, float current, float weight)
    {
        if (previous * current < 0f) previous = 0f;
        return previous + (Math.Clamp(current, -3200f, 3200f) - previous) * weight;
    }

    public void End(ulong nowMs)
    {
        Dragging = false;
        if (nowMs - _lastMove > 90) _velocity = default;
    }

    public EgoVec2 Consume(float seconds, bool reducedMotion)
    {
        // 即使抬手和最后一次拖动在同一帧，也只提交实际位移。下一帧才开始惯性。
        EgoVec2 delta = _pending;
        _pending = default;
        if (Dragging || delta != default || _velocity == default) return delta;
        float decayRate = reducedMotion ? 12f : 7.5f;
        float ratio = MathF.Exp(-decayRate * Math.Clamp(seconds, 0f, 0.05f));
        delta = _velocity * ((1f - ratio) / decayRate);
        _velocity *= ratio;
        if (MathF.Abs(_velocity.X) < 3f && MathF.Abs(_velocity.Y) < 3f) _velocity = default;
        return delta;
    }
}
