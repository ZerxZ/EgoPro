using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace EgoPro.Domain;

// 每人只存最近一次交谈和累计次数。搬离不会抹去共同经历。
public sealed record HomeMemory(int Visits, int Day, int Minute, string Room)
{
    public bool IsCurrent(Duelist player) => Day == player.Day && Minute == player.Clock.Minute;
}

/// <summary>当日居家状态。进入新的日历日才恢复卧室和餐点，来回进门不会重置。</summary>
public sealed record HomeDay
{
    public static ImmutableArray<string> Bedrooms { get; } =
        ["bedroom", "bedroom2", "bedroom3", "bedroom4", "bedroom5", "bedroom6"];

    // 走廊有面向卧室和公共区的两个落点，共用一个时段，不额外计作住房。
    public static ImmutableArray<string> Positions { get; } =
        [.. Bedrooms, "corridor", "entry", "bath", "kitchen", "cards", "lounge"];

    public string Bedroom { get; init; } = "bedroom";

    public string Room { get; init; } = "bedroom";
    public bool Washed { get; init; }
    public bool Bathed { get; init; }
    public bool Breakfast { get; init; }
    public string Recipe { get; init; } = "toast";
    public string Cocoa { get; init; } = "empty";

    [JsonIgnore]
    public bool Valid => Bedrooms.Contains(Bedroom) && Positions.Contains(Room) && (!Bathed || Washed)
        && Recipe is "toast" or "soup"
        && Cocoa is "empty" or "packed" or "shared";

    public HomeDay NextMorning() => new() { Room = Bedroom, Bedroom = Bedroom };

    public bool CanEnter(string destination) => Room switch
    {
        "corridor" => destination == "entry" || Bedrooms.Contains(destination),
        "entry" => destination is "corridor" or "bath" or "kitchen" or "cards" or "lounge",
        "kitchen" => destination is "entry" or "lounge",
        "lounge" => destination is "entry" or "kitchen",
        "cards" or "bath" => destination == "entry",
        _ => Bedrooms.Contains(Room) && destination == "corridor"
    };

    public bool CanShare(Activity activity) => Cocoa == "packed" && activity.Accepts == "cocoa";
    public int Price(Activity activity) => CanShare(activity) ? 0 : activity.DpChange;
    public HomeDay UseGift(Activity activity) => CanShare(activity) ? this with { Cocoa = "shared" } : this;
}
