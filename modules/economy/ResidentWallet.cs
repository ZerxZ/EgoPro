using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>按居民身份保留现金。每日预算只限制消费，换日不会重置钱包。</summary>
public sealed class ResidentWallet(StoryPack pack)
{
    public ImmutableDictionary<string, long> Initial { get; } =
        pack.DistrictRoutes.ToImmutableDictionary(r => r.Id, r => (long)r.WalletDp, StringComparer.Ordinal);

    public bool Valid(Duelist player)
    {
        // 每天最多三班店内工资，一次外部收入。上界不依赖读档时的具体工资配置。
        long limit = (long)player.Day * (999999 + 3 * 9999);
        return player.Wallets != null && player.Wallets.Count <= Initial.Count + pack.Neighbors.Count &&
            player.Wallets.All(w => (Initial.ContainsKey(w.Key) || pack.Neighbors.ContainsKey(w.Key)) && w.Value >= 0 && w.Value <= limit);
    }

    public Duelist Open(Duelist player)
    {
        if (Initial.Keys.All(player.Wallets.ContainsKey)) return player;
        // 扩展包新增行程时只为新居民开户，原居民即使余额为零也沿用存档。
        return player with { Wallets = Initial.SetItems(player.Wallets) };
    }

    public Duelist NextMorning(Duelist player)
    {
        var balances = Open(player).Wallets.ToBuilder();
        bool weekend = (player.Day - 1) % 7 >= 5;
        var locals = player.Wallets.Keys.Where(pack.Neighbors.ContainsKey).Select(id => pack.Neighbors[id].Route);
        foreach (var route in pack.DistrictRoutes.Concat(locals))
        {
            int income = weekend ? route.WeekendIncome ?? route.DailyIncome : route.DailyIncome;
            balances[route.Id] = Math.Max(0, balances[route.Id] + income - route.LivingCost);
        }
        return player with { Wallets = balances.ToImmutable() };
    }

    internal static long ShoppingCash(Duelist player, DistrictRoute route)
    {
        long cash = player.Wallets.GetValueOrDefault(route.Id, route.WalletDp);
        var lease = player.Tenancy.Leases.FirstOrDefault(l => l.Tenant == route.Id);
        long reserved = (lease?.Rent ?? 0L) + player.Tenancy.Arrears.GetValueOrDefault(route.Id);
        return Math.Max(0, cash - reserved);
    }

    internal static Duelist Transfer(Duelist player, string resident, int delta)
    {
        if (!player.Wallets.TryGetValue(resident, out long cash) || cash < -(long)delta)
            throw new CampaignException("error.intent");
        return player with { Wallets = player.Wallets.SetItem(resident, checked(cash + delta)) };
    }
}
