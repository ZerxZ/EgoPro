using System.Text.Json.Nodes;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ShowcaseTests : StarCityCase
{
    private const int Target = 90000313;

    private static StoryPack Priced(int market = 20) => Pack with
    {
        SinglePrices = Pack.BaseCardCodes.Select(code => new SinglePrice(code, "N", market, 2)).ToArray()
    };

    private Campaign Start(int copies)
    {
        var world = new Campaign(Priced(), ProfileRoot, StreetTable.BuildPool(Cards));
        world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, Target, copies));
        return world;
    }

    [Fact]
    public void OnDisplayCardsAreNotAvailableToTheSupplierOrTheSavedDeck()
    {
        var world = Start(2);
        Assert.Throws<CampaignException>(() => world.ListSingle(1, 90000301, DisplayTier.Market));
        Assert.Throws<CampaignException>(() => world.ListSingle(Showcase.Capacity + 1, Target, DisplayTier.Market));
        var stale = world.QuoteSingle(SingleAction.Sell, Target, 2);
        var listed = world.ListSingle(3, Target, DisplayTier.Low);
        Assert.Equal(1, world.SingleAvailability(Target).Available);
        Assert.Throws<CampaignException>(() => world.ConfirmSingle(stale));
        Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Sell, Target, 2));
        Assert.Throws<CampaignException>(() => world.ListSingle(3, Target, DisplayTier.Market));
        var draft = new DeckDraft(StoryStock.Recipe(Pack.Decks[0], listed), world.StoryCards);
        Assert.Null(draft.Edit("add", Target, "main"));
        Assert.Null(draft.Edit("add", Target, "side"));
        Assert.Equal("error.story_missing", Assert.Throws<CampaignException>(() => world.SaveStoryDeck(listed.Id, draft)).Key);
        world.UnlistSingle(3);
        world.SaveStoryDeck(listed.Id, draft);
        Assert.Throws<CampaignException>(() => world.ListSingle(2, Target, DisplayTier.Low));
        Assert.Throws<CampaignException>(() => world.ListSingles([new(Target, 1)]));
        Assert.NotNull(world.Resume(listed.Id).StoryDeck);
        Assert.Equal(new SingleAvailability(2, 2), world.SingleAvailability(Target));
    }

    [Fact]
    public void FullShelfSurvivesReloadAndRefillsTheFirstHoleWithoutPartialWrites()
    {
        var world = Start(1);
        world.AddTestFunds();
        var player = world.ConfirmSingle(world.QuoteSingle(SingleAction.Buy, Target, 999));
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.ListSingles([new(Target, 999)]));
        Assert.Empty(world.Current!.Showcase.Slots);
        Assert.Equal(1000, world.SingleAvailability(Target).Available);

        Assert.Equal(1, world.ListSingles([new(Target, 999)]));
        var shelf = world.Resume(player.Id).Showcase;
        Assert.Equal(Enumerable.Range(1, 999), shelf.Slots.Select(card => card.Slot));
        Assert.Equal("error.limit", Assert.Throws<CampaignException>(() => world.ListSingles([new(Target, 1)])).Key);
        Assert.Equal(1, world.SingleAvailability(Target).Available);
        world.UnlistSingle(412);
        Assert.Equal("error.limit", Assert.Throws<CampaignException>(() => world.ListSingles([new(Target, 2)])).Key);
        Assert.Equal(2, world.SingleAvailability(Target).Available);
        Assert.Equal(412, world.ListSingles([new(Target, 1)]));
        var sold = world.SellDisplayed(999);
        Assert.Equal(player.Dp + 20, sold.Dp);
        Assert.Throws<CampaignException>(() => world.SellDisplayed(412));
        Assert.Equal(998, world.Resume(player.Id).Showcase.Slots.Length);
    }

    [Fact]
    public void DuplicateDisplaysShareOneBuyerAcrossSlotsAndDays()
    {
        var world = Start(3);
        var offer = world.DisplayOffer(Target);
        Assert.Equal((18, 20, 23, 20, false), (offer.Low, offer.Market, offer.Premium, offer.Budget, offer.Served));
        world.ListSingle(1, Target, DisplayTier.Premium);
        world.ListSingle(2, Target, DisplayTier.Premium);
        world.ListSingle(3, Target, DisplayTier.Low);
        Assert.Empty(world.Current!.LooseCards());
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1));
        world.PriceDisplayed(1, DisplayTier.Market);
        var paid = world.SellDisplayed(1);
        Assert.Equal(560, paid.Dp);
        Assert.Equal(2, paid.Showcase.Slots.Length);
        Assert.Empty(paid.Buybacks);
        Assert.Empty(paid.Retail.Lines);
        Assert.Empty(paid.LooseCards());
        world.UnlistSingle(3);
        world.ListSingle(1, Target, DisplayTier.Low);
        world.Resume(paid.Id);
        Assert.True(world.DisplayOffer(Target).Served);
        Assert.Throws<CampaignException>(() => world.SellDisplayed(1));
        world.NextDay();
        Assert.False(world.DisplayOffer(Target).Served);
        Assert.Equal(23, world.DisplayOffer(Target).Budget);
        world.SellDisplayed(2);
        var restored = world.Resume(paid.Id);
        Assert.Equal((583, 2L, 43L), (restored.Dp, restored.Showcase.Sold, restored.Showcase.Revenue));
        Assert.Equal(new DisplaySale(Target, 2, 43, 2), Assert.Single(restored.Showcase.Sales));
        Assert.Equal(1, Assert.Single(restored.Showcase.Slots).Slot);
    }

    [Fact]
    public void ChangingCatalogPriceCannotRevalueListedCardsOrDuplicateAnOpenedCard()
    {
        var world = Start(1);
        var player = world.OpenBooster(false, code => Cards[code].Name);
        int code = player.Inventory.Last!.Pulls[0].Code;
        int held = player.LooseCards()[code];
        var displayed = world.ListSingle(1, code, DisplayTier.Low);
        Assert.Same(player.Inventory, displayed.Inventory);
        var changed = new Campaign(Priced(500), ProfileRoot);
        changed.Resume(player.Id);
        Assert.Equal(20, changed.DisplayOffer(code).Market);
        var repriced = changed.PriceDisplayed(1, DisplayTier.Market);
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => changed.SellDisplayed(1));
        Assert.Equal(repriced.Dp, changed.Current!.Dp);
        Assert.Single(changed.Current.Showcase.Slots);
        var sold = changed.SellDisplayed(1);
        Assert.Same(repriced.Inventory, sold.Inventory);
        Assert.Equal(repriced.Dp + 20, sold.Dp);
        Assert.Equal(500, changed.DisplayOffer(code).Market);
        Assert.True(changed.DisplayOffer(code).Served);
        Assert.Equal(held - 1, changed.Resume(player.Id).LooseCards().GetValueOrDefault(code));
    }

    [Fact]
    public void TamperedShowcaseCannotInventCardsRevenueOrAnotherDailyBuyer()
    {
        var world = Start(2);
        world.ListSingle(1, Target, DisplayTier.Market);
        world.ListSingle(2, Target, DisplayTier.Market);
        var player = world.SellDisplayed(2);
        string path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        string original = File.ReadAllText(path);
        foreach (Action<JsonNode> edit in new Action<JsonNode>[]
        {
            shelf => shelf["Slots"]![0]!["Slot"] = Showcase.Capacity + 1,
            shelf => shelf["Slots"]![0]!["Price"] = 999,
            shelf => shelf["Slots"]![0]!["Code"] = 90000301,
            shelf => shelf["Sales"]![0]!["LastSaleDay"] = 0,
            shelf => shelf["Sold"] = 0,
            shelf => shelf["Revenue"] = 100
        })
        {
            var doc = JsonNode.Parse(original)!;
            edit(doc["Profile"]!["Showcase"]!);
            File.WriteAllText(path, doc.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
        }
    }
}
