using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>仅处理已结算夜晚的差额。实收记在协商当天，原收据和未来租约不变。</summary>
public static class RentAccounts
{
    public static long Payable(Duelist player, string tenant) =>
        Math.Min(int.MaxValue - player.Dp, Math.Min(player.Tenancy.Arrears.GetValueOrDefault(tenant),
            player.Wallets.GetValueOrDefault(tenant)));

    public static Duelist Settle(Duelist player, string tenant, long amount, bool waive)
    {
        var book = player.Tenancy;
        if (amount <= 0 || !book.Arrears.TryGetValue(tenant, out long due) ||
            amount != (waive ? due : Payable(player, tenant)))
            throw new CampaignException("error.intent");
        var outstanding = amount == due ? book.Arrears.Remove(tenant) : book.Arrears.SetItem(tenant, due - amount);
        var next = book with { Arrears = outstanding };
        if (waive) return player with { Tenancy = next };

        var funds = player.Journal.Funds ?? new DailyFunds(player.Dp);
        return ResidentWallet.Transfer(player, tenant, -(int)amount) with
        {
            Dp = new Balance(player.Dp, (int)amount).Settle(),
            Tenancy = next with { Collected = book.Collected + amount },
            Journal = player.Journal with { Funds = funds with { RentRecovered = funds.RentRecovered + amount } }
        };
    }
}
