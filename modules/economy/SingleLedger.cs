using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>只保留未核销票据和每种卡的一行汇总。历史金额不按今日牌价重算。</summary>
internal static class SingleLedger
{
    public static Duelist Record(Duelist player, SingleQuote quote)
    {
        var accounts = player.SingleAccounts;
        var sales = player.Buybacks;
        var old = accounts.FirstOrDefault(a => a.Code == quote.Code);
        var row = old ?? new SingleAccount(quote.Code, 0, 0, 0, 0);
        switch (quote.Action)
        {
            case SingleAction.Buy:
                row = row with { Bought = row.Bought + quote.Count, Spent = row.Spent + quote.Total };
                break;
            case SingleAction.Sell:
                row = row with { Sold = row.Sold + quote.Count, Earned = row.Earned + quote.Total };
                sales = sales.Add(new Buyback(NewTicket(), quote.Code, quote.Count, quote.UnitPrice, player.Day));
                break;
            case SingleAction.Buyback:
                var sale = sales.Single(b => b.Ticket == quote.Ticket);
                row = row with { Sold = row.Sold - quote.Count, Earned = row.Earned - quote.Total };
                sales = sale.Count == quote.Count ? sales.Remove(sale)
                    : sales.Replace(sale, sale with { Count = sale.Count - quote.Count, Ticket = NewTicket() });
                break;
            default:
                throw new CampaignException("error.intent");
        }
        if (old == null) accounts = accounts.Add(row);
        else if (row.Bought == 0 && row.Sold == 0) accounts = accounts.Remove(old);
        else accounts = accounts.Replace(old, row);
        return player with { Dp = quote.After, SingleAccounts = accounts, Buybacks = sales };
    }

    private static string NewTicket() => Guid.NewGuid().ToString("N");

    public static bool Valid(Duelist player, IReadOnlySet<int> originals)
    {
        if (player.SingleAccounts.IsDefault || player.Buybacks.IsDefault) return false;
        var tickets = new HashSet<Guid>();
        var open = new Dictionary<int, (long Count, long Earned)>();
        foreach (var sale in player.Buybacks)
        {
            if (sale == null || !originals.Contains(sale.Code) || sale.Count is < 1 or > SingleQuote.MaxCount ||
                sale.UnitPrice is < 1 or > 4 || sale.Day < 1 || sale.Day > player.Day ||
                sale.Ticket is not { Length: 32 } || !Guid.TryParseExact(sale.Ticket, "N", out var id) ||
                id == Guid.Empty || !tickets.Add(id)) return false;
            var total = open.GetValueOrDefault(sale.Code);
            open[sale.Code] = (total.Count + sale.Count, total.Earned + sale.Count * sale.UnitPrice);
        }

        var seen = new HashSet<int>();
        foreach (var row in player.SingleAccounts)
        {
            if (row == null || !originals.Contains(row.Code) || !seen.Add(row.Code) ||
                row.Bought < 0 || row.Sold < 0 || row.Bought == 0 && row.Sold == 0 ||
                row.Spent < (long)row.Bought * 2 || row.Spent > (long)row.Bought * int.MaxValue)
                return false;
            open.Remove(row.Code, out var total);
            if (row.Sold != total.Count || row.Earned != total.Earned) return false;
        }
        return open.Count == 0;
    }
}
