using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class OpeningTests : StarCityCase
{
    [Theory]
    [InlineData("astral_mecha", "lyra_magica", "chrono_dragon", "male", EraGender.Male)]
    [InlineData("lyra_magica", "chrono_dragon", "astral_mecha", "female", EraGender.Female)]
    [InlineData("chrono_dragon", "astral_mecha", "lyra_magica", "futanari", EraGender.Futanari)]
    public void ReadsScriptAndCommitsOnlyOnceOnChoice(
        string self, string first, string second, string genderId, EraGender gender)
    {
        var game = NewGame();
        Assert.Equal(Page.Title, game.Screen);
        Assert.Equal("决斗者", game.Name);
        Do(game, "new");
        Do(game, "register", "  小潮  ", genderId);
        Assert.Equal("小潮", game.Name);
        Assert.Equal(gender, game.Gender);
        var intro = ReadScene(game, "intro", Page.Draft);
        Assert.Contains("小潮", intro);
        Reject(game, "deck", "choose", "unknown");
        Assert.Empty(game.Profiles);
        Assert.Null(game.Current);

        long revision = game.Revision;
        Do(game, "choose", self);
        Reject(game, "stale", "choose", second, revision: revision);
        Assert.Single(game.Profiles);
        var profile = game.Current!;
        Assert.Equal(self, profile.DeckId);
        Assert.Equal(first, profile.RivalDecks["hayate"]);
        Assert.Equal(second, profile.RivalDecks["shiori"]);
        Assert.Equal(gender, profile.Gender);
        Assert.Equal(Pack.StartingDp, profile.Dp);
        var arrival = ReadScene(game, "arrival", Page.City);
        Assert.Contains(Pack.Decks.Single(d => d.Id == first).Name, arrival);
        Assert.Contains(Pack.Decks.Single(d => d.Id == second).Name, arrival);

        Do(game, "back");
        Assert.Equal(Page.Title, game.Screen);
        Assert.Null(game.Current);
        Do(game, "profiles");
        Assert.Equal(profile.Id, Assert.Single(game.Profiles).Id);
        Do(game, "resume", profile.Id.ToString("N"));
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal(self, game.ActiveDeck.Id);
        Assert.Equal(gender, game.Gender);
    }

    [Fact]
    public void CannotBypassRegistrationAndBackNeverCreatesAnEmptyProfile()
    {
        var game = NewGame();
        Reject(game, "intent", "choose", Pack.Decks[0].Id);
        Reject(game, "profile", "resume", "../saves");
        Do(game, "new");
        Reject(game, "name", "register", "   ", "male");
        Reject(game, "name", "register", "一二三四五六七八九十甲乙丙", "female");
        Reject(game, "gender", "register", "潮", "0");
        Reject(game, "gender", "register", "潮", "unknown");
        Do(game, "register", "{deck}", "genderless");
        Assert.Contains("{deck}", game.Dialogue.Render(game.Name, game.Current));
        Do(game, "back");
        Assert.Equal(Page.Registration, game.Screen);
        Do(game, "register", "新名字", "genderless");
        Do(game, "skip");
        Assert.Equal(Page.Draft, game.Screen);
        Do(game, "back");
        Do(game, "back");
        Assert.Empty(game.Profiles);
        Assert.Equal(Page.Title, game.Screen);
    }

    private static string ReadScene(Prologue game, string id, Page expected)
    {
        Assert.Equal(id, game.Dialogue.Scene);
        var lines = new List<string>();
        for (int i = 0; i < Pack.Scenes[id].Length; i++)
        {
            Assert.Equal(Page.Dialogue, game.Screen);
            Assert.Equal(i, game.Dialogue.Index);
            string line = game.Dialogue.Render(game.Name, game.Current);
            Assert.False(string.IsNullOrWhiteSpace(line));
            Assert.DoesNotContain("{", line);
            lines.Add(line);
            Do(game, "advance");
        }
        Assert.Equal(expected, game.Screen);
        return string.Join('\n', lines);
    }
}
