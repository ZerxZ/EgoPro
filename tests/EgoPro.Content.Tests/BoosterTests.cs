using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string BoosterPath = "data/boosters/starter_pack.erc";
    private const string AstralPath = "data/boosters/extra/astral_pack.erc";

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
        var noPrimary = PackReader.Load(files);
        Assert.Null(noPrimary.Booster);
        Assert.Empty(noPrimary.Boosters);
    }

    [Theory]
    [InlineData("astral_pack", "astral_mecha", 90000305)]
    [InlineData("chrono_pack", "chrono_dragon", 90000329)]
    [InlineData("lyra_pack", "lyra_magica", 90000318)]
    public void ThemedBoosterCoversItsWholeRecipeWithMatchingReprints(string id, string deckId, int cover)
    {
        var story = PackReader.Load(Sample());
        var primary = Assert.IsType<Booster>(story.Booster);
        var product = story.ExtraBoosters.Single(p => p.Id == id);
        Assert.Equal((cover, 120, 4), (product.Cover, product.Price, product.Size));
        var deck = story.Decks.Single(d => d.Id == deckId);
        var rarities = new[] { "N", "R", "SR", "UR" };
        Assert.Equal(deck.Main.Concat(deck.Extra).Distinct().Order(), rarities.SelectMany(product.Pool).Order());
        var starterCards = rarities.SelectMany(primary.Pool).ToHashSet();
        Assert.Equal(5, rarities.SelectMany(product.Pool).Except(starterCards).Count());
        foreach (var rarity in rarities)
            Assert.All(product.Pool(rarity).Where(starterCards.Contains), code => Assert.Contains(code, primary.Pool(rarity)));
    }

    [Fact]
    public void PrimaryBoosterDoesNotDependOnNameOrFileOrder()
    {
        var files = Sample();
        files["data/boosters/z.erc"] = files[BoosterPath].Replace("starter_pack", "custom_pack");
        files.Remove(BoosterPath);
        var story = PackReader.Load(files);
        Assert.Equal(["custom_pack", "astral_pack", "chrono_pack", "lyra_pack"], story.Boosters.Select(p => p.Id));
        foreach (var name in files.Keys.Where(k => k.StartsWith("data/boosters/extra/")).ToArray()) files.Remove(name);
        Assert.Equal("custom_pack", Assert.Single(PackReader.Load(files).Boosters).Id);
    }

    [Theory]
    [InlineData("data/boosters/extra/z.erc", "astral_pack")]
    [InlineData("data/boosters/z.erc", "another_primary")]
    [InlineData("data/boosters/mods/z.erc", "wrong_folder")]
    [InlineData("data/boosters/extra/subdir/z.erc", "too_deep")]
    [InlineData("data/boosters/extra/z.erc", "bad-id")]
    public void DuplicateOrMisplacedBoosterReportsSource(string path, string id)
    {
        var files = Sample();
        files[path] = files[AstralPath].Replace("astral_pack", id);
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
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
