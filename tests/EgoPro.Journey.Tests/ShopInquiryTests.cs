using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Lobby;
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
        Assert.Equal(player.Wallets[item.Buyer] - paid.Journal.Today.Single().Price, paid.Wallets[item.Buyer]);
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

    [Fact]
    public void MultipleCustomersCanInquireSimultaneouslyAndSwitchOrAbandonWithoutCharging()
    {
        var game = StartDay();
        Do(game, "district_move", "shop");
        Assert.True(game.CanInquire("harbor_collector"));
        Assert.True(game.CanInquire("tushan_qingzhi"));
        Assert.False(game.CanInquire("shiori"));

        var before = game.Current!;
        Do(game, "district_inquiry", "tushan_qingzhi");
        Assert.Equal("tushan_qingzhi", game.Singles!.SelectedInquiry);
        Assert.Equal("tushan_qingzhi", game.Singles.Inquiry!.Item.Buyer);
        Assert.Equal(2, game.Singles.Inquiries.Length);

        var qingzhi = game.Singles.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Item;
        var collector = game.Singles.Inquiries.Single(v => v.Item.Buyer == "harbor_collector").Item;
        Do(game, "single_inquiry", $"{qingzhi.Code}:{qingzhi.Buyer}");
        Do(game, "single_inquiry", $"{collector.Code}:{collector.Buyer}");

        var recorded = game.Current!;
        Assert.Equal(2, recorded.Journal.Inquiries.Length);
        Assert.Equal(before.Dp, recorded.Dp);
        Assert.Equal(before.Wallets["harbor_collector"], recorded.Wallets["harbor_collector"]);
        Assert.Equal(before.Wallets["tushan_qingzhi"], recorded.Wallets["tushan_qingzhi"]);
        Assert.Empty(recorded.Showcase.Slots);

        Do(game, "single_inquiry_abandon", $"0:{qingzhi.Buyer}");
        Assert.Equal(collector, Assert.Single(game.Current!.Journal.Inquiries));
        Assert.Equal(before.Dp, game.Current.Dp);

        // 放弃后顾客仍在店，可以再次记下需求；关闭返回卡店现场且不扣费。
        Do(game, "single_inquiry", $"{qingzhi.Code}:{qingzhi.Buyer}");
        Assert.Equal(2, game.Current.Journal.Inquiries.Length);
        Do(game, "back");
        Assert.Equal(Page.City, game.Screen);

        // 从商店通用入口打开已记录的需求列表。
        Do(game, "district_inquiry", "");
        Assert.Equal(Page.Singles, game.Screen);
        Assert.True(game.Singles!.OpenInquiry);
        Assert.Equal(2, game.Singles.Inquiries.Count(v => v.Recorded));
    }

    [Fact]
    public void UnfulfilledInquiriesCarryOverAcrossDaysAndReportRealArrivalOnlyWhenStockExists()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("shop");
        var collector = world.Inquiry("harbor_collector")!;
        var qingzhi = world.Inquiry("tushan_qingzhi")!;
        world.RememberInquiry(collector.Item.Buyer, collector.Item.Code);
        world.RememberInquiry(qingzhi.Item.Buyer, qingzhi.Item.Code);
        Assert.Empty(world.ArrivedInquiries());

        // 仅补进并交付集卡客的卡，清芷的需求保持未到货、未成交。
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, collector.Item.Code, 1));
        Assert.Single(world.ArrivedInquiries(), v => v.Item.Buyer == "harbor_collector" && v.Available == 1);
        world.ListSingle(1, collector.Item.Code, DisplayTier.Market);
        Assert.True(world.Inquiry("harbor_collector")!.ReadyToDeliver);
        Assert.False(world.Inquiry("tushan_qingzhi")!.Arrived);
        world.SellDisplayed(1, "harbor_collector");
        Assert.True(world.Inquiry("harbor_collector")!.Fulfilled);
        Assert.Throws<CampaignException>(() => world.ForgetInquiry("harbor_collector"));

        // 换日后已成交清除，清芷未成交需求跨日保留。
        var day2 = world.NextDay();
        Assert.Equal(2, day2.Day);
        var kept = Assert.Single(day2.Journal.Inquiries);
        Assert.Equal((qingzhi.Item.Buyer, qingzhi.Item.Code, 1), (kept.Buyer, kept.Code, kept.Day));
        var resumed = world.Resume(player.Id);
        Assert.Equal(kept, Assert.Single(resumed.Journal.Inquiries));

        var carriedView = world.Inquiry("tushan_qingzhi")!;
        Assert.True(carriedView.CarriedOver);
        Assert.False(carriedView.Present);
        Assert.False(carriedView.Arrived);

        // B1 仓库进货也算真实到货；提货卖出后若无真实库存，到货提醒立刻消失。
        world.Store("warehouse_buy", $"single:{kept.Code}", 1, false);
        var inWarehouse = world.Inquiry("tushan_qingzhi")!;
        Assert.True(inWarehouse.Arrived);
        Assert.Equal(1, inWarehouse.Warehouse);

        world.Store("warehouse_take", $"single:{kept.Code}", 1, false);
        Assert.True(world.Inquiry("tushan_qingzhi")!.Arrived);
        Assert.Equal(1, world.Inquiry("tushan_qingzhi")!.Available);

        world.ConfirmSingle(world.QuoteSingle(SingleAction.Sell, kept.Code, 1));
        Assert.False(world.Inquiry("tushan_qingzhi")!.Arrived);
        Assert.Empty(world.ArrivedInquiries());

        // 重新买卡上架，到店后真实可交货，成交后次日清空。
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, kept.Code, 1));
        world.ListSingle(3, kept.Code, DisplayTier.Market);
        Assert.True(world.Inquiry("tushan_qingzhi")!.Arrived);
        Assert.False(world.Inquiry("tushan_qingzhi")!.ReadyToDeliver);
        world.MoveTo("shop");
        Assert.True(world.Inquiry("tushan_qingzhi")!.ReadyToDeliver);
        world.SellDisplayed(3, "tushan_qingzhi");
        Assert.True(world.Inquiry("tushan_qingzhi")!.Fulfilled);
        Assert.Empty(world.NextDay().Journal.Inquiries);
    }

    [Fact]
    public void CrossDayUnfulfilledInquirySettlesAutomaticallyWhenRestockedAndCustomerReturns()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("shop");
        world.WaitUntilNextPeriod();
        var shiori = world.Inquiry("shiori")!;
        world.RememberInquiry("shiori", shiori.Item.Code);
        Assert.Empty(world.ArrivedInquiries());

        // 第 2 天上午进货上架，下午白栞到店后自动营业认可并完成跨日求购。
        world.NextDay();
        Assert.True(world.Inquiry("shiori")!.CarriedOver);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, shiori.Item.Code, 1));
        world.ListSingle(5, shiori.Item.Code, DisplayTier.Market);
        Assert.True(world.Inquiry("shiori")!.Arrived);
        Assert.False(world.Inquiry("shiori")!.Present);

        world.MoveTo("shop");
        world.WaitUntilNextPeriod();
        world.SetDisplayOpen(true);
        Assert.Equal(shiori.Item.Code, world.Shoppers().Single(c => c.Id == "shiori").Choice!.Code);
        int beforeDp = world.Current!.Dp;
        long beforeWallet = world.Current.Wallets["shiori"];
        world.WaitUntilNextPeriod();

        var after = world.Resume(player.Id);
        var sale = Assert.Single(after.Journal.Today, e => e.Buyer == "shiori" && e.Price > 0);
        Assert.Equal((5, shiori.Item.Code, ShopOutcome.Auto), (sale.Slot, sale.Code, sale.Outcome));
        Assert.Equal(beforeDp + sale.Price, after.Dp);
        Assert.Equal(beforeWallet - sale.Price, after.Wallets["shiori"]);
        Assert.True(world.Inquiry("shiori")!.Fulfilled);
        Assert.Empty(world.NextDay().Journal.Inquiries);
    }

    [Fact]
    public void ConfirmCheckoutRechecksPresenceBudgetStockAndHandlesCrossDayMinutes()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("shop");
        var collector = world.Inquiry("harbor_collector")!;
        var qingzhi = world.Inquiry("tushan_qingzhi")!;
        world.RememberInquiry(collector.Item.Buyer, collector.Item.Code);
        world.RememberInquiry(qingzhi.Item.Buyer, qingzhi.Item.Code);

        // 第 1 天 UR 溢价高于集卡客预算时拒绝交付，调回市价才允许。
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, collector.Item.Code, 1));
        world.ListSingle(1, collector.Item.Code, DisplayTier.Premium);
        Assert.False(world.Inquiry("harbor_collector")!.ReadyToDeliver);
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1, "harbor_collector"));

        // 明确指定不在场买家或无需求的买家必须拒绝。
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1, "shiori"));
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1, "tushan_qingzhi"));

        // 顾客离场后确认交货必须复查在场并拒绝。
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, qingzhi.Item.Code, 1));
        world.ListSingle(2, qingzhi.Item.Code, DisplayTier.Market);
        world.WaitUntilNextPeriod();
        Assert.False(world.Inquiry("tushan_qingzhi")!.Present);
        Assert.Throws<CampaignException>(() => world.SellDisplayed(2, "tushan_qingzhi"));

        // 第 1 天 18:00 记下绯樱需求，跨到第 6 天（周六）09:00 交付（成交时刻早于记录时刻），读档校验通过。
        world.WaitUntilNextPeriod();
        var feiying = world.Inquiry("tushan_feiying")!;
        Assert.Equal(1080, feiying.Item.Minute);
        world.RememberInquiry("tushan_feiying", feiying.Item.Code);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, feiying.Item.Code, 1));
        world.ListSingle(3, feiying.Item.Code, DisplayTier.Market);

        for (int day = 1; day < 6; day++) world.NextDay();
        Assert.Equal(6, world.Current!.Day);
        Assert.Equal(540, world.Current.Clock.Minute);
        world.MoveTo("shop");
        Assert.True(world.Inquiry("tushan_feiying")!.ReadyToDeliver);
        world.SellDisplayed(3, "tushan_feiying");
        var reloaded = world.Resume(player.Id);
        Assert.Contains(reloaded.Journal.Today, row => row.Buyer == "tushan_feiying" && row.Code == feiying.Item.Code && row.Minute == 540);
    }

    [Fact]
    public void TamperedMultiInquirySaveIsRejected()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        world.MoveTo("shop");
        var collector = world.Inquiry("harbor_collector")!;
        world.RememberInquiry(collector.Item.Buyer, collector.Item.Code);

        string file = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        string original = File.ReadAllText(file);

        // 同一买家重复记录需求应被读档拒绝。
        var duplicate = JsonNode.Parse(original)!;
        var list = duplicate["Profile"]!["Journal"]!["Inquiries"]!.AsArray();
        list.Add(list[0]!.DeepClone());
        File.WriteAllText(file, duplicate.ToJsonString());
        Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);

        // 未来日期的求购记录应被读档拒绝。
        var future = JsonNode.Parse(original)!;
        future["Profile"]!["Journal"]!["Inquiries"]![0]!["Day"] = player.Day + 1;
        File.WriteAllText(file, future.ToJsonString());
        Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
    }

    [Fact]
    public void UnspecifiedCheckoutPrefersAffordableInquirerFallsBackToCounterAndSupportsExplicitCounter()
    {
        // 1) 询价人在场但钱包被房租占用买不起时，显式指定该买家仍拒绝，未指定买家允许按原始柜台匿名价成交。
        var game = StartDay();
        Do(game, "district_wait");
        Do(game, "district_move", "shop");
        Do(game, "district_inquiry", "shiori");
        int code = game.Singles!.Inquiries.Single(v => v.Item.Buyer == "shiori").Item.Code;
        Do(game, "single_inquiry", $"{code}:shiori");
        Do(game, "single_buy", $"1:{code}");
        Do(game, "single_confirm", "0:");
        Do(game, "single_list", $"1:{code}");
        Do(game, "back");

        Do(game, "district_move", "apartment");
        game.ChangeLease(game.Revision, "housing_invite", "shiori", 202, 1190);
        Do(game, "district_move", "shop");
        Do(game, "shop");
        Do(game, "singles");

        var shelfEntry = Assert.Single(game.Singles!.Display.ShelfFor(game.Current!));
        Assert.True(shelfEntry.CanSell);
        Assert.Equal("", shelfEntry.Buyer);
        Assert.False(Assert.Single(game.Singles.Display.Shelf(game.Current!, "shiori")).CanSell);
        Reject(game, "intent", "single_checkout", "1:shiori");

        long shioriWallet = game.Current!.Wallets["shiori"];
        Do(game, "single_checkout", "1:");
        Assert.Equal("", game.Singles.Display.Pending!.Buyer);
        Do(game, "single_confirm");
        Assert.Equal(shioriWallet, game.Current!.Wallets["shiori"]);
        Assert.Equal("", Assert.Single(game.Current.Journal.Today).Buyer);
        Assert.False(game.Singles.Inquiries.Single(v => v.Item.Buyer == "shiori").Fulfilled);

        // 2) 询价人买得起时：未指定买家优先成交买得起的询价人；显式传 @counter 则按原始 DisplayOffer 匿名展示与结算。
        var counterDir = Path.Combine(ProfileRoot, "counter");
        Directory.CreateDirectory(counterDir);
        var counterGame = new Prologue(Pack, Cards, counterDir);
        Do(counterGame, "new");
        Do(counterGame, "register", "店主", "genderless");
        Do(counterGame, "skip");
        Do(counterGame, "choose", Pack.Decks[0].Id);
        Do(counterGame, "skip");
        Do(counterGame, "district_move", "shop");
        Do(counterGame, "district_inquiry", "tushan_qingzhi");
        int qingzhiCode = counterGame.Singles!.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Item.Code;
        Do(counterGame, "single_inquiry", $"{qingzhiCode}:tushan_qingzhi");
        Do(counterGame, "single_buy", $"1:{qingzhiCode}");
        Do(counterGame, "single_confirm", "0:");
        Do(counterGame, "single_list", $"1:{qingzhiCode}");

        // 默认无买家时匹配涂山清芷；若当日匿名柜台预算仅为市价，调为溢价后 @counter 按原始 DisplayOffer 不可售而清芷可售。
        var defaultSlot = Assert.Single(counterGame.Singles.Display.ShelfFor(counterGame.Current!));
        Assert.Equal("tushan_qingzhi", defaultSlot.Buyer);
        var rawOffer = CardShowcase.ListedOffers(counterGame.Current!)[qingzhiCode];
        if (rawOffer.Budget == rawOffer.Market)
        {
            Do(counterGame, "single_premium", "1:");
            Assert.True(Assert.Single(counterGame.Singles.Display.Shelf(counterGame.Current!)).CanSell);
            Assert.False(Assert.Single(counterGame.Singles.Display.Shelf(counterGame.Current!, DisplayCounter.CounterBuyer)).CanSell);
            Reject(counterGame, "intent", "single_checkout", $"1:{DisplayCounter.CounterBuyer}");
            Do(counterGame, "single_market", "1:");
        }
        long qingzhiWallet = counterGame.Current!.Wallets["tushan_qingzhi"];
        Assert.True(Assert.Single(counterGame.Singles.Display.Shelf(counterGame.Current!, DisplayCounter.CounterBuyer)).CanSell);
        Do(counterGame, "single_checkout", $"1:{DisplayCounter.CounterBuyer}");
        Assert.Equal("", counterGame.Singles.Display.Pending!.Buyer);
        Do(counterGame, "single_confirm");
        Assert.Equal(qingzhiWallet, counterGame.Current!.Wallets["tushan_qingzhi"]);
        Assert.Equal("", Assert.Single(counterGame.Current.Journal.Today).Buyer);
        Assert.False(counterGame.Singles.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Fulfilled);
    }

    [Fact]
    public void OuterShopInquiriesDeductUnsavedStoryDraftAndRecoverAfterUndo()
    {
        var lobby = NewLobby();
        lobby.Act(lobby.Revision, "enter");
        lobby.Act(lobby.Revision, "new");
        while (lobby.Area == Area.Conversation) lobby.Act(lobby.Revision, "advance");
        lobby.Act(lobby.Revision, "register", "店主", "genderless");
        lobby.Act(lobby.Revision, "skip");
        lobby.Act(lobby.Revision, "choose", Pack.Decks[0].Id);
        lobby.Act(lobby.Revision, "skip");

        lobby.Act(lobby.Revision, "district_move", "shop");
        lobby.Act(lobby.Revision, "district_inquiry", "tushan_qingzhi");
        int qingzhiCode = lobby.Story.Singles!.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Item.Code;
        int collectorCode = lobby.Story.Singles.Inquiries.Single(v => v.Item.Buyer == "harbor_collector").Item.Code;
        lobby.Act(lobby.Revision, "single_inquiry", $"{qingzhiCode}:tushan_qingzhi");
        lobby.Act(lobby.Revision, "single_inquiry", $"{collectorCode}:harbor_collector");
        lobby.Act(lobby.Revision, "single_buy", $"1:{qingzhiCode}");
        lobby.Act(lobby.Revision, "single_confirm", "0:");
        lobby.Act(lobby.Revision, "single_buy", $"1:{collectorCode}");
        lobby.Act(lobby.Revision, "single_confirm", "0:");
        lobby.Act(lobby.Revision, "back");

        Assert.Equal(2, lobby.ShopInquiries.Count(v => v.Arrived));
        Assert.Equal(2, lobby.Story.ShopInquiries.Count(v => v.Arrived));

        // 唯一副本放入未保存副卡组草稿后，外层 FrontDesk / Prologue 与店内的可用量和到货状态一致归零。
        lobby.Act(lobby.Revision, "challenge");
        lobby.Act(lobby.Revision, "personal_route");
        lobby.Act(lobby.Revision, "edit_story");
        var draft = lobby.Workshop.Current!;
        Assert.Null(lobby.Workshop.Edit(draft.Revision, "add", qingzhiCode, "side", ""));
        lobby.Act(lobby.Revision, "back");
        lobby.Act(lobby.Revision, "back");

        var outer = lobby.ShopInquiries.Single(v => v.Item.Buyer == "tushan_qingzhi");
        Assert.Equal((0, false), (outer.Available, outer.Arrived));
        Assert.Equal((0, false), (lobby.Story.ShopInquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Available,
            lobby.Story.ShopInquiries.Single(v => v.Item.Buyer == "tushan_qingzhi").Arrived));
        Assert.Equal("harbor_collector", Assert.Single(lobby.Story.ArrivedInquiries).Item.Buyer);

        lobby.Act(lobby.Revision, "district_inquiry", "");
        Assert.Equal("harbor_collector", lobby.Story.Singles!.SelectedInquiry);
        var inner = lobby.Story.Singles.Inquiries.Single(v => v.Item.Buyer == "tushan_qingzhi");
        Assert.Equal((0, false), (inner.Available, inner.Arrived));
        lobby.Act(lobby.Revision, "back");

        // 撤销副卡组草稿改动后，到货提醒立即恢复。
        lobby.Act(lobby.Revision, "challenge");
        lobby.Act(lobby.Revision, "personal_route");
        lobby.Act(lobby.Revision, "edit_story");
        Assert.Null(lobby.Workshop.Edit(draft.Revision, "undo", 0, "", ""));
        lobby.Act(lobby.Revision, "back");
        lobby.Act(lobby.Revision, "back");

        var restored = lobby.ShopInquiries.Single(v => v.Item.Buyer == "tushan_qingzhi");
        Assert.Equal((1, true), (restored.Available, restored.Arrived));
        Assert.Equal(2, lobby.Story.ArrivedInquiries.Length);
    }
}
