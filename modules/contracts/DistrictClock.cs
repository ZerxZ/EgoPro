using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>日期取决斗者的 Day。只保存本人位置和时刻，居民位置由日历重建。</summary>
public sealed record DistrictClock(string Place = "home", int Minute = 540)
{
    public int Building { get; init; }
    public static ImmutableArray<int> Periods { get; } = [540, 840, 1080];
}
