using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void TheFullPortraitSetCanBeSelectedByDialogue()
    {
        string[] poses = ["normal", "smile", "happy", "excited", "serious", "confident", "proud", "smirk",
            "blush", "shy", "flustered", "surprised", "shocked", "sad", "annoyed", "angry"];
        var files = Sample();
        files["scripts/scenes/intro.erk"] = "@EVENT(\"intro\")\n@KOJO expressions\n"
            + string.Join('\n', poses.Select(p => $"    hayate.{p}: 现在轮到我了。"));
        var lines = PackReader.Load(files).Scenes["intro"];
        Assert.Equal(poses, lines.Select(line => line.Expression));
    }

    [Fact]
    public void PortraitsPreferWebpWithinEachLanguageAndRequireAnOwnedOutfit()
    {
        const string sprite = "art/scenes/mei.webp";
        const string normal = "art/actors/mei/coat/normal.webp";
        const string shy = "art/actors/mei/coat/shy.webp";
        const string localized = "art/locales/ja/actors/mei/coat/shy.png";
        const string localizedWebp = "art/locales/ja/actors/mei/coat/shy.webp";
        var images = new HashSet<string> { sprite, normal, shy, localized, localizedWebp };
        string Find() => StoryPortraits.Resolve("mei", "coat", "shy", images.Contains, "ja_JP");

        StoryLocalizedArt.ValidateOwner(localized, images);
        Assert.Equal(localizedWebp, Find());
        images.Remove(localizedWebp);
        Assert.Equal(localized, Find());
        images.Remove(localized);
        Assert.Equal(shy, Find());
        images.Remove(shy);
        Assert.Equal(normal, Find());
        Assert.Equal(sprite, StoryPortraits.Resolve("mei", "default", "shy", images.Contains));

        images.Remove(normal);
        Assert.Throws<InvalidDataException>(() => Find());
        Assert.Throws<InvalidDataException>(() => StoryLocalizedArt.ValidateOwner(localizedWebp, images));
        Assert.Throws<InvalidDataException>(() => StoryLocalizedArt.FindImage("art/../other/mei.png", _ => true));
    }

    [Fact]
    public void SceneFragmentsAndResidentModsShareTheStoryExpressions()
    {
        var files = Sample();
        const string fragment = "scripts/fragments/race.erk";
        files[fragment] = """
            @FRAGMENT race
                hayate.annoyed: 又慢了一步。
                hayate.sad: 差一点就破纪录了。
                shiori.proud: 再看看计时器，我帮你校准了。
            """;
        files["scripts/scenes/intro.erk"] = """
            @IMPORT { race } FROM "../fragments/race.erk"
            @EVENT("intro")
            @KOJO opening
                @CALL race
                hayate.surprised: 我刷新纪录了？
            """;
        var mod = Guest();
        mod[TalkPath] = """
            @TEXT greeting: 早班船到港了。
            @EVENT("port_chat")
            @KOJO greeting
                lan.shy: 这艘船是我开的。
                lan.serious: 现在风浪很大。
                lan.proud: 我们还是准点到了。
            """;
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest, mod));
        var scenes = PackReader.Load(files).Scenes;
        Assert.Equal(["annoyed", "sad", "proud", "surprised"], scenes["intro"].Select(line => line.Expression));
        Assert.Equal(["shy", "serious", "proud"], scenes["port_chat"].Select(line => line.Expression));

        files[fragment] = files[fragment].Replace("hayate.annoyed", "hayate.annyoed");
        Assert.Contains("ERA206", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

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
