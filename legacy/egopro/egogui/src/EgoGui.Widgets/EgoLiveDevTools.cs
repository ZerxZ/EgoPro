using System.Diagnostics;
using EgoGui.Core;

namespace EgoGui.Widgets;

public readonly record struct EgoFrameSample(
    float FrameMs,
    int NodeCount,
    int CommandCount,
    int VertexCount,
    int BatchCount,
    int ActiveFibers,
    bool IsIdle);

/// <summary>
/// Zero-GC rolling 120-frame performance profiler for <see cref="EgoUi"/>.
/// </summary>
public sealed class EgoFrameProfiler
{
    public const int HistoryCapacity = 120;

    private readonly EgoFrameSample[] _ring = new EgoFrameSample[HistoryCapacity];
    private int _head;
    private int _count;
    private long _frameStartTimestamp;

    public int SampleCount => _count;

    public void BeginSample() => _frameStartTimestamp = Stopwatch.GetTimestamp();

    public EgoFrameSample EndSample(EgoUi ui)
    {
        var ms = (float)Stopwatch.GetElapsedTime(_frameStartTimestamp).TotalMilliseconds;
        var sample = new EgoFrameSample(
            FrameMs: ms,
            NodeCount: ui.Arena.Count,
            CommandCount: ui.DrawBuffer.CommandCount,
            VertexCount: ui.DrawBuffer.VertexCount,
            BatchCount: ui.DrawBuffer.BatchCount,
            ActiveFibers: ui.Fibers.ActiveFiberCount,
            IsIdle: ui.LastFrameStatus == EgoFrameStatus.Idle);

        _ring[_head] = sample;
        _head = (_head + 1) % HistoryCapacity;
        if (_count < HistoryCapacity) _count++;
        return sample;
    }

    public EgoFrameSample Latest => _count == 0 ? default : _ring[(_head - 1 + HistoryCapacity) % HistoryCapacity];

    public EgoFrameSample GetSampleChronological(int index)
    {
        if (index < 0 || index >= _count) return default;
        var start = (_head - _count + HistoryCapacity) % HistoryCapacity;
        return _ring[(start + index) % HistoryCapacity];
    }

    public float AverageMs
    {
        get
        {
            if (_count == 0) return 0f;
            var sum = 0f;
            for (var i = 0; i < _count; i++) sum += _ring[i].FrameMs;
            return sum / _count;
        }
    }

    public float MaxMs
    {
        get
        {
            var max = 0f;
            for (var i = 0; i < _count; i++)
                if (_ring[i].FrameMs > max) max = _ring[i].FrameMs;
            return max;
        }
    }
}

/// <summary>
/// Chrome DevTools-style Live UI Inspector &amp; Flame/Timing Profiler built 100% with <see cref="EgoUi"/>.
/// Displays rolling frame-time graph, live Arena node tree, Hooks/Fiber metrics, and box-model highlight overlay.
/// </summary>
public sealed class EgoLiveDevTools
{
    public bool IsOpen { get; set; }
    public int SelectedNodeIndex { get; set; } = -1;
    public bool ShowBoxModelOverlay { get; set; } = true;
    public EgoFrameProfiler Profiler { get; } = new();

