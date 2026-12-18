using EgoPro.Domain;
using EgoPro.Simulation;

namespace EgoPro.World;

internal sealed partial class DistrictVisits
{
    private const int MinimumStay = 120;

    // 仅由正向推进调用。换日直接取次晨落点，不为跳过的空档补掷随机数。
    public Duelist AdvanceLeisure(Duelist player, string? focused = null)
    {
        var moment = new WorldMoment(player.Day, player.Clock.Minute);
        long now = moment.TotalMinutes;
        var agenda = _outings.OnDay(player, player.Day);
        var visits = player.IdleVisits;
        foreach (var route in _routes.Values)
        {
            if (route.Leisure is not { } idle) continue;
            var id = route.Id;
            if (!FreeForWalk(player, route) || agenda.Any(e => e.Minute == moment.Minute && e.Members.Contains(id)))
            {
                // 忙完之后重新决定，包括只在事件结束时唤醒的 9 级。
                visits = visits.Remove(id);
                continue;
            }
            var last = visits.GetValueOrDefault(id);
            bool together = last?.Out == true && player.Clock.Place == idle.Place;
            int? lead = agenda.Where(e => e.Minute > moment.Minute && e.Members.Contains(id))
                .Select(e => (int?)(e.Minute - moment.Minute)).Min();
            int level = IdleClock.Effective(idle.Level, together, focused == id, lead);
            if (last != null && !IdleClock.Due(level, now, last.Level, last.NextAt, last.StayUntil, focused == id))
                continue;
            bool walking = IdleClock.GoesOut(_plan.Seed, id, now);
            visits = visits.SetItem(id, new(level, now, IdleClock.Next(level, now), now + MinimumStay, walking));
        }
        return player with { IdleVisits = visits };
    }

    public bool ValidLeisure(Duelist player)
    {
        long now = new WorldMoment(player.Day, player.Clock.Minute).TotalMinutes;
        return player.IdleVisits != null && player.IdleVisits.All(pair =>
            _routes.GetValueOrDefault(pair.Key)?.Leisure != null && pair.Value is { Level: >= 1 and <= 9 } visit &&
            visit.CheckedAt >= 0 && visit.CheckedAt <= now &&
            ValidMinute((int)(visit.CheckedAt % WorldMoment.MinutesPerDay)) &&
            visit.NextAt == IdleClock.Next(visit.Level, visit.CheckedAt) &&
            visit.StayUntil == visit.CheckedAt + MinimumStay &&
            visit.Out == IdleClock.GoesOut(_plan.Seed, pair.Key, visit.CheckedAt));
    }

    private static bool FreeForWalk(Duelist player, DistrictRoute route)
    {
        int minute = player.Clock.Minute;
        var stops = (player.Day - 1) % 7 >= 5 ? route.Weekends : route.Weekdays;
        return stops[Times.IndexOf(minute)] == "away" && !player.Reserved(route.Id, minute) &&
            !player.Journal.Staff.Today.Any(s => s.Worker == route.Id && s.Minute == minute) &&
            !player.Housemates.ContainsKey(route.Id) && !player.Tenancy.Leases.Any(l => l.Tenant == route.Id);
    }
}
