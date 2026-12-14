using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private void RebuildOverworldLayoutInternal(bool proceduralCluster = false)
	{
		if (_state.OverworldSeed == 0)
			_state.OverworldSeed = 202607;
		_openWorld.RebuildAllCityLayouts(_state.OverworldSeed, proceduralCluster);
		string curCity = _openWorld.ResolveCityIdForRoom(GetCurrentRoomInternal().Id);
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCity);
	}

	private string BuildDistrictRoomMaskInternal(string districtId) =>
		_openWorld.BuildDistrictRoomMask(districtId);

	/// <summary>Regenerates an organic Roguelike Grid-Room overworld floorplan, orthogonal corridors, and daily biome modifiers with a fresh seed.</summary>
	public ExplorationActionOutcome RerollOverworldTopologyTyped()
	{
		lock (_sync)
		{
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal(proceduralCluster: true);
			AppendSystemEntry(_worldContent.FormatText("world.map.reroll", ("overworldSeed", _state.OverworldSeed)));
			_lastStatusMessage = _worldContent.FormatText("world.map.reroll_status", ("overworldSeed", _state.OverworldSeed));
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome MoveToRoomTyped(string targetRoomId)
	{
		_cgGallery?.HideEventCg();
		var legacy = MoveToRoom(targetRoomId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Travels directly to the specified room (anchoring its occupants so nobody vanishes en route)
	/// and immediately focuses <paramref name="focusNpcId"/> on arrival.
	/// </summary>
	public ExplorationActionOutcome MoveToRoomAndFocusTyped(string targetRoomId, string focusNpcId)
	{
		_cgGallery?.HideEventCg();
		string resolvedRoomId = targetRoomId ?? "";
		lock (_sync)
		{
			if (!string.IsNullOrWhiteSpace(focusNpcId))
			{
				RpgNpcState? targetNpc = _state.Npcs.FirstOrDefault(n =>
					string.Equals(n.Id, focusNpcId, StringComparison.OrdinalIgnoreCase));
				if (targetNpc is not null && !string.IsNullOrWhiteSpace(targetNpc.CurrentRoomId) && _roomsById.ContainsKey(targetNpc.CurrentRoomId))
					resolvedRoomId = targetNpc.CurrentRoomId;
				AnchorNpcInCurrentRoomLocked(focusNpcId, 180);
			}
			if (!string.IsNullOrWhiteSpace(resolvedRoomId))
				AnchorRoomNpcsLocked(resolvedRoomId, 180);
		}

		bool alreadyHere;
		lock (_sync)
			alreadyHere = string.Equals(_state.CurrentRoomId, resolvedRoomId, StringComparison.Ordinal);

		bool ok = true;
		string msg = "";
		if (!alreadyHere)
		{
			var legacy = MoveToRoom(resolvedRoomId);
			ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
			msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		}

		lock (_sync)
		{
			if (ok && !string.IsNullOrWhiteSpace(focusNpcId))
			{
				RpgNpcState? present = _state.Npcs.FirstOrDefault(n =>
					string.Equals(n.Id, focusNpcId, StringComparison.OrdinalIgnoreCase) &&
					string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
				if (present is not null)
				{
					_state.SelectedTargetNpcId = present.Id;
					_state.IsGroupInteractionMode = false;
					AnchorNpcInCurrentRoomLocked(present.Id, 180);
					RpgRoomDef curRoom = GetCurrentRoomInternal();
					msg = alreadyHere
						? _worldContent.FormatText("world.map.already_here", ("curRoom", curRoom.Name), ("present", CharacterName(present)))
						: _worldContent.FormatText("world.map.focused", ("curRoom", curRoom.Name), ("present", CharacterName(present)));
				}
			}

			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome TravelToDistrictTyped(string districtId)
	{
		_cgGallery?.HideEventCg();
		var legacy = TravelToDistrict(districtId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Moves the player to another room inside the current district (+5 min) or across a connected district (+15 min).</summary>
	public IReadOnlyDictionary<string, object?> MoveToRoom(string targetRoomId)
	{
		lock (_sync)
		{
			if (!_roomsById.TryGetValue(targetRoomId ?? "", out RpgRoomDef? target))
				return BuildResult(false, _worldContent.FormatText("world.map.missing", ("targetRoomId", targetRoomId)));

			if (string.Equals(_state.CurrentRoomId, target.Id, StringComparison.Ordinal))
				return BuildResult(true, _worldContent.FormatText("world.map.current", ("target", target.Name)));

			RpgRoomDef current = GetCurrentRoomInternal();
			bool sameDistrict = string.Equals(current.DistrictId, target.DistrictId, StringComparison.Ordinal);

			// Move all accompanying party members synchronously with the player!
			var companions = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();
			foreach (RpgNpcState comp in companions)
				comp.CurrentRoomId = target.Id;

			string partySuffix = companions.Count == 0
				? ""
				: (companions.Count <= 3
					? _worldContent.FormatText("world.map.with_one", ("names", string.Join("、", companions.Select(c => CharacterShortName(c)))))
					: _worldContent.FormatText("world.map.with_group", ("names", string.Join("、", companions.Take(3).Select(c => CharacterShortName(c)))), ("companionsCount", companions.Count)));

			if (sameDistrict)
			{
				int manhattan = Math.Abs(current.GridX - target.GridX) + Math.Abs(current.GridY - target.GridY);
				int mins = manhattan <= 1 ? 5 : 10;
				// Anchor everyone already waiting in the destination room so they never vanish on the tick you arrive!
				AnchorRoomNpcsLocked(target.Id, 150);
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				AppendDividerEntry(_worldContent.FormatText("world.map.walk", ("districtId", GetDistrictInternal(target.DistrictId).Name), ("target", target.Name), ("partySuffix", partySuffix), ("mins", mins)));
				AppendNarrationEntry(target.Description);
				AdvanceTimeInternal(mins);
			}
			else
			{
				int mins = 15;
				AnchorRoomNpcsLocked(target.Id, 150);
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				RpgDistrictDef destDist = GetDistrictInternal(target.DistrictId);
				string curCityId = _openWorld.ResolveCityIdForRoom(current.Id);
				if (!string.Equals(curCityId, destDist.CityId, StringComparison.OrdinalIgnoreCase))
					_overworldLayout = _openWorld.GetCityOverworldLayout(destDist.CityId);
				AppendDividerEntry(_worldContent.FormatText("world.map.transit", ("destDist", destDist.Name), ("target", target.Name), ("partySuffix", partySuffix), ("mins", mins)));
				AppendNarrationEntry(target.Description);
				if (companions.Count > 0)
				{
					_worldScriptEngine?.TryInvokeKojoEvent(["world_companion_arrival"], companions[0].Id,
						rt => rt.SetGlobal("district_name", destDist.Name));
				}
				AdvanceTimeInternal(mins);
			}

			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, _worldContent.FormatText("world.map.arrived", ("target", target.Name), ("partySuffix", partySuffix)));
		}
	}

	/// <summary>Transits to another District on the Cross-District Orbital Transit map (lands at its entry room, +15 min).</summary>
	public IReadOnlyDictionary<string, object?> TravelToDistrict(string districtId)
	{
		if (!_districtsById.TryGetValue(districtId ?? "", out RpgDistrictDef? dist))
		{
			lock (_sync)
				return BuildResult(false, _worldContent.FormatText("world.map.unknown_district", ("districtId", districtId)));
		}
		return MoveToRoom(dist.EntryRoomId);
	}

	/// <summary>Finds which 2D room a Storyteller incident occupies right now (used for glowing cell markers &amp; quick travel).</summary>
	public string ResolveRoomForIncident(IReadOnlyDictionary<string, object?> incident)
	{
		string zoneId = incident.TryGetValue("zone_id", out var z) ? z?.ToString() ?? "" : "";
		string poiKind = incident.TryGetValue("poi_kind", out var p) ? p?.ToString() ?? "" : "";

		string distId = zoneId switch
		{
			"zone_home_shop" or "dist_home_shop" => "dist_home_shop",
			"zone_duel_academy" or "dist_academy" => "dist_academy",
			"zone_commercial_plaza" or "dist_commercial" => "dist_commercial",
			"zone_east_waterfront" or "dist_waterfront" => "dist_waterfront",
			"zone_south_amphitheater" or "dist_amphitheater" => "dist_amphitheater",
			_ => "dist_starlight_city",
		};

		RpgRoomPoiKind desired = poiKind switch
		{
			"RaidEntry" => RpgRoomPoiKind.RaidEntry,
			"DropPodSpot" => RpgRoomPoiKind.DropPodSpot,
			"CaravanPlaza" => RpgRoomPoiKind.CaravanPlaza,
			"ArenaCourt" => RpgRoomPoiKind.ArenaCourt,
			"ShopCounter" => RpgRoomPoiKind.ShopCounter,
			_ => RpgRoomPoiKind.CaravanPlaza,
		};

		RpgRoomDef? match = _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId && r.PoiKind == desired)
			?? _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId);
		return match?.Id ?? "city_hall";
	}
}
