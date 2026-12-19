using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>签约时锁定租金。随时可减免，涨租仅在续租生效；免租无到期且不记欠租，换房保留同一份租约。</summary>
public sealed partial class ApartmentRent(StoryPack pack, ResidentWallet? wallet = null)
{
    private readonly ResidentWallet _wallet = wallet ?? new(pack);
    private readonly Dictionary<int, ApartmentUnit> _units = pack.Apartments
        .Where(unit => ApartmentUnit.IsValidSuite(unit.Suite) &&
            unit.Rent is >= 1 and <= ApartmentUnit.MaxRent && unit.Nights is >= 1 and <= ApartmentUnit.MaxNights)
        .ToDictionary(unit => unit.Suite);
    private readonly int _maxExpandedFloors = pack.Apartments
        .Where(unit => ApartmentUnit.IsValidSuite(unit.Suite))
        .Select(unit => ApartmentUnit.FloorOf(unit.Suite) - ApartmentUnit.BaseFloor)
        .DefaultIfEmpty(0).Max();
    private readonly HashSet<string> _adults = pack.DistrictRoutes.Where(route => route.ApplicantAge is >= 18 and <= 120)
        .Select(route => route.Id).ToHashSet(StringComparer.Ordinal);
    private readonly HashSet<string> _residents = pack.Residents
        .Select(resident => resident.Id).ToHashSet(StringComparer.Ordinal);

    private bool Eligible(Duelist player, string tenant) =>
        tenant != null && (pack.Neighbors.ContainsKey(tenant) ||
        _adults.Contains(tenant) && (player.RivalDecks.ContainsKey(tenant) || _residents.Contains(tenant)));

    private static int UnlockedFloor(ApartmentBook book) => ApartmentUnit.BaseFloor + book.ExpandedFloors;

    public static string StyleOf(ApartmentBook book, int suite, int building = 0) =>
        book.Renovations.FirstOrDefault(item => item.Building == building && item.Suite == suite)?.Style ?? "";

    public static int EffectiveDefaultRent(ApartmentBook book, ApartmentUnit unit, int building = 0)
    {
        if (book.Rate(building) == 0) return 0;
        int baseRate = book.Rate(building) ?? unit.Rent;
        int bonus = SuiteRenovation.Bonus(StyleOf(book, unit.Suite, building));
        return (int)Math.Min(ApartmentUnit.MaxRent, (long)baseRate + bonus);
    }

    public bool CanRenew(Duelist player, ApartmentLease lease) =>
        !lease.IsFree && lease.EndDay - player.Day is 1 or 2 &&
        IsUnlocked(player.Tenancy, lease.Building, lease.Suite) &&
        player.Tenancy.Leases.Contains(lease) &&
        lease.EndDay <= int.MaxValue - Unit(lease.Building, lease.Suite).Nights;

