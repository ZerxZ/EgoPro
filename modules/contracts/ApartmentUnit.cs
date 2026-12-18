using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>涂山公寓可出租房源。Rent 为每晚 DP，Nights 为一期租约的晚数。</summary>
public sealed record ApartmentUnit(int Suite, int Rent, int Nights)
{
    public const int OwnerSuite = 201;
    public const int BaseFloor = 2;
    public const int MaxFloor = 3;
    public const int RoomsPerFloor = 8;
    public const int MinSuite = 202;
    public const int MaxSuite = 308;
    public const int MaxRent = 999999;
    public const int MaxNights = 365;
    public const int ExpandFloorCost = 1_200;

    public static int FloorOf(int suite) => suite / 100;

    public static bool IsValidSuite(long suite) =>
        suite is >= MinSuite and <= MaxSuite && suite != OwnerSuite &&
        (suite / 100) is >= BaseFloor and <= MaxFloor &&
        (suite % 100) is >= 1 and <= RoomsPerFloor;
}

/// <summary>空房付费装修档位。确认后切换房间布景并提升该室后续默认新约的基准租金。</summary>
public sealed record SuiteRenovation(string Id, int Cost, int RentBonus, string Layout, string Light)
{
    public static ImmutableArray<SuiteRenovation> All { get; } =
    [
        new("wood", 180, 5, "bedroom2", "warm"),
        new("glass", 360, 10, "bedroom4", "cool"),
        new("stars", 600, 16, "bedroom6", "dusk")
    ];

    public static bool TryGet(string? id, out SuiteRenovation style)
    {
        foreach (var item in All)
        {
            if (item.Id == id)
            {
                style = item;
                return true;
            }
        }
        style = null!;
        return false;
    }

    public static int Bonus(string? id) => TryGet(id, out var style) ? style.RentBonus : 0;
}
