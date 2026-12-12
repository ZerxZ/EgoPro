using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>楼宇存在世界存档里。只记录已经入住的房号，空房无需生成 NPC 或世界房间。</summary>
public sealed class PlayerBuilding
{
    public string Id { get; set; } = "";
    public bool Store { get; set; }
    public string Venue { get; set; } = "";
    public int Level { get; set; } = 1;
    public string Finish { get; set; } = "";
    public List<string> OwnedFinishes { get; set; } = [];
    public Dictionary<int, string> Residents { get; set; } = [];
}

public sealed partial class EraRpgWorldService
{
    private EraUiEntryDef? _homeEntry, _storeEntry;
    private EraUiEntryDef[] _finishes = [];
    private Dictionary<string, EraUiEntryDef> _venues = [];
    private readonly Dictionary<string, (PlayerBuilding Building, int Slot)> _leases = new(StringComparer.Ordinal);
    private const string AnnexPrefix = "estate_";

    private void ReadHousingCatalog(EraGameContentSnapshot content)
    {
        var entries = content.UiEntries.Where(e => e.Id is "residence_home" or "residence_shop" || e.Kind is "public_venue" or "interior")
            .Select(e => e with
            {
                Label = content.UiText($"ui.entry.{e.Id}.label", e.Label),
                Detail = content.UiText($"ui.entry.{e.Id}.detail", e.Detail)
            }).ToArray();
        _homeEntry = entries.FirstOrDefault(e => e.Id == "residence_home");
        _storeEntry = entries.FirstOrDefault(e => e.Id == "residence_shop");
        _venues = entries.Where(e => e.Kind == "public_venue" && e.Label.Length > 0)
            .OrderBy(e => e.SortOrder).ToDictionary(e => e.Id);
        _finishes = entries.Where(e => e.Kind == "interior").OrderBy(e => e.SortOrder).ToArray();
    }

    private bool IsAnnex(PlayerBuilding b) => b.Id != _homeEntry?.Action && b.Id != _storeEntry?.Action;

    private void RestoreBuildings()
    {
        _leases.Clear();
        _state.Buildings ??= [];
        _openWorld.SetBuiltRooms([]);
        var home = _openWorld.FindRoom(_homeEntry?.Action ?? "");
        var shop = _openWorld.FindRoom(_storeEntry?.Action ?? "");
        if (home is null || shop is null || _homeEntry is null || _storeEntry is null)
        {
            SyncDynamicWorldTablesLocked();
            return;
        }

        PlayerBuilding Existing(EraRoomDef room, bool store)
        {
            var b = _state.Buildings.FirstOrDefault(x => x.Id == room.RoomId) ?? new PlayerBuilding { Id = room.RoomId };
            b.Store = store;
            return b;
        }

        var annexes = _state.Buildings.Where(b => b.Id.StartsWith(AnnexPrefix, StringComparison.Ordinal)
            && int.TryParse(b.Id.AsSpan(AnnexPrefix.Length), out int number) && number > 0
            && _openWorld.FindRoom(b.Id) is null).DistinctBy(b => b.Id).Take(SavedAnnexLimit).ToList();
        _state.Buildings = [Existing(home, false), Existing(shop, true), .. annexes];
        foreach (var b in _state.Buildings)
        {
            b.Level = Math.Clamp(b.Level, 1, SavedLevelLimit);
            b.OwnedFinishes ??= [];
            b.Venue ??= "";
            b.Residents ??= [];
            foreach (var (slot, npc) in b.Residents.ToArray())
                if (b.Store || b.Venue != "" || slot is < 0 or >= SavedUnitLimit || string.IsNullOrEmpty(npc) || !_leases.TryAdd(npc, (b, slot)))
                    b.Residents.Remove(slot);
        }
        // 每栋楼是可抵达的建筑节点，楼层和门牌在公寓管理内分页。
        var rooms = new List<EraRoomDef>();
        int homes = 1, shops = 1;
        int firstX = _openWorld.GetRoomsInDistrict(home.DistrictId).Max(r => r.GridX) + 1;
        foreach (var b in annexes)
        {
            if (b.Venue.Length > 0)
            {
                var spec = _venues.GetValueOrDefault(b.Venue);
                string name = spec?.Label ?? _worldContent.UiText("housing.building.public");
                string poi = spec?.Action switch
                {
                    "rest" => "shelter_rest", "arena" => "arena", "shop" => "shop", _ => "plaza"
                };
                string title = BuildingTitle("housing.building.venue", name);
                rooms.Add(new(b.Id, home.DistrictId, title, spec?.Detail ?? _worldContent.UiText("housing.building.no_spec"),
                    firstX + rooms.Count % 4, rooms.Count / 4, "P", Links: [shop.RoomId], PoiKind: poi));
                continue;
            }
            int order = b.Store ? ++shops : ++homes;
            string label = b.Store ? BuildingTitle("housing.building.shop", _storeEntry.Label, order)
                : BuildingTitle("housing.building.apartment", _homeEntry.Label, order);
            rooms.Add(new(b.Id, home.DistrictId, label, b.Store ? _storeEntry.Detail : _worldContent.UiText("housing.building.description"),
                firstX + rooms.Count % 4, rooms.Count / 4, b.Store ? "$" : "H", HasShop: b.Store,
                Links: [b.Store ? shop.RoomId : home.RoomId]));
        }
        _openWorld.SetBuiltRooms(rooms);
        SyncDynamicWorldTablesLocked();
    }

