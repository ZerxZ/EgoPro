using EgoGui.Core;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class TouchScrollTests
{
    [Fact]
    public void TakingOverATapForScrollCancelsThePressedButton()
    {
        var ui = new EgoUi();
        var input = EgoInputFrame.Create(800, 600);
        input.PointerPos = new(50, 30);
        bool Frame()
        {
            ui.BeginFrame(input);
            bool clicked = ui.Button("card", "A").Size(160, 80).Clicked();
            ui.EndFrame();
            return clicked;
        }

        Frame();
        input.PointerDown = input.PointerPressed = true;
        Assert.False(Frame());
        Assert.True(ui.ActiveId.IsValid);
        input.PointerDown = input.PointerPressed = false;
        input.ScrollDelta = new(0, -1);
        Assert.False(Frame());
        Assert.False(ui.ActiveId.IsValid);
        input.ScrollDelta = default;
        input.PointerReleased = true;
        Assert.False(Frame());
    }

    [Fact]
    public void SameFrameMotionKeepsExactDistanceAndUsesOriginalViewport()
    {
        var scroll = new EgoTouchScroll();
        scroll.Begin(new(100, 240), 0);
        scroll.Move(new(100, 210), 16);
        scroll.Move(new(200, 150), 16);
        scroll.Move(new(310, 110), 16);
        Assert.True(scroll.Dragging);
        Assert.Equal(new EgoVec2(100, 240), scroll.Origin);
        Assert.Equal(new EgoVec2(210, -130), scroll.Consume(1f / 60, false));
        Assert.Equal(default, scroll.Consume(1f / 60, false));
        scroll.End(120);
        Assert.False(scroll.Active);
        Assert.Equal(default, scroll.Consume(1f / 60, false));
    }

    [Fact]
    public void ReleaseEndsDragWithoutAnExtraJumpAndNewTouchStopsGlide()
    {
        var scroll = new EgoTouchScroll();
        scroll.Begin(new(20, 200), 20);
        scroll.Move(new(20, 100), 40);
        scroll.End(45);
        Assert.Equal(-100f, scroll.Consume(1f / 60, false).Y);
        Assert.True(scroll.Consume(1f / 60, false).Y < 0f);
        scroll.Begin(new(34, 120), 90);
        Assert.False(scroll.Active);
        scroll.Move(new(34, 40), 120);
        scroll.Cancel();
        Assert.Equal(default, scroll.Consume(1f / 60, false));
    }

    [Fact]
    public void GlideDistanceIsFrameRateIndependentAndReducedMotionSlowsIt()
    {
        static float Travel(int fps, bool reduced)
        {
            var scroll = new EgoTouchScroll();
            scroll.Begin(default, 0);
            scroll.Move(new(0, 40), 20);
            scroll.Consume(0.02f, reduced);
            scroll.End(25);
            float total = 0f;
            for (int i = 0; i < fps * 2; i++)
                total += scroll.Consume(1f / fps, reduced).Y;
            Assert.False(scroll.Active);
            return total;
        }

        float desktop = Travel(60, false);
        Assert.InRange(MathF.Abs(Travel(30, false) - desktop), 0f, 0.2f);
        Assert.InRange(MathF.Abs(Travel(120, false) - desktop), 0f, 0.2f);
        Assert.InRange(Travel(60, true), 1f, desktop - 1f);
    }
}
