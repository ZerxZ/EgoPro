using EgoPro.Domain;

namespace EgoPro.World;

/// <summary>201 只分配空卧室。交谈、迁出不结算房租，租客必须先办退房。</summary>
public static class Household
{
    public static bool Eligible(Duelist player, DistrictRoute route) =>
        route.ApplicantAge is >= 18 and <= 120 &&
        !player.Tenancy.Leases.Any(l => l.Tenant == route.Id) && !player.Tenancy.Arrears.ContainsKey(route.Id);

    public static string Room(Duelist player, NeighborhoodView view, DistrictRoute route) =>
        player.Housemates.ContainsKey(route.Id) && view.Visitors.Any(v => v.Id == route.Id && v.Place == "home")
            ? route.Indoor[DistrictClock.Periods.IndexOf(view.Minute)] : "";

    internal static bool Valid(Duelist player, DistrictRoute[] routes)
    {
        if (player.Housemates == null || player.HomeMemories == null ||
            player.Housemates.Count >= HomeDay.Bedrooms.Length || player.HomeMemories.Count > routes.Length) return false;
        var rooms = new HashSet<string> { player.Home.Bedroom };
        foreach (var (id, bedroom) in player.Housemates)
            if (!HomeDay.Bedrooms.Contains(bedroom) || !rooms.Add(bedroom) || bedroom == player.Home.Room ||
                !routes.Any(r => r.Id == id && Eligible(player, r))) return false;
        foreach (var (id, memory) in player.HomeMemories)
        {
            if (memory == null || memory.Day < 1 || memory.Day > player.Day ||
                memory.Day == player.Day && memory.Minute > player.Clock.Minute ||
                !DistrictVisits.ValidMinute(memory.Minute) || memory.Visits < 1 ||
                memory.Visits > (long)(memory.Day - 1) * DistrictClock.Periods.Length +
                    DistrictClock.Periods.IndexOf(memory.Minute) + 1 ||
                !routes.Any(r => r.Id == id && r.ApplicantAge >= 18 && r.Indoor.Contains(memory.Room))) return false;
        }
        return true;
    }
}

internal sealed partial class DistrictVisits
{
    public Duelist ChangeHousehold(Duelist player, string action, string input)
    {
        var parts = input.Split('|', 2);
        var id = parts[0];
        if (!_routes.TryGetValue(id, out var route) || !_applicants.Contains(route) ||
            !Household.Eligible(player, route)) throw new CampaignException("error.intent");
        var residents = player.Housemates;
        if (action == "home_chat")
        {
            if (parts.Length != 1 || Household.Room(player, At(player), route) != player.Home.Room)
                throw new CampaignException("error.not_here");
            var previous = player.HomeMemories.GetValueOrDefault(id);
            if (previous?.IsCurrent(player) == true) return player;
            var memory = new HomeMemory(checked((previous?.Visits ?? 0) + 1), player.Day,
                player.Clock.Minute, player.Home.Room);
            return player with { HomeMemories = player.HomeMemories.SetItem(id, memory) };
        }

        if (player.Home.Room != "lounge") throw new CampaignException("error.not_here");
        if (action == "home_farewell" && parts.Length == 1 && residents.ContainsKey(id))
            return player with { Housemates = residents.Remove(id) };
        if (action != "home_invite" || parts.Length != 2 || !HomeDay.Bedrooms.Contains(parts[1]) ||
            residents.ContainsKey(id)) throw new CampaignException("error.intent");
        if (parts[1] == player.Home.Bedroom || residents.Values.Contains(parts[1]))
            throw new CampaignException("error.occupied_room");
        return player with { Housemates = residents.Add(id, parts[1]) };
    }
}