    // 独立项目可以只定义建筑，无需为显示原名额外提供标题模板。
    private string BuildingTitle(string key, string name, int? index = null) =>
        _worldContent.UiText(key, "").Length == 0 ? (index is null ? name : $"{name} {index}")
            : _worldContent.FormatText(key, ("name", name), ("index", index));

    public string ResidenceRoomId
    {
        get
        {
            lock (_sync)
                return _homeEntry is not null && _state.Buildings.Any(b => b.Id == _homeEntry.Action)
                    ? _homeEntry.Action : "";
        }
    }

    public string PropertyArt(string room)
    {
        lock (_sync)
        {
            var b = _state.Buildings.FirstOrDefault(b => b.Id == room);
            if (b is null) return "";
            return _finishes.FirstOrDefault(f => f.Id == b.Finish)?.Art ??
                _venues.GetValueOrDefault(b.Venue)?.Art ?? (b.Store ? _storeEntry : _homeEntry)?.Art ?? "";
        }
    }

    private (PlayerBuilding? Building, int Slot) Lease(string npc)
    {
        return _leases.TryGetValue(npc, out var lease) ? lease : (null, -1);
    }

    private string ResidenceName(PlayerBuilding b) => IsAnnex(b) ? _roomsById[b.Id].Name :
        (b.Store ? _storeEntry : _homeEntry)?.Label ?? _roomsById[b.Id].Name;

    private string CurrentAddress(RpgNpcState npc, RpgRoomDef? room)
    {
        if (room is null) return _worldContent.UiText("housing.building.unknown");
        var (home, slot) = Lease(npc.Id);
        return home?.Id == room.Id ? $"{ResidenceName(home)} · {DoorLabel(slot)}" : room.Name;
    }

