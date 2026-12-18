using System.Text.Json.Nodes;
using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class OutingTests : StarCityCase
{
    [Fact]
    public void ThirtyDayForecastIsReadOnlyAndSpecialSaturdaysReplaceWarmups()
    {
        var game = StartDay();
        var before = game.Current!;
        var id = before.Id.ToString("N");
        var path = Path.Combine(ProfileRoot, id + ".json");
        var snapshot = File.ReadAllText(path);
        var events = game.Outings.ToArray();
        Assert.Equal(snapshot, File.ReadAllText(path));
        Assert.Empty(game.Current!.OutingMemories);
        Assert.All(events, e => Assert.InRange(e.Day, 1, 30));
        Assert.Equal([3, 17], events.Where(e => e.Scene == "out_street").Select(e => e.Day));
        Assert.Equal([4, 18], events.Where(e => e.Scene == "out_cafe").Select(e => e.Day));
        Assert.Equal([6, 13, 20], events.Where(e => e.Scene == "out_warmup").Select(e => e.Day));
        Assert.Equal("out_month", Assert.Single(events, e => e.Day == 27).Scene);
        Assert.Equal("out_harbor", Assert.Single(events, e => e.Day == 2).Scene);

        // 直接从年末的隔离档查看同一份公开日历，不用替玩家推进三百多次换日。
        var doc = JsonNode.Parse(snapshot)!;
        doc["Profile"]!["Day"] = 331;
        File.WriteAllText(path, doc.ToJsonString());
        var december = NewGame();
        Do(december, "resume", id);
        Assert.Equal("out_year", Assert.Single(december.Outings, e => e.Day == 356).Scene);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PierRequiresOnSiteReadingAndSkipsPreserveOnlyHearsay(bool witness)
    {
        var game = StartDay();
        Do(game, "rest");
        Do(game, "confirm");
        Do(game, "district_wait");
        Do(game, "district_wait");
        Reject(game, "intent", "district_meet", "hayate");
        Do(game, "district_move", "harbor");
        var both = game.Neighborhood!.Visitors.Where(v => v.Practicing).ToArray();
        Assert.Equal(2, both.Length);
        Assert.All(both, v => Assert.Equal("harbor", v.Place));
        Do(game, "district_meet", "shiori");
        Assert.Equal("out_harbor", game.Dialogue.Scene);
        Assert.Empty(game.Current!.OutingMemories);
        while (game.Screen == Page.Dialogue) Do(game, witness ? "advance" : "skip");
        Assert.Equal(witness, game.Current.OutingMemories.ContainsKey("out_harbor"));
        Do(game, "rest");
        Do(game, "confirm");
        var id = game.Current.Id.ToString("N");
        var resumed = NewGame();
        Do(resumed, "resume", id);
        var player = resumed.Current!;
        Assert.Equal(new PracticeMemory(2, 1080, "out_harbor", witness), player.OutingMemories["out_harbor"]);
        Assert.Null(player.LastPracticeScene);
        Assert.Empty(player.Discovered);
        Assert.Equal(Pack.StartingDp, player.Dp);
        var path = Path.Combine(ProfileRoot, id + ".json");
        var doc = JsonNode.Parse(File.ReadAllText(path))!;
        doc["Profile"]!["OutingMemories"]!["out_harbor"]!["Minute"] = 840;
        File.WriteAllText(path, doc.ToJsonString());
        Reject(NewGame(), "profile", "resume", id);
    }

    [Fact]
    public void PlayerBookingMovesTheCafeToEveningAndNeverSplitsThePierPair()
    {
        var game = StartDay();
        Do(game, "rest");
        Do(game, "confirm");
        Do(game, "invite_book", "hayate|1080");
        Assert.DoesNotContain(game.Outings, e => e.Scene == "out_harbor");
        for (int i = 0; i < 2; i++)
        {
            Do(game, "rest");
            Do(game, "confirm");
        }
        Assert.DoesNotContain("out_harbor", game.Current!.OutingMemories.Keys);
        Do(game, "invite_book", "shiori|840");
        var cafe = Assert.Single(game.Outings, e => e.Day == 4);
        Assert.True(cafe.Delayed);
        Assert.Equal(1080, cafe.Minute);
        Do(game, "district_wait");
        Assert.Equal("shop", Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Do(game, "district_wait");
        Assert.Equal("cafe", Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Do(game, "rest");
        Do(game, "confirm");
        Assert.Equal(new PracticeMemory(4, 1080, "out_cafe", false), game.Current.OutingMemories["out_cafe"]);
    }

    [Fact]
    public void ShiftWinsOverWarmupAndWitnessedSeatsCannotBeResold()
    {
        var game = new Campaign(Pack, ProfileRoot);
        game.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        for (int day = 1; day < 6; day++) game.NextDay();
        game.ScheduleStaff(["hayate"], ["", "hayate", ""]);
        Assert.DoesNotContain(game.Outings, e => e.Day == 6);
        game.ScheduleStaff(["hayate"], ["", "", ""]);
        game.WaitUntilNextPeriod();
        game.MoveTo("street");
        game.FinishConversation("out_warmup");
        var witnessed = game.Current!;
        Assert.True(witnessed.OutingMemories["out_warmup"].Witnessed);
        Assert.Equal("error.invite_busy", Assert.Throws<CampaignException>(() =>
            game.ScheduleStaff(["hayate"], ["", "hayate", ""])).Key);
        Assert.Empty(game.Current!.Journal.Staff.Today);
        Assert.Equal(witnessed.OutingMemories["out_warmup"], game.Current.OutingMemories["out_warmup"]);
    }

    [Fact]
    public void FullWeekAwayDoesNotInventAHomeVisitOrBlockHousing()
    {
        var sunday = new DistrictEvent("sunday", "street", ["hayate"], "weekly",
            1, 1, 7, [], 0, 840, 0, 20, "spot");
        var game = StartDay(Pack with { Outings = [.. Pack.Outings, sunday] });
        var applicant = Assert.Single(game.Neighborhood!.Applicants, a => a.Id == "hayate");
        Assert.False(applicant.Returning);
        Assert.Equal((0, 0), (applicant.HomeWeekday, applicant.HomeMinute));
    }

    [Fact]
    public void ReplacingABusyPairWithASoloEventSurvivesOlderShiftsRollingOff()
    {
        var content = Pack with
        {
            Outings = [.. Pack.Outings.Select(e => e.Scene == "out_cafe"
                ? e with { Weekday = 6, Fallback = 0, Priority = 10 } : e)]
        };
        var game = new Campaign(content, ProfileRoot);
        game.Create("晴", EraGender.Female, content.Decks[0].Id);
        for (int day = 1; day < 6; day++) game.NextDay();
        Assert.Equal("out_warmup", Assert.Single(game.Outings, e => e.Day == 6).Scene);
        game.ScheduleStaff(["hayate"], ["", "hayate", ""]);
        Assert.Equal("out_cafe", Assert.Single(game.Outings, e => e.Day == 6).Scene);
        game.WaitUntilNextPeriod();
        game.MoveTo("cafe");
        game.FinishConversation("out_cafe");
        game.NextDay();
        game.NextDay();
        var restored = new Campaign(content, ProfileRoot).Resume(game.Current!.Id);
        Assert.Equal(new PracticeMemory(6, 840, "out_cafe", true), restored.OutingMemories["out_cafe"]);
    }

    [Fact]
    public void BadActorsPeriodsAndFallbacksAreRejectedAtContentLoad()
    {
        const string key = "data/outings/out_cafe.erc";
        var files = new Dictionary<string, string>(Files);
        foreach (var invalid in new[]
        {
            Files[key].Replace("shiori", "hayate"), Files[key].Replace("shiori", "absent"),
            Files[key].Replace("840", "841"), Files[key].Replace("1080", "540"),
            Files[key].Replace("[1,3]", "[1,1]"), Files[key].Replace("[1,3]", "[0]"),
            Files[key].Replace("[1,3]", "[4,-1]"), Files[key] + "\n    set_place(\"harbor\")",
            Files[key].Replace("monthly", "yearly"), Files[key].Replace("monthly", "weekly"),
            Files[key].Replace("840", "4294968136")
        })
        {
            files[key] = invalid;
            Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
    }
}
