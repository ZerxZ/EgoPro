using EgoGui.Core;

namespace EgoGui.Widgets;

public enum EgoDockZone : byte
{
    CenterTab = 0,
    Left = 1,
    Right = 2,
    Top = 3,
    Bottom = 4,
}

public enum EgoDockNodeKind : byte
{
    Tabs = 0,
    SplitHorizontal = 1, // Left | Right
    SplitVertical = 2,   // Top / Bottom
}

public sealed class EgoDockPane
{
    public string Id { get; }
    public string Title { get; set; }
    public bool CanClose { get; set; } = true;

    public EgoDockPane(string id, string title, bool canClose = true)
    {
        Id = id;
        Title = title;
        CanClose = canClose;
    }
}

public sealed class EgoDockNode
{
    public EgoDockNodeKind Kind { get; set; } = EgoDockNodeKind.Tabs;
    public float SplitRatio { get; set; } = 0.5f;
    public EgoDockNode? First { get; set; }
    public EgoDockNode? Second { get; set; }
    public List<EgoDockPane> Tabs { get; } = [];
    public int ActiveTabIndex { get; set; }

    public static EgoDockNode CreateTabs(params EgoDockPane[] panes)
    {
        var node = new EgoDockNode { Kind = EgoDockNodeKind.Tabs };
        node.Tabs.AddRange(panes);
        return node;
    }

    public static EgoDockNode Split(EgoDockNodeKind splitKind, float ratio, EgoDockNode first, EgoDockNode second) =>
        new()
        {
            Kind = splitKind,
            SplitRatio = Math.Clamp(ratio, 0.1f, 0.9f),
            First = first,
            Second = second,
        };
}

/// <summary>
/// IDE-grade Docking & SplitPane manager built directly on <see cref="EgoUi"/> Multi-Pass Flex layout.
/// Supports arbitrary nested horizontal/vertical splits, interactive draggable splitters, and tabbed leaf panes.
/// </summary>
public sealed class EgoDockSpace
{
    private const float SplitterThickness = 6f;

    public EgoDockNode Root { get; set; }
    public string? ActivePaneId { get; private set; }

    public EgoDockSpace(EgoDockNode root)
    {
        Root = root;
    }

    /// <summary>
    /// Docks <paramref name="pane"/> relative to an existing pane ID (Left/Right/Top/Bottom split, or CenterTab).
    /// </summary>
    public bool DockPane(string targetPaneId, EgoDockPane pane, EgoDockZone zone)
    {
        var targetNode = FindLeafContaining(Root, targetPaneId);
        if (targetNode is null) return false;

        if (zone == EgoDockZone.CenterTab)
        {
            targetNode.Tabs.Add(pane);
            targetNode.ActiveTabIndex = targetNode.Tabs.Count - 1;
            ActivePaneId = pane.Id;
            return true;
        }

        // Snapshot existing tabs into a child leaf and turn targetNode into a split node
        var existingCopy = new EgoDockNode { Kind = EgoDockNodeKind.Tabs, ActiveTabIndex = targetNode.ActiveTabIndex };
        existingCopy.Tabs.AddRange(targetNode.Tabs);
        targetNode.Tabs.Clear();

        var newLeaf = EgoDockNode.CreateTabs(pane);
        targetNode.Kind = zone is EgoDockZone.Left or EgoDockZone.Right
            ? EgoDockNodeKind.SplitHorizontal
            : EgoDockNodeKind.SplitVertical;
        targetNode.SplitRatio = zone is EgoDockZone.Left or EgoDockZone.Top ? 0.3f : 0.7f;

        if (zone is EgoDockZone.Left or EgoDockZone.Top)
        {
            targetNode.First = newLeaf;
            targetNode.Second = existingCopy;
        }
        else
        {
            targetNode.First = existingCopy;
            targetNode.Second = newLeaf;
        }

        ActivePaneId = pane.Id;
        return true;
    }

    public void Render(EgoUi ui, ReadOnlySpan<char> id, Action<EgoUi, string> renderPaneContent)
    {
        using (ui.Column(id).Grow(1f).Overflow(EgoOverflow.Hidden))
        {
            RenderNode(ui, Root, 0, renderPaneContent);
        }
    }

