using EgoPro.Domain;
using EgoPro.Economy;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public void AtHome(string action, string id)
    {
        var before = RequireCurrent();
        if (_rules.District == null || before.Profile.Clock.Place != "home")
            throw new CampaignException("error.not_here");
        if (action is "home_invite" or "home_farewell" or "home_chat")
        {
            var updated = _rules.District.ChangeHousehold(before.Profile, action, id);
            if (updated != before.Profile) Select(_store.Write(updated, before));
            return;
        }
        if (action is "home_room" or "home_walk" && before.Profile.Housemates.Values.Contains(id))
            throw new CampaignException("error.occupied_room");
        var home = before.Profile.Home;
        var next = (action, id) switch
        {
            // 自宅快速移动不结算时段。拜访租户和空房预览不能通过这个入口进入 201。
            ("home_walk", _) when HomeDay.Positions.Contains(id) => home with { Room = id },
            ("home_room", _) when home.CanEnter(id) => home with { Room = id },
            ("home_do", "claim") when HomeDay.Bedrooms.Contains(home.Room) => home with { Bedroom = home.Room },
            ("home_do", "wash") when home.Room == "bath" => home with { Washed = true },
            ("home_do", "bathe") when home.Room == "bath" => home with { Washed = true, Bathed = true },
            ("home_do", "toast" or "soup") when home is { Room: "kitchen", Breakfast: false } => home with { Breakfast = true, Recipe = id },
            ("home_do", "brew") when home is { Room: "kitchen", Cocoa: "empty" } => home with { Cocoa = "packed" },
            _ => throw new CampaignException("error.intent")
        };
        if (next != home) Select(_store.Write(before.Profile with { Home = next }, before));
    }

    public void DecorateRoom(string room, RoomDesign design)
    {
        var before = RequireCurrent();
        var player = before.Profile;
        if (_rules.District == null || player.Clock.Place != "home" || player.Home.Room != room)
            throw new CampaignException("error.not_here");
        var normalized = _rules.NormalizeRoom(player, room, design) ?? throw new CampaignException("error.intent");
        var designs = normalized.IsDefault()
            ? player.RoomDesigns.Remove(room)
            : player.RoomDesigns.SetItem(room, normalized);
        if (designs != player.RoomDesigns) Select(_store.Write(player with { RoomDesigns = designs }, before));
    }

    public bool CanRenew(ApartmentLease lease) => _rules.Rent.CanRenew(RequireCurrent().Profile, lease);

    public void ChangeLease(string action, string tenant, int suite, long target = 0, int building = 0)
    {
        var before = RequireCurrent();
        if (action is "housing_invite" or "housing_invite_free" && before.Profile.Housemates.ContainsKey(tenant))
            throw new CampaignException("error.occupied_room");
        bool atOffice = before.Profile.Clock.Place == "apartment";
        bool settlement = action is "housing_collect" or "housing_waive";
        bool atStore = action == "housing_venue" && before.Profile.Clock.Place == "shop";
        if (building != 0 && action is not ("housing_enter" or "housing_annex" or "housing_relocate"))
            throw new CampaignException("error.intent");
        if (_rules.District == null || !atOffice && !settlement && !atStore)
            throw new CampaignException("error.intent");
        if ((!atOffice && !atStore || action is "housing_resume" or "housing_collect") &&
            !_rules.District.At(before.Profile).CanMeetForRent(before.Profile, tenant))
            throw new CampaignException("error.not_here");
        var updated = action switch
        {
            "housing_collect" or "housing_waive" when suite == 0 =>
                RentAccounts.Settle(before.Profile, tenant, target, action == "housing_waive"),
            _ when target is >= 0 and <= int.MaxValue =>
                _rules.Rent.Change(before.Profile, action, tenant, suite, (int)target, building),
            _ => throw new CampaignException("error.intent")
        };
        Select(_store.Write(updated, before));
    }
}
