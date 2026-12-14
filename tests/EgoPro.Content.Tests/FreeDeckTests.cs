using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    private const string Resonance = "data/free_decks/01_ego_resonance.erc";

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
        var openingOnly = files.Where(p => !p.Key.StartsWith("data/free_decks/", StringComparison.Ordinal))
            .ToDictionary(StringComparer.Ordinal);
        var pack = PackReader.Load(openingOnly);
        Assert.Empty(pack.FreeDecks);
        Assert.Same(pack.Decks, pack.PlayDecks);
        Assert.Equal(3, DeckReader.Read(openingOnly).Length);

        var swapped = sample with { Decks = [sample.FreeDecks[0], .. sample.Decks.Skip(1)] };
        Assert.Equal(5, swapped.PlayDecks.Length);
        Assert.Equal("ego_resonance", swapped.PlayDecks[0].Id);
        Assert.DoesNotContain(swapped.PlayDecks, d => d.Id == "astral_mecha");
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
