using System.Text.Json.Nodes;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class SingleTradeTests : StarCityCase
{
    private const int Target = 90000313;
    private const int Starter = 90000205;
    private const int Extra = 90000317;

    private static StoryPack Priced(int sell = 2) => Pack with
    {
        SinglePrices = Pack.BaseCardCodes.Select(code => new SinglePrice(code, "N", 20, sell)).ToArray()
    };

    private Campaign Start(StoryPack? pack = null)
    {
        var world = new Campaign(pack ?? Priced(), ProfileRoot, StreetTable.BuildPool(Cards));
        world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        return world;
    }

    private static Duelist Trade(Campaign world, SingleAction action, int code, int count, string ticket = "") =>
        world.ConfirmSingle(world.QuoteSingle(action, code, count, ticket));

    [Fact]
    public void ProtectsStartingCopiesSealedProductsAndEverySavedDeckSection()
    {
        var world = Start();
        world.BuySealedBooster();
        world.ConfirmBox(world.QuoteBox("lyra_magica", false));
        Assert.Empty(world.Current!.LooseCards());
        Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Sell, Starter, 1));
        Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Sell, Target, 1));
        Trade(world, SingleAction.Buy, Target, 3);
        Trade(world, SingleAction.Buy, Starter, 1);
        var player = Trade(world, SingleAction.Buy, Extra, 1);
        var draft = new DeckDraft(StoryStock.Recipe(Pack.Decks[0], player), world.StoryCards);
        Assert.Null(draft.Edit("add", Target, "main"));
        Assert.Null(draft.Edit("add", Target, "side"));
        Assert.Null(draft.Edit("add", Extra, "extra"));
        Assert.Null(draft.Edit("add", Starter, "side"));
        world.SaveStoryDeck(player.Id, draft);
        var stock = world.SingleAvailability();
        Assert.Equal(new SingleAvailability(3, 2), stock[Target]);
        Assert.Equal(new SingleAvailability(1, 1), stock[Starter]);
        Assert.Equal(new SingleAvailability(1, 1), stock[Extra]);
        Assert.Equal("error.story_missing", Assert.Throws<CampaignException>(() =>
            world.QuoteSingle(SingleAction.Sell, Target, 2)).Key);
        Trade(world, SingleAction.Sell, Target, 1);
        Assert.NotNull(world.Resume(player.Id).StoryDeck);
        Assert.Equal(0, world.SingleAvailability(Target).Available);
    }

    [Fact]
    public void OldTicketsKeepTheirOwnPricesAndPartialRepurchaseConsumesTheTicket()
    {
        var world = Start();
        Trade(world, SingleAction.Buy, Target, 5);
        var sold = Trade(world, SingleAction.Sell, Target, 3);
        var first = Assert.Single(sold.Buybacks);
        Assert.Equal((506, 3, 2, 1), (sold.Dp, first.Count, first.UnitPrice, first.Day));
        var next = new Campaign(Priced(4), ProfileRoot);
        next.Resume(sold.Id);
        next.NextDay();
        var again = Trade(next, SingleAction.Sell, Target, 1);
        var second = again.Buybacks[1];
        Assert.Equal((4, 2), (second.UnitPrice, second.Day));
        Assert.Throws<CampaignException>(() => next.QuoteSingle(SingleAction.Buyback, Starter, 1, first.Ticket));
        Assert.Throws<CampaignException>(() => next.QuoteSingle(SingleAction.Buyback, Target, 4, first.Ticket));
        var partial = Trade(next, SingleAction.Buyback, Target, 1, first.Ticket);
        Assert.Equal(508, partial.Dp);
        var remaining = partial.Buybacks[0];
        Assert.NotEqual(first.Ticket, remaining.Ticket);
        Assert.Equal((2, 2, 1), (remaining.Count, remaining.UnitPrice, remaining.Day));
        Assert.Throws<CampaignException>(() => next.QuoteSingle(SingleAction.Buyback, Target, 1, first.Ticket));
        var delisted = new Campaign(Pack with { SinglePrices = [] }, ProfileRoot);
        delisted.Resume(sold.Id);
        Assert.Throws<CampaignException>(() => delisted.QuoteSingle(SingleAction.Buy, Target, 1));
        Trade(delisted, SingleAction.Buyback, Target, 2, remaining.Ticket);
        var restored = Trade(delisted, SingleAction.Buyback, Target, 1, second.Ticket);
        Assert.Empty(restored.Buybacks);
        Assert.Equal(500, restored.Dp);
        Assert.Equal(5, restored.LooseCards()[Target]);
    }

    [Fact]
    public void SellingAnOpenedCardDoesNotRewriteTheReceiptOrCreateAnExtraCopy()
    {
        var world = Start();
        var opened = world.OpenBooster(false, id => Cards[id].Name);
        int code = opened.Inventory.Last!.Pulls[0].Code;
        int copies = opened.LooseCards()[code];
        var sold = Trade(world, SingleAction.Sell, code, copies);
        Assert.Same(opened.Inventory, sold.Inventory);
        Assert.DoesNotContain(code, world.Resume(sold.Id).LooseCards().Keys);
        var restored = Trade(world, SingleAction.Buyback, code, copies, Assert.Single(sold.Buybacks).Ticket);
        Assert.Empty(restored.SingleAccounts);
        Assert.Equal(copies, restored.LooseCards()[code]);
        Assert.Equal(opened.Dp, restored.Dp);
    }

    [Fact]
    public void CancelledForgedStaleAndFailedWritesCannotChangeOwnership()
    {
        var world = Start();
        var original = world.Current!;
        foreach (int count in new[] { -1, 0, 1000 })
            Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Buy, Target, count));
        Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Buy, 99999999, 1));
        Assert.Throws<CampaignException>(() => world.QuoteSingle(SingleAction.Buy, Target, 31));
        var cancelled = world.QuoteSingle(SingleAction.Buy, Target, 1);
        world.CancelSingle();
        Assert.Throws<CampaignException>(() => world.ConfirmSingle(cancelled));
        var latest = world.QuoteSingle(SingleAction.Buy, Target, 1);
        Assert.Throws<CampaignException>(() => world.ConfirmSingle(latest with { UnitPrice = 1 }));
        using (File.Open(Path.Combine(ProfileRoot, $"{original.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.ConfirmSingle(latest));
        Assert.Equal(original.Dp, world.Current!.Dp);
        Assert.Empty(world.Current.SingleAccounts);
        var bought = world.ConfirmSingle(latest);
        Assert.Equal(580, bought.Dp);
        Assert.Throws<CampaignException>(() => world.ConfirmSingle(latest));
        var offer = world.QuoteSingle(SingleAction.Sell, Target, 1);
        world.Create("雨", EraGender.Female, Pack.Decks[1].Id);
        Assert.Throws<CampaignException>(() => world.ConfirmSingle(offer));
        Assert.Equal(1, world.Resume(original.Id).LooseCards()[Target]);
    }

    [Fact]
    public void InvalidReceiptsOrNegativeBalancesDoNotLoad()
    {
        var world = Start();
        Trade(world, SingleAction.Buy, Target, 3);
        var sold = Trade(world, SingleAction.Sell, Target, 2);
        var path = Path.Combine(ProfileRoot, $"{sold.Id:N}.json");
        string original = File.ReadAllText(path);
        foreach (Action<JsonNode> edit in new Action<JsonNode>[]
        {
            p => p["Buybacks"]![0]!["Ticket"] = "",
            p => p["Buybacks"]![0]!["UnitPrice"] = 1,
            p => p["Buybacks"]![0]!["Count"] = 1,
            p => p["Buybacks"]![0]!["Day"] = 2,
            p => p["SingleAccounts"]![0]!["Bought"] = 1,
            p => p["SingleAccounts"]![0]!["Code"] = 99999999
        })
        {
            var doc = JsonNode.Parse(original)!;
            edit(doc["Profile"]!);
            File.WriteAllText(path, doc.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(sold.Id)).Key);
        }
    }
}
