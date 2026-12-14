using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoVec2(float X, float Y)
{
    public static EgoVec2 Zero => default;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoVec2 operator +(EgoVec2 a, EgoVec2 b) => new(a.X + b.X, a.Y + b.Y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoVec2 operator -(EgoVec2 a, EgoVec2 b) => new(a.X - b.X, a.Y - b.Y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoVec2 operator *(EgoVec2 a, float s) => new(a.X * s, a.Y * s);
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoRect(float X, float Y, float Width, float Height)
{
    public static EgoRect Empty => default;

    public float Right => X + Width;
    public float Bottom => Y + Height;
    public EgoVec2 Position => new(X, Y);
    public EgoVec2 Size => new(Width, Height);
    public EgoVec2 Center => new(X + Width * 0.5f, Y + Height * 0.5f);
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(float px, float py) =>
        px >= X && px <= Right && py >= Y && py <= Bottom;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(EgoVec2 p) => Contains(p.X, p.Y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoRect Intersect(in EgoRect other)
    {
        var x1 = MathF.Max(X, other.X);
        var y1 = MathF.Max(Y, other.Y);
        var x2 = MathF.Min(Right, other.Right);
        var y2 = MathF.Min(Bottom, other.Bottom);
        return x2 <= x1 || y2 <= y1 ? Empty : new EgoRect(x1, y1, x2 - x1, y2 - y1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoRect Deflate(in EgoEdges e) =>
        new(X + e.Left, Y + e.Top, MathF.Max(0f, Width - e.Horizontal), MathF.Max(0f, Height - e.Vertical));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoRect Inflate(float amount) =>
        new(X - amount, Y - amount, MathF.Max(0f, Width + amount * 2f), MathF.Max(0f, Height + amount * 2f));

    /// <summary>
    /// Expands the hit-test rectangle symmetrically around its center to at least <paramref name="minSize"/>×<paramref name="minSize"/>
    /// logical pixels when <paramref name="isTouch"/> is active (48dp touch target slop), without altering visual layout geometry.
    /// Returns the rectangle unchanged on desktop pointer input.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoRect ExpandForTouch(bool isTouch, float minSize = 48f)
    {
        if (!isTouch || IsEmpty)
            return this;
        float padX = Width < minSize ? (minSize - Width) * 0.5f : 0f;
        float padY = Height < minSize ? (minSize - Height) * 0.5f : 0f;
        if (padX <= 0f && padY <= 0f)
            return this;
        return new EgoRect(X - padX, Y - padY, Width + padX * 2f, Height + padY * 2f);
    }
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoEdges(float Top, float Right, float Bottom, float Left)
{
    public static EgoEdges Zero => default;

    public float Horizontal => Left + Right;
    public float Vertical => Top + Bottom;

    public static EgoEdges All(float v) => new(v, v, v, v);
    public static EgoEdges Symmetric(float vertical, float horizontal) => new(vertical, horizontal, vertical, horizontal);
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoCornerRadii(float TopLeft, float TopRight, float BottomRight, float BottomLeft)
{
    public static EgoCornerRadii Zero => default;
    public bool IsZero => TopLeft == 0f && TopRight == 0f && BottomRight == 0f && BottomLeft == 0f;

    public static EgoCornerRadii All(float r) => new(r, r, r, r);
}

/// <summary>
/// Packed 32-bit RGBA color (0xAABBGGRR in little-endian memory: R, G, B, A bytes — 1:1 with Dear ImGui IM_COL32).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoColor(uint PackedRgba)
{
    public static EgoColor Transparent => new(0);
    public static EgoColor Black => FromRgba(0, 0, 0, 255);
    public static EgoColor White => FromRgba(255, 255, 255, 255);

    public byte R => (byte)(PackedRgba & 0xFF);
    public byte G => (byte)((PackedRgba >> 8) & 0xFF);
    public byte B => (byte)((PackedRgba >> 16) & 0xFF);
    public byte A => (byte)((PackedRgba >> 24) & 0xFF);

    public float Rf => R / 255f;
    public float Gf => G / 255f;
    public float Bf => B / 255f;
    public float Af => A / 255f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoColor FromRgba(byte r, byte g, byte b, byte a = 255) =>
        new((uint)(r | (g << 8) | (b << 16) | (a << 24)));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoColor FromFloats(float r, float g, float b, float a = 1f) =>
        FromRgba(
            (byte)Math.Clamp((int)MathF.Round(r * 255f), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(g * 255f), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(b * 255f), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a * 255f), 0, 255));

    public static bool TryParseHex(ReadOnlySpan<char> hex, out EgoColor color)
    {
        if (hex.Length > 0 && hex[0] == '#')
            hex = hex[1..];

        if (hex.Length == 6 &&
            TryParseHexByte(hex[0], hex[1], out var r) &&
            TryParseHexByte(hex[2], hex[3], out var g) &&
            TryParseHexByte(hex[4], hex[5], out var b))
        {
            color = FromRgba(r, g, b, 255);
            return true;
        }

        if (hex.Length == 8 &&
            TryParseHexByte(hex[0], hex[1], out r) &&
            TryParseHexByte(hex[2], hex[3], out g) &&
            TryParseHexByte(hex[4], hex[5], out b) &&
            TryParseHexByte(hex[6], hex[7], out var a))
        {
            color = FromRgba(r, g, b, a);
            return true;
        }

        if (hex.Length == 3 &&
            TryParseHexNibble(hex[0], out var rn) &&
            TryParseHexNibble(hex[1], out var gn) &&
            TryParseHexNibble(hex[2], out var bn))
        {
            color = FromRgba((byte)(rn * 17), (byte)(gn * 17), (byte)(bn * 17), 255);
            return true;
        }

        color = Transparent;
        return false;
    }

    public static EgoColor FromHex(ReadOnlySpan<char> hex, EgoColor fallback = default) =>
        TryParseHex(hex, out var c) ? c : fallback;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoColor WithAlpha(float alpha) =>
        FromRgba(R, G, B, (byte)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255));

    /// <summary>Multiplies the existing alpha channel by <paramref name="factor"/> (clamped 0..1) without discarding prior translucency.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoColor ScaleAlpha(float factor)
    {
        if (A == 0 || factor <= 0f) return FromRgba(R, G, B, 0);
        if (factor >= 0.999f) return this;
        return FromRgba(R, G, B, (byte)Math.Clamp((int)MathF.Round(A * factor), 0, 255));
    }

    /// <summary>WCAG 2.1 relative luminance in [0, 1] computed from sRGB channels.</summary>
    public float RelativeLuminance()
    {
        static float Linearize(float c) => c <= 0.03928f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * Linearize(Rf) + 0.7152f * Linearize(Gf) + 0.0722f * Linearize(Bf);
    }

    /// <summary>WCAG 2.1 contrast ratio in [1, 21] between two opaque colors.</summary>
    public static float ContrastRatio(EgoColor a, EgoColor b)
    {
        float la = a.RelativeLuminance();
        float lb = b.RelativeLuminance();
        float hi = MathF.Max(la, lb);
        float lo = MathF.Min(la, lb);
        return (hi + 0.05f) / (lo + 0.05f);
    }

    /// <summary>
    /// Ensures this foreground color meets <paramref name="minRatio"/> against <paramref name="background"/>
    /// by nudging toward dark/light ink only when contrast is insufficient (preserving hue &amp; alpha).
    /// </summary>
    public EgoColor EnsureReadableOn(EgoColor background, float minRatio = 4.5f)
    {
        if (ContrastRatio(this, background) >= minRatio)
            return this;

        bool lightBg = background.RelativeLuminance() >= 0.35f;
        EgoColor anchor = lightBg ? FromRgba(12, 20, 36, A) : FromRgba(248, 251, 255, A);
        float lo = 0f;
        float hi = 1f;
        EgoColor best = anchor;
        for (int i = 0; i < 8; i++)
        {
            float mid = (lo + hi) * 0.5f;
            EgoColor cand = Lerp(this, anchor, mid);
            if (ContrastRatio(cand, background) >= minRatio)
            {
                best = cand;
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }
        return FromRgba(best.R, best.G, best.B, A);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoColor Lerp(EgoColor a, EgoColor b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return FromRgba(
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t),
            (byte)(a.A + (b.A - a.A) * t));
    }

    private static bool TryParseHexByte(char hi, char lo, out byte value)
    {
        if (TryParseHexNibble(hi, out var h) && TryParseHexNibble(lo, out var l))
        {
            value = (byte)((h << 4) | l);
            return true;
        }
        value = 0;
        return false;
    }

    private static bool TryParseHexNibble(char c, out byte value)
    {
        if (c is >= '0' and <= '9') { value = (byte)(c - '0'); return true; }
        if (c is >= 'a' and <= 'f') { value = (byte)(c - 'a' + 10); return true; }
        if (c is >= 'A' and <= 'F') { value = (byte)(c - 'A' + 10); return true; }
        value = 0;
        return false;
    }
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoShadow(float OffsetX, float OffsetY, float Blur, float Spread, EgoColor Color)
{
    public static EgoShadow None => default;
    public bool IsVisible => Color.A > 0 && (Blur > 0f || Spread != 0f || OffsetX != 0f || OffsetY != 0f);
}

/// <summary>
/// Stable 64-bit FNV-1a UI identity hash. Zero allocations on UTF-16 and UTF-8 spans.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoId(ulong Value)
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    public static EgoId Root => new(OffsetBasis);
    public bool IsValid => Value != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoId Hash(ReadOnlySpan<char> text, ulong seed = OffsetBasis)
    {
        var h = seed;
        foreach (var ch in text)
        {
            h ^= (byte)(ch & 0xFF);
            h *= Prime;
            if (ch > 0xFF)
            {
                h ^= (byte)(ch >> 8);
                h *= Prime;
            }
        }
        return new EgoId(h == 0 ? 1UL : h);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static EgoId HashUtf8(ReadOnlySpan<byte> utf8, ulong seed = OffsetBasis)
    {
        var h = seed;
        foreach (var b in utf8)
        {
            h ^= b;
            h *= Prime;
        }
        return new EgoId(h == 0 ? 1UL : h);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoId Combine(ReadOnlySpan<char> childKey) => Hash(childKey, Value == 0 ? OffsetBasis : Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoId CombineUtf8(ReadOnlySpan<byte> childKeyUtf8) => HashUtf8(childKeyUtf8, Value == 0 ? OffsetBasis : Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EgoId Combine(long key)
    {
        var h = Value == 0 ? OffsetBasis : Value;
        var u = unchecked((ulong)key);
        for (var i = 0; i < 8; i++)
        {
            h ^= (byte)(u & 0xFF);
            h *= Prime;
            u >>= 8;
        }
        return new EgoId(h == 0 ? 1UL : h);
    }
}

/// <summary>
/// Non-owning slice into <see cref="FrameTextArena"/>. 0 heap allocations per frame.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoTextSlice(int Offset, int Length)
{
    public static EgoTextSlice Empty => default;
    public bool IsEmpty => Length <= 0;
}
