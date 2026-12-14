using System.Collections.Immutable;

namespace EgoPro.Simulation;

/// <summary>按时刻查询的只读视图。重复查询或逆时预览不会修改日程及租约。</summary>
public interface IDistrictProjection
{
    DistrictCalendar Calendar { get; }
    DistrictView At(WorldMoment moment);
}

public sealed record DistrictView(ImmutableArray<Position> Positions, ImmutableArray<Lease> Leases);
public sealed record Position(string ResidentId, string Room, string? ScheduleId);

/// <summary>Start 和 End 是从第 1 天零时开始的绝对分钟，包含开始而不含结束。</summary>
public sealed record Booking(Schedule Rule, long Start, long End)
{
    public bool ActiveAt(long minute) => minute >= Start && minute < End;
    public bool Rescheduled => Start % WorldMoment.MinutesPerDay != Rule.Start;
}

public sealed record DayPlan(ImmutableArray<Booking> Bookings, ImmutableArray<string> Declined);
