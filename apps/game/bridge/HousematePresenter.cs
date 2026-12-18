using EgoPro.Domain;
using EgoPro.World;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class HousematePresenter
{
    public static Items Show(StoryPack pack, Duelist player, NeighborhoodView district, PackFiles files)
    {
        var people = new Items();
        if (district.Place != "home") return people;
        foreach (var route in pack.DistrictRoutes.Where(r => Household.Eligible(player, r)))
        {
            var rival = pack.Rivals.FirstOrDefault(r => r.Id == route.Id);
            var resident = pack.Residents.FirstOrDefault(r => r.Id == route.Id);
            if (rival == null && resident == null) continue;
            var memory = player.HomeMemories.GetValueOrDefault(route.Id);
            var room = Household.Room(player, district, route);
            var chatted = memory?.IsCurrent(player) == true;
            people.Add(new Map
            {
                ["id"] = route.Id, ["name"] = rival?.Name ?? resident!.Name,
                ["portrait"] = files.Portrait(rival?.Portrait ?? resident!.Portrait, chatted ? "smile" : "normal"),
                ["bedroom"] = player.Housemates.GetValueOrDefault(route.Id, ""), ["room"] = room,
                ["visits"] = memory?.Visits ?? 0, ["last_day"] = memory?.Day ?? 0, ["chatted"] = chatted,
                ["line"] = room == player.Home.Room ? Talk(pack, player, route.Id, room, memory) : ""
            });
        }
        return people;
    }

    private static string Talk(StoryPack pack, Duelist player, string id, string room, HomeMemory? memory)
    {
        var scene = memory?.IsCurrent(player) == true ? "again"
            : player.Appointments.Any(b => b.RivalId == id && b.State == PracticeState.Attended) ? "practice"
            : memory != null && memory.Day < player.Day ? "remember_" + memory.Room : room;
        foreach (var key in new[] { $"{id}.{scene}", scene, $"{id}.{room}", room, "hello" })
            if (pack.Texts.TryGetValue("shared_home." + key, out var line)) return line;
        return "";
    }
}
