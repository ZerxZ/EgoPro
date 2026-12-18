using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>商店页与最近一次拆封的只读快照。历史张数取收据，卡文和持有量取本档当前状态。</summary>
internal static class BoosterPresenter
{
    public static Map Store(Prologue story, Duelist player)
    {
        var counter = story.Counter!;
        var product = counter.Product;
        var inventory = counter.Stock(player);
        var loose = player.LooseCards();
        var view = new Map
        {
            ["retail"] = story.Pack.Boosters.Length > 0 || story.Pack.Retail.Length > 0 || !player.Boxes.IsEmpty,
            ["singles"] = story.Pack.SinglePrices.Length > 0 || !player.Buybacks.IsEmpty || !player.Showcase.Slots.IsEmpty,
            ["id"] = product.Id,
            ["name"] = product.Name, ["cover"] = Presenter.CardArt(story.Cards, product.Cover),
            ["price"] = product.Price, ["size"] = product.Size, ["dp"] = player.Dp,
            ["opened"] = inventory.Opened, ["sealed_count"] = inventory.Sealed, ["stored"] = counter.Stored,
            ["stored_count"] = counter.StoredCount,
            ["can_buy"] = counter.Offer(player, false) != null, ["can_unseal"] = counter.Offer(player, true) != null,
            ["has_receipt"] = inventory.Last != null, ["total"] = loose.Values.Sum(q => (long)q)
        };
        if (counter.Quote is { } quote)
        {
            var options = new Items();
            foreach (var offer in counter.Offers)
                options.Add(new Map
                {
                    ["count"] = offer.Count, ["cards"] = offer.Count * product.Size,
                    ["price"] = offer.Price, ["before"] = offer.Before, ["after"] = offer.After,
                    ["sealed_count"] = offer.Sealed, ["remaining"] = offer.FromStock ? offer.Sealed - offer.Count : offer.Sealed
                });
            view["quote"] = new Map { ["stock"] = quote.FromStock, ["options"] = options };
            return view;
        }

        view["batch_size"] = BoosterShop.MaxBatch;
        view["batch_price"] = (long)product.Price * BoosterShop.MaxBatch;
        view["can_batch"] = counter.Offer(player, false, BoosterShop.MaxBatch) != null;
        view["products"] = ShopDirectory.Packs(story, player);
        view["cart"] = CartPresenter.Show(story, player);
        view["boxes"] = ShopDirectory.Boxes(story, player);
        if (story.TestFunds > 0 && player.Dp <= int.MaxValue - story.TestFunds)
        {
            view["grant"] = story.TestFunds;
            view["after_grant"] = player.Dp + story.TestFunds;
        }
        var collection = new Items();
        var ranks = player.Packs().SelectMany(p => p.Cards).GroupBy(c => c.Code)
            .ToDictionary(g => g.Key, g => g.First().Rarity);
        foreach (var (code, quantity) in loose)
        {
            if (!story.Cards.Contains(code)) continue;
            collection.Add(new Map
            {
                ["card"] = CardPreview.Show(story, code), ["owned"] = quantity,
                ["rarity"] = ranks.GetValueOrDefault(code) ?? story.Pack.Texts["booster.fixed"]
            });
        }
        view["collection"] = collection;
        view["available"] = story.Sources(player).Select(s => s.Code).Union(story.Pack.SinglePrices.Select(p => p.Code)).Union(loose.Keys).Count();
        var odds = new Items();
        var cards = new Items();
        foreach (var (rarity, regular, last, codes) in counter.Contents().Reverse())
        {
            odds.Add(new Map { ["rarity"] = rarity, ["regular"] = regular, ["last"] = last });
            foreach (var code in codes)
                cards.Add(new Map
                {
                    ["card"] = CardPreview.Show(story, code), ["rarity"] = rarity,
                    ["owned"] = loose.GetValueOrDefault(code)
                });
        }
        view["odds"] = odds;
        view["cards"] = cards;
        return view;
    }

    public static Map Receipt(Prologue story, Duelist player)
    {
        var counter = story.Counter!;
        var receipt = counter.Stock(player).Last!;
        var entries = new Items();
        var summary = new Items();
        var quantities = player.LooseCards();
        int size = receipt.Size > 0 ? receipt.Size : counter.Product.Size;
        int cover = receipt.Cover > 0 && story.Cards.Contains(receipt.Cover) ? receipt.Cover : counter.Product.Cover;
        for (int i = 0; i < receipt.Pulls.Length; i++)
        {
            var entry = Show(receipt.Pulls[i], 1);
            entry["pack_index"] = i / size + 1;
            entry["slot"] = i % size + 1;
            entries.Add(entry);
        }
        foreach (var group in receipt.Pulls.Index().GroupBy(item => (item.Item.Code, item.Item.Rarity)))
        {
            var (index, pull) = group.First();
            var entry = Show(pull, group.Count());
            entry["first_index"] = index;
            summary.Add(entry);
        }
        return new Map
        {
            ["name"] = receipt.PackName, ["paid"] = receipt.Paid, ["balance"] = receipt.Balance,
            ["pack_count"] = receipt.Pulls.Length / size, ["pack_size"] = size, ["total"] = receipt.Pulls.Length,
            ["cover"] = Presenter.CardArt(story.Cards, cover),
            ["replay"] = counter.Replaying, ["pulls"] = entries, ["summary"] = summary
        };

        Map Show(PackPull pull, int count) => new()
        {
            ["card"] = CardPreview.Show(story, pull.Code), ["rarity"] = pull.Rarity, ["name"] = pull.Name,
            ["before"] = pull.Before, ["after"] = pull.Before + count, ["count"] = count,
            ["owned"] = quantities.GetValueOrDefault(pull.Code)
        };
    }
}
