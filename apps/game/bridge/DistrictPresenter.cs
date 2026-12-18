using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.World;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>同一次日历投影同时驱动地点预览和现场人物。预览不移动角色。</summary>
internal static class DistrictPresenter
{
    internal static void Write(Map result, Prologue run, PackFiles files)
    {
        if (run.Neighborhood is not { } district || run.Current is not { } player) return;
        var places = new Items();
        var shopInquiries = run.ShopInquiries;
        var inquiriesByBuyer = shopInquiries.ToDictionary(v => v.Item.Buyer, StringComparer.Ordinal);
        List<string> placesInOrder = district.Applicants.IsEmpty && player.Housemates.IsEmpty
            ? ["home", "shop", "street"] : ["home", "apartment", "shop", "street"];
        foreach (var extra in new[] { "harbor", "cafe" })
            if (run.Pack.Outings.Any(e => e.Place == extra)) placesInOrder.Add(extra);
        var upcoming = run.Outings.ToArray();
        foreach (var id in placesInOrder)
        {
            var people = new Items();
            foreach (var visitor in district.Visitors.Where(v => v.Place == id))
            {
                var rival = run.Pack.Rivals.FirstOrDefault(r => r.Id == visitor.Id);
                var resident = run.Pack.Residents.FirstOrDefault(r => r.Id == visitor.Id);
                var activity = run.Pack.Activities.FirstOrDefault(a => a.Id == visitor.Activity);
                bool done = activity != null && player.CompletedToday.Contains(activity.Id);
                bool shopping = run.CanServe(visitor);
                bool meeting = district.Invite is { } invite && invite.RivalId == visitor.Id && invite.Due(player.Clock);
                if (meeting) activity = null;
                var portrait = rival?.Portrait ?? resident?.Portrait ?? visitor.Id;
                string expression = done ? "normal" : portrait switch
                {
                    "hayate" => "confident",
                    "harbor_collector" => "happy",
                    _ => "normal"
                };
                var ask = id == "shop" && run.CanInquire(visitor.Id) ? inquiriesByBuyer.GetValueOrDefault(visitor.Id) : null;
                people.Add(new Map
                {
                    ["id"] = visitor.Id,
                    ["inquiry"] = ask != null,
                    ["inquiry_recorded"] = ask?.Recorded == true,
                    ["inquiry_arrived"] = ask?.Arrived == true,
                    ["rent_offer"] = id != "apartment" && district.CanMeetForRent(player, visitor.Id),
                    ["name"] = rival?.Name ?? resident?.Name ?? run.Pack.Texts["counter.guest"],
                    ["portrait"] = files.Portrait(portrait, expression),
                    ["event"] = visitor.Practicing ? run.Pack.Texts.GetValueOrDefault(
                        $"out_event.{visitor.Scene}.{visitor.Id}", run.Pack.Texts["invite.listen"])
                        : meeting ? run.Pack.Texts["invite.meet"] : visitor.OnDuty ? run.Pack.Texts["district.on_duty"]
                        : activity?.Title ?? (shopping ? run.Pack.Texts["district.counter"]
                        : visitor.Scene != null ? run.Pack.Texts["district.talk"] : ""),
                    ["change"] = activity != null ? player.Home.Price(activity) : 0,
                    ["gift"] = activity != null && player.Home.CanShare(activity),
                    ["until"] = activity is { UsesPeriod: true } && district.NextMinute is int end ? Clock(end) : "",
                    ["done"] = !meeting && done,
                    ["on_duty"] = visitor.OnDuty,
                    ["available"] = !visitor.OnDuty && (meeting || shopping || visitor.Scene != null ||
                        activity != null && !done && run.CanAfford(activity))
                });
            }
            places.Add(new Map
            {
                ["id"] = id, ["name"] = EstatePresenter.Place(run.Pack, player, id), ["people"] = people,
                ["background"] = Background(files, id)
            });
        }
        var prints = RoomDesignPresenter.Prints(run);
        var invitations = new Items();
        foreach (var invitation in district.Invitations)
            invitations.Add(PracticePresenter.Show(invitation, player, run.Pack, files));
        result["district"] = new Map
        {
            ["outings"] = Outings(run.Pack, player, files, upcoming),
            ["invites"] = invitations,
            ["invite"] = invitations.Count > 0 ? invitations[0].AsGodotDictionary() : new Map(),
            ["home"] = new Map
            {
                ["housemates"] = HousematePresenter.Show(run.Pack, player, district, files),
                ["room"] = player.Home.Room, ["washed"] = player.Home.Washed, ["bathed"] = player.Home.Bathed,
                ["meal"] = player.Home.Breakfast ? player.Home.Recipe : "",
                ["cocoa"] = player.Home.Cocoa, ["bedroom"] = player.Home.Bedroom,
                ["bedrooms"] = new Godot.Collections.Array<string>(HomeDay.Bedrooms),
                ["prints"] = prints, ["designs"] = RoomDesignPresenter.Show(player, prints)
            },
            ["place"] = district.Place, ["places"] = places, ["time"] = Clock(district.Minute),
            ["housing"] = HousingPresenter.Show(run, player, district, files),
            ["till"] = ShopJournalPresenter.Summary(player),
            ["arrivals"] = InquiryPresenter.Summary(shopInquiries),
            ["weekday"] = run.Pack.Texts[$"district.weekday_{district.Weekday}"],
            ["next"] = district.NextMinute is int next ? Clock(next) : ""
        };
    }

