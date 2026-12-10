using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// HeroUI ScrollShadow utility: renders automatic top/bottom (or left/right) fade gradients
/// whenever scrollable content overflows past the viewport edges.
/// </summary>
public static class EgoScrollShadow
{
    public static void RenderVertical(
        EgoUi ui,
        float scrollY,
        float maxScrollY,
        float shadowSize = 22f,
        EgoColor? fadeColor = null,
        int zIndex = 8)
    {
        if (maxScrollY <= 1f)
            return;

        var baseCol = fadeColor ?? ui.Theme.GetColor("--surface", EgoColor.FromHex("#161E2E"));
        var solid = baseCol.WithAlpha(0.92f);
        var clear = baseCol.WithAlpha(0f);

        if (scrollY > 1f)
        {
            var topAlpha = Math.Clamp(scrollY / 24f, 0f, 1f);
            using (ui.Div("__ss_top")
                .Position(EgoPosition.Absolute)
                .Inset(0f, 0f)
                .WidthPct(100f)
                .Height(shadowSize)
                .BgGradient(solid.WithAlpha(solid.Af * topAlpha), clear, 90f)
                .ZIndex(zIndex))
            { }
        }

        var rem = maxScrollY - scrollY;
        if (rem > 1f)
        {
            var botAlpha = Math.Clamp(rem / 24f, 0f, 1f);
            using var bot = ui.Div("__ss_bot")
                .Position(EgoPosition.Absolute)
                .InsetRightBottom(0f, 0f)
                .WidthPct(100f)
                .Height(shadowSize)
                .BgGradient(clear, solid.WithAlpha(solid.Af * botAlpha), 90f)
                .ZIndex(zIndex);
            ui.Arena.Get(bot.NodeIndex).Style.InsetLeft = EgoLength.Px(0f);
        }
    }
}

public readonly record struct EgoScrollViewMetrics(float ScrollY, float MaxScrollY, float ContentHeight, float ViewportHeight);

/// <summary>
/// Full-featured ScrollView with automatic maxScroll clamping, wheel-consumption isolation,
/// draggable scrollbar thumb, track jump, and optional HeroUI <see cref="EgoScrollShadow"/>.
/// </summary>
public static class EgoScrollView
{
    private struct ScrollDragState
    {
        public float ScrollY;
        public bool DraggingThumb;
        public float DragStartPointerY;
        public float DragStartScrollY;
    }

