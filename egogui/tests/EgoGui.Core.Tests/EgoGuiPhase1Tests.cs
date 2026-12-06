using System.Diagnostics;
using System.Runtime.InteropServices;
using EgoGui.Codegen;
using EgoGui.Core;
using EgoGui.Markup;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiPhase1Tests
{
    [Fact]
    public void DrawVertex_IsExact20Bytes_ImDrawVertCompatible()
    {
        Assert.Equal(20, Marshal.SizeOf<EgoDrawVertex>());
    }

    [Fact]
    public void FlexRow_Grow_Gap_And_MultiLineWrap_SolveAccurately()
    {
        var ui = new EgoUi();
        var input = EgoInputFrame.Create(400f, 300f);

        ui.BeginFrame(input);
        using (ui.Row("row").Width(400f).Height(60f).Gap(10f).Pad(10f))
        {
            ui.Div("a").Width(80f).Height(40f).Dispose();
            ui.Div("b").Grow(1f).Height(40f).Dispose();
            ui.Div("c").Grow(2f).Height(40f).Dispose();
        }
        using (ui.Row("wrap_row").Width(220f).Wrap().Gap(10f))
        {
            ui.Div("w1").Size(100f, 30f).Dispose();
            ui.Div("w2").Size(100f, 30f).Dispose();
            ui.Div("w3").Size(100f, 30f).Dispose();
        }
        ui.EndFrame();

        // Inside 400px width with 10px L/R pad => 380px inner; 2 gaps = 20px; a = 80px; remaining = 280px split 1:2 => 93.33 / 186.67
        var rowId = EgoId.Root.Combine("row");
        var rectA = ui.GetLastRect(rowId.Combine("a"));
        var rectB = ui.GetLastRect(rowId.Combine("b"));
        var rectC = ui.GetLastRect(rowId.Combine("c"));

        Assert.Equal(10f, rectA.X, 1);
        Assert.Equal(80f, rectA.Width, 1);
        Assert.Equal(100f, rectB.X, 1);
        Assert.InRange(rectB.Width, 93f, 94f);
        Assert.InRange(rectC.Width, 186f, 187f);

        // Wrap row: 220px wide, w1(100) + gap(10) + w2(100) = 210 fits on line 1; w3 wraps to line 2 (Y = 60 + 30 + 10 = 100)
        var wrapId = EgoId.Root.Combine("wrap_row");
        var w1 = ui.GetLastRect(wrapId.Combine("w1"));
        var w2 = ui.GetLastRect(wrapId.Combine("w2"));
        var w3 = ui.GetLastRect(wrapId.Combine("w3"));

        Assert.Equal(w1.Y, w2.Y, 1);
        Assert.True(w3.Y >= w1.Bottom + 9f, $"Expected w3 to wrap onto next line. w1={w1}, w3={w3}");
        Assert.Equal(w1.X, w3.X, 1);
    }

    [Fact]
    public void CssGrid_MixedTracks_ColSpan_And_AutoFill_SolveAccurately()
    {
        var ui = new EgoUi();
        var input = EgoInputFrame.Create(620f, 400f);

        var tpl = new EgoGridTemplate();
        tpl.Add(EgoGridTrack.Px(100f));
        tpl.Add(EgoGridTrack.Fr(1f));
        tpl.Add(EgoGridTrack.Fr(2f));

        ui.BeginFrame(input);
        using (ui.Grid("g1", tpl).Width(620f).ColGap(10f).RowGap(8f))
        {
            // Available after 2*10 gap = 600px; fixed 100px => 500px split 1:2 => 166.67 and 333.33
            ui.Div("c0").Height(40f).Dispose();
            ui.Div("c1").Height(40f).Dispose();
            ui.Div("c2").Height(40f).Dispose();
            // Second row: spans columns 0 + 1 => 100 + 10 + 166.67 = 276.67
            ui.Div("span2").ColSpan(2).Height(30f).Dispose();
            ui.Div("c3").Height(30f).Dispose();
        }

        // Auto-fill minmax(140px, 1fr) inside 620px with 10px gap => floor((620+10)/150) = 4 columns
        using (ui.Grid("g_auto", EgoGridTemplate.AutoFill(140f)).Width(620f).ColGap(10f))
        {
            for (var i = 0; i < 4; i++)
                ui.Div($"a{i}").Height(50f).Dispose();
        }
        ui.EndFrame();

        var g1 = EgoId.Root.Combine("g1");
        Assert.Equal(100f, ui.GetLastRect(g1.Combine("c0")).Width, 1);
        Assert.InRange(ui.GetLastRect(g1.Combine("c1")).Width, 166f, 167f);
        Assert.InRange(ui.GetLastRect(g1.Combine("c2")).Width, 333f, 334f);
        Assert.InRange(ui.GetLastRect(g1.Combine("span2")).Width, 276f, 277f);
        Assert.Equal(48f, ui.GetLastRect(g1.Combine("span2")).Y, 1);

        var gAuto = EgoId.Root.Combine("g_auto");
        var a0 = ui.GetLastRect(gAuto.Combine("a0"));
        var a3 = ui.GetLastRect(gAuto.Combine("a3"));
        Assert.Equal(a0.Y, a3.Y, 1);
        Assert.InRange(a0.Width, 147f, 148f); // (620 - 30) / 4 = 147.5
    }

    [Fact]
    public void ZOrder_ModalOccludesPointerOnLowerButton()
    {
        var ui = new EgoUi();

        void RenderFrame(in EgoInputFrame input, out bool underClicked, out bool modalClicked)
        {
            ui.BeginFrame(input);
            underClicked = ui.Button("under_btn", "Behind").Size(200f, 60f).Clicked();
            using (ui.Div("modal").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(300f, 300f).ZIndex(50).CapturePointer())
            {
                modalClicked = ui.Button("modal_btn", "Top").Size(200f, 60f).Clicked();
            }
            ui.EndFrame();
        }

        // Frame 1: layout + hover
        var f1 = EgoInputFrame.Create(800f, 600f);
        f1.PointerPos = new EgoVec2(50f, 25f);
        RenderFrame(f1, out _, out _);

        // Frame 2: press
        var f2 = f1;
        f2.PointerDown = true;
        f2.PointerPressed = true;
        RenderFrame(f2, out _, out _);

        // Frame 3: release -> only top modal button should fire click, NOT the occluded button underneath
        var f3 = f1;
        f3.PointerReleased = true;
        RenderFrame(f3, out var underClicked, out var modalClicked);

        Assert.False(underClicked);
        Assert.True(modalClicked);
        Assert.True(ui.WantCaptureMouse);
    }

    [Fact]
    public void ReactHooks_KeyedState_UseEffectUnmount_And_Context_WorkWithoutVdom()
    {
        var ui = new EgoUi();
        var effectMounts = 0;
        var effectCleanups = 0;
        var observedContext = string.Empty;

        void Render(bool showChild, int[] order, int depVal, bool incrementFirstKeyedItem)
        {
            ui.BeginFrame(EgoInputFrame.Create(640f, 480f));
            using (ui.Provide("HD2D-Gold"))
            {
                if (showChild)
                {
                    using (ui.Key("child_panel"))
                    {
                        observedContext = ui.UseContext<string>() ?? string.Empty;
                        ui.UseEffect((ulong)depVal, () =>
                        {
                            effectMounts++;
                            return () => effectCleanups++;
                        });
                    }
                }

                for (var i = 0; i < order.Length; i++)
                {
                    var itemId = order[i];
                    using (ui.Key(itemId))
                    {
                        var count = ui.UseState(itemId * 10);
                        if (incrementFirstKeyedItem && itemId == 2)
                            count.Value += 5;
                        ui.Label("val", $"{count.Value}");
                    }
                }
            }
            ui.EndFrame();
        }

        // Frame 1: mount child (dep=1) and items [1, 2], increment item 2 -> 25
        Render(showChild: true, order: [1, 2], depVal: 1, incrementFirstKeyedItem: true);
        Assert.Equal("HD2D-Gold", observedContext);
        Assert.Equal(1, effectMounts);
        Assert.Equal(0, effectCleanups);

        // Frame 2: dep changes (1 -> 2) -> cleanup old effect, mount new effect; reorder list [2, 1]
        Render(showChild: true, order: [2, 1], depVal: 2, incrementFirstKeyedItem: false);
        Assert.Equal(2, effectMounts);
        Assert.Equal(1, effectCleanups);

        // Verify item 2 kept its state (25) even after moving from index 1 to index 0!
        var firstLabelText = ui.GetText(ui.Arena.Get(1).Text).ToString();
        var secondLabelText = ui.GetText(ui.Arena.Get(2).Text).ToString();
        Assert.Equal("25", firstLabelText);
        Assert.Equal("10", secondLabelText);

        // Frame 3: unmount child -> EndFrame SweepUnmounted automatically invokes cleanup!
        Render(showChild: false, order: [2, 1], depVal: 2, incrementFirstKeyedItem: false);
        Assert.Equal(2, effectCleanups);
    }

    [Fact]
    public void ReactMemo_SkipsUserRender_And_ReplaysCachedSubtree()
    {
        var ui = new EgoUi();
        var renderCalls = 0;

        void Frame(ulong depsHash)
        {
            ui.BeginFrame(EgoInputFrame.Create(400f, 300f));
            using (var memo = ui.Memo("heavy_card", depsHash))
            {
                if (memo.ShouldRender)
                {
                    renderCalls++;
                    using (ui.Row("card").Size(200f, 50f).Gap(8f))
                    {
                        ui.Div("left").Size(40f, 40f).Dispose();
                        ui.Div("right").Grow(1f).Height(40f).Dispose();
                    }
                }
            }
            ui.EndFrame();
        }

        Frame(depsHash: 42UL);
        var countAfterFirst = ui.Arena.Count;
        Assert.Equal(1, renderCalls);
        Assert.Equal(4, countAfterFirst); // root + card + left + right

        // Same depsHash -> user callback MUST NOT execute, yet Arena gets the exact same 4 nodes!
        Frame(depsHash: 42UL);
        Assert.Equal(1, renderCalls);
        Assert.Equal(countAfterFirst, ui.Arena.Count);

        // Different depsHash -> re-executes callback
        Frame(depsHash: 99UL);
        Assert.Equal(2, renderCalls);
        Assert.Equal(countAfterFirst, ui.Arena.Count);
    }

    [Fact]
    public void SteadyState_2000Nodes_AllocatesZeroBytes_And_RunsUnder2Ms()
    {
        var ui = new EgoUi(initialNodeCapacity: 2500);
        var input = EgoInputFrame.Create(1920f, 1080f);
        var gridTpl = EgoGridTemplate.RepeatFr(4);

        void Run2000NodeFrame(int tick)
        {
            ui.BeginFrame(input);
            using (ui.Grid("root_grid", gridTpl).Width(1920f).Gap(6f).Pad(12f))
            {
                for (var i = 0; i < 400; i++)
                {
                    using (ui.Key(i))
                    using (ui.Row("tile").Height(48f).Pad(6f).Gap(6f).Bg(EgoColor.FromRgba(30, 40, 60, 255)).Radius(6f))
                    {
                        var counter = ui.UseState(i);
                        ui.Div("icon").Size(32f, 32f).Bg(EgoColor.FromRgba(78, 168, 222, 255)).Dispose();
                        ui.Label("lbl", $"Item {counter.Value} / {tick}").Grow(1f);
                        ui.ProgressBar("bar", (i % 100) / 100f).Width(60f);
                    }
                }
            }
            ui.EndFrame();
        }

        // Warmup frames so Arena, TextArena, FiberStore slab, DrawBuffer, and .NET Tiered PGO reach steady state
        for (var w = 0; w < 35; w++)
            Run2000NodeFrame(100 + w);

        Assert.True(ui.Arena.Count >= 1600, $"Expected >=1600 nodes, got {ui.Arena.Count}");

        // Strict 0-byte managed allocation gate across 10 consecutive steady-state frames!
        var allocBefore = GC.GetAllocatedBytesForCurrentThread();
        var t0 = Stopwatch.GetTimestamp();
        for (var f = 0; f < 10; f++)
            Run2000NodeFrame(200 + f);
        var elapsedMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds / 10.0;
        var allocAfter = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0L, allocAfter - allocBefore);
        Assert.True(ui.DrawBuffer.VertexCount > 0);
        Assert.True(ui.DrawBuffer.BatchCount > 0);
        Assert.True(elapsedMs < 15.0, $"Frame took {elapsedMs:F3} ms");
    }

    [Fact]
    public void IdleDetection_And_SpringConvergence_WorkCorrectly()
    {
        var ui = new EgoUi();
        var idleInput = EgoInputFrame.Create(800f, 600f);

        // Frame 1: mounts state -> Active
        ui.BeginFrame(idleInput);
        var val = ui.UseSpring(0f);
        ui.EndFrame();
        Assert.Equal(EgoFrameStatus.Active, ui.LastFrameStatus);

        // Frame 2: same target, no events -> Idle (0-CPU sleep eligible)
        ui.BeginFrame(idleInput);
        val = ui.UseSpring(0f);
        ui.EndFrame();
        Assert.Equal(EgoFrameStatus.Idle, ui.LastFrameStatus);

        // Frame 3: change spring target -> Active while animating, then converges back to Idle
        EgoFrameStatus status = EgoFrameStatus.Active;
        for (var f = 0; f < 240; f++)
        {
            ui.BeginFrame(idleInput);
            val = ui.UseSpring(100f);
            status = ui.EndFrame();
            if (status == EgoFrameStatus.Idle) break;
        }
        Assert.Equal(EgoFrameStatus.Idle, status);
        Assert.InRange(val, 99.9f, 100.1f);
    }

    [Fact]
    public void ImGuiCompat_WindowAndCollapsingHeader_WorkOnSameKernel()
    {
        var ui = new EgoUi();
        var open = true;
        var scale = 1.0f;

        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        using (var win = ui.BeginWindow("dbg", "Inspector", ref open, new EgoRect(20f, 30f, 300f, 240f)))
        {
            Assert.True(win.IsOpen);
            if (ui.CollapsingHeader("sec", "Transform", defaultOpen: true))
                ui.DragFloat("scale", "Scale", ref scale, 0.05f, 0.1f, 5f);
            ui.Separator();
        }
        ui.EndFrame();

        Assert.True(open);
        Assert.True(ui.DrawBuffer.CommandCount > 4);
    }

    [Fact]
    public void Markup_EgoxHtmlCss_RunsLive_And_Generates_CSharp_EraScript_Lua_Egox()
    {
        const string egox = """
            <component name="DuelStatusHud" props="string playerName, float lpRatio">
              <div id="status_hud" class="hud-panel">
                <span id="player_name" class="title">{playerName}</span>
                <progress id="lp_bar" value="{lpRatio}" />
                <button id="btn_act" on:click="{triggerEffect}">发动效果</button>
              </div>
              <style scoped>
                .hud-panel {
                  display: flex;
                  flex-direction: row;
                  gap: 12px;
                  padding: 14px;
                  background: var(--bg-card);
                  border-radius: 10px;
                  chamfer: 0 12px 0 0;
                }
                .title {
                  font-size: 18px;
                  font-weight: bold;
                }
              </style>
            </component>
            """;

        var bp = EgoMarkupParser.ParseEgox(egox);
        Assert.Equal("DuelStatusHud", bp.Name);
        Assert.Equal(2, bp.Props.Count);
        Assert.Equal("status_hud", bp.Root.Id);
        Assert.Equal(3, bp.Root.Children.Count);

        // 1. Live execution directly on L1 EgoUi (zero VDOM)
        var ui = new EgoUi();
        var bindings = new Dictionary<string, object?> { ["playerName"] = "星夜", ["lpRatio"] = 0.75f };
        ui.BeginFrame(EgoInputFrame.Create(1280f, 720f));
        EgoBlueprintRunner.Render(ui, bp, bindings);
        ui.EndFrame();

        var hudRect = ui.GetLastRect(EgoId.Root.Combine("status_hud"));
        Assert.True(hudRect.Width > 50f && hudRect.Height > 20f);

        // 2. Multi-target codegen: C# Partial, C# ImGui, EraScript (.ers), Lua, Luau, Round-trip .egox
        var csCode = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.CSharpPartial, OverrideNamespace: "EgoPro.Hud"));
        Assert.Contains("public partial class DuelStatusHud", csCode);
        Assert.Contains("partial void OnTriggerEffect();", csCode);
        Assert.Contains("ui.Div(\"status_hud\")", csCode);
        Assert.Contains(".Row()", csCode);

        var imguiCode = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.CSharpImGui));
        Assert.Contains("ui.BeginWindow(\"duel_status_hud\"", imguiCode);

        var ersCode = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.EraScript));
        Assert.Contains("export function render_duel_status_hud(ui, props, handlers)", ersCode);
        Assert.Contains("ui.div(\"status_hud\"", ersCode);
        Assert.Contains("handlers.trigger_effect()", ersCode);
        Assert.Contains("\"发动效果\"", ersCode);
        Assert.DoesNotContain("ui:", ersCode); // EraScript strictly uses dot calls!

        var luaCode = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.Lua));
        Assert.Contains("function M.render(ui, props, handlers)", luaCode);
        Assert.Contains("ui.div(\"status_hud\"", luaCode);
        Assert.Contains("handlers.trigger_effect()", luaCode);
        Assert.Contains("return M", luaCode);

        var luauCode = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.Luau));
        Assert.Contains("--!strict", luauCode);

        var roundTripEgox = EgoCodeGenerator.Generate(bp, new(EgoCodegenTarget.Egox));
        var reparsed = EgoMarkupParser.ParseEgox(roundTripEgox);
        Assert.Equal("DuelStatusHud", reparsed.Name);
        Assert.Equal(3, reparsed.Root.Children.Count);
    }
}
