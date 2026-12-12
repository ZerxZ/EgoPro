using System.Text;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
    private static void ReplaceSelection(EgoCodeEditorState state, ref string text, string replacement)
    {
        var s = state.SelectionStart;
        var e = state.SelectionEnd;
        text = string.Concat(text.AsSpan(0, s), replacement, text.AsSpan(e));
        state.CaretOffset = state.SelectionAnchor = s + replacement.Length;
        state.PreferredCaretX = -1f;
    }

    private static bool IsMultiLineSelection(EgoCodeEditorState state)
    {
        if (!state.HasSelection) return false;
        var (l1, _) = state.GetLineCol(state.SelectionStart);
        var (l2, _) = state.GetLineCol(state.SelectionEnd);
        return l1 != l2;
    }

    private static void IndentSelectedLines(EgoCodeEditorState state, ref string text, string indentUnit, bool outdent)
    {
        var (startLine, _) = state.GetLineCol(state.SelectionStart);
        var (endLine, _) = state.GetLineCol(state.SelectionEnd);
        var sb = new StringBuilder(text.Length + (endLine - startLine + 1) * indentUnit.Length);
        var deltaStart = 0;
        var deltaTotal = 0;

        for (var li = 0; li < state.LineCount; li++)
        {
            if (li > 0) sb.Append('\n');
            var sp = state.Lines[li];
            var lineSpan = text.AsSpan(sp.Start, sp.Length);
            if (li >= startLine && li <= endLine)
            {
                if (!outdent)
                {
                    sb.Append(indentUnit);
                    sb.Append(lineSpan);
                    if (li == startLine) deltaStart = indentUnit.Length;
                    deltaTotal += indentUnit.Length;
                }
                else
                {
                    var rem = 0;
                    if (lineSpan.Length > 0 && lineSpan[0] == '\t') rem = 1;
                    else
                    {
                        while (rem < indentUnit.Length && rem < lineSpan.Length && lineSpan[rem] == ' ')
                            rem++;
                    }
                    sb.Append(lineSpan.Slice(rem));
                    if (li == startLine) deltaStart = -rem;
                    deltaTotal -= rem;
                }
            }
            else
            {
                sb.Append(lineSpan);
            }
        }

        text = sb.ToString();
        state.SelectionAnchor = Math.Clamp(state.SelectionAnchor + deltaStart, 0, text.Length);
        state.CaretOffset = Math.Clamp(state.CaretOffset + deltaTotal, 0, text.Length);
    }

    private static void ToggleLineComments(EgoCodeEditorState state, ref string text, string prefix)
    {
        var (startLine, _) = state.GetLineCol(state.SelectionStart);
        var (endLine, _) = state.GetLineCol(state.SelectionEnd);
        var allCommented = true;
        for (var li = startLine; li <= endLine; li++)
        {
            var sp = state.Lines[li];
            var trimmed = text.AsSpan(sp.Start, sp.Length).TrimStart();
            if (trimmed.IsEmpty) continue;
            if (!trimmed.StartsWith(prefix, StringComparison.Ordinal))
            {
                allCommented = false;
                break;
            }
        }

        var sb = new StringBuilder(text.Length + 32);
        var totalDelta = 0;
        for (var li = 0; li < state.LineCount; li++)
        {
            if (li > 0) sb.Append('\n');
            var sp = state.Lines[li];
            var lineSpan = text.AsSpan(sp.Start, sp.Length);
            if (li >= startLine && li <= endLine)
            {
                var lead = 0;
                while (lead < lineSpan.Length && (lineSpan[lead] == ' ' || lineSpan[lead] == '\t')) lead++;
                if (allCommented)
                {
                    var rest = lineSpan.Slice(lead);
                    if (rest.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        var remove = prefix.Length + (rest.Length > prefix.Length && rest[prefix.Length] == ' ' ? 1 : 0);
                        sb.Append(lineSpan.Slice(0, lead));
                        sb.Append(rest.Slice(remove));
                        totalDelta -= remove;
                    }
                    else sb.Append(lineSpan);
                }
                else
                {
                    sb.Append(lineSpan.Slice(0, lead));
                    sb.Append(prefix);
                    sb.Append(' ');
                    sb.Append(lineSpan.Slice(lead));
                    totalDelta += prefix.Length + 1;
                }
            }
            else
            {
                sb.Append(lineSpan);
            }
        }

        text = sb.ToString();
        state.CaretOffset = Math.Clamp(state.CaretOffset + totalDelta, 0, text.Length);
        state.SelectionAnchor = Math.Clamp(state.SelectionAnchor + (startLine == endLine ? totalDelta : 0), 0, text.Length);
    }

    private static bool MoveSelectedLines(EgoCodeEditorState state, ref string text, int dir, float now)
    {
        var (startLine, colA) = state.GetLineCol(state.SelectionStart);
        var (endLine, colB) = state.GetLineCol(state.SelectionEnd);
        if (dir < 0 && startLine == 0) return false;
        if (dir > 0 && endLine >= state.LineCount - 1) return false;

        state.RecordUndo(text, now);
        var lines = new List<string>(state.LineCount);
        for (var i = 0; i < state.LineCount; i++)
            lines.Add(text.Substring(state.Lines[i].Start, state.Lines[i].Length));

        if (dir < 0)
        {
            var swap = lines[startLine - 1];
            lines.RemoveAt(startLine - 1);
            lines.Insert(endLine, swap);
            startLine--;
            endLine--;
        }
        else
        {
            var swap = lines[endLine + 1];
            lines.RemoveAt(endLine + 1);
            lines.Insert(startLine, swap);
            startLine++;
            endLine++;
        }

        text = string.Join('\n', lines);
        var newStartOff = 0;
        for (var i = 0; i < startLine; i++) newStartOff += lines[i].Length + 1;
        var newEndOff = 0;
        for (var i = 0; i < endLine; i++) newEndOff += lines[i].Length + 1;
        state.SelectionAnchor = Math.Clamp(newStartOff + colA, 0, text.Length);
        state.CaretOffset = Math.Clamp(newEndOff + colB, 0, text.Length);
        state.LastEditTime = now;
        return true;
    }
}
