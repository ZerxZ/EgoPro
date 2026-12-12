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
    private const int UnitsPerFloor = 8;
    private const int MaxBuildingLevel = 5;
    private const int MaxAnnexes = 20;
    private const string AnnexPrefix = "estate_";

    private void ReadHousingCatalog(EraGameContentSnapshot content)
    {
        _homeEntry = content.UiEntries.FirstOrDefault(e => e.Id == "residence_home");
        _storeEntry = content.UiEntries.FirstOrDefault(e => e.Id == "residence_shop");
        _venues = content.UiEntries.Where(e => e.Kind == "public_venue" && e.Label.Length > 0)
            .OrderBy(e => e.SortOrder).ToDictionary(e => e.Id);
        _finishes = content.UiEntries.Where(e => e.Kind == "interior").OrderBy(e => e.SortOrder).ToArray();
    }

    private bool IsAnnex(PlayerBuilding b) => b.Id != _homeEntry?.Action && b.Id != _storeEntry?.Action;
    private static int Door(int slot) => (slot / UnitsPerFloor + 2) * 100 + 2 + slot % UnitsPerFloor;
    private static string DoorLabel(int slot) => $"{Door(slot)} 室";
    private int PropertyValue(string kind, int level, int count = 0)
    {
        if (_cardShop.RulesEngine.TryInvokeInt("property_value", out int n, kind, level, count))
            return Math.Clamp(n, 0, 1000000);
        return kind switch
        {
            "capacity" => level switch { 1 => 8, 2 => 32, 3 => 96, 4 => 224, _ => 512 },
            "upgrade" => level * level * 300,
            "apartment" => 1200 + count * 500,
            "outlet" => 900 + count * 450,
            "finish" => 100 + level * 50,
            "rent" => 12 + level * 3 + count * 5,
            "retail" => Math.Min(level * 90, count / 10),
            _ => 0
        };
    }

    private int VenueValue(string id, string operation, int level, int visitors)
    {
        if (_cardShop.RulesEngine.TryInvokeInt("public_venue_value", out int n, id, operation, level, visitors))
            return Math.Clamp(n, 0, 1000000);
        return operation == "build" ? 600 : (18 + Math.Min(visitors, 60) * 3) * level;
    }

    private int Capacity(PlayerBuilding b) => b.Store || b.Venue != "" ? 0 :
        Math.Max(b.Residents.Keys.DefaultIfEmpty(-1).Max() + 1, Math.Clamp(PropertyValue("capacity", b.Level), 1, 4096));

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
            && _openWorld.FindRoom(b.Id) is null).DistinctBy(b => b.Id).Take(MaxAnnexes).ToList();
        _state.Buildings = [Existing(home, false), Existing(shop, true), .. annexes];
        foreach (var b in _state.Buildings)
        {
            b.Level = Math.Clamp(b.Level, 1, MaxBuildingLevel);
            b.OwnedFinishes ??= [];
            b.Venue ??= "";
            b.Residents ??= [];
            foreach (var (slot, npc) in b.Residents.ToArray())
                if (b.Store || b.Venue != "" || slot is < 0 or >= 4096 || string.IsNullOrEmpty(npc) || !_leases.TryAdd(npc, (b, slot)))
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
                string name = spec?.Label ?? "公共空间";
                string poi = spec?.Action switch
                {
                    "rest" => "shelter_rest", "arena" => "arena", "shop" => "shop", _ => "plaza"
                };
                rooms.Add(new(b.Id, home.DistrictId, $"1F · {name}", spec?.Detail ?? "暂未加载该店面配置。",
                    firstX + rooms.Count % 4, rooms.Count / 4, "P", Links: [shop.RoomId], PoiKind: poi));
                continue;
            }
            int order = b.Store ? ++shops : ++homes;
            string label = b.Store ? $"{_storeEntry.Label} · {order} 店" : $"{_homeEntry.Label} · {order} 栋";
            rooms.Add(new(b.Id, home.DistrictId, label, b.Store ? _storeEntry.Detail : "公寓住户大厅，可在公寓管理中分配房间。",
                firstX + rooms.Count % 4, rooms.Count / 4, b.Store ? "$" : "H", HasShop: b.Store,
                Links: [b.Store ? shop.RoomId : home.RoomId]));
        }
        _openWorld.SetBuiltRooms(rooms);
        SyncDynamicWorldTablesLocked();
    }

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
        if (room is null) return "未知地点";
        var (home, slot) = Lease(npc.Id);
        return home?.Id == room.Id ? $"{ResidenceName(home)} · {DoorLabel(slot)}" : room.Name;
    }

    private int PropertyIncome(PlayerBuilding b)
    {
        int furnished = b.Finish.Length == 0 ? 0 : 1;
        if (b.Venue != "")
        {
            if (!_venues.ContainsKey(b.Venue)) return 0;
            int demand = _state.Buildings.Sum(p => p.Residents.Count) + _state.Npcs.Count(n => n.IsUnlocked && n.CurrentRoomId == b.Id);
            return VenueValue(b.Venue, "daily", b.Level + furnished, demand);
        }
        if (!b.Store) return (int)Math.Min(int.MaxValue, (long)b.Residents.Count * PropertyValue("rent", b.Level, furnished));
        // 总店本身的营业额已入账。只有装修、升级或开设分店才产生零售加成。
        int bonus = b.Level - 1 + furnished + (IsAnnex(b) ? 1 : 0);
        return bonus == 0 ? 0 : PropertyValue("retail", bonus, _cardShop.TodayRevenue);
    }

    private void SettleProperties()
    {
        if (_state.LastPropertyDay >= _state.Day) return;
        _state.LastPropertyDay = _state.Day;
        int income = (int)Math.Min(Math.Max(0L, (long)int.MaxValue - _cardShop.GetEconomySummary().Coins),
            _state.Buildings.Sum(b => (long)PropertyIncome(b)));
        _state.LastPropertyIncome = income;
        if (income <= 0) return;
        _cardShop.GrantStorytellerReward(income, 0, reason: "公寓租金与店面分红");
        AppendSystemEntry($"今日租金与店面分红已到账，共 {income} DP。");
    }

    private int ConstructionCost(bool store) =>
        PropertyValue(store ? "outlet" : "apartment", 1, _state.Buildings.Count(b => b.Venue == "" && b.Store == store && IsAnnex(b)));

    public Dictionary<string, object?> GetHousingView(string buildingId, int floor)
    {
        lock (_sync)
        {
            var all = _state.Buildings.Where(b => _roomsById.ContainsKey(b.Id)).ToList();
            var b = all.FirstOrDefault(b => b.Id == buildingId) ?? all.FirstOrDefault();
            if (b is null) return [];
            int capacity = Capacity(b);
            int floors = Math.Max(1, (capacity + UnitsPerFloor - 1) / UnitsPerFloor);
            floor = Math.Clamp(floor, 0, floors - 1);
            int start = floor * UnitsPerFloor;
            var npcs = _state.Npcs.Where(n => n.IsUnlocked && !n.IsCardSpirit).ToDictionary(n => n.Id);
            var units = new List<Dictionary<string, object?>>();
            for (int i = start; i < Math.Min(start + UnitsPerFloor, capacity); i++)
            {
                string tenant = b.Residents.GetValueOrDefault(i) ?? "";
                units.Add(new() { ["slot"] = i, ["label"] = DoorLabel(i), ["npc"] = tenant,
                    ["name"] = tenant == "" ? "空房" : npcs.GetValueOrDefault(tenant)?.Name.Split('·')[^1].Trim() ?? "暂离" });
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
                ["capacity"] = capacity, ["used"] = b.Residents.Count, ["finish"] = b.Finish,
                ["can_build"] = all.Count - 2 < MaxAnnexes,
                ["apartment"] = ConstructionCost(false), ["outlet"] = ConstructionCost(true),
                ["upgrade"] = b.Level < MaxBuildingLevel ? PropertyValue("upgrade", b.Level) : -1,
                ["next_capacity"] = b.Level < MaxBuildingLevel && !b.Store ? Math.Max(capacity, Math.Clamp(PropertyValue("capacity", b.Level + 1), 1, 4096)) : 0,
                ["income"] = PropertyIncome(b), ["yesterday"] = _state.LastPropertyIncome,
                ["buildings"] = all.Select(p => new Dictionary<string, object?>
                {
                    ["id"] = p.Id, ["name"] = ResidenceName(p), ["store"] = p.Store, ["venue"] = p.Venue, ["level"] = p.Level,
                    ["used"] = p.Residents.Count, ["capacity"] = Capacity(p), ["art"] = PropertyArt(p.Id)
                }).ToArray(),
                ["finishes"] = _finishes.Select(f => new Dictionary<string, object?>
                {
                    ["id"] = f.Id, ["title"] = f.Label, ["detail"] = f.Detail, ["art"] = f.Art,
                    ["cost"] = b.OwnedFinishes.Contains(f.Id) ? 0 : PropertyValue("finish", b.Level)
                }).ToArray(),
                ["people"] = npcs.Values.Select(n =>
                {
                    var (address, unit) = Lease(n.Id);
                    return new Dictionary<string, object?>
                    {
                        ["id"] = n.Id, ["name"] = n.Name.Split('·')[^1].Trim(),
                        ["address"] = address is null ? "" : $"{ResidenceName(address)} · {DoorLabel(unit)}",
                        ["building"] = address?.Id ?? "", ["floor"] = unit / UnitsPerFloor,
                        ["slot"] = unit, ["staff"] = n.AssignedToShop, ["following"] = n.IsFollowingPlayer
                    };
                }).OrderBy(p => (string)p["address"]! != "").ToArray()
            };
        }
    }

    public ExplorationActionOutcome ManageBuilding(string action, string id, int slot = -1, string target = "")
    {
        lock (_sync)
        {
            var b = _state.Buildings.FirstOrDefault(p => p.Id == id && _roomsById.ContainsKey(p.Id));
            if (b is null) return FailCommand("未找到楼宇。");
            string message;
            switch (action)
            {
                case "venue":
                case "apartment":
                case "outlet":
                    if (_state.Buildings.Count - 2 >= MaxAnnexes) return FailCommand("街区已无空余用地。");
                    bool store = action == "outlet";
                    if (action == "venue" && (!_venues.ContainsKey(target) || _state.Buildings.Any(p => p.Venue == target)))
                        return FailCommand("公共店面不存在或已经开设。");
                    int cost = action == "venue" ? VenueValue(target, "build", 1, 0) : ConstructionCost(store);
                    if (!_cardShop.TrySpendCoins(cost, "新建楼宇")) return FailCommand("建设资金不足。");
                    int num = 1;
                    while (_roomsById.ContainsKey(AnnexPrefix + num)) num++;
                    var annex = new PlayerBuilding { Id = AnnexPrefix + num, Store = store, Venue = action == "venue" ? target : "" };
                    _state.Buildings.Add(annex);
                    RestoreBuildings();
                    MarkRoomVisitedInternal(annex.Id);
                    message = $"{ResidenceName(annex)} 已建成，可在附近地图前往。";
                    break;
                case "upgrade":
                    if (b.Level >= MaxBuildingLevel) return FailCommand("已达到最高等级。");
                    if (!_cardShop.TrySpendCoins(PropertyValue("upgrade", b.Level), "升级楼宇")) return FailCommand("升级资金不足。");
                    b.Level++;
                    message = $"{ResidenceName(b)} 已升至 Lv.{b.Level}。";
                    break;
                case "finish":
                    if (target != "" && !_finishes.Any(f => f.Id == target)) return FailCommand("该装修方案已不可用。");
                    if (target != "" && !b.OwnedFinishes.Contains(target))
                    {
                        if (!_cardShop.TrySpendCoins(PropertyValue("finish", b.Level), "楼宇装修")) return FailCommand("装修资金不足。");
                        b.OwnedFinishes.Add(target);
                    }
                    b.Finish = target;
                    message = $"已应用装修 · {_finishes.FirstOrDefault(f => f.Id == target)?.Label ?? "原装"}";
                    break;
                case "move_in":
                case "move_out":
                    if (slot < 0 || slot >= Capacity(b) || b.Store) return FailCommand("房号无效。");
                    if (action == "move_out")
                    {
                        if (!b.Residents.TryGetValue(slot, out var current) || current != target) return FailCommand("住户已变更，请刷新名单。");
                        b.Residents.Remove(slot);
                        _leases.Remove(current);
                        var former = _state.Npcs.FirstOrDefault(n => n.Id == current);
                        if (former is { IsFollowingPlayer: false, AssignedToShop: false } && former.CurrentRoomId == b.Id &&
                            ResolveCanonicalHomeRoomLocked(former) is { } originalHome)
                        {
                            former.CurrentRoomId = originalHome;
                            AnchorNpcInCurrentRoomLocked(former.Id, 120);
                        }
                        message = $"{DoorLabel(slot)} 已退租。";
                        break;
                    }
                    if (b.Residents.ContainsKey(slot)) return FailCommand("这间房已经有住户。");
                    var npc = _state.Npcs.FirstOrDefault(n => n.Id == target && n.IsUnlocked && !n.IsCardSpirit);
                    if (npc is null) return FailCommand("该角色目前不能入住。");
                    var (old, number) = Lease(npc.Id);
                    old?.Residents.Remove(number);
                    b.Residents.Add(slot, npc.Id);
                    _leases[npc.Id] = (b, slot);
                    if (!npc.IsFollowingPlayer && !npc.AssignedToShop)
                    {
                        npc.CurrentRoomId = b.Id;
                        AnchorNpcInCurrentRoomLocked(npc.Id, 180);
                    }
                    message = $"{npc.Name} 已入住{ResidenceName(b)} · {DoorLabel(slot)}。";
                    if (npc.AssignedToShop || npc.IsFollowingPlayer) message += "当前值班或同行结束后可回家。";
                    break;
                default: return FailCommand("未知的楼宇操作。");
            }
            EnsureValidTargetInCurrentRoom();
            return RecordMarketInteraction(message);
        }
    }
}
