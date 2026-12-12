using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
    private static float MeasureLinePrefix(EgoUi ui, ReadOnlySpan<char> slice, float fontSize) =>
        slice.IsEmpty ? 0f : ui.MeasureText(slice, fontSize, bold: false, maxWidth: float.PositiveInfinity, monospace: true).X;

    private static void MoveCaretVertical(EgoUi ui, EgoCodeEditorState state, string text, int deltaVisLines, bool shift, float fontSize)
    {
        var (docLine, col) = state.GetLineCol(state.CaretOffset);
        var visIdx = state.IndexOfVisibleLine(docLine);
        if (visIdx < 0) visIdx = 0;

        if (state.PreferredCaretX < 0f)
        {
            var curSp = state.Lines[docLine];
            state.PreferredCaretX = MeasureLinePrefix(ui, text.AsSpan(curSp.Start, Math.Min(col, curSp.Length)), fontSize);
        }

        var nextVis = Math.Clamp(visIdx + deltaVisLines, 0, Math.Max(0, state.VisibleLines.Count - 1));
        var nextDoc = state.VisibleLines[nextVis];
        var nextSp = state.Lines[nextDoc];
        var nextSpan = text.AsSpan(nextSp.Start, nextSp.Length);

        int lo = 0, hi = nextSp.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) >> 1;
            if (MeasureLinePrefix(ui, nextSpan.Slice(0, mid), fontSize) <= state.PreferredCaretX) lo = mid;
            else hi = mid - 1;
        }
        state.CaretOffset = nextSp.Start + lo;
        if (!shift) state.SelectionAnchor = state.CaretOffset;
        state.LastEditTime = ui.ElapsedTime;
    }

    private static void EnsureCaretVisible(EgoUi ui, EgoCodeEditorState state, string text, float lineHeight, float canvasH, float codeViewportW, float fontSize, float maxScrollY)
    {
        var (docLine, col) = state.GetLineCol(state.CaretOffset);
        var visIdx = state.IndexOfVisibleLine(docLine);
        if (visIdx >= 0)
        {
            var topY = visIdx * lineHeight;
            var botY = topY + lineHeight;
            if (topY < state.TargetScrollY)
                state.TargetScrollY = Math.Clamp(topY, 0f, maxScrollY);
            else if (botY > state.TargetScrollY + canvasH)
                state.TargetScrollY = Math.Clamp(botY - canvasH + lineHeight * 0.5f, 0f, maxScrollY);
        }

        var sp = state.Lines[docLine];
        var caretX = MeasureLinePrefix(ui, text.AsSpan(sp.Start, Math.Min(col, sp.Length)), fontSize);
        if (caretX < state.TargetScrollX)
            state.TargetScrollX = MathF.Max(0f, caretX - 24f);
        else if (caretX > state.TargetScrollX + codeViewportW - 18f)
            state.TargetScrollX = MathF.Max(0f, caretX - codeViewportW + 36f);
    }

    private static void SelectWordAt(EgoCodeEditorState state, string text, int offset)
    {
        if (text.Length == 0) return;
        var pos = Math.Clamp(offset, 0, text.Length - 1);
        var s = pos;
        var e = pos;
        while (s > 0 && IsWordChar(text[s - 1])) s--;
        while (e < text.Length && IsWordChar(text[e])) e++;
        state.SelectionAnchor = s;
        state.CaretOffset = e;
    }

    private static ReadOnlySpan<char> ExtractWordAt(string text, int offset)
    {
        if (text.Length == 0) return ReadOnlySpan<char>.Empty;
        var pos = Math.Clamp(offset, 0, text.Length);
        var s = pos;
        var e = pos;
        while (s > 0 && IsWordChar(text[s - 1])) s--;
        while (e < text.Length && IsWordChar(text[e])) e++;
        return e > s ? text.AsSpan(s, e - s) : ReadOnlySpan<char>.Empty;
    }

    private static int FindPrevWordBoundary(string text, int pos)
    {
        if (pos <= 0) return 0;
        var i = pos - 1;
        while (i > 0 && char.IsWhiteSpace(text[i])) i--;
        var word = IsWordChar(text[i]);
        while (i > 0 && IsWordChar(text[i - 1]) == word && !char.IsWhiteSpace(text[i - 1])) i--;
        return i;
    }

    private static int FindNextWordBoundary(string text, int pos)
    {
        if (pos >= text.Length) return text.Length;
        var i = pos;
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        if (i >= text.Length) return text.Length;
        var word = IsWordChar(text[i]);
        while (i < text.Length && IsWordChar(text[i]) == word && !char.IsWhiteSpace(text[i])) i++;
        return i;
    }
}
