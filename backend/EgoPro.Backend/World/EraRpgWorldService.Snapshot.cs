using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private List<ExplorationIncidentSnapshot> BuildMappedIncidentsInternal(string curRoomId)
	{
		var stSnap = _storyteller.GetSnapshot();
		var result = new List<ExplorationIncidentSnapshot>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";
				result.Add(new ExplorationIncidentSnapshot(
					IncidentId: inc.TryGetValue("incident_id", out var iid) ? iid?.ToString() ?? "" : "",
					Title: inc.TryGetValue("title", out var t) ? t?.ToString() ?? _worldContent.UiText("world.map.bulletin") : _worldContent.UiText("world.map.bulletin"),
					ShortLabel: inc.TryGetValue("short_label", out var sl) ? sl?.ToString() ?? _worldContent.UiText("world.map.incident") : _worldContent.UiText("world.map.incident"),
					Body: inc.TryGetValue("body", out var b) ? b?.ToString() ?? "" : "",
					Urgency: inc.TryGetValue("urgency", out var u) ? u?.ToString() ?? "positive_cyan" : "positive_cyan",
					AccentHex: inc.TryGetValue("accent_hex", out var ah) ? ah?.ToString() ?? "#38E1FF" : "#38E1FF",
					RoomId: roomId,
					RoomName: rdef?.Name ?? _worldContent.UiText("world.map.fallback_room"),
					DistrictId: distId,
					DistrictName: GetDistrictInternal(distId).Name,
					IsInCurrentRoom: string.Equals(roomId, curRoomId, StringComparison.Ordinal),
					RequiresDuel: inc.TryGetValue("requires_duel", out var rd) && rd is bool bRd && bRd,
					OpponentName: inc.TryGetValue("opponent_name", out var on) ? on?.ToString() ?? "" : "",
					BotDeckId: inc.TryGetValue("bot_deck_id", out var bd) ? bd?.ToString() ?? DefaultWorldDeck : DefaultWorldDeck,
					RewardDp: inc.TryGetValue("reward_coins", out var rc) && rc is int rci ? rci : 0,
					RewardReputation: inc.TryGetValue("reward_reputation", out var rr) && rr is int rri ? rri : 0,
					RewardCardName: inc.TryGetValue("reward_card_name", out var cn) ? cn?.ToString() ?? "" : "",
					RewardCardRarity: inc.TryGetValue("reward_card_rarity", out var cr) ? cr?.ToString() ?? "SR" : "SR",
					ActionLabel: inc.TryGetValue("action_label", out var al) ? al?.ToString() ?? _worldContent.UiText("world.map.resolve") : _worldContent.UiText("world.map.resolve")));
			}
		}
		return result;
	}

	private List<ExplorationIncidentSnapshot> GetMappedIncidentsForRoomInternal(string roomId) =>
		BuildMappedIncidentsInternal(roomId).Where(i => string.Equals(i.RoomId, roomId, StringComparison.Ordinal)).ToList();

	private ExplorationUiSnapshot BuildExplorationSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(null);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();
		var shopSnap = _cardShop.GetSnapshot();
		int shopCustomerCount = shopSnap.TryGetValue("customers", out var cObj) && cObj is List<object?> clist ? clist.Count : 0;

		var stSnap = _storyteller.GetSnapshot();
		string stId = stSnap.TryGetValue("storyteller_id", out var stid) ? stid?.ToString() ?? "order_cass" : "order_cass";
		string stName = stSnap.TryGetValue("storyteller_name", out var stnm) ? stnm?.ToString() ?? _worldContent.UiText("world.profile.narrator") : _worldContent.UiText("world.profile.narrator");
		string stShort = stSnap.TryGetValue("storyteller_short", out var stsh) ? stsh?.ToString() ?? _worldContent.UiText("world.profile.narrator_compact") : _worldContent.UiText("world.profile.narrator_compact");
		int resSec = stSnap.TryGetValue("resonance_buff_seconds", out var rb) && rb is int rbi ? rbi : 0;

		var incidents = BuildMappedIncidentsInternal(curRoom.Id);
		var visitedSet = new HashSet<string>(_state.VisitedRoomIds ?? [], StringComparer.Ordinal) { curRoom.Id };

		// 1. Free District Room Node-Graph Minimap (arbitrary N room nodes, explicit links + Fog of War, ZERO 3×3 cap!)
		var distRooms = _dynamicRooms
			.Where(r => string.Equals(r.DistrictId, curDist.Id, StringComparison.OrdinalIgnoreCase))
			.ToList();
		Dictionary<string, List<string>> roomAdj = _openWorld.BuildRoomAdjacency(curDist.Id);
		HashSet<string> curNeighbors = roomAdj.TryGetValue(curRoom.Id, out List<string>? curAdjList)
			? new HashSet<string>(curAdjList, StringComparer.OrdinalIgnoreCase)
			: [];

		var cells = new List<MinimapCellSnapshot>(distRooms.Count);
		foreach (RpgRoomDef cellRoom in distRooms)
		{
			List<string> connectedIds = roomAdj.TryGetValue(cellRoom.Id, out List<string>? adjList) ? adjList : [];
			bool isCurrent = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.OrdinalIgnoreCase);
			bool isAdjacent = curNeighbors.Contains(cellRoom.Id);
			bool isVisited = visitedSet.Contains(cellRoom.Id);
			bool hasInc = incidents.Any(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));
			var firstInc = hasInc ? incidents.First(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase)) : null;
			bool isUrgent = firstInc is not null && string.Equals(firstInc.Urgency, "urgent_red", StringComparison.Ordinal);
			bool adjacentToVisited = connectedIds.Any(visitedSet.Contains);
			bool isRevealed = isVisited || isAdjacent || adjacentToVisited || hasInc;

			int npcCount = _state.Npcs.Count(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));

			string marker;
			if (isCurrent)
				marker = "@";
			else if (!isVisited)
				marker = "?";
			else if (isUrgent)
				marker = "B";
			else if (cellRoom.HasCardShopCounter)
				marker = "$";
			else if (cellRoom.PoiKind == RpgRoomPoiKind.ArenaCourt)
				marker = "D";
			else if (cellRoom.CanSleepHere)
				marker = "H";
			else if (cellRoom.IsTransitStation)
				marker = "T";
			else
				marker = "·";

			cells.Add(new MinimapCellSnapshot(
				GridX: cellRoom.GridX,
				GridY: cellRoom.GridY,
				Exists: true,
				RoomId: cellRoom.Id,
				RoomName: isRevealed || isCurrent ? cellRoom.Name : _worldContent.UiText("world.profile.unknown_node"),
				MarkerGlyph: marker,
				IsVisited: isVisited,
				IsRevealed: isRevealed,
				IsCurrent: isCurrent,
				IsAdjacent: isAdjacent,
				NpcCount: isRevealed ? npcCount : 0,
				HasIncident: hasInc,
				IsUrgentIncident: isUrgent,
				IncidentShortLabel: firstInc?.ShortLabel ?? "",
				AccentHex: isCurrent ? "#E6C682" : (isUrgent ? "#F26D7D" : curDist.AccentHex),
				NodeX: cellRoom.NodeX,
				NodeY: cellRoom.NodeY,
				ConnectedRoomIds: connectedIds));
		}

		// 2. Multi-City Open-World + GoRogue 3×3 Nine-Grid Overworld Sectors per City
		string curCityId = _openWorld.ResolveCityIdForRoom(curRoom.Id);
		EraCityDef? curCityDef = _openWorld.FindCity(curCityId);
		string curCityName = CityName(curCityDef);
		string curCityRegion = curCityDef?.RegionTag ?? _worldContent.UiText("world.profile.region");
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCityId);

		var (citySnaps, transitList, allCityTransitList) = BuildMultiCityOverworldSnapshotsLocked(
			curDist, curCityId, visitedSet, incidents);

		// 3. Present NPCs & Traveling Companions
		var partyStates = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();
		string? leadId = partyStates.Count > 0 ? partyStates[0].Id : null;

		TargetNpcSnapshot ToTargetSnap(RpgNpcState n)
		{
			int npcIdx = _state.Npcs.IndexOf(n);
			int numericId = n.LinkedCardCode > 0 ? n.LinkedCardCode : (1001 + Math.Max(0, npcIdx));
			string shortName = CharacterShortName(n);
			string mono = shortName.Length > 0 ? shortName[..1] : _worldContent.UiText("world.profile.initial");
			float favRatio = Math.Clamp(n.Favorability / 600f, 0f, 1f);
			int favPct = Math.Clamp((int)MathF.Round(favRatio * 100f), 0, 100);
			string moodIcon = n.Mood >= 78f ? "sparkles" : (n.Mood >= 48f ? "heart" : "clock");
			RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
			RpgDistrictDef? nDist = rm is not null ? _districtsById.GetValueOrDefault(rm.DistrictId) : null;
			string nCityId = nDist?.CityId ?? _worldContent.Project?.StartCityId ?? curCityId;
			string nCityName = CityName(_openWorld.FindCity(nCityId));
			EraCharaDef? eraCh = _openWorld.FindCharacter(n.Id);
			string effectiveAccent = !string.IsNullOrWhiteSpace(n.CustomDialogColorHex) ? n.CustomDialogColorHex : n.AccentHex;
			string speechStyle = !string.IsNullOrWhiteSpace(n.SpeechStyleKey)
				? n.SpeechStyleKey
				: ResolveDefaultSpeechStyleLabel(n.PersonalityArchetype);
			IReadOnlyList<string> rawTalents = eraCh?.Talents is { Count: > 0 }
				? eraCh.Talents
				: [n.IsCardSpirit ? _worldContent.UiText("world.profile.manifest") : _worldContent.UiText("world.profile.duelist"), FormatFavorRank(n.Favorability)];
			string deckDisp = !string.IsNullOrEmpty(n.CustomDeckLabel) ? n.CustomDeckLabel
				: eraCh is { PreferredDeckName.Length: > 0 }
				  && eraCh.PreferredDeckId.Equals(n.PreferredDeckId, StringComparison.OrdinalIgnoreCase)
					? _worldContent.UiText($"chara.{n.Id}.preferred_deck_name", eraCh.PreferredDeckName)
					: FormatDeckDisplayName(n.PreferredDeckId);
			string outfitDisp = _worldContent.UiText($"chara.{n.Id}.outfit_label", eraCh is { OutfitLabel.Length: > 0 } ? eraCh.OutfitLabel : _worldContent.UiText("world.profile.daily"));
			int duelRating = 2800 + Math.Min(3200, n.DuelsFought * 140 + (n.Favorability / 2) + (n.IsCardSpirit ? 600 : 200));
			double heightCm = ComputeDeterministicHeightCm(n.Id, n.Gender, n.IsCardSpirit);
			int maxSta = n.IsCardSpirit ? 1800 : 2000;
			int curSta = Math.Clamp((int)MathF.Round(maxSta * Math.Clamp(n.Rest / 100f, 0.25f, 1f)), 200, maxSta);
			int maxEne = n.IsCardSpirit ? 1600 : 1800;
			int curEne = Math.Clamp((int)MathF.Round(maxEne * Math.Clamp((n.Mood * 0.65f + n.Rest * 0.35f) / 100f, 0.25f, 1f)), 200, maxEne);
			int storyDone = ComputeStoryStageCompleted(n);

			return new TargetNpcSnapshot(
				Id: n.Id,
				Name: CharacterName(n),
				ShortName: shortName,
				Monogram: mono,
				Title: CharacterTitle(n),
				GenderLabel: FormatGenderLabel(n.Gender),
				AvatarKey: n.AvatarKey,
				AccentHex: effectiveAccent,
				PreferredDeckId: n.PreferredDeckId,
				PreferredDeckName: deckDisp,
				RoomId: n.CurrentRoomId,
				RoomName: CurrentAddress(n, rm),
				Favorability: n.Favorability,
				FavorabilityRatio: favRatio,
				FavorabilityPercent: favPct,
				FavorRank: FormatFavorRank(n.Favorability),
				Mood: (int)MathF.Round(n.Mood),
				MoodIconKey: moodIcon,
				StatusText: n.ThoughtTag,
				DuelsFought: n.DuelsFought,
				IsSelected: !_state.IsGroupInteractionMode && selectedTarget?.Id == n.Id,
				IsFollowing: n.IsFollowingPlayer,
				CompanionOrder: n.CompanionOrder,
				IsLeadPartner: leadId == n.Id,
				IsCardSpirit: n.IsCardSpirit,
				IsUnlocked: n.IsUnlocked,
				IsFavorite: n.IsFavorite,
				AssignedToShop: n.AssignedToShop,
				OutfitTag: string.IsNullOrWhiteSpace(n.OutfitTag) ? "BODY" : n.OutfitTag,
				LinkedCardCode: n.LinkedCardCode,
				CityId: nCityId,
				CityName: nCityName,
				DistrictName: nDist?.Name ?? "",
				Personality: _worldContent.UiText($"chara.{n.Id}.personality", eraCh is { Personality.Length: > 0 } ? eraCh.Personality : _worldContent.UiText("world.profile.generic_personality")),
				Bio: eraCh is not null ? _worldContent.UiText($"chara.{n.Id}.bio", eraCh.Bio) : _worldContent.FormatText("world.profile.description", ("title", CharacterTitle(n)), ("city", nCityName)),
				Talents: rawTalents,
				OutfitLabel: outfitDisp,
				KojoScript: eraCh?.KojoScript ?? "",
				UnlockHint: _worldContent.UiText($"chara.{n.Id}.unlock_hint", eraCh?.UnlockHint ?? n.ThoughtTag),
				NumericId: numericId,
				FavoriteSlot: n.FavoriteSlot,
				DuelRating: duelRating,
				HeightCm: heightCm,
				Origin: n.IsCardSpirit ? _worldContent.FormatText("world.profile.spirit", ("city", nCityName)) : _worldContent.FormatText("world.profile.home", ("city", nCityName), ("district", nDist?.Name ?? _worldContent.UiText("world.profile.district"))),
				Stamina: curSta,
				MaxStamina: maxSta,
				Energy: curEne,
				MaxEnergy: maxEne,
				SpeechStyleKey: speechStyle,
				CustomDialogColorHex: n.CustomDialogColorHex ?? "",
				StoryStageCompleted: storyDone,
				StoryStageTotal: 4,
				OutfitTags: BuildOutfitTags(n, outfitDisp),
				TraitGroups: BuildTraitGroups(n, rawTalents, speechStyle, nCityName),
				Abilities: BuildAbilityMatrix(n),
				Specialties: BuildSpecialties(n),
				SecretNotes: BuildSecretNotes(n, deckDisp, nCityName),
				DistrictId: nDist?.Id ?? "");
		}

		var presentSnaps = _state.Npcs
			.Where(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(ToTargetSnap)
			.ToList();
		var partySnaps = partyStates.Select(ToTargetSnap).ToList();
		var spiritSnaps = _state.Npcs
			.Where(static n => n.IsCardSpirit)
			.OrderByDescending(static n => n.IsUnlocked)
			.ThenByDescending(static n => n.IsFavorite)
			.Select(ToTargetSnap)
			.ToList();
		var allRosterSnaps = _state.Npcs
			.Where(static n => n.IsUnlocked)
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenByDescending(static n => n.AssignedToShop)
			.ThenByDescending(static n => n.Favorability)
			.Select(ToTargetSnap)
			.ToList();
		int unlockedSpirits = spiritSnaps.Count(static s => s.IsUnlocked);
		int shopStaffCnt = _cardShop.AssignedStaffCount;
		TargetNpcSnapshot? focusedSnap = selectedTarget is not null ? ToTargetSnap(selectedTarget) : null;
		TargetNpcSnapshot? leadSnap = partySnaps.Count > 0 ? partySnaps[0] : null;

		// 4. Era Categorized 15-Button Command Matrix (5 Tabs × 15 Declarative .erc Commands) + Radial Quick Wheel
		bool hasTarget = focusedSnap is not null;
		bool hasRoomDuelInc = incidents.Any(i => i.IsInCurrentRoom && i.RequiresDuel);
		bool hasAnyInc = incidents.Count > 0;
		string[] group = _state.IsGroupInteractionMode ? InteractionIdsLocked() : [];
		bool canTalk = _state.IsGroupInteractionMode ? group.Length >= 2 : hasTarget;
		bool can2v2 = partySnaps.Count > 0 || hasTarget;
		bool targetFollowing = focusedSnap is { IsFollowing: true };
		bool hasRoomSpirit = presentSnaps.Any(static n => n.IsCardSpirit);

		(List<CommandCategorySnapshot> commandCategories, List<CommandButtonSnapshot> catAll, List<CommandButtonSnapshot> radialCommands) =
			BuildDeclarativeCommandMatrixLocked(
				curCityName: curCityName,
				curDist: curDist,
				curRoom: curRoom,
				focusedSnap: focusedSnap,
				leadSnap: leadSnap,
				presentCount: _state.IsGroupInteractionMode ? group.Length : presentSnaps.Count,
				partyCount: partySnaps.Count,
				unlockedSpirits: unlockedSpirits,
				totalSpirits: spiritSnaps.Count,
				shopCustomerCount: shopCustomerCount,
				shopStaffCnt: shopStaffCnt,
				incidentCount: incidents.Count,
				stShort: stShort,
				coins: coins,
				hasTarget: hasTarget,
				hasRoomDuelInc: hasRoomDuelInc,
				hasAnyInc: hasAnyInc,
				canTalk: canTalk,
				can2v2: can2v2,
				targetFollowing: targetFollowing,
				hasRoomSpirit: hasRoomSpirit);

		var logs = _state.RecentFeed
			.Select(static f => new ExplorationLogEntrySnapshot(
				f.Seq, f.Kind, f.Timestamp, f.SpeakerId, f.SpeakerName, f.AccentHex, f.Favorability, f.Text, f.HighlightQuote, f.TagLabel))
			.ToList();

		int weatherIdx = Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1);
		float dayRatio = Math.Clamp((_state.MinuteOfDay % (24 * 60)) / (24f * 60f), 0f, 1f);
		(string activeCgId, string activeCgTitle, string activeCgCaption, string activeCgPath, int unlockedCgCount, int totalCgCount) =
			_cgGallery?.GetActiveStageState() ?? ("", "", "", "", 0, 0);

		return new ExplorationUiSnapshot(
			Revision: _snapshotRevision,
			Day: _state.Day,
			Weekday: GetWeekdayLabel(),
			ClockText: FormatClock(),
			TimeSlotLabel: GetTimeSlotLabel(),
			DayCycleRatio: dayRatio,
			WeatherLabel: GetWeatherLabel(),
			WeatherIconKey: s_weatherIconKeys[weatherIdx],
			IsNight: _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			PlayerName: CurrentPlayerProfile.Name,
			PlayerGenderLabel: FormatGenderLabel(CurrentPlayerProfile.Gender),
			Stamina: _state.Stamina,
			MaxStamina: _state.MaxStamina,
			Spirit: _state.Spirit,
			MaxSpirit: _state.MaxSpirit,
			Mood: _state.Mood,
			DpCoins: coins,
			Reputation: rep,
			ShopIsOpen: isShopOpen,
			ShopCustomerCount: shopCustomerCount,
			DuelsWon: _state.TotalDuelsWon,
			DuelsPlayed: _state.TotalDuelsPlayed,
			DistrictId: curDist.Id,
			DistrictName: curDist.Name,
			DistrictSubtitle: curDist.Subtitle,
			DistrictAccentHex: curDist.AccentHex,
			RoomId: curRoom.Id,
			RoomName: curRoom.Name,
			RoomDescription: curRoom.Description,
			GridX: curRoom.GridX,
			GridY: curRoom.GridY,
			CanSleepHere: curRoom.CanSleepHere,
			HasShopHere: curRoom.HasCardShopCounter,
			IsGroupInteractionMode: _state.IsGroupInteractionMode,
			SelectedTargetId: selectedTarget?.Id ?? "",
			PartyCount: partySnaps.Count,
			MaxPartySize: MaxPartySize,
			StorytellerId: stId,
			StorytellerName: stName,
			StorytellerShortLabel: stShort,
			ResonanceBuffSeconds: resSec,
			FocusedTarget: focusedSnap,
			LeadCompanion: leadSnap,
			PresentNpcs: presentSnaps,
			PartyCompanions: partySnaps,
			Commands: catAll,
			RadialCommands: radialCommands,
			MinimapCells: cells,
			TransitDistricts: transitList,
			NarrativeLogs: logs,
			Incidents: incidents,
			LastStatusMessage: _lastStatusMessage,
			SpiritRoster: spiritSnaps,
			AllRosterNpcs: allRosterSnaps,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: spiritSnaps.Count,
			ShopStaffCount: shopStaffCnt,
			CommandCategories: commandCategories,
			OverworldSeed: _overworldLayout.Seed,
			CurrentCityId: curCityId,
			CurrentCityName: curCityName,
			CurrentCityRegion: curCityRegion,
			Cities: citySnaps,
			AllCityTransitDistricts: allCityTransitList,
			ActiveDeckName: _activeDeckNameProvider?.Invoke() ?? _worldContent.UiText("world.profile.default_deck"),
			DuelistRankTitle: ComputeDuelistRankTitleLocked(rep),
			PlayerTalents: BuildPlayerTalentsLocked(unlockedSpirits, rep),
			VisitedRoomCount: visitedSet.Count,
			TotalRoomCount: Math.Max(1, _dynamicRooms.Count),
			PlayerKeyItems: BuildPlayerKeyItemsLocked(unlockedSpirits, _cardShop.GetSnapshot()),
			PlayerOutfitTags: BuildPlayerOutfitTagsLocked(curRoom.Id, _state.Day),
			PlayerPortraitId: !string.IsNullOrWhiteSpace(CurrentPlayerProfile.PortraitId)
				? CurrentPlayerProfile.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(CurrentPlayerProfile.Gender),
			ActiveCgId: activeCgId,
			ActiveCgTitle: activeCgTitle,
			ActiveCgCaption: activeCgCaption,
			ActiveCgImagePath: activeCgPath,
			UnlockedCgCount: unlockedCgCount,
			TotalCgCount: totalCgCount,
			InteractionMemberIds: group);
	}
}
