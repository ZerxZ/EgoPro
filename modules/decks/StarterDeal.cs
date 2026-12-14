using System.Collections.Frozen;
using EgoPro.Domain;

namespace EgoPro.Decks;

public sealed record StarterDeal(FrozenDictionary<string, string> RivalDecks, SavedDeck[] Cards)
{
    public static Dictionary<string, StarterDeal> Build(StoryPack pack)
    {
        if (pack.Decks is not { Length: 3 } || pack.Rivals is not { Length: 2 } ||
            pack.Rivals.Any(r => string.IsNullOrWhiteSpace(r?.Id)) || pack.Rivals[0].Id == pack.Rivals[1].Id)
            throw new CampaignException("error.pack");

        var cards = new Dictionary<string, SavedDeck>(StringComparer.Ordinal);
        foreach (var deck in pack.Decks)
        {
            if (string.IsNullOrWhiteSpace(deck?.Id) || !ValidRecipe(deck) ||
                !cards.TryAdd(deck.Id, new SavedDeck(deck.Id, [.. deck.Main], [.. deck.Extra])))
                throw new CampaignException("error.deck");
        }

        var deals = new Dictionary<string, StarterDeal>(StringComparer.Ordinal);
        foreach (var deck in pack.Decks)
        {
            if (deck.RivalDeckIds is not [var a, var b] || string.IsNullOrEmpty(a) ||
                string.IsNullOrEmpty(b) || a == b || a == deck.Id || b == deck.Id ||
                !cards.ContainsKey(a) || !cards.ContainsKey(b))
                throw new CampaignException("error.deck");

            var rivals = new Dictionary<string, string> { [pack.Rivals[0].Id] = a, [pack.Rivals[1].Id] = b };
            deals.Add(deck.Id, new StarterDeal(rivals.ToFrozenDictionary(StringComparer.Ordinal),
                [cards[deck.Id], cards[a], cards[b]]));
        }
        return deals;
    }

    private static bool ValidRecipe(Deck deck) =>
        Deck.ValidSize(deck.Main, deck.Extra) && Deck.ValidCopies(deck.Main, deck.Extra);

    public bool Matches(IReadOnlyDictionary<string, string>? rivals, SavedDeck[]? cards) =>
        rivals?.Count == RivalDecks.Count &&
        RivalDecks.All(pair => rivals.TryGetValue(pair.Key, out var value) && value == pair.Value) &&
        cards?.Length == Cards.Length && Cards.Zip(cards).All(pair => pair.First.Matches(pair.Second));
}
