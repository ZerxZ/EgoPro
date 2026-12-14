using EgoPro.Simulation;
using Xunit;

namespace EgoPro.WorldLab;

public sealed class CalendarTests
{
    private static DistrictPlan Plan(params Schedule[] rules) =>
        new(73, [new Resident("fox", "loft"), new Resident("owl", "hill")], [], [.. rules]);

    private static Schedule Meeting(string name, Recurrence repeat, int priority = 0) =>
        new(name, repeat, "hall", ["fox"], 840, 180, "desk", Priority: priority);

    [Fact]
    public void LastSaturdayOfTheMonthAndYearSupersedesWeeklyBooking()
    {
        var calendar = new DistrictCalendar(Plan(
            Meeting("week", new(Period.Weekly, Weekday: 6), 20),
            Meeting("month", new(Period.Monthly, Weekday: 6, Week: -1), 40),
            Meeting("year", new(Period.Yearly, Weekday: 6, Week: -1, Month: 12), 70)));
        var ended = calendar.EndedBetween(new WorldMoment(1, 0), new WorldMoment(361, 0)).ToArray();
        Assert.Equal(51, ended.Length);
        Assert.Equal(11, ended.Count(b => b.Rule.Id == "month"));
        Assert.Single(ended, b => b.Rule.Id == "year");
        Assert.Equal("month", Assert.Single(calendar.OnDay(27).Bookings).Rule.Id);
        Assert.Equal("year", Assert.Single(calendar.OnDay(356).Bookings).Rule.Id);
    }

    [Fact]
    public void MidnightAndCrossMonthShiftsSettleExactlyOnceAcrossSplitAdvance()
    {
        var calendar = new DistrictCalendar(Plan(
            new Schedule("night", new(Period.Once, 30), "loft", ["fox"], 1320, 240, Shift: true),
            new Schedule("door", new(Period.Once, 30), "hill", ["owl"], 1200, 240, Shift: true),
            new Schedule("breakfast", new(Period.Once, 31), "hall", ["fox", "owl"], 120, 30)));
        var from = new WorldMoment(29, 600);
        var midnight = new WorldMoment(31, 0);
        var handoff = new WorldMoment(31, 120);
        var to = new WorldMoment(31, 150);
        var fast = calendar.EndedBetween(from, to).ToArray();
        var split = calendar.EndedBetween(from, midnight).Concat(calendar.EndedBetween(midnight, handoff))
            .Concat(calendar.EndedBetween(handoff, to)).ToArray();
        Assert.Equal(["door", "night", "breakfast"], fast.Select(b => b.Rule.Id));
        Assert.Equal(fast, split);
        Assert.Empty(calendar.EndedBetween(to, to));
    }

    [Fact]
    public void ResolvesTiesByRuleIdAndLimitsSeatLockToOneRoom()
    {
        var first = Meeting("a", new(Period.Daily));
        var other = first with { Id = "b", Members = ["owl"] };
        var same = new DistrictCalendar(Plan(other, first)).OnDay(1);
        Assert.Equal("a", Assert.Single(same.Bookings).Rule.Id);
        Assert.Equal("b", Assert.Single(same.Declined));
        var separate = new DistrictCalendar(Plan(other with { Room = "elsewhere" }, first)).OnDay(1);
        Assert.Equal(2, separate.Bookings.Length);
    }

    [Fact]
    public void ChanceIsStableAcrossCalendarRebuildAndIndependentOfEnumeration()
    {
        var rule = Meeting("lunch", new(Period.Daily)) with { Chance = 40 };
        var never = Meeting("cancelled", new(Period.Daily)) with { Chance = 0 };
        var days = Enumerable.Range(1, 90);
        var left = new DistrictCalendar(Plan(rule, never));
        var right = new DistrictCalendar(Plan(never, rule));
        var admitted = days.Where(d => left.OnDay(d).Bookings.Length == 1).ToArray();
        Assert.InRange(admitted.Length, 1, 89);
        Assert.Equal(admitted, days.Reverse().Where(d => right.OnDay(d).Bookings.Length == 1).Reverse());
        Assert.All(admitted, day => Assert.Equal("lunch", Assert.Single(right.OnDay(day).Bookings).Rule.Id));
    }

    [Fact]
    public void WeekdaysContinueAcrossMonthAndYearWithoutMovingMissingFifthOccurrence()
    {
        var weeks = new DistrictCalendar(Plan(Meeting("wed", new(Period.Weekly, Weekday: 3))));
        Assert.Single(weeks.OnDay(31).Bookings);
        Assert.Single(weeks.OnDay(360).Bookings);
        Assert.Empty(weeks.OnDay(361).Bookings);
        var fifth = new DistrictCalendar(Plan(Meeting("fifth", new(Period.Monthly, Weekday: 2, Week: 5))));
        Assert.Single(fifth.OnDay(30).Bookings);
        Assert.Empty(fifth.EndedBetween(new WorldMoment(31, 0), new WorldMoment(61, 0)));
        var biweekly = new DistrictCalendar(Plan(Meeting("late", new(Period.Weekly, 3, 2, Weekday: 3))));
        Assert.Single(biweekly.OnDay(3).Bookings);
        Assert.Empty(biweekly.OnDay(10).Bookings);
        Assert.Single(biweekly.OnDay(17).Bookings);
    }

    [Fact]
    public void RejectsInvalidRulesAndOverlappingFixedShifts()
    {
        var daily = Meeting("test", new(Period.Daily));
        foreach (var invalid in new[]
        {
            daily with { Repeat = new Recurrence(Period.Monthly, DayOfMonth: 31) },
            daily with { Repeat = new Recurrence(Period.Weekly, Weekday: 0) },
            daily with { Start = 1400 }, daily with { Alternatives = [1080, 1020] },
            daily with { Members = ["missing"] }, daily with { Members = ["fox", "fox"] }
        })
            Assert.Throws<InvalidDataException>(() => new DistrictCalendar(Plan(invalid)));
        var shifts = new DistrictCalendar(Plan(
            new Schedule("night", new(Period.Daily), "shop", ["fox"], 1320, 240, Shift: true),
            new Schedule("early", new(Period.Daily), "pier", ["fox"], 60, 60, Shift: true)));
        Assert.Throws<InvalidDataException>(() => shifts.OnDay(2));
    }
}
