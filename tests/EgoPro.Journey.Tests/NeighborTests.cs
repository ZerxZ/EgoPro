using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class NeighborTests : StarCityCase
{
    [Fact]
    public void FullCapacityInARealSaveKeepsWalletsDoorsAndHistoricReceiptsSeparate()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var owner = world.Create("店主", EraGender.Female, LivePack.Decks[0].Id,
            new Registration("海风公寓", "潮汐铺", 1_000_000));
        Assert.Equal(180, LivePack.Neighbors.Count);
        Assert.DoesNotContain(owner.Wallets.Keys, LivePack.Neighbors.ContainsKey);
        world.MoveTo("apartment");
        world.ChangeLease("housing_expand", "", 0, 3);
        world.ChangeLease("housing_venue", "venue_cafe", 0, 280);
        for (int id = 0; id <= ResidentialAnnex.Limit; id++)
        {
            if (id > 0) world.ChangeLease("housing_annex", "", 0, ResidentialAnnex.Price(id - 1), id);
            foreach (var unit in ApartmentRent.Units(LivePack, world.Current!.Tenancy, id))
            {
                string tenant = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).First().Route.Id;
                world.ChangeLease("housing_invite", tenant, unit.Suite);
            }
        }
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_annex", "", 0, 11200, 21));
        var filled = world.Resume(owner.Id);
        Assert.Equal(175, filled.Tenancy.Leases.Length);
        Assert.Equal(175, filled.Tenancy.Leases.DistinctBy(l => l.Tenant).Count());
        Assert.Empty(filled.Tenancy.Vacancies);
        Assert.Equal(owner.Wallets.Count + 175, filled.Wallets.Count);
        world.WaitUntilNextPeriod();
        world.WaitUntilNextPeriod();
        var lastTower = world.Neighborhood!.Visitors.Where(v => v.Place == "apartment").ToList();
        Assert.Equal(8, lastTower.Count);
        Assert.All(lastTower, v => Assert.Contains(filled.Tenancy.Leases, l => l.Tenant == v.Id && l.Building == 20));
        world.NextDay();
        var next = new Campaign(LivePack, ProfileRoot).Resume(owner.Id);
        var statement = ShopStatement.Read(next, true)!;
        Assert.Equal(175, next.Tenancy.Yesterday.DistinctBy(r => (r.Building, r.Suite)).Count());
        Assert.Equal(167 * 15 + 8 * 20, statement.Rent);
        Assert.Equal(18 + 60 * 3, statement.Venues);
        Assert.Equal(0, statement.Other);
        foreach (var row in next.Tenancy.Yesterday)
        {
            var route = LivePack.Neighbors[row.Tenant].Route;
            Assert.Equal(route.WalletDp + route.DailyIncome - route.LivingCost - row.Rent, next.Wallets[row.Tenant]);
        }
    }

    [Fact]
    public void MassExpiryAcrossSameSuitesReconcilesCheckoutArrearsReleasingQueriesAndReload()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var owner = world.Create("店主", EraGender.Female, LivePack.Decks[0].Id,
            new Registration("海风公寓", "潮汐铺", 1_000_000));
        world.MoveTo("apartment");
        world.ChangeLease("housing_expand", "", 0, 3);
        world.ChangeLease("housing_venue", "venue_cafe", 0, 280);

        // 主楼 202 先签白栞，稍后迁往 20 号附楼同号 202；1 号附楼 201 免租签林飒，202 高租签街坊使第 7 晚欠租到期。
        string debtor = "";
        DistrictRoute debtorRoute = null!;

        // 模拟满租下的高频查询：跨楼栋与街区读取在场视图、逐户对账可达性、寻人与卡店客流。
        void ProbeQueries()
        {
            var state = world.Current!;
            var view = world.Neighborhood!;
            foreach (var applicant in view.Applicants)
                _ = view.CanMeetForRent(state, applicant.Id);
            _ = ApartmentRent.LocalOffers(state, LivePack.Neighbors).ToArray();
            foreach (var lease in state.Tenancy.Leases.Where(l => l.Building == state.Clock.Building))
                _ = world.CanRenew(lease);
            foreach (var activity in LivePack.Activities)
                _ = world.Locate(activity);
            _ = world.Shoppers();
            _ = world.Inquiries();
        }

        for (int id = 0; id <= ResidentialAnnex.Limit; id++)
        {
            if (id > 0) world.ChangeLease("housing_annex", "", 0, ResidentialAnnex.Price(id - 1), id);
            foreach (var unit in ApartmentRent.Units(LivePack, world.Current!.Tenancy, id))
            {
                if (id == 0 && unit.Suite == 202)
                    world.ChangeLease("housing_invite", "shiori", 202);
                else if (id == 1 && unit.Suite == 201)
                    world.ChangeLease("housing_invite_free", "hayate", 201);
                else if (id == 1 && unit.Suite == 202)
                {
                    debtor = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).First().Route.Id;
                    debtorRoute = LivePack.Neighbors[debtor].Route;
                    world.ChangeLease("housing_invite", debtor, 202, 1000);
                }
                else if (id == 20 && unit.Suite == 202)
                    continue;
                else
                {
                    string tenant = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).First().Route.Id;
                    world.ChangeLease("housing_invite", tenant, unit.Suite);
                }
            }
            ProbeQueries();
        }

        // 将主楼 202 的白栞跨楼迁到 20 号附楼同号 202，再把腾出的主楼 202 补满至 175 户。
        world.ChangeLease("housing_enter", "", 0, 0, 0);
        world.ChangeLease("housing_relocate", "shiori", 202, 202, 20);
        world.ChangeLease("housing_enter", "", 0, 0, 0);
        string main202Tenant = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).First().Route.Id;
        world.ChangeLease("housing_invite", main202Tenant, 202);
        Assert.Equal(175, world.Current!.Tenancy.Leases.Length);
        Assert.Empty(world.Current.Tenancy.Vacancies);

        for (int night = 1; night <= 5; night++)
        {
            ProbeQueries();
            var morning = world.NextDay();
            Assert.Equal(0, ShopStatement.Read(morning, true)!.Other);
        }

        // 第 6 天（剩 2 晚）：20 号附楼 202 续租，2 号附楼 202 提前退租，其余 172 份有偿租约留待第 7 晚集中到期。
        world.MoveTo("apartment");
        world.ChangeLease("housing_enter", "", 0, 0, 20);
        world.ChangeLease("housing_renew", "shiori", 202);
        world.ChangeLease("housing_enter", "", 0, 0, 2);
        string earlyCheckout = world.Current!.Tenancy.Leases.Single(l => l.Building == 2 && l.Suite == 202).Tenant;
        world.ChangeLease("housing_end", earlyCheckout, 202);
        ProbeQueries();

        world.NextDay(); // 第 7 天（周日）
        world.MoveTo("shop");
        ProbeQueries();
        var day8 = new Campaign(LivePack, ProfileRoot).Resume(owner.Id);
        Assert.Equal(7, day8.Day);
        world = new Campaign(LivePack, ProfileRoot);
        world.Resume(owner.Id);
        day8 = world.NextDay(); // 第 7 晚（周日夜）172 户集中到期 -> 第 8 天（周一 09:00）

        var reloadedDay8 = new Campaign(LivePack, ProfileRoot).Resume(owner.Id);
        Assert.Equal(8, reloadedDay8.Day);
        Assert.Equal(2, reloadedDay8.Tenancy.Leases.Length);
        Assert.Equal(173, reloadedDay8.Tenancy.Vacancies.Length);
        Assert.Equal(175, reloadedDay8.Tenancy.Leases.Select(l => (l.Building, l.Suite))
            .Concat(reloadedDay8.Tenancy.Vacancies.Select(v => (v.Building, v.Suite))).Distinct().Count());
        Assert.Equal(6, reloadedDay8.Tenancy.Vacancies.Single(v => v.Building == 2 && v.Suite == 202).Since);
        Assert.Equal(172, reloadedDay8.Tenancy.Vacancies.Count(v => v.Since == 8));
        Assert.Equal(174, reloadedDay8.Tenancy.Yesterday.Length);
        Assert.Equal(172, reloadedDay8.Tenancy.Yesterday.Count(r => r.Expired));
        Assert.Equal(18 + 60 * 3, ShopStatement.Read(reloadedDay8, true)!.Venues);
        Assert.Equal(0, ShopStatement.Read(reloadedDay8, true)!.Other);

        // 周日无店外收入，欠租到期的街坊周一晨钱包为 0，在主楼晨间柜台无可付金额，不应显示可当面收款。
        int weekdayNet = debtorRoute.DailyIncome - debtorRoute.LivingCost;
        long expectedDue = 7 * 1000L - debtorRoute.WalletDp - 5 * weekdayNet;
        Assert.Equal(expectedDue, reloadedDay8.Tenancy.Arrears[debtor]);
        Assert.Equal(0, reloadedDay8.Wallets[debtor]);
        world.MoveTo("apartment");
        ProbeQueries();
        Assert.False(world.Neighborhood!.CanMeetForRent(world.Current!, debtor));
        Assert.Equal("error.not_here", Assert.Throws<CampaignException>(() =>
            world.ChangeLease("housing_collect", debtor, 0, expectedDue)).Key);
        Assert.DoesNotContain(ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors), n => n.Route.Id == debtor);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite", debtor, 202));

        // 集中到期后同号空房（主楼 202、1 号附楼 202、2 号附楼 202 等）重新招租，老住户再签约保留既有钱包余额。
        var walletSnapshot = world.Current!.Wallets;
        int[] targetBuildings = [0, 1, 2];
        foreach (int b in targetBuildings)
        {
            if (world.Current.Clock.Building != b) world.ChangeLease("housing_enter", "", 0, 0, b);
            string candidate = ApartmentRent.LocalOffers(world.Current, LivePack.Neighbors).First().Route.Id;
            bool existed = walletSnapshot.TryGetValue(candidate, out long priorCash);
            world.ChangeLease("housing_invite", candidate, 202);
            if (existed) Assert.Equal(priorCash, world.Current.Wallets[candidate]);
        }
        Assert.Equal(5, world.Current.Tenancy.Leases.Length);
        Assert.Equal(170, world.Current.Tenancy.Vacancies.Length);
        Assert.Equal(4, world.Current.Tenancy.Leases.Count(l => l.Suite == 202));

        // 推进至第 9 天（周二 09:00）：周一店外净收入到账，商铺客流按 5 户重算；主楼柜台部分补交后立即结束当次可收状态。
        var day9 = world.NextDay();
        Assert.Equal(18 + 5 * 3, ShopStatement.Read(day9, true)!.Venues);
        Assert.Equal(0, ShopStatement.Read(day9, true)!.Other);
        Assert.Equal(weekdayNet, day9.Wallets[debtor]);

        world.MoveTo("apartment");
        Assert.True(world.Neighborhood!.CanMeetForRent(world.Current!, debtor));
        world.ChangeLease("housing_collect", debtor, 0, weekdayNet);
        long remainingDue = expectedDue - weekdayNet;
        Assert.Equal(remainingDue, world.Current!.Tenancy.Arrears[debtor]);
        Assert.Equal(0, world.Current.Wallets[debtor]);
        Assert.False(world.Neighborhood!.CanMeetForRent(world.Current, debtor));
        Assert.Equal("error.not_here", Assert.Throws<CampaignException>(() =>
            world.ChangeLease("housing_collect", debtor, 0, remainingDue)).Key);
        Assert.Equal(0, ShopStatement.Read(world.Current, false)!.Other);

        world.ChangeLease("housing_waive", debtor, 0, remainingDue);
        Assert.Empty(world.Current.Tenancy.Arrears);

        var fresh = new Campaign(LivePack, ProfileRoot);
        Assert.Contains(fresh.List(), p => p.Id == owner.Id);
        var finalState = fresh.Resume(owner.Id);
        Assert.Empty(finalState.Tenancy.Arrears);
        Assert.Equal(5, finalState.Tenancy.Leases.Length);
        Assert.Equal(170, finalState.Tenancy.Vacancies.Length);
        Assert.Equal(0, ShopStatement.Read(finalState, false)!.Other);
    }

    [Fact]
    public void LocalContactsKeepTheirCashThroughMovingOutAndCanSettleAtTheMorningDesk()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var owner = world.Create("店主", EraGender.Female, LivePack.Decks[0].Id);
        world.MoveTo("apartment");
        var offers = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).ToArray();
        Assert.Equal(4, offers.Length);
        var first = offers[0].Route;
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite", "local_15_studio", 202));
        world.ChangeLease("housing_invite", first.Id, 202, first.WalletDp + 25);
        Assert.DoesNotContain(world.Neighborhood!.Visitors, v => v.Id == first.Id);
        world.WaitUntilNextPeriod();
        Assert.True(world.Neighborhood!.CanMeetForRent(world.Current!, first.Id));
        world.NextDay();
        world.MoveTo("apartment");
        world.ChangeLease("housing_end", first.Id, 202);
        world.ChangeLease("housing_annex", "", 0, 1200, 1);
        Assert.False(world.Neighborhood!.CanMeetForRent(world.Current!, first.Id));
        world.ChangeLease("housing_enter", "", 0);
        world.ChangeLease("housing_collect", first.Id, 0, 25);
        var paid = world.Resume(owner.Id);
        Assert.Equal(first.DailyIncome - first.LivingCost - 25, paid.Wallets[first.Id]);
        Assert.Empty(paid.Tenancy.Arrears);
        Assert.Equal(0, ShopStatement.Read(paid, false)!.Other);
        Assert.False(world.Neighborhood!.CanMeetForRent(paid, first.Id));
    }

    [Fact]
    public void ThirtyDaysOfSharedStaffRentalAndCommerceReconcileAcrossMovesAndFreshSessions()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var owner = world.Create("店主", EraGender.Female, LivePack.Decks[0].Id);
        world.MoveTo("apartment");
        world.ChangeLease("housing_venue", "venue_cafe", 0, 280);
        world.ChangeLease("housing_invite", "shiori", 204);
        world.ChangeLease("housing_annex", "", 0, 1200, 1);
        for (int i = 0; i < 7; i++)
        {
            var local = ApartmentRent.LocalOffers(world.Current!, LivePack.Neighbors).First();
            world.ChangeLease("housing_invite_free", local.Route.Id, i < 3 ? 201 + i : 202 + i);
        }

        var shiori = LivePack.DistrictRoutes.Single(r => r.Id == "shiori");
        int paidShifts = 0;
        for (int day = 1; day <= 30; day++)
        {
            if (day > 1) world.MoveTo("apartment");
            var lease = world.Current!.Tenancy.Leases.Single(l => l.Tenant == "shiori");
            if (world.Current.Clock.Building != lease.Building)
                world.ChangeLease("housing_enter", "", 0, 0, lease.Building);
            if (world.CanRenew(lease)) world.ChangeLease("housing_renew", lease.Tenant, lease.Suite);
            if (day % 5 == 0) world.ChangeLease("housing_relocate", "shiori", 204, 204, 1 - lease.Building);
            if (ShopRoster.Available(shiori, world.Current!, 540))
            {
                world.ScheduleStaff(["shiori"], ["shiori", "", ""]);
                Assert.True(Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").OnDuty);
                Assert.False(world.Neighborhood.CanMeetForRent(world.Current!, "shiori"));
                paidShifts++;
            }
            if (day == 15)
            {
                world = new Campaign(LivePack, ProfileRoot);
                Assert.Equal(1, world.Resume(owner.Id).Clock.Building);
            }
            var next = world.NextDay();
            var cash = ShopStatement.Read(next, true)!;
            Assert.Equal(42, cash.Venues);
            Assert.Equal(15, cash.Rent);
            Assert.Equal(0, cash.Other);
            Assert.Equal(8, next.Tenancy.Yesterday.Length);
            Assert.Equal(day / 5 % 2, next.Tenancy.Yesterday.Single(r => r.Tenant == "shiori").Building);
        }
        Assert.True(paidShifts > 0);
        Assert.Equal(owner.Dp - 1480 + 30 * (15 + 42) - paidShifts * shiori.ShiftWage, world.Resume(owner.Id).Dp);
    }

    [Theory]
    [InlineData("data/neighbors/bakery.erc", "set_home(14)", "set_home(13)")]
    [InlineData("data/neighbors/bakery.erc", "local_01_bakery", "local_02_bakery")]
    [InlineData("data/neighbors/bakery.erc", "local_01_bakery", "local_unregistered")]
    [InlineData("data/venues/venue_cafe.erc", "set_cost(280)", "set_cost(-1)")]
    [InlineData("data/venues/venue_cafe.erc", "set_income(18)", "")]
    [InlineData("data/venues/venue_cafe.erc", "venue_cafe", "venue_fake")]
    public void CatalogRejectsBrokenDeclarations(string path, string old, string malformed)
    {
        var files = new Dictionary<string, string>(Files);
        Assert.Contains(old, files[path]);
        files[path] = files[path].Replace(old, malformed);
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
    }
}
