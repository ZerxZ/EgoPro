using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>签约日计租，EndDay 为退房日，当晚不再计租。</summary>
public sealed record ApartmentLease(string Tenant, int StartDay, int Suite, int Rent, int EndDay);

public sealed record ApartmentVacancy(int Suite, int Since);
public sealed record RentReceipt(int Suite, string Tenant, int Rent, bool Expired);

public sealed record ApartmentBook(ImmutableArray<ApartmentLease> Leases, ImmutableArray<ApartmentVacancy> Vacancies,
    ImmutableArray<RentReceipt> Yesterday, long Collected)
{
    public static ApartmentBook Empty { get; } = new([], [], [], 0);
}
