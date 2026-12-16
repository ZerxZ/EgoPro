using EgoPro.Domain;

namespace EgoPro.Journey;

/// <summary>Copies 为每盒固定张数。随机包只标稀有度，不承诺补齐。</summary>
public sealed record CardSource(string Id, string Name, int Price, int Sealed, int Copies, string Rarity);

public static class CardSources
{
    public static IEnumerable<(int Code, CardSource Source)> Sources(this Prologue run, Duelist player)
    {
        if (run.Pack.Booster == null) yield break;
        var listed = run.Pack.Retail.ToDictionary(p => p.DeckId);
        foreach (var deck in run.Pack.ShopDecks)
        {
            var box = player.Boxes.FirstOrDefault(b => b.DeckId == deck.Id);
            if (!listed.TryGetValue(deck.Id, out var item) && box is not { Sealed: > 0 }) continue;
            foreach (var (code, copies) in deck.Main.Concat(deck.Extra).CountBy(c => c))
                yield return (code, new CardSource(deck.Id, deck.Name, item?.Standard ?? 0, box?.Sealed ?? 0, copies, ""));
        }

        foreach (var (pack, stock) in run.PackList(player))
        foreach (string rarity in new[] { "N", "R", "SR", "UR" })
        {
            var source = new CardSource(pack.Id, pack.Name, pack.Price, stock.Sealed, 0, rarity);
            foreach (int code in pack.Pool(rarity)) yield return (code, source);
        }
    }
}
