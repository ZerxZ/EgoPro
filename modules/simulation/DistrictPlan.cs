using System.Collections.Immutable;

namespace EgoPro.Simulation;

/// <summary>输入只包含业务 ID 和世界时间，允许打乱加载次序后重建。</summary>
public sealed record DistrictPlan(int Seed, ImmutableArray<Resident> Residents,
    ImmutableArray<Lease> Leases, ImmutableArray<Schedule> Schedules);

public sealed record Resident(string Id, string BaseRoom, bool Following = false, long ProtectedUntil = 0);
public sealed record Lease(string ResidentId, string BuildingId, int Suite);

/// <summary>固定班次可跨午夜。可选活动若冲突，只尝试当日的备用时刻。</summary>
public sealed record Schedule(string Id, Recurrence Repeat, string Room, ImmutableArray<string> Members,
    int Start, int Duration, string Seat = "", bool Shift = false, int Priority = 0,
    int Chance = 100, ImmutableArray<int> Alternatives = default)
{
    public ImmutableArray<int> Alternatives { get; init; } = Alternatives.IsDefault ? [] : Alternatives;
}
