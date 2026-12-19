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
    FamilyLifeView? Life = null);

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
    string SeasonInterest = "")
{
    public bool Due(int day, int minute) =>
        Outcome is "" or "repair" && MeetingDay > 0 && MeetingDay == day && MeetingMinute == minute;
}

public sealed partial record Duelist
{
    public FamilyRecord? Family { get; init; }
}
