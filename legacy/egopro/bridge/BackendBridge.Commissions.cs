using Godot;

public partial class BackendBridge
{
    public Godot.Collections.Dictionary commission_view()
    {
        EnsureBackendInitialized();
        return ToGodotDict(_service!.RpgWorld.GetCommissionView());
    }

    public Godot.Collections.Dictionary commission_action(string action, string id)
    {
        EnsureBackendInitialized();
        var result = DispatchExplorationOutcome(_service!.RpgWorld.ManageCommission(action, id));
        if (result.Success && action == "claim")
            EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
        return new Godot.Collections.Dictionary { ["success"] = result.Success, ["message"] = result.Message };
    }
}
