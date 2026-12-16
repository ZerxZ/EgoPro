using EgoPro.Domain;
using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string RetailPath = "data/retail/01_astral_mecha.erc";

    [Fact]
    public void RetailProductsIncludeBaseRecipesWithoutChangingTheOpeningDraft()
    {
        var files = Sample();
        var story = PackReader.Load(files);
        Assert.Equal(3, story.Decks.Length);
        Assert.Equal(6, story.ShopDecks.Length);
        Assert.Equal(story.ShopDecks.Select(deck => deck.Id), story.Retail.Select(product => product.DeckId));
        Assert.Equal(new RetailProduct("astral_mecha", 300, 380, 450), story.Retail[0]);
        Assert.Equal(new RetailProduct("ego_resonance", 330, 420, 490), story.Retail[3]);
        foreach (string path in files.Keys.Where(p => p.StartsWith("data/retail/", StringComparison.Ordinal)).ToArray())
            files.Remove(path);
        var delisted = PackReader.Load(files);
        Assert.Empty(delisted.Retail);
        Assert.Equal(story.ShopDecks.Select(d => d.Id), delisted.ShopDecks.Select(d => d.Id));
    }

    [Fact]
    public void RetailProductAcceptsAnAdditionalBaseRecipeButNotTheSameRecipeFromAnAddon()
    {
        var files = Sample();
        const string recipe = "data/free_decks/07_sunset.erc";
        const string product = "data/retail/07_sunset.erc";
        string source = files[Resonance].Replace("ego_resonance", "sunset");
        files[recipe] = source;
        files[product] = files[RetailPath].Replace("astral_mecha", "sunset");
        var story = PackReader.Load(files);
        Assert.Equal("sunset", story.Retail.Last().DeckId);
        Assert.Equal("sunset", story.ShopDecks.Last().Id);
        Assert.Equal(3, story.Decks.Length);
        files.Remove(recipe);
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest,
            new Dictionary<string, string> { [recipe] = source }));
        Assert.Contains(product, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void RetailProductCannotIncludeAnAddonCardInABaseRecipe()
    {
        var files = Sample();
        files[Resonance] = files[Resonance].Replace("90000217", "90001111");
        files["data/cards/mods/harbour/90001111.erc"] = "card(\"c90001111\")";
        Assert.Contains("ego_resonance", Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("astral_mecha", "not-valid")]
    [InlineData("astral_mecha", "unknown_deck")]
    [InlineData("set_cost(300)", "")]
    [InlineData("set_cost(300)", "set_cost(0)")]
    [InlineData("set_cost(300)", "set_cost(4294967297)")]
    [InlineData("set_standard(380)", "set_standard(300)")]
    [InlineData("set_premium(450)", "set_premium(370)")]
    public void InvalidRetailProductReportsItsSource(string before, string after)
    {
        var files = Sample();
        files[RetailPath] = files[RetailPath].Replace(before, after);
        Assert.Contains(RetailPath, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Theory]
    [InlineData("data/retail/duplicate.erc")]
    [InlineData("data/retail/mods/duplicate.erc")]
    [InlineData("data/other.erc")]
    public void RetailProductMustBeUniqueAndInItsOwnDirectory(string path)
    {
        var files = Sample();
        files[path] = files[RetailPath];
        if (path != "data/retail/duplicate.erc") files.Remove(RetailPath);
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
