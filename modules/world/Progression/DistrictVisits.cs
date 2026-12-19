using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Simulation;

namespace EgoPro.World;

public sealed record StreetVisitor(string Id, string Place, string? Activity, string? Scene, bool OnDuty = false, bool Practicing = false);
public sealed record HousingApplicant(string Id, int Age, int HomeWeekday, int HomeMinute, bool Returning);
public sealed record NeighborhoodView(string Place, int Minute, int? NextMinute, int Weekday, ImmutableArray<StreetVisitor> Visitors)
{
    public ImmutableArray<HousingApplicant> Applicants { get; init; } = [];
    public ImmutableArray<PracticeInvitation> Invitations { get; init; } = [];
    public PracticeInvitation? Invite => Invitations.FirstOrDefault();

    public bool CanMeetForRent(Duelist player, string id)
    {
        if (Place is not ("apartment" or "shop" or "street") || !HasVisitor(id))
            return false;
        bool leased = player.Tenancy.Leases.Any(l => l.Tenant == id);
        if (Place == "apartment")
            return leased || player.Tenancy.Arrears.ContainsKey(id) && RentAccounts.Payable(player, id) > 0;
        // 退租后不再返家，让住户在下一次自然相遇时提出补交。试牌到点时先赴约。
        return !leased && player.Tenancy.Arrears.ContainsKey(id) &&
            !(Invite?.RivalId == id && Invite.Due(player.Clock)) && RentAccounts.Payable(player, id) > 0;
    }

    private bool HasVisitor(string id)
    {
        foreach (var v in Visitors)
            if (v.Place == Place && !v.OnDuty && !v.Practicing && v.Id == id) return true;
        return false;
    }
}

/// <summary>按本档租约选取居民的基础房间。有公开行程时由日历决定实际位置。</summary>
internal sealed partial class DistrictVisits
{
    private static ImmutableArray<int> Times => DistrictClock.Periods;
    private readonly DistrictPlan _plan;
    private readonly IReadOnlyDictionary<string, LocalApplicant> _neighbors;
    private readonly LocalApplicant[] _sortedNeighbors;
    private readonly Dictionary<string, DistrictRoute> _routes;
    private readonly DistrictRoute[] _applicants;
    private string? _projectedStoryTenants;
    private District? _district;

    public DistrictVisits(DistrictRoute[] routes, bool apartments, string? practiceRival = null,
        DistrictEvent[]? outings = null, IReadOnlyDictionary<string, LocalApplicant>? neighbors = null)
    {
        _neighbors = apartments && neighbors != null ? neighbors : ImmutableDictionary<string, LocalApplicant>.Empty;
        _sortedNeighbors = [.. _neighbors.Values.OrderBy(n => n.Route.Id, StringComparer.Ordinal)];
        _routes = routes.ToDictionary(r => r.Id, StringComparer.Ordinal);
        _partner = practiceRival == null ? null : _routes.GetValueOrDefault(practiceRival);
        _applicants = apartments ? routes.Where(r => r.ApplicantAge is >= 18 and <= 120 &&
            r.Id != "harbor_collector" && (r.Activity != null || r.Scene != null)).ToArray() : [];
        _plan = new DistrictPlan(0, [.. routes.Select(r =>
            new Simulation.Resident(r.Id, "away"))], [], [.. routes.SelectMany(Expand)]);
        _outings = new OutingCalendar(_plan, routes, outings ?? []);
    }

    private static bool CanApply(Duelist player, DistrictRoute route) =>
        route.Preference != "deck" || player.RivalDecks.ContainsKey(route.Id);

    public bool CanVisitApartments(Duelist player) => _neighbors.Count > 0 || _applicants.Any(r => CanApply(player, r));

