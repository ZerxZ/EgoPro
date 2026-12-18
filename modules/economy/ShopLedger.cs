using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>营业簿是成交记录，不会在读取、回看或换日时再次记账。</summary>
public static class ShopLedger
{
    internal const int CollectionLimit = 3;

    internal static ShopJournal Receive(Duelist player, string buyer, DisplaySlot card, bool manual)
    {
        var journal = player.Journal;
        var collection = journal.Collection;
        if (buyer.Length != 0)
        {
            var owned = collection.FirstOrDefault(c => c.Buyer == buyer && c.Code == card.Code);
            if (owned?.Count >= CollectionLimit) throw new CampaignException("error.intent");
            collection = owned == null ? collection.Add(new CustomerCard(buyer, card.Code, 1))
                : collection.Replace(owned, owned with { Count = owned.Count + 1 });
        }
        var entry = new ShopEntry(player.Clock.Minute, buyer, manual ? ShopOutcome.Manual : ShopOutcome.Auto,
            card.Code, card.Price)
        {
            Target = player.Showcase.Slots.Count(slot => slot.Code == card.Code),
            Tier = card.Tier, Slot = card.Slot
        };
        return journal with { Today = journal.Today.Add(entry), Collection = collection };
    }

    public static bool Valid(Duelist player, Func<int, bool> validMinute)
    {
        if (player.Journal is not { } journal || journal.Automation == null || !journal.Automation.Valid() ||
            journal.Automation.Daily && !journal.Open || journal.Today.IsDefault || journal.Yesterday.IsDefault ||
            journal.Collection.IsDefault || player.Day == 1 && !journal.Yesterday.IsEmpty) return false;

        static bool Invalid(DailyFunds? f) => f is { Opening: < 0 } or { Wholesale: < 0 } or { RentRecovered: < 0 }
            or { DebtPaid: < 0 or > int.MaxValue } or { Improvements: < 0 or > int.MaxValue };
        if (Invalid(journal.Funds) || Invalid(journal.YesterdayFunds) ||
            journal.YesterdayFunds != null && (player.Day == 1 || journal.Funds == null)) return false;

        var sales = player.Showcase.Sales.ToDictionary(s => s.Code);
        var available = sales.ToDictionary(s => s.Key, s => s.Value.Count);
        var owned = new Dictionary<(string Buyer, int Code), int>();
        foreach (var item in journal.Collection)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Buyer) || item.Count is < 1 or > CollectionLimit ||
                !owned.TryAdd((item.Buyer, item.Code), item.Count) || available.GetValueOrDefault(item.Code) < item.Count)
                return false;
            available[item.Code] -= item.Count;
        }
        var amounts = new Dictionary<int, long>();
        return Check(journal.Today, player.Day, player.Clock.Minute) &&
            Check(journal.Yesterday, player.Day - 1, int.MaxValue) && ShopGoods.ValidReceipts(player);

        bool Check(ImmutableArray<ShopEntry> rows, int day, int through)
        {
            long expense = 0;
            var sold = new HashSet<int>();
            var visits = new HashSet<(int Minute, string Buyer)>();
            int last = -1;
            foreach (var row in rows)
            {
                if (row == null || row.Minute < last || row.Minute > through || !validMinute(row.Minute) ||
                    !Enum.IsDefined(row.Outcome) || !Enum.IsDefined(row.Kind) ||
                    !ShopSupplies.Valid(row) || (expense += row.Cost) > 999999) return false;
                last = row.Minute;
                bool anonymous = row.Outcome == ShopOutcome.Manual && row.Buyer == "";
                if (!anonymous && (string.IsNullOrWhiteSpace(row.Buyer) || !visits.Add((row.Minute, row.Buyer))))
                    return false;
                if (row.Kind != Merchandise.Single)
                {
                    if (row.Code != 0 || row.Price <= 0 || string.IsNullOrWhiteSpace(row.Product) ||
                        row.Outcome is not (ShopOutcome.Manual or ShopOutcome.Auto)) return false;
                    continue;
                }
                if (row.Product != "") return false;
                if (row.Outcome is not (ShopOutcome.Manual or ShopOutcome.Auto))
                {
                    if (row.Price != 0 || row.Code != 0) return false;
                    continue;
                }
                if (row.Price <= 0 || !sold.Add(row.Code) || !sales.TryGetValue(row.Code, out var sale) ||
                    sale.LastSaleDay < day || sale.LastSaleDay > day && sale.Count < 2) return false;
                long total = amounts.GetValueOrDefault(row.Code) + row.Price;
                if (total > sale.Revenue || sale.Count == 1 && total != sale.Revenue) return false;
                amounts[row.Code] = total;
                if (row.Buyer != "")
                {
                    var key = (row.Buyer, row.Code);
                    if (owned.GetValueOrDefault(key) < 1) return false;
                    owned[key]--;
                }
            }
            return true;
        }
    }
}
