using System.Collections.Immutable;
using System.Globalization;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record SingleOffer(SingleAction Action, int Code, string Rarity, string Key, int UnitPrice,
    int Owned, int Reserved, int Available, int Limit, int Day = 0, int Remaining = 0, int Market = 0);

/// <summary>柜台按成交单识别回购。离开确认页即撤销报价，卖卡同时保护已保存与正在补卡的两份构筑。</summary>
public sealed class SingleCounter
{
    private readonly Campaign _campaign;
    private readonly Dictionary<int, SinglePrice> _prices;
    private readonly Dictionary<int, int> _planned = [];
    public int Target { get; }
    public bool FromVisitor { get; internal init; }
    public bool OpenInquiry { get; internal init; }
    public string SelectedInquiry { get; internal set; } = "";
    public SingleQuote? Pending { get; private set; }
    public SingleQuote? Completed { get; private set; }
    public DisplayCounter Display { get; }
    public ImmutableArray<InquiryView> Inquiries => _campaign.Inquiries(SpareFor);
    public ImmutableArray<InquiryView> Arrivals => [.. Inquiries.Where(v => v.Arrived)];
    public InquiryView? Inquiry
    {
        get
        {
            var all = Inquiries;
            if (SelectedInquiry.Length > 0 && all.FirstOrDefault(v => v.Item.Buyer == SelectedInquiry) is { } chosen)
                return chosen;
            return all.FirstOrDefault();
        }
    }
    public bool HasPending => Pending != null || Display.Pending != null;

