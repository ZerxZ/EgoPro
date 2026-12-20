using EgoPro.Domain;
using EgoPro.Profiles;

namespace EgoPro.World;

internal static partial class FamilyStory
{
    private const int Afternoon = 840;
    private const int Evening = 1080;

    public static FamilyView Project(
        Duelist player,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (player.Family is not { } f)
            return new("", "", "off", "", "", "", "", "", 0, AtLounge(player) ? ["start"] : []);

        string stage = StageOf(player, f);
        string outcome = f.Outcome == "repair" ? "missed" : f.Outcome;
        string memory = MemoryOf(player, f);
        var life = HasLife(player, f) ? ProjectLife(player, f) : null;
        var firstCard = life != null ? ProjectFirstCard(player, f, life, starterMain, isPackageMain) : null;
        var deck = life != null ? ProjectDeck(player, f, life, resolveDeck) : null;
        var club = life != null ? ProjectClub(player, f, life) : null;
        return new(f.Name, f.Address, stage, f.Choice, f.Reply, outcome, f.Meeting, memory, f.StartDay,
            ActionsFor(player, f, stage, life), life, firstCard, deck, club);
    }

    public static Duelist Act(
        Duelist player,
        string input,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (string.IsNullOrEmpty(input)) throw new CampaignException("error.intent");
        if (input == "start" || input.StartsWith("start|", StringComparison.Ordinal))
            return Start(player, input);

        var f = player.Family ?? throw new CampaignException("error.intent");
        if (input is "join_art" or "join_play" or "join_voice")
            return JoinLife(player, EnsureClub(player, f), input);
        if (input == "first_card" || input.StartsWith("first_card|", StringComparison.Ordinal))
            return ShareFirstCard(player, EnsureClub(player, f), input, starterMain, isPackageMain);
        if (input == "deck_advice" || input.StartsWith("deck_advice|", StringComparison.Ordinal))
            return AdviseDeck(player, EnsureClub(player, f), input, resolveDeck);
        if (input == "club_reply" || input.StartsWith("club_reply|", StringComparison.Ordinal))
            return ReplyClub(player, f, input);
        if (input == "club_attend" || input.StartsWith("club_attend|", StringComparison.Ordinal))
            return AttendClub(player, f, input);

        string stage = StageOf(player, f);
        return input switch
        {
            "draw" or "demo" or "listen" => ChooseBreakfast(player, f, stage, input),
            "accept" or "reschedule" or "reschedule_sat" => Book(player, f, stage, input),
            "decline" => Decline(player, f, stage),
            "attend" or "spectate" => Attend(player, f, stage, input),
            "apologize" => Apologize(player, EnsureClub(player, f), stage),
            "repair" => Repair(player, EnsureClub(player, f), stage),
            _ => throw new CampaignException("error.intent")
        };
    }

    public static Duelist ClosePeriod(Duelist player)
    {
        if (player.Family is not { } f) return player;
        f = EnsureClub(player, f, closingPeriod: true);
        if (f.Due(player.Day, player.Clock.Minute))
            f = f with { Outcome = "missed" };
        else if (f.Choice.Length > 0 && f.Reply.Length == 0 && f.Outcome.Length == 0 &&
            player.Day == f.StartDay + 4 && player.Clock.Minute == Evening)
            f = f with { Outcome = "ignored" };
        return f == player.Family ? player : player with { Family = f };
    }

    public static Duelist NextDay(Duelist player)
    {
        if (player.Family is not { } f) return player;
        if (f.Choice.Length == 0 && player.Day > f.StartDay)
            return player with { Family = f with { StartDay = NextMonday(player.Day) } };
        if (f.Choice.Length > 0 && f.Reply.Length == 0 && f.Outcome.Length == 0 && player.Day >= f.StartDay + 5)
            f = f with { Outcome = "ignored" };
        else if (f.Outcome is "" or "repair" && f.MeetingDay > 0 && Passed(player, f.MeetingDay, f.MeetingMinute))
            f = f with { Outcome = "missed" };
        f = AdvanceLifeSeason(player, f);
        f = EnsureClub(player, f);
        return f == player.Family ? player : player with { Family = f };
    }

