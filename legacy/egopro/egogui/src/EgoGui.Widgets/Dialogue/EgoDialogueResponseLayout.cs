using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>选项按实测字高分别排版，使用同一份分页和矩形绘制、命中、导航。</summary>
internal sealed class EgoDialogueResponseLayout
{
    internal readonly record struct Row(EgoDialogueResponse Response, float Height, float TitleHeight, float ReasonHeight);
    internal readonly record struct Page(int First, int Count, float Height);

    public readonly List<Row> Rows = [];
    public readonly List<Page> Pages = [];
    public readonly float Scale, Width, Padding, Gap, Font, HintFont, Footer;
    public readonly bool TwoColumns;
    private readonly EgoRect _area;
    private readonly bool _bottom;

    public EgoDialogueResponseLayout(EgoUi ui, EgoDialogueState state, EgoRect area, bool alignBottom)
    {
        _area = area;
        _bottom = alignBottom;
        // expand 在竖屏保留设计宽度，增加逻辑高度，按长宽比补偿触点与字高。
        var viewport = ui.Input.ViewportSize;
        Scale = EgoDialogueTheme.ReadingScale(viewport, area.Width, 500f, 2.5f);
        Width = MathF.Max(1f, MathF.Min(824f * Scale, area.Width - 12f * Scale));
        bool compact = Width < 560f * Scale;
        Padding = MathF.Min((compact ? 42f : 64f) * Scale, Width * 0.21f);
        Font = (compact ? 16f : 20f) * Scale;
        HintFont = (compact ? 14f : 16f) * Scale;
        Gap = (compact ? 8f : 12f) * Scale;
        float textWidth = Width - Padding * 2f;
        float total = -Gap;
        foreach (var response in state.CurrentLine!.Responses)
        {
            if (!IsVisible(response, state.Config.HideFailedResponses)) continue;
            float title = ui.MeasureText(response.Text.AsSpan(), Font, bold: true, maxWidth: textWidth).Y;
            float reason = !response.IsAllowed && !string.IsNullOrWhiteSpace(response.ConditionAsText)
                ? ui.MeasureText(response.ConditionAsText.AsSpan(), HintFont, maxWidth: textWidth).Y + 4f * Scale : 0f;
            float height = MathF.Max((compact ? 54f : 64f) * Scale, title + reason + 20f * Scale);
            Rows.Add(new(response, height, title, reason));
            total += height + Gap;
        }
        if (Rows.Count == 0) return;
        // 试牌前的四个短选项在横屏可并排，给站在正中的角色留出面部空间。
        float gridWidth = MathF.Min(1376f, area.Width - Gap);
        float gridText = (gridWidth - Gap) / 2f - 2f * Padding;
        if (Rows.Count == 4 && alignBottom && viewport.X >= viewport.Y && gridWidth >= 1120f &&
            Rows.TrueForAll(r => r.Response.IsAllowed &&
                ui.MeasureText(r.Response.Text.AsSpan(), Font, bold: true).X <= gridText))
        {
            float rowHeight = Rows.Max(r => r.Height);
            if (rowHeight * 2f + Gap <= area.Height)
            {
                TwoColumns = true;
                Width = gridWidth;
                Pages.Add(new(0, 4, rowHeight * 2f + Gap));
                return;
            }
        }
        if (Rows.Count > 9 || total > area.Height && Rows.Count > 1)
            Footer = MathF.Min(54f * Scale, area.Height * 0.43f);
        Pack(MathF.Max(1f, area.Height - Footer));
    }

    public static bool IsVisible(EgoDialogueResponse response, bool hideFailed) =>
        !string.Equals(response.GetTagValue("hide_if"), "true", StringComparison.OrdinalIgnoreCase) &&
        (!hideFailed || response.IsAllowed || string.Equals(response.GetTagValue("show_if"), "true", StringComparison.OrdinalIgnoreCase));

    private void Pack(float available)
    {
        int first = 0;
        float height = 0;
        for (int i = 0; i < Rows.Count; i++)
        {
            Row row = Rows[i];
            if (i > first && (i - first == 9 || height + Gap + row.Height > available))
            {
                Pages.Add(new(first, i - first, height));
                first = i;
                height = 0;
            }
            if (row.Height > available) Rows[i] = row with { Height = available };
            height += (i == first ? 0f : Gap) + Rows[i].Height;
        }
        Pages.Add(new(first, Rows.Count - first, height));
    }

    public int PageFor(int index)
    {
        for (int p = 0; p < Pages.Count; p++)
            if (index < Pages[p].First + Pages[p].Count) return p;
        return Pages.Count - 1;
    }

    public EgoRect Body(Page page) => new(_area.Center.X - Width / 2f,
        _area.Y + MathF.Max(0f, _area.Height - Footer - page.Height) * (_bottom ? 1f : 0.5f), Width, page.Height);

    public EgoRect Cell(Page page, int index)
    {
        var body = Body(page);
        if (TwoColumns)
        {
            float width = (body.Width - Gap) / 2f, height = (body.Height - Gap) / 2f;
            return new(body.X + index % 2 * (width + Gap), body.Y + index / 2 * (height + Gap), width, height);
        }
        float y = body.Y;
        for (int i = page.First; i < index; i++) y += Rows[i].Height + Gap;
        return new(body.X, y, body.Width, Rows[index].Height);
    }

    public int HitTest(Page page, EgoVec2 pointer)
    {
        if (!Body(page).Contains(pointer)) return -1;
        for (int i = page.First; i < page.First + page.Count; i++)
            if (Cell(page, i).Contains(pointer)) return i;
        return -1;
    }

    public EgoRect FooterCell(int column)
    {
        float width = MathF.Min(100f * Scale, Width / 3f);
        float height = MathF.Min(Footer, 46f * Scale);
        return new(_area.Center.X + (column - 0.5f) * width, _area.Bottom - height, width, height);
    }
}
