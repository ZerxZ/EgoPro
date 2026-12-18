using System.Security.Cryptography;
using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record BuiltDeckOffer(string Id, StoryDeck Recipe, int Cover, int Available, int Quantity,
    int Standard, int Premium, int Price, int Budget, int Sold, long Revenue, bool Served, bool Current, int Missing)
{
    /// <summary>再装一副所缺的散卡，不包括已经保留给决斗者的牌。</summary>
    public IReadOnlyDictionary<int, int> MissingByCode { get; init; } = new Dictionary<int, int>();
}

/// <summary>用额外持有的本体散卡装盒。商品和日限按三区内容识别，玩家后续改组不会改动货品。</summary>
public sealed class BuiltDeckRetail
{
    private readonly SingleMarket _market;
    private readonly Dictionary<int, int> _weights;
    private readonly Dictionary<string, Deck> _starters;
    private readonly int _floor;

    public BuiltDeckRetail(StoryPack pack)
    {
        _market = new SingleMarket(pack);
        _starters = pack.Decks.ToDictionary(d => d.Id, StringComparer.Ordinal);
        _floor = pack.Retail.Select(p => p.Standard).Append(400).Max();
        _weights = pack.SinglePrices.ToDictionary(p => p.Code, p => p.Rarity switch
        {
            "N" => 0, "R" => 2, "SR" => 5, "UR" => 9, _ => -1
        });
    }

    private static IEnumerable<int> Cards(StoryDeck recipe) =>
        recipe.Main.Concat(recipe.Extra).Concat(recipe.Side);

