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
    public IReadOnlyDictionary<string, DuelDialogue> DuelLines { get; init; } = new Dictionary<string, DuelDialogue>();
}

public sealed record DuelDialogue(string[] Draw, string[] Activate, string[] Chain);

public sealed record Reply(string Id, string Title, string Scene);

public sealed record StoryLine(string Speaker, string Text, string SpeakerId = "")
{
    /// <summary>SpeakerId 负责主立绘，SpeakerIds 供场景检索和同台名单使用。</summary>
    public string[] SpeakerIds { get; init; } = [SpeakerId];
    public bool IncludeInBacklog { get; init; } = true;
    public StoryBeat[] Beats { get; init; } = [];
    public double Speed { get; init; } = 1;
}

/// <summary>追加本段文字后，空值等待玩家确认，正数等待指定秒数，零表示显示完毕就继续。</summary>
public sealed record StoryBeat(string Text, double? DelaySeconds = null, bool Clear = false);
public sealed record Rival(string Id, string Name, string Portrait);
public sealed record Resident(string Id, string Name, string Portrait, string Family, string Role, string Scene, string Greeting)
{
    public ResidentKeepsake? Keepsake { get; init; }
}
public sealed record Activity(string Id, string Title, string Description, string Scene, int DpChange);
