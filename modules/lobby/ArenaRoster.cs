using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Lobby;

public sealed record ArenaDuelist(string Id, string Name, string Portrait);
public sealed record ArenaSeat(int Index, ArenaDuelist Duelist, string DeckId, string DeckName);

/// <summary>仅为本场选用人物形象和预组。相同人物或配方也按独立席位入座。</summary>
public sealed class ArenaRoster(StoryPack pack, FreeDecks library)
{
    public ImmutableArray<ArenaDuelist> Duelists { get; } =
    [
        .. pack.Rivals.Select(r => new ArenaDuelist(r.Id, r.Name, r.Portrait)),
        .. pack.Residents.Select(r => new ArenaDuelist(r.Id, r.Name, r.Portrait))
    ];

    // 顺序始终为 A1、B1 或 A1、A2、B1、B2。先后攻交给本局核心决定。
    public ImmutableArray<ArenaSeat> Select(string[] people, string[] decks) => Select(people, decks, library.Playable);

    // 每场只接受一个目录。调用方不能通过席位参数把其他来源的配方带入本场。
    public ImmutableArray<ArenaSeat> Select(string[] people, string[] decks, IEnumerable<Deck> catalog)
    {
        if (people.Length is not (2 or 4) || people.Length != decks.Length) return [];
        var available = catalog.ToDictionary(d => d.Id, StringComparer.Ordinal);
        var seats = ImmutableArray.CreateBuilder<ArenaSeat>(people.Length);
        for (int i = 0; i < people.Length; i++)
        {
            var person = Duelists.FirstOrDefault(d => d.Id == people[i]);
            if (person == null || string.IsNullOrEmpty(decks[i]) || !available.TryGetValue(decks[i], out var deck))
                return [];
            seats.Add(new ArenaSeat(i, person, deck.Id, deck.Name));
        }
        return seats.MoveToImmutable();
    }
}
