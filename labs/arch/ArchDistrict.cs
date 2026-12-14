using Arch.Core;
using EgoPro.Simulation;

namespace EgoPro.WorldLab;

/// <summary>日历是公共的。此实现单独建立 ECS 占用与租户组件，实体句柄不会进入对外结果。</summary>
internal sealed class ArchDistrict : IDistrictProjection, IDisposable
{
    private readonly record struct Address(string Building, int Suite);
    private readonly record struct Person(string Id, string BaseRoom);
    private record struct Attendance(string? Room, string? Schedule);

    private readonly World _world;
    private readonly Dictionary<string, Entity> _actors = new(StringComparer.Ordinal);
    private readonly QueryDescription _locations = new QueryDescription().WithAll<Person, Attendance>();
    private readonly QueryDescription _tenancies = new QueryDescription().WithAll<Person, Address>();
    public DistrictCalendar Calendar { get; }

    public ArchDistrict(DistrictPlan source)
    {
        Calendar = new DistrictCalendar(source);
        _world = World.Create();
        try
        {
            foreach (var resident in source.Residents)
            {
                var entity = _world.Create(new Person(resident.Id, resident.BaseRoom), new Attendance());
                _actors.Add(resident.Id, entity);
            }
            RegisterLeases(source.Leases);
        }
        catch
        {
            _world.Dispose();
            throw;
        }
    }

    private void RegisterLeases(IEnumerable<Lease> leases)
    {
        var addresses = new HashSet<Address>();
        foreach (var claim in leases)
        {
            if (string.IsNullOrWhiteSpace(claim?.BuildingId) || claim.Suite <= 0 ||
                string.IsNullOrWhiteSpace(claim.ResidentId) || !_actors.TryGetValue(claim.ResidentId, out var actor))
                throw new InvalidDataException("租约信息缺失");
            var address = new Address(claim.BuildingId, claim.Suite);
            if (_world.Has<Address>(actor) || !addresses.Add(address))
                throw new InvalidDataException($"租约冲突 {claim.ResidentId}");
            _world.Add(actor, address);
        }
    }

    public DistrictView At(WorldMoment moment)
    {
        long minute = moment.TotalMinutes;
        var day = Calendar.OnDay(moment.Day);
        _world.Query(in _locations, (ref Attendance status) => status = default);
        foreach (var item in day.Bookings)
        {
            if (!item.ActiveAt(minute)) continue;
            foreach (var member in item.Rule.Members)
                _world.Get<Attendance>(_actors[member]) = new Attendance(item.Rule.Room, item.Rule.Id);
        }

        var positions = new List<Position>();
        var leases = new List<Lease>();
        _world.Query(in _locations, (ref Person person, ref Attendance status) =>
            positions.Add(new Position(person.Id, status.Room ?? person.BaseRoom, status.Schedule)));
        _world.Query(in _tenancies, (ref Person person, ref Address address) =>
            leases.Add(new Lease(person.Id, address.Building, address.Suite)));
        return new DistrictView([.. positions.OrderBy(p => p.ResidentId, StringComparer.Ordinal)],
            [.. leases.OrderBy(l => l.ResidentId, StringComparer.Ordinal)]);
    }

    public void Dispose() => _world.Dispose();
}
