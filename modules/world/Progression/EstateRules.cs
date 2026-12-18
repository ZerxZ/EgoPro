using EgoPro.Domain;
using EgoPro.Profiles;

namespace EgoPro.World;

public static class EstateRules
{
    public static Registration Register(StoryPack pack, Registration? request)
    {
        if (request == null)
            return new(pack.Texts.GetValueOrDefault("district.apartment", "201"),
                pack.Texts.GetValueOrDefault("district.shop", "1F"), pack.StartingDp);
        if (!pack.CashChoices.Contains(request.Cash)) throw new CampaignException("error.intent");
        return new(Name(request.Apartment), Name(request.Shop), request.Cash);
    }

    internal static Estate Inherit(StoryPack pack, Registration start) =>
        new(start.Apartment, start.Shop, pack.PropertyArrears, pack.ContractDebt - pack.PropertyArrears);

    internal static string Name(string value) =>
        DuelistName.Normalize(value) is { } name && name.IndexOfAny(['{', '}', '[', ']']) < 0
            ? name : throw new CampaignException("error.estate_name");

    internal static bool Valid(Estate? estate)
    {
        if (estate == null) return true;
        if (estate.Arrears < 0 || estate.Principal < 0 || estate.Arrears > int.MaxValue - estate.Principal)
            return false;
        try { return Name(estate.Apartment) == estate.Apartment && Name(estate.Shop) == estate.Shop; }
        catch (CampaignException) { return false; }
    }
}
