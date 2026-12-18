using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void UiTextUsesItsOriginalKeysAndReloadsWithoutPlayingScenes()
    {
        const string path = "scripts/text/lobby.erk";
        var files = Sample();
        var original = PackReader.Load(files);
        Assert.Equal("大家怎么称呼你？", original.Texts["register.greeting"]);
        Assert.StartsWith("你留的三副牌", original.Texts["letter.note"]);
        Assert.Contains("{shop_name}", original.Texts["letter.sign"]);
        Assert.Contains("失踪的店主", original.Texts["chapter.intro"]);
        Assert.DoesNotContain("letter.note", original.Scenes.Keys);
        files[path] = files[path].Replace("大家怎么称呼你？", "怎么称呼你呢？");
        var updated = PackReader.Load(files);
        Assert.Equal("怎么称呼你呢？", updated.Texts["register.greeting"]);
        Assert.Equal("大家怎么称呼你？", original.Texts["register.greeting"]);
    }

    [Fact]
    public void SceneOwnsItsGreetingAndOptionalTwoLineInscription()
    {
        var files = WithPrint(Edition);
        files[TalkPath] += "\n@TEXT inscription\n    风起了。\n    明天见。";
        var pack = PackReader.Load(files);
        var lan = Assert.Single(pack.Residents, r => r.Id == "lan");
        Assert.Equal("早班船到港了。", lan.Greeting);
        Assert.Equal("风起了。\n明天见。", lan.Keepsake!.Inscription);
        Assert.DoesNotContain("greeting", pack.Texts.Keys);
        Assert.All(pack.Residents.Where(r => r.Id != "lan"), r => Assert.NotEqual(lan.Greeting, r.Greeting));
        Assert.Equal(2, pack.Scenes[lan.Scene].Length);
        files[TalkPath] += "\n    第三行";
        Assert.Contains(TalkPath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("@TEXT title.line\n    重复")]
    [InlineData("@TEXT city.day\n    遮盖界面")]
    [InlineData("@EVENT(\"oops\")\n@KOJO scene\n    hayate.normal: 不可执行")]
    [InlineData("@TEXT note\n    正文\n@DO io.read()")]
    [InlineData("")]
    public void TextFilesRejectConflictsAndExecutableContent(string text)
    {
        const string path = "scripts/text/zz.erk";
        var files = Sample();
        files[path] = text;
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("scripts/scenes/reply_sail.erk", "@TEXT reply", "@TEXT other")]
    [InlineData("scripts/scenes/talk_tushan_qingzhi.erk", "@TEXT greeting", "@TEXT greting")]
    [InlineData("scripts/scenes/talk_tushan_qingzhi.erk", "@TEXT greeting", "@TEXT inscription\n    孤立题词\n@TEXT greeting")]
    [InlineData("scripts/scenes/talk_tushan_qingzhi.erk", "@TEXT greeting", "@TEXT typo\n    多余台词\n@TEXT greeting")]
    public void MissingOrUnboundTextPointsToTheScene(string path, string before, string after)
    {
        var files = Sample();
        files[path] = files[path].Replace(before, after);
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("data/residents/01_tushan_qingzhi.erc", "greeting", "greeting")]
    [InlineData("data/residents/01_tushan_qingzhi.erc", "inscription", "inscription")]
    [InlineData("data/replies/02_sail.erc", "title", "reply")]
    public void OldConfigTextPointsToTheNewKey(string path, string field, string key)
    {
        var files = Sample();
        files[path] += $"\n    set_{field}(\"旧版台词\")";
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(path, error.Message);
        Assert.Contains("@TEXT " + key, error.Message);
    }
}
