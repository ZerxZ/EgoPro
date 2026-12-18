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
    private PracticeSlot? Slot(Duelist player, int day, int minute)
    {
        int index = Times.IndexOf(minute);
        if (_partner == null || index <= 0 || day < 1) return null;
        // 排班只覆盖今天。明天不能套用昨天的班表。
        var staff = player.Journal.Staff;
        var shifts = day == player.Day ? staff.Today : day < player.Day ? staff.Yesterday : [];
        if (shifts.Any(s => s.Worker == _partner.Id && s.Minute == minute)) return null;
        var route = (day - 1) % 7 >= 5 ? _partner.Weekends : _partner.Weekdays;
        return route[index] switch
        {
            "shop" or "away" => new(minute, "shop"),
            "street" => new(minute, "street"),
            _ => null
        };
    }

    private PracticeInvitation? Invitation(Duelist player)
    {
        if (_partner == null || !player.RivalDecks.ContainsKey(_partner.Id)) return null;
        var booking = player.Practice;
        var options = ImmutableArray.CreateBuilder<PracticeSlot>();
        var tomorrow = player.TomorrowPractice;
        if (tomorrow == null && (booking == null || booking.State == PracticeState.Booked))
            foreach (int minute in Times)
                if (minute > player.Clock.Minute && minute != booking?.Minute &&
                    Slot(player, player.Day, minute) is { } slot)
                    options.Add(slot);
        if (player.Day < int.MaxValue &&
            (tomorrow != null || booking?.State is PracticeState.Booked or PracticeState.Missed))
            foreach (int minute in Times)
                if (minute != tomorrow?.Minute && Slot(player, player.Day + 1, minute) is { } slot)
                    options.Add(slot with { Tomorrow = true });
        return new(_partner.Id, booking, options.ToImmutable()) { Tomorrow = tomorrow };
    }

    public bool ValidPractice(Duelist player)
    {
        if (_partner == null || !player.RivalDecks.ContainsKey(_partner.Id)) return false;
        if (player.TomorrowPractice is { } next &&
            (player.Day == int.MaxValue || player.Practice is { State: not PracticeState.Missed } ||
             next.State != PracticeState.Booked || !ValidBooking(next, player.Day + 1, 0))) return false;
        return ValidBooking(player.Practice, player.Day, player.Clock.Minute) &&
            ValidBooking(player.YesterdayPractice, player.Day - 1, int.MaxValue);

        bool ValidBooking(PracticeBooking? booking, int day, int now)
        {
            if (booking == null) return true;
            if (day < 1 || booking.RivalId != _partner.Id) return false;
            if (booking.State == PracticeState.Declined) return booking.Minute == 0 && booking.Place == "";
            if (Slot(player, day, booking.Minute) is not { } slot || slot.Place != booking.Place) return false;
            return booking.State switch
            {
                PracticeState.Booked => booking.Minute >= now,
                PracticeState.Attended => booking.Minute <= now,
                PracticeState.Missed => booking.Minute < now,
                _ => false
            };
        }
    }
}
