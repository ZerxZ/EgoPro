using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string Resonance = "data/free_decks/01_ego_resonance.erc";

    [Fact]
    public void AddonRecipeSourceFollowsItsDeclarationEvenWhenEveryCardMatchesABaseDeck()
    {
        var files = Sample();
        var languages = new PackLanguages();
        languages.Include("@base", files.Keys, new Dictionary<string, string>());
        const string path = "data/free_decks/00_surprise.erc";
        var mod = new Dictionary<string, string> { [path] = files[Resonance].Replace("ego_resonance", "sunset") };
        Assert.True(ContentAddons.Include(files, "harbour", AddonTests.Manifest, mod));
        languages.Include("harbour", mod.Keys, new Dictionary<string, string>());

        var (pack, _) = PackReader.ReadWithThemes(files, languages.Open("zh"), out var sources);
        Assert.Equal(pack.FreeDecks.Length, sources.Count);
        Assert.Equal(pack.FreeDecks.Single(d => d.Id == "ego_resonance").Main, pack.FreeDecks.Single(d => d.Id == "sunset").Main);
        Assert.Equal("@base", languages.Owner(sources["ego_resonance"]));
        Assert.Equal("harbour", languages.Owner(sources["sunset"]));
        Assert.EndsWith("/harbour/00_surprise.erc", sources["sunset"]);
        Assert.DoesNotContain(pack.ShopDecks, deck => deck.Id == "sunset");
        Assert.DoesNotContain(PackReader.Load(files).ShopDecks, deck => deck.Id == "sunset");
        Assert.Equal("港口的朋友", ContentAddons.BundledName("harbour", "\uFEFF" + AddonTests.Manifest));
    }

    [Fact]
    public void ThreeAdditionalRecipesAreAvailableWithoutChangingTheOpeningDraft()
    {
        var files = Sample().Reverse().ToDictionary(StringComparer.Ordinal);
        var pack = PackReader.Load(files);
        Assert.Equal(["astral_mecha", "lyra_magica", "chrono_dragon"], pack.Decks.Select(d => d.Id));
        Assert.Equal(["ego_resonance", "starlight_aria", "vanguard_leon"], pack.FreeDecks.Select(d => d.Id));
        Assert.Equal([90000208, 90000101, 90000102], pack.FreeDecks.Select(d => d.Cover));
        Assert.Equal(pack.Decks.Concat(pack.FreeDecks), pack.PlayDecks);
        Assert.All(pack.Decks, deck => Assert.All(deck.RivalDeckIds, id => Assert.Contains(pack.Decks, d => d.Id == id)));
        Assert.All(pack.FreeDecks, deck =>
        {
            Assert.Equal(40, deck.Main.Length);
            if (deck.Id == "ego_resonance")
            {
                Assert.Equal(90000216, deck.Main[0]);
                Assert.Equal(90000217, Assert.Single(deck.Extra));
            }
            else Assert.Empty(deck.Extra);
            Assert.Empty(deck.RivalDeckIds);
            Assert.Contains(deck.Cover, deck.Main);
        });
        var independent = DeckReader.Read(files);
        Assert.Equal(pack.PlayDecks.Select(d => d.Id), independent.Select(d => d.Id));
        foreach (var (deck, detached) in pack.PlayDecks.Zip(independent))
            Assert.Equal(deck.Main, detached.Main);
    }

    [Fact]
    public void OptionalPoolAndWithExpressionDoNotCacheOrDoubleCountDecks()
    {
        var files = Sample();
        var sample = PackReader.Load(files);
        var openingOnly = files.Where(p => !p.Key.StartsWith("data/free_decks/", StringComparison.Ordinal)
                                          && !p.Key.StartsWith("data/retail/", StringComparison.Ordinal)
                                          && p.Key != ChallengePath)
            .ToDictionary(StringComparer.Ordinal);
        var pack = PackReader.Load(openingOnly);
        Assert.Null(pack.Challenge);
        Assert.Empty(pack.FreeDecks);
        Assert.Same(pack.Decks, pack.PlayDecks);
        Assert.Same(pack.Decks, pack.ShopDecks);
        Assert.Equal(3, DeckReader.Read(openingOnly).Length);

        var swapped = sample with { Decks = [sample.FreeDecks[0], .. sample.Decks.Skip(1)] };
        Assert.Equal(5, swapped.PlayDecks.Length);
        Assert.Equal("ego_resonance", swapped.PlayDecks[0].Id);
        Assert.DoesNotContain(swapped.PlayDecks, d => d.Id == "astral_mecha");
        Assert.Equal(swapped.PlayDecks, swapped.ShopDecks);
        Assert.Equal(6, sample.PlayDecks.Length);
    }

    [Theory]
    [InlineData("ego_resonance", "astral_mecha")]
    [InlineData("set_cover(90000208)", "set_cover(90000305)")]
    [InlineData("set_cover(90000208)", "set_cover(4384967504)")]
    [InlineData("90000207", "90000201")]
    [InlineData("90000207,", "")]
    public void IndependentAndStoryReadersRejectTheSameBadFreeRecipe(string old, string bad)
    {
        var files = Sample();
        files[Resonance] = files[Resonance].Replace(old, bad);
        Assert.Contains(Resonance, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        Assert.Contains(Resonance, Assert.Throws<InvalidDataException>(() => DeckReader.Read(files)).Message);
    }
}
