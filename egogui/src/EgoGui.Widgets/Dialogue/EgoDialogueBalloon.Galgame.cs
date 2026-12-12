using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueBalloon
{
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
}
