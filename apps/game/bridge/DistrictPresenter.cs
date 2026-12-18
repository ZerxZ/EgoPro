using EgoPro.Domain;
using EgoPro.Journey;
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
        string? buyer = run.InquiringVisitor;
        string[] placesInOrder = district.Applicants.IsEmpty
            ? ["home", "shop", "street"] : ["home", "apartment", "shop", "street"];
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
                people.Add(new Map
                {
                    ["id"] = visitor.Id,
                    ["inquiry"] = visitor.Id == buyer,
                    ["name"] = rival?.Name ?? resident?.Name ?? run.Pack.Texts["counter.guest"],
                    ["portrait"] = files.Portrait(portrait, expression),
                    ["event"] = meeting ? run.Pack.Texts["invite.meet"] : visitor.OnDuty ? run.Pack.Texts["district.on_duty"]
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
                ["id"] = id, ["name"] = run.Pack.Texts["district." + id], ["people"] = people,
                ["background"] = id switch
                {
                    "home" => files.StageBackground("shop")!,
                    "apartment" => files.StageBackground("harbor")!,
                    "shop" => files.StageBackground("card_shop")!,
                    _ => PackFiles.Root + "art/scenes/academy.jpg"
                }
            });
        }
        var prints = RoomDesignPresenter.Prints(run);
        result["district"] = new Map
        {
            ["invite"] = PracticePresenter.Show(district.Invite, player, run.Pack, files),
            ["home"] = new Map
            {
                ["room"] = player.Home.Room, ["washed"] = player.Home.Washed, ["bathed"] = player.Home.Bathed,
                ["meal"] = player.Home.Breakfast ? player.Home.Recipe : "",
                ["cocoa"] = player.Home.Cocoa, ["bedroom"] = player.Home.Bedroom,
                ["bedrooms"] = new Godot.Collections.Array<string>(HomeDay.Bedrooms),
                ["prints"] = prints, ["designs"] = RoomDesignPresenter.Show(player, prints)
            },
            ["place"] = district.Place, ["places"] = places, ["time"] = Clock(district.Minute),
            ["housing"] = HousingPresenter.Show(run, player, district, files),
            ["till"] = ShopJournalPresenter.Summary(player),
            ["weekday"] = run.Pack.Texts[$"district.weekday_{district.Weekday}"],
            ["next"] = district.NextMinute is int next ? Clock(next) : ""
        };
    }

    internal static string Clock(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
