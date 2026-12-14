using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// First-class EgoGui Scrollable Story Recap &amp; VN Backlog History Modal (<c>剧情回顾与对话日志</c>)
/// with filter tabs (<c>全部 / 角色对话 / 旁白与行动</c>), speaker accents, expression badges,
/// clickable speaker portrait inspection, scrollbar thumb, SafeArea compliance, and optional voice replay.
/// </summary>
public static partial class EgoDialogueBacklogView
{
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
        float unit = EgoDialogueTheme.ReadingScale(ui.Input.ViewportSize, safe.Width, 540f, 2.85f);

        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect,
            Rect = viewportBounds,
            FillColor = th.BackdropScrim.WithAlpha(0.80f),
            ZIndex = baseZIndex,
        });

        float mw = MathF.Min(920f * unit, safe.Width - (compact ? 16f : 44f));
        float mh = MathF.Min(680f * unit * (unit > 1f ? 1.24f : 1f), safe.Height - (compact ? 14f : 40f));
        var modal = new EgoRect(safe.X + (safe.Width - mw) * 0.5f, safe.Y + (safe.Height - mh) * 0.5f, mw, mh);

        EgoOrbitalPrimitives.DrawRoundedPanel(
            ui, modal, compact ? 14f : 18f, th.PanelTop, th.PanelBottom, th.AccentCyan, th.AccentGold, 1.35f, 0.18f, zIndex: baseZIndex + 1);

        var listVp = DrawHeader(ui, state, modal, th, baseZIndex, unit, compact, onInspectSpeaker != null);
        if (!state.BacklogOpen || listVp.IsEmpty) return;
        float page = ui.Input.NavPageDelta * listVp.Height * 0.85f;
        if (ui.Input.NavDir == EgoNavDir.Down) page = 86f * unit;
        if (ui.Input.NavDir == EgoNavDir.Up) page = -86f * unit;
        state.BacklogScrollOffset += page;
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
            if (state.BacklogFilterMode == 1 && !isDialogue) continue;
            if (state.BacklogFilterMode == 2 && isDialogue) continue;
            filtered.Add(e);
        }

        if (filtered.Count == 0)
        {
            ui.DrawBuffer.AddText(new EgoRect(listVp.X + 16f, listVp.Y + 32f, listVp.Width - 32f, 46f * unit), ui.TextArena.Alloc("当前筛选分类下暂无历史记录。"), 13f * unit, th.TextMuted, bold: false, textAlign: EgoAlign.Center, zIndex: baseZIndex + 3);
            if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
                state.BacklogOpen = false;
            return;
        }

        float contentW = listVp.Width - 14f * unit;
        float avSz = (compact ? 42f : 50f) * unit;
        float textColW = MathF.Max(80f, contentW - avSz - 38f * unit);
        float bodyFont = (unit > 1f ? 15.4f : 13.2f) * unit;
        float nameFont = 12.6f * unit;
        float initialFont = (compact ? 17.5f : 20f) * unit;
        float headerHeight = ui.MeasureText("M".AsSpan(), initialFont, bold: true).Y + 13f * unit;
        float thoughtHeight = ui.MeasureText("M".AsSpan(), 12f * unit).Y + 6f * unit;
        float totalH = 6f * unit;
        var heights = new (float Body, float Card)[filtered.Count];
        for (int i = 0; i < filtered.Count; i++)
        {
            var e = filtered[i];
            float body = MathF.Max(22f * unit, ui.MeasureText(e.PlainText.AsSpan(), bodyFont, maxWidth: textColW).Y);
            float thought = string.IsNullOrEmpty(e.ThoughtText) ? 0f : thoughtHeight;
            float card = MathF.Max(avSz + 18f * unit, headerHeight + body + thought + 10f * unit);
            heights[i] = (body, card);
            totalH += card + 8f * unit;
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
            var (bodyH, cardH) = heights[i];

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
                var avR = new EgoRect(cr.X + 12f * unit, cr.Y + 9f * unit, avSz, avSz);
                EgoDialogueBalloon.DrawVnSpeakerAvatar(ui, avR, e.SpeakerKey, spk, ac, in th, resolveSpeakerAvatar, baseZIndex + 3);

                if (onInspectSpeaker is not null && inListVp && avR.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
                {
                    state.BacklogOpen = false;
                    onInspectSpeaker(e.SpeakerKey ?? "", spk);
                    ui.DrawBuffer.PopClip();
                    return;
                }

                float textX = avR.Right + 12f * unit;
                bool voice = !string.IsNullOrEmpty(e.VoicePath) && onReplayVoice != null;
                float reserved = (voice ? 176f : 82f) * unit;
                float headerMaxW = MathF.Max(50f, cr.Right - textX - reserved);
                EgoDialogueBalloon.DrawStylizedSpeakerName(
                    ui,
                    textX,
                    cr.Y + 5f * unit,
                    headerMaxW,
                    spk,
                    baseFontSize: nameFont,
                    firstCharFontSize: initialFont,
                    firstCharColor: ac,
                    restColor: th.SpeakerNameRest,
                    zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.VoicePath) && onReplayVoice is not null)
                {
                    var vr = new EgoRect(cr.Right - 168f * unit, cr.Y + 6f * unit, 80f * unit, headerHeight - 10f * unit);
                    bool vHov = inListVp && vr.Contains(ui.Input.PointerPos);
                    ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = vr, FillColor = ac.WithAlpha(vHov ? 0.30f : 0.16f), BorderColor = ac.WithAlpha(0.70f), BorderWidth = 1.0f, Radius = EgoCornerRadii.All(13f), ZIndex = baseZIndex + 3 });
                    ui.DrawBuffer.AddText(vr, ui.TextArena.Alloc("▶ 语音"), 11f * unit, ac, bold: true, textAlign: EgoAlign.Center, zIndex: baseZIndex + 4);
                    if (vHov && ui.TryConsumePointerRelease())
                        onReplayVoice(e.VoicePath);
                }

                if (!string.IsNullOrEmpty(e.Timestamp))
                    ui.DrawBuffer.AddText(new EgoRect(cr.Right - 82f * unit, cr.Y + 5f * unit, 74f * unit, headerHeight - 10f * unit), ui.TextArena.Alloc(e.Timestamp), 11f * unit, th.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 3);

                ui.DrawBuffer.AddText(new EgoRect(textX, cr.Y + headerHeight, textColW, bodyH + 4f), ui.TextArena.Alloc(e.PlainText), bodyFont, th.TextBright, bold: false, textOverflow: EgoTextOverflow.Wrap, zIndex: baseZIndex + 3);

                if (!string.IsNullOrEmpty(e.ThoughtText))
                    ui.DrawBuffer.AddText(new EgoRect(textX, cr.Bottom - thoughtHeight - 4f * unit, textColW, thoughtHeight), ui.TextArena.Alloc(e.ThoughtText), 12f * unit, th.AccentRose, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: baseZIndex + 3);
            }

            y += cardH + 8f * unit;
        }
        ui.DrawBuffer.PopClip();

        // Visible scrollbar thumb
        if (maxScroll > 1f)
        {
            float trackH = listVp.Height - 4f;
            float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, totalH)) * trackH, MathF.Min(26f, trackH), trackH);
            float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.BacklogScrollOffset / maxScroll);
            ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, listVp.Y + 2f, 3.5f, trackH), FillColor = th.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 4 });
            ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = th.AccentCyan.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = baseZIndex + 5 });
        }

        if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
            state.BacklogOpen = false;
    }
}
