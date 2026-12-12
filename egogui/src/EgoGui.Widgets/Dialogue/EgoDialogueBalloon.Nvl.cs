using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueBalloon
{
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
}
