using EgoPro.Domain;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class DailyActivityTests : WorldCase
{
    [Fact]
    public void ChargesOnlyOnSuccessAndResetsAfterSleeping()
    {
        var world = NewCampaign();
        var player = world.Create("晴", EraGender.Female, "blue");
        Reject("activity", () => world.Visit("other"));
        Reject("dp", () => world.Visit("play"));
        Assert.Empty(world.Current!.CompletedToday);
        Assert.Equal(15, world.Visit("work").Dp);
        Assert.Equal(3, world.Visit("play").Dp);
        var next = NewCampaign();
        Assert.Equal(["work", "play"], next.Resume(player.Id).CompletedToday);
        Reject("completed", () => next.Visit("work"));
        Reject("completed", () => next.Visit("play"));
        var dayTwo = next.NextDay();
        Assert.Equal(2, dayTwo.Day);
        Assert.Equal(3, dayTwo.Dp);
        Assert.Empty(dayTwo.CompletedToday);
        Assert.Equal(8, next.Visit("work").Dp);
        Assert.Equal(8, NewCampaign().Resume(player.Id).Dp);
    }

    [Fact]
    public void BrowsingNeverSwitchesProfilesAndClosePreventsMutations()
    {
        var world = NewCampaign();
        var first = world.Create("春", EraGender.Female, "green");
        world.Visit("work");
        var second = world.Create("秋", EraGender.Male, "blue");
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, world.List().Length);
        Assert.Equal(second.Id, world.Current?.Id);
        Assert.Equal(15, world.Resume(first.Id).Dp);
        Assert.Equal(10, world.Resume(second.Id).Dp);
        world.Close();
        Assert.Null(world.Current);
        Reject("no_profile", () => world.Visit("rest"));
        Reject("no_profile", () => world.NextDay());
        Assert.Equal(2, world.List().Length);
    }

    [Fact]
    public void CallerCannotModifyPersistedOrderOrEligibilityByMutatingSnapshots()
    {
        var pack = MakePack();
        var world = NewCampaign(pack);
        pack.Activities[0] = pack.Activities[0] with { DpChange = 9999 };
        pack.Decks[0].Main[0] = 0;
        pack.Decks[0].RivalDeckIds[0] = "changed";
        var created = world.Create("冬", EraGender.Futanari, "red");
        Assert.Equal("green", created.RivalDecks["one"]);
        var visited = world.Visit("work");
        Assert.Equal(15, visited.Dp);
        visited.CompletedToday[0] = "play";
        world.Current!.CompletedToday[0] = "other";
        world.List()[0].CompletedToday[0] = "rest";
        Reject("completed", () => world.Visit("work"));
        var loaded = NewCampaign().Resume(created.Id);
        Assert.Equal(["work"], loaded.CompletedToday);
    }

    [Fact]
    public void DpBoundariesRejectOverflowAndAllowExactSpend()
    {
        var world = NewCampaign(MakePack() with { StartingDp = int.MaxValue });
        world.Create("夜", EraGender.Female, "red");
        Reject("limit", () => world.Visit("work"));
        Assert.Equal(int.MaxValue, world.Current?.Dp);
        Assert.Empty(world.Current!.CompletedToday);
        var exact = NewCampaign(MakePack() with { StartingDp = 12 });
        exact.Create("雪", EraGender.Female, "green");
        Assert.Equal(0, exact.Visit("play").Dp);
    }
}
