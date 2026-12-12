using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public event Action<ExplorationUiSnapshot>? ExplorationSnapshotChanged;

	[Signal]
	public delegate void ExplorationSnapshotPushedEventHandler(int revision, string statusMessage);

	public bool GetLowEffectsMode()
	{
		EnsureBackendInitialized();
		return _userSettings.LowEffectsMode;
	}

	public void SetLowEffectsMode(bool enabled)
	{
		EnsureBackendInitialized();
		if (_userSettings.LowEffectsMode == enabled)
			return;
		_userSettings.LowEffectsMode = enabled;
		SaveUserSettingsSafe();
	}

	public ExplorationUiSnapshot GetExplorationSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.GetExplorationSnapshot();
	}

	public string get_rpg_npc_display_name(string npcId)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return "";
		EnsureBackendInitialized();
		ExplorationUiSnapshot snap = _service!.RpgWorld.GetExplorationSnapshot();
		if (snap.AllRosterNpcs is { } roster)
		{
			foreach (TargetNpcSnapshot n in roster)
			{
				if (string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase))
					return n.Name;
			}
		}
		return "";
	}

	public ExplorationActionOutcome ExplorationMoveToRoom(string roomId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.MoveToRoomTyped(roomId));
	}

	public ExplorationActionOutcome ExplorationMoveToRoomAndFocus(string roomId, string focusNpcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.MoveToRoomAndFocusTyped(roomId, focusNpcId));
	}

	public ExplorationActionOutcome ExplorationTravelToDistrict(string districtId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.TravelToDistrictTyped(districtId));
	}

	public ExplorationActionOutcome ExplorationTravelToCity(string cityId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.TravelToCityTyped(cityId));
	}

	public EgoPro.Backend.World.OpenWorldCatalog StudioGetOpenWorldCatalog()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.OpenWorld;
	}

	public (bool Success, string Path, string Message) StudioSaveOpenWorldErc(string? explicitPath = null)
	{
		EnsureBackendInitialized();
		try
		{
			string path = string.IsNullOrWhiteSpace(explicitPath) ? _service!.ResolveWritableWorldErcPath() : explicitPath!;
			_service!.RpgWorld.OpenWorld.SaveToErcFile(path);
			var reloaded = EgoPro.Backend.Content.EraGameContentRegistry.LoadFromWorkspace(_workspace);
			_service.RpgWorld.ReloadOpenWorldFromContent(reloaded);
			return (true, path, $"已保存开放世界地图至 {Path.GetFileName(path)} 并即时热重载！");
		}
		catch (Exception ex)
		{
			return (false, explicitPath ?? "", $"保存失败：{ex.Message}");
		}
	}

	public ExplorationActionOutcome ExplorationRerollOverworld()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.RerollOverworldTopologyTyped());
	}

	public ExplorationActionOutcome ExplorationSelectTarget(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SelectTargetNpcTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetGroup(string[] ids)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetInteractionGroup(ids));
	}

	public ExplorationActionOutcome ExplorationToggleGroupMode()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleGroupInteractionMode());
	}

	public ExplorationActionOutcome ExplorationExecuteCommand(int commandCode)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ExecuteCommandByCode(commandCode));
	}

	public ExplorationActionOutcome ExplorationToggleCompanion(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleCompanionTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetLeadCompanion(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetLeadCompanionTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationInviteAllPresentCompanions()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.InviteAllPresentCompanionsTyped());
	}

	public void ExplorationDismissAllCompanions()
	{
		EnsureBackendInitialized();
		EmitRpgWorldResult(_service!.RpgWorld.DismissCompanion("all"));
	}

	public ExplorationActionOutcome ExplorationRecordDuelOutcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string npcId = "",
		string partnerNpcId = "",
		bool isTagDuel = false,
		string incidentId = "",
		string shopCustomerId = "",
		string wagerKind = "friendly")
	{
		EnsureBackendInitialized();
		TrySettleAlterSphereIncident(incidentId, playerWon, partnerNpcId);
		return DispatchExplorationOutcome(_service!.RpgWorld.RecordDuelOutcomeTyped(
			playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId, wagerKind));
	}

	private void TrySettleAlterSphereIncident(string? incidentId, bool playerWon, string? partnerNpcId)
	{
		if (_service is null)
			return;
		_service.DuelBridge.SetActiveAlterSphereModifiers(null);
		if (string.IsNullOrWhiteSpace(incidentId) || !incidentId.StartsWith("altersphere:", StringComparison.OrdinalIgnoreCase))
			return;
		string[] coords = incidentId["altersphere:".Length..].Split(',');
		if (coords.Length == 2 &&
		    int.TryParse(coords[0].Trim(), out int ax) &&
		    int.TryParse(coords[1].Trim(), out int ay))
		{
			DispatchAlterSphereOutcome(_service.AlterSphere.RecordTileDuelOutcome(ax, ay, playerWon, partnerNpcId));
		}
	}

	public ExplorationActionOutcome ExplorationSummonSpirit(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SummonSpiritToCurrentRoomTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationDismissSpirit(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.DismissSpiritToCardTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationBatchSummonFavorites()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.BatchSummonFavoritesTyped());
	}

	public ExplorationActionOutcome ExplorationToggleFavoriteNpc(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleFavoriteNpcTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetNpcFavoriteSlot(string npcId, int slot)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcFavoriteSlotTyped(npcId, slot));
	}

	public ExplorationActionOutcome ExplorationSetNpcSpeechProfile(string npcId, string speechStyleKey, string customColorHex)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcSpeechProfileTyped(npcId, speechStyleKey, customColorHex));
	}

	public ExplorationActionOutcome ExplorationToggleShopStaff(string npcId)
	{
		EnsureBackendInitialized();
		var outcome = DispatchExplorationOutcome(_service!.RpgWorld.ToggleShopStaffTyped(npcId));
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		return outcome;
	}

	public ExplorationActionOutcome ExplorationSetNpcOutfit(string npcId, string outfitTag)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcOutfitTagTyped(npcId, outfitTag));
	}
}
