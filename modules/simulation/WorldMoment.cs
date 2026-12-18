namespace EgoPro.Simulation;

/// <summary>第 1 天是周一。跨日用绝对分钟，避免把同一夜班截成两次结算。</summary>
public readonly record struct WorldMoment(int Day, int Minute)
{
    public const int MinutesPerDay = 1440;
    public const int DaysPerMonth = 30;
    public const int MonthsPerYear = 12;
    public int Weekday => (Day - 1) % 7 + 1;

    public long TotalMinutes
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(Day, 1);
            ArgumentOutOfRangeException.ThrowIfNegative(Minute);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(Minute, MinutesPerDay);
            return (Day - 1L) * MinutesPerDay + Minute;
        }
    }
}
