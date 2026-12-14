using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EgoGui.Core;

/// <summary>Semantic typography. A host may map roles to local fonts or use its default family.</summary>
public enum EgoFontRole : byte { Default, Display, Heading, Subtitle, Body, Italic, Numeric, Rating, Serial }

public enum EgoDisplay : byte { Flex = 0, Grid = 1, None = 2 }
public enum EgoFlexDirection : byte { Row = 0, Column = 1 }
public enum EgoFlexWrap : byte { NoWrap = 0, Wrap = 1 }
public enum EgoJustify : byte { Start = 0, Center = 1, End = 2, SpaceBetween = 3, SpaceAround = 4, SpaceEvenly = 5 }
public enum EgoAlign : byte { Auto = 0, Start = 1, Center = 2, End = 3, Stretch = 4 }
public enum EgoPosition : byte { Relative = 0, Absolute = 1, Fixed = 2, Sticky = 3 }
public enum EgoOverflow : byte { Visible = 0, Hidden = 1, Scroll = 2 }
public enum EgoLengthUnit : byte { Auto = 0, Px = 1, Percent = 2, Fr = 3 }
public enum EgoTextOverflow : byte { Wrap = 0, NoWrap = 1, Ellipsis = 2 }

/// <summary>HeroUI-inspired semantic action intent variants.</summary>
public enum EgoSemanticVariant : byte
{
    Primary = 0,
    Secondary = 1,
    Tertiary = 2,
    Ghost = 3,
    Danger = 4,
    DangerSoft = 5,
    Success = 6,
    Warning = 7,
    Outline = 8,
}

/// <summary>Standard component density scale.</summary>
public enum EgoSize : byte
{
    Xs = 0,
    Sm = 1,
    Md = 2,
    Lg = 3,
}

/// <summary>HeroUI v3 layered container elevation variants.</summary>
public enum EgoSurfaceVariant : byte
{
    Default = 0,
    Secondary = 1,
    Tertiary = 2,
    Transparent = 3,
}

/// <summary>Semantic feedback intent for Alert, Toast, Badge, Meter.</summary>
public enum EgoStatusIntent : byte
{
    Neutral = 0,
    Info = 1,
    Success = 2,
    Warning = 3,
    Danger = 4,
}

