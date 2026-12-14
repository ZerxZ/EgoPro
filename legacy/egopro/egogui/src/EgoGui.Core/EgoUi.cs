using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

public enum EgoFrameStatus : byte
{
    Active = 0,
    Idle = 1,
}

public enum EgoMultiPassStage : byte
{
    Measure = 0,
    Render = 1,
}

/// <summary>
/// Immediate-mode widget interaction result (value type, 0 heap allocation).
/// </summary>
public readonly record struct EgoWidgetResult(EgoId Id, int NodeIndex, EgoRect PrevRect, bool Hovered, bool Active, bool Clicked, bool Focused);

/// <summary>
/// Unified PanGui + React Hooks + HTML/CSS + ImGui UI context.
/// Zero managed allocations per frame in steady state.
/// </summary>
public sealed class EgoUi
{
    private struct ScopeEntry
    {
        public int NodeIndex;
        public EgoId ScopeId;
        public int HookCursor;
        public int ChildOrdinal;
    }

    private readonly UiNodeArena _arena;
    private readonly FrameTextArena _textArena;
    private readonly EgoDrawBuffer _drawBuffer;
    private readonly EgoLayoutSolver _solver;
    private readonly EgoFiberStore _fibers;
    private readonly Dictionary<EgoId, EgoRect> _prevRects = new(512);
    private readonly Dictionary<EgoId, EgoVec2> _prevContentSizes = new(512);

    private ScopeEntry[] _scopeStack = new ScopeEntry[64];
    private int _scopeDepth;
    private IEgoCustomDrawer?[] _customDrawers = new IEgoCustomDrawer?[32];
    private int _customDrawerCount;
    private EgoInputFrame _input;
    private IEgoTextMeasurer _textMeasurer;
    private char[] _typedTextBuf = new char[64];
    private int _typedTextLen;
    private bool _wheelConsumed;
    private bool _keyConsumed;
    private bool _pointerReleaseConsumed;
    private float _elapsedTime;

    public EgoUi(IEgoTextMeasurer? textMeasurer = null, int initialNodeCapacity = 2048)
    {
        _arena = new UiNodeArena(initialNodeCapacity);
        _textArena = new FrameTextArena(16384);
        _drawBuffer = new EgoDrawBuffer(initialNodeCapacity * 2, initialNodeCapacity * 6, initialNodeCapacity * 9);
        _solver = new EgoLayoutSolver();
        _fibers = new EgoFiberStore();
        _textMeasurer = textMeasurer ?? DefaultTextMeasurer.Instance;
        Theme = EgoThemeVars.CreateDefaultDark();
        Clipboard = new InMemoryClipboard();
        ImeBridge = NullImeBridge.Instance;
    }

    public UiNodeArena Arena => _arena;
    public FrameTextArena TextArena => _textArena;
    public EgoDrawBuffer DrawBuffer => _drawBuffer;
    public EgoFiberStore Fibers => _fibers;
    public EgoThemeVars Theme { get; set; }
    public IEgoClipboard Clipboard { get; set; }
    public IEgoImeBridge ImeBridge { get; set; }
    public EgoInputFrame Input => _input;
    public float ElapsedTime => _elapsedTime;
    public bool WheelConsumedThisFrame => _wheelConsumed;
    public bool KeyConsumedThisFrame => _keyConsumed;
    public bool PointerReleaseConsumedThisFrame => _pointerReleaseConsumed;
    public ReadOnlySpan<char> TypedText => _typedTextBuf.AsSpan(0, _typedTextLen);

    private struct PendingScrollAdjustment
    {
        public EgoId ContainerId;
        public EgoVec2 Delta;
    }

    private EgoId _pendingKeyboardActivateId;
    private EgoId _activeKeyboardActivateId;
    private readonly PendingScrollAdjustment[] _pendingScrollAdjustments = new PendingScrollAdjustment[8];
    private int _pendingScrollAdjustmentCount;

    public EgoFrameStatus LastFrameStatus { get; private set; }
    public bool WantCaptureMouse => _solver.WantCaptureMouse;
    public bool WantCaptureKeyboard => _solver.WantCaptureKeyboard;
    public EgoId HoveredId => _solver.HoveredId;
    public EgoId ActiveId => _solver.ActiveId;
    public EgoId FocusedId => _solver.FocusedId;
    public EgoId ClickedId => _solver.ClickedId;
    public bool FocusRingVisible
    {
        get => _solver.FocusRingVisible;
        set => _solver.FocusRingVisible = value;
    }

