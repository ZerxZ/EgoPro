using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueResponsesMenu
{
    private static void DrawChoice(EgoUi ui, EgoDialogueResponseLayout layout, EgoDialogueResponseLayout.Row row,
        EgoRect rect, int number, bool focused, bool hover, EgoDialogueTheme theme, int z)
    {
        float s = layout.Scale;
        bool allowed = row.Response.IsAllowed;
        var fill = EgoColor.Lerp(theme.PanelTop, theme.PillSelected, focused ? 0.6f : hover ? 0.28f : 0f).WithAlpha(0.99f);
        var ink = (allowed ? theme.TextBright : theme.TextMuted).EnsureReadableOn(fill);
        var accent = theme.AccentCyan.EnsureReadableOn(fill, 3f);
        var radius = EgoCornerRadii.All(9f * s);
        var chamfer = new EgoCornerRadii(0f, 0f, 16f * s, 0f);
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(rect.X, rect.Y + 4f * s, rect.Width, rect.Height),
            FillColor = EgoColor.FromRgba(6, 25, 50, 86), Radius = radius, Chamfer = chamfer, ZIndex = z
        });
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect, Rect = rect, Radius = radius, Chamfer = chamfer, FillColor = fill,
            BorderColor = focused ? accent : theme.BorderDim, BorderWidth = (focused ? 2.5f : 1f) * s, ZIndex = z + 1
        });

        float badgeSize = MathF.Min(MathF.Min(36f * s, layout.Padding - 8f * s), rect.Height - 8f * s);
        if (badgeSize >= 20f)
        {
            var badge = new EgoRect(rect.X + (layout.Padding - badgeSize) / 2f, rect.Center.Y - badgeSize / 2f, badgeSize, badgeSize);
            var badgeFill = focused ? accent : EgoColor.Lerp(theme.PanelTop, theme.PillSelected, 0.48f).WithAlpha(1f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = badge, Radius = EgoCornerRadii.All(6f * s),
                FillColor = badgeFill, Chamfer = new EgoCornerRadii(6f * s, 0f, 6f * s, 0f), ZIndex = z + 2
            });
            ui.DrawBuffer.AddText(badge, ui.TextArena.Alloc(allowed ? number.ToString() : "×"), 14f * s,
                (focused ? theme.PanelTop : ink).EnsureReadableOn(badgeFill), bold: true,
                textAlign: EgoAlign.Center, maxLines: 1, zIndex: z + 3);
            if (focused)
                ui.DrawBuffer.AddText(new EgoRect(rect.Right - layout.Padding, rect.Y, layout.Padding, rect.Height),
                    ui.TextArena.Alloc("›"), 26f * s, accent, bold: true, textAlign: EgoAlign.Center, maxLines: 1, zIndex: z + 2);
        }

        float available = MathF.Max(1f, rect.Height - 6f * s);
        float reasonH = MathF.Min(row.ReasonHeight, available * 0.5f);
        if (row.TitleHeight + row.ReasonHeight <= available) reasonH = row.ReasonHeight;
        float titleH = MathF.Min(row.TitleHeight, available - reasonH);
        float x = rect.X + layout.Padding, w = rect.Width - 2f * layout.Padding;
        float y = rect.Center.Y - (titleH + reasonH) * 0.5f;
        DrawCaption(ui, row.Response.Text, new EgoRect(x, y, w, titleH), layout.Font, ink, true, titleH < row.TitleHeight, z);
        if (reasonH > 0f)
            DrawCaption(ui, row.Response.ConditionAsText, new EgoRect(x, y + titleH, w, reasonH),
                layout.HintFont, theme.TextMuted.EnsureReadableOn(fill), false, reasonH < row.ReasonHeight, z);
    }

    private static void DrawCaption(EgoUi ui, string caption, EgoRect rect, float font, EgoColor ink,
        bool bold, bool constrained, int z)
    {
        byte maxLines = 0;
        if (constrained)
        {
            float line = ui.MeasureText("M".AsSpan(), font, bold).Y;
            maxLines = (byte)Math.Clamp((int)(rect.Height / MathF.Max(line, 1f)), 1, 255);
        }
        ui.DrawBuffer.AddText(rect, ui.TextArena.Alloc(caption), font, ink, bold: bold, textAlign: EgoAlign.Center,
            textOverflow: constrained ? EgoTextOverflow.Ellipsis : EgoTextOverflow.Wrap, maxLines: maxLines, zIndex: z + 2);
    }

    private static void DrawPager(EgoUi ui, EgoDialogueResponseLayout layout, int pageIndex, EgoDialogueTheme theme,
        int z, bool inputBlocked)
    {
        for (int side = -1; side <= 1; side++)
        {
            var cell = layout.FooterCell(side);
            bool enabled = pageIndex + side >= 0 && pageIndex + side < layout.Pages.Count;
            bool hot = side != 0 && enabled && !inputBlocked && cell.Contains(ui.Input.PointerPos);
            var fill = (hot ? theme.PillSelected : theme.PanelTop).WithAlpha(0.99f);
            ui.DrawBuffer.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect, Rect = cell,
                Radius = side == 0 ? default : EgoCornerRadii.All(7f * layout.Scale),
                FillColor = fill, ZIndex = z + 3
            });
            string text = side switch { -1 => "‹", 1 => "›", _ => $"{pageIndex + 1} / {layout.Pages.Count}" };
            ui.DrawBuffer.AddText(cell, ui.TextArena.Alloc(text), (side == 0 ? 14f : 22f) * layout.Scale,
                enabled ? theme.TextBright.EnsureReadableOn(fill) : theme.TextMuted,
                bold: true, textAlign: EgoAlign.Center, maxLines: 1, zIndex: z + 4);
        }
    }
}
