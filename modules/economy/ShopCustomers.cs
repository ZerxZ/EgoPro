using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record ShopCustomer(string Id, string Preference, int Budget, int Remaining,
    DisplaySlot? Choice = null, ShopOutcome Status = ShopOutcome.Empty, GoodsChoice? Goods = null,
    bool Remote = false);

/// <summary>日历决定谁来店。每次轮到一位顾客时，按刚刚成交后的余货和当日余款重新挑选。</summary>
public sealed partial class ShopCustomers(StoryPack pack, ShopGoods? goods = null, ResidentWallet? wallet = null)
{
    internal ResidentWallet Wallet { get; } = wallet ?? new(pack);
    private readonly Dictionary<string, DistrictRoute> _customers = pack.DistrictRoutes
        .Where(route => route.Budget > 0).ToDictionary(route => route.Id, StringComparer.Ordinal);
    private readonly Dictionary<int, SinglePrice> _prices = pack.SinglePrices.ToDictionary(item => item.Code);
    private readonly Dictionary<string, HashSet<int>> _decks = pack.Decks.ToDictionary(
        d => d.Id, d => d.Main.Concat(d.Extra).ToHashSet(), StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<int, int>> _initial = pack.Decks.ToDictionary(
        d => d.Id, d => d.Main.Concat(d.Extra).CountBy(c => c).ToDictionary(), StringComparer.Ordinal);

    public bool Enabled => _customers.Count != 0;

    private IEnumerable<ShopCustomer> Visitors(Duelist player, IEnumerable<string> present)
    {
        foreach (string id in present)
        {
            if (!_customers.TryGetValue(id, out var route)) continue;
            if (player.Journal.Today.Any(r => r.Buyer == id && r.Minute == player.Clock.Minute)) continue;
            long spent = player.Journal.Today.Where(r => r.Buyer == id).Sum(r => (long)r.Price);
            long remaining = Math.Min(ResidentWallet.ShoppingCash(player, route), Math.Max(0, route.Budget - spent));
            yield return new ShopCustomer(id, route.Preference, route.Budget, (int)remaining);
        }
    }

    // 用同一轮挑选预览“正在看”。只保留意向，丢弃试算档案，实际换班时按最新余货重新计算。
    public ShopCustomer[] Preview(Duelist player, IEnumerable<string> present)
    {
        var choices = new List<ShopCustomer>();
        Evaluate(player, present, choices);
        return [.. choices];
    }

    public Duelist Serve(Duelist player, IEnumerable<string> present) =>
        player.Journal.Open ? Evaluate(player, present, null) : player;

    // 到店顾客优先。店员还能联系一位在街区且有消费预算的顾客，不改变其位置。
    internal string? StreetOrder(Duelist player, IEnumerable<string> street) =>
        Visitors(player, street).FirstOrDefault(c => c.Remaining > 0)?.Id;

    internal Duelist Evaluate(Duelist player, IEnumerable<string> present, List<ShopCustomer>? choices)
    {
        player = Wallet.Open(player);
        var requests = PendingRequests(player);
        foreach (var visitor in Visitors(player, present)
                     .OrderBy(v => requests.TryGetValue(v.Id, out var req) ? req.Order : int.MaxValue))
        {
            if (requests.TryGetValue(visitor.Id, out var req) &&
                FindRequested(player, visitor, req.Item.Code) is { } requested)
            {
                choices?.Add(visitor with { Choice = requested, Status = ShopOutcome.Auto });
                player = CardShowcase.Checkout(player, requested, visitor.Id);
                continue;
            }
            var stock = goods?.Listed(player).ToArray() ?? [];
            var chosen = stock.Where(item => item.Price <= visitor.Remaining)
                .OrderByDescending(item => item.Kind)
                .ThenBy(item => item.Price).ThenBy(item => item.Id, StringComparer.Ordinal).FirstOrDefault();
            if (chosen != null && new Balance(player.Dp, chosen.Price).CanSettle)
            {
                choices?.Add(visitor with { Goods = chosen, Status = ShopOutcome.Auto });
                player = goods!.Sell(player, chosen.Kind, chosen.Id, visitor.Id);
                continue;
            }
            var (card, outcome) = Pick(player, visitor);
            if (card == null && stock.Length > 0) outcome = chosen == null ? ShopOutcome.Budget : ShopOutcome.Limit;
            else if (outcome == ShopOutcome.Empty && goods?.HasDailyHold(player) == true)
                outcome = ShopOutcome.Served;
            choices?.Add(visitor with { Choice = card, Status = outcome });
            if (card != null)
                player = CardShowcase.Checkout(player, card, visitor.Id);
            else
            {
                var journal = player.Journal;
                var entry = new ShopEntry(player.Clock.Minute, visitor.Id, outcome);
                player = player with { Journal = journal with { Today = journal.Today.Add(entry) } };
            }
        }
        return player;
    }

    private (DisplaySlot? Card, ShopOutcome Outcome) Pick(Duelist player, ShopCustomer visitor)
    {
        var shelf = player.Showcase;
        if (shelf.Slots.IsEmpty) return (null, ShopOutcome.Empty);
        var offers = CardShowcase.ListedOffers(player);
        var collection = player.Journal.Collection.Where(c => c.Buyer == visitor.Id).ToDictionary(c => c.Code, c => c.Count);
        bool Preferred(int code) => Prefers(player, visitor, code);

        var stock = shelf.Slots.Where(card => !offers[card.Code].Served).ToArray();
        if (stock.Length == 0) return (null, ShopOutcome.Served);
        var wanted = stock.Where(card => collection.GetValueOrDefault(card.Code) < ShopLedger.CollectionLimit).ToArray();
        if (wanted.Length == 0) return (null, ShopOutcome.Browsing);

        // 集卡客保留柜台的同一报价。其他人只为偏好单卡接受溢价。
        var affordable = wanted.Where(c => c.Price <= visitor.Remaining &&
            (visitor.Id == "harbor_collector" ? c.Price <= offers[c.Code].Budget : Preferred(c.Code) || c.Price <= c.Market));
        var selected = affordable.OrderByDescending(c => Preferred(c.Code))
            .ThenBy(c => collection.GetValueOrDefault(c.Code)).ThenBy(c => c.Price).ThenBy(c => c.Slot)
            .FirstOrDefault();
        if (selected == null) return (null, ShopOutcome.Budget);
        if (!new Balance(player.Dp, selected.Price).CanSettle || shelf.Sold == long.MaxValue ||
            shelf.Revenue > long.MaxValue - selected.Price) return (null, ShopOutcome.Limit);
        return (selected, ShopOutcome.Auto);
    }
}
