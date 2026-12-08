using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Configuration options for the CodeMirror-inspired <see cref="EgoCodeEditor"/>.
/// </summary>
public sealed class EgoCodeEditorOptions
{
    public EgoSyntaxLanguage Language { get; set; } = EgoSyntaxLanguage.EraScript;
    public bool ReadOnly { get; set; }
    public float FontSize { get; set; } = 13f;
    public int TabSize { get; set; } = 4;
    public bool InsertSpaces { get; set; } = true;
    public bool ShowLineNumbers { get; set; } = true;
    public bool ShowFoldGutter { get; set; } = true;
    public bool ShowIndentGuides { get; set; } = true;
    public bool ShowMinimap { get; set; } = true;
    public bool ShowStatusBar { get; set; } = true;
    public bool HighlightActiveLine { get; set; } = true;
    public bool MatchBrackets { get; set; } = true;
    public bool AutoCloseBrackets { get; set; } = true;
    public bool WordHighlight { get; set; } = true;
    public EgoCodeColorTheme? ColorTheme { get; set; }
    public IEgoSyntaxHighlighter? Highlighter { get; set; }
    public IEgoCodeCompletionProvider? CompletionProvider { get; set; }
}

/// <summary>
/// Persistent editing state for <see cref="EgoCodeEditor"/> (document line cache, syntax cache,
/// undo/redo history, fold regions, smooth scroll, find &amp; replace, autocomplete, and diagnostics).
/// </summary>
public sealed class EgoCodeEditorState
{
    public readonly record struct LineSpan(int Start, int Length);
    public readonly record struct FindMatch(int Start, int Length, int LineIndex);

    private readonly record struct UndoSnapshot(string Text, int Caret, int Anchor, float Timestamp);

    private string _cachedText = string.Empty;
    private EgoSyntaxLanguage _cachedLang = (EgoSyntaxLanguage)255;
    private IEgoSyntaxHighlighter? _cachedHighlighter;

    private readonly List<LineSpan> _lines = new(128);
    private readonly List<List<EgoSyntaxToken>> _lineTokens = new(128);
    private readonly Dictionary<int, int> _foldRanges = new(32); // startLine -> endLine (inclusive)
    private readonly HashSet<int> _collapsedLines = new();
    private readonly List<int> _visibleLines = new(128);

    private readonly List<UndoSnapshot> _undoStack = new(64);
    private readonly List<UndoSnapshot> _redoStack = new(32);
    private const int MaxUndoDepth = 128;

    public int CaretOffset { get; set; }
    public int SelectionAnchor { get; set; }
    public float PreferredCaretX { get; set; } = -1f;

    public float ScrollY { get; set; }
    public float TargetScrollY { get; set; }
    public float ScrollX { get; set; }
    public float TargetScrollX { get; set; }

    public bool IsDraggingSelection { get; internal set; }
    public bool IsDraggingMinimap { get; internal set; }
    public bool WasFocused { get; internal set; }
    public float LastEditTime { get; internal set; } = -10f;
    public int LastClickCount { get; internal set; }
    public float LastClickTime { get; internal set; } = -10f;
    public EgoVec2 LastClickPos { get; internal set; }

    // Find & Replace
    public bool FindOpen { get; set; }
    public bool ReplaceOpen { get; set; }
    public string FindQuery { get; set; } = string.Empty;
    public string ReplaceQuery { get; set; } = string.Empty;
    public bool FindMatchCase { get; set; }
    public int ActiveMatchIndex { get; set; }
    public List<FindMatch> Matches { get; } = new(32);
    private string _lastFindQuery = string.Empty;
    private bool _lastFindCase;
    private string _lastFindDoc = string.Empty;

    // Autocomplete
    public bool CompletionOpen { get; set; }
    public int CompletionSelectedIndex { get; set; }
    public int CompletionStartOffset { get; set; }
    public List<EgoCodeCompletionItem> CompletionItems { get; } = new(24);

    // Inline Diagnostics (Error / Warning / Info squiggles & gutter markers)
    public List<EgoCodeDiagnostic> Diagnostics { get; } = new(16);

    internal EgoCodeEditor.CanvasDrawer? Drawer;

    public IReadOnlyList<LineSpan> Lines => _lines;
    public IReadOnlyList<int> VisibleLines => _visibleLines;
    public int IndexOfVisibleLine(int docLine) => _visibleLines.IndexOf(docLine);
    public IReadOnlyDictionary<int, int> FoldRanges => _foldRanges;
    public IReadOnlySet<int> CollapsedLines => _collapsedLines;
    public int LineCount => _lines.Count;
    public bool HasSelection => CaretOffset != SelectionAnchor;
    public int SelectionStart => Math.Min(CaretOffset, SelectionAnchor);
    public int SelectionEnd => Math.Max(CaretOffset, SelectionAnchor);
    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    internal IReadOnlyList<EgoSyntaxToken> GetLineTokens(int lineIndex) =>
        lineIndex >= 0 && lineIndex < _lineTokens.Count ? _lineTokens[lineIndex] : Array.Empty<EgoSyntaxToken>();

