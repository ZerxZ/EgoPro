using EgoPro.Backend;

public partial class BackendBridge
{
	public string prepare_world_duel(string npcId, string partnerNpcId, bool isTag,
		string incidentId, string customerId, string wager, string dungeonNodeId)
	{
		EnsureBackendInitialized();
		return _service!.WorldDuels.Prepare(new WorldDuelContext(
			npcId, partnerNpcId, isTag, incidentId, customerId, wager, dungeonNodeId));
	}

	public Godot.Collections.Dictionary consume_world_duel_return(string ticket)
	{
		if (_service is null) return new();
		var (result, circuit) = _service.TakeWorldResult(ticket);
		if (circuit is not null)
		{
			DispatchExplorationOutcome(circuit);
			return new() { ["circuit"] = true, ["message"] = circuit.Message };
		}
		if (result is null)
		{
			_service?.DuelBridge.SetActiveAlterSphereModifiers(null);
			return new();
		}
		var context = result.Context;
		return new()
		{
			["won"] = result.Won,
			["is_draw"] = result.Draw,
			["turns"] = result.Turns,
			["remaining_lp"] = result.RemainingLp,
			["npc_id"] = context.NpcId,
			["partner_npc_id"] = context.PartnerNpcId,
			["is_tag_duel"] = context.IsTag,
			["incident_id"] = context.IncidentId,
			["shop_customer_id"] = context.CustomerId,
			["wager_kind"] = context.Wager,
			["dungeon_node_id"] = context.DungeonNodeId,
		};
	}
}
