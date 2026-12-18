using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class BuiltDeckRetailTests : StarCityCase
{
    private const int SideCard = 90000313;

    private static Duelist Owner(int copies)
    {
        var starter = Pack.Decks.Single(d => d.Id == "astral_mecha");
        var recipe = new StoryDeck([.. starter.Main], [.. starter.Extra], [SideCard], [starter.Cover]);
        return new Duelist(Guid.NewGuid(), "店主", EraGender.Genderless, starter.Id,
            new Dictionary<string, string>(), 1, 600, [])
        {
            StoryDeck = recipe,
            Boxes = copies == 0 ? [] : [new PersonalBox(starter.Id, 0, copies, [.. starter.Main, .. starter.Extra])],
            // 第一张副卡由自用配方保留。
            SingleAccounts = [new SingleAccount(SideCard, copies + 1, 20L * (copies + 1), 0, 0)]
        };
    }

    [Fact]
    public void OnlySpareCopiesCanBeBoxedAndAnUnsoldWithdrawalReturnsAllThreeZones()
    {
        var shop = new BuiltDeckRetail(Pack);
        var first = Owner(0);
        Assert.Empty(shop.Offers(first with { StoryDeck = null }));
        var offer = Assert.Single(shop.Offers(first));
        Assert.Equal((true, 0, 45), (offer.Current, offer.Available, offer.Missing));
        Assert.Equal(1, offer.MissingByCode[SideCard]);
        Assert.Equal(2, offer.MissingByCode[90000305]);
        Assert.Equal("error.story_missing", Assert.Throws<CampaignException>(() =>
            shop.Trade(first, offer.Id, "list")).Key);

        var owner = Owner(2);
        Assert.Equal(2, Assert.Single(shop.Offers(owner)).Available);
        Assert.Throws<CampaignException>(() => shop.Trade(owner, offer.Id, "list", 0));
        Assert.Throws<CampaignException>(() => shop.Trade(owner, offer.Id, "list", 1000));
        var stocked = shop.Trade(owner, offer.Id, "list", 2);
        Assert.Equal(0, new SingleMarket(Pack).Availability(stocked, SideCard).Available);
        Assert.Equal(1, stocked.LooseCards()[SideCard]);
        Assert.Throws<CampaignException>(() => shop.Trade(stocked, offer.Id, "list"));
        Assert.True(shop.Valid(stocked));
        var returned = shop.Trade(stocked, offer.Id, "unlist");
        Assert.Empty(returned.BuiltDecks);
        Assert.Equal(owner.LooseCards(), returned.LooseCards());
        Assert.Equal(owner.Dp, returned.Dp);
    }

    [Fact]
    public void ReorderingAndNewCoverCannotResetTheDayAndSoldCopiesNeverReturn()
    {
        var shop = new BuiltDeckRetail(Pack);
        var owner = Owner(3);
        var original = Assert.Single(shop.Offers(owner));
        var stocked = shop.Trade(owner, original.Id, "list", 2);
        var paid = shop.Trade(stocked, original.Id, "sell");
        Assert.Equal(owner.Dp + original.Standard, paid.Dp);
        Assert.Equal(stocked.LooseCards(), paid.LooseCards());
        var changed = paid with { StoryDeck = original.Recipe with
        {
            Main = [.. original.Recipe.Main.Reverse()], Pickups = [90000301]
        } };
        var relisted = shop.Trade(changed, original.Id, "list");
        var sale = Assert.Single(shop.Offers(relisted));
        Assert.Equal((true, true, 2, original.Cover), (sale.Served, sale.Current, sale.Quantity, sale.Cover));
        Assert.Throws<CampaignException>(() => shop.Trade(relisted, original.Id, "auto"));
        Assert.Throws<CampaignException>(() => shop.Trade(relisted, original.Id, "sell"));

        var newRecipe = original.Recipe with { Main = [.. original.Recipe.Main, SideCard], Side = [] };
        var edited = relisted with { StoryDeck = newRecipe };
        var offers = shop.Offers(edited).ToArray();
        Assert.NotEqual(original.Id, offers.Single(o => o.Current).Id);
        Assert.Equal(original.Recipe, offers.Single(o => !o.Current).Recipe);
        Assert.Throws<CampaignException>(() => shop.Trade(edited, original.Id, "list"));
        var returned = shop.Trade(edited, original.Id, "unlist");
        Assert.Equal(3, returned.LooseCards()[SideCard]);
        var history = Assert.Single(returned.BuiltDecks);
        Assert.Equal((0, 1, (long)original.Standard), (history.Quantity, history.Sold, history.Revenue));
        Assert.True(shop.Valid(returned));
    }

    [Fact]
    public void ManualBudgetAndAutomaticWalletShareOneSaleAndCannotForgeInventory()
    {
        var shop = new BuiltDeckRetail(Pack);
        var owner = Owner(1);
        var first = Assert.Single(shop.Offers(owner));
        if (first.Budget > first.Standard) owner = owner with { Day = 2 };
        var listed = shop.Trade(owner, first.Id, "list");
        var marked = shop.Trade(listed, first.Id, "premium");
        Assert.Throws<CampaignException>(() => shop.Trade(marked, first.Id, "sell"));
        Assert.Throws<CampaignException>(() => shop.Trade(marked with { Dp = int.MaxValue }, first.Id, "auto"));
        var paid = shop.Trade(marked, first.Id, "auto");
        Assert.True(shop.Valid(paid));
        Assert.Equal(owner.Dp + first.Premium, paid.Dp);
        var line = Assert.Single(paid.BuiltDecks);
        Assert.False(shop.Valid(paid with { BuiltDecks = [line, line] }));
        Assert.False(shop.Valid(paid with { BuiltDecks = [line with { Id = "fake" }] }));
        Assert.False(shop.Valid(paid with { BuiltDecks = [line with { Revenue = line.Revenue + 1 }] }));
        Assert.False(shop.Valid(paid with { BuiltDecks = [line with { Quantity = 1, Price = line.Standard }] }));
        Assert.False(shop.Valid(paid with { SingleAccounts = [new SingleAccount(SideCard, 1, 20, 0, 0)] }));
    }

    [Fact]
    public void LoweringTheCatalogFloorDoesNotInvalidateExistingDecksOrReceipts()
    {
        var old = new BuiltDeckRetail(Pack with { Retail = [new RetailProduct(Pack.Decks[0].Id, 300, 700, 800)] });
        var owner = Owner(1);
        var offer = Assert.Single(old.Offers(owner));
        var stocked = old.Trade(owner, offer.Id, "list");
        var reopened = new BuiltDeckRetail(Pack);
        Assert.True(reopened.Valid(stocked));
        Assert.Equal(700, Assert.Single(reopened.Offers(stocked)).Standard);
        var paid = reopened.Trade(stocked, offer.Id, "sell");
        Assert.True(reopened.Valid(paid));
        Assert.Equal(700, Assert.Single(paid.BuiltDecks).Revenue);
    }

    [Fact]
    public void UnpricedAndExternalCardsCanBePreviewedButCannotBePackaged()
    {
        var owner = Owner(1);
        var unpriced = Pack with { SinglePrices = [.. Pack.SinglePrices.Where(p => p.Code != SideCard)] };
        var mixed = owner with { StoryDeck = owner.StoryDeck! with
        {
            Side = [123], External = [new StoryCardRule(123, 3, false, 0)]
        } };
        foreach (var (catalog, player) in new[] { (unpriced, owner), (Pack, mixed) })
        {
            var shop = new BuiltDeckRetail(catalog);
            var offer = Assert.Single(shop.Offers(player));
            Assert.Equal((0, 0), (offer.Available, offer.Standard));
            Assert.Throws<CampaignException>(() => shop.Trade(player, offer.Id, "list"));
        }
    }
}
