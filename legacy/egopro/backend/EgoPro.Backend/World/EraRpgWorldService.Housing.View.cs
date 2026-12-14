using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    public Dictionary<string, object?> GetHousingView(string buildingId, int floor)
    {
        lock (_sync)
        {
            var all = _state.Buildings.Where(b => _roomsById.ContainsKey(b.Id)).ToList();
            var b = all.FirstOrDefault(b => b.Id == buildingId) ?? all.FirstOrDefault();
            if (b is null) return [];
            int capacity = Capacity(b);
            int perFloor = UnitsPerFloor;
            int firstFloor = FirstFloor;
            int maxLevel = MaxBuildingLevel;
            int floors = Math.Max(1, (capacity + perFloor - 1) / perFloor);
            floor = Math.Clamp(floor, 0, floors - 1);
            int start = floor * perFloor;
            var npcs = _state.Npcs.Where(n => n.IsUnlocked && !n.IsCardSpirit).ToDictionary(n => n.Id);
            var units = new List<Dictionary<string, object?>>();
            for (int i = start; i < Math.Min(start + perFloor, capacity); i++)
            {
                string tenant = b.Residents.GetValueOrDefault(i) ?? "";
                units.Add(new() { ["slot"] = i, ["label"] = DoorLabel(i, perFloor, firstFloor), ["npc"] = tenant,
                    ["name"] = tenant == "" ? _worldContent.UiText("housing.building.vacant") : npcs.GetValueOrDefault(tenant)?.Name.Split('·')[^1].Trim() ?? _worldContent.UiText("housing.building.away") });
            }

            return new()
            {
                ["id"] = b.Id, ["name"] = ResidenceName(b), ["store"] = b.Store, ["level"] = b.Level,
                ["venue"] = b.Venue, ["description"] = _roomsById[b.Id].Description,
                ["venues"] = _venues.Values.Select(v => new Dictionary<string, object?>
                {
                    ["id"] = v.Id, ["title"] = v.Label, ["detail"] = v.Detail, ["art"] = v.Art,
                    ["cost"] = VenueValue(v.Id, "build", 1, 0), ["built"] = all.FirstOrDefault(p => p.Venue == v.Id)?.Id ?? ""
                }).ToArray(),
                ["home"] = _homeEntry?.Action, ["shop"] = _storeEntry?.Action, ["here"] = _state.CurrentRoomId,
                ["coins"] = _cardShop.GetEconomySummary().Coins, ["floor"] = floor, ["floors"] = floors, ["units"] = units,
                ["first_floor"] = firstFloor, ["capacity"] = capacity, ["used"] = b.Residents.Count, ["finish"] = b.Finish,
                ["home_number"] = firstFloor * 100 + 1,
                ["can_build"] = all.Count - 2 < MaxAnnexes,
                ["apartment"] = ConstructionCost(false), ["outlet"] = ConstructionCost(true),
                ["upgrade"] = b.Level < maxLevel ? PropertyValue("upgrade", b.Level) : -1,
                ["next_capacity"] = b.Level < maxLevel && !b.Store && b.Venue == "" ? Math.Max(capacity, Math.Clamp(PropertyValue("capacity", b.Level + 1), 0, SavedUnitLimit)) : 0,
                ["income"] = PropertyIncome(b), ["yesterday"] = _state.LastPropertyIncome,
                ["buildings"] = all.Select(p => new Dictionary<string, object?>
                {
                    ["id"] = p.Id, ["name"] = ResidenceName(p), ["store"] = p.Store, ["venue"] = p.Venue, ["level"] = p.Level,
                    ["used"] = p.Residents.Count, ["capacity"] = Capacity(p), ["art"] = PropertyArt(p.Id)
                }).ToArray(),
                ["finishes"] = _finishes.Select(f => new Dictionary<string, object?>
                {
                    ["id"] = f.Id, ["title"] = f.Label, ["detail"] = f.Detail, ["art"] = f.Art,
                    ["owned"] = b.OwnedFinishes.Contains(f.Id),
                    ["cost"] = b.OwnedFinishes.Contains(f.Id) ? 0 : PropertyValue("finish", b.Level)
                }).ToArray(),
                ["people"] = npcs.Values.Select(n =>
                {
                    var (address, unit) = Lease(n.Id);
                    return new Dictionary<string, object?>
                    {
                        ["id"] = n.Id, ["name"] = n.Name.Split('·')[^1].Trim(),
                        ["address"] = address is null ? "" : $"{ResidenceName(address)} · {DoorLabel(unit, perFloor, firstFloor)}",
                        ["building"] = address?.Id ?? "", ["floor"] = unit / perFloor,
                        ["slot"] = unit, ["staff"] = n.AssignedToShop, ["following"] = n.IsFollowingPlayer
                    };
                }).OrderBy(p => (string)p["address"]! != "").ToArray()
            };
        }
    }
}
