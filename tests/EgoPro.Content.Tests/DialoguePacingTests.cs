using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void ChorusHasOnePortraitAndEveryParticipantEvenWithADisplayName()
    {
        var files = Sample();
        const string path = "scripts/scenes/intro.erk";
        files[path] = """
            @EVENT("intro")
            @KOJO welcome
                @CALL greet
            @KOJO greet
                hayate,shiori.smile:
                    欢迎！ [AS: 两人, LOG: false]
                    期待下次见面！
            """;
        var lines = PackReader.Load(files).Scenes["intro"];
        Assert.Equal("hayate", lines[0].SpeakerId);
        Assert.Equal(["hayate", "shiori"], lines[0].SpeakerIds);
        Assert.Equal("两人", lines[0].Speaker);
        Assert.False(lines[0].IncludeInBacklog);
        Assert.Equal("林飒、白栞", lines[1].Speaker);
        files[path] = files[path].Replace("shiori", "missing");
        Assert.Contains("missing", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("hayate,shiori: 抽牌！")]
    [InlineData("hayate: 抽牌！ [AS: 对手]")]
    public void DuelQuipsKeepTheirOwnIdentity(string line)
    {
        var files = Sample();
        files["scripts/duel/01_hayate.erk"] = "@EVENT(\"draw\")\n@KOJO draw\n    " + line;
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
    }

    [Fact]
    public void SpeakerCuesStayWithinTheirOriginalSceneLine()
    {
        var files = Sample();
        files["scripts/scenes/intro.erk"] = """
            @EVENT("intro")
            @KOJO welcome
                hayate.smile:
                    {name}，等等[-]别走。[WAIT 0.3]给你。[>] [ID: intro.ticket, SPEED: 1.5]
                    先看这里。[PAUSE]还有这边。[clear]再[WAIT 0]见。
                    字面量 \[>\]
            """;
        var lines = PackReader.Load(files).Scenes["intro"];
        Assert.Equal(3, lines.Length);
        Assert.Equal("{name}，等等别走。给你。", lines[0].Text);
        Assert.Equal(1.5, lines[0].Speed);
        Assert.Equal([new StoryBeat("{name}，等等"), new StoryBeat("别走。", 0.3), new StoryBeat("给你。", 0)],
            lines[0].Beats);
        Assert.Equal([new StoryBeat("先看这里。"), new StoryBeat("再见。", Clear: true)], lines[1].Beats);
        Assert.Equal("字面量 [>]", lines[2].Text);
        Assert.Null(Assert.Single(lines[2].Beats).DelaySeconds);
    }

    [Fact]
    public void DuelQuipsContainOnlyVisibleText()
    {
        var files = Sample();
        const string path = "scripts/duel/01_hayate.erk";
        files[path] = """
            @EVENT("draw")
            @KOJO draw
                hayate: 我的[-]回合！[>] [ID: draw]
            """;
        Assert.Equal(["我的回合！"], PackReader.Load(files).DuelLines["hayate"].Draw);
    }
}
