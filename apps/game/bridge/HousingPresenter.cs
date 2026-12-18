using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using EgoPro.Lobby;
using EgoPro.World;
using Godot;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class HousingPresenter
{
    private static (string Name, string Portrait) Person(StoryPack pack, string id)
    {
        if (pack.Rivals.FirstOrDefault(r => r.Id == id) is { } rival) return (rival.Name, rival.Portrait);
        var resident = pack.Residents.First(r => r.Id == id);
        return (resident.Name, resident.Portrait);
    }

    internal static int Change(FrontDesk desk, long revision, string action, Map data)
    {
        int Room(string key)
        {
            if (data.TryGetValue(key, out var value) && value.VariantType == Variant.Type.Int &&
                ApartmentUnit.IsValidSuite(value.AsInt64())) return value.AsInt32();
            throw new CampaignException("error.intent");
        }
        int Price(string key, int min)
        {
            if (data.TryGetValue(key, out var value) && value.VariantType == Variant.Type.Int &&
                value.AsInt64() is long amount && amount >= min && amount <= ApartmentUnit.MaxRent) return (int)amount;
            throw new CampaignException("error.intent");
        }
        if (action == "housing_default")
        {
            int selected = data.ContainsKey("suite") ? Room("suite")
                : desk.Story.Pack.Apartments.FirstOrDefault()?.Suite ?? ApartmentUnit.MinSuite;
            desk.ChangeLease(revision, action, "", 0, Price("target", 0));
            return selected;
        }
        if (action == "housing_expand")
        {
            int floor = 0;
            if (data.TryGetValue("target", out var targetFloor))
            {
                if (targetFloor.VariantType != Variant.Type.Int ||
                    targetFloor.AsInt64() is < ApartmentUnit.BaseFloor or > ApartmentUnit.MaxFloor)
                    throw new CampaignException("error.intent");
                floor = targetFloor.AsInt32();
            }
            desk.ChangeLease(revision, action, "", 0, floor);
            int unlocked = ApartmentUnit.BaseFloor + desk.Story.Current!.Tenancy.ExpandedFloors;
            return desk.Story.Pack.Apartments.FirstOrDefault(u => ApartmentUnit.FloorOf(u.Suite) == unlocked)?.Suite
                ?? desk.Story.Pack.Apartments.First().Suite;
        }
        if (action == "housing_renovate")
        {
            if (!data.TryGetValue("style", out var style) || style.VariantType != Variant.Type.String)
                throw new CampaignException("error.intent");
            int targetSuite = Room("suite");
            desk.ChangeLease(revision, action, style.AsString(), targetSuite, 0);
            return targetSuite;
        }
        if (!data.TryGetValue("id", out var id) || id.VariantType != Variant.Type.String)
            throw new CampaignException("error.intent");
        if (action is "housing_collect" or "housing_waive")
        {
            if (!data.TryGetValue("amount", out var amount) || amount.VariantType != Variant.Type.Int ||
                amount.AsInt64() <= 0) throw new CampaignException("error.intent");
            desk.ChangeLease(revision, action, id.AsString(), 0, amount.AsInt64());
            return desk.Story.Current!.Tenancy.Leases.FirstOrDefault(l => l.Tenant == id.AsString())?.Suite
                ?? desk.Story.Pack.Apartments.First().Suite;
        }
        int suite = Room("suite");
        int target = action switch
        {
            "housing_move" => Room("target"),
            "housing_invite" => data.ContainsKey("target") ? Price("target", 0) : 0,
            "housing_rate" => Price("target", 0),
            "housing_resume" => Price("target", 1),
            "housing_invite_free" or "housing_renew" or "housing_end" when !data.ContainsKey("target") => 0,
            _ => throw new CampaignException("error.intent")
        };
        desk.ChangeLease(revision, action, id.AsString(), suite, target);
        return action == "housing_move" ? target : suite;
    }

    internal static Map Summary(Duelist player)
    {
        var book = player.Tenancy;
        return new Map
        {
            ["occupied"] = book.Leases.Length,
            ["paid_count"] = book.Leases.Count(l => !l.IsFree),
            ["free_count"] = book.Leases.Count(l => l.IsFree),
            ["tonight"] = book.Leases.Sum(l => l.Rent),
            ["expiring"] = book.Leases.Count(l => !l.IsFree && l.EndDay - player.Day <= 2),
            ["departing"] = string.Join("、", book.Leases.Where(l => !l.IsFree && l.EndDay - player.Day == 1)
                .Select(l => l.Suite).Order()),
            ["yesterday"] = book.Yesterday.Sum(r => r.Paid),
            ["arrears"] = book.Arrears.Values.Sum(),
            ["collected"] = book.Collected
        };
    }

    internal static Map Show(Prologue run, Duelist player, NeighborhoodView district, PackFiles files)
    {
        var book = player.Tenancy;
        int unlockedFloor = ApartmentUnit.BaseFloor + book.ExpandedFloors;
        var availableUnits = run.Pack.Apartments
            .Where(u => ApartmentUnit.FloorOf(u.Suite) <= unlockedFloor).ToArray();
        var nextFloorUnits = run.Pack.Apartments
            .Where(u => ApartmentUnit.FloorOf(u.Suite) == unlockedFloor + 1).ToArray();
        int baseRent = availableUnits.FirstOrDefault()?.Rent ?? 0;
        int defaultRent = book.DefaultRent ?? baseRent;
        var residents = new Items();
        var accounts = new Items();
        foreach (var applicant in district.Applicants)
        {
            var (name, portraitId) = Person(run.Pack, applicant.Id);
            var visitor = district.Visitors.FirstOrDefault(v => v.Id == applicant.Id);
            var agreement = book.Leases.FirstOrDefault(l => l.Tenant == applicant.Id);
            var portrait = files.Portrait(portraitId, "normal");
            long due = book.Arrears.GetValueOrDefault(applicant.Id);
            if (agreement != null || due > 0)
            {
                var last = book.Yesterday.FirstOrDefault(r => r.Tenant == applicant.Id);
                bool here = district.CanMeetForRent(player, applicant.Id);
                accounts.Add(new Map
                {
                    ["id"] = applicant.Id, ["name"] = name, ["portrait"] = portrait,
                    ["suite"] = agreement?.Suite ?? 0, ["free"] = agreement?.IsFree ?? false,
                    ["rent"] = agreement?.Rent ?? 0, ["due"] = due, ["here"] = here,
                    ["payable"] = here ? RentAccounts.Payable(player, applicant.Id) : 0,
                    ["reunion"] = here && district.Place != "apartment",
                    ["yesterday_due"] = last?.Rent ?? 0, ["yesterday_paid"] = last?.Paid ?? 0,
                    ["has_receipt"] = last != null
                });
            }
            residents.Add(new Map
            {
                ["id"] = applicant.Id, ["name"] = name, ["portrait"] = portrait,
                ["suite"] = agreement?.Suite ?? 0,
                ["place"] = visitor?.Place ?? "", ["age"] = applicant.Age, ["on_duty"] = visitor?.OnDuty ?? false,
                ["weekday"] = applicant.HomeWeekday == 0 ? "" : run.Pack.Texts[$"district.weekday_{applicant.HomeWeekday}"],
                ["time"] = applicant.HomeMinute == 0 ? "" : DistrictPresenter.Clock(applicant.HomeMinute),
                ["returning"] = applicant.Returning
            });
        }
        var rooms = new Items
        {
            new Map
            {
                ["suite"] = ApartmentUnit.OwnerSuite, ["floor"] = ApartmentUnit.BaseFloor,
                ["owner"] = true, ["tenant"] = "", ["can_renew"] = false, ["can_renovate"] = false,
                ["free"] = false, ["rent"] = 0, ["base_rent"] = 0, ["next_rent"] = 0,
                ["style"] = "", ["bonus"] = 0
            }
        };
        foreach (var unit in availableUnits)
        {
            var lease = book.Leases.FirstOrDefault(l => l.Suite == unit.Suite);
            int since = book.Vacancies.FirstOrDefault(v => v.Suite == unit.Suite)?.Since ?? 1;
            string style = ApartmentRent.StyleOf(book, unit.Suite);
            int bonus = SuiteRenovation.Bonus(style);
            int effectiveDefault = ApartmentRent.EffectiveDefaultRent(book, unit);
            rooms.Add(new Map
            {
                ["suite"] = unit.Suite, ["floor"] = ApartmentUnit.FloorOf(unit.Suite),
                ["owner"] = false, ["tenant"] = lease?.Tenant ?? "",
                ["rent"] = lease?.Rent ?? effectiveDefault, ["base_rent"] = unit.Rent,
                ["unit_rent"] = Math.Min(ApartmentUnit.MaxRent, unit.Rent + bonus),
                ["style"] = style, ["bonus"] = bonus, ["can_renovate"] = lease == null,
                ["resume_end"] = (long)player.Day + unit.Nights,
                ["default_rent"] = effectiveDefault, ["next_rent"] = lease?.NextRent ?? 0,
                ["free"] = lease?.IsFree ?? false, ["nights"] = unit.Nights,
                ["remaining"] = lease == null || lease.IsFree ? 0 : lease.EndDay - player.Day,
                ["day"] = lease?.StartDay ?? 0, ["end"] = lease?.EndDay ?? 0,
                ["vacant"] = lease == null ? player.Day - since : 0,
                ["can_renew"] = lease != null && run.CanRenew(lease)
            });
        }
        var receipts = new Items();
        var freeReceipts = new Items();
        foreach (var row in book.Yesterday)
        {
            var entry = new Map
            {
                ["suite"] = row.Suite, ["name"] = Person(run.Pack, row.Tenant).Name,
                ["rent"] = row.Rent, ["paid"] = row.Paid, ["expired"] = row.Expired
            };
            if (row.Rent > 0) receipts.Add(entry);
            else freeReceipts.Add(entry);
        }
        var floors = new Items();
        for (int floor = ApartmentUnit.BaseFloor; floor <= unlockedFloor; floor++)
        {
            var floorSuites = availableUnits.Where(u => ApartmentUnit.FloorOf(u.Suite) == floor)
                .Select(u => u.Suite).ToArray();
            if (floorSuites.Length == 0) continue;
            floors.Add(new Map
            {
                ["floor"] = floor,
                ["first"] = floor == ApartmentUnit.BaseFloor ? ApartmentUnit.OwnerSuite : floorSuites[0],
                ["last"] = floorSuites[^1]
            });
        }
        var styles = new Items();
        foreach (var style in SuiteRenovation.All)
        {
            styles.Add(new Map
            {
                ["id"] = style.Id, ["cost"] = style.Cost, ["bonus"] = style.RentBonus,
                ["layout"] = style.Layout, ["light"] = style.Light,
                ["affordable"] = player.Dp >= style.Cost
            });
        }
        var expansion = new Map();
        if (nextFloorUnits.Length > 0)
        {
            expansion["floor"] = unlockedFloor + 1;
            expansion["cost"] = ApartmentUnit.ExpandFloorCost;
            expansion["rooms"] = nextFloorUnits.Length;
            expansion["first"] = nextFloorUnits[0].Suite;
            expansion["last"] = nextFloorUnits[^1].Suite;
            expansion["rent"] = nextFloorUnits[0].Rent;
            expansion["nights"] = nextFloorUnits[0].Nights;
            expansion["affordable"] = player.Dp >= ApartmentUnit.ExpandFloorCost;
        }
        var result = Summary(player);
        result["default_rent"] = defaultRent;
        result["default_custom"] = book.DefaultRent.HasValue;
        result["default_is_free"] = book.DefaultRent == 0;
        result["max_rent"] = ApartmentUnit.MaxRent;
        result["day"] = player.Day;
        result["dp"] = player.Dp;
        result["unlocked_floor"] = unlockedFloor;
        result["floors"] = floors;
        result["expansion"] = expansion;
        result["styles"] = styles;
        result["rooms"] = rooms;
        result["residents"] = residents;
        result["accounts"] = accounts;
        result["receipts"] = receipts;
        result["free_receipts"] = freeReceipts;
        result["capacity"] = availableUnits.Length;
        result["selected"] = book.Leases.OrderBy(l => l.IsFree ? int.MaxValue : l.EndDay).ThenBy(l => l.Suite)
            .FirstOrDefault()?.Suite
            ?? availableUnits.FirstOrDefault(u => u.Suite == 204)?.Suite
            ?? availableUnits.FirstOrDefault()?.Suite ?? 0;
        return result;
    }
}
