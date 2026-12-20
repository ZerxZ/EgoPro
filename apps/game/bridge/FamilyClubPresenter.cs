using EgoPro.Domain;
using EgoPro.World;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class FamilyClubPresenter
{
    private const int Afternoon = 840;

    internal static Map Visitor(StoryPack pack, PackFiles files, FamilyView family, FamilyClubView club) => new()
    {
        ["id"] = "family_daughter", ["name"] = family.Name, ["club"] = true,
        ["portrait"] = files.Portrait("family_daughter", club.Memory == "seen" ? "proud" : "excited"),
        ["event"] = pack.Texts[club.Memory == "seen" ? "club.read" : "club.attend"],
        ["on_duty"] = false, ["done"] = false, ["change"] = 0, ["available"] = true
    };

    internal static Map Show(StoryPack pack, Duelist player, PackFiles files, FamilyView family, FamilyClubView club,
        PublicOuting[] upcoming, Items outings)
    {
        string cafe = EstatePresenter.Place(pack, player, "cafe");
        string time = DistrictPresenter.Clock(Afternoon);
        int originalDay = player.Family?.ClubMeetDay ?? 0;
        if (club.Stage != "published" && club.MeetDay < player.Day + 30L)
        {
            // 只插入有文案的已显示活动之间，不能用翻译后的日期或标题排序。
            int index = upcoming.Count(e => (e.Day < club.MeetDay || e.Day == club.MeetDay && e.Minute <= Afternoon)
                && pack.Texts.ContainsKey("out_event." + e.Scene));
            outings.Insert(index, new Map
            {
                ["id"] = "paper_club", ["title"] = pack.Texts["out_event.paper_club"],
                ["day"] = club.MeetDay, ["weekday"] = pack.Texts["district.weekday_6"],
                ["when"] = time, ["place"] = "cafe", ["place_name"] = cafe,
                ["background"] = DistrictPresenter.Background(files, "cafe"), ["people"] = new Items
                {
                    new Map { ["name"] = family.Name, ["portrait"] = files.Portrait("family_daughter", "happy") },
                    new Map { ["name"] = pack.Texts["club.friend"], ["portrait"] = "" }
                },
                ["now"] = club.Stage is "meeting" or "witnessed", ["here"] = player.Clock.Place == "cafe",
                ["delayed"] = club.MeetDay != family.StartDay + 26
            });
        }
        return new Map
        {
            ["topic"] = club.Topic, ["reply"] = club.Reply, ["reply_day"] = club.ReplyDay,
            ["meet_day"] = club.MeetDay, ["when"] = time, ["place"] = cafe,
            ["original_day"] = originalDay > 0 && originalDay < club.MeetDay ? originalDay : 0,
            ["stage"] = club.Stage, ["memory"] = club.Memory, ["here"] = club.Here,
            ["can_reply"] = club.CanReply, ["can_attend"] = club.CanAttend
        };
    }
}
