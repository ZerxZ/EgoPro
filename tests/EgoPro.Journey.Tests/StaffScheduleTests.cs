using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class StaffScheduleTests : StarCityCase
{
    [Fact]
    public void ShiftRequiresAnIntegerWageAnEncounterAndAFreePeriod()
    {
        const string key = "data/schedules/tushan_qingzhi.erc";
        const string wage = "set_shift_wage(10)";
        var files = new Dictionary<string, string>(Files);
        foreach (string value in new[] { "0", "-1", "10000", "4294967297", "1.5", "\"12\"" })
            Invalid(Files[key].Replace(wage, $"set_shift_wage({value})"));
        Invalid(Files[key].Replace("set_scene(\"district_price_tags\")", ""));
        Invalid(Files[key].Replace("\"away\"", "\"street\""));
        files[key] = Files[key].Replace(wage, "");
        var routes = PackReader.Load(files).DistrictRoutes.ToDictionary(r => r.Id);
        Assert.Equal(0, routes["tushan_qingzhi"].ShiftWage);
        Assert.Equal(0, routes["tushan_ruotao"].ShiftWage);
        Assert.Equal(10, routes["tushan_feiying"].ShiftWage);
        Assert.Equal(12, routes["shiori"].ShiftWage);
        Assert.Equal(12, routes["hayate"].ShiftWage);

        void Invalid(string text)
        {
            files[key] = text;
            Assert.Contains(key, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
        }
    }

    [Fact]
    public void TenantAppearsOnceOnDutyAndReturnsToPublicScheduleAfterHandover()
    {
        var game = new Campaign(Pack, ProfileRoot);
        var player = game.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        game.MoveTo("apartment");
        game.ChangeLease("housing_invite", "shiori", 204);
        Assert.Throws<CampaignException>(() => game.ScheduleStaff(["shiori"], ["", "shiori", ""]));
        game.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        game.MoveTo("shop");
        game.Resume(player.Id);
        var visit = Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "shiori");
        Assert.Equal(new StreetVisitor("shiori", "shop", null, null, OnDuty: true), visit);
        Assert.Throws<CampaignException>(() => game.Meeting("shiori"));
        Assert.DoesNotContain(game.Shoppers(), customer => customer.Id == "shiori");
        Assert.Contains(game.Neighborhood.Applicants,
            a => a is { Id: "shiori", HomeWeekday: 2, HomeMinute: 540 });
        game.WaitUntilNextPeriod();
        Assert.False(game.Meeting("shiori").OnDuty);
        Assert.Equal(player.Dp - 12, game.Current!.Dp);
    }

    [Fact]
    public void APlannedShiftChangesTheForecastButAnUnfundedTenantStaysHome()
    {
        var box = Pack.Retail.First();
        var game = new Campaign(Pack with { StartingDp = box.Standard }, ProfileRoot);
        game.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        // 周六才签约，排班时还没有收到任何租金。
        for (int i = 0; i < 5; i++) game.NextDay();
        game.MoveTo("apartment");
        game.ChangeLease("housing_invite", "hayate", 204);
        game.ScheduleStaff(["hayate"], ["", "hayate", ""]);
        Assert.Contains(game.Neighborhood!.Applicants,
            a => a is { Id: "hayate", HomeWeekday: 7, HomeMinute: 840 });
        game.ConfirmBox(game.QuoteBox(box.DeckId, false));
        game.WaitUntilNextPeriod();
        Assert.Equal(0, game.Current!.Dp);
        var resident = Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "hayate");
        Assert.Equal("apartment", resident.Place);
        Assert.False(resident.OnDuty);
        Assert.Contains(game.Neighborhood.Applicants,
            a => a is { Id: "hayate", HomeWeekday: 6, HomeMinute: 840 });
    }
}
