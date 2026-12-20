using EgoPro.Domain;

namespace EgoPro.World;

internal static partial class FamilyStory
{
    private const int Morning = 540;
    private const int SeasonDays = 90;
    private static readonly string[] Topics = ["art", "play", "voice"];

    private readonly record struct SeasonSnapshot(
        int Season,
        int Art,
        int Play,
        int Voice,
        int PreviousSeason,
        int PreviousArt,
        int PreviousPlay,
        int PreviousVoice,
        string BaseInterest,
        string Interest);

    private static bool HasLife(Duelist player, FamilyRecord f) =>
        f.Choice.Length > 0 && (long)player.Day >= f.StartDay + 7L;

    private static int WeekOf(int day, int startDay) => (day - startDay) / 7 + 1;

    private static int SeasonOf(int day) => (day - 1) / SeasonDays + 1;

    private static int InnateIndex(string choice) => choice switch
    {
        "draw" => 0,
        "demo" => 1,
        "listen" => 2,
        _ => 0
    };

    private static int TopicIndex(string topic) => topic switch
    {
        "art" => 0,
        "play" => 1,
        "voice" => 2,
        _ => 0
    };

    private static string InnateTopic(string choice) => Topics[InnateIndex(choice)];

    private static string TopicOf(string choice, int week) =>
        Topics[(InnateIndex(choice) + (week - 2) % Topics.Length) % Topics.Length];

    private static string AlternateTopicOf(string choice, int week) =>
        Topics[(InnateIndex(choice) + (week - 1) % Topics.Length) % Topics.Length];

    private static bool IsTopic(string value) => value is "art" or "play" or "voice";

    private static bool IsHomeRoom(string location) => location is "kitchen" or "cards" or "lounge";

    private static bool HasRepairAt(Duelist player, FamilyRecord f, int day, int minute) =>
        f.MeetingDay > 0 && f.MeetingDay == day && f.MeetingMinute == minute &&
        (f.Outcome == "repaired" || f.Outcome == "repair" && !Passed(player, day, minute));

    private static string LocationAt(Duelist player, FamilyRecord f, int day, int minute)
    {
        if (HasRepairAt(player, f, day, minute)) return "shop";
        if (HasClubAt(player, f, day, minute)) return "cafe";
        return minute switch
        {
            Morning => "kitchen",
            Afternoon => Weekday(day) >= 6 ? "cards" : "school",
            _ => "lounge"
        };
    }

    private static (string Location, int Day, int Minute) NextHomeSlot(Duelist player, FamilyRecord f)
    {
        foreach (int minute in DistrictClock.Periods)
        {
            if (minute <= player.Clock.Minute) continue;
            string location = LocationAt(player, f, player.Day, minute);
            if (IsHomeRoom(location)) return (location, player.Day, minute);
        }
        if (player.Day == int.MaxValue) return ("", 0, 0);
        int tomorrow = player.Day + 1;
        foreach (int minute in DistrictClock.Periods)
        {
            string location = LocationAt(player, f, tomorrow, minute);
            if (IsHomeRoom(location)) return (location, tomorrow, minute);
        }
        return ("", 0, 0);
    }

    private static FamilyLifeView ProjectLife(Duelist player, FamilyRecord f)
    {
        int week = WeekOf(player.Day, f.StartDay);
        string location = LocationAt(player, f, player.Day, player.Clock.Minute);
        bool here = IsHomeRoom(location) && player.Clock.Place == "home" && player.Home.Room == location;
        var (nextLocation, nextDay, nextMinute) = NextHomeSlot(player, f);
        string topic = TopicOf(f.Choice, week);
        string joined = f.JoinedWeek == week ? f.JoinedTopic : "";
        var season = SnapshotSeason(f, player.Day);
        return new(
            week,
            location,
            here,
            nextLocation,
            nextDay,
            nextMinute,
            topic,
            joined,
            season.Season,
            season.Art,
            season.Play,
            season.Voice,
            season.PreviousSeason,
            season.PreviousArt,
            season.PreviousPlay,
            season.PreviousVoice,
            season.Interest);
    }

    private static IReadOnlyList<string> ActionsFor(
        Duelist player, FamilyRecord f, string stage, FamilyLifeView? life)
    {
        var baseActions = ActionsFor(player, f, stage);
        if (life is not { Here: true, Joined.Length: 0 }) return baseActions;
        string first = "join_" + TopicOf(f.Choice, life.Week);
        string second = "join_" + AlternateTopicOf(f.Choice, life.Week);
        return baseActions.Count == 0 ? [first, second] : [.. baseActions, first, second];
    }

