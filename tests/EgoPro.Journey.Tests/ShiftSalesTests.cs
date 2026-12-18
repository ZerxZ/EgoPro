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
}
