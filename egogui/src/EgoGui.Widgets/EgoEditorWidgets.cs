using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Modern Studio / RPG Maker / WebGAL-inspired Editor Widgets for EgoGui:
/// <see cref="EgoSegmentedControl"/>, <see cref="EgoNumericStepper"/>, <see cref="EgoPropertyCard"/>,
/// <see cref="EgoKeyValueTable"/>, and <see cref="EgoCodeViewer"/>.
/// </summary>
public static class EgoSegmentedControl
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<string> labels,
        ref int selectedIndex,
        float height = 32f,
        EgoColor? accentOverride = null)
    {
        var changed = false;
        var t = ui.Theme;
        var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
        var bg = t.GetColor("--surface-secondary", EgoColor.FromHex("#121A2B"));
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var fg = t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

        using (var track = ui.Row(id).Height(height).Pad(3f).Gap(3f).Align(EgoAlign.Center)
            .Bg(bg).Border(1.1f, border).Radius(7f))
        {
            var trackRect = ui.GetLastRect(track.Id);
            var targetX = 3f;
            var targetW = 0f;
            var hasActiveRect = false;

            if (!trackRect.IsEmpty && selectedIndex >= 0 && selectedIndex < labels.Length)
            {
                var activeSegId = track.Id.Combine(selectedIndex).Combine("__seg");
                var activeRect = ui.GetLastRect(activeSegId);
                if (!activeRect.IsEmpty)
                {
                    targetX = activeRect.X - trackRect.X;
                    targetW = activeRect.Width;
                    hasActiveRect = true;
                }
            }

            var pillX = ui.UseTween(targetX, 0.20f, EgoEase.OutCubic);
            var pillW = ui.UseTween(targetW, 0.20f, EgoEase.OutCubic);
            if (hasActiveRect && pillW > 4f)
            {
                using (ui.Div("__pill")
                    .Position(EgoPosition.Absolute)
                    .Inset(3f, pillX)
                    .Size(pillW, height - 6f)
                    .Bg(accent.WithAlpha(0.22f))
                    .Border(1.1f, accent)
                    .Radius(5f))
                { }
            }

            for (var i = 0; i < labels.Length; i++)
            {
                var active = i == selectedIndex;
                using (ui.Key(i))
                using (var item = ui.Row("__seg")
                    .Height(height - 6f)
                    .Pad(0f, 11f)
                    .Justify(EgoJustify.Center)
                    .Align(EgoAlign.Center)
                    .Bg(!hasActiveRect && active ? accent.WithAlpha(0.22f) : EgoColor.Transparent)
                    .HoverBg(active ? EgoColor.Transparent : t.GetColor("--surface-tertiary", EgoColor.FromHex("#1E2C44")).WithAlpha(0.65f))
                    .Border(!hasActiveRect && active ? 1.1f : 0f, !hasActiveRect && active ? accent : EgoColor.Transparent)
                    .Radius(5f)
                    .Transition(0.14f, EgoEase.OutCubic)
                    .Interactive())
                {
                    ui.Label("__l", labels[i]).FontSize(12.2f).Bold(active).Color(active ? accent : muted).NoWrap();
                    if (item.Clicked() && i != selectedIndex)
                    {
                        selectedIndex = i;
                        changed = true;
                        ui.RequestDirty();
                    }
                }
            }
        }

        return changed;
    }
}

