using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Screen-projected anchor descriptor for a 2D or 3D speaking character
/// (pure-C# replacement for <c>DialogueMarker2D</c> and <c>DialogueMarker3D</c>, zero Godot coupling).
/// </summary>
public readonly record struct EgoDialogueMarkerAnchor(
    string Key,
    EgoVec2 ScreenPosition,
    bool IsVisible = true,
    float Scale = 1f);

/// <summary>
/// Per-frame or persistent character speech-anchor registry mapping EraScript character keys/names
/// (e.g. <c>"aria"</c>, <c>"星辉导师·艾莉亚"</c>) to screen coordinates projected from any 2D map or 3D camera.
/// </summary>
public sealed class EgoDialogueMarkerRegistry
{
    private readonly Dictionary<string, EgoDialogueMarkerAnchor> _markers = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _markers.Count;

    public void SetMarker(string speakerKeyOrName, EgoVec2 screenPosition, bool isVisible = true, float scale = 1f)
    {
        if (string.IsNullOrWhiteSpace(speakerKeyOrName))
            return;
        string k = speakerKeyOrName.Trim();
        _markers[k] = new EgoDialogueMarkerAnchor(k, screenPosition, isVisible, Math.Clamp(scale, 0.4f, 2.5f));
    }

    public bool RemoveMarker(string speakerKeyOrName) =>
        !string.IsNullOrWhiteSpace(speakerKeyOrName) && _markers.Remove(speakerKeyOrName.Trim());

    public void Clear() => _markers.Clear();

    public bool TryGetMarker(string? speakerKey, string? characterName, out EgoDialogueMarkerAnchor anchor)
    {
        if (!string.IsNullOrWhiteSpace(speakerKey) &&
            _markers.TryGetValue(speakerKey.Trim(), out anchor) &&
            anchor.IsVisible)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(characterName) &&
            _markers.TryGetValue(characterName.Trim(), out anchor) &&
            anchor.IsVisible)
        {
            return true;
        }

        anchor = default;
        return false;
    }
}

/// <summary>
/// Spatial 2D/3D World-Anchored Speech Bubble Widget for EgoGui
/// (absorbs Dialogue Manager's <c>DialogueMarker2D/3D</c> + <c>SmallExampleBalloon</c> + simultaneous multi-speaker bubbles,
/// driven 100% by EraScript <c>.erk</c>/<c>.ers</c> lines and <c>also_say</c> concurrent lines!).
/// </summary>
public static class EgoDialogueSpatialBubble
{
    /// <summary>
    /// Renders spatial speech bubbles for the active <see cref="EgoDialogueLine"/> AND all of its
    /// <see cref="EgoDialogueLine.ConcurrentLines"/> simultaneously over each character's registered marker.
    /// </summary>
    public static EgoRect RenderAllForActiveLine(
        EgoUi ui,
        EgoDialogueState state,
        EgoDialogueMarkerRegistry? markers,
        EgoRect viewportBounds,
        EgoVec2 fallbackScreenAnchor,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 140,
        bool temporarilyHidden = false)
    {
        if (temporarilyHidden || state.UiHidden || state.CurrentLine is not { } line)
            return default;

        EgoVec2 primaryAnchor = fallbackScreenAnchor;
        if (markers is not null && markers.TryGetMarker(line.SpeakerKey, line.Character, out EgoDialogueMarkerAnchor foundPrimary))
            primaryAnchor = foundPrimary.ScreenPosition;

        EgoRect primaryBox = RenderSingleBeat(
            ui,
            state,
            line,
            state.VisibleCharacters,
            primaryAnchor,
            viewportBounds,
            isPrimaryInteractive: true,
            inputBlocked: inputBlocked,
            themeOverride: themeOverride,
            baseZIndex: baseZIndex);

        // Simultaneously render co-speaker spatial bubbles over their respective 2D/3D markers!
        if (line.ConcurrentLines.Count > 0)
        {
            float ratio = state.VisibleRatio;
            for (int i = 0; i < line.ConcurrentLines.Count; i++)
            {
                EgoDialogueLine co = line.ConcurrentLines[i];
                EgoVec2 coAnchor;
                if (markers is not null && markers.TryGetMarker(co.SpeakerKey, co.Character, out EgoDialogueMarkerAnchor foundCo))
                {
                    coAnchor = foundCo.ScreenPosition;
                }
                else
                {
                    // Offset neatly above/beside primary bubble when no separate world marker was registered
                    coAnchor = new EgoVec2(
                        primaryBox.Center.X + ((i % 2 == 0) ? 140f : -140f),
                        MathF.Max(viewportBounds.Y + 64f, primaryBox.Y - 14f));
                }

                int coVis = Math.Clamp((int)MathF.Ceiling(co.PlainText.Length * ratio), 0, co.PlainText.Length);
                RenderSingleBeat(
                    ui,
                    state,
                    co,
                    coVis,
                    coAnchor,
                    viewportBounds,
                    isPrimaryInteractive: false,
                    inputBlocked: true,
                    themeOverride: themeOverride,
                    baseZIndex: baseZIndex + 4 + i * 3);
            }
        }

        return primaryBox;
    }

