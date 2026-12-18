using System.Collections.Immutable;

namespace EgoPro.Domain;

public enum DisplayTier { Low, Market, Premium }

/// <summary>陈列时冻结参考价，店主选择档位。同号的卡在同一批陈列中共享参考价。</summary>
public sealed record DisplaySlot(int Slot, int Code, DisplayTier Tier, int Market, int Price);

/// <summary>每个卡号一行累计销售，最后成交日限制当天重复接客。</summary>
public sealed record DisplaySale(int Code, int Count, long Revenue, int LastSaleDay);

public sealed record Showcase(ImmutableArray<DisplaySlot> Slots, ImmutableArray<DisplaySale> Sales, long Sold, long Revenue)
{
    public const int Capacity = 999;
    public static Showcase Empty { get; } = new([], [], 0, 0);
}
