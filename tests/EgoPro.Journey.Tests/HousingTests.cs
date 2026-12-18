using System.Text.Json.Nodes;
using EgoPro.Content;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class HousingTests : StarCityCase
{
    [Fact]
    public void OnlyRegisteredAdultsWithAFreePeriodCanApplyThroughTheirOwnRoute()
    {
        const string key = "data/schedules/shiori.erc";
        const string guest = "data/schedules/harbor_collector.erc";
        var files = new Dictionary<string, string>(Files);
        foreach (var invalid in new[] { "0", "17", "121", "18.5", "4294967314", "\"24\"" })
        {
            files[key] = Files[key].Replace("set_applicant_age(24)", $"set_applicant_age({invalid})");
            Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
        files[key] = Files[key].Replace("\"away\"", "\"street\"");
        Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        files[key] = Files[key].Replace("set_applicant_age(24)", "");
        var routes = PackReader.Load(files).DistrictRoutes.ToDictionary(r => r.Id);
        Assert.Equal(0, routes["shiori"].ApplicantAge);
        Assert.Equal(23, routes["hayate"].ApplicantAge);
        Assert.Equal(26, routes["tushan_qingzhi"].ApplicantAge);
        Assert.Equal(22, routes["tushan_feiying"].ApplicantAge);
        Assert.Equal(0, routes["tushan_ruotao"].ApplicantAge);
        files[guest] += "\n    set_applicant_age(24)";
        Assert.Contains(guest, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }

    [Fact]
    public void ConfirmedLeaseSurvivesResumeAndPublicScheduleOverridesTheSuite()
    {
        var game = StartDay();
        int dp = game.Current!.Dp;
        RejectLease(game, "housing_invite", "shiori", 204);
        Do(game, "district_move", "apartment");
        // 周六下午有双人热身，下一次能回家的是周日下午。
        Assert.Contains(game.Outings, e => e.Day == 6 && e.Minute == 840 && e.Members.Contains("hayate"));
        Assert.Contains(game.Neighborhood!.Applicants,
            a => a is { Id: "hayate", HomeWeekday: 7, HomeMinute: 840 });
        RejectLease(game, "housing_invite", "tushan_ruotao", 204);
        game.ChangeLease(game.Revision, "housing_invite", "shiori", 204);
        RejectLease(game, "housing_invite", "hayate", 204);
        RejectLease(game, "housing_end", "hayate", 204);
        var resumed = NewGame();
        string id = game.Current.Id.ToString("N");
        Do(resumed, "resume", id);
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 8), Assert.Single(resumed.Current!.Tenancy.Leases));
        Assert.Equal(dp, resumed.Current.Dp);
        Assert.Equal("apartment", Assert.Single(resumed.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Do(resumed, "district_meet", "shiori");
        Assert.Equal(Page.Dialogue, resumed.Screen);
        Do(resumed, "back");
        Do(resumed, "district_wait");
        Assert.Equal("shop", Assert.Single(resumed.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Assert.Contains(resumed.Neighborhood.Applicants,
            a => a is { Id: "shiori", HomeWeekday: 2, HomeMinute: 540 });
        Reject(resumed, "intent", "district_meet", "shiori");
        Do(resumed, "rest");
        Do(resumed, "confirm");
        Assert.Equal(new DistrictClock(), resumed.Current!.Clock);
        Reject(resumed, "intent", "district_meet", "shiori");
        Assert.Equal("apartment", Assert.Single(resumed.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Do(resumed, "district_move", "apartment");
        resumed.ChangeLease(resumed.Revision, "housing_end", "shiori", 204);
        Assert.Empty(resumed.Current!.Tenancy.Leases);
        Assert.Equal(dp + 15, resumed.Current.Dp);
        Assert.DoesNotContain(resumed.Neighborhood!.Visitors, v => v.Id == "shiori");
        resumed.ChangeLease(resumed.Revision, "housing_invite", "hayate", 204);
        Assert.Equal("street", Assert.Single(resumed.Neighborhood!.Visitors, v => v.Id == "hayate").Place);
    }

    [Fact]
    public void OwnerSuiteCannotBeLeasedAndOtherProfilesKeepAnEmptyRoom()
    {
        var first = StartDay();
        Do(first, "district_move", "apartment");
        first.ChangeLease(first.Revision, "housing_invite", "shiori", 204);
        var second = StartDay();
        Assert.NotEqual(first.Current!.Id, second.Current!.Id);
        Assert.Empty(second.Current.Tenancy.Leases);
        Assert.DoesNotContain(second.Neighborhood!.Visitors, v => v.Place == "apartment");
        var vacantFile = Path.Combine(ProfileRoot, $"{second.Current.Id:N}.json");
        var empty = JsonNode.Parse(File.ReadAllText(vacantFile))!;
        empty["Profile"]!["Tenancy"] = null;
        File.WriteAllText(vacantFile, empty.ToJsonString());
        var resumed = NewGame();
        Do(resumed, "resume", second.Current.Id.ToString("N"));
        Assert.Empty(resumed.Current!.Tenancy.Leases);
        string id = first.Current.Id.ToString("N");
        string file = Path.Combine(ProfileRoot, id + ".json");
        var json = JsonNode.Parse(File.ReadAllText(file))!;
        json["Profile"]!["Tenancy"]!["Leases"]![0]!["Suite"] = 201;
        File.WriteAllText(file, json.ToJsonString());
        Reject(NewGame(), "profile", "resume", id);
    }

    [Fact]
    public void TwoLeasesMoveAndExpireIndependentlyAndAppointmentsDoNotOutliveTheLease()
    {
        var game = StartDay();
        int dp = game.Current!.Dp;
        Do(game, "district_move", "apartment");
        RejectLease(game, "housing_invite", "shiori", 201);
        var revision = game.Revision;
        game.ChangeLease(revision, "housing_invite", "shiori", 204);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(revision, "housing_invite", "hayate", 205)).Key);
        game.ChangeLease(game.Revision, "housing_invite", "hayate", 205);
        RejectLease(game, "housing_move", "hayate", 205, 204);
        game.ChangeLease(game.Revision, "housing_move", "shiori", 204, 208);
        for (int i = 1; i <= 5; i++)
        {
            Do(game, "rest");
            Do(game, "confirm");
            Assert.Equal(dp + 30 * i, game.Current!.Dp);
        }
        Do(game, "district_move", "apartment");
        game.ChangeLease(game.Revision, "housing_renew", "shiori", 208);
        RejectLease(game, "housing_renew", "shiori", 208);
        Do(game, "rest");
        Do(game, "confirm");
        Do(game, "district_wait");
        Assert.Equal("apartment", Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "hayate").Place);
        Do(game, "district_wait");
        Assert.False(game.Neighborhood!.Applicants.Single(a => a.Id == "hayate").Returning);
        Do(game, "rest");
        Do(game, "confirm");
        var resumed = NewGame();
        Do(resumed, "resume", game.Current!.Id.ToString("N"));
        var book = resumed.Current!.Tenancy;
        Assert.Equal(new ApartmentLease("shiori", 1, 208, 15, 15), Assert.Single(book.Leases));
        Assert.Equal(new RentReceipt(205, "hayate", 15, true), Assert.Single(book.Yesterday, row => row.Expired));
        Assert.Contains(new ApartmentVacancy(205, 8), book.Vacancies);
        Assert.Equal(210, book.Collected);
        Assert.Equal(dp + 210, resumed.Current.Dp);
        Do(resumed, "rest");
        Do(resumed, "confirm");
        Assert.Equal(dp + 225, resumed.Current!.Dp);
    }

    [Fact]
    public void FailedNightCommitsNeitherPayrollNorRentAndRetryPaysEachOnce()
    {
        var game = StartDay();
        var before = game.Current!;
        Do(game, "district_move", "apartment");
        game.ChangeLease(game.Revision, "housing_invite", "shiori", 204);
        game.ScheduleStaff(game.Revision, ["shiori"], ["shiori", "", ""]);
        Do(game, "rest");
        long ticket = game.Revision;
        using (File.Open(Path.Combine(ProfileRoot, $"{before.Id:N}.json.lock"), FileMode.OpenOrCreate,
                   FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<IOException>(() => game.Act(ticket, "confirm"));
        Assert.Equal(ticket, game.Revision);
        Assert.Equal(before.Dp, game.Current!.Dp);
        Assert.Empty(game.Current.Tenancy.Yesterday);
        Do(game, "confirm");
        Assert.Equal(before.Dp - 12 + 15, game.Current!.Dp);
        Assert.Equal(15, game.Current.Tenancy.Collected);
        Reject(game, "stale", "confirm", revision: ticket);
    }

    private static void RejectLease(Prologue game, string action, string id, int suite, int target = 0)
    {
        long revision = game.Revision;
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(revision, action, id, suite, target)).Key);
        Assert.Equal(revision, game.Revision);
    }
}
