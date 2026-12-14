using System.Globalization;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Full modern Color Picker suite for EgoGui:
/// GPU-interpolated 2D Saturation-Value plane, 6-stop Rainbow Hue bar, checkerboard Alpha bar,
/// SwatchPicker, compact ColorField trigger, and Figma/Photoshop-grade StudioPicker.
/// </summary>
public static class EgoColorWidgets
{
    public static readonly EgoColor[] DefaultSwatches =
    [
        EgoColor.FromHex("#6AE0FF"), EgoColor.FromHex("#3B82F6"), EgoColor.FromHex("#06B6D4"), EgoColor.FromHex("#10B981"),
        EgoColor.FromHex("#D0FA24"), EgoColor.FromHex("#F59E0B"), EgoColor.FromHex("#F97316"), EgoColor.FromHex("#EF4444"),
        EgoColor.FromHex("#FF85B3"), EgoColor.FromHex("#C084FC"), EgoColor.FromHex("#F8FAFC"), EgoColor.FromHex("#334155"),
    ];

    private struct StudioColorState
    {
        public float Hue;
        public float Sat;
        public float Val;
        public float Alpha;
        public uint LastPackedRgba;
        public bool Initialized;
        public bool Expanded;
    }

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

    /// <summary>
    /// GPU vertex-colored 2D Saturation (X) x Value (Y) square for a fixed <paramref name="hueDeg"/>.
    /// Supports both click and continuous pointer drag.
    /// </summary>
    public static bool SvSquare(
        EgoUi ui,
        ReadOnlySpan<char> id,
        float hueDeg,
        ref float sat01,
        ref float val01,
        float width = 220f,
        float height = 148f)
    {
        sat01 = Math.Clamp(sat01, 0f, 1f);
        val01 = Math.Clamp(val01, 0f, 1f);
        var changed = false;

        using var area = ui.Div(id)
            .Size(width, height)
            .Radius(6f)
            .Border(1.2f, ui.Theme.GetColor("--border", EgoColor.FromHex("#3A4F74")))
            .Overflow(EgoOverflow.Hidden)
            .Interactive();

        var drawerBox = ui.UseManagedState<SvSquareDrawer?>(null);
        drawerBox.Value ??= new SvSquareDrawer();
        drawerBox.Value.HueDeg = hueDeg;

        ui.CustomDraw("__sv_mesh", drawerBox.Value)
            .Size(width, height);

        var rect = ui.GetLastRect(area.Id);
        if (!rect.IsEmpty && ui.Input.PointerDown &&
            (ui.ActiveId == area.Id || (ui.Input.PointerPressed && (area.Result().Hovered || rect.Contains(ui.Input.PointerPos)))))
        {
            var nextS = Math.Clamp((ui.Input.PointerPos.X - rect.X) / MathF.Max(1f, rect.Width), 0f, 1f);
            var nextV = 1f - Math.Clamp((ui.Input.PointerPos.Y - rect.Y) / MathF.Max(1f, rect.Height), 0f, 1f);
            if (MathF.Abs(nextS - sat01) > 0.001f || MathF.Abs(nextV - val01) > 0.001f)
            {
                sat01 = nextS;
                val01 = nextV;
                changed = true;
                ui.RequestDirty();
            }
        }

        // Crosshair ring indicator
        var curW = rect.Width > 1f ? rect.Width : width;
        var curH = rect.Height > 1f ? rect.Height : height;
        var cx = Math.Clamp(sat01 * curW - 7f, -2f, MathF.Max(0f, curW - 12f));
        var cy = Math.Clamp((1f - val01) * curH - 7f, -2f, MathF.Max(0f, curH - 12f));
        var picked = HsvToRgb(hueDeg, sat01, val01, 1f);
        using (ui.Div("__sv_cur")
            .Position(EgoPosition.Absolute)
            .Inset(cy, cx)
            .Size(14f, 14f)
            .Radius(7f)
            .Bg(picked)
            .Border(2.2f, val01 > 0.55f ? EgoColor.Black : EgoColor.White))
        { }

        return changed;
    }

