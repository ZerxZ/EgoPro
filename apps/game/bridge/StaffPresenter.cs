using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Lobby;
using Godot;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class StaffPresenter
{
    internal static void Schedule(FrontDesk desk, long revision, Map data)
    {
        string[] Ids(string key, int limit)
        {
            if (!data.TryGetValue(key, out var value) || value.VariantType != Variant.Type.Array)
                throw new CampaignException("error.intent");
            var list = value.AsGodotArray();
            if (list.Count > limit) throw new CampaignException("error.intent");
            return list.Select(item => item.VariantType == Variant.Type.String ? item.AsString()
                : throw new CampaignException("error.intent")).ToArray();
        }
        desk.ScheduleStaff(revision, Ids("hired", desk.Story.Pack.DistrictRoutes.Length),
            Ids("slots", DistrictClock.Periods.Length));
    }

    internal static Map Plan(Duelist player, DistrictRoute[] routes, Func<string, Map> person)
    {
        var staff = player.Journal.Staff;
        string worker = ShopRoster.Attending(player);
        var people = new Items();
        foreach (var route in routes.Where(r => r.ShiftWage > 0))
        {
            var candidate = person(route.Id);
            var free = new Items();
            foreach (int minute in DistrictClock.Periods) free.Add(ShopRoster.Available(route, player, minute));
            candidate["id"] = route.Id;
            candidate["wage"] = route.ShiftWage;
            candidate["hired"] = staff.Hired.Contains(route.Id);
            candidate["free"] = free;
            people.Add(candidate);
        }
        var slots = new Items();
        foreach (int minute in DistrictClock.Periods)
        {
            var shift = staff.Today.FirstOrDefault(s => s.Minute == minute);
            slots.Add(new Map
            {
                ["time"] = DistrictPresenter.Clock(minute), ["worker"] = shift?.Worker ?? "",
                ["previous"] = staff.Yesterday.FirstOrDefault(s => s.Minute == minute)?.Worker ?? "",
                ["locked"] = minute < player.Clock.Minute, ["wage"] = shift?.Wage ?? 0,
                ["status"] = shift?.Status.ToString().ToLowerInvariant() ?? "empty"
            });
        }
        return new Map
        {
            ["people"] = people, ["slots"] = slots, ["dp"] = player.Dp,
            ["active"] = worker.Length == 0 ? "" : person(worker)["name"].AsString()
        };
    }

    internal static Items Handover(ImmutableArray<StaffShift> shifts, Func<string, Map> person)
    {
        var reports = new Items();
        foreach (var shift in shifts.Reverse().Where(s => s.Status != ShiftStatus.Pending))
        {
            var report = person(shift.Worker);
            report["time"] = DistrictPresenter.Clock(shift.Minute);
            report["status"] = shift.Status.ToString().ToLowerInvariant();
            report["wage"] = shift.Paid;
            report["sold"] = shift.Sold;
            report["revenue"] = shift.Revenue;
            reports.Add(report);
        }
        return reports;
    }
}
