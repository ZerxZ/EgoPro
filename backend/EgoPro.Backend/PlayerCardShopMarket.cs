using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
    private EraStarterDeckDef[] _tradeDecks = [];

    private void NormalizeMarket()
    {
        _state.Version = 4;
        _state.SealedStock ??= [];
        _state.Popularity ??= [];
        _state.PurchasedOffers ??= [];
        _state.AssignedStaff ??= [];
        _state.Shelves ??= [];
        if (_state.AssignedStaff.Count == 0) _state.Delegated = false;
        _isOpen = _state.Delegated && _state.ShopOpen;
        foreach (var slot in _state.Shelves) slot.ProductId ??= "";
    }

    private sealed record Product(string Id, string Kind, string Name, int BuyPrice, int Market, int Stock,
        int Remaining, int Size, int Cover, CardShopRarity Rarity = CardShopRarity.N);

    private int Price(string kind, int basis, int heat)
    {
        int value = _rulesEngine.TryInvokeInt("calc_shop_quote", out int n, kind, basis, heat)
            ? n : (int)Math.Round(basis * (kind switch { "buyback" => 0.72, "deck" => 0.70, _ => 1.24 + heat * 0.025 }));
        return Math.Clamp(value, 1, 99999);
    }

    private static IEnumerable<int> DeckContents(EraStarterDeckDef d) =>
        d.MainCardCodes.Concat(d.ExtraCardCodes).Concat(d.SideCardCodes);

    private Product PackProduct(BoosterPackDefinition p)
    {
        string key = "pack:" + p.Id;
        int cost = Math.Max(1, ComputePackEffectiveCost(p));
        return new(key, "pack", p.Name, cost, Price("retail", cost, Heat(key)),
            _state.SealedStock.GetValueOrDefault(key), _state.PackBoxStock.GetValueOrDefault(p.Id), p.CardsPerPack, 0);
    }

    private Product DeckProduct(EraStarterDeckDef d)
    {
        string key = "deck:" + d.Id;
        int[] cards = DeckContents(d).ToArray();
        int cost = Price("deck", cards.Sum(code => ComputeMarketPrice(code, CardShopRarity.N)), 0);
        return new(key, "deck", d.Title, cost, Price("retail", cost, Heat(key)),
            _state.SealedStock.GetValueOrDefault(key), -1, cards.Length, d.MainCardCodes[0]);
    }

    private IEnumerable<Product> SealedCatalog() => _packs.Select(PackProduct).Concat(_tradeDecks.Select(DeckProduct));

    // 每天有固定的回收报价。读取快照不会消耗随机数，也不会重复生成可购买的单卡。
    private IEnumerable<Product> Offers()
    {
        for (int i = 0; i < Math.Min(8, _playablePool.Length); i++)
        {
            var card = _playablePool[(int)(((uint)_state.MarketDaySeed * 17L + i) % _playablePool.Length)];
            var rarity = i % 4 == 3 ? CardShopRarity.R : CardShopRarity.N;
            int market = ComputeMarketPrice(card.Id, rarity);
            yield return new($"card:{card.Id}:{rarity}", "card", card.Name, Price("buyback", market, 0),
                market, 0, _state.PurchasedOffers.Contains(card.Id) ? 0 : 1, 1, card.Id, rarity);
        }
    }

    private IEnumerable<Product> LooseCards()
    {
        foreach (var item in _state.Inventory.Where(i => i.Quantity > 0))
            yield return new($"card:{item.CardCode}:{item.Rarity}", "card", ResolveCardName(item.CardCode), 0,
                ComputeMarketPrice(item.CardCode, item.Rarity), item.Quantity, 0, 1, item.CardCode, item.Rarity);
    }

    private string MerchandiseName(PlayerCardShopShelfSlot slot) => slot.ProductId switch
    {
        "" => ResolveCardName(slot.CardCode),
        var id when id.StartsWith("pack:") => _packs.FirstOrDefault(p => p.Id == id[5..])?.Name ?? id,
        var id => _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == id)?.Title ?? id
    };

    private int ShelfPrice(PlayerCardShopShelfSlot slot) => slot.ProductId switch
    {
        "" => ComputeMarketPrice(slot.CardCode, slot.Rarity),
        var id when id.StartsWith("pack:") && _packs.FirstOrDefault(p => p.Id == id[5..]) is { } p => PackProduct(p).Market,
        var id when _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == id) is { } d => DeckProduct(d).Market,
        _ => slot.MarketPriceAtList
    };

    private static string ShelfBadge(PlayerCardShopShelfSlot slot) => slot.ProductId.Length == 0
        ? slot.Rarity.ToString() : slot.ProductId.StartsWith("pack:") ? "卡包" : "卡组";

    private void ReturnMerchandise(PlayerCardShopShelfSlot slot)
    {
        if (slot.ProductId.Length == 0) AddInventoryItemInternal(slot.CardCode, slot.Rarity, 1);
        else _state.SealedStock[slot.ProductId] = _state.SealedStock.GetValueOrDefault(slot.ProductId) + 1;
    }

    private int Heat(string key) => Math.Clamp(_state.Popularity.GetValueOrDefault(key), 0, 12);
    private void Boost(string key, int amount) => _state.Popularity[key] = Math.Min(12, Heat(key) + amount);

    private void RegisterSale(PlayerCardShopShelfSlot slot)
    {
        if (slot.ProductId.Length > 0) Boost(slot.ProductId, 2);
        if (slot.ProductId.StartsWith("deck:", StringComparison.Ordinal))
        {
            var deck = _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == slot.ProductId);
            if (deck is not null)
                foreach (int code in DeckContents(deck).Distinct()) Boost($"card:{code}", 1);
        }
        else if (slot.ProductId.Length == 0)
        {
            Boost($"card:{slot.CardCode}", 3);
            foreach (var d in _tradeDecks.Where(d => d.MainCardCodes.Contains(slot.CardCode)))
                Boost("deck:" + d.Id, 1);
        }
        else if (_tradeDecks.Length > 0)
        {
            // 卡包流通带来新玩家，轮换一套入门构筑。
            Boost("deck:" + _tradeDecks[(_state.TotalSalesCount % _tradeDecks.Length)].Id, 1);
        }
    }

    private EraStarterDeckDef? LeadingDeck() => _tradeDecks.Where(d => Heat("deck:" + d.Id) > 0)
        .OrderByDescending(d => Heat("deck:" + d.Id)).FirstOrDefault();

    private string PopularOpponentDeck(string fallback) =>
        LeadingDeck() is { } d && _rng.Next(100) < 20 + 4 * Heat("deck:" + d.Id) ? d.Id : fallback;

    public Dictionary<string, object?> GetMarketView()
    {
        lock (_sync)
        {
            var view = BuildSnapshotInternal();
            var sealedGoods = SealedCatalog().ToArray();
            Dictionary<string, object?> Row(Product p) => new()
            {
                ["id"] = p.Id, ["kind"] = p.Kind, ["name"] = p.Name, ["cost"] = p.BuyPrice, ["price"] = p.Market,
                ["stock"] = p.Stock, ["quota"] = p.Remaining, ["size"] = p.Size, ["code"] = p.Cover,
                ["rarity"] = p.Kind == "card" ? p.Rarity.ToString() : "",
                ["heat"] = Heat(p.Kind == "card" ? $"card:{p.Cover}" : p.Id)
            };
            view["minimum_offer_percent"] = StaffThreshold();
            view["supply"] = sealedGoods.Concat(Offers()).Select(Row).ToArray();
            view["stock"] = sealedGoods.Where(p => p.Stock > 0).Concat(LooseCards().OrderByDescending(i => i.Market)).Select(Row).ToArray();
            view["leader"] = LeadingDeck()?.Title ?? "";
            return view;
        }
    }

    private int StaffThreshold() => _rulesEngine.TryInvokeInt("shop_staff_minimum_percent", out int n)
        ? Math.Clamp(n, 1, 200) : 85;

    private bool SettleDelegatedSales(float elapsed)
    {
        if (!_state.Delegated || _state.AssignedStaff.Count == 0) return false;
        int threshold = StaffThreshold();
        bool changed = false;
        foreach (var customer in _customers.ToArray())
        {
            if (customer.MaxPatienceSeconds - customer.RemainingSeconds + elapsed < 3f) continue;
            var slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == customer.TargetSlotIndex);
            if (slot is null || customer.OfferPrice * 100 < ShelfPrice(slot) * threshold) continue;
            // 同一展柜可能有多位顾客，按正常成交路径统一撤销其余报价。
            _state.StaffSales++;
            ServeCustomer(customer.CustomerId, "accept");
            AppendLog($"店员代售「{MerchandiseName(slot)}」 +{customer.OfferPrice} DP");
            changed = true;
        }
        return changed;
    }

    public IReadOnlyDictionary<string, object?> Trade(string action, string id)
    {
        lock (_sync)
        {
            if (action == "delegate")
            {
                if (_state.AssignedStaff.Count == 0) return BuildActionResult(false, "请先安排一位店员。");
                _state.Delegated = !_state.Delegated;
                return FinishMarket(_state.Delegated ? $"店员开始代售，报价达到市价的 {StaffThreshold()}% 即可成交。" : "已恢复手动收银。");
            }
            var p = SealedCatalog().Concat(action == "buy" ? Offers() : LooseCards()).FirstOrDefault(x => x.Id == id);
            if (p is null) return BuildActionResult(false, "商品已失效，请重新选择。");
            if (action == "buy")
            {
                if (p.Remaining == 0) return BuildActionResult(false, "本批次已售罄。");
                if (_state.Coins < p.BuyPrice) return BuildActionResult(false, "可用 DP 不足。");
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
                return FinishMarket($"入库「{p.Name}」 −{p.BuyPrice} DP");
            }
            if (p.Stock < 1) return BuildActionResult(false, "库存不足。");
            if (action == "list")
            {
                int slot = Enumerable.Range(0, GetCurrentTier().ShelfCapacity)
                    .FirstOrDefault(i => _state.Shelves.All(s => s.SlotIndex != i), -1);
                if (slot < 0) return BuildActionResult(false, "展柜已满，请先下架商品或扩建。");
                if (p.Kind == "card") return ListCardOnShelf(slot, p.Cover, p.Rarity, p.Market);
                _state.SealedStock[p.Id]--;
                _state.Shelves.Add(new PlayerCardShopShelfSlot
                {
                    SlotIndex = slot, ProductId = p.Id, AskPrice = p.Market, MarketPriceAtList = p.Market
                });
                return FinishMarket($"「{p.Name}」已放入 {slot + 1} 号展柜。");
            }
            if (action == "open" && p.Kind == "pack") return OpenPack(id[5..], 1, true);
            if (action == "open" && p.Kind == "deck")
            {
                var deck = _tradeDecks.Single(d => "deck:" + d.Id == id);
                _state.SealedStock[p.Id]--;
                foreach (int code in DeckContents(deck)) AddInventoryItemInternal(code, CardShopRarity.N, 1);
                return FinishMarket($"拆解「{p.Name}」 · {p.Size} 张单卡已入库。");
            }
            return BuildActionResult(false, "无法执行此操作。");
        }
    }

    internal (string Name, int Favor) ConsumeGift(string id)
    {
        lock (_sync)
        {
            var p = SealedCatalog().Concat(LooseCards()).FirstOrDefault(x => x.Id == id);
            if (p is not { Stock: > 0 }) return ("", 0);
            if (p.Kind == "card")
            {
                var item = _state.Inventory.First(i => i.CardCode == p.Cover && i.Rarity == p.Rarity);
                if (--item.Quantity == 0) _state.Inventory.Remove(item);
            }
            else _state.SealedStock[p.Id]--;
            int favor = _rulesEngine.TryInvokeInt("calc_trade_gift", out int score, p.Kind, p.Market)
                ? Math.Clamp(score, 1, 60) : Math.Clamp(3 + p.Market / 40, 3, 35);
            SaveStateSafe();
            return (p.Name, favor);
        }
    }

    private IReadOnlyDictionary<string, object?> FinishMarket(string message)
    {
        AppendLog(message);
        SaveStateSafe();
        return BuildActionResult(true, message);
    }
}
