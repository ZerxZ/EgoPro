using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopRestockTests : StarCityCase
{
    private readonly BoosterCatalog _catalog = new(Pack);
    private readonly DeckRetail _retail = new(Pack.Retail);
    private readonly SingleMarket _singles = new(Pack);
    private readonly ShopGoods _goods;
    private readonly CardShowcase _display;
    private readonly ShopRestock _restock;

    public ShopRestockTests()
    {
        _goods = new ShopGoods(Pack, _catalog, _retail);
        _display = new CardShowcase(_singles);
        _restock = new ShopRestock(Pack, _catalog, _retail, _goods, _singles, _display);
    }

    private static Duelist Owner() => new(Guid.NewGuid(), "店主", EraGender.Genderless, "astral_mecha",
        new Dictionary<string, string>(), 1, 2000, []);

    private static ShopRestock Changed(StoryPack pack)
    {
        var catalog = new BoosterCatalog(pack);
        var retail = new DeckRetail(pack.Retail);
        var singles = new SingleMarket(pack);
        return new ShopRestock(pack, catalog, retail, new ShopGoods(pack, catalog, retail), singles, new CardShowcase(singles));
    }

    [Fact]
    public void PackReplacementUsesFrozenCostAndNeverConsumesThePersonalPack()
    {
        var pack = Pack.Booster!;
        var stocked = _catalog.BuySealed(Owner() with { Day = 2 }, pack.Id, 2);
        var listed = _goods.Packs.Trade(stocked, pack.Id, "list");
        var sold = _goods.Trade(_goods.Packs.Trade(listed, pack.Id, "premium"), Merchandise.Pack, pack.Id, "sell", 1);
        var sale = Assert.Single(sold.Journal.Today);
        var changed = Changed(Pack with { Booster = pack with { Price = 300 } });

        var denied = changed.Replace(sold, sale, pack.Price - 1, false);
        Assert.Equal((RefillStatus.Budget, 0), (denied.Status, denied.Cost));
        Assert.Same(sold, denied.Player);
        Assert.Equal(RefillStatus.Budget, changed.Replace(sold with { Dp = 0 }, sale, 500, false).Status);
        var replaced = changed.Replace(sold, sale, pack.Price, true);
        var line = Assert.Single(replaced.Player.PackShelf);
        Assert.Equal((RefillStatus.Done, pack.Price, sold.Dp - pack.Price),
            (replaced.Status, replaced.Cost, replaced.Player.Dp));
        Assert.Equal((1, 1, sale.Price, 1), (replaced.Player.Inventory.Sealed, line.Quantity, line.Price, line.Sold));
        Assert.Same(sold.Journal, replaced.Player.Journal);
        Assert.Equal(RefillStatus.Filled, changed.Replace(replaced.Player, sale, 500, false).Status);
        Assert.Equal(RefillStatus.Unavailable, Changed(Pack with { Booster = null }).Replace(sold, sale, 500, false).Status);
        var full = sold with { Inventory = sold.Inventory with { Sealed = int.MaxValue } };
        var overflow = changed.Replace(full, sale, 500, false);
        Assert.Equal(RefillStatus.Unavailable, overflow.Status);
        Assert.Same(full, overflow.Player);
    }

    [Fact]
    public void BoxRestockUsesWholesaleMoneyAndPreservesCurrentPriceAndPersonalStock()
    {
        var product = Pack.Retail.First(p => DeckRetail.Budget(p, 1) == p.Premium);
        var deck = Pack.ShopDecks.Single(d => d.Id == product.DeckId);
        var owner = Owner() with { Boxes = [new PersonalBox(deck.Id, 2, 0, [.. deck.Main, .. deck.Extra])] };
        var listed = _retail.Trade(_retail.Trade(owner, deck.Id, RetailAction.Consign), deck.Id, RetailAction.Premium);
        var sold = _goods.Trade(listed, Merchandise.Box, deck.Id, "sell", 1);
        var receipt = Assert.Single(sold.Journal.Today);
        var replacement = _restock.Replace(sold, receipt, product.Cost, false);
        Assert.Equal((RefillStatus.Done, product.Cost, sold.Dp - product.Cost),
            (replacement.Status, replacement.Cost, replacement.Player.Dp));
        Assert.Equal(1, Assert.Single(replacement.Player.Boxes).Sealed);
        var line = replacement.Player.Retail.For(deck.Id);
        Assert.Equal((1, 0, product.Premium), (line.Quantity, line.Consigned, line.Price));
        Assert.True(DeckRetail.Valid(replacement.Player.Retail, owner.Day));

        var pair = _retail.Trade(listed, deck.Id, RetailAction.Restock);
        var after = _goods.Trade(pair, Merchandise.Box, deck.Id, "sell", 1);
        var repriced = _retail.Trade(after, deck.Id, RetailAction.Standard);
        var refill = _restock.Replace(repriced, Assert.Single(after.Journal.Today), product.Cost, false);
        Assert.Equal(2, refill.Player.Retail.For(deck.Id).Quantity);
        Assert.Equal(product.Standard, refill.Player.Retail.For(deck.Id).Price);
        Assert.Equal(RefillStatus.Unavailable, Changed(Pack with { Retail = [] }).Replace(sold, receipt, 500, false).Status);
    }

    [Fact]
    public void SingleUsesASpareCopyAtTheOldSlotOrTheFirstHoleWithoutMovingAnotherListing()
    {
        const int code = 90000313;
        var owner = Owner() with { SingleAccounts = [new(code, 2, 40, 0, 0), new(90000314, 1, 20, 0, 0)] };
        var sold = _display.Sell(_display.List(owner, 42, code, DisplayTier.Low), 42);
        var receipt = Assert.Single(sold.Journal.Today);
        Assert.Equal(RefillStatus.Draft, _restock.Replace(sold, receipt, 0, true).Status);
        var restored = _restock.Replace(sold, receipt, 0, false);
        Assert.Equal((RefillStatus.Done, 0, sold.Dp), (restored.Status, restored.Cost, restored.Player.Dp));
        Assert.Equal(42, Assert.Single(restored.Player.Showcase.Slots).Slot);
        Assert.Equal(0, _singles.Availability(restored.Player, code).Available);

        var blocked = _display.List(sold, 42, 90000314, DisplayTier.Market);
        var moved = _restock.Replace(blocked, receipt, 0, false);
        var card = moved.Player.Showcase.Slots.Single(c => c.Code == code);
        Assert.Equal((1, DisplayTier.Low), (card.Slot, card.Tier));
        Assert.Equal(42, moved.Player.Showcase.Slots.Single(c => c.Code != code).Slot);
        Assert.Equal(RefillStatus.Filled, _restock.Replace(moved.Player, receipt, 0, false).Status);
        var exhausted = sold with { SingleAccounts = [new(code, 1, 20, 0, 0)] };
        Assert.Equal(RefillStatus.Missing, _restock.Replace(exhausted, receipt, 0, false).Status);
    }

    [Fact]
    public void BuiltDeckRequiresTheSameSavedRecipeAndAFullSetOfUnreservedCopies()
    {
        var deck = Pack.Decks.Single(d => d.Id == "astral_mecha");
        var box = new PersonalBox(deck.Id, 0, 2, [.. deck.Main, .. deck.Extra]);
        var recipe = new StoryDeck([.. deck.Main], [.. deck.Extra], [], [deck.Cover]);
        var owner = Owner() with { StoryDeck = recipe, Boxes = [box] };
        var offer = Assert.Single(_goods.Builds.Offers(owner));
        var sold = _goods.Trade(_goods.Builds.Trade(owner, offer.Id, "list"), Merchandise.Built, offer.Id, "sell", 1);
        var receipt = Assert.Single(sold.Journal.Today);
        var protectedStock = _restock.Replace(sold, receipt, 0, true);
        Assert.Equal(RefillStatus.Draft, protectedStock.Status);
        Assert.Same(sold, protectedStock.Player);
        var changed = sold with { StoryDeck = recipe with { Side = [90000313] } };
        Assert.Equal(RefillStatus.Unavailable, _restock.Replace(changed, receipt, 0, false).Status);
        var exhausted = sold with { Boxes = [box with { Opened = 1 }] };
        Assert.Equal(RefillStatus.Missing, _restock.Replace(exhausted, receipt, 0, false).Status);
        var replaced = _restock.Replace(sold, receipt, 0, false);
        Assert.Equal((RefillStatus.Done, 0, sold.Dp), (replaced.Status, replaced.Cost, replaced.Player.Dp));
        Assert.Equal(1, Assert.Single(replaced.Player.BuiltDecks).Quantity);
        Assert.Empty(replaced.Player.LooseCards());
    }
}
