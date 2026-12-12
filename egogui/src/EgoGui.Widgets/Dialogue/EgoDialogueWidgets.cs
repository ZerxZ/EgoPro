using System.Text;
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

/// <summary>
/// Optional callbacks emitted by <see cref="EgoDialogueBalloon"/>'s VN control toolbar.
/// </summary>
public readonly struct EgoDialogueBalloonActions
{
    public Action? OnQuickSave { get; init; }
    public Action? OnQuickLoad { get; init; }
    public Action? OnToggleStoryTheater { get; init; }
    public string? StoryTheaterLabel { get; init; }
    public bool StoryTheaterActive { get; init; }
    /// <summary>Optional dismiss/fold callback for on-demand SLG dialogue overlays (rendered neatly inside the header toolbar).</summary>
    public Action? OnDismiss { get; init; }
    public string? DismissLabel { get; init; }
    /// <summary>
    /// Progressive disclosure mode: when true (e.g. normal SLG exploration outside VN Theater),
    /// renders only <c>[VN剧场]</c> + <c>[回顾]</c> (+ optional <c>[收起]</c>) instead of the full 6-pill VN playback bar (<c>NVL/AUTO/SKIP/隐藏</c>).
    /// </summary>
    public bool CompactToolbarOnly { get; init; }
    /// <summary>Optional avatar texture resolver taking <c>(speakerKey, speakerName)</c> -&gt; registered texture ID (0 for monogram fallback).</summary>
    public Func<string, string, ulong>? ResolveSpeakerAvatar { get; init; }
}

