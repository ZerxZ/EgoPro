using Godot;
using GDict = Godot.Collections.Dictionary;

public partial class BackendBridge
{
    public GDict story_missions_view(string category, bool recordVisit)
    {
        EnsureBackendInitialized();
        return ToGodotDict(_service!.GetStoryMissions(category, recordVisit));
    }

    public GDict claim_story_missions(string characterId, string missionId, bool all)
    {
        EnsureBackendInitialized();
        var result = _service!.ClaimStoryMissions(characterId, missionId, all);
        if (result.Success)
        {
            PushExplorationSnapshotIfReady();
            EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
        }
        return new GDict
        {
            ["success"] = result.Success, ["message"] = result.Message, ["count"] = result.ClaimedCount,
            ["dp"] = result.TotalCoinsGained, ["packs"] = result.TotalPacksGranted, ["cards"] = result.TotalCardsPulled
        };
    }

}