    private void RenderNode(EgoUi ui, EgoDockNode node, int pathHash, Action<EgoUi, string> renderPaneContent)
    {
        using (ui.Key(pathHash))
        {
            if (node.Kind == EgoDockNodeKind.Tabs)
            {
                RenderTabLeaf(ui, node, renderPaneContent);
                return;
            }

            if (node.First is null || node.Second is null)
                return;

            var isHoriz = node.Kind == EgoDockNodeKind.SplitHorizontal;
            var containerScope = isHoriz
                ? ui.Row("split").Grow(1f).Align(EgoAlign.Stretch)
                : ui.Column("split").Grow(1f).Align(EgoAlign.Stretch);
            using (containerScope)
            {
                var splitId = ui.Arena.Get(containerScope.NodeIndex).Id;
                var splitRect = ui.GetLastRect(splitId);

                // First child weighted by SplitRatio (percent basis preserves real availW/H during Pass 1 Measure)
                var firstScope = ui.Column("first").Grow(node.SplitRatio).Overflow(EgoOverflow.Hidden);
                if (isHoriz) firstScope.WidthPct(node.SplitRatio * 100f); else firstScope.HeightPct(node.SplitRatio * 100f);
                using (firstScope)
                {
                    RenderNode(ui, node.First, pathHash * 31 + 1, renderPaneContent);
                }

                // Interactive draggable splitter handle
                var handle = ui.Button("splitter", string.Empty)
                    .Bg(ui.Theme.GetColor("--border-subtle", EgoColor.FromHex("#2E3E5C")));
                if (isHoriz) handle.Width(SplitterThickness);
                else handle.Height(SplitterThickness);

                var handleRes = handle.Result();
                if (handleRes.Active && ui.Input.PointerDown && !splitRect.IsEmpty)
                {
                    var delta = isHoriz ? ui.Input.PointerDelta.X : ui.Input.PointerDelta.Y;
                    var total = isHoriz ? splitRect.Width : splitRect.Height;
                    if (total > 20f && delta != 0f)
                        node.SplitRatio = Math.Clamp(node.SplitRatio + delta / total, 0.1f, 0.9f);
                }

                // Second child weighted by (1 - SplitRatio)
                var secondScope = ui.Column("second").Grow(1f - node.SplitRatio).Overflow(EgoOverflow.Hidden);
                if (isHoriz) secondScope.WidthPct((1f - node.SplitRatio) * 100f); else secondScope.HeightPct((1f - node.SplitRatio) * 100f);
                using (secondScope)
                {
                    RenderNode(ui, node.Second, pathHash * 31 + 2, renderPaneContent);
                }
            }
        }
    }

    private void RenderTabLeaf(EgoUi ui, EgoDockNode node, Action<EgoUi, string> renderPaneContent)
    {
        using (ui.Column("leaf").Grow(1f)
            .Bg(ui.Theme.GetColor("--bg-surface", EgoColor.FromHex("#182030")))
            .Border(1f, ui.Theme.GetColor("--border-subtle", EgoColor.FromHex("#314263")))
            .Overflow(EgoOverflow.Hidden))
        {
            if (node.Tabs.Count == 0) return;
            node.ActiveTabIndex = Math.Clamp(node.ActiveTabIndex, 0, node.Tabs.Count - 1);

            // Tab header bar
            using (ui.Row("tabbar").Height(30f).Shrink(0f).Gap(4f).Pad(3f, 6f)
                .Bg(ui.Theme.GetColor("--bg-canvas", EgoColor.FromHex("#0F131C"))))
            {
                for (var i = 0; i < node.Tabs.Count; i++)
                {
                    var pane = node.Tabs[i];
                    var isActive = i == node.ActiveTabIndex;
                    using (ui.Key(pane.Id))
                    {
                        var tabBtn = ui.Button("tab", pane.Title)
                            .Pad(4f)
                            .Bg(isActive
                                ? ui.Theme.GetColor("--bg-card", EgoColor.FromHex("#1F2A3F"))
                                : EgoColor.Transparent);
                        if (tabBtn.Clicked())
                        {
                            node.ActiveTabIndex = i;
                            ActivePaneId = pane.Id;
                        }
                    }
                }
            }

            // Active pane body
            var activePane = node.Tabs[node.ActiveTabIndex];
            ActivePaneId ??= activePane.Id;
            using (ui.Column("pane_body").Grow(1f).Pad(8f).Gap(6f).Overflow(EgoOverflow.Hidden))
            {
                renderPaneContent(ui, activePane.Id);
            }
        }
    }

    private static EgoDockNode? FindLeafContaining(EgoDockNode node, string paneId)
    {
        if (node.Kind == EgoDockNodeKind.Tabs)
        {
            for (var i = 0; i < node.Tabs.Count; i++)
                if (string.Equals(node.Tabs[i].Id, paneId, StringComparison.Ordinal))
                    return node;
            return null;
        }

        return (node.First is not null ? FindLeafContaining(node.First, paneId) : null)
            ?? (node.Second is not null ? FindLeafContaining(node.Second, paneId) : null);
    }
}
