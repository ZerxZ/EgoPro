using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// HeroUI v3 layered elevation container (<c>Default / Secondary / Tertiary / Transparent</c>).
/// Reads semantic <c>--surface*</c> and <c>--border</c> tokens from <see cref="EgoUi.Theme"/>.
/// </summary>
public static class EgoSurface
{
    public static EgoNodeScope Begin(
        EgoUi ui,
        ReadOnlySpan<char> id,
        EgoSurfaceVariant variant = EgoSurfaceVariant.Default,
        float padding = 12f,
        float? radius = null,
        bool bordered = true)
    {
        var t = ui.Theme;
        var bg = t.ResolveSurfaceColor(variant);
        var rad = radius ?? t.GetNumber("--radius-md", 10f);
        var scope = ui.Column(id).Pad(padding).Radius(rad);
        if (bg.A > 0)
            scope.Bg(bg);
        if (bordered && variant != EgoSurfaceVariant.Transparent)
            scope.Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")));
        return scope;
    }
}

/// <summary>
/// HeroUI v3 Compound Card anatomy: <c>Begin / Header / Title / Description / Content / Footer</c>.
/// All sub-components return zero-GC stack scopes or leaf handles.
/// </summary>
public static class EgoCard
{
    public static EgoNodeScope Begin(
        EgoUi ui,
        ReadOnlySpan<char> id,
        EgoSurfaceVariant variant = EgoSurfaceVariant.Default,
        float gap = 10f,
        float padding = 16f,
        bool elevated = true)
    {
        var t = ui.Theme;
        var scope = EgoSurface.Begin(ui, id, variant, padding, t.GetNumber("--radius-lg", 14f), bordered: true)
            .Gap(gap);
        if (elevated && variant != EgoSurfaceVariant.Transparent)
            scope.Shadow(0f, 6f, 18f, EgoColor.FromRgba(0, 0, 0, 92));
        return scope;
    }

    public static EgoNodeScope Header(EgoUi ui, ReadOnlySpan<char> id = default, float gap = 4f) =>
        ui.Column(id.IsEmpty ? "__card_hdr" : id).Gap(gap);

    public static EgoLeafHandle Title(EgoUi ui, ReadOnlySpan<char> text, ReadOnlySpan<char> id = default, float fontSize = 16f) =>
        ui.Label(id.IsEmpty ? "__card_title" : id, text)
            .FontSize(fontSize)
            .Bold()
            .Color(ui.Theme.GetColor("--surface-foreground", ui.Theme.GetColor("--foreground", EgoColor.White)));

    public static EgoLeafHandle Description(EgoUi ui, ReadOnlySpan<char> text, ReadOnlySpan<char> id = default, float fontSize = 13f) =>
        ui.Label(id.IsEmpty ? "__card_desc" : id, text)
            .FontSize(fontSize)
            .Color(ui.Theme.GetColor("--muted", ui.Theme.GetColor("--text-muted", EgoColor.FromHex("#92A4C4"))));

    public static EgoNodeScope Content(EgoUi ui, ReadOnlySpan<char> id = default, float gap = 8f) =>
        ui.Column(id.IsEmpty ? "__card_body" : id).Gap(gap).Grow(1f);

    public static EgoNodeScope Footer(EgoUi ui, ReadOnlySpan<char> id = default, float gap = 8f, EgoJustify justify = EgoJustify.End) =>
        ui.Row(id.IsEmpty ? "__card_ftr" : id).Gap(gap).Justify(justify).Align(EgoAlign.Center);
}

/// <summary>
/// Semantic horizontal/vertical divider with optional centered label.
/// </summary>
public static class EgoSeparator
{
    public static void Horizontal(EgoUi ui, ReadOnlySpan<char> id = default, float thickness = 1f, float marginVertical = 4f, EgoColor? color = null)
    {
        var col = color ?? ui.Theme.GetColor("--separator", EgoColor.FromRgba(148, 163, 184, 52));
        using (ui.Div(id.IsEmpty ? "__sep_h" : id)
            .Height(thickness)
            .WidthPct(100f)
            .Margin(marginVertical, 0f)
            .Bg(col))
        { }
    }

    public static void Vertical(EgoUi ui, ReadOnlySpan<char> id = default, float height = 18f, float thickness = 1f, float marginHorizontal = 4f, EgoColor? color = null)
    {
        var col = color ?? ui.Theme.GetColor("--separator", EgoColor.FromRgba(148, 163, 184, 52));
        using (ui.Div(id.IsEmpty ? "__sep_v" : id)
            .Width(thickness)
            .Height(height)
            .Margin(0f, marginHorizontal)
            .Bg(col))
        { }
    }

