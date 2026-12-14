using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// =========================================================================
	// Multi-Slot World Save / Load & eraOCG2 New Game Flow (Thin Bridge)
	// =========================================================================

	public WorldSaveSlotCatalog GetWorldSaveCatalog(string? viewedCharacterId = null)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.ListAllSlots(viewedCharacterId);
	}

	public bool GetSafeStreamMode()
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.SafeStreamMode;
	}

	public void SetSafeStreamMode(bool enabled)
	{
		EnsureBackendInitialized();
		_service!.WorldSaves.SetSafeStreamMode(enabled);
	}

	public WorldSaveActionResult StartNewWorldGame(WorldNewGameOptions options)
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		WorldSaveActionResult res = _service.WorldSaves.StartNewGame(options);
		if (res.Success)
		{
			ApplyLoadedWorldProfileToSettings(res);
		}
		return res;
	}

	public WorldSaveActionResult CreateNewWorldManualSlot(string note = "手动存档")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.CreateNewManualSlot(note, alsoUpdateAuto: true);
	}

	public WorldSaveActionResult SaveWorldManualSlot(int slotId, string note = "")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.SaveManualSlot(slotId, alsoUpdateAuto: true, note: note);
	}

	public WorldSaveActionResult SaveWorldToSlot(int slotId, string note = "")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.SaveToSlot(slotId, alsoUpdateAuto99: true, note: note);
	}

	public WorldSaveActionResult AutoSaveWorld(string reason = "离开世界自动存档")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.PerformAutoSave(reason);
	}

	public WorldSaveActionResult? TickPeriodicWorldAutoSave(double deltaSeconds)
	{
		if (_service is null)
			return null;
		return _service.WorldSaves.TickPeriodicAutoSave(deltaSeconds);
	}

	public WorldSaveActionResult LoadWorldFromSlot(int slotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadFromSlot(slotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult LoadWorldManualSlot(string characterId, int slotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadManualSlot(characterId, slotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult LoadWorldAutoSlot(string characterId, int autoSlotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadAutoSlot(characterId, autoSlotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult QuickContinueLatestWorld(string? characterId = null)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.QuickContinueLatest(characterId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult DeleteWorldSaveSlot(int slotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteSlot(slotId);
	}

	public WorldSaveActionResult DeleteWorldManualSlot(string characterId, int slotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteManualSlot(characterId, slotId);
	}

	public WorldSaveActionResult DeleteWorldAutoSlot(string characterId, int autoSlotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteAutoSlot(characterId, autoSlotId);
	}

	public WorldSaveActionResult DeleteWorldCharacter(string characterId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteCharacterProfile(characterId);
	}

	private void ApplyLoadedWorldProfileToSettings(WorldSaveActionResult res)
	{
		if (_service is null)
			return;
		// Story Mode decks ("story:...") remain strictly isolated per character and NEVER overwrite Main Lobby's deck!
		if (!string.IsNullOrWhiteSpace(res.AppliedDeckId) &&
			!res.AppliedDeckId.StartsWith(DeckWorkspaceService.StoryIdPrefix, StringComparison.OrdinalIgnoreCase))
		{
			_userSettings.SelectedPlayerDeckId = res.AppliedDeckId;
		}
		_userSettings.PlayerName = _service.PlayerProfile.Name;
		_userSettings.PlayerGender = _service.PlayerProfile.Gender.ToKey();
		if (!string.IsNullOrWhiteSpace(_service.PlayerProfile.PortraitId))
			_userSettings.PlayerPortraitId = _service.PlayerProfile.PortraitId;
		SaveUserSettingsSafe();
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
	}

	public void rpg_save_now()
	{
		EnsureBackendInitialized();
		_service!.RpgWorld.SaveNow();
		_service.WorldSaves.PerformAutoSave("快速同步存档");
	}

	private Godot.Collections.Dictionary EmitRpgWorldResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "rpg_world_updated", snapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("card_shop_snapshot", out Variant shopSnapVar) && shopSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", shopSnapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("storyteller_snapshot", out Variant stSnapVar) && stSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", stSnapVar.AsGodotDictionary());
		PushExplorationSnapshotIfReady();
		return gdRes;
	}
}
