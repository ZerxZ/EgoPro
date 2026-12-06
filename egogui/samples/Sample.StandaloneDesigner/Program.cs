using EgoGui.Backend.Standalone;
using EgoGui.Core;
using EgoGui.Designer;
using EgoGui.Widgets;

var doc = new EgoDesignerDocument();
doc.Blueprint.Name = "StarlightHud";
var row = doc.AddFromPalette("row");
doc.SetSelectedStyle("chamfer", "0 12 0 0");
doc.AddFromPalette("span", "星光决斗 HUD");
doc.AddFromPalette("progress");
doc.AddFromPalette("button", "发动效果", onClick: "triggerEffect");
doc.SelectNode(row);

var designer = new EgoDesignerView(doc);
var devTools = new EgoLiveDevTools { IsOpen = true, SelectedNodeIndex = 1 };

designer.OnExportRequested = (target, code) =>
{
    var ext = target switch
    {
        EgoGui.Codegen.EgoCodegenTarget.EraScript => ".gen.ers",
        EgoGui.Codegen.EgoCodegenTarget.Lua => ".gen.lua",
        EgoGui.Codegen.EgoCodegenTarget.Luau => ".gen.luau",
        EgoGui.Codegen.EgoCodegenTarget.Egox => ".egox",
        _ => ".g.cs",
    };
    var outFile = Path.Combine(Environment.CurrentDirectory, $"{doc.Blueprint.Name}{ext}");
    File.WriteAllText(outFile, code);
    Console.WriteLine($"[EgoGuiDesigner] Exported {target} -> {outFile}");
};

if (args.Contains("--smoke-test"))
{
    var ui = new EgoUi();
    var sdfRenderer = new EgoSoftwareSdfRenderer();
    var clear = EgoColor.FromHex("#0F131C");

    for (var f = 0; f < 3; f++)
    {
        devTools.Profiler.BeginSample();
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        designer.Render(ui);
        devTools.RenderOverlay(ui, ui);
        ui.EndFrame();
        devTools.Profiler.EndSample(ui);
    }

    sdfRenderer.Render(ui, clear);
    var litPixels = sdfRenderer.CountPixelsDifferentFrom(clear);
    Console.WriteLine($"[EgoGuiDesigner] SmokeTest OK: {ui.Arena.Count} nodes, {ui.DrawBuffer.CommandCount} cmds, {litPixels} rendered UI pixels, avg={devTools.Profiler.AverageMs:0.00}ms");
    return litPixels > 10_000 ? 0 : 1;
}

if (OperatingSystem.IsWindows())
{
    using var host = new Win32StandaloneHost("EgoGui Standalone Visual Designer", 1360, 820);
    var ui = new EgoUi();
    host.Run(ui, u =>
    {
        devTools.Profiler.BeginSample();
        designer.Render(u);
        devTools.RenderOverlay(u, u);
        devTools.Profiler.EndSample(u);
    });
    return 0;
}

Console.WriteLine("Run with --smoke-test on headless/non-Windows hosts.");
return 0;
