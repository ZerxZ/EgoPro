using System.Diagnostics;
using EgoPro.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.WorldLab;

/// <summary>同一批业务 ID、日程与时刻，对比两种实现完整返回位置和租约的成本。</summary>
public sealed class ProjectionCostTests(ITestOutputHelper log)
{
    [Fact]
    public void CompareThirtyDaysOfTwelveHundredHouseholds()
    {
        const int households = 1200;
        int[] periods = [540, 840, 1080];
        var plan = new DistrictPlan(29,
            [.. Enumerable.Range(0, households).Select(n => new Resident($"r{n:D4}", $"home.{n}"))],
            [.. Enumerable.Range(0, households).Select(n => new Lease($"r{n:D4}", $"house.{n / 200}", n % 200 + 1))],
            [.. Enumerable.Range(0, 120).Select(n => new Schedule($"shift.{n}", new(Period.Daily),
                $"counter.{n / 3}", [$"r{n:D4}"], periods[n % 3], 180, Shift: true))]);
        var plain = new District(plan);
        using var arch = new ArchDistrict(plan);
        WorldMoment[] month = [.. Enumerable.Range(346, 30)
            .SelectMany(day => periods.Select(t => new WorldMoment(day, t)))];

        // 先做预热与逐帧对照。断言、构造、日志与排序样本不计入测量。
        foreach (var time in month)
        {
            var a = plain.At(time);
            var b = arch.At(time);
            Assert.Equal<Position>(a.Positions, b.Positions);
            Assert.Equal<Lease>(a.Leases, b.Leases);
        }

        var baseline = new List<Sample>();
        var experiment = new List<Sample>();
        for (int i = 0; i < 7; i++)
        {
            if (i % 2 == 0) baseline.Add(Measure(plain, month));
            experiment.Add(Measure(arch, month));
            if (i % 2 != 0) baseline.Add(Measure(plain, month));
        }
        Report("District", baseline);
        Report("ArchDistrict", experiment);
    }

    private readonly record struct Sample(double Time, long Bytes);

    private static Sample Measure(IDistrictProjection district, WorldMoment[] month)
    {
        long start = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        foreach (var time in month) district.At(time);
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        return new(Stopwatch.GetElapsedTime(start).TotalMilliseconds / month.Length, bytes / month.Length);
    }

    private void Report(string name, List<Sample> samples)
    {
        int mid = samples.Count / 2;
        log.WriteLine($"{name} | {samples.OrderBy(s => s.Time).ElementAt(mid).Time:F3} ms/query | " +
            $"{samples.OrderBy(s => s.Bytes).ElementAt(mid).Bytes} managed bytes/query");
    }
}
