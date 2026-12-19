using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace EgoPro.Domain;

/// <summary>签约日计租，EndDay 为退房日，当晚不再计租；长期免租时 Rent 与 EndDay 均为 0。</summary>
public sealed record ApartmentLease(string Tenant, int StartDay, int Suite, int Rent, int EndDay, int Building = 0)
{
    /// <summary>已预约的续租涨租价；null 表示续租仍沿用当前租金。</summary>
    public int? NextRent { get; init; }

    /// <summary>最近一次变更当期租金或切换免租/恢复收费的日期，用于校验未调租租约与昨夜收据一致。</summary>
    public int AdjustedDay { get; init; }

    [JsonIgnore]
    public bool IsFree => Rent == 0;
}

public sealed record ApartmentVacancy(int Suite, int Since, int Building = 0);
public sealed record SuiteFinish(int Suite, string Style, int Building = 0);
public sealed record RentReceipt(int Suite, string Tenant, int Rent, bool Expired, int Building = 0)
{
    public int Shortfall { get; init; }
    [JsonIgnore] public int Paid => Rent - Shortfall;
}

/// <summary>主楼编号为 0。附楼按落成顺序从 1 编号，不用招牌或房号推断楼栋。</summary>
public sealed record ResidentialAnnex(int BuiltDay, int? DefaultRent = null)
{
    public const int Limit = 20;
    public static bool Contains(long suite) => suite is >= 201 and <= 208;
    public static int Price(int existing) => existing is >= 0 and < Limit ? 1200 + existing * 500 : 0;
}

public sealed record PublicVenue(string Id, int Cost, int BaseIncome, int PerTenant)
{
    public int Income(int households) => BaseIncome + Math.Min(households, 60) * PerTenant;
}

public sealed record VenueLease(string Id, int Day, int Yesterday = 0);

public sealed record ApartmentBook(ImmutableArray<ApartmentLease> Leases, ImmutableArray<ApartmentVacancy> Vacancies,
    ImmutableArray<RentReceipt> Yesterday, long Collected)
{
    public ImmutableArray<ResidentialAnnex> Annexes { get; init; } = [];
    public ImmutableArray<VenueLease> Venues { get; init; } = [];
    public bool HasBuilding(int building) => building >= 0 && building <= Annexes.Length;
    public int Opened(int building) => building == 0 ? 1 : Annexes[building - 1].BuiltDay;
    public int? Rate(int building) => building == 0 ? DefaultRent : Annexes[building - 1].DefaultRent;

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
