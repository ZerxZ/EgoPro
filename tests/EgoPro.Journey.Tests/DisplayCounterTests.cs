using EgoPro.Domain;
using EgoPro.Economy;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class DisplayCounterTests : StarCityCase
{
    [Fact]
    public void OneCustomerSharesAllSlotsAndOnlyPaysAnAcceptedQuoteOnce()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "singles");
        var counter = story.Singles!;
        Do(story, "single_buy", "2:90000305");
        Reject(story, "intent", "single_list", "1:90000305");
        Do(story, "single_confirm");
        Assert.Equal(180, counter.Offers().Single(o => o.Action == SingleAction.Sell).Market);
        Reject(story, "intent", "single_list", "1000:90000305");
        Do(story, "single_list", "1:90000305");
        Assert.Null(counter.Completed);
        Do(story, "single_list", "2:90000305");
        Assert.DoesNotContain(counter.Offers(), o => o.Action == SingleAction.Sell);
        Reject(story, "intent", "single_low", "1:90000305");
        Do(story, "single_premium", "1:");
        Reject(story, "intent", "single_checkout", "1:");
        Assert.False(counter.HasPending);
        Do(story, "single_market", "1:");
        foreach (string cancel in new[] { "single_cancel", "back" })
        {
            Do(story, "single_checkout", "1:");
            Assert.True(counter.HasPending);
            Assert.Equal(180, counter.Display.Pending!.UnitPrice);
            Reject(story, "intent", "single_unlist", "1:");
            Reject(story, "intent", "single_buy", "1:90000305");
            Do(story, cancel);
            Assert.Equal(Page.Singles, story.Screen);
            Assert.False(counter.HasPending);
            Assert.Equal(240, story.Current!.Dp);
        }
        Do(story, "single_low", "1:");
        Do(story, "single_checkout", "1:");
        long revision = story.Revision;
        var receipt = counter.Display.Pending!;
        Assert.Equal((1, 162, 240, 402), (receipt.Slot, receipt.UnitPrice, receipt.Before, receipt.After));
        Do(story, "single_confirm");
        Assert.Equal(receipt, counter.Display.Completed);
        Assert.False(counter.HasPending);
        Reject(story, "stale", "single_confirm", revision: revision);
        Reject(story, "intent", "single_checkout", "2:");
        var paid = story.Current!;
        Assert.Equal((402, 1L, 162L), (paid.Dp, paid.Showcase.Sold, paid.Showcase.Revenue));
        Assert.Empty(paid.Buybacks);
        var remaining = Assert.Single(counter.Display.Shelf(paid));
        Assert.Equal(2, remaining.Card.Slot);
        Assert.True(remaining.Offer.Served);
        Assert.False(remaining.CanSell);
        Do(story, "single_unlist", "2:");
        Assert.Null(counter.Display.Completed);
        Assert.Equal(1, counter.Offers().Single(o => o.Action == SingleAction.Sell).Available);
    }

    [Fact]
    public void BatchListingFillsHolesInOrderOnceAndRejectsAnInvalidLineAsAWhole()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "singles");
        var counter = story.Singles!;
        Do(story, "single_buy", "3:90000313");
        Reject(story, "intent", "single_list_batch", "90000313:1");
        Do(story, "single_confirm");
        Do(story, "single_buy", "3:90000314");
        Do(story, "single_confirm");
        Do(story, "single_list", "2:90000313");
        Do(story, "single_premium", "2:");
        foreach (var bad in new[] { "", "90000313:1,", "90000313:-1", "90000313:0", "90000313:1,90000313:1", "12:1" })
            Reject(story, "intent", "single_list_batch", bad);
        Reject(story, "story_missing", "single_list_batch", "90000314:2,90000313:3");
        Assert.Single(story.Current!.Showcase.Slots);
        Assert.Equal(0, counter.Display.FirstListedSlot);

        long revision = story.Revision;
        Do(story, "single_list_batch", "90000314:2,90000313:2");
        Reject(story, "stale", "single_list_batch", "90000314:1", revision: revision);
        Assert.Equal(1, counter.Display.FirstListedSlot);
        var shelf = counter.Display.Shelf(story.Current!).ToArray();
        Assert.Equal(new[] { 90000314, 90000313, 90000314, 90000313, 90000313 }, shelf.Select(s => s.Card.Code));
        Assert.Equal(new[] { 20, 23, 20, 20, 20 }, shelf.Select(s => s.Card.Price));
        Assert.Equal(1, counter.Offers().Single(o => o.Action == SingleAction.Sell).Available);
        Assert.Equal(480, story.Current!.Dp);
    }

    [Fact]
    public void ListingRespectsUnsavedAndSavedSideCardsWhenReturningFromTheDeckEditor()
    {
        var story = StartDay();
        Do(story, "challenge");
        Do(story, "personal_route");
        var table = story.Table!;
        var draft = table.EditPersonal();
        Assert.Null(draft.Edit("add", 90000313, "side"));
        Do(story, "shop_single", "90000313");
        story.Singles!.ProtectDraft(story.ActiveDeck, draft);
        Do(story, "single_buy", "1:90000313");
        Do(story, "single_confirm");
        Reject(story, "story_missing", "single_list", "1:90000313");
        Reject(story, "story_missing", "single_list_batch", "90000313:1");
        Do(story, "back");
        Assert.Equal(Page.Challenge, story.Screen);
        table.SavePersonal(draft);
        Do(story, "shop_single", "90000313");
        Reject(story, "story_missing", "single_list", "1:90000313");
        Reject(story, "story_missing", "single_list_batch", "90000313:1");
        Assert.Empty(story.Current!.Showcase.Slots);
    }

    [Fact]
    public void RemovedCatalogueStillAllowsTheOwnerToRetrieveAListedCardAfterReload()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "singles");
        Do(story, "single_buy", "1:90000313");
        Do(story, "single_confirm");
        Do(story, "single_list", "3:90000313");
        var next = new Prologue(Pack with { SinglePrices = [] }, Cards, ProfileRoot);
        Do(next, "resume", story.Current!.Id.ToString("N"));
        Do(next, "shop");
        Do(next, "singles");
        Assert.Empty(next.Singles!.Offers());
        Assert.True(Assert.Single(next.Singles.Display.Shelf(next.Current!)).CanSell);
        Do(next, "single_unlist", "3:");
        Assert.Empty(next.Current!.Showcase.Slots);
        Do(next, "back");
        Reject(next, "intent", "singles");
    }

    [Fact]
    public void MultipleActiveInquirersSkipUnfundedFirstBuyerAndRespectCounterPinning()
    {
        // 构造两位同时在店且偏好同稀有度的顾客：首名询价人签约后买不起，次名询价人买得起。
        var customPack = Pack with
        {
            DistrictRoutes =
            [
                .. Pack.DistrictRoutes.Select(r => r.Id switch
                {
                    "shiori" => r with { Preference = "R", Weekdays = ["shop", "shop", "away"] },
                    "tushan_qingzhi" => r with { Preference = "R", Weekdays = ["shop", "shop", "away"] },
                    _ => r
                })
            ]
        };
        var dir = Path.Combine(ProfileRoot, "multi");
        Directory.CreateDirectory(dir);
        var story = new Prologue(customPack, Cards, dir);
        Do(story, "new");
        Do(story, "register", "店主", "genderless");
        Do(story, "skip");
        Do(story, "choose", customPack.Decks[0].Id);
        Do(story, "skip");

        Do(story, "district_move", "shop");
        Do(story, "district_inquiry", "shiori");
        int code = story.Singles!.Inquiries.Single(v => v.Item.Buyer == "shiori").Item.Code;
        Assert.Equal(code, story.Singles.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Item.Code);
        Do(story, "single_inquiry", $"{code}:shiori");
        Do(story, "single_inquiry", $"{code}:tushan_qingzhi");
        Do(story, "single_buy", $"2:{code}");
        Do(story, "single_confirm", "0:");
        Do(story, "single_list", $"1:{code}");
        Do(story, "back");

        // 让首名询价人白栞签约后仅剩 10 DP，次名涂山清芷仍买得起。
        Do(story, "district_move", "apartment");
        story.ChangeLease(story.Revision, "housing_invite", "shiori", 202, 1190);
        Do(story, "district_move", "shop");
        Do(story, "shop");
        Do(story, "singles");

        var matched = Assert.Single(story.Singles!.Display.ShelfFor(story.Current!));
        Assert.Equal("tushan_qingzhi", matched.Buyer);
        Assert.True(matched.CanSell);

        // 指定买不起的白栞严格拒绝；显式 @counter 走匿名结算且不扣涂山清芷余额；取消后无指定买家则自动命中买得起的涂山清芷。
        Reject(story, "intent", "single_checkout", "1:shiori");
        Reject(story, "stale", "single_checkout", "1:unknown_guest");
        Do(story, "single_checkout", $"1:{DisplayCounter.CounterBuyer}");
        Assert.Equal("", story.Singles.Display.Pending!.Buyer);
        Do(story, "single_cancel");

        long qingzhiBefore = story.Current!.Wallets["tushan_qingzhi"];
        Do(story, "single_checkout", "1:");
        Assert.Equal("tushan_qingzhi", story.Singles.Display.Pending!.Buyer);
        int price = story.Singles.Display.Pending.UnitPrice;
        Do(story, "single_confirm");
        Assert.Equal(qingzhiBefore - price, story.Current!.Wallets["tushan_qingzhi"]);
        Assert.Equal("tushan_qingzhi", Assert.Single(story.Current.Journal.Today).Buyer);
    }
}
