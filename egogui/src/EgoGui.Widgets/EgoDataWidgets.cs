using EgoGui.Core;

namespace EgoGui.Widgets;

public readonly record struct EgoTableColumn(string Header, float WidthPx = 0f, float FlexGrow = 1f, bool Sortable = true, EgoAlign Align = EgoAlign.Start);

/// <summary>
/// HeroUI Table / DataTable: virtualized sortable multi-column table with sticky header,
/// zebra striping, column sort toggles, and row selection.
/// </summary>
public static class EgoDataTable
{
    public static void Render<TState>(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoTableColumn> columns,
        int rowCount,
        float viewportHeight,
        in TState state,
        Action<EgoUi, int, int, TState> renderCell,
        ref int selectedRow,
        ref int sortColumnIndex,
        ref bool sortAscending,
        float rowHeight = 34f,
        float headerHeight = 36f)
    {
        var t = ui.Theme;
        var border = t.GetColor("--border", EgoColor.FromHex("#314263"));
        var headerBg = t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D"));
        var rowEven = t.GetColor("--surface", EgoColor.FromHex("#161E2E"));
        var rowOdd = t.GetColor("--surface-secondary", EgoColor.FromHex("#1B2538"));
        var selBg = t.GetColor("--accent-soft", EgoColor.FromRgba(59, 130, 246, 48));
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var fg = t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));

        using (ui.Column(id)
            .WidthPct(100f)
            .Bg(rowEven)
            .Border(1f, border)
            .Radius(t.GetNumber("--radius-md", 10f))
            .Overflow(EgoOverflow.Hidden))
        {
            // Sticky header row
            using (ui.Row("__thead")
                .WidthPct(100f)
                .Height(headerHeight)
                .Pad(0f, 8f)
                .Gap(8f)
                .Bg(headerBg)
                .Align(EgoAlign.Center))
            {
                for (var c = 0; c < columns.Length; c++)
                {
                    ref readonly var col = ref columns[c];
                    var isSorted = c == sortColumnIndex;
                    using (ui.Key(c))
                    {
                        var cell = ui.Row("__th").HeightPct(100f).Gap(4f).Align(EgoAlign.Center);
                        if (col.WidthPx > 0f) cell.Width(col.WidthPx).Shrink(0f);
                        else cell.Grow(MathF.Max(0.1f, col.FlexGrow));
                        if (col.Sortable) cell.Interactive();

                        using (cell)
                        {
                            ui.Label("__h", col.Header).FontSize(12.5f).Bold().Color(isSorted ? accent : muted).NoWrap();
                            if (isSorted)
                                ui.Label("__s", sortAscending ? "▲" : "▼").FontSize(9f).Color(accent);
                            if (col.Sortable && cell.Clicked())
                            {
                                if (sortColumnIndex == c) sortAscending = !sortAscending;
                                else { sortColumnIndex = c; sortAscending = true; }
                                ui.RequestDirty();
                            }
                        }
                    }
                }
            }

            EgoSeparator.Horizontal(ui, marginVertical: 0f);

            var bodyH = MathF.Max(rowHeight, viewportHeight - headerHeight - 2f);
            var colsArray = columns.ToArray();
            var localSel = selectedRow;
            var localState = state;
            var clickedRow = -1;

            EgoVirtualList.Render(
                ui, "__tbody", rowCount, rowHeight, bodyH,
                renderRow: (u, rowIdx) =>
                {
                    var isSel = rowIdx == localSel;
                    using var tr = u.Row("__tr")
                        .WidthPct(100f)
                        .HeightPct(100f)
                        .Pad(0f, 8f)
                        .Gap(8f)
                        .Align(EgoAlign.Center)
                        .Bg(isSel ? selBg : ((rowIdx & 1) == 0 ? rowEven : rowOdd))
                        .HoverBg(isSel ? selBg : t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
                        .Selected(isSel)
                        .Interactive();

                    for (var c = 0; c < colsArray.Length; c++)
                    {
                        var col = colsArray[c];
                        using (u.Key(c))
                        {
                            var td = u.Row("__td").HeightPct(100f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden);
                            if (col.WidthPx > 0f) td.Width(col.WidthPx).Shrink(0f);
                            else td.Grow(MathF.Max(0.1f, col.FlexGrow));
                            using (td)
                                renderCell(u, rowIdx, c, localState);
                        }
                    }

                    if (tr.Clicked())
                        clickedRow = rowIdx;
                });

            if (clickedRow >= 0 && clickedRow != selectedRow)
            {
                selectedRow = clickedRow;
                ui.RequestDirty();
            }
        }
    }
}