    /// <summary>
    /// True 6-stop GPU rainbow Hue strip (0..360 deg) with interactive drag thumb.
    /// </summary>
    public static bool HueBar(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref float hueDeg,
        float width = 220f,
        float height = 16f)
    {
        hueDeg = ((hueDeg % 360f) + 360f) % 360f;
        var changed = false;

        using var bar = ui.Div(id)
            .Size(width, height)
            .Radius(height * 0.5f)
            .Border(1f, ui.Theme.GetColor("--border", EgoColor.FromHex("#3A4F74")))
            .Overflow(EgoOverflow.Hidden)
            .Interactive();

        var drawerBox = ui.UseManagedState<HueBarDrawer?>(null);
        drawerBox.Value ??= new HueBarDrawer();

        ui.CustomDraw("__hue_mesh", drawerBox.Value)
            .Size(width, height);

        var rect = ui.GetLastRect(bar.Id);
        if (!rect.IsEmpty && ui.Input.PointerDown &&
            (ui.ActiveId == bar.Id || (ui.Input.PointerPressed && (bar.Result().Hovered || rect.Contains(ui.Input.PointerPos)))))
        {
            var norm = Math.Clamp((ui.Input.PointerPos.X - rect.X) / MathF.Max(1f, rect.Width), 0f, 0.9999f);
            var nextH = norm * 360f;
            if (MathF.Abs(nextH - hueDeg) > 0.1f)
            {
                hueDeg = nextH;
                changed = true;
                ui.RequestDirty();
            }
        }

        var w = rect.Width > 1f ? rect.Width : width;
        var kx = Math.Clamp((hueDeg / 360f) * w - 7f, 0f, MathF.Max(0f, w - 14f));
        using (ui.Div("__hue_knob")
            .Position(EgoPosition.Absolute)
            .Inset(MathF.Max(0f, (height - 14f) * 0.5f), kx)
            .Size(14f, 14f)
            .Radius(7f)
            .Bg(HsvToRgb(hueDeg, 1f, 1f, 1f))
            .Border(2f, EgoColor.White))
        { }

        return changed;
    }

