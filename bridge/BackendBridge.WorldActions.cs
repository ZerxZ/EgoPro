using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public void ExplorationCycleStoryteller()
	{
		EnsureBackendInitialized();
		string cur = _service!.Storyteller.ActiveStorytellerId;
		string next = cur switch
		{
			"order_cass" => "chill_phoebe",
			"chill_phoebe" => "chaos_randy",
			_ => "order_cass",
		};
		EmitStorytellerResult(_service.Storyteller.SetStoryteller(next));
	}

	public void ExplorationTriggerIncidentNow()
	{
		EnsureBackendInitialized();
		var snap = _service!.RpgWorld.GetExplorationSnapshot();
		EmitStorytellerResult(_service.Storyteller.TriggerNow(snap.DistrictId, null));
	}

	public void ExplorationResolveIncident(string incidentId, bool playerWon = true)
	{
		EnsureBackendInitialized();
		EmitStorytellerResult(_service!.Storyteller.ResolveIncident(incidentId, playerWon));
	}

	public void ExplorationDismissIncident(string incidentId)
	{
		EnsureBackendInitialized();
		EmitStorytellerResult(_service!.Storyteller.DismissIncident(incidentId));
	}

	private ExplorationActionOutcome DispatchExplorationOutcome(ExplorationActionOutcome outcome)
	{
		ExplorationSnapshotChanged?.Invoke(outcome.Snapshot);
		EmitSignal(SignalName.ExplorationSnapshotPushed, outcome.Snapshot.Revision, outcome.Message);
		return outcome;
	}

	private void PushExplorationSnapshotIfReady()
	{
		if (_service is null)
			return;
		var snap = _service.RpgWorld.GetExplorationSnapshot();
		ExplorationSnapshotChanged?.Invoke(snap);
		EmitSignal(SignalName.ExplorationSnapshotPushed, snap.Revision, snap.LastStatusMessage);
	}

	public Godot.Collections.Dictionary get_rpg_world_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.RpgWorld.GetSnapshot());
	}

	public Godot.Collections.Dictionary rpg_move_to_room(string roomId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.MoveToRoom(roomId));
	}

	public Godot.Collections.Dictionary rpg_travel_to_district(string districtId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.TravelToDistrict(districtId));
	}

	public Godot.Collections.Dictionary rpg_select_target(string npcId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.SelectTargetNpc(npcId));
	}

	public Godot.Collections.Dictionary rpg_invite_companion(string npcId = "")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.InviteCompanion(npcId));
	}

	public Godot.Collections.Dictionary rpg_dismiss_companion(string npcId = "all")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.DismissCompanion(npcId));
	}

	public Godot.Collections.Dictionary rpg_execute_action(string actionId, string targetNpcId = "")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.ExecuteAction(actionId, targetNpcId));
	}

	public Godot.Collections.Dictionary rpg_record_duel_outcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string npcId = "",
		string incidentId = "",
		string shopCustomerId = "",
		string partnerNpcId = "",
		bool isTagDuel = false)
	{
		EnsureBackendInitialized();
		TrySettleAlterSphereIncident(incidentId, playerWon, partnerNpcId);
		if (isTagDuel || !string.IsNullOrWhiteSpace(partnerNpcId))
		{
			var outcome = DispatchExplorationOutcome(_service!.RpgWorld.RecordDuelOutcomeTyped(
				playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId));
			return new Godot.Collections.Dictionary
			{
				["success"] = outcome.Success,
				["message"] = outcome.Message,
			};
		}
		return EmitRpgWorldResult(_service!.RpgWorld.RecordDuelOutcome(playerWon, isDraw, turns, npcId, incidentId, shopCustomerId));
	}
}
