using System.Collections.Immutable;

namespace EgoPro.Simulation;

/// <summary>基础投影不保存历史实体。同一输入可独立查询未来与过去的任意时刻。</summary>
public sealed class District : IDistrictProjection
{
    private readonly Resident[] _residents;
    private readonly ImmutableArray<Lease> _leases;
    public DistrictCalendar Calendar { get; }

    public District(DistrictPlan plan)
    {
        Calendar = new DistrictCalendar(plan);
        _residents = plan.Residents.OrderBy(person => person.Id, StringComparer.Ordinal).ToArray();
        var tenants = new HashSet<string>(plan.Residents.Select(p => p.Id), StringComparer.Ordinal);
        var homes = new HashSet<(string, int)>();
        foreach (var lease in plan.Leases)
            if (string.IsNullOrWhiteSpace(lease?.BuildingId) || lease.Suite < 1 ||
                !tenants.Remove(lease.ResidentId) || !homes.Add((lease.BuildingId, lease.Suite)))
                throw new InvalidDataException($"租约重复或无效 {lease?.ResidentId}");
        _leases = [.. plan.Leases.OrderBy(l => l.ResidentId, StringComparer.Ordinal)];
    }

    public DistrictView At(WorldMoment moment)
    {
        long minute = moment.TotalMinutes;
        var active = new Dictionary<string, Schedule>(StringComparer.Ordinal);
        foreach (var item in Calendar.OnDay(moment.Day).Bookings)
            if (item.ActiveAt(minute))
                foreach (string id in item.Rule.Members)
                    active.Add(id, item.Rule);

        var positions = ImmutableArray.CreateBuilder<Position>(_residents.Length);
        foreach (var person in _residents)
        {
            active.TryGetValue(person.Id, out var appointment);
            positions.Add(new Position(person.Id, appointment?.Room ?? person.BaseRoom, appointment?.Id));
        }
        return new DistrictView(positions.MoveToImmutable(), _leases);
    }
}