    public void SetTextMeasurer(IEgoTextMeasurer measurer) => _textMeasurer = measurer;
    public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold = false, float maxWidth = float.PositiveInfinity, bool monospace = false) =>
        monospace
            ? _textMeasurer.MeasureText(text, fontSize, bold, maxWidth, monospace: true)
            : _textMeasurer.MeasureText(text, fontSize, bold, maxWidth);

    public void SetFocus(EgoId id) { _solver.SetFocused(id); _fibers.MarkDirty(); }
    public void ClearFocus() { _solver.SetFocused(default); _solver.FocusRingVisible = false; _fibers.MarkDirty(); }
    public void QueueKeyboardActivation(EgoId id) { _pendingKeyboardActivateId = id; _fibers.MarkDirty(); }
    public bool IsFocused(EgoId id) => id.IsValid && _solver.FocusedId == id;
    public void RequestDirty() => _fibers.MarkDirty();
    public void RequestActiveAnimation() => _fibers.MarkActiveAnimation();

    /// <summary>
    /// Queues a zero-GC scroll-into-view adjustment for a scrollable container when keyboard/gamepad focus moves outside its viewport.
    /// </summary>
    public void QueueScrollIntoViewDelta(EgoId containerId, EgoVec2 delta)
    {
        if (!containerId.IsValid || (MathF.Abs(delta.X) < 0.5f && MathF.Abs(delta.Y) < 0.5f))
            return;
        for (int i = 0; i < _pendingScrollAdjustmentCount; i++)
        {
            if (_pendingScrollAdjustments[i].ContainerId == containerId)
            {
                _pendingScrollAdjustments[i].Delta = delta;
                _fibers.MarkDirty();
                return;
            }
        }
        if (_pendingScrollAdjustmentCount < _pendingScrollAdjustments.Length)
        {
            _pendingScrollAdjustments[_pendingScrollAdjustmentCount++] = new PendingScrollAdjustment
            {
                ContainerId = containerId,
                Delta = delta,
            };
            _fibers.MarkDirty();
        }
    }

    /// <summary>Consumes any pending focus scroll-into-view delta queued for <paramref name="containerId"/>.</summary>
    public bool TryConsumePendingScrollDelta(EgoId containerId, out EgoVec2 delta)
    {
        if (containerId.IsValid)
        {
            for (int i = 0; i < _pendingScrollAdjustmentCount; i++)
            {
                if (_pendingScrollAdjustments[i].ContainerId == containerId)
                {
                    delta = _pendingScrollAdjustments[i].Delta;
                    int last = --_pendingScrollAdjustmentCount;
                    if (i < last)
                        _pendingScrollAdjustments[i] = _pendingScrollAdjustments[last];
                    return true;
                }
            }
        }
        delta = EgoVec2.Zero;
        return false;
    }

    /// <summary>
    /// Feeds multi-character UTF-16 text (e.g. IME commit or paste burst) for the current frame with 0 heap allocations.
    /// Call right after <see cref="BeginFrame"/> (or before; cleared at next <see cref="EndFrame"/>).
    /// </summary>
    public void FeedTextInput(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return;
        var needed = _typedTextLen + text.Length;
        if (needed > _typedTextBuf.Length)
            Array.Resize(ref _typedTextBuf, Math.Max(_typedTextBuf.Length * 2, needed));
        text.CopyTo(_typedTextBuf.AsSpan(_typedTextLen));
        _typedTextLen = needed;
        _fibers.MarkDirty();
    }

    public void ConsumeScrollWheel() => _wheelConsumed = true;

    /// <summary>
    /// Consumes the current frame's <see cref="EgoInputFrame.PointerReleased"/> edge so opening,
    /// closing, or switching modals/overlays within the same frame never double-fires or self-closes.
    /// </summary>
    public void ConsumePointerRelease()
    {
        _pointerReleaseConsumed = true;
        _input.PointerReleased = false;
    }

    public bool TryConsumePointerRelease(bool condition = true)
    {
        if (!condition || _pointerReleaseConsumed || !_input.PointerReleased)
            return false;
        _pointerReleaseConsumed = true;
        _input.PointerReleased = false;
        return true;
    }

    public bool TryConsumeScrollWheel(EgoRect bounds, out EgoVec2 delta)
    {
        if (_wheelConsumed || bounds.IsEmpty || !bounds.Contains(_input.PointerPos) ||
            (_input.ScrollDelta.X == 0f && _input.ScrollDelta.Y == 0f))
        {
            delta = EgoVec2.Zero;
            return false;
        }
        _wheelConsumed = true;
        delta = _input.ScrollDelta;
        return true;
    }

    public bool ConsumeKey(EgoKey key, EgoKeyModifiers requiredMods = EgoKeyModifiers.None)
    {
        if (_keyConsumed || _input.PressedKey != key)
            return false;
        if (requiredMods != EgoKeyModifiers.None && (_input.Modifiers & requiredMods) != requiredMods)
            return false;
        _keyConsumed = true;
        return true;
    }

    public void BeginFrame(in EgoInputFrame input)
    {
        _input = input;
        _elapsedTime += input.DeltaTime > 0f ? input.DeltaTime : (1f / 60f);
        _wheelConsumed = false;
        _keyConsumed = false;
        _pointerReleaseConsumed = false;
        if (input.TypedChar != '\0')
        {
            if (_typedTextLen >= _typedTextBuf.Length)
                Array.Resize(ref _typedTextBuf, _typedTextBuf.Length * 2);
            _typedTextBuf[_typedTextLen++] = input.TypedChar;
        }

        _activeKeyboardActivateId = _pendingKeyboardActivateId;
        _pendingKeyboardActivateId = default;

        _arena.Reset();
        _textArena.Reset();
        _fibers.BeginFrame();
        if (_customDrawerCount > 0)
        {
            Array.Clear(_customDrawers, 0, _customDrawerCount);
            _customDrawerCount = 0;
        }
        _scopeDepth = 0;

        var rootStyle = EgoNodeStyle.Default;
        rootStyle.Width = EgoLength.Px(input.ViewportSize.X);
        rootStyle.Height = EgoLength.Px(input.ViewportSize.Y);
        rootStyle.Overflow = EgoOverflow.Hidden;

        var rootIdx = _arena.AllocNode(-1, EgoId.Root, UiNodeKind.Box, rootStyle);
        PushScope(rootIdx, EgoId.Root);
    }

    public EgoFrameStatus EndFrame()
    {
        // Close any unclosed scopes safely back to root
        _scopeDepth = 0;

        _solver.FocusRingColor = Theme.GetColor("--focus-ring", EgoColor.FromHex("#38BDF8"));
        _solver.Solve(_arena, _textArena, _textMeasurer, _input, _drawBuffer, _customDrawers.AsSpan(0, _customDrawerCount), _fibers);

        // Cache resolved layout rects & content sizes for next-frame zero-latency hit/scroll/MultiPass queries
        var nodes = _arena.Nodes;
        for (var i = 0; i < nodes.Length; i++)
        {
            ref readonly var n = ref nodes[i];
            if (n.Id.IsValid)
            {
                _prevRects[n.Id] = n.LayoutRect;
                _prevContentSizes[n.Id] = n.ContentSize;
            }
        }

        _fibers.SweepUnmounted();

        var hadTyped = _typedTextLen > 0;
        _typedTextLen = 0;

        LastFrameStatus = (!_input.HasInteractionEvent && !hadTyped && !_fibers.HasActiveAnimations && !_fibers.IsDirty)
            ? EgoFrameStatus.Idle
            : EgoFrameStatus.Active;

        return LastFrameStatus;
    }

    public EgoRect GetLastRect(EgoId id) =>
        _prevRects.TryGetValue(id, out var r) ? r : EgoRect.Empty;

    public EgoVec2 GetLastContentSize(EgoId id) =>
        _prevContentSizes.TryGetValue(id, out var s) ? s : EgoVec2.Zero;

    public ReadOnlySpan<char> GetText(EgoTextSlice slice) => _textArena.GetSpan(slice);

    // -------------------------------------------------------------------------
    // React-Style Hooks (Zero-GC Unmanaged Slab + Automatic Unmount Cleanup)
    // -------------------------------------------------------------------------

    private ref ScopeEntry CurrentScope => ref _scopeStack[_scopeDepth - 1];

    public EgoState<T> UseState<T>(T initial) where T : unmanaged
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseState(scope.ScopeId, scope.HookCursor++, initial);
    }

    public EgoState<T> UseRef<T>(T initial) where T : unmanaged => UseState(initial);

    public EgoRefBox<T> UseManagedState<T>(T initial)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseManagedState(scope.ScopeId, scope.HookCursor++, initial);
    }

    public void UseEffect(ulong depsHash, Func<Action?> effect)
    {
        ref var scope = ref CurrentScope;
        _fibers.UseEffect(scope.ScopeId, scope.HookCursor++, depsHash, effect);
    }

    public float UseSpring(float target, float stiffness = 320f, float damping = 26f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseSpring(scope.ScopeId, scope.HookCursor++, target, stiffness, damping, _input.DeltaTime);
    }

    public EgoVec2 UseSpring(EgoVec2 target, float stiffness = 320f, float damping = 26f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseSpring(scope.ScopeId, scope.HookCursor++, target, stiffness, damping, _input.DeltaTime);
    }

    public float UseTween(float target, float duration = 0.22f, EgoEase ease = EgoEase.OutCubic, float delay = 0f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseTween(scope.ScopeId, scope.HookCursor++, target, duration, ease, delay, _input.DeltaTime);
    }

    public EgoVec2 UseTween(EgoVec2 target, float duration = 0.22f, EgoEase ease = EgoEase.OutCubic, float delay = 0f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseTween(scope.ScopeId, scope.HookCursor++, target, duration, ease, delay, _input.DeltaTime);
    }

    public EgoColor UseTween(EgoColor target, float duration = 0.18f, EgoEase ease = EgoEase.OutCubic, float delay = 0f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseTween(scope.ScopeId, scope.HookCursor++, target, duration, ease, delay, _input.DeltaTime);
    }

    public EgoRect UseTween(EgoRect target, float duration = 0.22f, EgoEase ease = EgoEase.OutCubic, float delay = 0f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseTween(scope.ScopeId, scope.HookCursor++, target, duration, ease, delay, _input.DeltaTime);
    }

    public float UseMountTween(float from = 0f, float to = 1f, float duration = 0.24f, EgoEase ease = EgoEase.OutCubic, float delay = 0f)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseMountTween(scope.ScopeId, scope.HookCursor++, from, to, duration, ease, delay, _input.DeltaTime);
    }

    public float UseLoopTween(float from = 0f, float to = 1f, float duration = 1.0f, EgoEase ease = EgoEase.InOutSine, EgoTweenLoopMode mode = EgoTweenLoopMode.PingPong)
    {
        ref var scope = ref CurrentScope;
        return _fibers.UseLoopTween(scope.ScopeId, scope.HookCursor++, from, to, duration, ease, mode, _input.DeltaTime);
    }

    public EgoContextScope<T> Provide<T>(T value)
    {
        _fibers.PushContext(value);
        return new EgoContextScope<T>(_fibers);
    }

    public T? UseContext<T>() => _fibers.UseContext<T>();

    // -------------------------------------------------------------------------
    // Keyed Reconciliation & Zero-VDOM Subtree Memoization
    // -------------------------------------------------------------------------

    public EgoKeyScope Key(long key)
    {
        ref var cur = ref CurrentScope;
        var keyedId = cur.ScopeId.Combine(key);
        _fibers.TouchFiber(keyedId);
        PushScope(cur.NodeIndex, keyedId);
        return new EgoKeyScope(this);
    }

    public EgoKeyScope Key(ReadOnlySpan<char> key)
    {
        ref var cur = ref CurrentScope;
        var keyedId = cur.ScopeId.Combine(key);
        _fibers.TouchFiber(keyedId);
        PushScope(cur.NodeIndex, keyedId);
        return new EgoKeyScope(this);
    }

    /// <summary>
    /// React.memo equivalent without VDOM: if <paramref name="depsHash"/> matches the previous frame,
    /// replays the cached Arena node slice directly and returns <c>ShouldRender == false</c>.
    /// </summary>
    public EgoMemoScope Memo(ReadOnlySpan<char> id, ulong depsHash)
    {
        ref var cur = ref CurrentScope;
        var memoId = cur.ScopeId.Combine(id);
        if (_fibers.TryGetMemo(memoId, depsHash, out var entry))
        {
            _arena.ReplaySubtree(cur.NodeIndex, entry.Nodes.AsSpan(0, entry.NodeCount));
            return new EgoMemoScope(this, entry, depsHash, startNodeIndex: -1, shouldRender: false);
        }

        var startIndex = _arena.Count;
        PushScope(cur.NodeIndex, memoId);
        return new EgoMemoScope(this, entry, depsHash, startIndex, shouldRender: true);
    }

    /// <summary>
    /// PanGui-style explicit Multi-Pass escape hatch for complex sibling-dependent components.
    /// </summary>
    public void MultiPass<TState>(ReadOnlySpan<char> id, in TState state, Action<EgoUi, EgoMultiPassStage, EgoRect, TState> render)
    {
        var scopeId = DeriveChildId(id);
        var prevRect = GetLastRect(scopeId);
        render(this, EgoMultiPassStage.Measure, prevRect, state);
        render(this, EgoMultiPassStage.Render, prevRect, state);
    }

    // -------------------------------------------------------------------------
    // PanGui / HTML / UXML Fluent Containers & Widgets
    // -------------------------------------------------------------------------

    public EgoNodeScope Div(ReadOnlySpan<char> id = default) => OpenContainer(id, UiNodeKind.Box, EgoNodeStyle.Default);
    public EgoNodeScope Box(ReadOnlySpan<char> id = default) => OpenContainer(id, UiNodeKind.Box, EgoNodeStyle.Default);

    public EgoNodeScope Row(ReadOnlySpan<char> id = default)
    {
        var s = EgoNodeStyle.Default;
        s.FlexDirection = EgoFlexDirection.Row;
        s.AlignItems = EgoAlign.Center;
        return OpenContainer(id, UiNodeKind.Box, s);
    }

    public EgoNodeScope Column(ReadOnlySpan<char> id = default)
    {
        var s = EgoNodeStyle.Default;
        s.FlexDirection = EgoFlexDirection.Column;
        return OpenContainer(id, UiNodeKind.Box, s);
    }

    public EgoNodeScope Grid(ReadOnlySpan<char> id, scoped in EgoGridTemplate columns)
    {
        var s = EgoNodeStyle.Default;
        s.Display = EgoDisplay.Grid;
        s.GridColumns = columns;
        return OpenContainer(id, UiNodeKind.Box, s);
    }

    public EgoNodeScope Scroll(ReadOnlySpan<char> id)
    {
        var s = EgoNodeStyle.Default;
        s.Overflow = EgoOverflow.Scroll;
        var scope = OpenContainer(id, UiNodeKind.Scroll, s);

        ref var node = ref _arena.Get(scope.NodeIndex);
        node.Flags |= UiNodeFlags.ClipChildren | UiNodeFlags.CapturesPointer | UiNodeFlags.ConsumesWheel;

        var scrollState = UseState(EgoVec2.Zero);
        var prevRect = GetLastRect(node.Id);
        var prevContent = GetLastContentSize(node.Id);
        var maxX = prevRect.IsEmpty ? float.MaxValue : MathF.Max(0f, prevContent.X - MathF.Max(0f, prevRect.Width - node.Style.Padding.Horizontal));
        var maxY = prevRect.IsEmpty ? float.MaxValue : MathF.Max(0f, prevContent.Y - MathF.Max(0f, prevRect.Height - node.Style.Padding.Vertical));

        if (TryConsumePendingScrollDelta(node.Id, out var focusScroll))
        {
            var nextX = Math.Clamp(scrollState.Ref.X + focusScroll.X, 0f, maxX);
            var nextY = Math.Clamp(scrollState.Ref.Y + focusScroll.Y, 0f, maxY);
            scrollState.Value = new EgoVec2(nextX, nextY);
        }

        if (TryConsumeScrollWheel(prevRect, out var wheel))
        {
            var nextY = Math.Clamp(scrollState.Ref.Y - wheel.Y * 36f, 0f, maxY);
            var nextX = Math.Clamp(scrollState.Ref.X - wheel.X * 36f, 0f, maxX);
            scrollState.Value = new EgoVec2(nextX, nextY);
        }
        else if (!prevRect.IsEmpty)
        {
            var clampedX = Math.Clamp(scrollState.Ref.X, 0f, maxX);
            var clampedY = Math.Clamp(scrollState.Ref.Y, 0f, maxY);
            if (clampedX != scrollState.Ref.X || clampedY != scrollState.Ref.Y)
                scrollState.Value = new EgoVec2(clampedX, clampedY);
        }
        node.ScrollOffset = scrollState.Value;
        return scope;
    }

    public EgoLeafHandle Label(ReadOnlySpan<char> id, ReadOnlySpan<char> text)
    {
        var style = EgoNodeStyle.Default;
        style.TextColor = Theme.GetColor("--text-primary", EgoColor.White);
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.Text, style);
        _arena.Get(idx).Text = _textArena.Alloc(text);
        return new EgoLeafHandle(this, idx);
    }

    public EgoLeafHandle Label(ReadOnlySpan<char> id, [InterpolatedStringHandlerArgument("")] ref EgoTextBuilder text)
    {
        var style = EgoNodeStyle.Default;
        style.TextColor = Theme.GetColor("--text-primary", EgoColor.White);
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.Text, style);
        _arena.Get(idx).Text = text.Finish();
        return new EgoLeafHandle(this, idx);
    }

    public EgoLeafHandle Span(ReadOnlySpan<char> id, ReadOnlySpan<char> text) => Label(id, text);

    public EgoLeafHandle Button(ReadOnlySpan<char> id, ReadOnlySpan<char> label)
    {
        var style = CreateDefaultButtonStyle();
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.Button, style);
        ref var node = ref _arena.Get(idx);
        node.Flags |= UiNodeFlags.Interactive | UiNodeFlags.CapturesPointer;
        node.Text = _textArena.Alloc(label);
        return new EgoLeafHandle(this, idx);
    }

    public EgoLeafHandle Button(ReadOnlySpan<char> id, [InterpolatedStringHandlerArgument("")] ref EgoTextBuilder label)
    {
        var style = CreateDefaultButtonStyle();
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.Button, style);
        ref var node = ref _arena.Get(idx);
        node.Flags |= UiNodeFlags.Interactive | UiNodeFlags.CapturesPointer;
        node.Text = label.Finish();
        return new EgoLeafHandle(this, idx);
    }

    private EgoNodeStyle CreateDefaultButtonStyle()
    {
        var style = EgoNodeStyle.Default;
        style.Background = Theme.GetColor("--bg-card", EgoColor.FromHex("#24324A"));
        style.HoverBackground = Theme.GetColor("--bg-card-hover", EgoColor.FromHex("#32476A"));
        style.ActiveBackground = Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE"));
        style.BorderColor = Theme.GetColor("--border-subtle", EgoColor.FromHex("#3E547A"));
        style.BorderWidth = 1f;
        style.Padding = EgoEdges.Symmetric(7f, 14f);
        style.Radius = EgoCornerRadii.All(Theme.GetNumber("--radius-sm", 6f));
        style.TextColor = Theme.GetColor("--text-primary", EgoColor.White);
        style.AlignItems = EgoAlign.Center;
        style.JustifyContent = EgoJustify.Center;
        return style;
    }

    public EgoLeafHandle CustomDraw(ReadOnlySpan<char> id, IEgoCustomDrawer? drawer)
    {
        var style = EgoNodeStyle.Default;
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.CustomDraw, style);
        if (drawer is not null)
        {
            var handle = _customDrawerCount;
            if (handle >= _customDrawers.Length)
                Array.Resize(ref _customDrawers, _customDrawers.Length * 2);
            _customDrawers[handle] = drawer;
            _customDrawerCount = handle + 1;
            _arena.Get(idx).CustomDrawHandle = handle;
        }
        return new EgoLeafHandle(this, idx);
    }

    public EgoLeafHandle Image(ReadOnlySpan<char> id, ulong textureId)
    {
        var style = EgoNodeStyle.Default;
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.Image, style);
        _arena.Get(idx).TextureId = textureId;
        return new EgoLeafHandle(this, idx);
    }

    public EgoLeafHandle ProgressBar(ReadOnlySpan<char> id, float normalized01)
    {
        var style = EgoNodeStyle.Default;
        style.Height = EgoLength.Px(10f);
        style.Background = Theme.GetColor("--bg-input", EgoColor.FromHex("#111724"));
        style.Radius = EgoCornerRadii.All(5f);

        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, UiNodeKind.ProgressBar, style);
        ref var node = ref _arena.Get(idx);
        node.ScalarValue = Math.Clamp(normalized01, 0f, 1f);
        node.AccentColor = Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE"));
        return new EgoLeafHandle(this, idx);
    }

    public bool Toggle(ReadOnlySpan<char> id, ReadOnlySpan<char> label, ref bool value)
    {
        var btn = Button(id, label);
        ref var node = ref _arena.Get(btn.NodeIndex);
        if (value)
        {
            node.Flags |= UiNodeFlags.Checked;
            node.Style.BorderColor = Theme.GetColor("--accent-gold", EgoColor.FromHex("#E9C46A"));
            node.Style.BorderWidth = 2f;
        }
        if (btn.Clicked())
        {
            value = !value;
            _fibers.MarkDirty();
            return true;
        }
        return false;
    }

    public bool Slider(ReadOnlySpan<char> id, ref float value, float min, float max)
    {
        var norm = max > min ? Math.Clamp((value - min) / (max - min), 0f, 1f) : 0f;
        var bar = ProgressBar(id, norm);
        ref var node = ref _arena.Get(bar.NodeIndex);
        node.Kind = UiNodeKind.Slider;
        node.Style.Height = EgoLength.Px(16f);
        node.Flags |= UiNodeFlags.Interactive | UiNodeFlags.CapturesPointer | UiNodeFlags.CapturesHorizontalNav;

        if (FocusRingVisible && _solver.FocusedId == node.Id && max > min)
        {
            int dirStep = 0;
            if (_input.NavDir == EgoNavDir.Left || _input.PressedKey == EgoKey.Left)
                dirStep = -1;
            else if (_input.NavDir == EgoNavDir.Right || _input.PressedKey == EgoKey.Right)
                dirStep = 1;

            if (dirStep != 0)
            {
                float stepFrac = (_input.Modifiers & EgoKeyModifiers.Shift) != 0 ? 0.10f : 0.05f;
                var t = Math.Clamp(norm + dirStep * stepFrac, 0f, 1f);
                var next = min + (max - min) * t;
                if (MathF.Abs(next - value) > 0.0001f)
                {
                    value = next;
                    node.ScalarValue = t;
                    _fibers.MarkDirty();
                    return true;
                }
            }
        }

        var prev = GetLastRect(node.Id);
        if (!prev.IsEmpty && _solver.ActiveId == node.Id && _input.PointerDown)
        {
            var t = Math.Clamp((_input.PointerPos.X - prev.X) / MathF.Max(1f, prev.Width), 0f, 1f);
            var next = min + (max - min) * t;
            if (MathF.Abs(next - value) > 0.0001f)
            {
                value = next;
                node.ScalarValue = t;
                _fibers.MarkDirty();
                return true;
            }
        }
        return false;
    }

    // -------------------------------------------------------------------------
    // Internal Scope Management
    // -------------------------------------------------------------------------

    internal EgoNodeScope OpenContainer(scoped ReadOnlySpan<char> id, UiNodeKind kind, scoped in EgoNodeStyle style)
    {
        var nodeId = DeriveChildId(id);
        var idx = _arena.AllocNode(CurrentScope.NodeIndex, nodeId, kind, style);
        PushScope(idx, nodeId);
        return new EgoNodeScope(this, idx);
    }

    internal EgoId DeriveChildId(ReadOnlySpan<char> localId)
    {
        ref var cur = ref CurrentScope;
        var ordinal = cur.ChildOrdinal++;
        return localId.IsEmpty
            ? cur.ScopeId.Combine(ordinal)
            : cur.ScopeId.Combine(localId);
    }

    internal void PushScope(int nodeIndex, EgoId scopeId)
    {
        if (_scopeDepth >= _scopeStack.Length)
            Array.Resize(ref _scopeStack, _scopeStack.Length * 2);

        _scopeStack[_scopeDepth++] = new ScopeEntry
        {
            NodeIndex = nodeIndex,
            ScopeId = scopeId,
            HookCursor = 0,
            ChildOrdinal = 0,
        };
    }

    /// <summary>Explicitly pops the active container/key scope (used by C99 ABI and dynamic script bindings).</summary>
    public void CloseOpenScope() => PopScope();

    internal void PopScope()
    {
        if (_scopeDepth > 1)
            _scopeDepth--;
    }

    internal EgoWidgetResult EvaluateResult(int nodeIndex)
    {
        ref readonly var node = ref _arena.Get(nodeIndex);
        var id = node.Id;
        var prev = GetLastRect(id);
        if ((node.Flags & UiNodeFlags.Disabled) != 0)
            return new EgoWidgetResult(id, nodeIndex, prev, false, false, false, false);
        var hovered = id == _solver.HoveredId;
        var active = id == _solver.ActiveId;
        var focused = id == _solver.FocusedId;
        // Click fires cleanly on pointer release over the previously active & hovered node OR keyboard/gamepad NavAccept on focused node
        var clicked = (_input.PointerReleased && active && hovered) || (id.IsValid && id == _activeKeyboardActivateId);
        return new EgoWidgetResult(id, nodeIndex, prev, hovered, active, clicked, focused);
    }
}

