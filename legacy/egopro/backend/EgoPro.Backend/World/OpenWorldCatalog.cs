using EgoPro.Backend.Content;

namespace EgoPro.Backend.World;

/// <summary>
/// 解耦的多城市开放世界自由节点图目录（纯 C#，零 Godot 依赖）：
/// <list type="bullet">
///   <item><b>完全解除九宫格限制</b>：城市、片区、房间三层全部采用自由节点坐标 <c>(NodeX, NodeY)</c> + 显式边集 <c>Links</c>，支持任意数量节点；</item>
///   <item>优先从外置 EraScript（<c>data/world/**/*.erc</c> 与启用 Mod 的 <c>mods/*/data/world/**/*.erc</c>）加载；</item>
///   <item>为每座城市独立维护一份 <see cref="RoguelikeOverworldLayout"/> 节点拓扑与最短路；</item>
///   <item>向 EgoPro Studio「开放世界节点地图编辑器」与 EraScript <c>World.*</c> 提供完整的节点/连线增删改与 <c>.erc</c> 持久化接口。</item>
/// </list>
/// </summary>
public sealed class OpenWorldCatalog
{
    private readonly object _sync = new();
    private readonly Dictionary<string, EraCityDef> _cities = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EraDistrictDef> _districts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _builtRooms = new(StringComparer.OrdinalIgnoreCase);
    private WorldMapModules _mapModules = null!;
    private readonly Dictionary<string, EraRoomDef> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EraCharaDef> _characters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RoguelikeOverworldLayout> _cityLayouts = new(StringComparer.OrdinalIgnoreCase);
    private int _seed = 202607;
    private bool _useProceduralCluster;

    public OpenWorldCatalog(EraGameContentSnapshot? content = null, int seed = 202607)
    {
        _seed = seed == 0 ? 202607 : seed;
        LoadFromContent(content ?? EraGameContentRegistry.GetOrLoadDefault());
    }

    public int Seed { get { lock (_sync) return _seed; } }

