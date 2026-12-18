using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShopHoursTests : StarCityCase
{
    [Fact]
    public void OvernightReportUsesActualRentAndCardsWithoutPredictingIncomeOrRepricingHistory()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var start = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "shiori", 204);
        world.MoveTo("shop");
        world.Visit("shop");
        world.BuySealedBooster();
        var today = ShopStatement.Read(world.Current!, false)!;
        Assert.Equal((0L, -80L, 200L, 120L), (today.Rent, today.Cards, today.Other, today.Change));
        Assert.Null(ShopStatement.Read(world.Current!, true));
        world.NextDay();
        var day = world.Resume(start.Id);
        var yesterday = ShopStatement.Read(day, true)!;
        Assert.Equal((600, 735, 15L, 135L), (yesterday.Opening, yesterday.Closing, yesterday.Rent, yesterday.Change));
        Assert.Equal(0, ShopStatement.Read(day, false)!.Change);
        world.OpenBooster(true, i => Cards[i].Name);
        Assert.Equal(0, ShopStatement.Read(world.Current!, false)!.Change);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, 90000313, 1));
        Assert.Equal(yesterday, ShopStatement.Read(world.Current!, true));
        Assert.True(ShopStatement.Read(world.Current!, false)!.Cards < 0);
    }

    [Fact]
    public void CustomerForecastSkipsTheSeatReservedForTomorrowAndNeverCreatesAnOrder()
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        Assert.Equal((1, 840), world.NextShopVisit("shiori"));
        world.BookPractice(840);
        Assert.Equal((2, 840), world.NextShopVisit("shiori"));
        world.WaitUntilNextPeriod();
        world.WaitUntilNextPeriod();
        world.BookPractice("next_840");
        Assert.Equal((3, 840), world.NextShopVisit("shiori"));
        Assert.Empty(world.Current!.Journal.Today);
        Assert.Null(world.Current.Journal.Inquiry);
        Assert.Null(world.NextShopVisit("unknown"));
    }

    private Campaign Open(params int[] codes)
    {
        var world = new Campaign(Pack, ProfileRoot);
        world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        foreach (var group in codes.GroupBy(c => c))
            world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, group.Key, group.Count()));
        world.ListSingles(codes.GroupBy(c => c).Select(g => new DisplayLine(g.Key, g.Count())).ToArray());
        return world;
    }

    [Fact]
    public void OneShiftUsesLiveStockAndTheBalanceOfEachVisitor()
    {
        var world = Open(90000313, 90000305, 90000304, 90000317);
        var original = world.Current!;
        world.SetDisplayOpen(true);
        world.MoveTo("shop");
        var preview = world.Shoppers();
        Assert.Equal(90000305, preview.Single(c => c.Id == "harbor_collector").Choice!.Code);
        Assert.Equal(90000304, preview.Single(c => c.Id == "tushan_qingzhi").Choice!.Code);
        Assert.Empty(world.Resume(original.Id).Journal.Today);
        using (File.Open(Path.Combine(ProfileRoot, $"{original.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(world.WaitUntilNextPeriod);
        Assert.Equal(original.Dp, world.Current!.Dp);
        Assert.Equal(540, world.Current.Clock.Minute);
        Assert.Empty(world.Current.Journal.Today);
        world.WaitUntilNextPeriod();
        var after = world.Resume(original.Id);
        Assert.Equal(original.Dp + 228, after.Dp);
        Assert.Equal(original.Wallets["harbor_collector"] - 180, after.Wallets["harbor_collector"]);
        Assert.Equal(original.Wallets["tushan_qingzhi"] - 48, after.Wallets["tushan_qingzhi"]);
        Assert.Equal(2, after.Showcase.Slots.Length);
        Assert.Contains(after.Journal.Today, e => e is { Buyer: "harbor_collector", Code: 90000305, Price: 180 });
        Assert.Contains(after.Journal.Today, e => e is { Buyer: "tushan_qingzhi", Code: 90000304, Price: 48 });
        Assert.Equal(60, world.Shoppers().Single(s => s.Id == "harbor_collector").Remaining);
        world.WaitUntilNextPeriod();
        var paid = world.Current!.Journal.Today.Where(e => e.Buyer == "harbor_collector").Sum(e => e.Price);
        Assert.InRange(paid, 180, 240);
        var closing = world.Current;
        world.SetDisplayOpen(false);
        var next = world.NextDay();
        Assert.Equal(closing.Dp, next.Dp);
        Assert.Equal(closing.Journal.Today, next.Journal.Yesterday);
        Assert.Empty(next.Journal.Today);
        Assert.Empty(next.Buybacks);
    }

    [Fact]
    public void RepricingBeforeClosingReplacesThePreviewWithoutReservingMoneyOrCards()
    {
        var world = Open(90000305);
        world.SetDisplayOpen(true);
        Assert.Single(world.Shoppers(), customer => customer.Choice != null);
        var before = world.Current!;
        world.PriceDisplayed(1, DisplayTier.Premium);
        Assert.All(world.Shoppers(), c => Assert.Equal(ShopOutcome.Budget, c.Status));
        world.WaitUntilNextPeriod();
        var after = world.Resume(before.Id);
        Assert.Equal(before.Dp, after.Dp);
        Assert.Equal(207, Assert.Single(after.Showcase.Slots).Price);
        Assert.Empty(after.Journal.Collection);
        Assert.All(after.Journal.Today, row => Assert.Equal(ShopOutcome.Budget, row.Outcome));
    }

    [Fact]
    public void RestProcessesRemainingVisitsOnceAndResetsConsent()
    {
        var world = Open(90000313, 90000313, 90000314);
        world.SellDisplayed(1);
        world.SetDisplayOpen(true);
        var after = world.NextDay();
        Assert.False(after.Journal.Open);
        Assert.Equal(2, after.Showcase.Sold);
        Assert.Single(after.Showcase.Slots);
        Assert.Single(after.Journal.Collection);
        Assert.Single(after.Journal.Yesterday, row => row.Outcome == ShopOutcome.Manual);
        Assert.Single(after.Journal.Yesterday, row => row.Outcome == ShopOutcome.Auto);
        Assert.Contains(after.Journal.Yesterday, row => row.Minute == 1080 && row.Outcome == ShopOutcome.Served);
        Assert.Equal(after.Dp, world.Resume(after.Id).Dp);
        Assert.Equal(after.Dp, world.NextDay().Dp);
        Assert.Empty(world.Current!.Journal.Yesterday);
    }

    [Fact]
    public void RivalLooksForCardsFromTheirAssignedDeckAndSkipsTheFourthCopy()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("店主", EraGender.Genderless, Pack.Decks[0].Id);
        var deck = Pack.Decks.Single(d => d.Id == player.RivalDecks["hayate"]);
        int wanted = Pack.SinglePrices.First(p => p.Rarity == "R" && deck.Main.Contains(p.Code)).Code;
        int other = Pack.SinglePrices.First(p => p.Rarity == "N" && !deck.Main.Contains(p.Code)).Code;
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, wanted, 4));
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, other, 1));
        world.ListSingles([new(other, 1), new(wanted, 4)]);
        var customers = new ShopCustomers(Pack);
        player = world.Current! with { Journal = ShopJournal.Empty with { Open = true } };
        for (int day = 1; day <= 4; day++)
        {
            player = customers.Serve(player with { Day = day, Journal = player.Journal with { Today = [] } }, ["hayate"]);
            Assert.Equal(day < 4 ? wanted : other, Assert.Single(player.Journal.Today).Code);
        }
        Assert.Equal(3, player.Journal.Collection.Single(c => c.Code == wanted).Count);
    }

    [Fact]
    public void JournalCannotBypassPendingConfirmationOrInventPayments()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "singles");
        Do(story, "single_buy", "1:90000313");
        Reject(story, "intent", "shop_open");
        Do(story, "single_confirm");
        Do(story, "single_list_batch", "90000313:1");
        Do(story, "shop_open");
        Do(story, "shop_journal");
        Do(story, "back");
        Do(story, "back");
        Do(story, "district_wait");
        var profile = story.Current!;
        var file = Path.Combine(ProfileRoot, $"{profile.Id:N}.json");
        var json = JsonNode.Parse(File.ReadAllText(file))!;
        var row = json["Profile"]!["Journal"]!["Today"]!.AsArray().First(r => (int)r!["Price"]! > 0)!;
        row["Price"] = 9999;
        File.WriteAllText(file, json.ToJsonString());
        Reject(NewGame(), "profile", "resume", profile.Id.ToString("N"));
    }
}