    public static EgoRect RenderAtAnchor(
        EgoUi ui,
        EgoDialogueState state,
        EgoVec2 screenAnchor,
        EgoRect viewportBounds,
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 140,
        bool temporarilyHidden = false)
    {
        if (temporarilyHidden || state.UiHidden || state.CurrentLine is not { } line)
            return default;

        return RenderSingleBeat(
            ui,
            state,
            line,
            state.VisibleCharacters,
            screenAnchor,
            viewportBounds,
            isPrimaryInteractive: true,
            inputBlocked: inputBlocked,
            themeOverride: themeOverride,
            baseZIndex: baseZIndex);
    }

    private static EgoRect RenderSingleBeat(
        EgoUi ui,
        EgoDialogueState state,
        EgoDialogueLine beat,
        int visibleChars,
        EgoVec2 anchor,
        EgoRect viewportBounds,
        bool isPrimaryInteractive,
        bool inputBlocked,
        EgoDialogueTheme? themeOverride,
        int baseZIndex)
    {
        int z = baseZIndex;
        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();
        EgoColor accent = th.ResolveReadableAccent(beat.AccentHex, th.AccentCyan);
        EgoRect safe = ui.Input.SafeViewportRect;
        if (safe.Width < 160f || safe.Height < 160f)
            safe = viewportBounds;

        const float fontSize = 13.4f;
        float maxTextW = Math.Clamp(safe.Width * 0.34f, 200f, 380f);
        EgoVec2 textM = ui.MeasureText(beat.PlainText.AsSpan(), fontSize, bold: false, maxWidth: maxTextW);
        bool hasSpeaker = !string.IsNullOrWhiteSpace(beat.Character);
        float spkW = hasSpeaker ? ui.MeasureText(beat.Character.AsSpan(), 14.5f, bold: true).X + 36f : 0f;

        float bubbleW = Math.Clamp(MathF.Max(textM.X + 32f, spkW + 24f), 168f, maxTextW + 32f);
        float headerH = hasSpeaker ? 26f : 0f;
        float bubbleH = Math.Clamp(headerH + MathF.Max(22f, textM.Y) + 22f, 54f, 240f);

        const float tailLen = 13f;
        const float edgePad = 12f;

        // Place bubble above character anchor by default; flip below if too close to top edge
        bool placeBelow = (anchor.Y - tailLen - bubbleH) < (safe.Y + edgePad);
        float boxY = placeBelow
            ? Math.Clamp(anchor.Y + tailLen + 4f, safe.Y + edgePad, safe.Bottom - bubbleH - edgePad)
            : Math.Clamp(anchor.Y - tailLen - bubbleH, safe.Y + edgePad, safe.Bottom - bubbleH - edgePad);
        float boxX = Math.Clamp(anchor.X - bubbleW * 0.5f, safe.X + edgePad, safe.Right - bubbleW - edgePad);

        var box = new EgoRect(boxX, boxY, bubbleW, bubbleH);

        // 1. Directional speech-tail chevron + glowing anchor pip pointing to character head/mouth
        float tailBaseX = Math.Clamp(anchor.X, box.X + 20f, box.Right - 20f);
        float tailBaseY = placeBelow ? box.Y : box.Bottom;
        var tip = new EgoVec2(
            Math.Clamp(anchor.X, box.X + 10f, box.Right - 10f),
            placeBelow ? box.Y - tailLen : box.Bottom + tailLen);

        ui.DrawBuffer.AddLine(new EgoVec2(tailBaseX - 8f, tailBaseY), tip, 2.2f, accent.WithAlpha(0.85f), z + 1);
        ui.DrawBuffer.AddLine(new EgoVec2(tailBaseX + 8f, tailBaseY), tip, 2.2f, accent.WithAlpha(0.85f), z + 1);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(tip.X - 3f, tip.Y - 3f, 6f, 6f),
            FillColor = accent,
            Radius = EgoCornerRadii.All(3f),
            ZIndex = z + 2,
        });

        // 2. Bubble card surface
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui,
            box,
            13f,
            th.PanelTop.WithAlpha(th.IsLightSurface ? 0.94f : 0.95f),
            th.PanelBottom.WithAlpha(0.97f),
            accent.WithAlpha(0.72f),
            accent,
            borderWidth: 1.3f,
            frostStrength: 0.14f,
            zIndex: z);

        // 3. Drop-cap speaker header
        float textTop = box.Y + 10f;
        if (hasSpeaker)
        {
            EgoDialogueBalloon.DrawStylizedSpeakerName(
                ui,
                box.X + 14f,
                box.Y + 5f,
                box.Width - 28f,
                beat.Character,
                baseFontSize: 12.4f,
                firstCharFontSize: 17.5f,
                firstCharColor: accent,
                restColor: th.SpeakerNameRest,
                zIndex: z + 1);
            textTop = box.Y + 30f;
        }

        // 4. Live typed spans
        EgoDialogueBalloon.DrawTypedRichSpans(
            ui,
            beat,
            visibleChars,
            state.ElapsedTime,
            new EgoRect(box.X + 14f, textTop, box.Width - 28f, MathF.Max(18f, box.Bottom - textTop - 8f)),
            fontSize,
            th.TextBright,
            z + 1);

        if (isPrimaryInteractive)
        {
            if (!state.IsTyping && beat.Responses.Count == 0)
            {
                float bob = MathF.Sin(state.ElapsedTime * 5.2f) * 2.0f;
                ui.DrawBuffer.AddText(
                    new EgoRect(box.Right - 20f, box.Bottom - 18f + bob, 14f, 14f),
                    ui.TextArena.Alloc("▼"),
                    9.6f,
                    th.AccentGold,
                    bold: true,
                    textAlign: EgoAlign.Center,
                    zIndex: z + 2);
            }

            if (!inputBlocked && ui.TryConsumePointerRelease(box.Contains(ui.Input.PointerPos)))
                state.HandlePrimaryAdvance();
        }

        return box;
    }
}

