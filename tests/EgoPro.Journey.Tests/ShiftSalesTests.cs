using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShiftSalesTests : StarCityCase
{
    private const string Box = "astral_mecha";

    [Fact]
    public void HandoverPaysOnceAndFulfilsAStreetOrderWithoutChangingManualMode()
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Box);
        world.BuySealedBooster();
        world.TradeGoods(Merchandise.Pack, Pack.Booster!.Id, "list");
        world.TradeDeck(Box, RetailAction.Restock);
        var before = world.TradeDeck(Box, RetailAction.Standard);
        world.ConfigureShop(false, new ShopAutomation(Restock: true));
        world.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        Assert.Contains(world.Shoppers(), c => c is { Id: "hayate", Remote: true, Goods.Kind: Merchandise.Box });
        Assert.Equal(before.Dp, world.Resume(before.Id).Dp);
        Assert.Empty(world.Current!.Journal.Today);
        using (File.Open(Path.Combine(ProfileRoot, $"{before.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(world.WaitUntilNextPeriod);
        Assert.Equal(before.Dp, world.Current.Dp);
        Assert.Equal(ShiftStatus.Pending, Assert.Single(world.Current.Journal.Staff.Today).Status);
        Assert.Equal(before.Wallets["shiori"], world.Current.Wallets["shiori"]);
        Assert.Equal(before.Wallets["hayate"], world.Current.Wallets["hayate"]);
        world.WaitUntilNextPeriod();
        var after = world.Resume(before.Id);
        Assert.Equal(before.Dp + 480 - 380 - 12, after.Dp);
        Assert.Equal(before.Wallets["shiori"] + 12, after.Wallets["shiori"]);
        Assert.Equal(before.Wallets["hayate"] - 380, after.Wallets["hayate"]);
        Assert.Equal(before.Wallets.Values.Sum() + 12 - 480, after.Wallets.Values.Sum());
        Assert.Equal(1, Assert.Single(after.PackShelf).Quantity);
        Assert.Equal(1, after.Retail.For(Box).Quantity);
        Assert.False(after.Journal.Open);
        Assert.Equal(new StaffShift(540, "shiori", 12, ShiftStatus.Worked, 2, 480),
            Assert.Single(after.Journal.Staff.Today));
        Assert.Contains(after.Journal.Today, row => row is { Buyer: "hayate", Clerk: "shiori", Remote: true,
            Kind: Merchandise.Box, Cost: 300, Price: 380 });
        Assert.Equal(820, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
        Assert.DoesNotContain(world.Shoppers(), c => c.Remote);
        var tomorrow = world.NextDay();
        Assert.Equal(after.Dp, tomorrow.Dp);
        Assert.Equal<ShopEntry>(after.Journal.Today, tomorrow.Journal.Yesterday);
        Assert.Equal<StaffShift>(after.Journal.Staff.Today, tomorrow.Journal.Staff.Yesterday);
        Assert.Empty(tomorrow.Journal.Staff.Today);
        Assert.Equal("shiori", Assert.Single(tomorrow.Journal.Staff.Hired));
    }

    [Fact]
    public void GoingStraightToBedClosesAllScheduledShiftsEvenWhenThereIsNothingToSell()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var start = world.Create("店主", EraGender.Genderless, Box);
        world.ScheduleStaff(["shiori", "tushan_feiying", "tushan_qingzhi"], ["shiori", "tushan_feiying", "tushan_qingzhi"]);
        world.NextDay();
        var day = world.Resume(start.Id);
        Assert.Equal(start.Dp - 32, day.Dp);
        Assert.Equal(3, day.Journal.Staff.Yesterday.Length);
        Assert.All(day.Journal.Staff.Yesterday, s =>
        {
            Assert.Equal(ShiftStatus.Worked, s.Status);
            Assert.Equal(0, s.Revenue);
        });
        Assert.Equal(day.Dp, world.NextDay().Dp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InsufficientFundsPreserveTheOriginalSalesMode(bool auto)
    {
        var world = new Campaign(Pack with { StartingDp = 80 }, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Box);
        world.BuySealedBooster();
        world.TradeGoods(Merchandise.Pack, Pack.Booster!.Id, "list");
        if (auto) world.SetDisplayOpen(true);
        world.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        world.WaitUntilNextPeriod();
        var noon = world.Current!;
        Assert.Equal(auto ? 100 : 0, noon.Dp);
        Assert.Equal(ShiftStatus.Unfunded, Assert.Single(noon.Journal.Staff.Today).Status);
        Assert.Equal(Pack.DistrictRoutes.Single(r => r.Id == "shiori").WalletDp, noon.Wallets["shiori"]);
        Assert.All(noon.Journal.Today, row => Assert.True(!row.Remote && row.Clerk == ""));
    }

    [Fact]
    public void AShiftBlocksTheSameActivityUntilHandoverAndMeetingAtTheShop()
    {
        var game = StartDay();
        long revision = game.Revision;
        game.ScheduleStaff(revision, ["shiori"], ["shiori", "", ""]);
        Assert.Throws<CampaignException>(() => game.ScheduleStaff(revision, [], ["", "", ""]));
        Reject(game, "staff_busy", "visit", "shiori");
        Do(game, "district_wait");
        Reject(game, "not_here", "visit", "shiori");
        Do(game, "district_move", "shop");
        Do(game, "visit", "shiori");
        Assert.Equal(Page.Dialogue, game.Screen);
    }

    [Fact]
    public void PeriodActivityUsesPreActivityFundsAndExcludesCompanionFromShiftAndOrders()
    {
        // 1) 周六 14:00 余额不足未到岗的租户同行跑旧港时，不得用活动报酬追溯当班或扣薪，读档一致。
        var satDir = Path.Combine(ProfileRoot, "sat");
        Directory.CreateDirectory(satDir);
        var sat = new Campaign(Pack, satDir);
        var satPlayer = sat.Create("店主", EraGender.Genderless, Box);
        for (int d = 1; d < 6; d++) sat.NextDay();
        sat.MoveTo("apartment");
        sat.ChangeLease("housing_invite_free", "hayate", 202);
        sat.ScheduleStaff(["hayate"], ["", "hayate", ""]);
        sat.WaitUntilNextPeriod();
        sat.PayContract("principal", sat.Current!.Dp - 5);
        Assert.Contains(sat.Neighborhood!.Visitors, v => v is { Id: "hayate", Place: "apartment", OnDuty: false });
        using (File.Open(Path.Combine(satDir, $"{satPlayer.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => sat.Visit("hayate"));
        Assert.Equal(5, sat.Current!.Dp);
        Assert.Equal(840, sat.Current.Clock.Minute);

        sat.Visit("hayate");
        var satReloaded = sat.Resume(satPlayer.Id);
        var hayateShift = Assert.Single(satReloaded.Journal.Staff.Today);
        Assert.Equal((ShiftStatus.Unfunded, 0, 125, 1080),
            (hayateShift.Status, hayateShift.Paid, satReloaded.Dp, satReloaded.Clock.Minute));
        Assert.Equal(["hayate"], satReloaded.CompletedToday);

        // 2) 周一 09:00 余额不足留在家中的室友，不得借店内耗时委托报酬追溯当班或远程下单。
        var homeDir = Path.Combine(ProfileRoot, "home");
        Directory.CreateDirectory(homeDir);
        var home = new Campaign(Pack, homeDir);
        var homePlayer = home.Create("店主", EraGender.Genderless, Box);
        home.AtHome("home_walk", "entry");
        home.AtHome("home_walk", "lounge");
        home.AtHome("home_invite", "shiori|bedroom2");
        home.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        home.PayContract("principal", homePlayer.Dp - 5);
        home.AtHome("home_walk", "kitchen");
        home.AtHome("home_chat", "shiori");
        home.MoveTo("shop");
        var afterCommission = home.Visit("shop");
        var shioriUnfunded = Assert.Single(afterCommission.Journal.Staff.Today);
        Assert.Equal((ShiftStatus.Unfunded, 0, 205), (shioriUnfunded.Status, shioriUnfunded.Paid, afterCommission.Dp));
        Assert.DoesNotContain(afterCommission.Journal.Today, r => r.Clerk == "shiori");
        Assert.Equal(205, home.Resume(homePlayer.Id).Dp);

        // 3) 活动前工资刚好够 (12 DP) 时正常发薪代售；同行者本班既不远程下单也不在店内自动消费。
        var exactDir = Path.Combine(ProfileRoot, "exact");
        Directory.CreateDirectory(exactDir);
        var exact = new Campaign(Pack, exactDir);
        var exactPlayer = exact.Create("店主", EraGender.Genderless, Box);
        exact.TradeDeck(Box, RetailAction.Restock);
        exact.TradeDeck(Box, RetailAction.Standard);
        exact.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        exact.PayContract("principal", exact.Current!.Dp - 12);
        exact.MoveTo("street");
        var afterErrand = exact.Visit("hayate");
        var shioriWorked = Assert.Single(afterErrand.Journal.Staff.Today);
        Assert.Equal((ShiftStatus.Worked, 12, 120), (shioriWorked.Status, shioriWorked.Paid, afterErrand.Dp));
        Assert.DoesNotContain(afterErrand.Journal.Today, r => r.Buyer == "hayate");
        Assert.Equal(120, exact.Resume(exactPlayer.Id).Dp);

        // 4) 周六 09:00 林飒在店内时带去旧港，本班自动营业也不得再记林飒店内消费；耗时扣费活动先扣费再结班。
        var inStoreDir = Path.Combine(ProfileRoot, "instore");
        Directory.CreateDirectory(inStoreDir);
        var inStore = new Campaign(Pack, inStoreDir);
        inStore.Create("店主", EraGender.Genderless, Box);
        for (int d = 1; d < 6; d++) inStore.NextDay();
        inStore.BuySealedBooster();
        inStore.TradeGoods(Merchandise.Pack, Pack.Booster!.Id, "list");
        inStore.SetDisplayOpen(true);
        inStore.MoveTo("shop");
        var afterSatMorning = inStore.Visit("hayate");
        Assert.DoesNotContain(afterSatMorning.Journal.Today, r => r.Buyer == "hayate");

        var feePack = Pack with
        {
            Activities = [.. Pack.Activities, new Activity("fee_tour", "旧港观光", "", "shop", -50) { Place = "shop", UsesPeriod = true }]
        };
        var feeDir = Path.Combine(ProfileRoot, "fee");
        Directory.CreateDirectory(feeDir);
        var feeWorld = new Campaign(feePack, feeDir);
        var feePlayer = feeWorld.Create("店主", EraGender.Genderless, Box);
        feeWorld.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        feeWorld.PayContract("principal", feePlayer.Dp - 55);
        feeWorld.MoveTo("shop");
        var unfundedAfterFee = feeWorld.Visit("fee_tour");
        Assert.Equal((5, ShiftStatus.Unfunded), (unfundedAfterFee.Dp, Assert.Single(unfundedAfterFee.Journal.Staff.Today).Status));
        Assert.Equal(5, feeWorld.Resume(feePlayer.Id).Dp);
    }
}
