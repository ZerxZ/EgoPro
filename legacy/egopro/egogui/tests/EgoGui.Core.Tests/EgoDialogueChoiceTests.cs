using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoDialogueChoiceTests
{
    private static EgoDialogueState Menu(int count, int locked = -1)
    {
        var state = new EgoDialogueState();
        state.SetLine(EgoDialogueParser.ParseLine("去哪里？", id: "route", character: "决斗者",
            responses: Enumerable.Range(0, count).Select(i => new EgoDialogueResponse
            {
                Id = i.ToString(), Text = $"路线 {i}", IsAllowed = i != locked, Tags = ["show_if=true"]
            }).ToArray()), instant: true);
        return state;
    }

    [Fact]
    public void PointerMustStartAndEndOnSameEnabledChoiceAndNeverCarryAcrossPrompts()
    {
        var ui = new EgoUi();
        var state = Menu(3, locked: 1);
        var area = new EgoRect(0, 0, 800, 280);
        EgoDialogueResponse? Tap(float y, bool down)
        {
            ui.BeginFrame(new EgoInputFrame
            {
                ViewportSize = area.Size, PointerPos = new(400, y), Modality = EgoInputModality.Touch,
                PointerPressed = down, PointerReleased = !down, PointerDown = down
            });
            return EgoDialogueResponsesMenu.Render(ui, state, area);
        }
        Assert.Null(Tap(64, false));
        Assert.Null(Tap(140, true));
        Assert.Null(Tap(140, false));
        Assert.Null(Tap(64, true));
        Assert.Null(Tap(216, false));
        Assert.Null(Tap(64, true));
        state.SetLine(Menu(3).CurrentLine, instant: true);
        Assert.Null(Tap(64, false));
        Assert.Null(Tap(216, true));
        Assert.Equal("2", Tap(216, false)?.Id);
        Assert.True(ui.PointerReleaseConsumedThisFrame);
    }

    [Fact]
    public void ScrollInertiaTurnsOnePageThenResizeKeepsFocusedChoiceVisible()
    {
        var ui = new EgoUi();
        var state = Menu(24);
        var input = EgoInputFrame.Create(1600, 900);
        input.PointerPos = new(100, 100);
        input.Modality = EgoInputModality.Touch;
        input.ScrollDelta = new(0, -3);
        var area = new EgoRect(0, 0, 760, 280);
        for (int i = 0; i < 32; i++)
        {
            ui.BeginFrame(input);
            Assert.Null(EgoDialogueResponsesMenu.Render(ui, state, area));
            Assert.Equal(3, state.FocusedResponseIndex);
        }
        input.ScrollDelta = new(0, 0);
        input.NavPageDelta = 1;
        ui.BeginFrame(input);
        EgoDialogueResponsesMenu.Render(ui, state, area);
        Assert.Equal(6, state.FocusedResponseIndex);
        input.NavPageDelta = 0;
        area = new(0, 0, 400, 180);
        ui.BeginFrame(input);
        ui.DrawBuffer.Reset(area);
        EgoDialogueResponsesMenu.Render(ui, state, area);
        Assert.Contains(ui.DrawBuffer.Commands.ToArray(), c => c.Kind == EgoDrawCmdKind.Text && ui.GetText(c.Text).SequenceEqual("路线 6"));
        input.NavAccept = true;
        ui.BeginFrame(input);
        Assert.Equal("6", EgoDialogueResponsesMenu.Render(ui, state, area)?.Id);
    }

    [Fact]
    public void ShortLandscapeGridUsesTheSameCellsForDpadAndTouchAndStacksWhenRotated()
    {
        var ui = new EgoUi();
        var state = Menu(4);
        var area = new EgoRect(0, 0, 1600, 560);
        var input = EgoInputFrame.Create(1600, 900);
        EgoDialogueResponse? Frame()
        {
            ui.BeginFrame(input);
            ui.DrawBuffer.Reset(area);
            return EgoDialogueResponsesMenu.Render(ui, state, area, alignBottom: true);
        }
        EgoRect Bounds(string text) => Assert.Single(ui.DrawBuffer.Commands.ToArray(),
            c => c.Kind == EgoDrawCmdKind.Text && ui.GetText(c.Text).SequenceEqual(text)).Rect;
        input.NavDir = EgoNavDir.Right;
        Frame();
        Assert.Equal(1, state.FocusedResponseIndex);
        Assert.Equal(Bounds("路线 0").Y, Bounds("路线 1").Y);
        Assert.True(Bounds("路线 0").Right < Bounds("路线 1").X);
        input.NavDir = EgoNavDir.Down;
        Frame();
        Assert.Equal(3, state.FocusedResponseIndex);
        input.NavDir = EgoNavDir.None;
        input.PointerPos = Bounds("路线 2").Center;
        input.PointerPressed = input.PointerDown = true;
        Assert.Null(Frame());
        input.PointerPressed = input.PointerDown = false;
        input.PointerReleased = true;
        Assert.Equal("2", Frame()?.Id);
        input = EgoInputFrame.Create(1600, 3000);
        area = new(0, 0, 1600, 2300);
        Frame();
        Assert.True(Bounds("路线 0").Bottom < Bounds("路线 1").Y);
        Assert.Equal(2, state.FocusedResponseIndex);
    }

    [Fact]
    public void PortraitBacklogReservesHeaderSpaceAndKeepsLargeBodyReadable()
    {
        var state = new EgoDialogueState();
        const string text = "昨天靠窗的桌子还有空，下次也一起去吧。";
        state.SetLine(EgoDialogueParser.ParseLine(text, id: "yesterday", character: "白栞"), instant: true);
        state.BacklogOpen = true;
        var ui = new EgoUi(new ScaledText(2));
        var input = EgoInputFrame.Create(1600, 3000);
        input.SafeArea = new(84, 36, 120, 42);
        ui.BeginFrame(input);
        EgoDialogueBacklogView.Render(ui, state, new(0, 0, 1600, 3000));
        var commands = ui.DrawBuffer.Commands.ToArray().Where(c => c.Kind == EgoDrawCmdKind.Text).ToList();
        EgoDrawCmd Find(string value) => Assert.Single(commands, c => ui.GetText(c.Text).SequenceEqual(value));
        var close = Find("关闭");
        var category = Find("全部记录");
        var message = Find(text);
        Assert.True(close.Rect.Bottom < category.Rect.Y && category.Rect.Bottom < message.Rect.Y);
        Assert.True(Find("栞").Rect.Bottom < message.Rect.Y);
        Assert.True(message.FontSize >= 35 && close.Rect.Height >= 120);
        Assert.True(input.SafeViewportRect.Contains(close.Rect.Right, close.Rect.Bottom));
        Assert.True(input.SafeViewportRect.Contains(message.Rect.Right, message.Rect.Bottom));
        input.PointerPos = close.Rect.Center;
        input.PointerReleased = true;
        ui.BeginFrame(input);
        EgoDialogueBacklogView.Render(ui, state, new(0, 0, 1600, 3000));
        Assert.False(state.BacklogOpen);
    }

    [Fact]
    public void FirstAllowedBeyondLockedFirstPageIsReachableOnOpen()
    {
        var state = Menu(3, locked: 0);
        var ui = new EgoUi();
        ui.BeginFrame(new EgoInputFrame { ViewportSize = new(800, 500), NavAccept = true });
        Assert.Equal("1", EgoDialogueResponsesMenu.Render(ui, state, new(0, 0, 440, 130))?.Id);
    }

    [Theory]
    [InlineData(1600, 900, 1)]
    [InlineData(2100, 900, 2)]
    [InlineData(1600, 3000, 2)]
    public void LongChoiceAndLockReasonWrapIndependentlyInsideSafeArea(int width, int height, int fontScale)
    {
        const string caption = "去商业步行街的咖啡馆找白栞，把刚才没能打完的双人试牌从头再来一次";
        const string reason = "周五傍晚六点以后才会开放靠窗桌的预约";
        var state = new EgoDialogueState();
        state.SetLine(EgoDialogueParser.ParseLine("去哪里？", id: "route", character: "决斗者", responses:
        [
            new() { Id = "locked", Text = caption, ConditionAsText = reason, IsAllowed = false, Tags = ["show_if=true"] },
            new() { Id = "leave", Text = "先回店里", IsAllowed = true }
        ]), instant: true);
        var ui = new EgoUi(new ScaledText(fontScale));
        var input = EgoInputFrame.Create(width, height);
        input.SafeArea = new(35, 40, 55, 60);
        ui.BeginFrame(input);
        EgoDialogueResponsesMenu.Render(ui, state, new(0, 0, width, height), alignBottom: true);
        var text = ui.DrawBuffer.Commands.ToArray().Where(c => c.Kind == EgoDrawCmdKind.Text).ToList();
        EgoDrawCmd Find(string value) => Assert.Single(text, c => ui.GetText(c.Text).SequenceEqual(value));
        var title = Find(caption);
        var why = Find(reason);
        var next = Find("先回店里");
        Assert.True(title.Rect.Bottom <= why.Rect.Y + 0.1f && why.Rect.Bottom < next.Rect.Y);
        Assert.True(title.Rect.Height >= ui.MeasureText(caption, title.FontSize, true, title.Rect.Width).Y - 0.1f);
        Assert.True(why.Rect.Height >= ui.MeasureText(reason, why.FontSize, false, why.Rect.Width).Y - 0.1f);
        if (height > width) Assert.True(next.FontSize >= 48);
        foreach (var command in text)
        {
            Assert.True(input.SafeViewportRect.Contains(command.Rect.Position));
            Assert.True(input.SafeViewportRect.Contains(command.Rect.Right, command.Rect.Bottom));
        }
    }

    private sealed class ScaledText(int scale) : IEgoTextMeasurer
    {
        public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth) =>
            DefaultTextMeasurer.Instance.MeasureText(text, fontSize * scale, bold, maxWidth);
    }
}
