using EgoGui.Core;

namespace EgoGui.Widgets;

public static partial class EgoDialogueBacklogView
{
    private static EgoRect DrawHeader(EgoUi ui, EgoDialogueState state, EgoRect modal, EgoDialogueTheme theme,
        int z, float unit, bool compact, bool showHint)
    {
        float pad = (compact ? 12f : 20f) * unit;
        float gap = 8f * unit;
        float x = modal.X + pad, width = modal.Width - pad * 2f;
        float y = modal.Y + (compact ? 10f : 14f) * unit;
        float font = (unit > 1f ? 14f : 12.2f) * unit;
        float h = MathF.Max((unit > 1f ? 47f : compact ? 28f : 34f) * unit,
            ui.MeasureText("M".AsSpan(), font, bold: true).Y + gap);
        float right = x + width;
        string close = compact || unit > 1f ? "关闭" : "关闭 [Esc]";
        float closeWidth = MathF.Max(74f * unit, ui.MeasureText(close.AsSpan(), font, bold: true).X + 24f * unit);
        var closeRect = new EgoRect(right - closeWidth, y, closeWidth, h);
        if (Pill(ui, closeRect, close, font, false, theme, z))
        {
            state.BacklogOpen = false;
            return EgoRect.Empty;
        }
        right = closeRect.X - gap;
        if (state.BacklogScrollOffset > 20f && right - x > 180f * unit)
        {
            const string top = "↑ 最新";
            float w = MathF.Max(66f * unit, ui.MeasureText(top.AsSpan(), font, bold: true).X + 20f * unit);
            var home = new EgoRect(right - w, y, w, h);
            if (Pill(ui, home, top, font, false, theme, z)) state.BacklogScrollOffset = 0f;
            right = home.X - gap;
        }
        string title = $"✦ 剧情回顾与对话日志（共 {state.Backlog.Count} 条）";
        ui.DrawBuffer.AddText(new EgoRect(x, y, MathF.Max(1f, right - x), h), ui.TextArena.Alloc(title),
            (compact ? 13.8f : 15.6f) * unit, theme.AccentGold.EnsureReadableOn(theme.PanelTop),
            bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

        y += h + gap;
        ReadOnlySpan<string> labels = ["全部记录", "角色对话", "旁白与事件"];
        float filterWidth = MathF.Min(122f * unit, (width - 2f * gap) / 3f);
        for (int i = 0; i < labels.Length; i++)
        {
            var cell = new EgoRect(x + i * (filterWidth + gap), y, filterWidth, h);
            if (!Pill(ui, cell, labels[i], font, state.BacklogFilterMode == i, theme, z)) continue;
            state.BacklogFilterMode = i;
            state.BacklogScrollOffset = 0;
        }
        float used = 3f * (filterWidth + gap);
        if (showHint && width - used > 180f * unit)
            ui.DrawBuffer.AddText(new EgoRect(x + used, y, width - used, h),
                ui.TextArena.Alloc("点击角色头像可直达人物情报 · 滚轮翻阅"), 10.4f * unit, theme.TextMuted,
                textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);

        y += h + gap;
        return new(x, y, width, MathF.Max(0f, modal.Bottom - pad - y));
    }

    private static bool Pill(EgoUi ui, EgoRect rect, string text, float font, bool selected, EgoDialogueTheme theme, int z)
    {
        bool hot = rect.Contains(ui.Input.PointerPos);
        var fill = hot || selected ? theme.PillSelected : theme.PillBg;
        ui.DrawBuffer.AddRect(new EgoDrawCmd
        {
            Kind = EgoDrawCmdKind.SdfRect, Rect = rect, FillColor = fill,
            BorderColor = hot || selected ? theme.AccentCyan : theme.BorderDim,
            BorderWidth = selected ? 2f : 1f, Radius = EgoCornerRadii.All(rect.Height * 0.3f), ZIndex = z + 2
        });
        var ink = (selected ? theme.AccentCyan : theme.TextBright).EnsureReadableOn(fill);
        ui.DrawBuffer.AddText(rect, ui.TextArena.Alloc(text), font, ink,
            bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);
        return hot && ui.TryConsumePointerRelease();
    }
}
