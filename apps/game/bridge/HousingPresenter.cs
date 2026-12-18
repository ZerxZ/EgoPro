using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.Lobby;
using EgoPro.World;
using Godot;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class HousingPresenter
{
    internal static int Change(FrontDesk desk, long revision, string action, Map data)
    {
        int Room(string key)
        {
            if (data.TryGetValue(key, out var value) && value.VariantType == Variant.Type.Int &&
                value.AsInt64() is >= ApartmentUnit.MinSuite and <= ApartmentUnit.MaxSuite) return value.AsInt32();
            throw new CampaignException("error.intent");
        }
        if (!data.TryGetValue("id", out var id) || id.VariantType != Variant.Type.String)
            throw new CampaignException("error.intent");
        int suite = Room("suite");
        int target = data.ContainsKey("target") ? Room("target") : 0;
        desk.ChangeLease(revision, action, id.AsString(), suite, target);
        return target == 0 ? suite : target;
    }

    internal static Map Summary(Duelist player)
    {
        var book = player.Tenancy;
        return new Map
        {
            ["occupied"] = book.Leases.Length,
            ["tonight"] = book.Leases.Sum(l => l.Rent),
            ["expiring"] = book.Leases.Count(l => l.EndDay - player.Day <= 2),
            ["departing"] = string.Join("、", book.Leases.Where(l => l.EndDay - player.Day == 1)
                .Select(l => l.Suite).Order()),
            ["yesterday"] = book.Yesterday.Sum(r => r.Rent),
            ["collected"] = book.Collected
        };
    }

    internal static Map Show(Prologue run, Duelist player, NeighborhoodView district, PackFiles files)
    {
        var book = player.Tenancy;
        var residents = new Items();
        foreach (var applicant in district.Applicants)
        {
            var rival = run.Pack.Rivals.First(r => r.Id == applicant.Id);
            var visitor = district.Visitors.FirstOrDefault(v => v.Id == applicant.Id);
            residents.Add(new Map
            {
                ["id"] = rival.Id, ["name"] = rival.Name, ["portrait"] = files.Portrait(rival.Portrait, "normal"),
                ["suite"] = book.Leases.FirstOrDefault(l => l.Tenant == rival.Id)?.Suite ?? 0,
                ["place"] = visitor?.Place ?? "", ["age"] = applicant.Age, ["on_duty"] = visitor?.OnDuty ?? false,
                ["weekday"] = run.Pack.Texts[$"district.weekday_{applicant.HomeWeekday}"],
                ["time"] = DistrictPresenter.Clock(applicant.HomeMinute), ["returning"] = applicant.Returning
            });
        }
        var rooms = new Items { new Map { ["suite"] = 201, ["owner"] = true, ["tenant"] = "", ["can_renew"] = false } };
        foreach (var unit in run.Pack.Apartments)
        {
            var lease = book.Leases.FirstOrDefault(l => l.Suite == unit.Suite);
            int since = book.Vacancies.FirstOrDefault(v => v.Suite == unit.Suite)?.Since ?? 1;
            rooms.Add(new Map
            {
                ["suite"] = unit.Suite, ["owner"] = false, ["tenant"] = lease?.Tenant ?? "",
                ["rent"] = lease?.Rent ?? unit.Rent, ["nights"] = unit.Nights,
                ["remaining"] = lease == null ? 0 : lease.EndDay - player.Day,
                ["day"] = lease?.StartDay ?? 0, ["end"] = lease?.EndDay ?? 0,
                ["vacant"] = lease == null ? player.Day - since : 0,
                ["can_renew"] = lease != null && run.CanRenew(lease)
            });
        }
        var receipts = new Items();
        foreach (var row in book.Yesterday)
            receipts.Add(new Map
            {
                ["suite"] = row.Suite, ["name"] = run.Pack.Rivals.First(r => r.Id == row.Tenant).Name,
                ["rent"] = row.Rent, ["expired"] = row.Expired
            });
        var result = Summary(player);
        result["rooms"] = rooms;
        result["residents"] = residents;
        result["receipts"] = receipts;
        result["capacity"] = run.Pack.Apartments.Length;
        result["selected"] = book.Leases.OrderBy(l => l.EndDay).ThenBy(l => l.Suite).FirstOrDefault()?.Suite
            ?? run.Pack.Apartments.FirstOrDefault(u => u.Suite == 204)?.Suite
            ?? run.Pack.Apartments.FirstOrDefault()?.Suite ?? 0;
        return result;
    }
}
