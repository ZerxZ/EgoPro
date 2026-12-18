using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;

namespace EgoPro.Journey;

public sealed record RetailQuote(RetailAction Action, string DeckId, int Before, int After,
    int Quantity, int Remaining, int Price, int Margin);

/// <summary>货架切换只影响浏览。进货和收款需确认原单，背包与货架分账。</summary>
public sealed class RetailCounter
{
    private readonly Campaign _campaign;
    private readonly RetailProduct[] _products;
    private readonly DeckRetail _market;
    private readonly bool _fromDraft;
    public bool CanBuild { get; private set; } = true;
    public void ProtectDraft() => CanBuild = false;
    public Merchandise? Goods { get; private set; }
    public IEnumerable<PackOffer> Packs => _campaign.PackOffers();
    public IEnumerable<BuiltDeckOffer> Builds => _campaign.BuiltOffers();
    public string SelectedId { get; private set; }
    public RetailProduct Product => _products.First(p => p.DeckId == SelectedId);
    public bool Personal { get; private set; }
    public BoxQuote? BoxPending { get; private set; }
    public BoxQuote? BoxCompleted { get; private set; }
    public RetailQuote? Pending { get; private set; }
    public RetailQuote? Completed { get; private set; }

    internal RetailCounter(Campaign campaign, RetailProduct[] products, string personalId = "", bool fromDraft = false)
    {
        _campaign = campaign;
        _products = products;
        _market = new DeckRetail(products);
        _fromDraft = fromDraft;
        Personal = personalId != "" || products.Length == 0;
        var choices = Choices(campaign.Current!);
        SelectedId = personalId == "" ? choices.FirstOrDefault() ?? ""
            : choices.Contains(personalId) ? personalId : throw new CampaignException("error.intent");
        if (SelectedId == "") Goods = Merchandise.Pack;
    }

    public IEnumerable<string> Choices(Duelist player)
    {
        var listed = _products.Select(p => p.DeckId);
        return Personal ? listed.Union(player.Boxes.Select(b => b.DeckId)) : listed;
    }

    // 同一批盒装在架上或 B1 尚有余货时，进价与售价都按原批次预览。
    public RetailProduct Offer(Duelist player) => player.Retail.Offer(player.Warehouse.Box(SelectedId)?.Batch ?? Product);

    public int Budget(Duelist player) => DeckRetail.Budget(Offer(player), player.Day);

    public string SaleStatus(Duelist player)
    {
        var line = player.Retail.For(Product.DeckId);
        if (line.LastSaleDay == player.Day) return "fulfilled";
        if (line.Quantity == 0) return "empty";
        if (line.Price == 0) return "unlisted";
        if (line.Price > Budget(player)) return "over";
        return player.Dp > int.MaxValue - line.Price ? "limit" : "ready";
    }

    private RetailQuote Preview(RetailAction action)
    {
        var before = _campaign.Current ?? throw new CampaignException("error.no_profile");
        var id = Product.DeckId;
        var line = before.Retail.For(id);
        var product = Offer(before);
        var after = _market.Trade(before, id, action);
        bool selling = action == RetailAction.Sell;
        return new RetailQuote(action, id, before.Dp, after.Dp, line.Quantity, after.Retail.For(id).Quantity,
            selling ? line.Price : product.Cost, selling ? line.Price - (line.Consigned > 0 ? product.Standard : product.Cost) : 0);
    }

    internal Page Act(string action, string id)
    {
        if (BoxPending is { } box)
        {
            if (action == "confirm_trade")
            {
                _campaign.ConfirmBox(box);
                BoxCompleted = box;
            }
            else if (action != "back") throw new CampaignException("error.intent");
            BoxPending = null;
            return Page.Retail;
        }
        if (Pending is { } quote)
        {
            if (action == "confirm_trade")
            {
                if (quote != Preview(quote.Action)) throw new CampaignException("error.stale");
                _campaign.TradeDeck(quote.DeckId, quote.Action);
                Completed = quote;
            }
            else if (action != "back") throw new CampaignException("error.intent");
            Pending = null;
            return Page.Retail;
        }
        switch (action)
        {
            case "back": return _fromDraft ? Page.Challenge : Page.Booster;
            case "goods_pack": Goods = Merchandise.Pack; break;
            case "goods_built": Goods = Merchandise.Built; break;
            case "goods_trade" when Goods is { } kind:
                var input = id.Split(':', 3);
                if (input.Length != 3 || !int.TryParse(input[1], out int count))
                    throw new CampaignException("error.intent");
                if (!CanBuild && kind == Merchandise.Built && input[0] == "list")
                    throw new CampaignException("error.intent");
                _campaign.TradeGoods(kind, input[2], input[0], count);
                break;
            case "personal_boxes" when (!Personal || Goods != null) && SelectedId != "":
                Goods = null; Personal = true; break;
            case "shop_boxes" when (Personal || Goods != null) && _products.Length > 0:
                if (!_products.Any(p => p.DeckId == SelectedId)) SelectedId = _products[0].DeckId;
                Goods = null; Personal = false; break;
            case var _ when Goods != null: throw new CampaignException("error.intent");
            case "select_product":
                if (!Choices(_campaign.Current!).Contains(id)) throw new CampaignException("error.intent");
                SelectedId = id;
                break;
            case "consign_box" when Personal:
                _campaign.TradeDeck(SelectedId, RetailAction.Consign);
                Personal = false;
                break;
            case "return_boxes" when Personal && !_products.Any(p => p.DeckId == SelectedId):
                _campaign.TradeDeck(SelectedId, RetailAction.Unlist);
                break;
            case "buy_box" or "open_box" when Personal:
                BoxPending = _campaign.QuoteBox(SelectedId, action == "open_box");
                break;
            case var _ when Personal: throw new CampaignException("error.intent");
            case "restock": Pending = Preview(RetailAction.Restock); break;
            case "sell_box": Pending = Preview(RetailAction.Sell); break;
            case "list_standard": _campaign.TradeDeck(Product.DeckId, RetailAction.Standard); break;
            case "list_premium": _campaign.TradeDeck(Product.DeckId, RetailAction.Premium); break;
            case "unlist": _campaign.TradeDeck(Product.DeckId, RetailAction.Unlist); break;
            default: throw new CampaignException("error.intent");
        }
        Completed = null;
        BoxCompleted = null;
        return Page.Retail;
    }
}
