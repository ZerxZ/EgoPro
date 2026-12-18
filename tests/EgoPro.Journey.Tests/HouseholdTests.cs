using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class HouseholdTests : StarCityCase
{
    [Fact]
    public void AHousemateUsesOneRealBedroomAndRemembersMeetingAcrossReloadAndMovingOut()
    {
        var game = StartDay();
        Reject(game, "not_here", "home_invite", "shiori|bedroom2");
        Do(game, "home_walk", "lounge");
        Reject(game, "occupied_room", "home_invite", "shiori|bedroom");
        Reject(game, "intent", "home_invite", "tushan_ruotao|bedroom4");
        Do(game, "home_invite", "shiori|bedroom2");
        Reject(game, "occupied_room", "home_invite", "hayate|bedroom2");
        Reject(game, "occupied_room", "home_walk", "bedroom2");
        Reject(game, "not_here", "home_chat", "shiori");
        Do(game, "home_walk", "kitchen");
        Do(game, "home_chat", "shiori");
        Do(game, "home_chat", "shiori");
        Assert.Equal(1, game.Current!.HomeMemories["shiori"].Visits);
        var id = game.Current.Id;
        Do(game, "district_move", "apartment");
        var world = new Campaign(Pack, ProfileRoot);
        world.Resume(id);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite_free", "shiori", 204));
        world.WaitUntilNextPeriod();
        Assert.Equal("shop", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        world.MoveTo("home");
        world.AtHome("home_walk", "kitchen");
        Assert.Throws<CampaignException>(() => world.AtHome("home_chat", "shiori"));
        var next = world.NextDay();
        Assert.Empty(next.Tenancy.Leases);
        Assert.Equal("bedroom2", next.Housemates["shiori"]);
        world.AtHome("home_walk", "kitchen");
        world.AtHome("home_chat", "shiori");
        world.AtHome("home_walk", "lounge");
        world.AtHome("home_farewell", "shiori");
        world.AtHome("home_walk", "bedroom2");
        var restored = world.Resume(id);
        Assert.Empty(restored.Housemates);
        Assert.Equal(new HomeMemory(2, 2, 540, "kitchen"), restored.HomeMemories["shiori"]);
    }

    [Fact]
    public void AShiftOrAnAppointmentOverridesTheIndoorScheduleWithoutDuplicatingTheActor()
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.AtHome("home_walk", "lounge");
        world.AtHome("home_invite", "shiori|bedroom3");
        world.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        Assert.True(Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").OnDuty);
        for (int day = 1; day < 6; day++) world.NextDay();
        long prior = world.Current!.Wallets["shiori"];
        world.BookPractice(1080);
        world.WaitUntilNextPeriod();
        world.WaitUntilNextPeriod();
        Assert.Equal("shop", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        world.DeclinePractice();
        Assert.Equal("home", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Assert.Equal(prior + 28, world.NextDay().Wallets["shiori"]);
    }

    [Fact]
    public void PrivateIndoorSlotsAndNegativeExpensesAreRejectedAtContentLoad()
    {
        const string key = "data/schedules/shiori.erc";
        foreach (var source in new[] { Files[key].Replace("\"kitchen\"", "\"bath\""),
                     Files[key].Replace("set_living_cost(20)", "set_living_cost(-1)") })
            Assert.Throws<InvalidDataException>(() => PackReader.Load(new Dictionary<string, string>(Files) { [key] = source }));
    }
}
