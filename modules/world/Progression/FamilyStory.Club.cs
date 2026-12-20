using EgoPro.Domain;

namespace EgoPro.World;

internal static partial class FamilyStory
{
    private static bool HasClubWindow(Duelist player, FamilyRecord f) =>
        f.Choice.Length > 0 && (long)player.Day >= f.StartDay + 21L;

    private static bool HasFamilySlotAt(FamilyRecord f, int day, int minute) =>
        f.MeetingDay > 0 && f.MeetingDay == day && f.MeetingMinute == minute &&
        f.Outcome is "" or "repair" or "repaired" or "witnessed" or "spectate" or "missed";

    private static bool HasClubConflict(Duelist player, FamilyRecord f, int day) =>
        HasFamilySlotAt(f, day, Afternoon) || HasRivalBooking(player, day, Afternoon);

    private static bool HasClubAt(Duelist player, FamilyRecord f, int day, int minute) =>
        minute == Afternoon && HasClubWindow(player, f) && ResolveClubMeetDay(player, f) == day;

    private static int ResolveClubMeetDay(Duelist player, FamilyRecord f)
    {
        if (f.ClubMeetDay > 0)
        {
            if (f.ClubAttended || Passed(player, f.ClubMeetDay, Afternoon) || !HasClubConflict(player, f, f.ClubMeetDay))
                return f.ClubMeetDay;
            return NextClubSaturday(player, f, f.ClubMeetDay + 7L, includeRivals: true);
        }
        return NextClubSaturday(player, f, f.StartDay + 26L, includeRivals: true);
    }

    private static int NextClubSaturday(Duelist player, FamilyRecord f, long firstSaturday, bool includeRivals)
    {
        long candidate = firstSaturday;
        if (candidate < player.Day)
            candidate += (player.Day - candidate + 6L) / 7L * 7L;

        while (candidate <= int.MaxValue)
        {
            int day = (int)candidate;
            bool conflict = includeRivals ? HasClubConflict(player, f, day) : HasFamilySlotAt(f, day, Afternoon);
            if (!Passed(player, day, Afternoon) && !conflict)
                return day;
            candidate += 7L;
        }
        return 0;
    }

    private static FamilyRecord EnsureClub(Duelist player, FamilyRecord f, bool closingPeriod = false)
    {
        if (!HasClubWindow(player, f)) return f;
        if (f.ClubTopic.Length > 0 && f.ClubMeetDay > 0 && (f.ClubAttended || Passed(player, f.ClubMeetDay, Afternoon)))
            return f;

        int meetDay = ResolveClubMeetDay(player, f);
        if (meetDay <= 0) return f;
        string topic = f.ClubTopic.Length > 0 ? f.ClubTopic : SnapshotSeason(f, player.Day).Interest;

        int baseDay = f.ClubMeetDay > 0 && !HasFamilySlotAt(f, f.ClubMeetDay, Afternoon)
            ? f.ClubMeetDay
            : NextClubSaturday(player, f, f.ClubMeetDay > 0 ? f.ClubMeetDay : f.StartDay + 26L, includeRivals: false);
        if (baseDay <= 0) return f;

        bool lockDeferral = Reached(player, baseDay, Afternoon) || closingPeriod && player.Day == baseDay;
        int targetMeetDay = lockDeferral ? meetDay : baseDay;
        if (topic == f.ClubTopic && targetMeetDay == f.ClubMeetDay) return f;
        return f with { ClubTopic = topic, ClubMeetDay = targetMeetDay };
    }

    private static FamilyClubView? ProjectClub(Duelist player, FamilyRecord f, FamilyLifeView life)
    {
        if (!HasClubWindow(player, f)) return null;
        int meetDay = ResolveClubMeetDay(player, f);
        if (meetDay <= 0) return null;

        string topic = f.ClubTopic.Length > 0 ? f.ClubTopic : life.Interest;
        bool passed = Passed(player, meetDay, Afternoon);
        bool atSlot = player.Day == meetDay && player.Clock.Minute == Afternoon;
        bool here = atSlot && player.Clock.Place == "cafe";
        string stage = passed ? "published"
            : atSlot ? (f.ClubAttended ? "witnessed" : "meeting")
            : "preparing";
        string memory = f.ClubAttended ? "seen" : passed ? "heard" : "";
        bool canReply = stage == "preparing" && f.ClubReply.Length == 0 && life.Here;
        bool canAttend = stage == "meeting" && here;

        return new(
            topic,
            f.ClubReply,
            f.ClubReplyDay,
            meetDay,
            stage,
            memory,
            here,
            canReply,
            canAttend);
    }