    /// <summary>
    /// Renders the floating DevTools inspector window (typically bound to F12) inspecting <paramref name="targetUi"/>.
    /// </summary>
    public void RenderOverlay(EgoUi overlayUi, EgoUi targetUi)
    {
        if (!IsOpen) return;

        // 1. Box-model highlight overlay around the inspected node
        if (ShowBoxModelOverlay && SelectedNodeIndex >= 0 && SelectedNodeIndex < targetUi.Arena.Count)
        {
            ref readonly var inspected = ref targetUi.Arena.Get(SelectedNodeIndex);
            var r = inspected.LayoutRect;
            if (!r.IsEmpty)
            {
                using (overlayUi.Div("__devtools_box_overlay")
                    .Position(EgoPosition.Fixed)
                    .Inset(r.Y, r.X)
                    .Size(r.Width, r.Height)
                    .ZIndex(900)
                    .Bg(EgoColor.FromRgba(78, 168, 222, 55))
                    .Border(2f, EgoColor.FromRgba(233, 196, 106, 230)))
                {
                }
            }
        }

        // 2. Floating Inspector + Profiler Window
        var open = IsOpen;
        using var win = overlayUi.BeginWindow("egogui_devtools", "EgoGui Live DevTools (F12)", ref open, new EgoRect(760f, 40f, 480f, 520f));
        IsOpen = open;
        if (!win.IsOpen) return;

        var latest = Profiler.Latest;
        using (overlayUi.Row("stats_bar").Gap(10f))
        {
            overlayUi.Label("st_ms", $"Avg: {Profiler.AverageMs:0.00}ms | Max: {Profiler.MaxMs:0.00}ms").Bold().FontSize(13f);
            overlayUi.Label("st_cnt", $"Nodes: {latest.NodeCount} | Fibers: {latest.ActiveFibers} | Batches: {latest.BatchCount}").FontSize(12f);
        }

        // Rolling frame-time bar sparkline (last 48 frames)
        var barCount = Math.Min(48, Profiler.SampleCount);
        var scaleMax = MathF.Max(1.0f, Profiler.MaxMs);
        using (overlayUi.Row("sparkline").Height(44f).Gap(2f).Pad(4f)
            .Bg(EgoColor.FromHex("#0B0E15")).Align(EgoAlign.End))
        {
            var startIdx = Math.Max(0, Profiler.SampleCount - barCount);
            for (var i = 0; i < barCount; i++)
            {
                var s = Profiler.GetSampleChronological(startIdx + i);
                var h = Math.Clamp((s.FrameMs / scaleMax) * 34f, 2f, 34f);
                var col = s.IsIdle
                    ? EgoColor.FromHex("#3B5249")
                    : s.FrameMs > 2.0f ? EgoColor.FromHex("#E76F51") : EgoColor.FromHex("#4EA8DE");
                using (overlayUi.Key(i))
                using (overlayUi.Div("bar").Width(6f).Height(h).Bg(col)) { }
            }
        }

        var showBox = ShowBoxModelOverlay;
        overlayUi.Toggle("chk_box", "高亮盒模型 (Box Model)", ref showBox);
        ShowBoxModelOverlay = showBox;

        // Live Virtualized Node Tree Inspector
        var nodeCount = targetUi.Arena.Count;
        overlayUi.Label("tree_hdr", $"Arena 节点树 ({nodeCount} 节点)").Bold().FontSize(13f);
        EgoVirtualList.Render(overlayUi, "devtools_tree", nodeCount, rowHeight: 22f, viewportHeight: 260f, (targetUi, this), static (u, idx, state) =>
        {
            var (target, self) = state;
            ref readonly var n = ref target.Arena.Get(idx);
            var isSel = self.SelectedNodeIndex == idx;
            var btn = u.Button("n", $"[{idx}] {n.Kind} ({n.LayoutRect.Width:0}x{n.LayoutRect.Height:0})").Pad(2f).Grow(1f);
            if (isSel)
                btn.Bg(u.Theme.GetColor("--accent-primary", EgoColor.FromHex("#4EA8DE")));
            if (btn.Clicked())
                self.SelectedNodeIndex = idx;
        });

        // Selected Node Box-Model Details
        if (SelectedNodeIndex >= 0 && SelectedNodeIndex < nodeCount)
        {
            ref readonly var sel = ref targetUi.Arena.Get(SelectedNodeIndex);
            using (overlayUi.Column("node_detail").Pad(6f).Gap(2f).Bg(EgoColor.FromHex("#111724")).Radius(6f))
            {
                overlayUi.Label("d1", $"Rect: X={sel.LayoutRect.X:0.#} Y={sel.LayoutRect.Y:0.#} W={sel.LayoutRect.Width:0.#} H={sel.LayoutRect.Height:0.#}").FontSize(12f);
                overlayUi.Label("d2", $"Display={sel.Style.Display} Dir={sel.Style.FlexDirection} Pad={sel.Style.Padding.Left:0.#} Gap={sel.Style.Gap:0.#} Z={sel.Style.ZIndex}").FontSize(12f);
            }
        }
    }
}