    public void EnsureSynced(string text, EgoSyntaxLanguage lang, IEgoSyntaxHighlighter highlighter)
    {
        text ??= string.Empty;
        if (ReferenceEquals(text, _cachedText) && lang == _cachedLang && ReferenceEquals(highlighter, _cachedHighlighter) && _lines.Count > 0)
            return;

        _cachedText = text;
        _cachedLang = lang;
        _cachedHighlighter = highlighter;

        // 1. Rebuild line table
        _lines.Clear();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                var end = (i > start && text[i - 1] == '\r') ? i - 1 : i;
                _lines.Add(new LineSpan(start, end - start));
                start = i + 1;
            }
        }
        _lines.Add(new LineSpan(start, text.Length - start));

        // 2. Rebuild per-line syntax tokens (with carried multiline block-comment state)
        var blockState = 0;
        for (var li = 0; li < _lines.Count; li++)
        {
            if (li >= _lineTokens.Count)
                _lineTokens.Add(new List<EgoSyntaxToken>(16));
            var list = _lineTokens[li];
            list.Clear();
            var span = _lines[li];
            blockState = highlighter.TokenizeLine(text.AsSpan(span.Start, span.Length), blockState, list);
        }
        if (_lineTokens.Count > _lines.Count)
            _lineTokens.RemoveRange(_lines.Count, _lineTokens.Count - _lines.Count);

        // 3. Detect foldable regions ({ ... } braces AND @EVENT/@KOJO sections)
        RebuildFoldRanges(text, lang);
        RebuildVisibleLines();

        CaretOffset = Math.Clamp(CaretOffset, 0, text.Length);
        SelectionAnchor = Math.Clamp(SelectionAnchor, 0, text.Length);
    }

    private void RebuildFoldRanges(string text, EgoSyntaxLanguage lang)
    {
        _foldRanges.Clear();
        var braceStack = new Stack<int>(16);

        for (var li = 0; li < _lines.Count; li++)
        {
            var sp = _lines[li];
            var lineSpan = text.AsSpan(sp.Start, sp.Length);
            var inStr = false;
            var strQuote = '\0';
            for (var c = 0; c < lineSpan.Length; c++)
            {
                var ch = lineSpan[c];
                if (inStr)
                {
                    if (ch == '\\' && c + 1 < lineSpan.Length) { c++; continue; }
                    if (ch == strQuote) inStr = false;
                    continue;
                }
                if (ch is '"' or '\'') { inStr = true; strQuote = ch; continue; }
                if (ch == '/' && c + 1 < lineSpan.Length && lineSpan[c + 1] == '/') break;
                if (ch == '{') braceStack.Push(li);
                else if (ch == '}' && braceStack.Count > 0)
                {
                    var openLine = braceStack.Pop();
                    if (li > openLine && !_foldRanges.ContainsKey(openLine))
                        _foldRanges[openLine] = li;
                }
            }
        }

        // EraScript @EVENT / @KOJO block folding
        if (lang == EgoSyntaxLanguage.EraScript)
        {
            var activeHeader = -1;
            for (var li = 0; li < _lines.Count; li++)
            {
                var sp = _lines[li];
                var trimmed = text.AsSpan(sp.Start, sp.Length).TrimStart();
                if (trimmed.StartsWith("@EVENT", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("@KOJO", StringComparison.OrdinalIgnoreCase))
                {
                    if (activeHeader >= 0 && li - 1 > activeHeader && !_foldRanges.ContainsKey(activeHeader))
                        _foldRanges[activeHeader] = li - 1;
                    activeHeader = li;
                }
            }
            if (activeHeader >= 0 && _lines.Count - 1 > activeHeader && !_foldRanges.ContainsKey(activeHeader))
                _foldRanges[activeHeader] = _lines.Count - 1;
        }

        // Prune stale collapsed lines
        if (_collapsedLines.Count > 0)
            _collapsedLines.RemoveWhere(l => !_foldRanges.ContainsKey(l));
    }

    public void RebuildVisibleLines()
    {
        _visibleLines.Clear();
        for (var li = 0; li < _lines.Count; li++)
        {
            _visibleLines.Add(li);
            if (_collapsedLines.Contains(li) && _foldRanges.TryGetValue(li, out var endLine) && endLine > li)
                li = endLine;
        }
    }

    public void ToggleFold(int startLine)
    {
        if (!_foldRanges.ContainsKey(startLine)) return;
        if (!_collapsedLines.Add(startLine))
            _collapsedLines.Remove(startLine);
        RebuildVisibleLines();
    }

    public void FoldAll()
    {
        foreach (var k in _foldRanges.Keys)
            _collapsedLines.Add(k);
        RebuildVisibleLines();
    }

    public void UnfoldAll()
    {
        _collapsedLines.Clear();
        RebuildVisibleLines();
    }

    public void RecordUndo(string currentText, float now, bool coalesceTyping = false)
    {
        if (coalesceTyping && _undoStack.Count > 0)
        {
            var top = _undoStack[^1];
            if (now - top.Timestamp < 0.45f && Math.Abs(currentText.Length - top.Text.Length) <= 12)
                return;
        }
        _undoStack.Add(new UndoSnapshot(currentText, CaretOffset, SelectionAnchor, now));
        if (_undoStack.Count > MaxUndoDepth)
            _undoStack.RemoveAt(0);
        _redoStack.Clear();
    }

    public bool Undo(ref string text)
    {
        if (_undoStack.Count == 0) return false;
        _redoStack.Add(new UndoSnapshot(text, CaretOffset, SelectionAnchor, 0f));
        var snap = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        text = snap.Text;
        CaretOffset = Math.Clamp(snap.Caret, 0, text.Length);
        SelectionAnchor = Math.Clamp(snap.Anchor, 0, text.Length);
        PreferredCaretX = -1f;
        return true;
    }

    public bool Redo(ref string text)
    {
        if (_redoStack.Count == 0) return false;
        _undoStack.Add(new UndoSnapshot(text, CaretOffset, SelectionAnchor, 0f));
        var snap = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        text = snap.Text;
        CaretOffset = Math.Clamp(snap.Caret, 0, text.Length);
        SelectionAnchor = Math.Clamp(snap.Anchor, 0, text.Length);
        PreferredCaretX = -1f;
        return true;
    }

    public (int Line, int Column) GetLineCol(int offset)
    {
        if (_lines.Count == 0) return (0, 0);
        offset = Math.Clamp(offset, 0, _cachedText.Length);
        int lo = 0, hi = _lines.Count - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >> 1;
            var sp = _lines[mid];
            if (offset < sp.Start) hi = mid - 1;
            else if (offset > sp.Start + sp.Length) lo = mid + 1;
            else return (mid, offset - sp.Start);
        }
        var clamped = Math.Clamp(hi, 0, _lines.Count - 1);
        return (clamped, Math.Clamp(offset - _lines[clamped].Start, 0, _lines[clamped].Length));
    }

    public int GetOffset(int line, int column)
    {
        if (_lines.Count == 0) return 0;
        line = Math.Clamp(line, 0, _lines.Count - 1);
        var sp = _lines[line];
        return sp.Start + Math.Clamp(column, 0, sp.Length);
    }

    public void GoToLine(int oneBasedLine, float lineHeight = 20f)
    {
        if (_lines.Count == 0) return;
        var li = Math.Clamp(oneBasedLine - 1, 0, _lines.Count - 1);
        // Unfold any ancestor folding this line
        var unfolded = false;
        foreach (var kv in _foldRanges)
        {
            if (li > kv.Key && li <= kv.Value && _collapsedLines.Remove(kv.Key))
                unfolded = true;
        }
        if (unfolded) RebuildVisibleLines();
        CaretOffset = _lines[li].Start;
        SelectionAnchor = CaretOffset;
        PreferredCaretX = -1f;
        var visIdx = _visibleLines.IndexOf(li);
        if (visIdx >= 0)
            TargetScrollY = MathF.Max(0f, (visIdx - 3) * lineHeight);
    }

    public void RefreshFindMatches(string text)
    {
        if (ReferenceEquals(text, _lastFindDoc) && _lastFindQuery == FindQuery && _lastFindCase == FindMatchCase)
            return;

        _lastFindDoc = text;
        _lastFindQuery = FindQuery;
        _lastFindCase = FindMatchCase;
        Matches.Clear();

        if (string.IsNullOrEmpty(FindQuery))
        {
            ActiveMatchIndex = 0;
            return;
        }

        var cmp = FindMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var idx = 0;
        while (idx < text.Length)
        {
            var found = text.IndexOf(FindQuery, idx, cmp);
            if (found < 0) break;
            var (ln, _) = GetLineCol(found);
            Matches.Add(new FindMatch(found, FindQuery.Length, ln));
            idx = found + Math.Max(1, FindQuery.Length);
            if (Matches.Count >= 2000) break;
        }
        ActiveMatchIndex = Matches.Count > 0 ? Math.Clamp(ActiveMatchIndex, 0, Matches.Count - 1) : 0;
    }

    public bool JumpToMatch(int matchIndex, float lineHeight)
    {
        if (Matches.Count == 0) return false;
        ActiveMatchIndex = ((matchIndex % Matches.Count) + Matches.Count) % Matches.Count;
        var m = Matches[ActiveMatchIndex];
        SelectionAnchor = m.Start;
        CaretOffset = m.Start + m.Length;
        PreferredCaretX = -1f;
        var visIdx = _visibleLines.IndexOf(m.LineIndex);
        if (visIdx >= 0)
            TargetScrollY = MathF.Max(0f, (visIdx - 4) * lineHeight);
        return true;
    }
}

