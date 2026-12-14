namespace EgoPro.Backend.Content;

public sealed record NpcScheduleRule(
    string Id, IReadOnlyList<string> Members, string Room, string Seat, string Label,
    string Period, int FirstDay, int Interval, int Month, int Day, int Week, int Weekday,
    int Start, int End, int Priority, int Chance)
{
    public IReadOnlyList<int> FallbackStarts { get; init; } = [];

    internal NpcScheduleRule AtStart(int start) =>
        start == Start ? this : this with { Start = start, End = start + (End - Start) };

    public bool OccursOn(int worldDay, int worldSeed)
    {
        if (worldDay < FirstDay || Chance == 0) return false;
        int d = worldDay - 1, first = FirstDay - 1;
        bool matches = Period switch
        {
            "once" => d == first,
            "daily" => (d - first) % Interval == 0,
            "weekly" => (d / 7 - first / 7) % Interval == 0 && d % 7 + 1 == Weekday,
            "monthly" => (d / 30 - first / 30) % Interval == 0 && MatchesMonthDay(d),
            "yearly" => (d / 360 - first / 360) % Interval == 0 && d / 30 % 12 + 1 == Month && MatchesMonthDay(d),
            _ => false,
        };
        return matches && (Chance == 100 || Draw(worldDay, worldSeed) < Chance);
    }

    private bool MatchesMonthDay(int d)
    {
        int date = d % 30 + 1;
        if (Day != 0) return date == Day;
        return d % 7 + 1 == Weekday && (Week == -1 ? date + 7 > 30 : (date - 1) / 7 + 1 == Week);
    }

    // 每个候选只取一个固定结果，查询、热载和读档不推进世界随机流。
    private int Draw(int day, int seed)
    {
        unchecked
        {
            uint hash = 2166136261u ^ (uint)seed;
            foreach (char ch in Id) hash = (hash ^ ch) * 16777619u;
            hash = (hash ^ (uint)day) * 16777619u;
            return (int)((hash ^ (hash >> 16)) % 100);
        }
    }

    internal bool ConflictsWith(NpcScheduleRule other) =>
        Start < other.End && other.Start < End &&
        ((Seat.Length > 0 && Room == other.Room && Seat == other.Seat) ||
            Members.Any(member => other.Members.Contains(member, StringComparer.OrdinalIgnoreCase)));
}
