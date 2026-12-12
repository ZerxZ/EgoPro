using EgoGui.Core;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoDisplayFaceTests
{
    private sealed class DistinctFaces : IEgoTextMeasurer
    {
        public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth) =>
            new(text.Length * (bold ? 16 : 14), 30);

        public EgoVec2 MeasureStyledText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth, EgoFontRole role) =>
            role == EgoFontRole.Numeric ? new(text.Length * 10, 28) : new(text.Length * 13, 34);
    }

    [Fact]
    public void SameBoldText_UsesSeparateDisplayMetricsAndDrawFlags()
    {
        var ui = new EgoUi(new DistinctFaces());
        ui.BeginFrame(EgoInputFrame.Create(320, 180));
        using (ui.Row("modes").Size(320, 80).Align(EgoAlign.Start))
        {
            ui.Label("normal", "BO3").FontSize(22).Bold().Ellipsis();
            ui.Label("display", "BO3").FontSize(22).DisplayFace().Ellipsis();
            ui.Label("next", "BO3").FontSize(22).Bold().Ellipsis();
        }
        ui.EndFrame();

        var commands = ui.DrawBuffer.Commands.ToArray().Where(cmd => cmd.Kind == EgoDrawCmdKind.Text);
        Assert.Collection(commands,
            cmd => CheckLabel(cmd, false, 48, 30),
            cmd => CheckLabel(cmd, true, 39, 34),
            cmd => CheckLabel(cmd, false, 48, 30));

        void CheckLabel(EgoDrawCmd cmd, bool display, float width, float height)
        {
            Assert.Equal("BO3", ui.GetText(cmd.Text).ToString());
            Assert.True(cmd.Bold);
            Assert.Equal(display, cmd.FontRole == EgoFontRole.Display);
            Assert.Equal(width, cmd.Rect.Width);
            // 单行省略也应使用标题自身的行高，不能截成正文的 30 px。
            Assert.Equal(height, cmd.Rect.Height);
        }
    }

    [Fact]
    public void NumericStyle_UsesIndependentMetricsAndCanSwitchBackToDisplayFace()
    {
        var ui = new EgoUi(new DistinctFaces());
        ui.BeginFrame(EgoInputFrame.Create(320, 180));
        using (ui.Row("stats").Size(320, 80).Align(EgoAlign.Start))
        {
            ui.Label("atk", "1500").DisplayFace().Typeface(EgoFontRole.Numeric).Ellipsis(1);
            ui.Label("title", "1500").Typeface(EgoFontRole.Numeric).DisplayFace().Ellipsis(1);
        }
        ui.EndFrame();
        var runs = ui.DrawBuffer.Commands.ToArray().Where(cmd => cmd.Kind == EgoDrawCmdKind.Text).ToArray();
        Assert.Equal(EgoFontRole.Numeric, runs[0].FontRole);
        Assert.Equal(EgoFontRole.Display, runs[1].FontRole);
        Assert.Equal(40f, runs[0].Rect.Width);
        Assert.Equal(28f, runs[0].Rect.Height);
        Assert.Equal(52f, runs[1].Rect.Width);
    }

    private sealed class LegacyMeasurer : IEgoTextMeasurer
    {
        public EgoVec2 MeasureText(ReadOnlySpan<char> text, float fontSize, bool bold, float maxWidth) =>
            new(Math.Min(maxWidth, text.Length * fontSize), bold ? fontSize + 4 : fontSize);
    }

    [Fact]
    public void LegacyMeasurer_DisplayDefaultsToBoldAndPreservesWidthLimit()
    {
        IEgoTextMeasurer measurer = new LegacyMeasurer();
        var size = measurer.MeasureStyledText("BO3", 22, true, 40, EgoFontRole.Display);
        Assert.Equal(40f, size.X);
        Assert.Equal(26f, size.Y);
        Assert.Equal(66f, measurer.MeasureStyledText("BO3", 22, true, float.PositiveInfinity, EgoFontRole.Display).X);
    }
}
