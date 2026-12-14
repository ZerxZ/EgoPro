using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Live theme palette for EgoGui's EraScript-driven VN / Galgame widgets.
/// Defaults gracefully to <see cref="EgoOrbitalPalette"/> so every theme preset syncs automatically.
/// </summary>
public readonly record struct EgoDialogueTheme(
    EgoColor PanelTop,
    EgoColor PanelBottom,
    EgoColor PillBg,
    EgoColor PillSelected,
    EgoColor CanvasVoid,
    EgoColor BorderDim,
    EgoColor TextBright,
    EgoColor TextBody,
    EgoColor TextMuted,
    EgoColor AccentCyan,
    EgoColor AccentGold,
    EgoColor AccentRose,
    EgoColor AccentEmerald,
    EgoColor BackdropScrim)
{
    /// <summary>补偿 16:9 设计稿在窄高 expand 画布上的缩小量，保留外部字号设置。</summary>
    public static float ReadingScale(EgoVec2 viewport, float contentWidth, float minimumWidth, float limit)
    {
        float stretch = viewport.Y * 16f / (9f * MathF.Max(1f, viewport.X));
        return Math.Clamp(stretch, 1f, Math.Clamp(contentWidth / minimumWidth, 1f, limit));
    }

    public static EgoDialogueTheme FromOrbitalPalette() => new(
        PanelTop: EgoOrbitalPalette.ObsidianTop,
        PanelBottom: EgoOrbitalPalette.ObsidianBot,
        PillBg: EgoOrbitalPalette.ObsidianPill,
        PillSelected: EgoOrbitalPalette.ObsidianSelected,
        CanvasVoid: EgoOrbitalPalette.CanvasVoid,
        BorderDim: EgoOrbitalPalette.BorderDim,
        TextBright: EgoOrbitalPalette.TextBright,
        TextBody: EgoOrbitalPalette.TextBody,
        TextMuted: EgoOrbitalPalette.TextMuted,
        AccentCyan: EgoOrbitalPalette.ElectricCyan,
        AccentGold: EgoOrbitalPalette.ChampagneGold,
        AccentRose: EgoOrbitalPalette.RoseOrbit,
        AccentEmerald: EgoOrbitalPalette.EmeraldGlow,
        BackdropScrim: EgoOrbitalPalette.BackdropScrim);

    /// <summary>True when the active dialogue panel uses a light background surface (e.g. Ivory Daylight).</summary>
    public bool IsLightSurface => PanelTop.RelativeLuminance() >= 0.35f;

    /// <summary>
    /// High-contrast color for speaker name trailing characters after the accented drop-cap glyph:
    /// pure white on dark surfaces, crisp dark ink (<see cref="TextBright"/>) on light surfaces.
    /// </summary>
    public EgoColor SpeakerNameRest => IsLightSurface ? TextBright : EgoColor.White;

    /// <summary>Parses a speaker/choice accent hex and guarantees WCAG AA readability against the panel surface.</summary>
    public EgoColor ResolveReadableAccent(string? hex, EgoColor fallback)
    {
        EgoColor parsed = EgoColor.FromHex(hex ?? "", fallback);
        if (!IsLightSurface)
        {
            float maxC = MathF.Max(parsed.Rf, MathF.Max(parsed.Gf, parsed.Bf));
            float minC = MathF.Min(parsed.Rf, MathF.Min(parsed.Gf, parsed.Bf));
            float chroma = maxC - minC;
            if (parsed.RelativeLuminance() < 0.34f || chroma < 0.22f)
                parsed = EgoColor.Lerp(parsed, AccentCyan, 0.78f);
        }
        return parsed.EnsureReadableOn(PanelTop, minRatio: 4.8f);
    }
}