    public static EgoScrollViewMetrics Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        Action<EgoUi> renderContent,
        float? height = null,
        float padding = 8f,
        bool showScrollbar = true,
        bool showScrollShadow = true,
        float wheelStep = 44f,
        EgoColor? shadowFadeColor = null)
    {
        var outer = ui.Div(id).Row().Overflow(EgoOverflow.Hidden).CapturePointer();
        if (height.HasValue)
            outer.Height(height.Value);
        else
            outer.Grow(1f);

        using (outer)
        {
            var state = ui.UseState(default(ScrollDragState));
            var outerRect = ui.GetLastRect(outer.Id);

            // Inner clipped viewport holding actual content
            EgoId contentId;
            using (var vp = ui.Column("__vp").Grow(1f).HeightPct(100f).Pad(padding).Overflow(EgoOverflow.Scroll))
            {
                contentId = vp.Id;
                ref var vpNode = ref ui.Arena.Get(vp.NodeIndex);
                vpNode.Flags |= UiNodeFlags.ClipChildren | UiNodeFlags.ConsumesWheel;

                var prevVpRect = ui.GetLastRect(contentId);
                var prevContent = ui.GetLastContentSize(contentId);
                var viewH = MathF.Max(1f, prevVpRect.Height - padding * 2f);
                var maxScroll = prevVpRect.IsEmpty ? 0f : MathF.Max(0f, prevContent.Y - viewH);

                if (ui.TryConsumePendingScrollDelta(contentId, out var focusScroll))
                {
                    state.Ref.ScrollY = Math.Clamp(state.Ref.ScrollY + focusScroll.Y, 0f, maxScroll);
                }

                if (ui.TryConsumeScrollWheel(outerRect, out var wheel))
                {
                    var next = Math.Clamp(state.Ref.ScrollY - wheel.Y * wheelStep, 0f, maxScroll);
                    if (MathF.Abs(next - state.Ref.ScrollY) > 0.01f)
                    {
                        state.Ref.ScrollY = next;
                        ui.RequestDirty();
                    }
                }
                else if (state.Ref.ScrollY > maxScroll)
                {
                    state.Ref.ScrollY = maxScroll;
                }

                vpNode.ScrollOffset = new EgoVec2(0f, state.Ref.ScrollY);
                renderContent(ui);

                if (showScrollShadow && maxScroll > 1f)
                    EgoScrollShadow.RenderVertical(ui, state.Ref.ScrollY, maxScroll, fadeColor: shadowFadeColor);
            }

            var finalVpRect = ui.GetLastRect(contentId);
            var finalContent = ui.GetLastContentSize(contentId);
            var finalViewH = MathF.Max(1f, finalVpRect.Height - padding * 2f);
            var finalMaxScroll = finalVpRect.IsEmpty ? 0f : MathF.Max(0f, finalContent.Y - finalViewH);

            if (showScrollbar && finalMaxScroll > 1f && finalVpRect.Height > 16f)
            {
                var trackH = finalVpRect.Height;
                var visibleFrac = Math.Clamp(finalViewH / MathF.Max(1f, finalContent.Y), 0.08f, 1f);
                var thumbH = MathF.Max(24f, trackH * visibleFrac);
                var travel = MathF.Max(1f, trackH - thumbH);
                var thumbY = (state.Ref.ScrollY / finalMaxScroll) * travel;

                var t = ui.Theme;
                using var track = ui.Div("__sb_track")
                    .Width(10f)
                    .HeightPct(100f)
                    .Pad(2f, 2f)
                    .Bg(t.GetColor("--surface-secondary", EgoColor.FromRgba(255, 255, 255, 14)))
                    .Interactive();
                var trackRes = track.Result();

                using var thumb = ui.Div("__sb_thumb")
                    .Position(EgoPosition.Absolute)
                    .Inset(thumbY, 2f)
                    .Size(6f, thumbH)
                    .Radius(3f)
                    .Bg(state.Ref.DraggingThumb
                        ? t.GetColor("--accent", EgoColor.FromHex("#3B82F6"))
                        : t.GetColor("--border-hover", EgoColor.FromHex("#5372A6")))
                    .HoverBg(t.GetColor("--accent-hover", EgoColor.FromHex("#60A5FA")))
                    .Interactive();
                var thumbRes = thumb.Result();

                if (thumbRes.Hovered && ui.Input.PointerPressed)
                {
                    state.Ref.DraggingThumb = true;
                    state.Ref.DragStartPointerY = ui.Input.PointerPos.Y;
                    state.Ref.DragStartScrollY = state.Ref.ScrollY;
                }
                else if (trackRes.Hovered && !thumbRes.Hovered && ui.Input.PointerPressed)
                {
                    var clickFrac = Math.Clamp((ui.Input.PointerPos.Y - trackRes.PrevRect.Y - thumbH * 0.5f) / travel, 0f, 1f);
                    state.Ref.ScrollY = clickFrac * finalMaxScroll;
                    state.Ref.DraggingThumb = true;
                    state.Ref.DragStartPointerY = ui.Input.PointerPos.Y;
                    state.Ref.DragStartScrollY = state.Ref.ScrollY;
                    ui.RequestDirty();
                }

                if (state.Ref.DraggingThumb)
                {
                    if (!ui.Input.PointerDown)
                    {
                        state.Ref.DraggingThumb = false;
                    }
                    else
                    {
                        var dy = ui.Input.PointerPos.Y - state.Ref.DragStartPointerY;
                        state.Ref.ScrollY = Math.Clamp(state.Ref.DragStartScrollY + (dy / travel) * finalMaxScroll, 0f, finalMaxScroll);
                        ui.RequestDirty();
                    }
                }
            }

            return new EgoScrollViewMetrics(state.Ref.ScrollY, finalMaxScroll, finalContent.Y, finalViewH);
        }
    }
}

public readonly record struct EgoVirtualGridRange(int FirstVisibleIndex, int VisibleCount, int Columns, float TotalContentHeight, float ScrollY);

