using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoCodeEditor
{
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
}
