using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string BoosterPath = "data/boosters/starter_pack.erc";

    [Fact]
    public void OptionalBoosterIncludesAllThreeStarterAcesAndTheirSupport()
    {
        var files = Sample();
        var story = PackReader.Load(files);
        var pack = Assert.IsType<Booster>(story.Booster);
        Assert.Equal(("starter_pack", "星辉新星补充包", 90000317, 80, 5),
            (pack.Id, pack.Name, pack.Cover, pack.Price, pack.Size));
        Assert.Equal((34, 12, 2), (pack.RareRate, pack.SuperRate, pack.UltraRate));
        Assert.Equal(story.Decks.Select(d => d.Cover), pack.Ultra);
        var cards = pack.Common.Concat(pack.Rare).Concat(pack.Super).Concat(pack.Ultra).ToArray();
        var starters = story.Decks.SelectMany(d => d.Main.Concat(d.Extra)).ToHashSet();
        Assert.Equal(34, cards.Length);
        Assert.All(cards, id => Assert.Contains(id, starters));
        files.Remove(BoosterPath);
        Assert.Null(PackReader.Load(files).Booster);
    }

    [Theory]
    [InlineData("set_price(80)", "")]
    [InlineData("set_price(80)", "set_price(4294967297)")]
    [InlineData("set_size(5)", "set_size(16)")]
    [InlineData("set_rare_rate(34)", "set_rare_rate(86)")]
    [InlineData("set_super_rate(12)", "set_super_rate(0)")]
    [InlineData("set_cover(90000317)", "set_cover(90000101)")]
    [InlineData("90000301", "90000305")]
    [InlineData("90000301", "99999999")]
    [InlineData("set_ultra([90000305, 90000317, 90000329])", "set_ultra([])")]
    public void InvalidBoosterReportsSource(string before, string after)
    {
        var files = Sample();
        files[BoosterPath] = files[BoosterPath].Replace(before, after);
        Assert.Contains(BoosterPath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void AnAddonCannotSupplyAMissingStoryCard()
    {
        var files = Sample();
        const string card = "data/cards/lyra_magica/90000317.erc";
        files["data/cards/mods/example/90000317.erc"] = files[card];
        files.Remove(card);
        var error = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(BoosterPath, error.Message);
        Assert.Contains("90000317", error.Message);
    }
}
