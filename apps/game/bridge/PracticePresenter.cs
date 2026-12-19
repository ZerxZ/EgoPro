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
        var yesterday = player.Previous.FirstOrDefault(b => b.RivalId == rival.Id);
        var memories = player.OutingMemories.Values.Append(player.LastPracticeScene).OfType<PracticeMemory>()
            .Where(m => pack.Outings.Any(e => e.Scene == m.Scene &&
                e.Members.Contains(rival.Id)) || pack.DistrictRoutes.Any(r => r.PracticeWith?.Scene == m.Scene &&
                (r.Id == rival.Id || r.PracticeWith.Partner == rival.Id)))
            .OrderByDescending(m => m.Day).ThenByDescending(m => m.Minute).ToArray();
        var recent = memories.FirstOrDefault(m => m.Day == player.Day - 1);
        bool makeup = (invite.Tomorrow == null ? yesterday : invite.Booking)?.State == PracticeState.Missed;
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
            "offer" when yesterday?.State == PracticeState.Attended => "reunion",
            "offer" when recent != null &&
                pack.Texts.ContainsKey($"invite.{rival.Id}.{recent.Scene}.{(recent.Witnessed ? "seen" : "heard")}") =>
                recent.Scene + (recent.Witnessed ? ".seen" : ".heard"),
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
                ["when"] = DistrictPresenter.Clock(slot.Minute), ["place"] = EstatePresenter.Place(pack, player, slot.Place)
            });
        var result = Appointment(pack, player, rival, booking);
        result["id"] = rival.Id;
        result["status"] = status;
        result["lives_with"] = player.Housemates.ContainsKey(rival.Id);
        result["last_chat_day"] = player.HomeMemories.GetValueOrDefault(rival.Id)?.Day ?? 0;
        if (memories.FirstOrDefault() is { } last && pack.Texts.TryGetValue("out_event." + last.Scene, out string? title))
            result["outing"] = new Map { ["day"] = last.Day, ["title"] = title, ["witnessed"] = last.Witnessed };
        if (yesterday != null)
        {
            var history = Appointment(pack, player, rival, yesterday);
            history["state"] = yesterday.State.ToString().ToLowerInvariant();
            result["previous"] = history;
        }
        result["makeup"] = makeup;
        result["here"] = here;
        result["options"] = options;
        result["portrait"] = files.Portrait(rival.Portrait, status switch
        {
            "attended" or "due" or "tomorrow" => "smile",
            "missed" => "sad",
            _ => "normal"
        });
        result["can_return"] = here && booking?.Minute == player.Clock.Minute;
        result["message"] = pack.Texts.TryGetValue($"invite.{rival.Id}.{message}", out var line)
            ? line : pack.Texts["invite." + message];
        return result;
    }

    internal static Map Appointment(StoryPack pack, Duelist player, Rival rival, PracticeBooking? booking) => new()
    {
        ["name"] = rival.Name,
        ["when"] = booking is { Minute: > 0 } ? DistrictPresenter.Clock(booking.Minute) : "",
        ["place"] = booking is { Place.Length: > 0 } ? EstatePresenter.Place(pack, player, booking.Place) : ""
    };
}
