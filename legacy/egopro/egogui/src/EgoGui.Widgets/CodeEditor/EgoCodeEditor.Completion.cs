using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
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
}
