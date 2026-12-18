using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class RetailPresenter
{
    internal static Map Show(Prologue run, Duelist player)
    {
        var counter = run.Retail!;
        if (counter.Goods != null) return GoodsPresenter.Show(run, player);
        var products = new Items();
        var catalog = run.Pack.ShopDecks.ToDictionary(d => d.Id);
        foreach (var id in counter.Choices(player))
        {
            var recipe = catalog[id];
            var item = Presenter.DeckSummary(run, recipe);
            item["keywords"] = string.Join(" ", recipe.Main.Concat(recipe.Extra).Distinct()
                .Select(code => $"{code} {run.Cards[code].Name}"));
            if (counter.Personal)
            {
                var box = player.Boxes.FirstOrDefault(b => b.DeckId == id);
                item["quantity"] = box?.Sealed ?? 0;
                item["opened"] = box?.Opened ?? 0;
            }
            else
            {
                var row = player.Retail.For(id);
                item["quantity"] = row.Quantity;
                item["price"] = row.Price;
                item["sold"] = row.Sold;
            }
            products.Add(item);
        }

        var deck = catalog[counter.SelectedId];
        var view = counter.Personal ? Personal(run, player, counter) : Shop(player, counter);
        view["products"] = products;
        view["till"] = ShopJournalPresenter.Summary(player);
        view["can_build"] = counter.CanBuild;
        view["personal_available"] = true;
        view["personal"] = counter.Personal;
        view["shop_available"] = run.Pack.Retail.Length > 0;
        view["id"] = deck.Id;
        view["name"] = deck.Name;
        view["day"] = player.Day;
        view["dp"] = player.Dp;
        view["main"] = Contents(deck.Main);
        view["extra"] = Contents(deck.Extra);
        return view;

        Items Contents(int[] cards)
        {
            var items = new Items();
            foreach (var (code, count) in cards.CountBy(code => code))
                items.Add(new Map { ["card"] = CardPreview.Show(run, code), ["count"] = count });
            return items;
        }
    }

    private static Map Personal(Prologue run, Duelist player, RetailCounter counter)
    {
        var product = run.Pack.Retail.FirstOrDefault(p => p.DeckId == counter.SelectedId);
        var box = player.Boxes.FirstOrDefault(b => b.DeckId == counter.SelectedId);
        var line = player.Retail.For(counter.SelectedId);
        var stored = player.Warehouse.Box(counter.SelectedId);
        var view = new Map
        {
            ["quantity"] = box?.Sealed ?? 0, ["opened"] = box?.Opened ?? 0,
            ["available"] = product != null, ["standard"] = product?.Standard ?? 0,
            ["can_order"] = product != null && player.Dp >= product.Standard &&
                (long)(box?.Sealed ?? 0) + line.Consigned + (stored?.Personal ?? 0) < int.MaxValue,
            ["can_consign"] = product != null && box?.Sealed > 0 && line.Quantity < int.MaxValue,
            ["can_return"] = product == null && line.Consigned > 0,
            ["consign_price"] = line.Price > 0 ? line.Price :
                line.Batch?.Standard ?? stored?.Batch.Standard ?? product?.Standard ?? 0,
            ["can_open"] = box is { Sealed: > 0, Opened: < int.MaxValue }
        };
        if (counter.BoxPending is { } pending) view["quote"] = ShowQuote(pending);
        if (counter.BoxCompleted is { } done) view["done"] = ShowQuote(done);
        return view;
    }

    private static Map Shop(Duelist player, RetailCounter counter)
    {
        var stock = player.Retail;
        var chosen = counter.Offer(player);
        var line = stock.For(chosen.DeckId);
        int cost = line.Consigned > 0 ? chosen.Standard : chosen.Cost;
        var view = new Map
        {
            ["revenue"] = stock.Revenue, ["profit"] = stock.Profit,
            ["quantity"] = line.Quantity, ["price"] = line.Price, ["sold"] = line.Sold,
            ["cost"] = chosen.Cost, ["standard"] = chosen.Standard, ["premium"] = chosen.Premium,
            ["consigned"] = line.Consigned, ["standard_margin"] = chosen.Standard - cost, ["premium_margin"] = chosen.Premium - cost,
            ["budget"] = counter.Budget(player), ["status"] = counter.SaleStatus(player),
            ["can_order"] = player.Dp >= chosen.Cost && line.Quantity < int.MaxValue
        };
        if (counter.Pending is { } pending) view["quote"] = ShowQuote(pending);
        if (counter.Completed is { } done) view["done"] = ShowQuote(done);
        return view;
    }

    private static Map ShowQuote(BoxQuote quote) => new()
    {
        ["opening"] = quote.Opening, ["price"] = quote.Price,
        ["before"] = quote.Before, ["after"] = quote.After, ["cards"] = quote.Cards,
        ["quantity"] = quote.Quantity, ["remaining"] = quote.Remaining
    };

    private static Map ShowQuote(RetailQuote quote) => new()
    {
        ["sale"] = quote.Action == RetailAction.Sell, ["price"] = quote.Price,
        ["before"] = quote.Before, ["after"] = quote.After, ["margin"] = quote.Margin,
        ["quantity"] = quote.Quantity, ["remaining"] = quote.Remaining
    };
}
