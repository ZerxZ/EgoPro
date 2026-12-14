using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Zero-GC 2D Spatial Focus Navigator with automatic Modal Focus Trapping &amp; Focus Restoration.
/// Supports Keyboard (<c>Tab</c> / <c>Shift+Tab</c> / Arrow keys / <c>Enter</c> / <c>Space</c> / <c>Escape</c>)
/// and Gamepad (<c>D-Pad</c> / <c>A</c> / <c>B</c>) via device-agnostic <see cref="EgoInputFrame"/> intents.
/// </summary>
public sealed class EgoFocusNavigator
{
    private struct FocusCandidate
    {
        public EgoId Id;
        public int NodeIndex;
        public EgoRect Rect;
        public int ZIndex;
        public bool IsTextInput;
        public bool IsHorizontalControl;
        public bool IsPreferredInitial;
    }

    private struct TrapScopeEntry
    {
        public int MinZIndex;
        public EgoId SavedFocusId;
    }

    private FocusCandidate[] _candidates = new FocusCandidate[128];
    private int _candidateCount;

    private int[] _effectiveZ = new int[256];

    private TrapScopeEntry[] _trapStack = new TrapScopeEntry[8];
    private int _trapDepth;

    private EgoId _requestedFocusId;
    private bool _requestedShowRing;
    private bool _hasPendingFocusRequest;

    public EgoId FocusedId { get; private set; }
    public EgoId ActivatedId { get; private set; }
    public int ActiveModalTrapZ { get; private set; }

    /// <summary>When true, 2D spatial moves wrap around the far edge if no candidate exists in the pressed direction.</summary>
    public bool WrapSpatial { get; set; } = true;

    /// <summary>
    /// When true, automatically focuses the primary candidate on screen open even before any key/button is pressed
    /// (always active automatically when <see cref="EgoInputFrame.IsGamepadMode"/> or <see cref="EgoUi.FocusRingVisible"/> is true).
    /// </summary>
    public bool AutoFocusOnOpen { get; set; }

    /// <summary>
    /// Explicitly requests focus on <paramref name="targetId"/> (e.g. restoring <c>ReturnFocusId</c> after popping a modal/overlay).
    /// If <paramref name="targetId"/> is no longer mounted, gracefully falls back to the active screen's primary candidate.
    /// </summary>
    public void RequestFocus(EgoId targetId, bool showRing = true)
    {
        _requestedFocusId = targetId;
        _requestedShowRing = showRing;
        _hasPendingFocusRequest = true;
    }

    /// <summary> Clears tracked focus and trap history (e.g. when resetting a host). </summary>
    public void Reset()
    {
        FocusedId = default;
        ActivatedId = default;
        ActiveModalTrapZ = 0;
        _trapDepth = 0;
        _hasPendingFocusRequest = false;
        _requestedFocusId = default;
    }