    public IReadOnlyList<EraCityDef> GetCities()
    {
        lock (_sync)
            return _cities.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<EraDistrictDef> GetAllDistricts()
    {
        lock (_sync)
            return _districts.Values.OrderBy(static d => d.CityId, StringComparer.Ordinal).ThenBy(static d => d.SortOrder).ThenBy(static d => d.DistrictId, StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<EraDistrictDef> GetDistrictsInCity(string cityId)
    {
        lock (_sync)
            return _districts.Values
                .Where(d => string.Equals(d.CityId, cityId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(static d => d.SortOrder)
                .ThenBy(static d => d.DistrictId, StringComparer.Ordinal)
                .ToList();
    }

    // 动态楼宇只存在于本次读档的地图中，重新加载后先清理上个存档的房间。
    internal void SetBuiltRooms(IEnumerable<EraRoomDef> rooms)
    {
        lock (_sync)
        {
            foreach (string id in _builtRooms) _rooms.Remove(id);
            _builtRooms.Clear();
            foreach (var room in rooms)
                if (_rooms.TryAdd(room.RoomId, room)) _builtRooms.Add(room.RoomId);
        }
    }

    public IReadOnlyList<EraRoomDef> GetAllRooms()
    {
        lock (_sync)
            return _rooms.Values.OrderBy(static r => r.DistrictId, StringComparer.Ordinal).ThenBy(static r => r.RoomId, StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<EraRoomDef> GetRoomsInDistrict(string districtId)
    {
        lock (_sync)
            return _rooms.Values
                .Where(r => string.Equals(r.DistrictId, districtId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(static r => r.ResolvedNodeY)
                .ThenBy(static r => r.ResolvedNodeX)
                .ThenBy(static r => r.RoomId, StringComparer.Ordinal)
                .ToList();
    }

    public IReadOnlyList<EraCharaDef> GetCharacters()
    {
        lock (_sync)
            return _characters.Values.ToList();
    }

    public EraCharaDef? FindCharacter(string id)
    {
        lock (_sync)
            return _characters.TryGetValue(id, out EraCharaDef? ch) ? ch : null;
    }

    public EraCityDef? FindCity(string cityId)
    {
        lock (_sync)
            return _cities.TryGetValue(cityId, out EraCityDef? c) ? c : null;
    }

    public EraDistrictDef? FindDistrict(string districtId)
    {
        lock (_sync)
            return _districts.TryGetValue(districtId, out EraDistrictDef? d) ? d : null;
    }

    public EraRoomDef? FindRoom(string roomId)
    {
        lock (_sync)
            return _rooms.TryGetValue(roomId, out EraRoomDef? r) ? r : null;
    }

    public string ResolveCityIdForRoom(string roomId)
    {
        lock (_sync)
        {
            if (_rooms.TryGetValue(roomId, out EraRoomDef? room) &&
                _districts.TryGetValue(room.DistrictId, out EraDistrictDef? dist))
            {
                return dist.CityId;
            }
            return _cities.Values.OrderBy(static c => c.SortOrder).FirstOrDefault()?.CityId ?? "city_starlight";
        }
    }

    public string ResolveEntryRoomForCity(string cityId)
    {
        lock (_sync)
        {
            var cityDists = _districts.Values
                .Where(d => string.Equals(d.CityId, cityId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Prefer SortOrder == 0 city hub district
            EraDistrictDef? center = cityDists
                .OrderBy(static d => d.SortOrder)
                .ThenBy(static d => d.DistrictId, StringComparer.Ordinal)
                .FirstOrDefault();

            if (center is not null)
            {
                if (!string.IsNullOrWhiteSpace(center.EntryRoomId) && _rooms.ContainsKey(center.EntryRoomId))
                    return center.EntryRoomId;
                EraRoomDef? firstRoom = _rooms.Values.FirstOrDefault(r => string.Equals(r.DistrictId, center.DistrictId, StringComparison.OrdinalIgnoreCase));
                if (firstRoom is not null)
                    return firstRoom.RoomId;
            }
            return _rooms.Keys.FirstOrDefault() ?? "city_hall";
        }
    }

    /// <summary>
    /// Resolves bidirectional adjacency between ALL room nodes inside a district (no 3×3 cap!).
    /// Honors explicit <see cref="EraRoomDef.Links"/> and auto-bridges any unlinked room node to its nearest neighbor.
    /// </summary>
    public Dictionary<string, List<string>> BuildRoomAdjacency(string districtId)
    {
        lock (_sync)
        {
            List<EraRoomDef> rooms = _rooms.Values
                .Where(r => string.Equals(r.DistrictId, districtId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var adj = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var byId = new Dictionary<string, EraRoomDef>(StringComparer.OrdinalIgnoreCase);
            foreach (EraRoomDef r in rooms)
            {
                adj[r.RoomId] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                byId[r.RoomId] = r;
            }

            foreach (EraRoomDef r in rooms)
            {
                foreach (string target in r.ResolvedLinks)
                {
                    if (!string.Equals(target, r.RoomId, StringComparison.OrdinalIgnoreCase) && byId.TryGetValue(target, out EraRoomDef? dst))
                    {
                        adj[r.RoomId].Add(dst.RoomId);
                        adj[dst.RoomId].Add(r.RoomId);
                    }
                }
            }

            // Connect isolated rooms via orthogonal Manhattan-1 neighbors first
            foreach (EraRoomDef r in rooms)
            {
                if (adj[r.RoomId].Count > 0 || rooms.Count <= 1)
                    continue;
                foreach (EraRoomDef nb in rooms
                    .Where(other => !other.RoomId.Equals(r.RoomId, StringComparison.OrdinalIgnoreCase) &&
                                    Math.Abs(other.GridX - r.GridX) + Math.Abs(other.GridY - r.GridY) == 1))
                {
                    adj[r.RoomId].Add(nb.RoomId);
                    adj[nb.RoomId].Add(r.RoomId);
                }
            }

            // Ensure single connected component across all rooms in this district
            if (rooms.Count > 1)
            {
                while (true)
                {
                    var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rooms[0].RoomId };
                    var q = new Queue<string>();
                    q.Enqueue(rooms[0].RoomId);
                    while (q.Count > 0)
                    {
                        string cur = q.Dequeue();
                        foreach (string nb in adj[cur])
                            if (visited.Add(nb)) q.Enqueue(nb);
                    }
                    if (visited.Count >= rooms.Count) break;

                    EraRoomDef? bestA = null, bestB = null;
                    float bestD = float.MaxValue;
                    foreach (EraRoomDef a in rooms)
                    {
                        if (!visited.Contains(a.RoomId)) continue;
                        foreach (EraRoomDef b in rooms)
                        {
                            if (visited.Contains(b.RoomId)) continue;
                            float d = RoomDistSq(a, b);
                            if (d < bestD) { bestD = d; bestA = a; bestB = b; }
                        }
                    }
                    if (bestA is null || bestB is null) break;
                    adj[bestA.RoomId].Add(bestB.RoomId);
                    adj[bestB.RoomId].Add(bestA.RoomId);
                }
            }

            return adj.ToDictionary(
                static kv => kv.Key,
                static kv => kv.Value.OrderBy(static id => id, StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase);
        }
    }

    public RoguelikeOverworldLayout GetCityOverworldLayout(string cityId)
    {
        lock (_sync)
        {
            if (_cityLayouts.TryGetValue(cityId, out RoguelikeOverworldLayout? existing))
                return existing;

            var layout = BuildCityLayoutLocked(cityId, _seed);
            _cityLayouts[cityId] = layout;
            return layout;
        }
    }

    public void RebuildAllCityLayouts(int newSeed, bool proceduralCluster = false)
    {
        lock (_sync)
        {
            _seed = newSeed == 0 ? 202607 : newSeed;
            _useProceduralCluster = proceduralCluster;
            _cityLayouts.Clear();
            foreach (string cityId in _cities.Keys)
                _cityLayouts[cityId] = BuildCityLayoutLocked(cityId, _seed);
        }
    }

    /// <summary>
    /// Generates a fresh Binding-of-Isaac / Dead-Cells-style organic orthogonal roguelike grid layout
    /// directly onto the editable <see cref="OpenWorldCatalog"/> entities (used by Studio's「肉鸽生成」button!).
    /// </summary>
    public bool GenerateProceduralRoguelikeGridForLayer(int graphLayer, string cityId, string districtId, int seed)
    {
        lock (_sync)
        {
            if (graphLayer == 0)
            {
                var list = _cities.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList();
                if (list.Count == 0) return false;
                var layout = RoguelikeOverworldLayout.GenerateProceduralRoguelikeGrid(seed, list.Select(static c => c.CityId).ToList());
                foreach (var sec in layout.Sectors)
                {
                    if (_cities.TryGetValue(sec.DistrictId, out EraCityDef? c))
                        _cities[c.CityId] = c with { GridX = sec.GridX, GridY = sec.GridY, Links = sec.ConnectedDistrictIds.ToList() };
                }
                return true;
            }
            if (graphLayer == 1)
            {
                var list = _districts.Values.Where(d => d.CityId.Equals(cityId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(static d => d.SortOrder).ThenBy(static d => d.DistrictId, StringComparer.Ordinal).ToList();
                if (list.Count == 0) return false;
                var layout = RoguelikeOverworldLayout.GenerateProceduralRoguelikeGrid(seed, list.Select(static d => d.DistrictId).ToList(), BuildDistrictRoomMaskLocked);
                foreach (var sec in layout.Sectors)
                {
                    if (_districts.TryGetValue(sec.DistrictId, out EraDistrictDef? d))
                        _districts[d.DistrictId] = d with { GridX = sec.GridX, GridY = sec.GridY, Links = sec.ConnectedDistrictIds.ToList() };
                }
                _useProceduralCluster = false;
                _cityLayouts[cityId] = BuildCityLayoutLocked(cityId, _seed);
                return true;
            }
            else
            {
                var list = _rooms.Values.Where(r => r.DistrictId.Equals(districtId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(static r => r.RoomId, StringComparer.Ordinal).ToList();
                if (list.Count == 0) return false;
                var layout = RoguelikeOverworldLayout.GenerateProceduralRoguelikeGrid(seed, list.Select(static r => r.RoomId).ToList());
                foreach (var sec in layout.Sectors)
                {
                    if (_rooms.TryGetValue(sec.DistrictId, out EraRoomDef? r))
                        _rooms[r.RoomId] = r with { GridX = sec.GridX, GridY = sec.GridY, Links = sec.ConnectedDistrictIds.ToList() };
                }
                return true;
            }
        }
    }

    public void LoadFromContent(EraGameContentSnapshot content)
    {
        lock (_sync)
        {
            _mapModules = new WorldMapModules(content);
            _cities.Clear();
            _districts.Clear();
            _rooms.Clear();
            _builtRooms.Clear();
            _characters.Clear();
            _cityLayouts.Clear();

            foreach (EraCityDef c in content.Cities)
                _cities[c.CityId] = c;
            foreach (EraDistrictDef d in content.Districts)
                _districts[d.DistrictId] = d;
            foreach (EraRoomDef r in content.Rooms)
                _rooms[r.RoomId] = r;
            foreach (EraCharaDef ch in content.Characters)
                _characters[ch.Id] = ch;

            EnsureMinimalBootstrapIfEmptyLocked();

            foreach (string cityId in _cities.Keys)
                _cityLayouts[cityId] = BuildCityLayoutLocked(cityId, _seed);
        }
    }

    // =========================================================================
    // Node & Edge CRUD (Studio Visual Node-Graph Editor + EraScript World.* Mod API)
    // =========================================================================

    public bool UpsertCity(EraCityDef city)
    {
        if (string.IsNullOrWhiteSpace(city.CityId)) return false;
        lock (_sync)
        {
            _cities[city.CityId] = city;
            _cityLayouts[city.CityId] = BuildCityLayoutLocked(city.CityId, _seed);
            return true;
        }
    }

    public bool MoveCityNode(string cityId, float x, float y)
    {
        lock (_sync)
        {
            if (!_cities.TryGetValue(cityId, out EraCityDef? c)) return false;
            _cities[cityId] = c with { NodeX = Math.Clamp(x, 0.08f, 0.92f), NodeY = Math.Clamp(y, 0.12f, 0.88f) };
            return true;
        }
    }

    public bool ToggleCityLink(string cityA, string cityB)
    {
        if (string.Equals(cityA, cityB, StringComparison.OrdinalIgnoreCase)) return false;
        lock (_sync)
        {
            if (!_cities.TryGetValue(cityA, out EraCityDef? a) || !_cities.TryGetValue(cityB, out EraCityDef? b))
                return false;
            var la = a.ResolvedLinks.ToList();
            var lb = b.ResolvedLinks.ToList();
            bool exists = la.Any(x => x.Equals(b.CityId, StringComparison.OrdinalIgnoreCase)) ||
                          lb.Any(x => x.Equals(a.CityId, StringComparison.OrdinalIgnoreCase));
            if (exists)
            {
                la.RemoveAll(x => x.Equals(b.CityId, StringComparison.OrdinalIgnoreCase));
                lb.RemoveAll(x => x.Equals(a.CityId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                la.Add(b.CityId);
                lb.Add(a.CityId);
            }
            _cities[a.CityId] = a with { Links = la };
            _cities[b.CityId] = b with { Links = lb };
            return !exists;
        }
    }

    public bool DeleteCity(string cityId)
    {
        lock (_sync)
        {
            if (_cities.Count <= 1 || !_cities.Remove(cityId))
                return false;
            foreach (string key in _cities.Keys.ToList())
            {
                EraCityDef c = _cities[key];
                if (c.ResolvedLinks.Any(x => x.Equals(cityId, StringComparison.OrdinalIgnoreCase)))
                    _cities[key] = c with { Links = c.ResolvedLinks.Where(x => !x.Equals(cityId, StringComparison.OrdinalIgnoreCase)).ToList() };
            }
            List<string> distIds = _districts.Values.Where(d => d.CityId.Equals(cityId, StringComparison.OrdinalIgnoreCase)).Select(d => d.DistrictId).ToList();
            foreach (string did in distIds)
                DeleteDistrictInternalLocked(did);
            _cityLayouts.Remove(cityId);
            return true;
        }
    }

    public bool UpsertDistrict(EraDistrictDef district)
    {
        if (string.IsNullOrWhiteSpace(district.DistrictId) || string.IsNullOrWhiteSpace(district.CityId))
            return false;
        lock (_sync)
        {
            _districts[district.DistrictId] = district;
            if (!_cities.ContainsKey(district.CityId))
            {
                _cities[district.CityId] = new EraCityDef(
                    district.CityId, district.CityId, "自定义开放城市", "Mod 都市",
                    district.AccentHex, "compass", 30, "由外部脚本或编辑器动态创建的开放城市。", _cities.Count);
            }
            _cityLayouts[district.CityId] = BuildCityLayoutLocked(district.CityId, _seed);
            return true;
        }
    }

    public bool MoveDistrictNode(string districtId, float x, float y)
    {
        lock (_sync)
        {
            if (!_districts.TryGetValue(districtId, out EraDistrictDef? d)) return false;
            float cx = Math.Clamp(x, 0.06f, 0.94f);
            float cy = Math.Clamp(y, 0.08f, 0.92f);
            _districts[districtId] = d with { NodeX = cx, NodeY = cy };
            _cityLayouts[d.CityId] = BuildCityLayoutLocked(d.CityId, _seed);
            return true;
        }
    }

    public bool ToggleDistrictLink(string distA, string distB)
    {
        if (string.Equals(distA, distB, StringComparison.OrdinalIgnoreCase)) return false;
        lock (_sync)
        {
            if (!_districts.TryGetValue(distA, out EraDistrictDef? a) || !_districts.TryGetValue(distB, out EraDistrictDef? b))
                return false;
            var la = a.ResolvedLinks.ToList();
            var lb = b.ResolvedLinks.ToList();
            bool exists = la.Any(x => x.Equals(b.DistrictId, StringComparison.OrdinalIgnoreCase)) ||
                          lb.Any(x => x.Equals(a.DistrictId, StringComparison.OrdinalIgnoreCase));
            if (exists)
            {
                la.RemoveAll(x => x.Equals(b.DistrictId, StringComparison.OrdinalIgnoreCase));
                lb.RemoveAll(x => x.Equals(a.DistrictId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                la.Add(b.DistrictId);
                lb.Add(a.DistrictId);
            }
            _districts[a.DistrictId] = a with { Links = la };
            _districts[b.DistrictId] = b with { Links = lb };
            _cityLayouts[a.CityId] = BuildCityLayoutLocked(a.CityId, _seed);
            if (!a.CityId.Equals(b.CityId, StringComparison.OrdinalIgnoreCase))
                _cityLayouts[b.CityId] = BuildCityLayoutLocked(b.CityId, _seed);
            return !exists;
        }
    }

    public bool DeleteDistrict(string districtId)
    {
        lock (_sync)
        {
            if (!_districts.TryGetValue(districtId, out EraDistrictDef? d))
                return false;
            string cityId = d.CityId;
            DeleteDistrictInternalLocked(districtId);
            _cityLayouts[cityId] = BuildCityLayoutLocked(cityId, _seed);
            return true;
        }
    }

    private void DeleteDistrictInternalLocked(string districtId)
    {
        _districts.Remove(districtId);
        foreach (string key in _districts.Keys.ToList())
        {
            EraDistrictDef d = _districts[key];
            if (d.ResolvedLinks.Any(x => x.Equals(districtId, StringComparison.OrdinalIgnoreCase)))
                _districts[key] = d with { Links = d.ResolvedLinks.Where(x => !x.Equals(districtId, StringComparison.OrdinalIgnoreCase)).ToList() };
        }
        foreach (string rid in _rooms.Values.Where(r => r.DistrictId.Equals(districtId, StringComparison.OrdinalIgnoreCase)).Select(r => r.RoomId).ToList())
            _rooms.Remove(rid);
    }

    public bool UpsertRoom(EraRoomDef room)
    {
        if (string.IsNullOrWhiteSpace(room.RoomId) || string.IsNullOrWhiteSpace(room.DistrictId))
            return false;
        lock (_sync)
        {
            _rooms[room.RoomId] = room;
            if (_districts.TryGetValue(room.DistrictId, out EraDistrictDef? dist))
            {
                if (string.IsNullOrWhiteSpace(dist.EntryRoomId))
                    _districts[dist.DistrictId] = dist with { EntryRoomId = room.RoomId };
                _cityLayouts[dist.CityId] = BuildCityLayoutLocked(dist.CityId, _seed);
            }
            return true;
        }
    }

    public bool MoveRoomNode(string roomId, float x, float y)
    {
        lock (_sync)
        {
            if (!_rooms.TryGetValue(roomId, out EraRoomDef? r)) return false;
            _rooms[roomId] = r with { NodeX = Math.Clamp(x, 0.08f, 0.92f), NodeY = Math.Clamp(y, 0.10f, 0.90f) };
            return true;
        }
    }

    public bool ToggleRoomLink(string roomA, string roomB)
    {
        if (string.Equals(roomA, roomB, StringComparison.OrdinalIgnoreCase)) return false;
        lock (_sync)
        {
            if (!_rooms.TryGetValue(roomA, out EraRoomDef? a) || !_rooms.TryGetValue(roomB, out EraRoomDef? b))
                return false;
            var la = a.ResolvedLinks.ToList();
            var lb = b.ResolvedLinks.ToList();
            bool exists = la.Any(x => x.Equals(b.RoomId, StringComparison.OrdinalIgnoreCase)) ||
                          lb.Any(x => x.Equals(a.RoomId, StringComparison.OrdinalIgnoreCase));
            if (exists)
            {
                la.RemoveAll(x => x.Equals(b.RoomId, StringComparison.OrdinalIgnoreCase));
                lb.RemoveAll(x => x.Equals(a.RoomId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                la.Add(b.RoomId);
                lb.Add(a.RoomId);
            }
            _rooms[a.RoomId] = a with { Links = la };
            _rooms[b.RoomId] = b with { Links = lb };
            return !exists;
        }
    }

    public bool DeleteRoom(string roomId)
    {
        lock (_sync)
        {
            if (!_rooms.TryGetValue(roomId, out EraRoomDef? room))
                return false;
            _rooms.Remove(roomId);
            foreach (string key in _rooms.Keys.ToList())
            {
                EraRoomDef r = _rooms[key];
                if (r.ResolvedLinks.Any(x => x.Equals(roomId, StringComparison.OrdinalIgnoreCase)))
                    _rooms[key] = r with { Links = r.ResolvedLinks.Where(x => !x.Equals(roomId, StringComparison.OrdinalIgnoreCase)).ToList() };
            }
            if (_districts.TryGetValue(room.DistrictId, out EraDistrictDef? dist))
                _cityLayouts[dist.CityId] = BuildCityLayoutLocked(dist.CityId, _seed);
            return true;
        }
    }

    public static string ResolveSavePath(string dataDirectory)
    {
        string directory = Path.Combine(dataDirectory, "world", "maps");
        return File.Exists(Path.Combine(directory, "00_cities.erc"))
            ? directory
            : Path.Combine(dataDirectory, "world", "open_world.erc");
    }

    public void SaveToErcFile(string filePath)
    {
        WorldMapModules modules;
        IReadOnlyList<EraCityDef> cities;
        IReadOnlyList<EraDistrictDef> districts;
        IReadOnlyList<EraRoomDef> rooms;
        lock (_sync)
        {
            cities = _cities.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.CityId, StringComparer.Ordinal).ToList();
            districts = _districts.Values.OrderBy(static d => d.CityId, StringComparer.Ordinal).ThenBy(static d => d.SortOrder).ThenBy(static d => d.DistrictId, StringComparer.Ordinal).ToList();
            rooms = _rooms.Values.Where(r => !_builtRooms.Contains(r.RoomId))
                .OrderBy(static r => r.DistrictId, StringComparer.Ordinal).ThenBy(static r => r.RoomId, StringComparer.Ordinal).ToList();
            modules = _mapModules;
        }
        if (Directory.Exists(filePath))
            modules.Save(filePath, cities, districts, rooms);
        else
            EraGameContentRegistry.SaveWorldErc(filePath, cities, districts, rooms);
        EraGameContentRegistry.InvalidateCache();
    }

    public string BuildDistrictRoomMask(string districtId)
    {
        lock (_sync)
            return BuildDistrictRoomMaskLocked(districtId);
    }

    private string BuildDistrictRoomMaskLocked(string districtId)
    {
        Span<char> mask = stackalloc char[9];
        mask.Fill('0');
        foreach (EraRoomDef r in _rooms.Values.Where(r => string.Equals(r.DistrictId, districtId, StringComparison.OrdinalIgnoreCase)))
        {
            int gx = Math.Clamp((int)MathF.Floor(r.ResolvedNodeX * 3f), 0, 2);
            int gy = Math.Clamp((int)MathF.Floor(r.ResolvedNodeY * 3f), 0, 2);
            mask[gy * 3 + gx] = '1';
        }
        return new string(mask);
    }

    public bool MoveCityGrid(string cityId, int gx, int gy)
    {
        lock (_sync)
        {
            if (!_cities.TryGetValue(cityId, out EraCityDef? c)) return false;
            if (_cities.Values.Any(o => !o.CityId.Equals(cityId, StringComparison.OrdinalIgnoreCase) && o.GridX == gx && o.GridY == gy))
                return false;
            _cities[cityId] = c with { GridX = gx, GridY = gy };
            return true;
        }
    }

    public bool MoveDistrictGrid(string districtId, int gx, int gy)
    {
        lock (_sync)
        {
            if (!_districts.TryGetValue(districtId, out EraDistrictDef? d)) return false;
            if (_districts.Values.Any(o =>
                o.CityId.Equals(d.CityId, StringComparison.OrdinalIgnoreCase) &&
                !o.DistrictId.Equals(districtId, StringComparison.OrdinalIgnoreCase) &&
                o.GridX == gx && o.GridY == gy))
                return false;
            _districts[districtId] = d with { GridX = gx, GridY = gy };
            _cityLayouts[d.CityId] = BuildCityLayoutLocked(d.CityId, _seed);
            return true;
        }
    }

    public bool MoveRoomGrid(string roomId, int gx, int gy)
    {
        lock (_sync)
        {
            if (!_rooms.TryGetValue(roomId, out EraRoomDef? r)) return false;
            if (_rooms.Values.Any(o =>
                o.DistrictId.Equals(r.DistrictId, StringComparison.OrdinalIgnoreCase) &&
                !o.RoomId.Equals(roomId, StringComparison.OrdinalIgnoreCase) &&
                o.GridX == gx && o.GridY == gy))
                return false;
            _rooms[roomId] = r with { GridX = gx, GridY = gy };
            return true;
        }
    }

    private RoguelikeOverworldLayout BuildCityLayoutLocked(string cityId, int baseSeed)
    {
        var cityDistricts = _districts.Values
            .Where(d => string.Equals(d.CityId, cityId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(static d => d.SortOrder)
            .ThenBy(static d => d.GridY)
            .ThenBy(static d => d.GridX)
            .ToList();

        var inputs = cityDistricts
            .Select(static d => new RoguelikeOverworldLayout.NodeGraphInput(
                d.DistrictId,
                d.GridX,
                d.GridY,
                d.ResolvedLinks))
            .ToList();

        int citySalt = 17;
        foreach (char ch in cityId)
            citySalt = unchecked(citySalt * 31 + ch);
        int effectiveSeed = unchecked(baseSeed ^ (citySalt & 0x7FFF));
        if (effectiveSeed == 0) effectiveSeed = 202607;

        if (_useProceduralCluster)
        {
            return RoguelikeOverworldLayout.GenerateProceduralRoguelikeGrid(
                effectiveSeed,
                cityDistricts.Select(static d => d.DistrictId).ToList(),
                BuildDistrictRoomMaskLocked);
        }

        return RoguelikeOverworldLayout.GenerateFromNodes(effectiveSeed, inputs, BuildDistrictRoomMaskLocked);
    }

    private static float RoomDistSq(EraRoomDef a, EraRoomDef b)
    {
        int dx = a.GridX - b.GridX;
        int dy = a.GridY - b.GridY;
        return dx * dx + dy * dy;
    }

    private void EnsureMinimalBootstrapIfEmptyLocked()
    {
        if (_cities.Count > 0 && _districts.Count > 0 && _rooms.Count > 0)
            return;

        if (_cities.Count == 0)
        {
            _cities["city_starlight"] = new EraCityDef(
                "city_starlight", "星辉主城", "原创开放都市", "中央星轨环带", "#38E1FF", "star", 0, "默认初始都市。", 0, "", 0.50f, 0.52f, []);
        }
        if (_districts.Count == 0)
        {
            _districts["dist_starlight_city"] = new EraDistrictDef(
                "dist_starlight_city", "city_starlight", "星辉城区", "现代决斗核心街区", "#38BDF8", "dist_starlight_city", 1, 1, "city_hall", 0, "", 0.50f, 0.50f, []);
        }
        if (_rooms.Count == 0)
        {
            _rooms["city_hall"] = new EraRoomDef(
                "city_hall", "dist_starlight_city", "星辉决斗大厅", "星辉城区的交通与社交枢纽。", 1, 1, "D", false, false, true, "", 0.50f, 0.50f, []);
        }
    }
}