/// <summary>
/// First-class EgoGui Visual Novel &amp; Galgame Dialogue Balloon Widget (zero-GC, zero third-party dependencies).
/// Supports <see cref="EgoDialogueBalloonStyle.GalgameClassic"/>, <see cref="EgoDialogueBalloonStyle.NvlFullscreen"/>,
/// and <see cref="EgoDialogueBalloonStyle.CompactSpeechBalloon"/>.
/// </summary>
public static class EgoDialogueBalloon
{
    public static void Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect bounds,
        EgoRect viewportBounds,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        in EgoDialogueBalloonActions actions = default,
        int baseZIndex = 10,
        bool temporarilyHidden = false)
    {
        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();

        // Screen Flash overlay driven by [#flash] stage tag (suppressed when ReducedMotion is enabled)
        if (!ui.Input.ReducedMotion && state.StageFlashAlpha > 0.01f)
        {
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = viewportBounds,
                FillColor = EgoColor.White.WithAlpha(state.StageFlashAlpha * 0.55f),
                ZIndex = baseZIndex + 160,
            });
        }

        // Smooth blocking @DO wait(...) hide cooldown (absorbed from Dialogue Manager ExampleBalloon.WillHideBalloon)
        if (temporarilyHidden)
            return;

        // Hide-UI mode (classic Galgame CG viewing mode — click anywhere to restore!)
        if (state.UiHidden)
        {
            var hintR = new EgoRect(viewportBounds.Right - 216f, viewportBounds.Bottom - 36f, 200f, 24f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = hintR,
                FillColor = th.CanvasVoid.WithAlpha(0.68f),
                BorderColor = th.BorderDim.WithAlpha(0.55f),
                BorderWidth = 1f,
                Radius = EgoCornerRadii.All(12f),
                ZIndex = baseZIndex + 5,
            });
            ui.DrawBuffer.AddText(new EgoRect(hintR.X + 8f, hintR.Y + 4f, hintR.Width - 16f, 16f), ui.TextArena.Alloc("点击任意处或按 H 恢复界面"), 9.8f, th.TextMuted, bold: false, textAlign: EgoAlign.Center, zIndex: baseZIndex + 6);
            if (!inputBlocked && ui.TryConsumePointerRelease())
                state.UiHidden = false;
            return;
        }

        EgoDialogueLine? line = state.CurrentLine;
        if (line is null)
            return;

        // Subtle camera shake offset driven by [#shake] tag
        float shakeX = 0f, shakeY = 0f;
        if (state.StageShakeTimer > 0f)
        {
            float mag = MathF.Min(1f, state.StageShakeTimer / 0.35f) * 5.5f;
            shakeX = MathF.Sin(state.ElapsedTime * 68f) * mag;
            shakeY = MathF.Cos(state.ElapsedTime * 54f) * mag * 0.65f;
        }

        if (state.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen)
        {
            RenderNvlFullscreen(ui, state, line, viewportBounds, inputBlocked, in th, in actions, baseZIndex + 40);
            return;
        }

        var drawBounds = new EgoRect(bounds.X + shakeX, bounds.Y + shakeY, bounds.Width, bounds.Height);
        if (state.BalloonStyle == EgoDialogueBalloonStyle.CompactSpeechBalloon)
            RenderCompactBalloon(ui, state, line, drawBounds, inputBlocked, in th, baseZIndex);
        else
            RenderGalgameClassic(ui, state, line, drawBounds, inputBlocked, in th, in actions, baseZIndex);
    }

    private static void RenderGalgameClassic(
        EgoUi ui,
        EgoDialogueState state,
        EgoDialogueLine line,
        EgoRect box,
        bool inputBlocked,
        in EgoDialogueTheme th,
        in EgoDialogueBalloonActions actions,
        int z)
    {
        EgoColor accent = th.ResolveReadableAccent(line.AccentHex, th.AccentCyan);
        bool ctrlClicked = false;

        // 1. Frosted Main Dialogue Box Panel (gentle translucent warm ivory on Light themes so scenery breathes!)
        float topAlpha = th.IsLightSurface ? 0.88f : 0.94f;
        float botAlpha = th.IsLightSurface ? 0.92f : 0.96f;
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, box, 16f,
            th.PanelTop.WithAlpha(topAlpha), th.PanelBottom.WithAlpha(botAlpha),
            accent.WithAlpha(th.IsLightSurface ? 0.48f : 0.62f), accent, 1.35f, frostStrength: 0.16f, zIndex: z);

        // Subtle top rim highlight shimmer
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(box.X + 20f, box.Y + 1.2f, box.Width - 40f, 1.4f),
            FillColor = accent.WithAlpha(0.32f),
            Radius = EgoCornerRadii.All(1f),
            ZIndex = z + 1,
        });

        // 2. Speaker Header Ribbon (left: large accented drop-cap first char + baseline-aligned theme-safe rest) + Mood Badge
        bool compactBox = box.Height < 100f;
        string speakerTxt = !string.IsNullOrWhiteSpace(line.Character) ? line.Character : "旁白";
        float contentLeft = box.X + (compactBox ? 14f : 18f);
        float leftCursor = contentLeft;
        float spkTopY = box.Y + (compactBox ? 4f : 7f);
        float dropCapFz = compactBox ? 19.0f : 23.0f;
        float nameBaseFz = compactBox ? 13.4f : 15.0f;
        float dropCapH = ui.MeasureText("星".AsSpan(), dropCapFz, bold: true).Y;
        float barTop = spkTopY + MathF.Round(dropCapH * 0.14f);
        float barH = MathF.Max(compactBox ? 15f : 18f, MathF.Round(dropCapH * 0.72f));
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(leftCursor, barTop, 4f, barH),
            FillColor = accent,
            Radius = EgoCornerRadii.All(2f),
            ZIndex = z + 2,
        });
        leftCursor += 12f;

        float maxSpkW = MathF.Max(100f, box.Width * (actions.CompactToolbarOnly ? 0.48f : 0.36f));
        float spkW = DrawStylizedSpeakerName(
            ui,
            leftCursor,
            spkTopY,
            maxSpkW,
            speakerTxt,
            baseFontSize: nameBaseFz,
            firstCharFontSize: dropCapFz,
            firstCharColor: accent,
            restColor: th.SpeakerNameRest,
            zIndex: z + 2);
        leftCursor += spkW + 10f;

        if (!string.IsNullOrEmpty(line.ExpressionTag))
        {
            string moodLabel = TranslateMoodTag(line.ExpressionTag);
            if (!string.IsNullOrEmpty(moodLabel))
            {
                float moodFz = compactBox ? 10.4f : 11.2f;
                EgoVec2 moodM = ui.MeasureText(moodLabel.AsSpan(), moodFz, bold: true);
                float mw = MathF.Max(compactBox ? 44f : 52f, moodM.X + 16f);
                float mh = MathF.Max(compactBox ? 19f : 22f, MathF.Ceiling(moodM.Y + 2f));
                // Align mood badge bottom edge flush with the speaker nameplate baseline & vertical accent bar
                float my = MathF.Round((barTop + barH) - mh + 1f);
                var mr = new EgoRect(leftCursor, my, mw, mh);
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = mr,
                    FillColor = accent.WithAlpha(0.18f),
                    BorderColor = accent.WithAlpha(0.58f),
                    BorderWidth = 1.0f,
                    Radius = EgoCornerRadii.All(mh * 0.5f),
                    ZIndex = z + 2,
                });
                ui.DrawBuffer.AddText(new EgoRect(mr.X + 4f, mr.Center.Y - moodM.Y * 0.5f, mr.Width - 8f, moodM.Y + 2f), ui.TextArena.Alloc(moodLabel), moodFz, accent, bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
                leftCursor += mw + 10f;
            }
        }

        // 3. Top-Right VN Playback Toolbar (progressive disclosure + dynamically measured widths for 1.58x font safety!)
        float rx = box.Right - 14f;
        float pillH = compactBox ? 26f : 30f;
        float pillFz = pillH >= 32f ? 12.4f : (pillH >= 28f ? 11.8f : 10.4f);
        const float pillGap = 7f;
        float pillY = box.Y + (compactBox ? 6f : 9f);

        float MeasureVnPillW(string lbl, float minW) =>
            MathF.Max(minW, MathF.Ceiling(ui.MeasureText(lbl.AsSpan(), pillFz, bold: true).X + 20f));

        if (actions.OnDismiss is not null)
        {
            string dLbl = string.IsNullOrEmpty(actions.DismissLabel) ? "收起" : actions.DismissLabel;
            float disW = MeasureVnPillW(dLbl, 56f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - disW, pillY, disW, pillH), dLbl, false, th.BorderDim, th.TextBody, in th, inputBlocked, z + 3))
            {
                actions.OnDismiss.Invoke();
                ctrlClicked = true;
            }
            rx -= (disW + pillGap);
        }

        if (!actions.CompactToolbarOnly)
        {
            float hideW = MeasureVnPillW("隐藏", 58f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - hideW, pillY, hideW, pillH), "隐藏", false, th.BorderDim, th.TextBody, in th, inputBlocked, z + 3))
            {
                state.UiHidden = true;
                ctrlClicked = true;
            }
            rx -= (hideW + pillGap);
        }

        float logW = MeasureVnPillW("回顾", 60f);
        if (DrawVnMiniPill(ui, new EgoRect(rx - logW, pillY, logW, pillH), "回顾", state.BacklogOpen, th.AccentCyan, th.TextBright, in th, inputBlocked, z + 3))
        {
            state.BacklogOpen = !state.BacklogOpen;
            ctrlClicked = true;
        }
        rx -= (logW + pillGap);

        if (!actions.CompactToolbarOnly)
        {
            float skipW = MeasureVnPillW("SKIP", 62f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - skipW, pillY, skipW, pillH), "SKIP", state.SkipMode, th.AccentRose, th.TextBright, in th, inputBlocked, z + 3))
            {
                state.SkipMode = !state.SkipMode;
                if (state.SkipMode) state.AutoMode = false;
                ctrlClicked = true;
            }
            rx -= (skipW + pillGap);

            float autoW = MeasureVnPillW("AUTO", 66f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - autoW, pillY, autoW, pillH), "AUTO", state.AutoMode, th.AccentEmerald, th.TextBright, in th, inputBlocked, z + 3))
            {
                state.AutoMode = !state.AutoMode;
                if (state.AutoMode) state.SkipMode = false;
                ctrlClicked = true;
            }
            rx -= (autoW + pillGap);

            float nvlW = MeasureVnPillW("NVL", 60f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - nvlW, pillY, nvlW, pillH), "NVL", false, th.AccentGold, th.TextBright, in th, inputBlocked, z + 3))
            {
                state.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
                ctrlClicked = true;
            }
            rx -= (nvlW + pillGap);
        }

        if (actions.OnToggleStoryTheater is not null)
        {
            string thLbl = string.IsNullOrEmpty(actions.StoryTheaterLabel) ? "VN剧场" : actions.StoryTheaterLabel;
            float tw = MeasureVnPillW(thLbl, 78f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - tw, pillY, tw, pillH), thLbl, actions.StoryTheaterActive, th.AccentGold, th.AccentGold, in th, inputBlocked, z + 3))
            {
                actions.OnToggleStoryTheater.Invoke();
                ctrlClicked = true;
            }
            rx -= (tw + pillGap + 2f);
        }

        if (!string.IsNullOrEmpty(line.Timestamp) && rx - leftCursor > 68f)
        {
            float tsW = MathF.Max(50f, ui.MeasureText(line.Timestamp.AsSpan(), 11.4f, bold: false, monospace: true).X + 6f);
            if (rx - leftCursor > tsW + 10f)
                ui.DrawBuffer.AddText(new EgoRect(rx - tsW - 4f, pillY + (pillH - 18f) * 0.5f, tsW, 18f), ui.TextArena.Alloc(line.Timestamp), 11.4f, th.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true, zIndex: z + 2);
        }

        // 4. Typed Rich-Text Body Area (strictly clipped & line-budgeted so body NEVER overlaps ThoughtText!)
        bool hasThought = !string.IsNullOrWhiteSpace(line.ThoughtText);
        bool hasConcurrent = line.ConcurrentLines.Count > 0;
        bool hasRuby = line.Spans.Any(static s => !string.IsNullOrEmpty(s.RubyAnnotation));
        float bodyX = contentLeft + 12f;
        float headerBottom = MathF.Max(spkTopY + dropCapH + 3f, pillY + pillH + 4f);
        float bodyTop = compactBox
            ? MathF.Max(box.Y + (hasRuby ? 38f : 33f), headerBottom)
            : MathF.Max(box.Y + (hasRuby ? 48f : 42f), headerBottom);
        float concurrentReserve = hasConcurrent ? MathF.Min(42f, line.ConcurrentLines.Count * 19f + 4f) : 0f;

        // Only draw inner-thought strip when there is clean vertical budget for both body and thought (zero overlap!)
        float thoughtStripH = compactBox ? 19f : 21f;
        bool renderThought = hasThought && (box.Bottom - bodyTop - concurrentReserve >= (compactBox ? 46f : 56f));
        float thoughtY = box.Bottom - thoughtStripH - (compactBox ? 4f : 5f);
        float bodyBottom = (renderThought ? (thoughtY - 5f) : (box.Bottom - (compactBox ? 7f : 10f))) - concurrentReserve;
        float bodyW = MathF.Max(120f, box.Right - bodyX - 32f);
        float bodyH = MathF.Max(18f, bodyBottom - bodyTop);
        var bodyRect = new EgoRect(bodyX, bodyTop, bodyW, bodyH);

        float bodyFz = compactBox ? 13.4f : (bodyH < 44f ? 14.0f : 14.8f);
        DrawTypedRichSpans(ui, line, state.VisibleCharacters, state.ElapsedTime, bodyRect, bodyFz, th.TextBright, z + 2);

        if (hasConcurrent)
        {
            DrawConcurrentSublines(ui, line.ConcurrentLines, state.VisibleRatio, state.ElapsedTime, new EgoRect(bodyX, bodyBottom + 2f, bodyW, concurrentReserve), in th, z + 2);
        }

        // 5. Optional Inner Thought Subline (separated by subtle hairline divider with guaranteed non-overlapping slot)
        if (renderThought)
        {
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(bodyX, thoughtY - 3f, MathF.Min(bodyW, 420f), 1f),
                FillColor = th.AccentRose.WithAlpha(0.24f),
                ZIndex = z + 1,
            });
            ui.DrawBuffer.AddText(
                new EgoRect(bodyX, thoughtY, bodyW, thoughtStripH),
                ui.TextArena.Alloc(line.ThoughtText),
                compactBox ? 10.6f : 11.2f,
                th.AccentRose.EnsureReadableOn(th.PanelBottom, 4.2f),
                bold: false,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1,
                zIndex: z + 2);
        }

        // 6. Pulsing Continue Indicator Chevron (▼) when finished typing & waiting for click/Space
        if (!state.IsTyping && line.Responses.Count == 0)
        {
            float bob = MathF.Sin(state.ElapsedTime * 5.2f) * 2.5f;
            EgoColor chevCol = state.AutoMode ? th.AccentEmerald : th.AccentGold;
            ui.DrawBuffer.AddText(
                new EgoRect(box.Right - 28f, box.Bottom - 24f + bob, 18f, 18f),
                ui.TextArena.Alloc("▼"), 11.5f, chevCol, bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
        }

        // 7. Auto-Advance Progress Hairline along bottom edge
        if (state.AutoProgress01 > 0.005f && !state.IsTyping && line.Responses.Count == 0)
        {
            float barW = (box.Width - 36f) * Math.Clamp(state.AutoProgress01, 0f, 1f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(box.X + 18f, box.Bottom - 3.2f, barW, 2.4f),
                FillColor = th.AccentEmerald.WithAlpha(0.88f),
                Radius = EgoCornerRadii.All(1.2f),
                ZIndex = z + 4,
            });
        }

        // 8. Click on dialogue box skips typing OR advances line (exact ExampleBalloon behavior!)
        if (!inputBlocked && !ctrlClicked && ui.TryConsumePointerRelease(box.Contains(ui.Input.PointerPos)))
            state.HandlePrimaryAdvance();
    }

    private static void RenderNvlFullscreen(
        EgoUi ui,
        EgoDialogueState state,
        EgoDialogueLine activeLine,
        EgoRect vp,
        bool inputBlocked,
        in EgoDialogueTheme th,
        in EgoDialogueBalloonActions actions,
        int z)
    {
        bool ctrlClicked = false;
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = vp,
            FillColor = th.BackdropScrim.WithAlpha(0.76f),
            ZIndex = z,
        });

        float pageW = MathF.Min(980f, vp.Width - 64f);
        float pageH = MathF.Min(vp.Height - 76f, 740f);
        var page = new EgoRect(vp.X + (vp.Width - pageW) * 0.5f, vp.Y + (vp.Height - pageH) * 0.5f, pageW, pageH);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, page, 18f,
            th.PanelTop.WithAlpha(0.93f), th.PanelBottom.WithAlpha(0.96f),
            th.AccentCyan.WithAlpha(0.45f), th.AccentGold, 1.2f, frostStrength: 0.16f, zIndex: z + 1);

        // NVL Top Header + Bigger Crisp Control Pills
        ui.DrawBuffer.AddText(new EgoRect(page.X + 24f, page.Y + 17f, 280f, 24f), ui.TextArena.Alloc("✦ NVL 沉浸小说剧场模式"), 15.2f, th.AccentGold, bold: true, zIndex: z + 2);

        float rx = page.Right - 20f;
        const float ph = 34f;
        const float pGap = 8f;
        float py = page.Y + 12f;

        const float advW = 104f;
        if (DrawVnMiniPill(ui, new EgoRect(rx - advW, py, advW, ph), "返回 ADV", false, th.AccentCyan, th.AccentCyan, in th, inputBlocked, z + 3))
        {
            state.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
            ctrlClicked = true;
        }
        rx -= (advW + pGap);

        const float logW = 72f;
        if (DrawVnMiniPill(ui, new EgoRect(rx - logW, py, logW, ph), "回顾", state.BacklogOpen, th.AccentCyan, th.TextBright, in th, inputBlocked, z + 3))
        {
            state.BacklogOpen = !state.BacklogOpen;
            ctrlClicked = true;
        }
        rx -= (logW + pGap);

        const float skipW = 74f;
        if (DrawVnMiniPill(ui, new EgoRect(rx - skipW, py, skipW, ph), "SKIP", state.SkipMode, th.AccentRose, th.TextBright, in th, inputBlocked, z + 3))
        {
            state.SkipMode = !state.SkipMode;
            if (state.SkipMode) state.AutoMode = false;
            ctrlClicked = true;
        }
        rx -= (skipW + pGap);

        const float autoW = 78f;
        if (DrawVnMiniPill(ui, new EgoRect(rx - autoW, py, autoW, ph), "AUTO", state.AutoMode, th.AccentEmerald, th.TextBright, in th, inputBlocked, z + 3))
        {
            state.AutoMode = !state.AutoMode;
            if (state.AutoMode) state.SkipMode = false;
            ctrlClicked = true;
        }
        rx -= (autoW + pGap);

        if (actions.OnToggleStoryTheater is not null && actions.StoryTheaterActive)
        {
            const float exitW = 96f;
            if (DrawVnMiniPill(ui, new EgoRect(rx - exitW, py, exitW, ph), "退出剧场", true, th.AccentRose, th.AccentRose, in th, inputBlocked, z + 3))
            {
                actions.OnToggleStoryTheater.Invoke();
                ctrlClicked = true;
            }
        }

        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(page.X + 20f, page.Y + 56f, page.Width - 40f, 1f),
            FillColor = th.BorderDim.WithAlpha(0.50f),
            ZIndex = z + 2,
        });

        // Render accumulated NVL page paragraphs (strictly above optional choice dock so ZERO overlap!)
        bool showChoicesInNvl = !state.IsTyping && activeLine.Responses.Count > 0;
        float choicesReserve = showChoicesInNvl ? MathF.Min(290f, activeLine.Responses.Count * 66f + 22f) : 0f;
        float textAreaTop = page.Y + 66f;
        float maxBottom = page.Bottom - 36f - choicesReserve;
        var textClip = new EgoRect(page.X + 20f, textAreaTop, page.Width - 40f, MathF.Max(80f, maxBottom - textAreaTop));

        ui.DrawBuffer.PushClip(textClip);
        float y = textAreaTop + 6f;

        int startIdx = Math.Max(0, state.NvlPageLines.Count - 6);
        for (int i = startIdx; i < state.NvlPageLines.Count && y < maxBottom; i++)
        {
            EgoDialogueLine ln = state.NvlPageLines[i];
            bool isLatest = i == state.NvlPageLines.Count - 1;
            float rowAlpha = isLatest ? 1f : 0.85f;
            EgoColor spkCol = th.ResolveReadableAccent(ln.AccentHex, th.AccentCyan);
            int visLimit = isLatest ? state.VisibleCharacters : ln.PlainText.Length;
            bool lineHasRuby = ln.Spans.Any(static s => !string.IsNullOrEmpty(s.RubyAnnotation));

            const float avSz = 54f;
            var avR = new EgoRect(page.X + 28f, y + 3f, avSz, avSz);
            string displaySpeaker = !string.IsNullOrWhiteSpace(ln.Character) ? ln.Character : "旁白";
            DrawVnSpeakerAvatar(ui, avR, ln.SpeakerKey, displaySpeaker, spkCol, in th, actions.ResolveSpeakerAvatar, z + 2, rowAlpha);

            float textX = avR.Right + 14f;
            float textW = MathF.Max(160f, page.Right - textX - 28f);
            float headerH = 0f;

            if (!string.IsNullOrWhiteSpace(ln.Character))
            {
                float nameW = DrawStylizedSpeakerName(
                    ui,
                    textX,
                    y,
                    textW - 76f,
                    ln.Character,
                    baseFontSize: 13.0f,
                    firstCharFontSize: 21.0f,
                    firstCharColor: spkCol.WithAlpha(rowAlpha),
                    restColor: th.SpeakerNameRest.ScaleAlpha(rowAlpha),
                    zIndex: z + 2);

                if (!string.IsNullOrEmpty(ln.ExpressionTag))
                {
                    string moodLbl = TranslateMoodTag(ln.ExpressionTag);
                    if (!string.IsNullOrEmpty(moodLbl))
                    {
                        float nvlDropH = ui.MeasureText("星".AsSpan(), 21.0f, bold: true).Y;
                        EgoVec2 moodM = ui.MeasureText(moodLbl.AsSpan(), 9.0f, bold: true);
                        float mw = MathF.Max(40f, moodM.X + 14f);
                        float mh = MathF.Max(18f, MathF.Ceiling(moodM.Y + 2f));
                        float my = MathF.Round(y + nvlDropH * 0.86f - mh + 1f);
                        var mr = new EgoRect(textX + nameW + 8f, my, mw, mh);
                        ui.DrawBuffer.AddRect(new EgoDrawCmd
                        {
                            Kind = EgoDrawCmdKind.SdfRect,
                            Rect = mr,
                            FillColor = spkCol.WithAlpha(0.14f * rowAlpha),
                            BorderColor = spkCol.WithAlpha(0.48f * rowAlpha),
                            BorderWidth = 0.85f,
                            Radius = EgoCornerRadii.All(mh * 0.5f),
                            ZIndex = z + 2,
                        });
                        ui.DrawBuffer.AddText(new EgoRect(mr.X + 3f, mr.Y, mr.Width - 6f, mr.Height), ui.TextArena.Alloc(moodLbl), 9.0f, spkCol.WithAlpha(rowAlpha), bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
                    }
                }

                headerH = lineHasRuby ? 39f : 27f;
            }
            else if (lineHasRuby)
            {
                headerH = 10f;
            }

            float availH = MathF.Max(22f, maxBottom - (y + headerH));
            float usedH = DrawTypedRichSpans(
                ui, ln, visLimit, state.ElapsedTime,
                new EgoRect(textX, y + headerH, textW, availH),
                14.4f, isLatest ? th.TextBright : th.TextBody.WithAlpha(0.86f), z + 2);

            if (ln.ConcurrentLines.Count > 0)
            {
                float coRatio = isLatest ? state.VisibleRatio : 1f;
                float coH = MathF.Min(44f, ln.ConcurrentLines.Count * 20f + 2f);
                DrawConcurrentSublines(ui, ln.ConcurrentLines, coRatio, state.ElapsedTime, new EgoRect(textX, y + headerH + usedH + 2f, textW, coH), in th, z + 2);
                usedH += coH + 2f;
            }

            float rowAdvance = MathF.Max(avSz + 10f, headerH + usedH + 10f);
            y += rowAdvance;

            if (i < state.NvlPageLines.Count - 1 && y + 6f < maxBottom)
            {
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(page.X + 28f, y - 3f, page.Width - 56f, 1f),
                    FillColor = th.BorderDim.WithAlpha(0.22f),
                    ZIndex = z + 2,
                });
                y += 6f;
            }
        }
        ui.DrawBuffer.PopClip();

        if (showChoicesInNvl)
        {
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(page.X + 24f, maxBottom + 4f, page.Width - 48f, 1f),
                FillColor = th.BorderDim.WithAlpha(0.45f),
                ZIndex = z + 2,
            });
            var choiceZone = new EgoRect(page.X + 24f, maxBottom + 10f, page.Width - 48f, MathF.Max(60f, choicesReserve - 16f));
            EgoDialogueResponsesMenu.Render(ui, state, choiceZone, inputBlocked: inputBlocked, themeOverride: th, baseZIndex: z + 15);
        }

        // Bottom prompt
        string foot = state.IsTyping
            ? "点击页面任意处跳过打字 · 按 H 隐藏文字"
            : (activeLine.Responses.Count > 0 ? "请在上方选择剧情分支（支持 1~9 / ↑↓ / Enter）" : "点击继续阅读 ▼  ·  按 Space / Enter 推进");
        ui.DrawBuffer.AddText(new EgoRect(page.X + 24f, page.Bottom - 26f, page.Width - 48f, 16f), ui.TextArena.Alloc(foot), 10.6f, th.AccentGold, bold: false, textAlign: EgoAlign.Center, zIndex: z + 2);

        if (!inputBlocked && !ctrlClicked && !showChoicesInNvl && ui.TryConsumePointerRelease(page.Contains(ui.Input.PointerPos)))
            state.HandlePrimaryAdvance();
    }

    private static void RenderCompactBalloon(
        EgoUi ui,
        EgoDialogueState state,
        EgoDialogueLine line,
        EgoRect box,
        bool inputBlocked,
        in EgoDialogueTheme th,
        int z)
    {
        EgoColor accent = th.ResolveReadableAccent(line.AccentHex, th.AccentCyan);
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, box, 12f, th.PanelTop, th.PanelBottom, accent.WithAlpha(0.65f), accent, 1.2f, 0.12f, zIndex: z);

        if (!string.IsNullOrWhiteSpace(line.Character))
        {
            DrawStylizedSpeakerName(
                ui,
                box.X + 14f,
                box.Y + 4f,
                box.Width - 28f,
                line.Character,
                baseFontSize: 12.8f,
                firstCharFontSize: 19.0f,
                firstCharColor: accent,
                restColor: th.SpeakerNameRest,
                zIndex: z + 1);
        }

        DrawTypedRichSpans(ui, line, state.VisibleCharacters, state.ElapsedTime, new EgoRect(box.X + 14f, box.Y + 30f, box.Width - 36f, MathF.Max(20f, box.Height - 38f)), 13.0f, th.TextBright, z + 1);

        if (!state.IsTyping && line.Responses.Count == 0)
            ui.DrawBuffer.AddText(new EgoRect(box.Right - 22f, box.Bottom - 20f, 16f, 16f), ui.TextArena.Alloc("▼"), 10.0f, th.AccentGold, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

        if (!inputBlocked && ui.TryConsumePointerRelease(box.Contains(ui.Input.PointerPos)))
            state.HandlePrimaryAdvance();
    }

    /// <summary>
    /// Renders EraScript / VN rich-text spans clipped cleanly to <paramref name="visibleCharacters"/>
    /// with multi-line CJK/Latin wrapping, <c>[color]</c>/<c>[b]</c>/<c>[mark]</c>/<c>[size]</c>/<c>[ruby]</c>/<c>[wave]</c>/<c>[shake]</c>.
    /// Returns the total pixel height consumed.
    /// </summary>
    public static float DrawTypedRichSpans(
        EgoUi ui,
        EgoDialogueLine line,
        int visibleCharacters,
        float elapsedTime,
        EgoRect area,
        float baseFontSize,
        EgoColor defaultColor,
        int zIndex)
    {
        if (visibleCharacters <= 0 || line.PlainText.Length == 0)
            return baseFontSize * 1.4f;

        int limit = Math.Min(visibleCharacters, line.PlainText.Length);

        // Fast zero-fragment path when the line is a single plain unstyled span (most lines!)
        if (line.Spans.Count <= 1)
        {
            EgoDialogueRichSpan? only = line.Spans.Count == 1 ? line.Spans[0] : null;
            if (only is null || (only.BgColor is null && only.RubyAnnotation is null && only.Effect == EgoDialogueTextEffect.None))
            {
                string vis = line.PlainText[..limit];
                float fz = only is { FontSizeOverride: > 0f } ? only.FontSizeOverride : baseFontSize;
                EgoColor fg = only?.Color ?? defaultColor;
                bool bold = only?.Bold ?? false;
                float singleLineH = MathF.Max(fz * 1.38f, ui.MeasureText("星".AsSpan(), fz, bold: bold).Y);
                byte maxLines = (byte)Math.Clamp((int)MathF.Floor((area.Height + 3f) / singleLineH), 1, 255);
                float measuredH = MathF.Max(singleLineH, ui.MeasureText(vis.AsSpan(), fz, bold: bold, maxWidth: area.Width).Y);
                var drawRect = new EgoRect(area.X, area.Y, area.Width, area.Height);
                ui.DrawBuffer.PushClip(area);
                ui.DrawBuffer.AddText(
                    drawRect,
                    ui.TextArena.Alloc(vis),
                    fz,
                    fg,
                    bold: bold,
                    textOverflow: EgoTextOverflow.Wrap,
                    maxLines: maxLines,
                    zIndex: zIndex);
                ui.DrawBuffer.PopClip();
                return MathF.Min(area.Height, measuredH);
            }
        }

        // Multi-span styled flow layout with exact visible-character clipping!
        float lineHeight = baseFontSize * 1.50f;
        float cx = area.X;
        float cy = area.Y;
        float maxRight = area.Right;

        ui.DrawBuffer.PushClip(area);
        for (int sIdx = 0; sIdx < line.Spans.Count; sIdx++)
        {
            EgoDialogueRichSpan sp = line.Spans[sIdx];
            if (sp.VisibleStart >= limit)
                break;

            int take = Math.Min(sp.Text.Length, limit - sp.VisibleStart);
            if (take <= 0) continue;

            float fz = sp.FontSizeOverride > 0f ? sp.FontSizeOverride : baseFontSize;
            EgoColor fg = sp.Color ?? defaultColor;
            string slice = sp.Text[..take];

            // Break styled text into small wrap chunks so colored/bold spans wrap accurately alongside normal text
            int pos = 0;
            while (pos < slice.Length)
            {
                if (slice[pos] == '\n')
                {
                    cx = area.X;
                    cy += lineHeight;
                    pos++;
                    continue;
                }

                // Take a word or short CJK token
                int end = pos + 1;
                if (slice[pos] < 0x2E80 && !char.IsWhiteSpace(slice[pos]))
                {
                    while (end < slice.Length && slice[end] < 0x2E80 && !char.IsWhiteSpace(slice[end]) && slice[end] != '\n')
                        end++;
                }
                else if (slice[pos] >= 0x2E80)
                {
                    int maxChunk = Math.Min(slice.Length, pos + 4);
                    while (end < maxChunk && slice[end] >= 0x2E80)
                        end++;
                }

                string token = slice[pos..end];
                float tokW = MathF.Max(4f, ui.MeasureText(token.AsSpan(), fz, bold: sp.Bold).X);

                if (cx > area.X && cx + tokW > maxRight)
                {
                    cx = area.X;
                    cy += lineHeight;
                }

                if (cy + fz > area.Bottom + 2f)
                {
                    ui.DrawBuffer.PopClip();
                    return cy - area.Y;
                }

                float ox = 0f, oy = 0f;
                if (sp.Effect == EgoDialogueTextEffect.Wave)
                    oy = MathF.Sin(elapsedTime * 6.5f + (sp.VisibleStart + pos) * 0.55f) * 2.2f;
                else if (sp.Effect == EgoDialogueTextEffect.Shake)
                {
                    ox = MathF.Sin(elapsedTime * 54f + (sp.VisibleStart + pos) * 1.9f) * 1.4f;
                    oy = MathF.Cos(elapsedTime * 47f + (sp.VisibleStart + pos) * 2.3f) * 1.4f;
                }

                var tr = new EgoRect(cx + ox, cy + oy, tokW + 2f, fz + 6f);
                if (sp.BgColor is { } bgCol)
                {
                    ui.DrawBuffer.AddRect(new EgoDrawCmd
                    {
                        Kind = EgoDrawCmdKind.SdfRect,
                        Rect = new EgoRect(tr.X - 2f, tr.Y - 1f, tokW + 4f, fz + 5f),
                        FillColor = bgCol,
                        Radius = EgoCornerRadii.All(3f),
                        ZIndex = zIndex,
                    });
                }

                ui.DrawBuffer.AddText(tr, ui.TextArena.Alloc(token), fz, fg, bold: sp.Bold, zIndex: zIndex + 1);

                // Furigana [ruby=...] centered neatly above first chunk of the ruby span
                if (pos == 0 && !string.IsNullOrEmpty(sp.RubyAnnotation))
                {
                    float fullSpanW = MathF.Max(tokW, ui.MeasureText(slice.AsSpan(), fz, bold: sp.Bold).X);
                    ui.DrawBuffer.AddText(
                        new EgoRect(cx - 4f, cy - 10.5f, fullSpanW + 8f, 11f),
                        ui.TextArena.Alloc(sp.RubyAnnotation), 8.2f, fg.WithAlpha(0.85f), bold: false, textAlign: EgoAlign.Center, zIndex: zIndex + 1);
                }

                cx += tokW;
                pos = end;
            }
        }

        ui.DrawBuffer.PopClip();
        return MathF.Max(lineHeight, (cy - area.Y) + lineHeight);
    }

    internal static void DrawConcurrentSublines(
        EgoUi ui,
        IReadOnlyList<EgoDialogueLine> concurrentLines,
        float visibleRatio01,
        float elapsedTime,
        EgoRect area,
        in EgoDialogueTheme th,
        int zIndex)
    {
        float y = area.Y;
        for (int i = 0; i < concurrentLines.Count && y + 14f <= area.Bottom + 4f; i++)
        {
            EgoDialogueLine co = concurrentLines[i];
            EgoColor coAcc = th.ResolveReadableAccent(co.AccentHex, th.AccentGold);
            string spkPrefix = string.IsNullOrWhiteSpace(co.Character) ? "✦ " : $"✦ {co.Character}：";
            float prefixW = MathF.Min(area.Width * 0.38f, ui.MeasureText(spkPrefix.AsSpan(), 12.2f, bold: true).X + 4f);
            ui.DrawBuffer.AddText(
                new EgoRect(area.X, y, prefixW, 18f),
                ui.TextArena.Alloc(spkPrefix),
                12.2f,
                coAcc,
                bold: true,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1,
                zIndex: zIndex);

            int coVis = Math.Clamp((int)MathF.Ceiling(co.PlainText.Length * Math.Clamp(visibleRatio01, 0f, 1f)), 0, co.PlainText.Length);
            DrawTypedRichSpans(
                ui,
                co,
                coVis,
                elapsedTime,
                new EgoRect(area.X + prefixW, y, MathF.Max(40f, area.Width - prefixW), 19f),
                12.4f,
                th.TextBody,
                zIndex);
            y += 19f;
        }
    }

    private static bool DrawVnMiniPill(
        EgoUi ui,
        EgoRect r,
        string label,
        bool active,
        EgoColor accent,
        EgoColor idleText,
        in EgoDialogueTheme th,
        bool inputBlocked,
        int z)
    {
        bool hov = !inputBlocked && r.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
        float fz = r.Height >= 32f ? 12.4f : (r.Height >= 28f ? 11.8f : 10.4f);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = r,
            FillColor = active ? accent.WithAlpha(0.24f) : (hov ? th.PillSelected : th.CanvasVoid.WithAlpha(0.76f)),
            BorderColor = active || hov ? accent : th.BorderDim.WithAlpha(0.70f),
            BorderWidth = active || hov ? 1.35f : 1.0f,
            Radius = EgoCornerRadii.All(r.Height * 0.5f),
            ZIndex = z,
        });
        float textH = MathF.Max(fz + 2f, ui.MeasureText(label.AsSpan(), fz, bold: true).Y);
        ui.DrawBuffer.AddText(new EgoRect(r.X + 4f, r.Center.Y - textH * 0.5f, r.Width - 8f, textH + 2f), ui.TextArena.Alloc(label), fz, active ? accent : (hov ? th.TextBright : idleText), bold: true, textAlign: EgoAlign.Center, zIndex: z + 1);
        return ui.TryConsumePointerRelease(hov);
    }

    /// <summary>
    /// Renders a classic Visual Novel / Galgame drop-cap speaker nameplate:
    /// the first glyph is rendered enlarged and bold in the speaker's accent color,
    /// while the remaining characters keep the original font size in crisp white aligned along the baseline.
    /// Returns the total horizontal width consumed.
    /// </summary>
    internal static float DrawStylizedSpeakerName(
        EgoUi ui,
        float x,
        float y,
        float maxWidth,
        string speakerName,
        float baseFontSize,
        float firstCharFontSize,
        EgoColor firstCharColor,
        EgoColor restColor,
        int zIndex)
    {
        if (string.IsNullOrWhiteSpace(speakerName) || maxWidth <= 8f)
            return 0f;

        string trimmed = speakerName.Trim();
        int firstLen = 1;
        if (Rune.DecodeFromUtf16(trimmed.AsSpan(), out _, out int consumed) == System.Buffers.OperationStatus.Done && consumed > 0)
            firstLen = consumed;

        string firstGlyph = trimmed[..firstLen];
        string restText = firstLen < trimmed.Length ? trimmed[firstLen..] : "";

        EgoVec2 firstM = ui.MeasureText(firstGlyph.AsSpan(), firstCharFontSize, bold: true);
        float firstW = MathF.Max(firstCharFontSize * 0.72f, firstM.X);
        float firstH = MathF.Max(firstCharFontSize + 2f, firstM.Y);
        ui.DrawBuffer.AddText(
            new EgoRect(x, y, MathF.Min(maxWidth, firstW + 2f), firstH),
            ui.TextArena.Alloc(firstGlyph),
            firstCharFontSize,
            firstCharColor,
            bold: true,
            textOverflow: EgoTextOverflow.NoWrap,
            maxLines: 1,
            zIndex: zIndex);

        if (restText.Length == 0 || maxWidth - firstW <= 10f)
            return MathF.Min(maxWidth, firstW + 2f);

        EgoVec2 restM = ui.MeasureText(restText.AsSpan(), baseFontSize, bold: true);
        float restH = MathF.Max(baseFontSize + 2f, restM.Y);
        float restX = x + firstW;
        // Align CJK/Latin baselines precisely using actual scaled font line heights (works across all UiFontScale values!)
        float restY = y + MathF.Max(0f, (firstH - restH) * 0.84f);
        float availRestW = MathF.Max(14f, maxWidth - firstW - 1f);
        float drawRestW = MathF.Min(availRestW, restM.X + 4f);

        ui.DrawBuffer.AddText(
            new EgoRect(restX, restY, drawRestW, restH),
            ui.TextArena.Alloc(restText),
            baseFontSize,
            restColor,
            bold: true,
            textOverflow: EgoTextOverflow.Ellipsis,
            maxLines: 1,
            zIndex: zIndex);

        return MathF.Min(maxWidth, (restX - x) + drawRestW);
    }

    /// <summary>
    /// Renders a framed rounded-square speaker avatar portrait (texture if resolved, else crisp Player icon or monogram).
    /// </summary>
    internal static void DrawVnSpeakerAvatar(
        EgoUi ui,
        EgoRect avR,
        string speakerKey,
        string speakerName,
        EgoColor accent,
        in EgoDialogueTheme th,
        Func<string, string, ulong>? resolveAvatar,
        int zIndex,
        float alpha = 1f)
    {
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = avR,
            FillColor = th.CanvasVoid.WithAlpha(0.92f * alpha),
            BorderColor = accent.WithAlpha(0.76f * alpha),
            BorderWidth = 1.35f,
            Radius = EgoCornerRadii.All(9f),
            ZIndex = zIndex,
        });

        ulong texId = resolveAvatar?.Invoke(speakerKey ?? "", speakerName ?? "") ?? 0UL;
        if (texId != 0UL)
        {
            var inner = new EgoRect(avR.X + 2f, avR.Y + 2f, avR.Width - 4f, avR.Height - 4f);
            ui.DrawBuffer.AddImage(inner, texId, EgoColor.White.WithAlpha(alpha), EgoCornerRadii.All(7f), zIndex + 1);
            return;
        }

        // Subtle inner tinted glow + orbital monogram fallback when no external texture is bound
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(avR.X + 2f, avR.Y + 2f, avR.Width - 4f, avR.Height - 4f),
            FillColor = accent.WithAlpha(0.14f * alpha),
            Radius = EgoCornerRadii.All(7f),
            ZIndex = zIndex + 1,
        });

        string glyph = "✦";
        if (!string.IsNullOrWhiteSpace(speakerName))
        {
            string t = speakerName.Trim();
            int len = 1;
            if (Rune.DecodeFromUtf16(t.AsSpan(), out _, out int c) == System.Buffers.OperationStatus.Done && c > 0)
                len = c;
            glyph = t[..len];
        }
        float monoSize = Math.Clamp(avR.Height * 0.42f, 15f, 24f);
        ui.DrawBuffer.AddText(
            new EgoRect(avR.X, avR.Center.Y - monoSize * 0.60f, avR.Width, monoSize + 4f),
            ui.TextArena.Alloc(glyph),
            monoSize,
            accent.WithAlpha(alpha),
            bold: true,
            textAlign: EgoAlign.Center,
            zIndex: zIndex + 2);
    }

    private static string TranslateMoodTag(string mood) => mood.ToLowerInvariant() switch
    {
        "normal" or "default" => "",
        "smile" or "happy" => "微笑",
        "blush" or "shy" => "害羞",
        "angry" or "fierce" => "严肃",
        "surprised" or "shock" => "惊讶",
        "sad" => "低落",
        "smug" or "confident" => "自信",
        "serious" => "专注",
        "thinking" => "思考",
        "worry" => "担忧",
        "calm" => "沉静",
        "excited" => "雀跃",
        _ => mood,
    };
}

