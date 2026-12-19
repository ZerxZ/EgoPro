using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public FamilyView? Family => _current != null && _rules.District != null
        ? FamilyStory.Project(_current.Profile) : null;

    public Duelist ActFamily(string action)
    {
        var before = RequireCurrent();
        if (_rules.District == null) throw new CampaignException("error.intent");
        var next = FamilyStory.Act(before.Profile, action);
        return Select(_store.Write(next, before));
    }
}
