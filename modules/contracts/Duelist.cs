namespace EgoPro.Domain;

public enum EraGender { Male, Female, Futanari, Genderless }

public sealed record Duelist(
    Guid Id,
    string Name,
    EraGender Gender,
    string DeckId,
    IReadOnlyDictionary<string, string> RivalDecks,
    int Day,
    int Dp,
    string[] CompletedToday)
{
    public string[] Discovered { get; init; } = [];
    public string ReplyId { get; init; } = "";
    public ChallengeRecord? Challenge { get; init; }
    public StoryDeck? StoryDeck { get; init; }
    public PackInventory Inventory { get; init; } = PackInventory.Empty;
}