public readonly ref struct EgoContextScope<T>
{
    private readonly EgoFiberStore _fibers;
    internal EgoContextScope(EgoFiberStore fibers) => _fibers = fibers;
    public void Dispose() => _fibers.PopContext<T>();
}

public readonly ref struct EgoKeyScope
{
    private readonly EgoUi _ui;
    internal EgoKeyScope(EgoUi ui) => _ui = ui;
    public void Dispose() => _ui.PopScope();
}

public readonly ref struct EgoMemoScope
{
    private readonly EgoUi _ui;
    private readonly EgoFiberStore.MemoEntry _entry;
    private readonly ulong _depsHash;
    private readonly int _startNodeIndex;

    public bool ShouldRender { get; }

    internal EgoMemoScope(EgoUi ui, EgoFiberStore.MemoEntry entry, ulong depsHash, int startNodeIndex, bool shouldRender)
    {
        _ui = ui;
        _entry = entry;
        _depsHash = depsHash;
        _startNodeIndex = startNodeIndex;
        ShouldRender = shouldRender;
    }

    public void Dispose()
    {
        if (!ShouldRender) return;
        _ui.PopScope();
        var count = _ui.Arena.Count - _startNodeIndex;
        _ui.Fibers.StoreMemo(_entry, _depsHash, _ui.Arena, _startNodeIndex, count);
    }
}