    internal static string Background(PackFiles files, string place) => place switch
    {
        "home" => files.StageBackground("shop")!,
        "apartment" => files.StageBackground("harbor")!,
        "shop" => files.StageBackground("card_shop")!,
        "harbor" => files.StageBackground("old_pier")!,
        "cafe" => files.StageBackground("star_cafe")!,
        _ => PackFiles.Root + "art/scenes/academy.jpg"
    };

    private static Items Outings(StoryPack pack, Duelist player, PackFiles files, PublicOuting[] upcoming)
    {
        var list = new Items();
        var faces = new Dictionary<string, Map>();
        var backgrounds = new Dictionary<string, string>();
        foreach (var outing in upcoming)
        {
            if (!pack.Texts.TryGetValue("out_event." + outing.Scene, out string? title)) continue;
            var people = new Items();
            foreach (var id in outing.Members)
            {
                if (!faces.TryGetValue(id, out var face))
                {
                    var rival = pack.Rivals.Single(r => r.Id == id);
                    faces[id] = face = new Map { ["name"] = rival.Name, ["portrait"] = files.Portrait(rival.Portrait, "smile") };
                }
                people.Add(face);
            }
            if (!backgrounds.TryGetValue(outing.Place, out var backdrop))
                backgrounds[outing.Place] = backdrop = Background(files, outing.Place);
            list.Add(new Map
            {
                ["id"] = outing.Scene, ["title"] = title, ["day"] = outing.Day, ["speaker"] = outing.Members[0],
                ["witnessed"] = player.OutingMemories.GetValueOrDefault(outing.Scene) is { Witnessed: true } seen &&
                    seen.Day == outing.Day && seen.Minute == outing.Minute,
                ["weekday"] = pack.Texts[$"district.weekday_{(outing.Day - 1) % 7 + 1}"],
                ["when"] = Clock(outing.Minute), ["place"] = outing.Place,
                ["place_name"] = EstatePresenter.Place(pack, player, outing.Place),
                ["background"] = backdrop, ["people"] = people,
                ["now"] = outing.Day == player.Day && outing.Minute == player.Clock.Minute,
                ["here"] = player.Clock.Place == outing.Place, ["delayed"] = outing.Delayed
            });
        }
        return list;
    }

    internal static string Clock(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
