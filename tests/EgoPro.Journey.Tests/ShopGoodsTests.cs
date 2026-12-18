using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopGoodsTests : StarCityCase
{
    private const string Box = "astral_mecha";

    private Campaign Start()
    {
        var world = new Campaign(Pack, ProfileRoot, StreetTable.BuildPool(Cards));
        world.Create("店主", EraGender.Genderless, Box);
        world.AddTestFunds();
        return world;
    }

    [Fact]
    public void VisitorsPayForSealedPacksAndBoxesOnceAcrossShifts()
    {
        var world = Start();
        var id = Pack.Booster!.Id;
        world.BuySealedBooster(2);
        world.TradeGoods(Merchandise.Pack, id, "list", 2);
        world.TradeDeck(Box, RetailAction.Restock);
        var original = world.TradeDeck(Box, RetailAction.Standard);
        Assert.Equal(0, original.Inventory.Sealed);
        world.SetDisplayOpen(true);
        Assert.Single(world.Shoppers(), customer => customer.Goods?.Id == id);
        Assert.Empty(world.Resume(original.Id).Journal.Today);
        world.WaitUntilNextPeriod();
        Assert.Equal(original.Dp + 100, world.Current!.Dp);
        Assert.Throws<CampaignException>(() => world.TradeGoods(Merchandise.Pack, id, "sell"));
        world.NextDay();
        var next = world.Resume(original.Id);
        Assert.Equal(original.Dp + 100 + 380, next.Dp);
        Assert.Equal(1, Assert.Single(next.PackShelf).Quantity);
        Assert.Equal(0, next.Retail.For(Box).Quantity);
        Assert.Equal(80, next.Retail.Profit);
        Assert.Equal([Merchandise.Pack, Merchandise.Box],
            next.Journal.Yesterday.Where(e => e.Price > 0).Select(e => e.Kind));
        Assert.False(next.Journal.Open);
        var paid = world.TradeGoods(Merchandise.Pack, id, "sell");
        Assert.Equal(paid.Dp, world.Resume(original.Id).Dp);
    }

    [Fact]
    public void PersonalBoxCannotBeOpenedOnSaleAndReturnsSeparatelyFromWholesaleStock()
    {
        var world = Start();
        var bought = world.ConfirmBox(world.QuoteBox(Box, false));
        var pending = world.QuoteBox(Box, true);
        world.TradeDeck(Box, RetailAction.Consign);
        Assert.Throws<CampaignException>(() => world.ConfirmBox(pending));
        world.TradeDeck(Box, RetailAction.Unlist);
        Assert.Equal(1, Assert.Single(world.Resume(bought.Id).Boxes).Sealed);
        world.TradeDeck(Box, RetailAction.Restock);
        world.TradeDeck(Box, RetailAction.Consign);
        var sale = world.TradeDeck(Box, RetailAction.Sell);
        Assert.Empty(sale.Boxes);
        Assert.Equal(bought.Dp - 300 + 380, sale.Dp);
        Assert.Equal(0, sale.Retail.Profit);
        Assert.Equal(1, sale.Retail.For(Box).Quantity);
        Assert.Equal(Merchandise.Box, Assert.Single(world.Resume(bought.Id).Journal.Today).Kind);
    }

    [Fact]
    public void DelistedProductStillReturnsPersonalBoxesWithoutReopeningWholesale()
    {
        var world = Start();
        world.ConfirmBox(world.QuoteBox(Box, false));
        world.TradeDeck(Box, RetailAction.Restock);
        var offered = world.TradeDeck(Box, RetailAction.Consign);
        var retired = new Campaign(Pack with { Retail = [] }, ProfileRoot);
        retired.Resume(offered.Id);
        Assert.Throws<CampaignException>(() => retired.TradeDeck(Box, RetailAction.Sell));
        var returned = retired.TradeDeck(Box, RetailAction.Unlist);
        Assert.Equal(1, Assert.Single(returned.Boxes).Sealed);
        Assert.Equal(1, returned.Retail.For(Box).Quantity);
        retired.ConfirmBox(retired.QuoteBox(Box, true));
        Assert.Equal(44, retired.Resume(offered.Id).LooseCards().Values.Sum());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BuildingReservesAllThreeZonesAndSaleKeepsThePlayersOwnCopies(bool automatic)
    {
        var world = Start();
        var initial = world.Current!;
        var draft = new DeckDraft(StoryStock.Recipe(Pack.Decks.Single(d => d.Id == Box), initial), world.StoryCards);
        Assert.Null(draft.Edit("add", 90000313, "side"));
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, 90000313, 2));
        world.SaveStoryDeck(initial.Id, draft);
        world.ConfirmBox(world.QuoteBox(Box, false));
        world.ConfirmBox(world.QuoteBox(Box, true));
        var offer = Assert.Single(world.BuiltOffers());
        Assert.Equal(1, offer.Available);
        var listed = world.TradeGoods(Merchandise.Built, offer.Id, "list");
        Assert.Equal(1, listed.LooseCards().Values.Sum());
        Assert.Equal(0, world.SingleAvailability(90000313).Available);
        Assert.Throws<CampaignException>(() => world.TradeGoods(Merchandise.Built, offer.Id, "auto"));
        if (automatic)
        {
            world.SetDisplayOpen(true);
            world.WaitUntilNextPeriod();
            Assert.Equal(offer.Id, world.Shoppers().Single(c => c.Id == "shiori").Goods?.Id);
            world.WaitUntilNextPeriod();
        }
        else
        {
            using (File.Open(Path.Combine(ProfileRoot, $"{initial.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                Assert.ThrowsAny<IOException>(() => world.TradeGoods(Merchandise.Built, offer.Id, "sell"));
            Assert.Equal(listed.Dp, world.Resume(initial.Id).Dp);
            world.TradeGoods(Merchandise.Built, offer.Id, "sell");
        }
        var paid = world.Resume(initial.Id);
        Assert.Equal(listed.Dp + offer.Standard, paid.Dp);
        Assert.Equal(90000313, Assert.Single(paid.StoryDeck!.Side));
        Assert.Equal(1, paid.LooseCards().Values.Sum());
        var sale = Assert.Single(paid.Journal.Today, e => e.Price > 0);
        Assert.Equal(offer.Id, sale.Product);
        Assert.Equal(automatic ? "shiori" : "", sale.Buyer);
        Assert.Equal(45, Assert.Single(world.BuiltOffers()).Missing);
    }
}
