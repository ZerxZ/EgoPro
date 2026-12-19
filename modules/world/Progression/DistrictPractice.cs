using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.World;

public sealed record PracticeSlot(int Minute, string Place, bool Tomorrow = false)
{
    public string Id => (Tomorrow ? "next_" : "") + Minute.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
public sealed record PracticeInvitation(string RivalId, PracticeBooking? Booking, ImmutableArray<PracticeSlot> Options)
{
    public PracticeBooking? Tomorrow { get; init; }
    public bool Due(DistrictClock clock) => Booking is { State: PracticeState.Booked } b && b.Minute == clock.Minute;
    public bool CanMeet(DistrictClock clock) => Due(clock) && Booking?.Place == clock.Place;
}

internal sealed partial class DistrictVisits
{
    private readonly DistrictRoute? _partner;

    // 在对方本来就在的牌桌碰面。只有无公开行程、未排班的空档才能另约到卡店。
    private static PracticeSlot? Slot(Duelist player, DistrictRoute partner, int day, int minute)
    {
        int index = Times.IndexOf(minute);
        if (index <= 0 || day < 1) return null;
        // 排班只覆盖今天。明天不能套用昨天的班表。
        var staff = player.Journal.Staff;
        var shifts = day == player.Day ? staff.Today : day < player.Day ? staff.Yesterday : [];
        if (shifts.Any(s => s.Worker == partner.Id && s.Minute == minute)) return null;
        var route = (day - 1) % 7 >= 5 ? partner.Weekends : partner.Weekdays;
        return route[index] switch
        {
            "shop" or "away" => new(minute, "shop"),
            "street" => new(minute, "street"),
            _ => null
        };
    }

    private ImmutableArray<PracticeInvitation> InvitationsFor(Duelist player)
    {
        if (_partner == null) return [];
        return [.. _routes.Values.Where(route => player.RivalDecks.ContainsKey(route.Id))
            .Select(route => Invitation(player, route))
            .OrderBy(i => i.Booking is { State: PracticeState.Booked } pending ? pending.Minute : int.MaxValue)
            .ThenBy(i => i.Tomorrow?.Minute ?? int.MaxValue)
            .ThenByDescending(i => i.Booking?.State == PracticeState.Missed)
            .ThenByDescending(i => i.RivalId == _partner.Id)];
    }

    private static PracticeInvitation Invitation(Duelist player, DistrictRoute partner)
    {
        var booking = player.Appointments.FirstOrDefault(b => b.RivalId == partner.Id);
        var options = ImmutableArray.CreateBuilder<PracticeSlot>();
        var tomorrow = player.Upcoming.FirstOrDefault(b => b.RivalId == partner.Id);
        if (tomorrow == null && (booking == null || booking.State == PracticeState.Booked))
            foreach (int minute in Times)
                if (minute > player.Clock.Minute && !player.Appointments.Any(b => b.Minute == minute) &&
                    !FamilyStory.Reserves(player, player.Day, minute) &&
                    Slot(player, partner, player.Day, minute) is { } slot)
                    options.Add(slot);
        if (player.Day < int.MaxValue &&
            (tomorrow != null || booking?.State is PracticeState.Booked or PracticeState.Missed))
            foreach (int minute in Times)
                if (!player.Upcoming.Any(b => b.Minute == minute) &&
                    !FamilyStory.Reserves(player, player.Day + 1, minute) &&
                    Slot(player, partner, player.Day + 1, minute) is { } slot)
                    options.Add(slot with { Tomorrow = true });
        return new(partner.Id, booking, options.ToImmutable()) { Tomorrow = tomorrow };
    }

    public bool ValidPractice(Duelist player)
    {
        if (_partner == null) return false;
        return DayValid(player.Appointments, player.Day, player.Clock.Minute)
            && DayValid(player.Previous, player.Day - 1, int.MaxValue)
            && (!player.Upcoming.Any() || player.Day < int.MaxValue &&
                DayValid(player.Upcoming, player.Day + 1, 0) && player.Upcoming.All(next =>
                    next.State == PracticeState.Booked &&
                    !player.Appointments.Any(b => b.RivalId == next.RivalId && b.State != PracticeState.Missed)));

        bool DayValid(IEnumerable<PracticeBooking> rows, int day, int now)
        {
            var people = new HashSet<string>();
            var occupied = new HashSet<int>();
            foreach (var b in rows)
            {
                if (b?.RivalId == null || day < 1 || !people.Add(b.RivalId) ||
                    !player.RivalDecks.ContainsKey(b.RivalId) || !_routes.TryGetValue(b.RivalId, out var partner))
                    return false;
                if (b.State == PracticeState.Declined)
                {
                    if (b.Minute != 0 || b.Place != "") return false;
                    continue;
                }
                if (!occupied.Add(b.Minute) || Slot(player, partner, day, b.Minute) is not { } slot ||
                    slot.Place != b.Place || b.State switch
                    {
                        PracticeState.Booked => b.Minute < now,
                        PracticeState.Attended => b.Minute > now,
                        PracticeState.Missed => b.Minute >= now,
                        _ => true
                    }) return false;
            }
            return true;
        }
    }
}
