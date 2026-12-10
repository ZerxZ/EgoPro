using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiVNextBatch4Tests
{
    private enum DemoOverlay : byte { None = 0, Shop = 1, Help = 2 }

    [Fact]
    public void DirtyFrameGate_SleepsOnIdleFrames_AndWakesOnInputOrActiveAnimations()
    {
        var gate = new EgoDirtyFrameGate();

        // First frame + 2 settle frames always render
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));

        // Subsequent completely idle frames MUST sleep (0 CPU layout + 0 GPU redraws!)
        for (int i = 0; i < 10; i++)
            Assert.False(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.Equal(10L, gate.SkippedIdleFrames);

        // External event (mouse move / click / resize / theme bump) wakes immediately + settles cleanly
        Assert.True(gate.ShouldRenderFrame(hasExternalEvent: true, false, false, EgoFrameStatus.Idle));
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.False(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));

        // Active EgoUi tween/fiber keeps rendering and allows 1 follow-up settle frame
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Active));
        Assert.True(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));
        Assert.False(gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle));

        // Warmup past .NET Tiered PGO 30-call promotion threshold, then verify 0 GC allocations over 500 idle checks
        for (int i = 0; i < 45; i++)
            gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++)
            gate.ShouldRenderFrame(false, false, false, EgoFrameStatus.Idle);
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
    }

    [Fact]
    public void ScreenStack_HasAnimating_TracksMidFadeAndSettledStates()
    {
        var stack = new EgoScreenStack<DemoOverlay>();
        Assert.False(stack.HasAnimating);

        stack.Push(DemoOverlay.Help);
        stack.Tick(0.016f, reducedMotion: false);
        Assert.True(stack.HasAnimating);

        // Under ReducedMotion, progress snaps instantly to 1 -> HasAnimating clears immediately!
        stack.Tick(0.016f, reducedMotion: true);
        Assert.False(stack.HasAnimating);

        stack.Pop();
        stack.Tick(0.016f, reducedMotion: false);
        Assert.True(stack.HasAnimating);

        stack.Tick(0.016f, reducedMotion: true);
        Assert.False(stack.HasAnimating);
        Assert.Equal(0, stack.TotalVisibleCount);
    }
}