/// <summary>
/// Compact RPG Maker / Blender numeric spinbox with <c>−</c>/<c>+</c> buttons, drag-scrub value box, and unit formatting.
/// </summary>
public static class EgoNumericStepper
{
    private struct ScrubState
    {
        public bool Dragging;
        public float StartX;
        public int StartValue;
    }

    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        ref int value,
        int min,
        int max,
        int step = 1,
        int fastStep = 10,
        float width = 220f,
        string? suffix = null,
        EgoColor? accentOverride = null)
    {
        var changed = false;
        var t = ui.Theme;
        var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var btnBg = t.GetColor("--surface-tertiary", EgoColor.FromHex("#1B263B"));
        var fieldBg = t.GetColor("--field", EgoColor.FromHex("#0E1523"));
        var fg = t.GetColor("--foreground", EgoColor.White);

        using (ui.Column(id).Width(width).Gap(3f))
        {
            var scrub = ui.UseState(new ScrubState());

            if (!label.IsEmpty)
                ui.Label("__lbl", label).FontSize(11.6f).Bold().Color(t.GetColor("--muted", EgoColor.FromHex("#94A3B8"))).NoWrap();

            using (ui.Row("__box").Width(width).Height(30f).Gap(3f).Align(EgoAlign.Center))
            {
                if (StepBtn(ui, "__dn", "−", btnBg, border, fg, value > min))
                {
                    var delta = ui.Input.Modifiers.HasFlag(EgoKeyModifiers.Shift) ? fastStep : step;
                    value = Math.Clamp(value - delta, min, max);
                    changed = true;
                }

                var valHovered = false;
                EgoId valBoxId;
                using (var valBox = ui.Row("__val")
                    .Grow(1f)
                    .Height(30f)
                    .Justify(EgoJustify.Center)
                    .Align(EgoAlign.Center)
                    .Bg(fieldBg)
                    .Border(1.1f, scrub.Ref.Dragging ? accent : border)
                    .Radius(4f)
                    .Interactive())
                {
                    var text = string.IsNullOrEmpty(suffix) ? value.ToString() : $"{value} {suffix}";
                    ui.Label("__vt", text).FontSize(12.4f).Bold().Color(accent).NoWrap();
                    valHovered = valBox.Result().Hovered;
                    valBoxId = valBox.Id;
                }

                // Horizontal drag-scrubbing (Blender / Godot Inspector ergonomics, plus instant touch-press support!)
                var valRect = ui.GetLastRect(valBoxId);
                if (ui.Input.PointerPressed && (valHovered || (!valRect.IsEmpty && valRect.Contains(ui.Input.PointerPos))))
                {
                    scrub.Ref.Dragging = true;
                    scrub.Ref.StartX = ui.Input.PointerPos.X;
                    scrub.Ref.StartValue = value;
                }
                if (scrub.Ref.Dragging)
                {
                    if (ui.Input.PointerDown)
                    {
                        var dx = ui.Input.PointerPos.X - scrub.Ref.StartX;
                        var stepsMoved = (int)MathF.Truncate(dx / 6f);
                        var stride = ui.Input.Modifiers.HasFlag(EgoKeyModifiers.Shift) ? fastStep : step;
                        var next = Math.Clamp(scrub.Ref.StartValue + stepsMoved * stride, min, max);
                        if (next != value)
                        {
                            value = next;
                            changed = true;
                        }
                    }
                    else
                    {
                        scrub.Ref.Dragging = false;
                    }
                }

                if (StepBtn(ui, "__up", "+", btnBg, border, fg, value < max))
                {
                    var delta = ui.Input.Modifiers.HasFlag(EgoKeyModifiers.Shift) ? fastStep : step;
                    value = Math.Clamp(value + delta, min, max);
                    changed = true;
                }
            }
        }

        if (changed)
            ui.RequestDirty();
        return changed;
    }

    private static bool StepBtn(EgoUi ui, ReadOnlySpan<char> id, ReadOnlySpan<char> glyph, EgoColor bg, EgoColor border, EgoColor fg, bool enabled)
    {
        using var btn = ui.Row(id).Size(28f, 30f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
            .Bg(bg).Border(1f, border).Radius(4f).Interactive().Disabled(!enabled);
        ui.Label("__g", glyph).FontSize(14f).Bold().Color(fg);
        return enabled && btn.Clicked();
    }
}

/// <summary>
/// RPG Maker / WebGAL Terre titled section card with accent header bar and optional subtitle.
/// </summary>
public static class EgoPropertyCard
{
    public static EgoNodeScope Begin(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> title,
        float width,
        EgoColor? accentOverride = null,
        ReadOnlySpan<char> subtitle = default,
        float gap = 9f)
    {
        var t = ui.Theme;
        var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
        var bg = t.GetColor("--surface-secondary", EgoColor.FromHex("#141E30"));
        var border = t.GetColor("--border", EgoColor.FromHex("#2E3E5C"));
        var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));

        var scope = ui.Column(id)
            .Width(width)
            .Shrink(0f)
            .Pad(12f, 14f)
            .Gap(gap)
            .Bg(bg)
            .Border(1.2f, border)
            .Radius(7f);

        using (ui.Row("__chdr").Width(MathF.Max(60f, width - 28f)).Gap(8f).Align(EgoAlign.Center))
        {
            using (ui.Div("__cbar").Size(4f, 16f).Bg(accent).Radius(2f)) { }
            ui.Label("__cttl", title).FontSize(13.8f).Bold().Color(accent).NoWrap();
            if (!subtitle.IsEmpty)
                ui.Label("__csub", subtitle).FontSize(11.4f).Color(muted).Ellipsis().MaxLines(1);
        }

        using (ui.Div("__csep").Width(MathF.Max(60f, width - 28f)).Height(1f).Bg(border.WithAlpha(0.65f))) { }

        return scope;
    }
}

/// <summary>
/// RPG Maker MV/MZ-style zebra-striped two-column Trait / Property summary table (Type | Content).
/// </summary>
public static class EgoKeyValueTable
{
    public readonly record struct RowItem(string Category, string Value, EgoColor? Accent = null);

