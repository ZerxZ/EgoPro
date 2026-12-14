using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

/// <summary>
/// Unmanaged per-element orbital UI animation state stored in a pre-allocated flat pool
/// (<see cref="EgoOrbitalMotionPool"/>). Strictly 0 heap allocations per frame at 120Hz+.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EgoOrbitalElemState
{
    public EgoId Id;
    public float HoverProgress;
    public float PressProgress;
    public float EnterProgress;
    public float RippleProgress;
    public float RingAngle;
    public float RippleOriginX;
    public float RippleOriginY;
    public float EnterElapsed;
    public uint LastSeenFrame;
    public uint WaveEpoch;
    public byte Initialized;

    /// <summary>
    /// Computes tactile scale factor: rests at <c>1.00</c>, expands smoothly to <c>1.03</c> on hover,
    /// and rebounds to <c>0.97</c> while pressed.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float ComputeScale()
    {
        float hoverScale = 1f + 0.03f * HoverProgress;
        return hoverScale - 0.06f * PressProgress;
    }

    /// <summary>
    /// Computes eased staggered entrance alpha (<c>0..1</c>) and vertical slide offset (<c>px</c>).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float ComputeEnterAlpha() =>
        EgoEasing.Evaluate(EgoEase.OutCubic, EnterProgress);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly float ComputeEnterOffsetY(float maxSlidePx = 14f) =>
        (1f - EgoEasing.Evaluate(EgoEase.OutCubic, EnterProgress)) * maxSlidePx;
}

/// <summary>
/// Pre-allocated open-addressing pool of <see cref="EgoOrbitalElemState"/> for 120Hz+ zero-GC orbital UI animations.
/// Uses frame-rate-independent exponential smoothing (<c>1 - exp(-speed * dt)</c>) rather than <c>Tween</c> allocations.
/// </summary>
public sealed class EgoOrbitalMotionPool
{
    public const float DefaultStaggerIntervalSeconds = 0.03f;
    private const float TwoPi = MathF.PI * 2f;

    private EgoOrbitalElemState[] _slots;
    private int _mask;
    private uint _frameNumber;
    private uint _waveEpoch = 1;
    private float _globalClock;

    public EgoOrbitalMotionPool(int capacityPowerOfTwo = 256)
    {
        int cap = 64;
        while (cap < capacityPowerOfTwo)
            cap <<= 1;
        _slots = new EgoOrbitalElemState[cap];
        _mask = cap - 1;
    }

    public float GlobalClock => _globalClock;
    public uint WaveEpoch => _waveEpoch;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ExpAlpha(float speed, float dt) =>
        dt <= 0f ? 0f : 1f - MathF.Exp(-speed * MathF.Min(dt, 0.05f));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ExpSmooth(float current, float target, float speed, float dt) =>
        current + (target - current) * ExpAlpha(speed, dt);

    public void BeginFrame(float dt)
    {
        _frameNumber++;
        if (dt > 0f)
            _globalClock += MathF.Min(dt, 0.05f);
    }

    /// <summary>
    /// Triggers a staggered <c>0.03s</c>-interval entrance wave across pills and circular avatar badges
    /// without allocating any objects.
    /// </summary>
    public void TriggerStaggerWave()
    {
        _waveEpoch++;
        if (_waveEpoch == 0)
            _waveEpoch = 1;
    }

    /// <summary>
    /// Advances a pooled element's pure-float animation state with frame-rate-independent exponential smoothing.
    /// </summary>
    public ref EgoOrbitalElemState Step(
        EgoId id,
        bool hovered,
        bool pressedDown,
        bool justPressed,
        float pointerRelX,
        float pointerRelY,
        int staggerIndex,
        float dt,
        float baseRingSpeed = 0.30f,
        float hoverRingBoost = 1.25f,
        bool forceSelectedSpin = false)
    {
        float safeDt = Math.Clamp(dt, 0.0001f, 0.05f);
        ref EgoOrbitalElemState slot = ref AcquireSlot(id);

        if (slot.Initialized == 0 || slot.WaveEpoch != _waveEpoch)
        {
            slot.Id = id;
            slot.Initialized = 1;
            slot.WaveEpoch = _waveEpoch;
            slot.EnterProgress = 0f;
            slot.EnterElapsed = 0f;
            if (slot.RippleOriginX == 0f && slot.RippleOriginY == 0f)
            {
                slot.RippleOriginX = 0.5f;
                slot.RippleOriginY = 0.5f;
            }
        }

        slot.LastSeenFrame = _frameNumber;

        // 1. Staggered 0.03s entrance wave
        float delay = Math.Max(0, staggerIndex) * DefaultStaggerIntervalSeconds;
        slot.EnterElapsed += safeDt;
        if (slot.EnterElapsed >= delay)
        {
            float activeT = (slot.EnterElapsed - delay) / 0.26f;
            slot.EnterProgress = activeT >= 1f ? 1f : activeT;
        }
        else
        {
            slot.EnterProgress = 0f;
        }

        // 2. Exponential hover (1.03x target) & press (0.97x target) smoothing
        slot.HoverProgress = ExpSmooth(slot.HoverProgress, hovered ? 1f : 0f, 16.5f, safeDt);
        slot.PressProgress = ExpSmooth(slot.PressProgress, pressedDown ? 1f : 0f, 26.0f, safeDt);

        if (slot.HoverProgress < 0.0005f) slot.HoverProgress = 0f;
        if (slot.PressProgress < 0.0005f) slot.PressProgress = 0f;

        // 3. Concentric starlight press ripple
        if (justPressed)
        {
            slot.RippleProgress = 0.002f;
            slot.RippleOriginX = Math.Clamp(pointerRelX, 0.05f, 0.95f);
            slot.RippleOriginY = Math.Clamp(pointerRelY, 0.05f, 0.95f);
        }
        else if (slot.RippleProgress > 0f)
        {
            slot.RippleProgress += safeDt * 2.10f;
            if (slot.RippleProgress >= 1f)
                slot.RippleProgress = 0f;
        }

        // 4. Continuous orbital ring angular phase (accelerates smoothly on hover or selected focus)
        float spinSpeed = baseRingSpeed + hoverRingBoost * slot.HoverProgress + (forceSelectedSpin ? 0.55f : 0f);
        slot.RingAngle += safeDt * spinSpeed;
        if (slot.RingAngle >= TwoPi)
            slot.RingAngle -= TwoPi;

        return ref slot;
    }

    private ref EgoOrbitalElemState AcquireSlot(EgoId id)
    {
        ulong raw = id.IsValid ? id.Value : 1UL;
        int start = (int)(raw & (ulong)_mask);
        int oldestIdx = start;
        uint oldestFrame = uint.MaxValue;

        for (int probe = 0; probe < 16; probe++)
        {
            int idx = (start + probe) & _mask;
            ref EgoOrbitalElemState cur = ref _slots[idx];
            if (cur.Initialized == 0 || cur.Id == id)
                return ref cur;
            if (cur.LastSeenFrame < oldestFrame)
            {
                oldestFrame = cur.LastSeenFrame;
                oldestIdx = idx;
            }
        }

        // Evict stalest entry in probe window (bounded memory, 0 heap growth in steady state)
        _slots[oldestIdx] = default;
        return ref _slots[oldestIdx];
    }
}