    /// <summary>
    /// Checkerboard-backed Alpha opacity strip (0..1) with interactive drag thumb.
    /// </summary>
    public static bool AlphaBar(
        EgoUi ui,
        ReadOnlySpan<char> id,
        EgoColor baseColor,
        ref float alpha01,
        float width = 220f,
        float height = 16f)
    {
        alpha01 = Math.Clamp(alpha01, 0f, 1f);
        var changed = false;

        using var bar = ui.Div(id)
            .Size(width, height)
            .Radius(height * 0.5f)
            .Border(1f, ui.Theme.GetColor("--border", EgoColor.FromHex("#3A4F74")))
            .Overflow(EgoOverflow.Hidden)
            .Interactive();

        var drawerBox = ui.UseManagedState<AlphaBarDrawer?>(null);
        drawerBox.Value ??= new AlphaBarDrawer();
        drawerBox.Value.BaseColor = baseColor;

        ui.CustomDraw("__alpha_mesh", drawerBox.Value)
            .Size(width, height);

        var rect = ui.GetLastRect(bar.Id);
        if (!rect.IsEmpty && ui.Input.PointerDown &&
            (ui.ActiveId == bar.Id || (ui.Input.PointerPressed && (bar.Result().Hovered || rect.Contains(ui.Input.PointerPos)))))
        {
            var nextA = Math.Clamp((ui.Input.PointerPos.X - rect.X) / MathF.Max(1f, rect.Width), 0f, 1f);
            if (MathF.Abs(nextA - alpha01) > 0.002f)
            {
                alpha01 = nextA;
                changed = true;
                ui.RequestDirty();
            }
        }

        var w = rect.Width > 1f ? rect.Width : width;
        var kx = Math.Clamp(alpha01 * w - 7f, 0f, MathF.Max(0f, w - 14f));
        using (ui.Div("__alpha_knob")
            .Position(EgoPosition.Absolute)
            .Inset(MathF.Max(0f, (height - 14f) * 0.5f), kx)
            .Size(14f, 14f)
            .Radius(7f)
            .Bg(baseColor.WithAlpha(alpha01))
            .Border(2f, EgoColor.White))
        { }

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

    /// <summary>
    /// Modern Studio Color Picker (2D SV plane + 6-stop Rainbow Hue bar + optional Alpha bar + RGB readout + Swatches).
    /// Preserves Hue stably even when Saturation or Value drops to 0.
    /// </summary>
    public static bool StudioPicker(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref EgoColor color,
        float width = 260f,
        float svHeight = 144f,
        bool showAlpha = false,
        ReadOnlySpan<EgoColor> swatches = default)
    {
        var changed = false;
        var t = ui.Theme;
        var innerW = MathF.Max(140f, width - 20f);

        using (ui.Column(id)
            .Width(width)
            .Pad(10f)
            .Gap(8f)
            .Bg(t.GetColor("--surface-secondary", EgoColor.FromHex("#151F32")))
            .Border(1.2f, t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(t.GetNumber("--radius-md", 8f)))
        {
            var st = ui.UseState(new StudioColorState());
            if (!st.Ref.Initialized || st.Ref.LastPackedRgba != color.PackedRgba)
            {
                RgbToHsv(color, out var ih, out var isat, out var ival);
                // Keep prior Hue if user dragged into pure black/white
                if (isat > 0.002f && ival > 0.002f || !st.Ref.Initialized)
                    st.Ref.Hue = ih;
                st.Ref.Sat = isat;
                st.Ref.Val = ival;
                st.Ref.Alpha = color.Af;
                st.Ref.LastPackedRgba = color.PackedRgba;
                st.Ref.Initialized = true;
            }

            var checkBox = ui.UseManagedState<CheckerboardDrawer?>(null);
            checkBox.Value ??= new CheckerboardDrawer();
            // Header: Checkerboard Preview Swatch + Hex + RGB readout
            using (ui.Row("__hdr").Width(innerW).Gap(10f).Align(EgoAlign.Center))
            {
                using (ui.Div("__prev_wrap").Size(34f, 34f).Radius(6f).Border(1.5f, EgoColor.White).Overflow(EgoOverflow.Hidden))
                {
                    ui.CustomDraw("__chk", checkBox.Value).Size(34f, 34f);
                    using (ui.Div("__fill").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(34f, 34f).Bg(color)) { }
                }

                using (ui.Column("__meta").Grow(1f).Gap(1f))
                {
                    Span<char> hex = stackalloc char[10];
                    FormatHex(color, showAlpha, hex, out var hexLen);
                    ui.Label("__hex", hex[..hexLen]).FontSize(13.5f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
                    ui.Label("__rgb", $"R {color.R}  G {color.G}  B {color.B}  ·  H {(int)MathF.Round(st.Ref.Hue)}°")
                        .FontSize(11f)
                        .Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
                }
            }

            // 2D SV Plane
            if (SvSquare(ui, "__sv", st.Ref.Hue, ref st.Ref.Sat, ref st.Ref.Val, innerW, svHeight))
                changed = true;

            // 6-Stop Rainbow Hue Strip
            if (HueBar(ui, "__hue", ref st.Ref.Hue, innerW, 16f))
                changed = true;

            // Optional Alpha Strip
            if (showAlpha)
            {
                var opaque = HsvToRgb(st.Ref.Hue, st.Ref.Sat, st.Ref.Val, 1f);
                if (AlphaBar(ui, "__alpha", opaque, ref st.Ref.Alpha, innerW, 14f))
                    changed = true;
            }

            // Quick Swatch Palette
            var swColor = color;
            if (SwatchPicker(ui, "__sw", ref swColor, swatches, swatchSize: 20f))
            {
                color = swColor;
                RgbToHsv(color, out st.Ref.Hue, out st.Ref.Sat, out st.Ref.Val);
                st.Ref.Alpha = color.Af;
                st.Ref.LastPackedRgba = color.PackedRgba;
                return true;
            }

            if (changed)
            {
                color = HsvToRgb(st.Ref.Hue, st.Ref.Sat, st.Ref.Val, showAlpha ? st.Ref.Alpha : 1f);
                st.Ref.LastPackedRgba = color.PackedRgba;
            }
        }

        return changed;
    }

    /// <summary>
    /// Compact clickable color trigger field (Swatch + Hex badge + Chevron) that toggles an inline <see cref="StudioPicker"/>.
    /// </summary>
    public static bool ColorField(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> label,
        ref EgoColor color,
        float width = 260f,
        bool showAlpha = false,
        ReadOnlySpan<EgoColor> swatches = default)
    {
        var changed = false;
        var t = ui.Theme;

        using (ui.Column(id).Width(width).Gap(6f))
        {
            var st = ui.UseState(new StudioColorState());
            var triggerClicked = false;
            using (var trigger = ui.Row("__trig")
                .Width(width)
                .Height(34f)
                .Pad(0f, 10f)
                .Gap(8f)
                .Justify(EgoJustify.SpaceBetween)
                .Align(EgoAlign.Center)
                .Bg(t.GetColor("--field", EgoColor.FromHex("#111724")))
                .Border(1.2f, st.Ref.Expanded ? t.GetColor("--focus-ring", EgoColor.FromHex("#60A5FA")) : t.GetColor("--border", EgoColor.FromHex("#314263")))
                .Radius(6f)
                .Interactive())
            {
                using (ui.Row("__tl").Gap(8f).Align(EgoAlign.Center))
                {
                    using (ui.Div("__sw").Size(18f, 18f).Radius(4f).Bg(color).Border(1f, EgoColor.White)) { }
                    if (!label.IsEmpty)
                        ui.Label("__lbl", label).FontSize(12.5f).Bold().Color(t.GetColor("--foreground", EgoColor.White));
                }

                using (ui.Row("__tr").Gap(6f).Align(EgoAlign.Center))
                {
                    Span<char> hex = stackalloc char[10];
                    FormatHex(color, showAlpha, hex, out var hexLen);
                    ui.Label("__hx", hex[..hexLen]).FontSize(12f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
                    ui.Label("__ch", st.Ref.Expanded ? "▴" : "▾").FontSize(11f).Color(t.GetColor("--muted", EgoColor.FromHex("#92A4C4")));
                }

                triggerClicked = trigger.Clicked();
            }

            if (triggerClicked)
            {
                st.Ref.Expanded = !st.Ref.Expanded;
                ui.RequestDirty();
            }

            if (st.Ref.Expanded)
                changed = StudioPicker(ui, "__pop", ref color, width, 136f, showAlpha, swatches);
        }

        return changed;
    }

    public static bool Picker(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ref EgoColor color,
        bool showAlpha = true,
        ReadOnlySpan<EgoColor> swatches = default)
        => StudioPicker(ui, id, ref color, width: 252f, svHeight: 132f, showAlpha: showAlpha, swatches: swatches);

    public static string ToHexString(EgoColor c, bool includeAlpha = false)
    {
        Span<char> buf = stackalloc char[10];
        FormatHex(c, includeAlpha, buf, out var len);
        return new string(buf[..len]);
    }

    public static bool TryParseHex(ReadOnlySpan<char> text, out EgoColor color)
    {
        text = text.Trim();
        if (text.Length > 0 && text[0] == '#')
            text = text[1..];

        if (text.Length == 6 &&
            byte.TryParse(text[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(text[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(text[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            color = EgoColor.FromRgba(r, g, b, 255);
            return true;
        }

        if (text.Length == 8 &&
            byte.TryParse(text[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r8) &&
            byte.TryParse(text[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g8) &&
            byte.TryParse(text[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b8) &&
            byte.TryParse(text[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a8))
        {
            color = EgoColor.FromRgba(r8, g8, b8, a8);
            return true;
        }

        color = default;
        return false;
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

    /// <summary>
    /// Reusable GPU checkerboard drawer for transparency slots &amp; RPG Maker image preview boxes.
    /// </summary>
    public sealed class CheckerboardDrawer : IEgoCustomDrawer
    {
        private EgoDrawVertex[] _verts = new EgoDrawVertex[256];
        private uint[] _indices = new uint[384];

        public float CellSize { get; set; } = 8f;
        public EgoColor LightCell { get; set; } = EgoColor.FromRgba(62, 72, 88, 255);
        public EgoColor DarkCell { get; set; } = EgoColor.FromRgba(40, 48, 62, 255);

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty) return;
            var cs = MathF.Max(4f, CellSize);
            var cols = Math.Clamp((int)MathF.Ceiling(r.Width / cs), 1, 48);
            var rows = Math.Clamp((int)MathF.Ceiling(r.Height / cs), 1, 48);
            var cellCount = cols * rows;
            var vNeed = cellCount * 4;
            var iNeed = cellCount * 6;
            if (_verts.Length < vNeed) _verts = new EgoDrawVertex[vNeed];
            if (_indices.Length < iNeed) _indices = new uint[iNeed];

            var light = LightCell.WithAlpha(LightCell.Af * opacity);
            var dark = DarkCell.WithAlpha(DarkCell.Af * opacity);

            var v = 0;
            var idx = 0;
            for (var gy = 0; gy < rows; gy++)
            {
                var y0 = r.Y + gy * cs;
                var y1 = MathF.Min(r.Bottom, y0 + cs);
                for (var gx = 0; gx < cols; gx++)
                {
                    var x0 = r.X + gx * cs;
                    var x1 = MathF.Min(r.Right, x0 + cs);
                    var col = ((gx + gy) & 1) == 0 ? light : dark;
                    var bv = (uint)v;
                    _verts[v++] = new EgoDrawVertex(x0, y0, 0f, 0f, col);
                    _verts[v++] = new EgoDrawVertex(x1, y0, 1f, 0f, col);
                    _verts[v++] = new EgoDrawVertex(x1, y1, 1f, 1f, col);
                    _verts[v++] = new EgoDrawVertex(x0, y1, 0f, 1f, col);
                    _indices[idx++] = bv;
                    _indices[idx++] = bv + 1;
                    _indices[idx++] = bv + 2;
                    _indices[idx++] = bv;
                    _indices[idx++] = bv + 2;
                    _indices[idx++] = bv + 3;
                }
            }

            drawBuffer.AddColoredMesh(_verts.AsSpan(0, v), _indices.AsSpan(0, idx), r, zIndex);
        }
    }

    private sealed class SvSquareDrawer : IEgoCustomDrawer
    {
        private const int Grid = 8;
        private readonly EgoDrawVertex[] _verts = new EgoDrawVertex[(Grid + 1) * (Grid + 1)];
        private readonly uint[] _indices = new uint[Grid * Grid * 6];
        private bool _indicesReady;

        public float HueDeg { get; set; }

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty) return;

            if (!_indicesReady)
            {
                var k = 0;
                for (var y = 0; y < Grid; y++)
                {
                    for (var x = 0; x < Grid; x++)
                    {
                        var i00 = (uint)(y * (Grid + 1) + x);
                        var i10 = i00 + 1;
                        var i01 = i00 + (Grid + 1);
                        var i11 = i01 + 1;
                        _indices[k++] = i00; _indices[k++] = i10; _indices[k++] = i11;
                        _indices[k++] = i00; _indices[k++] = i11; _indices[k++] = i01;
                    }
                }
                _indicesReady = true;
            }

            var v = 0;
            for (var gy = 0; gy <= Grid; gy++)
            {
                var ty = (float)gy / Grid;
                var val = 1f - ty;
                var py = r.Y + ty * r.Height;
                for (var gx = 0; gx <= Grid; gx++)
                {
                    var sat = (float)gx / Grid;
                    var px = r.X + sat * r.Width;
                    var col = HsvToRgb(HueDeg, sat, val, opacity);
                    _verts[v++] = new EgoDrawVertex(px, py, sat, ty, col);
                }
            }

            drawBuffer.AddColoredMesh(_verts, _indices, r, zIndex);
        }
    }

    private sealed class HueBarDrawer : IEgoCustomDrawer
    {
        private static readonly EgoColor[] Stops =
        [
            EgoColor.FromRgba(255, 0, 0, 255),
            EgoColor.FromRgba(255, 255, 0, 255),
            EgoColor.FromRgba(0, 255, 0, 255),
            EgoColor.FromRgba(0, 255, 255, 255),
            EgoColor.FromRgba(0, 0, 255, 255),
            EgoColor.FromRgba(255, 0, 255, 255),
            EgoColor.FromRgba(255, 0, 0, 255),
        ];

        private readonly EgoDrawVertex[] _verts = new EgoDrawVertex[14];
        private readonly uint[] _indices = new uint[36];

        public HueBarDrawer()
        {
            var k = 0;
            for (uint s = 0; s < 6; s++)
            {
                var b = s * 2;
                _indices[k++] = b; _indices[k++] = b + 2; _indices[k++] = b + 3;
                _indices[k++] = b; _indices[k++] = b + 3; _indices[k++] = b + 1;
            }
        }

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty) return;
            for (var s = 0; s < 7; s++)
            {
                var t = s / 6f;
                var x = r.X + t * r.Width;
                var col = Stops[s].WithAlpha(opacity);
                _verts[s * 2 + 0] = new EgoDrawVertex(x, r.Y, t, 0f, col);
                _verts[s * 2 + 1] = new EgoDrawVertex(x, r.Bottom, t, 1f, col);
            }
            drawBuffer.AddColoredMesh(_verts, _indices, r, zIndex);
        }
    }

    private sealed class AlphaBarDrawer : IEgoCustomDrawer
    {
        private readonly CheckerboardDrawer _checker = new() { CellSize = 6f };
        private readonly EgoDrawVertex[] _verts = new EgoDrawVertex[4];
        private static readonly uint[] QuadIdx = [0, 1, 2, 0, 2, 3];

        public EgoColor BaseColor { get; set; } = EgoColor.White;

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty) return;
            _checker.EmitDrawCommands(drawBuffer, r, opacity, zIndex);

            var left = BaseColor.WithAlpha(0f);
            var right = BaseColor.WithAlpha(opacity);
            _verts[0] = new EgoDrawVertex(r.X, r.Y, 0f, 0f, left);
            _verts[1] = new EgoDrawVertex(r.Right, r.Y, 1f, 0f, right);
            _verts[2] = new EgoDrawVertex(r.Right, r.Bottom, 1f, 1f, right);
            _verts[3] = new EgoDrawVertex(r.X, r.Bottom, 0f, 1f, left);
            drawBuffer.AddColoredMesh(_verts, QuadIdx, r, zIndex);
        }
    }
}
