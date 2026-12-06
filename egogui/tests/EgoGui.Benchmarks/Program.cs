using System.Diagnostics;
using EgoGui.Core;
using EgoGui.Widgets;

const int itemCount = 500; // 500 * 4 + 2 = 2,002 nodes per frame
const int warmupFrames = 50;
const int measureFrames = 500;

var ui = new EgoUi(initialNodeCapacity: 2500);
var input = EgoInputFrame.Create(1920f, 1080f);
var gridTpl = EgoGridTemplate.RepeatFr(4);

void RunFrame(int tick)
{
    ui.BeginFrame(input);
    using (ui.Grid("root_grid", gridTpl).Width(1920f).Gap(6f).Pad(12f))
    {
        for (var i = 0; i < itemCount; i++)
        {
            using (ui.Key(i))
            using (ui.Row("tile").Height(48f).Pad(6f).Gap(6f).Bg(EgoColor.FromRgba(30, 40, 60, 255)).Radius(6f))
            {
                var counter = ui.UseState(i);
                ui.Div("icon").Size(32f, 32f).Bg(EgoColor.FromRgba(78, 168, 222, 255)).Dispose();
                ui.Label("lbl", $"Card #{counter.Value} ({tick})").Grow(1f);
                ui.ProgressBar("bar", (i % 100) / 100f).Width(60f);
            }
        }
    }
    ui.EndFrame();
}

for (var i = 0; i < warmupFrames; i++)
    RunFrame(i);

var timesMs = new double[measureFrames];
var allocStart = GC.GetAllocatedBytesForCurrentThread();

for (var i = 0; i < measureFrames; i++)
{
    var t0 = Stopwatch.GetTimestamp();
    RunFrame(warmupFrames + i);
    timesMs[i] = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
}

var allocBytes = GC.GetAllocatedBytesForCurrentThread() - allocStart;
Array.Sort(timesMs);
var mean = timesMs.Average();
var p50 = timesMs[measureFrames / 2];
var p95 = timesMs[(int)(measureFrames * 0.95)];

Console.WriteLine($"EgoGui Phase 1 Benchmark ({ui.Arena.Count} nodes, {ui.DrawBuffer.CommandCount} cmds, {ui.DrawBuffer.VertexCount} verts, {ui.DrawBuffer.BatchCount} batches)");
Console.WriteLine($"  Frames     : {measureFrames}");
Console.WriteLine($"  Mean       : {mean:F4} ms");
Console.WriteLine($"  P50        : {p50:F4} ms");
Console.WriteLine($"  P95        : {p95:F4} ms");
Console.WriteLine($"  Total Alloc: {allocBytes} bytes ({allocBytes / (double)measureFrames:F2} B/frame)");

// Benchmark 2: 100,000-row virtualized DataGrid / Log Table
var vUi = new EgoUi(initialNodeCapacity: 256);
var vInput = EgoInputFrame.Create(1280f, 720f);
void RunVirtualFrame(int tick)
{
    vUi.BeginFrame(vInput);
    EgoVirtualList.Render(vUi, "grid100k", 100_000, 24f, 600f, tick, static (u, idx, t) =>
    {
        u.Label("id", $"#{idx}").Width(80f);
        u.Label("val", $"Row {idx} @ tick {t}").Grow(1f);
    });
    vUi.EndFrame();
}

for (var i = 0; i < warmupFrames; i++) RunVirtualFrame(i);

var vTimes = new double[measureFrames];
var vAllocStart = GC.GetAllocatedBytesForCurrentThread();
for (var i = 0; i < measureFrames; i++)
{
    var t0 = Stopwatch.GetTimestamp();
    RunVirtualFrame(i);
    vTimes[i] = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
}
var vAllocBytes = GC.GetAllocatedBytesForCurrentThread() - vAllocStart;
Array.Sort(vTimes);
Console.WriteLine($"\nEgoGui VirtualList 100,000-Row Benchmark (materialized {vUi.Arena.Count} nodes)");
Console.WriteLine($"  Mean       : {vTimes.Average():F4} ms");
Console.WriteLine($"  P50        : {vTimes[measureFrames / 2]:F4} ms");
Console.WriteLine($"  P95        : {vTimes[(int)(measureFrames * 0.95)]:F4} ms");
Console.WriteLine($"  Total Alloc: {vAllocBytes} bytes ({vAllocBytes / (double)measureFrames:F2} B/frame)");
