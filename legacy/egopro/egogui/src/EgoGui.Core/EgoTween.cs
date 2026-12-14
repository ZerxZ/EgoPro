using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

/// <summary>
/// Comprehensive easing function set (Robert Penner equations + SmoothStep) for silky, non-stiff UI motion.
/// </summary>
public enum EgoEase : byte
{
    Linear = 0,

    InQuad,
    OutQuad,
    InOutQuad,

    InCubic,
    OutCubic,
    InOutCubic,

    InQuart,
    OutQuart,
    InOutQuart,

    InQuint,
    OutQuint,
    InOutQuint,

    InSine,
    OutSine,
    InOutSine,

    InExpo,
    OutExpo,
    InOutExpo,

    InCirc,
    OutCirc,
    InOutCirc,

    InBack,
    OutBack,
    InOutBack,

    InElastic,
    OutElastic,
    InOutElastic,

    InBounce,
    OutBounce,
    InOutBounce,

    SmoothStep,
    SmootherStep,
}

public enum EgoTweenLoopMode : byte
{
    None = 0,
    Loop = 1,
    PingPong = 2,
}

/// <summary>
/// Pure, allocation-free easing curve evaluator including CSS <c>cubic-bezier(x1, y1, x2, y2)</c>.
/// </summary>
public static class EgoEasing
{
    private const float BackC1 = 1.70158f;
    private const float BackC2 = BackC1 * 1.525f;
    private const float BackC3 = BackC1 + 1f;
    private const float ElasticC4 = (2f * MathF.PI) / 3f;
    private const float ElasticC5 = (2f * MathF.PI) / 4.5f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Evaluate(EgoEase ease, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;

        return ease switch
        {
            EgoEase.Linear => t,

            EgoEase.InQuad => t * t,
            EgoEase.OutQuad => 1f - (1f - t) * (1f - t),
            EgoEase.InOutQuad => t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) * 0.5f,

            EgoEase.InCubic => t * t * t,
            EgoEase.OutCubic => 1f - MathF.Pow(1f - t, 3f),
            EgoEase.InOutCubic => t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) * 0.5f,