    private static Duelist ReplyClub(Duelist player, FamilyRecord f, string input)
    {
        var parts = input.Split('|');
        if (parts.Length != 2 || parts[0] != "club_reply")
            throw new CampaignException("error.intent");

        string reply = parts[1];
        if (reply is not ("encourage" or "listen"))
            throw new CampaignException("error.intent");

        if (!HasClubWindow(player, f) || f.ClubReply.Length != 0 || f.ClubReplyDay != 0)
            throw new CampaignException("error.intent");

        int meetDay = ResolveClubMeetDay(player, f);
        if (meetDay <= 0 || Reached(player, meetDay, Afternoon))
            throw new CampaignException("error.intent");

        var life = ProjectLife(player, f);
        if (!life.Here)
            throw new CampaignException("error.not_here");

        f = EnsureClub(player, f);
        return player with
        {
            Family = f with
            {
                ClubReply = reply,
                ClubReplyDay = player.Day
            }
        };
    }

    private static Duelist AttendClub(Duelist player, FamilyRecord f, string input)
    {
        if (input != "club_attend" || !HasClubWindow(player, f) || f.ClubAttended)
            throw new CampaignException("error.intent");

        int meetDay = ResolveClubMeetDay(player, f);
        if (meetDay <= 0 || player.Day != meetDay || player.Clock.Minute != Afternoon)
            throw new CampaignException("error.intent");

        if (player.Clock.Place != "cafe")
            throw new CampaignException("error.not_here");

        f = EnsureClub(player, f);
        return player with
        {
            Family = f with
            {
                ClubAttended = true
            }
        };
    }

    private static bool DefaultClub(FamilyRecord f) =>
        f.ClubTopic is { Length: 0 } &&
        f.ClubReply is { Length: 0 } &&
        f.ClubReplyDay == 0 &&
        f.ClubMeetDay == 0 &&
        !f.ClubAttended;

    private static bool ValidClub(Duelist player, FamilyRecord f)
    {
        if (f.ClubTopic is null || f.ClubReply is null) return false;
        if (!HasClubWindow(player, f) || f.ClubTopic.Length == 0 && f.ClubMeetDay == 0)
            return DefaultClub(f);

        if (!IsTopic(f.ClubTopic)) return false;
        if (f.JoinedWeek == 0 && f.ClubTopic != InnateTopic(f.Choice)) return false;
        if (SeasonOf(player.Day) == SeasonOf(f.StartDay + 7) &&
            f.ClubTopic != InnateTopic(f.Choice) &&
            TopicCount(f, f.ClubTopic, previous: false) == 0)
            return false;

        long maxMeetDay = Math.Max((long)player.Day, f.StartDay + 26L) + 21L;
        if ((long)f.ClubMeetDay < f.StartDay + 26L || f.ClubMeetDay > maxMeetDay || Weekday(f.ClubMeetDay) != 6)
            return false;
        if (HasFamilySlotAt(f, f.ClubMeetDay, Afternoon)) return false;

        if (f.ClubReply.Length == 0)
        {
            if (f.ClubReplyDay != 0) return false;
        }
        else
        {
            if (f.ClubReply is not ("encourage" or "listen")) return false;
            if ((long)f.ClubReplyDay < f.StartDay + 21L ||
                f.ClubReplyDay > player.Day ||
                f.ClubReplyDay > f.ClubMeetDay)
                return false;
        }

        if (f.ClubAttended)
        {
            if (!Reached(player, f.ClubMeetDay, Afternoon)) return false;
            if (HasRivalBooking(player, f.ClubMeetDay, Afternoon)) return false;
        }
        else if (Passed(player, f.ClubMeetDay, Afternoon) && HasRivalBooking(player, f.ClubMeetDay, Afternoon))
        {
            return false;
        }

        return true;
    }
}
