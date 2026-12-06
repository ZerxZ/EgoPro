using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// HeroUI modular Color primitives: ColorSwatch, ColorSwatchPicker, ColorSlider (H/S/V/A), and ColorPicker.
/// </summary>
public static class EgoColorWidgets
{
    public static readonly EgoColor[] DefaultSwatches =
    [
        EgoColor.FromHex("#3B82F6"), EgoColor.FromHex("#38BDF8"), EgoColor.FromHex("#06B6D4"), EgoColor.FromHex("#10B981"),
        EgoColor.FromHex("#A3E635"), EgoColor.FromHex("#F59E0B"), EgoColor.FromHex("#F97316"), EgoColor.FromHex("#EF4444"),
        EgoColor.FromHex("#EC4899"), EgoColor.FromHex("#8B5CF6"), EgoColor.FromHex("#F8FAFC"), EgoColor.FromHex("#334155"),
    ];

    public static bool Swatch(EgoUi ui, ReadOnlySpan<char> id, EgoColor color, bool selected = false, float sizePx = 24f)
    {
        var t = ui.Theme;
        using var box = ui.Div(id)
            .Size(sizePx, sizePx)
            .Radius(t.GetNumber("--radius-xs", 4f))
            .Bg(color)
            .Border(selected ? 2.5f : 1f, selected ? t.GetColor("--focus-ring", EgoColor.White) : t.GetColor("--border", EgoColor.FromHex("#314263")))
            .HoverBorder(EgoColor.White)
            .Selected(selected)
            .Interactive();
        return box.Clicked();
    }

    public static bool SwatchPicker(EgoUi ui, ReadOnlySpan<char> id, ref EgoColor value, ReadOnlySpan<EgoColor> palette = default, float swatchSize = 24f)
    {
        var colors = palette.IsEmpty ? DefaultSwatches : palette;
        var changed = false;
        using (ui.Row(id).Wrap().Gap(6f))
        {
            for (var i = 0; i < colors.Length; i++)
            {
                using (ui.Key(i))
                {
                    if (Swatch(ui, "__sw", colors[i], colors[i] == value, swatchSize))
                    {
                        value = colors[i];
                        changed = true;
                        ui.RequestDirty();
                    }
                }
            }
        }
        return changed;
    }