    /// <summary>
    /// Call right after <see cref="EgoUi.EndFrame"/> to advance keyboard/gamepad focus based on the resolved Arena.
    /// Automatically syncs <see cref="EgoUi.SetFocus"/>, <see cref="EgoUi.FocusRingVisible"/>, scroll-into-view, and <see cref="EgoUi.QueueKeyboardActivation"/>.
    /// </summary>
    public void Update(EgoUi ui)
    {
        EgoId prevFocusedId = FocusedId;
        ActivatedId = default;
        _candidateCount = 0;

        var input = ui.Input;
        var vp = input.ViewportSize;
        float vpArea = MathF.Max(1f, vp.X * vp.Y);
        bool keepFocusAlive = ui.FocusRingVisible || input.IsGamepadMode || AutoFocusOnOpen;

        var nodes = ui.Arena.Nodes;
        if (_effectiveZ.Length < nodes.Length)
            Array.Resize(ref _effectiveZ, Math.Max(_effectiveZ.Length * 2, nodes.Length));

        // 0. Compute inherited stacking-context Z-Index for every node (parent always precedes child in Arena)
        for (int i = 0; i < nodes.Length; i++)
        {
            ref readonly var n = ref nodes[i];
            int pIdx = n.Parent;
            int parentZ = pIdx >= 0 && pIdx < i ? _effectiveZ[pIdx] : 0;
            _effectiveZ[i] = n.Style.ZIndex > parentZ ? n.Style.ZIndex : parentZ;
        }

        // 1. Detect top-most modal backdrop / fixed pointer-capture overlay for automatic Focus Trap
        int detectedModalZ = 0;
        for (int i = 0; i < nodes.Length; i++)
        {
            ref readonly var n = ref nodes[i];
            if (n.Style.Display == EgoDisplay.None) continue;
            if (n.Style.Position == EgoPosition.Fixed &&
                (n.Flags & UiNodeFlags.CapturesPointer) != 0 &&
                _effectiveZ[i] >= 60 &&
                !n.LayoutRect.IsEmpty)
            {
                float cover = (n.LayoutRect.Width * n.LayoutRect.Height) / vpArea;
                if (cover >= 0.45f && _effectiveZ[i] > detectedModalZ)
                    detectedModalZ = _effectiveZ[i];
            }
        }

        // 2. Collect visible, interactive, non-disabled focusable controls inside the active inherited Z-scope
        bool focusedIsTextInput = false;
        for (int i = 0; i < nodes.Length; i++)
        {
            ref readonly var n = ref nodes[i];
            if (n.Style.Display == EgoDisplay.None) continue;
            if ((n.Flags & UiNodeFlags.Interactive) == 0 || (n.Flags & UiNodeFlags.Disabled) != 0) continue;
            if (n.LayoutRect.IsEmpty) continue;
            if (_effectiveZ[i] < detectedModalZ) continue;

            // Skip giant click-anywhere full-screen backdrops when real buttons exist
            float areaRatio = (n.LayoutRect.Width * n.LayoutRect.Height) / vpArea;
            if (areaRatio > 0.80f) continue;

            bool isText = n.Kind == UiNodeKind.Input;
            if (isText && (n.Id == ui.FocusedId || n.Id == FocusedId))
                focusedIsTextInput = true;

            bool isHorizontal = n.Kind == UiNodeKind.Slider || (n.Flags & UiNodeFlags.CapturesHorizontalNav) != 0;
            bool isPreferred = (n.Flags & UiNodeFlags.PreferredInitialFocus) != 0;

            if (_candidateCount >= _candidates.Length)
                Array.Resize(ref _candidates, _candidates.Length * 2);

            _candidates[_candidateCount++] = new FocusCandidate
            {
                Id = n.Id,
                NodeIndex = i,
                Rect = n.LayoutRect,
                ZIndex = _effectiveZ[i],
                IsTextInput = isText,
                IsHorizontalControl = isHorizontal,
                IsPreferredInitial = isPreferred,
            };
        }

        // 3. Manage Modal Focus Trap stack (push focus on modal enter, restore exact button on modal close!)
        if (detectedModalZ > ActiveModalTrapZ)
        {
            if (_trapDepth >= _trapStack.Length)
                Array.Resize(ref _trapStack, _trapStack.Length * 2);
            _trapStack[_trapDepth++] = new TrapScopeEntry
            {
                MinZIndex = ActiveModalTrapZ,
                SavedFocusId = FocusedId,
            };
            ActiveModalTrapZ = detectedModalZ;

            if (keepFocusAlive && _candidateCount > 0 && IndexOf(FocusedId) < 0)
            {
                FocusedId = SelectInitialCandidateId();
                ApplyFocusToUi(ui);
            }
        }
        else if (detectedModalZ < ActiveModalTrapZ)
        {
            EgoId restored = default;
            while (_trapDepth > 0 && detectedModalZ <= _trapStack[_trapDepth - 1].MinZIndex)
            {
                restored = _trapStack[--_trapDepth].SavedFocusId;
            }
            ActiveModalTrapZ = detectedModalZ;

            if (restored.IsValid && IndexOf(restored) >= 0)
            {
                FocusedId = restored;
                if (keepFocusAlive)
                    ApplyFocusToUi(ui);
            }
            else if (keepFocusAlive && _candidateCount > 0 && IndexOf(FocusedId) < 0)
            {
                FocusedId = SelectInitialCandidateId();
                ApplyFocusToUi(ui);
            }
        }

        if (_candidateCount == 0)
        {
            FocusedId = default;
            return;
        }

        // 3.5 Honor explicit host focus restoration / initial focus request
        if (_hasPendingFocusRequest)
        {
            _hasPendingFocusRequest = false;
            if (_requestedFocusId.IsValid && IndexOf(_requestedFocusId) >= 0)
                FocusedId = _requestedFocusId;
            else if (_requestedShowRing || keepFocusAlive)
                FocusedId = SelectInitialCandidateId();

            if (FocusedId.IsValid)
            {
                if (_requestedShowRing || keepFocusAlive)
                    ApplyFocusToUi(ui);
                else
                    ui.SetFocus(FocusedId);
            }
            _requestedFocusId = default;
        }

        // 4. Pointer click hides keyboard/gamepad focus halo and syncs pointer-clicked focus
        if (input.PointerPressed)
        {
            ui.FocusRingVisible = false;
            FocusedId = ui.FocusedId.IsValid && IndexOf(ui.FocusedId) >= 0 ? ui.FocusedId : default;
            return;
        }

        // Ensure current focus still exists in the active trap scope (never strand gamepad/keyboard users on screen change!)
        if (FocusedId.IsValid && IndexOf(FocusedId) < 0)
        {
            FocusedId = keepFocusAlive ? SelectInitialCandidateId() : default;
            if (FocusedId.IsValid && keepFocusAlive)
                ApplyFocusToUi(ui);
        }

        // Do not hijack arrow/space keys while typing inside a native EgoGui TextInput!
        if (focusedIsTextInput && input.PressedKey != EgoKey.Tab && input.PressedKey != EgoKey.Escape && !input.NavCancel)
            return;

        var key = input.PressedKey;
        var shift = (input.Modifiers & EgoKeyModifiers.Shift) != 0;

        if (key == EgoKey.Escape || input.NavCancel)
        {
            // Exit text input editing cleanly, but NEVER wipe gamepad/keyboard button cursor on screen/modal Back!
            if (focusedIsTextInput)
            {
                int nonTextIdx = FindFirstNonTextCandidateIndex();
                if (nonTextIdx >= 0 && keepFocusAlive)
                {
                    FocusedId = _candidates[nonTextIdx].Id;
                    ApplyFocusToUi(ui);
                }
                else
                {
                    FocusedId = default;
                    ui.ClearFocus();
                }
            }
            else if (keepFocusAlive && !FocusedId.IsValid)
            {
                FocusedId = SelectInitialCandidateId();
                ApplyFocusToUi(ui);
            }
            return;
        }

        if (key == EgoKey.Tab)
        {
            StepLinear(shift ? -1 : 1);
            ApplyFocusToUi(ui);
            EnsureFocusedVisibleInScrollAncestors(ui, prevFocusedId);
            return;
        }

        // Resolve directional navigation from either keyboard arrows or gamepad D-Pad / left stick
        EgoNavDir dir = input.NavDir;
        if (dir == EgoNavDir.None)
        {
            dir = key switch
            {
                EgoKey.Up => EgoNavDir.Up,
                EgoKey.Down => EgoNavDir.Down,
                EgoKey.Left => EgoNavDir.Left,
                EgoKey.Right => EgoNavDir.Right,
                _ => EgoNavDir.None,
            };
        }

        if (dir != EgoNavDir.None)
        {
            int curIdx = IndexOf(FocusedId);
            // Horizontal sliders/scrubbers consume Left/Right directly while focused; Up/Down/Tab exit them cleanly.
            bool consumedBySlider = curIdx >= 0 &&
                _candidates[curIdx].IsHorizontalControl &&
                ui.FocusRingVisible &&
                dir is EgoNavDir.Left or EgoNavDir.Right;

            if (!consumedBySlider)
            {
                StepSpatial(dir);
                ApplyFocusToUi(ui);
                EnsureFocusedVisibleInScrollAncestors(ui, prevFocusedId);
            }
            return;
        }

        // Initial focus guarantee ($game-ui-ux §3): in Gamepad mode or AutoFocusOnOpen, never leave a menu with nothing focused!
        if (!FocusedId.IsValid && keepFocusAlive)
        {
            FocusedId = SelectInitialCandidateId();
            ApplyFocusToUi(ui);
            EnsureFocusedVisibleInScrollAncestors(ui, prevFocusedId);
            // If NavAccept woke Gamepad mode from an unfocused pointer state, show focus ring first without blind click
            return;
        }

        bool accept = input.NavAccept || key is EgoKey.Enter or EgoKey.Space;
        if (accept && FocusedId.IsValid)
        {
            // A pointer click keeps the target but hides the ring. Reveal it on
            // the first confirm so switching devices never triggers a blind click.
            if (!ui.FocusRingVisible)
            {
                ApplyFocusToUi(ui);
                return;
            }
            ActivatedId = FocusedId;
            ui.QueueKeyboardActivation(FocusedId);
        }
    }