/// <summary>
/// First-class EgoGui Branching Response Menu Widget for EraScript <c>@CHOICE</c> branches:
/// supports <c>HideFailedResponses</c>, <c>#show_if=true</c>, <c>#hide_if=true</c>,
/// locked reason badges (<c>[LOCK: ..., REASON: "..."]</c>), keyboard <c>Up/Down/1..9/Enter</c> + mouse hover/click.
/// </summary>
public static class EgoDialogueResponsesMenu
{
    public static EgoDialogueResponse? Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect anchorArea,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 220,
        bool showBackdropPlate = false,
        bool alignBottom = false)
    {
        EgoDialogueLine? line = state.CurrentLine;
        if (line is null || state.UiHidden || state.BacklogOpen || state.IsTyping || line.Responses.Count == 0)
            return null;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();

        // Filter responses honoring HideFailedResponses + #show_if=true + #hide_if=true (exact DialogueResponsesMenu parity!)
        var visible = new List<EgoDialogueResponse>(line.Responses.Count);
        for (int i = 0; i < line.Responses.Count; i++)
        {
            EgoDialogueResponse r = line.Responses[i];
            if (string.Equals(r.GetTagValue("hide_if"), "true", StringComparison.OrdinalIgnoreCase))
                continue;
            if (state.Config.HideFailedResponses && !r.IsAllowed &&
                !string.Equals(r.GetTagValue("show_if"), "true", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            visible.Add(r);
        }

        if (visible.Count == 0)
            return null;

        var input = ui.Input;
        int allowedCount = visible.Count(static r => r.IsAllowed);
        float itemW = MathF.Max(1f, MathF.Min(780f, anchorArea.Width - 16f));
        float font = anchorArea.Width < 620f ? 16f : 18f;
        float textH = MathF.Max(20f, ui.MeasureText("选项".AsSpan(), font, bold: true).Y);
        float textW = MathF.Max(30f, itemW - 104f);
        bool wrap = visible.Any(r => ui.MeasureText(Caption(r).AsSpan(), font, bold: true).X > textW);
        float itemH = MathF.Max(56f, textH * (wrap ? 2f : 1f) + 22f);
        itemH = MathF.Min(itemH, MathF.Max(48f, anchorArea.Height - 48f));
        const float gap = 12f;
        bool paged = visible.Count > 9 || visible.Count * (itemH + gap) - gap > anchorArea.Height;
        float pagerH = paged ? 48f : 0f;
        int capacity = Math.Clamp((int)((anchorArea.Height - pagerH + gap) / (itemH + gap)), 1, 9);
        int pages = (visible.Count + capacity - 1) / capacity;
        state.ResponsePage = Math.Clamp(state.ResponsePage, 0, pages - 1);
        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
        if (!inputBlocked && paged)
        {
            int delta = input.NavPageDelta;
            if (ui.TryConsumeScrollWheel(anchorArea, out var wheel)) delta = -Math.Sign(wheel.Y);
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float cx = anchorArea.Center.X + dir * 82f;
                var hit = new EgoRect(cx - 34f, anchorArea.Bottom - 44f, 68f, 44f);
                bool hot = hit.Contains(input.PointerPos);
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect, Rect = hit, Radius = EgoCornerRadii.All(9f),
                    FillColor = hot ? th.PillSelected : th.PanelTop, ZIndex = baseZIndex + 3
                });
                ui.DrawBuffer.AddText(hit, ui.TextArena.Alloc(dir < 0 ? "‹" : "›"), 19f,
                    th.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);
                if (hot && ui.TryConsumePointerRelease()) delta = dir;
            }
            if (delta != 0)
            {
                state.ResponsePage = (state.ResponsePage + Math.Sign(delta) + pages) % pages;
                int first = state.ResponsePage * capacity;
                state.FocusedResponseIndex = first;
                for (int i = first; i < Math.Min(first + capacity, visible.Count); i++)
                    if (visible[i].IsAllowed) { state.FocusResponse(i, visible[i]); break; }
            }
        }

        // Keyboard navigation (Up / Down / Enter / Space / 1..9)
        if (!inputBlocked && allowedCount > 0)
        {
            if (input.PressedKey == EgoKey.Up || input.NavDir == EgoNavDir.Up)
            {
                int nextIdx = FindNextAllowedIndex(visible, state.FocusedResponseIndex, -1);
                state.FocusResponse(nextIdx, visible[nextIdx]);
            }
            else if (input.PressedKey == EgoKey.Down || input.NavDir == EgoNavDir.Down)
            {
                int nextIdx = FindNextAllowedIndex(visible, state.FocusedResponseIndex, +1);
                state.FocusResponse(nextIdx, visible[nextIdx]);
            }
            else if (input.NavAccept || input.PressedKey is EgoKey.Enter or EgoKey.Space)
            {
                int idx = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
                if (visible[idx].IsAllowed && idx / capacity == state.ResponsePage)
                {
                    state.SelectResponse(visible[idx]);
                    return visible[idx];
                }
            }
            else if (input.TypedChar is >= '1' and <= '9')
            {
                int numIdx = state.ResponsePage * capacity + input.TypedChar - '1';
                if (numIdx / capacity == state.ResponsePage && numIdx < visible.Count && visible[numIdx].IsAllowed)
                {
                    state.FocusResponse(numIdx, visible[numIdx]);
                    state.SelectResponse(visible[numIdx]);
                    return visible[numIdx];
                }
            }
        }

        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
        if (!visible[state.FocusedResponseIndex].IsAllowed && allowedCount > 0)
        {
            int firstAllowed = FindNextAllowedIndex(visible, state.FocusedResponseIndex, +1);
            state.FocusResponse(firstAllowed, visible[firstAllowed]);
        }
        else if (visible[state.FocusedResponseIndex].IsAllowed)
        {
            state.FocusResponse(state.FocusedResponseIndex, visible[state.FocusedResponseIndex]);
        }

        if (input.NavDir is EgoNavDir.Up or EgoNavDir.Down || input.PressedKey is EgoKey.Up or EgoKey.Down)
            state.ResponsePage = state.FocusedResponseIndex / capacity;
        int offset = state.ResponsePage * capacity;
        int shown = Math.Min(capacity, visible.Count - offset);
        float totalH = shown * itemH + (shown - 1) * gap;
        float startX = anchorArea.X + (anchorArea.Width - itemW) * 0.5f;
        float startY = anchorArea.Y + MathF.Max(0f, anchorArea.Height - pagerH - totalH) * (alignBottom ? 1f : 0.5f);
        if (paged)
            ui.DrawBuffer.AddText(new EgoRect(anchorArea.Center.X - 46f, anchorArea.Bottom - 34f, 92f, 28f),
                ui.TextArena.Alloc($"{state.ResponsePage + 1} / {pages}"), 14f, th.TextBright,
                bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);

        if (showBackdropPlate)
        {
            var plate = new EgoRect(startX - 18f, startY - 18f, itemW + 36f, totalH + 36f);
            EgoOrbitalPrimitives.DrawRoundedPanel(
                ui, plate, 18f,
                th.CanvasVoid.WithAlpha(0.76f), th.PanelBottom.WithAlpha(0.84f),
                th.AccentCyan.WithAlpha(0.36f), th.AccentGold.WithAlpha(0.45f),
                borderWidth: 1.1f, frostStrength: 0.16f, zIndex: baseZIndex - 1);
        }

        EgoDialogueResponse? chosen = null;

        for (int i = offset; i < offset + shown; i++)
        {
            EgoDialogueResponse resp = visible[i];
            var r = new EgoRect(startX, startY + (i - offset) * (itemH + gap), itemW, itemH);
            bool hov = !inputBlocked && resp.IsAllowed && r.Contains(input.PointerPos);
            if (hov && (input.PointerPressed || input.PointerReleased || input.PointerDelta.X != 0 || input.PointerDelta.Y != 0))
                state.FocusResponse(i, resp);
            bool focused = resp.IsAllowed && state.FocusedResponseIndex == i;

            EgoColor accent = resp.IsAllowed ? th.AccentCyan : th.BorderDim;
            EgoColor ink = resp.IsAllowed ? th.TextBright : th.TextMuted;
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X, r.Y + 4f, r.Width, r.Height),
                FillColor = EgoColor.FromRgba(6, 25, 50, 80), Radius = EgoCornerRadii.All(9f),
                ZIndex = baseZIndex
            });
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = r, Radius = EgoCornerRadii.All(9f),
                FillColor = focused || hov ? th.PillSelected.WithAlpha(1f) : th.PanelTop.WithAlpha(0.99f),
                BorderColor = focused ? accent : th.BorderDim, BorderWidth = focused ? 2.6f : 1f,
                Chamfer = new EgoCornerRadii(0, 0, 14f, 0), ZIndex = baseZIndex + 1
            });
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X + 4f, r.Y + 6f, 5f, r.Height - 12f),
                FillColor = focused ? accent : th.BorderDim, Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 2
            });
            var badge = new EgoRect(r.X + 12f, r.Center.Y - textH * 0.5f, 40f, textH);
            ui.DrawBuffer.AddText(badge, ui.TextArena.Alloc(resp.IsAllowed ? $"{i - offset + 1}" : "×"),
                13f, ink, bold: true, textAlign: EgoAlign.Center, maxLines: 1, zIndex: baseZIndex + 2);
            string caption = Caption(resp);
            bool twoLines = ui.MeasureText(caption.AsSpan(), font, bold: true).X > textW;
            float lineH = MathF.Min(r.Height - 6f, textH * (twoLines ? 2f : 1f) + 4f);
            ui.DrawBuffer.AddText(
                new EgoRect(r.X + 52f, r.Center.Y - lineH * 0.5f, textW, lineH),
                ui.TextArena.Alloc(caption), font, ink, bold: true, textAlign: EgoAlign.Center,
                textOverflow: EgoTextOverflow.Ellipsis, maxLines: 2, zIndex: baseZIndex + 2);
            if (focused)
                ui.DrawBuffer.AddText(new EgoRect(r.Right - 48f, badge.Y, 38f, textH), ui.TextArena.Alloc("›"), font,
                    accent, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 2);

            if (hov && ui.TryConsumePointerRelease())
            {
                chosen = resp;
                state.SelectResponse(resp);
            }
        }

        return chosen;
    }

    private static string Caption(EgoDialogueResponse choice) =>
        !choice.IsAllowed && !string.IsNullOrEmpty(choice.ConditionAsText)
            ? $"{choice.Text}   ·   {choice.ConditionAsText}" : choice.Text;

    private static int FindNextAllowedIndex(List<EgoDialogueResponse> list, int cur, int dir)
    {
        int n = list.Count;
        for (int step = 1; step <= n; step++)
        {
            int idx = (cur + dir * step + n) % n;
            if (list[idx].IsAllowed) return idx;
        }
        return cur;
    }
}

