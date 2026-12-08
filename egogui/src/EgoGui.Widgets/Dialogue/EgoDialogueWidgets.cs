using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Live theme palette for EgoGui's Dialogue Manager / VN / Galgame widgets.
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
}

/// <summary>
/// First-class EgoGui Visual Novel &amp; Galgame Dialogue Balloon Widget
/// (directly adapts Godot Dialogue Manager's <c>ExampleBalloon</c> + <c>DialogueLabel</c> into zero-GC EgoGui rendering).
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
        int baseZIndex = 10)
    {
        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();

        // Screen Flash overlay driven by [#flash] stage tag
        if (state.StageFlashAlpha > 0.01f)
        {
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = viewportBounds,
                FillColor = EgoColor.White.WithAlpha(state.StageFlashAlpha * 0.55f),
                ZIndex = baseZIndex + 160,
            });
        }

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
            if (!inputBlocked && ui.Input.PointerReleased)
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
        EgoColor accent = EgoColor.FromHex(line.AccentHex, th.AccentCyan);
        bool ctrlClicked = false;

        // 1. Frosted Main Dialogue Box Panel
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, box, 16f,
            th.PanelTop.WithAlpha(0.94f), th.PanelBottom.WithAlpha(0.96f),
            accent.WithAlpha(0.62f), accent, 1.35f, frostStrength: 0.16f, zIndex: z);

        // Subtle top rim highlight shimmer
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(box.X + 20f, box.Y + 1.2f, box.Width - 40f, 1.4f),
            FillColor = accent.WithAlpha(0.32f),
            Radius = EgoCornerRadii.All(1f),
            ZIndex = z + 1,
        });

        // 2. Speaker Header Ribbon (left) + Optional Mood Badge
        float leftCursor = box.X + 16f;
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(leftCursor, box.Y + 11f, 3.5f, 18f),
            FillColor = accent,
            Radius = EgoCornerRadii.All(2f),
            ZIndex = z + 2,
        });
        leftCursor += 10f;

        string speakerTxt = !string.IsNullOrWhiteSpace(line.Character) ? line.Character : "旁白";
        float spkW = MathF.Min(box.Width * 0.42f, ui.MeasureText(speakerTxt.AsSpan(), 14.0f, bold: true).X + 8f);
        ui.DrawBuffer.AddText(new EgoRect(leftCursor, box.Y + 10f, spkW, 20f), ui.TextArena.Alloc(speakerTxt), 14.0f, accent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
        leftCursor += spkW + 6f;

        if (!string.IsNullOrEmpty(line.ExpressionTag))
        {
            string moodLabel = TranslateMoodTag(line.ExpressionTag);
            float mw = MathF.Max(42f, ui.MeasureText(moodLabel.AsSpan(), 9.4f, bold: true).X + 14f);
            var mr = new EgoRect(leftCursor, box.Y + 11f, mw, 18f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = mr,
                FillColor = accent.WithAlpha(0.16f),
                BorderColor = accent.WithAlpha(0.55f),
                BorderWidth = 0.9f,
                Radius = EgoCornerRadii.All(9f),
                ZIndex = z + 2,
            });
            ui.DrawBuffer.AddText(new EgoRect(mr.X + 4f, mr.Y + 2.5f, mr.Width - 8f, 14f), ui.TextArena.Alloc(moodLabel), 9.4f, accent, bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
            leftCursor += mw + 8f;
        }

        // 3. Top-Right VN Playback Toolbar: [剧场] [NVL] [AUTO] [SKIP] [回顾] [隐藏] + Timestamp
        float rx = box.Right - 14f;
        const float pillH = 20f;
        float pillY = box.Y + 10f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 42f, pillY, 42f, pillH), "隐藏", false, th.BorderDim, th.TextMuted, in th, inputBlocked, z + 3))
        {
            state.UiHidden = true;
            ctrlClicked = true;
        }
        rx -= 47f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 44f, pillY, 44f, pillH), "回顾", state.BacklogOpen, th.AccentCyan, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.BacklogOpen = !state.BacklogOpen;
            ctrlClicked = true;
        }
        rx -= 49f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 46f, pillY, 46f, pillH), "SKIP", state.SkipMode, th.AccentRose, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.SkipMode = !state.SkipMode;
            if (state.SkipMode) state.AutoMode = false;
            ctrlClicked = true;
        }
        rx -= 51f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 48f, pillY, 48f, pillH), "AUTO", state.AutoMode, th.AccentEmerald, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.AutoMode = !state.AutoMode;
            if (state.AutoMode) state.SkipMode = false;
            ctrlClicked = true;
        }
        rx -= 53f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 44f, pillY, 44f, pillH), "NVL", false, th.AccentGold, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
            ctrlClicked = true;
        }
        rx -= 49f;

        if (actions.OnToggleStoryTheater is not null)
        {
            string thLbl = string.IsNullOrEmpty(actions.StoryTheaterLabel) ? "VN剧场" : actions.StoryTheaterLabel;
            float tw = MathF.Max(56f, ui.MeasureText(thLbl.AsSpan(), 9.4f, bold: true).X + 16f);
            if (DrawVnMiniPill(ui, new EgoRect(rx - tw, pillY, tw, pillH), thLbl, actions.StoryTheaterActive, th.AccentGold, th.AccentGold, in th, inputBlocked, z + 3))
            {
                actions.OnToggleStoryTheater.Invoke();
                ctrlClicked = true;
            }
            rx -= (tw + 6f);
        }

        if (!string.IsNullOrEmpty(line.Timestamp) && rx - leftCursor > 62f)
        {
            ui.DrawBuffer.AddText(new EgoRect(rx - 56f, box.Y + 12f, 52f, 16f), ui.TextArena.Alloc(line.Timestamp), 10.2f, th.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true, zIndex: z + 2);
        }

        // 4. Typed Rich-Text Body Area (CJK + Latin wrapping, [color]/[b]/[mark]/[ruby]/[wave]/[shake])
        bool hasThought = !string.IsNullOrWhiteSpace(line.ThoughtText);
        bool hasRuby = line.Spans.Any(static s => !string.IsNullOrEmpty(s.RubyAnnotation));
        float bodyTop = box.Y + (hasRuby ? 43f : 36f);
        float bodyBottom = hasThought ? (box.Bottom - 26f) : (box.Bottom - 10f);
        var bodyRect = new EgoRect(box.X + 24f, bodyTop, box.Width - 56f, MathF.Max(26f, bodyBottom - bodyTop));

        DrawTypedRichSpans(ui, line, state.VisibleCharacters, state.ElapsedTime, bodyRect, 14.2f, th.TextBright, z + 2);

        // 5. Optional Inner Thought Subline
        if (hasThought)
        {
            ui.DrawBuffer.AddText(new EgoRect(box.X + 24f, box.Bottom - 23f, box.Width - 56f, 17f), ui.TextArena.Alloc(line.ThoughtText), 11.4f, th.AccentRose, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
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
        if (!inputBlocked && !ctrlClicked && box.Contains(ui.Input.PointerPos) && ui.Input.PointerReleased)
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

        float pageW = MathF.Min(920f, vp.Width - 64f);
        float pageH = MathF.Min(vp.Height - 96f, 680f);
        var page = new EgoRect(vp.X + (vp.Width - pageW) * 0.5f, vp.Y + (vp.Height - pageH) * 0.5f, pageW, pageH);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, page, 18f,
            th.PanelTop.WithAlpha(0.92f), th.PanelBottom.WithAlpha(0.95f),
            th.AccentCyan.WithAlpha(0.45f), th.AccentGold, 1.2f, frostStrength: 0.16f, zIndex: z + 1);

        // NVL Top Header + Control Pills
        ui.DrawBuffer.AddText(new EgoRect(page.X + 24f, page.Y + 14f, 260f, 22f), ui.TextArena.Alloc("✦ NVL 沉浸小说剧场模式"), 13.6f, th.AccentGold, bold: true, zIndex: z + 2);

        float rx = page.Right - 20f;
        const float ph = 24f;
        float py = page.Y + 12f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 74f, py, 74f, ph), "返回 ADV", false, th.AccentCyan, th.AccentCyan, in th, inputBlocked, z + 3))
        {
            state.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
            ctrlClicked = true;
        }
        rx -= 80f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 52f, py, 52f, ph), "回顾", state.BacklogOpen, th.AccentCyan, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.BacklogOpen = !state.BacklogOpen;
            ctrlClicked = true;
        }
        rx -= 58f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 54f, py, 54f, ph), "SKIP", state.SkipMode, th.AccentRose, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.SkipMode = !state.SkipMode;
            if (state.SkipMode) state.AutoMode = false;
            ctrlClicked = true;
        }
        rx -= 60f;

        if (DrawVnMiniPill(ui, new EgoRect(rx - 56f, py, 56f, ph), "AUTO", state.AutoMode, th.AccentEmerald, th.TextBody, in th, inputBlocked, z + 3))
        {
            state.AutoMode = !state.AutoMode;
            if (state.AutoMode) state.SkipMode = false;
            ctrlClicked = true;
        }
        rx -= 62f;

        if (actions.OnToggleStoryTheater is not null && actions.StoryTheaterActive)
        {
            if (DrawVnMiniPill(ui, new EgoRect(rx - 72f, py, 72f, ph), "退出剧场", true, th.AccentRose, th.AccentRose, in th, inputBlocked, z + 3))
            {
                actions.OnToggleStoryTheater.Invoke();
                ctrlClicked = true;
            }
        }

        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(page.X + 20f, page.Y + 46f, page.Width - 40f, 1f),
            FillColor = th.BorderDim.WithAlpha(0.50f),
            ZIndex = z + 2,
        });

        // Render accumulated NVL page paragraphs (strictly above optional choice dock so ZERO overlap!)
        bool showChoicesInNvl = !state.IsTyping && activeLine.Responses.Count > 0;
        float choicesReserve = showChoicesInNvl ? MathF.Min(238f, activeLine.Responses.Count * 50f + 22f) : 0f;
        float textAreaTop = page.Y + 56f;
        float maxBottom = page.Bottom - 36f - choicesReserve;
        var textClip = new EgoRect(page.X + 20f, textAreaTop, page.Width - 40f, MathF.Max(80f, maxBottom - textAreaTop));

        ui.DrawBuffer.PushClip(textClip);
        float y = textAreaTop + 4f;
        float contentW = page.Width - 56f;

        int startIdx = Math.Max(0, state.NvlPageLines.Count - 6);
        for (int i = startIdx; i < state.NvlPageLines.Count && y < maxBottom; i++)
        {
            EgoDialogueLine ln = state.NvlPageLines[i];
            bool isLatest = i == state.NvlPageLines.Count - 1;
            EgoColor spkCol = EgoColor.FromHex(ln.AccentHex, th.AccentCyan);
            int visLimit = isLatest ? state.VisibleCharacters : ln.PlainText.Length;
            bool lineHasRuby = ln.Spans.Any(static s => !string.IsNullOrEmpty(s.RubyAnnotation));

            if (!string.IsNullOrWhiteSpace(ln.Character))
            {
                ui.DrawBuffer.AddText(new EgoRect(page.X + 28f, y, contentW, 18f), ui.TextArena.Alloc(ln.Character), 12.6f, spkCol.WithAlpha(isLatest ? 1f : 0.82f), bold: true, zIndex: z + 2);
                y += lineHasRuby ? 28f : 22f;
            }
            else if (lineHasRuby)
            {
                y += 8f;
            }

            float availH = MathF.Max(22f, maxBottom - y);
            float usedH = DrawTypedRichSpans(ui, ln, visLimit, state.ElapsedTime, new EgoRect(page.X + 28f, y, contentW, availH), 14.4f, isLatest ? th.TextBright : th.TextBody.WithAlpha(0.86f), z + 2);
            y += usedH + 14f;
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

        if (!inputBlocked && !ctrlClicked && !showChoicesInNvl && page.Contains(ui.Input.PointerPos) && ui.Input.PointerReleased)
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
        EgoColor accent = EgoColor.FromHex(line.AccentHex, th.AccentCyan);
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, box, 12f, th.PanelTop, th.PanelBottom, accent.WithAlpha(0.65f), accent, 1.2f, 0.12f, zIndex: z);

        if (!string.IsNullOrWhiteSpace(line.Character))
            ui.DrawBuffer.AddText(new EgoRect(box.X + 14f, box.Y + 8f, box.Width - 28f, 18f), ui.TextArena.Alloc(line.Character), 12.8f, accent, bold: true, zIndex: z + 1);

        DrawTypedRichSpans(ui, line, state.VisibleCharacters, state.ElapsedTime, new EgoRect(box.X + 14f, box.Y + 28f, box.Width - 36f, MathF.Max(20f, box.Height - 36f)), 13.0f, th.TextBright, z + 1);

        if (!state.IsTyping && line.Responses.Count == 0)
            ui.DrawBuffer.AddText(new EgoRect(box.Right - 22f, box.Bottom - 20f, 16f, 16f), ui.TextArena.Alloc("▼"), 10.0f, th.AccentGold, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

        if (!inputBlocked && box.Contains(ui.Input.PointerPos) && ui.Input.PointerReleased)
            state.HandlePrimaryAdvance();
    }

    /// <summary>
    /// Renders Dialogue Manager rich-text spans clipped cleanly to <paramref name="visibleCharacters"/>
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
                float measuredH = MathF.Max(fz * 1.45f, ui.MeasureText(vis.AsSpan(), fz, bold: bold, maxWidth: area.Width).Y);
                var drawRect = new EgoRect(area.X, area.Y, area.Width, MathF.Min(area.Height, measuredH + 4f));
                ui.DrawBuffer.AddText(drawRect, ui.TextArena.Alloc(vis), fz, fg, bold: bold, textOverflow: EgoTextOverflow.Wrap, zIndex: zIndex);
                return measuredH;
            }
        }

        // Multi-span styled flow layout with exact visible-character clipping!
        float lineHeight = baseFontSize * 1.55f;
        float cx = area.X;
        float cy = area.Y;
        float maxRight = area.Right;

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

                if (cy + fz > area.Bottom + 4f)
                    return cy - area.Y;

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

        return MathF.Max(lineHeight, (cy - area.Y) + lineHeight);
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
        bool hov = !inputBlocked && r.Contains(ui.Input.PointerPos);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = r,
            FillColor = active ? accent.WithAlpha(0.24f) : (hov ? th.PillSelected : th.CanvasVoid.WithAlpha(0.68f)),
            BorderColor = active || hov ? accent : th.BorderDim.WithAlpha(0.60f),
            BorderWidth = active || hov ? 1.2f : 0.8f,
            Radius = EgoCornerRadii.All(r.Height * 0.5f),
            ZIndex = z,
        });
        ui.DrawBuffer.AddText(new EgoRect(r.X + 3f, r.Center.Y - 6.5f, r.Width - 6f, 14f), ui.TextArena.Alloc(label), 9.2f, active ? accent : (hov ? th.TextBright : idleText), bold: active || hov, textAlign: EgoAlign.Center, zIndex: z + 1);
        return hov && ui.Input.PointerReleased;
    }

    private static string TranslateMoodTag(string mood) => mood.ToLowerInvariant() switch
    {
        "smile" or "happy" => "微笑",
        "blush" or "shy" => "害羞",
        "angry" or "fierce" => "严肃",
        "surprised" or "shock" => "惊讶",
        "sad" => "低落",
        "smug" or "confident" => "自信",
        "serious" => "专注",
        _ => mood,
    };
}

