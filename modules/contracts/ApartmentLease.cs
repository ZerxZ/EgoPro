using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace EgoPro.Domain;

/// <summary>签约日计租，EndDay 为退房日，当晚不再计租；长期免租时 Rent 与 EndDay 均为 0。</summary>
public sealed record ApartmentLease(string Tenant, int StartDay, int Suite, int Rent, int EndDay)
{
    /// <summary>已预约的续租涨租价；null 表示续租仍沿用当前租金。</summary>
    public int? NextRent { get; init; }

    /// <summary>最近一次变更当期租金或切换免租/恢复收费的日期，用于校验未调租租约与昨夜收据一致。</summary>
    public int AdjustedDay { get; init; }

    [JsonIgnore]
    public bool IsFree => Rent == 0;
}

public sealed record ApartmentVacancy(int Suite, int Since);
public sealed record SuiteFinish(int Suite, string Style);
public sealed record RentReceipt(int Suite, string Tenant, int Rent, bool Expired)
{
    public int Shortfall { get; init; }
    [JsonIgnore] public int Paid => Rent - Shortfall;
}

public sealed record ApartmentBook(ImmutableArray<ApartmentLease> Leases, ImmutableArray<ApartmentVacancy> Vacancies,
    ImmutableArray<RentReceipt> Yesterday, long Collected)
{
    /// <summary>整栋默认每晚租金；null 表示沿用房源配置，0 表示默认长期免租。</summary>
    public int? DefaultRent { get; init; }

    /// <summary>已扩建的额外楼层数（0 表示仅开放 2F，1 表示已扩建至 3F）。</summary>
    public int ExpandedFloors { get; init; }

    /// <summary>按房号保存的空房付费装修风格，不修改已签租约。</summary>
    public ImmutableArray<SuiteFinish> Renovations { get; init; } = [];

    // 欠租随住户保留，换房、退租和转免租不会改写旧账。
    public ImmutableDictionary<string, long> Arrears { get; init; } = ImmutableDictionary<string, long>.Empty;

    public static ApartmentBook Empty { get; } = new([], [], [], 0);
}
