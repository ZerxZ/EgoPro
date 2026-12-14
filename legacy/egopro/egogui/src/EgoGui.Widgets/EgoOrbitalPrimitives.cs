using System.Runtime.CompilerServices;
using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Live theme-synchronized Obsidian + Orbital Ring palette tokens (100% original procedural aesthetic).
/// Automatically synced whenever the host switches global themes so Exploration, Overworld Map,
/// Dossier, and Lobby/Deck/Studio share one unified visual language in real time.
/// </summary>
public static class EgoOrbitalPalette
{
    public static EgoColor CanvasVoid = EgoColor.FromHex("#0A1024");
    public static EgoColor ObsidianTop = EgoColor.FromRgba(12, 19, 38, 224);
    public static EgoColor ObsidianBot = EgoColor.FromRgba(19, 30, 56, 234);
    public static EgoColor ObsidianElevated = EgoColor.FromRgba(24, 36, 66, 238);
    public static EgoColor ObsidianPill = EgoColor.FromRgba(15, 24, 46, 224);
    public static EgoColor ObsidianPillAlt = EgoColor.FromRgba(24, 38, 68, 236);
    public static EgoColor ObsidianSelected = EgoColor.FromRgba(28, 44, 78, 242);
    public static EgoColor BackdropScrim = EgoColor.FromRgba(6, 10, 22, 232);

    public static EgoColor ElectricCyan = EgoColor.FromHex("#38E1FF");
    public static EgoColor SoftCyan = EgoColor.FromHex("#7BE8FF");
    public static EgoColor ChampagneGold = EgoColor.FromHex("#E6C682");
    public static EgoColor WarmGold = EgoColor.FromHex("#F5D99A");
    public static EgoColor EmeraldGlow = EgoColor.FromHex("#4ADEB8");
    public static EgoColor RoseOrbit = EgoColor.FromHex("#E68BB8");
    public static EgoColor AlertCrimson = EgoColor.FromHex("#F26D7D");

    public static EgoColor BorderDim = EgoColor.FromRgba(123, 232, 255, 68);
    public static EgoColor BorderCyan = EgoColor.FromRgba(56, 225, 255, 148);
    public static EgoColor BorderGold = EgoColor.FromRgba(230, 198, 130, 165);
    public static EgoColor TrackRing = EgoColor.FromRgba(34, 48, 76, 156);

    public static EgoColor TextBright = EgoColor.FromHex("#F2F7FF");
    public static EgoColor TextBody = EgoColor.FromHex("#CBD8EC");
    public static EgoColor TextMuted = EgoColor.FromHex("#8497B8");
    public static EgoColor TextDim = EgoColor.FromHex("#5A6C8D");

    public static void ApplyPalette(
        EgoColor canvasVoid,
        EgoColor surfaceTop,
        EgoColor surfaceBot,
        EgoColor elevated,
        EgoColor pill,
        EgoColor pillHover,
        EgoColor selectedSurface,
        EgoColor scrim,
        EgoColor primaryAccent,
        EgoColor softAccent,
        EgoColor gold,
        EgoColor emerald,
        EgoColor rose,
        EgoColor danger,
        EgoColor borderDim,
        EgoColor trackRing,
        EgoColor textBright,
        EgoColor textBody,
        EgoColor textMuted,
        EgoColor textDim)
    {
        CanvasVoid = canvasVoid;
        ObsidianTop = surfaceTop;
        ObsidianBot = surfaceBot;
        ObsidianElevated = elevated;
        ObsidianPill = pill;
        ObsidianPillAlt = pillHover;
        ObsidianSelected = selectedSurface;
        BackdropScrim = scrim;

        ElectricCyan = primaryAccent;
        SoftCyan = softAccent;
        ChampagneGold = gold;
        WarmGold = EgoColor.Lerp(gold, EgoColor.White, 0.22f);
        EmeraldGlow = emerald;
        RoseOrbit = rose;
        AlertCrimson = danger;

        BorderDim = borderDim;
        BorderCyan = primaryAccent.WithAlpha(0.62f);
        BorderGold = gold.WithAlpha(0.68f);
        TrackRing = trackRing;

        TextBright = textBright;
        TextBody = textBody;
        TextMuted = textMuted;
        TextDim = textDim;
    }
}

/// <summary>Zero-GC interaction return value for Orbital Ring primitives.</summary>
public readonly record struct EgoOrbitalResult(
    bool Hovered,
    bool PressedDown,
    bool Clicked,
    float Scale,
    float HoverProgress);

/// <summary>Zero-GC descriptor for one sector in <see cref="EgoOrbitalPrimitives.DrawRadialMenu"/>.</summary>
public readonly struct EgoRadialItem
{
    public readonly int CommandCode;
    public readonly string Label;
    public readonly string CodeText;
    public readonly ulong IconTextureId;
    public readonly EgoColor AccentColor;
    public readonly bool Enabled;

    public EgoRadialItem(int commandCode, string label, string codeText, ulong iconTextureId, EgoColor accentColor, bool enabled = true)
    {
        CommandCode = commandCode;
        Label = label;
        CodeText = codeText;
        IconTextureId = iconTextureId;
        AccentColor = accentColor;
        Enabled = enabled;
    }
}

/// <summary>Zero-GC descriptor for one tile in <see cref="EgoOrbitalPrimitives.DrawRadarMinimap"/>.</summary>
public readonly struct EgoRadarCell
{
    public readonly int GridX;
    public readonly int GridY;
    public readonly bool Exists;
    public readonly bool IsVisited;
    public readonly bool IsRevealed;
    public readonly bool IsCurrent;
    public readonly bool IsAdjacent;
    public readonly int NpcCount;
    public readonly bool HasIncident;
    public readonly bool IsUrgentIncident;
    public readonly string MarkerGlyph;
    public readonly string RoomName;
    public readonly EgoColor AccentColor;

    public EgoRadarCell(
        int gridX,
        int gridY,
        bool exists,
        bool isVisited,
        bool isRevealed,
        bool isCurrent,
        bool isAdjacent,
        int npcCount,
        bool hasIncident,
        bool isUrgentIncident,
        string markerGlyph,
        string roomName,
        EgoColor accentColor)
    {
        GridX = gridX;
        GridY = gridY;
        Exists = exists;
        IsVisited = isVisited;
        IsRevealed = isRevealed;
        IsCurrent = isCurrent;
        IsAdjacent = isAdjacent;
        NpcCount = npcCount;
        HasIncident = hasIncident;
        IsUrgentIncident = isUrgentIncident;
        MarkerGlyph = markerGlyph;
        RoomName = roomName;
        AccentColor = accentColor;
    }
}