/// <summary>Overlay / popover / tooltip anchor placement.</summary>
public enum EgoPlacement : byte
{
    BottomStart = 0,
    Bottom = 1,
    BottomEnd = 2,
    TopStart = 3,
    Top = 4,
    TopEnd = 5,
    Right = 6,
    Left = 7,
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoLength(EgoLengthUnit Unit, float Value)
{
    public static EgoLength Auto => new(EgoLengthUnit.Auto, 0f);
    public static EgoLength Px(float px) => new(EgoLengthUnit.Px, px);
    public static EgoLength Percent(float pct) => new(EgoLengthUnit.Percent, pct);
    public static EgoLength Fr(float fr) => new(EgoLengthUnit.Fr, fr);

    public bool IsAuto => Unit == EgoLengthUnit.Auto;
    public bool IsDefined => Unit != EgoLengthUnit.Auto;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Resolve(float referenceSize, float fallback = 0f) => Unit switch
    {
        EgoLengthUnit.Px => Value,
        EgoLengthUnit.Percent => referenceSize * (Value * 0.01f),
        _ => fallback,
    };
}

[StructLayout(LayoutKind.Sequential)]
public readonly record struct EgoGridTrack(EgoLength Min, EgoLength Max, bool IsMinMax)
{
    public static EgoGridTrack Px(float px) => new(EgoLength.Px(px), EgoLength.Px(px), false);
    public static EgoGridTrack Percent(float pct) => new(EgoLength.Percent(pct), EgoLength.Percent(pct), false);
    public static EgoGridTrack Fr(float fr) => new(EgoLength.Auto, EgoLength.Fr(fr), false);
    public static EgoGridTrack Auto => new(EgoLength.Auto, EgoLength.Auto, false);
    public static EgoGridTrack MinMax(EgoLength min, EgoLength max) => new(min, max, true);
}

[InlineArray(12)]
public struct EgoGridTrackBuffer
{
    private EgoGridTrack _element0;
}

/// <summary>
/// Inline zero-allocation grid track definition (up to 12 explicit tracks, or responsive auto-fill minmax).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EgoGridTemplate
{
    public EgoGridTrackBuffer Tracks;
    public byte Count;
    public float AutoFillMinSize; // > 0 means repeat(auto-fill, minmax(AutoFillMinSize, 1fr))

    public void Add(EgoGridTrack track)
    {
        if (Count < 12)
            Tracks[Count++] = track;
    }

    public static EgoGridTemplate RepeatFr(int columns)
    {
        var t = new EgoGridTemplate();
        var n = Math.Clamp(columns, 1, 12);
        for (var i = 0; i < n; i++)
            t.Add(EgoGridTrack.Fr(1f));
        return t;
    }

    public static EgoGridTemplate AutoFill(float minItemWidth) =>
        new() { AutoFillMinSize = MathF.Max(1f, minItemWidth) };
}

/// <summary>
/// Unmanaged, cache-friendly computed style stored directly inside <see cref="UiNodeData"/>.
/// Supports the modern CSS subset (Flexbox + Grid + Position + SDF visuals + transitions).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct EgoNodeStyle
{
    public EgoDisplay Display;
    public EgoFlexDirection FlexDirection;
    public EgoFlexWrap FlexWrap;
    public EgoJustify JustifyContent;
    public EgoAlign AlignItems;
    public EgoAlign AlignSelf;
    public EgoPosition Position;
    public EgoOverflow Overflow;

    public EgoLength Width;
    public EgoLength Height;
    public EgoLength MinWidth;
    public EgoLength MinHeight;
    public EgoLength MaxWidth;
    public EgoLength MaxHeight;
    public float AspectRatio; // > 0 enforces width / height

    public float FlexGrow;
    public float FlexShrink;
    public EgoLength FlexBasis;

    public float Gap;
    public float RowGap;
    public float ColumnGap;

    public EgoGridTemplate GridColumns;
    public EgoGridTemplate GridRows;
    public byte GridColSpan;
    public byte GridRowSpan;

    public EgoEdges Padding;
    public EgoEdges Margin;

    public EgoLength InsetTop;
    public EgoLength InsetRight;
    public EgoLength InsetBottom;
    public EgoLength InsetLeft;
    public int ZIndex;

    public EgoColor Background;
    public EgoColor HoverBackground;
    public EgoColor ActiveBackground;
    public EgoColor SelectedBackground;
    public EgoColor DisabledBackground;
    public EgoColor GradientEnd;
    public float GradientAngleDeg;

    public EgoColor BorderColor;
    public EgoColor HoverBorderColor;
    public EgoColor FocusBorderColor;
    public EgoColor SelectedBorderColor;
    public EgoColor DisabledBorderColor;
    public EgoColor InvalidBorderColor;
    public float BorderWidth;
    public EgoCornerRadii Radius;
    public EgoCornerRadii Chamfer;
    public EgoShadow Shadow;
    public float Opacity;

    public EgoColor ImageTint;
    public float RotationDeg;

    public EgoColor TextColor;
    public EgoColor DisabledTextColor;
    public float FontSize;
    public bool Bold;
    public bool Monospace;
    public EgoFontRole FontRole;
    public EgoAlign TextAlign;
    public EgoTextOverflow TextOverflow;
    public byte MaxLines;

    public float TranslateX;
    public float TranslateY;
    public float ScaleX;
    public float ScaleY;
    public float HoverScale;
    public float ActiveScale;
    public float TransitionDuration;
    public EgoEase TransitionEase;
    public float SpringStiffness;
    public float SpringDamping;

    public static EgoNodeStyle Default => new()
    {
        Display = EgoDisplay.Flex,
        FlexDirection = EgoFlexDirection.Column,
        FlexWrap = EgoFlexWrap.NoWrap,
        JustifyContent = EgoJustify.Start,
        AlignItems = EgoAlign.Stretch,
        AlignSelf = EgoAlign.Auto,
        Position = EgoPosition.Relative,
        Overflow = EgoOverflow.Visible,
        FlexShrink = 1f,
        GridColSpan = 1,
        GridRowSpan = 1,
        Opacity = 1f,
        TextColor = EgoColor.FromRgba(235, 240, 250, 255),
        FontSize = 15f,
        ScaleX = 1f,
        ScaleY = 1f,
        HoverScale = 1f,
        ActiveScale = 1f,
        TransitionDuration = 0f,
        TransitionEase = EgoEase.OutCubic,
        SpringStiffness = 320f,
        SpringDamping = 26f,
    };

    public readonly float EffectiveRowGap => RowGap > 0f ? RowGap : Gap;
    public readonly float EffectiveColGap => ColumnGap > 0f ? ColumnGap : Gap;
}

/// <summary>
/// Fast CSS custom property (--var) token table with zero-alloc lookup by EgoId.
/// </summary>
public sealed class EgoThemeVars
{
    private readonly Dictionary<EgoId, EgoColor> _colors = new(32);
    private readonly Dictionary<EgoId, float> _numbers = new(32);

