using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void ScenesShareOnlyPureLibrariesInsideTheFragmentDirectory()
    {
        var files = Sample();
        const string library = "scripts/fragments/letter.erk";
        Assert.Contains("从六点", PackReader.Load(files).Scenes["intro"][3].Text);
        var original = files[library];
        files[library] = original + "\n@EVENT(\"intro\")\n@KOJO other\n    hayate: 意外事件";
        Assert.Contains(library, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files.Remove(library);
        files["scripts/private/letter.erk"] = original;
        const string scene = "scripts/scenes/intro.erk";
        files[scene] = files[scene].Replace("../fragments/", "../private/");
        Assert.Contains(scene, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void StoryVoicesUseTheOriginalSceneAndLocaleBeforeFallingBack()
    {
        var files = Sample();
        const string path = "scripts/scenes/intro.erk";
        files[path] = """
            @ALIAS 引路人 = hayate
            @EVENT("intro")
            @KOJO opening
                @CALL greet(number: 3)
            @KOJO greet(number: int)
                引路人:
                    {number} 号桌。 [ID: desk, VOICE: desk.start]
                    请坐。 [ID: desk.sit]
                    等等。
            """;
        var lines = PackReader.Load(files).Scenes["intro"];
        Assert.Equal("3 号桌。", lines[0].Text);
        Assert.Equal(new StoryVoice(path, "desk.start"), lines[0].Voice);
        Assert.Equal("desk.sit", lines[1].Voice?.Key);
        Assert.Null(lines[2].Voice);
        string? Find(string locale, string resource) => StoryVoices.Find("intro", lines[0].Voice, locale, file => file == resource);
        foreach (var folder in new[] { "ja-jp/", "ja/", "zh/", "" })
        {
            string resource = $"audio/voices/{folder}intro/desk.start.ogg";
            Assert.Equal(resource, Find("ja_JP", resource));
        }
        Assert.Null(Find("fr", "audio/voices/en/intro/desk.start.ogg"));
        Assert.Null(StoryVoices.Find("../bad", lines[0].Voice, "en", _ => true));
        Assert.Null(StoryVoices.Find("intro", new(path, "../bad"), "en", _ => true));
        Assert.Null(StoryVoices.Find("intro", lines[0].Voice, "../../bad", file => file.Contains("..")));
    }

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
    public void TwoCharactersCanTradePositionsInOneBeatAndStaticChecksSeeHiddenAssets()
    {
        const string path = "scripts/scenes/intro.erk";
        var files = Sample();
        files[path] = """
            @EVENT("intro")
            @KOJO opening
                @SHOW hayate smile left
                @SHOW shiori normal right
                hayate: [@MOVE hayate right 0.4 & @MOVE shiori left & @CAMERA right 1.2]换个位置。
                @IF false
                    @SCENE hidden_room
                @HIDE shiori
                hayate: 再见。
                @HIDE_ALL
                hayate: 幕落。
            """;
        var pack = PackReader.Load(files);
        Assert.Contains(new StoryBackdrop("hidden_room", path, 7), pack.Backdrops);
        var lines = pack.Scenes["intro"];
        var group = lines[0].Beats.Single().Directions.Last();
        Assert.Equal(new StoryCamera("right", 1.2, 0.35), group.Camera);
        Assert.Contains(new StoryActor("hayate", "smile", "right", 0.4), group.Cast!);
        Assert.Contains(new StoryActor("shiori", "normal", "left", 0.3), group.Cast!);
        Assert.Equal(0, Assert.Single(lines[1].Beats.Single().Directions.Single().Cast!).Seconds);
        Assert.Empty(lines[2].Beats.Single().Directions.Single().Cast!);
        files[path] = files[path].Replace("@SCENE hidden_room", "@MOVE hayate nowhere");
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(path + ":7", error.Message);
        Assert.Contains("nowhere", error.Message);
    }

    [Theory]
    [InlineData("@SHOW hayate normal left\n    @SHOW shiori smile left")]
    [InlineData("@MOVE hayate right")]
    [InlineData("@CAMERA center 2.01")]
    [InlineData("@SHOW absent")]
    [InlineData("@CAMERA unknown 1.1")]
    public void InvalidBlockingFailsAtPackLoad(string direction)
    {
        const string path = "scripts/scenes/intro.erk";
        var files = Sample();
        files[path] = "@EVENT(\"intro\")\n@KOJO start\n    " + direction + "\n    hayate: 先到。";
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void DirectionsUseTheNextSpeakerAndPreserveParallelGroups()
    {
        var files = Sample();
        const string path = "scripts/scenes/intro.erk";
        var intro = PackReader.Load(files).Scenes["intro"][0];
        Assert.Equal(new StoryScene("harbor", "fade", 0.35), Assert.Single(intro.Beats[0].Directions).Scene);
        Assert.Equal(new StoryMotion("nod", 0.3), Assert.Single(intro.Beats[1].Directions).Motion);
        const string header = "@EVENT(\"intro\")\n@KOJO start\n    ";
        files[path] = header + "@ANIMATE hayate shake\n    hayate: [@SCENE shop & @ANIMATE hayate nod]到了。";
        var groups = PackReader.Load(files).Scenes["intro"][0].Beats.Single().Directions;
        Assert.Equal(2, groups.Length);
        Assert.Equal("shake", groups[0].Motion!.Preset);
        Assert.Equal("shop", groups[1].Scene!.Background);
        Assert.Equal("nod", groups[1].Motion!.Preset);
        foreach (string invalid in new[] { "hayate: 好。\n    @SCENE harbor", "hayate: [@SCENE ../shop]好。",
                     "hayate: [@ANIMATE shiori nod]好。", "hayate: [@ANIMATE hayate warp]好。",
                     "hayate: [@SCENE shop swirl]好。", "hayate: [@ANIMATE hayate nod 31]好。" })
        {
            files[path] = header + invalid;
            Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
    }

    [Fact]
    public void InlineVoiceFollowsThePauseAndStaysInsideItsScene()
    {
        const string path = "scripts/scenes/intro.erk";
        var files = Sample();
        var original = PackReader.Load(files).Scenes["intro"];
        Assert.Equal(4, original.Length);
        Assert.Equal("hayate", original[0].SpeakerId);
        Assert.Null(original[0].Beats[0].Voice);
        Assert.Equal(new StoryVoice(path, "intro.wind"), original[0].Beats[1].Voice);
        Assert.DoesNotContain("[@", original[0].Text);
        files[path] = """
            @EVENT("intro")
            @KOJO opening
                @JUMP #greet
                hayate: 跳过。
                @LABEL greet
                @CALL greet
            @FRAGMENT greet
                hayate: 先听。[-][@VOICE bell]风铃响了。[@STOP_VOICE & @CLEAR]欢迎。
            """;
        var line = Assert.Single(PackReader.Load(files).Scenes["intro"]);
        Assert.Equal("先听。风铃响了。欢迎。", line.Text);
        Assert.Equal(3, line.Beats.Length);
        Assert.Null(line.Beats[0].DelaySeconds);
        Assert.Equal(new StoryVoice(path, "bell"), line.Beats[1].Voice);
        Assert.Equal(0, line.Beats[1].DelaySeconds);
        Assert.True(line.Beats[2].StopVoice);
        Assert.True(line.Beats[2].Clear);
        files[path] = files[path].Replace("[@VOICE bell]", "[@SHOW hayate]");
        var actor = Assert.Single(PackReader.Load(files).Scenes["intro"][0].Beats[1].Directions).Cast!.Single();
        Assert.Equal("hayate", actor.Id);
        Assert.Equal("center", actor.Position);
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
