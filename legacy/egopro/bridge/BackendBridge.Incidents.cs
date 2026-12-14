using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// =========================================================================
	// Starlight City Storyteller Bridge (thin forwarding to pure C#)
	// =========================================================================

	public Godot.Collections.Dictionary get_storyteller_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.Storyteller.GetSnapshot());
	}

	public Godot.Collections.Dictionary set_storyteller(string storytellerId)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.SetStoryteller(storytellerId));
	}

	public Godot.Collections.Dictionary storyteller_trigger_now(string activeZoneId = "zone_starlight_city", string forcedKind = "")
	{
		EnsureBackendInitialized();
		EgoIncidentKind? parsed = !string.IsNullOrWhiteSpace(forcedKind) && Enum.TryParse<EgoIncidentKind>(forcedKind, ignoreCase: true, out var k)
			? k
			: null;
		return EmitStorytellerResult(_service!.Storyteller.TriggerNow(activeZoneId, parsed));
	}

	public Godot.Collections.Dictionary storyteller_resolve_incident(string incidentId, bool playerWon = true)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.ResolveIncident(incidentId, playerWon));
	}

	public Godot.Collections.Dictionary storyteller_dismiss_incident(string incidentId)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.DismissIncident(incidentId));
	}

	public void storyteller_tick(float deltaSeconds, string activeZoneId = "zone_starlight_city")
	{
		if (_service is null)
			return;
		if (_service.Storyteller.Tick(deltaSeconds, activeZoneId))
		{
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", ToGodotDict(_service.Storyteller.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
	}

	private Godot.Collections.Dictionary EmitStorytellerResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", snapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("card_shop_snapshot", out Variant shopSnapVar) && shopSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", shopSnapVar.AsGodotDictionary());
		if (_service is not null)
		{
			EmitSignal(SignalName.SystemEventEmitted, "rpg_world_updated", ToGodotDict(_service.RpgWorld.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
		return gdRes;
	}
}