    public Duelist Change(Duelist player, string action, string tenant, int suite, int target = 0, int building = 0)
    {
        if (!Valid(player) || building != 0 && action is not ("housing_enter" or "housing_annex" or "housing_relocate"))
            throw new CampaignException("error.intent");
        var book = player.Tenancy;
        int current = player.Clock.Building;
        if (action == "housing_enter" && tenant == "" && suite == 0 && target == 0)
            return Enter(player, building);
        if (action == "housing_annex" && tenant == "" && suite == 0)
            return Build(player, building, target);
        if (action == "housing_venue" && suite == 0)
            return OpenVenue(player, tenant, target);
        if (action == "housing_default")
        {
            if (_units.Count == 0 || tenant != "" || suite != 0 ||
                target is < 0 or > ApartmentUnit.MaxRent)
                throw new CampaignException("error.intent");
            var next = current == 0 ? book with { DefaultRent = target }
                : book with { Annexes = book.Annexes.SetItem(current - 1, book.Annexes[current - 1] with { DefaultRent = target }) };
            return player with { Tenancy = next };
        }
        if (action == "housing_expand")
        {
            int nextFloor = UnlockedFloor(book) + 1;
            if (current != 0 || tenant != "" || suite != 0 || book.ExpandedFloors >= _maxExpandedFloors ||
                (target != 0 && target != nextFloor))
                throw new CampaignException("error.intent");
            var newSuites = _units.Keys.Where(room => ApartmentUnit.FloorOf(room) == nextFloor).Order().ToArray();
            if (newSuites.Length == 0) throw new CampaignException("error.intent");
            if (player.Dp < ApartmentUnit.ExpandFloorCost) throw new CampaignException("error.dp");
            var addedVacancies = book.Vacancies;
            foreach (int room in newSuites) addedVacancies = addedVacancies.Add(new(room, player.Day));
            return ShopStatement.PayForImprovement(player, ApartmentUnit.ExpandFloorCost) with
            {
                Tenancy = book with
                {
                    ExpandedFloors = book.ExpandedFloors + 1,
                    Vacancies = addedVacancies
                }
            };
        }
        if (action == "housing_renovate")
        {
            if (target != 0 || !IsUnlocked(book, current, suite) || !SuiteRenovation.TryGet(tenant, out var style))
                throw new CampaignException("error.intent");
            if (book.Leases.Any(row => row.Building == current && row.Suite == suite))
                throw new CampaignException("error.intent");
            var existing = book.Renovations.FirstOrDefault(row => row.Building == current && row.Suite == suite);
            if (existing?.Style == style.Id)
                throw new CampaignException("error.intent");
            if (player.Dp < style.Cost) throw new CampaignException("error.dp");
            var renovations = existing == null
                ? book.Renovations.Add(new(suite, style.Id, current))
                : book.Renovations.Replace(existing, new(suite, style.Id, current));
            return ShopStatement.PayForImprovement(player, style.Cost) with
            {
                Tenancy = book with { Renovations = renovations }
            };
        }
        if (!IsUnlocked(book, current, suite) || !Eligible(player, tenant))
            throw new CampaignException("error.intent");

        var unit = Unit(current, suite);
        var leases = book.Leases;
        var vacancies = book.Vacancies;
        var lease = leases.FirstOrDefault(row => row.Building == current && row.Suite == suite);
        if (action is "housing_invite" or "housing_invite_free")
        {
            if (player.Housemates.ContainsKey(tenant) || lease != null || leases.Any(row => row.Tenant == tenant)) throw new CampaignException("error.intent");
            if (pack.Neighbors.TryGetValue(tenant, out var local))
            {
                if (!LocalOffers(player, pack.Neighbors).Any(n => n.Route.Id == tenant))
                    throw new CampaignException("error.intent");
                if (!player.Wallets.ContainsKey(tenant))
                    player = player with { Wallets = player.Wallets.Add(tenant, local.Route.WalletDp) };
            }
            int rent;
            if (action == "housing_invite_free")
            {
                if (target != 0) throw new CampaignException("error.intent");
                rent = 0;
            }
            else
            {
                if (target is < 0 or > ApartmentUnit.MaxRent) throw new CampaignException("error.intent");
                rent = target > 0 ? target : EffectiveDefaultRent(book, unit, current);
            }
            if (rent > 0 && player.Day > int.MaxValue - unit.Nights) throw new CampaignException("error.limit");
            int endDay = rent == 0 ? 0 : player.Day + unit.Nights;
            leases = leases.Add(new(tenant, player.Day, suite, rent, endDay, current));
            vacancies = vacancies.RemoveAll(row => row.Building == current && row.Suite == suite);
        }
        else if (lease == null || lease.Tenant != tenant) throw new CampaignException("error.intent");
        else if (action == "housing_renew")
        {
            if (target != 0 || !CanRenew(player, lease)) throw new CampaignException("error.intent");
            int renewedRent = lease.NextRent ?? lease.Rent;
            int adjusted = renewedRent != lease.Rent ? player.Day : lease.AdjustedDay;
            leases = leases.Replace(lease, lease with
            {
                Rent = renewedRent,
                NextRent = null,
                EndDay = lease.EndDay + unit.Nights,
                AdjustedDay = adjusted
            });
        }
        else if (action == "housing_rate")
        {
            if (lease.IsFree || target is < 0 or > ApartmentUnit.MaxRent)
                throw new CampaignException("error.intent");
            ApartmentLease updated;
            if (target == 0)
            {
                updated = lease with { Rent = 0, EndDay = 0, NextRent = null, AdjustedDay = player.Day };
            }
            else if (target < lease.Rent)
            {
                updated = lease with { Rent = target, NextRent = null, AdjustedDay = player.Day };
            }
            else if (target == lease.Rent)
            {
                if (lease.NextRent == null) throw new CampaignException("error.intent");
                updated = lease with { NextRent = null };
            }
            else
            {
                if (lease.NextRent == target) throw new CampaignException("error.intent");
                updated = lease with { NextRent = target };
            }
            leases = leases.Replace(lease, updated);
        }
        else if (action == "housing_resume")
        {
            if (!lease.IsFree || target is < 1 or > ApartmentUnit.MaxRent)
                throw new CampaignException("error.intent");
            if (player.Day > int.MaxValue - unit.Nights) throw new CampaignException("error.limit");
            leases = leases.Replace(lease, lease with
            {
                Rent = target,
                EndDay = player.Day + unit.Nights,
                NextRent = null,
                AdjustedDay = player.Day
            });
        }
        else if (action == "housing_end")
        {
            if (target != 0) throw new CampaignException("error.intent");
            leases = leases.Remove(lease);
            vacancies = vacancies.Add(new(suite, player.Day, current));
        }
        else if (action is "housing_move" or "housing_relocate")
        {
            int destination = action == "housing_move" ? current : building;
            if (!IsUnlocked(book, destination, target) || action == "housing_relocate" && destination == current ||
                leases.Any(row => row.Building == destination && row.Suite == target))
                throw new CampaignException("error.intent");
            leases = leases.Replace(lease, lease with { Building = destination, Suite = target });
            vacancies = vacancies.RemoveAll(row => row.Building == destination && row.Suite == target)
                .Add(new(suite, player.Day, current));
            if (destination != current) player = Enter(player, destination);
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
        if (book.Leases.IsEmpty && book.Yesterday.IsEmpty && book.Venues.IsEmpty) return player;

        player = _wallet.Open(player);
        var outstanding = book.Arrears;
        int tomorrow = player.Day + 1;
        var receipts = ImmutableArray.CreateBuilder<RentReceipt>(book.Leases.Length);
        var vacancies = book.Vacancies;
        int income = 0;
        foreach (var lease in book.Leases.OrderBy(row => row.Building).ThenBy(row => row.Suite))
        {
            bool expired = !lease.IsFree && lease.EndDay == tomorrow;
            int paid = (int)Math.Min(lease.Rent, player.Wallets[lease.Tenant]);
            if (paid > 0) player = ResidentWallet.Transfer(player, lease.Tenant, -paid);
            int missing = lease.Rent - paid;
            if (missing > 0)
                outstanding = outstanding.SetItem(lease.Tenant, outstanding.GetValueOrDefault(lease.Tenant) + missing);
            income += paid;
            receipts.Add(new(lease.Suite, lease.Tenant, lease.Rent, expired, lease.Building) { Shortfall = missing });
            if (expired) vacancies = vacancies.Add(new(lease.Suite, tomorrow, lease.Building));
        }
        // 到期当晚仍在住，免租也有客流。商铺收益不计入累计房租或住户钱包。
        var venues = book.Venues.Select(v => v with { Yesterday = _venues[v.Id].Income(receipts.Count) }).ToImmutableArray();
        int cash = new Balance(player.Dp, income).Settle();
        foreach (var venue in venues) cash = new Balance(cash, venue.Yesterday).Settle();
        return player with
        {
            Dp = cash,
            Tenancy = book with
            {
                Leases = book.Leases.RemoveAll(row => !row.IsFree && row.EndDay == tomorrow),
                Vacancies = vacancies,
                Yesterday = receipts.MoveToImmutable(),
                Venues = venues,
                Arrears = outstanding,
                Collected = book.Collected + income
            }
        };
    }

    public bool Valid(Duelist player)
    {
        var book = player.Tenancy;
        if (player.Day < 1 || player.RivalDecks == null || book == null ||
            book.Leases.IsDefault || book.Vacancies.IsDefault || book.Yesterday.IsDefault ||
            book.Renovations.IsDefault || player.Clock == null || !ValidBuildings(player) ||
            book.ExpandedFloors < 0 || book.ExpandedFloors > _maxExpandedFloors ||
            book.DefaultRent is < 0 or > ApartmentUnit.MaxRent) return false;
        int unlockedCount = book.Annexes.Length * ApartmentUnit.RoomsPerFloor +
            _units.Keys.Count(room => ApartmentUnit.FloorOf(room) <= UnlockedFloor(book));
        if (book.Leases.Length + book.Vacancies.Length > unlockedCount ||
            book.Yesterday.Length > unlockedCount ||
            book.Renovations.Length > unlockedCount ||
            player.Day == 1 && !book.Yesterday.IsEmpty) return false;

        var rooms = new HashSet<(int Building, int Suite)>();
        var paid = new Dictionary<string, RentReceipt>(StringComparer.Ordinal);
        long income = 0;
        foreach (var row in book.Yesterday)
        {
            if (row == null || !IsUnlocked(book, row.Building, row.Suite) || book.Opened(row.Building) >= player.Day ||
                !rooms.Add((row.Building, row.Suite)) ||
                !Eligible(player, row.Tenant) || !paid.TryAdd(row.Tenant, row) ||
                row.Rent is < 0 or > ApartmentUnit.MaxRent ||
                row.Shortfall < 0 || row.Shortfall > row.Rent || row.Rent == 0 && row.Expired) return false;
            income += row.Paid;
        }
        long earlierLimit = (long)Math.Max(0, player.Day - 2) * unlockedCount * ApartmentUnit.MaxRent;
        long ceiling = earlierLimit + book.Yesterday.Sum(r => (long)r.Rent);
        if (book.Arrears == null || book.Collected < income || book.Collected > ceiling) return false;
        long recovered = player.Journal?.Funds?.RentRecovered ?? 0;
        long prior = player.Journal?.YesterdayFunds?.RentRecovered ?? 0;
        long extra = book.Collected - income;
        if (recovered < 0 || recovered > extra || prior < 0 || prior > extra - recovered ||
            extra - recovered > earlierLimit) return false;
        long room = ceiling - book.Collected;
        foreach (var (tenant, due) in book.Arrears)
        {
            if (!Eligible(player, tenant) || pack.Neighbors.ContainsKey(tenant) && player.Wallets?.ContainsKey(tenant) != true || due <= 0 || due > room ||
                due > (long)Math.Max(0, player.Day - 2) * ApartmentUnit.MaxRent +
                      (paid.GetValueOrDefault(tenant)?.Shortfall ?? 0)) return false;
            room -= due;
        }

        rooms.Clear();
        var tenants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lease in book.Leases)
        {
            if (lease == null || !IsUnlocked(book, lease.Building, lease.Suite) || !rooms.Add((lease.Building, lease.Suite)) ||
                !Eligible(player, lease.Tenant) || !tenants.Add(lease.Tenant) ||
                lease.StartDay < 1 || lease.StartDay > player.Day ||
                lease.Rent is < 0 or > ApartmentUnit.MaxRent ||
                lease.AdjustedDay != 0 && (lease.AdjustedDay < lease.StartDay || lease.AdjustedDay > player.Day))
                return false;
            if (pack.Neighbors.ContainsKey(lease.Tenant) && player.Wallets?.ContainsKey(lease.Tenant) != true) return false;
            if (lease.IsFree)
            {
                if (lease.EndDay != 0 || lease.NextRent != null) return false;
            }
            else
            {
                if (lease.EndDay <= player.Day || lease.EndDay - player.Day > ApartmentUnit.MaxNights + 2)
                    return false;
                if (lease.NextRent is int next && (next <= lease.Rent || next > ApartmentUnit.MaxRent))
                    return false;
            }
            // 今天可能刚换过房或调过租。未在今日调租的跨夜租约按人核对昨晚的收据。
            if (lease.StartDay < player.Day)
            {
                if (!paid.TryGetValue(lease.Tenant, out var receipt) || receipt.Expired) return false;
                if (lease.AdjustedDay != player.Day && receipt.Rent != lease.Rent) return false;
            }
        }
        var styled = new HashSet<(int Building, int Suite)>();
        foreach (var finish in book.Renovations)
            if (finish == null || !IsUnlocked(book, finish.Building, finish.Suite) || !styled.Add((finish.Building, finish.Suite)) ||
                !SuiteRenovation.TryGet(finish.Style, out _))
                return false;
        return book.Vacancies.All(row => row != null && IsUnlocked(book, row.Building, row.Suite) &&
            rooms.Add((row.Building, row.Suite)) && row.Since >= book.Opened(row.Building) && row.Since <= player.Day);
    }
}
