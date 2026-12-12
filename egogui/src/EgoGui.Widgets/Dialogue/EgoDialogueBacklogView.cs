using EgoGui.Core;

namespace EgoGui.Widgets;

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
