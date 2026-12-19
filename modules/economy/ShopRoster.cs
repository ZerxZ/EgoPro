using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>聘用长期保留，排班只覆盖今天。排定时锁定工资，实际出勤以交班前的余额为准。</summary>
public sealed class ShopRoster(StoryPack pack)
{
    private readonly Dictionary<string, DistrictRoute> _routes =
        pack.DistrictRoutes.ToDictionary(route => route.Id, StringComparer.Ordinal);

    public static bool Free(DistrictRoute route, int day, int minute)
    {
        int index = DistrictClock.Periods.IndexOf(minute);
        if (day < 1 || index < 0) return false;
        var plan = (day - 1) % 7 >= 5 ? route.Weekends : route.Weekdays;
        return !plan.IsDefault && plan.Length == DistrictClock.Periods.Length && plan[index] == "away";
    }

    public static string Attending(Duelist player, string? occupied = null)
    {
        var shift = player.Journal.Staff.Today.FirstOrDefault(s =>
            s.Minute == player.Clock.Minute && s.Status == ShiftStatus.Pending);
        return shift != null && shift.Worker != occupied && player.Dp >= shift.Wage ? shift.Worker : "";
    }

    public static bool Available(DistrictRoute route, Duelist player, int minute) =>
        Free(route, player.Day, minute) && !player.Reserved(route.Id, minute);

    public Duelist Schedule(Duelist player, IReadOnlyList<string> hired, IReadOnlyList<string> slots)
    {
        var periods = DistrictClock.Periods;
        if (hired is null or ImmutableArray<string> { IsDefault: true } ||
            slots is null or ImmutableArray<string> { IsDefault: true } ||
            hired.Count > _routes.Count || slots.Count != periods.Length)
            throw new CampaignException("error.intent");

        var staff = player.Journal.Staff;
        var shifts = ImmutableArray.CreateBuilder<StaffShift>();
        for (int i = 0; i < periods.Length; i++)
        {
            int minute = periods[i];
            string worker = slots[i];
            var old = staff.Today.FirstOrDefault(s => s.Minute == minute);
            if (worker == null || minute < player.Clock.Minute && worker != (old?.Worker ?? ""))
                throw new CampaignException("error.intent");
            if (worker == "") continue;
            if (player.Reserved(worker, minute)) throw new CampaignException("error.invite_busy");
            if (old?.Worker == worker) shifts.Add(old);
            else if (_routes.TryGetValue(worker, out var route)) shifts.Add(new(minute, worker, route.ShiftWage));
            else throw new CampaignException("error.intent");
        }

        var updated = staff with { Hired = [.. hired], Today = shifts.ToImmutable() };
        var next = player with { Journal = player.Journal with { Staff = updated } };
        if (!Valid(next)) throw new CampaignException("error.intent");
        return staff.Hired.SequenceEqual(updated.Hired) && staff.Today.SequenceEqual(updated.Today) ? player : next;
    }

    public bool Valid(Duelist player)
    {
        if (player.Day < 1 || player.Clock == null || !DistrictClock.Periods.Contains(player.Clock.Minute) ||
            player.Journal is not { Staff: { } staff } journal || staff.Hired.IsDefault ||
            staff.Today.IsDefault || staff.Yesterday.IsDefault || journal.Today.IsDefault || journal.Yesterday.IsDefault ||
            player.Day == 1 && (!staff.Yesterday.IsEmpty || !journal.Yesterday.IsEmpty)) return false;

        var hired = new HashSet<string>(StringComparer.Ordinal);
        foreach (string worker in staff.Hired)
            if (string.IsNullOrWhiteSpace(worker) || !hired.Add(worker) ||
                !_routes.TryGetValue(worker, out var route) || route.ShiftWage is < 1 or > 9999) return false;

        return CheckDay(staff.Today, journal.Today, player.Day, player.Clock.Minute, hired) &&
            CheckDay(staff.Yesterday, journal.Yesterday, player.Day - 1, int.MaxValue, hired);
    }

    private bool CheckDay(ImmutableArray<StaffShift> shifts, ImmutableArray<ShopEntry> entries,
        int day, int current, HashSet<string> hired)
    {
        if (shifts.Length > DistrictClock.Periods.Length) return false;
        var workers = new HashSet<string>(StringComparer.Ordinal);
        int last = -1;
        foreach (var shift in shifts)
        {
            if (shift == null || shift.Minute <= last || string.IsNullOrWhiteSpace(shift.Worker) ||
                !workers.Add(shift.Worker) || !_routes.TryGetValue(shift.Worker, out var route) ||
                route.ShiftWage <= 0 || !Free(route, day, shift.Minute) || shift.Wage is < 1 or > 9999 ||
                !Enum.IsDefined(shift.Status) || (shift.Status == ShiftStatus.Pending) != (shift.Minute >= current) ||
                shift.Status == ShiftStatus.Pending && !hired.Contains(shift.Worker)) return false;
            last = shift.Minute;
        }

        // 只对店员代售的自动成交计件。店主手动成交和未买成的到访都不计入业绩。
        var totals = new Dictionary<int, (int Sold, long Revenue)>();
        var remote = new HashSet<int>();
        foreach (var row in entries)
        {
            if (row == null || row.Clerk == null) return false;
            if (row.Outcome == ShopOutcome.Manual)
            {
                if ((row.Buyer != "" && row.Kind != Merchandise.Single) || row.Remote || row.Clerk != "") return false;
                continue;
            }
            var shift = shifts.FirstOrDefault(s => s.Minute == row.Minute);
            if (shift?.Status != ShiftStatus.Worked)
            {
                if (row.Remote || row.Clerk != "") return false;
                continue;
            }
            if (row.Clerk != shift.Worker || string.IsNullOrWhiteSpace(row.Buyer) || row.Buyer == shift.Worker ||
                row.Remote && !remote.Add(row.Minute)) return false;
            if (row.Outcome != ShopOutcome.Auto) continue;
            if (row.Price <= 0) return false;
            var total = totals.GetValueOrDefault(row.Minute);
            totals[row.Minute] = (total.Sold + 1, total.Revenue + row.Price);
        }
        return shifts.All(s => (s.Sold, s.Revenue) == totals.GetValueOrDefault(s.Minute));
    }
}
