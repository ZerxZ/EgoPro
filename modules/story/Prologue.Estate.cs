using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed partial class Prologue
{
    public Registration Registration { get; private set; } = EstateRules.Register(pack, null);

    public WarehouseView WarehouseView(bool protectDraft = false) => _campaign.WarehouseView(protectDraft);

    public void ManageEstate(long revision, string action, string id, string shop, int count, bool protectDraft)
    {
        if (revision != Revision || Table?.Active != null) throw new CampaignException("error.stale");
        if (!CanManageShop || Screen is not (Page.City or Page.Retail)) throw new CampaignException("error.intent");
        switch (action)
        {
            case "estate_rename" when Screen == Page.City: _campaign.RenameEstate(id, shop); break;
            case "estate_pay" when Screen == Page.City: _campaign.PayContract(id, count); break;
            case "warehouse_open":
                if (Current?.Clock.Place is not ("home" or "shop" or "apartment"))
                    throw new CampaignException("error.not_here");
                break;
            default: _campaign.Store(action, id, count, protectDraft); break;
        }
        Revision++;
    }
}