    public bool IsFocused(EgoId id) => FocusedId.IsValid && FocusedId == id;
    public bool WasActivated(EgoId id) => ActivatedId.IsValid && ActivatedId == id;

    private void ApplyFocusToUi(EgoUi ui)
    {
        if (!FocusedId.IsValid)
            return;
        ui.FocusRingVisible = true;
        ui.SetFocus(FocusedId);
    }

    private EgoId SelectInitialCandidateId()
    {
        if (_candidateCount == 0)
            return default;
        for (int i = 0; i < _candidateCount; i++)
        {
            if (_candidates[i].IsPreferredInitial)
                return _candidates[i].Id;
        }
        return _candidates[0].Id;
    }

    private int FindFirstNonTextCandidateIndex()
    {
        for (int i = 0; i < _candidateCount; i++)
        {
            if (!_candidates[i].IsTextInput)
                return i;
        }
        return -1;
    }

    private void EnsureFocusedVisibleInScrollAncestors(EgoUi ui, EgoId prevFocusedId)
    {
        if (!FocusedId.IsValid || FocusedId == prevFocusedId || !ui.FocusRingVisible)
            return;

        int idx = IndexOf(FocusedId);
        if (idx < 0)
            return;

        var nodes = ui.Arena.Nodes;
        int nodeIdx = _candidates[idx].NodeIndex;
        if (nodeIdx < 0 || nodeIdx >= nodes.Length)
            return;

        EgoRect itemRect = _candidates[idx].Rect;
        if (itemRect.IsEmpty)
            return;

        const float scrollMargin = 8f;
        int p = nodes[nodeIdx].Parent;
        while (p >= 0 && p < nodes.Length)
        {
            ref readonly var anc = ref nodes[p];
            bool isScrollContainer =
                anc.Kind == UiNodeKind.Scroll ||
                ((anc.Flags & UiNodeFlags.ClipChildren) != 0 && anc.Style.Overflow is EgoOverflow.Scroll or EgoOverflow.Hidden);

            if (isScrollContainer && !anc.LayoutRect.IsEmpty)
            {
                EgoRect vp = anc.LayoutRect;
                float dx = 0f;
                float dy = 0f;

                if (itemRect.Height < vp.Height - scrollMargin * 2f)
                {
                    if (itemRect.Y < vp.Y + scrollMargin)
                        dy = itemRect.Y - (vp.Y + scrollMargin);
                    else if (itemRect.Bottom > vp.Bottom - scrollMargin)
                        dy = itemRect.Bottom - (vp.Bottom - scrollMargin);
                }
                else if (itemRect.Y < vp.Y)
                {
                    dy = itemRect.Y - vp.Y;
                }

                if (itemRect.Width < vp.Width - scrollMargin * 2f)
                {
                    if (itemRect.X < vp.X + scrollMargin)
                        dx = itemRect.X - (vp.X + scrollMargin);
                    else if (itemRect.Right > vp.Right - scrollMargin)
                        dx = itemRect.Right - (vp.Right - scrollMargin);
                }

                if (MathF.Abs(dx) >= 0.5f || MathF.Abs(dy) >= 0.5f)
                    ui.QueueScrollIntoViewDelta(anc.Id, new EgoVec2(dx, dy));
            }

            p = anc.Parent;
        }
    }

