public partial class BackendBridge
{
    public Godot.Collections.Dictionary partner_activity_view(int code, string npcId)
    {
        EnsureBackendInitialized();
        return ToGodotDict(_service!.RpgWorld.GetPartnerActivityView(code, npcId));
    }

    public Godot.Collections.Dictionary partner_activity_action(int code, string npcId, string entryId, int revision)
    {
        EnsureBackendInitialized();
        var result = DispatchExplorationOutcome(_service!.RpgWorld.PerformPartnerActivity(code, npcId, entryId, revision));
        return new Godot.Collections.Dictionary { ["success"] = result.Success, ["message"] = result.Message };
    }
}
