using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Simulation;

namespace EgoPro.World;

public sealed record PublicOuting(string Scene, string Place, ImmutableArray<string> Members, int Day,
    int Minute, bool Delayed);

/// <summary>日历处理周期和抢桌。世界只补充档案中的预约和排班，不让预览写占用或出席。</summary>
internal sealed class OutingCalendar
{
    private readonly DistrictCalendar _calendar;
    private readonly Dictionary<string, DistrictEvent> _rules = new(StringComparer.Ordinal);

    public OutingCalendar(DistrictPlan plan, DistrictRoute[] routes, DistrictEvent[] events)
    {
        var schedules = new List<Schedule>();
        foreach (var route in routes)
            if (route.PracticeWith is { } pair)
                Add(new(pair.Scene, "shop", [route.Id, pair.Partner], "weekly", 1, 1, pair.Weekday,
                    [], 0, 840, 1080, 30, "table_a"));
        foreach (var item in events) Add(item);
        _calendar = new DistrictCalendar(plan with { Schedules = [.. schedules] });

        void Add(DistrictEvent item)
        {
            if (!_rules.TryAdd(item.Scene, item)) throw new CampaignException("error.pack");
            var period = item.Cadence switch
            {
                "once" => Period.Once, "weekly" => Period.Weekly, "monthly" => Period.Monthly,
                "yearly" => Period.Yearly, _ => throw new CampaignException("error.pack")
            };
            foreach (int week in item.Weeks.DefaultIfEmpty())
            {
                var repeat = new Recurrence(period, item.FirstDay, item.Interval, item.Weekday, week, Month: item.Month);
                schedules.Add(new($"{item.Scene}:{week}", repeat, item.Place, item.Members, item.Minute,
                    60, item.Seat, Priority: item.Priority, Alternatives: item.Fallback == 0 ? [] : [item.Fallback]));
            }
        }
    }

    public bool Visits(string place) => _rules.Values.Any(e => e.Place == place);

    public PublicOuting[] OnDay(Duelist player, int day)
    {
        if (_rules.Count == 0) return [];
        var appointments = day == player.Day ? player.Appointments :
            day == (long)player.Day + 1 ? player.Upcoming : day == player.Day - 1 ? player.Previous : [];
        var workers = day == player.Day ? player.Journal.Staff.Today :
            day == player.Day - 1 ? player.Journal.Staff.Yesterday : [];

        // 即使玩家已经错过，本时段也曾预留给他。不能事后把参与者排回原场。
        bool Available(Schedule rule, int minute) =>
            rule.Members.All(player.RivalDecks.ContainsKey) &&
            !appointments.Any(b => b.Minute == minute && rule.Members.Contains(b.RivalId)) &&
            !workers.Any(s => s.Minute == minute && rule.Members.Contains(s.Worker));

        var plan = _calendar.OnDay(day, Available);
        return [.. plan.Bookings.Select(b => new PublicOuting(b.Rule.Id.Split(':')[0], b.Rule.Room,
            b.Rule.Members, day, (int)(b.Start % WorldMoment.MinutesPerDay), b.Rescheduled))];
    }

    public bool Valid(Duelist player, PracticeMemory memory)
    {
        if (memory.Day < 1 || memory.Day > player.Day ||
            memory.Day == player.Day && memory.Minute > player.Clock.Minute ||
            string.IsNullOrEmpty(memory.Scene) || !_rules.TryGetValue(memory.Scene, out var item) ||
            memory.Minute != item.Minute && (item.Fallback == 0 || memory.Minute != item.Fallback)) return false;
        // 档案只保留今天和昨天的班表。更早的记忆仅复查周期，不拿今天的排班倒推。
        if (memory.Day < player.Day - 1)
            return _calendar.OnDay(memory.Day, (rule, _) =>
                rule.Id.StartsWith(item.Scene + ":", StringComparison.Ordinal)).Bookings.Length > 0;
        return OnDay(player, memory.Day).Any(e => e.Minute == memory.Minute && e.Scene == memory.Scene);
    }
}
