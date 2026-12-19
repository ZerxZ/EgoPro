using System.Collections.Frozen;
using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed partial class ApartmentRent
{
    private sealed record NeighborOrder(IReadOnlyDictionary<string, LocalApplicant> Source, LocalApplicant[] Items);
    private static NeighborOrder? _cachedNeighbors;

    // 只展示四封在候申请，签约后顺位递补。查询与刷新不消耗随机数，也不会为未入住者开户。
    public static IEnumerable<LocalApplicant> LocalOffers(Duelist player,
        IReadOnlyDictionary<string, LocalApplicant> neighbors)
    {
        if (neighbors.Count == 0) return [];
        var sorted = SortedNeighbors(neighbors);
        var leases = player.Tenancy.Leases;
        var arrears = player.Tenancy.Arrears;
        HashSet<string>? occupied = leases.Length > 4
            ? leases.Select(l => l.Tenant).ToHashSet(StringComparer.Ordinal) : null;
        int start = (int)(Math.Max(0, (long)player.Day - 1) * 4 % sorted.Length);
        var offers = new List<LocalApplicant>(4);
        for (int i = 0; i < sorted.Length && offers.Count < 4; i++)
        {
            var candidate = sorted[(start + i) % sorted.Length];
            string id = candidate.Route.Id;
            if (arrears.ContainsKey(id)) continue;
            if (occupied != null ? occupied.Contains(id) : leases.Any(l => l.Tenant == id)) continue;
            offers.Add(candidate);
        }
        return offers;
    }

    private static LocalApplicant[] SortedNeighbors(IReadOnlyDictionary<string, LocalApplicant> neighbors)
    {
        var cache = _cachedNeighbors;
        if (cache != null && ReferenceEquals(cache.Source, neighbors)) return cache.Items;
        var sorted = neighbors.Values.OrderBy(n => n.Route.Id, StringComparer.Ordinal).ToArray();
        if (neighbors is FrozenDictionary<string, LocalApplicant> or ImmutableDictionary<string, LocalApplicant>)
            _cachedNeighbors = new(neighbors, sorted);
        return sorted;
    }

    private readonly Dictionary<string, PublicVenue> _venues = pack.Venues.ToDictionary(v => v.Id);

    // 附楼首层的 201 也可出租，按基础房源计租，不继承主楼整栋调价或单间装修。
    public static IEnumerable<ApartmentUnit> Units(StoryPack pack, ApartmentBook book, int building)
    {
        if (!book.HasBuilding(building)) return [];
        if (building == 0) return pack.Apartments.Where(u => ApartmentUnit.FloorOf(u.Suite) <= UnlockedFloor(book));
        return pack.Apartments.FirstOrDefault(u => u.Suite == ApartmentUnit.MinSuite) is { } template
            ? Enumerable.Range(ApartmentUnit.OwnerSuite, ApartmentUnit.RoomsPerFloor)
                .Select(suite => template with { Suite = suite }) : [];
    }

    private ApartmentUnit Unit(int building, int suite) => building == 0
        ? _units[suite] : _units[ApartmentUnit.MinSuite] with { Suite = suite };

    private bool IsUnlocked(ApartmentBook book, int building, int suite) =>
        book.HasBuilding(building) && (building == 0
            ? _units.ContainsKey(suite) && ApartmentUnit.FloorOf(suite) <= UnlockedFloor(book)
            : ResidentialAnnex.Contains(suite) && _units.ContainsKey(ApartmentUnit.MinSuite));

    private static Duelist Enter(Duelist player, int building)
    {
        if (player.Clock.Place != "apartment" || !player.Tenancy.HasBuilding(building) || player.Clock.Building == building)
            throw new CampaignException("error.intent");
        return player with { Clock = player.Clock with { Building = building } };
    }

    private Duelist Build(Duelist player, int building, int cost)
    {
        var book = player.Tenancy;
        if (building != book.Annexes.Length + 1 || cost <= 0 ||
            cost != ResidentialAnnex.Price(book.Annexes.Length) || !_units.ContainsKey(ApartmentUnit.MinSuite))
            throw new CampaignException("error.intent");
        var added = book with { Annexes = book.Annexes.Add(new(player.Day)) };
        var rooms = Units(pack, added, building).Select(u => new ApartmentVacancy(u.Suite, player.Day, building));
        return Enter(ShopStatement.PayForImprovement(player, cost) with
        {
            Tenancy = added with { Vacancies = book.Vacancies.AddRange(rooms) }
        }, building);
    }

    private Duelist OpenVenue(Duelist player, string id, int cost)
    {
        var book = player.Tenancy;
        if (!_venues.TryGetValue(id, out var venue) || cost != venue.Cost || book.Venues.Any(v => v.Id == id))
            throw new CampaignException("error.intent");
        return ShopStatement.PayForImprovement(player, cost) with
        {
            Tenancy = book with { Venues = book.Venues.Add(new(id, player.Day)) }
        };
    }

    private bool ValidBuildings(Duelist player)
    {
        var book = player.Tenancy;
        if (book.Annexes.IsDefault || book.Annexes.Length > ResidentialAnnex.Limit ||
            !book.Annexes.IsEmpty && !_units.ContainsKey(ApartmentUnit.MinSuite) ||
            !book.HasBuilding(player.Clock.Building) || player.Clock.Building != 0 && player.Clock.Place != "apartment" ||
            book.Venues.IsDefault || book.Venues.Length > _venues.Count) return false;
        int previous = 1;
        foreach (var annex in book.Annexes)
        {
            if (annex == null || annex.BuiltDay < previous || annex.BuiltDay > player.Day ||
                annex.DefaultRent is < 0 or > ApartmentUnit.MaxRent) return false;
            previous = annex.BuiltDay;
        }
        var unique = new HashSet<string>();
        foreach (var row in book.Venues)
        {
            if (row?.Id == null || !_venues.TryGetValue(row.Id, out var venue) || !unique.Add(row.Id) ||
                row.Day < 1 || row.Day > player.Day ||
                row.Yesterday != (row.Day == player.Day ? 0 : venue.Income(book.Yesterday.Length))) return false;
        }
        return true;
    }
}
