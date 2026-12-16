using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 仅传货号、检索字段和封面资源名。实际纹理由可见行按需取得。
internal static class ShopDirectory
{
    internal static Items Packs(Prologue story, Duelist player)
    {
        var products = new Items();
        foreach (var (pack, stock) in story.PackList(player))
        {
            bool core = pack.Id == story.Pack.Booster?.Id;
            var codes = pack.Ultra.Concat(pack.Super).Concat(pack.Rare).Concat(pack.Common).ToArray();
            var theme = story.Pack.Decks.FirstOrDefault(d => pack.Ultra.Contains(d.Cover));
            var item = Product(story, pack.Id, pack.Name, pack.Cover, codes, pack.Price, stock.Sealed,
                core ? "standard" : "theme", core ? "" : theme?.Accent ?? "");
            item["size"] = pack.Size;
            item["key"] = "pack:" + pack.Id;
            item["kinds"] = codes.Length;
            products.Add(item);
        }
        return products;
    }

    internal static Items Boxes(Prologue story, Duelist player)
    {
        var products = new Items();
        var catalog = story.Pack.ShopDecks.ToDictionary(d => d.Id);
        var prices = story.Pack.Retail.ToDictionary(p => p.DeckId, p => p.Standard);
        var holdings = player.Boxes.ToDictionary(b => b.DeckId);
        foreach (string id in prices.Keys.Union(player.Boxes.Where(b => b.Sealed > 0).Select(b => b.DeckId)))
        {
            var deck = catalog[id];
            bool starter = story.Pack.Decks.Any(d => d.Id == id);
            var codes = deck.Extra.Concat(deck.Main).Distinct().ToArray();
            var item = Product(story, id, deck.Name, deck.Cover, codes, prices.GetValueOrDefault(id),
                holdings.GetValueOrDefault(id)?.Sealed ?? 0, starter ? "starter" : "additional", deck.Accent);
            item["main"] = deck.Main.Length;
            item["key"] = "box:" + id;
            item["extra"] = deck.Extra.Length;
            item["tag"] = deck.Tag;
            products.Add(item);
        }
        return products;
    }

    private static Map Product(Prologue story, string id, string name, int cover, int[] codes,
        int price, int quantity, string category, string accent)
    {
        string Art(int code) => Presenter.CardArt(story.Cards, code);
        var wings = codes.Where(c => c != cover).Take(2).Select(Art).ToArray();
        string hero = Art(cover);
        return new Map
        {
            ["id"] = id, ["name"] = name, ["art"] = hero, ["price"] = price, ["quantity"] = quantity,
            ["category"] = category, ["accent"] = accent,
            ["arts"] = new[] { wings.ElementAtOrDefault(0) ?? hero, hero, wings.ElementAtOrDefault(1) ?? hero },
            ["keywords"] = string.Join(" ", codes.Select(code => $"{code} {story.Cards[code].Name}"))
        };
    }
}
