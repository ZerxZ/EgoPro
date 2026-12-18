using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class WarehouseTests : StarCityCase
{
    private const string Box = "astral_mecha";
    private const int Card = 90000313;

    private Campaign Start()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Box);
        return world;
    }

    [Fact]
    public void PartialStacksCanStillReceiveGoodsAndOverflowRejectsTheWholeOrder()
    {
        var world = Start();
        var player = world.AddTestFunds();
        var product = Pack.Booster!;
        string key = "pack:" + product.Id;
        world.Store("warehouse_buy", key, 239, false);
        var view = world.WarehouseView();
        Assert.Equal(12, view.Used);
        Assert.Equal(1, view.Items.Single(i => i.Id == key).Limits["warehouse_buy"]);
        Assert.Equal("error.warehouse_full",
            Assert.Throws<CampaignException>(() => world.Store("warehouse_buy", key, 2, false)).Key);
        world.Store("warehouse_buy", key, 1, false);
        world.Store("warehouse_deliver", key, 3, false);
        world.Store("warehouse_expand", "", 1, false);
        world.Store("warehouse_recall", key, 2, false);
        world.Store("warehouse_take", key, 22, false);
        world.Store("warehouse_deposit", key, 1, false);
        var saved = world.Resume(player.Id);
        Assert.Equal((3, 221, 21, 1), (saved.Warehouse.Rows, saved.Warehouse.PackCount(product.Id),
            saved.Inventory.Sealed, Assert.Single(saved.PackShelf).Quantity));
        var statement = ShopStatement.Read(saved, false)!;
        Assert.Equal(243L * product.Price, statement.Wholesale);
        Assert.Equal(WarehouseStock.ExpandCost, statement.Improvements);
        Assert.Equal(player.Dp - 243 * product.Price - WarehouseStock.ExpandCost, saved.Dp);
        world.MoveTo("street");
        Assert.Equal("error.not_here",
            Assert.Throws<CampaignException>(() => world.Store("warehouse_take", key, 1, false)).Key);
    }

    [Fact]
    public void WholesaleBoxesCannotBecomePersonalThroughWithdrawalOrRelisting()
    {
        var world = Start();
        var buyer = world.ConfirmBox(world.QuoteBox(Box, false));
        string key = "box:" + Box;
        world.Store("warehouse_buy", key, 5, false);
        world.Store("warehouse_deposit", key, 1, false);
        Assert.Equal(2, world.WarehouseView().Used);
        world.Store("warehouse_list", key, 3, false);
        Assert.Equal(1, world.Current!.Retail.For(Box).Consigned);
        world.Store("warehouse_recall", key, 2, false);
        var stored = world.Resume(buyer.Id);
        Assert.Equal((5, 1), (stored.Warehouse.Box(Box)!.Count, stored.Warehouse.Box(Box)!.Personal));
        Assert.Throws<CampaignException>(() => world.Store("warehouse_take", key, 2, false));
        world.Store("warehouse_take", key, 1, false);
        Assert.Equal(1, Assert.Single(world.Current!.Boxes).Sealed);
        Assert.Throws<CampaignException>(() => world.Store("warehouse_take", key, 1, false));
        Assert.Equal(buyer.Dp - Pack.Retail.Single(p => p.DeckId == Box).Cost * 5, world.Current.Dp);
    }

    [Fact]
    public void StoredSinglesAreUnavailableToDecksAndDraftProtectionRejectsDeposits()
    {
        var world = Start();
        string key = $"single:{Card}";
        world.Store("warehouse_buy", key, 31, false);
        Assert.Equal(0, world.SingleAvailability(Card).Available);
        Assert.Equal(2, world.WarehouseView().Used);
        world.Store("warehouse_take", key, 2, false);
        Assert.Equal("error.warehouse_draft",
            Assert.Throws<CampaignException>(() => world.Store("warehouse_deposit", key, 1, true)).Key);
        world.Store("warehouse_deposit", key, 1, false);
        world.Store("warehouse_list", key, 3, false);
        world.Store("warehouse_recall", key, 2, false);
        var saved = world.Resume(world.Current!.Id);
        Assert.Equal((1, 29, 1), (world.SingleAvailability(Card).Available, saved.Warehouse.SingleCount(Card),
            saved.Showcase.Slots.Length));
    }

    [Fact]
    public void SingleShortagePurchasesOnlyWithinRemainingBudgetAndRecordsOneExpense()
    {
        var world = Start();
        int cost = Pack.SinglePrices.Single(p => p.Code == Card).Buy;
        var owner = world.Current!;
        world.Store("warehouse_deliver", $"single:{Card}", 1, false);
        world.ConfigureShop(false, new ShopAutomation(Restock: true, Single: true, Budget: cost));
        var sold = world.SellDisplayed(1);
        world.WaitUntilNextPeriod();
        var next = world.Resume(owner.Id);
        Assert.Equal(sold.Dp - cost, next.Dp);
        var row = Assert.Single(next.Journal.Today);
        Assert.Equal((RefillStatus.Done, cost), (row.Refill, row.Cost));
        Assert.Equal(Card, Assert.Single(next.Showcase.Slots).Code);
        var statement = ShopStatement.Read(next, false)!;
        Assert.Equal(((long)cost, 0L, 0L), (statement.Wholesale, statement.Cards, statement.Other));
    }

    [Fact]
    public void StockFirstRefillCostsNothingAndPreservesWithdrawalAndDraft()
    {
        var world = Start();
        var product = Pack.Booster!;
        string pack = "pack:" + product.Id;
        foreach (var key in new[] { pack, "box:" + Box, $"single:{Card}" })
        {
            world.Store("warehouse_buy", key, 3, false);
            world.Store("warehouse_list", key, 2, false);
        }
        world.ConfigureShop(false, new ShopAutomation(Restock: true, Single: true, Budget: 0));
        world.TradeGoods(Merchandise.Pack, product.Id, "sell");
        world.TradeDeck(Box, RetailAction.Sell);
        var sold = world.SellDisplayed(1);
        world.Store("warehouse_recall", pack, 1, false);
        world.WaitUntilNextPeriod(protectDraft: true);
        var player = world.Resume(sold.Id);
        Assert.Equal(sold.Dp, player.Dp);
        Assert.Equal(2, player.Warehouse.PackCount(product.Id));
        Assert.Empty(player.Warehouse.Boxes);
        Assert.Empty(player.Warehouse.Singles);
        Assert.Equal(2, player.Showcase.Slots.Length);
        Assert.Equal(2, player.Retail.For(Box).Quantity);
        Assert.Contains(player.Journal.Today, e => e is { Kind: Merchandise.Pack, Refill: RefillStatus.Canceled });
        Assert.Equal(2, player.Journal.Today.Count(e => e is { Refill: RefillStatus.FromWarehouse, Cost: 0 }));
    }
}