    public static bool Reserves(Duelist player, int day, int minute) =>
        player.Family is { MeetingDay: > 0 } f && f.MeetingDay == day && f.MeetingMinute == minute &&
        f.Outcome is "" or "repair" or "witnessed" or "spectate" or "repaired" or "missed";

    public static bool Valid(
        Duelist player,
        bool hasDistrict,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (player.Family is not { } f) return true;
        if (!hasDistrict) return false;
        if (!ValidLabel(f.Name) || !ValidLabel(f.Address)) return false;
        if (f.StartDay < 1 || f.StartDay > int.MaxValue - 6 || (f.StartDay - 1) % 7 != 0) return false;
        if ((long)f.StartDay - player.Day > 6) return false;

        if (f.Choice.Length == 0)
            return DefaultLife(f) && DefaultFirstCard(f) && DefaultDeck(f) && DefaultClub(f) &&
                player.Day <= f.StartDay && f.Reply.Length == 0 && f.Meeting.Length == 0 &&
                f.Outcome.Length == 0 && f.MeetingDay == 0 && f.MeetingMinute == 0;

        if (f.Choice is not ("draw" or "demo" or "listen") || player.Day < f.StartDay) return false;
        if (!ValidLife(player, f) || !ValidFirstCard(player, f, starterMain, isPackageMain) ||
            !ValidDeck(player, f, resolveDeck) || !ValidClub(player, f))
            return false;
        if (player.Day < f.StartDay + 2)
            return f.Reply.Length == 0 && f.Meeting.Length == 0 && f.Outcome.Length == 0 &&
                f.MeetingDay == 0 && f.MeetingMinute == 0;

        return f.Outcome switch
        {
            "" when f.Reply.Length == 0 => player.Day <= f.StartDay + 4 &&
                f.Meeting.Length == 0 && f.MeetingDay == 0 && f.MeetingMinute == 0,
            "ignored" => f.Reply.Length == 0 && player.Day >= f.StartDay + 5 &&
                f.Meeting.Length == 0 && f.MeetingDay == 0 && f.MeetingMinute == 0,
            "declined" => f.Reply == "decline" &&
                f.Meeting.Length == 0 && f.MeetingDay == 0 && f.MeetingMinute == 0,
            "" => ValidInitialSlot(f) && !Passed(player, f.MeetingDay, f.MeetingMinute) &&
                !HasRivalBooking(player, f.MeetingDay, f.MeetingMinute),
            "witnessed" or "spectate" => ValidInitialSlot(f) && Reached(player, f.MeetingDay, f.MeetingMinute) &&
                !HasRivalBooking(player, f.MeetingDay, f.MeetingMinute),
            "missed" => (ValidInitialSlot(f) || ValidRepairSlot(f)) && Passed(player, f.MeetingDay, f.MeetingMinute) &&
                !HasRivalBooking(player, f.MeetingDay, f.MeetingMinute),
            "repair" => ValidRepairSlot(f) && !Passed(player, f.MeetingDay, f.MeetingMinute) &&
                !HasRivalBooking(player, f.MeetingDay, f.MeetingMinute),
            "repaired" => ValidRepairSlot(f) && Reached(player, f.MeetingDay, f.MeetingMinute) &&
                !HasRivalBooking(player, f.MeetingDay, f.MeetingMinute),
            _ => false
        };
    }

    private static string StageOf(Duelist player, FamilyRecord f)
    {
        if (f.Choice.Length == 0)
            return player.Day < f.StartDay ? "waiting" : player.Day == f.StartDay ? "breakfast" : "waiting";
        if (player.Day < f.StartDay + 2) return "preparing";
        return f.Outcome switch
        {
            "" when f.Reply.Length == 0 => player.Day >= f.StartDay + 5 ? "memory" : "invitation",
            "" => Passed(player, f.MeetingDay, f.MeetingMinute) ? "missed" : "booked",
            "declined" => player.Day >= f.StartDay + 5 ? "memory" : "declined",
            "ignored" => "memory",
            "witnessed" or "spectate" => player.Day > f.MeetingDay && player.Day >= f.StartDay + 5
                ? "memory" : "attended",
            "missed" => "missed",
            "repair" => Passed(player, f.MeetingDay, f.MeetingMinute) ? "missed" : "repair",
            "repaired" => "repaired",
            _ => "memory"
        };
    }

