using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct HookKey(EgoId FiberId, int HookIndex);

/// <summary>
/// Zero-allocation stack handle to an unmanaged <c>UseState&lt;T&gt;</c> / <c>UseRef&lt;T&gt;</c> slot.
/// </summary>
public ref struct EgoState<T> where T : unmanaged
{
    private readonly ref T _slot;
    private readonly EgoFiberStore _store;

    internal EgoState(ref T slot, EgoFiberStore store)
    {
        _slot = ref slot;
        _store = store;
    }

    public readonly ref T Ref => ref _slot;

    public T Value
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => _slot;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            if (!EqualityComparer<T>.Default.Equals(_slot, value))
            {
                _slot = value;
                _store.MarkDirty();
            }
        }
    }
}

/// <summary>
/// Handle to a managed reference state slot (e.g. string). Zero allocations after initial mount.
/// </summary>
public sealed class EgoRefBox<T>
{
    public T Value;
    internal EgoRefBox(T initial) => Value = initial;
}

/// <summary>
/// Zero-VDOM React Hooks, Lifecycle, Context, Spring & Subtree Memoization engine.
/// Stores unmanaged hook values in a flat byte slab (0 boxing, 0 GC per frame in steady state)
/// and detects unmounted fibers at EndFrame() to execute UseEffect cleanup callbacks automatically.
/// </summary>
public sealed class EgoFiberStore
{
    private struct SlabSlot
    {
        public int Offset;
        public int Size;
    }

    private struct FiberMeta
    {
        public ulong LastVisitedFrame;
        public int HookCount;
    }

    private struct EffectSlot
    {
        public ulong DepsHash;
        public bool HasRun;
        public Action? Cleanup;
    }

    private struct SpringSlot
    {
        public float Value;
        public float Velocity;
        public bool Initialized;
    }

    private struct SpringVec2Slot
    {
        public EgoVec2 Value;
        public EgoVec2 Velocity;
        public bool Initialized;
    }

    private struct TweenFloatSlot
    {
        public float Start;
        public float Target;
        public float Current;
        public float Elapsed;
        public float Duration;
        public float Delay;
        public bool Initialized;
    }

    private struct TweenVec2Slot
    {
        public EgoVec2 Start;
        public EgoVec2 Target;
        public EgoVec2 Current;
        public float Elapsed;
        public float Duration;
        public float Delay;
        public bool Initialized;
    }

    private struct TweenColorSlot
    {
        public EgoColor Start;
        public EgoColor Target;
        public EgoColor Current;
        public float Elapsed;
        public float Duration;
        public float Delay;
        public bool Initialized;
    }

    private struct TweenRectSlot
    {
        public EgoRect Start;
        public EgoRect Target;
        public EgoRect Current;
        public float Elapsed;
        public float Duration;
        public float Delay;
        public bool Initialized;
    }

    private struct LoopTweenSlot
    {
        public float Elapsed;
        public bool Initialized;
    }

    private struct NodeTransitionSlot
    {
        public EgoColor CurrentBg;
        public EgoColor StartBg;
        public EgoColor TargetBg;
        public float BgElapsed;

        public EgoColor CurrentBorder;
        public EgoColor StartBorder;
        public EgoColor TargetBorder;
        public float BorderElapsed;

        public float CurrentScaleX;
        public float StartScaleX;
        public float TargetScaleX;
        public float CurrentScaleY;
        public float StartScaleY;
        public float TargetScaleY;
        public float ScaleElapsed;

        public ulong LastFrame;
        public bool Initialized;
    }

    internal sealed class MemoEntry
    {
        public ulong DepsHash;
        public UiNodeData[] Nodes = Array.Empty<UiNodeData>();
        public int NodeCount;
        public bool Valid;
    }

    // Flat unmanaged byte slab for zero-GC UseState<T>/UseRef<T>
    private byte[] _slab = new byte[16384];
    private int _slabCursor;
    private readonly Dictionary<HookKey, SlabSlot> _unmanagedSlots = new(256);
    private readonly Dictionary<HookKey, object> _managedSlots = new(64);
    private readonly Dictionary<HookKey, EffectSlot> _effectSlots = new(64);
    private readonly Dictionary<EgoId, FiberMeta> _fibers = new(256);
    private readonly Dictionary<EgoId, MemoEntry> _memoEntries = new(64);
    private readonly Dictionary<EgoId, NodeTransitionSlot> _nodeTransitions = new(128);

