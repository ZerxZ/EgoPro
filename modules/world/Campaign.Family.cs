using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public FamilyView? Family => _current != null && _rules.District != null
        ? _rules.ProjectFamily(_current.Profile) : null;

    public Duelist ActFamily(string action)
    {
        var before = RequireCurrent();
        var next = _rules.ActFamily(before.Profile, action);
        return Select(_store.Write(next, before));
    }
}
