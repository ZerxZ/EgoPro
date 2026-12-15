using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>商店页与最近一包的只读快照。历史张数取收据，卡文和持有量取本档当前状态。</summary>
internal static class BoosterPresenter
{
    public static Map Store(Prologue story, Duelist player)
    {
        var counter = story.Counter!;
        var product = counter.Product;
        var inventory = player.Inventory;
        var view = new Map
        {
            ["name"] = product.Name, ["cover"] = Presenter.CardArt(story.Cards, product.Cover),
            ["price"] = product.Price, ["size"] = product.Size, ["dp"] = player.Dp,
            ["opened"] = inventory.Opened, ["sealed_count"] = inventory.Sealed, ["stored"] = counter.Stored,
            ["can_buy"] = counter.Offer(player, false) != null, ["can_unseal"] = counter.Offer(player, true) != null,
            ["has_receipt"] = inventory.Last != null, ["total"] = inventory.Cards.Sum(s => (long)s.Quantity)
        };
        if (counter.Quote is { } quote)
        {
            view["quote"] = new Map
            {
                ["stock"] = quote.FromStock, ["price"] = quote.Price,
                ["before"] = quote.Before, ["after"] = quote.After, ["sealed_count"] = quote.Sealed
            };
            return view;
        }

        var quantities = inventory.Cards.ToDictionary(s => (s.Code, s.Rarity), s => s.Quantity);
        var odds = new Items();
        var cards = new Items();
        foreach (var (rarity, regular, last, codes) in counter.Contents().Reverse())
        {
            odds.Add(new Map { ["rarity"] = rarity, ["regular"] = regular, ["last"] = last });
            foreach (var code in codes)
                cards.Add(new Map
                {
                    ["card"] = CardPreview.Show(story, code), ["rarity"] = rarity,
                    ["owned"] = quantities.GetValueOrDefault((code, rarity))
                });
        }
        view["odds"] = odds;
        view["cards"] = cards;
        return view;
    }

    public static Map Receipt(Prologue story, PackInventory inventory)
    {
        var receipt = inventory.Last!;
        var entries = new Items();
        var summary = new Items();
        var quantities = inventory.Cards.ToDictionary(s => (s.Code, s.Rarity), s => s.Quantity);
        foreach (var pull in receipt.Pulls) entries.Add(Show(pull, 1));
        foreach (var group in receipt.Pulls.GroupBy(p => (p.Code, p.Rarity)))
            summary.Add(Show(group.First(), group.Count()));
        return new Map
        {
            ["name"] = receipt.PackName, ["paid"] = receipt.Paid, ["balance"] = receipt.Balance,
            ["cover"] = Presenter.CardArt(story.Cards, story.Counter!.Product.Cover),
            ["replay"] = story.Counter.Replaying, ["pulls"] = entries, ["summary"] = summary
        };

        Map Show(PackPull pull, int count) => new()
        {
            ["card"] = CardPreview.Show(story, pull.Code), ["rarity"] = pull.Rarity, ["name"] = pull.Name,
            ["before"] = pull.Before, ["after"] = pull.Before + count, ["count"] = count,
            ["owned"] = quantities.GetValueOrDefault((pull.Code, pull.Rarity))
        };
    }
}
