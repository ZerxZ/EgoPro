using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class CityTests : StarCityCase
{
    [Theory]
    [InlineData("hayate", 120)]
    [InlineData("shiori", -80)]
    [InlineData("shop", 200)]
    public void ReadPreviewBackAndCompleteExactlyOnceAcrossSaves(string activity, int delta)
    {
        var game = StartDay();
        var start = game.Current!;
        Assert.Equal(EraGender.Genderless, start.Gender);
        Assert.Equal(600, start.Dp);
        Reject(game, "activity", "visit", "unknown");
        Arrive(game, activity);
        Do(game, "visit", activity);
        Assert.Equal(activity, game.Dialogue.Activity?.Id);
        Reject(game, "intent", "skip");
        Do(game, "advance");
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal(start.Dp, game.Current!.Dp);
        Assert.Empty(game.Current.CompletedToday);

        Do(game, "visit", activity);
        Assert.Equal(0, game.Dialogue.Index);
        for (int i = 1; i < game.Dialogue.Count; i++)
        {
            Do(game, "advance");
            Assert.Equal(Page.Dialogue, game.Screen);
            Assert.Equal(start.Dp, game.Current!.Dp);
            Assert.Empty(game.Current.CompletedToday);
        }
        long last = game.Revision;
        Do(game, "advance");
        Reject(game, "stale", "advance", revision: last);
        Reject(game, "completed", "visit", activity);
        Assert.Equal(start.Dp + delta, game.Current!.Dp);
        Assert.Equal([activity], game.Current.CompletedToday);

        var restored = NewGame();
        Do(restored, "resume", start.Id.ToString("N"));
        Assert.Equal(Page.City, restored.Screen);
        Assert.Equal(start.Dp + delta, restored.Current!.Dp);
        Reject(restored, "completed", "visit", activity);
        Do(restored, "rest");
        Assert.Equal(Page.Rest, restored.Screen);
        Do(restored, "back");
        Assert.Equal(start.Day, restored.Current.Day);
        Do(restored, "rest");
        long rest = restored.Revision;
        Do(restored, "confirm");
        Reject(restored, "stale", "confirm", revision: rest);
        Assert.Equal(2, restored.Current.Day);
        Assert.Empty(restored.Current.CompletedToday);
        Assert.Equal(start.Dp + delta, restored.Current.Dp);
        Arrive(restored, activity);
        Do(restored, "visit", activity);
        Assert.Equal(Page.Dialogue, restored.Screen);
    }

    [Fact]
    public void UnaffordableVisitDoesNotTrapThePlayerInDialogue()
    {
        var game = StartDay();
        var ticket = Pack.Activities.Single(a => a.Id == "shiori");
        int days = game.Current!.Dp / -ticket.DpChange;
        for (int day = 0; day < days; day++)
        {
            Arrive(game, ticket.Id);
            Do(game, "visit", ticket.Id);
            while (game.Screen == Page.Dialogue) Do(game, "advance");
            Do(game, "rest");
            Do(game, "confirm");
        }
        Arrive(game, ticket.Id);
        Reject(game, "dp", "visit", ticket.Id);
        Assert.Equal(Page.City, game.Screen);
        Arrive(game, "shop");
        Do(game, "visit", "shop");
        while (game.Screen == Page.Dialogue) Do(game, "advance");
        Arrive(game, ticket.Id);
        Do(game, "visit", ticket.Id);
        Assert.Equal(Page.Dialogue, game.Screen);
    }

    private static void Arrive(Prologue game, string id)
    {
        var where = game.Locate(Pack.Activities.Single(a => a.Id == id))!;
        while (game.Current!.Clock.Minute < where.Minute) Do(game, "district_wait");
        if (game.Current.Clock.Place != where.Place) Do(game, "district_move", where.Place);
    }
}
