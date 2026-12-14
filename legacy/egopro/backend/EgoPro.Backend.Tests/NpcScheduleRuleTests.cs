using EgoPro.Backend.Content;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class NpcScheduleRuleTests
{
    private const string Example = """
        npc_schedule("a")
            set_members("林,白")
            set_room("table")
            set_label("test.label")
            set_start("18:00")
            set_end("19:00")
            set_seat("window")
            set_priority(50)
        """;

    [Fact]
    public void MergedOverridesApplyBeforeValidationAndInheritanceKeepsCalendarFields()
    {
        var content = EraGameContentRegistry.LoadFromSource(Example + "\n" + """
            npc_schedule("a")
                set_period("monthly")
                set_day(30)
                set_end("24:00")
            npc_schedule("b")
                extends("a")
                set_period("yearly")
                set_month(12)
            npc_schedule("retired")
                set_enabled(false)
            """);
        Assert.Empty(content.Diagnostics);
        Assert.Equal(2, content.NpcSchedules.Count);
        var monthly = content.NpcSchedules.Single(x => x.Id == "a");
        Assert.Equal(1440, monthly.End);
        Assert.True(monthly.OccursOn(30, 42));
        Assert.False(monthly.OccursOn(31, 42));
        var yearly = content.NpcSchedules.Single(x => x.Id == "b");
        Assert.Equal(1080, yearly.Start);
        Assert.False(yearly.OccursOn(30, 42));
        Assert.True(yearly.OccursOn(360, 42));
        Assert.True(yearly.OccursOn(720, 42));
    }

    [Theory]
    [InlineData("set_end(\"17:00\")")]
    [InlineData("set_start(\"25:00\")")]
    [InlineData("set_priority(101)")]
    [InlineData("set_chance(101)")]
    [InlineData("set_weekday(8)")]
    [InlineData("set_period(\"monthly\")\n    set_day(31)")]
    [InlineData("set_members(\"林,林\")")]
    [InlineData("set_interval(0)")]
    [InlineData("set_fallback_starts(\"19:30,19:30\")")]
    [InlineData("set_fallback_starts(\"17:00\")")]
    [InlineData("set_fallback_starts(\"23:01\")")]
    [InlineData("set_fallback_starts(\"tonight\")")]
    public void InvalidOverrideIdentifiesSourceAndDoesNotBook(string invalid)
    {
        var content = EraGameContentRegistry.LoadFromSource(Example + "\n    " + invalid, "mod.erc");
        Assert.Empty(content.NpcSchedules);
        Assert.Contains(content.Diagnostics, d => d.Contains("mod.erc") && d.Contains("npc_schedule(a)"));
    }

    [Fact]
    public void MergedCadencesAreOptInAndAlternativesCanBeRemoved()
    {
        var content = EraGameContentRegistry.LoadFromSource(Example + "\n" + """
                set_fallback_starts("19:30,23:00")
            npc_schedule("b")
                extends("a")
                set_fallback_starts("")
            npc_simulation("林")
                set_level(1)
            npc_simulation("林")
                set_level(8)
            npc_simulation("白")
                extends("林")
            npc_simulation("retired")
                set_enabled(false)
            npc_simulation("invalid")
                set_level(10)
            npc_simulation("zero")
                set_level(0)
            """, "levels.erc");
        Assert.Equal([1170, 1380], content.NpcSchedules.Single(r => r.Id == "a").FallbackStarts);
        Assert.Empty(content.NpcSchedules.Single(r => r.Id == "b").FallbackStarts);
        Assert.Equal(2, content.NpcSimulationLevels.Count);
        Assert.Equal(8, content.NpcSimulationLevels["白"]);
        Assert.Equal(8, content.NpcSimulationLevels["林"]);
        Assert.Contains(content.Diagnostics, d => d.Contains("levels.erc") && d.Contains("npc_simulation(invalid)"));
        Assert.Contains(content.Diagnostics, d => d.Contains("npc_simulation(zero)"));
    }

    [Fact]
    public void WholeSlotWinnerUsesPriorityThenIdThenReleasesSeatAtEnd()
    {
        var a = Assert.Single(EraGameContentRegistry.LoadFromSource(Example).NpcSchedules);
        var b = a with { Id = "b", Members = ["c"] };
        var c = a with { Id = "c", Start = a.End, End = 1200 };
        var d = a with { Id = "d", Seat = "terrace", Members = ["d"] };
        var e = a with { Id = "e", Seat = "other", Members = ["白"], Priority = 20 };
        var calendar = new NpcCalendar();
        Assert.Equal(["a", "d", "c"], calendar.PlanDay([e, c, b, d, a], 1, 0).Select(r => r.Id));
        Assert.Equal(["b", "e"], calendar.PlanDay([a, b with { Priority = 60 }, e], 1, 0).Select(r => r.Id));
    }

    [Fact]
    public void OneCandidateGetsOneStableDrawWithoutDependingOnCallOrder()
    {
        var a = Assert.Single(EraGameContentRegistry.LoadFromSource(Example).NpcSchedules);
        Assert.False((a with { Chance = 0 }).OccursOn(1, 8));
        Assert.True(a.OccursOn(1, 8));
        var chance = a with { Chance = 40 };
        var days = Enumerable.Range(1, 90);
        var drawn = days.Where(day => chance.OccursOn(day, 8)).ToArray();
        Assert.InRange(drawn.Length, 1, 89);
        Assert.Equal(drawn, days.Reverse().Where(day => chance.OccursOn(day, 8)).Reverse());
        Assert.NotEqual(drawn, days.Where(day => chance.OccursOn(day, 12)).ToArray());
    }

    [Fact]
    public void BuiltInScheduleHonoursContinuousWeeksAndReplacesLowerPriorityMatches()
    {
        var content = EraGameContentRegistry.GetOrLoadDefault();
        Assert.DoesNotContain(content.Diagnostics, d => d.Contains("npc_schedule") || d.Contains("schedules"));
        var calendar = new NpcCalendar();
        var rules = content.NpcSchedules;
        var hayate = rules.Single(r => r.Id == "hayate.scrim");
        Assert.True(hayate.OccursOn(3, 0));
        Assert.False(hayate.OccursOn(10, 0));
        Assert.True(hayate.OccursOn(17, 0));
        var review = rules.Single(r => r.Id == "shiori.review");
        Assert.True(review.OccursOn(4, 0));
        Assert.True(review.OccursOn(32, 0));
        Assert.True(review.OccursOn(361, 0));
        Assert.False((review with { Week = 5 }).OccursOn(25, 0));
        var concerts = rules.Where(r => r.Id is "rivals.weekly" or "rivals.monthly" or "rivals.yearly");
        string Event(int day) => Assert.Single(calendar.PlanDay(concerts, day, 0)).Id;
        Assert.Equal("rivals.weekly", Event(6));
        Assert.Equal("rivals.monthly", Event(27));
        Assert.Equal("rivals.yearly", Event(356));
        var year = Enumerable.Range(1, 360).SelectMany(day => calendar.PlanDay(concerts, day, 0)).ToList();
        Assert.Equal(11, year.Count(r => r.Id == "rivals.monthly"));
        Assert.Single(year, r => r.Id == "rivals.yearly");
    }
}