    public EgoThemeVars SetColor(ReadOnlySpan<char> name, EgoColor value)
    {
        _colors[EgoId.Hash(name)] = value;
        return this;
    }

    public EgoThemeVars SetNumber(ReadOnlySpan<char> name, float value)
    {
        _numbers[EgoId.Hash(name)] = value;
        return this;
    }

    public EgoColor GetColor(ReadOnlySpan<char> name, EgoColor fallback = default) =>
        _colors.TryGetValue(EgoId.Hash(name), out var c) ? c : fallback;

    public EgoColor GetColor(EgoId id, EgoColor fallback = default) =>
        _colors.TryGetValue(id, out var c) ? c : fallback;

    public float GetNumber(ReadOnlySpan<char> name, float fallback = 0f) =>
        _numbers.TryGetValue(EgoId.Hash(name), out var v) ? v : fallback;

    public static EgoThemeVars CreateDefaultDark() => new EgoThemeVars()
        // Legacy token aliases (100% backward compatible)
        .SetColor("--bg-canvas", EgoColor.FromHex("#0F131C"))
        .SetColor("--bg-surface", EgoColor.FromHex("#182030"))
        .SetColor("--bg-card", EgoColor.FromHex("#1F2A3F"))
        .SetColor("--bg-card-hover", EgoColor.FromHex("#2A3956"))
        .SetColor("--bg-input", EgoColor.FromHex("#111724"))
        .SetColor("--border-subtle", EgoColor.FromHex("#314263"))
        .SetColor("--accent-primary", EgoColor.FromHex("#4EA8DE"))
        .SetColor("--accent-gold", EgoColor.FromHex("#E9C46A"))
        .SetColor("--text-primary", EgoColor.FromHex("#EDF2FA"))
        .SetColor("--text-muted", EgoColor.FromHex("#92A4C4"))
        // HeroUI v3 layered Surface & Overlay tokens + paired foregrounds
        .SetColor("--background", EgoColor.FromHex("#0D111A"))
        .SetColor("--foreground", EgoColor.FromHex("#EDF2FA"))
        .SetColor("--surface", EgoColor.FromHex("#161E2E"))
        .SetColor("--surface-foreground", EgoColor.FromHex("#EDF2FA"))
        .SetColor("--surface-secondary", EgoColor.FromHex("#1E293D"))
        .SetColor("--surface-tertiary", EgoColor.FromHex("#26354E"))
        .SetColor("--overlay", EgoColor.FromHex("#1A2438"))
        .SetColor("--overlay-foreground", EgoColor.FromHex("#F4F8FF"))
        .SetColor("--scrim", EgoColor.FromRgba(6, 10, 18, 178))
        .SetColor("--default", EgoColor.FromHex("#24324A"))
        .SetColor("--default-hover", EgoColor.FromHex("#314464"))
        .SetColor("--default-foreground", EgoColor.FromHex("#EDF2FA"))
        .SetColor("--accent", EgoColor.FromHex("#3B82F6"))
        .SetColor("--accent-hover", EgoColor.FromHex("#60A5FA"))
        .SetColor("--accent-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--accent-soft", EgoColor.FromRgba(59, 130, 246, 42))
        .SetColor("--success", EgoColor.FromHex("#10B981"))
        .SetColor("--success-foreground", EgoColor.FromHex("#06261B"))
        .SetColor("--success-soft", EgoColor.FromRgba(16, 185, 129, 38))
        .SetColor("--warning", EgoColor.FromHex("#F59E0B"))
        .SetColor("--warning-foreground", EgoColor.FromHex("#261602"))
        .SetColor("--warning-soft", EgoColor.FromRgba(245, 158, 11, 38))
        .SetColor("--danger", EgoColor.FromHex("#EF4444"))
        .SetColor("--danger-hover", EgoColor.FromHex("#F87171"))
        .SetColor("--danger-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--danger-soft", EgoColor.FromRgba(239, 68, 68, 42))
        .SetColor("--info", EgoColor.FromHex("#38BDF8"))
        .SetColor("--info-foreground", EgoColor.FromHex("#042230"))
        .SetColor("--info-soft", EgoColor.FromRgba(56, 189, 248, 38))
        .SetColor("--muted", EgoColor.FromHex("#92A4C4"))
        .SetColor("--field", EgoColor.FromHex("#111724"))
        .SetColor("--field-foreground", EgoColor.FromHex("#EDF2FA"))
        .SetColor("--field-placeholder", EgoColor.FromHex("#64748B"))
        .SetColor("--field-border", EgoColor.FromHex("#334566"))
        .SetColor("--border", EgoColor.FromHex("#314263"))
        .SetColor("--border-hover", EgoColor.FromHex("#5372A6"))
        .SetColor("--focus-ring", EgoColor.FromHex("#60A5FA"))
        .SetColor("--separator", EgoColor.FromRgba(148, 163, 184, 52))
        .SetNumber("--radius-xs", 4f)
        .SetNumber("--radius-sm", 6f)
        .SetNumber("--radius-md", 10f)
        .SetNumber("--radius-lg", 14f)
        .SetNumber("--radius-full", 9999f)
        .SetNumber("--space-xs", 4f)
        .SetNumber("--space-sm", 6f)
        .SetNumber("--space-md", 12f)
        .SetNumber("--space-lg", 16f);

