using EgoGui.Core;

namespace EgoGui.Widgets;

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