/// <summary>
/// Zero-GC Orbital Ring UI primitive renderer for <see cref="EgoUi"/> / <see cref="EgoDrawBuffer"/>:
/// implements <c>DrawRoundedPanel</c>, <c>DrawRingGauge</c>, <c>DrawOrbitalBadge</c>,
/// <c>DrawPillButton</c>, <c>DrawRadialMenu</c>, and <c>DrawRadarMinimap</c> directly on low-level draw commands.
/// </summary>
public static class EgoOrbitalPrimitives
{
    private const float HalfPi = MathF.PI * 0.5f;
    private const float TwoPi = MathF.PI * 2f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static EgoRect ScaleAboutCenter(EgoRect r, float scale)
    {
        if (MathF.Abs(scale - 1f) < 0.0005f)
            return r;
        float nw = r.Width * scale;
        float nh = r.Height * scale;
        return new EgoRect(r.X + (r.Width - nw) * 0.5f, r.Y + (r.Height - nh) * 0.5f, nw, nh);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static EgoColor ScaleAlpha(EgoColor c, float alphaMul) =>
        alphaMul >= 0.999f ? c : c.WithAlpha(c.Af * Math.Clamp(alphaMul, 0f, 1f));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool PointInCircle(EgoVec2 p, EgoVec2 center, float radius)
    {
        float dx = p.X - center.X;
        float dy = p.Y - center.Y;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>
    /// Draws a Deep Obsidian translucent large-radius panel with Frost Grain, 1px luminous border,
    /// and optional interactive hover/press feedback.
    /// </summary>
    public static void DrawRoundedPanel(
        EgoUi ui,
        EgoRect rect,
        float radius = 18f,
        EgoColor? fillTop = null,
        EgoColor? fillBot = null,
        EgoColor? borderColor = null,
        EgoColor? glowColor = null,
        float borderWidth = 1f,
        float frostStrength = 0.16f,
        float hoverProgress = 0f,
        float pressProgress = 0f,
        float rippleProgress = 0f,
        float rippleOriginX = 0.5f,
        float rippleOriginY = 0.5f,
        float opacity = 1f,
        int zIndex = 0)
    {
        if (rect.IsEmpty || opacity <= 0.005f)
            return;

        EgoColor top = ScaleAlpha(fillTop ?? EgoOrbitalPalette.ObsidianTop, opacity);
        EgoColor bot = ScaleAlpha(fillBot ?? EgoOrbitalPalette.ObsidianBot, opacity);
        EgoColor bd = ScaleAlpha(borderColor ?? EgoOrbitalPalette.BorderDim, opacity);
        EgoColor glow = ScaleAlpha(glowColor ?? EgoOrbitalPalette.ElectricCyan, opacity);

        ui.DrawBuffer.AddOrbitalPanel(
            bounds: rect,
            radius: EgoCornerRadii.All(radius),
            fillColor: top,
            gradEndColor: bot,
            borderColor: bd,
            glowColor: glow,
            borderWidth: borderWidth,
            gradAngleDeg: 90f,
            frostStrength: frostStrength,
            grainAmount: 0.022f,
            hoverProgress: hoverProgress,
            pressProgress: pressProgress,
            rippleProgress: rippleProgress,
            rippleOriginX: rippleOriginX,
            rippleOriginY: rippleOriginY,
            zIndex: zIndex);
    }

    /// <summary>
    /// Draws a Lucide icon seated inside a subtle luminous orbital halo pad (light-cyan or crisp-white tint).
    /// </summary>
    public static void DrawIconWithOrbitalHalo(
        EgoUi ui,
        EgoVec2 center,
        float haloDiameter,
        ulong iconTextureId,
        EgoColor haloColor,
        float iconScale = 0.56f,
        float opacity = 1f,
        int zIndex = 0)
    {
        if (haloDiameter <= 2f || opacity <= 0.005f)
            return;

        float r = haloDiameter * 0.5f;
        var haloRect = new EgoRect(center.X - r, center.Y - r, haloDiameter, haloDiameter);
        ui.DrawBuffer.AddOrbitalRing(
            bounds: haloRect,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(haloColor.WithAlpha(0.16f), opacity),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(haloColor.WithAlpha(0.45f), opacity),
            outerRadiusRatio: 0.48f,
            thicknessPx: 1.2f,
            sweepSpeed: 0.25f,
            sweepIntensity: 0.20f,
            zIndex: zIndex);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: haloRect,
            mode: EgoOrbitalRingMode.HollowRing,
            fillColor: ScaleAlpha(haloColor.WithAlpha(0.55f), opacity),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(haloColor, opacity),
            outerRadiusRatio: 0.48f,
            thicknessPx: 1.15f,
            sweepSpeed: 0.35f,
            sweepIntensity: 0.28f,
            zIndex: zIndex);

        if (iconTextureId != 0UL)
        {
            float isz = haloDiameter * iconScale;
            var iconRect = new EgoRect(center.X - isz * 0.5f, center.Y - isz * 0.5f, isz, isz);
            ui.DrawBuffer.AddImage(iconRect, iconTextureId, EgoColor.White.WithAlpha(opacity), default, zIndex);
        }
    }

    /// <summary>
    /// Draws an analytical Orbital Ring Gauge / Clock Dial:
    /// optional outer segmented ticks + variable progress arc with round endcaps + center dual-typography numeric readout.
    /// </summary>
    public static void DrawRingGauge(
        EgoUi ui,
        EgoRect squareRect,
        float fillRatio,
        EgoColor arcColor,
        EgoColor glowColor,
        ReadOnlySpan<char> primaryText,
        ReadOnlySpan<char> secondaryText,
        float thicknessPx = 5.5f,
        float startAngleRad = -HalfPi,
        float rotationAngleRad = 0f,
        bool drawOuterTicks = true,
        int tickCount = 24,
        float primaryFontSize = 15f,
        float secondaryFontSize = 10f,
        ulong centerIconTextureId = 0UL,
        float hoverGlow = 0f,
        float rippleProgress = 0f,
        float opacity = 1f,
        int zIndex = 0)
    {
        if (squareRect.IsEmpty || opacity <= 0.005f)
            return;

        float dim = MathF.Min(squareRect.Width, squareRect.Height);
        var sq = new EgoRect(
            squareRect.X + (squareRect.Width - dim) * 0.5f,
            squareRect.Y + (squareRect.Height - dim) * 0.5f,
            dim,
            dim);

        // Dark frosted obsidian inner disc
        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(EgoOrbitalPalette.ObsidianTop.WithAlpha(0.86f), opacity),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(arcColor.WithAlpha(0.32f), opacity),
            outerRadiusRatio: 0.43f,
            thicknessPx: 1.5f,
            sweepIntensity: 0.12f,
            hoverGlow: hoverGlow,
            zIndex: zIndex);

        // Optional precision outer tick ring
        if (drawOuterTicks && dim >= 48f)
        {
            ui.DrawBuffer.AddOrbitalRing(
                bounds: sq,
                mode: EgoOrbitalRingMode.SegmentedTicks,
                fillColor: ScaleAlpha(arcColor.WithAlpha(0.52f), opacity),
                trackColor: ScaleAlpha(EgoOrbitalPalette.TrackRing.WithAlpha(0.55f), opacity),
                glowColor: ScaleAlpha(glowColor.WithAlpha(0.75f), opacity),
                outerRadiusRatio: 0.495f,
                thicknessPx: MathF.Max(1.6f, dim * 0.025f),
                startAngleRad: startAngleRad,
                fillRatio: Math.Clamp(fillRatio, 0f, 1f),
                segmentCount: tickCount,
                dashRatio: 0.46f,
                rotationAngleRad: 0f,
                sweepSpeed: 0.55f,
                sweepIntensity: 0.30f,
                hoverGlow: hoverGlow,
                zIndex: zIndex);
        }

        // Main analytical progress arc with round endcaps & tip halo
        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.ProgressArc,
            fillColor: ScaleAlpha(arcColor, opacity),
            trackColor: ScaleAlpha(EgoOrbitalPalette.TrackRing, opacity),
            glowColor: ScaleAlpha(glowColor, opacity),
            outerRadiusRatio: drawOuterTicks ? 0.44f : 0.47f,
            thicknessPx: thicknessPx,
            startAngleRad: startAngleRad,
            fillRatio: Math.Clamp(fillRatio, 0f, 1f),
            rotationAngleRad: rotationAngleRad,
            sweepSpeed: 0.90f,
            sweepIntensity: 0.46f,
            hoverGlow: hoverGlow,
            rippleProgress: rippleProgress,
            zIndex: zIndex);