    // 只缓存当前剧情住户对应的基础日历。街坊固定按时段作息在本人楼栋出勤或返家，不重复展开千条日历规则。
    private District Project(IReadOnlyDictionary<string, ApartmentLease> leases)
    {
        string key = string.Join('|', _plan.Residents.Where(p => leases.ContainsKey(p.Id)).Select(p => p.Id));
        if (_district != null && _projectedStoryTenants == key) return _district;
        _district = new District(_plan with
        {
            Residents = [.. _plan.Residents.Select(person =>
                leases.ContainsKey(person.Id) ? person with { BaseRoom = "apartment" } : person)],
            Leases = [.. _plan.Residents.Where(p => leases.ContainsKey(p.Id)).Select(p =>
            {
                var l = leases[p.Id];
                return new Lease(l.Tenant, l.Building == 0 ? "tushan" : $"annex_{l.Building}", l.Suite);
            })]
        });
        _projectedStoryTenants = key;
        return _district;
    }

    private static IEnumerable<Schedule> Expand(DistrictRoute route)
    {
        for (int i = 0; i < Times.Length; i++)
        {
            int start = Times[i];
            int duration = (i + 1 < Times.Length ? Times[i + 1] : WorldMoment.MinutesPerDay) - start;
            bool daily = route.Weekdays[i] == route.Weekends[i];
            for (int weekday = daily ? 0 : 1; weekday <= (daily ? 0 : 7); weekday++)
            {
                string room = weekday >= 6 ? route.Weekends[i] : route.Weekdays[i];
                if (room == "away") continue;
                var repeat = daily ? new Recurrence(Period.Daily) : new Recurrence(Period.Weekly, Weekday: weekday);
                yield return new Schedule($"{route.Id}_{i}_{weekday}", repeat, room, [route.Id], start, duration);
            }
        }
    }

    public static bool ValidMinute(int minute) => Times.Contains(minute);

    public bool Busy(Duelist player, string activity) =>
        _routes.TryGetValue(ShopRoster.Attending(player), out var route) && route.Activity == activity;

    // 随人走的活动取当天实际行程。固定地点活动与无地点的内容包不需要虚构一名居民。
    public DistrictClock? Locate(Duelist player, Activity activity)
    {
        if (activity.Place != "") return player.Clock with { Place = activity.Place, Building = 0 };
        if (!_routes.Values.Any(r => r.Activity == activity.Id)) return player.Clock;
        var leases = LeasesByTenant(player.Tenancy.Leases);
        foreach (var minute in Times)
        {
            if (minute < player.Clock.Minute) continue;
            var slot = player.Clock with { Minute = minute };
            var visit = StoryVisitors(player with { Clock = slot }, leases, allBuildings: true)
                .FirstOrDefault(v => v.Activity == activity.Id);
            if (visit == null) continue;
            int building = visit.Place == "apartment" && leases.TryGetValue(visit.Id, out var lease)
                ? lease.Building : 0;
            return slot with { Place = visit.Place, Building = building };
        }
        return null;
    }

    public bool OnSite(Duelist player, Activity activity) =>
        activity.Place != "" ? player.Clock.Place == activity.Place :
        !_routes.Values.Any(r => r.Activity == activity.Id) ||
        At(player).Visitors.Any(v => v.Activity == activity.Id && v.Place == player.Clock.Place);

    public static bool Valid(DistrictClock clock) => clock is { Place: "home" or "shop" or "street" or "apartment" or "cafe" or "harbor", Building: >= 0 } &&
        (clock.Building == 0 || clock.Place == "apartment") &&
        ValidMinute(clock.Minute);

    public static int? Next(int minute)
    {
        int next = Times.IndexOf(minute) + 1;
        return next > 0 && next < Times.Length ? Times[next] : null;
    }

