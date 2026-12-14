using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private void InitializeNpcStayTimersLocked(int minMinutes = 120)
	{
		_state.NpcCalendar ??= new();
		_state.NpcCalendar.Visits ??= [];
		_state.NpcCalendar.ProtectedUntil ??= [];
		_state.NpcCalendar.Recent ??= [];
		_state.NpcCalendar.Idle ??= [];
		_npcStayMinutes.Clear();
		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (!string.IsNullOrWhiteSpace(npc.Id))
				_npcStayMinutes[npc.Id] = minMinutes + _rng.Next(60);
		}
		SyncIdleCheckpoints();
		foreach (var (id, idle) in _state.NpcCalendar.Idle)
			_npcStayMinutes[id] = (int)Math.Clamp(idle.StayUntil - ScheduleNow, 0, int.MaxValue);
		AdvanceNpcSchedulesLocked();
	}

	private void AnchorNpcInCurrentRoomLocked(string? npcId, int minMinutes = 180, bool protectSchedule = true)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return;
		if (protectSchedule) ProtectScheduleMember(npcId, minMinutes);
		if (protectSchedule) WakeIdleResident(npcId);
		int cur = _npcStayMinutes.TryGetValue(npcId, out int rem) ? rem : 0;
		if (cur < minMinutes)
			SetNpcStay(npcId, minMinutes);
	}

	private void AnchorRoomNpcsLocked(string? roomId, int minMinutes = 150)
	{
		if (string.IsNullOrWhiteSpace(roomId))
			return;
		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (npc.IsUnlocked && string.Equals(npc.CurrentRoomId, roomId, StringComparison.Ordinal))
				AnchorNpcInCurrentRoomLocked(npc.Id, minMinutes);
		}
	}

	private string? ResolveCanonicalHomeRoomLocked(RpgNpcState npc)
	{
		if (Lease(npc.Id).Building is { } home && _roomsById.ContainsKey(home.Id)) return home.Id;
		EraCharaDef? eraDef = _openWorld.FindCharacter(npc.Id);
		if (eraDef is not null && !string.IsNullOrWhiteSpace(eraDef.HomeRoomId) && _roomsById.ContainsKey(eraDef.HomeRoomId))
			return eraDef.HomeRoomId;
		if (_districtsById.TryGetValue(npc.HomeDistrictId, out RpgDistrictDef? dist) && _roomsById.ContainsKey(dist.EntryRoomId))
			return dist.EntryRoomId;
		return null;
	}

	private string StaffRoom(string currentRoom) =>
		_storeEntry is { } store && _roomsById.ContainsKey(store.Action) ? store.Action : currentRoom;

	private void TickNpcRoomRoutines(int minutesElapsed, bool emitPlayerRoomLogs, bool schedulesAdvanced = false)
	{
		if (!schedulesAdvanced) AdvanceNpcSchedulesLocked(minutesElapsed, emitPlayerRoomLogs);
		(_, _, bool isShopOpen) = _cardShop.GetEconomySummary();
		bool isNight = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60;
		float scale = minutesElapsed / 10f;
		var upcoming = UpcomingParticipants();

		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (!npc.IsUnlocked || (npc.IsCardSpirit && string.IsNullOrWhiteSpace(npc.CurrentRoomId)))
				continue;

			if (npc.IsFollowingPlayer)
			{
				WakeIdleResident(npc.Id);
				npc.CurrentRoomId = _state.CurrentRoomId;
				npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
				npc.Mood = Math.Clamp(npc.Mood + 2.0f * scale, 40f, 100f);
				npc.DuelDrive = Math.Clamp(npc.DuelDrive + 4f * scale, 0f, 100f);
				npc.ThoughtTag = npc.CompanionOrder == 1 ? _worldContent.UiText("world.routine.lead") : _worldContent.UiText("world.routine.following");
				continue;
			}

			if (npc.AssignedToShop)
			{
				WakeIdleResident(npc.Id);
				npc.CurrentRoomId = StaffRoom(npc.CurrentRoomId);
				npc.CurrentJob = RpgNpcJobKind.VisitCardShop;
				npc.ThoughtTag = _worldContent.UiText("world.routine.staff");
				continue;
			}

			int stayLeft = _npcStayMinutes.TryGetValue(npc.Id, out int remStay) ? remStay : 120;
			stayLeft = _state.NpcCalendar.Idle.TryGetValue(npc.Id, out var idle)
				? (int)Math.Clamp(idle.StayUntil - ScheduleNow, 0, int.MaxValue)
				: Math.Max(0, stayLeft - Math.Max(0, minutesElapsed));
			_npcStayMinutes[npc.Id] = stayLeft;

			npc.DuelDrive = Math.Clamp(npc.DuelDrive + (npc.CurrentJob == RpgNpcJobKind.SeekDuelArena ? -8f : 7f) * scale, 0f, 100f);
			npc.ShopCuriosity = Math.Clamp(npc.ShopCuriosity + (npc.CurrentJob == RpgNpcJobKind.VisitCardShop ? -10f : (isShopOpen ? 10f : -3f)) * scale, 0f, 100f);
			npc.Rest = Math.Clamp(npc.Rest + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 14f : (isNight ? -9f : -4f)) * scale, 0f, 100f);
			npc.Mood = Math.Clamp(npc.Mood + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 4f : 1.5f) * scale, 20f, 100f);
			if (_state.NpcCalendar.IsAttending(npc.Id)) continue;
			if (!ConsiderIdleAction(npc, upcoming, out var movement)) continue;

			RpgNpcJobKind chosenJob;
			RpgRoomPoiKind desiredPoi;
			string thoughtTag;

			if (isShopOpen && npc.ShopCuriosity >= 58f)
			{
				chosenJob = RpgNpcJobKind.VisitCardShop;
				desiredPoi = RpgRoomPoiKind.ShopCounter;
				thoughtTag = _worldContent.UiText("world.routine.visiting");
			}
			else if (npc.DuelDrive >= 66f)
			{
				chosenJob = RpgNpcJobKind.SeekDuelArena;
				desiredPoi = RpgRoomPoiKind.ArenaCourt;
				thoughtTag = _worldContent.FormatText("world.routine.seeking", ("duelDrive", (int)MathF.Round(npc.DuelDrive)));
			}
			else if (npc.Rest <= 30f || (isNight && npc.Rest <= 58f))
			{
				chosenJob = RpgNpcJobKind.RestAtShelter;
				desiredPoi = RpgRoomPoiKind.ShelterRest;
				thoughtTag = isNight ? _worldContent.UiText("world.routine.night") : _worldContent.UiText("world.routine.rest");
			}
			else
			{
				chosenJob = RpgNpcJobKind.WanderSocialize;
				desiredPoi = RpgRoomPoiKind.CaravanPlaza;
				thoughtTag = _worldContent.UiText("world.routine.social");
			}

			npc.CurrentJob = chosenJob;
			npc.ThoughtTag = thoughtTag;

			// 3. Hard stay-lock guarantees:
			//    • Never walk out while the player is focused on this NPC in the same room.
			//    • Never teleport away while stay-cooldown is active (2–3.5h per room stay, refreshed on interaction/arrival).
			string oldRoomId = npc.CurrentRoomId;
			bool inPlayerRoom = string.Equals(oldRoomId, _state.CurrentRoomId, StringComparison.Ordinal);
			if (inPlayerRoom && (string.Equals(npc.Id, _state.SelectedTargetNpcId, StringComparison.OrdinalIgnoreCase) ||
				(idle != null && FocusedResident(npc.Id))))
			{
				SetNpcStay(npc.Id, Math.Max(stayLeft, 90));
				continue;
			}
			if (stayLeft > 0)
				continue;

			// Gentle departure probability once stay timer finally expires (10% in player's room, 30% elsewhere)
			int moveChance = inPlayerRoom ? 10 : 30;
			if (movement.Next(100) >= moveChance)
			{
				SetNpcStay(npc.Id, inPlayerRoom ? (60 + movement.Next(60)) : (45 + movement.Next(45)));
				continue;
			}

			// Prefer returning to canonical home room (45%) or staying inside home district (85%) so NPCs stay easy to find!
			RpgRoomDef? dest = null;
			string? canonicalHomeId = ResolveCanonicalHomeRoomLocked(npc);
			if (!string.IsNullOrEmpty(canonicalHomeId) &&
				!string.Equals(canonicalHomeId, oldRoomId, StringComparison.Ordinal) &&
				_roomsById.TryGetValue(canonicalHomeId, out RpgRoomDef? homeRoomDef) &&
				movement.Next(100) < 45)
			{
				dest = homeRoomDef;
			}

			if (dest is null)
			{
				string homeCityId = _districtsById.TryGetValue(npc.HomeDistrictId, out var hDist) ? hDist.CityId : "city_starlight";
				var homeDistrictRooms = _dynamicRooms
					.Where(r => string.Equals(r.DistrictId, npc.HomeDistrictId, StringComparison.Ordinal))
					.ToList();
				var homeDistrictPoi = homeDistrictRooms.Where(r => r.PoiKind == desiredPoi).ToList();

				if (homeDistrictRooms.Count > 0 && movement.Next(100) < 85)
				{
					var pool = homeDistrictPoi.Count > 0 ? homeDistrictPoi : homeDistrictRooms;
					dest = pool[movement.Next(pool.Count)];
				}
				else
				{
					var cityCandidates = _dynamicRooms.Where(r =>
						r.PoiKind == desiredPoi &&
						_districtsById.TryGetValue(r.DistrictId, out var rDist) &&
						string.Equals(rDist.CityId, homeCityId, StringComparison.OrdinalIgnoreCase)).ToList();
					if (cityCandidates.Count > 0)
						dest = cityCandidates[movement.Next(cityCandidates.Count)];
				}
			}

			if (dest is null || string.Equals(dest.Id, oldRoomId, StringComparison.Ordinal))
			{
				SetNpcStay(npc.Id, 60 + movement.Next(60));
				continue;
			}

			npc.CurrentRoomId = dest.Id;
			SetNpcStay(npc.Id, 120 + movement.Next(90));
			if (emitPlayerRoomLogs)
			{
				if (string.Equals(dest.Id, _state.CurrentRoomId, StringComparison.Ordinal))
					AppendSystemEntry(_worldContent.FormatText("world.routine.enter", ("npc", CharacterName(npc)), ("dest", dest.Name), ("thoughtTag", npc.ThoughtTag)));
				else if (inPlayerRoom)
					AppendSystemEntry(_worldContent.FormatText("world.routine.leave", ("npc", CharacterName(npc)), ("dest", dest.Name)));
			}
		}
	}
}
