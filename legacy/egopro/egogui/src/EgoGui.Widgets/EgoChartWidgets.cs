using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// RPG Maker MV/MZ-inspired filled parameter growth / sparkline curve chart card.
/// Renders GPU-filled vertical gradient area + crisp polyline via <see cref="EgoDrawBuffer.AddColoredMesh"/>.
/// </summary>
public static class EgoCurveChart
{
    public static bool RenderCard(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> title,
        ReadOnlySpan<char> valueBadge,
        ReadOnlySpan<float> normalizedSamples01,
        EgoColor accentColor,
        float width = 154f,
        float height = 96f,
        bool selected = false)
    {
        var t = ui.Theme;

        using var card = ui.Column(id)
            .Size(width, height)
            .Pad(7f, 8f)
            .Gap(4f)
            .Bg(selected ? accentColor.WithAlpha(0.14f) : t.GetColor("--surface-secondary", EgoColor.FromHex("#141E30")))
            .Border(selected ? 1.6f : 1.1f, selected ? accentColor : t.GetColor("--border", EgoColor.FromHex("#314263")))
            .Radius(6f)
            .Interactive();

        var drawerBox = ui.UseManagedState<AreaCurveDrawer?>(null);
        drawerBox.Value ??= new AreaCurveDrawer();
        drawerBox.Value.UpdateSamples(normalizedSamples01, accentColor);

        using (ui.Row("__hdr").Width(width - 16f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
        {
            ui.Label("__t", title).FontSize(11.8f).Bold().Color(t.GetColor("--foreground", EgoColor.White)).NoWrap();
            ui.Label("__v", valueBadge).FontSize(11.5f).Bold().Color(accentColor).NoWrap();
        }

        var plotW = MathF.Max(40f, width - 16f);
        var plotH = MathF.Max(26f, height - 34f);
        using (ui.Div("__plot").Size(plotW, plotH)
            .Bg(EgoColor.FromRgba(8, 13, 24, 210))
            .Border(1f, t.GetColor("--border", EgoColor.FromHex("#24324A")))
            .Radius(4f)
            .Overflow(EgoOverflow.Hidden))
        {
            ui.CustomDraw("__mesh", drawerBox.Value).Size(plotW, plotH);
        }

        return card.Clicked();
    }

    /// <summary>
    /// Generates standard RPG-style growth curve samples (e.g. for previewing Lv 1..99 stat scaling).
    /// </summary>
    public static void FillGrowthSamples(Span<float> dest, float baseNorm, float exponent = 1.0f)
    {
        if (dest.IsEmpty) return;
        var clampedBase = Math.Clamp(baseNorm, 0.06f, 1.0f);
        for (var i = 0; i < dest.Length; i++)
        {
            var t = dest.Length > 1 ? (float)i / (dest.Length - 1) : 1f;
            var curve = MathF.Pow(t, MathF.Max(0.25f, exponent));
            dest[i] = Math.Clamp(clampedBase * (0.18f + 0.82f * curve), 0.04f, 1.0f);
        }
    }

    private sealed class AreaCurveDrawer : IEgoCustomDrawer
    {
        private float[] _samples = new float[16];
        private int _sampleCount;
        private EgoColor _accent = EgoColor.FromHex("#5CE1FF");
        private EgoDrawVertex[] _verts = new EgoDrawVertex[64];
        private uint[] _indices = new uint[128];

        public void UpdateSamples(ReadOnlySpan<float> samples, EgoColor accent)
        {
            _accent = accent;
            _sampleCount = samples.Length;
            if (_samples.Length < _sampleCount)
                _samples = new float[_sampleCount];
            samples.CopyTo(_samples);
        }

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty || _sampleCount < 2)
                return;

            // Subtle horizontal mid-line guide
            var gridCol = EgoColor.FromRgba(120, 145, 185, (byte)(42 * opacity));
            drawBuffer.AddLine(new EgoVec2(r.X, r.Y + r.Height * 0.5f), new EgoVec2(r.Right, r.Y + r.Height * 0.5f), 1f, gridCol, zIndex);

            var vNeed = _sampleCount * 2;
            var iNeed = (_sampleCount - 1) * 6;
            if (_verts.Length < vNeed) _verts = new EgoDrawVertex[vNeed];
            if (_indices.Length < iNeed) _indices = new uint[iNeed];

            var topCol = _accent.WithAlpha(0.76f * opacity);
            var botCol = _accent.WithAlpha(0.14f * opacity);
            var padTop = 3f;
            var usableH = MathF.Max(4f, r.Height - padTop - 1f);

            for (var i = 0; i < _sampleCount; i++)
            {
                var tx = (float)i / (_sampleCount - 1);
                var val = Math.Clamp(_samples[i], 0f, 1f);
                var x = r.X + tx * r.Width;
                var y = r.Bottom - val * usableH;

                _verts[i * 2 + 0] = new EgoDrawVertex(x, y, tx, 0f, topCol);
                _verts[i * 2 + 1] = new EgoDrawVertex(x, r.Bottom, tx, 1f, botCol);
            }

            var k = 0;
            for (var i = 0; i < _sampleCount - 1; i++)
            {
                var b = (uint)(i * 2);
                _indices[k++] = b; _indices[k++] = b + 2; _indices[k++] = b + 3;
                _indices[k++] = b; _indices[k++] = b + 3; _indices[k++] = b + 1;
            }

            drawBuffer.AddColoredMesh(_verts.AsSpan(0, vNeed), _indices.AsSpan(0, iNeed), r, zIndex);

            // Crisp top stroke
            var lineCol = _accent.WithAlpha(opacity);
            for (var i = 0; i < _sampleCount - 1; i++)
            {
                var a = _verts[i * 2];
                var b = _verts[(i + 1) * 2];
                drawBuffer.AddLine(new EgoVec2(a.X, a.Y), new EgoVec2(b.X, b.Y), 1.8f, lineCol, zIndex);
            }
        }
    }
}