/// <summary>
/// Interactive proximity target descriptor for starting an EraScript <c>@EVENT</c> / <c>@KOJO</c> dialogue in 2D or 3D space
/// (pure-C# replacement for <c>DialogueActionable2D</c> and <c>DialogueActionable3D</c>).
/// </summary>
public readonly record struct EgoDialogueActionableTarget(
    string Id,
    string EventOrKojoName,
    string SpeakerName,
    string PromptLabel,
    EgoVec2 WorldPosition,
    EgoVec2 ScreenPosition,
    float InteractionRadius = 96f,
    string AccentHex = "#38E1FF",
    bool IsEnabled = true);

/// <summary>
/// Pure-C# proximity interaction target registry with nearest-target spatial query
/// (absorbs <c>DialogueActionable2D.GetNearestActionableTo</c> with zero Godot physics/node coupling).
/// </summary>
public sealed class EgoDialogueActionableRegistry
{
    private readonly Dictionary<string, EgoDialogueActionableTarget> _targets = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _targets.Count;

    public void SetTarget(in EgoDialogueActionableTarget target)
    {
        if (!string.IsNullOrWhiteSpace(target.Id))
            _targets[target.Id] = target;
    }

    public bool RemoveTarget(string id) =>
        !string.IsNullOrWhiteSpace(id) && _targets.Remove(id);

