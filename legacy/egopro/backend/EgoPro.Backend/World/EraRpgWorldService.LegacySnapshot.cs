using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private Dictionary<string, object?> BuildResult(bool success, string message) => new()
	{
		["success"] = success,
		["message"] = message,
		["snapshot"] = BuildSnapshotInternal(),
	};

	private Dictionary<string, object?> BuildSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(null);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();

		// Map active Storyteller incidents onto concrete 2D rooms & districts!
		var stSnap = _storyteller.GetSnapshot();
		var incidentsByRoom = new Dictionary<string, List<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
		var incidentsByDistrict = new Dictionary<string, int>(StringComparer.Ordinal);
		var mappedIncidents = new List<object?>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";

				if (!incidentsByRoom.TryGetValue(roomId, out var rlist))
				{
					rlist = [];
					incidentsByRoom[roomId] = rlist;
				}
				rlist.Add(inc);
				incidentsByDistrict[distId] = incidentsByDistrict.GetValueOrDefault(distId) + 1;

				var enriched = new Dictionary<string, object?>(inc)
				{
					["room_id"] = roomId,
					["room_name"] = rdef?.Name ?? _worldContent.UiText("world.map.hall"),
					["district_id"] = distId,
					["district_name"] = GetDistrictInternal(distId).Name,
					["is_in_current_room"] = string.Equals(roomId, curRoom.Id, StringComparison.Ordinal),
				};
				mappedIncidents.Add(enriched);
			}
		}

		// Build 3x3 District Tile Grid for current District
		var gridCells = new List<object?>(9);
		for (int gy = 0; gy < 3; gy++)
		{
			for (int gx = 0; gx < 3; gx++)
			{
				RpgRoomDef? cellRoom = _dynamicRooms.FirstOrDefault(r =>
					r.DistrictId == curDist.Id && r.GridX == gx && r.GridY == gy);
				if (cellRoom is null)
				{
					gridCells.Add(new Dictionary<string, object?>
					{
						["gx"] = gx,
						["gy"] = gy,
						["exists"] = false,
					});
					continue;
				}

				var npcsHere = _state.Npcs.Where(n => n.CurrentRoomId == cellRoom.Id).ToList();
				bool hasInc = incidentsByRoom.TryGetValue(cellRoom.Id, out var incList) && incList.Count > 0;
				string incUrgency = hasInc ? (incList![0].TryGetValue("urgency", out var u) ? u?.ToString() ?? "" : "") : "";
				string incShort = hasInc ? (incList![0].TryGetValue("short_label", out var sl) ? sl?.ToString() ?? "" : "") : "";
				int distSteps = Math.Abs(cellRoom.GridX - curRoom.GridX) + Math.Abs(cellRoom.GridY - curRoom.GridY);

				gridCells.Add(new Dictionary<string, object?>
				{
					["gx"] = gx,
					["gy"] = gy,
					["exists"] = true,
					["room_id"] = cellRoom.Id,
					["name"] = cellRoom.Name,
					["icon"] = cellRoom.Icon,
					["poi_kind"] = cellRoom.PoiKind.ToString(),
					["is_current"] = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.Ordinal),
					["is_adjacent"] = distSteps == 1,
					["npc_count"] = npcsHere.Count,
					["npc_names"] = npcsHere.Select(n => (object?)CharacterShortName(n)).ToList(),
					["has_incident"] = hasInc,
					["incident_urgency"] = incUrgency,
					["incident_short"] = incShort,
					["can_sleep"] = cellRoom.CanSleepHere,
					["has_shop"] = cellRoom.HasCardShopCounter,
					["is_station"] = cellRoom.IsTransitStation,
				});
			}
		}

		// Build Cross-District Transit Node Graph for current city
		var curCityDistricts = _dynamicDistricts
			.Where(d => string.Equals(d.CityId, curDist.CityId, StringComparison.OrdinalIgnoreCase))
			.ToList();
		var transitNodes = new List<object?>(curCityDistricts.Count);
		foreach (RpgDistrictDef d in curCityDistricts)
		{
			int npcCountInDist = _state.Npcs.Count(n => _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == d.Id);
			transitNodes.Add(new Dictionary<string, object?>
			{
				["district_id"] = d.Id,
				["name"] = d.Name,
				["subtitle"] = d.Subtitle,
				["icon"] = d.Icon,
				["accent_hex"] = d.AccentHex,
				["node_x"] = d.NodeX,
				["node_y"] = d.NodeY,
				["entry_room_id"] = d.EntryRoomId,
				["is_current"] = string.Equals(d.Id, curDist.Id, StringComparison.Ordinal),
				["is_connected"] = curDist.ConnectedDistrictIds.Contains(d.Id),
				["connected_ids"] = d.ConnectedDistrictIds.Cast<object?>().ToList(),
				["npc_count"] = npcCountInDist,
				["incident_count"] = incidentsByDistrict.GetValueOrDefault(d.Id),
			});
		}

		var partyList = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();

		var presentNpcs = _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var partyCompanions = partyList
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var nearbyNpcHints = _dynamicRooms
			.Where(r => r.DistrictId == curDist.Id && r.Id != curRoom.Id)
			.Select(r => new
			{
				Room = r,
				Npcs = _state.Npcs.Where(n => n.CurrentRoomId == r.Id).ToList(),
			})
			.Where(static x => x.Npcs.Count > 0)
			.Take(4)
			.Select(x => (object?)new Dictionary<string, object?>
			{
				["room_id"] = x.Room.Id,
				["room_name"] = x.Room.Name,
				["icon"] = x.Room.Icon,
				["npc_names"] = string.Join("、", x.Npcs.Select(n => CharacterShortName(n))),
			})
			.ToList();

		var roomIncidents = incidentsByRoom.TryGetValue(curRoom.Id, out var hereIncs)
			? hereIncs.Select(inc => (object?)new Dictionary<string, object?>(inc)).ToList()
			: [];

		return new Dictionary<string, object?>
		{
			["day"] = _state.Day,
			["weekday"] = GetWeekdayLabel(),
			["clock"] = FormatClock(),
			["time_slot"] = GetTimeSlotLabel(),
			["weather"] = GetWeatherLabel(),
			["is_night"] = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			["player_name"] = CurrentPlayerProfile.Name,
			["player_gender"] = FormatGenderLabel(CurrentPlayerProfile.Gender),
			["stamina"] = _state.Stamina,
			["max_stamina"] = _state.MaxStamina,
			["spirit"] = _state.Spirit,
			["max_spirit"] = _state.MaxSpirit,
			["mood"] = _state.Mood,
			["coins"] = coins,
			["reputation"] = rep,
			["shop_is_open"] = isShopOpen,
			["duels_played"] = _state.TotalDuelsPlayed,
			["duels_won"] = _state.TotalDuelsWon,
			["current_district_id"] = curDist.Id,
			["current_district_name"] = curDist.Name,
			["current_district_icon"] = curDist.Icon,
			["current_district_accent"] = curDist.AccentHex,
			["current_room_id"] = curRoom.Id,
			["current_room_name"] = curRoom.Name,
			["current_room_icon"] = curRoom.Icon,
			["current_room_desc"] = curRoom.Description,
			["can_sleep_here"] = curRoom.CanSleepHere,
			["has_shop_here"] = curRoom.HasCardShopCounter,
			["grid_cells"] = gridCells,
			["transit_nodes"] = transitNodes,
			["present_npcs"] = presentNpcs,
			["present_npc_count"] = presentNpcs.Count,
			["party_companions"] = partyCompanions,
			["party_count"] = partyList.Count,
			["max_party_size"] = MaxPartySize,
			["can_group_chat"] = presentNpcs.Count >= 2,
			["can_tag_duel"] = partyList.Count >= 1,
			["lead_companion"] = partyList.Count > 0 ? SerializeNpc(partyList[0], selectedTarget?.Id == partyList[0].Id) : null,
			["nearby_npc_hints"] = nearbyNpcHints,
			["selected_target"] = selectedTarget is not null ? SerializeNpc(selectedTarget, true) : null,
			["room_incidents"] = roomIncidents,
			["all_incidents"] = mappedIncidents,
			["feed"] = _state.RecentFeed.Select(static f => (object?)new Dictionary<string, object?>
			{
				["seq"] = f.Seq,
				["kind"] = f.Kind,
				["timestamp"] = f.Timestamp,
				["speaker_id"] = f.SpeakerId,
				["speaker_name"] = f.SpeakerName,
				["avatar_key"] = f.AvatarKey,
				["accent_hex"] = f.AccentHex,
				["favorability"] = f.Favorability,
				["mood_glyph"] = f.MoodGlyph,
				["text"] = f.Text,
				["highlight_quote"] = f.HighlightQuote,
				["tag_label"] = f.TagLabel,
			}).ToList(),
		};
	}

	private Dictionary<string, object?> SerializeNpc(RpgNpcState n, bool isSelected)
	{
		RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
		return new Dictionary<string, object?>
		{
			["id"] = n.Id,
			["name"] = CharacterName(n),
			["short_name"] = CharacterShortName(n),
			["title"] = CharacterTitle(n),
			["gender"] = FormatGenderLabel(n.Gender),
			["avatar_key"] = n.AvatarKey,
			["accent_hex"] = n.AccentHex,
			["preferred_deck_id"] = n.PreferredDeckId,
			["room_id"] = n.CurrentRoomId,
			["room_name"] = rm?.Name ?? "",
			["favorability"] = n.Favorability,
			["favor_rank"] = FormatFavorRank(n.Favorability),
			["mood"] = (int)MathF.Round(n.Mood),
			["duel_drive"] = (int)MathF.Round(n.DuelDrive),
			["job"] = n.CurrentJob.ToString(),
			["thought_tag"] = n.ThoughtTag,
			["duels_fought"] = n.DuelsFought,
			["is_following"] = n.IsFollowingPlayer,
			["companion_order"] = n.CompanionOrder,
			["is_selected"] = isSelected,
		};
	}

	// -------------------------------------------------------------------------
	// Strongly-Typed Immutable ExplorationUiSnapshot Builder (0 Godot Refs)
	// -------------------------------------------------------------------------
}
