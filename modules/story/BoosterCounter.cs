using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record PackQuote(bool FromStock, int Price, int Before, int After, int Sealed);

/// <summary>一次卡店访问。确认只消费本次报价，回看只读档案里的收据。</summary>
public sealed class BoosterCounter
{
    private readonly Campaign _campaign;
    private readonly CardBook _cards;
    public Booster Product { get; }
    public PackQuote? Quote { get; private set; }
    public bool Stored { get; private set; }
    public bool Replaying { get; private set; }

    public IEnumerable<(string Rarity, int Regular, int Last, int[] Codes)> Contents()
    {
        var last = BoosterOdds.For(Product, true).ToDictionary();
        foreach (var (rarity, normal) in BoosterOdds.For(Product, false))
            yield return (rarity, normal, last[rarity], Product.Pool(rarity));
    }

    internal BoosterCounter(Campaign campaign, Booster product, CardBook cards)
    {
        _campaign = campaign;
        Product = product;
        _cards = cards;
        foreach (var code in product.Common.Concat(product.Rare).Concat(product.Super).Concat(product.Ultra))
            if (!cards.Contains(code) || cards[code].AddonId != null) throw new CampaignException("error.pack");
    }

    public PackQuote? Offer(Duelist player, bool fromStock)
    {
        var price = fromStock ? 0 : Product.Price;
        var balance = new Balance(player.Dp, -price);
        if (!balance.CanSettle || fromStock && player.Inventory.Sealed == 0) return null;
        return new PackQuote(fromStock, price, player.Dp, balance.Settle(), player.Inventory.Sealed);
    }

    internal Page Act(string action, Page origin)
    {
        var player = _campaign.Current ?? throw new CampaignException("error.no_profile");
        if (Quote is { } pending)
        {
            if (action == "back")
            {
                Quote = null;
                return Page.Booster;
            }
            if (pending != Offer(player, pending.FromStock)) throw new CampaignException("error.stale");
            if (action == "store_pack" && !pending.FromStock)
            {
                _campaign.BuySealedBooster();
                Quote = null;
                Stored = true;
                return Page.Booster;
            }
            if (action != "open_pack") throw new CampaignException("error.intent");
            _campaign.OpenBooster(pending.FromStock, code => _cards[code].Name);
            Quote = null;
            Replaying = false;
            return Page.Reveal;
        }

        switch (action)
        {
            case "back": return origin;
            case "buy_pack" or "unseal":
                bool stock = action == "unseal";
                Quote = Offer(player, stock) ?? throw new CampaignException(stock ? "error.intent" : "error.dp");
                Stored = false;
                return Page.Booster;
            case "receipt" when player.Inventory.Last != null:
                Stored = false;
                Replaying = true;
                return Page.Reveal;
            default: throw new CampaignException("error.intent");
        }
    }
}
