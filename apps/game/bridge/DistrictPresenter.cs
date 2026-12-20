using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.World;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>同一次日历投影同时驱动地点预览和现场人物。预览不移动角色。</summary>
internal static class DistrictPresenter
{
    private static readonly string[] DaughterExpressions =
    [
        "smile", "happy", "excited", "serious", "confident", "proud", "smirk", "blush",
        "shy", "flustered", "surprised", "shocked", "sad", "annoyed", "angry"
    ];

    internal static void Write(Map result, Prologue run, PackFiles files)
    {
        if (run.Neighborhood is not { } district || run.Current is not { } player) return;
        var places = new Items();
        var shopInquiries = run.ShopInquiries;
        var inquiriesByBuyer = shopInquiries.ToDictionary(v => v.Item.Buyer, StringComparer.Ordinal);
        List<string> placesInOrder = district.Applicants.IsEmpty && player.Housemates.IsEmpty && run.Pack.Neighbors.Count == 0
            ? ["home", "shop", "street"] : ["home", "apartment", "shop", "street"];
        foreach (var extra in new[] { "harbor", "cafe" })
            if (run.Pack.Outings.Any(e => e.Place == extra)) placesInOrder.Add(extra);
        var upcoming = run.Outings.ToArray();
        var family = run.Family;
        var club = placesInOrder.Contains("cafe") && run.Pack.Texts.ContainsKey("life.tab.club") ? family?.Club : null;
        foreach (var id in placesInOrder)
        {
            var people = new Items();
            if (id == "cafe" && club is { Stage: "meeting" or "witnessed" })
                people.Add(FamilyClubPresenter.Visitor(run.Pack, files, family!, club));
            foreach (var visitor in district.Visitors.Where(v => v.Place == id))
            {
                // 普通租户从房门和对账页联系，不借用剧情角色的立绘或动作。
                if (run.Pack.Neighbors.ContainsKey(visitor.Id)) continue;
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
                ["id"] = id, ["name"] = id == "apartment" ? BuildingPresenter.Name(run.Pack, player, player.Clock.Building)
                    : EstatePresenter.Place(run.Pack, player, id), ["people"] = people,
                ["background"] = Background(files, id)
            });
        }
        var prints = RoomDesignPresenter.Prints(run);
        var memories = RoomDesignPresenter.Keepsakes(run, family, club);
        var invitations = new Items();
        foreach (var invitation in district.Invitations)
            invitations.Add(PracticePresenter.Show(invitation, player, run.Pack, files));
        var outings = Outings(run.Pack, player, files, upcoming);
        if (family != null && run.Pack.Texts.ContainsKey("link.title"))
        {
            var household = new Map
            {
                ["name"] = family.Name, ["address"] = family.Address, ["stage"] = family.Stage,
                ["portrait"] = files.Portrait("family_daughter", "normal"),
                ["choice"] = family.Choice, ["reply"] = family.Reply, ["meeting"] = family.Meeting,
                ["outcome"] = family.Outcome, ["memory"] = family.Memory, ["start_day"] = family.StartDay,
                ["meeting_day"] = player.Family?.MeetingDay ?? 0,
                ["weekday"] = player.Family is { MeetingDay: > 0 } plan
                    ? run.Pack.Texts[$"district.weekday_{(plan.MeetingDay - 1) % 7 + 1}"] : "",
                ["when"] = player.Family is { MeetingMinute: > 0 } slot ? Clock(slot.MeetingMinute) : "",
                ["due"] = player.Family?.Due(player.Day, player.Clock.Minute) == true,
                ["actions"] = new Godot.Collections.Array<string>(family.Actions)
            };
            if (family.Stage != "off")
            {
                var portraits = new Map();
                foreach (var expression in DaughterExpressions)
                    portraits[expression] = files.Portrait("family_daughter", expression);
                household["portraits"] = portraits;
            }
            if (family.Life is { } life)
            {
                household["life"] = new Map
                {
                    ["week"] = life.Week, ["location"] = life.Location, ["here"] = life.Here,
                    ["next_location"] = life.NextLocation, ["next_day"] = life.NextDay,
                    ["next_time"] = Clock(life.NextMinute), ["topic"] = life.Topic,
                    ["joined"] = life.Joined, ["interest"] = life.Interest,
                    ["season"] = life.Season, ["art"] = life.Art, ["play"] = life.Play, ["voice"] = life.Voice,
                    ["previous_season"] = life.PreviousSeason, ["previous_art"] = life.PreviousArt,
                    ["previous_play"] = life.PreviousPlay, ["previous_voice"] = life.PreviousVoice
                };
                if (family.FirstCard is { } first && run.Pack.Texts.ContainsKey("life.tab.card"))
                {
                    var entry = new Map { ["day"] = first.Day, ["can_share"] = first.CanShare };
                    if (first.CanShare || first.Day > 0)
                    {
                        var hand = new Items();
                        foreach (int code in first.Hand)
                            hand.Add(CardPreview.Show(run, code));
                        entry["hand"] = hand;
                        entry["code"] = first.Code;
                        entry["title"] = run.Cards[first.Code].Name;
                        entry["reason"] = first.Reason;
                        entry["reply"] = first.Reply;
                        entry["starter"] = first.Starter;
                    }
                    household["first_card"] = entry;
                    if (family.Deck is { } deck && run.Pack.Texts.ContainsKey("life.tab.deck"))
                        household["deck"] = FamilyDeckPresenter.Notebook(run, deck);
                }
            }
            if (club != null)
                household["club"] = FamilyClubPresenter.Show(run.Pack, player, files, family, club, upcoming, outings);
            result["family"] = household;
        }
        result["district"] = new Map
        {
            ["outings"] = outings,
            ["invites"] = invitations,
            ["invite"] = invitations.Count > 0 ? invitations[0].AsGodotDictionary() : new Map(),
            ["home"] = new Map
            {
                ["housemates"] = HousematePresenter.Show(run.Pack, player, district, files),
                ["room"] = player.Home.Room, ["washed"] = player.Home.Washed, ["bathed"] = player.Home.Bathed,
                ["meal"] = player.Home.Breakfast ? player.Home.Recipe : "",
                ["cocoa"] = player.Home.Cocoa, ["bedroom"] = player.Home.Bedroom,
                ["bedrooms"] = new Godot.Collections.Array<string>(HomeDay.Bedrooms),
                ["prints"] = prints, ["memories"] = memories, ["designs"] = RoomDesignPresenter.Show(player, prints, memories)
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
