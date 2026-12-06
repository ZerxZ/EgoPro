using EgoGui.Backend.ImGui;
using EgoGui.Core;
using Xunit;

namespace EgoGui.Core.Tests;

// Sibling hand-written code-behind for the Roslyn source-generated SampleGeneratedHud.egox!
public partial class SampleGeneratedHud
{
    public int ActivatedCount { get; private set; }
    partial void OnActivate() => ActivatedCount++;
}

public sealed class EgoGuiPhase2Tests
{
    [Fact]
    public void RoslynEgoxGenerator_CompilesAotPartialComponent_And_DispatchesCodeBehindEvents()
    {
        var ui = new EgoUi();
        var hud = new SampleGeneratedHud();
        var props = new SampleGeneratedHudProps("星光共鸣", 0.85f);

        // Frame 1: initial layout
        var f1 = EgoInputFrame.Create(800f, 600f);
        ui.BeginFrame(f1);
        hud.Render(ui, props);
        ui.EndFrame();

        var rootId = EgoId.Root.Combine("hud_root");
        var rootRect = ui.GetLastRect(rootId);
        var btnRect = ui.GetLastRect(rootId.Combine("btn_activate"));

        Assert.Equal(480f, rootRect.Width, 1);
        Assert.Equal(64f, rootRect.Height, 1);
        Assert.False(btnRect.IsEmpty);
        Assert.Equal(0, hud.ActivatedCount);

        // Frame 2: hover + press over generated button
        var f2 = f1;
        f2.PointerPos = btnRect.Center;
        f2.PointerDown = true;
        f2.PointerPressed = true;
        ui.BeginFrame(f2);
        hud.Render(ui, props);
        ui.EndFrame();

        // Frame 3: release -> triggers partial void OnActivate() in hand-written sibling class!
        var f3 = f1;
        f3.PointerPos = btnRect.Center;
        f3.PointerReleased = true;
        ui.BeginFrame(f3);
        hud.Render(ui, props);
        ui.EndFrame();

        Assert.Equal(1, hud.ActivatedCount);
    }

    [Fact]
    public void DearImGuiBridge_TranslatesWindowOrigin_EmitsCommandsAndRawImDrawVertBatches()
    {
        var ui = new EgoUi();
        var bridge = new EgoImGuiBridge();
        var drawList = new RecordingImGuiDrawList();
        var origin = new EgoVec2(120f, 80f);

        var io = new EgoImGuiIoSnapshot
        {
            WindowOrigin = origin,
            RegionSize = new EgoVec2(500f, 300f),
            DeltaTime = 1f / 60f,
            DisplayFramebufferScale = 1f,
            MousePosScreen = new EgoVec2(150f, 110f), // Local (30, 30)
        };

        // 1. Commands mode (with Chamfer octagon + rounded rect + text + SDF callback option)
        bridge.SubmitMode = EgoImGuiSubmitMode.Commands;
        bridge.BeginFrame(ui, io);
        using (ui.Row("card").Size(300f, 60f).Pad(10f).Gap(8f)
            .Bg(EgoColor.FromHex("#1F2A3F"))
            .Chamfer(0f, 10f, 0f, 0f)
            .Shadow(0f, 6f, 16f))
        {
            ui.Label("t", "ImGui Embedded EgoGui").Bold();
            ui.Button("b", "Action");
        }
        bridge.EndFrameAndSubmit(ui, drawList);

        Assert.True(drawList.ConvexPolyCalls >= 1, "Expected chamfered card polygon submitted to ImDrawList");
        Assert.True(drawList.RectFilledCalls >= 1, "Expected shadow/button rect submitted to ImDrawList");
        Assert.True(drawList.TextCalls >= 2, "Expected label & button text submitted to ImDrawList");
        // Shadow expands 5.6px outward from origin.X (120 - 5.6 = 114.4), while the chamfered card starts at 120.0
        Assert.InRange(drawList.FirstPolyX, 119.9f, 120.1f);
        Assert.InRange(drawList.FirstRectX, 114.0f, 115.0f);

        // 2. Raw 20-byte ImDrawVert batch mode
        drawList.Reset();
        bridge.SubmitMode = EgoImGuiSubmitMode.RawMeshBatches;
        bridge.BeginFrame(ui, io);
        using (ui.Row("card2").Size(300f, 60f).Bg(EgoColor.FromHex("#24324A")))
        {
            ui.Label("t2", "Raw Batch");
        }
        bridge.EndFrameAndSubmit(ui, drawList);

        var rawBytes = EgoImGuiBridge.AsImDrawVertBytes(ui.DrawBuffer);
        Assert.Equal(ui.DrawBuffer.VertexCount * 20, rawBytes.Length);
        Assert.True(drawList.RawBatchCalls >= 1);
        Assert.Equal(drawList.ClipPushes, drawList.ClipPops);
    }

    private sealed class RecordingImGuiDrawList : IEgoImGuiDrawList
    {
        public int ClipPushes { get; private set; }
        public int ClipPops { get; private set; }
        public int RectFilledCalls { get; private set; }
        public int ConvexPolyCalls { get; private set; }
        public int TextCalls { get; private set; }
        public int RawBatchCalls { get; private set; }
        public float FirstRectX { get; private set; } = -1f;
        public float FirstPolyX { get; private set; } = -1f;

        public void Reset()
        {
            ClipPushes = ClipPops = RectFilledCalls = ConvexPolyCalls = TextCalls = RawBatchCalls = 0;
            FirstRectX = FirstPolyX = -1f;
        }

        public void PushClipRect(float minX, float minY, float maxX, float maxY, bool intersectWithCurrentClipRect = true) => ClipPushes++;
        public void PopClipRect() => ClipPops++;
        public void AddRectFilled(float minX, float minY, float maxX, float maxY, uint rgba, float rounding = 0f)
        {
            if (FirstRectX < 0f) FirstRectX = minX;
            RectFilledCalls++;
        }
        public void AddRect(float minX, float minY, float maxX, float maxY, uint rgba, float rounding = 0f, float thickness = 1f) { }
        public void AddConvexPolyFilled(ReadOnlySpan<EgoVec2> points, uint rgba)
        {
            if (FirstPolyX < 0f && points.Length > 0) FirstPolyX = points[0].X;
            ConvexPolyCalls++;
        }
        public void AddLine(float x1, float y1, float x2, float y2, uint rgba, float thickness) { }
        public void AddImage(ulong textureId, float minX, float minY, float maxX, float maxY, uint tintRgba) { }
        public void AddText(float x, float y, float fontSize, uint rgba, ReadOnlySpan<char> text, bool bold = false) => TextCalls++;
        public void SubmitRawMeshBatch(in EgoDrawBatch batch, ReadOnlySpan<EgoDrawVertex> vertices, ReadOnlySpan<uint> indices, EgoVec2 originOffset) => RawBatchCalls++;
    }
}
