using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public void RenameEstate(string apartment, string shop)
    {
        var before = RequireCurrent();
        var player = before.Profile;
        var estate = player.Estate ?? throw new CampaignException("error.intent");
        var next = estate with { Apartment = EstateRules.Name(apartment), Shop = EstateRules.Name(shop) };
        if (next != estate) Select(_store.Write(player with { Estate = next }, before));
    }

    public void PayContract(string account, int amount)
    {
        var before = RequireCurrent();
        var player = before.Profile;
        var estate = player.Estate ?? throw new CampaignException("error.intent");
        if (amount <= 0 || amount > player.Dp) throw new CampaignException("error.estate_payment");
        var next = account switch
        {
            "fees" when amount <= estate.Arrears => estate with { Arrears = estate.Arrears - amount },
            "principal" when amount <= estate.Principal => estate with { Principal = estate.Principal - amount },
            _ => throw new CampaignException("error.estate_payment")
        };
        var funds = player.Journal.Funds ?? new DailyFunds(player.Dp);
        var journal = player.Journal with { Funds = funds with { DebtPaid = funds.DebtPaid + amount } };
        Select(_store.Write(player with { Estate = next, Dp = player.Dp - amount, Journal = journal }, before));
    }
}
