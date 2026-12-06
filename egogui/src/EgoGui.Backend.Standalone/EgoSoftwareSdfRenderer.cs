using EgoGui.Core;

namespace EgoGui.Backend.Standalone;

/// <summary>
/// Cross-platform standalone desktop window contract (implemented by Win32 native host, SDL3/WebGPU, etc.).
/// </summary>
public interface IEgoStandaloneHost : IDisposable
{
    int Width { get; }
    int Height { get; }
    void Run(EgoUi ui, Action<EgoUi> renderFrame);
}

/// <summary>
/// Zero-dependency, pixel-exact BGRA32 SDF framebuffer renderer matching <c>egogui_sdf_rect.gdshader</c> math.
/// Powers both headless golden-image tests and the zero-dependency standalone Win32/CPU fallback backend.
/// </summary>
public sealed class EgoSoftwareSdfRenderer
{
    private uint[] _pixels = Array.Empty<uint>();
    private readonly Stack<EgoRect> _clipStack = new(16);

    public int Width { get; private set; }
    public int Height { get; private set; }
    public ReadOnlySpan<uint> PixelsBgra => _pixels.AsSpan(0, Width * Height);

    public void Resize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (Width == width && Height == height && _pixels.Length >= width * height)
            return;

        Width = width;
        Height = height;
        var needed = width * height;
        if (_pixels.Length < needed)
            _pixels = new uint[needed];
    }

    public void Clear(EgoColor color)
    {
        var bgra = PackBgra(color.R, color.G, color.B, 255);
        _pixels.AsSpan(0, Width * Height).Fill(bgra);
    }

    public void Render(EgoUi ui, EgoColor clearColor)
    {
        Resize((int)MathF.Ceiling(ui.Input.ViewportSize.X), (int)MathF.Ceiling(ui.Input.ViewportSize.Y));
        Clear(clearColor);

        _clipStack.Clear();
        var fullClip = new EgoRect(0f, 0f, Width, Height);
        _clipStack.Push(fullClip);

        var commands = ui.DrawBuffer.Commands;
        for (var i = 0; i < commands.Length; i++)
        {
            ref readonly var cmd = ref commands[i];
            switch (cmd.Kind)
            {
                case EgoDrawCmdKind.PushClip:
                    _clipStack.Push(_clipStack.Peek().Intersect(cmd.Rect));
                    break;
                case EgoDrawCmdKind.PopClip:
                    if (_clipStack.Count > 1) _clipStack.Pop();
                    break;
                case EgoDrawCmdKind.SdfRect:
                    RasterizeSdfRect(in cmd, _clipStack.Peek());
                    break;
                case EgoDrawCmdKind.Text:
                    RasterizeTextHint(in cmd, ui.GetText(cmd.Text), _clipStack.Peek());
                    break;
            }
        }
    }

    public int CountPixelsDifferentFrom(EgoColor bg)
    {
        var bgPacked = PackBgra(bg.R, bg.G, bg.B, 255);
        var span = PixelsBgra;
        var diff = 0;
        for (var i = 0; i < span.Length; i++)
            if (span[i] != bgPacked) diff++;
        return diff;
    }

    private void RasterizeSdfRect(in EgoDrawCmd cmd, EgoRect clip)
    {
        var rect = cmd.Rect;
        if (rect.IsEmpty) return;

        var pad = cmd.Shadow.IsVisible ? cmd.Shadow.Blur + MathF.Max(MathF.Abs(cmd.Shadow.OffsetX), MathF.Abs(cmd.Shadow.OffsetY)) : 1f;
        var bounds = rect.Inflate(pad).Intersect(clip);
        if (bounds.IsEmpty) return;

        var minX = Math.Clamp((int)MathF.Floor(bounds.X), 0, Width - 1);
        var maxX = Math.Clamp((int)MathF.Ceiling(bounds.Right), 0, Width);
        var minY = Math.Clamp((int)MathF.Floor(bounds.Y), 0, Height - 1);
        var maxY = Math.Clamp((int)MathF.Ceiling(bounds.Bottom), 0, Height);

        var fastSolid = cmd.Radius.IsZero && cmd.Chamfer.IsZero && !cmd.Shadow.IsVisible && cmd.BorderWidth <= 0f && cmd.FillColor.A == 255;
        if (fastSolid)
        {
            var packed = PackBgra(cmd.FillColor.R, cmd.FillColor.G, cmd.FillColor.B, 255);
            for (var y = minY; y < maxY; y++)
                _pixels.AsSpan(y * Width + minX, maxX - minX).Fill(packed);
            return;
        }

        var cx = rect.X + rect.Width * 0.5f;
        var cy = rect.Y + rect.Height * 0.5f;
        var hx = rect.Width * 0.5f;
        var hy = rect.Height * 0.5f;
        var hasBorder = cmd.BorderWidth > 0f && cmd.BorderColor.A > 0;
        var hasShadow = cmd.Shadow.IsVisible;

        for (var y = minY; y < maxY; y++)
        {
            var py = (y + 0.5f) - cy;
            var rowOffset = y * Width;
            for (var x = minX; x < maxX; x++)
            {
                var px = (x + 0.5f) - cx;
                var d = SdRoundedChamferBox(px, py, hx, hy, cmd.Radius, cmd.Chamfer);

                if (hasShadow && d > -1f)
                {
                    var dSh = SdRoundedChamferBox(px - cmd.Shadow.OffsetX, py - cmd.Shadow.OffsetY, hx, hy, cmd.Radius, cmd.Chamfer);
                    var shA = (1f - SmoothStep(-cmd.Shadow.Blur * 0.25f, cmd.Shadow.Blur, dSh)) * cmd.Shadow.Color.Af;
                    if (shA > 0.005f)
                        BlendPixel(rowOffset + x, cmd.Shadow.Color.R, cmd.Shadow.Color.G, cmd.Shadow.Color.B, shA);
                }

                var cov = 1f - SmoothStep(-0.75f, 0.75f, d);
                if (cov <= 0.005f) continue;

                var col = cmd.FillColor;
                if (hasBorder && d > -cmd.BorderWidth)
                    col = cmd.BorderColor;

                var a = col.Af * cov;
                if (a > 0.005f)
                    BlendPixel(rowOffset + x, col.R, col.G, col.B, a);
            }
        }
    }

    private void RasterizeTextHint(in EgoDrawCmd cmd, ReadOnlySpan<char> text, EgoRect clip)
    {
        if (text.IsEmpty) return;
        // Compact anti-aliased baseline/glyph block indicator for pure headless CPU framebuffer mode
        // (Native Win32 host draws ClearType GDI text directly over the DIB section).
        var glyphW = MathF.Max(4f, cmd.FontSize * 0.5f);
        var glyphH = MathF.Max(6f, cmd.FontSize * 0.65f);
        var curX = cmd.Rect.X;
        var yTop = (int)MathF.Round(cmd.Rect.Y + cmd.FontSize * 0.2f);
        var yBot = Math.Min(Height, yTop + (int)MathF.Round(glyphH));
        var clipMinX = (int)MathF.Floor(clip.X);
        var clipMaxX = (int)MathF.Ceiling(clip.Right);
        var clipMinY = Math.Max(0, (int)MathF.Floor(clip.Y));
        var clipMaxY = Math.Min(Height, (int)MathF.Ceiling(clip.Bottom));

        var rY0 = Math.Max(yTop, clipMinY);
        var rY1 = Math.Min(yBot, clipMaxY);
        if (rY0 >= rY1) return;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == ' ') { curX += glyphW; continue; }
            var x0 = Math.Max((int)curX, clipMinX);
            var x1 = Math.Min((int)(curX + glyphW - 1f), clipMaxX);
            if (x0 < x1)
            {
                for (var y = rY0; y < rY1; y++)
                {
                    if ((y - yTop) % 2 == 0)
                        BlendPixel(y * Width + x0, cmd.FillColor.R, cmd.FillColor.G, cmd.FillColor.B, cmd.FillColor.Af * 0.85f);
                }
            }
            curX += glyphW;
            if (curX >= clipMaxX) break;
        }
    }

    private static float SdRoundedChamferBox(float px, float py, float bx, float by, in EgoCornerRadii r, in EgoCornerRadii ch)
    {
        var rad = px > 0f ? (py > 0f ? r.BottomRight : r.TopRight) : (py > 0f ? r.BottomLeft : r.TopLeft);
        var cam = px > 0f ? (py > 0f ? ch.BottomRight : ch.TopRight) : (py > 0f ? ch.BottomLeft : ch.TopLeft);
        var maxC = MathF.Min(bx, by);
        rad = Math.Clamp(rad, 0f, maxC);
        cam = Math.Clamp(cam, 0f, maxC);

        var ax = MathF.Abs(px);
        var ay = MathF.Abs(py);
        var qx = ax - bx + rad;
        var qy = ay - by + rad;
        var dRound = MathF.Min(MathF.Max(qx, qy), 0f) + MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f)) - rad;

        if (cam > 0.001f)
        {
            var dChamfer = ((ax - bx) + (ay - by) + cam) * 0.70710678f;
            return MathF.Max(dRound, dChamfer);
        }
        return dRound;
    }

    private static float SmoothStep(float e0, float e1, float x)
    {
        var t = Math.Clamp((x - e0) / MathF.Max(0.0001f, e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private void BlendPixel(int idx, byte sr, byte sg, byte sb, float alpha)
    {
        var dst = _pixels[idx];
        var db = (byte)(dst & 0xFF);
        var dg = (byte)((dst >> 8) & 0xFF);
        var dr = (byte)((dst >> 16) & 0xFF);
        var inv = 1f - alpha;
        var r = (byte)(sr * alpha + dr * inv);
        var g = (byte)(sg * alpha + dg * inv);
        var b = (byte)(sb * alpha + db * inv);
        _pixels[idx] = PackBgra(r, g, b, 255);
    }

    private static uint PackBgra(byte r, byte g, byte b, byte a) =>
        (uint)(b | (g << 8) | (r << 16) | (a << 24));
}
