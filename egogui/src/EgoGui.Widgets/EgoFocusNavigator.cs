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
        public EgoRect Rect;
        public int ZIndex;
        public bool IsTextInput;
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

    public EgoId FocusedId { get; private set; }
    public EgoId ActivatedId { get; private set; }
    public int ActiveModalTrapZ { get; private set; }

    /// <summary>When true, 2D spatial moves wrap around the far edge if no candidate exists in the pressed direction.</summary>
    public bool WrapSpatial { get; set; } = true;

    /// <summary>
    /// Call right after <see cref="EgoUi.EndFrame"/> to advance keyboard/gamepad focus based on the resolved Arena.
    /// Automatically syncs <see cref="EgoUi.SetFocus"/>, <see cref="EgoUi.FocusRingVisible"/>, and <see cref="EgoUi.QueueKeyboardActivation"/>.
    /// </summary>
    public void Update(EgoUi ui)
    {
        ActivatedId = default;
        _candidateCount = 0;

        var input = ui.Input;
        var vp = input.ViewportSize;
        float vpArea = MathF.Max(1f, vp.X * vp.Y);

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

            if (_candidateCount >= _candidates.Length)
                Array.Resize(ref _candidates, _candidates.Length * 2);

            _candidates[_candidateCount++] = new FocusCandidate
            {
                Id = n.Id,
                Rect = n.LayoutRect,
                ZIndex = _effectiveZ[i],
                IsTextInput = isText,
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

            if (ui.FocusRingVisible && _candidateCount > 0 && IndexOf(FocusedId) < 0)
            {
                FocusedId = _candidates[0].Id;
                ui.SetFocus(FocusedId);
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
                if (ui.FocusRingVisible)
                    ui.SetFocus(FocusedId);
            }
        }

        if (_candidateCount == 0)
        {
            FocusedId = default;
            return;
        }

        // 4. Pointer click hides keyboard/gamepad focus halo and syncs pointer-clicked focus
        if (input.PointerPressed)
        {
            ui.FocusRingVisible = false;
            FocusedId = ui.FocusedId.IsValid && IndexOf(ui.FocusedId) >= 0 ? ui.FocusedId : default;
            return;
        }

        // Ensure current focus still exists in the active trap scope
        if (FocusedId.IsValid && IndexOf(FocusedId) < 0)
            FocusedId = ui.FocusRingVisible ? _candidates[0].Id : default;

        // Do not hijack arrow/space keys while typing inside a native EgoGui TextInput!
        if (focusedIsTextInput && input.PressedKey != EgoKey.Tab && input.PressedKey != EgoKey.Escape)
            return;

        var key = input.PressedKey;
        var shift = (input.Modifiers & EgoKeyModifiers.Shift) != 0;

        if (key == EgoKey.Escape || input.NavCancel)
        {
            FocusedId = default;
            ui.ClearFocus();
            return;
        }

        if (key == EgoKey.Tab)
        {
            StepLinear(shift ? -1 : 1);
            ApplyFocusToUi(ui);
            return;
        }

        // Resolve directional navigation from either keyboard arrows or gamepad D-Pad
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
            StepSpatial(dir);
            ApplyFocusToUi(ui);
            return;
        }

        bool accept = input.NavAccept || key is EgoKey.Enter or EgoKey.Space;
        if (accept && FocusedId.IsValid && ui.FocusRingVisible)
        {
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
            FocusedId = _candidates[0].Id;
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
