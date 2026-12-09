using EgoGui.Core;
using EgoGui.Widgets;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoGuiVNextBatch1Tests
{
    [Fact]
    public void DrawBuffer_PushOpacityScope_MultipliesNestedAlphaAndSkipsZero()
    {
        var buf = new EgoDrawBuffer();
        buf.Reset(new EgoRect(0f, 0f, 1600f, 900f));

        using (buf.PushOpacityScope(0.5f))
        {
            buf.AddRect(new EgoDrawCmd
            {
                Kind = EgoDrawCmdKind.SdfRect,
                Rect = new EgoRect(10f, 10f, 100f, 40f),
                FillColor = EgoColor.FromRgba(200, 100, 50, 200),
                BorderColor = EgoColor.White,
                BorderWidth = 1f,
            });

            using (buf.PushOpacityScope(0.5f))
            {
                buf.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(20f, 20f, 80f, 30f),
                    FillColor = EgoColor.White,
                });
            }

            using (buf.PushOpacityScope(0f))
            {
                buf.AddRect(new EgoDrawCmd
                {
                    Kind = EgoDrawCmdKind.SdfRect,
                    Rect = new EgoRect(30f, 30f, 60f, 20f),
                    FillColor = EgoColor.White,
                });
            }
        }

        // Outer (alpha 0.5 -> 100, border 128), Inner (alpha 0.25 -> 64), Zero-opacity skipped completely!
        Assert.Equal(2, buf.CommandCount);
        Assert.InRange(buf.Commands[0].FillColor.A, 99, 101);
        Assert.InRange(buf.Commands[0].BorderColor.A, 127, 129);
        Assert.InRange(buf.Commands[1].FillColor.A, 63, 65);
        Assert.Equal(1f, buf.CurrentOpacity);
    }

    [Fact]
    public void Color_EnsureReadableOn_GuaranteesWcagAA_OnLightAndDarkSurfaces()
    {
        var lightPanel = EgoColor.FromRgba(255, 255, 255, 255);
        var darkPanel = EgoColor.FromRgba(10, 19, 36, 255);

        // Bright cyan & pale gold fail on white unless auto-adjusted
        var cyan = EgoColor.FromHex("#38E1FF");
        var gold = EgoColor.FromHex("#F5D06B");

        Assert.True(EgoColor.ContrastRatio(cyan.EnsureReadableOn(lightPanel, 4.5f), lightPanel) >= 4.5f);
        Assert.True(EgoColor.ContrastRatio(gold.EnsureReadableOn(lightPanel, 4.5f), lightPanel) >= 4.5f);

        // Already high-contrast colors stay untouched on dark surfaces
        Assert.Equal(cyan, cyan.EnsureReadableOn(darkPanel, 4.5f));
        Assert.Equal(gold, gold.EnsureReadableOn(darkPanel, 4.5f));
    }

    [Fact]
    public void DialogueTheme_SpeakerNameRest_AdaptsToLightAndDarkPanels()
    {
        var lightTheme = new EgoDialogueTheme(
            PanelTop: EgoColor.FromHex("#FFFFFF"),
            PanelBottom: EgoColor.FromHex("#F8FAFC"),
            PillBg: EgoColor.FromHex("#F1F5F9"),
            PillSelected: EgoColor.FromHex("#DBEAFE"),
            CanvasVoid: EgoColor.FromHex("#FFFFFF"),
            BorderDim: EgoColor.FromHex("#CBD5E1"),
            TextBright: EgoColor.FromHex("#0F172A"),
            TextBody: EgoColor.FromHex("#1E293B"),
            TextMuted: EgoColor.FromHex("#475569"),
            AccentCyan: EgoColor.FromHex("#0284C7"),
            AccentGold: EgoColor.FromHex("#B45309"),
            AccentRose: EgoColor.FromHex("#6D28D9"),
            AccentEmerald: EgoColor.FromHex("#047857"),
            BackdropScrim: EgoColor.FromRgba(15, 23, 42, 120));

        Assert.True(lightTheme.IsLightSurface);
        Assert.Equal(lightTheme.TextBright, lightTheme.SpeakerNameRest);
        Assert.True(EgoColor.ContrastRatio(lightTheme.SpeakerNameRest, lightTheme.PanelTop) >= 12f);
        Assert.True(EgoColor.ContrastRatio(lightTheme.ResolveReadableAccent("#38E1FF", lightTheme.AccentCyan), lightTheme.PanelTop) >= 4.5f);

        var darkTheme = lightTheme with { PanelTop = EgoColor.FromHex("#0A1324"), TextBright = EgoColor.FromHex("#F1F5F9") };
        Assert.False(darkTheme.IsLightSurface);
        Assert.Equal(EgoColor.White, darkTheme.SpeakerNameRest);
    }

    [Fact]
    public void InputFrame_Breakpoints_SafeViewport_AndNavEvents_WorkCorrectly()
    {
        Assert.Equal(EgoBreakpoint.Compact, EgoInputFrame.ResolveBreakpoint(900f, 412f));
        Assert.Equal(EgoBreakpoint.Compact, EgoInputFrame.ResolveBreakpoint(412f, 892f));
        Assert.Equal(EgoBreakpoint.Medium, EgoInputFrame.ResolveBreakpoint(1280f, 720f));
        Assert.Equal(EgoBreakpoint.Wide, EgoInputFrame.ResolveBreakpoint(1600f, 900f));
        Assert.Equal(EgoBreakpoint.Ultrawide, EgoInputFrame.ResolveBreakpoint(2560f, 1080f));

        var frame = EgoInputFrame.Create(1600f, 900f);
        frame.SafeArea = new EgoEdges(Top: 44f, Right: 24f, Bottom: 34f, Left: 24f);
        frame.NavDir = EgoNavDir.Right;

        Assert.Equal(new EgoRect(24f, 44f, 1552f, 822f), frame.SafeViewportRect);
        Assert.True(frame.HasInteractionEvent);
    }

    [Fact]
    public void ToastHost_TopPlacement_RespectsSafeAreaAndEdgeOffset()
    {
        var ui = new EgoUi();
        var queue = new EgoToastQueue();
        queue.Push("已切换主题：象牙晨曦", "纯白明亮 · 洁白背景与高对比度钴蓝", EgoStatusIntent.Info, 3f);

        var frame = EgoInputFrame.Create(1600f, 900f);
        frame.SafeArea = new EgoEdges(Top: 32f, Right: 16f, Bottom: 20f, Left: 16f);
        ui.BeginFrame(frame);
        EgoToastHost.Render(ui, queue, EgoPlacement.Top, width: 380f, zIndex: 1200, edgeOffset: 68f);
        ui.EndFrame();

        // Host sits centered horizontally and strictly below SafeArea.Top + edgeOffset (32 + 68 = 100)
        var hostRect = ui.Arena.Nodes[1].LayoutRect;
        Assert.InRange(hostRect.Y, 99f, 101f);
        Assert.InRange(hostRect.X, 608f, 612f);
    }
}