    private static string Key(StoryDeck recipe)
    {
        // 每区先写长度，再按卡号排序。保留重复张数，忽略手工拖动顺序和封面。
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        foreach (var zone in new[] { recipe.Main, recipe.Extra, recipe.Side })
        {
            writer.Write(zone.Length);
            foreach (int code in zone.Sort()) writer.Write(code);
        }
        return "built_" + Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()).AsSpan(0, 16));
    }

    private bool Sellable(StoryDeck deck) =>
        !deck.Main.IsDefault && !deck.Extra.IsDefault && !deck.Side.IsDefault && !deck.Pickups.IsDefault &&
        !deck.External.IsDefault && deck.External.IsEmpty && Deck.ValidDuelSize(deck.Main, deck.Extra) &&
        deck.Side.Length <= 15 && deck.Pickups.Length <= 3 && deck.Pickups.Distinct().Count() == deck.Pickups.Length &&
        deck.Pickups.All(c => deck.Main.Contains(c) || deck.Extra.Contains(c)) &&
        !deck.Main.Intersect(deck.Extra).Any() &&
        Cards(deck).CountBy(c => c).All(pair => pair.Value <= 3 && _market.IsOriginal(pair.Key));

    // 40 张基础工费加稀有度与额外张数，至少覆盖在售预组的最高常规价。0 表示不能打包。
    private int Standard(StoryDeck deck)
    {
        if (!Sellable(deck)) return 0;
        int value = 400 + (deck.Main.Length + deck.Extra.Length + deck.Side.Length - 40) * 3;
        foreach (int code in Cards(deck))
        {
            int weight = _weights.GetValueOrDefault(code, -1);
            if (weight < 0) return 0;
            value += weight;
        }
        int standard = Math.Max(_floor, Math.Min(650, (value + 4) / 5 * 5));
        return Premium(standard) > standard ? standard : 0;
    }

    private static int Premium(int standard) => (int)Math.Min(int.MaxValue, (standard * 115L + 50) / 100);

    private static int Budget(BuiltDeckListing line, int day) =>
        DeckRetail.Budget(new RetailProduct(line.Id, 0, line.Standard, line.Premium), day);

    public IEnumerable<BuiltDeckOffer> Offers(Duelist player)
    {
        if (player.StoryDeck == null && player.BuiltDecks.IsEmpty) yield break;
        var loose = _market.Availability(player);
        string? currentId = null;
        if (player.StoryDeck is { } saved)
        {
            currentId = Key(saved);
            var line = player.BuiltDecks.FirstOrDefault(l => l.Id == currentId);
            if (line == null)
            {
                int cover = saved.Pickups.FirstOrDefault();
                if (cover == 0)
                {
                    int starter = _starters[player.DeckId].Cover;
                    cover = saved.Main.Contains(starter) || saved.Extra.Contains(starter) ? starter : saved.Main[0];
                }
                int price = Standard(saved);
                line = new BuiltDeckListing(currentId, saved, cover, 0, price, Premium(price), 0, 0, 0, 0);
            }
            yield return Offer(line, true);
        }
        foreach (var line in player.BuiltDecks)
            if (line.Id != currentId) yield return Offer(line, false);

        BuiltDeckOffer Offer(BuiltDeckListing line, bool current)
        {
            var missing = new Dictionary<int, int>();
            int available = 0;
            if (current && line.Standard > 0 && Cards(line.Recipe).All(c => _weights.GetValueOrDefault(c, -1) >= 0))
            {
                available = int.MaxValue - line.Quantity;
                foreach (var (code, copies) in Cards(line.Recipe).CountBy(c => c))
                {
                    int held = loose.GetValueOrDefault(code)?.Available ?? 0;
                    available = Math.Min(available, held / copies);
                    if (held < copies) missing[code] = copies - held;
                }
            }
            return new BuiltDeckOffer(line.Id, line.Recipe, line.Cover, available, line.Quantity, line.Standard,
                line.Premium, line.Price, Budget(line, player.Day), line.Sold, line.Revenue,
                line.LastSaleDay == player.Day, current, missing.Values.Sum()) { MissingByCode = missing };
        }
    }

    public Duelist Trade(Duelist player, string id, string action, int count = 1)
    {
        if (count is < 1 or > 999 || action != "list" && count != 1)
            throw new CampaignException("error.intent");
        var lines = player.BuiltDecks;
        var old = lines.FirstOrDefault(l => l.Id == id);
        BuiltDeckListing next;
        int received = 0;
        if (action == "list")
        {
            var offer = Offers(player).FirstOrDefault(o => o.Id == id);
            if (offer == null || !offer.Current || offer.Standard <= 0 || offer.Available == 0 && offer.Missing == 0)
                throw new CampaignException("error.intent");
            if (count > offer.Available) throw new CampaignException("error.story_missing");
            next = old == null
                ? new BuiltDeckListing(id, offer.Recipe, offer.Cover, count, offer.Standard, offer.Premium,
                    offer.Standard, 0, 0, 0)
                : old with { Quantity = old.Quantity + count, Price = old.Quantity == 0 ? old.Standard : old.Price };
        }
        else
        {
            if (old == null || old.Quantity == 0) throw new CampaignException("error.intent");
            if (action is "sell" or "auto")
            {
                if (old.LastSaleDay >= player.Day || action == "sell" && old.Price > Budget(old, player.Day))
                    throw new CampaignException("error.intent");
                received = old.Price;
                next = old with
                {
                    Quantity = old.Quantity - 1, Price = old.Quantity == 1 ? 0 : old.Price,
                    Sold = old.Sold + 1, Revenue = old.Revenue + received, LastSaleDay = player.Day
                };
            }
            else next = action switch
            {
                "standard" => old with { Price = old.Standard },
                "premium" => old with { Price = old.Premium },
                "unlist" => old with { Quantity = 0, Price = 0 },
                _ => throw new CampaignException("error.intent")
            };
        }
        var updated = old == null ? lines.Add(next) : next.Quantity == 0 && next.Sold == 0
            ? lines.Remove(old) : lines.Replace(old, next);
        return player with { BuiltDecks = updated, Dp = new Balance(player.Dp, received).Settle() };
    }

    public bool Valid(Duelist player)
    {
        if (player.BuiltDecks.IsDefault) return false;
        if (player.BuiltDecks.IsEmpty) return true;
        if (player.StoryDeck is { } saved &&
            (saved.Main.IsDefault || saved.Extra.IsDefault || saved.Side.IsDefault)) return false;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in player.BuiltDecks)
        {
            if (line?.Recipe is not { } recipe || !Sellable(recipe) || line.Id != Key(recipe) || !ids.Add(line.Id) ||
                !recipe.Main.Contains(line.Cover) && !recipe.Extra.Contains(line.Cover) ||
                recipe.Pickups.Length > 0 && recipe.Pickups[0] != line.Cover ||
                !ValidSales(line, player.Day)) return false;
        }
        try { return _market.Availability(player).Values.All(s => s.Available >= 0); }
        catch (CampaignException) { return false; }
    }

    private static bool ValidSales(BuiltDeckListing line, int day)
    {
        // 底价取首次装盒时的商品目录，日后预组降价、停售不影响历史自组。
        if (line.Standard < 400 ||
            line.Premium <= line.Standard || line.Premium != Premium(line.Standard) ||
            line.Quantity < 0 || line.Sold < 0 || line.LastSaleDay > day || line.Sold > line.LastSaleDay ||
            (line.Sold == 0) != (line.LastSaleDay == 0)) return false;
        if (line.Quantity == 0 ? line.Sold == 0 || line.Price != 0 :
            line.Price != line.Standard && line.Price != line.Premium) return false;
        // 每笔成交只能是本批次的两档价之一，调价和次日进店不会重算收入。
        long baseline = (long)line.Standard * line.Sold;
        return line.Revenue >= baseline && line.Revenue <= (long)line.Premium * line.Sold &&
            (line.Revenue - baseline) % (line.Premium - line.Standard) == 0;
    }
}
