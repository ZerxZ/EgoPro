using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ResidentWalletTests : StarCityCase
{
    private Campaign Begin(int rent)
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, "astral_mecha");
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "shiori", 204, rent);
        return world;
    }

    [Fact]
    public void AddingAnItineraryOnlyFundsTheNewArrival()
    {
        var world = Begin(1200);
        var owner = world.Current!;
        var extended = Pack with
        {
            DistrictRoutes = [.. Pack.DistrictRoutes, new DistrictRoute("new_neighbour", null,
                ["away", "street", "shop"], ["away", "street", "shop"], WalletDp: 42)]
        };
        var bank = new ResidentWallet(extended);
        var spent = owner with { Wallets = owner.Wallets.SetItem("shiori", 0) };
        Assert.True(bank.Valid(spent));
        var opened = bank.Open(spent);
        Assert.Equal(42, opened.Wallets["new_neighbour"]);
        Assert.Equal(0, bank.Open(opened).Wallets["shiori"]);
    }

    [Fact]
    public void OvernightShortfallIsPersonalAndOnlyTodayGetsTheRecovery()
    {
        var world = Begin(2000);
        var original = world.Current!;
        var morning = world.NextDay();
        Assert.Equal(1200, Assert.Single(morning.Tenancy.Yesterday).Paid);
        Assert.Equal(800, morning.Tenancy.Arrears["shiori"]);
        Assert.Equal(60, morning.Wallets["shiori"]);
        Assert.Equal(original.Dp + 1200, morning.Dp);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 60));
        world.MoveTo("apartment");
        world.ChangeLease("housing_move", "shiori", 204, 207);
        world.ChangeLease("housing_rate", "shiori", 207, 0);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 800));
        using (File.Open(Path.Combine(ProfileRoot, $"{original.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.ChangeLease("housing_collect", "shiori", 0, 60));
        Assert.Equal(morning.Dp, world.Current!.Dp);
        world.ChangeLease("housing_collect", "shiori", 0, 60);
        var result = world.Resume(morning.Id);
        Assert.Equal(0, result.Wallets["shiori"]);
        Assert.Equal(740, result.Tenancy.Arrears["shiori"]);
        Assert.Equal(1260, result.Tenancy.Collected);
        Assert.Equal(original.Dp + 1260, result.Dp);
        Assert.Equal(1200, ShopStatement.Read(result, true)!.Rent);
        Assert.Equal(60, ShopStatement.Read(result, false)!.Rent);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 60));
        var tomorrow = world.NextDay();
        Assert.Equal(0, Assert.Single(tomorrow.Tenancy.Yesterday).Rent);
        Assert.Equal(60, ShopStatement.Read(tomorrow, true)!.Rent);
        Assert.Equal(740, tomorrow.Tenancy.Arrears["shiori"]);
        Assert.Equal(60, tomorrow.Wallets["shiori"]);
        world.MoveTo("apartment");
        world.ChangeLease("housing_end", "shiori", 207);
        world.ChangeLease("housing_invite", "hayate", 207);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_waive", "hayate", 0, 740));
        world.ChangeLease("housing_waive", "shiori", 0, 740);
        var waived = world.Resume(original.Id);
        Assert.Empty(waived.Tenancy.Arrears);
        Assert.Equal(result.Dp, waived.Dp);
        Assert.Equal(1260, waived.Tenancy.Collected);
    }

    [Fact]
    public void FormerTenantCanSettleInPersonAfterCheckoutAndCannotPayTwice()
    {
        var world = Begin(1240);
        var morning = world.NextDay();
        world.MoveTo("apartment");
        world.ChangeLease("housing_end", "shiori", 204);
        world.WaitUntilNextPeriod();
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 40));
        world.MoveTo("shop");
        world.ChangeLease("housing_collect", "shiori", 0, 40);
        var paid = world.Resume(morning.Id);
        Assert.Empty(paid.Tenancy.Arrears);
        Assert.Equal(20, paid.Wallets["shiori"]);
        Assert.Equal(40, ShopStatement.Read(paid, false)!.Rent);
        Assert.Equal(20, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 40));
        Assert.Throws<CampaignException>(() => world.ChangeLease("housing_invite", "shiori", 204));
    }

    [Fact]
    public void WagesArriveBeforeRentAndBadReceiptsAreRejected()
    {
        var world = Begin(1220);
        world.ScheduleStaff(["shiori"], ["shiori", "", ""]);
        var day = world.NextDay();
        Assert.Equal(1212, Assert.Single(day.Tenancy.Yesterday).Paid);
        Assert.Equal(8, day.Tenancy.Arrears["shiori"]);
        Assert.Equal(60, day.Wallets["shiori"]);
        var rent = new ApartmentRent(Pack);
        var book = day.Tenancy;
        Assert.False(rent.Valid(day with { Tenancy = book with { Arrears = book.Arrears.SetItem("shiori", 9) } }));
        Assert.False(rent.Valid(day with { Tenancy = book with { Yesterday = [book.Yesterday[0] with { Shortfall = -1 }] } }));
        Assert.False(rent.Valid(day with { Tenancy = book with { Arrears = book.Arrears.Clear(), Collected = 1220 } }));
        var wallet = new ResidentWallet(Pack);
        Assert.False(wallet.Valid(day with { Wallets = day.Wallets.SetItem("shiori", -1) }));
        Assert.False(wallet.Valid(day with { Wallets = day.Wallets.Add("unknown", long.MaxValue) }));
    }

    [Fact]
    public void ShoppingReservesRentAndOldArrearsAndNoRemoteCollection()
    {
        var world = Begin(1180);
        world.WaitUntilNextPeriod();
        Assert.Equal(20, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
        var morning = world.NextDay();
        Assert.Equal(80, morning.Wallets["shiori"]);
        world.MoveTo("apartment");
        world.WaitUntilNextPeriod();
        Assert.Equal(0, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
        var after = world.NextDay();
        Assert.Equal(1100, after.Tenancy.Arrears["shiori"]);
        world.MoveTo("apartment");
        world.ChangeLease("housing_rate", "shiori", 204, 0);
        world.WaitUntilNextPeriod();
        Assert.Equal(0, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
        var error = Assert.Throws<CampaignException>(() => world.ChangeLease("housing_collect", "shiori", 0, 60));
        Assert.Equal("error.not_here", error.Key);
        world.ChangeLease("housing_waive", "shiori", 0, 1100);
        Assert.Equal(60, world.Shoppers().Single(c => c.Id == "shiori").Remaining);
    }
}
