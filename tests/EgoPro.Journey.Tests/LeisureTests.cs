using System.Text.Json.Nodes;
using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LeisureTests : StarCityCase
{
    [Fact]
    public void MorningWalkIsStableAcrossPreviewReloadAndTownVisitsAndEndsBeforeTheReview()
    {
        var story = StartDay();
        for (int day = 1; day < 4; day++)
        {
            Do(story, "rest");
            Do(story, "confirm");
        }
        var state = story.Current!;
        var morning = state.IdleVisits["shiori"];
        Assert.Equal(4, morning.Level);
        Assert.True(morning.Out);
        Assert.Contains(story.Neighborhood!.Visitors, v => v.Id == "shiori" && v.Scene == "idle_cafe");
        Assert.DoesNotContain(story.Outings, o => o.Scene == "idle_cafe");
        Do(story, "district_move", "cafe");
        Do(story, "district_meet", "shiori");
        Assert.Equal("idle_cafe", story.Dialogue.Scene);
        while (story.Screen == Page.Dialogue) Do(story, "advance");
        Assert.Equal(state.Dp, story.Current!.Dp);
        Assert.Equal(state.Clock.Minute, story.Current.Clock.Minute);
        Assert.False(story.Current.OutingMemories.ContainsKey("out_cafe"));

        var next = NewGame();
        Do(next, "resume", state.Id.ToString("N"));
        Assert.Equal(morning, next.Current!.IdleVisits["shiori"]);
        Do(next, "district_wait");
        Assert.DoesNotContain("shiori", next.Current!.IdleVisits.Keys);
        Assert.Equal("out_cafe", Assert.Single(next.Neighborhood!.Visitors, v => v.Id == "shiori").Scene);
    }

    [Fact]
    public void ResidenceAndPayrollTakePriorityOverAnIdleTrip()
    {
        var game = new Campaign(Pack, ProfileRoot);
        game.Create("雨", EraGender.Female, Pack.Decks[0].Id);
        for (int day = 1; day < 4; day++) game.NextDay();
        Assert.Equal("cafe", Place());
        game.MoveTo("apartment");
        game.ChangeLease("housing_invite_free", "shiori", 202);
        Assert.Equal("apartment", Place());
        game.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        Assert.Equal("shop", Place());
        string Place() => Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "shiori").Place;
    }

    [Fact]
    public void InvalidLevelsScenesOrSavedCheckpointsCannotEnterTheWorld()
    {
        const string key = "data/schedules/shiori.erc";
        foreach (var invalid in new[]
        {
            Files[key].Replace("idle_level(4)", "idle_level(0)"),
            Files[key].Replace("idle_level(4)", "idle_level(10)"),
            Files[key].Replace("idle_level(4)", "idle_level(4294967300)"),
            Files[key].Replace("set_idle_level(4)", ""),
            Files[key].Replace("idle_cafe", "idle_pier")
        })
        {
            var files = new Dictionary<string, string>(Files) { [key] = invalid };
            Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
        var game = StartDay();
        Do(game, "rest");
        Do(game, "confirm");
        var id = game.Current!.Id.ToString("N");
        string path = Path.Combine(ProfileRoot, id + ".json");
        var data = JsonNode.Parse(File.ReadAllText(path))!;
        data["Profile"]!["IdleVisits"]!["shiori"]!["NextAt"] = 1;
        File.WriteAllText(path, data.ToJsonString());
        Reject(NewGame(), "profile", "resume", id);
    }
}
