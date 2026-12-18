using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopRosterTests : StarCityCase
{
    private readonly ShopRoster _roster = new(Pack);

    private static Duelist Owner() => new(Guid.NewGuid(), "店主", EraGender.Genderless, "astral_mecha",
        new Dictionary<string, string>(), 1, 600, []);

    [Fact]
    public void OnlyHiredWorkersCanTakeOneFreePeriodForThatDay()
    {
        var person = Pack.DistrictRoutes.Single(route => route.Id == "shiori");
        Assert.True(ShopRoster.Free(person, 1, 540));
        Assert.False(ShopRoster.Free(person, 6, 540));
        Assert.True(ShopRoster.Free(person, 7, 1080));
        Assert.False(ShopRoster.Free(person, 8, 1080));
        Assert.False(ShopRoster.Free(person, 1, 541));

        var owner = Owner();
        void RejectSchedule(string[] hired, string[] slots)
        {
            var error = Assert.Throws<CampaignException>(() => _roster.Schedule(owner, hired, slots));
            Assert.Equal("error.intent", error.Key);
        }
        RejectSchedule(["shiori"], ["shiori", ""]);
        RejectSchedule(["shiori", "shiori"], ["shiori", "", ""]);
        RejectSchedule(["hayate"], ["shiori", "", ""]);
        RejectSchedule(["hayate"], ["hayate", "", ""]);
        RejectSchedule(["tushan_feiying"], ["tushan_feiying", "tushan_feiying", ""]);
        RejectSchedule(["tushan_ruotao"], ["tushan_ruotao", "", ""]);
        RejectSchedule(["unknown"], ["", "", ""]);
        RejectSchedule([], ["", null!, ""]);
        Assert.True(_roster.Valid(owner));

        string[] team = ["shiori", "tushan_feiying", "tushan_qingzhi"];
        var scheduled = _roster.Schedule(owner, team, team);
        team[0] = "hayate";
        Assert.Equal("shiori", scheduled.Journal.Staff.Hired[0]);
        Assert.Equal("shiori", scheduled.Journal.Staff.Today[0].Worker);
        Assert.Same(scheduled, _roster.Schedule(scheduled, scheduled.Journal.Staff.Hired, scheduled.Journal.Staff.Hired));
    }

    [Fact]
    public void WageComesFromCurrentDpBeforeOrdersAndIgnoresRestockingReserve()
    {
        var owner = Owner() with { Dp = 12, Journal = ShopJournal.Empty with { Automation = new(Reserve: 500) } };
        var scheduled = _roster.Schedule(owner, ["shiori"], ["shiori", "", ""]);
        Assert.Equal("shiori", ShopRoster.Attending(scheduled));
        var poor = scheduled with { Dp = 11 };
        Assert.Empty(ShopRoster.Attending(poor));
        var shift = new ShopShift(new ShopCustomers(Pack), [], ["hayate"]);
        var closed = shift.Close(poor) with { Clock = new(Minute: 840) };
        Assert.Equal(11, closed.Dp);
        Assert.Equal(ShiftStatus.Unfunded, Assert.Single(closed.Journal.Staff.Today).Status);
        Assert.Empty(closed.Journal.Today);
        Assert.True(_roster.Valid(closed));

        var paid = shift.Close(scheduled) with { Clock = new(Minute: 840) };
        Assert.Equal(0, paid.Dp);
        var worked = Assert.Single(paid.Journal.Staff.Today);
        Assert.Equal((12, 0, 0L), (worked.Paid, worked.Sold, worked.Revenue));
        var visit = Assert.Single(paid.Journal.Today);
        Assert.True(visit.Remote);
        Assert.Equal("shiori", visit.Clerk);
        Assert.True(_roster.Valid(paid));
    }

    [Fact]
    public void ClosedPeriodsCannotChangeAndFiringKeepsHistoryAtTheOriginalWage()
    {
        var scheduled = _roster.Schedule(Owner(), ["shiori"], ["shiori", "", ""]);
        var updatedRates = new ShopRoster(Pack with
        {
            DistrictRoutes = [.. Pack.DistrictRoutes.Select(r => r.Id == "shiori" ? r with { ShiftWage = 30 } : r)]
        });
        Assert.Same(scheduled, updatedRates.Schedule(scheduled, ["shiori"], ["shiori", "", ""]));
        var shift = new ShopShift(new ShopCustomers(Pack), [], []);
        var afternoon = shift.Close(scheduled) with { Clock = new(Minute: 840) };
        Assert.Throws<CampaignException>(() => _roster.Schedule(afternoon, [], ["", "", ""]));
        Assert.Throws<CampaignException>(() => _roster.Schedule(Owner() with { Clock = new(Minute: 840) },
            ["shiori"], ["shiori", "", ""]));
        var dismissed = updatedRates.Schedule(afternoon, [], ["shiori", "", ""]);
        Assert.Empty(dismissed.Journal.Staff.Hired);
        Assert.Equal(12, Assert.Single(dismissed.Journal.Staff.Today).Paid);
        var archive = ShopStaff.Empty with { Yesterday = dismissed.Journal.Staff.Today };
        var morning = Owner() with { Day = 2, Journal = ShopJournal.Empty with { Staff = archive } };
        Assert.False(updatedRates.Valid(morning with { Day = 1 }));
        var rehired = updatedRates.Schedule(morning, ["shiori"], ["shiori", "", ""]);
        Assert.Equal(12, Assert.Single(rehired.Journal.Staff.Yesterday).Paid);
        Assert.Equal(30, Assert.Single(rehired.Journal.Staff.Today).Wage);
    }

    [Fact]
    public void ClerkTotalsRequireMatchingVisitsAndExcludeManualSales()
    {
        var worked = new StaffShift(540, "shiori", 12, ShiftStatus.Worked, 1, 100);
        var sale = new ShopEntry(540, "hayate", ShopOutcome.Auto, 90000313, 100) { Clerk = "shiori", Remote = true };
        var manual = new ShopEntry(540, "", ShopOutcome.Manual, 90000314, 70);
        bool Valid(StaffShift shift, params ShopEntry[] rows) => _roster.Valid(Owner() with
        {
            Clock = new(Minute: 840),
            Journal = ShopJournal.Empty with { Staff = new([], [shift], []), Today = [.. rows] }
        });

        Assert.True(Valid(worked, manual, sale));
        Assert.False(Valid(worked, sale with { Clerk = "" }));
        Assert.False(Valid(worked, sale with { Clerk = "tushan_feiying" }));
        Assert.False(Valid(worked, sale with { Buyer = "shiori" }));
        Assert.False(Valid(worked, sale with { Minute = 840 }));
        Assert.False(Valid(worked, sale with { Price = 101 }));
        Assert.False(Valid(worked, manual with { Clerk = "shiori" }, sale));
        Assert.False(Valid(worked, sale, sale with { Buyer = "another", Outcome = ShopOutcome.Empty, Price = 0 }));
        Assert.False(Valid(worked with { Status = ShiftStatus.Unfunded }, sale));
        Assert.False(Valid(worked with { Status = ShiftStatus.Pending }, sale));
        Assert.False(Valid(worked with { Sold = 2 }, sale));
        Assert.False(Valid(worked with { Wage = 0 }, sale));
    }
}
