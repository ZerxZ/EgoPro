using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public enum NpcVisitStatus { Attending, Completed, Busy, Interrupted, Rescheduled }

// 每个稳定规则 ID 只保存最近一次和累计出席，长期游玩也不会逐日追加占用记录。
public sealed record NpcVisit(int Day, int Start, int End, string Room, string[] Members,
    NpcVisitStatus Status, int CompletedCount)
{
    // 旧存档没有原时刻和席位，首次核对仍按原时刻、地点和成员校验。
    public int? OriginalStart { get; init; }
    public string? Seat { get; init; }
    public int? RequestedAt { get; init; }

    internal bool Matches(NpcScheduleRule rule) =>
        Room == rule.Room && (Seat == null || Seat == rule.Seat) && Members.SequenceEqual(rule.Members) &&
        (OriginalStart ?? Start) == rule.Start && End - Start == rule.End - rule.Start &&
        (Start == rule.Start || rule.FallbackStarts.Contains(Start));
}

public sealed record NpcAttendance(string Rule, int Day, string[] Members);

public sealed class NpcCalendar
{
    public Dictionary<string, NpcVisit> Visits { get; set; } = [];
    public Dictionary<string, long> ProtectedUntil { get; set; } = [];
    public Dictionary<string, NpcIdleCheckpoint> Idle { get; set; } = [];
    public List<NpcAttendance> Recent { get; set; } = [];

    internal static long At(int day, int minute) => (day - 1L) * 1440 + minute;

    internal bool IsAttending(string id) =>
        Visits.Values.Any(v => v.Status == NpcVisitStatus.Attending && v.Members.Contains(id));

    // 按整场占位。到场和已确认的改期优先，新规则不能靠提高优先级抢走已确认的座位。
    internal List<NpcScheduleRule> PlanDay(IEnumerable<NpcScheduleRule> rules, int day, int seed)
    {
        var plan = new List<NpcScheduleRule>();
        var candidates = rules.Where(r => r.OccursOn(day, seed))
            .Select(r => (Rule: r, Visit: CurrentVisit(r.Id, day)))
            .Where(x => x.Visit == null || x.Visit.Status is NpcVisitStatus.Attending or NpcVisitStatus.Rescheduled)
            .OrderByDescending(x => x.Visit?.Status == NpcVisitStatus.Attending)
            .ThenByDescending(x => x.Visit != null)
            .ThenBy(x => x.Visit?.RequestedAt)
            .ThenByDescending(x => x.Rule.Priority)
            .ThenBy(x => x.Rule.Id, StringComparer.Ordinal);
        foreach (var (original, visit) in candidates)
        {
            var rule = visit == null ? original : original.AtStart(visit.Start);
            if (!plan.Any(rule.ConflictsWith)) plan.Add(rule);
        }
        plan.Sort(static (a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : string.CompareOrdinal(a.Id, b.Id));
        return plan;
    }

    internal NpcVisit? CurrentVisit(string id, int day) =>
        Visits.TryGetValue(id, out var visit) && visit.Day == day ? visit : null;
}