    // Scoped Context stacks keyed by Type
    private readonly Dictionary<Type, Stack<object?>> _contextStacks = new(16);

    // Reusable scratch lists so EndFrame sweep allocates 0 bytes
    private readonly List<EgoId> _unmountedScratch = new(32);
    private readonly List<HookKey> _deadKeyScratch = new(64);
    private readonly List<EgoId> _deadTransScratch = new(32);

    private ulong _frameGen;

    public bool IsDirty { get; private set; } = true;
    public bool HasActiveAnimations { get; private set; }
    public int ActiveFiberCount => _fibers.Count;
    public int UnmountCleanupCount { get; private set; }

    public void MarkDirty() => IsDirty = true;
    public void MarkActiveAnimation() => HasActiveAnimations = true;

    public void BeginFrame()
    {
        _frameGen++;
        IsDirty = false;
        HasActiveAnimations = false;
    }

    /// <summary>
    /// Marks a fiber as visited on the current frame and resets its per-frame hook cursor.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void TouchFiber(EgoId fiberId)
    {
        ref var meta = ref CollectionsMarshal.GetValueRefOrAddDefault(_fibers, fiberId, out _);
        meta.LastVisitedFrame = _frameGen;
    }

    public unsafe EgoState<T> UseState<T>(EgoId fiberId, int hookIndex, T initial) where T : unmanaged
    {
        TouchFiber(fiberId);
        var key = new HookKey(fiberId, hookIndex);
        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_unmanagedSlots, key, out var exists);
        var size = sizeof(T);

        if (!exists || slot.Size != size)
        {
            var alignedOffset = (_slabCursor + 7) & ~7;
            var required = alignedOffset + size;
            if (required > _slab.Length)
                Array.Resize(ref _slab, Math.Max(_slab.Length * 2, required));
            slot.Offset = alignedOffset;
            slot.Size = size;
            _slabCursor = required;
            Unsafe.WriteUnaligned(ref _slab[slot.Offset], initial);
            IsDirty = true;
        }

