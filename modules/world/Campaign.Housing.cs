using EgoPro.Domain;

namespace EgoPro.World;

public sealed partial class Campaign
{
    public void AtHome(string action, string id)
    {
        var before = RequireCurrent();
        if (_rules.District == null || before.Profile.Clock.Place != "home")
            throw new CampaignException("error.not_here");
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

    public void ChangeLease(string action, string tenant, int suite, int target = 0)
    {
        var before = RequireCurrent();
        if (_rules.District == null || before.Profile.Clock.Place != "apartment")
            throw new CampaignException("error.intent");
        var updated = _rules.Rent.Change(before.Profile, action, tenant, suite, target);
        Select(_store.Write(updated, before));
    }
}
