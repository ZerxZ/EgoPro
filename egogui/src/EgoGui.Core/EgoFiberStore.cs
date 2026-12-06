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

    // Scoped Context stacks keyed by Type
    private readonly Dictionary<Type, Stack<object?>> _contextStacks = new(16);

    // Reusable scratch lists so EndFrame sweep allocates 0 bytes
    private readonly List<EgoId> _unmountedScratch = new(32);
    private readonly List<HookKey> _deadKeyScratch = new(64);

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
    }
}
