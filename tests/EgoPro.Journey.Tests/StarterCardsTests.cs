using EgoPro.Cards;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class StarterCardsTests : StarCityCase
{
    [Fact]
    public void OriginalCatalogLoadsEveryCardAndChecksAllThreeStarterLists()
    {
        var originals = Files.Keys.Where(key => key.StartsWith("data/cards/", StringComparison.Ordinal))
            .Select(path => int.Parse(Path.GetFileNameWithoutExtension(path))).ToArray();
        Assert.Equal(61, Cards.Count);
        Assert.Equal(61, originals.Distinct().Count());
        foreach (int id in originals)
        {
            var card = Cards[id];
            Assert.Equal(id, card.Id);
            Assert.False(string.IsNullOrWhiteSpace(card.Name));
            Assert.False(string.IsNullOrWhiteSpace(card.Desc));
            Assert.False(string.IsNullOrWhiteSpace(card.Credit));
            Assert.Matches(@"^SC\d{2}-\d{3}$", card.Print);
            Assert.Equal("genderless", card.Gender);
        }

        Assert.Equal(3, Pack.Decks.Length);
        foreach (var deck in Pack.Decks)
        {
            Assert.Equal(40, deck.Main.Length);
            Assert.Equal(4, deck.Extra.Length);
            Assert.Contains(deck.Cover, deck.Extra);
            var byName = deck.Main.Concat(deck.Extra)
                .GroupBy(id => Cards[id].Name.Trim().Normalize(), StringComparer.OrdinalIgnoreCase);
            Assert.All(byName, group => Assert.InRange(group.Count(), 1, 3));
        }
    }

    [Theory]
    [InlineData("print", "")]
    [InlineData("print", "sc03-002")]
    [InlineData("credit", " ")]
    public void RejectsIncompleteOrAmbiguousImprints(string field, string invalid)
    {
        var source = new Dictionary<string, string>(Files);
        string path = source.Keys.Single(k => k.EndsWith("/90000301.erc", StringComparison.Ordinal));
        var card = Cards[90000301];
        string current = field == "print" ? card.Print : card.Credit;
        source[path] = source[path].Replace($"set_{field}(\"{current}\")", $"set_{field}(\"{invalid}\")");
        var error = Assert.Throws<InvalidDataException>(() => new CardBook(source, []));
        Assert.Contains($"set_{field}", error.Message);
    }

    [Theory]
    [InlineData(90000216, "set_left_scale(2)", "")]
    [InlineData(90000216, "set_right_scale(2)", "set_right_scale(14)")]
    [InlineData(90000216, "set_type(0x1000021)", "set_type(0x21)")]
    [InlineData(90000217, "set_link_markers(0x005)", "set_link_markers(0x011)")]
    [InlineData(90000217, "set_link_markers(0x005)", "set_link_markers(0x001)")]
    [InlineData(90000217, "set_def(0)", "set_def(1800)")]
    public void RejectsMismatchedScalesAndLinkArrows(int id, string original, string replacement)
    {
        var source = new Dictionary<string, string>(Files);
        string path = source.Keys.Single(k => k.EndsWith($"/{id}.erc", StringComparison.Ordinal));
        source[path] = source[path].Replace(original, replacement, StringComparison.Ordinal);
        var error = Assert.Throws<InvalidDataException>(() => new CardBook(source, []));
        Assert.Contains(path, error.Message);
    }

    [Fact]
    public void TwoDifferentCardIdsCannotExceedTheSameNameLimit()
    {
        // 仅修改测试专用的内存副本。两张各有三份的卡换成同一张卡的名字。
        const int fromId = 90000302;
        const int toId = 90000301;
        var source = new Dictionary<string, string>(Files);
        string path = source.Keys.Single(k => k.EndsWith($"/{fromId}.erc", StringComparison.Ordinal));
        string name = Cards[toId].Name;
        source[path] = source[path].Replace($"set_name(\"{Cards[fromId].Name}\")",
            $"set_name(\"{name}\")", StringComparison.Ordinal);
        var renamed = new CardBook(source, []);
        Assert.Equal(name, renamed[fromId].Name);
        Assert.Throws<InvalidDataException>(() => new CardBook(source, Pack.Decks));
    }

    [Theory]
    [InlineData("astral_mecha")]
    [InlineData("lyra_magica")]
    [InlineData("chrono_dragon")]
    public void PracticeRedrawsFromTheMainDeckWithoutAlteringOrderOrProgress(string id)
    {
        var game = NewGame();
        Do(game, "new");
        Do(game, "register", "汐", "genderless");
        Do(game, "skip");
        Do(game, "choose", id);
        Do(game, "skip");
        var initial = game.Current!;
        int[] original = [.. game.ActiveDeck.Main];
        for (int i = 0; i < 10; i++)
        {
            Do(game, "practice");
            Assert.Equal(Page.Practice, game.Screen);
            Assert.Equal(5, game.Hand.Count);
            var remaining = original.ToList();
            Assert.All(game.Hand, card => Assert.True(remaining.Remove(card)));
        }
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal(original, game.ActiveDeck.Main);
        Assert.Equal(initial.Dp, game.Current!.Dp);
        Assert.Equal(initial.Day, game.Current.Day);
        Assert.Empty(game.Current.CompletedToday);
        Do(game, "back");
        Assert.Empty(game.Hand);
        var resumed = NewGame();
        Do(resumed, "resume", initial.Id.ToString("N"));
        Assert.Empty(resumed.Hand);
        Assert.Equal(original, resumed.ActiveDeck.Main);
    }
}
