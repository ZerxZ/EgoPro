using System.Collections.Frozen;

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
    public int ContractDebt { get; init; }
    public int PropertyArrears { get; init; }
    public int BusinessDp { get; init; }
    public int VentureDp { get; init; }
    public int[] CashChoices => BusinessDp > 0 ? [StartingDp, BusinessDp, VentureDp] : [StartingDp];

    public Deck[] FreeDecks { get; init; } = [];
    // 只允许内容加载时核过来源与卡表的配方，停售后仍可识别已购整盒。
    public FrozenSet<Deck> BaseFreeDecks { get; init; } = FrozenSet<Deck>.Empty;
    public Deck[] ShopDecks => BaseFreeDecks.Count == 0 ? Decks
        : Decks.Concat(FreeDecks.Where(BaseFreeDecks.Contains)).DistinctBy(deck => deck.Id, StringComparer.Ordinal).ToArray();

    // 从当前快照得出可用卡组，with 替换故事牌组时不能保留旧列表。
    public Deck[] PlayDecks => FreeDecks.Length == 0 ? Decks
        : Decks.Concat(FreeDecks).DistinctBy(deck => deck.Id, StringComparer.Ordinal).ToArray();

    public Reply[] Replies { get; init; } = [];
    public DistrictRoute[] DistrictRoutes { get; init; } = [];
    public DistrictEvent[] Outings { get; init; } = [];
    public FrozenDictionary<string, LocalApplicant> Neighbors { get; init; } =
        FrozenDictionary<string, LocalApplicant>.Empty;
    public PublicVenue[] Venues { get; init; } = [];
    public ApartmentUnit[] Apartments { get; init; } = [];
    public StreetChallenge? Challenge { get; init; }
    public Booster? Booster { get; init; }
    public Booster[] ExtraBoosters { get; init; } = [];
    // 首胜奖励只认主包。缺少主包时不把任何主题包自动提升为赠包。
    public Booster[] Boosters => Booster is { } primary ? [primary, .. ExtraBoosters] : [];
    public RetailProduct[] Retail { get; init; } = [];
    public FrozenSet<int> BaseCardCodes { get; init; } = FrozenSet<int>.Empty;
    public SinglePrice[] SinglePrices { get; init; } = [];
    public Resident[] Residents { get; init; } = [];
    public string Welcome { get; init; } = "";
    public StoryBackdrop[] Backdrops { get; init; } = [];
    public IReadOnlyDictionary<string, DuelDialogue> DuelLines { get; init; } = new Dictionary<string, DuelDialogue>();
}

public sealed record RetailProduct(string DeckId, int Cost, int Standard, int Premium);

public sealed record DuelDialogue(string[] Draw, string[] Activate, string[] Chain);

public sealed record Reply(string Id, string Title, string Scene);

public sealed record StoryVoice(string Source, string Key);

public sealed record StoryBackdrop(string Key, string Source, int Line);
public sealed record StoryScene(string Background, string Transition, double Seconds);
public sealed record StoryMotion(string Preset, double Seconds);

public sealed record StoryCamera(string Anchor, double Zoom, double Seconds);
public sealed record StoryActor(string Id, string Expression, string Position, double Seconds)
{
    public string Appearance { get; init; } = "default";
    public double BlendSeconds { get; init; }
}

/// <summary>同组指令同时开始。Cast 为空引用时保留构图，空数组代表全员退场。</summary>
public sealed record StoryDirection(StoryScene? Scene, StoryMotion? Motion)
{
    public StoryCamera? Camera { get; init; }
    public StoryActor[]? Cast { get; init; }
}

public sealed record StoryLine(string Speaker, string Text, string SpeakerId = "")
{
    public string Expression { get; init; } = "normal";
    /// <summary>SpeakerId 负责主立绘，SpeakerIds 供场景检索和同台名单使用。</summary>
    public string[] SpeakerIds { get; init; } = [SpeakerId];
    public bool IncludeInBacklog { get; init; } = true;
    public string ContentKey { get; init; } = "";
    /// <summary>仅有译文时保留原始可见正文，切换语言不改变阅读版本。</summary>
    public string? OriginalText { get; init; }
    public StoryVoice? Voice { get; init; }
    public double? AutoPlaySeconds { get; init; }
    public StoryBeat[] Beats { get; init; } = [];
    public double Speed { get; init; } = 1;
}

/// <summary>追加本段文字后，空值等待玩家确认，正数等待指定秒数，零表示显示完毕就继续。</summary>
public sealed record StoryBeat(string Text, double? DelaySeconds = null, bool Clear = false)
{
    public StoryVoice? Voice { get; init; }
    public bool StopVoice { get; init; }
    public StoryDirection[] Directions { get; init; } = [];
}
public sealed record Rival(string Id, string Name, string Portrait);
public sealed record StreetChallenge(string Id, string RivalId, string DeckId, int RewardDp)
{
    public int PersonalRewardDp { get; init; } = RewardDp;
    public string ClueActivity { get; init; } = "";

    // 便签只提供同一条线索的另一种出处，不占用该活动的当日名额。
    public bool HasNote(Duelist player) =>
        ClueActivity.Length > 0 && player.Challenge?.ChallengeId == Id &&
        player.ReplyId.Length == 0 && !player.Discovered.Contains(ClueActivity);
}
public sealed record Booster(string Id, string Name, int Cover, int Price, int Size,
    int[] Common, int[] Rare, int[] Super, int[] Ultra, int RareRate, int SuperRate, int UltraRate)
{
    public int[] Pool(string rarity) => rarity switch
    {
        "N" => Common, "R" => Rare, "SR" => Super, "UR" => Ultra,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity))
    };
}
public sealed record Resident(string Id, string Name, string Portrait, string Family, string Role, string Scene, string Greeting)
{
    /// <summary>使用原文中的分组值，避免同名译文合并家族或缺译拆散同组成员。</summary>
    public string FamilyId { get; init; } = Family;
    public ResidentKeepsake? Keepsake { get; init; }
}
public sealed record Activity(string Id, string Title, string Description, string Scene, int DpChange)
{
    public string Place { get; init; } = "";
    public bool UsesPeriod { get; init; }
    public string Accepts { get; init; } = "";
    public string Clue { get; init; } = "";
    public string RepeatScene { get; init; } = "";
    public string RepeatDescription { get; init; } = "";
}
