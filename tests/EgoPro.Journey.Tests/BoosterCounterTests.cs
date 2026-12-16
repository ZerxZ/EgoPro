using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class BoosterCounterTests : StarCityCase
{
    [Fact]
    public void TestFundsAreOptInFixedAndNeverCountAsRevenue()
    {
        var normal = StartDay();
        var player = normal.Current!;
        Do(normal, "shop");
        Assert.Equal(0, normal.TestFunds);
        Reject(normal, "intent", "test_funds");
        var game = new Prologue(Pack, Cards, ProfileRoot, allowTestFunds: true);
        Do(game, "resume", player.Id.ToString("N"));
        Do(game, "shop");
        Do(game, "buy_pack");
        Reject(game, "intent", "test_funds");
        Do(game, "back");
        long revision = game.Revision;
        Do(game, "test_funds", "123");
        Reject(game, "stale", "test_funds", revision: revision);
        var restored = NewGame();
        Do(restored, "resume", player.Id.ToString("N"));
        Assert.Equal(player.Dp + 999_999, restored.Current!.Dp);
        Assert.Equal(0, restored.Current.Retail.Revenue);
    }

    [Fact]
    public void BatchSelectionUsesTheDisplayedOffersAndConsumesOnePageRevision()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "buy_pack");
        var before = story.Current!;
        var offers = story.Counter!.Offers;
        Assert.Equal(7, offers.Length);
        Assert.Equal(400, offers[4].Price);
        Assert.Equal(200, offers[4].After);
        foreach (var invalid in new[] { "0", "-1", "8", "10", "2.5", "4294967296" })
            Reject(story, "intent", "open_pack", invalid);
        Assert.Equal(before.Dp, story.Current!.Dp);
        Assert.Equal(before.Inventory, story.Current.Inventory);
        long revision = story.Revision;
        Do(story, "store_pack", "5");
        Reject(story, "stale", "store_pack", "5", revision: revision);
        Assert.Equal(5, story.Counter.StoredCount);
        Assert.Equal(200, story.Current!.Dp);
        Do(story, "unseal");
        Assert.Equal(5, story.Counter.Offers.Length);
        Assert.All(story.Counter.Offers, offer => Assert.Equal(0, offer.Price));
        Reject(story, "intent", "open_pack", "6");
        Do(story, "open_pack", "3");
        Assert.Equal(200, story.Current!.Dp);
        Assert.Equal(2, story.Current.Inventory.Sealed);
        Assert.Equal(15, story.Current.Inventory.Last!.Pulls.Length);
        Do(story, "back");
        Do(story, "buy_pack");
        Do(story, "open_pack", "2");
        Assert.Equal(40, story.Current!.Dp);
        Assert.Equal(160, story.Current.Inventory.Last!.Paid);
        Assert.Equal(2, story.Current.Inventory.Sealed);
        Assert.Equal(5, story.Current.Inventory.Opened);
    }

    [Fact]
    public void ConfirmIsBoundToOneQuoteAndReturnsToTheSameTable()
    {
        var story = StartDay();
        var player = story.Current!;
        Do(story, "challenge");
        var table = story.Table!;
        Do(story, "shop");
        Reject(story, "intent", "open_pack");
        Reject(story, "intent", "receipt");
        Do(story, "buy_pack");
        var quote = story.Counter!.Quote!;
        Assert.Equal(Pack.Booster!.Price, quote.Price);
        Assert.Equal(player.Dp - quote.Price, quote.After);
        Reject(story, "intent", "unseal");
        Do(story, "back");
        Assert.Equal(player.Dp, story.Current!.Dp);
        Assert.Equal(player.Inventory, story.Current.Inventory);
        Assert.Null(story.Counter.Quote);
        Reject(story, "intent", "store_pack");
        Do(story, "buy_pack");
        long token = story.Revision;
        Do(story, "open_pack");
        Assert.Equal(Page.Reveal, story.Screen);
        Assert.False(story.Counter.Replaying);
        Reject(story, "stale", "open_pack", revision: token);
        var paid = story.Current!;
        Assert.Equal(quote.After, paid.Dp);
        Assert.Equal(player.Day, paid.Day);
        Assert.Equal(quote.Price, paid.Inventory.Last!.Paid);
        Do(story, "back");
        Do(story, "receipt");
        Assert.True(story.Counter.Replaying);
        Assert.Equal(paid.Dp, story.Current!.Dp);
        Assert.Equal(paid.Inventory, story.Current.Inventory);
        Do(story, "back");
        Do(story, "back");
        Assert.Equal(Page.Challenge, story.Screen);
        Assert.Same(table, story.Table);
        Assert.Null(story.Counter);
    }

    [Fact]
    public void StockAndLastPackSurviveSeparateVisitsWithoutAnotherCharge()
    {
        var story = StartDay();
        var id = story.Current!.Id.ToString("N");
        Do(story, "shop");
        Do(story, "buy_pack");
        Do(story, "store_pack");
        var paid = story.Current!;
        Assert.True(story.Counter!.Stored);
        Assert.Null(paid.Inventory.Last);
        var next = NewGame();
        Do(next, "resume", id);
        Do(next, "shop");
        Do(next, "unseal");
        Reject(next, "intent", "store_pack");
        Do(next, "open_pack");
        var receipt = next.Current!.Inventory.Last!;
        Assert.Equal(0, receipt.Paid);
        var read = NewGame();
        Do(read, "resume", id);
        Do(read, "shop");
        Do(read, "receipt");
        Assert.Equal(receipt.Id, read.Current!.Inventory.Last!.Id);
        Assert.Equal(paid.Dp, read.Current.Dp);
        Do(read, "back");
        Reject(read, "intent", "unseal");
        Do(read, "back");
        Assert.Equal(Page.City, read.Screen);
    }
}