/// <summary>
/// Zero-alloc fluent container scope (PanGui + CSS style chaining).
/// Shared style, transform, transition, flag, and query methods are compile-time generated via <see cref="EgoFluentStyleAttribute"/>.
/// </summary>
[EgoFluentStyle]
public readonly ref partial struct EgoNodeScope
{
    private readonly EgoUi _ui;
    public int NodeIndex { get; }

    internal EgoNodeScope(EgoUi ui, int nodeIndex)
    {
        _ui = ui;
        NodeIndex = nodeIndex;
    }

    public EgoNodeScope Row() { Style.FlexDirection = EgoFlexDirection.Row; return this; }
    public EgoNodeScope Column() { Style.FlexDirection = EgoFlexDirection.Column; return this; }
    public EgoNodeScope Wrap() { Style.FlexWrap = EgoFlexWrap.Wrap; return this; }
    public EgoNodeScope Grid(scoped in EgoGridTemplate cols) { Style.Display = EgoDisplay.Grid; Style.GridColumns = cols; return this; }
    public EgoNodeScope Gap(float gap) { Style.Gap = gap; return this; }
    public EgoNodeScope RowGap(float gap) { Style.RowGap = gap; return this; }
    public EgoNodeScope ColGap(float gap) { Style.ColumnGap = gap; return this; }
    public EgoNodeScope Justify(EgoJustify j) { Style.JustifyContent = j; return this; }
    public EgoNodeScope Align(EgoAlign a) { Style.AlignItems = a; return this; }
    public EgoNodeScope Position(EgoPosition pos) { Style.Position = pos; return this; }
    public EgoNodeScope Inset(float top, float left) { Style.InsetTop = EgoLength.Px(top); Style.InsetLeft = EgoLength.Px(left); return this; }
    public EgoNodeScope InsetRightBottom(float right, float bottom) { Style.InsetRight = EgoLength.Px(right); Style.InsetBottom = EgoLength.Px(bottom); return this; }
    public EgoNodeScope InsetAll(float px) { Style.InsetTop = EgoLength.Px(px); Style.InsetRight = EgoLength.Px(px); Style.InsetBottom = EgoLength.Px(px); Style.InsetLeft = EgoLength.Px(px); return this; }
    public EgoNodeScope ZIndex(int z) { Style.ZIndex = z; return this; }
    public EgoNodeScope Overflow(EgoOverflow o) { Style.Overflow = o; return this; }
    public EgoNodeScope InitialFocus(bool preferred = true)
    {
        ref var flags = ref _ui.Arena.Get(NodeIndex).Flags;
        if (preferred) flags |= UiNodeFlags.PreferredInitialFocus;
        else flags &= ~UiNodeFlags.PreferredInitialFocus;
        return this;
    }
    public EgoNodeScope CapturesHorizontalNav(bool capture = true)
    {
        ref var flags = ref _ui.Arena.Get(NodeIndex).Flags;
        if (capture) flags |= UiNodeFlags.CapturesHorizontalNav;
        else flags &= ~UiNodeFlags.CapturesHorizontalNav;
        return this;
    }
    public EgoNodeScope Configure(Action<EgoNodeStyle> _) => this; // placeholder avoided for 0-alloc

    public bool ContainsPointer()
    {
        var r = _ui.GetLastRect(_ui.Arena.Get(NodeIndex).Id);
        return !r.IsEmpty && r.Contains(_ui.Input.PointerPos);
    }

    public void Dispose() => _ui.PopScope();
}

