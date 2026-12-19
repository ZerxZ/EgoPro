using EgoPro.Domain;
using EgoPro.Economy;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class BuildingPresenter
{
    internal static string Name(StoryPack pack, Duelist player, int building)
    {
        string main = EstatePresenter.Place(pack, player, "apartment");
        return building == 0 ? main : pack.Texts["estate.annex_name"]
            .Replace("{index}", building.ToString()).Replace("{name}", main);
    }

    internal static string Address(StoryPack pack, ApartmentBook book, int building, int suite) =>
        book.Annexes.IsEmpty ? suite.ToString() : pack.Texts[building == 0 ? "estate.main_suite" : "estate.tower_suite"]
            .Replace("{index}", building.ToString()).Replace("{suite}", suite.ToString());

    internal static string Departures(StoryPack pack, ApartmentBook book, ApartmentLease[] leaving)
    {
        if (leaving.Length <= 3)
            return string.Join("、", leaving.Select(l => Address(pack, book, l.Building, l.Suite)));
        var groups = leaving.GroupBy(l => l.Building).ToArray();
        if (groups.Length > 3)
            return pack.Texts["housing.building_count"].Replace("{count}", groups.Length.ToString());
        return string.Join("、", groups.Select(group =>
        {
            string label = group.Key == 0 ? pack.Texts["buildings_panel.badge_main"]
                : pack.Texts["buildings_panel.badge_annex"].Replace("{id}", group.Key.ToString());
            return pack.Texts["housing.building_due"].Replace("{building}", label)
                .Replace("{count}", group.Count().ToString());
        }));
    }

    internal static void Write(Map result, StoryPack pack, Duelist player)
    {
        var book = player.Tenancy;
        var buildings = new Items();
        for (int id = 0; id <= book.Annexes.Length; id++)
        {
            var units = ApartmentRent.Units(pack, book, id).ToArray();
            var leases = book.Leases.Where(l => l.Building == id).ToDictionary(l => l.Suite);
            var empty = new Items();
            foreach (var unit in units)
                if (!leases.ContainsKey(unit.Suite)) empty.Add(unit.Suite);
            buildings.Add(new Map
            {
                ["id"] = id, ["name"] = Name(pack, player, id),
                ["occupied"] = leases.Count, ["capacity"] = units.Length, ["empty"] = empty,
                ["expiring"] = leases.Values.Count(l => !l.IsFree && l.EndDay - player.Day <= 2),
                ["tonight"] = leases.Values.Sum(l => l.Rent)
            });
        }
        result["buildings"] = buildings;
        result["building"] = player.Clock.Building;
        result["building_name"] = Name(pack, player, player.Clock.Building);
        result["annex_cost"] = pack.Apartments.Any(u => u.Suite == ApartmentUnit.MinSuite)
            ? ResidentialAnnex.Price(book.Annexes.Length) : 0;
        result["venues"] = Venues(pack, player);
    }

    private static Map Venues(StoryPack pack, Duelist player)
    {
        var book = player.Tenancy;
        var items = new Items();
        int demand = book.Leases.Length;
        long today = 0;
        foreach (var venue in pack.Venues)
        {
            var lease = book.Venues.FirstOrDefault(row => row.Id == venue.Id);
            int income = venue.Income(demand);
            if (lease != null) today += income;
            string icon = venue.Id switch
            {
                "venue_cafe" => "room_cocoa", "venue_restaurant" => "room_cook",
                "venue_arcade" => "zap", "venue_market" => "cart", "venue_expo" => "star", _ => "store"
            };
            var rate = pack.Texts["estate.venue_rate"].Replace("{base}", venue.BaseIncome.ToString())
                .Replace("{bonus}", venue.PerTenant.ToString());
            items.Add(new Map
            {
                ["id"] = venue.Id, ["name"] = pack.Texts[$"estate.{venue.Id}"],
                ["detail"] = pack.Texts[$"estate.{venue.Id}_detail"] + "\n" + rate,
                ["cost"] = venue.Cost, ["built"] = lease != null, ["day"] = lease?.Day ?? 0,
                ["income"] = income, ["yesterday"] = lease?.Yesterday ?? 0,
                ["icon"] = $"res://generated/starcity/art/icons/{icon}.svg"
            });
        }
        return new Map
        {
            ["items"] = items, ["dp"] = player.Dp, ["today"] = today,
            ["yesterday"] = book.Venues.Sum(v => (long)v.Yesterday), ["demand"] = demand
        };
    }
}