    public static int Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> col1Header,
        ReadOnlySpan<char> col2Header,
        ReadOnlySpan<RowItem> rows,
        float width,
        float maxBodyHeight = 220f,
        int minVisibleRows = 6)
    {
        var clickedIdx = -1;
        var t = ui.Theme;
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var hdrBg = t.GetColor("--surface-tertiary", EgoColor.FromHex("#1B2840"));
        var evenBg = t.GetColor("--surface", EgoColor.FromHex("#101726"));
        var oddBg = t.GetColor("--surface-secondary", EgoColor.FromHex("#152034"));
        var fg = t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#94A3B8"));
        var col1W = MathF.Max(82f, width * 0.36f);

        using (ui.Column(id).Width(width).Bg(evenBg).Border(1.1f, border).Radius(5f).Overflow(EgoOverflow.Hidden))
        {
            using (ui.Row("__th").Width(width).Height(28f).Pad(0f, 8f).Gap(8f).Align(EgoAlign.Center).Bg(hdrBg))
            {
                ui.Label("__h1", col1Header).Width(col1W).FontSize(11.5f).Bold().Color(muted).NoWrap();
                ui.Label("__h2", col2Header).Grow(1f).FontSize(11.5f).Bold().Color(muted).NoWrap();
            }

            var displayRows = Math.Max(rows.Length, minVisibleRows);
            var rowH = 26f;
            var capRows = Math.Min(displayRows, Math.Max(1, (int)MathF.Floor(maxBodyHeight / rowH)));

            for (var i = 0; i < capRows; i++)
            {
                var bg = (i & 1) == 0 ? evenBg : oddBg;
                using (ui.Key(i))
                {
                    if (i < rows.Length)
                    {
                        ref readonly var item = ref rows[i];
                        using var tr = ui.Row("__tr").Width(width).Height(rowH).Pad(0f, 8f).Gap(8f).Align(EgoAlign.Center)
                            .Bg(bg).HoverBg(hdrBg).Interactive();
                        ui.Label("__c1", item.Category).Width(col1W).FontSize(11.6f).Bold()
                            .Color(item.Accent ?? EgoColor.FromHex("#5CE1FF")).Ellipsis().MaxLines(1);
                        ui.Label("__c2", item.Value).Grow(1f).FontSize(11.6f).Color(fg).Ellipsis().MaxLines(1);
                        if (tr.Clicked())
                            clickedIdx = i;
                    }
                    else
                    {
                        using (ui.Row("__te").Width(width).Height(rowH).Bg(bg)) { }
                    }
                }
            }
        }

        return clickedIdx;
    }
}

/// <summary>
/// Syntax-highlighted read-only code block with line-number gutter for <c>.erc</c>, <c>.ers</c>, TOML, and JSON inspection.
/// </summary>
public static class EgoCodeViewer
{
    public static void RenderLines(
        EgoUi ui,
        ReadOnlySpan<char> id,
        string? source,
        float width,
        int maxLines = 400)
    {
        var fg = EgoColor.FromHex("#E2E8F0");
        var lineNumCol = EgoColor.FromHex("#64748B");
        var commentCol = EgoColor.FromHex("#6B7280");
        var keywordCol = EgoColor.FromHex("#C77DFF");
        var keyCol = EgoColor.FromHex("#5CE1FF");
        var stringCol = EgoColor.FromHex("#A3E635");
        var numCol = EgoColor.FromHex("#F4C95D");

        var lines = (source ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var count = Math.Min(lines.Length, maxLines);

        using (ui.Column(id).Width(width).Gap(2f))
        {
            for (var i = 0; i < count; i++)
            {
                var line = lines[i];
                var trimmed = line.TrimStart();
                var col = fg;
                var bold = false;

                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('#'))
                {
                    col = commentCol;
                }
                else if (trimmed.StartsWith("character ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("talent ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("base ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("abilities ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("relations ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("schedule ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("marks ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("exp ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("visual ", StringComparison.Ordinal))
                {
                    col = keywordCol;
                    bold = true;
                }
                else if (trimmed.Contains('"', StringComparison.Ordinal))
                {
                    col = stringCol;
                }
                else if (trimmed.Contains(':', StringComparison.Ordinal) || trimmed.Contains('=', StringComparison.Ordinal))
                {
                    col = trimmed.Any(char.IsDigit) ? numCol : keyCol;
                }

                using (ui.Key(i))
                using (ui.Row("__cl").Width(width).Gap(10f).Align(EgoAlign.Center))
                {
                    ui.Label("__ln", $"{i + 1,3}").Width(28f).FontSize(11.5f).Color(lineNumCol).NoWrap();
                    ui.Label("__tx", line.Length == 0 ? " " : line).Grow(1f).FontSize(12f).Bold(bold).Color(col);
                }
            }
        }
    }
}
