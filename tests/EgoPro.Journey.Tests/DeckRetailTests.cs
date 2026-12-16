using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class DeckRetailTests : StarCityCase
{
    [Fact]
    public void IndependentBuyersRotateDailyAndOnlySoldBoxesCountTowardProfit()
    {
        var a = Pack.Retail.First(p => DeckRetail.Budget(p, 1) == p.Standard);
        var b = Pack.Retail.First(p => DeckRetail.Budget(p, 1) == p.Premium);
        var world = new Campaign(Pack with { StartingDp = 2 * a.Cost + b.Cost }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, a.DeckId);
        Duelist Trade(RetailProduct product, RetailAction action) => world.TradeDeck(product.DeckId, action);

        Trade(a, RetailAction.Restock);
        Trade(a, RetailAction.Restock);
        var stocked = Trade(b, RetailAction.Restock);
        Assert.Equal(0, stocked.Dp);
        Assert.Same(player.Inventory, stocked.Inventory);
        Assert.Null(stocked.StoryDeck);
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() => Trade(a, RetailAction.Restock)).Key);
        var listed = Trade(a, RetailAction.Premium);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => Trade(a, RetailAction.Sell)).Key);
        Assert.Same(listed.Retail, world.Current!.Retail);
        Assert.Equal(0, Trade(a, RetailAction.Unlist).Retail.For(a.DeckId).Price);
        Assert.Throws<CampaignException>(() => Trade(a, RetailAction.Sell));
        Trade(a, RetailAction.Standard);
        var first = Trade(a, RetailAction.Sell).Retail;
        Assert.Equal((1, a.Standard), (first.For(a.DeckId).Quantity, first.For(a.DeckId).Price));
        Assert.Equal(a.Standard - a.Cost, first.Profit);
        Trade(b, RetailAction.Premium);
        var second = Trade(b, RetailAction.Sell);
        Assert.Equal((0, 0), (second.Retail.For(b.DeckId).Quantity, second.Retail.For(b.DeckId).Price));
        Assert.Equal(a.Standard + b.Premium, second.Dp);
        Assert.Equal(second.Dp, second.Retail.Revenue);
        Assert.Equal(second.Dp - a.Cost - b.Cost, second.Retail.Profit);

        Trade(b, RetailAction.Restock);
        Trade(b, RetailAction.Standard);
        world.Resume(player.Id);
        Assert.Throws<CampaignException>(() => Trade(a, RetailAction.Sell));
        Assert.Throws<CampaignException>(() => Trade(b, RetailAction.Sell));
        int day = world.NextDay().Day;
        Assert.Equal(a.Premium, DeckRetail.Budget(a, day));
        Assert.Equal(b.Standard, DeckRetail.Budget(b, day));
        Trade(a, RetailAction.Premium);
        var next = Trade(a, RetailAction.Sell);
        Assert.Equal(second.Retail.Profit + a.Premium - a.Cost, next.Retail.Profit);
        Assert.Equal(2, next.Retail.For(a.DeckId).Sold);
        Assert.Empty(world.Create("夕", EraGender.Male, b.DeckId).Retail.Lines);
        var loaded = world.Resume(player.Id);
        Assert.Equal(next.Dp, loaded.Dp);
        Assert.Equal(next.Retail.Lines.ToArray(), loaded.Retail.Lines.ToArray());
        Assert.Equal(next.Retail.Profit, loaded.Retail.Profit);
    }

    [Fact]
    public void DelistingAndRepricingPreserveRemainingBoxesAndHistoricalMargins()
    {
        var product = Pack.Retail[0];
        string id = product.DeckId;
        var world = new Campaign(Pack with { StartingDp = 4 * product.Cost }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, id);
        world.TradeDeck(id, RetailAction.Restock);
        world.TradeDeck(id, RetailAction.Restock);
        world.TradeDeck(id, RetailAction.Standard);
        var sold = world.TradeDeck(id, RetailAction.Sell);
        var retired = new Campaign(Pack with { Retail = [] }, ProfileRoot);
        Assert.Equal(sold.Retail.For(id), retired.Resume(player.Id).Retail.For(id));
        Assert.Throws<CampaignException>(() => retired.TradeDeck(id, RetailAction.Restock));
        retired.NextDay();

        var newPrice = new RetailProduct(id, product.Cost + 1, product.Standard + 3, product.Premium + 5);
        var reopened = new Campaign(Pack with { Retail = [newPrice] }, ProfileRoot);
        Assert.Equal(product, reopened.Resume(player.Id).Retail.Offer(newPrice));
        var empty = reopened.TradeDeck(id, RetailAction.Sell);
        Assert.Equal(newPrice, empty.Retail.Offer(newPrice));
        Assert.Equal(2L * product.Standard, empty.Retail.Revenue);
        Assert.Equal(empty.Dp - newPrice.Cost, reopened.TradeDeck(id, RetailAction.Restock).Dp);
        reopened.TradeDeck(id, RetailAction.Standard);
        reopened.NextDay();
        reopened.TradeDeck(id, RetailAction.Sell);
        var restored = reopened.Resume(player.Id).Retail;
        Assert.Equal(2L * product.Standard + newPrice.Standard, restored.Revenue);
        Assert.Equal(restored.Revenue - 2L * product.Cost - newPrice.Cost, restored.Profit);
    }

    [Fact]
    public void FailedSettlementNeverMovesMoneyOrStock()
    {
        string id = Pack.Retail[0].DeckId;
        var world = new Campaign(Pack with { StartingDp = int.MaxValue }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, id);
        world.TradeDeck(id, RetailAction.Restock);
        var listed = world.TradeDeck(id, RetailAction.Standard);
        Assert.Equal("error.limit", Assert.Throws<CampaignException>(() => world.TradeDeck(id, RetailAction.Sell)).Key);
        Assert.Same(listed.Retail, world.Current!.Retail);
        var other = new Campaign(Pack, ProfileRoot);
        other.Resume(player.Id);
        world.TradeDeck(id, RetailAction.Restock);
        var before = world.Current!;
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => world.TradeDeck(id, RetailAction.Sell));
            Assert.ThrowsAny<IOException>(() => world.TradeDeck(id, RetailAction.Restock));
        }
        Assert.Same(before.Retail, world.Current!.Retail);
        Assert.Equal(before.Dp, world.Current.Dp);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => other.TradeDeck(id, RetailAction.Unlist)).Key);
        var after = world.Resume(player.Id);
        Assert.Equal(before.Retail.For(id), after.Retail.For(id));
        Assert.Equal(before.Dp, after.Dp);
    }

    [Fact]
    public void LoadingRejectsUnknownBoxesDuplicateRowsAndForgedTotals()
    {
        var product = Pack.Retail[0];
        string id = product.DeckId;
        var world = new Campaign(Pack with { StartingDp = product.Cost }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, id);
        world.TradeDeck(id, RetailAction.Restock);
        world.TradeDeck(id, RetailAction.Standard);
        world.TradeDeck(id, RetailAction.Sell);
        string path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        string original = File.ReadAllText(path);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            stock => stock["Lines"]![0]!["DeckId"] = "unknown",
            stock => stock["Lines"]![0]!["Quantity"] = -1,
            stock => stock["Lines"]![0]!["Price"] = product.Standard,
            stock => stock["Lines"]![0]!["LastSaleDay"] = 2,
            stock => stock["Lines"]![0]!["Sold"] = 2,
            stock => stock["Lines"]![0]!["Revenue"] = long.MinValue,
            stock => stock["Lines"]![0]!["SoldCost"] = 0,
            stock => stock["Lines"]!.AsArray().Add(stock["Lines"]![0]!.DeepClone()),
            stock => stock["Revenue"] = long.MaxValue,
            stock => stock["Profit"] = 0
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["Retail"]!.AsObject());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
        }
    }
}
