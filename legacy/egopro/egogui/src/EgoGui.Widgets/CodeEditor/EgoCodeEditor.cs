using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>编排编辑器输入、画布绘制与工具栏，并报告文档是否发生修改。</summary>
public static partial class EgoCodeEditor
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
}
