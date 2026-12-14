namespace EgoPro.Domain;

public sealed record StoryPack(
    string Id,
    int StartingDp,
    Deck[] Decks,
    Rival[] Rivals,
    Activity[] Activities,
    IReadOnlyDictionary<string, string> Texts,
    IReadOnlyDictionary<string, StoryLine[]> Scenes)
{
    public Deck[] FreeDecks { get; init; } = [];

    // 从当前快照得出可用卡组，with 替换故事牌组时不能保留旧列表。
    public Deck[] PlayDecks => FreeDecks.Length == 0 ? Decks
        : Decks.Concat(FreeDecks).DistinctBy(deck => deck.Id, StringComparer.Ordinal).ToArray();

    public Reply[] Replies { get; init; } = [];
    public Resident[] Residents { get; init; } = [];
    public string Welcome { get; init; } = "";
}

public sealed record Reply(string Id, string Title, string Scene);

public sealed record StoryLine(string Speaker, string Text, string SpeakerId = "");
public sealed record Rival(string Id, string Name, string Portrait);
public sealed record Resident(string Id, string Name, string Portrait, string Family, string Role, string Scene, string Greeting)
{
    public ResidentKeepsake? Keepsake { get; init; }
}
public sealed record Activity(string Id, string Title, string Description, string Scene, int DpChange);
