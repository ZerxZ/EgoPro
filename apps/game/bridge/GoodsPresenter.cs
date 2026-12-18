using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class GoodsPresenter
{
    internal static Map Show(Prologue game, Duelist player)
    {
        var counter = game.Retail!;
        var rows = new Items();
        if (counter.Goods == Merchandise.Pack)
        {
            foreach (var pack in counter.Packs)
            {
                var product = game.Pack.Boosters.FirstOrDefault(b => b.Id == pack.Id);
                var row = Item(pack.Id, pack.Name, pack.Cover, pack.Available, pack.Quantity, pack.Standard,
                    pack.Premium, pack.Price, pack.Budget, pack.Sold, pack.Revenue, pack.Served);
                row["current"] = product != null;
                row["size"] = player.Packs().FirstOrDefault(p => p.Specification?.Id == pack.Id)?.Specification?.Size
                    ?? product?.Size ?? 0;
                rows.Add(row);
            }
        }
        else
        {
            foreach (var build in counter.Builds)
            {
                var recipe = build.Recipe;
                var row = Item(build.Id, BuiltName(game, player, build.Id, build.Cover), build.Cover, build.Available,
                    build.Quantity, build.Standard, build.Premium, build.Price, build.Budget, build.Sold,
                    build.Revenue, build.Served);
                row["current"] = build.Current;
                row["missing"] = build.Missing;
                row["external"] = build.Standard == 0;
                row["size"] = recipe.Main.Length + recipe.Extra.Length + recipe.Side.Length;
                var missing = build.MissingByCode.ToDictionary();
                var cards = new Items();
                // 先给主卡和额外分配可用库存。跨区同号的缺口只标记一次。
                var counts = recipe.Main.Concat(recipe.Extra).Concat(recipe.Side).CountBy(c => c).ToDictionary();
                Add("main", recipe.Main);
                Add("extra", recipe.Extra);
                Add("side", recipe.Side);
                row["cards"] = cards;
                rows.Add(row);

                void Add(string zone, IEnumerable<int> ids)
                {
                    foreach (var (code, count) in ids.CountBy(c => c))
                    {
                        counts[code] -= count;
                        int shortage = Math.Max(0, missing.GetValueOrDefault(code) - counts[code]);
                        missing[code] = missing.GetValueOrDefault(code) - shortage;
                        cards.Add(new Map
                        {
                            ["zone"] = zone, ["code"] = code, ["count"] = count, ["missing"] = shortage,
                            ["name"] = CardName(game, code), ["art"] = Artwork(game, code)
                        });
                    }
                }
            }
        }
        return new Map
        {
            ["rows"] = rows, ["day"] = player.Day, ["dp"] = player.Dp,
            ["till"] = ShopJournalPresenter.Summary(player),
            ["kind"] = counter.Goods == Merchandise.Pack ? "pack" : "built",
            ["shop_available"] = game.Pack.Retail.Length > 0, ["personal_available"] = counter.SelectedId != "",
            ["can_build"] = counter.CanBuild, ["personal"] = false
        };

        Map Item(string id, string name, int cover, int available, int quantity, int standard, int premium,
            int price, int budget, int sold, long revenue, bool served) => new()
        {
            ["id"] = id, ["name"] = name, ["cover"] = Artwork(game, cover), ["available"] = available,
            ["quantity"] = quantity, ["standard"] = standard, ["premium"] = premium, ["price"] = price,
            ["budget"] = budget, ["sold"] = sold, ["revenue"] = revenue, ["served"] = served,
            ["can_sell"] = quantity > 0 && !served && price > 0 && price <= budget && new Balance(player.Dp, price).CanSettle,
            ["cards"] = new Items(), ["missing"] = 0, ["external"] = false
        };
    }

    private static string CardName(Prologue game, int code) => game.Cards.Contains(code)
        ? game.Cards[code].Name : $"#{code}";
    private static string Artwork(Prologue game, int code) => game.Cards.Contains(code)
        ? Presenter.CardArt(game.Cards, code) : PackFiles.Root + "art/scenes/tide_slate.png";
    private static string BuiltName(Prologue game, Duelist player, string id, int cover)
    {
        int previous = player.BuiltDecks.TakeWhile(item => item.Id != id).Count(item => item.Cover == cover);
        string title = CardName(game, cover);
        return previous == 0 ? title : $"{title} · {previous + 1:D2}";
    }

    internal static Map Product(Prologue game, Duelist player, Merchandise kind, string id)
    {
        string name;
        int cover;
        switch (kind)
        {
            case Merchandise.Pack:
                var pack = player.PackShelf.First(p => p.Id == id);
                name = pack.Name;
                cover = pack.Cover;
                break;
            case Merchandise.Built:
                var build = player.BuiltDecks.First(p => p.Id == id);
                name = BuiltName(game, player, id, build.Cover);
                cover = build.Cover;
                break;
            default:
                var box = game.Pack.ShopDecks.First(d => d.Id == id);
                name = box.Name;
                cover = box.Cover;
                break;
        }
        return new Map
        {
            ["name"] = game.Pack.Texts["retail.type_" + kind.ToString().ToLowerInvariant()] + " · " + name,
            ["art"] = Artwork(game, cover)
        };
    }
}