    private static string MemoryOf(Duelist player, FamilyRecord f)
    {
        if (f.Choice.Length == 0 || player.Day < f.StartDay + 5) return "";
        return f.Outcome switch
        {
            "witnessed" => "witnessed",
            "spectate" => "spectate",
            "declined" or "ignored" => "hearsay",
            "" when f.Reply.Length == 0 => "hearsay",
            "missed" or "repair" or "repaired" => "missed",
            "" when Passed(player, f.MeetingDay, f.MeetingMinute) => "missed",
            _ => ""
        };
    }

    private static IReadOnlyList<string> ActionsFor(Duelist player, FamilyRecord f, string stage)
    {
        switch (stage)
        {
            case "breakfast":
                return AtKitchen(player) ? ["draw", "demo", "listen"] : [];
            case "invitation":
            case "booked":
            {
                var actions = new List<string>(6);
                if (stage == "booked" && player.Clock.Place == "shop" &&
                    player.Day == f.MeetingDay && player.Clock.Minute == f.MeetingMinute)
                {
                    actions.Add("attend");
                    actions.Add("spectate");
                }
                foreach (string option in new[] { "accept", "reschedule", "reschedule_sat" })
                {
                    var (slotId, _, day, minute) = InitialSlot(f.StartDay, option);
                    if (f.Meeting != slotId && !Passed(player, day, minute) && !HasRivalBooking(player, day, minute))
                        actions.Add(option);
                }
                actions.Add("decline");
                return actions;
            }
            case "missed":
                return CanScheduleRepair(player) ? ["apologize"] : [];
            case "repair":
                return player.Clock.Place == "shop" &&
                    player.Day == f.MeetingDay && player.Clock.Minute == f.MeetingMinute
                    ? ["repair"] : [];
            default:
                return [];
        }
    }

    private static Duelist Start(Duelist player, string input)
    {
        if (player.Family != null) throw new CampaignException("error.intent");
        var parts = input.Split('|');
        if (parts.Length != 3 || parts[0] != "start") throw new CampaignException("error.intent");
        if (!AtLounge(player)) throw new CampaignException("error.not_here");
        string name = NormalizeLabel(parts[1]);
        string address = NormalizeLabel(parts[2]);
        int startDay = NextMonday(player.Day);
        return player with { Family = new FamilyRecord(name, address, startDay) };
    }

    private static Duelist ChooseBreakfast(Duelist player, FamilyRecord f, string stage, string choice)
    {
        if (stage != "breakfast") throw new CampaignException("error.intent");
        if (!AtKitchen(player)) throw new CampaignException("error.not_here");
        return player with { Family = f with { Choice = choice } };
    }

    private static Duelist Book(Duelist player, FamilyRecord f, string stage, string option)
    {
        if (stage is not ("invitation" or "booked")) throw new CampaignException("error.intent");
        var (slotId, reply, day, minute) = InitialSlot(f.StartDay, option);
        if (f.Meeting == slotId || Passed(player, day, minute)) throw new CampaignException("error.intent");
        if (HasRivalBooking(player, day, minute)) throw new CampaignException("error.invite_busy");
        return player with
        {
            Family = f with
            {
                Reply = reply, Meeting = slotId, MeetingDay = day, MeetingMinute = minute, Outcome = ""
            }
        };
    }

    private static Duelist Decline(Duelist player, FamilyRecord f, string stage)
    {
        if (stage is not ("invitation" or "booked")) throw new CampaignException("error.intent");
        return player with
        {
            Family = f with
            {
                Reply = "decline", Meeting = "", MeetingDay = 0, MeetingMinute = 0, Outcome = "declined"
            }
        };
    }

    private static Duelist Attend(Duelist player, FamilyRecord f, string stage, string action)
    {
        if (stage != "booked" || player.Day != f.MeetingDay || player.Clock.Minute != f.MeetingMinute)
            throw new CampaignException("error.intent");
        if (player.Clock.Place != "shop") throw new CampaignException("error.not_here");
        string outcome = action == "spectate" ? "spectate" : "witnessed";
        return player with { Family = f with { Outcome = outcome } };
    }

