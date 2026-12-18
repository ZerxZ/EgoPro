using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private static Dictionary<string, string> Sample()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "starcity");
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText);
        files.Add("data/text/probe.erc", "ui_text(\"test.greeting\")\n    set_text(\"你好\")");
        return files;
    }

    [Fact]
    public void CompilesRealPackWithRivalsAndThreePlayableStarts()
    {
        var pack = PackReader.Load(Sample());
        Assert.Equal("starcity", pack.Id);
        Assert.Equal(10_000, pack.StartingDp);
        Assert.Equal("你好", pack.Texts["test.greeting"]);
        Assert.Equal(["林飒", "白栞"], pack.Rivals.Select(r => r.Name));
        Assert.Equal([90000305, 90000317, 90000329], pack.Decks.Select(d => d.Cover));
        Assert.Equal(4, pack.Scenes["intro"].Length);
        Assert.Equal("林飒", pack.Scenes["intro"][0].Speaker);
        Assert.Contains("{name}", pack.Scenes["intro"][0].Text);
        Assert.Equal("星钢机神 · 双轨同调", pack.Decks[0].Name);
        Assert.Equal(["lyra_magica", "chrono_dragon"], pack.Decks[0].RivalDeckIds);
        Assert.Equal([120, -80, 200], pack.Activities.Select(a => a.DpChange));
        Assert.All(pack.Activities, activity => Assert.NotEmpty(pack.Scenes[activity.Scene]));
        foreach (var deck in pack.Decks)
        {
            Assert.Equal(40, deck.Main.Length);
            Assert.Equal(4, deck.Extra.Length);
            Assert.Equal(pack.Decks.Select(d => d.Id).Order(), deck.RivalDeckIds.Append(deck.Id).Order());
        }
    }

    [Fact]
    public void SameDisplayNameKeepsDistinctSpeakerIds()
    {
        const string rival = "data/rivals/02_shiori.erc";
        var files = Sample();
        files[rival] = files[rival].Replace("白栞", "林飒");
        var intro = PackReader.Load(files).Scenes["intro"];
        Assert.Equal(intro[0].Speaker, intro[1].Speaker);
        Assert.Equal("hayate", intro[0].SpeakerId);
        Assert.Equal("shiori", intro[1].SpeakerId);
    }

    [Fact]
    public void RebuildUsesCurrentRecipeStoryRulesAndTextWithoutMutatingPriorSnapshot()
    {
        const string recipe = "data/decks/01_astral_mecha.erc";
        const string scene = "scripts/scenes/intro.erk";
        var files = Sample();
        var original = PackReader.Load(files);
        files[recipe] = files[recipe].Replace("90000106", "90000103");
        files[scene] = files[scene].Replace("海风", "晚风");
        files["data/text/probe.erc"] = files["data/text/probe.erc"].Replace("你好", "晚上好");
        files["scripts/deal.ers"] = files["scripts/deal.ers"].Replace("seat + 1", "2 - seat");
        var changed = PackReader.Load(files.Reverse().ToDictionary(StringComparer.Ordinal));
        Assert.Contains(90000103, changed.Decks[0].Main);
        Assert.DoesNotContain(90000103, original.Decks[0].Main);
        Assert.Equal(["chrono_dragon", "lyra_magica"], changed.Decks[0].RivalDeckIds);
        Assert.Contains("晚风", changed.Scenes["intro"][0].Text);
        Assert.Contains("海风", original.Scenes["intro"][0].Text);
        Assert.Equal("晚上好", changed.Texts["test.greeting"]);
    }

    [Theory]
    [InlineData("scripts/deal.ers", "return (selected + seat + 1) % 3", "return selected")]
    [InlineData("scripts/deal.ers", "return (selected + seat + 1) % 3", "return 3")]
    [InlineData("scripts/deal.ers", "return (selected + seat + 1) % 3", "return io.read()")]
    [InlineData("scripts/scenes/shop.erk", "shop", "")]
    [InlineData("data/decks/01_astral_mecha.erc", "90000106", "90000301")]
    [InlineData("data/decks/01_astral_mecha.erc", "90000106", "0")]
    [InlineData("data/decks/01_astral_mecha.erc", "set_cover(90000305)", "set_cover(1)")]
    [InlineData("data/decks/01_astral_mecha.erc", "#38BDF8", "blue")]
    [InlineData("data/text/probe.erc", "你好", "")]
    [InlineData("data/decks/01_astral_mecha.erc", "90000106", "4384967402")]
    [InlineData("data/pack.erc", "set_starting_dp(10000)", "set_starting_dp(25)\n    set_starting_dp(30)")]
    [InlineData("data/pack.erc", "set_starting_dp(10000)", "set_starting_dp(-1)")]
    [InlineData("data/pack.erc", "set_business_dp(100000)", "set_business_dp(10000)")]
    [InlineData("data/pack.erc", "set_contract_debt(200000000)", "set_contract_debt(2999)")]
    [InlineData("data/pack.erc", "set_starting_dp(10000)", "set_starting_dp(4294967296)")]
    [InlineData("data/activities/03_shop.erc", "200", "4294967297")]
    public void RejectsInvalidPackageWithSourceLocation(string path, string old, string bad)
    {
        var files = Sample();
        Assert.Contains(old, files[path]);
        files[path] = files[path].Replace(old, bad);
        var ex = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(path, ex.Message);
    }

    [Fact]
    public void CanUseOnlyMainCardsAndNoExtraDeck()
    {
        const string recipe = "data/decks/01_astral_mecha.erc";
        var files = Sample();
        files[recipe] = files[recipe].Split("set_extra(")[0].Replace("set_cover(90000305)", "set_cover(90000301)");
        Assert.Empty(PackReader.Load(files).Decks[0].Extra);
    }

    [Fact]
    public void ScriptLimitsAbortRunawayRule()
    {
        var files = Sample();
        files["scripts/deal.ers"] = """
            export function rival_index(selected: int, seat: int): int {
                while (true) { }
                return selected
            }
            """;
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains("步数超限", error.ToString());
    }

    [Fact]
    public void MissingSceneAndDuplicateEntriesAreRejected()
    {
        var files = Sample();
        files.Remove("scripts/scenes/intro.erk");
        Assert.Contains("intro", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files["data/text/same.erc"] = files["data/text/probe.erc"];
        Assert.Contains("test.greeting", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void UsesOnlyCanonicalCaseSensitivePackagePaths()
    {
        var files = Sample();
        files.Add("scripts/Deal.ers", files["scripts/deal.ers"]);
        files.Remove("scripts/deal.ers");
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        files.Add("scripts/../data/rival.erc", "");
        Assert.Contains("..", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
