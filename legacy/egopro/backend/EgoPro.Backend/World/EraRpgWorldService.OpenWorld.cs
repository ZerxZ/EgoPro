using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

/// <summary>
/// <see cref="EraRpgWorldService"/> 的解耦扩展部分：
/// 负责外置 EraScript（<c>data/world/**/*.erc</c>、<c>data/characters/**/*.erc</c>、<c>scripts/*.ers</c>）开放世界同步、
/// 多城市跨城航线旅行、GoRogue 分城九宫格映射以及 <see cref="IEraWorldScriptHost"/> Mod/剧情脚本宿主契约。
/// </summary>
public sealed partial class EraRpgWorldService : IEraWorldScriptHost
{
	private OpenWorldCatalog _openWorld = null!;
	private EraGameContentSnapshot _worldContent = null!;
	private EraWorldScriptEngine? _worldScriptEngine;
	private readonly List<RpgDistrictDef> _dynamicDistricts = [];
	private readonly List<RpgRoomDef> _dynamicRooms = [];
	private readonly Dictionary<string, EraCommandCategoryDef> _eraCommandCategories = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<int, EraCommandDef> _eraCommands = [];
	private Func<string>? _activeDeckNameProvider;
	private Func<int, string>? _cardNameResolver;
	private EraMonsterGenderRegistry? _monsterGenderRegistry;
	private EraCgGalleryService? _cgGallery;
	private PendingExplorationDuelLaunch? _queuedScriptDuel;

	public OpenWorldCatalog OpenWorld => _openWorld;
	public EraWorldScriptEngine? WorldScriptEngine => _worldScriptEngine;
	public EraCgGalleryService? CgGallery => _cgGallery;

	public void AttachCgGallery(EraCgGalleryService gallery)
	{
		if (_cgGallery is not null)
			_cgGallery.GalleryChanged -= OnCgGalleryChanged;
		_cgGallery = gallery;
		_cgGallery.RestoreStage(_state.ActiveCgId, _state.ActiveCgCaption);
		_cgGallery.GalleryChanged += OnCgGalleryChanged;
		Interlocked.Increment(ref _snapshotRevision);
	}

	private void OnCgGalleryChanged(CgGallerySnapshot _)
	{
		Interlocked.Increment(ref _snapshotRevision);
	}
	public IReadOnlyList<RpgRoomDef> GetLoadedRooms()
	{
		lock (_sync)
			return _dynamicRooms.ToList();
	}
	public IReadOnlyList<EraCommandDef> RegisteredEraCommands
	{
		get { lock (_sync) return _eraCommands.Values.OrderBy(static c => c.SortOrder).ThenBy(static c => c.Code).ToList(); }
	}

	public void BindExternalResolvers(
		Func<string>? activeDeckNameProvider = null,
		Func<int, string>? cardNameResolver = null,
		EraMonsterGenderRegistry? monsterGenderRegistry = null)
	{
		lock (_sync)
		{
			_activeDeckNameProvider = activeDeckNameProvider;
			_cardNameResolver = cardNameResolver;
			_monsterGenderRegistry = monsterGenderRegistry;
		}
	}

	public void AttachWorldScripts(IReadOnlyList<string> scriptPaths)
	{
		var merged = new List<string>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string basePath in EraScriptFileLocator.DiscoverScriptFiles())
		{
			string full = Path.GetFullPath(basePath);
			if (seen.Add(full))
				merged.Add(full);
		}
		foreach (string p in scriptPaths)
		{
			if (string.IsNullOrWhiteSpace(p) || !File.Exists(p))
				continue;
			string full = Path.GetFullPath(p);
			// Re-append explicit/Mod script at the end so its exported rules override base defaults
			if (!seen.Add(full))
				merged.RemoveAll(existing => string.Equals(existing, full, StringComparison.OrdinalIgnoreCase));
			merged.Add(full);
		}

