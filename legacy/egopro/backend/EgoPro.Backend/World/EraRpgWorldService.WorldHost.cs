using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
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
			int oldDay = _state.Day;
			AdvanceTimeInternal(minutes);
			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			if (_state.Day != oldDay) SaveStateSafe();
		}
	}

	void IEraWorldScriptHost.EnsureSleepBedroom()
	{
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			if (!room.CanSleepHere && _homeEntry is { } home && _roomsById.ContainsKey(home.Action))
			{
				_state.CurrentRoomId = home.Action;
				MarkRoomVisitedInternal(home.Action);
			}
		}
	}

	int IEraWorldScriptHost.AdvanceNextMorning(int moodGain, int minMorningMood, int staffFavorBonus)
	{
		int staffCoins;
		lock (_sync)
		{
			int scheduleMinutes = 24 * 60 - _state.MinuteOfDay + 8 * 60;
			_cardShop.TickWorld((24 * 60 - _state.MinuteOfDay) * _cardShop.WorldSecondsPerMinute);
			var settlement = SettleNewDay();
			staffCoins = settlement.StaffCoins;
			_state.MinuteOfDay = 8 * 60;
			_state.Stamina = _state.MaxStamina;
			_state.Spirit = _state.MaxSpirit;
			_state.Mood = Math.Clamp(_state.Mood + moodGain, Math.Clamp(minMorningMood, 0, 100), 100);

			// 先结清昨晚和今晨的到场，再决定谁可以回家。起床时的随机位置不能反向改变昨日出席。
			AdvanceNpcSchedulesLocked(scheduleMinutes);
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
				else if (!npc.IsCardSpirit && !npc.AssignedToShop && npc.IsUnlocked && !_state.NpcCalendar.IsAttending(npc.Id)
					&& (Lease(npc.Id).Building != null || _rng.Next(100) < 65))
				{
					string? preferredHome = ResolveCanonicalHomeRoomLocked(npc);
					if (!string.IsNullOrEmpty(preferredHome))
						npc.CurrentRoomId = preferredHome;
				}
				AnchorNpcInCurrentRoomLocked(npc.Id, 120 + _rng.Next(60), protectSchedule: false);
			}

			if (settlement.StaffCount > 0 && staffFavorBonus > 0)
			{
				foreach (RpgNpcState npc in _state.Npcs.Where(static n => n.AssignedToShop))
					npc.Favorability = Math.Clamp(npc.Favorability + staffFavorBonus, 0, 999);
			}

			TickNpcRoomRoutines(minutesElapsed: 30, emitPlayerRoomLogs: false, schedulesAdvanced: true);
			EnsureValidTargetInCurrentRoom();

			string restockNote = settlement.Packs > 0
				? _worldContent.FormatText("world.story.restock", ("packs", settlement.Packs))
				: "";
			AppendIncidentEntry(
				_worldContent.FormatText("world.story.morning", ("day", _state.Day), ("getWeekdayLabel", GetWeekdayLabel()), ("getWeatherLabel", GetWeatherLabel())),
				_worldContent.FormatText("world.story.rested", ("restockNote", restockNote)),
				"#E6C682");
			OnWorldClockChanged?.Invoke(_state.Day, GetFieldTimeSlot());
			if (!string.IsNullOrWhiteSpace(settlement.StaffSummary))
				AppendSystemEntry(settlement.StaffSummary);
			_snapshotRevision++;
			SaveStateSafe();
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
				? string.Join("、", distNpcs.Select(n => $"{CharacterShortName(n)}({_roomsById[n.CurrentRoomId].Name})"))
				: _worldContent.UiText("world.story.quiet");
		}
	}

	string IEraWorldScriptHost.TriggerStorytellerNow(string districtId)
	{
		string distId;
		lock (_sync)
			distId = string.IsNullOrWhiteSpace(districtId) ? GetCurrentRoomInternal().DistrictId : districtId.Trim();
		var stRes = _storyteller.TriggerNow(distId, null);
		return stRes.TryGetValue("message", out var m) && m is string s ? s : _worldContent.UiText("world.story.incident");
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

	bool IEraWorldScriptHost.AttendedYesterday(string ruleId, string npcId)
	{
		lock (_sync)
			return _state.NpcCalendar.Recent.Any(a => a.Day == _state.Day - 1 && a.Rule == ruleId && a.Members.Contains(npcId));
	}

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
}