    public void Clear() => _targets.Clear();

    public bool TryFindNearest(EgoVec2 observerWorldPosition, out EgoDialogueActionableTarget nearest, bool requireWithinRadius = true)
    {
        nearest = default;
        float bestDistSq = float.PositiveInfinity;
        bool found = false;

        foreach (EgoDialogueActionableTarget t in _targets.Values)
        {
            if (!t.IsEnabled) continue;
            float dx = t.WorldPosition.X - observerWorldPosition.X;
            float dy = t.WorldPosition.Y - observerWorldPosition.Y;
            float distSq = dx * dx + dy * dy;
            if (requireWithinRadius && distSq > t.InteractionRadius * t.InteractionRadius)
                continue;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                nearest = t;
                found = true;
            }
        }

        return found;
    }
}

/// <summary>
/// Renders an interactive world-space proximity dialogue prompt pill (e.g. <c>[E] 交谈 · 星辉导师·艾莉亚</c>).
/// </summary>
public static class EgoDialogueActionPrompt
{
    public static bool Render(
        EgoUi ui,
        in EgoDialogueActionableTarget target,
        EgoRect viewportBounds,
        string keyHint = "E",
        bool inputBlocked = false,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 130)
    {
        if (!target.IsEnabled)
            return false;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();
        EgoColor accent = th.ResolveReadableAccent(target.AccentHex, th.AccentGold);

        string display = string.IsNullOrWhiteSpace(target.SpeakerName)
            ? (string.IsNullOrWhiteSpace(target.PromptLabel) ? "交谈" : target.PromptLabel)
            : $"{(string.IsNullOrWhiteSpace(target.PromptLabel) ? "交谈" : target.PromptLabel)} · {target.SpeakerName}";

        float labelW = ui.MeasureText(display.AsSpan(), 12.6f, bold: true).X;
        float keyW = MathF.Max(24f, ui.MeasureText(keyHint.AsSpan(), 11.4f, bold: true, monospace: true).X + 12f);
        float pillW = keyW + labelW + 32f;
        const float pillH = 34f;

        float x = Math.Clamp(target.ScreenPosition.X - pillW * 0.5f, viewportBounds.X + 10f, viewportBounds.Right - pillW - 10f);
        float y = Math.Clamp(target.ScreenPosition.Y - pillH - 12f, viewportBounds.Y + 10f, viewportBounds.Bottom - pillH - 10f);
        var r = new EgoRect(x, y, pillW, pillH);

        bool hov = !inputBlocked && r.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui,
            r,
            pillH * 0.5f,
            hov ? th.PillSelected : th.PanelTop.WithAlpha(0.94f),
            th.PanelBottom.WithAlpha(0.96f),
            hov ? accent : accent.WithAlpha(0.68f),
            accent,
            borderWidth: hov ? 1.6f : 1.2f,
            frostStrength: 0.14f,
            zIndex: baseZIndex);

        var badgeR = new EgoRect(r.X + 6f, r.Center.Y - 11f, keyW, 22f);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = badgeR,
            FillColor = accent.WithAlpha(0.24f),
            BorderColor = accent.WithAlpha(0.82f),
            BorderWidth = 1.0f,
            Radius = EgoCornerRadii.All(11f),
            ZIndex = baseZIndex + 1,
        });
        ui.DrawBuffer.AddText(
            new EgoRect(badgeR.X, badgeR.Center.Y - 7.5f, badgeR.Width, 16f),
            ui.TextArena.Alloc(keyHint),
            11.4f,
            accent,
            bold: true,
            textAlign: EgoAlign.Center,
            monospace: true,
            zIndex: baseZIndex + 2);

        ui.DrawBuffer.AddText(
            new EgoRect(badgeR.Right + 8f, r.Center.Y - 8.5f, labelW + 12f, 18f),
            ui.TextArena.Alloc(display),
            12.6f,
            hov ? accent : th.TextBright,
            bold: true,
            textOverflow: EgoTextOverflow.NoWrap,
            maxLines: 1,
            zIndex: baseZIndex + 2);

        return hov && ui.TryConsumePointerRelease();
    }
}

