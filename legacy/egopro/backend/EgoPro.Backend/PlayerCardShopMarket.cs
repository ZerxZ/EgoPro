using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
    private EraStarterDeckDef[] _tradeDecks = [];

    private sealed record Product(string Id, string Kind, string Name, int BuyPrice, int Market, int Stock,
        int Remaining, int Size, int Cover, CardShopRarity Rarity = CardShopRarity.N);

    private static IEnumerable<int> DeckContents(EraStarterDeckDef d) =>
        d.MainCardCodes.Concat(d.ExtraCardCodes).Concat(d.SideCardCodes);

    private Product PackProduct(BoosterPackDefinition p)
    {
        string key = "pack:" + p.Id;
        int cost = Math.Max(1, ComputePackEffectiveCost(p));
        return new(key, "pack", p.Name, cost, Price("retail", cost, Heat(key)),
            _state.SealedStock.GetValueOrDefault(key), _state.PackBoxStock.GetValueOrDefault(p.Id), p.CardsPerPack, 0);
    }

    private Product DeckProduct(EraStarterDeckDef d, CardQuotes quotes)
    {
        string key = "deck:" + d.Id;
        int[] cards = DeckContents(d).ToArray();
        int cost = Price("deck", (int)Math.Min(int.MaxValue, cards.Sum(code => (long)quotes.Get(code, CardShopRarity.N))), 0);
        return new(key, "deck", d.Title, cost, Price("retail", cost, Heat(key)),
            _state.SealedStock.GetValueOrDefault(key), -1, cards.Length, d.MainCardCodes[0]);
    }

    private IEnumerable<Product> SealedCatalog(CardQuotes quotes) =>
        _packs.Select(PackProduct).Concat(_tradeDecks.Select(d => DeckProduct(d, quotes)));

    // 每天有固定的回收报价。读取快照不会消耗随机数，也不会重复生成可购买的单卡。
    private IEnumerable<Product> Offers(CardQuotes quotes)
    {
        if (_playablePool.Length == 0) yield break;
        int count = RuleInt("shop_offer_count", 0, 0, Math.Min(_playablePool.Length, 1024));
        int offset = RuleInt("shop_offer_offset", 0, 0, _playablePool.Length - 1, _state.MarketDaySeed, _playablePool.Length);
        for (int i = 0; i < count; i++)
        {
            var card = _playablePool[(offset + i) % _playablePool.Length];
            var rarity = ReadRarity("shop_offer_rarity", CardShopRarity.N, i);
            int market = quotes.Get(card.Id, rarity);
            int owned = _state.Inventory.FirstOrDefault(i => i.CardCode == card.Id && i.Rarity == rarity)?.Quantity ?? 0;
            yield return new($"card:{card.Id}:{rarity}", "card", card.Name, Price("buyback", market, 0),
                market, owned, _state.PurchasedOffers.Contains(card.Id) ? 0 : 1, 1, card.Id, rarity);
        }
    }

    private IEnumerable<Product> LooseCards(CardQuotes quotes)
    {
        foreach (var item in _state.Inventory.Where(i => i.Quantity > 0))
            yield return new($"card:{item.CardCode}:{item.Rarity}", "card", ResolveCardName(item.CardCode), 0,
                quotes.Get(item.CardCode, item.Rarity), item.Quantity, 0, 1, item.CardCode, item.Rarity);
    }

    private string MerchandiseName(PlayerCardShopShelfSlot slot) => slot.ProductId switch
    {
        "" => ResolveCardName(slot.CardCode),
        var id when id.StartsWith("pack:") => _packs.FirstOrDefault(p => p.Id == id[5..])?.Name ?? id,
        var id => _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == id)?.Title ?? id
    };

    private int ShelfPrice(PlayerCardShopShelfSlot slot, CardQuotes? quotes = null) => slot.ProductId switch
    {
        "" => quotes?.Get(slot.CardCode, slot.Rarity) ?? ComputeMarketPrice(slot.CardCode, slot.Rarity),
        var id when id.StartsWith("pack:") && _packs.FirstOrDefault(p => p.Id == id[5..]) is { } p => PackProduct(p).Market,
        var id when _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == id) is { } d => DeckProduct(d, quotes ?? new(this)).Market,
        _ => slot.MarketPriceAtList
    };

    private string ShelfBadge(PlayerCardShopShelfSlot slot) => slot.ProductId.Length == 0
        ? slot.Rarity.ToString() : slot.ProductId.StartsWith("pack:") ? _shopContent.UiText("shop.market.pack") : _shopContent.UiText("shop.market.deck");

    private void ReturnMerchandise(PlayerCardShopShelfSlot slot)
    {
        if (slot.ProductId.Length == 0) AddInventoryItemInternal(slot.CardCode, slot.Rarity, 1);
        else _state.SealedStock[slot.ProductId] = _state.SealedStock.GetValueOrDefault(slot.ProductId) + 1;
    }

    public Dictionary<string, object?> GetMarketView()
    {
        lock (_sync)
        {
            var quotes = new CardQuotes(this);
            var view = BuildSnapshotInternal(quotes);
            var sealedGoods = SealedCatalog(quotes).ToArray();
            bool freeSlot = _state.Shelves.Count < GetCurrentTier().ShelfCapacity;
            Dictionary<string, object?> Row(Product p) => new()
            {
                ["id"] = p.Id, ["kind"] = p.Kind, ["name"] = p.Name, ["cost"] = p.BuyPrice, ["price"] = p.Market,
                ["stock"] = p.Stock, ["quota"] = p.Remaining, ["size"] = p.Size, ["code"] = p.Cover,
                ["rarity"] = p.Kind == "card" ? p.Rarity.ToString() : "",
                ["can_buy"] = (p.Kind == "deck" || p.Remaining > 0) && p.BuyPrice > 0 && p.BuyPrice <= _state.Coins,
                ["can_list"] = p.Stock > 0 && freeSlot,
                ["can_open"] = p.Stock > 0 && (p.Kind == "deck" || p.Kind == "pack" && _playablePool.Length > 0),
                ["heat"] = Heat(p.Kind == "card" ? $"card:{p.Cover}" : p.Id)
            };
            view["can_delegate"] = _state.AssignedStaff.Count > 0;
            view["can_toggle_open"] = _isOpen || _state.Shelves.Count > 0;
            view["heat_limit"] = HeatLimit;
            view["price_min"] = MinimumAsk;
            view["price_step"] = PriceStep;
            view["minimum_offer_percent"] = StaffThreshold();
            view["supply"] = sealedGoods.Concat(Offers(quotes)).Select(Row).ToArray();
            view["stock"] = sealedGoods.Where(p => p.Stock > 0).Concat(LooseCards(quotes).OrderByDescending(i => i.Market)).Select(Row).ToArray();
            view["leader"] = LeadingDeck()?.Title ?? "";
            return view;
        }
    }

    public IReadOnlyDictionary<string, object?> Trade(string action, string id)
    {
        lock (_sync)
        {
            if (action == "delegate")
            {
                if (_state.AssignedStaff.Count == 0) return BuildActionResult(false, _shopContent.UiText("shop.staff.needed"));
                _state.Delegated = !_state.Delegated;
                return FinishMarket(_state.Delegated ? _shopContent.FormatText("shop.staff.delegate", ("percent", StaffThreshold())) : _shopContent.UiText("shop.staff.manual"));
            }
            var p = FindProduct(id, buying: action == "buy");
            if (p is null) return BuildActionResult(false, _shopContent.UiText("shop.market.invalid"));
            if (action == "buy")
            {
                if (p.Kind != "deck" && p.Remaining <= 0) return BuildActionResult(false, _shopContent.UiText("shop.market.sold_out"));
                if (_state.Coins < p.BuyPrice) return BuildActionResult(false, _shopContent.UiText("shop.market.insufficient"));
                _state.Coins -= p.BuyPrice;
                if (p.Kind == "card")
                {
                    _state.PurchasedOffers.Add(p.Cover);
                    AddInventoryItemInternal(p.Cover, p.Rarity, 1);
                }
                else
                {
                    if (p.Kind == "pack") _state.PackBoxStock[p.Id[5..]]--;
                    _state.SealedStock[p.Id] = p.Stock + 1;
                }
                return FinishMarket(_shopContent.FormatText("shop.market.buy", ("name", p.Name), ("cost", p.BuyPrice)));
            }
            if (p.Stock < 1) return BuildActionResult(false, _shopContent.UiText("shop.market.out"));
            if (action == "list")
            {
                int slot = Enumerable.Range(0, GetCurrentTier().ShelfCapacity)
                    .FirstOrDefault(i => _state.Shelves.All(s => s.SlotIndex != i), -1);
                if (slot < 0) return BuildActionResult(false, _shopContent.UiText("shop.market.full"));
                if (p.Kind == "card") return ListCardOnShelf(slot, p.Cover, p.Rarity, p.Market);
                _state.SealedStock[p.Id]--;
                _state.Shelves.Add(new PlayerCardShopShelfSlot
                {
                    SlotIndex = slot, ProductId = p.Id, AskPrice = Math.Max(p.Market, MinimumAsk), MarketPriceAtList = p.Market
                });
                return FinishMarket(_shopContent.FormatText("shop.market.list", ("name", p.Name), ("slot", slot + 1)));
            }
            if (action == "open" && p.Kind == "pack") return OpenPack(id[5..], 1, true);
            if (action == "open" && p.Kind == "deck")
            {
                var deck = _tradeDecks.Single(d => "deck:" + d.Id == id);
                _state.SealedStock[p.Id]--;
                foreach (int code in DeckContents(deck)) AddInventoryItemInternal(code, CardShopRarity.N, 1);
                return FinishMarket(_shopContent.FormatText("shop.market.unpack", ("name", p.Name), ("count", p.Size)));
            }
            return BuildActionResult(false, _shopContent.UiText("shop.market.invalid_action"));
        }
    }

    internal (string Name, int Favor) ConsumeGift(string id)
    {
        lock (_sync)
        {
            var p = FindProduct(id, buying: false);
            if (p is not { Stock: > 0 }) return ("", 0);
            // 赠礼返回 0 表示未成交，先检查脚本结果再扣除唯一库存。
            int favor = RuleInt("calc_trade_gift", 0, 0, 60, p.Kind, p.Market);
            if (favor == 0) return ("", 0);
            if (p.Kind == "card")
            {
                var item = _state.Inventory.First(i => i.CardCode == p.Cover && i.Rarity == p.Rarity);
                if (--item.Quantity == 0) _state.Inventory.Remove(item);
            }
            else _state.SealedStock[p.Id]--;
            SaveStateSafe();
            return (p.Name, favor);
        }
    }

    private Product? FindProduct(string id, bool buying)
    {
        var quotes = new CardQuotes(this);
        if (string.IsNullOrEmpty(id)) return null;
        if (id.StartsWith("card:", StringComparison.Ordinal))
            return (buying ? Offers(quotes) : LooseCards(quotes)).FirstOrDefault(p => p.Id == id);
        if (id.StartsWith("pack:", StringComparison.Ordinal) && _packs.FirstOrDefault(p => p.Id == id[5..]) is { } pack)
            return PackProduct(pack);
        if (id.StartsWith("deck:", StringComparison.Ordinal) && _tradeDecks.FirstOrDefault(d => d.Id == id[5..]) is { } deck)
            return DeckProduct(deck, quotes);
        return null;
    }

    private IReadOnlyDictionary<string, object?> FinishMarket(string message)
    {
        AppendLog(message);
        SaveStateSafe();
        return BuildActionResult(true, message);
    }
}
