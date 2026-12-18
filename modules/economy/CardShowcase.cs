using EgoPro.Domain;

namespace EgoPro.Economy;

public readonly record struct DisplayLine(int Code, int Count);

public sealed record DisplayOffer(int Low, int Market, int Premium, int Budget, bool Served)
{
    public int Price(DisplayTier tier) => tier switch
    {
        DisplayTier.Low => Low,
        DisplayTier.Market => Market,
        DisplayTier.Premium => Premium,
        _ => throw new CampaignException("error.intent")
    };
}

/// <summary>店主把空闲散卡转入展示柜，顾客按当天预算购买。与供应商回购分开记账。</summary>
public sealed class CardShowcase(SingleMarket singles)
{
    // 展柜可能陈列同号的数百张卡。批量浏览时只算一次各卡号的当日预算。
    public static IReadOnlyDictionary<int, DisplayOffer> ListedOffers(Duelist player)
    {
        var served = player.Showcase.Sales.Where(s => s.LastSaleDay == player.Day).Select(s => s.Code).ToHashSet();
        var offers = new Dictionary<int, DisplayOffer>();
        foreach (var card in player.Showcase.Slots)
            if (!offers.ContainsKey(card.Code))
                offers.Add(card.Code, Today(card.Market, card.Code, player.Day, served.Contains(card.Code)));
        return offers;
    }

    public DisplayOffer Offer(Duelist player, int code)
    {
        int market = player.Showcase.Slots.FirstOrDefault(s => s.Code == code)?.Market ?? singles.MarketPrice(code);
        bool served = player.Showcase.Sales.Any(s => s.Code == code && s.LastSaleDay == player.Day);
        return Today(market, code, player.Day, served);
    }

    internal static DisplayOffer Today(int market, int code, int day, bool served)
    {
        // 整数 DP 舍入后仍保留三个价位。读档、撤柜、换格和改价都不能刷新当日预算。
        int low = (int)Math.Min(market - 1L, (market * 90L + 50) / 100);
        int premium = (int)Math.Min(int.MaxValue, Math.Max(market + 1L, (market * 115L + 50) / 100));
        int budget = ((day ^ code) & 1) == 0 ? market : premium;
        return new DisplayOffer(low, market, premium, budget, served);
    }

    public Duelist List(Duelist player, int slot, int code, DisplayTier tier)
    {
        var cabinet = player.Showcase;
        if (slot is < 1 or > Showcase.Capacity || cabinet.Slots.Any(s => s.Slot == slot))
            throw new CampaignException("error.intent");
        _ = singles.MarketPrice(code); // 停售品只允许处理已经陈列的副本。
        if (singles.Availability(player, code).Available < 1) throw new CampaignException("error.story_missing");
        var offer = Offer(player, code);
        var added = new DisplaySlot(slot, code, tier, offer.Market, offer.Price(tier));
        return player with { Showcase = cabinet with { Slots = cabinet.Slots.Add(added) } };
    }

    /// <summary>按勾选顺序填入最靠前的空位。同一卡号一行，全单通过后才生成新的展柜。</summary>
    public (Duelist Updated, int FirstSlot) ListBatch(Duelist player, IReadOnlyList<DisplayLine> lines)
    {
        if (lines is not { Count: > 0 }) throw new CampaignException("error.intent");
        var cabinet = player.Showcase;
        int remaining = Showcase.Capacity - cabinet.Slots.Length;
        if (lines.Count > remaining) throw new CampaignException("error.limit");

        var stock = singles.Availability(player);
        var offers = ListedOffers(player);
        var occupied = cabinet.Slots.Select(s => s.Slot).ToHashSet();
        var seen = new HashSet<int>();
        var added = new List<DisplaySlot>();
        int next = 1;
        foreach (var (code, count) in lines)
        {
            if (count < 1 || !seen.Add(code)) throw new CampaignException("error.intent");
            if (count > remaining) throw new CampaignException("error.limit");
            int current = singles.MarketPrice(code); // 停售后不可补货，仍可处理原有陈列。
            if (stock[code].Available < count) throw new CampaignException("error.story_missing");
            int market = offers.TryGetValue(code, out var frozen) ? frozen.Market : current;
            remaining -= count;
            for (int i = 0; i < count; i++)
            {
                while (occupied.Contains(next)) next++;
                added.Add(new DisplaySlot(next++, code, DisplayTier.Market, market, market));
            }
        }
        var updated = cabinet with { Slots = cabinet.Slots.AddRange(added) };
        return (player with { Showcase = updated }, added[0].Slot);
    }

