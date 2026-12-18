using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ApartmentRentTests : StarCityCase
{
    private readonly ApartmentRent _rent = new(Pack with
    {
        Apartments = [new(202, 15, 3), new(203, 30, 2), new(204, 20, 7)]
    });

    private static Duelist Owner() => new(Guid.NewGuid(), "店主", EraGender.Genderless, "astral_mecha",
        new Dictionary<string, string> { ["shiori"] = "lyra_magica", ["hayate"] = "chrono_dragon" }, 1, 600, []);

    private Duelist Morning(Duelist player) => _rent.CloseNight(player) with { Day = player.Day + 1 };

    [Fact]
    public void TransferKeepsTermsAndOnlyTheCurrentRoomCanBeClosed()
    {
        var first = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "shiori", 203));
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "hayate", 202));
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_invite", "hayate", 201));
        var both = Morning(_rent.Change(first, "housing_invite", "hayate", 203));
        Assert.Throws<CampaignException>(() => _rent.Change(both, "housing_move", "shiori", 202, 203));
        Assert.Throws<CampaignException>(() => _rent.Change(both, "housing_end", "hayate", 202));
        var single = _rent.Change(both, "housing_end", "hayate", 203);
        var moved = _rent.Change(single, "housing_move", "shiori", 202, 203);
        Assert.Throws<CampaignException>(() => _rent.Change(moved, "housing_end", "shiori", 202));
        Assert.Equal(new ApartmentLease("shiori", 1, 203, 15, 4), Assert.Single(moved.Tenancy.Leases));
        Assert.Equal(new ApartmentVacancy(202, 2), Assert.Single(moved.Tenancy.Vacancies));
        var next = Morning(moved);
        Assert.Equal(new RentReceipt(203, "shiori", 15, false), Assert.Single(next.Tenancy.Yesterday));
        Assert.Equal((660, 60L), (next.Dp, next.Tenancy.Collected));
    }

    [Fact]
    public void LastNightPaysOnceAndOnlyTheLatestReceiptsAreKept()
    {
        var first = _rent.Change(Owner(), "housing_invite", "hayate", 203);
        var both = _rent.Change(first, "housing_invite", "shiori", 202);
        var third = Morning(Morning(both));
        Assert.Collection(third.Tenancy.Yesterday,
            row => Assert.Equal(new RentReceipt(202, "shiori", 15, false), row),
            row => Assert.Equal(new RentReceipt(203, "hayate", 30, true), row));
        Assert.Equal(new ApartmentVacancy(203, 3), Assert.Single(third.Tenancy.Vacancies));
        var fourth = Morning(third);
        Assert.Empty(fourth.Tenancy.Leases);
        Assert.True(Assert.Single(fourth.Tenancy.Yesterday).Expired);
        var fifth = Morning(fourth);
        Assert.Empty(fifth.Tenancy.Yesterday);
        Assert.Equal((705, 105L), (fifth.Dp, fifth.Tenancy.Collected));
        Assert.True(_rent.Valid(fifth));
    }

    [Fact]
    public void RenewalAddsOneCurrentTermWithoutRepricingOrResettingTheLease()
    {
        var first = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        Assert.Throws<CampaignException>(() => _rent.Change(first, "housing_renew", "shiori", 202));
        var moved = _rent.Change(Morning(first), "housing_move", "shiori", 202, 204);
        Assert.True(_rent.CanRenew(moved, Assert.Single(moved.Tenancy.Leases)));
        var renewed = _rent.Change(moved, "housing_renew", "shiori", 204);
        Assert.Equal(new ApartmentLease("shiori", 1, 204, 15, 11), Assert.Single(renewed.Tenancy.Leases));
        Assert.False(_rent.CanRenew(renewed, Assert.Single(renewed.Tenancy.Leases)));
        Assert.Equal(630, Morning(renewed).Dp);
    }

    [Fact]
    public void CorruptOccupancyAndReceiptsAreRejectedAndBalanceCannotOverflow()
    {
        var owner = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        var next = Morning(owner);
        var book = next.Tenancy;
        var lease = Assert.Single(book.Leases);
        bool Valid(ApartmentBook candidate) => _rent.Valid(next with { Tenancy = candidate });
        Assert.False(Valid(book with { Leases = [lease, lease with { Suite = 203, StartDay = 2 }] }));
        Assert.False(Valid(book with { Vacancies = [new(202, 1)] }));
        Assert.False(Valid(book with { Vacancies = [new(204, 3)] }));
        Assert.False(Valid(book with { Yesterday = [] }));
        Assert.False(Valid(book with { Collected = 14 }));
        Assert.False(Valid(book with { Leases = [lease with { Rent = 99 }] }));
        var error = Assert.Throws<CampaignException>(() => _rent.CloseNight(owner with { Dp = int.MaxValue }));
        Assert.Equal("error.limit", error.Key);
        Assert.Equal(0, owner.Tenancy.Collected);
    }

    [Fact]
    public void BuildingDefaultAndCustomInvitePricesDoNotRepriceExistingLeases()
    {
        var day1 = _rent.Change(Owner(), "housing_invite", "shiori", 202);
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_default", "", 0, -1));
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_default", "", 0, ApartmentUnit.MaxRent + 1));
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_default", "shiori", 0, 20));
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_default", "", 201, 20));
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_default", "", 202, 20));

        var raisedDefault = _rent.Change(day1, "housing_default", "", 0, 25);
        Assert.Equal(25, raisedDefault.Tenancy.DefaultRent);
        Assert.Equal(15, Assert.Single(raisedDefault.Tenancy.Leases).Rent);

        var withHayate = _rent.Change(raisedDefault, "housing_invite", "hayate", 203);
        Assert.Equal(new ApartmentLease("hayate", 1, 203, 25, 3),
            withHayate.Tenancy.Leases.Single(l => l.Tenant == "hayate"));

        var day2 = Morning(withHayate);
        Assert.Equal((640, 40L), (day2.Dp, day2.Tenancy.Collected));
        var freeDefault = _rent.Change(day2, "housing_default", "", 0, 0);
        Assert.Equal(0, freeDefault.Tenancy.DefaultRent);
        Assert.Equal(40L, freeDefault.Tenancy.Collected);
        Assert.Equal(15, freeDefault.Tenancy.Yesterday.Single(r => r.Tenant == "shiori").Rent);

        var vacated = _rent.Change(freeDefault, "housing_end", "hayate", 203);
        var hayateFree = _rent.Change(vacated, "housing_invite", "hayate", 203);
        Assert.Equal(new ApartmentLease("hayate", 2, 203, 0, 0),
            hayateFree.Tenancy.Leases.Single(l => l.Tenant == "hayate"));

        var vacatedAgain = _rent.Change(hayateFree, "housing_end", "hayate", 203);
        var customPaid = _rent.Change(vacatedAgain, "housing_invite", "hayate", 203, 18);
        Assert.Equal(new ApartmentLease("hayate", 2, 203, 18, 4),
            customPaid.Tenancy.Leases.Single(l => l.Tenant == "hayate"));
        Assert.True(_rent.Valid(customPaid));
    }

    [Fact]
    public void ReductionsApplyImmediatelyWhileRentHikesWaitForRenewalWithoutBackbilling()
    {
        var day1 = _rent.Change(Owner(), "housing_invite", "shiori", 202); // 15 DP, 3 nights -> EndDay 4
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_rate", "shiori", 202, 15));
        Assert.Throws<CampaignException>(() => _rent.Change(day1, "housing_rate", "shiori", 201, 10));

        // 涨租预约不改当期租金，换房一并保留，未续租的夜晚仍按旧价 15 结算。
        var scheduled = _rent.Change(day1, "housing_rate", "shiori", 202, 25);
        Assert.Throws<CampaignException>(() => _rent.Change(scheduled, "housing_rate", "shiori", 202, 25));
        var lease1 = Assert.Single(scheduled.Tenancy.Leases);
        Assert.Equal((15, 25, 0), (lease1.Rent, lease1.NextRent, lease1.AdjustedDay));

        var day2 = Morning(scheduled);
        Assert.Equal((615, 15L), (day2.Dp, day2.Tenancy.Collected));
        var moved = _rent.Change(day2, "housing_move", "shiori", 202, 204);
        Assert.Equal(25, Assert.Single(moved.Tenancy.Leases).NextRent);

        // 取消涨租再重新预约，随后续租生效。
        var canceled = _rent.Change(moved, "housing_rate", "shiori", 204, 15);
        Assert.Null(Assert.Single(canceled.Tenancy.Leases).NextRent);
        var rescheduled = _rent.Change(canceled, "housing_rate", "shiori", 204, 28);
        var renewed = _rent.Change(rescheduled, "housing_renew", "shiori", 204);
        var afterRenew = Assert.Single(renewed.Tenancy.Leases);
        Assert.Equal((28, (int?)null, 11, 2), (afterRenew.Rent, afterRenew.NextRent, afterRenew.EndDay, afterRenew.AdjustedDay));
        Assert.Equal(15, Assert.Single(renewed.Tenancy.Yesterday).Rent);
        Assert.True(_rent.Valid(renewed));

        var day3 = Morning(renewed);
        Assert.Equal((643, 43L), (day3.Dp, day3.Tenancy.Collected));
        Assert.Equal(28, Assert.Single(day3.Tenancy.Yesterday).Rent);

        // 随时减租立即生效，不改写昨晚 28 DP 的收据和原到期日。
        var reduced = _rent.Change(day3, "housing_rate", "shiori", 204, 10);
        var afterReduce = Assert.Single(reduced.Tenancy.Leases);
        Assert.Equal((10, (int?)null, 11, 3), (afterReduce.Rent, afterReduce.NextRent, afterReduce.EndDay, afterReduce.AdjustedDay));
        Assert.Equal(28, Assert.Single(reduced.Tenancy.Yesterday).Rent);
        Assert.True(_rent.Valid(reduced));

        var day4 = Morning(reduced);
        Assert.Equal((653, 53L), (day4.Dp, day4.Tenancy.Collected));

        // 随时免租立即取消到期日，不改写历史。
        var waived = _rent.Change(day4, "housing_rate", "shiori", 204, 0);
        var afterWaive = Assert.Single(waived.Tenancy.Leases);
        Assert.True(afterWaive.IsFree);
        Assert.Equal((0, 0, (int?)null, 4), (afterWaive.Rent, afterWaive.EndDay, afterWaive.NextRent, afterWaive.AdjustedDay));
        Assert.False(_rent.CanRenew(waived, afterWaive));
        Assert.Equal(53L, waived.Tenancy.Collected);
        Assert.True(_rent.Valid(waived));

        var day5 = Morning(waived);
        Assert.Equal((653, 53L), (day5.Dp, day5.Tenancy.Collected));
        Assert.Equal(new RentReceipt(204, "shiori", 0, false), Assert.Single(day5.Tenancy.Yesterday));
        Assert.True(_rent.Valid(day5));
    }

    [Fact]
    public void UnrenewedScheduledHikeExpiresAtOriginalRent()
    {
        var day1 = _rent.Change(Owner(), "housing_invite", "hayate", 203); // 30 DP, 2 nights -> EndDay 3
        var hiked = _rent.Change(day1, "housing_rate", "hayate", 203, 50);
        var day3 = Morning(Morning(hiked));
        Assert.Empty(day3.Tenancy.Leases);
        Assert.Equal(new RentReceipt(203, "hayate", 30, true), Assert.Single(day3.Tenancy.Yesterday));
        Assert.Equal((660, 60L), (day3.Dp, day3.Tenancy.Collected));
        Assert.True(_rent.Valid(day3));
    }

    [Fact]
    public void FreeRentValidatesHistoryAndRejectsTamperedLeasesAndReceipts()
    {
        var day1 = _rent.Change(Owner(), "housing_invite_free", "shiori", 204);
        var day2 = Morning(day1);
        var book = day2.Tenancy;
        var lease = Assert.Single(book.Leases);
        bool Valid(ApartmentBook candidate) => _rent.Valid(day2 with { Tenancy = candidate });

        Assert.True(Valid(book));
        Assert.False(Valid(book with { DefaultRent = -1 }));
        Assert.False(Valid(book with { DefaultRent = ApartmentUnit.MaxRent + 1 }));
        Assert.False(Valid(book with { Leases = [lease with { Rent = 15, EndDay = 8 }] }));
        Assert.False(Valid(book with { Leases = [lease with { EndDay = 8 }] }));
        Assert.False(Valid(book with { Leases = [lease with { NextRent = 20 }] }));
        Assert.False(Valid(book with { Leases = [lease with { AdjustedDay = 3 }] }));
        Assert.False(Valid(book with { Yesterday = [new(204, "shiori", 0, true)] }));
        Assert.False(Valid(book with { Yesterday = [] }));

        var resumed = _rent.Change(day2, "housing_resume", "shiori", 204, 22);
        var paidLease = Assert.Single(resumed.Tenancy.Leases);
        Assert.True(_rent.Valid(resumed));
        Assert.False(_rent.Valid(resumed with
        {
            Tenancy = resumed.Tenancy with { Leases = [paidLease with { NextRent = 22 }] }
        }));
        Assert.False(_rent.Valid(resumed with
        {
            Tenancy = resumed.Tenancy with { Leases = [paidLease with { NextRent = 10 }] }
        }));
        Assert.False(_rent.Valid(resumed with { Tenancy = resumed.Tenancy with { Yesterday = [] } }));
    }

    [Fact]
    public void PaidAndFreeTenantsCoexistSevenNightsAndResumingRentRequiresTenantOnSite()
    {
        var game = StartDay();
        int startDp = game.Current!.Dp;
        Do(game, "district_move", "apartment");

        // 201 始终自住，免租、调租、恢复收费都不得作用于 201。
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() =>
            game.ChangeLease(game.Revision, "housing_invite_free", "shiori", 201)).Key);

        game.ChangeLease(game.Revision, "housing_invite", "hayate", 202);
        game.ChangeLease(game.Revision, "housing_invite_free", "shiori", 204);
        game.ChangeLease(game.Revision, "housing_move", "shiori", 204, 208);

        // 免租户在公寓内照常出现、可保留日程、不触发续租，且连续七晚后仍留住。
        Assert.Equal("apartment", Assert.Single(game.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Assert.False(game.CanRenew(game.Current!.Tenancy.Leases.Single(l => l.Tenant == "shiori")));
        Assert.True(game.Neighborhood.Applicants.Single(a => a.Id == "shiori").Returning);

        for (int night = 1; night <= 6; night++)
        {
            Do(game, "rest");
            Do(game, "confirm");
        }
        // 第 7 天傍晚：林飒租期将满无返家时段，白栞免租仍保留返家预测。
        Do(game, "district_wait");
        Do(game, "district_wait");
        Assert.False(game.Neighborhood!.Applicants.Single(a => a.Id == "hayate").Returning);
        Assert.True(game.Neighborhood.Applicants.Single(a => a.Id == "shiori").Returning);

        // 第 7 晚结算后（第 8 天周一 09:00）：林飒到期腾房，白栞仍在 208 室且在家。
        Do(game, "rest");
        Do(game, "confirm");
        var reloaded = NewGame();
        Do(reloaded, "resume", game.Current!.Id.ToString("N"));
        Assert.Equal(startDp + 105, reloaded.Current!.Dp);
        Assert.Equal(105, reloaded.Current.Tenancy.Collected);
        var remainingLease = Assert.Single(reloaded.Current.Tenancy.Leases);
        Assert.Equal(new ApartmentLease("shiori", 1, 208, 0, 0), remainingLease);
        Assert.Contains(new RentReceipt(202, "hayate", 15, true), reloaded.Current.Tenancy.Yesterday);
        Assert.Contains(new RentReceipt(208, "shiori", 0, false), reloaded.Current.Tenancy.Yesterday);
        Assert.Equal("apartment", Assert.Single(reloaded.Neighborhood!.Visitors, v => v.Id == "shiori").Place);

        Do(reloaded, "district_move", "apartment");
        // 排班到店值班时，本人不在公寓，不能恢复收费。
        reloaded.ScheduleStaff(reloaded.Revision, ["shiori"], ["shiori", "", ""]);
        Assert.Equal("error.not_here", Assert.Throws<CampaignException>(() =>
            reloaded.ChangeLease(reloaded.Revision, "housing_resume", "shiori", 208, 18)).Key);
        Assert.True(Assert.Single(reloaded.Current!.Tenancy.Leases).IsFree);

        // 撤销排班后进入 14:00 公开到店时段，仍不在公寓，不能恢复收费。
        reloaded.ScheduleStaff(reloaded.Revision, ["shiori"], ["", "", ""]);
        Do(reloaded, "district_wait");
        Assert.Equal("shop", Assert.Single(reloaded.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        Assert.Equal("error.not_here", Assert.Throws<CampaignException>(() =>
            reloaded.ChangeLease(reloaded.Revision, "housing_resume", "shiori", 208, 18)).Key);

        // 次日周二 09:00 白栞在家，当面确认新约恢复收费，不追收前八天免租期间费用。
        Do(reloaded, "rest");
        Do(reloaded, "confirm");
        Do(reloaded, "district_move", "apartment");
        Assert.Equal("apartment", Assert.Single(reloaded.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        reloaded.ChangeLease(reloaded.Revision, "housing_resume", "shiori", 208, 18);
        var resumedLease = Assert.Single(reloaded.Current!.Tenancy.Leases);
        Assert.Equal((18, 16, 9), (resumedLease.Rent, resumedLease.EndDay, resumedLease.AdjustedDay));
        Assert.Equal(105, reloaded.Current.Tenancy.Collected);

        // 读档与次晨收租均正常。
        var afterReload = NewGame();
        Do(afterReload, "resume", reloaded.Current.Id.ToString("N"));
        Do(afterReload, "rest");
        Do(afterReload, "confirm");
        Assert.Equal(startDp + 123, afterReload.Current!.Dp);
        Assert.Equal(123, afterReload.Current.Tenancy.Collected);
        Assert.Equal(new RentReceipt(208, "shiori", 18, false), Assert.Single(afterReload.Current.Tenancy.Yesterday));
    }
}
