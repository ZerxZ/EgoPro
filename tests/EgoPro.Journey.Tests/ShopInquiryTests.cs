using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopInquiryTests : StarCityCase
{
    [Fact]
    public void TheVisitorShortcutReturnsToTheShopFloorAndNeverChargesOnDismissal()
    {
        var game = StartDay();
        Reject(game, "intent", "district_inquiry", "harbor_collector");
        Do(game, "district_move", "shop");
        var before = game.Current!;
        Do(game, "district_inquiry", "harbor_collector");
        var request = game.Singles!.Inquiry!.Item;
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);
        Assert.Null(game.Current!.Journal.Inquiry);
        Do(game, "district_inquiry", request.Buyer);
        Do(game, "single_inquiry", $"{request.Code}:{request.Buyer}");
        Do(game, "single_buy", $"1:{request.Code}");
        Do(game, "back");
        Assert.Equal(Page.Singles, game.Screen);
        Assert.Equal(before.Dp, game.Current!.Dp);
        Assert.Equal(before.Clock, game.Current.Clock);
        Assert.Equal(request, game.Current.Journal.Inquiry);
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);
    }

    [Fact]
    public void OnlyTheConfirmedRequestSurvivesAndOneCopyUsesOneVisit()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        Assert.Null(world.Inquiry());
        world.MoveTo("shop");
        var request = world.Inquiry()!;
        var item = request.Item;
        Assert.Equal("harbor_collector", item.Buyer);
        Assert.Null(world.Resume(player.Id).Journal.Inquiry);
        Assert.Throws<CampaignException>(() => world.RememberInquiry("shiori", item.Code));
        world.RememberInquiry(item.Buyer, item.Code);
        Assert.Equal(item, world.Resume(player.Id).Journal.Inquiry);
        Assert.Throws<CampaignException>(() => world.RememberInquiry(item.Buyer, item.Code));
        Assert.Equal(player.Dp, world.Current!.Dp);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, item.Code, 2));
        world.ListSingles([new(item.Code, 2)]);
        world.SetDisplayOpen(true);
        var paid = world.SellDisplayed(2);
        Assert.Equal(ShopOutcome.Manual, Assert.Single(paid.Journal.Today).Outcome);
        Assert.Equal(item.Buyer, Assert.Single(paid.Journal.Collection).Buyer);
        Assert.True(world.Inquiry()!.Fulfilled);
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1));
        Assert.DoesNotContain(world.Shoppers(), c => c.Id == item.Buyer);
        world.WaitUntilNextPeriod();
        var after = world.Resume(player.Id);
        Assert.Single(after.Journal.Today, e => e.Buyer == item.Buyer);
        Assert.Single(after.Showcase.Slots);
        Assert.Equal(paid.Dp, after.Dp);
        Assert.Null(world.NextDay().Journal.Inquiry);
        Assert.Contains(world.Resume(player.Id).Journal.Yesterday, row => row.Buyer == item.Buyer && row.Code == item.Code);
    }

    [Fact]
    public void InquiryKeepsThePhysicalSlotAndPriceCheckUntilAutomaticSettlement()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("shop");
        var view = world.Inquiry()!;
        int code = view.Item.Code;
        world.RememberInquiry(view.Item.Buyer, code);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, code, 2));
        world.ListSingle(17, code, DisplayTier.Market);
        world.ListSingle(9, code, DisplayTier.Low);
        world.SetDisplayOpen(true);
        Assert.Equal(9, world.Inquiry()!.Listing!.Slot);
        world.UnlistSingle(9);
        int before = world.Current!.Dp;
        world.WaitUntilNextPeriod();
        var after = world.Resume(player.Id);
        var sale = Assert.Single(after.Journal.Today, e => e.Price > 0);
        Assert.Equal((17, code, view.Item.Buyer, ShopOutcome.Auto), (sale.Slot, sale.Code, sale.Buyer, sale.Outcome));
        Assert.InRange(sale.Price, 1, view.Budget);
        Assert.Equal(before + sale.Price, after.Dp);
        Assert.True(world.Inquiry()!.Fulfilled);
    }

    [Fact]
    public void YesterdayAtTheTableChangesTodaysQuestionButNeverCreatesASale()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.BookPractice(840);
        world.GoToPractice();
        world.WaitUntilNextPeriod();
        world.JoinPractice();
        Assert.NotEqual("shiori", world.Inquiry()?.Item.Buyer);
        world.NextDay();
        world.MoveTo("shop");
        world.WaitUntilNextPeriod();
        var view = world.Inquiry()!;
        Assert.True(view.Practiced);
        Assert.Equal("shiori", view.Item.Buyer);
        var deck = Pack.Decks.Single(d => d.Id == player.RivalDecks["shiori"]);
        int code = view.Item.Code;
        Assert.Contains(code, deck.Main.Concat(deck.Extra));
        world.RememberInquiry("shiori", code);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, code, 1));
        world.ListSingle(4, code, DisplayTier.Market);
        world.SetDisplayOpen(true);
        Assert.Equal(code, world.Shoppers().Single(c => c.Id == "shiori").Choice!.Code);
        Assert.Empty(world.Current!.Journal.Today);
        world.UnlistSingle(4);
        world.WaitUntilNextPeriod();
        Assert.False(world.Inquiry()!.Fulfilled);
        Assert.DoesNotContain(world.Resume(player.Id).Journal.Today, r => r.Price > 0);
    }
}