    public static bool ChannelSlider(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        ref float normalized01,
        EgoColor startColor,
        EgoColor endColor)
    {
        var changed = false;
        normalized01 = Math.Clamp(normalized01, 0f, 1f);
        var t = ui.Theme;

        using (ui.Column(id).WidthPct(100f).Gap(3f))
        {
            using (ui.Row("__hdr").WidthPct(100f).Justify(EgoJustify.SpaceBetween))
            {
                ui.Label("__lbl", label).FontSize(11.5f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
                Span<char> buf = stackalloc char[8];
                ((int)MathF.Round(normalized01 * 100f)).TryFormat(buf, out var n);
                buf[n++] = '%';
                ui.Label("__pct", buf[..n]).FontSize(11.5f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
            }

            using var track = ui.Div("__bar")
                .WidthPct(100f)
                .Height(14f)
                .Radius(7f)
                .BgGradient(startColor, endColor, 0f)
                .Border(1f, t.GetColor("--border", EgoColor.FromHex("#314263")))
                .Interactive();

            var prev = ui.GetLastRect(track.Id);
            if (!prev.IsEmpty && ui.ActiveId == track.Id && ui.Input.PointerDown)
            {
                var next = Math.Clamp((ui.Input.PointerPos.X - prev.X) / MathF.Max(1f, prev.Width), 0f, 1f);
                if (MathF.Abs(next - normalized01) > 0.001f)
                {
                    normalized01 = next;
                    changed = true;
                    ui.RequestDirty();
                }
            }

            var w = prev.Width > 1f ? prev.Width : 180f;
            var knobX = Math.Clamp(normalized01 * w - 7f, 0f, MathF.Max(0f, w - 14f));
            using (ui.Div("__knob")
                .Position(EgoPosition.Absolute)
                .Inset(0f, knobX)
                .Size(14f, 14f)
                .Radius(7f)
                .Bg(EgoColor.White)
                .Border(2f, EgoColor.Black))
            { }
        }

        return changed;
    }

    public static bool Picker(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref EgoColor color,
        bool showAlpha = true,
        ReadOnlySpan<EgoColor> swatches = default)
    {
        var changed = false;
        RgbToHsv(color, out var h, out var s, out var v);
        var a = color.Af;

        using (EgoSurface.Begin(ui, id, EgoSurfaceVariant.Secondary, 10f))
        {
            using (ui.Row("__top").WidthPct(100f).Gap(8f).Align(EgoAlign.Center))
            {
                Swatch(ui, "__cur", color, selected: false, sizePx: 28f);
                Span<char> hex = stackalloc char[10];
                FormatHex(color, showAlpha, hex, out var hexLen);
                ui.Label("__hex", hex[..hexLen]).FontSize(13f).Bold().Color(ui.Theme.GetColor("--foreground", EgoColor.White));
            }

            if (SwatchPicker(ui, "__swatches", ref color, swatches))
            {
                RgbToHsv(color, out h, out s, out v);
                a = color.Af;
                changed = true;
            }

            var hueNorm = h / 360f;
            if (ChannelSlider(ui, "__h", "Hue", ref hueNorm, EgoColor.FromHex("#EF4444"), EgoColor.FromHex("#3B82F6")))
            {
                h = hueNorm * 360f;
                changed = true;
            }
            var pureHue = HsvToRgb(h, 1f, 1f, 1f);
            if (ChannelSlider(ui, "__s", "Saturation", ref s, EgoColor.White, pureHue))
                changed = true;
            if (ChannelSlider(ui, "__v", "Value", ref v, EgoColor.Black, pureHue))
                changed = true;
            if (showAlpha && ChannelSlider(ui, "__a", "Alpha", ref a, pureHue.WithAlpha(0f), pureHue))
                changed = true;

            if (changed)
                color = HsvToRgb(h, s, v, a);
        }

        return changed;
    }

    public static void RgbToHsv(EgoColor c, out float h, out float s, out float v)
    {
        var r = c.Rf; var g = c.Gf; var b = c.Bf;
        var max = MathF.Max(r, MathF.Max(g, b));
        var min = MathF.Min(r, MathF.Min(g, b));
        var d = max - min;
        v = max;
        s = max > 0.0001f ? d / max : 0f;
        if (d <= 0.0001f) { h = 0f; return; }
        if (max == r) h = 60f * (((g - b) / d) % 6f);
        else if (max == g) h = 60f * (((b - r) / d) + 2f);
        else h = 60f * (((r - g) / d) + 4f);
        if (h < 0f) h += 360f;
    }

    public static EgoColor HsvToRgb(float h, float s, float v, float a = 1f)
    {
        h = ((h % 360f) + 360f) % 360f;
        var c = v * s;
        var x = c * (1f - MathF.Abs((h / 60f) % 2f - 1f));
        var m = v - c;
        float r, g, b;
        if (h < 60f) { r = c; g = x; b = 0f; }
        else if (h < 120f) { r = x; g = c; b = 0f; }
        else if (h < 180f) { r = 0f; g = c; b = x; }
        else if (h < 240f) { r = 0f; g = x; b = c; }
        else if (h < 300f) { r = x; g = 0f; b = c; }
        else { r = c; g = 0f; b = x; }
        return EgoColor.FromFloats(r + m, g + m, b + m, a);
    }

    private static void FormatHex(EgoColor c, bool includeAlpha, Span<char> dest, out int len)
    {
        const string Hex = "0123456789ABCDEF";
        len = 0;
        dest[len++] = '#';
        dest[len++] = Hex[c.R >> 4]; dest[len++] = Hex[c.R & 0xF];
        dest[len++] = Hex[c.G >> 4]; dest[len++] = Hex[c.G & 0xF];
        dest[len++] = Hex[c.B >> 4]; dest[len++] = Hex[c.B & 0xF];
        if (includeAlpha)
        {
            dest[len++] = Hex[c.A >> 4]; dest[len++] = Hex[c.A & 0xF];
        }
    }
}
