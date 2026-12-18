using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record BoxQuote(Guid Owner, string DeckId, bool Opening, int Price, int Before, int After,
    int Quantity, int Remaining, int Cards);

/// <summary>个人委托购入按当期常规价结算。拆盒只改变个人所有权，不经过店主进销存。</summary>
public sealed class PersonalBoxes
{
    private readonly Dictionary<string, int[]> _recipes;
    private readonly Dictionary<string, int> _prices;

    public PersonalBoxes(StoryPack pack)
    {
        // 本体预组的配方与在售清单分开冻结。停售后，已购密封盒仍能验档、拆封。
        _recipes = pack.ShopDecks.ToDictionary(d => d.Id, d => d.Main.Concat(d.Extra).ToArray(), StringComparer.Ordinal);
        _prices = pack.Retail.ToDictionary(p => p.DeckId, p => p.Standard);
        if (_prices.Keys.Any(id => !HasRecipe(id))) throw new CampaignException("error.pack");
    }

    public bool HasRecipe(string id) => _recipes.ContainsKey(id);

    public BoxQuote Quote(Duelist player, string id, bool opening) => Quote(player, id, opening, 1);

    private BoxQuote Quote(Duelist player, string id, bool opening, int count)
    {
        if (id == null || !_recipes.TryGetValue(id, out var recipe)) throw new CampaignException("error.intent");
        var box = player.Boxes.FirstOrDefault(b => b.DeckId == id);
        int quantity = box?.Sealed ?? 0;
        int price = 0;
        if (opening)
        {
            if (quantity == 0) throw new CampaignException("error.intent");
            if (box!.Opened == int.MaxValue) throw new CampaignException("error.limit");
        }
        else
        {
            if (!_prices.TryGetValue(id, out price)) throw new CampaignException("error.intent");
            if ((long)quantity + player.Retail.For(id).Consigned + (player.Warehouse.Box(id)?.Personal ?? 0) + count > int.MaxValue ||
                price > int.MaxValue / count) throw new CampaignException("error.limit");
            price *= count;
        }
        int after = new Balance(player.Dp, -price).Settle();
        return new BoxQuote(player.Id, id, opening, price, player.Dp, after, quantity, quantity + (opening ? -1 : count), recipe.Length);
    }

    public Duelist Confirm(Duelist player, BoxQuote quote)
    {
        if (player.Id != quote.Owner || Quote(player, quote.DeckId, quote.Opening) != quote)
            throw new CampaignException("error.stale");
        return Apply(player, quote);
    }

    internal Duelist BuySealed(Duelist player, string id, int count) =>
        Apply(player, Quote(player, id, false, count));

    private Duelist Apply(Duelist player, BoxQuote quote)
    {
        var box = player.Boxes.FirstOrDefault(b => b.DeckId == quote.DeckId);
        var next = box == null
            ? new PersonalBox(quote.DeckId, quote.Remaining, 0, [.. _recipes[quote.DeckId]])
            : box with { Sealed = quote.Remaining, Opened = box.Opened + (quote.Opening ? 1 : 0) };
        var result = player with
        {
            Dp = quote.After,
            Boxes = box == null ? player.Boxes.Add(next) : player.Boxes.Replace(box, next),
            RecentBox = quote.Opening ? quote.DeckId : player.RecentBox
        };
        if (quote.Opening) _ = result.LooseCards();
        return result;
    }

    public bool Valid(Duelist player)
    {
        if (player.Boxes.IsDefault || player.RecentBox is null || player.RecentPack is null) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var box in player.Boxes)
        {
            int stored = player.Warehouse.Box(box?.DeckId ?? "")?.Personal ?? 0;
            if (box?.DeckId == null || !seen.Add(box.DeckId) ||
                !_recipes.TryGetValue(box.DeckId, out var recipe) || box.Cards.IsDefault ||
                !box.Cards.SequenceEqual(recipe) || box.Sealed < 0 || box.Opened < 0 ||
                (long)box.Sealed + stored + player.Retail.For(box.DeckId).Consigned > int.MaxValue ||
                box.Sealed == 0 && box.Opened == 0 && stored == 0 && player.Retail.For(box.DeckId).Consigned == 0) return false;
        }
        if (player.Retail.Lines.Any(line => line.Consigned > 0 && !seen.Contains(line.DeckId))) return false;
        if (player.RecentBox != "" && !player.Boxes.Any(b => b.DeckId == player.RecentBox && b.Opened > 0)) return false;
        return player.RecentPack == "" || player.Packs().Any(p => p.Last?.PackId == player.RecentPack);
    }
}