    public Duelist ChangePrice(Duelist player, int slot, DisplayTier tier)
    {
        var cabinet = player.Showcase;
        var card = Find(cabinet, slot);
        if (card.Tier == tier) return player;
        var updated = card with { Tier = tier, Price = Offer(player, card.Code).Price(tier) };
        return player with { Showcase = cabinet with { Slots = cabinet.Slots.Replace(card, updated) } };
    }

    public Duelist Unlist(Duelist player, int slot)
    {
        var cabinet = player.Showcase;
        return player with { Showcase = cabinet with { Slots = cabinet.Slots.Remove(Find(cabinet, slot)) } };
    }

    public Duelist Sell(Duelist player, int slot)
    {
        var card = Find(player.Showcase, slot);
        if (card.Price > Offer(player, card.Code).Budget) throw new CampaignException("error.intent");
        return Checkout(player, card, "");
    }

    // 手动客单与居民挑选的实物共用库存、同号日限和收款路径。
    internal static Duelist Checkout(Duelist player, DisplaySlot card, string buyer, bool manual = false)
    {
        var cabinet = player.Showcase;
        var previous = cabinet.Sales.FirstOrDefault(s => s.Code == card.Code);
        if (previous?.LastSaleDay == player.Day || !cabinet.Slots.Contains(card))
            throw new CampaignException("error.intent");
        if (cabinet.Sold == long.MaxValue || cabinet.Revenue > long.MaxValue - card.Price)
            throw new CampaignException("error.limit");
        if (buyer.Length > 0) player = ResidentWallet.Transfer(player, buyer, -card.Price);
        var sale = new DisplaySale(card.Code, (previous?.Count ?? 0) + 1,
            (previous?.Revenue ?? 0) + card.Price, player.Day);
        var sales = previous == null ? cabinet.Sales.Add(sale) : cabinet.Sales.Replace(previous, sale);
        return player with
        {
            Dp = new Balance(player.Dp, card.Price).Settle(),
            Journal = ShopLedger.Receive(player, buyer, card, manual || buyer.Length == 0),
            Showcase = new Showcase(cabinet.Slots.Remove(card), sales, cabinet.Sold + 1, cabinet.Revenue + card.Price)
        };
    }

    private static DisplaySlot Find(Showcase cabinet, int slot) =>
        cabinet.Slots.FirstOrDefault(s => s.Slot == slot) ?? throw new CampaignException("error.intent");

    public bool Valid(Duelist player)
    {
        var cabinet = player.Showcase;
        if (cabinet == null || cabinet.Slots.IsDefault || cabinet.Sales.IsDefault ||
            cabinet.Slots.Length > Showcase.Capacity || cabinet.Sold < 0 || cabinet.Revenue < 0) return false;
        var slots = new HashSet<int>();
        var markets = new Dictionary<int, int>();
        foreach (var card in cabinet.Slots)
        {
            if (card == null || card.Slot is < 1 or > Showcase.Capacity || !slots.Add(card.Slot) ||
                !singles.IsOriginal(card.Code) || card.Market < 2 || !Enum.IsDefined(card.Tier) ||
                Today(card.Market, card.Code, player.Day, false).Price(card.Tier) != card.Price ||
                markets.GetValueOrDefault(card.Code, card.Market) != card.Market) return false;
            markets[card.Code] = card.Market;
        }

        var codes = new HashSet<int>();
        long count = cabinet.Sold, revenue = cabinet.Revenue;
        foreach (var sale in cabinet.Sales)
        {
            if (sale == null || !singles.IsOriginal(sale.Code) || !codes.Add(sale.Code) ||
                sale.Count < 1 || sale.Count > sale.LastSaleDay || sale.LastSaleDay > player.Day ||
                sale.Revenue < sale.Count || sale.Revenue > (long)sale.Count * int.MaxValue) return false;
            count -= sale.Count;
            revenue -= sale.Revenue;
            if (count < 0 || revenue < 0) return false;
        }
        return count == 0 && revenue == 0;
    }
}
