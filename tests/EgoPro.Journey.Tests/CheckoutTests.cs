using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class CheckoutTests : StarCityCase
{
    [Fact]
    public void CartLocksOnlyTheCheckedLinesAndExpiresWhenLeavingTheCharacter()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "cart_add", "box:astral_mecha");
        Do(story, "cart_add", "pack:starter_pack");
        Do(story, "cart_add", "pack:astral_pack");
        Do(story, "cart_ten", "pack:astral_pack");
        Reject(story, "dp", "cart_quote");
        Reject(story, "limit", "cart_set", "1000:pack:astral_pack");
        Do(story, "cart_set", "999:pack:astral_pack");
        Do(story, "cart_toggle", "pack:astral_pack");
        Do(story, "cart_quote");
        Reject(story, "intent", "cart_add", "pack:starter_pack");
        Reject(story, "intent", "retail");
        Do(story, "cart_cancel");
        Assert.Equal(600, story.Current!.Dp);
        Do(story, "cart_quote");
        Do(story, "cart_pay");
        Reject(story, "intent", "cart_pay");
        Do(story, "cart_done");
        Assert.Equal(140, story.Current!.Dp);
        Assert.Equal(999, Assert.Single(story.Cart!.Items).Line.Count);
        Do(story, "back");
        Do(story, "shop");
        Assert.False(Assert.Single(story.Cart.Items).Selected);
        Do(story, "back");
        Do(story, "back");
        Assert.Null(story.Cart);
    }

    [Fact]
    public void LastSealedPackSwitchesTheCartToTheCurrentEditionBeforePayment()
    {
        var old = new Campaign(Pack, ProfileRoot);
        var player = old.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        old.BuySealedBooster();
        var updated = Pack with { Booster = Pack.Booster! with { Price = 100 } };
        var story = new Prologue(updated, Cards, ProfileRoot);
        Do(story, "resume", player.Id.ToString("N"));
        Do(story, "shop");
        Do(story, "cart_add", "pack:starter_pack");
        Assert.Equal(80, Assert.Single(story.Cart!.Items).Price);
        Do(story, "unseal");
        Do(story, "open_pack", "1");
        Do(story, "back");
        Do(story, "cart_quote");
        Assert.Equal(100, Assert.Single(story.Cart.Items).Price);
        Do(story, "cart_pay");
        Assert.Equal(420, story.Current!.Dp);
    }

    [Fact]
    public void MixedOrderUsesOneBalanceAndLeavesAllProductsSealed()
    {
        var world = new Campaign(Pack with { StartingDp = 999_999 }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        CartLine[] cart = [new(false, "starter_pack", 999), new(true, "starlight_aria", 999), new(false, "astral_pack", 11)];
        var quote = world.QuoteOrder(cart);
        const int total = 999 * 80 + 999 * 300 + 11 * 120;
        Assert.Equal((player.Id, 999_999, total, 999_999 - total), (quote.Owner, quote.Before, quote.Total, quote.After));
        cart[0] = new CartLine(false, "starter_pack", 1);
        Assert.Equal(999, quote.Lines[0].Count);
        Assert.Equal(0, world.Current!.Inventory.Sealed);
        Assert.Empty(world.Current.Boxes);
        Assert.Equal(quote.After, world.ConfirmOrder(quote).Dp);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => world.ConfirmOrder(quote)).Key);

        var loaded = world.Resume(player.Id);
        Assert.Equal(quote.After, loaded.Dp);
        Assert.Equal(999, loaded.Inventory.Sealed);
        Assert.Equal(11, world.Boosters.Stock(loaded, "astral_pack").Sealed);
        Assert.Equal(999, Assert.Single(loaded.Boxes).Sealed);
        Assert.Empty(loaded.LooseCards());
        Assert.Empty(loaded.Retail.Lines);
        Assert.Null(loaded.Inventory.Last);
    }

    [Fact]
    public void SameIdCanRepresentABoxAndAPackButNotTwoIdenticalLines()
    {
        const string id = "astral_mecha";
        var world = new Campaign(Pack with { Booster = Pack.Booster! with { Id = id } }, ProfileRoot);
        world.Create("晴", EraGender.Female, id);
        var line = new CartLine(false, id, 1);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => world.QuoteOrder([line, line])).Key);
        var quote = world.QuoteOrder([line, new CartLine(true, id, 1)]);
        var paid = world.ConfirmOrder(quote);
        Assert.Equal(600 - 80 - 380, paid.Dp);
        Assert.Equal(1, paid.Inventory.Sealed);
        Assert.Equal(1, Assert.Single(paid.Boxes).Sealed);
    }

    [Fact]
    public void DroppedInvalidAndUnaffordableOrdersNeverCommitAPrefix()
    {
        var world = new Campaign(Pack with { Retail = [Pack.Retail[0]] }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var first = new CartLine(false, "starter_pack", 3);
        var abandoned = world.QuoteOrder([first]);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => world.QuoteOrder([])).Key);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => world.ConfirmOrder(abandoned)).Key);
        CartLine[] invalid = [new(true, "lyra_magica", 1), new(false, "unknown", 1),
            new(true, "astral_mecha", 0), new(false, "astral_pack", 1000)];
        foreach (var line in invalid)
            Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => world.QuoteOrder([first, line])).Key);
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() =>
            world.QuoteOrder([first, new CartLine(true, "astral_mecha", 1)])).Key);
        var loaded = world.Resume(player.Id);
        Assert.Equal(player.Dp, loaded.Dp);
        Assert.Equal(0, loaded.Inventory.Sealed);
        Assert.Empty(loaded.Boxes);
    }

    [Fact]
    public void OnlyTheLatestOriginalQuoteForTheSameSessionCanBeConfirmed()
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var line = new CartLine(false, "starter_pack", 1);
        void Stale(CheckoutQuote quote) =>
            Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => world.ConfirmOrder(quote)).Key);
        var old = world.QuoteOrder([line]);
        world.CancelOrder();
        Stale(old);
        old = world.QuoteOrder([line]);
        var current = world.QuoteOrder([line]);
        Stale(old);
        Stale(current with { Total = 1 });
        world.NextDay();
        Stale(current);
        var another = world.QuoteOrder([line]);
        world.Create("雨", EraGender.Female, Pack.Decks[1].Id);
        Stale(another);
        Assert.Equal(0, world.Current!.Inventory.Sealed);
    }

    [Fact]
    public void FailedWriteCanRetryWithoutDoubleDeliveryOrOverwritingAnotherSession()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var other = new Campaign(Pack, ProfileRoot);
        other.Resume(player.Id);
        var quote = world.QuoteOrder([new CartLine(false, "starter_pack", 1), new CartLine(true, "ego_resonance", 1)]);
        var late = other.QuoteOrder(quote.Lines);
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.ConfirmOrder(quote));
        Assert.Equal(600, world.Current!.Dp);
        Assert.Equal(0, world.Current.Inventory.Sealed);
        Assert.Empty(world.Current.Boxes);
        world.ConfirmOrder(quote);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => other.ConfirmOrder(late)).Key);
        var loaded = other.Resume(player.Id);
        Assert.Equal(100, loaded.Dp);
        Assert.Equal(1, loaded.Inventory.Sealed);
        Assert.Equal(1, Assert.Single(loaded.Boxes).Sealed);
    }
}
