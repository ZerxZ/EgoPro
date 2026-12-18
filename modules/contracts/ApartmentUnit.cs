namespace EgoPro.Domain;

/// <summary>涂山公寓可出租房源。Rent 为每晚 DP，Nights 为一期租约的晚数。</summary>
public sealed record ApartmentUnit(int Suite, int Rent, int Nights)
{
    public const int MinSuite = 202;
    public const int MaxSuite = 208;
    public const int MaxRent = 999999;
    public const int MaxNights = 365;
}