/// <summary>
/// First-class EgoGui Scrollable Story Recap &amp; VN Backlog History Modal (<c>剧情回顾与对话日志</c>)
/// with filter tabs (<c>全部 / 角色对话 / 旁白与行动</c>), speaker accents, expression badges,
/// clickable speaker portrait inspection, scrollbar thumb, SafeArea compliance, and optional voice replay.
/// </summary>
public static class EgoDialogueBacklogView
{
    private static int s_filterMode; // 0 = 全部, 1 = 仅角色对话, 2 = 旁白与事件

    public static void Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect viewportBounds,
        Action<string>? onReplayVoice = null,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 340,
        Func<string, string, ulong>? resolveSpeakerAvatar = null,
        Action<string, string>? onInspectSpeaker = null)
    {
        if (!state.BacklogOpen)
            return;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();
        EgoRect safe = ui.Input.SafeViewportRect;
        if (safe.Width < 200f || safe.Height < 200f)
            safe = viewportBounds;
        bool compact = safe.Height < 520f || safe.Width < 900f;

        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = viewportBounds,
            FillColor = th.BackdropScrim.WithAlpha(0.80f),
            ZIndex = baseZIndex,
        });

        float mw = MathF.Min(920f, safe.Width - (compact ? 16f : 44f));
        float mh = MathF.Min(680f, safe.Height - (compact ? 14f : 40f));
        var modal = new EgoRect(safe.X + (safe.Width - mw) * 0.5f, safe.Y + (safe.Height - mh) * 0.5f, mw, mh);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, modal, compact ? 14f : 18f, th.PanelTop, th.PanelBottom, th.AccentCyan, th.AccentGold, 1.35f, 0.18f, zIndex: baseZIndex + 1);

        float pad = compact ? 12f : 20f;
        float hdrY = modal.Y + (compact ? 10f : 14f);
        float btnH = compact ? 28f : 34f;

        // Close Button
        string closeLbl = compact ? "关闭" : "关闭 [Esc]";
        float closeW = MathF.Max(74f, ui.MeasureText(closeLbl.AsSpan(), 12.2f, bold: true).X + 26f);
        var closeR = new EgoRect(modal.Right - pad - closeW, hdrY, closeW, btnH);
        bool closeHov = closeR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = closeR,
            FillColor = closeHov ? th.PillSelected : th.PillBg,
            BorderColor = closeHov ? th.AccentCyan : th.BorderDim,
            BorderWidth = 1.2f,
            Radius = EgoCornerRadii.All(btnH * 0.5f),
            ZIndex = baseZIndex + 2,
        });
        float clH = MathF.Max(16f, ui.MeasureText(closeLbl.AsSpan(), 12.2f, bold: true).Y);
        ui.DrawBuffer.AddText(new EgoRect(closeR.X + 4f, closeR.Center.Y - clH * 0.5f, closeR.Width - 8f, clH + 2f), ui.TextArena.Alloc(closeLbl), 12.2f, th.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
        if (closeHov && ui.TryConsumePointerRelease())
        {
            state.BacklogOpen = false;
            return;
        }

        // Jump-to-Latest Button (when scrolled down)
        float rightEdge = closeR.X - 8f;
        if (state.BacklogScrollOffset > 20f)
        {
            const string topLbl = "↑ 最新";
            float topW = MathF.Max(66f, ui.MeasureText(topLbl.AsSpan(), 11.4f, bold: true).X + 20f);
            var topR = new EgoRect(rightEdge - topW, hdrY, topW, btnH);
            bool topHov = topR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
            ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = topR, FillColor = topHov ? th.PillSelected : th.PillBg, BorderColor = topHov ? th.AccentGold : th.AccentGold.WithAlpha(0.55f), BorderWidth = 1.1f, Radius = EgoCornerRadii.All(btnH * 0.5f), ZIndex = baseZIndex + 2 });
            ui.DrawBuffer.AddText(new EgoRect(topR.X, topR.Center.Y - 8f, topR.Width, 16f), ui.TextArena.Alloc(topLbl), 11.4f, th.AccentGold.EnsureReadableOn(th.PillBg, 4.2f), bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
            if (topHov && ui.TryConsumePointerRelease())
                state.BacklogScrollOffset = 0f;
            rightEdge = topR.X - 8f;
        }

        // Header Title
        string hdrTxt = $"✦ 剧情回顾与对话日志（共 {state.Backlog.Count} 条）";
        float hdrFz = compact ? 13.8f : 15.6f;
        float hdrH = MathF.Max(hdrFz + 3f, ui.MeasureText(hdrTxt.AsSpan(), hdrFz, bold: true).Y);
        ui.DrawBuffer.AddText(new EgoRect(modal.X + pad, hdrY + (btnH - hdrH) * 0.5f, MathF.Max(120f, rightEdge - modal.X - pad - 6f), hdrH + 2f), ui.TextArena.Alloc(hdrTxt), hdrFz, th.AccentGold.EnsureReadableOn(th.PanelTop, 4.5f), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 2);

        // Filter Chip Strip: [全部] [角色对话] [旁白与事件] + Hint
        float fltY = hdrY + btnH + (compact ? 6f : 8f);
        float fltH = compact ? 24f : 28f;
        ReadOnlySpan<string> fltLabels = ["全部记录", "角色对话", "旁白与事件"];
        float fx = modal.X + pad;
        for (int f = 0; f < fltLabels.Length; f++)
        {
            bool act = s_filterMode == f;
            float fw = MathF.Max(74f, ui.MeasureText(fltLabels[f].AsSpan(), 11.4f, bold: true).X + 24f);
            var fr = new EgoRect(fx, fltY, fw, fltH);
            bool hov = fr.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = fr,
                FillColor = act ? th.AccentCyan.WithAlpha(0.22f) : (hov ? th.PillSelected : th.PillBg),
                BorderColor = act || hov ? th.AccentCyan : th.BorderDim.WithAlpha(0.65f),
                BorderWidth = act ? 1.3f : 1.0f,
                Radius = EgoCornerRadii.All(fltH * 0.5f),
                ZIndex = baseZIndex + 2,
            });
            ui.DrawBuffer.AddText(new EgoRect(fr.X + 4f, fr.Center.Y - 8f, fr.Width - 8f, 16f), ui.TextArena.Alloc(fltLabels[f]), 11.4f, act ? th.AccentCyan.EnsureReadableOn(th.PanelTop, 4.2f) : th.TextBright, bold: act || hov, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
            if (hov && ui.TryConsumePointerRelease())
            {
                s_filterMode = f;
                state.BacklogScrollOffset = 0f;
            }
            fx += fw + 7f;
        }

        if (!compact && onInspectSpeaker is not null && modal.Right - pad - fx >= 160f)
        {
            ui.DrawBuffer.AddText(new EgoRect(fx + 6f, fltY + 5f, modal.Right - pad - fx - 6f, 16f), ui.TextArena.Alloc("点击角色头像可直达人物情报 · 滚轮翻阅"), 10.4f, th.TextMuted, bold: false, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 2);
        }

        float listTop = fltY + fltH + (compact ? 6f : 10f);
        var listVp = new EgoRect(modal.X + pad, listTop, modal.Width - pad * 2f, MathF.Max(90f, modal.Bottom - listTop - pad));
        if (ui.TryConsumeScrollWheel(listVp, out EgoVec2 delta))
            state.BacklogScrollOffset = MathF.Max(0f, state.BacklogScrollOffset - delta.Y * 48f);

        // Filter entries cleanly
        var filtered = new List<EgoDialogueBacklogEntry>(state.Backlog.Count);
        for (int i = state.Backlog.Count - 1; i >= 0; i--)
        {
            EgoDialogueBacklogEntry e = state.Backlog[i];
            bool isDialogue = !string.IsNullOrWhiteSpace(e.Character) &&
                              !string.Equals(e.Character, "旁白", StringComparison.Ordinal) &&
                              !string.Equals(e.Character, "系统", StringComparison.Ordinal) &&
                              !e.Character.Contains("据点", StringComparison.Ordinal) &&
                              !e.Character.Contains("城区", StringComparison.Ordinal);
            if (s_filterMode == 1 && !isDialogue) continue;
            if (s_filterMode == 2 && isDialogue) continue;
            filtered.Add(e);
        }

        if (filtered.Count == 0)
        {
            ui.DrawBuffer.AddText(new EgoRect(listVp.X + 16f, listVp.Y + 32f, listVp.Width - 32f, 24f), ui.TextArena.Alloc("当前筛选分类下暂无历史记录。"), 13.0f, th.TextMuted, bold: false, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
            if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
                state.BacklogOpen = false;
            return;
        }

        float contentW = listVp.Width - 14f;
        float avSz = compact ? 42f : 50f;
        float textColW = MathF.Max(140f, contentW - (avSz + 38f));
        float totalH = 6f;
        for (int i = 0; i < filtered.Count; i++)
        {
            var e = filtered[i];
            float bh = MathF.Max(22f, ui.MeasureText(e.PlainText.AsSpan(), 13.2f, bold: false, maxWidth: textColW).Y);
            float cardH = MathF.Max(avSz + 18f, 36f + bh + (string.IsNullOrEmpty(e.ThoughtText) ? 10f : 28f));
            totalH += cardH + 6f;
        }

        float maxScroll = MathF.Max(0f, totalH - listVp.Height);
        state.BacklogScrollOffset = Math.Clamp(state.BacklogScrollOffset, 0f, maxScroll);

        ui.DrawBuffer.PushClip(listVp);
        float y = listVp.Y + 4f - state.BacklogScrollOffset;
        bool inListVp = listVp.Contains(ui.Input.PointerPos);

        for (int i = 0; i < filtered.Count; i++)
        {
            EgoDialogueBacklogEntry e = filtered[i];
            EgoColor ac = th.ResolveReadableAccent(e.AccentHex, th.AccentCyan);
            float bodyH = MathF.Max(22f, ui.MeasureText(e.PlainText.AsSpan(), 13.2f, bold: false, maxWidth: textColW).Y);
            float cardH = MathF.Max(avSz + 18f, 36f + bodyH + (string.IsNullOrEmpty(e.ThoughtText) ? 10f : 28f));

            if (y + cardH >= listVp.Y - 10f && y <= listVp.Bottom + 10f)
            {
                var cr = new EgoRect(listVp.X, y, contentW, cardH);
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = cr,
                    FillColor = th.PillBg.WithAlpha(0.88f),
                    BorderColor = ac.WithAlpha(0.36f),
                    BorderWidth = 1f,
                    Radius = EgoCornerRadii.All(9f),
                    ZIndex = baseZIndex + 2,
                });
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(cr.X + 3f, cr.Y + 7f, 3.5f, cr.Height - 14f),
                    FillColor = ac,
                    Radius = EgoCornerRadii.All(2f),
                    ZIndex = baseZIndex + 3,
                });

                string spk = string.IsNullOrWhiteSpace(e.Character) ? "旁白" : e.Character;
                var avR = new EgoRect(cr.X + 12f, cr.Y + 9f, avSz, avSz);
                EgoDialogueBalloon.DrawVnSpeakerAvatar(ui, avR, e.SpeakerKey, spk, ac, in th, resolveSpeakerAvatar, baseZIndex + 3);

                if (onInspectSpeaker is not null && inListVp && avR.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
                {
                    state.BacklogOpen = false;
                    onInspectSpeaker(e.SpeakerKey ?? "", spk);
                    ui.DrawBuffer.PopClip();
                    return;
                }

                float textX = avR.Right + 12f;
                float headerMaxW = MathF.Max(90f, cr.Right - textX - 138f);
                EgoDialogueBalloon.DrawStylizedSpeakerName(
                    ui,
                    textX,
                    cr.Y + 5f,
                    headerMaxW,
                    spk,
                    baseFontSize: 12.6f,
                    firstCharFontSize: compact ? 17.5f : 20.0f,
                    firstCharColor: ac,
                    restColor: th.SpeakerNameRest,
                    zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.VoicePath) && onReplayVoice is not null)
                {
                    var vr = new EgoRect(cr.Right - 156f, cr.Y + 6f, 84f, 26f);
                    bool vHov = inListVp && vr.Contains(ui.Input.PointerPos);
                    ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = vr, FillColor = ac.WithAlpha(vHov ? 0.30f : 0.16f), BorderColor = ac.WithAlpha(0.70f), BorderWidth = 1.0f, Radius = EgoCornerRadii.All(13f), ZIndex = baseZIndex + 3 });
                    ui.DrawBuffer.AddText(new EgoRect(vr.X, vr.Center.Y - 7f, vr.Width, 16f), ui.TextArena.Alloc("▶ 语音"), 11.0f, ac, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);
                    if (vHov && ui.TryConsumePointerRelease())
                        onReplayVoice(e.VoicePath);
                }

                if (!string.IsNullOrEmpty(e.Timestamp))
                    ui.DrawBuffer.AddText(new EgoRect(cr.Right - 64f, cr.Y + 8f, 54f, 15f), ui.TextArena.Alloc(e.Timestamp), 9.8f, th.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true, zIndex: baseZIndex + 3);

                ui.DrawBuffer.AddText(new EgoRect(textX, cr.Y + 32f, textColW, bodyH + 4f), ui.TextArena.Alloc(e.PlainText), 13.2f, th.TextBright, bold: false, textOverflow: EgoTextOverflow.Wrap, zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.ThoughtText))
                    ui.DrawBuffer.AddText(new EgoRect(textX, cr.Bottom - 20f, textColW, 15f), ui.TextArena.Alloc(e.ThoughtText), 10.6f, th.AccentRose, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 3);
            }

            y += cardH + 6f;
        }
        ui.DrawBuffer.PopClip();

        // Visible scrollbar thumb
        if (maxScroll > 1f)
        {
            float trackH = listVp.Height - 4f;
            float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, totalH)) * trackH, 26f, trackH);
            float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.BacklogScrollOffset / maxScroll);
            ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, listVp.Y + 2f, 3.5f, trackH), FillColor = th.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 4 });
            ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = th.AccentCyan.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 5 });
        }

        if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
            state.BacklogOpen = false;
    }
}
