using System.Collections.Immutable;

namespace EgoPro.Domain;

public sealed record WeeklyPractice(string Partner, int Weekday, string Scene);

/// <summary>工作日与周末的三段公开行程。没有活动的角色仍可在街区相遇。</summary>
public sealed record DistrictRoute(string Id, string? Activity,
    ImmutableArray<string> Weekdays, ImmutableArray<string> Weekends, string? Scene = null,
    int Budget = 0, string Preference = "", int ApplicantAge = 0, int ShiftWage = 0,
    int WalletDp = 0, int DailyIncome = 0)
{
    public ImmutableArray<string> Indoor { get; init; } = ["kitchen", "cards", "lounge"];
    public WeeklyPractice? PracticeWith { get; init; }
    public int LivingCost { get; init; }
    public int? WeekendIncome { get; init; }
}
