using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using static EgoPro.Simulation.WorldMoment;

namespace EgoPro.Simulation;

/// <summary>同一份规则按世界日展开。排序、抽取与系统时钟或居民遍历顺序无关。</summary>
public sealed class DistrictCalendar
{
    private readonly Dictionary<string, Resident> _residents;
    private readonly Schedule[] _rules;
    private readonly int _seed;

    public DistrictCalendar(DistrictPlan plan)
    {
        _residents = PlanRequirements.Validate(plan);
        _seed = plan.Seed;
        _rules = plan.Schedules.OrderByDescending(r => r.Shift).ThenByDescending(r => r.Priority)
            .ThenBy(r => r.Id, StringComparer.Ordinal).ToArray();
    }

    /// <summary>包含前一天延续到当天的夜班。不可移动的班次冲突会明确报错。</summary>
    public DayPlan OnDay(int day) => OnDay(day, null);

    /// <summary>外部已确认的预约只占指定日期的时段。首选和改期均复查，不改变基础日历。</summary>
    public DayPlan OnDay(int day, Func<Schedule, int, bool>? available)
    {
        long midnight = new WorldMoment(day, 0).TotalMinutes;
        var agenda = new DayPlanner(_residents, available);
        if (day > 1)
            foreach (var rule in _rules)
                if (rule.Shift && rule.Start + rule.Duration > MinutesPerDay && rule.Repeat.Matches(day - 1))
                    agenda.Add(rule, midnight - MinutesPerDay);
        foreach (var rule in _rules)
            if (rule.Repeat.Matches(day) && Accepted(rule, day))
                agenda.Add(rule, midnight);
        return agenda.Finish(midnight);
    }

    /// <summary>遍历上一次推进之后、本次截止时刻及之前结束的约定。跨日班次只返回一次。</summary>
    public IEnumerable<Booking> EndedBetween(WorldMoment after, WorldMoment through)
    {
        long first = after.TotalMinutes, last = through.TotalMinutes;
        ArgumentOutOfRangeException.ThrowIfLessThan(last, first, nameof(through));
        for (long day = after.Day; day <= through.Day; day++)
        {
            long midnight = (day - 1) * MinutesPerDay;
            if (midnight >= last) yield break;
            foreach (var booking in OnDay((int)day).Bookings.OrderBy(item => item.End))
            {
                if (booking.End > midnight + MinutesPerDay) continue;
                if (booking.End > first && booking.End <= last) yield return booking;
            }
        }
    }

    private bool Accepted(Schedule rule, int day)
    {
        if (rule.Chance == 100) return true;
        if (rule.Chance == 0) return false;
        string key = FormattableString.Invariant($"{_seed}/{day}/{rule.Id}");
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return BinaryPrimitives.ReadUInt32LittleEndian(hash) % 100 < rule.Chance;
    }
}
