using EgoPro.Domain;
using EgoPro.Journey;

namespace EgoPro.Lobby;

/// <summary>家庭练习只借用故事配方。开桌不切换出战卡组，也不建立街区挑战或奖励记录。</summary>
public sealed class FamilyMatch
{
    public IReadOnlyList<Deck> Seats { get; }
    public string Daughter { get; }
    public int Keepsake { get; }

    private FamilyMatch(Prologue story, FamilyView family, Deck daughter)
    {
        Daughter = family.Name;
        Keepsake = family.FirstCard!.Code;
        Deck[] lineup = [story.ActiveDeck, daughter, .. Opponents(story)];
        Seats = Array.AsReadOnly(lineup.Select(d => d with
        {
            Main = [.. d.Main], Extra = [.. d.Extra], RivalDeckIds = [.. d.RivalDeckIds]
        }).ToArray());
    }

    public static IEnumerable<Deck> Opponents(Prologue story)
    {
        var assignments = story.Current!.RivalDecks;
        return story.Pack.Rivals.Select(r => story.Pack.Decks.Single(d => d.Id == assignments[r.Id]));
    }

    public static FamilyMatch Start(Prologue story)
    {
        if (story.Family is not { FirstCard: { Day: > 0 }, Deck: { Day: > 0 } deck } family)
            throw new CampaignException("error.intent");
        if (!deck.Here) throw new CampaignException("error.not_here");
        return new(story, family, deck.Final);
    }
}
