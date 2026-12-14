using EgoGui.Core;

namespace EgoGui.Widgets;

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

/// <summary>根据对话状态选择气泡布局，处理紧凑气泡和通用工具栏。</summary>
public static partial class EgoDialogueBalloon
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
}
