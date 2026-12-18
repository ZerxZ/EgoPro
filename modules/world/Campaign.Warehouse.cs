using EgoPro.Domain;
using EgoPro.Economy;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public WarehouseView WarehouseView(bool protectDraft = false)
    {
        var player = RequireCurrent().Profile;
        RequireBasement(player);
        return _rules.Warehouse.View(player, protectDraft);
    }

    public void Store(string action, string key, int count, bool protectDraft)
    {
        var before = RequireCurrent();
        RequireBasement(before.Profile);
        var updated = _rules.Warehouse.Move(before.Profile, action, key, count, protectDraft);
        Select(_store.Write(updated, before));
    }

    private void RequireBasement(Duelist player)
    {
        if (_rules.District == null || player.Clock.Place is not ("home" or "shop" or "apartment"))
            throw new CampaignException("error.not_here");
    }
}
