using System.Text.Json;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class RegistrationTests : WorldCase
{
    [Theory]
    [InlineData("red", "green", "blue")]
    [InlineData("green", "blue", "red")]
    [InlineData("blue", "red", "green")]
    public void SavesAllThreeDealsWithRealRecipes(string selected, string first, string second)
    {
        var pack = MakePack();
        var world = NewCampaign(pack);
        Assert.Null(world.Current);
        Assert.Empty(world.List());
        var created = world.Create("  柚子  ", EraGender.Genderless, selected);
        Assert.Equal("柚子", created.Name);
        Assert.Equal(first, created.RivalDecks["one"]);
        Assert.Equal(second, created.RivalDecks["two"]);
        Assert.Equal(created.Id, world.Current?.Id);

        using var save = JsonDocument.Parse(File.ReadAllBytes(SavePath(created.Id)));
        var cards = save.RootElement.GetProperty("Cards");
        Assert.Equal(3, cards.GetArrayLength());
        Assert.Equal(selected, cards[0].GetProperty("Id").GetString());
        foreach (var card in cards.EnumerateArray())
        {
            var deck = pack.Decks.Single(d => d.Id == card.GetProperty("Id").GetString());
            Assert.Equal(deck.Main, card.GetProperty("Main").Deserialize<int[]>());
            Assert.Equal(deck.Extra, card.GetProperty("Extra").Deserialize<int[]>());
        }
        var resumed = NewCampaign().Resume(created.Id);
        Assert.Equal(selected, resumed.DeckId);
        Assert.Equal(1, resumed.Day);
        Assert.Equal(10, resumed.Dp);
        Assert.Equal(EraGender.Genderless, resumed.Gender);
    }

    [Fact]
    public void SupportsAllFourGendersAndCountsNamesByGrapheme()
    {
        var world = NewCampaign();
        const string name = "一二三四五六七八九十👋🏽e\u0301";
        foreach (var gender in Enum.GetValues<EraGender>())
        {
            var created = world.Create(name, gender, "red");
            var resumed = NewCampaign().Resume(created.Id);
            Assert.Equal(name.Normalize(), resumed.Name);
            Assert.Equal(gender, resumed.Gender);
        }
        Assert.Equal(4, world.List().Length);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\u200B\u200D")]
    [InlineData("\n名字")]
    [InlineData("A\u2028B")]
    [InlineData("一二三四五六七八九十甲乙丙")]
    public void RejectsBadNamesWithoutWriting(string name)
    {
        var world = NewCampaign();
        Reject("name", () => world.Create(name, EraGender.Male, "red"));
        Assert.Empty(world.List());
        Assert.Null(world.Current);
    }

    [Fact]
    public void NoUnknownGenderOrFallbackDeck()
    {
        var world = NewCampaign();
        Reject("gender", () => world.Create("风", (EraGender)4, "red"));
        Reject("deck", () => world.Create("风", EraGender.Male, "RED"));
        Assert.Empty(world.List());
    }

    [Fact]
    public void RejectsInvalidDecksAndRivalAssignments()
    {
        var pack = MakePack();
        var deck = pack.Decks[0];
        foreach (var bad in new[]
        {
            deck with { Main = deck.Main[..39] }, deck with { Extra = Enumerable.Range(1, 16).ToArray() },
            deck with { Extra = [0, 1, 2, 3] }, deck with { Extra = [8, 8, 8, 8] },
            deck with { Main = [.. deck.Main[..36], 3, 3, 3, 3] },
            deck with { Main = [.. deck.Main[..39], deck.Extra[0]] },
            deck with { RivalDeckIds = ["green", "green"] }, deck with { RivalDeckIds = ["green", "red"] },
            deck with { RivalDeckIds = ["green", "missing"] }
        })
        {
            pack.Decks[0] = bad;
            Reject("deck", () => NewCampaign(pack));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public void AllowsCustomExtraDecksWithinBounds(int count)
    {
        var pack = MakePack();
        pack.Decks[0] = pack.Decks[0] with { Extra = Enumerable.Range(90050000, count).ToArray() };
        var player = NewCampaign(pack).Create("雨", EraGender.Female, "red");
        Assert.Equal(player.Id, NewCampaign(pack).Resume(player.Id).Id);
    }

    [Fact]
    public void RejectsAmbiguousPackDefinitions()
    {
        var pack = MakePack();
        Reject("pack", () => NewCampaign(pack with { StartingDp = -1 }));
        Reject("pack", () => NewCampaign(pack with { Rivals = [pack.Rivals[0], pack.Rivals[0]] }));
        Reject("pack", () => NewCampaign(pack with { Activities = [.. pack.Activities, pack.Activities[0]] }));
    }
}
