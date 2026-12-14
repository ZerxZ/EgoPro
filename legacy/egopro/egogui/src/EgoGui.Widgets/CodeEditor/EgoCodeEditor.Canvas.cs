using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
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
}
