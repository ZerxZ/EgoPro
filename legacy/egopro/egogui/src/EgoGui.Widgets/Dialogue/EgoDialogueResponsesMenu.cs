using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// First-class EgoGui Branching Response Menu Widget for EraScript <c>@CHOICE</c> branches:
/// supports <c>HideFailedResponses</c>, <c>#show_if=true</c>, <c>#hide_if=true</c>,
/// locked reason badges (<c>[LOCK: ..., REASON: "..."]</c>), keyboard <c>Up/Down/1..9/Enter</c> + mouse hover/click.
/// </summary>
public static partial class EgoDialogueResponsesMenu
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
        if (ui.Input.ViewportSize.X > 0 && ui.Input.ViewportSize.Y > 0)
            anchorArea = anchorArea.Intersect(ui.Input.SafeViewportRect);
        if (state.CurrentLine is not { Responses.Count: > 0 } || state.UiHidden || state.BacklogOpen || state.IsTyping ||
            anchorArea.IsEmpty)
        {
            state.PressedResponse = null;
            return null;
        }

        var layout = new EgoDialogueResponseLayout(ui, state, anchorArea, alignBottom);
        if (layout.Rows.Count == 0) return null;
        var theme = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();
        var input = ui.Input;
        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, layout.Rows.Count - 1);
        // 由当前焦点确定页面，旋转设备或更改字号后仍能看见将被确认的选项。
        int pageIndex = layout.PageFor(state.FocusedResponseIndex);
        if (inputBlocked || input.PointerPressed || (!input.PointerDown && !input.PointerReleased))
            state.PressedResponse = null;

        bool navigated = !inputBlocked && Navigate(ui, state, layout, anchorArea, ref pageIndex);
        var page = layout.Pages[pageIndex];
        if (!inputBlocked && !navigated)
        {
            int target = -1;
            if (input.NavAccept || input.PressedKey is EgoKey.Enter or EgoKey.Space)
                target = state.FocusedResponseIndex;
            else if (input.TypedChar is >= '1' and <= '9')
                target = page.First + input.TypedChar - '1';
            if (target >= page.First && target < page.First + page.Count && layout.Rows[target].Response.IsAllowed)
                return Choose(state, layout, target);
        }

        EgoRect body = layout.Body(page);
        if (showBackdropPlate)
        {
            var plate = new EgoRect(body.X - 6f, body.Y - 6f, body.Width + 12f, body.Height + 12f);
            EgoOrbitalPrimitives.DrawRoundedPanel(ui, plate, 18f, theme.CanvasVoid.WithAlpha(0.76f),
                theme.PanelBottom.WithAlpha(0.84f), theme.AccentCyan.WithAlpha(0.36f), theme.AccentGold.WithAlpha(0.45f),
                borderWidth: 1.1f, frostStrength: 0.16f, zIndex: baseZIndex - 1);
        }
        if (layout.Pages.Count > 1) DrawPager(ui, layout, pageIndex, theme, baseZIndex, inputBlocked);

        int hot = inputBlocked || navigated ? -1 : layout.HitTest(page, input.PointerPos);
        if (hot >= 0 && !layout.Rows[hot].Response.IsAllowed) hot = -1;
        if (hot >= 0 && (input.PointerPressed || !input.IsTouchMode && (input.PointerDelta.X != 0 || input.PointerDelta.Y != 0)))
            state.FocusResponse(hot, layout.Rows[hot].Response);
        bool activated = hot >= 0 && Activated(ui, state, hot);
        for (int i = page.First; i < page.First + page.Count; i++)
        {
            var row = layout.Rows[i];
            var rect = layout.Cell(page, i);
            bool focused = row.Response.IsAllowed && i == state.FocusedResponseIndex;
            if (focused) state.FocusResponse(i, row.Response);
            DrawChoice(ui, layout, row, rect, i - page.First + 1, focused, i == hot, theme, baseZIndex);
        }
        if (input.PointerReleased) state.PressedResponse = null;
        return activated ? Choose(state, layout, hot) : null;
    }

    private static EgoDialogueResponse Choose(EgoDialogueState state, EgoDialogueResponseLayout layout, int index)
    {
        state.PressedResponse = null;
        var response = layout.Rows[index].Response;
        state.FocusResponse(index, response);
        state.SelectResponse(response);
        return response;
    }

    // 只有同一个按钮上的按下和释放能提交。上一段对白的松手和页面切换不能触发下一行。
    private static bool Activated(EgoUi ui, EgoDialogueState state, int target)
    {
        if (ui.Input.PointerPressed) state.PressedResponse = target;
        return state.PressedResponse == target && ui.TryConsumePointerRelease();
    }

    private static bool Navigate(EgoUi ui, EgoDialogueState state, EgoDialogueResponseLayout layout,
        EgoRect bounds, ref int pageIndex)
    {
        var input = ui.Input;
        int direction = input.NavDir == EgoNavDir.Up || input.PressedKey == EgoKey.Up ? -1 :
            input.NavDir == EgoNavDir.Down || input.PressedKey == EgoKey.Down ? 1 : 0;
        if (layout.TwoColumns)
        {
            direction *= 2;
            if (input.NavDir is EgoNavDir.Left or EgoNavDir.Right || input.PressedKey is EgoKey.Left or EgoKey.Right)
                direction = state.FocusedResponseIndex % 2 == 0 ? 1 : -1;
        }
        if (direction != 0)
        {
            int n = layout.Rows.Count;
            for (int step = 1; step <= n; step++)
            {
                int next = (state.FocusedResponseIndex + direction * step + n) % n;
                if (!layout.Rows[next].Response.IsAllowed) continue;
                state.PressedResponse = null;
                state.FocusResponse(next, layout.Rows[next].Response);
                pageIndex = layout.PageFor(next);
                return true;
            }
        }
        if (layout.Pages.Count == 1) return false;

        int delta = input.NavPageDelta;
        if (input.PressedKey == EgoKey.PageDown) delta = 1;
        if (input.PressedKey == EgoKey.PageUp) delta = -1;
        state.ResponseWheelCooldown = input.PointerPressed ? 0f :
            MathF.Max(0f, state.ResponseWheelCooldown - MathF.Max(input.DeltaTime, 0f));
        if (ui.TryConsumeScrollWheel(bounds, out var wheel) && wheel.Y != 0)
        {
            // 移动端一次拖动会连续发送带惯性的滚动帧。一次手势只处理第一个方向。
            if (state.ResponseWheelCooldown <= 0f) delta = -Math.Sign(wheel.Y);
            state.ResponseWheelCooldown = 0.12f;
            state.PressedResponse = null;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            if (layout.FooterCell(side).Contains(input.PointerPos) && Activated(ui, state, side - 2))
                delta = side;
        }
        if (delta == 0) return false;
        int requested = Math.Clamp(pageIndex + Math.Sign(delta), 0, layout.Pages.Count - 1);
        state.PressedResponse = null;
        if (requested == pageIndex) return true;
        pageIndex = requested;
        var page = layout.Pages[pageIndex];
        state.FocusedResponseIndex = page.First;
        for (int i = page.First; i < page.First + page.Count; i++)
            if (layout.Rows[i].Response.IsAllowed)
            {
                state.FocusResponse(i, layout.Rows[i].Response);
                break;
            }
        return true;
    }
}