    private int IndexOf(EgoId id)
    {
        if (!id.IsValid) return -1;
        for (int i = 0; i < _candidateCount; i++)
        {
            if (_candidates[i].Id == id)
                return i;
        }
        return -1;
    }

    private void StepLinear(int delta)
    {
        if (_candidateCount == 0) return;

        int curIdx = IndexOf(FocusedId);
        if (curIdx < 0)
            FocusedId = delta >= 0 ? _candidates[0].Id : _candidates[_candidateCount - 1].Id;
        else
            FocusedId = _candidates[(curIdx + delta + _candidateCount) % _candidateCount].Id;
    }

    private void StepSpatial(EgoNavDir dir)
    {
        if (_candidateCount == 0) return;

        int curIdx = IndexOf(FocusedId);
        if (curIdx < 0)
        {
            FocusedId = SelectInitialCandidateId();
            return;
        }

        EgoRect cur = _candidates[curIdx].Rect;
        EgoVec2 curC = cur.Center;

        int bestIdx = -1;
        float bestScore = float.PositiveInfinity;

        for (int i = 0; i < _candidateCount; i++)
        {
            if (i == curIdx) continue;
            EgoRect cand = _candidates[i].Rect;
            EgoVec2 candC = cand.Center;

            float dx = candC.X - curC.X;
            float dy = candC.Y - curC.Y;

            float primary;
            float cross;
            bool overlapsPerp;

            switch (dir)
            {
                case EgoNavDir.Up:
                    if (dy >= -2f) continue;
                    primary = -dy;
                    cross = MathF.Abs(dx);
                    overlapsPerp = cand.Right > cur.X && cand.X < cur.Right;
                    break;
                case EgoNavDir.Down:
                    if (dy <= 2f) continue;
                    primary = dy;
                    cross = MathF.Abs(dx);
                    overlapsPerp = cand.Right > cur.X && cand.X < cur.Right;
                    break;
                case EgoNavDir.Left:
                    if (dx >= -2f) continue;
                    primary = -dx;
                    cross = MathF.Abs(dy);
                    overlapsPerp = cand.Bottom > cur.Y && cand.Y < cur.Bottom;
                    break;
                case EgoNavDir.Right:
                    if (dx <= 2f) continue;
                    primary = dx;
                    cross = MathF.Abs(dy);
                    overlapsPerp = cand.Bottom > cur.Y && cand.Y < cur.Bottom;
                    break;
                default:
                    continue;
            }

            // Strongly prefer aligned rows/columns (Nintendo / Xbox / Steam Deck feel)
            float score = primary + cross * (overlapsPerp ? 0.85f : 2.6f);
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        if (bestIdx >= 0)
        {
            FocusedId = _candidates[bestIdx].Id;
            return;
        }

        if (!WrapSpatial)
            return;

        // Graceful wrap-around along the requested axis
        int wrapIdx = -1;
        float wrapBest = float.PositiveInfinity;
        for (int i = 0; i < _candidateCount; i++)
        {
            if (i == curIdx) continue;
            EgoRect cand = _candidates[i].Rect;
            EgoVec2 candC = cand.Center;
            float score = dir switch
            {
                EgoNavDir.Down => candC.Y + MathF.Abs(candC.X - curC.X) * 2.0f,
                EgoNavDir.Up => -candC.Y + MathF.Abs(candC.X - curC.X) * 2.0f,
                EgoNavDir.Right => candC.X + MathF.Abs(candC.Y - curC.Y) * 2.0f,
                EgoNavDir.Left => -candC.X + MathF.Abs(candC.Y - curC.Y) * 2.0f,
                _ => float.PositiveInfinity,
            };
            if (score < wrapBest)
            {
                wrapBest = score;
                wrapIdx = i;
            }
        }

        if (wrapIdx >= 0)
            FocusedId = _candidates[wrapIdx].Id;
    }
}
