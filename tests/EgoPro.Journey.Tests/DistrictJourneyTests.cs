using System.Text.Json.Nodes;
using EgoPro.Content;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class DistrictJourneyTests : StarCityCase
{
    [Fact]
    public void TheCollectorsDisplayReturnsToThePeopleAtTheCounter()
    {
        var game = StartDay();
        Do(game, "district_move", "shop");
        var player = game.Current!;
        Do(game, "district_meet", "harbor_collector");
        Assert.Equal(Page.Singles, game.Screen);
        Assert.False(game.Singles!.OpenInquiry);
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal(player, game.Current);
    }

    [Fact]
    public void ShopChatResumesAtTheCounterWithoutConsumingTodaysPaidActivity()
    {
        var game = StartDay();
        int dp = game.Current!.Dp;
        Reject(game, "intent", "district_meet", "tushan_qingzhi");
        Do(game, "district_move", "shop");
        Do(game, "district_meet", "tushan_qingzhi");
        Do(game, "advance");
        var resumed = NewGame();
        Do(resumed, "resume", game.Current.Id.ToString("N"));
        Assert.Equal((Page.Dialogue, "district_price_tags", 1),
            (resumed.Screen, resumed.Dialogue.Scene, resumed.Dialogue.Index));
        Do(resumed, "advance");
        Do(resumed, "advance");
        Assert.Equal((Page.City, dp), (resumed.Screen, resumed.Current!.Dp));
        Assert.Empty(resumed.Current.CompletedToday);
        Do(resumed, "district_wait");
        Reject(resumed, "intent", "district_meet", "tushan_qingzhi");
    }

    [Fact]
    public void MeetingRequiresTheSamePlaceAndSettlesOnceThroughTheOriginalDialogue()
    {
        var game = StartDay();
        int dp = game.Current!.Dp;
        var morning = game.Neighborhood!;
        Assert.Equal(("home", 540, 840), (morning.Place, morning.Minute, morning.NextMinute));
        Assert.Contains(morning.Visitors, r => r.Id == "harbor_collector" && r.Place == "shop");
        Assert.DoesNotContain(morning.Visitors, r => r.Id == "shiori");
        Reject(game, "intent", "district_meet", "hayate");
        Reject(game, "intent", "district_move", "away");
        Do(game, "district_move", "street");
        Do(game, "district_meet", "hayate");
        Do(game, "back");
        Assert.Equal(dp, game.Current.Dp);
        Do(game, "district_meet", "hayate");
        for (int i = 0; i < 10 && game.Screen == Page.Dialogue; i++) Do(game, "advance");
        Assert.Equal(dp + 120, game.Current.Dp);
        Assert.Equal(new DistrictClock("street", 840), game.Current.Clock);
        Reject(game, "completed", "visit", "hayate");
        Reject(game, "completed", "district_meet", "hayate");
    }

    [Fact]
    public void MovementAndWaitPersistWhileWeekendVisitorsAreRebuiltFromTheDay()
    {
        var game = StartDay();
        string id = game.Current!.Id.ToString("N");
        Do(game, "district_move", "shop");
        Do(game, "district_wait");
        Do(game, "shop");
        Do(game, "back");
        var next = NewGame();
        Do(next, "resume", id);
        Assert.Equal(new DistrictClock("shop", 840), next.Current!.Clock);
        Assert.Contains(next.Neighborhood!.Visitors, v => v.Id == "shiori" && v.Place == "shop");
        Do(next, "district_wait");
        Assert.Null(next.Neighborhood!.NextMinute);
        Reject(next, "intent", "district_wait");
        Reject(next, "intent", "district_meet", "shiori");
        for (int i = 0; i < 5; i++)
        {
            Do(next, "rest");
            Do(next, "confirm");
        }
        Assert.Equal(new DistrictClock(), next.Current!.Clock);
        Assert.Contains(next.Neighborhood!.Visitors, v => v.Id == "hayate" && v.Place == "shop");
        Assert.Contains(next.Neighborhood.Visitors, v => v.Id == "shiori" && v.Place == "street");

        string file = Path.Combine(ProfileRoot, id + ".json");
        var json = JsonNode.Parse(File.ReadAllText(file))!;
        json["Profile"]!["Clock"]!["Minute"] = 841;
        File.WriteAllText(file, json.ToJsonString());
        Reject(NewGame(), "profile", "resume", id);
    }

    [Theory]
    [InlineData("advance", true)]
    [InlineData("skip", false)]
    [InlineData("sleep", false)]
    public void FridayTableHappensIndependentlyAndOnlyCompletedDialogueCountsAsWitnessed(string mode, bool witnessed)
    {
        var game = Friday();
        if (mode != "sleep")
        {
            Do(game, "district_move", "shop");
            Do(game, "district_wait");
            var visitors = game.Neighborhood!.Visitors.Where(v => v.Practicing).ToArray();
            Assert.Equal(2, visitors.Length);
            Assert.All(visitors, v =>
            {
                Assert.Equal("shop", v.Place);
                Assert.False(game.CanInquire(v.Id));
            });
            Do(game, "district_meet", "hayate");
            Assert.Equal("friday_duo", game.Dialogue.Scene);
            for (int step = 0; step < 8 && game.Screen == Page.Dialogue; step++) Do(game, mode);
            Assert.Equal(witnessed, game.Current!.LastPracticeScene != null);
        }
        Do(game, "rest");
        Do(game, "confirm");
        var next = NewGame();
        Do(next, "resume", game.Current!.Id.ToString("N"));
        Assert.Equal(new PracticeMemory(5, 840, "friday_duo", witnessed), next.Current!.LastPracticeScene);
        Assert.Empty(next.Current.Previous);
        Assert.Null(next.Current.Challenge);
        Assert.Equal(Pack.StartingDp, next.Current.Dp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FridayTableDefersToBothPlayerAppointments(bool eveningTaken)
    {
        var game = Friday();
        Do(game, "invite_book", "shiori|840");
        if (eveningTaken) Do(game, "invite_book", "hayate|1080");
        Do(game, "district_wait");
        Assert.DoesNotContain(game.Neighborhood!.Visitors, v => v.Practicing);
        Do(game, "district_wait");
        Assert.Equal(eveningTaken ? 0 : 2, game.Neighborhood!.Visitors.Count(v => v.Practicing));
        Do(game, "rest");
        Do(game, "confirm");
        Assert.Equal(eveningTaken ? null : new PracticeMemory(5, 1080, "friday_duo", false),
            game.Current!.LastPracticeScene);
    }

    private Prologue Friday()
    {
        var game = StartDay();
        for (int day = 1; day < 5; day++)
        {
            Do(game, "rest");
            Do(game, "confirm");
        }
        return game;
    }

    [Fact]
    public void InvalidRouteCannotReplaceTheActiveSchedule()
    {
        const string key = "data/schedules/hayate.erc";
        var files = new Dictionary<string, string>(Files);
        foreach (string invalid in new[]
        {
            Files[key].Replace("\"street\", \"street\"", "\"street\""),
            Files[key].Replace("\"shop\"", "\"home\""),
            Files[key].Replace("set_activity(\"hayate\")", "set_activity(\"missing\")"),
            Files[key].Replace("set_activity(\"hayate\")", "set_scene(\"district_price_tags\")"),
            Files[key] + "\n    set_scene(\"district_price_tags\")",
            Files[key].Replace("set_wallet_dp(1100)", "set_wallet_dp(-1)"),
            Files[key].Replace("set_wallet_dp(1100)", "set_wallet_dp(4294967297)"),
            Files[key].Replace("set_daily_income(90)", "set_daily_income(1.5)"),
            Files[key].Replace("set_daily_income(90)", "set_daily_income(1000000)"),
            Files[key].Replace("set_pair_partner(\"shiori\")", "set_pair_partner(\"hayate\")"),
            Files[key].Replace("set_pair_weekday(5)", "set_pair_weekday(8)"),
            Files[key].Replace("set_pair_scene(\"friday_duo\")", "set_pair_scene(\"arrival\")"),
            Files[key].Replace("set_budget(780)", ""),
            Files[key].Replace("set_preference(\"deck\")", ""),
            Files[key].Replace("set_budget(780)", "set_budget(0)"),
            Files[key].Replace("set_budget(780)", "set_budget(1000000)"),
            Files[key].Replace("set_budget(780)", "set_budget(4294967297)"),
            Files[key].Replace("set_budget(780)", "set_budget(1.5)"),
            Files[key].Replace("set_preference(\"deck\")", "set_preference(\"rare\")"),
            Files[key].Split("set_weekends")[0]
        })
        {
            files[key] = invalid;
            Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
        Assert.Contains(StartDay().Neighborhood!.Visitors, v => v.Id == "hayate" && v.Place == "street");
    }

    [Fact]
    public void VisitorsCanOmitShoppingAndOnlyRivalsCanPreferTheirDeck()
    {
        const string key = "data/schedules/harbor_collector.erc";
        var files = new Dictionary<string, string>(Files);
        files[key] = Files[key].Replace("\"UR\"", "\"deck\"");
        Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);

        files[key] = Files[key].Replace("set_budget(240)", "").Replace("set_preference(\"UR\")", "");
        var guest = PackReader.Load(files).DistrictRoutes.Single(r => r.Id == "harbor_collector");
        Assert.Equal((0, ""), (guest.Budget, guest.Preference));
        var original = Pack.DistrictRoutes.Single(r => r.Id == guest.Id);
        Assert.Equal((240, "UR"), (original.Budget, original.Preference));

        files[key] = Files[key].Replace("set_wallet_dp(720)", "").Replace("set_daily_income(150)", "");
        var omitted = PackReader.Load(files).DistrictRoutes.Single(r => r.Id == guest.Id);
        Assert.Equal((240, 0), (omitted.WalletDp, omitted.DailyIncome));
        files[key] = Files[key].Replace("set_wallet_dp(720)", "set_wallet_dp(0)");
        var empty = PackReader.Load(files).DistrictRoutes.Single(r => r.Id == guest.Id);
        Assert.Equal((0, 150), (empty.WalletDp, empty.DailyIncome));
    }
}