/// <summary>
/// First-class EgoGui Branching Response Menu Widget (exact feature parity with Godot Dialogue Manager's
/// <c>DialogueResponsesMenu</c>: <c>HideFailedResponses</c>, <c>#show_if=true</c>, <c>#hide_if=true</c>,
/// disabled condition display, keyboard <c>Up/Down/1..9/Enter</c> + mouse hover/click).
/// </summary>
public static class EgoDialogueResponsesMenu
{
    public static EgoDialogueResponse? Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect anchorArea,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 220)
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

        // Keyboard navigation (Up / Down / Enter / Space / 1..9)
        if (!inputBlocked && allowedCount > 0)
        {
            if (input.PressedKey == EgoKey.Up)
                state.FocusedResponseIndex = FindNextAllowedIndex(visible, state.FocusedResponseIndex, -1);
            else if (input.PressedKey == EgoKey.Down)
                state.FocusedResponseIndex = FindNextAllowedIndex(visible, state.FocusedResponseIndex, +1);
            else if (input.PressedKey is EgoKey.Enter or EgoKey.Space)
            {
                int idx = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);
                if (visible[idx].IsAllowed)
                {
                    state.SelectResponse(visible[idx]);
                    return visible[idx];
                }
            }
            else if (input.TypedChar is >= '1' and <= '9')
            {
                int numIdx = input.TypedChar - '1';
                if (numIdx >= 0 && numIdx < visible.Count && visible[numIdx].IsAllowed)
                {
                    state.SelectResponse(visible[numIdx]);
                    return visible[numIdx];
                }
            }
        }

        state.FocusedResponseIndex = Math.Clamp(state.FocusedResponseIndex, 0, visible.Count - 1);

        // Centered floating Galgame choice stack
        float itemW = Math.Clamp(anchorArea.Width * 0.58f, 380f, 640f);
        const float itemH = 44f;
        const float gap = 10f;
        float totalH = visible.Count * itemH + (visible.Count - 1) * gap;
        float startX = anchorArea.X + (anchorArea.Width - itemW) * 0.5f;
        float startY = anchorArea.Y + (anchorArea.Height - totalH) * 0.5f;

        EgoDialogueResponse? chosen = null;

        for (int i = 0; i < visible.Count; i++)
        {
            EgoDialogueResponse resp = visible[i];
            var r = new EgoRect(startX, startY + i * (itemH + gap), itemW, itemH);
            bool hov = !inputBlocked && resp.IsAllowed && r.Contains(input.PointerPos);
            if (hov) state.FocusedResponseIndex = i;
            bool focused = resp.IsAllowed && state.FocusedResponseIndex == i;

            string accentHex = resp.GetTagValue("accent");
            EgoColor accent = !string.IsNullOrEmpty(accentHex)
                ? EgoColor.FromHex(accentHex, th.AccentCyan)
                : (resp.IsAllowed ? (focused ? th.AccentGold : th.AccentCyan) : th.BorderDim);

            EgoOrbitalPrimitives.DrawRoundedPanel(
                ui, r, 12f,
                !resp.IsAllowed
                    ? th.CanvasVoid.WithAlpha(0.76f)
                    : (focused ? th.PillSelected : th.PanelTop.WithAlpha(0.94f)),
                th.PanelBottom.WithAlpha(resp.IsAllowed ? 0.96f : 0.78f),
                !resp.IsAllowed ? th.BorderDim.WithAlpha(0.45f) : (focused ? accent : accent.WithAlpha(0.55f)),
                accent,
                borderWidth: focused ? 1.8f : 1.1f,
                frostStrength: 0.12f,
                zIndex: baseZIndex);

            // Number badge [1]..[N] (or lock icon 🔒 when disallowed)
            var badgeR = new EgoRect(r.X + 12f, r.Center.Y - 11f, 24f, 22f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = badgeR,
                FillColor = (resp.IsAllowed ? accent : th.BorderDim).WithAlpha(0.20f),
                BorderColor = (resp.IsAllowed ? accent : th.BorderDim).WithAlpha(0.75f),
                BorderWidth = 1f,
                Radius = EgoCornerRadii.All(6f),
                ZIndex = baseZIndex + 1,
            });
            ui.DrawBuffer.AddText(new EgoRect(badgeR.X, badgeR.Y + 3f, badgeR.Width, 16f), ui.TextArena.Alloc(resp.IsAllowed ? $"{i + 1}" : "×"), 10.6f, resp.IsAllowed ? accent : th.TextMuted, bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: baseZIndex + 2);

            float textRightReserve = !resp.IsAllowed && !string.IsNullOrEmpty(resp.ConditionAsText) ? 148f : 24f;
            ui.DrawBuffer.AddText(
                new EgoRect(badgeR.Right + 12f, r.Center.Y - 8.5f, r.Width - 48f - textRightReserve, 18f),
                ui.TextArena.Alloc(resp.Text), 13.4f,
                resp.IsAllowed ? (focused ? th.AccentGold : th.TextBright) : th.TextMuted,
                bold: focused, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 2);

            if (!resp.IsAllowed && !string.IsNullOrEmpty(resp.ConditionAsText))
            {
                ui.DrawBuffer.AddText(
                    new EgoRect(r.Right - 144f, r.Center.Y - 7f, 132f, 15f),
                    ui.TextArena.Alloc($"需满足: {resp.ConditionAsText}"), 9.4f, th.AccentRose.WithAlpha(0.85f),
                    bold: false, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 2);
            }
            else if (focused)
            {
                ui.DrawBuffer.AddText(new EgoRect(r.Right - 26f, r.Center.Y - 8f, 18f, 16f), ui.TextArena.Alloc("▸"), 12.6f, th.AccentGold, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 2);
            }

            if (hov && input.PointerReleased)
            {
                chosen = resp;
                state.SelectResponse(resp);
            }
        }

        return chosen;
    }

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
/// First-class EgoGui Scrollable VN Backlog History Modal (<c>历史对话回顾</c>)
/// with speaker accents, expression badges, timestamps, and optional voice replay button.
/// </summary>
public static class EgoDialogueBacklogView
{
    public static void Render(
        EgoUi ui,
        EgoDialogueState state,
        EgoRect viewportBounds,
        Action<string>? onReplayVoice = null,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 340)
    {
        if (!state.BacklogOpen)
            return;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();

        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = viewportBounds,
            FillColor = th.BackdropScrim.WithAlpha(0.80f),
            ZIndex = baseZIndex,
        });

        float mw = MathF.Min(860f, viewportBounds.Width - 48f);
        float mh = MathF.Min(620f, viewportBounds.Height - 48f);
        var modal = new EgoRect(viewportBounds.X + (viewportBounds.Width - mw) * 0.5f, viewportBounds.Y + (viewportBounds.Height - mh) * 0.5f, mw, mh);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, modal, 18f, th.PanelTop, th.PanelBottom, th.AccentCyan, th.AccentGold, 1.3f, 0.18f, zIndex: baseZIndex + 1);

        ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 14f, modal.Width - 130f, 22f), ui.TextArena.Alloc($"✦ 对话历史回顾（共 {state.Backlog.Count} 条记录）"), 14.6f, th.AccentGold, bold: true, zIndex: baseZIndex + 2);

        var closeR = new EgoRect(modal.Right - 84f, modal.Y + 11f, 66f, 28f);
        bool closeHov = closeR.Contains(ui.Input.PointerPos);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = closeR,
            FillColor = closeHov ? th.PillSelected : th.PillBg,
            BorderColor = closeHov ? th.AccentCyan : th.BorderDim,
            BorderWidth = 1f,
            Radius = EgoCornerRadii.All(14f),
            ZIndex = baseZIndex + 2,
        });
        ui.DrawBuffer.AddText(new EgoRect(closeR.X, closeR.Y + 6f, closeR.Width, 16f), ui.TextArena.Alloc("关闭"), 11.0f, th.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
        if (closeHov && ui.Input.PointerReleased)
        {
            state.BacklogOpen = false;
            return;
        }

        var listVp = new EgoRect(modal.X + 18f, modal.Y + 48f, modal.Width - 36f, modal.Height - 64f);
        if (ui.TryConsumeScrollWheel(listVp, out EgoVec2 delta))
            state.BacklogScrollOffset = MathF.Max(0f, state.BacklogScrollOffset - delta.Y * 46f);

        float contentW = listVp.Width - 16f;
        float totalH = 6f;
        for (int i = state.Backlog.Count - 1; i >= 0; i--)
        {
            var e = state.Backlog[i];
            float bh = MathF.Max(22f, ui.MeasureText(e.PlainText.AsSpan(), 13.2f, bold: false, maxWidth: contentW - 24f).Y);
            totalH += 26f + bh + (string.IsNullOrEmpty(e.ThoughtText) ? 14f : 32f);
        }

        float maxScroll = MathF.Max(0f, totalH - listVp.Height);
        state.BacklogScrollOffset = Math.Clamp(state.BacklogScrollOffset, 0f, maxScroll);

        ui.DrawBuffer.PushClip(listVp);
        float y = listVp.Y + 4f - state.BacklogScrollOffset;

        // Render newest first for instant VN glanceability
        for (int i = state.Backlog.Count - 1; i >= 0; i--)
        {
            EgoDialogueBacklogEntry e = state.Backlog[i];
            EgoColor ac = EgoColor.FromHex(e.AccentHex, th.AccentCyan);
            float bodyH = MathF.Max(22f, ui.MeasureText(e.PlainText.AsSpan(), 13.2f, bold: false, maxWidth: contentW - 24f).Y);
            float cardH = 26f + bodyH + (string.IsNullOrEmpty(e.ThoughtText) ? 10f : 28f);

            if (y + cardH >= listVp.Y - 10f && y <= listVp.Bottom + 10f)
            {
                var cr = new EgoRect(listVp.X, y, contentW, cardH);
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = cr,
                    FillColor = th.PillBg.WithAlpha(0.86f),
                    BorderColor = ac.WithAlpha(0.32f),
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
                ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Y + 6f, cr.Width - 150f, 17f), ui.TextArena.Alloc(spk), 12.2f, ac, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.VoicePath) && onReplayVoice is not null)
                {
                    var vr = new EgoRect(cr.Right - 130f, cr.Y + 5f, 62f, 18f);
                    bool vHov = vr.Contains(ui.Input.PointerPos);
                    ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = vr, FillColor = ac.WithAlpha(vHov ? 0.30f : 0.14f), BorderColor = ac.WithAlpha(0.65f), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(9f), ZIndex = baseZIndex + 3 });
                    ui.DrawBuffer.AddText(new EgoRect(vr.X, vr.Y + 2f, vr.Width, 14f), ui.TextArena.Alloc("▶ 语音"), 8.8f, ac, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);
                    if (vHov && ui.Input.PointerReleased)
                        onReplayVoice(e.VoicePath);
                }

                if (!string.IsNullOrEmpty(e.Timestamp))
                    ui.DrawBuffer.AddText(new EgoRect(cr.Right - 64f, cr.Y + 6f, 54f, 15f), ui.TextArena.Alloc(e.Timestamp), 9.8f, th.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true, zIndex: baseZIndex + 3);

                ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Y + 25f, contentW - 24f, bodyH + 4f), ui.TextArena.Alloc(e.PlainText), 13.2f, th.TextBright, bold: false, textOverflow: EgoTextOverflow.Wrap, zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.ThoughtText))
                    ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Bottom - 20f, contentW - 24f, 15f), ui.TextArena.Alloc(e.ThoughtText), 10.6f, th.AccentRose, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 3);
            }

            y += cardH + 6f;
        }
        ui.DrawBuffer.PopClip();

        if (ui.Input.PointerReleased && !modal.Contains(ui.Input.PointerPos))
            state.BacklogOpen = false;
    }
}