        ref var valueRef = ref Unsafe.As<byte, T>(ref _slab[slot.Offset]);
        return new EgoState<T>(ref valueRef, this);
    }

    public EgoRefBox<T> UseManagedState<T>(EgoId fiberId, int hookIndex, T initial)
    {
        TouchFiber(fiberId);
        var key = new HookKey(fiberId, hookIndex);
        if (_managedSlots.TryGetValue(key, out var existing) && existing is EgoRefBox<T> box)
            return box;

        var created = new EgoRefBox<T>(initial);
        _managedSlots[key] = created;
        IsDirty = true;
        return created;
    }

    /// <summary>
    /// React-style UseEffect: executes <paramref name="effect"/> on mount or when <paramref name="depsHash"/> changes,
    /// and invokes its returned cleanup delegate on dependency change or automatic component unmount.
    /// </summary>
    public void UseEffect(EgoId fiberId, int hookIndex, ulong depsHash, Func<Action?> effect)
    {
        TouchFiber(fiberId);
        var key = new HookKey(fiberId, hookIndex);
        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_effectSlots, key, out var exists);

        if (!exists || !slot.HasRun || slot.DepsHash != depsHash)
        {
            slot.Cleanup?.Invoke();
            slot.Cleanup = effect();
            slot.DepsHash = depsHash;
            slot.HasRun = true;
            IsDirty = true;
        }
    }

    public float UseSpring(EgoId fiberId, int hookIndex, float target, float stiffness, float damping, float dt)
    {
        var state = UseState(fiberId, hookIndex, new SpringSlot { Value = target, Velocity = 0f, Initialized = true });
        ref var s = ref state.Ref;
        if (!s.Initialized)
        {
            s.Value = target;
            s.Velocity = 0f;
            s.Initialized = true;
            return target;
        }

        if (EgoSpring.Step(ref s.Value, ref s.Velocity, target, stiffness, damping, dt))
            HasActiveAnimations = true;

        return s.Value;
    }

    public EgoVec2 UseSpring(EgoId fiberId, int hookIndex, EgoVec2 target, float stiffness, float damping, float dt)
    {
        var state = UseState(fiberId, hookIndex, new SpringVec2Slot { Value = target, Velocity = EgoVec2.Zero, Initialized = true });
        ref var s = ref state.Ref;
        if (!s.Initialized)
        {
            s.Value = target;
            s.Velocity = EgoVec2.Zero;
            s.Initialized = true;
            return target;
        }

        var vx = s.Value.X;
        var velX = s.Velocity.X;
        var vy = s.Value.Y;
        var velY = s.Velocity.Y;
        var animX = EgoSpring.Step(ref vx, ref velX, target.X, stiffness, damping, dt);
        var animY = EgoSpring.Step(ref vy, ref velY, target.Y, stiffness, damping, dt);
        s.Value = new EgoVec2(vx, vy);
        s.Velocity = new EgoVec2(velX, velY);
        if (animX || animY)
            HasActiveAnimations = true;
        return s.Value;
    }

    /// <summary>
    /// Zero-GC reactive float Tween: smoothly eases whenever <paramref name="target"/> changes,
    /// converging cleanly to <c>Idle</c> once complete.
    /// </summary>
    public float UseTween(EgoId fiberId, int hookIndex, float target, float duration, EgoEase ease, float delay, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var del = MathF.Max(0f, delay);
        var state = UseState(fiberId, hookIndex, new TweenFloatSlot
        {
            Start = target,
            Target = target,
            Current = target,
            Elapsed = del + dur,
            Duration = dur,
            Delay = del,
            Initialized = true,
        });
        ref var s = ref state.Ref;
        if (!s.Initialized)
        {
            s.Start = s.Target = s.Current = target;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = del + dur;
            s.Initialized = true;
            return target;
        }

        if (MathF.Abs(target - s.Target) > 0.0001f)
        {
            s.Start = s.Current;
            s.Target = target;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = 0f;
        }

        var total = s.Delay + s.Duration;
        if (s.Elapsed < total)
        {
            s.Elapsed = MathF.Min(total, s.Elapsed + Math.Clamp(dt, 0f, 0.1f));
            if (s.Elapsed <= s.Delay)
            {
                s.Current = s.Start;
            }
            else
            {
                var u = Math.Clamp((s.Elapsed - s.Delay) / MathF.Max(0.0001f, s.Duration), 0f, 1f);
                var eased = EgoEasing.Evaluate(ease, u);
                s.Current = u >= 1f ? s.Target : EgoEasing.LerpUnclamped(s.Start, s.Target, eased);
            }
            if (s.Elapsed < total)
                HasActiveAnimations = true;
            else
                s.Current = s.Target;
        }
        else
        {
            s.Current = s.Target;
        }

        return s.Current;
    }

    /// <summary>
    /// Zero-GC mount/entrance float Tween: starts at <paramref name="from"/> on first mount and eases to <paramref name="to"/>.
    /// Automatically restarts cleanly if the owning fiber unmounts and mounts again later!
    /// </summary>
    public float UseMountTween(EgoId fiberId, int hookIndex, float from, float to, float duration, EgoEase ease, float delay, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var del = MathF.Max(0f, delay);
        var state = UseState(fiberId, hookIndex, new TweenFloatSlot
        {
            Start = from,
            Target = to,
            Current = from,
            Elapsed = 0f,
            Duration = dur,
            Delay = del,
            Initialized = true,
        });
        ref var s = ref state.Ref;
        if (MathF.Abs(to - s.Target) > 0.0001f)
        {
            s.Start = s.Current;
            s.Target = to;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = 0f;
        }

        var total = s.Delay + s.Duration;
        if (s.Elapsed < total)
        {
            s.Elapsed = MathF.Min(total, s.Elapsed + Math.Clamp(dt, 0f, 0.1f));
            if (s.Elapsed <= s.Delay)
            {
                s.Current = s.Start;
            }
            else
            {
                var u = Math.Clamp((s.Elapsed - s.Delay) / MathF.Max(0.0001f, s.Duration), 0f, 1f);
                var eased = EgoEasing.Evaluate(ease, u);
                s.Current = u >= 1f ? s.Target : EgoEasing.LerpUnclamped(s.Start, s.Target, eased);
            }
            if (s.Elapsed < total)
                HasActiveAnimations = true;
            else
                s.Current = s.Target;
        }
        else
        {
            s.Current = s.Target;
        }

        return s.Current;
    }

    public EgoVec2 UseTween(EgoId fiberId, int hookIndex, EgoVec2 target, float duration, EgoEase ease, float delay, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var del = MathF.Max(0f, delay);
        var state = UseState(fiberId, hookIndex, new TweenVec2Slot
        {
            Start = target,
            Target = target,
            Current = target,
            Elapsed = del + dur,
            Duration = dur,
            Delay = del,
            Initialized = true,
        });
        ref var s = ref state.Ref;
        if (MathF.Abs(target.X - s.Target.X) > 0.0001f || MathF.Abs(target.Y - s.Target.Y) > 0.0001f)
        {
            s.Start = s.Current;
            s.Target = target;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = 0f;
        }

        var total = s.Delay + s.Duration;
        if (s.Elapsed < total)
        {
            s.Elapsed = MathF.Min(total, s.Elapsed + Math.Clamp(dt, 0f, 0.1f));
            if (s.Elapsed <= s.Delay)
                s.Current = s.Start;
            else
            {
                var u = Math.Clamp((s.Elapsed - s.Delay) / MathF.Max(0.0001f, s.Duration), 0f, 1f);
                s.Current = u >= 1f ? s.Target : EgoEasing.LerpUnclamped(s.Start, s.Target, EgoEasing.Evaluate(ease, u));
            }
            if (s.Elapsed < total)
                HasActiveAnimations = true;
            else
                s.Current = s.Target;
        }
        else
        {
            s.Current = s.Target;
        }
        return s.Current;
    }

    public EgoColor UseTween(EgoId fiberId, int hookIndex, EgoColor target, float duration, EgoEase ease, float delay, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var del = MathF.Max(0f, delay);
        var state = UseState(fiberId, hookIndex, new TweenColorSlot
        {
            Start = target,
            Target = target,
            Current = target,
            Elapsed = del + dur,
            Duration = dur,
            Delay = del,
            Initialized = true,
        });
        ref var s = ref state.Ref;
        if (target.PackedRgba != s.Target.PackedRgba)
        {
            s.Start = s.Current;
            s.Target = target;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = 0f;
        }

        var total = s.Delay + s.Duration;
        if (s.Elapsed < total)
        {
            s.Elapsed = MathF.Min(total, s.Elapsed + Math.Clamp(dt, 0f, 0.1f));
            if (s.Elapsed <= s.Delay)
                s.Current = s.Start;
            else
            {
                var u = Math.Clamp((s.Elapsed - s.Delay) / MathF.Max(0.0001f, s.Duration), 0f, 1f);
                s.Current = u >= 1f ? s.Target : EgoEasing.LerpColor(s.Start, s.Target, EgoEasing.Evaluate(ease, u));
            }
            if (s.Elapsed < total)
                HasActiveAnimations = true;
            else
                s.Current = s.Target;
        }
        else
        {
            s.Current = s.Target;
        }
        return s.Current;
    }

    public EgoRect UseTween(EgoId fiberId, int hookIndex, EgoRect target, float duration, EgoEase ease, float delay, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var del = MathF.Max(0f, delay);
        var state = UseState(fiberId, hookIndex, new TweenRectSlot
        {
            Start = target,
            Target = target,
            Current = target,
            Elapsed = del + dur,
            Duration = dur,
            Delay = del,
            Initialized = true,
        });
        ref var s = ref state.Ref;
        if (MathF.Abs(target.X - s.Target.X) > 0.01f || MathF.Abs(target.Y - s.Target.Y) > 0.01f ||
            MathF.Abs(target.Width - s.Target.Width) > 0.01f || MathF.Abs(target.Height - s.Target.Height) > 0.01f)
        {
            s.Start = s.Current;
            s.Target = target;
            s.Duration = dur;
            s.Delay = del;
            s.Elapsed = 0f;
        }

        var total = s.Delay + s.Duration;
        if (s.Elapsed < total)
        {
            s.Elapsed = MathF.Min(total, s.Elapsed + Math.Clamp(dt, 0f, 0.1f));
            if (s.Elapsed <= s.Delay)
                s.Current = s.Start;
            else
            {
                var u = Math.Clamp((s.Elapsed - s.Delay) / MathF.Max(0.0001f, s.Duration), 0f, 1f);
                s.Current = u >= 1f ? s.Target : EgoEasing.LerpUnclamped(s.Start, s.Target, EgoEasing.Evaluate(ease, u));
            }
            if (s.Elapsed < total)
                HasActiveAnimations = true;
            else
                s.Current = s.Target;
        }
        else
        {
            s.Current = s.Target;
        }
        return s.Current;
    }

    public float UseLoopTween(EgoId fiberId, int hookIndex, float from, float to, float duration, EgoEase ease, EgoTweenLoopMode mode, float dt)
    {
        var dur = MathF.Max(0.0001f, duration);
        var state = UseState(fiberId, hookIndex, new LoopTweenSlot { Elapsed = 0f, Initialized = true });
        ref var s = ref state.Ref;
        s.Elapsed += Math.Clamp(dt, 0f, 0.1f);

        float u;
        if (mode == EgoTweenLoopMode.PingPong)
        {
            var cycle = dur * 2f;
            var mod = s.Elapsed % cycle;
            u = mod <= dur ? (mod / dur) : ((cycle - mod) / dur);
            HasActiveAnimations = true;
        }
        else if (mode == EgoTweenLoopMode.Loop)
        {
            u = (s.Elapsed % dur) / dur;
            HasActiveAnimations = true;
        }
        else
        {
            u = Math.Clamp(s.Elapsed / dur, 0f, 1f);
            if (u < 1f) HasActiveAnimations = true;
        }

        return EgoEasing.LerpUnclamped(from, to, EgoEasing.Evaluate(ease, u));
    }

    internal void StepNodeTransition(
        EgoId nodeId,
        ref EgoColor bg,
        ref EgoColor border,
        ref float scaleX,
        ref float scaleY,
        float duration,
        EgoEase ease,
        float dt)
    {
        if (!nodeId.IsValid || duration <= 0.0001f)
            return;

        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_nodeTransitions, nodeId, out var exists);
        slot.LastFrame = _frameGen;

        if (!exists || !slot.Initialized)
        {
            slot.CurrentBg = slot.StartBg = slot.TargetBg = bg;
            slot.BgElapsed = duration;
            slot.CurrentBorder = slot.StartBorder = slot.TargetBorder = border;
            slot.BorderElapsed = duration;
            slot.CurrentScaleX = slot.StartScaleX = slot.TargetScaleX = scaleX;
            slot.CurrentScaleY = slot.StartScaleY = slot.TargetScaleY = scaleY;
            slot.ScaleElapsed = duration;
            slot.Initialized = true;
            return;
        }

        var stepDt = Math.Clamp(dt, 0f, 0.1f);

        if (bg.PackedRgba != slot.TargetBg.PackedRgba)
        {
            slot.StartBg = slot.CurrentBg;
            slot.TargetBg = bg;
            slot.BgElapsed = 0f;
        }
        if (slot.BgElapsed < duration)
        {
            slot.BgElapsed = MathF.Min(duration, slot.BgElapsed + stepDt);
            var u = Math.Clamp(slot.BgElapsed / duration, 0f, 1f);
            slot.CurrentBg = u >= 1f ? slot.TargetBg : EgoEasing.LerpColor(slot.StartBg, slot.TargetBg, EgoEasing.Evaluate(ease, u));
            if (slot.BgElapsed < duration) HasActiveAnimations = true;
        }
        else
        {
            slot.CurrentBg = slot.TargetBg;
        }

        if (border.PackedRgba != slot.TargetBorder.PackedRgba)
        {
            slot.StartBorder = slot.CurrentBorder;
            slot.TargetBorder = border;
            slot.BorderElapsed = 0f;
        }
        if (slot.BorderElapsed < duration)
        {
            slot.BorderElapsed = MathF.Min(duration, slot.BorderElapsed + stepDt);
            var u = Math.Clamp(slot.BorderElapsed / duration, 0f, 1f);
            slot.CurrentBorder = u >= 1f ? slot.TargetBorder : EgoEasing.LerpColor(slot.StartBorder, slot.TargetBorder, EgoEasing.Evaluate(ease, u));
            if (slot.BorderElapsed < duration) HasActiveAnimations = true;
        }
        else
        {
            slot.CurrentBorder = slot.TargetBorder;
        }

        if (MathF.Abs(scaleX - slot.TargetScaleX) > 0.0005f || MathF.Abs(scaleY - slot.TargetScaleY) > 0.0005f)
        {
            slot.StartScaleX = slot.CurrentScaleX;
            slot.TargetScaleX = scaleX;
            slot.StartScaleY = slot.CurrentScaleY;
            slot.TargetScaleY = scaleY;
            slot.ScaleElapsed = 0f;
        }
        if (slot.ScaleElapsed < duration)
        {
            slot.ScaleElapsed = MathF.Min(duration, slot.ScaleElapsed + stepDt);
            var u = Math.Clamp(slot.ScaleElapsed / duration, 0f, 1f);
            var eased = EgoEasing.Evaluate(ease, u);
            slot.CurrentScaleX = u >= 1f ? slot.TargetScaleX : EgoEasing.LerpUnclamped(slot.StartScaleX, slot.TargetScaleX, eased);
            slot.CurrentScaleY = u >= 1f ? slot.TargetScaleY : EgoEasing.LerpUnclamped(slot.StartScaleY, slot.TargetScaleY, eased);
            if (slot.ScaleElapsed < duration) HasActiveAnimations = true;
        }
        else
        {
            slot.CurrentScaleX = slot.TargetScaleX;
            slot.CurrentScaleY = slot.TargetScaleY;
        }

        bg = slot.CurrentBg;
        border = slot.CurrentBorder;
        scaleX = slot.CurrentScaleX;
        scaleY = slot.CurrentScaleY;
    }

    public void PushContext<T>(T value)
    {
        if (!_contextStacks.TryGetValue(typeof(T), out var stack))
        {
            stack = new Stack<object?>(4);
            _contextStacks[typeof(T)] = stack;
        }
        stack.Push(value);
    }

    public void PopContext<T>()
    {
        if (_contextStacks.TryGetValue(typeof(T), out var stack) && stack.Count > 0)
            stack.Pop();
    }

    public T? UseContext<T>()
    {
        if (_contextStacks.TryGetValue(typeof(T), out var stack) && stack.Count > 0 && stack.Peek() is T typed)
            return typed;
        return default;
    }

    internal bool TryGetMemo(EgoId memoId, ulong depsHash, out MemoEntry entry)
    {
        TouchFiber(memoId);
        if (_memoEntries.TryGetValue(memoId, out var existing))
        {
            entry = existing;
            return existing.Valid && existing.DepsHash == depsHash;
        }

        entry = new MemoEntry { DepsHash = depsHash, Valid = false };
        _memoEntries[memoId] = entry;
        return false;
    }

    internal void StoreMemo(MemoEntry entry, ulong depsHash, UiNodeArena arena, int startIndex, int nodeCount)
    {
        entry.DepsHash = depsHash;
        entry.NodeCount = nodeCount;
        if (nodeCount > 0)
            arena.CaptureSubtree(startIndex, nodeCount, ref entry.Nodes);
        entry.Valid = true;
    }

    /// <summary>
    /// Detects fibers not visited in the current frame, invokes their UseEffect cleanup delegates, and reclaims slots.
    /// Zero allocations when no fibers unmount.
    /// </summary>
    public void SweepUnmounted()
    {
        _unmountedScratch.Clear();
        foreach (var kv in _fibers)
        {
            if (kv.Value.LastVisitedFrame < _frameGen)
                _unmountedScratch.Add(kv.Key);
        }

        if (_unmountedScratch.Count == 0)
            return;

        _deadKeyScratch.Clear();
        for (var i = 0; i < _unmountedScratch.Count; i++)
        {
            var deadFiber = _unmountedScratch[i];
            _fibers.Remove(deadFiber);
            _memoEntries.Remove(deadFiber);
        }

        foreach (var kv in _effectSlots)
        {
            if (!_fibers.ContainsKey(kv.Key.FiberId))
                _deadKeyScratch.Add(kv.Key);
        }
        for (var i = _deadKeyScratch.Count - 1; i >= 0; i--)
        {
            var key = _deadKeyScratch[i];
            if (_effectSlots.Remove(key, out var eff) && eff.Cleanup is not null)
            {
                eff.Cleanup.Invoke();
                UnmountCleanupCount++;
            }
        }

        _deadKeyScratch.Clear();
        foreach (var kv in _unmanagedSlots)
        {
            if (!_fibers.ContainsKey(kv.Key.FiberId))
                _deadKeyScratch.Add(kv.Key);
        }
        for (var i = 0; i < _deadKeyScratch.Count; i++)
            _unmanagedSlots.Remove(_deadKeyScratch[i]);

        _deadKeyScratch.Clear();
        foreach (var kv in _managedSlots)
        {
            if (!_fibers.ContainsKey(kv.Key.FiberId))
                _deadKeyScratch.Add(kv.Key);
        }
        for (var i = 0; i < _deadKeyScratch.Count; i++)
            _managedSlots.Remove(_deadKeyScratch[i]);

        if (_nodeTransitions.Count > 0)
        {
            _deadTransScratch.Clear();
            foreach (var kv in _nodeTransitions)
            {
                if (kv.Value.LastFrame < _frameGen)
                    _deadTransScratch.Add(kv.Key);
            }
            for (var i = 0; i < _deadTransScratch.Count; i++)
                _nodeTransitions.Remove(_deadTransScratch[i]);
        }
    }
}
