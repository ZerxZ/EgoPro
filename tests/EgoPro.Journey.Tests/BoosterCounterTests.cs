using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class BoosterCounterTests : StarCityCase
{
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
