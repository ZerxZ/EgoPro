using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopAutomationTests : StarCityCase
{
    private const string Box = "astral_mecha";

    private Campaign Start(int packs = 1)
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Box);
        world.BuySealedBooster(packs);
        world.TradeGoods(Merchandise.Pack, Pack.Booster!.Id, "list", packs);
        return world;
    }

    [Fact]
    public void SaleAndRefillCommitTogetherAndShareOneDailyLimit()
    {
        var world = Start();
        world.TradeDeck(Box, RetailAction.Restock);
        var original = world.TradeDeck(Box, RetailAction.Standard);
        var policy = new ShopAutomation(Daily: true, Restock: true, Budget: 350);
        world.ConfigureShop(true, policy);
        world.Shoppers();
        Assert.Equal(policy, world.Resume(original.Id).Journal.Automation);
        using (File.Open(Path.Combine(ProfileRoot, $"{original.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(world.WaitUntilNextPeriod);
        Assert.Equal(original.Dp, world.Current!.Dp);
        Assert.Empty(world.Current.Journal.Today);
        world.WaitUntilNextPeriod();
        var noon = world.Resume(original.Id);
        Assert.Equal(original.Dp + 20, noon.Dp);
        Assert.Equal(1, Assert.Single(noon.PackShelf).Quantity);
        Assert.Contains(noon.Journal.Today, e => e is { Refill: RefillStatus.Done, Cost: 80, Price: 100 });
        world.NextDay();
        var next = world.Resume(original.Id);
        Assert.True(next.Journal.Open);
        Assert.Empty(next.Journal.Today);
        Assert.Equal(noon.Dp + 380, next.Dp);
        var settled = ShopStatement.Read(next, true)!;
        Assert.Equal((300L, -80L, 400L, 0L), (settled.Wholesale, settled.Cards, settled.Register, settled.Other));
        Assert.Equal(next.Dp, settled.Closing);
        Assert.Contains(next.Journal.Yesterday, e => e is { Minute: 1080, Outcome: ShopOutcome.Served });
        Assert.Contains(next.Journal.Yesterday, e => e is { Kind: Merchandise.Box, Refill: RefillStatus.Budget, Cost: 0 });
        Assert.Equal(0, next.Retail.For(Box).Quantity);
        world.WaitUntilNextPeriod();
        Assert.Equal(next.Dp + 20, world.Current!.Dp);
        world.SetDisplayOpen(false);
        Assert.False(world.NextDay().Journal.Open);
    }

    [Theory]
    [InlineData(true, RefillStatus.Canceled)]
    [InlineData(false, RefillStatus.Budget)]
    public void ManualSalesRespectWithdrawalAndCashFloor(bool withdraw, RefillStatus status)
    {
        var world = Start(2);
        var id = Pack.Booster!.Id;
        int original = world.Current!.Dp;
        world.ConfigureShop(false, new ShopAutomation(Restock: true, Reserve: original + 21));
        world.TradeGoods(Merchandise.Pack, id, "sell");
        if (withdraw) world.TradeGoods(Merchandise.Pack, id, "unlist");
        var next = world.NextDay();
        Assert.Equal(original + 100, next.Dp);
        Assert.Equal(status, Assert.Single(next.Journal.Yesterday).Refill);
        Assert.Equal(withdraw ? 0 : 1, next.PackShelf.Sum(p => p.Quantity));
        Assert.False(next.Journal.Open);
    }

    [Fact]
    public void UnsavedDraftProtectsSpareSinglesEvenWhenRestockingIsEnabled()
    {
        const int code = 90000313;
        var world = Start();
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, code, 2));
        world.ListSingle(42, code, DisplayTier.Low);
        world.ConfigureShop(false, new ShopAutomation(Restock: true, Single: true, Budget: 0));
        var sold = world.SellDisplayed(42);
        world.WaitUntilNextPeriod(protectDraft: true);
        var player = world.Resume(sold.Id);
        Assert.Equal(RefillStatus.Draft, Assert.Single(player.Journal.Today).Refill);
        Assert.Empty(player.Showcase.Slots);
        Assert.Equal(sold.Dp, player.Dp);
        Assert.Empty(world.NextDay().Showcase.Slots);
    }

    [Fact]
    public void ManualRefillIsNotRepeatedAndInvalidSettingsAreRejected()
    {
        var world = Start(2);
        var id = Pack.Booster!.Id;
        var valid = new ShopAutomation(Restock: true, Box: false);
        world.ConfigureShop(false, valid);
        Assert.Throws<CampaignException>(() => world.ConfigureShop(false, valid with { Daily = true }));
        Assert.Throws<CampaignException>(() => world.ConfigureShop(true, valid with { Budget = -1 }));
        Assert.Throws<CampaignException>(() => world.ConfigureShop(true, valid with { Pack = false }));
        world.TradeGoods(Merchandise.Pack, id, "sell");
        world.BuySealedBooster();
        var filled = world.TradeGoods(Merchandise.Pack, id, "list");
        world.WaitUntilNextPeriod();
        Assert.Equal(filled.Dp, world.Current!.Dp);
        Assert.Equal(RefillStatus.Filled, Assert.Single(world.Current.Journal.Today).Refill);
        Assert.Equal(2, Assert.Single(world.Current.PackShelf).Quantity);
    }
}
