using System.Collections.Immutable;
using System.Globalization;
using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record PackQuote(bool FromStock, int Price, int Before, int After, int Sealed, int Count);

/// <summary>一次卡店访问。确认只消费本次报价，回看只读档案里的收据。</summary>
public sealed class BoosterCounter
{
    private readonly Campaign _campaign;
    private readonly CardBook _cards;
    public Booster Product { get; private set; }
    public PackInventory Stock(Duelist player) => _campaign.Boosters.Stock(player, Product.Id);
    public ImmutableArray<PackQuote> Offers { get; private set; } = [];
    public PackQuote? Quote => Offers.FirstOrDefault();
    public int StoredCount { get; private set; }
    public bool Stored => StoredCount > 0;
    public bool Replaying { get; private set; }

    internal void ClearNotice() => StoredCount = 0;

    public IEnumerable<(string Rarity, int Regular, int Last, int[] Codes)> Contents()
    {
        var last = BoosterOdds.For(Product, true).ToDictionary();
        foreach (var (rarity, normal) in BoosterOdds.For(Product, false))
            yield return (rarity, normal, last[rarity], Product.Pool(rarity));
    }

    internal BoosterCounter(Campaign campaign, string id, CardBook cards)
    {
        _campaign = campaign;
        _cards = cards;
        Product = Resolve(id);
    }

    private Booster Resolve(string id)
    {
        var product = _campaign.Boosters.Product(_campaign.Current!, id);
        foreach (var code in product.Common.Concat(product.Rare).Concat(product.Super).Concat(product.Ultra))
            if (!_cards.Contains(code) || _cards[code].AddonId != null) throw new CampaignException("error.pack");
        return product;
    }

    public PackQuote? Offer(Duelist player, bool fromStock, int count = 1)
    {
        int sealedCount = Stock(player).Sealed;
        if (count is < 1 or > BoosterShop.MaxBatch || fromStock && sealedCount < count)
            return null;
        long price = fromStock ? 0 : (long)Product.Price * count;
        if (price > player.Dp) return null;
        return new PackQuote(fromStock, (int)price, player.Dp, player.Dp - (int)price, sealedCount, count);
    }

    // 同一页面版本内只接受已经报过价的数量，切换数量不消耗道具也不重新抽卡。
    private PackQuote SelectOffer(string value)
    {
        int count = 1;
        if (value.Length != 0 && !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count))
            throw new CampaignException("error.intent");
        if (count < 1 || count > Offers.Length) throw new CampaignException("error.intent");
        return Offers[count - 1];
    }

    internal Page Act(string action, Page origin, string value)
    {
        var player = _campaign.Current ?? throw new CampaignException("error.no_profile");
        if (!Offers.IsEmpty)
        {
            if (action == "back")
            {
                Offers = [];
                return Page.Booster;
            }
            var pending = SelectOffer(value);
            if (pending != Offer(player, pending.FromStock, pending.Count)) throw new CampaignException("error.stale");
            if (action == "store_pack" && !pending.FromStock)
            {
                _campaign.BuySealedBooster(Product.Id, pending.Count);
                Offers = [];
                StoredCount = pending.Count;
                return Page.Booster;
            }
            if (action != "open_pack") throw new CampaignException("error.intent");
            _campaign.OpenBooster(Product.Id, pending.FromStock, code => _cards[code].Name, pending.Count);
            Offers = [];
            Replaying = false;
            Product = _campaign.Boosters.Product(_campaign.Current!, Product.Id);
            return Page.Reveal;
        }

        switch (action)
        {
            case "back": return origin;
            case "select_pack":
                Product = Resolve(value);
                ClearNotice();
                return Page.Booster;
            case "buy_pack" or "unseal":
                bool stock = action == "unseal";
                Offers = [.. Enumerable.Range(1, BoosterShop.MaxBatch)
                    .Select(n => Offer(player, stock, n)).OfType<PackQuote>()];
                if (Offers.IsEmpty) throw new CampaignException(stock ? "error.intent" : "error.dp");
                StoredCount = 0;
                return Page.Booster;
            case "receipt" when Stock(player).Last != null:
                StoredCount = 0;
                Replaying = true;
                return Page.Reveal;
            default: throw new CampaignException("error.intent");
        }
    }
}
