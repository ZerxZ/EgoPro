using EgoPro.Domain;

namespace EgoPro.Economy;

public enum SingleAction { Buy, Sell, Buyback }

public sealed record SingleQuote(Guid Owner, SingleAction Action, int Code, int Count, int UnitPrice,
    int Before, int After, string Ticket)
{
    public const int MaxCount = 999;
    public int Total => checked(Count * UnitPrice);
}

public sealed record SingleAvailability(int Owned, int Reserved)
{
    public int Available => Owned - Reserved;
}

/// <summary>个人散卡柜台。按卡号核对实际持有与已保存构筑，不改动开包、拆盒和店铺原始账目。</summary>
public sealed class SingleMarket
{
    private readonly Dictionary<int, SinglePrice> _prices = [];
    private readonly IReadOnlySet<int> _originals;
    private readonly Dictionary<string, Dictionary<int, int>> _initial;

    public SingleMarket(StoryPack pack)
    {
        _originals = pack.BaseCardCodes ?? throw new CampaignException("error.pack");
        _initial = pack.Decks.ToDictionary(d => d.Id, d => d.Main.Concat(d.Extra).CountBy(c => c).ToDictionary());
        foreach (var price in pack.SinglePrices ?? throw new CampaignException("error.pack"))
            if (price == null || price.Code <= 0 || !_originals.Contains(price.Code) ||
                price.Sell is < 1 or > 4 || price.Buy <= price.Sell || !_prices.TryAdd(price.Code, price))
                throw new CampaignException("error.pack");
    }

    public IReadOnlyDictionary<int, SingleAvailability> Availability(Duelist player)
    {
        var loose = player.LooseCards();
        var assigned = Assigned(player);
        var result = new Dictionary<int, SingleAvailability>(_prices.Count);
        foreach (int code in _prices.Keys.Concat(loose.Keys).Concat(player.Buybacks.Select(b => b.Code)))
            if (!result.ContainsKey(code)) result.Add(code, Available(player, code, loose, assigned));
        return result;
    }

    public SingleAvailability Availability(Duelist player, int code)
    {
        if (!_originals.Contains(code)) throw new CampaignException("error.intent");
        return Available(player, code, player.LooseCards(), Assigned(player));
    }

    private static Dictionary<int, int> Assigned(Duelist player) =>
        player.StoryDeck is { } saved
            ? saved.Main.Concat(saved.Extra).Concat(saved.Side).CountBy(c => c).ToDictionary()
            : [];

    private SingleAvailability Available(Duelist player, int code, Dictionary<int, int> loose, Dictionary<int, int> assigned)
    {
        int reserved = Math.Max(0, assigned.GetValueOrDefault(code) - _initial[player.DeckId].GetValueOrDefault(code));
        return new SingleAvailability(loose.GetValueOrDefault(code), reserved);
    }

    public SingleQuote Quote(Duelist player, SingleAction action, int code, int count, string ticket)
    {
        if (count is < 1 or > SingleQuote.MaxCount || !Enum.IsDefined(action))
            throw new CampaignException("error.intent");
        int unit;
        if (action == SingleAction.Buyback)
        {
            var sale = player.Buybacks.FirstOrDefault(b => b.Ticket == ticket);
            if (sale == null || sale.Code != code || count > sale.Count) throw new CampaignException("error.intent");
            unit = sale.UnitPrice;
        }
        else
        {
            if (ticket != "" || !_prices.TryGetValue(code, out var price)) throw new CampaignException("error.intent");
            unit = action == SingleAction.Buy ? price.Buy : price.Sell;
        }

        var stock = Availability(player, code);
        var account = player.SingleAccounts.FirstOrDefault(a => a.Code == code);
        if (action == SingleAction.Sell && stock.Available < count) throw new CampaignException("error.story_missing");
        if (unit > int.MaxValue / count ||
            action == SingleAction.Sell && account?.Sold > int.MaxValue - count ||
            action == SingleAction.Buy && account?.Bought > int.MaxValue - count ||
            action != SingleAction.Sell && stock.Owned > int.MaxValue - count)
            throw new CampaignException("error.limit");
        int after = new Balance(player.Dp, (action == SingleAction.Sell ? unit : -unit) * count).Settle();
        return new SingleQuote(player.Id, action, code, count, unit, player.Dp, after, ticket);
    }

    public Duelist Confirm(Duelist player, SingleQuote quote)
    {
        if (quote.Owner != player.Id || Quote(player, quote.Action, quote.Code, quote.Count, quote.Ticket) != quote)
            throw new CampaignException("error.stale");
        var updated = SingleLedger.Record(player, quote);
        _ = updated.LooseCards();
        return updated;
    }

    public bool Valid(Duelist player) => SingleLedger.Valid(player, _originals);

    internal bool IsOriginal(int code) => _originals.Contains(code);

    internal int MarketPrice(int code) => _prices.TryGetValue(code, out var price)
        ? price.Buy : throw new CampaignException("error.intent");
}
