using EgoGui.Backend.Standalone;
using EgoGui.Core;
using EgoGui.Designer;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiPhase5Tests
{
    [Fact]
    public void LiveDevTools_RecordsRollingFrameHistory_And_EmitsBoxModelOverlay()
    {
        var ui = new EgoUi();
        var devTools = new EgoLiveDevTools { IsOpen = true, SelectedNodeIndex = 1, ShowBoxModelOverlay = true };

        for (var i = 0; i < 15; i++)
        {
            devTools.Profiler.BeginSample();
            ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
            using (ui.Row("main_card").Size(300f, 80f).Pad(10f).Bg(EgoColor.FromHex("#1F2A3F")).Radius(8f))
            {
                ui.Label("t", $"Tick {i}");
                ui.Button("b", "Run");
            }
            devTools.RenderOverlay(ui, ui);
            ui.EndFrame();
            devTools.Profiler.EndSample(ui);
        }

        Assert.Equal(15, devTools.Profiler.SampleCount);
        Assert.True(devTools.Profiler.AverageMs >= 0f);
        Assert.True(devTools.Profiler.Latest.NodeCount > 10);
        Assert.True(ui.DrawBuffer.CommandCount > 10);
    }

    [Fact]
    public void StandaloneSoftwareSdfRenderer_RasterizesChamferedCards_And_FullVisualDesigner()
    {
        var ui = new EgoUi();
        var designer = new EgoDesignerView();
        designer.Document.AddFromPalette("row");
        designer.Document.SetSelectedStyle("chamfer", "0 12 0 0");
        designer.Document.AddFromPalette("button", "导出测试");

        var renderer = new EgoSoftwareSdfRenderer();
        var clear = EgoColor.FromHex("#05070B");

        ui.BeginFrame(EgoInputFrame.Create(800f, 500f));
        designer.Render(ui);
        ui.EndFrame();

        renderer.Render(ui, clear);
        Assert.Equal(800, renderer.Width);
        Assert.Equal(500, renderer.Height);

        var litPixels = renderer.CountPixelsDifferentFrom(clear);
        Assert.True(litPixels > 50_000, $"Expected > 50,000 rendered pixels for designer UI, got {litPixels}");
    }
}