		lock (_sync)
		{
			_worldScriptEngine ??= new EraWorldScriptEngine(this);
			_worldScriptEngine.ReloadScripts(merged);
			_worldScriptEngine.TryInvokeHook("on_world_init");
			SaveStateSafe();
		}
	}

	private void InitializeDefaultWorldScriptsInternal()
	{
		IReadOnlyList<string> defaultScripts = EraScriptFileLocator.DiscoverScriptFiles();
		_worldScriptEngine = new EraWorldScriptEngine(this, defaultScripts);
	}

	public void ReloadOpenWorldFromContent(EraGameContentSnapshot content)
	{
		lock (_sync)
		{
			_openWorld.LoadFromContent(content);
			LoadEraCommandsAndStorytellersLocked(content);
			RestoreBuildings();
			bool migrated = MigrateLegacyRenamedNpcIdsLocked();
			bool merged = MergeMissingCharactersFromCatalogLocked();
			RebuildOverworldLayoutInternal();
			SyncIdleCheckpoints();
			AdvanceNpcSchedulesLocked();
			EnsureValidTargetInCurrentRoom();
			if (migrated || merged)
				SaveStateSafe();
			_snapshotRevision++;
		}
	}

	private void InitializeOpenWorldCatalogInternal(EraGameContentSnapshot? content)
	{
		EraGameContentSnapshot resolved = content ?? EraGameContentRegistry.GetOrLoadDefault();
		_openWorld = new OpenWorldCatalog(resolved, _state.OverworldSeed == 0 ? 202607 : _state.OverworldSeed);
		LoadEraCommandsAndStorytellersLocked(resolved);
		SyncDynamicWorldTablesLocked();
	}

	private void LoadEraCommandsAndStorytellersLocked(EraGameContentSnapshot content)
	{
		_worldContent = content;
		ReadHousingCatalog(content);
		_eraCommandCategories.Clear();
		_eraCommands.Clear();
		foreach (EraCommandCategoryDef cat in content.CommandCategories)
			_eraCommandCategories[cat.Id] = cat;
		foreach (EraCommandDef cmd in content.Commands)
			_eraCommands[cmd.Code] = cmd;
		_storyteller.LoadFromContent(content);
	}

	private void SyncDynamicWorldTablesLocked()
	{
		_dynamicDistricts.Clear();
		_dynamicRooms.Clear();
		_districtsById.Clear();
		_roomsById.Clear();

		IReadOnlyList<EraDistrictDef> eraDistricts = _openWorld.GetAllDistricts();
		IReadOnlyList<EraRoomDef> eraRooms = _openWorld.GetAllRooms();

		if (eraDistricts.Count > 0 && eraRooms.Count > 0)
		{
			foreach (EraDistrictDef ed in eraDistricts)
			{
				var def = new RpgDistrictDef(
					Id: ed.DistrictId,
					Name: _worldContent.UiText($"district.{ed.DistrictId}.name", ed.Name),
					Subtitle: _worldContent.UiText($"district.{ed.DistrictId}.subtitle", ed.Subtitle),
					Icon: "✦",
					AccentHex: ed.AccentHex,
					NodeX: ed.ResolvedNodeX,
					NodeY: ed.ResolvedNodeY,
					EntryRoomId: ed.EntryRoomId,
					ConnectedDistrictIds: ed.ResolvedLinks.ToArray(),
					CityId: ed.CityId,
					BackgroundKey: string.IsNullOrWhiteSpace(ed.BackgroundKey) ? ed.DistrictId : ed.BackgroundKey);
				_dynamicDistricts.Add(def);
				_districtsById[def.Id] = def;
			}

			foreach (EraRoomDef er in eraRooms)
			{
				RpgRoomPoiKind poi = ResolveRoomPoiKind(er);

				var rdef = new RpgRoomDef(
					Id: er.RoomId,
					DistrictId: er.DistrictId,
					GridX: er.GridX,
					GridY: er.GridY,
					Name: _worldContent.UiText($"room.{er.RoomId}.name", er.Name),
					Icon: string.IsNullOrWhiteSpace(er.MarkerGlyph) ? "·" : er.MarkerGlyph,
					Description: _worldContent.UiText($"room.{er.RoomId}.description", er.Description),
					PoiKind: poi,
					CanSleepHere: er.CanSleep,
					HasCardShopCounter: er.HasShop,
					IsTransitStation: er.IsTransitHub,
					NodeX: er.ResolvedNodeX,
					NodeY: er.ResolvedNodeY,
					ConnectedRoomIds: er.ResolvedLinks.ToArray());
				_dynamicRooms.Add(rdef);
				_roomsById[rdef.Id] = rdef;
			}
			return;
		}

		// Minimal 1-room isolated unit-test fallback if empty content snapshot was supplied
		foreach (RpgDistrictDef d in MinimalFallbackDistricts)
		{
			_dynamicDistricts.Add(d);
			_districtsById[d.Id] = d;
		}
		foreach (RpgRoomDef r in MinimalFallbackRooms)
		{
			_dynamicRooms.Add(r);
			_roomsById[r.Id] = r;
		}
	}

	private static RpgRoomPoiKind ResolveRoomPoiKind(EraRoomDef er)
	{
		if (!string.IsNullOrWhiteSpace(er.PoiKind))
		{
			return er.PoiKind.Trim().ToLowerInvariant() switch
			{
				"raid" or "raid_entry" or "raidentry" or "gate" => RpgRoomPoiKind.RaidEntry,
				"drop" or "drop_pod" or "drop_pod_spot" or "droppodspot" => RpgRoomPoiKind.DropPodSpot,
				"arena" or "arena_court" or "arenacourt" or "duel" => RpgRoomPoiKind.ArenaCourt,
				"shop" or "shop_counter" or "shopcounter" => RpgRoomPoiKind.ShopCounter,
				"shelter_rest" => RpgRoomPoiKind.ShelterRest,
				"caravan" or "caravan_plaza" or "caravanplaza" or "transit" => RpgRoomPoiKind.CaravanPlaza,
				"bedroom" or "home_bedroom" or "homebedroom" or "sleep" => RpgRoomPoiKind.HomeBedroom,
				"rest" or "shelter" or "shelter_rest" or "shelterrest" => RpgRoomPoiKind.ShelterRest,
				"plaza" => RpgRoomPoiKind.Plaza,
				_ => ResolvePoiFromFlagsAndMarker(er),
			};
		}

		return ResolvePoiFromFlagsAndMarker(er);
	}

	private static RpgRoomPoiKind ResolvePoiFromFlagsAndMarker(EraRoomDef er)
	{
		if (er.CanSleep) return RpgRoomPoiKind.HomeBedroom;
		if (er.HasShop) return RpgRoomPoiKind.ShopCounter;
		return (er.MarkerGlyph ?? "").Trim() switch
		{
			"B" => RpgRoomPoiKind.HomeBedroom,
			"$" => RpgRoomPoiKind.ShopCounter,
			"!" => RpgRoomPoiKind.RaidEntry,
			"." => RpgRoomPoiKind.DropPodSpot,
			"T" => RpgRoomPoiKind.CaravanPlaza,
			"D" => RpgRoomPoiKind.ArenaCourt,
			"R" => RpgRoomPoiKind.ShelterRest,
			_ => er.IsTransitHub ? RpgRoomPoiKind.CaravanPlaza : RpgRoomPoiKind.ShelterRest,
		};
	}

	/// <summary>
	/// 开放世界跨城航线旅行（例如从「星辉主城」乘云翼浮艇 / 跨海快线前往「极光港城」或「苍穹学园浮城」）。
	/// </summary>
	public ExplorationActionOutcome TravelToCityTyped(string cityId)
	{
		string enteredCityId = "";
		string enteredRoomId = "";
		ExplorationActionOutcome outcome;

		lock (_sync)
		{
			EraCityDef? city = _openWorld.FindCity(cityId);
			if (city is null)
				return new ExplorationActionOutcome(false, _worldContent.FormatText("world.map.unknown_city", ("cityId", cityId)), BuildExplorationSnapshotInternal());

			RpgRoomDef curRoom = GetCurrentRoomInternal();
			string curCityId = _openWorld.ResolveCityIdForRoom(curRoom.Id);
			if (string.Equals(curCityId, city.CityId, StringComparison.OrdinalIgnoreCase))
				return new ExplorationActionOutcome(true, _worldContent.FormatText("world.map.in_city", ("city", CityName(city))), BuildExplorationSnapshotInternal());

			string targetRoomId = _openWorld.ResolveEntryRoomForCity(city.CityId);
			if (!_roomsById.TryGetValue(targetRoomId, out RpgRoomDef? targetRoom))
				return new ExplorationActionOutcome(false, _worldContent.FormatText("world.map.inaccessible", ("city", CityName(city))), BuildExplorationSnapshotInternal());

			int travelMin = Math.Clamp(city.TravelMinutes > 0 ? city.TravelMinutes : 30, 10, 120);
			// Lock destination room occupants BEFORE advancing time so nobody vanishes while you are on the way!
			AnchorRoomNpcsLocked(targetRoom.Id, 150);
			AdvanceTimeInternal(travelMin);
			_state.CurrentRoomId = targetRoom.Id;
			if (!_state.VisitedRoomIds.Contains(targetRoom.Id))
				_state.VisitedRoomIds.Add(targetRoom.Id);

			// Bring traveling party companions along across cities!
			foreach (RpgNpcState comp in _state.Npcs.Where(static n => n.IsFollowingPlayer))
				comp.CurrentRoomId = targetRoom.Id;

			_overworldLayout = _openWorld.GetCityOverworldLayout(city.CityId);

			RpgDistrictDef targetDist = GetDistrictInternal(targetRoom.DistrictId);
			AppendDividerEntry($"{CityName(city)} · {targetDist.Name} · {targetRoom.Name}");
			AppendNarrationEntry(
				_worldContent.FormatText("world.map.transit_notice", ("travelMin", travelMin), ("city", CityName(city)), ("targetDist", targetDist.Name), ("targetRoom", targetRoom.Name), ("description", _worldContent.UiText($"city.{city.CityId}.description", city.Description))),
				_worldContent.FormatText("world.map.arrival_title", ("city", CityName(city))));

			_lastStatusMessage = _worldContent.FormatText("world.map.city_status", ("city", CityName(city)), ("targetDist", targetDist.Name), ("travelMin", travelMin));
			_snapshotRevision++;
			SaveStateSafe();
			enteredCityId = city.CityId;
			enteredRoomId = targetRoom.Id;
			outcome = new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}

		// Fire external EraScript story/mod hooks OUTSIDE lock so script callbacks can safely call World.*/Story.*!
		if (_worldScriptEngine is not null && !string.IsNullOrEmpty(enteredCityId))
		{
			_worldScriptEngine.TryInvokeHook("on_enter_city", enteredCityId);
			_worldScriptEngine.TryInvokeHook("on_enter_room", enteredRoomId);
			lock (_sync)
			{
				PendingExplorationDuelLaunch? duel = _queuedScriptDuel;
				_queuedScriptDuel = null;
				outcome = new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), duel);
			}
		}

		return outcome;
	}

	private (List<OpenWorldCitySnapshot> Cities, List<TransitDistrictSnapshot> CurrentCityDistricts, List<TransitDistrictSnapshot> AllCityDistricts)
		BuildMultiCityOverworldSnapshotsLocked(
			RpgDistrictDef curDist,
			string curCityId,
			HashSet<string> visitedSet,
			IReadOnlyList<ExplorationIncidentSnapshot> incidents)
	{
		IReadOnlyList<EraCityDef> cityDefs = _openWorld.GetCities();
		var citySnaps = new List<OpenWorldCitySnapshot>(cityDefs.Count);
		var allDistSnaps = new List<TransitDistrictSnapshot>();
		List<TransitDistrictSnapshot> curCityDistSnaps = [];

		var visitedDistrictIds = visitedSet
			.Select(rid => _roomsById.TryGetValue(rid, out var rm) ? rm.DistrictId : "")
			.Where(static id => !string.IsNullOrEmpty(id))
			.Distinct(StringComparer.Ordinal)
			.ToList();

		foreach (EraCityDef city in cityDefs)
		{
			bool isCurrentCity = string.Equals(city.CityId, curCityId, StringComparison.OrdinalIgnoreCase);
			RoguelikeOverworldLayout layout = _openWorld.GetCityOverworldLayout(city.CityId);
			string focusDistId = isCurrentCity
				? curDist.Id
				: (layout.Sectors.FirstOrDefault()?.DistrictId ?? "");
			HashSet<string> discovered = layout.ComputeDiscoveredSectors(focusDistId, visitedDistrictIds);
			RoguelikeOverworldLayout.SectorNode? focusSec = layout.GetSector(focusDistId);

			int cityNpcCount = 0;
			int cityIncCount = 0;
			var cityDistList = new List<TransitDistrictSnapshot>(layout.Sectors.Count);

			foreach (RoguelikeOverworldLayout.SectorNode sec in layout.Sectors)
			{
				RpgDistrictDef d = GetDistrictInternal(sec.DistrictId);
				int dNpcCnt = _state.Npcs.Count(n => n.IsUnlocked && _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == d.Id);
				int dIncCnt = incidents.Count(inc => string.Equals(inc.DistrictId, d.Id, StringComparison.Ordinal));
				cityNpcCount += dNpcCnt;
				cityIncCount += dIncCnt;

				int hops = isCurrentCity ? layout.ComputeAStarHops(curDist.Id, d.Id) : Math.Max(1, layout.ComputeAStarHops(focusDistId, d.Id));
				int transitMin = isCurrentCity
					? (hops == 0 ? 0 : (6 + hops * 4))
					: Math.Max(20, city.TravelMinutes + hops * 4);
				int totalR = _dynamicRooms.Count(r => string.Equals(r.DistrictId, d.Id, StringComparison.Ordinal));
				int visitedR = _dynamicRooms.Count(r => string.Equals(r.DistrictId, d.Id, StringComparison.Ordinal) && visitedSet.Contains(r.Id));
				bool isDiscovered = !isCurrentCity || discovered.Contains(d.Id) || dIncCnt > 0 || d.Id == "dist_home_shop" || sec.GridX == 1 && sec.GridY == 1;
				bool isDirectConn = isCurrentCity && focusSec is not null && focusSec.ConnectedDistrictIds.Contains(d.Id);

				var snap = new TransitDistrictSnapshot(
					DistrictId: d.Id,
					Name: d.Name,
					Subtitle: d.Subtitle,
					AccentHex: d.AccentHex,
					NodeX: sec.NodeX,
					NodeY: sec.NodeY,
					EntryRoomId: d.EntryRoomId,
					IsCurrent: string.Equals(d.Id, curDist.Id, StringComparison.Ordinal),
					IsConnected: isDirectConn,
					NpcCount: dNpcCnt,
					IncidentCount: dIncCnt,
					ConnectedDistrictIds: sec.ConnectedDistrictIds,
					GridX: sec.GridX,
					GridY: sec.GridY,
					LinkNorth: sec.LinkNorth,
					LinkSouth: sec.LinkSouth,
					LinkEast: sec.LinkEast,
					LinkWest: sec.LinkWest,
					AStarHops: hops,
					TransitMinutes: transitMin,
					BiomeTag: sec.BiomeTag,
					BiomeAccentHex: sec.BiomeAccentHex,
					IsDiscovered: isDiscovered,
					VisitedRooms: visitedR,
					TotalRooms: totalR,
					MicroGridMask: sec.MicroGridMask,
					CityId: city.CityId,
					BackgroundKey: d.BackgroundKey);

				cityDistList.Add(snap);
				allDistSnaps.Add(snap);
			}

			if (isCurrentCity)
				curCityDistSnaps = cityDistList;

			citySnaps.Add(new OpenWorldCitySnapshot(
				CityId: city.CityId,
				Name: CityName(city),
				Subtitle: _worldContent.UiText($"city.{city.CityId}.subtitle", city.Subtitle),
				RegionTag: city.RegionTag,
				AccentHex: city.AccentHex,
				IconKey: city.IconKey,
				IsCurrent: isCurrentCity,
				DistrictCount: cityDistList.Count,
				NpcCount: cityNpcCount,
				IncidentCount: cityIncCount,
				TravelMinutes: isCurrentCity ? 0 : city.TravelMinutes,
				Description: _worldContent.UiText($"city.{city.CityId}.description", city.Description),
				NodeX: city.ResolvedNodeX,
				NodeY: city.ResolvedNodeY,
				ConnectedCityIds: city.ResolvedLinks,
				GridX: city.GridX,
				GridY: city.GridY));
		}

		return (citySnaps, curCityDistSnaps, allDistSnaps);
	}
}
