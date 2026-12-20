namespace EgoPro.Domain;

public sealed record FamilyLifeView(
    int Week,
    string Location,
    bool Here,
    string NextLocation,
    int NextDay,
    int NextMinute,
    string Topic,
    string Joined,
    int Season,
    int Art,
    int Play,
    int Voice,
    int PreviousSeason,
    int PreviousArt,
    int PreviousPlay,
    int PreviousVoice,
    string Interest);

public sealed record FamilyCardView(
    IReadOnlyList<int> Hand,
    int Code,
    string Reason,
    string Reply,
    int Day,
    bool Starter,
    bool CanShare)
{
    public bool Equals(FamilyCardView? other) =>
        other is not null &&
        Code == other.Code &&
        Day == other.Day &&
        Starter == other.Starter &&
        CanShare == other.CanShare &&
        Reason == other.Reason &&
        Reply == other.Reply &&
        (ReferenceEquals(Hand, other.Hand) ||
            Hand is not null && other.Hand is not null && Hand.SequenceEqual(other.Hand));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        if (Hand is not null)
            foreach (int card in Hand) hash.Add(card);
        hash.Add(Code);
        hash.Add(Reason, StringComparer.Ordinal);
        hash.Add(Reply, StringComparer.Ordinal);
        hash.Add(Day);
        hash.Add(Starter);
        hash.Add(CanShare);
        return hash.ToHashCode();
    }
}

public sealed record FamilyDeckView(
    Deck Original,
    Deck Suggested,
    Deck Final,
    IReadOnlyList<int> Hand,
    int OutCode,
    int InCode,
    string Advice,
    string Decision,
    int Day,
    bool Here)
{
    public bool Equals(FamilyDeckView? other) =>
        other is not null &&
        OutCode == other.OutCode &&
        InCode == other.InCode &&
        Day == other.Day &&
        Here == other.Here &&
        Advice == other.Advice &&
        Decision == other.Decision &&
        SameItems(Hand, other.Hand) &&
        SameDeck(Original, other.Original) &&
        SameDeck(Suggested, other.Suggested) &&
        SameDeck(Final, other.Final);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        AddDeckHash(ref hash, Original);
        AddDeckHash(ref hash, Suggested);
        AddDeckHash(ref hash, Final);
        if (Hand is not null)
            foreach (int card in Hand) hash.Add(card);
        hash.Add(OutCode);
        hash.Add(InCode);
        hash.Add(Advice, StringComparer.Ordinal);
        hash.Add(Decision, StringComparer.Ordinal);
        hash.Add(Day);
        hash.Add(Here);
        return hash.ToHashCode();
    }

    internal static bool SameItems<T>(IReadOnlyList<T>? left, IReadOnlyList<T>? right) =>
        ReferenceEquals(left, right) ||
        left is not null && right is not null && left.SequenceEqual(right);

    private static bool SameDeck(Deck? left, Deck? right) =>
        ReferenceEquals(left, right) ||
        left is not null && right is not null &&
        left.Id == right.Id &&
        left.Name == right.Name &&
        left.Tag == right.Tag &&
        left.Description == right.Description &&
        left.Accent == right.Accent &&
        left.Cover == right.Cover &&
        SameItems(left.Main, right.Main) &&
        SameItems(left.Extra, right.Extra) &&
        SameItems(left.RivalDeckIds, right.RivalDeckIds);

    private static void AddDeckHash(ref HashCode hash, Deck? deck)
    {
        if (deck is null) return;
        hash.Add(deck.Id, StringComparer.Ordinal);
        hash.Add(deck.Name, StringComparer.Ordinal);
        hash.Add(deck.Tag, StringComparer.Ordinal);
        hash.Add(deck.Description, StringComparer.Ordinal);
        hash.Add(deck.Accent, StringComparer.Ordinal);
        hash.Add(deck.Cover);
        if (deck.Main is not null)
            foreach (int card in deck.Main) hash.Add(card);
        if (deck.Extra is not null)
            foreach (int card in deck.Extra) hash.Add(card);
        if (deck.RivalDeckIds is not null)
            foreach (string rival in deck.RivalDeckIds) hash.Add(rival, StringComparer.Ordinal);
    }
}

public sealed record FamilyClubView(
    string Topic,
    string Reply,
    int ReplyDay,
    int MeetDay,
    string Stage,
    string Memory,
    bool Here,
    bool CanReply,
    bool CanAttend);

public sealed record FamilyView(
    string Name,
    string Address,
    string Stage,
    string Choice,
    string Reply,
    string Outcome,
    string Meeting,
    string Memory,
    int StartDay,
    IReadOnlyList<string> Actions,
    FamilyLifeView? Life = null,
    FamilyCardView? FirstCard = null,
    FamilyDeckView? Deck = null,
    FamilyClubView? Club = null)
{
    public bool Equals(FamilyView? other) =>
        other is not null &&
        StartDay == other.StartDay &&
        Name == other.Name &&
        Address == other.Address &&
        Stage == other.Stage &&
        Choice == other.Choice &&
        Reply == other.Reply &&
        Outcome == other.Outcome &&
        Meeting == other.Meeting &&
        Memory == other.Memory &&
        FamilyDeckView.SameItems(Actions, other.Actions) &&
        Equals(Life, other.Life) &&
        Equals(FirstCard, other.FirstCard) &&
        Equals(Deck, other.Deck) &&
        Equals(Club, other.Club);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Address, StringComparer.Ordinal);
        hash.Add(Stage, StringComparer.Ordinal);
        hash.Add(Choice, StringComparer.Ordinal);
        hash.Add(Reply, StringComparer.Ordinal);
        hash.Add(Outcome, StringComparer.Ordinal);
        hash.Add(Meeting, StringComparer.Ordinal);
        hash.Add(Memory, StringComparer.Ordinal);
        hash.Add(StartDay);
        if (Actions is not null)
            foreach (string action in Actions) hash.Add(action, StringComparer.Ordinal);
        hash.Add(Life);
        hash.Add(FirstCard);
        hash.Add(Deck);
        hash.Add(Club);
        return hash.ToHashCode();
    }
}

public sealed record FamilyRecord(
    string Name,
    string Address,
    int StartDay,
    string Choice = "",
    string Reply = "",
    string Meeting = "",
    string Outcome = "",
    int MeetingDay = 0,
    int MeetingMinute = 0,
    int JoinedWeek = 0,
    string JoinedTopic = "",
    int LifeSeason = 0,
    int Art = 0,
    int Play = 0,
    int Voice = 0,
    int PreviousSeason = 0,
    int PreviousArt = 0,
    int PreviousPlay = 0,
    int PreviousVoice = 0,
    string SeasonInterest = "",
    int FirstCardCode = 0,
    string FirstCardReason = "",
    string FirstCardReply = "",
    int FirstCardDay = 0,
    bool FirstCardStarter = false,
    string DeckAdvice = "",
    string DeckDecision = "",
    int DeckDay = 0,
    string ClubTopic = "",
    string ClubReply = "",
    int ClubReplyDay = 0,
    int ClubMeetDay = 0,
    bool ClubAttended = false)
{
    public bool Due(int day, int minute) =>
        Outcome is "" or "repair" && MeetingDay > 0 && MeetingDay == day && MeetingMinute == minute;
}

public sealed partial record Duelist
{
    public FamilyRecord? Family { get; init; }
}