/// <summary>
/// O(1) virtualized multi-column grid for large card catalogs, inventories, and icon pickers.
/// Materializes only visible rows + overscan and includes built-in ScrollShadow + wheel isolation.
/// </summary>
public static class EgoVirtualGrid
{
    public static EgoVirtualGridRange Render<TState>(
        EgoUi ui,
        ReadOnlySpan<char> id,
        int totalItemCount,
        float itemWidth,
        float itemHeight,
        float viewportHeight,
        in TState state,
        Action<EgoUi, int, TState> renderItem,
        float gap = 8f,
        int fixedColumns = 0,
        int overscanRows = 1,
        bool showScrollShadow = true)
    {
        itemWidth = MathF.Max(16f, itemWidth);
        itemHeight = MathF.Max(16f, itemHeight);
        totalItemCount = Math.Max(0, totalItemCount);

        using var scope = ui.Div(id).Column().Height(viewportHeight).Overflow(EgoOverflow.Hidden).CapturePointer();
        var prevRect = ui.GetLastRect(scope.Id);
        var availW = prevRect.Width > 1f ? prevRect.Width : (itemWidth * Math.Max(1, fixedColumns > 0 ? fixedColumns : 4));
        var effH = prevRect.Height > 1f ? prevRect.Height : viewportHeight;

        var cols = fixedColumns > 0
            ? Math.Clamp(fixedColumns, 1, 24)
            : Math.Clamp((int)MathF.Floor((availW + gap) / (itemWidth + gap)), 1, 24);
        var rowCount = totalItemCount == 0 ? 0 : (totalItemCount + cols - 1) / cols;
        var rowStride = itemHeight + gap;
        var totalHeight = rowCount > 0 ? (rowCount * rowStride - gap) : 0f;
        var maxScroll = MathF.Max(0f, totalHeight - effH);

        var scrollState = ui.UseState(0f);
        if (ui.TryConsumeScrollWheel(prevRect, out var wheel))
            scrollState.Value = Math.Clamp(scrollState.Value - wheel.Y * Math.Clamp(rowStride * 0.55f, 38f, 64f), 0f, maxScroll);
        else if (scrollState.Value > maxScroll)
            scrollState.Value = maxScroll;

        var scrollY = scrollState.Value;
        var firstRow = rowCount == 0 ? 0 : Math.Clamp((int)MathF.Floor(scrollY / rowStride) - overscanRows, 0, rowCount - 1);
        var visibleRows = (int)MathF.Ceiling(effH / rowStride) + overscanRows * 2 + 1;
        var endRow = Math.Min(rowCount, firstRow + visibleRows);

        var topOffset = firstRow * rowStride - scrollY;
        if (topOffset > 0f)
        {
            using (ui.Div("__vg_top").Height(topOffset)) { }
        }
        else if (topOffset < 0f)
        {
            ui.Arena.Get(scope.NodeIndex).ScrollOffset = new EgoVec2(0f, -topOffset);
        }

        var firstIndex = firstRow * cols;
        var renderedCount = 0;

        for (var r = firstRow; r < endRow; r++)
        {
            using (ui.Key(r))
            using (ui.Row("__vgr").Height(itemHeight).Gap(gap).Margin(0f, 0f))
            {
                if (r < endRow - 1)
                    ui.Arena.Get(ui.Arena.Count - 1).Style.Margin = new EgoEdges(0f, 0f, gap, 0f);

                for (var c = 0; c < cols; c++)
                {
                    var itemIdx = r * cols + c;
                    if (itemIdx >= totalItemCount) break;
                    using (ui.Key(itemIdx))
                    using (ui.Div("__vgc").Size(itemWidth, itemHeight))
                    {
                        renderItem(ui, itemIdx, state);
                    }
                    renderedCount++;
                }
            }
        }

        if (showScrollShadow && maxScroll > 1f)
            EgoScrollShadow.RenderVertical(ui, scrollY, maxScroll);

        return new EgoVirtualGridRange(firstIndex, renderedCount, cols, totalHeight, scrollY);
    }
}

public readonly record struct EgoListBoxItem(
    string Label,
    string? Description = null,
    string? SectionHeader = null,
    ulong IconTexId = 0UL,
    string? Shortcut = null,
    bool Disabled = false,
    bool Danger = false);

