using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string ResidentPath = "data/residents/99_lan.erc";
    private const string TalkPath = "scripts/scenes/lan.erk";
    private static Dictionary<string, string> Guest() => new()
    {
        [ResidentPath] = """
            resident("lan")
                set_name("林飒")
                set_portrait("guest_lan")
                set_family("旧港商会")
                set_role("引航员")
                set_scene("port_chat")
            """,
        [TalkPath] = """
            @TEXT greeting
                早班船到港了。

            @EVENT("port_chat")
            @KOJO greeting
                lan.smile: 要搭船吗？
                hayate.normal: 有两个林飒，船票可别开错了。
            """
    };

    [Fact]
    public void DuelLinesUseOnlyTheResidentAndFallBackForMissingMoments()
    {
        const string script = "scripts/duel/99_lan.erk";
        var files = Sample();
        var mod = Guest();
        mod[script] = """
            @EVENT("draw")
            @KOJO my_turn
                lan.normal: 起航。
                lan.smile: 风向变了。
            @EVENT("chain")
            @KOJO my_response
                lan.normal: 顺风。
                @RETURN
            """;
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest, mod));
        var pack = PackReader.Load(files);
        Assert.Equal(["起航。", "风向变了。"], pack.DuelLines["lan"].Draw);
        Assert.Equal(["顺风。"], pack.DuelLines["lan"].Chain);
        Assert.Contains("发动效果！", pack.DuelLines["lan"].Activate);
        Assert.DoesNotContain("起航。", pack.DuelLines["hayate"].Draw);
        Assert.DoesNotContain("draw", pack.Scenes.Keys);
        foreach (var invalid in new[]
        {
            mod[script].Replace("lan.normal", "hayate.normal"),
            mod[script].Replace("draw", "another"),
            mod[script].Replace("起航。", new string('台', 49)),
            mod[script] + "\n" + mod[script].Replace("my_turn", "second")
        })
        {
            files[script] = invalid;
            Assert.Contains(script, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
    }

    [Fact]
    public void ResidentsAndRivalsShareDialogueButKeepTheirIdentitiesAndSeats()
    {
        var files = Sample();
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest, Guest()));
        var pack = PackReader.Load(files);
        Assert.Equal("welcome_tushan", pack.Welcome);
        Assert.Equal("tushan_qingzhi", pack.Scenes[pack.Welcome][0].SpeakerId);
        Assert.Equal(["hayate", "shiori"], pack.Rivals.Select(r => r.Id));
        var guest = Assert.Single(pack.Residents, r => r.Id == "lan");
        Assert.Equal("旧港商会", guest.Family);
        Assert.Equal("引航员", guest.Role);
        Assert.Equal("早班船到港了。", guest.Greeting);
        Assert.Equal("guest_lan", guest.Portrait);
        Assert.Equal(["lan", "hayate"], pack.Scenes[guest.Scene].Select(line => line.SpeakerId));
        Assert.All(pack.Scenes[guest.Scene], line => Assert.Equal("林飒", line.Speaker));
        Assert.All(pack.Decks, deck => Assert.Equal(2, deck.RivalDeckIds.Length));
    }

    [Fact]
    public void ProjectWithoutResidentsAndWelcomeStillLoads()
    {
        var files = Sample().Where(p => !p.Key.StartsWith("data/residents/", StringComparison.Ordinal)
            && !p.Key.StartsWith("data/schedules/tushan_", StringComparison.Ordinal)
            && !(p.Key.StartsWith("scripts/scenes/district_", StringComparison.Ordinal) && p.Value.Contains("tushan_", StringComparison.Ordinal))
            && !p.Key.Contains("_tushan", StringComparison.Ordinal)).ToDictionary(StringComparer.Ordinal);
        files["scripts/scenes/shop.erk"] = files["scripts/scenes/shop.erk"].Replace("tushan_qingzhi.", "hayate.");
        files["data/pack.erc"] = "story_pack(\"port\")\n    set_starting_dp(600)";
        var pack = PackReader.Load(files);
        Assert.Empty(pack.Residents);
        Assert.Empty(pack.Welcome);
        Assert.Equal("hayate", pack.Scenes["intro"][0].SpeakerId);
    }

    [Theory]
    [InlineData("set_name(\"林飒\")", "")]
    [InlineData("set_role(\"引航员\")", "")]
    [InlineData("set_family(\"旧港商会\")", "")]
    [InlineData("set_scene(\"port_chat\")", "")]
    [InlineData("set_portrait(\"guest_lan\")", "")]
    [InlineData("guest_lan", "guest_lan.png")]
    [InlineData("guest_lan", "../lan")]
    [InlineData("guest_lan", "res://lan")]
    [InlineData("\"lan\"", "\"hayate\"")]
    [InlineData("\"lan\"", "\"self\"")]
    [InlineData("\"lan\"", "\"player\"")]
    [InlineData("\"lan\"", "\"Lan\"")]
    [InlineData("port_chat", "unknown")]
    [InlineData("port_chat", "intro")]
    public void RejectsIncompleteOrAmbiguousResidents(string original, string replacement)
    {
        var files = Sample();
        var addon = Guest();
        addon[ResidentPath] = addon[ResidentPath].Replace(original, replacement);
        ContentAddons.Include(files, "harbour", AddonTests.Manifest, addon);
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
    }

    [Fact]
    public void ConversationMustExistAndIncludeTheResident()
    {
        var files = Sample();
        files[ResidentPath] = Guest()[ResidentPath];
        Assert.Contains("port_chat", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files[TalkPath] = Guest()[TalkPath].Replace("lan.smile", "shiori.smile");
        Assert.Contains("port_chat", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void RejectsWelcomeSceneUsingResourcePath()
    {
        const string path = "scripts/scenes/group.erk";
        var files = Sample();
        files[path] = Guest()[TalkPath].Replace("lan.smile", "shiori.smile")
            .Replace("port_chat", "welcome_x/../../unrelated");
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void MissingWelcomeAndWrongDeclarationAreErrors()
    {
        var files = Sample();
        files.Remove("scripts/scenes/welcome_tushan.erk");
        Assert.Contains("welcome_tushan", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files[ResidentPath] = "ui_text(\"unexpected\")\n    set_text(\"坏配置\")";
        Assert.Contains(ResidentPath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