    public static void WithLabel(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> label, float fontSize = 12f)
    {
        var lineCol = ui.Theme.GetColor("--separator", EgoColor.FromRgba(148, 163, 184, 52));
        var mutedCol = ui.Theme.GetColor("--muted", EgoColor.FromHex("#92A4C4"));
        using (ui.Row(id).WidthPct(100f).Align(EgoAlign.Center).Gap(8f).Margin(4f, 0f))
        {
            using (ui.Div("__l").Height(1f).Grow(1f).Bg(lineCol)) { }
            ui.Label("__txt", label).FontSize(fontSize).Color(mutedCol).NoWrap();
            using (ui.Div("__r").Height(1f).Grow(1f).Bg(lineCol)) { }
        }
    }
}

/// <summary>
/// HeroUI-style cohesive toolbar container grouping buttons, toggles, and separators.
/// </summary>
public static class EgoToolbar
{
    public static EgoNodeScope Begin(
        EgoUi ui,
        ReadOnlySpan<char> id,
        bool vertical = false,
        float gap = 6f,
        float padding = 6f,
        EgoSurfaceVariant surface = EgoSurfaceVariant.Secondary)
    {
        var t = ui.Theme;
        var scope = vertical ? ui.Column(id) : ui.Row(id);
        scope.Gap(gap)
            .Pad(padding)
            .Align(EgoAlign.Center)
            .Radius(t.GetNumber("--radius-md", 10f));

        var bg = t.ResolveSurfaceColor(surface);
        if (bg.A > 0)
            scope.Bg(bg).Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")));
        return scope;
    }
}

/// <summary>
/// Interactive resizable two-pane split view (Horizontal or Vertical) with min-ratio clamping and double-click reset.
/// </summary>
public static class EgoSplitPane
{
    private struct SplitDragState
    {
        public bool Dragging;
    }

    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref float ratio,
        Action<EgoUi> renderFirst,
        Action<EgoUi> renderSecond,
        bool vertical = false,
        float minRatio = 0.15f,
        float maxRatio = 0.85f,
        float defaultRatio = 0.5f,
        float splitterThickness = 6f)
    {
        var changed = false;
        ratio = Math.Clamp(ratio, minRatio, maxRatio);

        using var root = (vertical ? ui.Column(id) : ui.Row(id)).Grow(1f).Overflow(EgoOverflow.Hidden);
        var rootRect = ui.GetLastRect(root.Id);
        var drag = ui.UseState(default(SplitDragState));

        var totalPx = vertical ? rootRect.Height : rootRect.Width;
        var firstPct = ratio * 100f;
        var secondPct = (1f - ratio) * 100f;

        if (vertical)
        {
            using (ui.Column("__pane_a").HeightPct(firstPct).WidthPct(100f).Overflow(EgoOverflow.Hidden))
                renderFirst(ui);
        }
        else
        {
            using (ui.Column("__pane_a").WidthPct(firstPct).HeightPct(100f).Overflow(EgoOverflow.Hidden))
                renderFirst(ui);
        }

        // Draggable splitter bar
        var t = ui.Theme;
        var idleCol = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var hoverCol = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));

        EgoWidgetResult splitRes;
        using (var handle = ui.Div("__splitter")
            .Bg(drag.Ref.Dragging ? hoverCol : idleCol)
            .HoverBg(hoverCol)
            .Interactive())
        {
            if (vertical)
                handle.Height(splitterThickness).WidthPct(100f);
            else
                handle.Width(splitterThickness).HeightPct(100f);
            splitRes = handle.Result();
        }

        if (splitRes.Hovered && ui.Input.DoubleClicked)
        {
            ratio = Math.Clamp(defaultRatio, minRatio, maxRatio);
            changed = true;
            ui.RequestDirty();
        }
        else if (splitRes.Hovered && ui.Input.PointerPressed)
        {
            drag.Ref.Dragging = true;
        }

        if (drag.Ref.Dragging)
        {
            if (!ui.Input.PointerDown)
            {
                drag.Ref.Dragging = false;
            }
            else if (totalPx > splitterThickness + 1f)
            {
                var rel = vertical
                    ? (ui.Input.PointerPos.Y - rootRect.Y) / totalPx
                    : (ui.Input.PointerPos.X - rootRect.X) / totalPx;
                var next = Math.Clamp(rel, minRatio, maxRatio);
                if (MathF.Abs(next - ratio) > 0.0005f)
                {
                    ratio = next;
                    changed = true;
                    ui.RequestDirty();
                }
            }
        }

        if (vertical)
        {
            using (ui.Column("__pane_b").HeightPct(secondPct).WidthPct(100f).Grow(1f).Overflow(EgoOverflow.Hidden))
                renderSecond(ui);
        }
        else
        {
            using (ui.Column("__pane_b").WidthPct(secondPct).HeightPct(100f).Grow(1f).Overflow(EgoOverflow.Hidden))
                renderSecond(ui);
        }

        return changed;
    }
}
