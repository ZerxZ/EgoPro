using System.Text.Json;
using EgoPro.Simulation;
using Xunit;

namespace EgoPro.WorldLab;

public sealed class ProjectionTests
{
    private static readonly Resident A = new("a", "north");
    private static readonly Resident B = new("b", "south");
    private static readonly Schedule Lab = new("lab", new(Period.Weekly, Weekday: 5), "club", ["a", "b"],
        1080, 60, Seat: "window", Alternatives: [1170, 1260]);

    [Fact]
    public void HandlesAThousandLeasesAndRebuildsFromReorderedBusinessIds()
    {
        var source = new DistrictPlan(29,
            [.. Enumerable.Range(0, 1000).Select(n => new Resident($"r{n:D4}", $"flat.{n}"))],
            [.. Enumerable.Range(0, 1000).Select(n => new Lease($"r{n:D4}", $"house.{n / 250}", n % 250 + 1))],
            [
                new Schedule("late", new(Period.Daily), "store", ["r0550"], 1320, 240, Shift: true),
                new Schedule("study", new(Period.Monthly, DayOfMonth: 1), "studio", ["r0550", "r0000"],
                    60, 30, Alternatives: [120])
            ]);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(source);
        var restored = JsonSerializer.Deserialize<DistrictPlan>(bytes)!;
        using var ecs = new ArchDistrict(restored with
        {
            Residents = [.. restored.Residents.Reverse()],
            Leases = [.. restored.Leases.Reverse()],
            Schedules = [.. restored.Schedules.Reverse()]
        });
        var plain = new District(source);

        var working = Compare(plain, ecs, new WorldMoment(31, 119));
        Assert.Equal(1000, working.Leases.Length);
        Assert.Equal(1000, working.Positions.Length);
        Assert.Equal(new Lease("r0999", "house.3", 250), working.Leases[^1]);
        Assert.Equal(new Position("r0550", "store", "late"), working.Positions[550]);
        Assert.Equal("flat.0", working.Positions[0].Room);

        var study = Compare(plain, ecs, new WorldMoment(31, 120));
        Assert.Equal("studio", study.Positions[0].Room);
        Assert.Equal("studio", study.Positions[550].Room);
        var end = Compare(plain, ecs, new WorldMoment(31, 150));
        Assert.Equal("flat.550", end.Positions[550].Room);
        Compare(plain, ecs, new WorldMoment(30, 1320));
        Assert.Equal(bytes, JsonSerializer.SerializeToUtf8Bytes(source));
    }

    [Theory]
    [InlineData("a", "new", 1)]
    [InlineData("b", "north", 1)]
    [InlineData("b", "east", 0)]
    [InlineData("ghost", "east", 3)]
    public void RejectsImpossibleLeaseAndAllowsCleanRebuild(string actor, string house, int unit)
    {
        var invalid = new DistrictPlan(10, [A, B], [new Lease("a", "north", 1), new Lease(actor, house, unit)], []);
        Assert.Throws<InvalidDataException>(() => new District(invalid));
        Assert.Throws<InvalidDataException>(() => new ArchDistrict(invalid));
        var repaired = invalid with { Leases = [invalid.Leases[0]] };
        using var ecs = new ArchDistrict(repaired);
        var view = Compare(new District(repaired), ecs, new WorldMoment(1, 0));
        Assert.Single(view.Leases);
    }

    [Fact]
    public void AShiftReservesTheWorkerAndAnUnrelatedBookingTakesTheFirstFallback()
    {
        var source = new DistrictPlan(1, [A, B, new Resident("c", "office")], [],
        [
            Lab with { Priority = 100 },
            new Schedule("counter", new(Period.Daily), "store", ["a"], 1050, 60, Shift: true),
            new Schedule("reserve", new(Period.Once, 5), "club", ["c"], 1170, 60, Seat: "window")
        ]);
        var plain = new District(source);
        using var ecs = new ArchDistrict(source);
        var opening = Compare(plain, ecs, new WorldMoment(5, 1080));
        Assert.Equal("store", opening.Positions[0].Room);
        Assert.Equal("south", opening.Positions[1].Room);
        var moved = Compare(plain, ecs, new WorldMoment(5, 1260));
        Assert.All(moved.Positions.Take(2), pos => Assert.Equal("lab", pos.ScheduleId));
        Assert.True(plain.Calendar.OnDay(5).Bookings.Single(b => b.Rule.Id == "lab").Rescheduled);
        Assert.Equal("north", Compare(plain, ecs, new WorldMoment(5, 1320)).Positions[0].Room);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 7200)]
    public void CannotMoveOnlyHalfOfAGroup(bool follows, long protection)
    {
        var plan = new DistrictPlan(1, [A, B with { Following = follows, ProtectedUntil = protection }], [], [Lab]);
        using var ecs = new ArchDistrict(plan);
        Assert.Equal("lab", Assert.Single(ecs.Calendar.OnDay(5).Declined));
        var view = Compare(new District(plan), ecs, new WorldMoment(5, 1080));
        Assert.All(view.Positions, p => Assert.Null(p.ScheduleId));
    }

    private static DistrictView Compare(IDistrictProjection expected, IDistrictProjection actual, WorldMoment at)
    {
        var first = expected.At(at);
        var second = actual.At(at);
        Assert.Equal<Position>(first.Positions, second.Positions);
        Assert.Equal<Lease>(first.Leases, second.Leases);
        return second;
    }
}