/// <summary>
/// Modern multi-axis Radar / Spider Polygon Chart for character abilities &amp; stat profiling.
/// </summary>
public static class EgoRadarChart
{
    public readonly record struct AxisItem(string Label, float Value01);

    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<AxisItem> axes,
        EgoColor accentColor,
        float size = 210f)
    {
        if (axes.Length < 3)
            return;

        var t = ui.Theme;
        // Generous horizontal padding around the radar polygon so multi-char CJK axis labels never clip
        var boxW = size + 64f;
        var boxH = size + 18f;
        using (ui.Div(id).Size(boxW, boxH).Shrink(0f))
        {
            var drawerBox = ui.UseManagedState<RadarDrawer?>(null);
            drawerBox.Value ??= new RadarDrawer();
            drawerBox.Value.SetData(axes, accentColor);

            ui.CustomDraw("__radar_mesh", drawerBox.Value).Size(boxW, boxH);

            // Place crisp, dynamically-measured axis labels around perimeter
            var cx = boxW * 0.5f;
            var cy = boxH * 0.5f;
            var polyR = MathF.Min(boxW - 72f, boxH - 36f) * 0.42f;
            var labelRx = polyR + 30f;
            var labelRy = polyR + 18f;
            for (var i = 0; i < axes.Length; i++)
            {
                var angle = -MathF.PI * 0.5f + i * (MathF.PI * 2f / axes.Length);
                var measuredW = ui.MeasureText(axes[i].Label, 11f, bold: true).X;
                var lblW = MathF.Max(56f, MathF.Ceiling(measuredW) + 8f);
                var lx = Math.Clamp(cx + MathF.Cos(angle) * labelRx - lblW * 0.5f, 0f, MathF.Max(0f, boxW - lblW));
                var ly = Math.Clamp(cy + MathF.Sin(angle) * labelRy - 9f, 0f, MathF.Max(0f, boxH - 18f));
                using (ui.Key(i))
                using (ui.Row("__al").Position(EgoPosition.Absolute).Inset(ly, lx).Size(lblW, 18f)
                    .Justify(EgoJustify.Center).Align(EgoAlign.Center))
                {
                    ui.Label("__at", axes[i].Label).FontSize(11f).Bold()
                        .Color(t.GetColor("--foreground", EgoColor.White)).NoWrap();
                }
            }
        }
    }

    private sealed class RadarDrawer : IEgoCustomDrawer
    {
        private float[] _values = new float[12];
        private int _count;
        private EgoColor _accent = EgoColor.FromHex("#5CE1FF");
        private EgoDrawVertex[] _verts = new EgoDrawVertex[24];
        private uint[] _indices = new uint[48];

        public void SetData(ReadOnlySpan<AxisItem> axes, EgoColor accent)
        {
            _accent = accent;
            _count = axes.Length;
            if (_values.Length < _count) _values = new float[_count];
            for (var i = 0; i < _count; i++)
                _values[i] = Math.Clamp(axes[i].Value01, 0.04f, 1f);
        }

        public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
        {
            if (r.IsEmpty || _count < 3) return;
            var cx = r.X + r.Width * 0.5f;
            var cy = r.Y + r.Height * 0.5f;
            var maxR = MathF.Min(r.Width - 72f, r.Height - 36f) * 0.42f;
            if (maxR < 16f) maxR = MathF.Min(r.Width, r.Height) * 0.34f;
            var ringCol = EgoColor.FromRgba(125, 150, 190, (byte)(82 * opacity));

            // 3 concentric guide rings
            for (var ring = 1; ring <= 3; ring++)
            {
                var rr = maxR * (ring / 3f);
                for (var i = 0; i < _count; i++)
                {
                    var a0 = -MathF.PI * 0.5f + i * (MathF.PI * 2f / _count);
                    var a1 = -MathF.PI * 0.5f + ((i + 1) % _count) * (MathF.PI * 2f / _count);
                    drawBuffer.AddLine(
                        new EgoVec2(cx + MathF.Cos(a0) * rr, cy + MathF.Sin(a0) * rr),
                        new EgoVec2(cx + MathF.Cos(a1) * rr, cy + MathF.Sin(a1) * rr),
                        1f, ringCol, zIndex);
                }
            }

            // Axis spokes
            for (var i = 0; i < _count; i++)
            {
                var a = -MathF.PI * 0.5f + i * (MathF.PI * 2f / _count);
                drawBuffer.AddLine(
                    new EgoVec2(cx, cy),
                    new EgoVec2(cx + MathF.Cos(a) * maxR, cy + MathF.Sin(a) * maxR),
                    1f, ringCol, zIndex);
            }

            // Filled polygon fan
            var vCount = _count + 1;
            var iCount = _count * 3;
            if (_verts.Length < vCount) _verts = new EgoDrawVertex[vCount];
            if (_indices.Length < iCount) _indices = new uint[iCount];

            _verts[0] = new EgoDrawVertex(cx, cy, 0.5f, 0.5f, _accent.WithAlpha(0.18f * opacity));
            var edgeFill = _accent.WithAlpha(0.45f * opacity);
            for (var i = 0; i < _count; i++)
            {
                var a = -MathF.PI * 0.5f + i * (MathF.PI * 2f / _count);
                var rad = maxR * _values[i];
                _verts[i + 1] = new EgoDrawVertex(cx + MathF.Cos(a) * rad, cy + MathF.Sin(a) * rad, 0f, 0f, edgeFill);
                _indices[i * 3 + 0] = 0;
                _indices[i * 3 + 1] = (uint)(i + 1);
                _indices[i * 3 + 2] = (uint)(((i + 1) % _count) + 1);
            }

            drawBuffer.AddColoredMesh(_verts.AsSpan(0, vCount), _indices.AsSpan(0, iCount), r, zIndex);

            // Outer glowing perimeter line
            var stroke = _accent.WithAlpha(opacity);
            for (var i = 0; i < _count; i++)
            {
                var p0 = _verts[i + 1];
                var p1 = _verts[((i + 1) % _count) + 1];
                drawBuffer.AddLine(new EgoVec2(p0.X, p0.Y), new EgoVec2(p1.X, p1.Y), 2f, stroke, zIndex);
            }
        }
    }
}

