using System.Text;
using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueBalloon
{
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