            EgoEase.InQuart => t * t * t * t,
            EgoEase.OutQuart => 1f - MathF.Pow(1f - t, 4f),
            EgoEase.InOutQuart => t < 0.5f ? 8f * t * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 4f) * 0.5f,

            EgoEase.InQuint => t * t * t * t * t,
            EgoEase.OutQuint => 1f - MathF.Pow(1f - t, 5f),
            EgoEase.InOutQuint => t < 0.5f ? 16f * t * t * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 5f) * 0.5f,

            EgoEase.InSine => 1f - MathF.Cos((t * MathF.PI) * 0.5f),
            EgoEase.OutSine => MathF.Sin((t * MathF.PI) * 0.5f),
            EgoEase.InOutSine => -(MathF.Cos(MathF.PI * t) - 1f) * 0.5f,

            EgoEase.InExpo => MathF.Pow(2f, 10f * t - 10f),
            EgoEase.OutExpo => 1f - MathF.Pow(2f, -10f * t),
            EgoEase.InOutExpo => t < 0.5f
                ? MathF.Pow(2f, 20f * t - 10f) * 0.5f
                : (2f - MathF.Pow(2f, -20f * t + 10f)) * 0.5f,

            EgoEase.InCirc => 1f - MathF.Sqrt(MathF.Max(0f, 1f - t * t)),
            EgoEase.OutCirc => MathF.Sqrt(MathF.Max(0f, 1f - (t - 1f) * (t - 1f))),
            EgoEase.InOutCirc => t < 0.5f
                ? (1f - MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(2f * t, 2f)))) * 0.5f
                : (MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(-2f * t + 2f, 2f))) + 1f) * 0.5f,

            EgoEase.InBack => BackC3 * t * t * t - BackC1 * t * t,
            EgoEase.OutBack => 1f + BackC3 * MathF.Pow(t - 1f, 3f) + BackC1 * MathF.Pow(t - 1f, 2f),
            EgoEase.InOutBack => t < 0.5f
                ? (MathF.Pow(2f * t, 2f) * ((BackC2 + 1f) * 2f * t - BackC2)) * 0.5f
                : (MathF.Pow(2f * t - 2f, 2f) * ((BackC2 + 1f) * (t * 2f - 2f) + BackC2) + 2f) * 0.5f,

            EgoEase.InElastic => -MathF.Pow(2f, 10f * t - 10f) * MathF.Sin((t * 10f - 10.75f) * ElasticC4),
            EgoEase.OutElastic => MathF.Pow(2f, -10f * t) * MathF.Sin((t * 10f - 0.75f) * ElasticC4) + 1f,
            EgoEase.InOutElastic => t < 0.5f
                ? -(MathF.Pow(2f, 20f * t - 10f) * MathF.Sin((20f * t - 11.125f) * ElasticC5)) * 0.5f
                : (MathF.Pow(2f, -20f * t + 10f) * MathF.Sin((20f * t - 11.125f) * ElasticC5)) * 0.5f + 1f,

            EgoEase.InBounce => 1f - OutBounce(1f - t),
            EgoEase.OutBounce => OutBounce(t),
            EgoEase.InOutBounce => t < 0.5f
                ? (1f - OutBounce(1f - 2f * t)) * 0.5f
                : (1f + OutBounce(2f * t - 1f)) * 0.5f,

            EgoEase.SmoothStep => t * t * (3f - 2f * t),
            EgoEase.SmootherStep => t * t * t * (t * (t * 6f - 15f) + 10f),

            _ => t,
        };
    }

    /// <summary>
    /// Evaluates a CSS <c>cubic-bezier(x1, y1, x2, y2)</c> easing curve (e.g. Material Standard <c>(0.2, 0, 0, 1)</c>
    /// or Apple Spring-like <c>(0.16, 1, 0.3, 1)</c>) using Newton-Raphson with bisection fallback.
    /// </summary>
    public static float CubicBezier(float x1, float y1, float x2, float y2, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;

        x1 = Math.Clamp(x1, 0f, 1f);
        x2 = Math.Clamp(x2, 0f, 1f);

        // Solve B_x(u) = t for parameter u in [0, 1]
        var u = t;
        for (var i = 0; i < 6; i++)
        {
            var x = SampleBezier(x1, x2, u) - t;
            if (MathF.Abs(x) < 1e-5f)
                break;
            var dx = SampleBezierDerivative(x1, x2, u);
            if (MathF.Abs(dx) < 1e-6f)
                break;
            u = Math.Clamp(u - x / dx, 0f, 1f);
        }

        // Bisection fallback if Newton didn't converge tightly
        if (MathF.Abs(SampleBezier(x1, x2, u) - t) > 1e-4f)
        {
            float lo = 0f, hi = 1f;
            u = t;
            for (var i = 0; i < 12; i++)
            {
                var x = SampleBezier(x1, x2, u);
                if (MathF.Abs(x - t) < 1e-5f) break;
                if (x < t) lo = u; else hi = u;
                u = (lo + hi) * 0.5f;
            }
        }

        return SampleBezier(y1, y2, u);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SampleBezier(float p1, float p2, float u)
    {
        var inv = 1f - u;
        return 3f * inv * inv * u * p1 + 3f * inv * u * u * p2 + u * u * u;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float SampleBezierDerivative(float p1, float p2, float u)
    {
        var inv = 1f - u;
        return 3f * inv * inv * p1 + 6f * inv * u * (p2 - p1) + 3f * u * u * (1f - p2);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float OutBounce(float t)
    {
        const float n1 = 7.5625f;
        const float d1 = 2.75f;
        if (t < 1f / d1)
            return n1 * t * t;
        if (t < 2f / d1)
        {
            t -= 1.5f / d1;
            return n1 * t * t + 0.75f;
        }
        if (t < 2.5f / d1)
        {
            t -= 2.25f / d1;
            return n1 * t * t + 0.9375f;
        }
        t -= 2.625f / d1;
        return n1 * t * t + 0.984375f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoVec2 LerpUnclamped(EgoVec2 a, EgoVec2 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoRect LerpUnclamped(EgoRect a, EgoRect b, float t) =>
        new(
            a.X + (b.X - a.X) * t,
            a.Y + (b.Y - a.Y) * t,
            a.Width + (b.Width - a.Width) * t,
            a.Height + (b.Height - a.Height) * t);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoColor LerpColor(EgoColor a, EgoColor b, float t) =>
        EgoColor.Lerp(a, b, Math.Clamp(t, 0f, 1f));
}

/// <summary>
/// Unmanaged keyframe segment inside <see cref="EgoTweenTimeline"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoTweenStep(
    float From,
    float To,
    float Duration,
    EgoEase Ease = EgoEase.OutCubic,
    bool UseFromOverride = false);

/// <summary>
/// Declarative, chainable multi-step Tween timeline (inspired by DOTween / Godot Tween / GSAP):
/// supports sequential keyframes, holds/delays, loop, ping-pong (yoyo), speed scaling, and pause/resume.
/// </summary>
public sealed class EgoTweenTimeline
{
    private readonly List<EgoTweenStep> _steps = new(8);
    private float _elapsed;
    private float _currentValue;
    private bool _playing = true;
    private bool _initialized;

    public EgoTweenTimeline(float initialValue = 0f)
    {
        _currentValue = initialValue;
    }

    public EgoTweenLoopMode LoopMode { get; set; } = EgoTweenLoopMode.None;
    public float Speed { get; set; } = 1f;
    public bool IsPlaying => _playing;
    public float Elapsed => _elapsed;
    public float Value => _currentValue;

    public float TotalDuration
    {
        get
        {
            var sum = 0f;
            for (var i = 0; i < _steps.Count; i++)
                sum += MathF.Max(0.0001f, _steps[i].Duration);
            return sum;
        }
    }

    public bool IsCompleted => LoopMode == EgoTweenLoopMode.None && _steps.Count > 0 && _elapsed >= TotalDuration;

    public EgoTweenTimeline To(float target, float duration, EgoEase ease = EgoEase.OutCubic)
    {
        var from = _steps.Count > 0 ? _steps[^1].To : _currentValue;
        _steps.Add(new EgoTweenStep(from, target, MathF.Max(0.0001f, duration), ease, UseFromOverride: false));
        return this;
    }

    public EgoTweenTimeline FromTo(float from, float to, float duration, EgoEase ease = EgoEase.OutCubic)
    {
        _steps.Add(new EgoTweenStep(from, to, MathF.Max(0.0001f, duration), ease, UseFromOverride: true));
        return this;
    }

    public EgoTweenTimeline Delay(float duration)
    {
        var hold = _steps.Count > 0 ? _steps[^1].To : _currentValue;
        _steps.Add(new EgoTweenStep(hold, hold, MathF.Max(0.0001f, duration), EgoEase.Linear, UseFromOverride: false));
        return this;
    }

    public EgoTweenTimeline SetLoop(EgoTweenLoopMode mode)
    {
        LoopMode = mode;
        return this;
    }

    public EgoTweenTimeline SetSpeed(float speed)
    {
        Speed = MathF.Max(0f, speed);
        return this;
    }

    public void Play() => _playing = true;
    public void Pause() => _playing = false;

    public void Restart()
    {
        _elapsed = 0f;
        _playing = true;
        _initialized = false;
        if (_steps.Count > 0)
            _currentValue = _steps[0].From;
    }

    public void Clear(float initialValue = 0f)
    {
        _steps.Clear();
        _elapsed = 0f;
        _currentValue = initialValue;
        _initialized = false;
    }

    /// <summary>
    /// Advances the timeline by <paramref name="deltaTime"/> and returns the eased current value.
    /// When passed an <see cref="EgoUi"/>, automatically requests active frames until completion.
    /// </summary>
    public float Update(float deltaTime, EgoUi? ui = null)
    {
        if (_steps.Count == 0)
            return _currentValue;

        var total = TotalDuration;
        if (!_initialized)
        {
            _initialized = true;
            _currentValue = _steps[0].From;
        }

        if (_playing && deltaTime > 0f && Speed > 0f)
            _elapsed += Math.Clamp(deltaTime, 0f, 0.1f) * Speed;

        float sampleTime;
        if (LoopMode == EgoTweenLoopMode.Loop)
        {
            sampleTime = total > 0f ? (_elapsed % total) : 0f;
            if (_playing) ui?.RequestActiveAnimation();
        }
        else if (LoopMode == EgoTweenLoopMode.PingPong)
        {
            var cycle = total * 2f;
            var mod = cycle > 0f ? (_elapsed % cycle) : 0f;
            sampleTime = mod <= total ? mod : (cycle - mod);
            if (_playing) ui?.RequestActiveAnimation();
        }
        else
        {
            if (_elapsed >= total)
            {
                _elapsed = total;
                _currentValue = _steps[^1].To;
                return _currentValue;
            }
            sampleTime = _elapsed;
            if (_playing) ui?.RequestActiveAnimation();
        }

        var cursor = 0f;
        for (var i = 0; i < _steps.Count; i++)
        {
            var step = _steps[i];
            var dur = MathF.Max(0.0001f, step.Duration);
            if (sampleTime <= cursor + dur || i == _steps.Count - 1)
            {
                var localT = Math.Clamp((sampleTime - cursor) / dur, 0f, 1f);
                var eased = EgoEasing.Evaluate(step.Ease, localT);
                _currentValue = EgoEasing.LerpUnclamped(step.From, step.To, eased);
                return _currentValue;
            }
            cursor += dur;
        }

        _currentValue = _steps[^1].To;
        return _currentValue;
    }
}