    public static EgoThemeVars CreateDefaultLight() => new EgoThemeVars()
        .SetColor("--bg-canvas", EgoColor.FromHex("#F4F6FA"))
        .SetColor("--bg-surface", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--bg-card", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--bg-card-hover", EgoColor.FromHex("#EEF2F8"))
        .SetColor("--bg-input", EgoColor.FromHex("#F8FAFC"))
        .SetColor("--border-subtle", EgoColor.FromHex("#CBD5E1"))
        .SetColor("--accent-primary", EgoColor.FromHex("#2563EB"))
        .SetColor("--accent-gold", EgoColor.FromHex("#D97706"))
        .SetColor("--text-primary", EgoColor.FromHex("#0F172A"))
        .SetColor("--text-muted", EgoColor.FromHex("#64748B"))
        .SetColor("--background", EgoColor.FromHex("#F4F6FA"))
        .SetColor("--foreground", EgoColor.FromHex("#0F172A"))
        .SetColor("--surface", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--surface-foreground", EgoColor.FromHex("#0F172A"))
        .SetColor("--surface-secondary", EgoColor.FromHex("#F1F5F9"))
        .SetColor("--surface-tertiary", EgoColor.FromHex("#E2E8F0"))
        .SetColor("--overlay", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--overlay-foreground", EgoColor.FromHex("#0F172A"))
        .SetColor("--scrim", EgoColor.FromRgba(15, 23, 42, 128))
        .SetColor("--default", EgoColor.FromHex("#E2E8F0"))
        .SetColor("--default-hover", EgoColor.FromHex("#CBD5E1"))
        .SetColor("--default-foreground", EgoColor.FromHex("#0F172A"))
        .SetColor("--accent", EgoColor.FromHex("#2563EB"))
        .SetColor("--accent-hover", EgoColor.FromHex("#1D4ED8"))
        .SetColor("--accent-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--accent-soft", EgoColor.FromRgba(37, 99, 235, 28))
        .SetColor("--success", EgoColor.FromHex("#059669"))
        .SetColor("--success-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--success-soft", EgoColor.FromRgba(5, 150, 105, 28))
        .SetColor("--warning", EgoColor.FromHex("#D97706"))
        .SetColor("--warning-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--warning-soft", EgoColor.FromRgba(217, 119, 6, 28))
        .SetColor("--danger", EgoColor.FromHex("#DC2626"))
        .SetColor("--danger-hover", EgoColor.FromHex("#B91C1C"))
        .SetColor("--danger-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--danger-soft", EgoColor.FromRgba(220, 38, 38, 28))
        .SetColor("--info", EgoColor.FromHex("#0284C7"))
        .SetColor("--info-foreground", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--info-soft", EgoColor.FromRgba(2, 132, 199, 28))
        .SetColor("--muted", EgoColor.FromHex("#64748B"))
        .SetColor("--field", EgoColor.FromHex("#FFFFFF"))
        .SetColor("--field-foreground", EgoColor.FromHex("#0F172A"))
        .SetColor("--field-placeholder", EgoColor.FromHex("#94A3B8"))
        .SetColor("--field-border", EgoColor.FromHex("#CBD5E1"))
        .SetColor("--border", EgoColor.FromHex("#CBD5E1"))
        .SetColor("--border-hover", EgoColor.FromHex("#94A3B8"))
        .SetColor("--focus-ring", EgoColor.FromHex("#2563EB"))
        .SetColor("--separator", EgoColor.FromRgba(15, 23, 42, 32))
        .SetNumber("--radius-xs", 4f)
        .SetNumber("--radius-sm", 6f)
        .SetNumber("--radius-md", 10f)
        .SetNumber("--radius-lg", 14f)
        .SetNumber("--radius-full", 9999f)
        .SetNumber("--space-xs", 4f)
        .SetNumber("--space-sm", 6f)
        .SetNumber("--space-md", 12f)
        .SetNumber("--space-lg", 16f);

    public static EgoThemeVars CreateCyberNeon() => CreateDefaultDark()
        .SetColor("--background", EgoColor.FromHex("#070B14"))
        .SetColor("--surface", EgoColor.FromHex("#0D1526"))
        .SetColor("--surface-secondary", EgoColor.FromHex("#132038"))
        .SetColor("--surface-tertiary", EgoColor.FromHex("#1B2D4F"))
        .SetColor("--overlay", EgoColor.FromHex("#0F1A2E"))
        .SetColor("--accent", EgoColor.FromHex("#A3E635"))
        .SetColor("--accent-hover", EgoColor.FromHex("#BEF264"))
        .SetColor("--accent-foreground", EgoColor.FromHex("#0A1304"))
        .SetColor("--accent-soft", EgoColor.FromRgba(163, 230, 53, 38))
        .SetColor("--accent-primary", EgoColor.FromHex("#38BDF8"))
        .SetColor("--focus-ring", EgoColor.FromHex("#A3E635"))
        .SetColor("--border", EgoColor.FromHex("#2A4268"))
        .SetColor("--border-hover", EgoColor.FromHex("#38BDF8"));

    public EgoColor ResolveSurfaceColor(EgoSurfaceVariant variant) => variant switch
    {
        EgoSurfaceVariant.Default => GetColor("--surface", GetColor("--bg-surface", EgoColor.FromHex("#161E2E"))),
        EgoSurfaceVariant.Secondary => GetColor("--surface-secondary", GetColor("--bg-card", EgoColor.FromHex("#1E293D"))),
        EgoSurfaceVariant.Tertiary => GetColor("--surface-tertiary", GetColor("--bg-card-hover", EgoColor.FromHex("#26354E"))),
        _ => EgoColor.Transparent,
    };

    public void ResolveVariantColors(
        EgoSemanticVariant variant,
        out EgoColor bg,
        out EgoColor hoverBg,
        out EgoColor activeBg,
        out EgoColor fg,
        out EgoColor border)
    {
        var borderDefault = GetColor("--border", GetColor("--border-subtle", EgoColor.FromHex("#314263")));
        switch (variant)
        {
            case EgoSemanticVariant.Primary:
                bg = GetColor("--accent", GetColor("--accent-primary", EgoColor.FromHex("#3B82F6")));
                hoverBg = GetColor("--accent-hover", EgoColor.Lerp(bg, EgoColor.White, 0.16f));
                activeBg = EgoColor.Lerp(bg, EgoColor.Black, 0.16f);
                fg = GetColor("--accent-foreground", EgoColor.White);
                border = EgoColor.Transparent;
                break;
            case EgoSemanticVariant.Secondary:
                bg = GetColor("--default", GetColor("--bg-card", EgoColor.FromHex("#24324A")));
                hoverBg = GetColor("--default-hover", GetColor("--bg-card-hover", EgoColor.FromHex("#314464")));
                activeBg = EgoColor.Lerp(bg, EgoColor.White, 0.12f);
                fg = GetColor("--default-foreground", GetColor("--foreground", EgoColor.White));
                border = borderDefault;
                break;
            case EgoSemanticVariant.Tertiary:
                bg = GetColor("--surface-secondary", EgoColor.FromHex("#1E293D"));
                hoverBg = GetColor("--surface-tertiary", EgoColor.FromHex("#26354E"));
                activeBg = GetColor("--default", EgoColor.FromHex("#24324A"));
                fg = GetColor("--foreground", EgoColor.White);
                border = EgoColor.Transparent;
                break;
            case EgoSemanticVariant.Ghost:
                bg = EgoColor.Transparent;
                hoverBg = GetColor("--surface-secondary", EgoColor.FromRgba(255, 255, 255, 20));
                activeBg = GetColor("--surface-tertiary", EgoColor.FromRgba(255, 255, 255, 36));
                fg = GetColor("--foreground", EgoColor.White);
                border = EgoColor.Transparent;
                break;
            case EgoSemanticVariant.Outline:
                bg = EgoColor.Transparent;
                hoverBg = GetColor("--surface-secondary", EgoColor.FromRgba(255, 255, 255, 16));
                activeBg = GetColor("--surface-tertiary", EgoColor.FromRgba(255, 255, 255, 32));
                fg = GetColor("--foreground", EgoColor.White);
                border = borderDefault;
                break;
            case EgoSemanticVariant.Danger:
                bg = GetColor("--danger", EgoColor.FromHex("#EF4444"));
                hoverBg = GetColor("--danger-hover", EgoColor.Lerp(bg, EgoColor.White, 0.14f));
                activeBg = EgoColor.Lerp(bg, EgoColor.Black, 0.18f);
                fg = GetColor("--danger-foreground", EgoColor.White);
                border = EgoColor.Transparent;
                break;
            case EgoSemanticVariant.DangerSoft:
                bg = GetColor("--danger-soft", EgoColor.FromRgba(239, 68, 68, 42));
                hoverBg = EgoColor.FromRgba(239, 68, 68, 68);
                activeBg = EgoColor.FromRgba(239, 68, 68, 96);
                fg = GetColor("--danger", EgoColor.FromHex("#F87171"));
                border = GetColor("--danger", EgoColor.FromHex("#EF4444")).WithAlpha(0.45f);
                break;
            case EgoSemanticVariant.Success:
                bg = GetColor("--success", EgoColor.FromHex("#10B981"));
                hoverBg = EgoColor.Lerp(bg, EgoColor.White, 0.15f);
                activeBg = EgoColor.Lerp(bg, EgoColor.Black, 0.15f);
                fg = GetColor("--success-foreground", EgoColor.White);
                border = EgoColor.Transparent;
                break;
            case EgoSemanticVariant.Warning:
                bg = GetColor("--warning", EgoColor.FromHex("#F59E0B"));
                hoverBg = EgoColor.Lerp(bg, EgoColor.White, 0.15f);
                activeBg = EgoColor.Lerp(bg, EgoColor.Black, 0.15f);
                fg = GetColor("--warning-foreground", EgoColor.Black);
                border = EgoColor.Transparent;
                break;
            default:
                bg = GetColor("--default", EgoColor.FromHex("#24324A"));
                hoverBg = GetColor("--default-hover", EgoColor.FromHex("#314464"));
                activeBg = bg;
                fg = GetColor("--foreground", EgoColor.White);
                border = borderDefault;
                break;
        }
    }

    public void ResolveIntentColors(
        EgoStatusIntent intent,
        out EgoColor accent,
        out EgoColor softBg,
        out EgoColor onAccent,
        out EgoColor border)
    {
        switch (intent)
        {
            case EgoStatusIntent.Info:
                accent = GetColor("--info", EgoColor.FromHex("#38BDF8"));
                softBg = GetColor("--info-soft", EgoColor.FromRgba(56, 189, 248, 36));
                onAccent = GetColor("--info-foreground", EgoColor.Black);
                border = accent.WithAlpha(0.55f);
                break;
            case EgoStatusIntent.Success:
                accent = GetColor("--success", EgoColor.FromHex("#10B981"));
                softBg = GetColor("--success-soft", EgoColor.FromRgba(16, 185, 129, 36));
                onAccent = GetColor("--success-foreground", EgoColor.Black);
                border = accent.WithAlpha(0.55f);
                break;
            case EgoStatusIntent.Warning:
                accent = GetColor("--warning", EgoColor.FromHex("#F59E0B"));
                softBg = GetColor("--warning-soft", EgoColor.FromRgba(245, 158, 11, 36));
                onAccent = GetColor("--warning-foreground", EgoColor.Black);
                border = accent.WithAlpha(0.55f);
                break;
            case EgoStatusIntent.Danger:
                accent = GetColor("--danger", EgoColor.FromHex("#EF4444"));
                softBg = GetColor("--danger-soft", EgoColor.FromRgba(239, 68, 68, 38));
                onAccent = GetColor("--danger-foreground", EgoColor.White);
                border = accent.WithAlpha(0.6f);
                break;
            default:
                accent = GetColor("--muted", EgoColor.FromHex("#92A4C4"));
                softBg = GetColor("--surface-secondary", EgoColor.FromHex("#1E293D"));
                onAccent = GetColor("--foreground", EgoColor.White);
                border = GetColor("--border", EgoColor.FromHex("#314263"));
                break;
        }
    }
}

/// <summary>
/// Critically/under-damped spring physics solver for zero-boilerplate micro-interactions.
/// </summary>
public static class EgoSpring
{
    public static bool Step(ref float value, ref float velocity, float target, float stiffness, float damping, float dt)
    {
        dt = Math.Clamp(dt, 0.0001f, 0.05f);
        var force = (target - value) * stiffness;
        var damp = velocity * damping;
        velocity += (force - damp) * dt;
        value += velocity * dt;

        if (MathF.Abs(target - value) < 0.001f && MathF.Abs(velocity) < 0.001f)
        {
            value = target;
            velocity = 0f;
            return false; // converged
        }
        return true; // still animating
    }
}