/// <summary>
/// Zero-alloc fluent handle for leaf widgets (Label, Button, Image, ProgressBar).
/// Shared style, transform, transition, flag, and query methods are compile-time generated via <see cref="EgoFluentStyleAttribute"/>.
/// </summary>
[EgoFluentStyle]
public readonly ref partial struct EgoLeafHandle
{
    private readonly EgoUi _ui;
    public int NodeIndex { get; }

    internal EgoLeafHandle(EgoUi ui, int nodeIndex)
    {
        _ui = ui;
        NodeIndex = nodeIndex;
    }

    public EgoLeafHandle FontSize(float px) { Style.FontSize = px; return this; }
    public EgoLeafHandle Bold(bool bold = true) { Style.Bold = bold; return this; }
    public EgoLeafHandle Monospace(bool mono = true) { Style.Monospace = mono; return this; }
    /// <summary>Use the host's short display typeface. Hosts without one retain their normal bold font.</summary>
    public EgoLeafHandle DisplayFace() => Typeface(EgoFontRole.Display).Bold();
    public EgoLeafHandle Typeface(EgoFontRole role) { Style.FontRole = role; return this; }
    public EgoLeafHandle Color(EgoColor c) { Style.TextColor = c; return this; }
    public EgoLeafHandle Tint(EgoColor c) { Style.ImageTint = c; return this; }
    public EgoLeafHandle Foil(byte rarity, EgoColor frameTint = default, bool isSquareArt = false, float tiltX = 0f, float tiltY = 0f)
    {
        ref var n = ref _ui.Arena.Get(NodeIndex);
        n.FoilRarity = rarity;
        n.FoilIsSquare = (byte)(isSquareArt ? 1 : 0);
        n.FoilTint = frameTint;
        n.FoilTiltX = tiltX;
        n.FoilTiltY = tiltY;
        return this;
    }
    public EgoLeafHandle Rotation(float deg) { Style.RotationDeg = deg; return this; }
    public EgoLeafHandle TextAlign(EgoAlign a) { Style.TextAlign = a; return this; }
    public EgoLeafHandle NoWrap() { Style.TextOverflow = EgoTextOverflow.NoWrap; return this; }
    public EgoLeafHandle Ellipsis(int maxLines = 1) { Style.TextOverflow = EgoTextOverflow.Ellipsis; Style.MaxLines = (byte)Math.Clamp(maxLines, 1, 255); return this; }
    public EgoLeafHandle MaxLines(int maxLines) { Style.MaxLines = (byte)Math.Clamp(maxLines, 0, 255); return this; }
    public EgoLeafHandle Fill(EgoColor c) { _ui.Arena.Get(NodeIndex).AccentColor = c; return this; }
    public EgoLeafHandle InitialFocus(bool preferred = true)
    {
        ref var flags = ref _ui.Arena.Get(NodeIndex).Flags;
        if (preferred) flags |= UiNodeFlags.PreferredInitialFocus;
        else flags &= ~UiNodeFlags.PreferredInitialFocus;
        return this;
    }
    public EgoLeafHandle CapturesHorizontalNav(bool capture = true)
    {
        ref var flags = ref _ui.Arena.Get(NodeIndex).Flags;
        if (capture) flags |= UiNodeFlags.CapturesHorizontalNav;
        else flags &= ~UiNodeFlags.CapturesHorizontalNav;
        return this;
    }
}
