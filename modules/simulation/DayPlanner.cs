namespace EgoPro.Simulation;

/// <summary>先兑现固定班次，再分配首选预约。改约只能占用剩余空位。</summary>
internal sealed class DayPlanner(IReadOnlyDictionary<string, Resident> residents,
    Func<Schedule, int, bool>? available)
{
    private readonly List<Booking> _bookings = [];
    private readonly List<Schedule> _waiting = [];

    internal void Add(Schedule rule, long midnight)
    {
        if (Reserve(rule, midnight + rule.Start)) return;
        if (rule.Shift) throw new InvalidDataException($"固定班次冲突 {rule.Id}");
        _waiting.Add(rule);
    }

    internal DayPlan Finish(long midnight)
    {
        var declined = new List<string>();
        foreach (var rule in _waiting.OrderBy(r => r.Start).ThenBy(r => r.Id, StringComparer.Ordinal))
        {
            if (rule.Alternatives.IsDefaultOrEmpty || !rule.Alternatives.Any(t => Reserve(rule, midnight + t)))
                declined.Add(rule.Id);
        }
        return new DayPlan([.. _bookings.OrderBy(b => b.Start).ThenBy(b => b.Rule.Id, StringComparer.Ordinal)],
            [.. declined]);
    }

    private bool Reserve(Schedule rule, long start)
    {
        if (!rule.Shift && available != null && !available(rule, (int)(start % WorldMoment.MinutesPerDay))) return false;
        long end = start + rule.Duration;
        foreach (string id in rule.Members)
        {
            var person = residents[id];
            if (person.Following || (person.ProtectedUntil > start && person.BaseRoom != rule.Room))
                return false;
        }
        foreach (var other in _bookings)
        {
            if (other.End <= start || other.Start >= end) continue;
            bool sameSeat = rule.Seat.Length > 0 && rule.Room == other.Rule.Room && rule.Seat == other.Rule.Seat;
            if (sameSeat || rule.Members.Any(other.Rule.Members.Contains)) return false;
        }
        _bookings.Add(new Booking(rule, start, end));
        return true;
    }
}