    private static Duelist JoinLife(Duelist player, FamilyRecord f, string input)
    {
        if (!HasLife(player, f)) throw new CampaignException("error.intent");
        string chosen = input["join_".Length..];
        int week = WeekOf(player.Day, f.StartDay);
        if (f.JoinedWeek == week) throw new CampaignException("error.intent");
        if (chosen != TopicOf(f.Choice, week) && chosen != AlternateTopicOf(f.Choice, week))
            throw new CampaignException("error.intent");

        string location = LocationAt(player, f, player.Day, player.Clock.Minute);
        if (!IsHomeRoom(location) || player.Clock.Place != "home" || player.Home.Room != location)
            throw new CampaignException("error.not_here");

        var season = SnapshotSeason(f, player.Day);
        int art = season.Art + (chosen == "art" ? 1 : 0);
        int play = season.Play + (chosen == "play" ? 1 : 0);
        int voice = season.Voice + (chosen == "voice" ? 1 : 0);

        return player with
        {
            Family = f with
            {
                JoinedWeek = week,
                JoinedTopic = chosen,
                LifeSeason = season.Season,
                Art = art,
                Play = play,
                Voice = voice,
                PreviousSeason = season.PreviousSeason,
                PreviousArt = season.PreviousArt,
                PreviousPlay = season.PreviousPlay,
                PreviousVoice = season.PreviousVoice,
                SeasonInterest = season.BaseInterest
            }
        };
    }

    private static FamilyRecord AdvanceLifeSeason(Duelist player, FamilyRecord f)
    {
        if (!HasLife(player, f)) return f;
        int yesterday = player.Day - 1;
        if ((long)yesterday < f.StartDay + 7L) return f;
        int newSeason = SeasonOf(player.Day);
        if (newSeason <= SeasonOf(yesterday)) return f;

        var season = SnapshotSeason(f, player.Day);
        return f with
        {
            LifeSeason = season.Season,
            Art = 0,
            Play = 0,
            Voice = 0,
            PreviousSeason = season.PreviousSeason,
            PreviousArt = season.PreviousArt,
            PreviousPlay = season.PreviousPlay,
            PreviousVoice = season.PreviousVoice,
            SeasonInterest = season.BaseInterest
        };
    }

    private static SeasonSnapshot SnapshotSeason(FamilyRecord f, int currentDay)
    {
        int season = SeasonOf(currentDay);
        int firstSeason = SeasonOf(f.StartDay + 7);
        string innate = InnateTopic(f.Choice);

        int art = 0, play = 0, voice = 0;
        int prevSeason = 0, prevArt = 0, prevPlay = 0, prevVoice = 0;
        string baseInterest = innate;

        if (f.LifeSeason == season)
        {
            art = f.Art;
            play = f.Play;
            voice = f.Voice;
            prevSeason = f.PreviousSeason;
            prevArt = f.PreviousArt;
            prevPlay = f.PreviousPlay;
            prevVoice = f.PreviousVoice;
            baseInterest = f.SeasonInterest;
        }
        else if (f.LifeSeason == 0)
        {
            prevSeason = season > firstSeason ? season - 1 : 0;
        }
        else
        {
            baseInterest = ScoreInterest(innate, f.SeasonInterest, f.Art, f.Play, f.Voice, f.JoinedTopic);
            prevSeason = season - 1;
            if (f.LifeSeason == season - 1)
            {
                prevArt = f.Art;
                prevPlay = f.Play;
                prevVoice = f.Voice;
            }
        }

        string interest = ScoreInterest(innate, baseInterest, art, play, voice, f.JoinedTopic);
        return new(season, art, play, voice, prevSeason, prevArt, prevPlay, prevVoice, baseInterest, interest);
    }

    private static string ScoreInterest(
        string innate, string baseInterest, int art, int play, int voice, string lastJoined)
    {
        string best = baseInterest;
        int bestScore = -1;
        int start = TopicIndex(baseInterest);
        for (int i = 0; i < Topics.Length; i++)
        {
            string topic = Topics[(start + i) % Topics.Length];
            int count = topic switch
            {
                "art" => art,
                "play" => play,
                _ => voice
            };
            int score = count * 8 + (topic == baseInterest ? 4 : 0) + (topic == innate ? 2 : 0) +
                (topic == lastJoined ? 1 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = topic;
            }
        }
        return best;
    }