    // 仅用公开行程预测未来七天。公开到店不含值班、试牌或在家，且不代表会购买。
    public (int Day, int Minute)? NextShopVisit(Duelist player, string id)
    {
        if (!_routes.TryGetValue(id, out var route) || route.Budget <= 0) return null;
        for (int offset = 0; offset <= 7 && offset <= int.MaxValue - player.Day; offset++)
        {
            int day = player.Day + offset;
            var events = _outings.OnDay(player, day);
            var places = (day - 1) % 7 >= 5 ? route.Weekends : route.Weekdays;
            var booking = offset switch { 0 => player.Appointments.FirstOrDefault(b => b.RivalId == id), 1 => player.Upcoming.FirstOrDefault(b => b.RivalId == id), _ => null };
            for (int slot = 0; slot < Times.Length; slot++)
            {
                int minute = Times[slot];
                if (places[slot] != "shop" || booking?.Reserves(id, minute) == true ||
                    events.Any(e => e.Minute == minute && e.Members.Contains(id))) continue;
                if (offset == 0 && (minute < player.Clock.Minute || player.Journal.Today.Any(
                    row => row.Buyer == id && row.Minute == minute))) continue;
                return (day, minute);
            }
        }
        return null;
    }

    public string? Companion(Duelist player, string activity) =>
        At(player).Visitors.FirstOrDefault(v => v.Place == player.Clock.Place && v.Activity == activity)?.Id;

    public NeighborhoodView At(Duelist player, string? occupied = null) => ProjectVisits(player, occupied);

    private static Dictionary<string, ApartmentLease> LeasesByTenant(ImmutableArray<ApartmentLease> leases)
    {
        var map = new Dictionary<string, ApartmentLease>(leases.Length, StringComparer.Ordinal);
        foreach (var lease in leases) map[lease.Tenant] = lease;
        return map;
    }

    private ImmutableArray<StreetVisitor>.Builder StoryVisitors(Duelist player,
        IReadOnlyDictionary<string, ApartmentLease> leases, bool allBuildings,
        out string worker, out WorldMoment moment, string? occupied = null)
    {
        var clock = player.Clock;
        moment = new WorldMoment(player.Day, clock.Minute);
        var view = Project(leases).At(moment);
        worker = ShopRoster.Attending(player, occupied);
        var events = _outings.OnDay(player, player.Day);
        var visitors = ImmutableArray.CreateBuilder<StreetVisitor>();
        foreach (var position in view.Positions)
        {
            string id = position.ResidentId;
            // 只有实际到岗才取代空档或在家状态。公开预约不会变成值班。
            if (worker == id && position.ScheduleId == null)
                visitors.Add(new(id, "shop", null, null, OnDuty: true));
            else if (position.ScheduleId == null && player.Appointments.FirstOrDefault(b => b.Reserves(id, clock.Minute)) is { } appointment)
                visitors.Add(new(id, appointment.Place, _routes[id].Activity, _routes[id].Scene));
            else if (events.FirstOrDefault(e => e.Minute == clock.Minute && e.Members.Contains(id)) is { } outing)
                visitors.Add(new(id, outing.Place, null, outing.Scene, Practicing: true));
            else if (position.Room == "away" && player.Housemates.ContainsKey(id))
                visitors.Add(new(id, "home", null, null));
            else if (position.Room == "away" && player.IdleVisits.GetValueOrDefault(id)?.Out == true &&
                _routes[id].Leisure is { } walk && FreeForWalk(player, _routes[id]))
                visitors.Add(new(id, walk.Place, null, walk.Scene));
            else if (position.Room != "away" && (position.Room != "apartment" || allBuildings ||
                leases.GetValueOrDefault(id)?.Building == clock.Building))
                visitors.Add(new(id, position.Room, _routes[id].Activity, _routes[id].Scene));
        }
        return visitors;
    }

    private ImmutableArray<StreetVisitor>.Builder StoryVisitors(Duelist player,
        IReadOnlyDictionary<string, ApartmentLease> leases, bool allBuildings) =>
        StoryVisitors(player, leases, allBuildings, out _, out _);

