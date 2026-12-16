using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>购买或拆封只构造新快照。世界会话同时提交余额、库存和收据。</summary>
public sealed class BoosterShop
{
    public const int MaxBatch = 10;

    private readonly Booster _pack;
    internal PackSpecification Specification { get; }

    public BoosterShop(Booster pack)
    {
        ValidateProduct(pack);
        Specification = PackSpecification.Capture(pack);
        _pack = Specification.Product();
    }

    internal static void ValidateProduct(Booster pack)
    {
        if (string.IsNullOrWhiteSpace(pack?.Id) || string.IsNullOrWhiteSpace(pack.Name) ||
            pack.Price <= 0 || pack.Size is < 1 or > 15)
            throw new CampaignException("error.pack");
        var codesSeen = new HashSet<int>();
        foreach (var (rarity, _) in BoosterOdds.For(pack, false))
        {
            var codes = pack.Pool(rarity);
            if (codes is not { Length: > 0 }) throw new CampaignException("error.pack");
            foreach (int code in codes)
                if (code <= 0 || !codesSeen.Add(code)) throw new CampaignException("error.pack");
        }
        if (!codesSeen.Contains(pack.Cover)) throw new CampaignException("error.pack");
    }

    public static PackInventory AddSealed(PackInventory inventory, int count = 1)
    {
        CheckCount(count);
        return inventory with { Sealed = Increment(inventory.Sealed, count) };
    }

    internal PackInventory Grant(PackInventory stock, int count = 1) =>
        AddSealed(BoosterArchive.WithHistory(stock, Specification), count) with { Specification = Specification };

    public Duelist BuySealed(Duelist player, int count = 1)
    {
        CheckCount(count);
        return BuyOrder(player, count);
    }

    // 批量购买只增加密封数量，不构造逐包收据，也不受一次揭示张数限制。
    internal Duelist BuyOrder(Duelist player, int count)
    {
        if (count is < 1 or > CartLine.MaxCount) throw new CampaignException("error.intent");
        var old = BoosterArchive.WithHistory(player.Inventory, Specification);
        return player with
        {
            Dp = new Balance(player.Dp, -Price(count)).Settle(),
            Inventory = old with { Sealed = Increment(old.Sealed, count), Specification = Specification }
        };
    }

    public Duelist Open(Duelist player, bool fromStock, Func<int, string> cardName, int count = 1)
    {
        var old = BoosterArchive.WithHistory(player.Inventory, Specification);
        CheckCount(count);
        int cost = fromStock ? 0 : Price(count);
        if (fromStock && old.Sealed < count) throw new CampaignException("error.intent");
        int balance = new Balance(player.Dp, -cost).Settle();
        int opened = Increment(old.Opened, count);
        var counts = old.Cards.ToDictionary(c => (c.Code, c.Rarity), c => c.Quantity);
        int total = _pack.Size * count;
        var pulls = ImmutableArray.CreateBuilder<PackPull>(total);
        for (int i = 0; i < total; i++)
        {
            string rarity = BoosterOdds.Draw(_pack, IsLastSlot(i));
            int[] pool = _pack.Pool(rarity);
            int code = pool[Random.Shared.Next(pool.Length)];
            string name = cardName(code);
            if (string.IsNullOrWhiteSpace(name)) throw new CampaignException("error.pack");
            int before = counts.GetValueOrDefault((code, rarity));
            counts[(code, rarity)] = Increment(before);
            pulls.Add(new PackPull(code, name, rarity, before));
        }

        var receipt = new PackReceipt(Guid.NewGuid().ToString("N"), _pack.Id, _pack.Name,
            cost, balance, pulls.MoveToImmutable()) { Size = _pack.Size, Cover = _pack.Cover, UnitPrice = cost / count };
        var cards = counts.Select(p => new StockCard(p.Key.Code, p.Key.Rarity, p.Value)).ToImmutableArray();
        int remaining = fromStock ? old.Sealed - count : old.Sealed;
        var updated = new PackInventory(remaining, opened, cards, receipt)
        {
            Specification = remaining > 0 ? Specification : null,
            Editions = BoosterArchive.Track(old.Editions, Specification, count)
        };
        return player with { Dp = balance, Inventory = updated };
    }

    private static void CheckCount(int count)
    {
        if (count is < 1 or > MaxBatch) throw new CampaignException("error.intent");
    }

    private int Price(int count)
    {
        if (_pack.Price > int.MaxValue / count) throw new CampaignException("error.limit");
        return _pack.Price * count;
    }

    private bool IsLastSlot(int index) => (index + 1) % _pack.Size == 0;

    private static int Increment(int value, int amount = 1) => value > int.MaxValue - amount
        ? throw new CampaignException("error.limit") : value + amount;

    public bool Valid(PackInventory stock) => BoosterArchive.Valid(stock, Specification.Id, Specification);
}
