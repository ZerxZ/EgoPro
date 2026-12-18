using System.Collections.Immutable;

namespace EgoPro.Domain;

public sealed record WeeklyPractice(string Partner, int Weekday, string Scene);
public sealed record IdleRoute(int Level, string Place, string Scene);

// 记录空档决定的时钟，不把人物立绘或地点名写入存档。
public sealed record IdleVisit(int Level, long CheckedAt, long NextAt, long StayUntil, bool Out);

public sealed partial record Duelist
{
    public ImmutableDictionary<string, IdleVisit> IdleVisits { get; init; } =
        ImmutableDictionary<string, IdleVisit>.Empty;
}

/// <summary>同一公开场次可按月内多个星期重复。首选和备用时间都必须落在可到达的时段。</summary>
public sealed record DistrictEvent(string Scene, string Place, ImmutableArray<string> Members,
    string Cadence, int FirstDay, int Interval, int Weekday, ImmutableArray<int> Weeks, int Month,
    int Minute, int Fallback, int Priority, string Seat);

/// <summary>工作日与周末的三段公开行程。没有活动的角色仍可在街区相遇。</summary>
public sealed record DistrictRoute(string Id, string? Activity,
    ImmutableArray<string> Weekdays, ImmutableArray<string> Weekends, string? Scene = null,
    int Budget = 0, string Preference = "", int ApplicantAge = 0, int ShiftWage = 0,
    int WalletDp = 0, int DailyIncome = 0)
{
    public ImmutableArray<string> Indoor { get; init; } = ["kitchen", "cards", "lounge"];
    public WeeklyPractice? PracticeWith { get; init; }
    public IdleRoute? Leisure { get; init; }
    public int LivingCost { get; init; }
    public int? WeekendIncome { get; init; }
}