    public ExplorationActionOutcome ManageBuilding(string action, string id, int slot = -1, string target = "")
    {
        lock (_sync)
        {
            var b = _state.Buildings.FirstOrDefault(p => p.Id == id && _roomsById.ContainsKey(p.Id));
            if (b is null) return FailCommand(_worldContent.UiText("housing.building.missing"));
            string message;
            switch (action)
            {
                case "venue":
                case "apartment":
                case "outlet":
                    if (_state.Buildings.Count - 2 >= MaxAnnexes) return FailCommand(_worldContent.UiText("housing.building.full"));
                    bool store = action == "outlet";
                    if (action == "venue" && (!_venues.ContainsKey(target) || _state.Buildings.Any(p => p.Venue == target)))
                        return FailCommand(_worldContent.UiText("housing.building.unavailable"));
                    int cost = action == "venue" ? VenueValue(target, "build", 1, 0) : ConstructionCost(store);
                    if (cost < 0) return FailCommand(_worldContent.UiText("housing.building.unpriced"));
                    if (!_cardShop.TrySpendCoins(cost, _worldContent.UiText("housing.building.buy"))) return FailCommand(_worldContent.UiText("housing.building.cost"));
                    int num = 1;
                    while (_roomsById.ContainsKey(AnnexPrefix + num)) num++;
                    var annex = new PlayerBuilding { Id = AnnexPrefix + num, Store = store, Venue = action == "venue" ? target : "" };
                    _state.Buildings.Add(annex);
                    RestoreBuildings();
                    MarkRoomVisitedInternal(annex.Id);
                    message = _worldContent.FormatText("housing.building.ready", ("name", ResidenceName(annex)));
                    break;
                case "upgrade":
                    if (b.Level >= MaxBuildingLevel) return FailCommand(_worldContent.UiText("housing.building.max"));
                    int upgradeCost = PropertyValue("upgrade", b.Level);
                    if (upgradeCost < 0) return FailCommand(_worldContent.UiText("housing.building.unpriced"));
                    if (!_cardShop.TrySpendCoins(upgradeCost, _worldContent.UiText("housing.building.upgrade"))) return FailCommand(_worldContent.UiText("housing.building.upgrade_cost"));
                    b.Level++;
                    message = _worldContent.FormatText("housing.building.level_up", ("name", ResidenceName(b)), ("level", b.Level));
                    break;
                case "finish":
                    if (target != "" && !_finishes.Any(f => f.Id == target)) return FailCommand(_worldContent.UiText("housing.building.invalid_finish"));
                    if (target != "" && !b.OwnedFinishes.Contains(target))
                    {
                        int finishCost = PropertyValue("finish", b.Level);
                        if (finishCost < 0) return FailCommand(_worldContent.UiText("housing.building.unpriced"));
                        if (!_cardShop.TrySpendCoins(finishCost, _worldContent.UiText("housing.building.finish"))) return FailCommand(_worldContent.UiText("housing.building.finish_cost"));
                        b.OwnedFinishes.Add(target);
                    }
                    b.Finish = target;
                    message = _worldContent.FormatText("housing.building.finish_applied", ("name", _finishes.FirstOrDefault(f => f.Id == target)?.Label ?? _worldContent.UiText("housing.building.original")));
                    break;
                case "move_in":
                case "move_out":
                    if (slot < 0 || slot >= Capacity(b) || b.Store) return FailCommand(_worldContent.UiText("housing.building.invalid_slot"));
                    if (action == "move_out")
                    {
                        if (!b.Residents.TryGetValue(slot, out var current) || current != target) return FailCommand(_worldContent.UiText("housing.building.changed"));
                        b.Residents.Remove(slot);
                        _leases.Remove(current);
                        var former = _state.Npcs.FirstOrDefault(n => n.Id == current);
                        if (former is { IsFollowingPlayer: false, AssignedToShop: false } && former.CurrentRoomId == b.Id &&
                            ResolveCanonicalHomeRoomLocked(former) is { } originalHome)
                        {
                            former.CurrentRoomId = originalHome;
                            AnchorNpcInCurrentRoomLocked(former.Id, HousingRule("housing_stay_minutes", 0, 0, 1440, false));
                        }
                        message = _worldContent.FormatText("housing.building.left", ("room", DoorLabel(slot)));
                        break;
                    }
                    if (b.Residents.ContainsKey(slot)) return FailCommand(_worldContent.UiText("housing.building.occupied"));
                    var npc = _state.Npcs.FirstOrDefault(n => n.Id == target && n.IsUnlocked && !n.IsCardSpirit);
                    if (npc is null) return FailCommand(_worldContent.UiText("housing.building.invalid_person"));
                    var (old, number) = Lease(npc.Id);
                    old?.Residents.Remove(number);
                    b.Residents.Add(slot, npc.Id);
                    _leases[npc.Id] = (b, slot);
                    if (!npc.IsFollowingPlayer && !npc.AssignedToShop)
                    {
                        npc.CurrentRoomId = b.Id;
                        AnchorNpcInCurrentRoomLocked(npc.Id, HousingRule("housing_stay_minutes", 0, 0, 1440, true));
                    }
                    message = _worldContent.FormatText("housing.building.arrived", ("name", npc.Name), ("home", ResidenceName(b)), ("room", DoorLabel(slot)));
                    if (npc.AssignedToShop || npc.IsFollowingPlayer) message += _worldContent.UiText("housing.building.later");
                    break;
                default: return FailCommand(_worldContent.UiText("housing.building.action"));
            }
            EnsureValidTargetInCurrentRoom();
            return RecordMarketInteraction(message);
        }
    }
}