    private static bool DefaultLife(FamilyRecord f) =>
        f.JoinedWeek == 0 && f.JoinedTopic.Length == 0 &&
        f.LifeSeason == 0 && f.Art == 0 && f.Play == 0 && f.Voice == 0 &&
        f.PreviousSeason == 0 && f.PreviousArt == 0 && f.PreviousPlay == 0 && f.PreviousVoice == 0 &&
        f.SeasonInterest.Length == 0;

    private static bool ValidLife(Duelist player, FamilyRecord f)
    {
        if (!HasLife(player, f)) return DefaultLife(f);
        if (f.LifeSeason == 0) return DefaultLife(f);

        int firstDay = f.StartDay + 7;
        int firstSeason = SeasonOf(firstDay);
        int currentSeason = SeasonOf(player.Day);
        if (f.LifeSeason < firstSeason || f.LifeSeason > currentSeason) return false;
        if (!IsTopic(f.SeasonInterest)) return false;
        if (f.Art < 0 || f.Play < 0 || f.Voice < 0) return false;
        if (f.PreviousArt < 0 || f.PreviousPlay < 0 || f.PreviousVoice < 0) return false;

        if (f.LifeSeason == firstSeason)
        {
            if (f.SeasonInterest != InnateTopic(f.Choice)) return false;
            if (f.PreviousSeason != 0 || f.PreviousArt != 0 || f.PreviousPlay != 0 || f.PreviousVoice != 0)
                return false;
        }
        else
        {
            if (f.PreviousSeason != f.LifeSeason - 1) return false;
            if ((long)f.PreviousArt + f.PreviousPlay + f.PreviousVoice >
                MaxSeasonJoins(f.PreviousSeason, f.StartDay, player.Day))
                return false;
        }

        if ((long)f.Art + f.Play + f.Voice > MaxSeasonJoins(f.LifeSeason, f.StartDay, player.Day))
            return false;

        if (f.JoinedWeek == 0)
            return f.JoinedTopic.Length == 0 && f.SeasonInterest == InnateTopic(f.Choice) &&
                f.Art == 0 && f.Play == 0 && f.Voice == 0 &&
                f.PreviousArt == 0 && f.PreviousPlay == 0 && f.PreviousVoice == 0;

        int currentWeek = WeekOf(player.Day, f.StartDay);
        if (f.JoinedWeek < 2 || f.JoinedWeek > currentWeek) return false;
        if (f.JoinedTopic != TopicOf(f.Choice, f.JoinedWeek) &&
            f.JoinedTopic != AlternateTopicOf(f.Choice, f.JoinedWeek))
            return false;

        long weekStart = f.StartDay + (f.JoinedWeek - 1L) * 7L;
        int weekEnd = (int)Math.Min(player.Day, weekStart + 6L);
        int minJoinSeason = SeasonOf((int)weekStart);
        int maxJoinSeason = SeasonOf(weekEnd);
        if (f.LifeSeason < minJoinSeason) return false;
        if (minJoinSeason == f.LifeSeason && TopicCount(f, f.JoinedTopic, previous: false) < 1)
            return false;
        if (f.PreviousSeason > 0 && minJoinSeason >= f.PreviousSeason && maxJoinSeason <= f.LifeSeason &&
            TopicCount(f, f.JoinedTopic, previous: false) + TopicCount(f, f.JoinedTopic, previous: true) < 1)
            return false;
        if (f.PreviousSeason > 0 && minJoinSeason == f.PreviousSeason && maxJoinSeason == f.PreviousSeason &&
            TopicCount(f, f.JoinedTopic, previous: true) < 1)
            return false;
        return true;
    }

    private static int TopicCount(FamilyRecord f, string topic, bool previous) => topic switch
    {
        "art" => previous ? f.PreviousArt : f.Art,
        "play" => previous ? f.PreviousPlay : f.Play,
        _ => previous ? f.PreviousVoice : f.Voice
    };

    private static int MaxSeasonJoins(int season, int startDay, int currentDay)
    {
        long seasonStart = (season - 1L) * SeasonDays + 1L;
        long seasonEnd = (long)season * SeasonDays;
        long firstDay = Math.Max(seasonStart, startDay + 7L);
        long lastDay = Math.Min(seasonEnd, currentDay);
        if (firstDay > lastDay) return 0;
        return WeekOf((int)lastDay, startDay) - WeekOf((int)firstDay, startDay) + 1;
    }
}
