using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiVNextBatch2Tests
{
    private enum TestOverlay : byte
    {
        None = 0,
        Dossier = 1,
        SaveLoad = 2,
        Overworld = 3,
    }

    [Fact]
    public void ScreenStack_NestedPushPop_LayersZIndexAndRestoresFocus()
    {
        var stack = new EgoScreenStack<TestOverlay>(baseZIndex: 300, zStep: 10);
        var btnDossier = EgoId.Hash("btn_dossier");
        var btnSave = EgoId.Hash("btn_save");

        stack.Push(TestOverlay.Dossier, btnDossier);
        stack.Push(TestOverlay.SaveLoad, btnSave);

        Assert.Equal(2, stack.ActiveCount);
        Assert.True(stack.IsTop(TestOverlay.SaveLoad));
        Assert.True(stack.GetZIndex(TestOverlay.SaveLoad) > stack.GetZIndex(TestOverlay.Dossier));

        // Pop closes ONLY SaveLoad and hands back its ReturnFocusId while Dossier remains active!
        Assert.True(stack.Pop(out var restore1, snap: true));
        Assert.Equal(btnSave, restore1);
        Assert.True(stack.IsTop(TestOverlay.Dossier));
        Assert.False(stack.IsOpen(TestOverlay.SaveLoad));

        // Pop second time restores btnDossier and empties stack
        Assert.True(stack.Pop(out var restore2, snap: true));
        Assert.Equal(btnDossier, restore2);
        Assert.False(stack.HasAnyOpen);
    }

    [Fact]
    public void ScreenStack_ReducedMotion_SnapsProgressImmediately_AndSteadyStateIsZeroGc()
    {
        var stack = new EgoScreenStack<TestOverlay>();
        stack.Push(TestOverlay.Overworld);
        stack.Tick(0.016f, reducedMotion: true);
        Assert.Equal(1f, stack.GetProgress(TestOverlay.Overworld));

        stack.Pop();
        stack.Tick(0.016f, reducedMotion: true);
        Assert.Equal(0, stack.TotalVisibleCount);

        // Warmup past .NET Tiered PGO 30-call promotion threshold, then verify 0 heap allocations over 200 push/tick/pop cycles
        for (int i = 0; i < 45; i++)
        {
            stack.Push(TestOverlay.Dossier);
            stack.Tick(0.016f, reducedMotion: true);
            stack.Pop();
            stack.Tick(0.016f, reducedMotion: true);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            stack.Push(TestOverlay.Dossier);
            stack.Tick(0.016f, reducedMotion: true);
            stack.Pop();
            stack.Tick(0.016f, reducedMotion: true);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
    }

    [Fact]
    public void FocusNavigator_2DSpatialGrid_NavigatesGeometricallyAndActivatesButton()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        EgoId idA = default, idB = default, idC = default, idD = default;
        bool clickedD = false;

        void RenderGrid(EgoInputFrame frame)
        {
            clickedD = false;
            ui.BeginFrame(frame);
            using (ui.Column("root").Size(400f, 200f).Gap(12f).Pad(10f))
            {
                using (ui.Row("r1").Gap(12f))
                {
                    using (var a = ui.Div("btn_a").Size(120f, 44f).Interactive()) idA = a.Id;
                    using (var b = ui.Div("btn_b").Size(120f, 44f).Interactive()) idB = b.Id;
                }
                using (ui.Row("r2").Gap(12f))
                {
                    using (var c = ui.Div("btn_c").Size(120f, 44f).Interactive()) idC = c.Id;
                    using (var d = ui.Div("btn_d").Size(120f, 44f).Interactive())
                    {
                        idD = d.Id;
                        clickedD = d.Clicked();
                    }
                }
            }
            ui.EndFrame();
            nav.Update(ui);
        }

        // Frame 1: Tab picks btn_a
        var f1 = EgoInputFrame.Create(800f, 600f);
        f1.PressedKey = EgoKey.Tab;
        RenderGrid(f1);
        Assert.Equal(idA, nav.FocusedId);
        Assert.True(ui.FocusRingVisible);

        // Frame 2: Down jumps spatially from btn_a directly to btn_c (skipping btn_b!)
        var f2 = EgoInputFrame.Create(800f, 600f);
        f2.NavDir = EgoNavDir.Down;
        RenderGrid(f2);
        Assert.Equal(idC, nav.FocusedId);

        // Frame 3: Right jumps spatially from btn_c to btn_d
        var f3 = EgoInputFrame.Create(800f, 600f);
        f3.NavDir = EgoNavDir.Right;
        RenderGrid(f3);
        Assert.Equal(idD, nav.FocusedId);

        // Frame 4: NavAccept queues activation of btn_d
        var f4 = EgoInputFrame.Create(800f, 600f);
        f4.NavAccept = true;
        RenderGrid(f4);
        Assert.Equal(idD, nav.ActivatedId);

        // Frame 5: btn_d.Clicked() fires cleanly on the next frame!
        RenderGrid(EgoInputFrame.Create(800f, 600f));
        Assert.True(clickedD);
    }

    [Fact]
    public void FocusNavigator_TrapsFocusInsideModal_AndRestoresOriginFocusOnClose()
    {
        var ui = new EgoUi();
        var nav = new EgoFocusNavigator();
        EgoId bg1 = default, bg2 = default, modalCancel = default, modalOk = default;

        void RenderScene(EgoInputFrame frame, bool modalOpen)
        {
            ui.BeginFrame(frame);
            using (ui.Row("bg_bar").Size(400f, 60f).Gap(12f))
            {
                using (var b1 = ui.Div("bg_1").Size(120f, 44f).Interactive()) bg1 = b1.Id;
                using (var b2 = ui.Div("bg_2").Size(120f, 44f).Interactive()) bg2 = b2.Id;
            }

            if (modalOpen)
            {
                // Intentionally leave child buttons at default ZIndex=0 inside a ZIndex=100 fixed modal
                // to verify inherited stacking-context focus trapping (matches MainLobbyViews / CyberPrimitives)!
                using (ui.Div("modal_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(800f, 600f).ZIndex(100).CapturePointer())
                {
                    using (ui.Row("modal_btns").Position(EgoPosition.Absolute).Inset(200f, 200f).Gap(16f))
                    {
                        using (var c = ui.Div("m_cancel").Size(120f, 44f).Interactive()) modalCancel = c.Id;
                        using (var o = ui.Div("m_ok").Size(120f, 44f).Interactive()) modalOk = o.Id;
                    }
                }
            }

            ui.EndFrame();
            nav.Update(ui);
        }

        // Focus bg_2 before opening modal
        var f1 = EgoInputFrame.Create(800f, 600f); f1.PressedKey = EgoKey.Tab;
        RenderScene(f1, modalOpen: false);
        var f2 = EgoInputFrame.Create(800f, 600f); f2.PressedKey = EgoKey.Tab;
        RenderScene(f2, modalOpen: false);
        Assert.Equal(bg2, nav.FocusedId);

        // Open modal -> focus automatically enters modal trap (m_cancel)
        RenderScene(EgoInputFrame.Create(800f, 600f), modalOpen: true);
        Assert.Equal(modalCancel, nav.FocusedId);
        Assert.Equal(100, nav.ActiveModalTrapZ);

        // Tab twice stays trapped inside [m_cancel, m_ok] and NEVER escapes to bg_1/bg_2!
        var fTab = EgoInputFrame.Create(800f, 600f); fTab.PressedKey = EgoKey.Tab;
        RenderScene(fTab, modalOpen: true);
        Assert.Equal(modalOk, nav.FocusedId);
        RenderScene(fTab, modalOpen: true);
        Assert.Equal(modalCancel, nav.FocusedId);

        // Close modal -> focus automatically restores to exact origin control bg_2!
        RenderScene(EgoInputFrame.Create(800f, 600f), modalOpen: false);
        Assert.Equal(bg2, nav.FocusedId);
        Assert.Equal(0, nav.ActiveModalTrapZ);
    }
}
