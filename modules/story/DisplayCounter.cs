using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record DisplayCheckout(Guid Owner, int Day, int Slot, int Code, int UnitPrice, int Before, int After,
    string Buyer = "");

/// <summary>展柜出售只在确认时提交。上架和调价既不接客，也不生成个人回购。</summary>
public sealed class DisplayCounter
{
    private readonly Campaign _campaign;
    public DisplayCheckout? Pending { get; private set; }
    public DisplayCheckout? Completed { get; private set; }
    public int FirstListedSlot { get; private set; }

    internal DisplayCounter(Campaign campaign) => _campaign = campaign;

    public IEnumerable<(DisplaySlot Card, DisplayOffer Offer, bool CanSell)> Shelf(Duelist player)
    {
        var offers = CardShowcase.ListedOffers(player);
        Dictionary<int, InquiryView[]> active = player.Journal.Inquiries.IsDefaultOrEmpty
            ? []
            : _campaign.Inquiries().Where(v => v.Active).GroupBy(v => v.Item.Code)
                .ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var card in player.Showcase.Slots.OrderBy(c => c.Slot))
        {
            var offer = offers[card.Code];
            if (active.TryGetValue(card.Code, out var matches))
            {
                var chosen = matches.FirstOrDefault(v => card.Price <= v.Budget) ?? matches[0];
                offer = offer with { Budget = chosen.Budget };
            }
            yield return (card, offer, !offer.Served && card.Price <= offer.Budget && Fits(player, card.Price));
        }
    }

    public static bool Fits(Duelist player, int price) => new Balance(player.Dp, price).CanSettle &&
        player.Showcase.Sold < long.MaxValue && player.Showcase.Revenue <= long.MaxValue - price;

    private DisplayCheckout Quote(int slot, string buyer = "")
    {
        var player = _campaign.Current ?? throw new CampaignException("error.no_profile");
        var card = player.Showcase.Slots.FirstOrDefault(c => c.Slot == slot) ?? throw new CampaignException("error.intent");
        var offer = _campaign.DisplayOffer(card.Code);
        string selectedBuyer = "";
        InquiryView[] matches = player.Journal.Inquiries.IsDefaultOrEmpty
            ? []
            : [.. _campaign.Inquiries().Where(v => v.Active && v.Item.Code == card.Code)];
        if (buyer.Length > 0)
        {
            var chosen = matches.FirstOrDefault(v => v.Item.Buyer == buyer)
                ?? throw new CampaignException("error.stale");
            offer = offer with { Budget = chosen.Budget };
            selectedBuyer = chosen.Item.Buyer;
        }
        else if (matches.Length > 0)
        {
            var chosen = matches.FirstOrDefault(v => card.Price <= v.Budget) ?? matches[0];
            offer = offer with { Budget = chosen.Budget };
            selectedBuyer = chosen.Item.Buyer;
        }
        if (offer.Served || card.Price > offer.Budget) throw new CampaignException("error.intent");
        if (!Fits(player, card.Price)) throw new CampaignException("error.limit");
        return new(player.Id, player.Day, slot, card.Code, card.Price, player.Dp, player.Dp + card.Price, selectedBuyer);
    }

    internal void Act(string verb, int slot, string buyer = "")
    {
        switch (verb)
        {
            case "single_low": _campaign.PriceDisplayed(slot, DisplayTier.Low); break;
            case "single_market": _campaign.PriceDisplayed(slot, DisplayTier.Market); break;
            case "single_premium": _campaign.PriceDisplayed(slot, DisplayTier.Premium); break;
            case "single_unlist": _campaign.UnlistSingle(slot); break;
            case "single_checkout": Pending = Quote(slot, buyer); break;
            default: throw new CampaignException("error.intent");
        }
    }

    internal void Resolve(string verb)
    {
        var quote = Pending ?? throw new CampaignException("error.intent");
        if (verb == "single_confirm")
        {
            if (Quote(quote.Slot, quote.Buyer) != quote) throw new CampaignException("error.stale");
            _campaign.SellDisplayed(quote.Slot, quote.Buyer);
            Completed = quote;
        }
        else if (verb is not ("back" or "single_cancel")) throw new CampaignException("error.intent");
        Pending = null;
    }

    internal void SetResult(int firstListedSlot)
    {
        Completed = null;
        FirstListedSlot = firstListedSlot;
    }
}