/// <summary>
/// CodeMirror 6-inspired interactive code editor for EgoGui:
/// virtualized viewport (10,000+ lines at 60 FPS), multi-language syntax highlighting, line numbers,
/// code folding, active-line &amp; bracket-pair highlights, word-occurrence highlights, indent guides,
/// Undo/Redo, multi-line Tab/Shift+Tab, auto-indent, auto-close brackets, Ctrl+/ comment toggle,
/// Alt+Up/Down move lines, Find &amp; Replace (Ctrl+F/H), Autocomplete (Ctrl+Space), inline Diagnostics,
/// GPU Minimap, and Status Bar.
/// </summary>
public static class EgoCodeEditor
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        EgoCodeEditorState state,
        ref string text,
        float width,
        float height,
        EgoCodeEditorOptions? options = null)
    {
        options ??= new EgoCodeEditorOptions();
        text ??= string.Empty;
        var normalized = text.Contains('\r', StringComparison.Ordinal) ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n') : text;
        if (!ReferenceEquals(normalized, text))
            text = normalized;

        var highlighter = options.Highlighter ?? EgoSyntaxHighlighters.Get(options.Language);
        var completionProvider = options.CompletionProvider ?? EgoDefaultCompletionProvider.Instance;
        var palette = options.ColorTheme ?? EgoCodeColorTheme.FromTheme(ui.Theme);

        state.EnsureSynced(text, options.Language, highlighter);

        var fontSize = Math.Clamp(options.FontSize, 10f, 24f);
        var lineHeight = MathF.Ceiling(fontSize * 1.52f);
        var spaceW = MathF.Max(5f, ui.MeasureText("M", fontSize, bold: false, monospace: true).X);
        var gutterNumW = options.ShowLineNumbers ? MathF.Max(34f, (Math.Max(2, state.LineCount.ToString().Length) + 1) * spaceW + 10f) : 0f;
        var foldGutterW = options.ShowFoldGutter ? 16f : 0f;
        var totalGutterW = gutterNumW + foldGutterW + (options.ShowLineNumbers || options.ShowFoldGutter ? 6f : 4f);
        var minimapW = options.ShowMinimap && width >= 460f ? 62f : 0f;
        var statusBarH = options.ShowStatusBar ? 26f : 0f;
        var findBarH = state.FindOpen ? (state.ReplaceOpen ? 70f : 36f) : 0f;
        var canvasH = MathF.Max(60f, height - statusBarH - findBarH);
        var changed = false;

        using var root = ui.Column(id)
            .Size(width, height)
            .Bg(palette.Background)
            .Border(1.2f, palette.Border)
            .Radius(6f)
            .Overflow(EgoOverflow.Hidden);

        // 1. Animated CodeMirror Find & Replace Bar (Ctrl+F / Ctrl+H)
        if (state.FindOpen)
            changed |= RenderFindReplaceBar(ui, state, ref text, width, lineHeight, palette, options, highlighter);

        // 2. Main Virtualized Code Canvas (CustomDraw for O(visible lines) zero-bloat rendering!)
        state.Drawer ??= new CanvasDrawer();
        var canvasHandle = ui.CustomDraw("__code_canvas", state.Drawer)
            .Size(width, canvasH)
            .Interactive();
        var canvasId = canvasHandle.Id;
        var canvasRect = ui.GetLastRect(canvasId);
        var focused = ui.IsFocused(canvasId);

        // Focus & IME hooks
        if (focused && !state.WasFocused)
        {
            state.WasFocused = true;
            ui.ImeBridge.BeginTextInput(canvasId, canvasRect, multiline: true);
        }
        else if (!focused && state.WasFocused)
        {
            state.WasFocused = false;
            state.CompletionOpen = false;
            ui.ImeBridge.EndTextInput(canvasId);
        }

        // Scroll metrics
        var maxScrollY = MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f);
        var codeViewportW = MathF.Max(60f, width - totalGutterW - minimapW - 14f);

        // Smooth wheel scroll (vertical + Shift/X horizontal)
        if (ui.TryConsumeScrollWheel(canvasRect, out var wheel))
        {
            if ((ui.Input.Modifiers & EgoKeyModifiers.Shift) != 0 || MathF.Abs(wheel.X) > 0.001f)
            {
                var dx = MathF.Abs(wheel.X) > 0.001f ? -wheel.X : -wheel.Y;
                state.TargetScrollX = MathF.Max(0f, state.TargetScrollX + dx * 48f);
            }
            else
            {
                state.TargetScrollY = Math.Clamp(state.TargetScrollY - wheel.Y * lineHeight * 3f, 0f, maxScrollY);
            }
            ui.RequestActiveAnimation();
        }
        state.TargetScrollY = Math.Clamp(state.TargetScrollY, 0f, maxScrollY);

        // Smooth scroll interpolation (no jarring jump!)
        var scrollLerp = 1f - MathF.Exp(-20f * Math.Clamp(ui.Input.DeltaTime, 0.001f, 0.05f));
        if (MathF.Abs(state.TargetScrollY - state.ScrollY) > 0.25f)
        {
            state.ScrollY += (state.TargetScrollY - state.ScrollY) * scrollLerp;
            ui.RequestActiveAnimation();
        }
        else state.ScrollY = state.TargetScrollY;

        if (MathF.Abs(state.TargetScrollX - state.ScrollX) > 0.25f)
        {
            state.ScrollX += (state.TargetScrollX - state.ScrollX) * scrollLerp;
            ui.RequestActiveAnimation();
        }
        else state.ScrollX = state.TargetScrollX;

        // Mouse interactions: Gutter folding, Minimap scrubbing, Click/Drag/Double/Triple selection
        if (!canvasRect.IsEmpty)
        {
            HandlePointerInteraction(ui, state, text, canvasId, canvasRect, totalGutterW, gutterNumW, minimapW, lineHeight, fontSize, maxScrollY, options);
        }

        // Keyboard editing (CodeMirror bindings!)
        if (focused)
        {
            ui.RequestActiveAnimation(); // smooth caret pulse
            if (HandleKeyboard(ui, state, ref text, options, highlighter, completionProvider, lineHeight, canvasH, codeViewportW, fontSize))
            {
                changed = true;
                state.EnsureSynced(text, options.Language, highlighter);
                maxScrollY = MathF.Max(0f, state.VisibleLines.Count * lineHeight - canvasH + lineHeight * 2f);
                EnsureCaretVisible(ui, state, text, lineHeight, canvasH, codeViewportW, fontSize, maxScrollY);
                ui.RequestDirty();
            }
            ui.ImeBridge.UpdateCaretRect(canvasId, canvasRect);
        }

        if (state.FindOpen)
            state.RefreshFindMatches(text);

        // Populate drawer snapshot for Pass 3B
        state.Drawer.Bind(ui, state, text, options, palette, focused, fontSize, lineHeight, spaceW, gutterNumW, foldGutterW, totalGutterW, minimapW);

        // 3. Autocomplete Floating Popup (when open)
        if (focused && state.CompletionOpen && state.CompletionItems.Count > 0 && !canvasRect.IsEmpty)
        {
            if (RenderCompletionPopup(ui, state, ref text, canvasRect, totalGutterW, lineHeight, fontSize, palette))
            {
                changed = true;
                state.EnsureSynced(text, options.Language, highlighter);
                ui.RequestDirty();
            }
        }

        // 4. Bottom Status Bar
        if (options.ShowStatusBar)
            RenderStatusBar(ui, state, options, palette, width, statusBarH);

        return changed;
    }

    // =========================================================================
    // Pointer Hit-Testing & Selection
    // =========================================================================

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

    // =========================================================================
    // Keyboard Editing (CodeMirror Commands)
    // =========================================================================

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

    // =========================================================================
    // Find & Replace Bar, Autocomplete Popup, Status Bar
    // =========================================================================

    private static bool RenderFindReplaceBar(
        EgoUi ui,
        EgoCodeEditorState state,
        ref string text,
        float width,
        float lineHeight,
        EgoCodeColorTheme palette,
        EgoCodeEditorOptions options,
        IEgoSyntaxHighlighter highlighter)
    {
        var changed = false;
        using var bar = ui.Column("__find_bar")
            .Width(width)
            .Pad(5f, 10f)
            .Gap(4f)
            .Bg(palette.StatusBarBackground)
            .Border(1f, palette.Border);

        var anim = ui.UseMountTween(0f, 1f, 0.16f, EgoEase.OutCubic);
        bar.Opacity(Math.Clamp(anim, 0.1f, 1f)).Translate(0f, (1f - anim) * -8f);

        using (ui.Row("__fr1").Width(width - 20f).Gap(6f).Align(EgoAlign.Center))
        {
            var q = state.FindQuery;
            using (ui.Div("__fqw").Width(MathF.Min(230f, MathF.Max(110f, width * 0.35f))))
            {
                if (EgoTextInput.Render(ui, "__fq", ref q, out var sub, "查找...", size: EgoSize.Xs, clearable: true))
                {
                    state.FindQuery = q;
                    state.RefreshFindMatches(text);
                    if (state.Matches.Count > 0) state.JumpToMatch(0, lineHeight);
                }
                if (sub)
                {
                    state.RefreshFindMatches(text);
                    state.JumpToMatch(state.ActiveMatchIndex + 1, lineHeight);
                }
            }

            var matchStr = state.Matches.Count > 0 ? $"{state.ActiveMatchIndex + 1} / {state.Matches.Count}" : "0 结果";
            ui.Label("__mc", matchStr).FontSize(11f).Color(palette.GutterActiveForeground).NoWrap();

            if (EgoButton.Clicked(ui, "__fc", "Aa", state.FindMatchCase ? EgoSemanticVariant.Primary : EgoSemanticVariant.Ghost, EgoSize.Xs))
            {
                state.FindMatchCase = !state.FindMatchCase;
                state.RefreshFindMatches(text);
            }
            if (EgoButton.Clicked(ui, "__fp", "▲", EgoSemanticVariant.Ghost, EgoSize.Xs))
                state.JumpToMatch(state.ActiveMatchIndex - 1, lineHeight);
            if (EgoButton.Clicked(ui, "__fn", "▼", EgoSemanticVariant.Ghost, EgoSize.Xs))
                state.JumpToMatch(state.ActiveMatchIndex + 1, lineHeight);

            if (!options.ReadOnly && EgoButton.Clicked(ui, "__ft", state.ReplaceOpen ? "收起替换" : "替换", EgoSemanticVariant.Ghost, EgoSize.Xs))
                state.ReplaceOpen = !state.ReplaceOpen;

            using (ui.Div("__fsp").Grow(1f)) { }
            if (EgoButton.Close(ui, "__fx", EgoSize.Xs))
                state.FindOpen = false;
        }

        if (state.ReplaceOpen && !options.ReadOnly)
        {
            using (ui.Row("__fr2").Width(width - 20f).Gap(6f).Align(EgoAlign.Center))
            {
                var r = state.ReplaceQuery;
                using (ui.Div("__rqw").Width(MathF.Min(230f, MathF.Max(110f, width * 0.35f))))
                {
                    if (EgoTextInput.Render(ui, "__rq", ref r, out _, "替换为...", size: EgoSize.Xs, clearable: true))
                        state.ReplaceQuery = r;
                }

                if (EgoButton.Clicked(ui, "__r1", "替换当前", EgoSemanticVariant.Secondary, EgoSize.Xs, disabled: state.Matches.Count == 0))
                {
                    state.RefreshFindMatches(text);
                    if (state.Matches.Count > 0)
                    {
                        state.RecordUndo(text, ui.ElapsedTime);
                        var m = state.Matches[Math.Clamp(state.ActiveMatchIndex, 0, state.Matches.Count - 1)];
                        text = string.Concat(text.AsSpan(0, m.Start), state.ReplaceQuery, text.AsSpan(m.Start + m.Length));
                        state.CaretOffset = state.SelectionAnchor = m.Start + state.ReplaceQuery.Length;
                        state.EnsureSynced(text, options.Language, highlighter);
                        state.RefreshFindMatches(text);
                        changed = true;
                    }
                }
                if (EgoButton.Clicked(ui, "__ra", "全部替换", EgoSemanticVariant.Primary, EgoSize.Xs, disabled: state.Matches.Count == 0))
                {
                    state.RefreshFindMatches(text);
                    if (state.Matches.Count > 0 && !string.IsNullOrEmpty(state.FindQuery))
                    {
                        state.RecordUndo(text, ui.ElapsedTime);
                        text = text.Replace(state.FindQuery, state.ReplaceQuery,
                            state.FindMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
                        state.CaretOffset = state.SelectionAnchor = Math.Clamp(state.CaretOffset, 0, text.Length);
                        state.EnsureSynced(text, options.Language, highlighter);
                        state.RefreshFindMatches(text);
                        changed = true;
                    }
                }
            }
        }

        return changed;
    }

    private static bool RenderCompletionPopup(
        EgoUi ui,
        EgoCodeEditorState state,
        ref string text,
        EgoRect canvasRect,
        float totalGutterW,
        float lineHeight,
        float fontSize,
        EgoCodeColorTheme palette)
    {
        var (ln, col) = state.GetLineCol(state.CaretOffset);
        var visIdx = state.IndexOfVisibleLine(ln);
        if (visIdx < 0) return false;

        var sp = state.Lines[ln];
        var cx = canvasRect.X + totalGutterW + MeasureLinePrefix(ui, text.AsSpan(sp.Start, Math.Min(col, sp.Length)), fontSize) - state.ScrollX;
        var cy = canvasRect.Y + (visIdx + 1) * lineHeight - state.ScrollY + 2f;
        var popW = 290f;
        var maxRows = Math.Min(7, state.CompletionItems.Count);
        var popH = maxRows * 28f + 10f;
        var pos = EgoOverlayStack.PlaceRelativeToAnchor(new EgoRect(cx, cy - lineHeight, 4f, lineHeight), new EgoVec2(popW, popH), ui.Input.ViewportSize, EgoPlacement.BottomStart, offset: 2f);

        using var pop = ui.Column("__ac_pop")
            .Position(EgoPosition.Fixed)
            .Inset(pos.Y, pos.X)
            .Width(popW)
            .Pad(4f)
            .Gap(2f)
            .Bg(palette.StatusBarBackground)
            .Border(1.2f, palette.BracketMatchBorder)
            .Radius(6f)
            .Shadow(0f, 10f, 26f, EgoColor.FromRgba(0, 0, 0, 175))
            .ZIndex(1140)
            .CapturePointer();

        var anim = ui.UseMountTween(0f, 1f, 0.14f, EgoEase.OutCubic);
        pop.Opacity(Math.Clamp(anim, 0.1f, 1f)).Translate(0f, (1f - anim) * -5f);

        for (var i = 0; i < maxRows; i++)
        {
            var item = state.CompletionItems[i];
            var sel = i == state.CompletionSelectedIndex;
            var tagCol = item.Accent ?? palette.Keyword;
            using (ui.Key(i))
            using (var row = ui.Row("__ac_r")
                .WidthPct(100f)
                .Height(26f)
                .Pad(0f, 6f)
                .Gap(6f)
                .Align(EgoAlign.Center)
                .Bg(sel ? palette.SelectionBackground : EgoColor.Transparent)
                .HoverBg(palette.ActiveLineBackground)
                .Radius(4f)
                .Interactive())
            {
                using (ui.Row("__tk").Pad(1f, 4f).Radius(3f).Bg(tagCol.WithAlpha(0.22f)).Shrink(0f))
                    ui.Label("__tl", item.KindTag).FontSize(9.5f).Bold().Color(tagCol).NoWrap();

                ui.Label("__lb", item.Label).FontSize(12f).Bold(sel).Monospace().Color(palette.Plain).NoWrap();
                if (!string.IsNullOrEmpty(item.Detail))
                    ui.Label("__dt", item.Detail).Grow(1f).FontSize(10.5f).Color(palette.GutterForeground).Ellipsis();

                if (row.Clicked())
                {
                    ApplyCompletion(state, ref text, item, ui.ElapsedTime);
                    return true;
                }
            }
        }
        return false;
    }

    private static void RenderStatusBar(
        EgoUi ui,
        EgoCodeEditorState state,
        EgoCodeEditorOptions options,
        EgoCodeColorTheme palette,
        float width,
        float height)
    {
        var (ln, col) = state.GetLineCol(state.CaretOffset);
        var errCount = 0;
        var warnCount = 0;
        for (var i = 0; i < state.Diagnostics.Count; i++)
        {
            if (state.Diagnostics[i].Severity == EgoCodeDiagnosticSeverity.Error) errCount++;
            else if (state.Diagnostics[i].Severity == EgoCodeDiagnosticSeverity.Warning) warnCount++;
        }

        using (ui.Row("__status")
            .Size(width, height)
            .Pad(0f, 10f)
            .Gap(10f)
            .Justify(EgoJustify.SpaceBetween)
            .Align(EgoAlign.Center)
            .Bg(palette.StatusBarBackground)
            .Border(1f, palette.Border.WithAlpha(0.6f)))
        {
            using (ui.Row("__sl").Gap(10f).Align(EgoAlign.Center))
            {
                ui.Label("__pos", $"Ln {ln + 1}, Col {col + 1}").FontSize(11f).Monospace().Color(palette.GutterActiveForeground).NoWrap();
                if (state.HasSelection)
                    ui.Label("__sel", $"({state.SelectionEnd - state.SelectionStart} 选中)").FontSize(10.8f).Color(palette.BracketMatchBorder).NoWrap();
                if (errCount > 0)
                    ui.Label("__err", $"✕ {errCount}").FontSize(11f).Bold().Color(EgoColor.FromHex("#F87171")).NoWrap();
                if (warnCount > 0)
                    ui.Label("__wrn", $"⚠ {warnCount}").FontSize(11f).Bold().Color(EgoColor.FromHex("#FBBF24")).NoWrap();
                if (errCount == 0 && warnCount == 0)
                    ui.Label("__ok", "✓ 就绪").FontSize(10.8f).Color(EgoColor.FromHex("#34D399")).NoWrap();
            }

            using (ui.Row("__sr").Gap(6f).Align(EgoAlign.Center))
            {
                if (EgoButton.Clicked(ui, "__bf", "查找", EgoSemanticVariant.Ghost, EgoSize.Xs))
                    state.FindOpen = !state.FindOpen;
                if (state.FoldRanges.Count > 0)
                {
                    if (EgoButton.Clicked(ui, "__bfa", state.CollapsedLines.Count > 0 ? "展开" : "折叠", EgoSemanticVariant.Ghost, EgoSize.Xs))
                    {
                        if (state.CollapsedLines.Count > 0) state.UnfoldAll();
                        else state.FoldAll();
                    }
                }
                ui.Label("__ind", options.InsertSpaces ? $"Spaces: {options.TabSize}" : "Tab").FontSize(10.8f).Color(palette.GutterForeground).NoWrap();
                ui.Label("__lang", options.Language.ToString()).FontSize(10.8f).Bold().Color(palette.Keyword).NoWrap();
            }
        }
    }

    // =========================================================================
    // Direct-to-DrawBuffer Virtualized Code Canvas Drawer (O(visible lines))
    // =========================================================================

    internal sealed class CanvasDrawer : IEgoCustomDrawer
    {
        private EgoUi? _ui;
        private EgoCodeEditorState? _state;
        private string _text = string.Empty;
        private EgoCodeEditorOptions? _options;
        private EgoCodeColorTheme _palette = EgoCodeColorTheme.OneDark;
        private bool _focused;
        private float _fontSize;
        private float _lineHeight;
        private float _spaceW;
        private float _gutterNumW;
        private float _foldGutterW;
        private float _totalGutterW;
        private float _minimapW;

        public void Bind(
            EgoUi ui,
            EgoCodeEditorState state,
            string text,
            EgoCodeEditorOptions options,
            EgoCodeColorTheme palette,
            bool focused,
            float fontSize,
            float lineHeight,
            float spaceW,
            float gutterNumW,
            float foldGutterW,
            float totalGutterW,
            float minimapW)
        {
            _ui = ui;
            _state = state;
            _text = text;
            _options = options;
            _palette = palette;
            _focused = focused;
            _fontSize = fontSize;
            _lineHeight = lineHeight;
            _spaceW = spaceW;
            _gutterNumW = gutterNumW;
            _foldGutterW = foldGutterW;
            _totalGutterW = totalGutterW;
            _minimapW = minimapW;
        }

        public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect bounds, float opacity, int zIndex)
        {
            if (_ui is null || _state is null || _options is null || bounds.IsEmpty)
                return;

            var ui = _ui;
            var st = _state;
            var opt = _options;
            var pal = _palette;
            var text = _text;

            var codeRect = new EgoRect(
                bounds.X + _totalGutterW,
                bounds.Y,
                MathF.Max(1f, bounds.Width - _totalGutterW - _minimapW),
                bounds.Height);

            // Gutter background & divider line
            if (_totalGutterW > 4f)
            {
                buffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(bounds.X, bounds.Y, _totalGutterW, bounds.Height),
                    FillColor = pal.GutterBackground.WithAlpha(pal.GutterBackground.Af * opacity),
                    ZIndex = zIndex,
                });
                buffer.AddLine(
                    new EgoVec2(bounds.X + _totalGutterW - 1f, bounds.Y),
                    new EgoVec2(bounds.X + _totalGutterW - 1f, bounds.Bottom),
                    1f,
                    pal.Border.WithAlpha(0.55f * opacity),
                    zIndex);
            }

            var (caretLine, caretCol) = st.GetLineCol(st.CaretOffset);
            var selStart = st.SelectionStart;
            var selEnd = st.SelectionEnd;
            var hasSel = selEnd > selStart;

            // Matching bracket offsets
            int matchBrA = -1, matchBrB = -1;
            if (opt.MatchBrackets && _focused)
                FindMatchingBracket(text, st.CaretOffset, out matchBrA, out matchBrB);

            // Word under caret for occurrence highlighting
            var activeWord = opt.WordHighlight && _focused && !hasSel
                ? ExtractWordAt(text, st.CaretOffset)
                : ReadOnlySpan<char>.Empty;

            var visCount = st.VisibleLines.Count;
            var firstVis = Math.Clamp((int)MathF.Floor(st.ScrollY / _lineHeight), 0, Math.Max(0, visCount - 1));
            var visibleRows = (int)MathF.Ceiling(bounds.Height / _lineHeight) + 2;
            var lastVis = Math.Min(visCount - 1, firstVis + visibleRows);

            // Diagnostic lookup for visible window
            Dictionary<int, EgoCodeDiagnostic>? lineDiag = null;
            if (st.Diagnostics.Count > 0)
            {
                lineDiag = new Dictionary<int, EgoCodeDiagnostic>(st.Diagnostics.Count);
                for (var di = 0; di < st.Diagnostics.Count; di++)
                {
                    var d = st.Diagnostics[di];
                    var key = d.Line - 1;
                    if (!lineDiag.TryGetValue(key, out var existing) || d.Severity > existing.Severity)
                        lineDiag[key] = d;
                }
            }

            // Pass A: Gutter numbers, fold chevrons, and diagnostic dots
            buffer.PushClip(bounds);
            Span<char> lnBuf = stackalloc char[12];
            for (var vi = firstVis; vi <= lastVis && vi < visCount; vi++)
            {
                var docLine = st.VisibleLines[vi];
                var rowY = bounds.Y + vi * _lineHeight - st.ScrollY;
                var isActiveLine = docLine == caretLine;

                if (opt.HighlightActiveLine && isActiveLine)
                {
                    buffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(bounds.X, rowY, bounds.Width - _minimapW, _lineHeight),
                        FillColor = pal.ActiveLineBackground.WithAlpha(pal.ActiveLineBackground.Af * opacity),
                        ZIndex = zIndex,
                    });
                }

                if (opt.ShowLineNumbers)
                {
                    (docLine + 1).TryFormat(lnBuf, out var n);
                    var slice = ui.TextArena.Alloc(lnBuf[..n]);
                    var numCol = isActiveLine ? pal.GutterActiveForeground : pal.GutterForeground;
                    buffer.AddText(
                        new EgoRect(bounds.X + 4f, rowY, MathF.Max(10f, _gutterNumW - 8f), _lineHeight),
                        slice,
                        _fontSize - 1f,
                        numCol.WithAlpha(numCol.Af * opacity),
                        bold: isActiveLine,
                        zIndex: zIndex,
                        textAlign: EgoAlign.End,
                        textOverflow: EgoTextOverflow.NoWrap,
                        monospace: true);
                }

                if (lineDiag is not null && lineDiag.TryGetValue(docLine, out var diag))
                {
                    var dotCol = diag.Severity switch
                    {
                        EgoCodeDiagnosticSeverity.Error => EgoColor.FromHex("#EF4444"),
                        EgoCodeDiagnosticSeverity.Warning => EgoColor.FromHex("#F59E0B"),
                        _ => EgoColor.FromHex("#38BDF8"),
                    };
                    buffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(bounds.X + 4f, rowY + (_lineHeight - 6f) * 0.5f, 6f, 6f),
                        FillColor = dotCol.WithAlpha(opacity),
                        Radius = EgoCornerRadii.All(3f),
                        ZIndex = zIndex,
                    });
                }

                if (opt.ShowFoldGutter && st.FoldRanges.ContainsKey(docLine))
                {
                    var collapsed = st.CollapsedLines.Contains(docLine);
                    var chevSlice = ui.TextArena.Alloc(collapsed ? "▸" : "▾");
                    buffer.AddText(
                        new EgoRect(bounds.X + _gutterNumW, rowY, _foldGutterW, _lineHeight),
                        chevSlice,
                        _fontSize - 1f,
                        (collapsed ? pal.BracketMatchBorder : pal.GutterForeground).WithAlpha(opacity),
                        zIndex: zIndex,
                        textAlign: EgoAlign.Center,
                        textOverflow: EgoTextOverflow.NoWrap);
                }
            }
            buffer.PopClip();

            // Pass B: Clipped Code Viewport (Indent guides, selections, matches, tokens, squiggles, caret)
            buffer.PushClip(codeRect);
            var tabPx = Math.Clamp(opt.TabSize, 1, 8) * _spaceW;

            for (var vi = firstVis; vi <= lastVis && vi < visCount; vi++)
            {
                var docLine = st.VisibleLines[vi];
                var sp = st.Lines[docLine];
                var lineSpan = text.AsSpan(sp.Start, sp.Length);
                var rowY = bounds.Y + vi * _lineHeight - st.ScrollY;
                var lineStartX = codeRect.X + 4f - st.ScrollX;

                // Indent guides
                if (opt.ShowIndentGuides && sp.Length > 0)
                {
                    var indentCols = CountLeadingSpaces(lineSpan, opt.TabSize);
                    var guides = indentCols / Math.Max(1, opt.TabSize);
                    for (var g = 1; g <= guides; g++)
                    {
                        var gx = lineStartX + g * tabPx - 1f;
                        buffer.AddLine(new EgoVec2(gx, rowY), new EgoVec2(gx, rowY + _lineHeight), 1f, pal.IndentGuide.WithAlpha(pal.IndentGuide.Af * opacity), zIndex);
                    }
                }

                // Selection highlight on this line
                if (hasSel)
                {
                    var lineEndOffset = sp.Start + sp.Length;
                    if (selEnd > sp.Start && selStart <= lineEndOffset)
                    {
                        var sCol = Math.Clamp(selStart - sp.Start, 0, sp.Length);
                        var eCol = Math.Clamp(selEnd - sp.Start, 0, sp.Length);
                        var x0 = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, sCol), _fontSize);
                        var x1 = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, eCol), _fontSize);
                        if (selEnd > lineEndOffset) x1 += _spaceW; // highlight newline tail
                        buffer.AddRect(new EgoDrawCmd
                        {
                            Kind = EgoDrawCmdKind.SdfRect,
                            Rect = new EgoRect(x0, rowY + 1f, MathF.Max(3f, x1 - x0), _lineHeight - 2f),
                            FillColor = pal.SelectionBackground.WithAlpha(pal.SelectionBackground.Af * opacity),
                            Radius = EgoCornerRadii.All(2f),
                            ZIndex = zIndex,
                        });
                    }
                }

                // Word-occurrence highlight
                if (activeWord.Length >= 2)
                {
                    var search = 0;
                    while (search < lineSpan.Length)
                    {
                        var rel = lineSpan.Slice(search).IndexOf(activeWord, StringComparison.Ordinal);
                        if (rel < 0) break;
                        var absCol = search + rel;
                        var leftOk = absCol == 0 || !IsWordChar(lineSpan[absCol - 1]);
                        var rightOk = absCol + activeWord.Length >= lineSpan.Length || !IsWordChar(lineSpan[absCol + activeWord.Length]);
                        if (leftOk && rightOk)
                        {
                            var wx = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, absCol), _fontSize);
                            var ww = MeasureLinePrefix(ui, lineSpan.Slice(absCol, activeWord.Length), _fontSize);
                            buffer.AddRect(new EgoDrawCmd
                            {
                                Kind = EgoDrawCmdKind.SdfRect,
                                Rect = new EgoRect(wx, rowY + 1f, MathF.Max(4f, ww), _lineHeight - 2f),
                                FillColor = pal.WordHighlightBackground.WithAlpha(pal.WordHighlightBackground.Af * opacity),
                                Radius = EgoCornerRadii.All(2f),
                                ZIndex = zIndex,
                            });
                        }
                        search = absCol + activeWord.Length;
                    }
                }

                // Find match highlights on this line
                if (st.FindOpen && st.Matches.Count > 0)
                {
                    for (var mi = 0; mi < st.Matches.Count; mi++)
                    {
                        var m = st.Matches[mi];
                        if (m.LineIndex != docLine) continue;
                        var col0 = Math.Clamp(m.Start - sp.Start, 0, sp.Length);
                        var mLen = Math.Clamp(m.Length, 1, sp.Length - col0);
                        var mx = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, col0), _fontSize);
                        var mw = MeasureLinePrefix(ui, lineSpan.Slice(col0, mLen), _fontSize);
                        var mCol = mi == st.ActiveMatchIndex ? pal.ActiveMatchBackground : pal.MatchHighlightBackground;
                        buffer.AddRect(new EgoDrawCmd
                        {
                            Kind = EgoDrawCmdKind.SdfRect,
                            Rect = new EgoRect(mx, rowY + 1f, MathF.Max(4f, mw), _lineHeight - 2f),
                            FillColor = mCol.WithAlpha(mCol.Af * opacity),
                            Radius = EgoCornerRadii.All(2f),
                            ZIndex = zIndex,
                        });
                    }
                }

                // Matching bracket pair boxes
                if (matchBrA >= sp.Start && matchBrA < sp.Start + sp.Length)
                    DrawBracketBox(ui, buffer, lineSpan, matchBrA - sp.Start, lineStartX, rowY, _lineHeight, _fontSize, pal.BracketMatchBorder.WithAlpha(opacity), zIndex);
                if (matchBrB >= sp.Start && matchBrB < sp.Start + sp.Length)
                    DrawBracketBox(ui, buffer, lineSpan, matchBrB - sp.Start, lineStartX, rowY, _lineHeight, _fontSize, pal.BracketMatchBorder.WithAlpha(opacity), zIndex);

                // Syntax-highlighted tokens
                var tokens = st.GetLineTokens(docLine);
                var cursorX = lineStartX;
                for (var ti = 0; ti < tokens.Count; ti++)
                {
                    var tok = tokens[ti];
                    var tokSpan = lineSpan.Slice(tok.Start, tok.Length);
                    var tokW = MeasureLinePrefix(ui, tokSpan, _fontSize);
                    if (cursorX + tokW >= codeRect.X - 20f && cursorX <= codeRect.Right + 20f)
                    {
                        var tokCol = pal.ResolveTokenColor(tok.Kind);
                        var bold = tok.Kind is EgoTokenKind.Keyword or EgoTokenKind.Directive or EgoTokenKind.Speaker;
                        var slice = ui.TextArena.Alloc(tokSpan);
                        buffer.AddText(
                            new EgoRect(cursorX, rowY, MathF.Max(tokW + 8f, 20f), _lineHeight),
                            slice,
                            _fontSize,
                            tokCol.WithAlpha(tokCol.Af * opacity),
                            bold: bold,
                            zIndex: zIndex,
                            textAlign: EgoAlign.Start,
                            textOverflow: EgoTextOverflow.NoWrap,
                            monospace: true);
                    }
                    cursorX += tokW;
                }

                // Collapsed fold pill badge (`... +N lines`)
                if (st.CollapsedLines.Contains(docLine) && st.FoldRanges.TryGetValue(docLine, out var foldEnd))
                {
                    var hiddenCount = foldEnd - docLine;
                    var pillX = cursorX + 8f;
                    var pillText = ui.TextArena.Alloc($"… +{hiddenCount} 行");
                    buffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(pillX, rowY + 2f, 64f, _lineHeight - 4f),
                        FillColor = pal.BracketMatchBorder.WithAlpha(0.18f * opacity),
                        BorderColor = pal.BracketMatchBorder.WithAlpha(0.65f * opacity),
                        BorderWidth = 1f,
                        Radius = EgoCornerRadii.All(4f),
                        ZIndex = zIndex,
                    });
                    buffer.AddText(new EgoRect(pillX + 5f, rowY, 56f, _lineHeight), pillText, _fontSize - 2f, pal.BracketMatchBorder.WithAlpha(opacity), zIndex: zIndex, textOverflow: EgoTextOverflow.NoWrap);
                }

                // Inline diagnostic wavy underline
                if (lineDiag is not null && lineDiag.TryGetValue(docLine, out var d))
                {
                    var col0 = Math.Clamp(d.Column - 1, 0, sp.Length);
                    var uLen = d.Length > 0 ? Math.Min(d.Length, Math.Max(1, sp.Length - col0)) : Math.Max(1, sp.Length - col0);
                    var ux = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, col0), _fontSize);
                    var uw = MathF.Max(_spaceW * 2f, MeasureLinePrefix(ui, lineSpan.Slice(col0, Math.Min(uLen, sp.Length - col0)), _fontSize));
                    var sqCol = d.Severity == EgoCodeDiagnosticSeverity.Error
                        ? EgoColor.FromHex("#EF4444").WithAlpha(opacity)
                        : EgoColor.FromHex("#F59E0B").WithAlpha(opacity);
                    DrawSquiggle(buffer, ux, rowY + _lineHeight - 2.5f, uw, sqCol, zIndex);
                }

                // Smoothly pulsing caret on active line
                if (_focused && docLine == caretLine)
                {
                    var sinceEdit = ui.ElapsedTime - st.LastEditTime;
                    var blinkAlpha = sinceEdit < 0.45f
                        ? 1f
                        : (0.45f + 0.55f * MathF.Cos((sinceEdit - 0.45f) * MathF.Tau * 0.95f));
                    var caretX = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, Math.Clamp(caretCol, 0, sp.Length)), _fontSize);
                    buffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(caretX, rowY + 1.5f, 2f, _lineHeight - 3f),
                        FillColor = pal.Caret.WithAlpha(Math.Clamp(blinkAlpha, 0.1f, 1f) * opacity),
                        Radius = EgoCornerRadii.All(1f),
                        ZIndex = zIndex,
                    });
                }
            }
            buffer.PopClip();

            // Pass C: GPU Colored-Mesh Minimap + Viewport Lens
            if (_minimapW > 8f)
                DrawMinimap(buffer, st, bounds, _minimapW, _lineHeight, pal, opacity, zIndex);
        }

        private static void DrawBracketBox(EgoUi ui, EgoDrawBuffer buf, ReadOnlySpan<char> lineSpan, int col, float lineStartX, float rowY, float lineHeight, float fontSize, EgoColor borderCol, int zIndex)
        {
            var x = lineStartX + MeasureLinePrefix(ui, lineSpan.Slice(0, col), fontSize);
            var w = MathF.Max(6f, MeasureLinePrefix(ui, lineSpan.Slice(col, 1), fontSize));
            buf.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(x - 0.5f, rowY + 1f, w + 1f, lineHeight - 2f),
                FillColor = borderCol.WithAlpha(0.18f),
                BorderColor = borderCol,
                BorderWidth = 1f,
                Radius = EgoCornerRadii.All(2f),
                ZIndex = zIndex,
            });
        }

        private static void DrawSquiggle(EgoDrawBuffer buf, float x, float y, float width, EgoColor col, int zIndex)
        {
            const float step = 4f;
            const float amp = 1.6f;
            var curX = x;
            var up = true;
            while (curX < x + width)
            {
                var nextX = MathF.Min(x + width, curX + step);
                buf.AddLine(
                    new EgoVec2(curX, up ? y : y - amp),
                    new EgoVec2(nextX, up ? y - amp : y),
                    1.2f,
                    col,
                    zIndex);
                curX = nextX;
                up = !up;
            }
        }

        private static void DrawMinimap(EgoDrawBuffer buf, EgoCodeEditorState st, EgoRect bounds, float minimapW, float lineHeight, EgoCodeColorTheme pal, float opacity, int zIndex)
        {
            var mmRect = new EgoRect(bounds.Right - minimapW, bounds.Y, minimapW, bounds.Height);
            buf.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = mmRect,
                FillColor = pal.MinimapBackground.WithAlpha(pal.MinimapBackground.Af * opacity),
                ZIndex = zIndex,
            });
            buf.AddLine(new EgoVec2(mmRect.X, mmRect.Y), new EgoVec2(mmRect.X, mmRect.Bottom), 1f, pal.Border.WithAlpha(0.45f * opacity), zIndex);

            var totalLines = Math.Max(1, st.VisibleLines.Count);
            var rowStride = MathF.Min(3f, mmRect.Height / totalLines);
            var maxDrawLines = Math.Min(totalLines, (int)(mmRect.Height / MathF.Max(1.2f, rowStride)));
            var step = Math.Max(1, totalLines / Math.Max(1, maxDrawLines));

            for (var i = 0; i < totalLines; i += step)
            {
                var docLine = st.VisibleLines[i];
                var sp = st.Lines[docLine];
                if (sp.Length == 0) continue;
                var y = mmRect.Y + (i / (float)totalLines) * mmRect.Height;
                var toks = st.GetLineTokens(docLine);
                var barCol = pal.Plain;
                for (var t = 0; t < toks.Count; t++)
                {
                    if (toks[t].Kind != EgoTokenKind.Plain)
                    {
                        barCol = pal.ResolveTokenColor(toks[t].Kind);
                        break;
                    }
                }
                var fracW = Math.Clamp(sp.Length / 76f, 0.12f, 0.88f);
                buf.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(mmRect.X + 5f, y, (mmRect.Width - 10f) * fracW, MathF.Max(1.2f, rowStride * 0.72f)),
                    FillColor = barCol.WithAlpha(0.55f * opacity),
                    ZIndex = zIndex,
                });
            }

            // Viewport lens indicator
            var totalContentH = MathF.Max(bounds.Height, totalLines * lineHeight);
            var lensY = mmRect.Y + (st.ScrollY / totalContentH) * mmRect.Height;
            var lensH = Math.Clamp((bounds.Height / totalContentH) * mmRect.Height, 16f, mmRect.Height);
            buf.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(mmRect.X + 1f, lensY, mmRect.Width - 2f, lensH),
                FillColor = pal.BracketMatchBorder.WithAlpha(0.16f * opacity),
                BorderColor = pal.BracketMatchBorder.WithAlpha(0.45f * opacity),
                BorderWidth = 1f,
                Radius = EgoCornerRadii.All(2f),
                ZIndex = zIndex,
            });
        }
    }

    // =========================================================================
    // Document Editing & Text Measurement Helpers
    // =========================================================================

    private static float MeasureLinePrefix(EgoUi ui, ReadOnlySpan<char> slice, float fontSize) =>
        slice.IsEmpty ? 0f : ui.MeasureText(slice, fontSize, bold: false, maxWidth: float.PositiveInfinity, monospace: true).X;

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

    private static void TriggerCompletions(EgoCodeEditorState state, string text, EgoSyntaxLanguage lang, IEgoCodeCompletionProvider provider)
    {
        var start = state.CaretOffset;
        while (start > 0 && (IsWordChar(text[start - 1]) || text[start - 1] == '@' || text[start - 1] == '.'))
            start--;
        var prefix = text.Substring(start, state.CaretOffset - start);
        state.CompletionStartOffset = start;
        state.CompletionItems.Clear();
        provider.CollectCompletions(lang, text, state.CaretOffset, prefix, state.CompletionItems);
        state.CompletionOpen = state.CompletionItems.Count > 0;
        state.CompletionSelectedIndex = 0;
    }

    private static void ApplyCompletion(EgoCodeEditorState state, ref string text, EgoCodeCompletionItem item, float now)
    {
        state.RecordUndo(text, now);
        var start = Math.Clamp(state.CompletionStartOffset, 0, text.Length);
        var end = Math.Clamp(state.CaretOffset, start, text.Length);
        text = string.Concat(text.AsSpan(0, start), item.InsertText, text.AsSpan(end));
        state.CaretOffset = state.SelectionAnchor = start + item.InsertText.Length;
        state.CompletionOpen = false;
        state.LastEditTime = now;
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

    private static void FindMatchingBracket(string text, int caret, out int idxA, out int idxB)
    {
        idxA = -1;
        idxB = -1;
        if (text.Length == 0) return;

        var probe = -1;
        if (caret > 0 && IsBracket(text[caret - 1])) probe = caret - 1;
        else if (caret < text.Length && IsBracket(text[caret])) probe = caret;
        if (probe < 0) return;

        var ch = text[probe];
        var (target, dir) = ch switch
        {
            '(' => (')', 1),
            '[' => (']', 1),
            '{' => ('}', 1),
            ')' => ('(', -1),
            ']' => ('[', -1),
            '}' => ('{', -1),
            _ => ('\0', 0),
        };
        if (dir == 0) return;

        var depth = 0;
        var limit = Math.Min(text.Length, 4000);
        for (var step = 0; step < limit; step++)
        {
            var i = probe + step * dir;
            if (i < 0 || i >= text.Length) break;
            if (text[i] == ch) depth++;
            else if (text[i] == target)
            {
                depth--;
                if (depth == 0)
                {
                    idxA = probe;
                    idxB = i;
                    return;
                }
            }
        }
    }

    private static int CountLeadingSpaces(ReadOnlySpan<char> line, int tabSize)
    {
        var cols = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == ' ') cols++;
            else if (line[i] == '\t') cols += Math.Max(1, tabSize);
            else break;
        }
        return cols;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
    private static bool IsBracket(char c) => c is '(' or ')' or '[' or ']' or '{' or '}';
    private static bool IsBracketPair(char open, char close) =>
        (open == '(' && close == ')') || (open == '[' && close == ']') || (open == '{' && close == '}') ||
        (open == '"' && close == '"') || (open == '\'' && close == '\'');

    private static char GetClosingPair(char open) => open switch
    {
        '(' => ')',
        '[' => ']',
        '{' => '}',
        '"' => '"',
        '\'' => '\'',
        _ => '\0',
    };
}
