using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>仅为刚结束时段内的成交各补一件。先收齐本时段的款项，然后按成交顺序使用剩余采购额度。</summary>
public sealed class ShopSupplies(ShopRestock restock)
{
    public Duelist Finish(Duelist player, bool protectDraft)
    {
        var journal = player.Journal;
        var settings = journal.Automation;
        if (!settings.Restock || journal.Today.IsEmpty) return player;
        long remaining = settings.Budget - journal.Today.Sum(row => (long)row.Cost);
        var rows = journal.Today.ToBuilder();
        for (int i = 0; i < rows.Count; i++)
        {
            var sale = rows[i];
            if (sale.Minute != player.Clock.Minute || sale.Target == 0 ||
                sale.Refill != RefillStatus.None || !settings.Includes(sale.Kind)) continue;
            int funds = (int)Math.Max(0, Math.Min(remaining, player.Dp - settings.Reserve));
            var (next, status, cost) = restock.Replace(player, sale, funds, protectDraft);
            if (cost < 0 || cost > funds || next.Dp != player.Dp - cost)
                throw new CampaignException("error.intent");
            player = next;
            remaining -= cost;
            rows[i] = sale with { Refill = status, Cost = cost };
        }
        return player with { Journal = journal with { Today = rows.ToImmutable() } };
    }

    // 手动撤柜优先于尚未执行的补货，即使随后重新打开开关也不能把撤下的款式挂回来。
    public static Duelist Withdraw(Duelist player, Merchandise kind, string id = "", int code = 0)
    {
        var journal = player.Journal;
        for (int i = journal.Today.Length - 1; i >= 0; i--)
        {
            var row = journal.Today[i];
            if (row.Minute != player.Clock.Minute) break;
            if (row.Kind != kind || row.Code != code || row.Product != id || row.Target == 0 ||
                row.Refill != RefillStatus.None) continue;
            var canceled = row with { Refill = RefillStatus.Canceled };
            return player with { Journal = journal with { Today = journal.Today.SetItem(i, canceled) } };
        }
        return player;
    }

    internal static bool Valid(ShopEntry row)
    {
        if (!Enum.IsDefined(row.Refill) || !Enum.IsDefined(row.Tier) || row.Target < 0 || row.Cost < 0)
            return false;
        if (row.Target == 0)
            return row.Refill == RefillStatus.None && row.Cost == 0 && row.Slot == 0 && !row.Premium;
        if (row.Outcome is not (ShopOutcome.Manual or ShopOutcome.Auto)) return false;
        if (row.Refill == RefillStatus.FromWarehouse && row.Kind == Merchandise.Built) return false;
        if (row.Kind == Merchandise.Single)
        {
            if (row.Target > Showcase.Capacity || row.Slot is < 1 or > Showcase.Capacity || row.Premium) return false;
            if (row.Refill == RefillStatus.Done) return true; // 闲置副本零支出，缺货时才按预算购入。
        }
        else if (row.Slot != 0 || row.Tier != default) return false;
        bool purchased = row.Refill == RefillStatus.Done && row.Kind is Merchandise.Pack or Merchandise.Box;
        return purchased == (row.Cost > 0);
    }
}
