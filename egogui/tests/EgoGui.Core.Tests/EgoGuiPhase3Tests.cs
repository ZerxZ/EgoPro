using System.Diagnostics;
using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Designer;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiPhase3Tests
{
    [Fact]
    public void VirtualList_100000Rows_MaterializesOnlyVisibleWindow_And_AllocatesZeroBytes()
    {
        var ui = new EgoUi(initialNodeCapacity: 256);
        var input = EgoInputFrame.Create(800f, 500f);
        const int totalRows = 100_000;
        const float rowHeight = 24f;
        const float viewHeight = 480f;

        EgoVirtualRange RunFrame(int tick)
        {
            ui.BeginFrame(input);
            var range = EgoVirtualList.Render(ui, "log_table", totalRows, rowHeight, viewHeight, tick, static (u, idx, t) =>
            {
                u.Label("id", $"#{idx}").Width(80f);
                u.Label("msg", $"Event tick={t} row={idx}").Grow(1f);
            });
            ui.EndFrame();
            return range;
        }

        // Warmup
        for (var w = 0; w < 5; w++) RunFrame(w);

        var allocBefore = GC.GetAllocatedBytesForCurrentThread();
        var t0 = Stopwatch.GetTimestamp();
        var result = RunFrame(99);
        var ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        var allocAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0L, allocAfter - allocBefore);
        Assert.Equal(totalRows * rowHeight, result.TotalContentHeight);
        Assert.InRange(result.VisibleCount, 20, 30); // Out of 100,000 rows, only ~25 rows materialized!
        Assert.True(ui.Arena.Count < 120, $"Expected < 120 nodes for 100k virtual list, got {ui.Arena.Count}");
        Assert.True(ms < 5.0, $"Expected fast virtual list frame, got {ms:F3} ms");
    }

    [Fact]
    public void DockSpace_Splits_And_DocksNewPanesDynamically()
    {
        var dock = new EgoDockSpace(
            EgoDockNode.Split(
                EgoDockNodeKind.SplitHorizontal,
                0.3f,
                EgoDockNode.CreateTabs(new EgoDockPane("left", "Project")),
                EgoDockNode.CreateTabs(new EgoDockPane("center", "Viewport"))));

        // Dynamically dock a Console pane to the Bottom of Viewport
        Assert.True(dock.DockPane("center", new EgoDockPane("console", "Console"), EgoDockZone.Bottom));
        Assert.Equal("console", dock.ActivePaneId);

        var renderedPanes = new List<string>();
        var ui = new EgoUi();
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        dock.Render(ui, "ide_dock", (u, paneId) =>
        {
            renderedPanes.Add(paneId);
            u.Label("p", paneId);
        });
        ui.EndFrame();

        Assert.Contains("left", renderedPanes);
        Assert.Contains("center", renderedPanes);
        Assert.Contains("console", renderedPanes);
    }

    [Fact]
    public void FocusNavigator_CyclesTab_ShiftTab_And_ActivatesOnEnter()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        EgoId b1 = default, b2 = default, b3 = default;

        void Frame(EgoKey key, EgoKeyModifiers mods = EgoKeyModifiers.None)
        {
            var input = EgoInputFrame.Create(600f, 200f);
            input.PressedKey = key;
            input.Modifiers = mods;
            ui.BeginFrame(input);
            using (ui.Row("btns").Gap(8f))
            {
                b1 = ui.Button("b1", "One").Result().Id;
                b2 = ui.Button("b2", "Two").Result().Id;
                b3 = ui.Button("b3", "Three").Result().Id;
            }
            ui.EndFrame();
            nav.Update(ui);
        }

        Frame(EgoKey.Tab);
        Assert.True(nav.IsFocused(b1));

        Frame(EgoKey.Tab);
        Assert.True(nav.IsFocused(b2));

        Frame(EgoKey.Enter);
        Assert.True(nav.WasActivated(b2));

        Frame(EgoKey.Tab, EgoKeyModifiers.Shift);
        Assert.True(nav.IsFocused(b1));

        Frame(EgoKey.Escape);
        Assert.False(nav.FocusedId.IsValid);
    }

    [Fact]
    public void VisualDesigner_AssembleUi_UndoRedo_Render4Panes_And_ExportAllLanguages()
    {
        var doc = new EgoDesignerDocument();
        doc.Blueprint.Name = "BattleBanner";

        // Assemble UI visually from palette (manual UI building!)
        var row = doc.AddFromPalette("row");
        doc.SetSelectedStyle("chamfer", "0 12 0 0");
        var lbl = doc.AddFromPalette("span", "战斗开始");
        doc.SetSelectedTextBinding("title");
        var bar = doc.AddFromPalette("progress");
        var btn = doc.AddFromPalette("button", "回合结束", onClick: "endTurn");

        Assert.Equal(3, row.Children.Count);
        Assert.True(doc.CanUndo);

        // Move button up, verify order, then Undo & Redo
        Assert.True(doc.MoveSelected(-1));
        Assert.Equal(btn.Id, row.Children[1].Id);
        Assert.True(doc.Undo());
        Assert.Equal(btn.Id, doc.Blueprint.Root.Children[0].Children[2].Id);
        Assert.True(doc.Redo());
        Assert.Equal(btn.Id, doc.Blueprint.Root.Children[0].Children[1].Id);

        // Render the entire 4-pane EgoDesignerView (built with EgoGui itself!)
        var view = new EgoDesignerView(doc);
        var ui = new EgoUi();
        ui.BeginFrame(EgoInputFrame.Create(1600f, 900f));
        view.Render(ui);
        ui.EndFrame();

        Assert.True(ui.Arena.Count > 25, $"Expected full 4-pane designer tree, got {ui.Arena.Count} nodes");
        Assert.True(ui.DrawBuffer.CommandCount > 20);

        // Verify live code generation across C#, EraScript, Lua, Luau, and .egox
        var cs = doc.GetGeneratedCode(EgoCodegenTarget.CSharpPartial);
        var ers = doc.GetGeneratedCode(EgoCodegenTarget.EraScript);
        var lua = doc.GetGeneratedCode(EgoCodegenTarget.Lua);
        var egox = doc.GetGeneratedCode(EgoCodegenTarget.Egox);

        Assert.Contains("public partial class BattleBanner", cs);
        Assert.Contains("partial void OnEndTurn();", cs);
        Assert.Contains("export function render_battle_banner(ui, props, handlers)", ers);
        Assert.Contains("handlers.end_turn()", ers);
        Assert.Contains("function M.render(ui, props, handlers)", lua);
        Assert.Contains("handlers.end_turn()", lua);
        Assert.Contains("<component name=\"BattleBanner\"", egox);
    }
}
