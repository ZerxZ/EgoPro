using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
    private static bool HandleKeyboard(
        EgoUi ui,
        EgoCodeEditorState state,
        ref string text,
        EgoCodeEditorOptions options,
        IEgoSyntaxHighlighter highlighter,
        IEgoCodeCompletionProvider completionProvider,
        float lineHeight,
        float canvasH,
        float codeViewportW,
        float fontSize)
    {
        var changed = false;
        var mods = ui.Input.Modifiers;
        var ctrl = (mods & EgoKeyModifiers.Ctrl) != 0 || (mods & EgoKeyModifiers.Super) != 0;
        var shift = (mods & EgoKeyModifiers.Shift) != 0;
        var alt = (mods & EgoKeyModifiers.Alt) != 0;

        // Autocomplete keyboard interception
        if (state.CompletionOpen && state.CompletionItems.Count > 0)
        {
            if (ui.ConsumeKey(EgoKey.Down))
            {
                state.CompletionSelectedIndex = (state.CompletionSelectedIndex + 1) % state.CompletionItems.Count;
                ui.RequestDirty();
                return false;
            }
            if (ui.ConsumeKey(EgoKey.Up))
            {
                state.CompletionSelectedIndex = (state.CompletionSelectedIndex - 1 + state.CompletionItems.Count) % state.CompletionItems.Count;
                ui.RequestDirty();
                return false;
            }
            if (ui.ConsumeKey(EgoKey.Enter) || ui.ConsumeKey(EgoKey.Tab))
            {
                var item = state.CompletionItems[Math.Clamp(state.CompletionSelectedIndex, 0, state.CompletionItems.Count - 1)];
                ApplyCompletion(state, ref text, item, ui.ElapsedTime);
                return true;
            }
            if (ui.ConsumeKey(EgoKey.Escape))
            {
                state.CompletionOpen = false;
                ui.RequestDirty();
                return false;
            }
        }

        // Ctrl+F / Ctrl+H -> Find & Replace
        if (ctrl && ui.ConsumeKey(EgoKey.F, EgoKeyModifiers.Ctrl))
        {
            state.FindOpen = true;
            state.ReplaceOpen = false;
            if (state.HasSelection)
                state.FindQuery = text.Substring(state.SelectionStart, state.SelectionEnd - state.SelectionStart);
            state.RefreshFindMatches(text);
            ui.RequestDirty();
            return false;
        }
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.H, EgoKeyModifiers.Ctrl))
        {
            state.FindOpen = true;
            state.ReplaceOpen = true;
            state.RefreshFindMatches(text);
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.F3))
        {
            state.RefreshFindMatches(text);
            state.JumpToMatch(state.ActiveMatchIndex + (shift ? -1 : 1), lineHeight);
            ui.RequestDirty();
            return false;
        }

        // Ctrl+Space -> Trigger Autocomplete
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.Space, EgoKeyModifiers.Ctrl))
        {
            TriggerCompletions(state, text, options.Language, completionProvider);
            ui.RequestDirty();
            return false;
        }

        // Ctrl+A -> Select All
        if (ctrl && ui.ConsumeKey(EgoKey.A, EgoKeyModifiers.Ctrl))
        {
            state.SelectionAnchor = 0;
            state.CaretOffset = text.Length;
            ui.RequestDirty();
            return false;
        }

        // Ctrl+C -> Copy (copies whole line if no selection, like VS Code / CodeMirror!)
        if (ctrl && ui.ConsumeKey(EgoKey.C, EgoKeyModifiers.Ctrl))
        {
            if (state.HasSelection)
                ui.Clipboard.SetText(text.AsSpan(state.SelectionStart, state.SelectionEnd - state.SelectionStart));
            else
            {
                var (ln, _) = state.GetLineCol(state.CaretOffset);
                var sp = state.Lines[ln];
                ui.Clipboard.SetText(text.AsSpan(sp.Start, sp.Length));
            }
            return false;
        }

        // Ctrl+X -> Cut
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.X, EgoKeyModifiers.Ctrl))
        {
            state.RecordUndo(text, ui.ElapsedTime);
            if (state.HasSelection)
            {
                var s = state.SelectionStart;
                var len = state.SelectionEnd - s;
                ui.Clipboard.SetText(text.AsSpan(s, len));
                text = text.Remove(s, len);
                state.CaretOffset = state.SelectionAnchor = s;
            }
            else
            {
                var (ln, _) = state.GetLineCol(state.CaretOffset);
                var sp = state.Lines[ln];
                var delLen = sp.Length + (ln + 1 < state.LineCount ? 1 : 0);
                var delStart = sp.Start;
                if (ln + 1 == state.LineCount && delStart > 0 && text[delStart - 1] == '\n')
                {
                    delStart--;
                    delLen++;
                }
                ui.Clipboard.SetText(text.AsSpan(sp.Start, sp.Length));
                text = text.Remove(delStart, Math.Min(delLen, text.Length - delStart));
                state.CaretOffset = state.SelectionAnchor = Math.Clamp(delStart, 0, text.Length);
            }
            state.LastEditTime = ui.ElapsedTime;
            return true;
        }

        // Ctrl+V -> Paste
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.V, EgoKeyModifiers.Ctrl))
        {
            var paste = ui.Clipboard.GetText();
            if (!string.IsNullOrEmpty(paste))
            {
                state.RecordUndo(text, ui.ElapsedTime);
                ReplaceSelection(state, ref text, paste.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'));
                state.LastEditTime = ui.ElapsedTime;
                return true;
            }
            return false;
        }

        // Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z -> Undo / Redo
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.Z, EgoKeyModifiers.Ctrl))
        {
            if (shift ? state.Redo(ref text) : state.Undo(ref text))
            {
                state.LastEditTime = ui.ElapsedTime;
                return true;
            }
            return false;
        }
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.Y, EgoKeyModifiers.Ctrl))
        {
            if (state.Redo(ref text))
            {
                state.LastEditTime = ui.ElapsedTime;
                return true;
            }
            return false;
        }

        // Ctrl+/ -> Toggle line comment
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.Slash, EgoKeyModifiers.Ctrl))
        {
            state.RecordUndo(text, ui.ElapsedTime);
            ToggleLineComments(state, ref text, highlighter.LineCommentPrefix);
            state.LastEditTime = ui.ElapsedTime;
            return true;
        }

        // Ctrl+D -> Duplicate current line
        if (ctrl && !options.ReadOnly && ui.ConsumeKey(EgoKey.D, EgoKeyModifiers.Ctrl))
        {
            state.RecordUndo(text, ui.ElapsedTime);
            var (ln, col) = state.GetLineCol(state.CaretOffset);
            var sp = state.Lines[ln];
            var lineText = text.Substring(sp.Start, sp.Length);
            var insAt = sp.Start + sp.Length;
            text = text.Insert(insAt, "\n" + lineText);
            state.CaretOffset = state.SelectionAnchor = insAt + 1 + col;
            state.LastEditTime = ui.ElapsedTime;
            return true;
        }

        // Alt+Up / Alt+Down -> Move selected line(s) up or down
        if (alt && !options.ReadOnly && ui.ConsumeKey(EgoKey.Up, EgoKeyModifiers.Alt))
        {
            if (MoveSelectedLines(state, ref text, -1, ui.ElapsedTime))
                return true;
        }
        if (alt && !options.ReadOnly && ui.ConsumeKey(EgoKey.Down, EgoKeyModifiers.Alt))
        {
            if (MoveSelectedLines(state, ref text, +1, ui.ElapsedTime))
                return true;
        }

        // Navigation Keys
        if (ui.ConsumeKey(EgoKey.Left))
        {
            if (!shift && state.HasSelection)
                state.CaretOffset = state.SelectionStart;
            else
                state.CaretOffset = ctrl ? FindPrevWordBoundary(text, state.CaretOffset) : Math.Max(0, state.CaretOffset - 1);
            if (!shift) state.SelectionAnchor = state.CaretOffset;
            state.PreferredCaretX = -1f;
            state.LastEditTime = ui.ElapsedTime;
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.Right))
        {
            if (!shift && state.HasSelection)
                state.CaretOffset = state.SelectionEnd;
            else
                state.CaretOffset = ctrl ? FindNextWordBoundary(text, state.CaretOffset) : Math.Min(text.Length, state.CaretOffset + 1);
            if (!shift) state.SelectionAnchor = state.CaretOffset;
            state.PreferredCaretX = -1f;
            state.LastEditTime = ui.ElapsedTime;
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.Up))
        {
            MoveCaretVertical(ui, state, text, -1, shift, fontSize);
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.Down))
        {
            MoveCaretVertical(ui, state, text, +1, shift, fontSize);
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.PageUp))
        {
            var pageLines = Math.Max(1, (int)(canvasH / lineHeight) - 1);
            MoveCaretVertical(ui, state, text, -pageLines, shift, fontSize);
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.PageDown))
        {
            var pageLines = Math.Max(1, (int)(canvasH / lineHeight) - 1);
            MoveCaretVertical(ui, state, text, +pageLines, shift, fontSize);
            EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f));
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.Home))
        {
            if (ctrl)
            {
                state.CaretOffset = 0;
            }
            else
            {
                // Smart CodeMirror Home: toggles between first non-whitespace & col 0
                var (ln, col) = state.GetLineCol(state.CaretOffset);
                var sp = state.Lines[ln];
                var firstNonWs = 0;
                while (firstNonWs < sp.Length && (text[sp.Start + firstNonWs] == ' ' || text[sp.Start + firstNonWs] == '\t'))
                    firstNonWs++;
                state.CaretOffset = sp.Start + (col == firstNonWs ? 0 : firstNonWs);
            }
            if (!shift) state.SelectionAnchor = state.CaretOffset;
            state.PreferredCaretX = -1f;
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.End))
        {
            if (ctrl) state.CaretOffset = text.Length;
            else
            {
                var (ln, _) = state.GetLineCol(state.CaretOffset);
                var sp = state.Lines[ln];
                state.CaretOffset = sp.Start + sp.Length;
            }
            if (!shift) state.SelectionAnchor = state.CaretOffset;
            state.PreferredCaretX = -1f;
            ui.RequestDirty();
            return false;
        }
        if (ui.ConsumeKey(EgoKey.Escape))
        {
            if (state.FindOpen) state.FindOpen = false;
            else if (state.HasSelection) state.SelectionAnchor = state.CaretOffset;
            else ui.ClearFocus();
            ui.RequestDirty();
            return false;
        }

        if (options.ReadOnly)
            return false;

        // Tab / Shift+Tab -> Smart single or multi-line indent/outdent
        if (ui.ConsumeKey(EgoKey.Tab))
        {
            state.RecordUndo(text, ui.ElapsedTime);
            var indentUnit = options.InsertSpaces ? new string(' ', Math.Clamp(options.TabSize, 1, 8)) : "\t";
            if (shift || IsMultiLineSelection(state))
            {
                IndentSelectedLines(state, ref text, indentUnit, outdent: shift);
            }
            else
            {
                ReplaceSelection(state, ref text, indentUnit);
            }
            state.LastEditTime = ui.ElapsedTime;
            return true;
        }

        // Enter -> Smart Auto-Indent (copies leading indent + extra level after '{' or ':')
        if (ui.ConsumeKey(EgoKey.Enter))
        {
            state.RecordUndo(text, ui.ElapsedTime);
            var (ln, col) = state.GetLineCol(state.SelectionStart);
            var sp = state.Lines[ln];
            var linePrefix = text.AsSpan(sp.Start, Math.Min(col, sp.Length));
            var wsLen = 0;
            while (wsLen < linePrefix.Length && (linePrefix[wsLen] == ' ' || linePrefix[wsLen] == '\t'))
                wsLen++;
            var baseIndent = linePrefix.Slice(0, wsLen).ToString();
            var trimmedBefore = linePrefix.TrimEnd();
            var extraIndent = !trimmedBefore.IsEmpty && (trimmedBefore[^1] == '{' || trimmedBefore[^1] == ':')
                ? (options.InsertSpaces ? new string(' ', Math.Clamp(options.TabSize, 1, 8)) : "\t")
                : string.Empty;

            // Split `{|}` into cleanly indented multi-line block!
            var nextChar = state.SelectionEnd < text.Length ? text[state.SelectionEnd] : '\0';
            if (!trimmedBefore.IsEmpty && trimmedBefore[^1] == '{' && nextChar == '}')
            {
                var insertion = "\n" + baseIndent + extraIndent + "\n" + baseIndent;
                var caretDelta = 1 + baseIndent.Length + extraIndent.Length;
                var insStart = state.SelectionStart;
                ReplaceSelection(state, ref text, insertion);
                state.CaretOffset = state.SelectionAnchor = insStart + caretDelta;
            }
            else
            {
                ReplaceSelection(state, ref text, "\n" + baseIndent + extraIndent);
            }
            state.LastEditTime = ui.ElapsedTime;
            return true;
        }

        // Backspace (deletes matching auto-closed bracket pair when empty!)
        if (ui.ConsumeKey(EgoKey.Backspace))
        {
            state.RecordUndo(text, ui.ElapsedTime, coalesceTyping: true);
            if (state.HasSelection)
            {
                ReplaceSelection(state, ref text, string.Empty);
                changed = true;
            }
            else if (state.CaretOffset > 0)
            {
                var delStart = ctrl ? FindPrevWordBoundary(text, state.CaretOffset) : state.CaretOffset - 1;
                var delLen = state.CaretOffset - delStart;
                if (!ctrl && options.AutoCloseBrackets && state.CaretOffset < text.Length &&
                    IsBracketPair(text[state.CaretOffset - 1], text[state.CaretOffset]))
                {
                    delLen = 2;
                }
                text = text.Remove(delStart, delLen);
                state.CaretOffset = state.SelectionAnchor = delStart;
                changed = true;
            }
            if (changed) state.LastEditTime = ui.ElapsedTime;
            return changed;
        }

        // Delete
        if (ui.ConsumeKey(EgoKey.Delete))
        {
            state.RecordUndo(text, ui.ElapsedTime, coalesceTyping: true);
            if (state.HasSelection)
            {
                ReplaceSelection(state, ref text, string.Empty);
                changed = true;
            }
            else if (state.CaretOffset < text.Length)
            {
                var delEnd = ctrl ? FindNextWordBoundary(text, state.CaretOffset) : state.CaretOffset + 1;
                text = text.Remove(state.CaretOffset, delEnd - state.CaretOffset);
                changed = true;
            }
            if (changed) state.LastEditTime = ui.ElapsedTime;
            return changed;
        }

        // Typed Characters (with auto-close brackets & wrap selection!)
        var typed = ui.TypedText;
        if (!typed.IsEmpty && !ctrl)
        {
            state.RecordUndo(text, ui.ElapsedTime, coalesceTyping: true);
            if (typed.Length == 1 && options.AutoCloseBrackets)
            {
                var ch = typed[0];
                var close = GetClosingPair(ch);
                if (close != '\0')
                {
                    if (state.HasSelection)
                    {
                        var s = state.SelectionStart;
                        var e = state.SelectionEnd;
                        var inner = text.Substring(s, e - s);
                        text = $"{text.AsSpan(0, s)}{ch}{inner}{close}{text.AsSpan(e)}";
                        state.SelectionAnchor = s + 1;
                        state.CaretOffset = e + 1;
                        changed = true;
                    }
                    else if ((ch is '"' or '\'') && state.CaretOffset < text.Length && text[state.CaretOffset] == ch)
                    {
                        // Skip over existing closing quote
                        state.CaretOffset++;
                        state.SelectionAnchor = state.CaretOffset;
                    }
                    else
                    {
                        var pos = state.CaretOffset;
                        text = text.Insert(pos, $"{ch}{close}");
                        state.CaretOffset = state.SelectionAnchor = pos + 1;
                        changed = true;
                    }
                }
                else if (ch is ')' or ']' or '}' && !state.HasSelection && state.CaretOffset < text.Length && text[state.CaretOffset] == ch)
                {
                    // Skip over existing closing bracket
                    state.CaretOffset++;
                    state.SelectionAnchor = state.CaretOffset;
                }
                else
                {
                    ReplaceSelection(state, ref text, typed.ToString());
                    changed = true;
                }
            }
            else
            {
                var sb = new StringBuilder(typed.Length);
                for (var i = 0; i < typed.Length; i++)
                {
                    if (!char.IsControl(typed[i]) || typed[i] == '\t')
                        sb.Append(typed[i]);
                }
                if (sb.Length > 0)
                {
                    ReplaceSelection(state, ref text, sb.ToString());
                    changed = true;
                }
            }

            if (changed)
            {
                state.LastEditTime = ui.ElapsedTime;
                // Auto-trigger autocomplete on `@` or `.` or while popup open
                if (typed.Length == 1 && (typed[0] == '@' || typed[0] == '.' || state.CompletionOpen))
                    TriggerCompletions(state, text, options.Language, completionProvider);
            }
        }

        return changed;
    }
}
