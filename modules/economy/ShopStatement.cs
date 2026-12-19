using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>按已结算的现金解释余额变化。转仓、上架和打开库存本身不产生收支。</summary>
public sealed record ShopStatement(int Opening, int Closing, long Register, long Wholesale, long Cards, long Rent, long DebtPaid = 0,
    long Improvements = 0, long Venues = 0)
{
    public long Change => (long)Closing - Opening;
    public long Other => Change - Register + Wholesale - Cards - Rent - Venues + DebtPaid + Improvements;

    public static Duelist PayForImprovement(Duelist player, int price)
    {
        if (price <= 0 || player.Journal.Funds is not { } funds) throw new CampaignException("error.intent");
        return player with
        {
            Dp = new Balance(player.Dp, -price).Settle(),
            Journal = player.Journal with { Funds = funds with { Improvements = checked(funds.Improvements + price) } }
        };
    }

    // 只在柜台外的实际购销提交时调用。自动补货已经有分笔 Cost，不能在这里重复入账。
    public static Duelist RecordTrade(Duelist before, Duelist after, bool wholesale = false)
    {
        if (before.Dp == after.Dp || before.Journal.Funds is not { } funds) return after;
        long delta = (long)after.Dp - before.Dp;
        var updated = wholesale ? funds with { Wholesale = funds.Wholesale - delta }
            : funds with { Cards = funds.Cards + delta };
        return after with { Journal = after.Journal with { Funds = updated } };
    }

    public static ShopStatement? Read(Duelist player, bool yesterday)
    {
        var journal = player.Journal;
        var funds = yesterday ? journal.YesterdayFunds : journal.Funds;
        if (funds == null || journal.Funds == null) return null;
        var rows = yesterday ? journal.Yesterday : journal.Today;
        var shifts = yesterday ? journal.Staff.Yesterday : journal.Staff.Today;
        long register = rows.Sum(row => (long)row.Price - row.Cost) - shifts.Sum(s => (long)s.Paid);
        long rent = funds.RentRecovered + (yesterday ? player.Tenancy.Yesterday.Sum(r => (long)r.Paid) : 0);
        return new(funds.Opening, yesterday ? journal.Funds.Opening : player.Dp, register,
            funds.Wholesale, funds.Cards, rent, funds.DebtPaid, funds.Improvements,
            yesterday ? player.Tenancy.Venues.Sum(v => (long)v.Yesterday) : 0);
    }
}
