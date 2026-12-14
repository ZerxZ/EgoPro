using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Single managed layer inside <see cref="EgoScreenStack{TScreen}"/>.
/// Tracks transition progress, Z-index order, and focus restoration target with 0 per-frame allocations.
/// </summary>
public struct EgoScreenStackEntry<TScreen> where TScreen : unmanaged, Enum
{
    public TScreen Screen;
    public EgoId ReturnFocusId;
    public float Progress;
    public bool Closing;
    public int ZIndex;
}

/// <summary>
/// Zero-GC hierarchical modal / overlay screen stack for <see cref="EgoGui"/>.
/// Replaces ad-hoc boolean soup with deterministic Push / Pop / Replace semantics,
/// automatic Z-Index layering, smooth fade transitions, Reduced-Motion support, and focus restoration.
/// </summary>
public sealed class EgoScreenStack<TScreen> where TScreen : unmanaged, Enum
{
    private EgoScreenStackEntry<TScreen>[] _entries;
    private int _count;
    private readonly int _baseZIndex;
    private readonly int _zStep;

    public EgoScreenStack(int initialCapacity = 16, int baseZIndex = 300, int zStep = 12)
    {
        _entries = new EgoScreenStackEntry<TScreen>[Math.Max(4, initialCapacity)];
        _baseZIndex = baseZIndex;
        _zStep = Math.Max(4, zStep);
    }

    public int TotalVisibleCount => _count;

