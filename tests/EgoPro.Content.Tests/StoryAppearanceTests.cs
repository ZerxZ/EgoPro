using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void PortraitFallbackStaysInTheOutfitAndOnlyUsesLocalKeys()
    {
        var images = new HashSet<string>
        {
            "art/actors/mei/default/smile.png",
            "art/actors/mei/apron/normal.png",
            "art/actors/mei/apron/angry.png"
        };
        string Find(string look, string face) => StoryPortraits.Resolve("mei", look, face, images.Contains);
        Assert.Equal("art/actors/mei/apron/angry.png", Find("apron", "angry"));
        Assert.Equal("art/actors/mei/apron/normal.png", Find("apron", "smile"));
        Assert.Equal("art/actors/mei/default/smile.png", Find("default", "smile"));
        Assert.Equal("art/scenes/mei.png", Find("default", "normal"));
        Assert.Throws<InvalidDataException>(() => Find("missing", "smile"));
        Assert.Throws<InvalidDataException>(() => Find("../default", "smile"));
        Assert.Throws<InvalidDataException>(() => Find("apron", "evil/path"));
        Assert.Throws<InvalidDataException>(() => StoryPortraits.Resolve("..", "default", "smile", _ => true));
    }

    [Fact]
    public void StageArtPrefersTheRequestedExpressionThenLanguageWithinTheOwningPack()
    {
        var images = new HashSet<string>
        {
            "art/scenes/harbor.png",
            "art/locales/zh/scenes/harbor.png",
            "art/locales/zh-hans/scenes/harbor.png",
            "art/actors/mei/apron/normal.png",
            "art/actors/mei/apron/smile.png",
            "art/locales/ja/actors/mei/apron/normal.png",
            "art/locales/ja/actors/mei/apron/smile.png"
        };
        string Portrait(string expression) => StoryPortraits.Resolve("mei", "apron", expression, images.Contains, "ja_JP");
        Assert.Equal("art/locales/ja/actors/mei/apron/smile.png", Portrait("smile"));
        images.Remove("art/locales/ja/actors/mei/apron/smile.png");
        Assert.Equal("art/actors/mei/apron/smile.png", Portrait("smile"));
        Assert.Equal("art/locales/ja/actors/mei/apron/normal.png", Portrait("angry"));
        Assert.Equal("art/locales/zh-hans/scenes/harbor.png", StoryLocalizedArt.Scene("harbor", "zh_Hans_CN", images.Contains));
        Assert.Equal("art/locales/zh/scenes/harbor.png", StoryLocalizedArt.Scene("harbor", "ja-JP", images.Contains));
        Assert.Throws<InvalidDataException>(() => StoryLocalizedArt.Scene("../harbor", "en", images.Contains));
        Assert.Throws<InvalidDataException>(() => StoryLocalizedArt.ValidateOwner("art/locales/EN_us/scenes/harbor.png", images));
        Assert.Throws<InvalidDataException>(() => StoryLocalizedArt.ValidateOwner("art/locales/ja/scenes/other.png", images));
    }

    [Fact]
    public void SpeakingAndListeningActorsCanChangeAppearanceWithoutExtraLines()
    {
        var files = Sample();
        files["scripts/scenes/intro.erk"] = """
            @ALIAS 店员 = hayate.smile
            @EVENT("intro")
            @KOJO opening
                @SHOW hayate normal left
                @LOOK hayate uniform 0.5
                shiori: 看这里。[-][@FACE hayate shy & @SCENE shop wipe_right 0.6]换好啦！
                店员: 怎么样？
                @MOVE hayate right
                @SCENE harbor fade_black
                hayate.normal: 再试试。
                @HIDE hayate
                @SHOW hayate
                shiori: 好了。
            """;
        var lines = PackReader.Load(files).Scenes["intro"];
        Assert.Equal(4, lines.Length);
        var beat = lines[0].Beats;
        Assert.Equal(0.5, beat[0].Directions.Last().Cast!.Single().BlendSeconds);
        var group = Assert.Single(beat[1].Directions);
        Assert.Equal(new StoryScene("shop", "wipe_right", 0.6), group.Scene);
        Assert.Equal(new StoryActor("hayate", "shy", "left", 0) { Appearance = "uniform", BlendSeconds = 0.18 },
            Assert.Single(group.Cast!));
        Assert.Equal("smile", lines[1].Expression);
        Assert.Equal(new StoryActor("hayate", "smile", "left", 0) { Appearance = "uniform" },
            Assert.Single(lines[1].Beats.Single().Directions.Single().Cast!));
        var move = lines[2].Beats.Single().Directions;
        Assert.Equal(new StoryActor("hayate", "normal", "right", 0.3) { Appearance = "uniform" },
            Assert.Single(move[0].Cast!));
        Assert.Equal(new StoryScene("harbor", "fade_black", 0.35), move[1].Scene);
        Assert.Equal("default", lines[3].Beats.Single().Directions.Last().Cast!.Single().Appearance);
    }

    [Theory]
    [InlineData("@LOOK hayate uniform")]
    [InlineData("@FACE hayate smile")]
    [InlineData("@IF false\n        @LOOK hayate ../shop")]
    [InlineData("@IF false\n        @FACE hayate ../smile")]
    [InlineData("@SHOW hayate\n    @LOOK hayate dress 31")]
    [InlineData("@IF false\n        @SCENE harbor dissolve")]
    public void InvalidAppearancesAndTransitionsAreRejected(string action)
    {
        var files = Sample();
        const string path = "scripts/scenes/intro.erk";
        files[path] = "@EVENT(\"intro\")\n@KOJO start\n    " + action + "\n    hayate: 先到。";
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
