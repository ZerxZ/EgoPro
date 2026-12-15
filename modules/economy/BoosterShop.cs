using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>购买或拆封只构造新快照。世界会话同时提交余额、库存和收据。</summary>
public sealed class BoosterShop
{
    private readonly Booster _pack;
    private readonly Dictionary<string, int[]> _pools;
    private readonly Dictionary<int, string> _rarities = [];

    public BoosterShop(Booster pack)
    {
        if (string.IsNullOrWhiteSpace(pack.Id) || string.IsNullOrWhiteSpace(pack.Name) ||
            pack.Price <= 0 || pack.Size is < 1 or > 15)
            throw new CampaignException("error.pack");
        _pack = pack;
        _pools = new(StringComparer.Ordinal);
        foreach (var (rarity, _) in BoosterOdds.For(pack, false)) Freeze(rarity, pack.Pool(rarity));
        if (!_rarities.ContainsKey(pack.Cover)) throw new CampaignException("error.pack");

        void Freeze(string rarity, int[] codes)
        {
            if (codes is not { Length: > 0 }) throw new CampaignException("error.pack");
            foreach (int code in codes)
                if (code <= 0 || !_rarities.TryAdd(code, rarity)) throw new CampaignException("error.pack");
            _pools.Add(rarity, [.. codes]);
        }
    }

    public static PackInventory AddSealed(PackInventory inventory) =>
        inventory with { Sealed = Increment(inventory.Sealed) };

    public Duelist BuySealed(Duelist player) => player with
    {
        Dp = new Balance(player.Dp, -_pack.Price).Settle(),
        Inventory = AddSealed(player.Inventory)
    };

    public Duelist Open(Duelist player, bool fromStock, Func<int, string> cardName)
    {
        var old = player.Inventory;
        if (fromStock && old.Sealed <= 0) throw new CampaignException("error.intent");
        int cost = fromStock ? 0 : _pack.Price;
        int balance = new Balance(player.Dp, -cost).Settle();
        int opened = Increment(old.Opened);
        var counts = old.Cards.ToDictionary(c => (c.Code, c.Rarity), c => c.Quantity);
        var pulls = ImmutableArray.CreateBuilder<PackPull>(_pack.Size);
        for (int i = 0; i < _pack.Size; i++)
        {
            string rarity = BoosterOdds.Draw(_pack, i == _pack.Size - 1);
            int[] pool = _pools[rarity];
            int code = pool[Random.Shared.Next(pool.Length)];
            string name = cardName(code);
            if (string.IsNullOrWhiteSpace(name)) throw new CampaignException("error.pack");
            int before = counts.GetValueOrDefault((code, rarity));
            counts[(code, rarity)] = Increment(before);
            pulls.Add(new PackPull(code, name, rarity, before));
        }

        var receipt = new PackReceipt(Guid.NewGuid().ToString("N"), _pack.Id, _pack.Name,
            cost, balance, pulls.MoveToImmutable());
        var cards = counts.Select(p => new StockCard(p.Key.Code, p.Key.Rarity, p.Value)).ToImmutableArray();
        var updated = new PackInventory(fromStock ? old.Sealed - 1 : old.Sealed, opened, cards, receipt);
        return player with { Dp = balance, Inventory = updated };
    }

    private static int Increment(int value) => value == int.MaxValue
        ? throw new CampaignException("error.limit") : value + 1;

    public bool Valid(PackInventory stock)
    {
        if (stock.Sealed < 0 || stock.Opened < 0 || stock.Cards.IsDefault) return false;
        if (stock.Opened == 0) return stock.Cards.IsEmpty && stock.Last == null;
        if (stock.Last is not { } last || last.PackId != _pack.Id || string.IsNullOrWhiteSpace(last.PackName) ||
            last.Id is not { Length: 32 } || !Guid.TryParseExact(last.Id, "N", out var id) || id == Guid.Empty ||
            last.Paid < 0 || last.Balance < 0 || (long)last.Balance + last.Paid > int.MaxValue ||
            last.Pulls.IsDefault || last.Pulls.Length != _pack.Size || last.Pulls[^1]?.Rarity == "N")
            return false;

        long total = 0, rareOrBetter = 0;
        var counts = new Dictionary<(int, string), int>();
        foreach (var card in stock.Cards)
        {
            if (card is not { Quantity: > 0, Rarity: not null } ||
                _rarities.GetValueOrDefault(card.Code) != card.Rarity ||
                !counts.TryAdd((card.Code, card.Rarity), card.Quantity))
                return false;
            total += card.Quantity;
            if (card.Rarity != "N") rareOrBetter += card.Quantity;
        }
        if (total != (long)stock.Opened * _pack.Size) return false;

        // 倒序核对入库前数量，同包内同一罕贵度的重复卡也须逐张吻合。
        foreach (var pull in last.Pulls.Reverse())
        {
            if (pull == null || string.IsNullOrWhiteSpace(pull.Name) || pull.Before < 0 ||
                !counts.TryGetValue((pull.Code, pull.Rarity), out int after) || pull.Before != after - 1)
                return false;
            counts[(pull.Code, pull.Rarity)] = pull.Before;
            if (pull.Rarity != "N") rareOrBetter--;
        }
        // 最新一包的多张稀有卡不能抵消前几包缺失的保底。
        return rareOrBetter >= stock.Opened - 1;
    }
}