/// <summary>
/// HeroUI ListBox collection primitive with sections, descriptions, keyboard Up/Down/Home/End/Enter navigation,
/// and single or multi selection. Shared foundation for Select, DropdownMenu, and ComboBox.
/// </summary>
public static class EgoListBox
{
    public static bool RenderSingle(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoListBoxItem> items,
        ref int selectedIndex,
        out int activatedIndex,
        float maxHeight = 260f,
        bool enableKeyboardNav = true)
    {
        activatedIndex = -1;
        var changed = false;
        var t = ui.Theme;

        using var box = ui.Column(id)
            .Gap(2f)
            .Pad(4f)
            .MaxHeight(maxHeight)
            .Bg(t.GetColor("--overlay", EgoColor.FromHex("#1A2438")))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(t.GetNumber("--radius-md", 10f))
            .Overflow(EgoOverflow.Scroll)
            .CapturePointer();

        if (enableKeyboardNav && items.Length > 0)
        {
            if (ui.ConsumeKey(EgoKey.Down))
            {
                selectedIndex = FindNextEnabled(items, selectedIndex, +1);
                changed = true;
                ui.RequestDirty();
            }
            else if (ui.ConsumeKey(EgoKey.Up))
            {
                selectedIndex = FindNextEnabled(items, selectedIndex, -1);
                changed = true;
                ui.RequestDirty();
            }
            else if (ui.ConsumeKey(EgoKey.Home))
            {
                selectedIndex = FindNextEnabled(items, -1, +1);
                changed = true;
                ui.RequestDirty();
            }
            else if (ui.ConsumeKey(EgoKey.End))
            {
                selectedIndex = FindNextEnabled(items, items.Length, -1);
                changed = true;
                ui.RequestDirty();
            }
            else if (ui.ConsumeKey(EgoKey.Enter) && selectedIndex >= 0 && selectedIndex < items.Length && !items[selectedIndex].Disabled)
            {
                activatedIndex = selectedIndex;
                ui.RequestDirty();
            }
        }

        string? lastSection = null;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var accentSoft = t.GetColor("--accent-soft", EgoColor.FromRgba(59, 130, 246, 42));
        var dangerCol = t.GetColor("--danger", EgoColor.FromHex("#EF4444"));
        var fgDefault = t.GetColor("--overlay-foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));

        for (var i = 0; i < items.Length; i++)
        {
            ref readonly var item = ref items[i];
            if (!string.IsNullOrEmpty(item.SectionHeader) && item.SectionHeader != lastSection)
            {
                if (lastSection is not null)
                    EgoSeparator.Horizontal(ui, marginVertical: 2f);
                lastSection = item.SectionHeader;
                ui.Label("__sec", item.SectionHeader).FontSize(11f).Bold().Color(muted).Pad(4f, 8f);
            }

            var isSel = i == selectedIndex;
            using (ui.Key(i))
            {
                using var row = ui.Row("__opt")
                    .WidthPct(100f)
                    .Gap(8f)
                    .Pad(6f, 10f)
                    .Align(EgoAlign.Center)
                    .Radius(t.GetNumber("--radius-sm", 6f))
                    .Bg(isSel ? accentSoft : EgoColor.Transparent)
                    .HoverBg(isSel ? accentSoft : t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
                    .Selected(isSel)
                    .Interactive()
                    .Disabled(item.Disabled);

                var textCol = item.Danger ? dangerCol : (isSel ? accent : fgDefault);
                if (item.IconTexId != 0UL)
                    ui.Image("__ico", item.IconTexId).Size(15f, 15f).Tint(textCol);

                using (ui.Column("__txt").Grow(1f).Gap(1f))
                {
                    ui.Label("__lbl", item.Label).FontSize(13.5f).Bold(isSel).Color(textCol).NoWrap();
                    if (!string.IsNullOrEmpty(item.Description))
                        ui.Label("__dsc", item.Description).FontSize(11.5f).Color(muted);
                }

                if (!string.IsNullOrEmpty(item.Shortcut))
                    EgoKbd.Key(ui, "__kbd", item.Shortcut, EgoSize.Xs);

                if (isSel)
                    ui.Label("__chk", "✓").FontSize(12f).Bold().Color(accent);

                if (row.Clicked() && !item.Disabled)
                {
                    if (selectedIndex != i)
                    {
                        selectedIndex = i;
                        changed = true;
                    }
                    activatedIndex = i;
                    ui.RequestDirty();
                }
            }
        }

        return changed;
    }

    private static int FindNextEnabled(ReadOnlySpan<EgoListBoxItem> items, int start, int dir)
    {
        if (items.Length == 0) return -1;
        var cur = start;
        for (var step = 0; step < items.Length; step++)
        {
            cur += dir;
            if (cur < 0) cur = items.Length - 1;
            else if (cur >= items.Length) cur = 0;
            if (!items[cur].Disabled)
                return cur;
        }
        return start;
    }
}
