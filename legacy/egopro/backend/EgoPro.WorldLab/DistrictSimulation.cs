using Arch.Core;
using EgoPro.Backend;
using EgoPro.Backend.Content;
using Simulation = Arch.Core.World;

namespace EgoPro.WorldLab;

// 每次由同一份隔离快照重建索引。实体句柄不会进入存档或返回给 Godot。
internal sealed class DistrictSimulation : IDisposable
{
    private readonly record struct Resident(string Id);
    private record struct Location(string Room);
    private readonly record struct Duty(bool Unavailable, long LockedUntil, bool Talking);
    private readonly record struct Lease(string Building, int Suite);

    private readonly Simulation _world = Simulation.Create();
    private readonly Dictionary<string, Entity> _residents = new(StringComparer.Ordinal);
    private readonly HashSet<string> _tenants = new(StringComparer.Ordinal);
    private static readonly QueryDescription Occupied = new QueryDescription().WithAll<Resident, Location>();
    private static readonly QueryDescription Leased = new QueryDescription().WithAll<Resident, Lease>();

    internal static DistrictSimulation From(EraRpgSaveData save)
    {
        var district = new DistrictSimulation();
        try
        {
            foreach (var npc in save.Npcs.Where(n => n.IsUnlocked && !n.IsCardSpirit))
            {
                var duty = new Duty(npc.IsFollowingPlayer || npc.AssignedToShop,
                    save.NpcCalendar.ProtectedUntil.GetValueOrDefault(npc.Id),
                    npc.Id == save.SelectedTargetNpcId && npc.CurrentRoomId == save.CurrentRoomId);
                if (!district._residents.TryAdd(npc.Id, district._world.Create(new Resident(npc.Id),
                        new Location(npc.CurrentRoomId), duty)))
                    throw new InvalidDataException($"重复居民 ID {npc.Id}");
            }
            var suites = new HashSet<Lease>();
            foreach (var house in save.Buildings)
            foreach (var (number, npc) in house.Residents)
            {
                var slot = new Lease(house.Id, number);
                if (!district._residents.TryGetValue(npc, out var entity) ||
                    !district._tenants.Add(npc) || !suites.Add(slot))
                    throw new InvalidDataException($"租约冲突 {house.Id}/{number} · {npc}");
                district._world.Add(entity, slot);
            }
            return district;
        }
        catch
        {
            district.Dispose();
            throw;
        }
    }

    // 外部日历选定一个时段后，整组预检再统一移动；失败时无人离开原房间。
    internal bool TryAttend(NpcScheduleRule activity, int day, int seed)
    {
        if (!activity.OccursOn(day, seed)) return false;
        long start = (day - 1L) * 1440 + activity.Start;
        foreach (var id in activity.Members)
        {
            if (!_residents.TryGetValue(id, out var entity)) return false;
            var duty = _world.Get<Duty>(entity);
            if (duty.Unavailable || (_world.Get<Location>(entity).Room != activity.Room &&
                    (duty.Talking || duty.LockedUntil > start))) return false;
        }
        foreach (var id in activity.Members)
            _world.Get<Location>(_residents[id]).Room = activity.Room;
        return true;
    }

    internal SortedDictionary<string, string> Rooms()
    {
        var rooms = new SortedDictionary<string, string>(StringComparer.Ordinal);
        _world.Query(in Occupied, (ref Resident resident, ref Location location) =>
            rooms.Add(resident.Id, location.Room));
        return rooms;
    }

    internal Dictionary<(string Building, int Suite), string> Tenants()
    {
        var homes = new Dictionary<(string, int), string>();
        _world.Query(in Leased, (ref Resident resident, ref Lease lease) =>
            homes.Add((lease.Building, lease.Suite), resident.Id));
        return homes;
    }

    public void Dispose() => _world.Dispose();
}