/// <summary>
/// Live EraScript (<c>.erk</c>/<c>.ers</c>) Dialogue &amp; State Inspector Panel for EgoGui
/// (absorbs Dialogue Manager's <c>DMDebuggerView</c> split-pane state tree + clickable history log into pure C#).
/// </summary>
public static class EgoDialogueDebuggerView
{
    public static void Render(
        EgoUi ui,
        EgoDialogueSessionController session,
        EgoRect bounds,
        Action<string, string>? onJumpToCueOrLine = null,
        EgoDialogueTheme? themeOverride = null,
        int baseZIndex = 360)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (bounds.Width < 180f || bounds.Height < 120f)
            return;

        EgoDialogueTheme th = themeOverride ?? EgoDialogueTheme.FromOrbitalPalette();
        EgoDialogueDebuggerSnapshot snap = session.GetDebuggerSnapshot();

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui,
            bounds,
            14f,
            th.PanelTop.WithAlpha(0.96f),
            th.PanelBottom.WithAlpha(0.98f),
            th.AccentCyan.WithAlpha(0.55f),
            th.AccentGold,
            borderWidth: 1.25f,
            frostStrength: 0.16f,
            zIndex: baseZIndex);

        const float pad = 12f;
        float hdrY = bounds.Y + 10f;
        EgoColor statusCol = snap.IsRunning ? th.AccentEmerald : th.TextMuted;
        string scriptName = string.IsNullOrEmpty(snap.ActiveScriptPath) ? "未挂载剧本" : Path.GetFileName(snap.ActiveScriptPath);
        string statusTxt = snap.IsRunning
            ? $"● EraScript 剧场运行中 · {scriptName} · @{snap.ActiveCueName}"
            : "○ EraScript 对话调试器（当前无活动剧场协程）";

        var clearR = new EgoRect(bounds.Right - pad - 74f, hdrY, 74f, 26f);
        bool clearHov = clearR.Contains(ui.Input.PointerPos);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = clearR,
            FillColor = clearHov ? th.PillSelected : th.PillBg,
            BorderColor = clearHov ? th.AccentRose : th.BorderDim,
            BorderWidth = 1.0f,
            Radius = EgoCornerRadii.All(13f),
            ZIndex = baseZIndex + 2,
        });
        ui.DrawBuffer.AddText(new EgoRect(clearR.X, clearR.Center.Y - 7.5f, clearR.Width, 16f), ui.TextArena.Alloc("清空日志"), 11.0f, th.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
        if (clearHov && ui.TryConsumePointerRelease())
            session.ClearDebuggerHistory();

        ui.DrawBuffer.AddText(
            new EgoRect(bounds.X + pad, hdrY + 4f, MathF.Max(100f, clearR.X - bounds.X - pad - 8f), 18f),
            ui.TextArena.Alloc(statusTxt),
            12.4f,
            statusCol.EnsureReadableOn(th.PanelTop, 4.2f),
            bold: true,
            textOverflow: EgoTextOverflow.Ellipsis,
            maxLines: 1,
            zIndex: baseZIndex + 2);

        float splitTop = hdrY + 34f;
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = new EgoRect(bounds.X + pad, splitTop - 3f, bounds.Width - pad * 2f, 1f),
            FillColor = th.BorderDim.WithAlpha(0.45f),
            ZIndex = baseZIndex + 1,
        });

        float bodyH = MathF.Max(60f, bounds.Bottom - splitTop - pad);
        float leftW = Math.Clamp((bounds.Width - pad * 3f) * 0.38f, 140f, 340f);
        var leftPane = new EgoRect(bounds.X + pad, splitTop, leftW, bodyH);
        var rightPane = new EgoRect(leftPane.Right + pad, splitTop, MathF.Max(120f, bounds.Right - pad - (leftPane.Right + pad)), bodyH);

        // Left Pane: EraScript State Context Groups (MASTER / TARGET / WORLD / CAST)
        RenderStatePane(ui, session, snap, leftPane, in th, baseZIndex + 2);

        // Right Pane: Timestamped Cue / Dialogue / @CHOICE / @DO History Log
        RenderHistoryPane(ui, session, snap, rightPane, onJumpToCueOrLine, in th, baseZIndex + 2);
    }

    private static void RenderStatePane(
        EgoUi ui,
        EgoDialogueSessionController session,
        EgoDialogueDebuggerSnapshot snap,
        EgoRect pane,
        in EgoDialogueTheme th,
        int z)
    {
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = pane,
            FillColor = th.CanvasVoid.WithAlpha(0.72f),
            BorderColor = th.BorderDim.WithAlpha(0.50f),
            BorderWidth = 1f,
            Radius = EgoCornerRadii.All(10f),
            ZIndex = z,
        });

        if (snap.StateGroups.Count == 0)
        {
            ui.DrawBuffer.AddText(
                new EgoRect(pane.X + 10f, pane.Y + 18f, pane.Width - 20f, 20f),
                ui.TextArena.Alloc("暂无挂载的宿主状态组"),
                11.6f,
                th.TextMuted,
                textAlign: EgoAlign.Center,
                zIndex: z + 1);
            return;
        }

        // Group selector pills
        float gx = pane.X + 8f;
        float gy = pane.Y + 8f;
        int selIdx = Math.Clamp(session.SelectedStateGroupIndex, 0, snap.StateGroups.Count - 1);
        for (int i = 0; i < snap.StateGroups.Count && gx < pane.Right - 40f; i++)
        {
            string lbl = snap.StateGroups[i].Label;
            float gw = MathF.Min(pane.Right - gx - 6f, MathF.Max(46f, ui.MeasureText(lbl.AsSpan(), 10.4f, bold: true).X + 14f));
            var gr = new EgoRect(gx, gy, gw, 22f);
            bool act = i == selIdx;
            bool hov = gr.Contains(ui.Input.PointerPos);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = gr,
                FillColor = act ? th.AccentCyan.WithAlpha(0.22f) : (hov ? th.PillSelected : th.PillBg),
                BorderColor = act || hov ? th.AccentCyan : th.BorderDim.WithAlpha(0.55f),
                BorderWidth = 1f,
                Radius = EgoCornerRadii.All(11f),
                ZIndex = z + 1,
            });
            ui.DrawBuffer.AddText(new EgoRect(gr.X + 3f, gr.Y + 3f, gr.Width - 6f, 16f), ui.TextArena.Alloc(lbl), 10.4f, act ? th.AccentCyan : th.TextBright, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
            if (hov && ui.TryConsumePointerRelease())
                session.SelectedStateGroupIndex = i;
            gx += gw + 5f;
        }

        var listRect = new EgoRect(pane.X + 8f, pane.Y + 36f, pane.Width - 16f, MathF.Max(24f, pane.Height - 44f));
        ui.DrawBuffer.PushClip(listRect);
        var entries = snap.StateGroups[selIdx].Entries;
        float y = listRect.Y;
        for (int i = 0; i < entries.Count && y < listRect.Bottom; i++)
        {
            var (k, v, _) = entries[i];
            ui.DrawBuffer.AddText(new EgoRect(listRect.X + 2f, y, listRect.Width * 0.48f, 17f), ui.TextArena.Alloc(k), 11.2f, th.AccentCyan, bold: true, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
            ui.DrawBuffer.AddText(new EgoRect(listRect.X + listRect.Width * 0.50f, y, listRect.Width * 0.48f, 17f), ui.TextArena.Alloc(v), 11.2f, th.TextBright, monospace: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
            y += 19f;
        }
        ui.DrawBuffer.PopClip();
    }

    private static float s_dbgHistoryWheelAccum;

    private static void RenderHistoryPane(
        EgoUi ui,
        EgoDialogueSessionController session,
        EgoDialogueDebuggerSnapshot snap,
        EgoRect pane,
        Action<string, string>? onJump,
        in EgoDialogueTheme th,
        int z)
    {
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = pane,
            FillColor = th.CanvasVoid.WithAlpha(0.72f),
            BorderColor = th.BorderDim.WithAlpha(0.50f),
            BorderWidth = 1f,
            Radius = EgoCornerRadii.All(10f),
            ZIndex = z,
        });

        if (ui.TryConsumeScrollWheel(pane, out EgoVec2 wheel))
        {
            s_dbgHistoryWheelAccum -= wheel.Y * 2.2f;
            int stepRows = (int)MathF.Truncate(s_dbgHistoryWheelAccum);
            if (stepRows != 0)
            {
                s_dbgHistoryWheelAccum -= stepRows;
                session.DebuggerHistoryScrollOffset = Math.Max(0, session.DebuggerHistoryScrollOffset + stepRows);
            }
        }

        if (snap.HistoryLog.Count == 0)
        {
            ui.DrawBuffer.AddText(
                new EgoRect(pane.X + 12f, pane.Y + 18f, pane.Width - 24f, 20f),
                ui.TextArena.Alloc("尚无对话或 @DO 执行记录"),
                11.6f,
                th.TextMuted,
                textAlign: EgoAlign.Center,
                zIndex: z + 1);
            return;
        }

        const float rowH = 22f;
        var clip = new EgoRect(pane.X + 8f, pane.Y + 6f, pane.Width - 16f, MathF.Max(24f, pane.Height - 12f));
        int visibleCapacity = Math.Max(1, (int)(clip.Height / rowH));
        int maxOffset = Math.Max(0, snap.HistoryLog.Count - visibleCapacity);
        session.DebuggerHistoryScrollOffset = Math.Clamp(session.DebuggerHistoryScrollOffset, 0, maxOffset);

        ui.DrawBuffer.PushClip(clip);
        int start = Math.Max(0, snap.HistoryLog.Count - visibleCapacity - session.DebuggerHistoryScrollOffset);
        float y = clip.Y;
        for (int i = start; i < snap.HistoryLog.Count && y + rowH <= clip.Bottom + 4f; i++)
        {
            EgoDialogueDebuggerLogEntry entry = snap.HistoryLog[i];
            var rr = new EgoRect(clip.X, y, clip.Width, rowH - 2f);
            bool hov = onJump is not null && rr.Contains(ui.Input.PointerPos);
            if (hov)
            {
                ui.DrawBuffer.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = rr,
                    FillColor = th.PillSelected.WithAlpha(0.65f),
                    Radius = EgoCornerRadii.All(5f),
                    ZIndex = z + 1,
                });
            }

            EgoColor rowCol = entry.Kind switch
            {
                EgoDialogueLogEntryKind.Cue => th.AccentGold,
                EgoDialogueLogEntryKind.Choice => th.AccentEmerald,
                EgoDialogueLogEntryKind.Mutation => th.AccentRose,
                _ => th.TextBright,
            };

            string prefix = $"{entry.Timestamp} [{entry.ScriptName}] ";
            string body = string.IsNullOrEmpty(entry.Speaker) ? entry.Summary : $"{entry.Speaker}: {entry.Summary}";
            ui.DrawBuffer.AddText(
                new EgoRect(rr.X + 4f, rr.Y + 2f, rr.Width - 8f, 17f),
                ui.TextArena.Alloc(prefix + body),
                11.2f,
                rowCol,
                bold: entry.Kind == EgoDialogueLogEntryKind.Cue,
                textOverflow: EgoTextOverflow.Ellipsis,
                maxLines: 1,
                zIndex: z + 2);

            if (hov && ui.TryConsumePointerRelease())
                onJump!(entry.ScriptName, entry.LineOrCueId);

            y += rowH;
        }
        ui.DrawBuffer.PopClip();
    }
}
