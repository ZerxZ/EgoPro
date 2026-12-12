using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

/// <summary>
/// <see cref="EraRpgWorldService"/> 的解耦扩展部分：
/// 负责外置 EraScript（<c>data/world/*.erc</c>、<c>data/characters/*.erc</c>、<c>scripts/*.ers</c>）开放世界同步、
/// 多城市跨城航线旅行、GoRogue 分城九宫格映射以及 <see cref="IEraWorldScriptHost"/> Mod/剧情脚本宿主契约。
/// </summary>
public sealed partial class EraRpgWorldService : IEraWorldScriptHost
{
	private OpenWorldCatalog _openWorld = null!;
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
		ReadHousingCatalog(content);
		_eraCommandCategories.Clear();
		_eraCommands.Clear();
		foreach (EraCommandCategoryDef cat in content.CommandCategories)
			_eraCommandCategories[cat.Id] = cat;
		foreach (EraCommandDef cmd in content.Commands)
			_eraCommands[cmd.Code] = cmd;
		_storyteller.LoadFromContent(content);
	}

	private (List<CommandCategorySnapshot> Categories, List<CommandButtonSnapshot> CatAll, List<CommandButtonSnapshot> Radial)
		BuildDeclarativeCommandMatrixLocked(
			string curCityName,
			RpgDistrictDef curDist,
			RpgRoomDef curRoom,
			TargetNpcSnapshot? focusedSnap,
			TargetNpcSnapshot? leadSnap,
			int presentCount,
			int partyCount,
			int unlockedSpirits,
			int totalSpirits,
			int shopCustomerCount,
			int shopStaffCnt,
			int incidentCount,
			string stShort,
			int coins,
			bool hasTarget,
			bool hasRoomDuelInc,
			bool hasAnyInc,
			bool canTalk,
			bool can2v2,
			bool targetFollowing,
			bool hasRoomSpirit)
	{
		var categories = new List<CommandCategorySnapshot>(Math.Max(5, _eraCommandCategories.Count));
		foreach (EraCommandCategoryDef catDef in _eraCommandCategories.Values
			.OrderBy(static c => c.SortOrder)
			.ThenBy(static c => c.Id, StringComparer.Ordinal))
		{
			categories.Add(new CommandCategorySnapshot(
				Key: catDef.Id,
				Label: string.IsNullOrWhiteSpace(catDef.Label) ? catDef.Id : catDef.Label,
				IconKey: string.IsNullOrWhiteSpace(catDef.IconKey) ? "sparkles" : catDef.IconKey,
				AccentHex: string.IsNullOrWhiteSpace(catDef.AccentHex) ? "#38E1FF" : catDef.AccentHex,
				Commands: []));
		}

		if (categories.Count == 0)
		{
			categories.Add(new CommandCategorySnapshot("all", "常用行动", "star", "#FBBF24", []));
		}

		var radial = new List<CommandButtonSnapshot>(8);

		void PlaceInCategory(string categoryKey, CommandButtonSnapshot btn)
		{
			if (string.IsNullOrWhiteSpace(categoryKey))
				return;
			int catIdx = categories.FindIndex(c => c.Key.Equals(categoryKey, StringComparison.OrdinalIgnoreCase));
			if (catIdx < 0)
			{
				categories.Add(new CommandCategorySnapshot(categoryKey, categoryKey, "sparkles", btn.AccentHex, []));
				catIdx = categories.Count - 1;
			}
			var list = categories[catIdx].Commands.ToList();
			int existingIdx = list.FindIndex(b => b.Code == btn.Code);
			if (existingIdx >= 0)
				list[existingIdx] = btn;
			else if (list.Count < 15)
				list.Add(btn);
			categories[catIdx] = categories[catIdx] with { Commands = list };
		}

		foreach (EraCommandDef cmd in _eraCommands.Values
			.OrderBy(static c => c.SortOrder)
			.ThenBy(static c => c.Code))
		{
			string actionKey = !string.IsNullOrWhiteSpace(cmd.ActionKey) ? cmd.ActionKey : cmd.Id;
			string label = cmd.Label;
			string sub = cmd.Subtitle;
			string icon = string.IsNullOrWhiteSpace(cmd.IconKey) ? "sparkles" : cmd.IconKey;
			bool enabled = true;

			if (cmd.RequireNpc && !hasTarget) { enabled = false; sub = "需同室角色"; }
			else if (cmd.RequireShop && !curRoom.HasCardShopCounter) { enabled = false; sub = "需卡店场景"; }
			else if (cmd.RequireSleep && !curRoom.CanSleepHere) { enabled = false; sub = "需就寝卧室"; }
			else if (cmd.MinStamina > 0 && _state.Stamina < cmd.MinStamina) { enabled = false; sub = $"需 {cmd.MinStamina} 体力"; }
			else if (cmd.MinDp > 0 && coins < cmd.MinDp) { enabled = false; sub = $"需 {cmd.MinDp} DP"; }

			switch (actionKey)
			{
				case "talk":
					label = _state.IsGroupInteractionMode ? "多人畅谈" : cmd.Label;
					sub = _state.IsGroupInteractionMode
						? $"已选 {presentCount} 人"
						: (hasTarget ? $"与 {focusedSnap!.ShortName} 聊" : "同室无人");
					icon = _state.IsGroupInteractionMode ? "users" : icon;
					enabled = canTalk;
					break;
				case "duel_1v1":
					sub = hasTarget ? $"挑战 {focusedSnap!.ShortName}" : (hasRoomDuelInc ? "迎战事件" : "需决斗对手");
					enabled = hasTarget || hasRoomDuelInc;
					break;
				case "duel_2v2":
					sub = leadSnap is not null ? $"搭档 {leadSnap.ShortName}" : (hasTarget ? $"邀 {focusedSnap!.ShortName}" : "需同行搭档");
					enabled = can2v2;
					break;
				case "companion":
					label = targetFollowing ? "暂别同行" : cmd.Label;
					sub = hasTarget ? $"当前同行 {partyCount} 人" : "同室无人";
					enabled = hasTarget;
					break;
				case "gift":
					if (_state.IsGroupInteractionMode)
					{
						int cost = GiftCostLocked() * presentCount;
						label = "多人赠礼";
						sub = $"{presentCount} 人 · {cost} DP";
						enabled = presentCount >= 2 && coins >= cost;
					}
					else enabled = hasTarget;
					break;
				case "dismiss_party":
					sub = partyCount > 0 ? $"暂别 {partyCount} 人" : "当前无同行";
					enabled = partyCount > 0;
					break;
				case "toggle_group":
					label = _state.IsGroupInteractionMode ? "切回单人" : cmd.Label;
					break;
				case "tackle_incident":
					sub = hasAnyInc ? $"直奔处理 ({incidentCount})" : "暂无活跃电报";
					enabled = hasAnyInc;
					break;
				case "transit":
					sub = $"{curCityName} · {curDist.Name}";
					break;
				case "card_shop":
					sub = shopCustomerCount > 0 ? $"待客 {shopCustomerCount} 人" : cmd.Subtitle;
					break;
				case "travel_district":
				{
					bool isHere = !string.IsNullOrWhiteSpace(cmd.TargetParam)
						&& string.Equals(curDist.Id, cmd.TargetParam, StringComparison.OrdinalIgnoreCase);
					sub = isHere ? "当前所在" : cmd.Subtitle;
					enabled = !isHere;
					break;
				}
				case "character_info":
					sub = $"档案 · 同行 {partyCount}";
					break;
				case "spirit_chamber":
					sub = $"已唤醒 {unlockedSpirits}/{totalSpirits}";
					break;
				case "batch_spirits":
					sub = $"召唤收藏卡灵 ({unlockedSpirits})";
					enabled = unlockedSpirits > 0;
					break;
				case "toggle_staff":
					label = focusedSnap is { AssignedToShop: true } ? "撤回店员" : cmd.Label;
					sub = hasTarget ? $"在岗 {shopStaffCnt} 人" : "需选中角色";
					enabled = hasTarget;
					break;
				case "dismiss_spirits":
					sub = hasRoomSpirit ? cmd.Subtitle : "同室无卡灵";
					enabled = hasRoomSpirit;
					break;
				case "inspect_shop":
					sub = $"+{55 + shopStaffCnt * 35}DP · +4口碑";
					break;
				case "cycle_storyteller":
					sub = stShort;
					break;
			}

			var btn = new CommandButtonSnapshot(
				Code: cmd.Code,
				CodeText: cmd.Code.ToString(),
				ActionId: actionKey,
				Label: label,
				SubLabel: sub,
				IconKey: icon,
				Enabled: enabled,
				IsDuelPrimary: cmd.IsHighlight,
				AccentHex: cmd.AccentHex,
				ShowInRadial: cmd.ShowInRadial);

			PlaceInCategory(cmd.CategoryId, btn);
			foreach (string extraCat in cmd.ResolvedExtraCategories)
				PlaceInCategory(extraCat, btn);

			if (cmd.ShowInRadial && radial.Count < 8 && radial.All(r => r.Code != btn.Code))
				radial.Add(btn);
		}

		int allIdx = categories.FindIndex(static c => c.Key.Equals("all", StringComparison.OrdinalIgnoreCase));
		List<CommandButtonSnapshot> catAll = allIdx >= 0 ? categories[allIdx].Commands.ToList() : categories[0].Commands.ToList();
		return (categories, catAll, radial);
	}

	private bool TryPrepareEraScriptCommandLocked(int commandCode, out EraCommandDef? cmd, out string roomId, out string targetId)
	{
		if (_eraCommands.TryGetValue(commandCode, out cmd))
		{
			roomId = GetCurrentRoomInternal().Id;
			targetId = ResolveTargetInternal(null)?.Id ?? "";
			return true;
		}
		cmd = null;
		roomId = "";
		targetId = "";
		return false;
	}

	private ExplorationActionOutcome ExecutePreparedEraScriptCommand(EraCommandDef cmd, string roomId, string targetId)
	{
		if (string.Equals(cmd.ActionKey, "travel_district", StringComparison.OrdinalIgnoreCase)
			&& !string.IsNullOrWhiteSpace(cmd.TargetParam))
		{
			return TravelToDistrictTyped(cmd.TargetParam);
		}

		if (string.Equals(cmd.ScriptHook, "on_cmd_vn_theater", StringComparison.OrdinalIgnoreCase) || cmd.Code == 605)
		{
			lock (_sync)
			{
				_lastStatusMessage = "正在进入剧情对话。";
				_snapshotRevision++;
				return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "vn_theater");
			}
		}

		if (!string.IsNullOrWhiteSpace(targetId))
		{
			lock (_sync)
				AnchorRoomNpcsLocked(roomId, 180);
		}

		bool hookInvoked = !string.IsNullOrWhiteSpace(cmd.ScriptHook) &&
						   _worldScriptEngine is not null &&
						   _worldScriptEngine.TryInvokeHook(cmd.ScriptHook, cmd.Code, roomId, targetId);

		lock (_sync)
		{
			if (!hookInvoked)
			{
				AppendNarrationEntry($"你执行了外部剧本行动【{cmd.Label}】。（提示：在 scripts/world_story.ers 中定义 export function {cmd.ScriptHook}(code, room_id, target_id) 即可接管逻辑）", $"✦ {cmd.Label}");
				_lastStatusMessage = $"已触发剧本行动「{cmd.Label}」";
			}
			PendingExplorationDuelLaunch? duel = _queuedScriptDuel;
			_queuedScriptDuel = null;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, string.IsNullOrWhiteSpace(_lastStatusMessage) ? $"已执行「{cmd.Label}」" : _lastStatusMessage, BuildExplorationSnapshotInternal(), duel);
		}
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
					Name: ed.Name,
					Subtitle: ed.Subtitle,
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
					Name: er.Name,
					Icon: string.IsNullOrWhiteSpace(er.MarkerGlyph) ? "·" : er.MarkerGlyph,
					Description: er.Description,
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
		foreach (RpgDistrictDef d in s_minimalFallbackDistricts)
		{
			_dynamicDistricts.Add(d);
			_districtsById[d.Id] = d;
		}
		foreach (RpgRoomDef r in s_minimalFallbackRooms)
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

	private static readonly IReadOnlyDictionary<string, string> s_legacyNpcIdMigrations =
		new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			["longgong_aori"] = "ryugu_aori",
			["longgong_aone"] = "ryugu_aone",
			["longgong_aoya"] = "ryugu_aoya",
		};

	private bool MigrateLegacyRenamedNpcIdsLocked()
	{
		if (_state.Npcs.Count == 0)
			return false;

		bool changed = false;
		foreach ((string oldId, string newId) in s_legacyNpcIdMigrations)
		{
			RpgNpcState? legacy = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, oldId, StringComparison.OrdinalIgnoreCase));
			if (legacy is null)
				continue;

			RpgNpcState? modern = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, newId, StringComparison.OrdinalIgnoreCase));
			if (modern is null)
			{
				legacy.Id = newId;
				if (string.Equals(legacy.AvatarKey, oldId, StringComparison.OrdinalIgnoreCase))
					legacy.AvatarKey = newId;
			}
			else
			{
				modern.Favorability = Math.Max(modern.Favorability, legacy.Favorability);
				modern.TalkStage = Math.Max(modern.TalkStage, legacy.TalkStage);
				modern.DuelsFought = Math.Max(modern.DuelsFought, legacy.DuelsFought);
				modern.IsFavorite |= legacy.IsFavorite;
				if (modern.FavoriteSlot == 0 && legacy.FavoriteSlot > 0)
					modern.FavoriteSlot = legacy.FavoriteSlot;
				_state.Npcs.Remove(legacy);
			}

			if (string.Equals(_state.SelectedTargetNpcId, oldId, StringComparison.OrdinalIgnoreCase))
				_state.SelectedTargetNpcId = newId;
			changed = true;
		}
		return changed;
	}

	private bool MergeMissingCharactersFromCatalogLocked()
	{
		IReadOnlyList<EraCharaDef> eraChars = _openWorld.GetCharacters();
		if (eraChars.Count == 0)
			return false;

		bool changed = false;
		var existingById = new Dictionary<string, RpgNpcState>(StringComparer.OrdinalIgnoreCase);
		foreach (RpgNpcState n in _state.Npcs)
		{
			if (!string.IsNullOrWhiteSpace(n.Id))
				existingById.TryAdd(n.Id, n);
		}

		foreach (EraCharaDef ch in eraChars)
		{
			string homeRoom = _roomsById.ContainsKey(ch.HomeRoomId)
				? ch.HomeRoomId
				: _openWorld.ResolveEntryRoomForCity(ch.HomeCityId);
			if (!_roomsById.ContainsKey(homeRoom))
				homeRoom = _dynamicRooms.Count > 0 ? _dynamicRooms[0].Id : "city_hall";

			string homeDistrict = !string.IsNullOrWhiteSpace(ch.HomeDistrictId) && _districtsById.ContainsKey(ch.HomeDistrictId)
				? ch.HomeDistrictId
				: (_roomsById.TryGetValue(homeRoom, out RpgRoomDef? hr) ? hr.DistrictId : "dist_starlight_city");

			if (existingById.TryGetValue(ch.Id, out RpgNpcState? existing))
			{
				if (!existing.IsCardSpirit && (string.IsNullOrWhiteSpace(existing.CurrentRoomId) || !_roomsById.ContainsKey(existing.CurrentRoomId)))
				{
					existing.CurrentRoomId = homeRoom;
					changed = true;
				}
				if (!_districtsById.ContainsKey(existing.HomeDistrictId))
				{
					existing.HomeDistrictId = homeDistrict;
					changed = true;
				}
				if (string.IsNullOrWhiteSpace(existing.AvatarKey) && !string.IsNullOrWhiteSpace(ch.AvatarKey))
				{
					existing.AvatarKey = ch.AvatarKey;
					changed = true;
				}
				if (string.IsNullOrWhiteSpace(existing.Name) && !string.IsNullOrWhiteSpace(ch.Name))
				{
					existing.Name = ch.Name;
					changed = true;
				}
				if (_state.GameMode == EraWorldGameMode.Free && existing.IsCardSpirit && !existing.IsUnlocked)
				{
					existing.IsUnlocked = true;
					changed = true;
				}
				continue;
			}

			bool unlocked = !ch.IsCardSpirit || ch.Id == "spirit_amber" || _state.GameMode == EraWorldGameMode.Free;
			_state.Npcs.Add(new RpgNpcState
			{
				Id = ch.Id,
				Name = ch.Name,
				Title = ch.Title,
				Gender = ch.Gender,
				AvatarKey = ch.AvatarKey,
				AccentHex = ch.AccentHex,
				PreferredDeckId = ch.PreferredDeckId,
				HomeDistrictId = homeDistrict,
				CurrentRoomId = ch.IsCardSpirit ? "" : homeRoom,
				Favorability = Math.Clamp(ch.StartFavor * 5, 0, 600),
				DuelDrive = 48f,
				ShopCuriosity = 40f,
				Rest = 88f,
				Mood = ch.StartMood,
				ThoughtTag = ch.IsCardSpirit ? ch.UnlockHint : $"✦ {ch.Personality}",
				IsCardSpirit = ch.IsCardSpirit,
				IsUnlocked = unlocked,
				IsFavorite = ch.Id == "spirit_amber",
				LinkedCardCode = ch.LinkedCardCode,
				PersonalityArchetype = ch.Personality,
			});
			AnchorNpcInCurrentRoomLocked(ch.Id, 180);
			existingById[ch.Id] = _state.Npcs[^1];
			changed = true;
		}
		return changed;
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
				return new ExplorationActionOutcome(false, $"未找到开放世界城市：{cityId}", BuildExplorationSnapshotInternal());

			RpgRoomDef curRoom = GetCurrentRoomInternal();
			string curCityId = _openWorld.ResolveCityIdForRoom(curRoom.Id);
			if (string.Equals(curCityId, city.CityId, StringComparison.OrdinalIgnoreCase))
				return new ExplorationActionOutcome(true, $"你当前已身处【{city.Name}】。", BuildExplorationSnapshotInternal());

			string targetRoomId = _openWorld.ResolveEntryRoomForCity(city.CityId);
			if (!_roomsById.TryGetValue(targetRoomId, out RpgRoomDef? targetRoom))
				return new ExplorationActionOutcome(false, $"城市【{city.Name}】尚未配置可抵达的入口房间。", BuildExplorationSnapshotInternal());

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
			AppendDividerEntry($"{city.Name} · {targetDist.Name} · {targetRoom.Name}");
			AppendNarrationEntry(
				$"搭乘跨城星轨航线历时 {travelMin} 分钟，顺利抵达开放都市【{city.Name}】的「{targetDist.Name} · {targetRoom.Name}」！{city.Description}",
				$"✦ 抵达 {city.Name}");

			_lastStatusMessage = $"已抵达【{city.Name}】· {targetDist.Name}（耗时 {travelMin} 分钟）。";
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
				Name: city.Name,
				Subtitle: city.Subtitle,
				RegionTag: city.RegionTag,
				AccentHex: city.AccentHex,
				IconKey: city.IconKey,
				IsCurrent: isCurrentCity,
				DistrictCount: cityDistList.Count,
				NpcCount: cityNpcCount,
				IncidentCount: cityIncCount,
				TravelMinutes: isCurrentCity ? 0 : city.TravelMinutes,
				Description: city.Description,
				NodeX: city.ResolvedNodeX,
				NodeY: city.ResolvedNodeY,
				ConnectedCityIds: city.ResolvedLinks,
				GridX: city.GridX,
				GridY: city.GridY));
		}

		return (citySnaps, curCityDistSnaps, allDistSnaps);
	}

	private string ComputeDuelistRankTitleLocked(int reputation)
	{
		if (_worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeString("calc_duelist_rank_title", out string scriptedTitle, reputation) &&
			!string.IsNullOrWhiteSpace(scriptedTitle))
		{
			return scriptedTitle;
		}
		return "决斗者";
	}

	private IReadOnlyList<string> BuildPlayerTalentsLocked(int unlockedSpirits, int reputation)
	{
		var list = new List<string>(8)
		{
			"原初决斗者",
			$"性别·{FormatGenderLabel(CurrentPlayerProfile.Gender)}",
			"卡店经营者",
		};
		if (_state.GameMode == EraWorldGameMode.Free) list.Add("自由星轨行者");
		else list.Add("星辉物语主角");
		if (unlockedSpirits > 0) list.Add($"卡灵共鸣者({unlockedSpirits})");
		if (_state.TotalDuelsWon >= 3) list.Add("连胜新锐");
		if (reputation >= 50) list.Add("街区名人");
		if (_openWorld.GetCities().Count >= 3) list.Add("跨城旅人");
		return list;
	}

	// =========================================================================
	// IEraWorldScriptHost Implementation (Clean Decoupled EraScript Mod/Story API)
	// =========================================================================

	string IEraWorldScriptHost.CurrentCityId { get { lock (_sync) return _openWorld.ResolveCityIdForRoom(GetCurrentRoomInternal().Id); } }
	string IEraWorldScriptHost.CurrentDistrictId { get { lock (_sync) return GetCurrentRoomInternal().DistrictId; } }
	string IEraWorldScriptHost.CurrentRoomId { get { lock (_sync) return GetCurrentRoomInternal().Id; } }
	string IEraWorldScriptHost.CurrentRoomName { get { lock (_sync) return GetCurrentRoomInternal().Name; } }
	string IEraWorldScriptHost.CurrentRoomPoi { get { lock (_sync) return GetCurrentRoomInternal().PoiKind.ToString(); } }
	bool IEraWorldScriptHost.CanSleepInCurrentRoom { get { lock (_sync) return GetCurrentRoomInternal().CanSleepHere; } }
	int IEraWorldScriptHost.CurrentDay { get { lock (_sync) return _state.Day; } }
	string IEraWorldScriptHost.CurrentTimeSlot { get { lock (_sync) return GetTimeSlotLabel(); } }
	int IEraWorldScriptHost.PlayerDp => _cardShop.GetEconomySummary().Coins;
	int IEraWorldScriptHost.PlayerReputation => _cardShop.GetEconomySummary().Reputation;
	string IEraWorldScriptHost.PlayerName => CurrentPlayerProfile.Name;
	string IEraWorldScriptHost.PlayerGenderKey => CurrentPlayerProfile.Gender.ToKey();
	int IEraWorldScriptHost.PlayerStamina { get { lock (_sync) return _state.Stamina; } }
	int IEraWorldScriptHost.PlayerMaxStamina { get { lock (_sync) return _state.MaxStamina; } }
	int IEraWorldScriptHost.PlayerSpirit { get { lock (_sync) return _state.Spirit; } }
	int IEraWorldScriptHost.PlayerMaxSpirit { get { lock (_sync) return _state.MaxSpirit; } }
	int IEraWorldScriptHost.PlayerMood { get { lock (_sync) return _state.Mood; } }
	int IEraWorldScriptHost.PartyCount { get { lock (_sync) return _state.Npcs.Count(static n => n.IsFollowingPlayer); } }
	bool IEraWorldScriptHost.IsGroupMode { get { lock (_sync) return _state.IsGroupInteractionMode; } }
	int IEraWorldScriptHost.ShopStaffCount => _cardShop.AssignedStaffCount;
	int IEraWorldScriptHost.TotalDuelsWon { get { lock (_sync) return _state.TotalDuelsWon; } }
	int IEraWorldScriptHost.OpenWorldCityCount { get { lock (_sync) return _openWorld.GetCities().Count; } }
	string IEraWorldScriptHost.GameModeKey { get { lock (_sync) return _state.GameMode == EraWorldGameMode.Free ? "free" : "story"; } }

	int IEraWorldScriptHost.AddDp(int delta, string reason)
	{
		if (delta > 0)
			_cardShop.GrantStorytellerReward(delta, 0, reason: reason);
		else if (delta < 0)
			_cardShop.TrySpendCoins(-delta, reason);
		lock (_sync) _snapshotRevision++;
		return _cardShop.GetEconomySummary().Coins;
	}

	bool IEraWorldScriptHost.TrySpendDp(int amount, string reason)
	{
		bool ok = _cardShop.TrySpendCoins(amount, reason);
		if (ok) { lock (_sync) _snapshotRevision++; }
		return ok;
	}

	int IEraWorldScriptHost.AddReputation(int delta, string reason)
	{
		if (delta > 0) _cardShop.GrantStorytellerReward(0, delta, reason: reason);
		lock (_sync) _snapshotRevision++;
		return _cardShop.GetEconomySummary().Reputation;
	}

	void IEraWorldScriptHost.GrantReward(int dp, int rep, int cardCode, string rarity, string reason)
	{
		CardShopRarity r = ParseScriptCardRarity(rarity);
		_cardShop.GrantStorytellerReward(dp, rep, cardCode, r, reason);
		lock (_sync) _snapshotRevision++;
	}

	int IEraWorldScriptHost.AddStamina(int delta)
	{
		lock (_sync)
		{
			_state.Stamina = Math.Clamp(_state.Stamina + delta, 0, _state.MaxStamina);
			_snapshotRevision++;
			return _state.Stamina;
		}
	}

	int IEraWorldScriptHost.AddSpirit(int delta)
	{
		lock (_sync)
		{
			_state.Spirit = Math.Clamp(_state.Spirit + delta, 0, _state.MaxSpirit);
			_snapshotRevision++;
			return _state.Spirit;
		}
	}

	int IEraWorldScriptHost.AddMood(int delta)
	{
		lock (_sync)
		{
			_state.Mood = Math.Clamp(_state.Mood + delta, 0, 100);
			_snapshotRevision++;
			return _state.Mood;
		}
	}

	int IEraWorldScriptHost.SetMood(int value)
	{
		lock (_sync)
		{
			_state.Mood = Math.Clamp(value, 0, 100);
			_snapshotRevision++;
			return _state.Mood;
		}
	}

	void IEraWorldScriptHost.AdvanceTime(int minutes)
	{
		lock (_sync)
		{
			AdvanceTimeInternal(minutes);
			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EnsureSleepBedroom()
	{
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			if (!room.CanSleepHere)
			{
				_state.CurrentRoomId = "home_bedroom";
				MarkRoomVisitedInternal("home_bedroom");
			}
		}
	}

	int IEraWorldScriptHost.AdvanceNextMorning(int moodGain, int minMorningMood, int staffFavorBonus)
	{
		int staffCoins;
		lock (_sync)
		{
			_state.Day++;
			SettleProperties();
			_state.MinuteOfDay = 8 * 60;
			_state.WeatherIndex = _rng.Next(s_weathers.Length);
			_state.Stamina = _state.MaxStamina;
			_state.Spirit = _state.MaxSpirit;
			_state.Mood = Math.Clamp(_state.Mood + moodGain, Math.Clamp(minMorningMood, 0, 100), 100);

			foreach (RpgNpcState npc in _state.Npcs)
			{
				npc.Rest = 92f;
				npc.DuelDrive = 42f + _rng.Next(28);
				npc.ShopCuriosity = 36f + _rng.Next(26);
				npc.Mood = MathF.Max(74f, npc.Mood);
				if (npc.IsFollowingPlayer)
				{
					npc.CurrentRoomId = _state.CurrentRoomId;
				}
				else if (!npc.IsCardSpirit && !npc.AssignedToShop && npc.IsUnlocked && (Lease(npc.Id).Building != null || _rng.Next(100) < 65))
				{
					string? preferredHome = ResolveCanonicalHomeRoomLocked(npc);
					if (!string.IsNullOrEmpty(preferredHome))
						npc.CurrentRoomId = preferredHome;
				}
				AnchorNpcInCurrentRoomLocked(npc.Id, 120 + _rng.Next(60));
			}

			var restockRes = _cardShop.RestockAllBoxes(isDailyAutoRestock: true);
			(staffCoins, _, int staffCnt, string staffSummary) = _cardShop.ApplyDailyStaffPassiveRevenue();
			if (staffCnt > 0 && staffFavorBonus > 0)
			{
				foreach (RpgNpcState npc in _state.Npcs.Where(static n => n.AssignedToShop))
					npc.Favorability = Math.Clamp(npc.Favorability + staffFavorBonus, 0, 999);
			}

			TickNpcRoomRoutines(minutesElapsed: 30, emitPlayerRoomLogs: false);
			EnsureValidTargetInCurrentRoom();

			string restockNote = restockRes.TryGetValue("restocked_packs", out var rp) && rp is int rpi && rpi > 0
				? $" 卡店晨间物流已自动补满 {rpi} 包卡箱。"
				: "";
			AppendIncidentEntry(
				$"第 {_state.Day} 天（{GetWeekdayLabel()}）· {GetWeatherLabel()}",
				$"一夜好眠，体力与精气已完全回满！晨光洒进店长卧室，星辉城区的决斗者们开始了新一天的决斗日常。{restockNote}",
				"#E6C682");
			OnWorldClockChanged?.Invoke(_state.Day, GetTimeSlotLabel());
			if (!string.IsNullOrWhiteSpace(staffSummary))
				AppendSystemEntry(staffSummary);
			_snapshotRevision++;
		}
		_worldScriptEngine?.TryInvokeHook("on_day_start", ((IEraWorldScriptHost)this).CurrentDay);
		return staffCoins;
	}

	int IEraWorldScriptHost.IncrementExplorations()
	{
		lock (_sync)
			return ++_state.TotalExplorations;
	}

	int IEraWorldScriptHost.RecordDuelStats(bool playerWon)
	{
		lock (_sync)
		{
			_state.TotalDuelsPlayed++;
			if (playerWon) _state.TotalDuelsWon++;
			return _state.TotalDuelsWon;
		}
	}

	string IEraWorldScriptHost.RevealDistrictIntel(string districtId)
	{
		lock (_sync)
		{
			string distId = string.IsNullOrWhiteSpace(districtId) ? GetCurrentRoomInternal().DistrictId : districtId.Trim();
			foreach (RpgRoomDef dr in _dynamicRooms.Where(r => r.DistrictId == distId))
				MarkRoomVisitedInternal(dr.Id);

			var distNpcs = _state.Npcs
				.Where(n => n.IsUnlocked && _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == distId)
				.ToList();
			return distNpcs.Count > 0
				? string.Join("、", distNpcs.Select(n => $"{n.Name.Split('·')[^1].Trim()}({_roomsById[n.CurrentRoomId].Name})"))
				: "本片区目前较安静，可打开节点大地图前往其它街区或城市看看";
		}
	}

	string IEraWorldScriptHost.TriggerStorytellerNow(string districtId)
	{
		string distId;
		lock (_sync)
			distId = string.IsNullOrWhiteSpace(districtId) ? GetCurrentRoomInternal().DistrictId : districtId.Trim();
		var stRes = _storyteller.TriggerNow(distId, null);
		return stRes.TryGetValue("message", out var m) && m is string s ? s : "探索中触发了新的街区事件！";
	}

	int IEraWorldScriptHost.RollRandomEgoCard()
	{
		lock (_sync)
		{
			var entries = OriginalEgoArchetypePack.Entries;
			return entries.Count > 0 ? entries[_rng.Next(entries.Count)].Id : OriginalEgoArchetypePack.EgoAceDragonCode;
		}
	}

	int IEraWorldScriptHost.NextRand(int maxExclusive)
	{
		if (maxExclusive <= 1) return 0;
		lock (_sync)
			return _rng.Next(maxExclusive);
	}

	bool IEraWorldScriptHost.TravelCity(string cityId) => TravelToCityTyped(cityId).Success;
	bool IEraWorldScriptHost.TravelDistrict(string districtId) => TravelToDistrictTyped(districtId).Success;
	bool IEraWorldScriptHost.MoveToRoom(string roomId) => MoveToRoomTyped(roomId).Success;

	string IEraWorldScriptHost.GetFlag(string key)
	{
		lock (_sync)
			return _state.ScriptFlags.TryGetValue(key, out string? v) ? v : "";
	}

	void IEraWorldScriptHost.SetFlag(string key, string value)
	{
		lock (_sync)
		{
			_state.ScriptFlags[key] = value ?? "";
			_snapshotRevision++;
		}
	}

	bool IEraWorldScriptHost.HasFlag(string key)
	{
		lock (_sync)
			return _state.ScriptFlags.TryGetValue(key, out string? v) && !string.IsNullOrEmpty(v) && v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase);
	}

	string IEraWorldScriptHost.GetOnboardingStage() => GetTushanOnboardingStage();
	bool IEraWorldScriptHost.CompleteDuelistRegistration() => CompleteTushanDuelistRegistration();
	string IEraWorldScriptHost.AdoptCrisisStarterDeck(string deckId) => AdoptCrisisStarterDeck(deckId);
	string IEraWorldScriptHost.ResolveMonthlyDebtBill(string reliefKey) => ResolveMonthlyDebtBill(reliefKey);

	bool IEraWorldScriptHost.RegisterDynamicCity(EraCityDef city)
	{
		lock (_sync)
		{
			bool ok = _openWorld.UpsertCity(city);
			if (ok) { SyncDynamicWorldTablesLocked(); _snapshotRevision++; }
			return ok;
		}
	}

	bool IEraWorldScriptHost.RegisterDynamicDistrict(EraDistrictDef district)
	{
		lock (_sync)
		{
			bool ok = _openWorld.UpsertDistrict(district);
			if (ok) { SyncDynamicWorldTablesLocked(); RebuildOverworldLayoutInternal(); _snapshotRevision++; }
			return ok;
		}
	}

	bool IEraWorldScriptHost.RegisterDynamicRoom(EraRoomDef room)
	{
		lock (_sync)
		{
			bool ok = _openWorld.UpsertRoom(room);
			if (ok) { SyncDynamicWorldTablesLocked(); RebuildOverworldLayoutInternal(); _snapshotRevision++; }
			return ok;
		}
	}

	bool IEraWorldScriptHost.ConnectCities(string cityA, string cityB)
	{
		lock (_sync)
		{
			bool connected = _openWorld.ToggleCityLink(cityA, cityB);
			_snapshotRevision++;
			return connected;
		}
	}

	bool IEraWorldScriptHost.ConnectDistricts(string districtA, string districtB)
	{
		lock (_sync)
		{
			bool connected = _openWorld.ToggleDistrictLink(districtA, districtB);
			SyncDynamicWorldTablesLocked();
			RebuildOverworldLayoutInternal();
			_snapshotRevision++;
			return connected;
		}
	}

	bool IEraWorldScriptHost.ConnectRooms(string roomA, string roomB)
	{
		lock (_sync)
		{
			bool connected = _openWorld.ToggleRoomLink(roomA, roomB);
			SyncDynamicWorldTablesLocked();
			_snapshotRevision++;
			return connected;
		}
	}

	bool IEraWorldScriptHost.RegisterCommandCategory(EraCommandCategoryDef category)
	{
		if (string.IsNullOrWhiteSpace(category.Id)) return false;
		lock (_sync)
		{
			_eraCommandCategories[category.Id] = category;
			_snapshotRevision++;
			return true;
		}
	}

	bool IEraWorldScriptHost.RegisterCommand(EraCommandDef command)
	{
		if (command.Code <= 0 || string.IsNullOrWhiteSpace(command.Label)) return false;
		lock (_sync)
		{
			_eraCommands[command.Code] = command;
			_snapshotRevision++;
			return true;
		}
	}

	bool IEraWorldScriptHost.RegisterStoryteller(EraStorytellerDef st)
	{
		bool ok = _storyteller.RegisterStoryteller(new EgoStorytellerProfile(
			st.Id, st.Name, st.ShortLabel, st.Subtitle, st.AccentHex,
			st.BaseIntervalSeconds, st.IntervalVarianceSeconds,
			st.WeightRaid, st.WeightDropPod, st.WeightCaravan,
			st.WeightLeagueBounty, st.WeightMediation, st.WeightResonance));
		if (ok) { lock (_sync) _snapshotRevision++; }
		return ok;
	}

	bool IEraWorldScriptHost.RegisterIncidentTemplate(EraIncidentTemplateDef template)
	{
		bool ok = _storyteller.RegisterIncidentTemplate(template);
		if (ok) { lock (_sync) _snapshotRevision++; }
		return ok;
	}

	bool IEraWorldScriptHost.SetStoryteller(string storytellerId)
	{
		var res = _storyteller.SetStoryteller(storytellerId);
		bool ok = res.TryGetValue("success", out object? s) && s is bool b && b;
		if (ok) { lock (_sync) _snapshotRevision++; }
		return ok;
	}

	bool IEraWorldScriptHost.PushIncidentTemplate(string templateId)
	{
		string distId;
		lock (_sync) distId = GetCurrentRoomInternal().DistrictId;
		bool ok = _storyteller.TriggerTemplateById(templateId, distId);
		if (ok) { lock (_sync) _snapshotRevision++; }
		return ok;
	}

	bool IEraWorldScriptHost.CharaExists(string charaId)
	{
		lock (_sync)
			return _state.Npcs.Any(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
	}

	IReadOnlyList<EraCharaDef> IEraWorldScriptHost.GetAllCharacters() =>
		_openWorld.GetCharacters();

	string IEraWorldScriptHost.GetCharaName(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Name ?? charaId;
	}

	string IEraWorldScriptHost.GetCharaShortName(string charaId)
	{
		lock (_sync)
		{
			string full = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Name ?? charaId;
			return full.Split('·')[^1].Trim();
		}
	}

	string IEraWorldScriptHost.GetCharaArchetype(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.PersonalityArchetype ?? "energetic";
	}

	int IEraWorldScriptHost.GetCharaFavor(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Favorability ?? 0;
	}

	int IEraWorldScriptHost.AddCharaFavor(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.Favorability = Math.Clamp(npc.Favorability + delta, 0, 999);
			_snapshotRevision++;
			return npc.Favorability;
		}
	}

	int IEraWorldScriptHost.GetCharaMood(string charaId)
	{
		lock (_sync)
			return (int)MathF.Round(_state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Mood ?? 0f);
	}

	int IEraWorldScriptHost.AddCharaMood(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.Mood = Math.Clamp(npc.Mood + delta, 0f, 100f);
			_snapshotRevision++;
			return (int)MathF.Round(npc.Mood);
		}
	}

	int IEraWorldScriptHost.GetCharaTalkStage(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.TalkStage ?? 0;
	}

	int IEraWorldScriptHost.AdvanceCharaTalkStage(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.TalkStage++;
			_snapshotRevision++;
			return npc.TalkStage;
		}
	}

	int IEraWorldScriptHost.GetCharaDuelDrive(string charaId)
	{
		lock (_sync)
			return (int)MathF.Round(_state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.DuelDrive ?? 0f);
	}

	int IEraWorldScriptHost.AddCharaDuelDrive(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.DuelDrive = Math.Clamp(npc.DuelDrive + delta, 12f, 100f);
			_snapshotRevision++;
			return (int)MathF.Round(npc.DuelDrive);
		}
	}

	int IEraWorldScriptHost.IncrementCharaDuelsFought(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			return ++npc.DuelsFought;
		}
	}

	string IEraWorldScriptHost.GetCharaRoom(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.CurrentRoomId ?? "";
	}

	bool IEraWorldScriptHost.MoveCharaToRoom(string charaId, string roomId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null || !_roomsById.ContainsKey(roomId)) return false;
			npc.CurrentRoomId = roomId;
			_snapshotRevision++;
			return true;
		}
	}

	bool IEraWorldScriptHost.SummonCharaSpirit(string charaId) => SummonSpiritToCurrentRoomTyped(charaId).Success;

	bool IEraWorldScriptHost.UnlockCharaSpirit(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return false;
			npc.IsUnlocked = true;
			_snapshotRevision++;
			return true;
		}
	}

	string IEraWorldScriptHost.AwakenNextLockedSpirit(string reason)
	{
		lock (_sync)
		{
			RpgNpcState? lockedSpirit = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (lockedSpirit is null) return "";
			UnlockSpiritInternal(lockedSpirit, reason);
			return lockedSpirit.Id;
		}
	}

	bool IEraWorldScriptHost.IsCharaFollowing(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.IsFollowingPlayer ?? false;
	}

	private List<RpgNpcState> GetOrderedRoomNpcsLocked(string roomId)
	{
		string rid = string.IsNullOrWhiteSpace(roomId) ? GetCurrentRoomInternal().Id : roomId.Trim();
		return _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, rid, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.ToList();
	}

	int IEraWorldScriptHost.GetInteractionCount()
	{
		lock (_sync) return InteractionIdsLocked().Length;
	}

	string IEraWorldScriptHost.GetInteractionIdAt(int index)
	{
		lock (_sync) return index < 0 ? "" : InteractionIdsLocked().ElementAtOrDefault(index) ?? "";
	}

	string IEraWorldScriptHost.GetInteractionNames()
	{
		lock (_sync)
		{
			var ids = InteractionIdsLocked();
			var names = ids.Take(4).Select(id => _state.Npcs.First(n => n.Id == id).Name.Split('·')[^1].Trim());
			return string.Join("、", names) + (ids.Length > 4 ? $" 等 {ids.Length} 人" : "");
		}
	}

	int IEraWorldScriptHost.GetRoomNpcCount(string roomId)
	{
		lock (_sync)
			return GetOrderedRoomNpcsLocked(roomId).Count;
	}

	string IEraWorldScriptHost.GetRoomNpcIdAt(int index, string roomId)
	{
		lock (_sync)
		{
			List<RpgNpcState> list = GetOrderedRoomNpcsLocked(roomId);
			return (index >= 0 && index < list.Count) ? list[index].Id : "";
		}
	}

	string IEraWorldScriptHost.GetRoomNpcNamesSummary(string roomId)
	{
		lock (_sync)
		{
			List<RpgNpcState> list = GetOrderedRoomNpcsLocked(roomId);
			if (list.Count <= 4)
				return string.Join("、", list.Select(static n => n.Name.Split('·')[^1].Trim()));
			return $"{string.Join("、", list.Take(3).Select(static n => n.Name.Split('·')[^1].Trim()))} 等 {list.Count} 人";
		}
	}

	bool IEraWorldScriptHost.TryCompanionInterject(string targetId, string roomId)
	{
		lock (_sync)
		{
			string rid = string.IsNullOrWhiteSpace(roomId) ? GetCurrentRoomInternal().Id : roomId.Trim();
			RpgNpcState? target = _state.Npcs.FirstOrDefault(n => n.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase));
			RpgNpcState? witness = _state.Npcs.FirstOrDefault(n =>
				n.IsFollowingPlayer &&
				!n.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase) &&
				string.Equals(n.CurrentRoomId, rid, StringComparison.Ordinal));
			if (witness is null)
				return false;

			witness.Favorability = Math.Clamp(witness.Favorability + 5, 0, 999);
			string targetShort = (target?.Name ?? targetId).Split('·')[^1].Trim();
			AppendNpcSpeechEntry(witness, $"我在旁边听着都手痒了，{targetShort}！等会儿不如直接和 {CurrentPlayerProfile.Name} 来一场 2v2 双打切磋？");
			_snapshotRevision++;
			return true;
		}
	}

	void IEraWorldScriptHost.EmitStorySay(string speakerId, string text)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(speakerId, StringComparison.OrdinalIgnoreCase));
			if (npc is not null)
			{
				AppendNpcSpeechEntry(npc, text);
			}
			else
			{
				AddFeedEntry(new RpgFeedEntry
				{
					Kind = "npc_speech",
					SpeakerId = speakerId,
					SpeakerName = speakerId,
					AccentHex = "#38E1FF",
					Text = text,
				});
			}
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryPlayerSay(string text)
	{
		lock (_sync)
		{
			AppendPlayerSpeechEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryNarration(string text)
	{
		lock (_sync)
		{
			AppendNarrationEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryNarrationQuote(string text, string highlightQuote)
	{
		lock (_sync)
		{
			AppendNarrationEntry(text, highlightQuote);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryThought(string text)
	{
		lock (_sync)
		{
			AppendThoughtEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryIncidentLog(string title, string text, string accentHex)
	{
		lock (_sync)
		{
			AppendIncidentEntry(title, text, string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStorySystemLog(string text)
	{
		lock (_sync)
		{
			AppendSystemEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryToast(string text)
	{
		lock (_sync)
		{
			_lastStatusMessage = text;
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.SetStatusMessage(string statusMessage)
	{
		lock (_sync)
		{
			_lastStatusMessage = statusMessage ?? "";
			_snapshotRevision++;
		}
	}

	bool IEraWorldScriptHost.QueueStoryDuel(string npcId, string deckId, string wagerKind)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(npcId, StringComparison.OrdinalIgnoreCase));
			string oppName = npc?.Name ?? npcId;
			string botDeck = string.IsNullOrWhiteSpace(deckId) ? (npc?.PreferredDeckId ?? "builtin:starlight_aria") : deckId;
			_queuedScriptDuel = new PendingExplorationDuelLaunch(
				ModeKey: "1v1",
				OpponentName: oppName,
				BotDeckId: botDeck,
				PartnerName: "",
				PartnerDeckId: "",
				Opp2DeckId: "",
				NpcId: npc?.Id ?? npcId,
				PartnerNpcId: "",
				IncidentId: "",
				ShopCustomerId: "",
				WagerKind: string.IsNullOrWhiteSpace(wagerKind) ? "friendly" : wagerKind);
			return true;
		}
	}

	bool IEraWorldScriptHost.ShowStoryCg(string cgId, string caption)
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null || string.IsNullOrWhiteSpace(cgId))
			return false;

		(bool shown, bool newlyUnlocked, EraCgViewEntry? entry) = gallery.ShowEventCg(cgId, caption);
		if (!shown || entry is null)
			return false;

		lock (_sync)
		{
			if (newlyUnlocked)
			{
				AppendSystemEntry($"✦ 解锁新事件 CG：「{entry.Title}」（已收录至 CG 鉴赏室）");
				_lastStatusMessage = $"✦ 解锁事件 CG：{entry.Title}";
			}
			_snapshotRevision++;
		}
		return true;
	}

	void IEraWorldScriptHost.HideStoryCg()
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null)
			return;
		if (gallery.HideEventCg())
			Interlocked.Increment(ref _snapshotRevision);
	}

	bool IEraWorldScriptHost.UnlockStoryCg(string cgId)
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null || string.IsNullOrWhiteSpace(cgId))
			return false;

		(bool found, bool newlyUnlocked, EraCgViewEntry? entry) = gallery.UnlockCg(cgId);
		if (!found)
			return false;

		if (newlyUnlocked && entry is not null)
		{
			lock (_sync)
			{
				AppendSystemEntry($"✦ 解锁新 CG：「{entry.Title}」（已收录至 CG 鉴赏室）");
				_lastStatusMessage = $"✦ 已收录 CG：{entry.Title}";
				_snapshotRevision++;
			}
		}
		return true;
	}

	bool IEraWorldScriptHost.HasStoryCg(string cgId) =>
		_cgGallery?.IsUnlocked(cgId) ?? false;

	private static CardShopRarity ParseScriptCardRarity(string? rarity) => (rarity ?? "").Trim().ToUpperInvariant() switch
	{
		"SER" => CardShopRarity.SER,
		"UR" => CardShopRarity.UR,
		"SR" => CardShopRarity.SR,
		"R" => CardShopRarity.R,
		_ => CardShopRarity.N,
	};

	bool IEraWorldScriptHost.GrantCardToPlayer(int cardCode, string rarity)
	{
		if (cardCode <= 0) return false;
		CardShopRarity r = string.IsNullOrWhiteSpace(rarity) ? CardShopRarity.SR : ParseScriptCardRarity(rarity);
		_cardShop.GrantStorytellerReward(0, 0, cardCode, r, "EraScript 剧情赠卡");
		return true;
	}

	string IEraWorldScriptHost.GetCardName(int cardCode) =>
		_cardNameResolver?.Invoke(cardCode)
		?? OriginalEgoArchetypePack.Entries.FirstOrDefault(e => e.Id == cardCode)?.Name
		?? $"Card #{cardCode}";

	string IEraWorldScriptHost.GetMonsterGenderKey(int cardCode) =>
		(_monsterGenderRegistry?.GetMonsterGender(cardCode) ?? EraGender.Genderless).ToKey();

	bool IEraWorldScriptHost.SetMonsterGenderKey(int cardCode, string genderKey)
	{
		if (_monsterGenderRegistry is null || cardCode <= 0) return false;
		EraGender g = EraGenderRules.Parse(genderKey, EraGender.Genderless);
		_monsterGenderRegistry.SetMonsterGenderOverride(cardCode, g);
		return true;
	}
}