        // Center typography (crisp monospace numbers + delicate CJK label)
        if (centerIconTextureId != 0UL && primaryText.IsEmpty)
        {
            float isz = dim * 0.38f;
            var ir = new EgoRect(sq.Center.X - isz * 0.5f, sq.Center.Y - isz * 0.5f, isz, isz);
            ui.DrawBuffer.AddImage(ir, centerIconTextureId, EgoColor.White.WithAlpha(opacity), default, zIndex);
            return;
        }

        if (!primaryText.IsEmpty)
        {
            var slice = ui.TextArena.Alloc(primaryText);
            float yOff = secondaryText.IsEmpty ? 0f : -dim * 0.11f;
            var tr = new EgoRect(sq.X + 4f, sq.Center.Y - primaryFontSize * 0.72f + yOff, sq.Width - 8f, primaryFontSize * 1.45f);
            ui.DrawBuffer.AddText(
                tr,
                slice,
                primaryFontSize,
                ScaleAlpha(EgoOrbitalPalette.TextBright, opacity),
                bold: true,
                zIndex: zIndex,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1,
                monospace: true);
        }

        if (!secondaryText.IsEmpty)
        {
            var subSlice = ui.TextArena.Alloc(secondaryText);
            float yOff = primaryText.IsEmpty ? 0f : dim * 0.14f;
            var sr = new EgoRect(sq.X + 4f, sq.Center.Y - secondaryFontSize * 0.65f + yOff, sq.Width - 8f, secondaryFontSize * 1.4f);
            ui.DrawBuffer.AddText(
                sr,
                subSlice,
                secondaryFontSize,
                ScaleAlpha(EgoOrbitalPalette.TextMuted, opacity),
                bold: false,
                zIndex: zIndex,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1,
                monospace: false);
        }
    }

    /// <summary>
    /// Draws a Circular Avatar Medallion + Outer Favorability Orbital Ring + Optional Rotating Selected Cyan Orbit.
    /// Supports zero-GC hover (1.03x), press (0.97x), concentric starlight ripple, and staggered 0.03s entrance.
    /// </summary>
    public static EgoOrbitalResult DrawOrbitalBadge(
        EgoUi ui,
        EgoOrbitalMotionPool motion,
        EgoId id,
        EgoRect slotRect,
        ReadOnlySpan<char> label,
        ReadOnlySpan<char> monogram,
        float favorRatio,
        EgoColor accentColor,
        bool selected,
        bool isCompanion,
        bool isLeadPartner,
        ulong avatarTextureId,
        ulong fallbackIconId,
        int staggerIndex,
        bool inputBlocked = false,
        int zIndex = 0)
    {
        var input = ui.Input;
        float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

        float badgeDiam = MathF.Min(slotRect.Width - 6f, MathF.Max(34f, slotRect.Height - 20f));
        EgoVec2 circleCenter = new(slotRect.Center.X, slotRect.Y + badgeDiam * 0.5f + 2f);

        bool hovered = !inputBlocked && (slotRect.Contains(input.PointerPos) || PointInCircle(input.PointerPos, circleCenter, badgeDiam * 0.55f));
        bool down = hovered && input.PointerDown;
        bool justPressed = hovered && input.PointerPressed;
        bool clicked = ui.TryConsumePointerRelease(hovered);

        float relX = slotRect.Width > 1f ? (input.PointerPos.X - slotRect.X) / slotRect.Width : 0.5f;
        float relY = slotRect.Height > 1f ? (input.PointerPos.Y - slotRect.Y) / slotRect.Height : 0.5f;

        ref EgoOrbitalElemState st = ref motion.Step(
            id,
            hovered,
            down,
            justPressed,
            relX,
            relY,
            staggerIndex,
            dt,
            baseRingSpeed: selected ? 0.85f : 0.22f,
            hoverRingBoost: 1.55f,
            forceSelectedSpin: selected);

        float alpha = st.ComputeEnterAlpha();
        float slideY = st.ComputeEnterOffsetY(12f);
        float scale = st.ComputeScale();
        if (alpha <= 0.01f)
            return new EgoOrbitalResult(hovered, down, clicked, scale, st.HoverProgress);

        float scaledDiam = badgeDiam * scale;
        EgoVec2 drawCenter = new(circleCenter.X, circleCenter.Y + slideY);
        var orbRect = new EgoRect(drawCenter.X - scaledDiam * 0.5f, drawCenter.Y - scaledDiam * 0.5f, scaledDiam, scaledDiam);

        // Selected outer rotating electric-cyan dashed star-orbit ring
        if (selected || st.HoverProgress > 0.05f)
        {
            float outerD = scaledDiam + 10f;
            var outerRect = new EgoRect(drawCenter.X - outerD * 0.5f, drawCenter.Y - outerD * 0.5f, outerD, outerD);
            float orbitAlpha = selected ? 0.92f : (0.55f * st.HoverProgress);
            EgoColor orbitCol = selected ? EgoOrbitalPalette.ElectricCyan : accentColor;
            ui.DrawBuffer.AddOrbitalRing(
                bounds: outerRect,
                mode: EgoOrbitalRingMode.OrbitalDashed,
                fillColor: ScaleAlpha(orbitCol, alpha * orbitAlpha),
                trackColor: EgoColor.Transparent,
                glowColor: ScaleAlpha(EgoOrbitalPalette.SoftCyan, alpha * orbitAlpha),
                outerRadiusRatio: 0.49f,
                thicknessPx: selected ? 1.8f : 1.3f,
                segmentCount: 16f,
                dashRatio: 0.55f,
                rotationAngleRad: st.RingAngle,
                sweepSpeed: 0.85f,
                sweepIntensity: 0.45f,
                hoverGlow: selected ? MathF.Max(0.65f, st.HoverProgress) : st.HoverProgress,
                zIndex: zIndex);
        }

        // Inner dark obsidian avatar medallion
        ui.DrawBuffer.AddOrbitalRing(
            bounds: orbRect,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(EgoOrbitalPalette.ObsidianElevated, alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(accentColor.WithAlpha(0.45f), alpha),
            outerRadiusRatio: 0.41f,
            thicknessPx: 1.5f,
            hoverGlow: selected ? MathF.Max(0.5f, st.HoverProgress) : st.HoverProgress,
            rippleProgress: st.RippleProgress,
            zIndex: zIndex);

        // Outer favorability progress ring
        EgoColor ringColor = selected ? EgoOrbitalPalette.ElectricCyan : accentColor;
        EgoColor glowCol = selected ? EgoOrbitalPalette.SoftCyan : EgoOrbitalPalette.ChampagneGold;
        ui.DrawBuffer.AddOrbitalRing(
            bounds: orbRect,
            mode: EgoOrbitalRingMode.ProgressArc,
            fillColor: ScaleAlpha(ringColor, alpha),
            trackColor: ScaleAlpha(EgoOrbitalPalette.TrackRing, alpha),
            glowColor: ScaleAlpha(glowCol, alpha),
            outerRadiusRatio: 0.475f,
            thicknessPx: selected ? 3.8f : 3.0f,
            startAngleRad: -HalfPi,
            fillRatio: Math.Clamp(favorRatio, 0.08f, 1f),
            rotationAngleRad: 0f,
            sweepSpeed: selected ? 1.25f : 0.45f,
            sweepIntensity: selected ? 0.58f : 0.25f,
            hoverGlow: selected ? MathF.Max(0.75f, st.HoverProgress) : st.HoverProgress,
            rippleProgress: st.RippleProgress,
            zIndex: zIndex);

        // Avatar texture OR Lucide icon / geometric monogram inside medallion
        if (avatarTextureId != 0UL)
        {
            float avSz = scaledDiam * 0.58f;
            var avRect = new EgoRect(drawCenter.X - avSz * 0.5f, drawCenter.Y - avSz * 0.5f, avSz, avSz);
            ui.DrawBuffer.AddImage(avRect, avatarTextureId, EgoColor.White.WithAlpha(alpha), EgoCornerRadii.All(avSz * 0.5f), zIndex);
        }
        else if (fallbackIconId != 0UL && monogram.IsEmpty)
        {
            float isz = scaledDiam * 0.44f;
            var ir = new EgoRect(drawCenter.X - isz * 0.5f, drawCenter.Y - isz * 0.5f, isz, isz);
            ui.DrawBuffer.AddImage(ir, fallbackIconId, EgoColor.White.WithAlpha(alpha), default, zIndex);
        }
        else if (!monogram.IsEmpty)
        {
            var mSlice = ui.TextArena.Alloc(monogram);
            var mr = new EgoRect(orbRect.X, drawCenter.Y - 11f, orbRect.Width, 22f);
            ui.DrawBuffer.AddText(
                mr,
                mSlice,
                Math.Clamp(scaledDiam * 0.34f, 13f, 20f),
                ScaleAlpha(selected ? EgoOrbitalPalette.TextBright : accentColor, alpha),
                bold: true,
                zIndex: zIndex,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1);
        }

        // Companion status dot at top-right of the medallion (Champagne Gold for Lead Partner, Emerald for Companion)
        if (isCompanion)
        {
            float dotSz = 11f;
            var dotRect = new EgoRect(drawCenter.X + scaledDiam * 0.28f, drawCenter.Y - scaledDiam * 0.42f, dotSz, dotSz);
            EgoColor dotCol = isLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
            ui.DrawBuffer.AddOrbitalRing(
                bounds: dotRect,
                mode: EgoOrbitalRingMode.SolidCircle,
                fillColor: ScaleAlpha(dotCol, alpha),
                trackColor: EgoColor.Transparent,
                glowColor: ScaleAlpha(EgoOrbitalPalette.WarmGold, alpha),
                outerRadiusRatio: 0.46f,
                thicknessPx: 1.5f,
                zIndex: zIndex + 1);
        }

        // Name plate cleanly centered beneath the ring
        if (!label.IsEmpty)
        {
            var lSlice = ui.TextArena.Alloc(label);
            var lr = new EgoRect(slotRect.X - 4f, drawCenter.Y + scaledDiam * 0.5f + 3f, slotRect.Width + 8f, 16f);
            ui.DrawBuffer.AddText(
                lr,
                lSlice,
                11f,
                ScaleAlpha(selected ? EgoOrbitalPalette.SoftCyan : EgoOrbitalPalette.TextBody, alpha),
                bold: selected,
                zIndex: zIndex,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1);
        }

        return new EgoOrbitalResult(hovered, down, clicked, scale, st.HoverProgress);
    }

    /// <summary>
    /// Draws a large-radius Frosted Obsidian Pill Command Button with a circular left code/icon badge
    /// (e.g. <c>[100]</c>~<c>[400]</c>), optional Champagne Gold orbital ring highlight for duel actions,
    /// staggered 0.03s entrance, hover 1.03x scale + diagonal gleam, press 0.97x rebound + starlight ripple.
    /// </summary>
    public static EgoOrbitalResult DrawPillButton(
        EgoUi ui,
        EgoOrbitalMotionPool motion,
        EgoId id,
        EgoRect rect,
        ReadOnlySpan<char> codeText,
        ReadOnlySpan<char> labelText,
        ReadOnlySpan<char> subLabelText,
        ulong iconTextureId,
        EgoColor accentColor,
        bool isDuelPrimary,
        bool enabled,
        int staggerIndex,
        bool inputBlocked = false,
        int zIndex = 0)
    {
        var input = ui.Input;
        float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

        bool hovered = enabled && !inputBlocked && rect.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
        bool down = hovered && input.PointerDown;
        bool justPressed = hovered && input.PointerPressed;
        bool clicked = ui.TryConsumePointerRelease(hovered);

        float relX = rect.Width > 1f ? (input.PointerPos.X - rect.X) / rect.Width : 0.5f;
        float relY = rect.Height > 1f ? (input.PointerPos.Y - rect.Y) / rect.Height : 0.5f;

        ref EgoOrbitalElemState st = ref motion.Step(
            id,
            hovered,
            down,
            justPressed,
            relX,
            relY,
            staggerIndex,
            dt,
            baseRingSpeed: isDuelPrimary ? 0.55f : 0.20f,
            hoverRingBoost: 1.65f,
            forceSelectedSpin: isDuelPrimary);

        float alpha = st.ComputeEnterAlpha() * (enabled ? 1f : 0.80f);
        float slideY = st.ComputeEnterOffsetY(10f);
        float scale = enabled ? st.ComputeScale() : 1f;
        if (alpha <= 0.01f)
            return new EgoOrbitalResult(hovered, down, clicked, scale, st.HoverProgress);

        var shifted = new EgoRect(rect.X, rect.Y + slideY, rect.Width, rect.Height);
        var drawRect = ScaleAboutCenter(shifted, scale);
        float pillRadius = MathF.Min(drawRect.Height * 0.5f, 16f);

        EgoColor primaryCol = isDuelPrimary ? EgoOrbitalPalette.ChampagneGold : accentColor;
        EgoColor topBg = isDuelPrimary
            ? EgoColor.Lerp(EgoOrbitalPalette.ObsidianPill, EgoOrbitalPalette.ChampagneGold.WithAlpha(0.36f), 0.38f + 0.18f * st.HoverProgress)
            : EgoColor.Lerp(
                enabled ? EgoColor.Lerp(EgoOrbitalPalette.ObsidianPill, primaryCol.WithAlpha(0.18f), 0.22f) : EgoOrbitalPalette.ObsidianPill,
                EgoOrbitalPalette.ObsidianPillAlt,
                st.HoverProgress);
        EgoColor botBg = isDuelPrimary
            ? EgoColor.Lerp(EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianSelected, 0.48f)
            : EgoOrbitalPalette.ObsidianBot;
        EgoColor borderCol = isDuelPrimary
            ? EgoOrbitalPalette.BorderGold.WithAlpha(0.80f + 0.20f * st.HoverProgress)
            : primaryCol.WithAlpha((enabled ? 0.54f : 0.34f) + 0.42f * st.HoverProgress);

        // Large-radius frosted obsidian pill body with diagonal hover sweep & press starlight ripple
        ui.DrawBuffer.AddOrbitalPanel(
            bounds: drawRect,
            radius: EgoCornerRadii.All(pillRadius),
            fillColor: ScaleAlpha(topBg, alpha),
            gradEndColor: ScaleAlpha(botBg, alpha),
            borderColor: ScaleAlpha(borderCol, alpha),
            glowColor: ScaleAlpha(primaryCol, alpha),
            borderWidth: isDuelPrimary ? 1.45f : (hovered ? 1.4f : 1.15f),
            gradAngleDeg: 105f,
            frostStrength: 0.14f,
            grainAmount: 0.020f,
            hoverProgress: st.HoverProgress,
            pressProgress: st.PressProgress,
            rippleProgress: st.RippleProgress,
            rippleOriginX: st.RippleOriginX,
            rippleOriginY: st.RippleOriginY,
            zIndex: zIndex);

        // Left circular code/icon orbital medallion nested cleanly inside the pill
        float badgeD = Math.Clamp(drawRect.Height - 10f, 28f, 38f);
        var badgeRect = new EgoRect(drawRect.X + 6f, drawRect.Center.Y - badgeD * 0.5f, badgeD, badgeD);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: badgeRect,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(primaryCol.WithAlpha(isDuelPrimary ? 0.26f : 0.18f), alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(primaryCol, alpha),
            outerRadiusRatio: 0.45f,
            thicknessPx: 1.25f,
            hoverGlow: st.HoverProgress,
            zIndex: zIndex);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: badgeRect,
            mode: isDuelPrimary ? EgoOrbitalRingMode.OrbitalDashed : EgoOrbitalRingMode.HollowRing,
            fillColor: ScaleAlpha(primaryCol.WithAlpha(isDuelPrimary ? 0.94f : 0.78f), alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(isDuelPrimary ? EgoOrbitalPalette.WarmGold : EgoOrbitalPalette.SoftCyan, alpha),
            outerRadiusRatio: 0.48f,
            thicknessPx: isDuelPrimary ? 1.85f : 1.4f,
            segmentCount: 12f,
            dashRatio: 0.68f,
            rotationAngleRad: st.RingAngle,
            sweepSpeed: isDuelPrimary ? 1.15f : 0.45f,
            sweepIntensity: isDuelPrimary ? 0.62f : 0.34f,
            hoverGlow: st.HoverProgress,
            rippleProgress: st.RippleProgress,
            zIndex: zIndex);

        if (!codeText.IsEmpty)
        {
            var cSlice = ui.TextArena.Alloc(codeText);
            float codeFz = codeText.Length <= 2 ? 10.8f : 10.0f;
            var cr = new EgoRect(badgeRect.X, badgeRect.Center.Y - 7.5f, badgeRect.Width, 15f);
            EgoColor duelInk = EgoOrbitalPalette.WarmGold.EnsureReadableOn(topBg, 4.5f);
            ui.DrawBuffer.AddText(
                cr,
                cSlice,
                codeFz,
                ScaleAlpha(isDuelPrimary ? duelInk : (enabled ? EgoOrbitalPalette.SoftCyan.EnsureReadableOn(topBg, 4.5f) : EgoOrbitalPalette.TextBody), alpha),
                bold: true,
                zIndex: zIndex,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1,
                monospace: true);
        }

        // Right-side Lucide icon with circular soft halo
        float rightPad = 9f;
        if (iconTextureId != 0UL && drawRect.Width >= 152f)
        {
            float iconHalo = drawRect.Width < 192f ? 20f : MathF.Min(24f, drawRect.Height - 16f);
            EgoVec2 iconCenter = new(drawRect.Right - rightPad - iconHalo * 0.5f, drawRect.Center.Y);
            DrawIconWithOrbitalHalo(ui, iconCenter, iconHalo, iconTextureId, primaryCol, 0.58f, alpha * 0.94f, zIndex);
            rightPad += iconHalo + 7f;
        }

        // Chinese label + crisp sublabel (font-scale safe vertical budgeting so 1.58x never overlaps!)
        float textX = badgeRect.Right + 8f;
        float textW = MathF.Max(20f, drawRect.Right - rightPad - textX);
        float labelFz = drawRect.Height >= 48f
            ? (drawRect.Width < 185f ? 13.0f : 14.0f)
            : (drawRect.Width < 185f ? 12.2f : 13.0f);
        float subFz = drawRect.Height >= 48f ? 10.6f : 9.8f;

        bool labelBold = isDuelPrimary || st.HoverProgress > 0.25f || enabled;
        float measuredLabelH = !labelText.IsEmpty
            ? MathF.Max(labelFz + 2f, ui.MeasureText(labelText, labelFz, bold: labelBold).Y)
            : 0f;
        float measuredSubH = !subLabelText.IsEmpty
            ? MathF.Max(subFz + 1f, ui.MeasureText(subLabelText, subFz, bold: false).Y)
            : 0f;
        bool showSub = !subLabelText.IsEmpty && (measuredLabelH + measuredSubH + 4f <= drawRect.Height - 4f);

        if (!labelText.IsEmpty)
        {
            var lSlice = ui.TextArena.Alloc(labelText);
            float totalH = showSub ? (measuredLabelH + 1f + measuredSubH) : measuredLabelH;
            float labelY = drawRect.Center.Y - totalH * 0.5f;
            var lr = new EgoRect(textX, labelY, textW, measuredLabelH + 2f);
            EgoColor duelLabelInk = EgoOrbitalPalette.WarmGold.EnsureReadableOn(topBg, 4.5f);
            ui.DrawBuffer.AddText(
                lr,
                lSlice,
                labelFz,
                ScaleAlpha(isDuelPrimary ? duelLabelInk : (enabled ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody), alpha),
                bold: labelBold,
                zIndex: zIndex,
                textAlign: EgoAlign.Start,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1);

            if (showSub)
            {
                var sSlice = ui.TextArena.Alloc(subLabelText);
                var sr = new EgoRect(textX, labelY + measuredLabelH + 1f, textW, measuredSubH + 2f);
                ui.DrawBuffer.AddText(
                    sr,
                    sSlice,
                    subFz,
                    ScaleAlpha(enabled ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.TextMuted.WithAlpha(0.85f), alpha),
                    bold: false,
                    zIndex: zIndex,
                    textAlign: EgoAlign.Start,
                    textOverflow: EgoTextOverflow.Ellipsis,
                    maxLines: 1);
            }
        }
        else if (!subLabelText.IsEmpty)
        {
            var sSlice = ui.TextArena.Alloc(subLabelText);
            var sr = new EgoRect(textX, drawRect.Center.Y - measuredSubH * 0.5f, textW, measuredSubH + 2f);
            ui.DrawBuffer.AddText(
                sr,
                sSlice,
                subFz,
                ScaleAlpha(enabled ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.TextMuted.WithAlpha(0.85f), alpha),
                bold: false,
                zIndex: zIndex,
                textAlign: EgoAlign.Start,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1);
        }

        return new EgoOrbitalResult(hovered, down, clicked, scale, st.HoverProgress);
    }

    /// <summary>
    /// Draws an interactive Orbital Radial Menu (circular quick-action wheel) centered at <paramref name="center"/>.
    /// Returns the clicked sector's <see cref="EgoRadialItem.CommandCode"/>, or <c>-1</c> when nothing was clicked
    /// (<c>-2</c> if the user clicked the center cancel hub or outside to close).
    /// </summary>
    public static int DrawRadialMenu(
        EgoUi ui,
        EgoOrbitalMotionPool motion,
        EgoVec2 center,
        float outerRadius,
        float openProgress,
        ReadOnlySpan<EgoRadialItem> items,
        ulong closeIconTextureId,
        int zIndex = 400)
    {
        if (openProgress <= 0.01f || items.IsEmpty)
            return -1;

        var input = ui.Input;
        float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
        float eased = EgoEasing.Evaluate(EgoEase.OutBack, Math.Clamp(openProgress, 0f, 1f));
        float rOuter = outerRadius * (0.76f + 0.24f * eased);
        float rInner = rOuter * 0.34f;
        float rMid = (rOuter + rInner) * 0.5f;
        float alpha = Math.Clamp(openProgress * 1.25f, 0f, 1f);

        // Backdrop obsidian circular disc + orbital boundary rings
        var fullSq = new EgoRect(center.X - rOuter - 12f, center.Y - rOuter - 12f, (rOuter + 12f) * 2f, (rOuter + 12f) * 2f);
        ui.DrawBuffer.AddOrbitalRing(
            bounds: fullSq,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(EgoColor.FromRgba(8, 12, 22, 232), alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(EgoOrbitalPalette.ElectricCyan.WithAlpha(0.35f), alpha),
            outerRadiusRatio: 0.47f,
            thicknessPx: 2f,
            zIndex: zIndex);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: fullSq,
            mode: EgoOrbitalRingMode.OrbitalDashed,
            fillColor: ScaleAlpha(EgoOrbitalPalette.ElectricCyan.WithAlpha(0.68f), alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(EgoOrbitalPalette.ChampagneGold, alpha),
            outerRadiusRatio: 0.485f,
            thicknessPx: 2.0f,
            segmentCount: 36f,
            dashRatio: 0.52f,
            rotationAngleRad: motion.GlobalClock * 0.25f,
            sweepSpeed: 0.8f,
            sweepIntensity: 0.45f,
            zIndex: zIndex);

        // Polar hit test
        float dx = input.PointerPos.X - center.X;
        float dy = input.PointerPos.Y - center.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        bool inCenterHub = dist <= rInner * 0.96f;
        bool inRingBand = dist > rInner * 0.96f && dist <= rOuter + 14f;

        int hoveredIdx = -1;
        float stepA = TwoPi / items.Length;
        if (inRingBand)
        {
            float ang = MathF.Atan2(dy, dx) + HalfPi + stepA * 0.5f;
            while (ang < 0f) ang += TwoPi;
            while (ang >= TwoPi) ang -= TwoPi;
            hoveredIdx = Math.Clamp((int)(ang / stepA), 0, items.Length - 1);
        }

        // Highlight active sector arc
        if (hoveredIdx >= 0 && items[hoveredIdx].Enabled)
        {
            float startA = -HalfPi + hoveredIdx * stepA - stepA * 0.5f;
            var arcSq = new EgoRect(center.X - rOuter, center.Y - rOuter, rOuter * 2f, rOuter * 2f);
            ui.DrawBuffer.AddOrbitalRing(
                bounds: arcSq,
                mode: EgoOrbitalRingMode.ProgressArc,
                fillColor: ScaleAlpha(items[hoveredIdx].AccentColor.WithAlpha(0.34f), alpha),
                trackColor: EgoColor.Transparent,
                glowColor: ScaleAlpha(items[hoveredIdx].AccentColor, alpha),
                outerRadiusRatio: 0.47f,
                thicknessPx: MathF.Max(14f, rOuter - rInner - 8f),
                startAngleRad: startA,
                fillRatio: 1f / items.Length,
                sweepSpeed: 1.4f,
                sweepIntensity: 0.55f,
                hoverGlow: 0.85f,
                zIndex: zIndex + 1);
        }

        // Radial sector dividers & item nodes
        int clickedCmd = -1;
        for (int i = 0; i < items.Length; i++)
        {
            ref readonly EgoRadialItem item = ref items[i];
            float sepA = -HalfPi + i * stepA - stepA * 0.5f;
            EgoVec2 p0 = new(center.X + MathF.Cos(sepA) * (rInner + 4f), center.Y + MathF.Sin(sepA) * (rInner + 4f));
            EgoVec2 p1 = new(center.X + MathF.Cos(sepA) * (rOuter - 4f), center.Y + MathF.Sin(sepA) * (rOuter - 4f));
            ui.DrawBuffer.AddLine(p0, p1, 1f, ScaleAlpha(EgoOrbitalPalette.BorderDim, alpha * 0.75f), zIndex + 1);

            float midA = -HalfPi + i * stepA;
            EgoVec2 nodeCenter = new(center.X + MathF.Cos(midA) * rMid, center.Y + MathF.Sin(midA) * rMid);

            bool isHov = i == hoveredIdx && item.Enabled;
            EgoId itemId = EgoId.Hash("radial_item").Combine(item.CommandCode);
            ref EgoOrbitalElemState st = ref motion.Step(
                itemId,
                isHov,
                isHov && input.PointerDown,
                isHov && input.PointerPressed,
                0.5f,
                0.5f,
                i,
                dt);

            float itemAlpha = alpha * (item.Enabled ? 1f : 0.40f);
            float haloD = (isHov ? 36f : 31f) * st.ComputeScale();
            DrawIconWithOrbitalHalo(
                ui,
                new EgoVec2(nodeCenter.X, nodeCenter.Y - 9f),
                haloD,
                item.IconTextureId,
                isHov ? item.AccentColor : EgoOrbitalPalette.SoftCyan,
                0.56f,
                itemAlpha,
                zIndex + 2);

            var lblSlice = ui.TextArena.Alloc(item.Label);
            var lr = new EgoRect(nodeCenter.X - 46f, nodeCenter.Y + 12f, 92f, 15f);
            ui.DrawBuffer.AddText(
                lr,
                lblSlice,
                11f,
                ScaleAlpha(isHov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, itemAlpha),
                bold: isHov,
                zIndex: zIndex + 2,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1);

            if (isHov && input.PointerReleased)
                clickedCmd = item.CommandCode;
        }

        // Center Hub (close / radial status)
        var hubSq = new EgoRect(center.X - rInner, center.Y - rInner, rInner * 2f, rInner * 2f);
        ui.DrawBuffer.AddOrbitalRing(
            bounds: hubSq,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: ScaleAlpha(EgoOrbitalPalette.ObsidianElevated, alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(inCenterHub ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan, alpha),
            outerRadiusRatio: 0.48f,
            thicknessPx: 2f,
            hoverGlow: inCenterHub ? 0.9f : 0.25f,
            zIndex: zIndex + 3);
        ui.DrawBuffer.AddOrbitalRing(
            bounds: hubSq,
            mode: EgoOrbitalRingMode.HollowRing,
            fillColor: ScaleAlpha(inCenterHub ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan, alpha),
            trackColor: EgoColor.Transparent,
            glowColor: ScaleAlpha(EgoOrbitalPalette.SoftCyan, alpha),
            outerRadiusRatio: 0.48f,
            thicknessPx: 1.8f,
            zIndex: zIndex + 3);

        if (hoveredIdx >= 0)
        {
            var codeSlice = ui.TextArena.Alloc(items[hoveredIdx].CodeText);
            ui.DrawBuffer.AddText(
                new EgoRect(hubSq.X + 4f, hubSq.Center.Y - 14f, hubSq.Width - 8f, 15f),
                codeSlice,
                11.5f,
                ScaleAlpha(items[hoveredIdx].AccentColor, alpha),
                bold: true,
                zIndex: zIndex + 4,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1,
                monospace: true);

            var nameSlice = ui.TextArena.Alloc(items[hoveredIdx].Label);
            ui.DrawBuffer.AddText(
                new EgoRect(hubSq.X + 4f, hubSq.Center.Y + 1f, hubSq.Width - 8f, 15f),
                nameSlice,
                10.5f,
                ScaleAlpha(EgoOrbitalPalette.TextBright, alpha),
                bold: false,
                zIndex: zIndex + 4,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1);
        }
        else
        {
            DrawIconWithOrbitalHalo(ui, center, 28f, closeIconTextureId, EgoOrbitalPalette.TextMuted, 0.56f, alpha, zIndex + 4);
        }

        if (clickedCmd >= 0)
        {
            ui.ConsumePointerRelease();
            return clickedCmd;
        }

        if (ui.TryConsumePointerRelease(inCenterHub || !inRingBand))
            return -2;

        return -1;
    }

    /// <summary>
    /// Draws the Circular Orbital Radar Roguelike Minimap with concentric scanning rings, rotating scan sweep,
    /// fog-of-war tiles, <c>[@]</c>/<c>[D]</c>/<c>[B]</c>/<c>[$]</c>/<c>[?]</c> markers, NPC pips, and click-to-move hit-testing.
    /// Returns the index in <paramref name="cells"/> that was clicked, or <c>-1</c>.
    /// </summary>
    public static int DrawRadarMinimap(
        EgoUi ui,
        EgoOrbitalMotionPool motion,
        EgoRect radarRect,
        ReadOnlySpan<EgoRadarCell> cells,
        bool inputBlocked,
        out int hoveredCellIndex,
        int zIndex = 0)
    {
        hoveredCellIndex = -1;
        if (radarRect.IsEmpty)
            return -1;

        var input = ui.Input;
        float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
        float dim = MathF.Min(radarRect.Width, radarRect.Height);
        var sq = new EgoRect(
            radarRect.X + (radarRect.Width - dim) * 0.5f,
            radarRect.Y + (radarRect.Height - dim) * 0.5f,
            dim,
            dim);
        EgoVec2 center = sq.Center;
        float radius = dim * 0.47f;

        // 1. Deep Obsidian circular radar disc
        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.SolidCircle,
            fillColor: EgoColor.FromRgba(9, 14, 26, 236),
            trackColor: EgoColor.Transparent,
            glowColor: EgoOrbitalPalette.ElectricCyan.WithAlpha(0.28f),
            outerRadiusRatio: 0.485f,
            thicknessPx: 1.5f,
            zIndex: zIndex);

        // 2. Concentric range rings & precision degree ticks
        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.SegmentedTicks,
            fillColor: EgoOrbitalPalette.ElectricCyan.WithAlpha(0.50f),
            trackColor: EgoOrbitalPalette.TrackRing,
            glowColor: EgoOrbitalPalette.SoftCyan,
            outerRadiusRatio: 0.495f,
            thicknessPx: 3.2f,
            fillRatio: 1f,
            segmentCount: 36f,
            dashRatio: 0.34f,
            sweepSpeed: 0.45f,
            sweepIntensity: 0.30f,
            zIndex: zIndex);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.HollowRing,
            fillColor: EgoOrbitalPalette.ElectricCyan.WithAlpha(0.18f),
            trackColor: EgoColor.Transparent,
            glowColor: EgoOrbitalPalette.SoftCyan.WithAlpha(0.25f),
            outerRadiusRatio: 0.34f,
            thicknessPx: 1.0f,
            sweepIntensity: 0.15f,
            zIndex: zIndex);

        ui.DrawBuffer.AddOrbitalRing(
            bounds: sq,
            mode: EgoOrbitalRingMode.OrbitalDashed,
            fillColor: EgoOrbitalPalette.ElectricCyan.WithAlpha(0.30f),
            trackColor: EgoColor.Transparent,
            glowColor: EgoOrbitalPalette.SoftCyan,
            outerRadiusRatio: 0.455f,
            thicknessPx: 1.2f,
            segmentCount: 12f,
            dashRatio: 0.62f,
            rotationAngleRad: motion.GlobalClock * 0.18f,
            sweepSpeed: 0.35f,
            sweepIntensity: 0.25f,
            zIndex: zIndex);

        // Crosshair axes
        EgoColor axisCol = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.12f);
        ui.DrawBuffer.AddLine(new EgoVec2(center.X - radius * 0.90f, center.Y), new EgoVec2(center.X + radius * 0.90f, center.Y), 1f, axisCol, zIndex);
        ui.DrawBuffer.AddLine(new EgoVec2(center.X, center.Y - radius * 0.90f), new EgoVec2(center.X, center.Y + radius * 0.90f), 1f, axisCol, zIndex);

        // Rotating radar scanner sweep line
        float scanAngle = (motion.GlobalClock * 0.68f) % TwoPi;
        EgoVec2 scanTip = new(center.X + MathF.Cos(scanAngle) * radius * 0.90f, center.Y + MathF.Sin(scanAngle) * radius * 0.90f);
        ui.DrawBuffer.AddLine(center, scanTip, 1.4f, EgoOrbitalPalette.ElectricCyan.WithAlpha(0.32f), zIndex);

        // 3. 3x3 Roguelike Grid Nodes centered neatly inside the inscribed square of the radar circle
        float gridSpan = dim * 0.56f;
        float gap = 5f;
        float cellSz = (gridSpan - gap * 2f) / 3f;
        float gx0 = center.X - gridSpan * 0.5f;
        float gy0 = center.Y - gridSpan * 0.5f;

        // Draw subtle adjacency links between revealed existing rooms
        for (int i = 0; i < cells.Length; i++)
        {
            ref readonly EgoRadarCell a = ref cells[i];
            if (!a.Exists || !a.IsRevealed) continue;
            EgoVec2 pa = new(gx0 + a.GridX * (cellSz + gap) + cellSz * 0.5f, gy0 + a.GridY * (cellSz + gap) + cellSz * 0.5f);
            for (int j = i + 1; j < cells.Length; j++)
            {
                ref readonly EgoRadarCell b = ref cells[j];
                if (!b.Exists || !b.IsRevealed) continue;
                if (Math.Abs(a.GridX - b.GridX) + Math.Abs(a.GridY - b.GridY) == 1)
                {
                    EgoVec2 pb = new(gx0 + b.GridX * (cellSz + gap) + cellSz * 0.5f, gy0 + b.GridY * (cellSz + gap) + cellSz * 0.5f);
                    ui.DrawBuffer.AddLine(pa, pb, 1.5f, EgoOrbitalPalette.ElectricCyan.WithAlpha(0.24f), zIndex);
                }
            }
        }

        int clickedIndex = -1;
        for (int i = 0; i < cells.Length; i++)
        {
            ref readonly EgoRadarCell c = ref cells[i];
            var cRect = new EgoRect(gx0 + c.GridX * (cellSz + gap), gy0 + c.GridY * (cellSz + gap), cellSz, cellSz);

            if (!c.Exists)
            {
                // Subtle empty void dot
                var dotR = new EgoRect(cRect.Center.X - 3f, cRect.Center.Y - 3f, 6f, 6f);
                ui.DrawBuffer.AddOrbitalRing(dotR, EgoOrbitalRingMode.SolidCircle, EgoColor.FromRgba(34, 46, 70, 70), EgoColor.Transparent, EgoColor.Transparent, 0.45f, 1f, zIndex: zIndex);
                continue;
            }

            bool clickable = c.IsRevealed && !c.IsCurrent;
            bool hov = !inputBlocked && c.IsRevealed && cRect.Contains(input.PointerPos);
            if (hov)
                hoveredCellIndex = i;

            EgoId cellId = EgoId.Hash("radar_cell").Combine((c.GridY * 3) + c.GridX);
            ref EgoOrbitalElemState st = ref motion.Step(
                cellId,
                hov && clickable,
                hov && clickable && input.PointerDown,
                hov && clickable && input.PointerPressed,
                0.5f,
                0.5f,
                i,
                dt);

            if (hov && clickable && ui.TryConsumePointerRelease())
                clickedIndex = i;

            var drawR = ScaleAboutCenter(cRect, clickable ? st.ComputeScale() : 1f);

            // Fog of War cell (unrevealed)
            if (!c.IsRevealed)
            {
                ui.DrawBuffer.AddOrbitalPanel(
                    drawR,
                    EgoCornerRadii.All(9f),
                    EgoColor.FromRgba(12, 16, 28, 170),
                    EgoColor.FromRgba(9, 12, 22, 185),
                    EgoColor.FromRgba(62, 78, 108, 65),
                    EgoOrbitalPalette.TextDim,
                    borderWidth: 1f,
                    frostStrength: 0f,
                    grainAmount: 0.03f,
                    zIndex: zIndex + 1);
                var qSlice = ui.TextArena.Alloc("?");
                ui.DrawBuffer.AddText(drawR, qSlice, 11.5f, EgoOrbitalPalette.TextDim, bold: true, zIndex: zIndex + 2, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, monospace: true);
                continue;
            }

            EgoColor tileBorder = c.IsCurrent
                ? EgoOrbitalPalette.ChampagneGold
                : (c.HasIncident
                    ? (c.IsUrgentIncident ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ElectricCyan)
                    : (c.IsVisited ? EgoOrbitalPalette.BorderCyan : EgoOrbitalPalette.BorderDim));
            EgoColor tileFill = c.IsCurrent
                ? EgoColor.FromRgba(38, 34, 22, 236)
                : (c.HasIncident && c.IsUrgentIncident
                    ? EgoColor.FromRgba(44, 16, 26, 232)
                    : (c.IsVisited ? EgoColor.FromRgba(18, 29, 50, 226) : EgoColor.FromRgba(15, 21, 36, 214)));

            ui.DrawBuffer.AddOrbitalPanel(
                drawR,
                EgoCornerRadii.All(10f),
                tileFill,
                EgoOrbitalPalette.ObsidianTop,
                tileBorder,
                tileBorder,
                borderWidth: c.IsCurrent || c.HasIncident ? 1.5f : 1.0f,
                frostStrength: 0f,
                grainAmount: 0.016f,
                hoverProgress: st.HoverProgress,
                pressProgress: st.PressProgress,
                rippleProgress: st.RippleProgress,
                zIndex: zIndex + 1);

            // Glyph marker ([@], [D], [B], [$], [?], etc.)
            var mSlice = ui.TextArena.Alloc(c.MarkerGlyph);
            EgoColor glyphCol = c.IsCurrent
                ? EgoOrbitalPalette.WarmGold
                : (c.HasIncident
                    ? (c.IsUrgentIncident ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ElectricCyan)
                    : (c.IsVisited ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted));
            ui.DrawBuffer.AddText(
                new EgoRect(drawR.X, drawR.Y + 3f, drawR.Width, drawR.Height - 10f),
                mSlice,
                11.5f,
                glyphCol,
                bold: true,
                zIndex: zIndex + 2,
                textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.NoWrap,
                maxLines: 1,
                monospace: true);

            // Tiny NPC presence pips along the bottom of the cell (up to 3 dots)
            if (c.NpcCount > 0)
            {
                int pips = Math.Min(3, c.NpcCount);
                float pipGap = 6.5f;
                float startX = drawR.Center.X - ((pips - 1) * pipGap) * 0.5f;
                float pipY = drawR.Bottom - 6f;
                for (int p = 0; p < pips; p++)
                {
                    var pr = new EgoRect(startX + p * pipGap - 2.3f, pipY - 2.3f, 4.6f, 4.6f);
                    ui.DrawBuffer.AddOrbitalRing(pr, EgoOrbitalRingMode.SolidCircle, EgoOrbitalPalette.RoseOrbit, EgoColor.Transparent, EgoOrbitalPalette.SoftCyan, 0.46f, 1f, zIndex: zIndex + 3);
                }
            }
        }

        return clickedIndex;
    }
}