/// <summary>
/// RPG Maker-style transparent checkerboard asset preview slot (for faces, portraits, sprites, or custom previews).
/// </summary>
public static class EgoAssetPreviewSlot
{
    public static bool Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<char> caption,
        ulong textureId,
        float width = 112f,
        float height = 112f,
        ReadOnlySpan<char> emptyGlyph = default,
        ReadOnlySpan<char> badgeText = default,
        EgoColor? accentOverride = null,
        IEgoCustomDrawer? customContentDrawer = null)
    {
        var t = ui.Theme;
        var accent = accentOverride ?? t.GetColor("--accent", EgoColor.FromHex("#38BDF8"));
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));

        var clicked = false;
        using (ui.Column(id).Width(width).Gap(4f).Align(EgoAlign.Center))
        {
            var checkerBox = ui.UseManagedState<EgoColorWidgets.CheckerboardDrawer?>(null);
            checkerBox.Value ??= new EgoColorWidgets.CheckerboardDrawer { CellSize = 9f };
            if (!caption.IsEmpty)
                ui.Label("__cap", caption).FontSize(11.5f).Bold().Color(t.GetColor("--muted", EgoColor.FromHex("#94A3B8"))).NoWrap();

            using var box = ui.Div("__box")
                .Size(width, height)
                .Radius(6f)
                .Border(1.4f, textureId != 0UL || customContentDrawer is not null ? accent : border)
                .HoverBorder(EgoColor.White)
                .Overflow(EgoOverflow.Hidden)
                .Interactive();

            // Checkerboard transparency backdrop
            ui.CustomDraw("__chk", checkerBox.Value).Size(width, height);

            if (customContentDrawer is not null)
            {
                using (ui.Div("__cd").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(width, height))
                    ui.CustomDraw("__cd_in", customContentDrawer).Size(width, height);
            }
            else if (textureId != 0UL)
            {
                using (ui.Div("__img_wrap").Position(EgoPosition.Absolute).Inset(2f, 2f).Size(width - 4f, height - 4f))
                    ui.Image("__img", textureId).Size(width - 4f, height - 4f);
            }
            else
            {
                using (ui.Column("__emp").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(width, height)
                    .Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(2f))
                {
                    ui.Label("__eg", emptyGlyph.IsEmpty ? "＋" : emptyGlyph).FontSize(22f).Bold().Color(accent.WithAlpha(0.85f));
                    ui.Label("__et", "点击选择").FontSize(10.5f).Color(t.GetColor("--muted", EgoColor.FromHex("#94A3B8")));
                }
            }

            if (!badgeText.IsEmpty)
            {
                using (ui.Row("__bdg").Position(EgoPosition.Absolute).Inset(height - 22f, 4f).Height(18f).Pad(0f, 6f)
                    .Align(EgoAlign.Center).Bg(EgoColor.FromRgba(6, 10, 18, 215)).Border(1f, accent.WithAlpha(0.7f)).Radius(3f))
                {
                    ui.Label("__bt", badgeText).FontSize(9.8f).Bold().Color(accent).NoWrap();
                }
            }

            clicked = box.Clicked();
        }

        return clicked;
    }
}