    public int ActiveCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                if (!_entries[i].Closing)
                    n++;
            }
            return n;
        }
    }

    public bool HasAnyOpen => ActiveCount > 0;

    /// <summary>True while any entry is mid-transition (opening or closing fade).</summary>
    public bool HasAnimating
    {
        get
        {
            for (int i = 0; i < _count; i++)
            {
                float p = _entries[i].Progress;
                if (_entries[i].Closing || (p > 0.005f && p < 0.995f))
                    return true;
            }
            return false;
        }
    }

    public ReadOnlySpan<EgoScreenStackEntry<TScreen>> Entries => _entries.AsSpan(0, _count);

    public bool TryGetTop(out TScreen screen)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (!_entries[i].Closing)
            {
                screen = _entries[i].Screen;
                return true;
            }
        }
        screen = default;
        return false;
    }

    public bool IsTop(TScreen screen) =>
        TryGetTop(out TScreen top) && EqualityComparer<TScreen>.Default.Equals(top, screen);

    public bool IsOpen(TScreen screen)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (!_entries[i].Closing && EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen))
                return true;
        }
        return false;
    }

    public float GetProgress(TScreen screen)
    {
        float best = 0f;
        for (int i = 0; i < _count; i++)
        {
            if (EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen) && _entries[i].Progress > best)
                best = _entries[i].Progress;
        }
        return best;
    }

    public int GetZIndex(TScreen screen)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen))
                return _entries[i].ZIndex;
        }
        return _baseZIndex;
    }

    public void SetProgressImmediate(TScreen screen, float progress)
    {
        float clamped = Math.Clamp(progress, 0f, 1f);
        for (int i = _count - 1; i >= 0; i--)
        {
            if (EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen))
            {
                _entries[i].Progress = clamped;
                if (clamped <= 0.001f && _entries[i].Closing)
                    RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>
    /// Pushes <paramref name="screen"/> onto the top of the stack.
    /// If <paramref name="allowDuplicate"/> is false and <paramref name="screen"/> already exists, promotes it to the top cleanly.
    /// </summary>
    public void Push(TScreen screen, EgoId returnFocusId = default, bool allowDuplicate = false)
    {
        if (!allowDuplicate)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                if (EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen))
                {
                    var existing = _entries[i];
                    existing.Closing = false;
                    if (returnFocusId.IsValid && !existing.ReturnFocusId.IsValid)
                        existing.ReturnFocusId = returnFocusId;
                    RemoveAt(i);
                    AppendEntry(existing);
                    ReassignZIndices();
                    return;
                }
            }
        }

        AppendEntry(new EgoScreenStackEntry<TScreen>
        {
            Screen = screen,
            ReturnFocusId = returnFocusId,
            Progress = 0.02f,
            Closing = false,
            ZIndex = _baseZIndex,
        });
        ReassignZIndices();
    }

    /// <summary>Closes all currently open layers and pushes <paramref name="screen"/> as the sole active root layer.</summary>
    public void SwitchRoot(TScreen screen, EgoId returnFocusId = default, bool snapPrevious = true)
    {
        Clear(snapPrevious);
        Push(screen, returnFocusId, allowDuplicate: false);
    }

    /// <summary>Replaces the active top layer with <paramref name="screen"/> while keeping underlying layers intact.</summary>
    public void ReplaceTop(TScreen screen, bool snapOld = true)
    {
        EgoId inheritedFocus = default;
        if (Pop(out EgoId prevFocus, snapOld))
            inheritedFocus = prevFocus;
        Push(screen, inheritedFocus, allowDuplicate: false);
    }

    /// <summary>Pops only the top-most active layer and outputs its saved focus-restoration target.</summary>
    public bool Pop(out EgoId restoreFocusId, bool snap = false)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (!_entries[i].Closing)
            {
                restoreFocusId = _entries[i].ReturnFocusId;
                if (snap)
                {
                    RemoveAt(i);
                    ReassignZIndices();
                }
                else
                {
                    _entries[i].Closing = true;
                }
                return true;
            }
        }
        restoreFocusId = default;
        return false;
    }

    public bool Pop(bool snap = false) => Pop(out _, snap);

    /// <summary>Closes a specific screen anywhere in the stack.</summary>
    public bool Close(TScreen screen, bool snap = false)
    {
        bool found = false;
        for (int i = _count - 1; i >= 0; i--)
        {
            if (EqualityComparer<TScreen>.Default.Equals(_entries[i].Screen, screen))
            {
                found = true;
                if (snap)
                    RemoveAt(i);
                else
                    _entries[i].Closing = true;
            }
        }
        if (found && snap)
            ReassignZIndices();
        return found;
    }

    public void Clear(bool snap = false)
    {
        if (snap)
        {
            _count = 0;
            return;
        }
        for (int i = 0; i < _count; i++)
            _entries[i].Closing = true;
    }

    /// <summary>Advances open/close transition channels. Returns true while any layer is actively animating.</summary>
    public bool Tick(float dt, bool reducedMotion = false)
    {
        float safeDt = Math.Clamp(dt, 0.0001f, 0.05f);
        bool animating = false;

        for (int i = _count - 1; i >= 0; i--)
        {
            ref var e = ref _entries[i];
            float target = e.Closing ? 0f : 1f;
            if (reducedMotion)
            {
                e.Progress = target;
            }
            else
            {
                float speed = e.Closing ? 18f : 15f;
                e.Progress = EgoOrbitalMotionPool.ExpSmooth(e.Progress, target, speed, safeDt);
                if (MathF.Abs(e.Progress - target) < 0.003f)
                    e.Progress = target;
                else
                    animating = true;
            }

            if (e.Closing && e.Progress <= 0.002f)
            {
                RemoveAt(i);
                ReassignZIndices();
            }
        }

        return animating;
    }

    private void AppendEntry(in EgoScreenStackEntry<TScreen> entry)
    {
        if (_count >= _entries.Length)
            Array.Resize(ref _entries, _entries.Length * 2);
        _entries[_count++] = entry;
    }

    private void RemoveAt(int index)
    {
        int tail = _count - 1 - index;
        if (tail > 0)
            Array.Copy(_entries, index + 1, _entries, index, tail);
        _count--;
    }

    private void ReassignZIndices()
    {
        for (int i = 0; i < _count; i++)
            _entries[i].ZIndex = _baseZIndex + i * _zStep;
    }
}