    private static Duelist Apologize(Duelist player, FamilyRecord f, string stage)
    {
        if (stage != "missed") throw new CampaignException("error.intent");
        var (slotId, day, minute) = FindRepairSlot(player, f);
        return player with
        {
            Family = f with
            {
                Meeting = slotId, MeetingDay = day, MeetingMinute = minute, Outcome = "repair"
            }
        };
    }

    private static Duelist Repair(Duelist player, FamilyRecord f, string stage)
    {
        if (stage != "repair" || player.Day != f.MeetingDay || player.Clock.Minute != f.MeetingMinute)
            throw new CampaignException("error.intent");
        if (player.Clock.Place != "shop") throw new CampaignException("error.not_here");
        return player with { Family = f with { Outcome = "repaired" } };
    }

    private static (string Id, string Reply, int Day, int Minute) InitialSlot(int startDay, string option) => option switch
    {
        "accept" => ("fri18", "accept", startDay + 4, Evening),
        "reschedule" => ("fri14", "reschedule", startDay + 4, Afternoon),
        "reschedule_sat" => ("sat14", "reschedule", startDay + 5, Afternoon),
        _ => throw new CampaignException("error.intent")
    };

    private static bool ValidInitialSlot(FamilyRecord f) => (f.Reply, f.Meeting, f.MeetingDay - f.StartDay, f.MeetingMinute) is
        ("accept", "fri18", 4, Evening) or
        ("reschedule", "fri14", 4, Afternoon) or
        ("reschedule", "sat14", 5, Afternoon);

    private static bool ValidRepairSlot(FamilyRecord f) =>
        f.Reply is "accept" or "reschedule" && f.MeetingMinute == Afternoon && f.Meeting switch
        {
            "sat14" => f.MeetingDay >= f.StartDay + 5 && Weekday(f.MeetingDay) == 6,
            "sun14" => f.MeetingDay >= f.StartDay + 6 && Weekday(f.MeetingDay) == 7,
            _ => false
        };

    private static bool CanScheduleRepair(Duelist player) => player.Day <= int.MaxValue - 14;

    private static (string Id, int Day, int Minute) FindRepairSlot(Duelist player, FamilyRecord f)
    {
        int clubMeetDay = HasClubWindow(player, f) ? ResolveClubMeetDay(player, f) : 0;
        int firstDay = Math.Max(player.Day, f.StartDay + 5);
        for (int offset = 0; offset <= 14; offset++)
        {
            if (firstDay > int.MaxValue - offset) break;
            int day = firstDay + offset;
            int weekday = Weekday(day);
            if (weekday is not (6 or 7)) continue;
            if (day == clubMeetDay || Passed(player, day, Afternoon) || HasRivalBooking(player, day, Afternoon))
                continue;
            return (weekday == 6 ? "sat14" : "sun14", day, Afternoon);
        }
        throw new CampaignException("error.limit");
    }

    private static bool HasRivalBooking(Duelist player, int day, int minute)
    {
        var entries = day == player.Day ? player.Appointments
            : day == (long)player.Day + 1 ? player.Upcoming
            : day == player.Day - 1 ? player.Previous : [];
        return entries.Any(b => b.State != PracticeState.Declined && b.Minute == minute);
    }

    private static bool AtLounge(Duelist player) =>
        player.Clock.Place == "home" && player.Home.Room == "lounge";

    private static bool AtKitchen(Duelist player) =>
        player.Clock.Place == "home" && player.Home.Room == "kitchen";

    private static int Weekday(int day) => (day - 1) % 7 + 1;

    private static int NextMonday(int day)
    {
        int weekday = Weekday(day);
        int delta = weekday == 1 ? 0 : 8 - weekday;
        if (day > int.MaxValue - delta - 6) throw new CampaignException("error.limit");
        return day + delta;
    }

    private static bool Passed(Duelist player, int day, int minute) =>
        player.Day > day || player.Day == day && player.Clock.Minute > minute;

    private static bool Reached(Duelist player, int day, int minute) =>
        player.Day > day || player.Day == day && player.Clock.Minute >= minute;

    private static bool ValidLabel(string? value) =>
        value != null && !value.Contains('|') && DuelistName.Normalize(value) == value;

    private static string NormalizeLabel(string value)
    {
        if (value.Contains('|')) throw new CampaignException("error.name");
        return DuelistName.Normalize(value) ?? throw new CampaignException("error.name");
    }
}
