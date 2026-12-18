using System.Text.Json;
using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class PackRetailTests : StarCityCase
{
    private static Duelist Owner() => new(Guid.NewGuid(), "晴", EraGender.Female, Pack.Decks[0].Id,
        new Dictionary<string, string>(), 1, 2000, []);

    [Fact]
    public void ListedPacksCannotBeOpenedAndGrantDoesNotOverwriteStockOrReceipts()
    {
        var catalog = new BoosterCatalog(Pack);
        var retail = new PackRetail(catalog);
        string id = Pack.Booster!.Id, extra = Pack.ExtraBoosters[0].Id;
        var player = catalog.BuySealed(catalog.BuySealed(Owner(), extra), id, 3);
        var opened = catalog.Open(player, id, true, code => Cards[code].Name);
        var listed = retail.Trade(opened, id, "list", 2);
        Assert.Equal(0, listed.Inventory.Sealed);
        Assert.Equal(opened.Dp, listed.Dp);
        Assert.True(catalog.Valid(listed) && retail.Valid(listed));
        Assert.Throws<CampaignException>(() => catalog.Open(listed, id, true, code => Cards[code].Name));
        Assert.Throws<CampaignException>(() => retail.Trade(listed, id, "list"));
        var awarded = listed with { Inventory = catalog.Grant(listed) };
        Assert.Equal(1, awarded.Inventory.Sealed);
        var restored = retail.Trade(awarded, id, "unlist");
        Assert.Equal(3, restored.Inventory.Sealed);
        Assert.Same(opened.Inventory.Last, restored.Inventory.Last);
        Assert.Same(opened.Supplements[0], restored.Supplements[0]);
        Assert.Empty(restored.PackShelf);
    }

    [Fact]
    public void HandAndAutomaticSalesShareTheDailyLimitEvenAfterRestocking()
    {
        var catalog = new BoosterCatalog(Pack);
        var retail = new PackRetail(catalog);
        string id = Pack.Booster!.Id;
        var player = catalog.BuySealed(Owner(), id, 3);
        var premium = retail.Trade(retail.Trade(player, id, "list"), id, "premium");
        var quote = retail.Offers(premium).Single(item => item.Id == id);
        Assert.Equal((100, 120, 100, 2), (quote.Standard, quote.Premium, quote.Budget, quote.Available));
        Assert.Throws<CampaignException>(() => retail.Trade(premium, id, "sell"));
        var sold = retail.Trade(premium, id, "auto");
        Assert.Equal(player.Dp + 120, sold.Dp);
        var restocked = retail.Trade(retail.Trade(sold, id, "list"), id, "list");
        Assert.Throws<CampaignException>(() => retail.Trade(restocked, id, "sell"));
        var next = retail.Trade(restocked with { Day = 2 }, id, "sell");
        Assert.Throws<CampaignException>(() => retail.Trade(next, id, "auto"));
        var closed = retail.Trade(next, id, "unlist");
        var line = Assert.Single(closed.PackShelf);
        Assert.Equal((2, 220L, 2, 0, 0), (line.Sold, line.Revenue, line.LastSaleDay, line.Quantity, line.Price));
        Assert.Equal(1, closed.Inventory.Sealed);
        Assert.True(catalog.Valid(closed) && retail.Valid(closed));
    }

    [Fact]
    public void FrozenThemeBatchEndsAfterBothPrivateAndShopStockRunOut()
    {
        var extra = Pack.ExtraBoosters[0];
        var catalog = new BoosterCatalog(Pack);
        var retail = new PackRetail(catalog);
        var stocked = catalog.BuySealed(Owner(), extra.Id, 2);
        var listed = retail.Trade(stocked, extra.Id, "list");
        var opened = catalog.Open(listed, extra.Id, true, code => Cards[code].Name);
        var saved = JsonSerializer.Deserialize<Duelist>(JsonSerializer.Serialize(opened))!;
        var changed = new BoosterCatalog(Pack with { ExtraBoosters = [extra with { Price = 400 }] });
        Assert.True(changed.Valid(saved) && new PackRetail(changed).Valid(saved));
        Assert.Equal(extra.Price, changed.Product(saved, extra.Id).Price);

        var retired = new BoosterCatalog(Pack with { ExtraBoosters = [] });
        var counter = new PackRetail(retired);
        var returned = counter.Trade(saved, extra.Id, "unlist");
        Assert.Equal(1, retired.Stock(returned, extra.Id).Sealed);
        Assert.Throws<CampaignException>(() => counter.Trade(returned, extra.Id, "list"));
        var sale = counter.Trade(saved, extra.Id, "sell");
        Assert.True(retired.Valid(sale) && counter.Valid(sale));
        Assert.Same(retired.Stock(saved, extra.Id).Last, retired.Stock(sale, extra.Id).Last);
        Assert.Equal(1, counter.Offers(sale).Single(p => p.Id == extra.Id).Sold);
        Assert.Equal(400, changed.Product(sale, extra.Id).Price);
        var clean = retail.Trade(retail.Trade(catalog.BuySealed(Owner(), extra.Id), extra.Id, "list"), extra.Id, "sell");
        Assert.Empty(clean.Supplements);
        Assert.True(retired.Valid(clean) && counter.Valid(clean));
        Assert.Equal(extra.Name, counter.Offers(clean).Single(p => p.Id == extra.Id).Name);
    }

    [Fact]
    public void InvalidPricesDuplicateRowsAndOverflowFailBeforeSettlement()
    {
        var catalog = new BoosterCatalog(Pack);
        var retail = new PackRetail(catalog);
        string id = Pack.Booster!.Id;
        var owner = catalog.BuySealed(Owner(), id);
        Assert.Throws<CampaignException>(() => retail.Trade(owner, id, "list", 0));
        Assert.Throws<CampaignException>(() => retail.Trade(owner, id, "list", 1000));
        var listed = retail.Trade(owner, id, "list");
        var row = Assert.Single(listed.PackShelf);
        Assert.False(retail.Valid(listed with { PackShelf = [row, row] }));
        Assert.False(retail.Valid(listed with { PackShelf = [row with { Price = 300 }] }));
        Assert.False(retail.Valid(listed with { PackShelf = [row with { LastSaleDay = 2 }] }));
        Assert.False(catalog.Valid(listed with { PackShelf = [] }));
        Assert.False(retail.Valid(listed with { Inventory = PackInventory.Empty }));
        Assert.Equal("error.limit", Assert.Throws<CampaignException>(
            () => retail.Trade(listed with { Dp = int.MaxValue }, id, "sell")).Key);
        Assert.Equal(1, Assert.Single(listed.PackShelf).Quantity);
    }
}