    // 信件可指向其他楼的住户。现场交谈与签约仍只认当前楼栋。
    private NeighborhoodView ProjectVisits(Duelist player, string? occupied = null)
    {
        var clock = player.Clock;
        var leases = LeasesByTenant(player.Tenancy.Leases);
        var visitors = StoryVisitors(player, leases, allBuildings: false, out string worker, out var moment, occupied);
        int slot = Times.IndexOf(clock.Minute);
        if (slot >= 0 && _neighbors.Count > 0)
        {
            List<string>? atHome = null;
            foreach (var lease in player.Tenancy.Leases)
            {
                if (lease.Building != clock.Building || !_neighbors.TryGetValue(lease.Tenant, out var local))
                    continue;
                var schedule = moment.Weekday >= 6 ? local.Route.Weekends : local.Route.Weekdays;
                if (schedule[slot] != "away") continue;
                (atHome ??= []).Add(lease.Tenant);
            }
            if (atHome != null)
            {
                atHome.Sort(StringComparer.Ordinal);
                foreach (string id in atHome) visitors.Add(new(id, "apartment", null, null));
            }
        }
        // 街坊退租后只在主楼柜台办理旧账，不能再敲原房间的门。
        if (clock is { Place: "apartment", Building: 0, Minute: 540 })
            foreach (var id in player.Tenancy.Arrears.Keys.Order(StringComparer.Ordinal))
                if (_neighbors.ContainsKey(id) && !leases.ContainsKey(id) && RentAccounts.Payable(player, id) > 0)
                    visitors.Add(new(id, "apartment", null, null));
        return new NeighborhoodView(clock.Place, clock.Minute, Next(clock.Minute), moment.Weekday,
            visitors.ToImmutable())
        {
            Invitations = InvitationsFor(player),
            Applicants = [.. _applicants.Where(r => CanApply(player, r) && !player.Housemates.ContainsKey(r.Id))
                .Select(r => HomeVisit(r, moment, player, worker, leases, isNeighbor: false)),
                .. LocalApplications(player, moment, leases)]
        };
    }

    private IEnumerable<HousingApplicant> LocalApplications(Duelist player, WorldMoment now,
        IReadOnlyDictionary<string, ApartmentLease> leases)
    {
        if (_neighbors.Count == 0) yield break;
        foreach (var neighbor in _sortedNeighbors)
        {
            string id = neighbor.Route.Id;
            if (leases.ContainsKey(id) || player.Tenancy.Arrears.ContainsKey(id))
                yield return HomeVisit(neighbor.Route, now, player, "", leases, isNeighbor: true);
        }
        foreach (var offer in ApartmentRent.LocalOffers(player, _neighbors))
            yield return HomeVisit(offer.Route, now, player, "", leases, isNeighbor: true);
    }

    // 当前时段按实际出勤，今天余下时段按已排的班。视野内没有空档就不承诺返家时间。
    private HousingApplicant HomeVisit(DistrictRoute route, WorldMoment now, Duelist player, string worker,
        IReadOnlyDictionary<string, ApartmentLease> leases, bool isNeighbor)
    {
        int start = Times.IndexOf(now.Minute);
        for (int step = start; step <= start + Times.Length * 7; step++)
        {
            int weekday = (now.Weekday - 1 + step / Times.Length) % 7 + 1;
            int slot = step % Times.Length;
            if ((weekday >= 6 ? route.Weekends : route.Weekdays)[slot] != "away") continue;
            if (!isNeighbor)
            {
                if (step == start && worker == route.Id) continue;
                if (now.Day <= int.MaxValue - step / Times.Length &&
                    _outings.OnDay(player, now.Day + step / Times.Length).Any(e =>
                        e.Minute == Times[slot] && e.Members.Contains(route.Id))) continue;
                if (step < Times.Length && player.Reserved(route.Id, Times[slot])) continue;
                if (step / Times.Length == 1 && player.Upcoming.Any(b => b.Reserves(route.Id, Times[slot]))) continue;
                if (step > start && step < Times.Length && player.Journal.Staff.Today.Any(shift =>
                    shift.Minute == Times[slot] && shift.Worker == route.Id && shift.Status == ShiftStatus.Pending))
                    continue;
            }
            leases.TryGetValue(route.Id, out var lease);
            return new(route.Id, route.ApplicantAge, weekday, Times[slot],
                lease == null || lease.IsFree || step / Times.Length < lease.EndDay - player.Day);
        }
        return new(route.Id, route.ApplicantAge, 0, 0, false);
    }
}
