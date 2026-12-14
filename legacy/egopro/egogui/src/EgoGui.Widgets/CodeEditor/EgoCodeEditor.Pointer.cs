using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
    private static void HandlePointerInteraction(
        EgoUi ui,
        EgoCodeEditorState state,
        string text,
        EgoId canvasId,
        EgoRect canvasRect,
        float totalGutterW,
        float gutterNumW,
        float minimapW,
        float lineHeight,
        float fontSize,
        float maxScrollY,
        EgoCodeEditorOptions options)
    {
        var ptr = ui.Input.PointerPos;
        var inCanvas = canvasRect.Contains(ptr);
        var minimapLeft = canvasRect.Right - minimapW;

        // Minimap drag
        if (minimapW > 0f && ui.Input.PointerPressed && inCanvas && ptr.X >= minimapLeft)
        {
            state.IsDraggingMinimap = true;
            ScrubMinimap(state, ptr.Y, canvasRect, maxScrollY);
            return;
        }
        if (state.IsDraggingMinimap)
        {
            if (ui.Input.PointerDown)
            {
                ScrubMinimap(state, ptr.Y, canvasRect, maxScrollY);
                ui.RequestActiveAnimation();
            }
            else state.IsDraggingMinimap = false;
            return;
        }

        // Gutter fold chevron click
        if (options.ShowFoldGutter && ui.Input.PointerPressed && inCanvas &&
            ptr.X >= canvasRect.X + gutterNumW && ptr.X < canvasRect.X + totalGutterW)
        {
            var visIdx = (int)MathF.Floor((ptr.Y - canvasRect.Y + state.ScrollY) / lineHeight);
            if (visIdx >= 0 && visIdx < state.VisibleLines.Count)
            {
                var docLine = state.VisibleLines[visIdx];
                if (state.FoldRanges.ContainsKey(docLine))
                {
                    state.ToggleFold(docLine);
                    ui.RequestDirty();
                    return;
                }
            }
        }

        // Code area click / drag / double-click word / triple-click line
        if (ui.Input.PointerPressed && inCanvas && ptr.X < minimapLeft)
        {
            ui.SetFocus(canvasId);
            state.CompletionOpen = false;
            var hitOffset = HitTestOffset(ui, state, text, ptr, canvasRect, totalGutterW, lineHeight, fontSize);

            var dtClick = ui.ElapsedTime - state.LastClickTime;
            var dist = MathF.Abs(ptr.X - state.LastClickPos.X) + MathF.Abs(ptr.Y - state.LastClickPos.Y);
            if (dtClick < 0.36f && dist < 10f)
                state.LastClickCount = Math.Min(3, state.LastClickCount + 1);
            else
                state.LastClickCount = ui.Input.DoubleClicked ? 2 : 1;
            state.LastClickTime = ui.ElapsedTime;
            state.LastClickPos = ptr;

            if (state.LastClickCount == 2)
            {
                SelectWordAt(state, text, hitOffset);
                state.IsDraggingSelection = false;
            }
            else if (state.LastClickCount >= 3)
            {
                var (ln, _) = state.GetLineCol(hitOffset);
                var sp = state.Lines[ln];
                state.SelectionAnchor = sp.Start;
                state.CaretOffset = Math.Min(text.Length, sp.Start + sp.Length + (ln + 1 < state.LineCount ? 1 : 0));
                state.IsDraggingSelection = false;
            }
            else
            {
                state.CaretOffset = hitOffset;
                if ((ui.Input.Modifiers & EgoKeyModifiers.Shift) == 0)
                    state.SelectionAnchor = hitOffset;
                state.IsDraggingSelection = true;
            }
            state.PreferredCaretX = -1f;
            state.LastEditTime = ui.ElapsedTime;
            ui.RequestDirty();
        }
        else if (state.IsDraggingSelection)
        {
            if (ui.Input.PointerDown)
            {
                var hitOffset = HitTestOffset(ui, state, text, ptr, canvasRect, totalGutterW, lineHeight, fontSize);
                if (hitOffset != state.CaretOffset)
                {
                    state.CaretOffset = hitOffset;
                    state.PreferredCaretX = -1f;
                    ui.RequestDirty();
                }
            }
            else
            {
                state.IsDraggingSelection = false;
            }
        }
    }

    private static void ScrubMinimap(EgoCodeEditorState state, float pointerY, EgoRect canvasRect, float maxScrollY)
    {
        var frac = Math.Clamp((pointerY - canvasRect.Y) / MathF.Max(1f, canvasRect.Height), 0f, 1f);
        state.TargetScrollY = frac * maxScrollY;
    }

    private static int HitTestOffset(
        EgoUi ui,
        EgoCodeEditorState state,
        string text,
        EgoVec2 ptr,
        EgoRect canvasRect,
        float totalGutterW,
        float lineHeight,
        float fontSize)
    {
        if (state.VisibleLines.Count == 0) return 0;
        var visIdx = Math.Clamp((int)MathF.Floor((ptr.Y - canvasRect.Y + state.ScrollY) / lineHeight), 0, state.VisibleLines.Count - 1);
        var docLine = state.VisibleLines[visIdx];
        var sp = state.Lines[docLine];
        var lineSpan = text.AsSpan(sp.Start, sp.Length);
        var localX = ptr.X - (canvasRect.X + totalGutterW) + state.ScrollX;
        if (localX <= 0f || sp.Length == 0)
            return sp.Start;

        // Binary search exact column using monospace text measurer
        int lo = 0, hi = sp.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) >> 1;
            var w = MeasureLinePrefix(ui, lineSpan.Slice(0, mid), fontSize);
            if (w <= localX) lo = mid;
            else hi = mid - 1;
        }
        // Snap to closer character edge
        if (lo < sp.Length)
        {
            var w0 = MeasureLinePrefix(ui, lineSpan.Slice(0, lo), fontSize);
            var w1 = MeasureLinePrefix(ui, lineSpan.Slice(0, lo + 1), fontSize);
            if (localX - w0 > (w1 - w0) * 0.5f)
                lo++;
        }
        return sp.Start + lo;
    }
}