public readonly record struct EgoTreeNode(
    int Id,
    string Label,
    int Depth,
    bool HasChildren,
    bool IsExpanded,
    ulong IconTexId = 0UL,
    bool Disabled = false);

/// <summary>
/// Hierarchical expandable TreeView for scene hierarchies, file explorers, and EraScript project trees.
/// </summary>
public static class EgoTreeView
{
    public static void Render(
        EgoUi ui,
        ReadOnlySpan<char> id,
        ReadOnlySpan<EgoTreeNode> flattenedVisibleNodes,
        ref int selectedNodeId,
        out int toggledExpandNodeId,
        float indentPx = 18f,
        float rowHeight = 28f)
    {
        toggledExpandNodeId = -1;
        var t = ui.Theme;
        var accent = t.GetColor("--accent", EgoColor.FromHex("#3B82F6"));
        var accentSoft = t.GetColor("--accent-soft", EgoColor.FromRgba(59, 130, 246, 48));
        var fg = t.GetColor("--foreground", EgoColor.White);
        var muted = t.GetColor("--muted", EgoColor.FromHex("#92A4C4"));

        using (ui.Column(id).WidthPct(100f).Gap(1f))
        {
            for (var i = 0; i < flattenedVisibleNodes.Length; i++)
            {
                ref readonly var node = ref flattenedVisibleNodes[i];
                var isSel = node.Id == selectedNodeId;
                var leftPad = 6f + Math.Max(0, node.Depth) * indentPx;

                using (ui.Key(node.Id))
                using (var row = ui.Row("__tn")
                    .WidthPct(100f)
                    .Height(rowHeight)
                    .Pad(0f, 8f, 0f, leftPad)
                    .Gap(5f)
                    .Align(EgoAlign.Center)
                    .Radius(t.GetNumber("--radius-xs", 4f))
                    .Bg(isSel ? accentSoft : EgoColor.Transparent)
                    .HoverBg(isSel ? accentSoft : t.GetColor("--surface-secondary", EgoColor.FromHex("#1E293D")))
                    .Selected(isSel)
                    .Interactive()
                    .Disabled(node.Disabled))
                {
                    var chevronClicked = false;
                    if (node.HasChildren)
                    {
                        using var chev = ui.Row("__exp")
                            .Size(18f, 18f)
                            .Justify(EgoJustify.Center)
                            .Align(EgoAlign.Center)
                            .Radius(3f)
                            .HoverBg(t.GetColor("--surface-tertiary", EgoColor.FromHex("#26354E")))
                            .Interactive();
                        ui.Label("__ch", node.IsExpanded ? "▾" : "▸").FontSize(11f).Color(muted);
                        chevronClicked = chev.Clicked();
                    }
                    else
                    {
                        using (ui.Div("__sp").Size(18f, 18f)) { }
                    }

                    if (node.IconTexId != 0UL)
                        ui.Image("__ico", node.IconTexId).Size(14f, 14f).Tint(isSel ? accent : muted);

                    ui.Label("__lbl", node.Label).FontSize(13f).Bold(isSel).Color(isSel ? accent : fg).Ellipsis();

                    if (chevronClicked)
                    {
                        toggledExpandNodeId = node.Id;
                        ui.RequestDirty();
                    }
                    else if (row.Clicked() && !node.Disabled)
                    {
                        selectedNodeId = node.Id;
                        if (node.HasChildren && ui.Input.DoubleClicked)
                            toggledExpandNodeId = node.Id;
                        ui.RequestDirty();
                    }
                }
            }
        }
    }
}
