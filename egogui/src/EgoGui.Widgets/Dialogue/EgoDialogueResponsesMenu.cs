using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// First-class EgoGui Branching Response Menu Widget for EraScript <c>@CHOICE</c> branches:
/// supports <c>HideFailedResponses</c>, <c>#show_if=true</c>, <c>#hide_if=true</c>,
/// locked reason badges (<c>[LOCK: ..., REASON: "..."]</c>), keyboard <c>Up/Down/1..9/Enter</c> + mouse hover/click.
/// </summary>
public static class EgoDialogueResponsesMenu
{
    public static EgoDialogueResponse? Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect anchorArea,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 220,
        bool showBackdropPlate = false,
        bool alignBottom = false)
    {
        EgoDialogueLine? line = state.CurrentLine;
        if (line is null || state.UiHidden || state.BacklogOpen || state.IsTyping || line.Responses.Count == 0)
            return null;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();

        // Filter responses honoring HideFailedResponses + #show_if=true + #hide_if=true (exact DialogueResponsesMenu parity!)
        var visible = new List<EgoDialogueResponse>(line.Responses.Count);
        for (int i = 0; i < line.Responses.Count; i++)
        {
            EgoDialogueResponse r = line.Responses[i];
            if (string.Equals(r.GetTagValue("hide_if"), "true", StringComparison.OrdinalIgnoreCase))
                continue;
            if (state.Config.HideFailedResponses && !r.IsAllowed &&
                !string.Equals(r.GetTagValue("show_if"), "true", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            visible.Add(r);
        }

        if (visible.Count == 0)
            return null;

        var input = ui.Input;
        int allowedCount = visible.Count(static r => r.IsAllowed);
        float itemW = MathF.Max(1f, MathF.Min(780f, anchorArea.Width - 16f));
        float font = anchorArea.Width < 620f ? 16f : 18f;
        float textH = MathF.Max(20f, ui.MeasureText("选项".AsSpan(), font, bold: true).Y);
        float textW = MathF.Max(30f, itemW - 104f);
        bool wrap = visible.Any(r => ui.MeasureText(Caption(r).AsSpan(), font, bold: true).X > textW);
        float itemH = MathF.Max(56f, textH * (wrap ? 2f : 1f) + 22f);
        itemH = MathF.Min(itemH, MathF.Max(48f, anchorArea.Height - 48f));
        const float gap = 12f;
        bool paged = visible.Count > 9 || visible.Count * (itemH + gap) - gap > anchorArea.Height;
        float pagerH = paged ? 48f : 0f;
        int capacity = Math.Clamp((int)((anchorArea.Height - pagerH + gap) / (itemH + gap)), 1, 9);
        int pages = (visible.Count + capacity - 1) / capacity;
        state.ResponsePage = Math.Clamp(state.ResponsePage, 0, pages - 1);
        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
        if (!inputBlocked && paged)
        {
            int delta = input.NavPageDelta;
            if (ui.TryConsumeScrollWheel(anchorArea, out var wheel)) delta = -Math.Sign(wheel.Y);
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float cx = anchorArea.Center.X + dir * 82f;
                var hit = new EgoRect(cx - 34f, anchorArea.Bottom - 44f, 68f, 44f);
                bool hot = hit.Contains(input.PointerPos);
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect, Rect = hit, Radius = EgoCornerRadii.All(9f),
                    FillColor = hot ? th.PillSelected : th.PanelTop, ZIndex = baseZIndex + 3
                });
                ui.DrawBuffer.AddText(hit, ui.TextArena.Alloc(dir < 0 ? "‹" : "›"), 19f,
                    th.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);
                if (hot && ui.TryConsumePointerRelease()) delta = dir;
            }
            if (delta != 0)
            {
                state.ResponsePage = (state.ResponsePage + Math.Sign(delta) + pages) % pages;
                int first = state.ResponsePage * capacity;
                state.FocusedResponseIndex = first;
                for (int i = first; i < Math.Min(first + capacity, visible.Count); i++)
                    if (visible[i].IsAllowed) { state.FocusResponse(i, visible[i]); break; }
            }
        }

        // Keyboard navigation (Up / Down / Enter / Space / 1..9)
        if (!inputBlocked && allowedCount > 0)
        {
            if (input.PressedKey == EgoKey.Up || input.NavDir == EgoNavDir.Up)
            {
                int nextIdx = FindNextAllowedIndex(visible, state.FocusedResponseIndex, -1);
                state.FocusResponse(nextIdx, visible[nextIdx]);
            }
            else if (input.PressedKey == EgoKey.Down || input.NavDir == EgoNavDir.Down)
            {
                int nextIdx = FindNextAllowedIndex(visible, state.FocusedResponseIndex, +1);
                state.FocusResponse(nextIdx, visible[nextIdx]);
            }
            else if (input.NavAccept || input.PressedKey is EgoKey.Enter or EgoKey.Space)
            {
                int idx = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
                if (visible[idx].IsAllowed && idx / capacity == state.ResponsePage)
                {
                    state.SelectResponse(visible[idx]);
                    return visible[idx];
                }
            }
            else if (input.TypedChar is >= '1' and <= '9')
            {
                int numIdx = state.ResponsePage * capacity + input.TypedChar - '1';
                if (numIdx / capacity == state.ResponsePage && numIdx < visible.Count && visible[numIdx].IsAllowed)
                {
                    state.FocusResponse(numIdx, visible[numIdx]);
                    state.SelectResponse(visible[numIdx]);
                    return visible[numIdx];
                }
            }
        }

        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
        if (!visible[state.FocusedResponseIndex].IsAllowed && allowedCount > 0)
        {
            int firstAllowed = FindNextAllowedIndex(visible, state.FocusedResponseIndex, +1);
            state.FocusResponse(firstAllowed, visible[firstAllowed]);
        }
        else if (visible[state.FocusedResponseIndex].IsAllowed)
        {
            state.FocusResponse(state.FocusedResponseIndex, visible[state.FocusedResponseIndex]);
        }

        if (input.NavDir is EgoNavDir.Up or EgoNavDir.Down || input.PressedKey is EgoKey.Up or EgoKey.Down)
            state.ResponsePage = state.FocusedResponseIndex / capacity;
        int offset = state.ResponsePage * capacity;
        int shown = Math.Min(capacity, visible.Count - offset);
        float totalH = shown * itemH + (shown - 1) * gap;
        float startX = anchorArea.X + (anchorArea.Width - itemW) * 0.5f;
        float startY = anchorArea.Y + MathF.Max(0f, anchorArea.Height - pagerH - totalH) * (alignBottom ? 1f : 0.5f);
        if (paged)
            ui.DrawBuffer.AddText(new EgoRect(anchorArea.Center.X - 46f, anchorArea.Bottom - 34f, 92f, 28f),
                ui.TextArena.Alloc($"{state.ResponsePage + 1} / {pages}"), 14f, th.TextBright,
                bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);

        if (showBackdropPlate)
        {
            var plate = new EgoRect(startX - 18f, startY - 18f, itemW + 36f, totalH + 36f);
            EgoOrbitalPrimitives.DrawRoundedPanel(
                ui, plate, 18f,
                th.CanvasVoid.WithAlpha(0.76f), th.PanelBottom.WithAlpha(0.84f),
                th.AccentCyan.WithAlpha(0.36f), th.AccentGold.WithAlpha(0.45f),
                borderWidth: 1.1f, frostStrength: 0.16f, zIndex: baseZIndex - 1);
        }

        EgoDialogueResponse? chosen = null;

        for (int i = offset; i < offset + shown; i++)
        {
            EgoDialogueResponse resp = visible[i];
            var r = new EgoRect(startX, startY + (i - offset) * (itemH + gap), itemW, itemH);
            bool hov = !inputBlocked && resp.IsAllowed && r.Contains(input.PointerPos);
            if (hov && (input.PointerPressed || input.PointerReleased || input.PointerDelta.X != 0 || input.PointerDelta.Y != 0))
                state.FocusResponse(i, resp);
            bool focused = resp.IsAllowed && state.FocusedResponseIndex == i;

            EgoColor accent = resp.IsAllowed ? th.AccentCyan : th.BorderDim;
            EgoColor ink = resp.IsAllowed ? th.TextBright : th.TextMuted;
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X, r.Y + 4f, r.Width, r.Height),
                FillColor = EgoColor.FromRgba(6, 25, 50, 80), Radius = EgoCornerRadii.All(9f),
                ZIndex = baseZIndex
            });
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = r, Radius = EgoCornerRadii.All(9f),
                FillColor = focused || hov ? th.PillSelected.WithAlpha(1f) : th.PanelTop.WithAlpha(0.99f),
                BorderColor = focused ? accent : th.BorderDim, BorderWidth = focused ? 2.6f : 1f,
                Chamfer = new EgoCornerRadii(0, 0, 14f, 0), ZIndex = baseZIndex + 1
            });
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X + 4f, r.Y + 6f, 5f, r.Height - 12f),
                FillColor = focused ? accent : th.BorderDim, Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 2
            });
            var badge = new EgoRect(r.X + 12f, r.Center.Y - textH * 0.5f, 40f, textH);
            ui.DrawBuffer.AddText(badge, ui.TextArena.Alloc(resp.IsAllowed ? $"{i - offset + 1}" : "×"),
                13f, ink, bold: true, textAlign: EgoAlign.Center, maxLines: 1, zIndex: baseZIndex + 2);
            string caption = Caption(resp);
            bool twoLines = ui.MeasureText(caption.AsSpan(), font, bold: true).X > textW;
            float lineH = MathF.Min(r.Height - 6f, textH * (twoLines ? 2f : 1f) + 4f);
            ui.DrawBuffer.AddText(
                new EgoRect(r.X + 52f, r.Center.Y - lineH * 0.5f, textW, lineH),
                ui.TextArena.Alloc(caption), font, ink, bold: true, textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.Ellipsis, maxLines: 2, zIndex: baseZIndex + 2);
            if (focused)
                ui.DrawBuffer.AddText(new EgoRect(r.Right - 48f, badge.Y, 38f, textH), ui.TextArena.Alloc("›"), font,
                    accent, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 2);

            if (hov && ui.TryConsumePointerRelease())
            {
                chosen = resp;
                state.SelectResponse(resp);
            }
        }

        return chosen;
    }

    private static string Caption(EgoDialogueResponse choice) =>
        !choice.IsAllowed && !string.IsNullOrEmpty(choice.ConditionAsText)
            ? $"{choice.Text}   ·   {choice.ConditionAsText}" : choice.Text;

    private static int FindNextAllowedIndex(List<EgoDialogueResponse> list, int cur, int dir)
    {
        int n = list.Count;
        for (int step = 1; step <= n; step++)
        {
            int idx = (cur + dir * step + n) % n;
            if (list[idx].IsAllowed) return idx;
        }
        return cur;
    }
}
