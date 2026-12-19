using EgoPro.Domain;

namespace EgoPro.Journey;

public sealed partial class Prologue
{
    public FamilyView? Family => Screen == Page.City ? _campaign.Family : null;

    private Page FamilyAct(string value)
    {
        _campaign.ActFamily(value);
        return Page.City;
    }
}