    internal SingleCounter(Campaign campaign, StoryPack pack, string target)
    {
        _campaign = campaign;
        Display = new DisplayCounter(campaign);
        _prices = pack.SinglePrices.ToDictionary(item => item.Code);
        if (target != "")
        {
            if (!int.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out int code) ||
                !_prices.ContainsKey(code)) throw new CampaignException("error.intent");
            Target = code;
        }
    }

    internal static Dictionary<int, int> PlannedLoose(Deck starter, DeckDraft draft)
    {
        var planned = new Dictionary<int, int>();
        var initial = starter.Main.Concat(starter.Extra).CountBy(c => c).ToDictionary();
        foreach (var (code, count) in draft.Main.Concat(draft.Extra).Concat(draft.Side).CountBy(c => c))
            planned[code] = Math.Max(0, count - initial.GetValueOrDefault(code));
        return planned;
    }

    public void ProtectDraft(Deck starter, DeckDraft draft)
    {
        if (draft.Source.Id != StoryStock.DeckId(_campaign.Current!.Id)) throw new CampaignException("error.stale");
        _planned.Clear();
        foreach (var (code, count) in PlannedLoose(starter, draft)) _planned[code] = count;
    }

    public IEnumerable<SingleOffer> Offers()
    {
        var stock = _campaign.SingleAvailability();
        var player = _campaign.Current!;
        var offers = CardShowcase.ListedOffers(player);
        foreach (var item in _prices.Values)
        {
            var slots = stock[item.Code];
            int reserved = Reserved(item.Code, slots);
            int spare = slots.Owned - reserved;
            string key = item.Code.ToString(CultureInfo.InvariantCulture);
            int buy = Math.Min(player.Dp / item.Buy, SingleQuote.MaxCount);
            yield return new(SingleAction.Buy, item.Code, item.Rarity, key, item.Buy, slots.Owned,
                reserved, spare, buy);
            if (slots.Owned == 0) continue;
            int sell = Math.Min(spare, (int.MaxValue - player.Dp) / item.Sell);
            int market = offers.TryGetValue(item.Code, out var listed) ? listed.Market : item.Buy;
            yield return new(SingleAction.Sell, item.Code, item.Rarity, key, item.Sell, slots.Owned,
                reserved, spare, Math.Min(sell, SingleQuote.MaxCount), Market: market);
        }
        foreach (var sale in player.Buybacks.Reverse())
        {
            var slots = stock[sale.Code];
            int reserved = Reserved(sale.Code, slots);
            yield return new(SingleAction.Buyback, sale.Code, _prices.GetValueOrDefault(sale.Code)?.Rarity ?? "",
                sale.Ticket, sale.UnitPrice, slots.Owned, reserved, slots.Owned - reserved,
                Math.Min(sale.Count, player.Dp / sale.UnitPrice), sale.Day, sale.Count);
        }
    }

    private int Reserved(int code, SingleAvailability stock) =>
        Math.Min(stock.Owned, Math.Max(stock.Reserved, _planned.GetValueOrDefault(code)));

    private int SpareFor(int code)
    {
        var stock = _campaign.SingleAvailability(code);
        return stock.Owned - Reserved(code, stock);
    }

    private void RequireSpare(int code, int count)
    {
        var stock = _campaign.SingleAvailability(code);
        if (count > stock.Owned - Reserved(code, stock)) throw new CampaignException("error.story_missing");
    }

    internal Page Act(string verb, string value)
    {
        if (Display.Pending != null)
        {
            Display.Resolve(verb);
            return Page.Singles;
        }
        if (Pending is { } quote)
        {
            if (verb == "single_confirm")
            {
                if (quote.Action == SingleAction.Sell) RequireSpare(quote.Code, quote.Count);
                _campaign.ConfirmSingle(quote);
                Completed = quote;
            }
            else if (verb is "back" or "single_cancel") _campaign.CancelSingle();
            else throw new CampaignException("error.intent");
            Pending = null;
            return Page.Singles;
        }
        if (verb == "back") return FromVisitor ? Page.City : Target == 0 ? Page.Booster : Page.Challenge;
        int first = verb == "single_list_batch" ? ListBatch(value) : Apply(verb, value);
        Completed = null;
        Display.SetResult(first);
        return Page.Singles;
    }

    private int ListBatch(string value)
    {
        // 每行至多十位卡号、冒号、三位数量和逗号，先限制输入长度再拆分。
        if (value.Length > Showcase.Capacity * 15) throw new CampaignException("error.limit");
        var lines = new List<DisplayLine>();
        var stock = _planned.Count == 0 ? null : _campaign.SingleAvailability();
        foreach (var row in value.Split(','))
        {
            int separator = row.IndexOf(':');
            if (separator <= 0 ||
                !int.TryParse(row.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out int code) ||
                !int.TryParse(row.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
                !_prices.ContainsKey(code) || count < 1)
                throw new CampaignException("error.intent");
            if (stock != null && count > stock[code].Owned - Reserved(code, stock[code]))
                throw new CampaignException("error.story_missing");
            lines.Add(new DisplayLine(code, count));
        }
        return _campaign.ListSingles(lines);
    }

    private int Apply(string verb, string value)
    {
        int separator = value.IndexOf(':');
        if (separator <= 0 || !int.TryParse(value.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out int count))
            throw new CampaignException("error.intent");
        string key = value[(separator + 1)..];
        if (verb == "single_inquiry")
        {
            _campaign.RememberInquiry(key, count, SpareFor);
            SelectedInquiry = key;
        }
        else if (verb == "single_inquiry_abandon")
        {
            if (count != 0) throw new CampaignException("error.intent");
            _campaign.ForgetInquiry(key);
            if (SelectedInquiry == key) SelectedInquiry = "";
        }
        else if (verb == "single_list")
        {
            if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int listed) ||
                !_prices.ContainsKey(listed) || count is < 1 or > Showcase.Capacity)
                throw new CampaignException("error.intent");
            RequireSpare(listed, 1);
            _campaign.ListSingle(count, listed, DisplayTier.Market);
            return count;
        }
        else if (verb == "single_checkout")
        {
            Display.Act(verb, count, key);
        }
        else if (verb is "single_low" or "single_market" or "single_premium" or "single_unlist")
        {
            if (key.Length != 0) throw new CampaignException("error.intent");
            Display.Act(verb, count);
        }
        else Pending = Quote(verb, count, key);
        return 0;
    }

    private SingleQuote Quote(string verb, int count, string key)
    {
        SingleAction action = verb switch
        {
            "single_buy" => SingleAction.Buy,
            "single_sell" => SingleAction.Sell,
            "single_buyback" => SingleAction.Buyback,
            _ => throw new CampaignException("error.intent")
        };
        int code;
        if (action == SingleAction.Buyback)
            code = _campaign.Current!.Buybacks.FirstOrDefault(b => b.Ticket == key)?.Code ?? throw new CampaignException("error.stale");
        else if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out code))
            throw new CampaignException("error.intent");
        if (action == SingleAction.Sell) RequireSpare(code, count);
        return _campaign.QuoteSingle(action, code, count, action == SingleAction.Buyback ? key : "");
    }
}
