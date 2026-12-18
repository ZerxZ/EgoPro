using System.Collections.Immutable;
using System.Text.Json;
using EgoPro.Simulation;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class CityScaleTests
{
    private static readonly string[] Buildings = ["tushan", "harbor", "academy", "plaza", "terrace", "tower"];

    [Fact]
    public void MultiBuildingThousandLeasesRebuildOutOfOrderAcrossMonthsAndYears()
    {
        const int perBuilding = 200;
        int total = Buildings.Length * perBuilding;
        var residents = ImmutableArray.CreateBuilder<Resident>(total);
        var leases = ImmutableArray.CreateBuilder<Lease>(total);
        for (int b = 0; b < Buildings.Length; b++)
        {
            for (int i = 0; i < perBuilding; i++)
            {
                int index = b * perBuilding + i;
                string id = $"res_{index:D4}";
                int suite = (i / 20 + 1) * 100 + (i % 20 + 1);
                residents.Add(new Resident(id, $"{Buildings[b]}.{suite}"));
                leases.Add(new Lease(id, Buildings[b], suite));
            }
        }

        // 覆盖一次性、隔周、月内第 1/3 个周四、月末/年末周六覆盖、跨午夜固定班次、共享约练与概率日程。
        ImmutableArray<Schedule> schedules =
        [
            new("opening_scout", new(Period.Once, FirstDay: 2), "sky_deck", ["res_0005", "res_0250"], 1050, 60),
            new("morning_shift", new(Period.Daily), "card_shop", ["res_0005"], 540, 180, Shift: true),
            new("overnight_shift", new(Period.Daily), "night_store", ["res_0120"], 1320, 240, Shift: true),
            new("biweekly_tag", new(Period.Weekly, FirstDay: 3, Interval: 2, Weekday: 3), "street_corner",
                ["res_0250"], 960, 60),
            new("thu_first", new(Period.Monthly, Weekday: 4, Week: 1), "star_cafe",
                ["res_0005", "res_0300"], 990, 60, Seat: "booth"),
            new("thu_third", new(Period.Monthly, Weekday: 4, Week: 3), "star_cafe",
                ["res_0005", "res_0300"], 990, 60, Seat: "booth"),
            new("friday_practice", new(Period.Weekly, Weekday: 5), "card_shop",
                ["res_0005", "res_0250"], 1080, 60, Seat: "window", Alternatives: [1170, 1260]),
            new("month_cup", new(Period.Monthly, Weekday: 6, Week: -1), "duel_hall",
                ["res_0005", "res_0250", "res_0700"], 840, 180, Seat: "stage", Priority: 40),
            new("year_exchange", new(Period.Yearly, Weekday: 6, Week: -1, Month: 12), "sky_deck",
                ["res_0005", "res_0250", "res_0700"], 840, 180, Seat: "stage", Priority: 70),
            new("optional_cafe", new(Period.Daily), "star_cafe", ["res_0900"], 600, 60, Chance: 50)
        ];

        var source = new DistrictPlan(41, residents.MoveToImmutable(), leases.MoveToImmutable(), schedules);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(source);
        var restored = JsonSerializer.Deserialize<DistrictPlan>(bytes)!;

        var baseline = new District(source);
        var shuffled = new District(restored with
        {
            Residents = Shuffle(restored.Residents, 101),
            Leases = Shuffle(restored.Leases, 202),
            Schedules = Shuffle(restored.Schedules, 303)
        });

        // 跨月与跨年乱序查询：第 2 年末 -> 第 2 月初 -> 首周 -> 第 2 年初 -> 第 1 年末 -> 月末 -> 再次查询第 2 年末。
        WorldMoment[] probe =
        [
            new(720, 900),
            new(31, 60),
            new(31, 960),
            new(2, 1050),
            new(2, 1110),
            new(361, 990),
            new(356, 900),
            new(18, 990),
            new(30, 1320),
            new(27, 900),
            new(4, 990),
            new(5, 1080),
            new(720, 900)
        ];

        foreach (var moment in probe)
        {
            var left = baseline.At(moment);
            var right = shuffled.At(moment);
            Assert.Equal<Position>(left.Positions, right.Positions);
            Assert.Equal<Lease>(left.Leases, right.Leases);
            Assert.Equal(total, left.Positions.Length);
            Assert.Equal(total, left.Leases.Length);
            Assert.Equal(total, left.Positions.Select(p => p.ResidentId).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(total, left.Leases.Select(l => (l.BuildingId, l.Suite)).Distinct().Count());
        }

        // 核对跨月、跨年关键日程的真实落点。
        Assert.Equal("sky_deck", shuffled.At(new(2, 1050)).Positions[5].Room);
        Assert.Equal("sky_deck", shuffled.At(new(2, 1050)).Positions[250].Room);
        Assert.Equal("tushan.106", shuffled.At(new(2, 1110)).Positions[5].Room);

        Assert.Equal("night_store", shuffled.At(new(31, 60)).Positions[120].Room);
        Assert.Equal("tushan.701", shuffled.At(new(31, 120)).Positions[120].Room);
        Assert.Equal("biweekly_tag", shuffled.At(new(31, 960)).Positions[250].ScheduleId);

        Assert.Equal("month_cup", shuffled.At(new(27, 900)).Positions[700].ScheduleId);
        Assert.Equal("year_exchange", shuffled.At(new(356, 900)).Positions[700].ScheduleId);
        Assert.Equal("year_exchange", shuffled.At(new(720, 900)).Positions[700].ScheduleId);
        Assert.Equal("thu_first", shuffled.At(new(361, 990)).Positions[300].ScheduleId);

        // 跨年窗口整段推进与逐日推进结算完全一致，跨午夜班次不重记。
        var whole = shuffled.Calendar.EndedBetween(new(355, 0), new(362, 0)).ToArray();
        var byDay = Enumerable.Range(355, 7)
            .SelectMany(day => shuffled.Calendar.EndedBetween(new(day, 0), new(day + 1, 0)))
            .ToArray();
        Assert.Equal(whole, byDay);
        Assert.Single(whole, b => b.Rule.Id == "year_exchange");
        Assert.DoesNotContain(whole, b => b.Rule.Id == "month_cup");
        Assert.Equal(7, whole.Count(b => b.Rule.Id == "overnight_shift"));
    }

    [Fact]
    public void RejectsDuplicateSuiteInSameBuildingWhileAllowingSameSuiteNumberInAnotherBuilding()
    {
        var residents = Enumerable.Range(0, 1002)
            .Select(n => new Resident($"tenant_{n:D4}", $"home.{n}"))
            .ToImmutableArray();
        var validLeases = Enumerable.Range(0, 1002)
            .Select(n => new Lease($"tenant_{n:D4}", Buildings[n % Buildings.Length], n / Buildings.Length + 201))
            .ToImmutableArray();

        // 不同楼栋允许使用相同的 201 房号。
        var multiBuilding = new District(new DistrictPlan(7, residents, validLeases, []));
        var view = multiBuilding.At(new(1, 540));
        Assert.Equal(Buildings.Length, view.Leases.Count(l => l.Suite == 201));

        // 同楼同房号冲突必须被拒绝，即使藏在千户租约中间。
        var duplicateSuite = validLeases.SetItem(500, new Lease("tenant_0500", validLeases[0].BuildingId, validLeases[0].Suite));
        Assert.Throws<InvalidDataException>(() => new District(new DistrictPlan(7, residents, duplicateSuite, [])));

        // 同一居民跨楼栋持两份租约同样必须被拒绝。
        var duplicateResident = validLeases.SetItem(600, new Lease("tenant_0000", "annex", 999));
        Assert.Throws<InvalidDataException>(() => new District(new DistrictPlan(7, residents, duplicateResident, [])));

        // 无效房号与空楼栋名必须被拒绝。
        Assert.Throws<InvalidDataException>(() =>
            new District(new DistrictPlan(7, residents, validLeases.SetItem(10, new Lease("tenant_0010", "tushan", 0)), [])));
        Assert.Throws<InvalidDataException>(() =>
            new District(new DistrictPlan(7, residents, validLeases.SetItem(10, new Lease("tenant_0010", " ", 305)), [])));
    }

    [Fact]
    public void SharedAppointmentsQueueFallbacksByStartTimeAndNeverSplitProtectedMembers()
    {
        ImmutableArray<Resident> residents =
        [
            new("a", "tushan.202"),
            new("b", "tushan.203"),
            new("c", "harbor.202"),
            new("d", "harbor.203"),
            new("e", "harbor.204")
        ];
        ImmutableArray<Lease> leases =
        [
            new("a", "tushan", 202),
            new("b", "tushan", 203),
            new("c", "harbor", 202),
            new("d", "harbor", 203),
            new("e", "harbor", 204)
        ];
        ImmutableArray<Schedule> schedules =
        [
            new("a_shift", new(Period.Daily), "card_shop", ["a"], 1050, 60, Shift: true),
            new("stage_talk", new(Period.Once, FirstDay: 5), "duel_hall", ["c"], 1020, 60, Priority: 80),
            new("study_pair", new(Period.Weekly, Weekday: 5), "card_shop", ["c", "d"],
                1020, 60, Seat: "table_1", Alternatives: [1170, 1260]),
            new("friday_pair", new(Period.Weekly, Weekday: 5), "card_shop", ["a", "b"],
                1080, 60, Seat: "table_1", Alternatives: [1170, 1260]),
            new("cafe_solo", new(Period.Weekly, Weekday: 5), "star_cafe", ["e"],
                1170, 60, Seat: "table_1")
        ];

        var plan = new DistrictPlan(19, residents, leases, schedules);
        var regular = new District(plan);
        var reordered = new District(plan with
        {
            Residents = Shuffle(residents, 11),
            Leases = Shuffle(leases, 22),
            Schedules = Shuffle(schedules, 33)
        });

        var day5 = reordered.Calendar.OnDay(5);
        Assert.Equal<Booking>(regular.Calendar.OnDay(5).Bookings, day5.Bookings);
        Assert.Empty(day5.Declined);

        // 较早原定开始的 study_pair 先拿到 1170 的 table_1，friday_pair 顺延至 1260；不同房间的同名座位互不干扰。
        var study = day5.Bookings.Single(b => b.Rule.Id == "study_pair");
        var friday = day5.Bookings.Single(b => b.Rule.Id == "friday_pair");
        var cafe = day5.Bookings.Single(b => b.Rule.Id == "cafe_solo");
        Assert.True(study.Rescheduled);
        Assert.True(friday.Rescheduled);
        Assert.False(cafe.Rescheduled);
        Assert.Equal(new WorldMoment(5, 1170).TotalMinutes, study.Start);
        Assert.Equal(new WorldMoment(5, 1260).TotalMinutes, friday.Start);

        var at1170 = reordered.At(new(5, 1170));
        Assert.Equal(5, at1170.Positions.Select(p => p.ResidentId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal("card_shop", at1170.Positions.Single(p => p.ResidentId == "c").Room);
        Assert.Equal("card_shop", at1170.Positions.Single(p => p.ResidentId == "d").Room);
        Assert.Equal("star_cafe", at1170.Positions.Single(p => p.ResidentId == "e").Room);
        Assert.Equal("tushan.202", at1170.Positions.Single(p => p.ResidentId == "a").Room);

        var at1260 = reordered.At(new(5, 1260));
        Assert.Equal("friday_pair", at1260.Positions.Single(p => p.ResidentId == "a").ScheduleId);
        Assert.Equal("friday_pair", at1260.Positions.Single(p => p.ResidentId == "b").ScheduleId);

        // 若共享预约中任一成员处于跨过所有备用时刻的停留保护，整组取消，不得只移动另一名成员。
        long protectEnd = new WorldMoment(5, 1320).TotalMinutes;
        var guarded = new District(plan with
        {
            Residents = residents.SetItem(1, residents[1] with { ProtectedUntil = protectEnd })
        });
        Assert.Equal("friday_pair", Assert.Single(guarded.Calendar.OnDay(5).Declined));
        Assert.Null(guarded.At(new(5, 1260)).Positions.Single(p => p.ResidentId == "a").ScheduleId);
        Assert.Null(guarded.At(new(5, 1260)).Positions.Single(p => p.ResidentId == "b").ScheduleId);
    }

    private static ImmutableArray<T> Shuffle<T>(ImmutableArray<T> source, int seed)
    {
        var copy = source.ToArray();
        var rng = new Random(seed);
        for (int i = copy.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return [.. copy];
    }
}
