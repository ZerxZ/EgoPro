using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueBalloon
{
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
}
