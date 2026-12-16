using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class RetailCounterTests : StarCityCase
{
    [Fact]
    public void QuotesLockTheSelectedBoxAndCannotBeReusedAcrossTheTwoCounters()
    {
        var run = StartDay();
        Do(run, "shop");
        Do(run, "buy_pack");
        Reject(run, "intent", "retail");
        Do(run, "back");
        Do(run, "retail");
        Reject(run, "intent", "select_product", "other");
        Do(run, "select_product", "astral_mecha");
        Do(run, "restock");
        Reject(run, "intent", "select_product", "chrono_dragon");
        Assert.Equal(300, run.Retail!.Pending!.After);
        Do(run, "back");
        Assert.Equal(600, run.Current!.Dp);
        Reject(run, "intent", "confirm_trade");
        Do(run, "restock");
        Do(run, "confirm_trade");
        Assert.Equal("unlisted", run.Retail.SaleStatus(run.Current!));
        Do(run, "list_premium");
        Assert.Equal("over", run.Retail.SaleStatus(run.Current!));
        Reject(run, "intent", "sell_box");
        Do(run, "list_standard");
        Do(run, "sell_box");
        Do(run, "back");
        Assert.Equal(300, run.Current!.Dp);
        Do(run, "sell_box");
        var revision = run.Revision;
        Do(run, "confirm_trade");
        Reject(run, "stale", "confirm_trade", revision: revision);
        Assert.Equal("fulfilled", run.Retail.SaleStatus(run.Current!));
        Assert.Equal(80, run.Retail.Completed!.Margin);
        Do(run, "back");
        Assert.Equal(Page.Booster, run.Screen);
        Do(run, "buy_pack");
        Assert.Equal(680, run.Counter!.Quote!.Before);
        Do(run, "open_pack", "1");
        Assert.Equal(600, run.Current!.Dp);
        Assert.Equal(380, run.Current.Retail.Revenue);
    }
}
