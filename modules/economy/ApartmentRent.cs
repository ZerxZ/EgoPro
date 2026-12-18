using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>签约时锁定租金。退房日不再计租，换房只转移同一份租约。</summary>
public sealed class ApartmentRent(StoryPack pack)
{
    private readonly Dictionary<int, ApartmentUnit> _units = pack.Apartments
        .Where(unit => unit.Suite is >= ApartmentUnit.MinSuite and <= ApartmentUnit.MaxSuite &&
            unit.Rent is >= 1 and <= ApartmentUnit.MaxRent && unit.Nights is >= 1 and <= ApartmentUnit.MaxNights)
        .ToDictionary(unit => unit.Suite);
    private readonly HashSet<string> _adults = pack.DistrictRoutes.Where(route => route.ApplicantAge is >= 18 and <= 120)
        .Select(route => route.Id).ToHashSet(StringComparer.Ordinal);

    private bool Eligible(Duelist player, string tenant) =>
        _adults.Contains(tenant) && player.RivalDecks.ContainsKey(tenant);

    public bool CanRenew(Duelist player, ApartmentLease lease) =>
        player.Tenancy.Leases.Contains(lease) && lease.EndDay - player.Day is 1 or 2 &&
        _units.TryGetValue(lease.Suite, out var unit) && lease.EndDay <= int.MaxValue - unit.Nights;

    public Duelist Change(Duelist player, string action, string tenant, int suite, int target = 0)
    {
        if (!Valid(player) || !_units.TryGetValue(suite, out var unit) || !Eligible(player, tenant) ||
            action != "housing_move" && target != 0)
            throw new CampaignException("error.intent");

        var book = player.Tenancy;
        var leases = book.Leases;
        var vacancies = book.Vacancies;
        var lease = leases.FirstOrDefault(row => row.Suite == suite);
        if (action == "housing_invite")
        {
            if (lease != null || leases.Any(row => row.Tenant == tenant)) throw new CampaignException("error.intent");
            if (player.Day > int.MaxValue - unit.Nights) throw new CampaignException("error.limit");
            leases = leases.Add(new(tenant, player.Day, suite, unit.Rent, player.Day + unit.Nights));
            vacancies = vacancies.RemoveAll(row => row.Suite == suite);
        }
        else if (lease == null || lease.Tenant != tenant) throw new CampaignException("error.intent");
        else if (action == "housing_renew")
        {
            if (!CanRenew(player, lease)) throw new CampaignException("error.intent");
            leases = leases.Replace(lease, lease with { EndDay = lease.EndDay + unit.Nights });
        }
        else if (action == "housing_end")
        {
            leases = leases.Remove(lease);
            vacancies = vacancies.Add(new(suite, player.Day));
        }
        else if (action == "housing_move" && _units.ContainsKey(target) && leases.All(row => row.Suite != target))
        {
            leases = leases.Replace(lease, lease with { Suite = target });
            vacancies = vacancies.RemoveAll(row => row.Suite == target).Add(new(suite, player.Day));
        }
        else throw new CampaignException("error.intent");

        return player with { Tenancy = book with { Leases = leases, Vacancies = vacancies } };
    }

    /// <summary>由世界在换日事务内调用一次，日期随其余账目一起由世界推进。</summary>
    public Duelist CloseNight(Duelist player)
    {
        if (!Valid(player)) throw new CampaignException("error.intent");
        if (player.Day == int.MaxValue) throw new CampaignException("error.limit");
        var book = player.Tenancy;
        if (book.Leases.IsEmpty && book.Yesterday.IsEmpty) return player;

        int tomorrow = player.Day + 1;
        var receipts = ImmutableArray.CreateBuilder<RentReceipt>(book.Leases.Length);
        var vacancies = book.Vacancies;
        int income = 0;
        foreach (var lease in book.Leases.OrderBy(row => row.Suite))
        {
            bool expired = lease.EndDay == tomorrow;
            income += lease.Rent;
            receipts.Add(new(lease.Suite, lease.Tenant, lease.Rent, expired));
            if (expired) vacancies = vacancies.Add(new(lease.Suite, tomorrow));
        }
        return player with
        {
            Dp = new Balance(player.Dp, income).Settle(),
            Tenancy = book with
            {
                Leases = book.Leases.RemoveAll(row => row.EndDay == tomorrow),
                Vacancies = vacancies,
                Yesterday = receipts.MoveToImmutable(),
                Collected = book.Collected + income
            }
        };
    }

    public bool Valid(Duelist player)
    {
        var book = player.Tenancy;
        if (player.Day < 1 || player.RivalDecks == null ||
            book.Leases.IsDefault || book.Vacancies.IsDefault || book.Yesterday.IsDefault ||
            book.Leases.Length + book.Vacancies.Length > _units.Count || book.Yesterday.Length > _units.Count ||
            player.Day == 1 && !book.Yesterday.IsEmpty) return false;

        var rooms = new HashSet<int>();
        var paid = new Dictionary<string, RentReceipt>(StringComparer.Ordinal);
        long income = 0;
        foreach (var row in book.Yesterday)
        {
            if (row == null || !_units.ContainsKey(row.Suite) || !rooms.Add(row.Suite) ||
                !Eligible(player, row.Tenant) || !paid.TryAdd(row.Tenant, row) ||
                row.Rent is < 1 or > ApartmentUnit.MaxRent) return false;
            income += row.Rent;
        }
        long earlierLimit = (long)Math.Max(0, player.Day - 2) * _units.Count * ApartmentUnit.MaxRent;
        if (book.Collected < income || book.Collected > income + earlierLimit) return false;

        rooms.Clear();
        var tenants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lease in book.Leases)
        {
            if (lease == null || !_units.ContainsKey(lease.Suite) || !rooms.Add(lease.Suite) ||
                !Eligible(player, lease.Tenant) || !tenants.Add(lease.Tenant) ||
                lease.StartDay < 1 || lease.StartDay > player.Day || lease.EndDay <= player.Day ||
                lease.EndDay - player.Day > ApartmentUnit.MaxNights + 2 ||
                lease.Rent is < 1 or > ApartmentUnit.MaxRent) return false;
            // 今天可能刚换过房。跨夜的租约按人核对昨晚的收据。
            if (lease.StartDay < player.Day && (!paid.TryGetValue(lease.Tenant, out var receipt) ||
                receipt.Expired || receipt.Rent != lease.Rent)) return false;
        }
        return book.Vacancies.All(row => row != null && _units.ContainsKey(row.Suite) &&
            rooms.Add(row.Suite) && row.Since >= 1 && row.Since <= player.Day);
    }
}
