using System.Text.Json;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	public EraRpgSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			CaptureStageCgLocked();
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			return JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
		}
	}

	public void ImportSaveData(EraRpgSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			EraRpgSaveData copy = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
			copy.VisitedRoomIds ??= [];
			copy.Npcs ??= [];
			copy.RecentFeed ??= [];
			copy.Circuit = CircuitValidation.Restore(copy.Circuit);
			_state = copy;
			_cgGallery?.RestoreStage(copy.ActiveCgId, copy.ActiveCgCaption);
			RestoreBuildings();
			if (!_roomsById.ContainsKey(copy.CurrentRoomId))
				copy.CurrentRoomId = StartRoomId();
			MarkRoomVisitedInternal(_state.CurrentRoomId);
			MigrateLegacyRenamedNpcIdsLocked();
			MergeMissingCharactersFromCatalogLocked();
			InitializeNpcStayTimersLocked();
			if (_state.OverworldSeed == 0) _state.OverworldSeed = 202607;
			RebuildOverworldLayoutInternal();
			_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = _worldContent.FormatText("world.session.loaded", ("day", _state.Day), ("getWeekdayLabel", GetWeekdayLabel()), ("formatClock", FormatClock()), ("getCurrentRoomInternal", GetCurrentRoomInternal().Name));
			_snapshotRevision++;
			SaveStateSafe();
		}
	}

	public void SaveNow()
	{
		lock (_sync)
			SaveStateSafe();
	}

	private void LoadOrInitializeState()
	{
		try
		{
			if (File.Exists(_saveFilePath))
			{
				string json = File.ReadAllText(_saveFilePath);
				EraRpgSaveData? loaded = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions);
				if (loaded is not null && loaded.Npcs is not null && (_roomsById.ContainsKey(loaded.CurrentRoomId) || loaded.Buildings?.Any(b => b.Id == loaded.CurrentRoomId) == true))
				{
					loaded.Circuit = CircuitValidation.Restore(loaded.Circuit);
					_state = loaded;
					RestoreBuildings();
					if (!_roomsById.ContainsKey(_state.CurrentRoomId)) _state.CurrentRoomId = _homeEntry?.Action ?? StartRoomId();
					_state.VisitedRoomIds ??= [];
					MarkRoomVisitedInternal(_state.CurrentRoomId);
					_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
					EnsureValidTargetInCurrentRoom();
					_loadedFromExistingSaveFile = true;
					return;
				}
			}
		}
		catch
		{
			// Fall through to fresh initialization cleanly
		}

		_state = CreateFreshInitialState(EraWorldGameMode.Story, autoGenericKojo: true, activeSlotId: 1);
		RestoreBuildings();
		MergeMissingCharactersFromCatalogLocked();
		EnsureValidTargetInCurrentRoom();

		// Delegate fresh world opening scene to external EraScript (.erk) kojo
		bool openingPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(["world_opening"], _state.SelectedTargetNpcId);
		if (!openingPlayed)
			AppendSystemEntry(_worldContent.UiText("world.session.initialized"));

		SaveStateSafe();
	}

	private string StartRoomId()
	{
		string configured = _worldContent.Project?.StartRoomId ?? "";
		if (_roomsById.ContainsKey(configured)) return configured;
		string district = _worldContent.Project?.StartDistrictId ?? "";
		if (_districtsById.TryGetValue(district, out var d) && _roomsById.ContainsKey(d.EntryRoomId))
			return d.EntryRoomId;
		return _dynamicRooms.FirstOrDefault()?.Id ?? MinimalFallbackRooms[0].Id;
	}

	private IEnumerable<EraCharaDef> OpeningHosts() => _worldContent.Characters
		.Where(static ch => ch.OpeningRank > 0 && !ch.ScriptOnly && !ch.IsCardSpirit && !EraCharaDef.IsReservedId(ch.Id))
		.OrderBy(static ch => ch.OpeningRank);

	private EraRpgSaveData CreateFreshInitialState(EraWorldGameMode gameMode, bool autoGenericKojo, int activeSlotId) => new()
	{
		SchemaVersion = 3,
		GameMode = gameMode,
		AutoGenericKojo = autoGenericKojo,
		ActiveSaveSlotId = Math.Clamp(activeSlotId, 1, 99),
		Day = 1,
		MinuteOfDay = 8 * 60 + 30,
		WeatherIndex = 0,
		CurrentRoomId = StartRoomId(),
		IsGroupInteractionMode = false,
		Stamina = 100,
		MaxStamina = 100,
		Spirit = 100,
		MaxSpirit = 100,
		Mood = 88,
		VisitedRoomIds = [StartRoomId()],
	};

	private void MarkRoomVisitedInternal(string roomId)
	{
		if (string.IsNullOrWhiteSpace(roomId))
			return;
		if (!_state.VisitedRoomIds.Contains(roomId, StringComparer.Ordinal))
			_state.VisitedRoomIds.Add(roomId);
	}

	private void CaptureStageCgLocked()
	{
		if (_cgGallery is not null)
			(_state.ActiveCgId, _state.ActiveCgCaption) = _cgGallery.CaptureStage();
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			CaptureStageCgLocked();
			File.WriteAllText(_saveFilePath, JsonSerializer.Serialize(_state, s_jsonOptions));
		}
		catch
		{
			// Keep simulation resilient if disk is temporarily locked
		}
	}
}
