using System.Globalization;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record BasketItem(string Key, CartLine Line, bool Selected, string Name, int Cover, int Price)
{
    public long Subtotal => (long)Line.Count * Price;
}

/// <summary>当前角色的临时选购清单。只有确认页持有的同一份报价可以扣款。</summary>
public sealed class ShoppingCart
{
    private readonly Campaign _campaign;
    private readonly Dictionary<string, int> _prices;
    private readonly Dictionary<string, Deck> _decks;
    private readonly Dictionary<string, BasketItem> _items = [];
    private CheckoutQuote? _quote;
    public bool Paid { get; private set; }
    public bool Locked => _quote != null;
    public int? Before => _quote?.Before;
    public IEnumerable<BasketItem> Items => _items.Values.Where(item => !Locked || item.Selected);

    internal ShoppingCart(Campaign campaign, StoryPack pack)
    {
        _campaign = campaign;
        _prices = pack.Retail.ToDictionary(p => p.DeckId, p => p.Standard);
        _decks = pack.ShopDecks.ToDictionary(d => d.Id);
    }

    // 拆掉旧版最后一包后，货架可能恢复为本期价格和封面。
    internal void RefreshPack(Booster pack)
    {
        string key = "pack:" + pack.Id;
        if (_items.TryGetValue(key, out var item))
            _items[key] = item with { Name = pack.Name, Cover = pack.Cover, Price = pack.Price };
    }

    private BasketItem Start(string key)
    {
        if (key.StartsWith("box:", StringComparison.Ordinal) &&
            _prices.TryGetValue(key[4..], out int price) && _decks.TryGetValue(key[4..], out var deck))
            return new(key, new(true, deck.Id, 0), true, deck.Name, deck.Cover, price);
        if (!key.StartsWith("pack:", StringComparison.Ordinal)) throw new CampaignException("error.intent");
        var pack = _campaign.Boosters.Product(_campaign.Current!, key[5..]);
        return new(key, new(false, pack.Id, 0), true, pack.Name, pack.Cover, pack.Price);
    }

    internal Page Act(string action, string key)
    {
        if (_quote is { } order)
        {
            if (Paid && action is "cart_done" or "back")
            {
                foreach (var item in Items.ToArray()) _items.Remove(item.Key);
                _quote = null;
                Paid = false;
            }
            else if (!Paid && action == "cart_pay")
            {
                _campaign.ConfirmOrder(order);
                Paid = true;
            }
            else if (!Paid && action is "cart_cancel" or "back")
            {
                _campaign.CancelOrder();
                _quote = null;
            }
            else throw new CampaignException("error.intent");
        }
        else if (action == "cart_quote")
        {
            _quote = _campaign.QuoteOrder(Items.Where(item => item.Selected).Select(item => item.Line));
        }
        else if (action == "cart_all")
        {
            bool select = _items.Values.Any(item => !item.Selected);
            foreach (var item in _items.Values.ToArray()) _items[item.Key] = item with { Selected = select };
        }
        else
        {
            int amount = 0;
            if (action == "cart_set")
            {
                var separator = key.IndexOf(':');
                if (separator <= 0 || !int.TryParse(key.AsSpan(0, separator), NumberStyles.None,
                    CultureInfo.InvariantCulture, out amount)) throw new CampaignException("error.intent");
                key = key[(separator + 1)..];
            }
            if (!_items.TryGetValue(key, out var item))
                item = action == "cart_add" ? Start(key) : throw new CampaignException("error.intent");
            if (action == "cart_remove") _items.Remove(key);
            else if (action == "cart_toggle") _items[key] = item with { Selected = !item.Selected };
            else
            {
                int count = action switch
                {
                    "cart_set" => amount,
                    "cart_add" => item.Line.Count + 1,
                    "cart_minus" => item.Line.Count - 1,
                    "cart_ten" => Math.Min(CartLine.MaxCount, item.Line.Count + 10),
                    _ => throw new CampaignException("error.intent")
                };
                if (count is < 1 or > CartLine.MaxCount) throw new CampaignException("error.limit");
                _items[key] = item with { Line = item.Line with { Count = count }, Selected = true };
            }
        }
        return Page.Booster;
    }
}
