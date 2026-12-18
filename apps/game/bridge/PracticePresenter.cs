using EgoPro.Domain;
using EgoPro.World;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class PracticePresenter
{
    internal static Map Show(PracticeInvitation? invite, Duelist player, StoryPack pack, PackFiles files)
    {
        if (invite == null) return new Map();
        var rival = pack.Rivals.First(r => r.Id == invite.RivalId);
        var booking = invite.Tomorrow ?? invite.Booking;
        bool here = invite.Tomorrow == null && booking?.Place == player.Clock.Place;
        bool makeup = (invite.Tomorrow == null ? player.YesterdayPractice : invite.Booking)?.State == PracticeState.Missed;
        string status = invite.Tomorrow != null ? "tomorrow" : booking?.State switch
        {
            PracticeState.Booked => invite.Due(player.Clock) ? "due" : "accepted",
            PracticeState.Attended => "attended",
            PracticeState.Missed => "missed",
            PracticeState.Declined => "declined",
            _ => invite.Options.IsEmpty ? "blocked" : "offer"
        };
        string message = status switch
        {
            "offer" when makeup => "yesterday",
            "offer" when player.YesterdayPractice?.State == PracticeState.Attended => "reunion",
            "tomorrow" when makeup => "makeup",
            "accepted" when makeup => "saved_seat",
            "due" when makeup && here => "welcome_back",
            "attended" when makeup => "together",
            "due" when here => "here",
            _ => status
        };
        var options = new Items();
        foreach (var slot in invite.Options)
            options.Add(new Map
            {
                ["id"] = slot.Id, ["tomorrow"] = slot.Tomorrow,
                ["when"] = DistrictPresenter.Clock(slot.Minute), ["place"] = pack.Texts["district." + slot.Place]
            });
        var result = Appointment(pack, rival, booking);
        result["id"] = rival.Id;
        result["status"] = status;
        result["makeup"] = makeup;
        result["here"] = here;
        result["options"] = options;
        result["portrait"] = files.Portrait(rival.Portrait, status switch
        {
            "attended" or "due" or "tomorrow" => "smile",
            "missed" => "sad",
            _ => "normal"
        });
        result["message"] = pack.Texts["invite." + message];
        return result;
    }

    internal static Map Appointment(StoryPack pack, Rival rival, PracticeBooking? booking) => new()
    {
        ["name"] = rival.Name,
        ["when"] = booking is { Minute: > 0 } ? DistrictPresenter.Clock(booking.Minute) : "",
        ["place"] = booking is { Place.Length: > 0 } ? pack.Texts["district." + booking.Place] : ""
    };
}
