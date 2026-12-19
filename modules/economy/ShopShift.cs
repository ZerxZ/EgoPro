using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>固定一班的在场者。预览和交班按同一顺序试算工资、店内和街区订单。</summary>
public sealed class ShopShift(ShopCustomers customers, IEnumerable<string> inStore, IEnumerable<string> street,
    string? occupied = null)
{
    public ShopCustomer[] Preview(Duelist player)
    {
        var choices = new List<ShopCustomer>();
        Run(player, choices);
        return [.. choices];
    }

    public Duelist Close(Duelist player) => Run(player, null);

    private Duelist Run(Duelist player, List<ShopCustomer>? preview)
    {
        var journal = player.Journal;
        var today = journal.Staff.Today;
        var shift = today.FirstOrDefault(s => s.Minute == player.Clock.Minute && s.Status == ShiftStatus.Pending);
        string worker = ShopRoster.Attending(player, occupied);
        bool assigned = worker.Length != 0;
        if (assigned)
            player = ResidentWallet.Transfer(customers.Wallet.Open(player), worker, shift!.Wage)
                with { Dp = player.Dp - shift.Wage };
        // 手动模式仍展示潜在买家。有人值班时只在该时段代售，不改写店主的营业模式。
        if (assigned || journal.Open || preview != null)
            player = customers.Evaluate(player, inStore, preview);
        if (shift == null) return player;

        string? remote = assigned ? customers.StreetOrder(player, street) : null;
        if (remote != null)
        {
            player = customers.Evaluate(player, [remote], preview);
            if (preview != null) preview[^1] = preview[^1] with { Remote = true };
        }
        if (preview != null) return player;

        var closed = shift with { Status = assigned ? ShiftStatus.Worked : ShiftStatus.Unfunded };
        if (assigned)
        {
            // 只标记本次代售新增的行，不把时段内的店主手动成交算进店员业绩。
            var entries = player.Journal.Today.ToBuilder();
            int sold = 0;
            long revenue = 0;
            for (int i = journal.Today.Length; i < entries.Count; i++)
            {
                var row = entries[i];
                entries[i] = row with { Clerk = worker, Remote = row.Buyer == remote };
                if (row.Outcome != ShopOutcome.Auto) continue;
                sold++;
                revenue += row.Price;
            }
            player = player with { Journal = player.Journal with { Today = entries.ToImmutable() } };
            closed = closed with { Sold = sold, Revenue = revenue };
        }
        var staff = journal.Staff with { Today = today.Replace(shift, closed) };
        return player with { Journal = player.Journal with { Staff = staff } };
    }
}
