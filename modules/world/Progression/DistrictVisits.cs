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
        // 退租后不再返家，让住户在下一次自然相遇时提出补交。试牌到点时先赴约。
        if (Place != "apartment" && (Place is not ("shop" or "street") ||
            !player.Tenancy.Arrears.ContainsKey(id) || player.Tenancy.Leases.Any(l => l.Tenant == id) ||
            Invite?.RivalId == id && Invite.Due(player.Clock) || RentAccounts.Payable(player, id) == 0))
            return false;
        return Visitors.Any(v => v.Id == id && v.Place == Place && !v.OnDuty && !v.Practicing);
    }
}

/// <summary>按本档租约选取居民的基础房间。有公开行程时由日历决定实际位置。</summary>
internal sealed partial class DistrictVisits
{
    private static ImmutableArray<int> Times => DistrictClock.Periods;
    private readonly DistrictPlan _plan;
    private readonly Dictionary<string, DistrictRoute> _routes;
    private readonly DistrictRoute[] _applicants;
    private ImmutableArray<ApartmentLease> _projected;
    private District? _district;

    public DistrictVisits(DistrictRoute[] routes, bool apartments, string? practiceRival = null,
        DistrictEvent[]? outings = null)
    {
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

    public bool CanVisitApartments(Duelist player) => _applicants.Any(r => CanApply(player, r));

    // 只缓存当前租约对应的日历。多人入住不需要为每一种房间组合创建日历。
    private District Project(ImmutableArray<ApartmentLease> leases)
    {
        if (_district != null && _projected == leases) return _district;
        var tenants = leases.Select(l => l.Tenant).ToHashSet(StringComparer.Ordinal);
        _district = new District(_plan with
        {
            Residents = [.. _plan.Residents.Select(person =>
                tenants.Contains(person.Id) ? person with { BaseRoom = "apartment" } : person)],
            Leases = [.. leases.Select(l => new Lease(l.Tenant, "tushan", l.Suite))]
        });
        _projected = leases;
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
        if (activity.Place != "") return player.Clock with { Place = activity.Place };
        if (!_routes.Values.Any(r => r.Activity == activity.Id)) return player.Clock;
        foreach (var minute in Times)
        {
            if (minute < player.Clock.Minute) continue;
            var slot = player.Clock with { Minute = minute };
            var visit = At(player with { Clock = slot }).Visitors.FirstOrDefault(v => v.Activity == activity.Id);
            if (visit != null) return slot with { Place = visit.Place };
        }
        return null;
    }

    public bool OnSite(Duelist player, Activity activity) =>
        activity.Place != "" ? player.Clock.Place == activity.Place :
        !_routes.Values.Any(r => r.Activity == activity.Id) ||
        At(player).Visitors.Any(v => v.Activity == activity.Id && v.Place == player.Clock.Place);

    public static bool Valid(DistrictClock clock) => clock is { Place: "home" or "shop" or "street" or "apartment" or "cafe" or "harbor" } &&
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

    public NeighborhoodView At(Duelist player)
    {
        var clock = player.Clock;
        var moment = new WorldMoment(player.Day, clock.Minute);
        var view = Project(player.Tenancy.Leases).At(moment);
        string worker = ShopRoster.Attending(player);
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
            else if (position.Room != "away")
                visitors.Add(new(id, position.Room, _routes[id].Activity, _routes[id].Scene));
        }
        return new NeighborhoodView(clock.Place, clock.Minute, Next(clock.Minute), moment.Weekday,
            visitors.ToImmutable())
        {
            Invitations = InvitationsFor(player),
            Applicants = [.. _applicants.Where(r => CanApply(player, r) && !player.Housemates.ContainsKey(r.Id))
                .Select(r => HomeVisit(r, moment, player, worker))]
        };
    }

    // 当前时段按实际出勤，今天余下时段按已排的班。视野内没有空档就不承诺返家时间。
    private HousingApplicant HomeVisit(DistrictRoute route, WorldMoment now, Duelist player, string worker)
    {
        int start = Times.IndexOf(now.Minute);
        for (int step = start; step <= start + Times.Length * 7; step++)
        {
            int weekday = (now.Weekday - 1 + step / Times.Length) % 7 + 1;
            int slot = step % Times.Length;
            if ((weekday >= 6 ? route.Weekends : route.Weekdays)[slot] != "away") continue;
            if (step == start && worker == route.Id) continue;
            if (now.Day <= int.MaxValue - step / Times.Length &&
                _outings.OnDay(player, now.Day + step / Times.Length).Any(e =>
                    e.Minute == Times[slot] && e.Members.Contains(route.Id))) continue;
            if (step < Times.Length && player.Reserved(route.Id, Times[slot])) continue;
            if (step / Times.Length == 1 && player.Upcoming.Any(b => b.Reserves(route.Id, Times[slot]))) continue;
            if (step > start && step < Times.Length && player.Journal.Staff.Today.Any(shift =>
                shift.Minute == Times[slot] && shift.Worker == route.Id && shift.Status == ShiftStatus.Pending))
                continue;
            var lease = player.Tenancy.Leases.FirstOrDefault(l => l.Tenant == route.Id);
            return new(route.Id, route.ApplicantAge, weekday, Times[slot],
                lease == null || lease.IsFree || step / Times.Length < lease.EndDay - player.Day);
        }
        return new(route.Id, route.ApplicantAge, 0, 0, false);
    }
}
