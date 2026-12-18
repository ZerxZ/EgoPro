using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class NeighborhoodMonthTests : StarCityCase
{
    private static readonly string[] StaffIds = ["tushan_qingzhi", "tushan_feiying"];

    [Fact]
    public void FullMonthCampaignReconcilesRentShiftsWagesAndResidentWallets()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var owner = world.Create("店主", EraGender.Female, LivePack.Decks[0].Id);
        string packId = LivePack.Booster!.Id;
        string boxId = LivePack.Retail[0].DeckId;
        var routes = LivePack.DistrictRoutes.ToDictionary(r => r.Id, StringComparer.Ordinal);

        long cumulativeRent = 0;
        int shiftsWorked = 0;
        long totalWages = 0;
        int shopSales = 0;
        bool feiyingExpired = false;
        bool arrearsCollected = false;

        for (int day = 1; day <= 30; day++)
        {
            var morning = world.Current!;
            Assert.Equal(day, morning.Day);
            long recoveredToday = 0;

            if (day == 1)
            {
                world.BuySealedBooster();
                world.TradeGoods(Merchandise.Pack, packId, "list");
                world.TradeDeck(boxId, RetailAction.Restock);
                world.TradeDeck(boxId, RetailAction.Standard);
                world.ConfigureShop(true, new ShopAutomation(
                    Daily: true, Restock: true, Pack: true, Box: true, Budget: 500, Reserve: 0));

                world.MoveTo("apartment");
                world.ChangeLease("housing_expand", "", 0, 3);
                world.ChangeLease("housing_renovate", "wood", 301);
                world.ChangeLease("housing_invite", "tushan_qingzhi", 202);
                world.ChangeLease("housing_invite", "tushan_feiying", 301);
                world.ChangeLease("housing_invite_free", "shiori", 204);
            }
            else if (day == 5)
            {
                // 预约涨租在续租前不得生效。
                world.MoveTo("apartment");
                world.ChangeLease("housing_rate", "tushan_qingzhi", 202, 20);
                var scheduled = world.Current!.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi");
                Assert.Equal((15, (int?)20), (scheduled.Rent, scheduled.NextRent));
            }
            else if (day == 6)
            {
                Assert.Equal(15, morning.Tenancy.Yesterday.Single(r => r.Tenant == "tushan_qingzhi").Rent);
                world.MoveTo("apartment");
                world.ChangeLease("housing_renew", "tushan_qingzhi", 202);
                world.ChangeLease("housing_renew", "tushan_feiying", 301);
                var renewed = world.Current!.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi");
                Assert.Equal((20, (int?)null, 15), (renewed.Rent, renewed.NextRent, renewed.EndDay));
            }
            else if (day == 10)
            {
                // 跨楼层换房保留已生效的租金与到期日。
                world.MoveTo("apartment");
                world.ChangeLease("housing_move", "tushan_qingzhi", 202, 302);
                var moved = world.Current!.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi");
                Assert.Equal((302, 20, 15), (moved.Suite, moved.Rent, moved.EndDay));
            }
            else if (day == 13)
            {
                // 只续清芷，让绯樱在第 14 晚自然到期腾房。
                world.MoveTo("apartment");
                world.ChangeLease("housing_renew", "tushan_qingzhi", 302);
            }
            else if (day == 15)
            {
                Assert.Contains(morning.Tenancy.Yesterday, r => r.Tenant == "tushan_feiying" && r.Expired);
                Assert.DoesNotContain(morning.Tenancy.Leases, l => l.Tenant == "tushan_feiying");
                feiyingExpired = true;

                // 重签高租触发可控欠租，次晨当面补交后再调回常规租金。
                int customRent = (int)Math.Min(ApartmentUnit.MaxRent, morning.Wallets["tushan_feiying"] + 20);
                world.MoveTo("apartment");
                world.ChangeLease("housing_invite", "tushan_feiying", 301, customRent);
            }
            else if (day == 16)
            {
                Assert.Equal(20, morning.Tenancy.Arrears["tushan_feiying"]);
                world.MoveTo("apartment");
                Assert.True(world.Neighborhood!.CanMeetForRent(world.Current!, "tushan_feiying"));
                long payable = RentAccounts.Payable(world.Current!, "tushan_feiying");
                Assert.Equal(20, payable);
                world.ChangeLease("housing_collect", "tushan_feiying", 0, payable);
                recoveredToday = payable;
                arrearsCollected = true;
                world.ChangeLease("housing_rate", "tushan_feiying", 301, 25);
            }
            else if (day > 16)
            {
                foreach (var lease in world.Current!.Tenancy.Leases)
                {
                    if (!world.CanRenew(lease)) continue;
                    if (world.Current!.Clock.Place != "apartment") world.MoveTo("apartment");
                    world.ChangeLease("housing_renew", lease.Tenant, lease.Suite);
                }
            }

            // 按当天公开空闲动态排班，避免假设白栞、林飒的固定去向。
            string[] candidates = day == 15
                ? ["tushan_qingzhi"]
                : day % 2 == 0 ? [StaffIds[0], StaffIds[1]] : [StaffIds[1], StaffIds[0]];
            string[] slots = BuildShiftSlots(world.Current!, routes, candidates);
            world.ScheduleStaff(StaffIds, slots);

            if (day % 3 == 0)
            {
                AssertPeriodInvariants(world);
                world.WaitUntilNextPeriod();
                if (day == 18)
                {
                    // 月中时段切换后重建会话读档，确认时钟与当班状态一致。
                    world = new Campaign(LivePack, ProfileRoot);
                    var midDay = world.Resume(owner.Id);
                    Assert.Equal((18, 840), (midDay.Day, midDay.Clock.Minute));
                }
                AssertPeriodInvariants(world);
                world.WaitUntilNextPeriod();
                AssertPeriodInvariants(world);
            }

            var next = world.NextDay();
            Assert.Equal(day + 1, next.Day);
            Assert.Equal(new DistrictClock(), next.Clock);

            var statement = ShopStatement.Read(next, yesterday: true)!;
            Assert.Equal(morning.Dp, statement.Opening);
            Assert.Equal(next.Dp, statement.Closing);
            Assert.Equal(0, statement.Other);

            long overnightRent = next.Tenancy.Yesterday.Sum(r => (long)r.Paid);
            cumulativeRent += overnightRent + recoveredToday;
            Assert.Equal(cumulativeRent, next.Tenancy.Collected);
            Assert.Equal(overnightRent + recoveredToday, statement.Rent);

            foreach (var shift in next.Journal.Staff.Yesterday)
            {
                Assert.NotEqual(ShiftStatus.Pending, shift.Status);
                var clerkSales = next.Journal.Yesterday
                    .Where(e => e.Minute == shift.Minute && e.Clerk == shift.Worker && e.Outcome == ShopOutcome.Auto)
                    .ToArray();
                Assert.Equal(clerkSales.Length, shift.Sold);
                Assert.Equal(clerkSales.Sum(e => (long)e.Price), shift.Revenue);
                if (shift.Status == ShiftStatus.Worked)
                {
                    shiftsWorked++;
                    totalWages += shift.Paid;
                }
            }
            Assert.DoesNotContain(next.Journal.Yesterday, e => e.Clerk.Length > 0 && e.Buyer == e.Clerk);
            shopSales += next.Journal.Yesterday.Count(e => e.Outcome == ShopOutcome.Auto);

            bool weekend = (day - 1) % 7 >= 5;
            foreach (var route in LivePack.DistrictRoutes)
            {
                long startCash = morning.Wallets[route.Id];
                long wage = next.Journal.Staff.Yesterday.Where(s => s.Worker == route.Id).Sum(s => (long)s.Paid);
                long bought = next.Journal.Yesterday.Where(e => e.Buyer == route.Id).Sum(e => (long)e.Price);
                long rentPaid = next.Tenancy.Yesterday.Where(r => r.Tenant == route.Id).Sum(r => (long)r.Paid);
                long recovered = route.Id == "tushan_feiying" ? recoveredToday : 0;
                long income = weekend ? route.WeekendIncome ?? route.DailyIncome : route.DailyIncome;
                long expected = Math.Max(0, startCash + wage - bought - recovered - rentPaid + income - route.LivingCost);
                Assert.Equal(expected, next.Wallets[route.Id]);
            }
        }

        var end = world.Current!;
        Assert.Equal(31, end.Day);
        Assert.True(feiyingExpired && arrearsCollected);
        Assert.Empty(end.Tenancy.Arrears);
        Assert.True(shiftsWorked >= 50 && totalWages >= 500);
        Assert.True(shopSales > 0);
        Assert.True(end.Tenancy.Collected > 0);

        var qingzhiLease = end.Tenancy.Leases.Single(l => l.Tenant == "tushan_qingzhi");
        var feiyingLease = end.Tenancy.Leases.Single(l => l.Tenant == "tushan_feiying");
        var shioriLease = end.Tenancy.Leases.Single(l => l.Tenant == "shiori");
        Assert.Equal((302, 20, 36), (qingzhiLease.Suite, qingzhiLease.Rent, qingzhiLease.EndDay));
        Assert.Equal((301, 25, 36), (feiyingLease.Suite, feiyingLease.Rent, feiyingLease.EndDay));
        Assert.True(shioriLease.IsFree);
        Assert.Equal((204, 0), (shioriLease.Suite, shioriLease.EndDay));

        // 整月结束后新建会话恢复，所有跨系统账目与租约保持一致。
        var reloaded = new Campaign(LivePack, ProfileRoot).Resume(owner.Id);
        Assert.Equal((end.Day, end.Dp, end.Tenancy.Collected), (reloaded.Day, reloaded.Dp, reloaded.Tenancy.Collected));
        Assert.Equal<ApartmentLease>(end.Tenancy.Leases, reloaded.Tenancy.Leases);
        Assert.Equal(end.Wallets.Count, reloaded.Wallets.Count);
        foreach (var (residentId, cash) in end.Wallets)
            Assert.Equal(cash, reloaded.Wallets[residentId]);
        Assert.Equal<string>(StaffIds, reloaded.Journal.Staff.Hired);
    }

    [Fact]
    public void SwitchingAndResumingMultipleIsolatedSavesPreservesIndependentState()
    {
        var routes = LivePack.DistrictRoutes.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var world = new Campaign(LivePack, ProfileRoot);

        // 存档 A：10,000 DP 开局，自定义招牌、偿还部分欠费、常规租约 + 自动售包 + 店员排班。
        var saveA = world.Create("海风", EraGender.Female, LivePack.Decks[0].Id,
            new Registration("海风公寓", "潮汐卡店", 10_000));
        world.PayContract("fees", 500);
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "tushan_qingzhi", 202);
        world.BuySealedBooster();
        world.TradeGoods(Merchandise.Pack, LivePack.Booster!.Id, "list");
        world.ConfigureShop(true, new ShopAutomation(
            Daily: true, Restock: true, Pack: true, Box: false, Budget: 500, Reserve: 0));

        // 存档 B：100,000 DP 开局，扩建三楼并免租，无店员、不自动营业。
        var saveB = world.Create("晨星", EraGender.Male, LivePack.Decks[1].Id,
            new Registration("晨星公寓", "微光卡店", 100_000));
        world.MoveTo("apartment");
        world.ChangeLease("housing_expand", "", 0, 3);
        world.ChangeLease("housing_invite_free", "tushan_qingzhi", 301);

        // 存档 C：用正式开局偿还本金至 5 DP，核对租金不能预支给当班工资，次日收租后方可出勤。
        var saveC = world.Create("孤舟", EraGender.Genderless, LivePack.Decks[2].Id);
        world.PayContract("principal", 9_995);
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "tushan_qingzhi", 202);
        world.ScheduleStaff(["tushan_qingzhi"], BuildShiftSlots(world.Current!, routes, ["tushan_qingzhi"]));
        var cDay2 = world.NextDay();
        Assert.Equal(20, cDay2.Dp);
        Assert.Equal(ShiftStatus.Unfunded, Assert.Single(cDay2.Journal.Staff.Yesterday).Status);
        Assert.Equal(0, ShopStatement.Read(cDay2, yesterday: true)!.Other);

        world.ScheduleStaff(["tushan_qingzhi"], BuildShiftSlots(world.Current!, routes, ["tushan_qingzhi"]));
        var cDay3 = world.NextDay();
        Assert.Equal(25, cDay3.Dp);
        Assert.Equal(30, cDay3.Tenancy.Collected);
        Assert.Equal(ShiftStatus.Worked, Assert.Single(cDay3.Journal.Staff.Yesterday).Status);
        Assert.Equal(0, ShopStatement.Read(cDay3, yesterday: true)!.Other);

        // 切回存档 A 推进 5 天。
        world.Resume(saveA.Id);
        Assert.Equal(1, world.Current!.Day);
        for (int i = 0; i < 5; i++)
        {
            world.ScheduleStaff(["tushan_qingzhi"], BuildShiftSlots(world.Current!, routes, ["tushan_qingzhi"]));
            var after = world.NextDay();
            Assert.Equal(0, ShopStatement.Read(after, yesterday: true)!.Other);
        }
        Assert.Equal(6, world.Current!.Day);

        // 切回存档 B，确认未受存档 A 推进影响，再独立推进 7 天并在第 4 天还欠费。
        var bStart = world.Resume(saveB.Id);
        Assert.Equal((1, 98_800), (bStart.Day, bStart.Dp));
        for (int i = 0; i < 7; i++)
        {
            if (world.Current!.Day == 4) world.PayContract("fees", 1_000);
            var after = world.NextDay();
            Assert.Equal(0, ShopStatement.Read(after, yesterday: true)!.Other);
        }
        var bDay8 = world.Current!;
        Assert.Equal((8, 97_800, 0L), (bDay8.Day, bDay8.Dp, bDay8.Tenancy.Collected));

        // 并发旧会话持有存档 A 第 6 天快照；主会话续租并推进至第 11 天后，旧会话写入必须被拒。
        var stale = new Campaign(LivePack, ProfileRoot);
        stale.Resume(saveA.Id);

        world.Resume(saveA.Id);
        world.MoveTo("apartment");
        world.ChangeLease("housing_renew", "tushan_qingzhi", 202);
        for (int i = 0; i < 5; i++)
        {
            world.ScheduleStaff(["tushan_qingzhi"], BuildShiftSlots(world.Current!, routes, ["tushan_qingzhi"]));
            var after = world.NextDay();
            Assert.Equal(0, ShopStatement.Read(after, yesterday: true)!.Other);
        }
        var aDay11 = world.Current!;
        Assert.Equal((11, 150L), (aDay11.Day, aDay11.Tenancy.Collected));

        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => stale.NextDay()).Key);
        Assert.Equal(aDay11.Dp, stale.Resume(saveA.Id).Dp);

        // 列表浏览不切换当前档，新建会话按逆序恢复三份存档各自完整独立。
        Assert.Equal(3, world.List().Length);
        Assert.Equal(saveA.Id, world.Current!.Id);

        var fresh = new Campaign(LivePack, ProfileRoot);
        var restoredB = fresh.Resume(saveB.Id);
        Assert.Equal((8, 97_800, 0L, 1),
            (restoredB.Day, restoredB.Dp, restoredB.Tenancy.Collected, restoredB.Tenancy.ExpandedFloors));
        Assert.Equal(new Estate("晨星公寓", "微光卡店", 2_000, 199_997_000), restoredB.Estate);
        Assert.True(Assert.Single(restoredB.Tenancy.Leases).IsFree);
        Assert.Empty(restoredB.Journal.Staff.Hired);

        var restoredC = fresh.Resume(saveC.Id);
        Assert.Equal((3, 25, 30L), (restoredC.Day, restoredC.Dp, restoredC.Tenancy.Collected));
        Assert.Equal(199_997_000 - 9_995, restoredC.Estate!.Principal);

        var restoredA = fresh.Resume(saveA.Id);
        Assert.Equal((11, aDay11.Dp, 150L), (restoredA.Day, restoredA.Dp, restoredA.Tenancy.Collected));
        Assert.Equal(new Estate("海风公寓", "潮汐卡店", 2_500, 199_997_000), restoredA.Estate);
        Assert.Equal("tushan_qingzhi", Assert.Single(restoredA.Journal.Staff.Hired));
        Assert.Equal(15, Assert.Single(restoredA.Tenancy.Leases).EndDay);
        Assert.Equal(0, ShopStatement.Read(restoredA, yesterday: true)!.Other);
    }

    private static string[] BuildShiftSlots(Duelist player, IReadOnlyDictionary<string, DistrictRoute> routes,
        IReadOnlyList<string> candidates)
    {
        var periods = DistrictClock.Periods;
        var slots = new string[periods.Length];
        Array.Fill(slots, "");
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < periods.Length; i++)
        {
            int minute = periods[i];
            foreach (string worker in candidates)
            {
                if (assigned.Contains(worker) || !ShopRoster.Available(routes[worker], player, minute)) continue;
                slots[i] = worker;
                assigned.Add(worker);
                break;
            }
        }
        return slots;
    }

    private static void AssertPeriodInvariants(Campaign world)
    {
        var view = world.Neighborhood!;
        Assert.Equal(view.Visitors.Length, view.Visitors.Select(v => v.Id).Distinct(StringComparer.Ordinal).Count());
        string clerk = ShopRoster.Attending(world.Current!);
        if (clerk.Length == 0) return;
        var onDuty = Assert.Single(view.Visitors, v => v.Id == clerk);
        Assert.True(onDuty.OnDuty);
        Assert.Equal("shop", onDuty.Place);
        Assert.DoesNotContain(world.Shoppers(), customer => customer.Id == clerk);
    }
}
