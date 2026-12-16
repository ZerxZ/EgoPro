using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class PersonalBoxTests : StarCityCase
{
    [Fact]
    public void BuiltInFreeDecksCanBeSoldAndUnboxedWithoutChangingStarterDeals()
    {
        var pack = Pack with { StartingDp = Pack.Retail.Sum(p => p.Standard + p.Cost) };
        var world = new Campaign(pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        string[] ids = ["ego_resonance", "starlight_aria", "vanguard_leon"];
        foreach (string id in ids)
        {
            Assert.Equal("error.deck", Assert.Throws<CampaignException>(() =>
                world.Create("夕", EraGender.Male, id)).Key);
            world.TradeDeck(id, RetailAction.Restock);
            world.TradeDeck(id, RetailAction.Standard);
            var sold = world.TradeDeck(id, RetailAction.Sell);
            Assert.Equal(1, sold.Retail.For(id).Sold);
            world.ConfirmBox(world.QuoteBox(id, false));
        }
        Assert.Empty(world.Current!.LooseCards());

        var retired = new Campaign(pack with { Retail = [] }, ProfileRoot);
        var loaded = retired.Resume(player.Id);
        Assert.Equal(pack.Decks[0].Id, loaded.DeckId);
        Assert.Equal(pack.Decks[0].RivalDeckIds, pack.Rivals.Select(rival => loaded.RivalDecks[rival.Id]));
        foreach (string id in ids)
        {
            Assert.Throws<CampaignException>(() => retired.QuoteBox(id, false));
            retired.ConfirmBox(retired.QuoteBox(id, true));
        }
        var restored = retired.Resume(player.Id);
        Assert.Equal(3, restored.Retail.Lines.Sum(line => line.Sold));
        var expected = pack.FreeDecks.Where(deck => ids.Contains(deck.Id)).SelectMany(d => d.Main.Concat(d.Extra));
        Assert.Equal(expected.CountBy(code => code).OrderBy(p => p.Key), restored.LooseCards().OrderBy(p => p.Key));
    }

    [Fact]
    public void UnregisteredFreeDeckCannotBecomeAStoreProduct()
    {
        var source = Pack.FreeDecks[0];
        var outside = new Deck("custom_recipe", source.Name, source.Tag, source.Description,
            source.Accent, source.Cover, source.Main, source.Extra, []);
        var pack = Pack with { FreeDecks = [.. Pack.FreeDecks, outside] };
        var world = new Campaign(pack, ProfileRoot);
        world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        Assert.Throws<CampaignException>(() => world.QuoteBox(outside.Id, false));
        var forged = pack with { Retail = [new RetailProduct(outside.Id, 1, 2, 3)] };
        Assert.Equal("error.pack", Assert.Throws<CampaignException>(() => new Campaign(forged, ProfileRoot)).Key);
    }

    [Fact]
    public void SealedBoxDoesNotFillTheDraftUntilOpenedAndSaved()
    {
        var story = StartDay();
        Do(story, "challenge");
        Do(story, "personal_route");
        var table = story.Table!;
        var draft = table.EditPersonal();
        const int missing = 90000316;
        Assert.Null(draft.Edit("add", missing, "side"));
        StoryStock Stock() => StoryStock.For(story.ActiveDeck, story.Current!, draft);
        Assert.Equal(1, Stock().Shortage);
        Do(story, "shop_box", "lyra_magica");
        Do(story, "buy_box");
        Reject(story, "intent", "select_product", "chrono_dragon");
        Reject(story, "intent", "shop_boxes");
        Do(story, "back");
        Assert.Empty(story.Current!.Boxes);
        Do(story, "buy_box");
        Do(story, "confirm_trade");
        Assert.Equal(200, story.Current!.Dp);
        Assert.Equal(1, Assert.Single(story.Current.Boxes).Sealed);
        Assert.Equal(1, Stock().Shortage);
        Reject(story, "dp", "buy_box");
        Reject(story, "intent", "sell_box");
        Do(story, "open_box");
        Do(story, "back");
        Assert.Equal(1, Stock().Shortage);
        Do(story, "open_box");
        long old = story.Revision;
        Do(story, "confirm_trade");
        Reject(story, "stale", "confirm_trade", revision: old);
        Reject(story, "intent", "open_box");
        Do(story, "back");
        Assert.Equal(Page.Challenge, story.Screen);
        var player = story.Current!;
        Assert.Empty(player.Retail.Lines);
        Assert.Equal(200, player.Dp);
        Assert.True(Stock().CanPlay);
        var recipe = Pack.Decks.Single(d => d.Id == "lyra_magica");
        Assert.Equal(recipe.Main.Concat(recipe.Extra).Order(), player.LooseCards()
            .SelectMany(c => Enumerable.Repeat(c.Key, c.Value)).Order());
        Assert.Same(table, story.Table);
        table.SavePersonal(draft);
        var other = NewGame();
        Do(other, "resume", player.Id.ToString("N"));
        Assert.Equal(missing, Assert.Single(other.Current!.StoryDeck!.Side));
        Assert.Equal(player.LooseCards(), other.Current.LooseCards());
    }

    [Fact]
    public void DelistedBoxesCanStillOpenButQuotesCannotMoveBetweenOwners()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var first = world.Create("晴", EraGender.Female, "astral_mecha");
        var quote = world.QuoteBox("chrono_dragon", false);
        var second = world.Create("雨", EraGender.Female, "lyra_magica");
        Assert.Throws<CampaignException>(() => world.ConfirmBox(quote));
        world.Resume(first.Id);
        world.ConfirmBox(quote);
        var delisted = new Campaign(Pack with { Retail = [] }, ProfileRoot);
        delisted.Resume(first.Id);
        Assert.Throws<CampaignException>(() => delisted.QuoteBox("chrono_dragon", false));
        var opened = delisted.ConfirmBox(delisted.QuoteBox("chrono_dragon", true));
        Assert.Equal(1, Assert.Single(opened.Boxes).Opened);
        Assert.Empty(delisted.Resume(second.Id).Boxes);
    }

    [Fact]
    public void ProductSwitchAndRecentSourcesRemainSeparate()
    {
        var story = StartDay();
        Do(story, "shop");
        Do(story, "select_pack", "astral_pack");
        Do(story, "buy_pack");
        Assert.Equal(120, story.Counter!.Quote!.Price);
        Reject(story, "intent", "select_pack", "starter_pack");
        Do(story, "store_pack");
        Do(story, "select_pack", "starter_pack");
        Reject(story, "intent", "unseal");
        Do(story, "select_pack", "astral_pack");
        Do(story, "unseal");
        Do(story, "open_pack");
        var receipt = Assert.Single(story.Current!.Supplements).Inventory.Last!;
        Assert.Equal(4, receipt.Pulls.Length);
        Assert.Equal(receipt.Pulls.Select(p => p.Code).Distinct(), story.Current.RecentCards());
        Do(story, "back");
        Do(story, "retail");
        Do(story, "personal_boxes");
        Do(story, "buy_box");
        Do(story, "confirm_trade");
        Do(story, "open_box");
        Do(story, "confirm_trade");
        Do(story, "back");
        Do(story, "receipt");
        var after = story.Current!;
        Assert.Equal(receipt.Id, story.Counter.Stock(after).Last!.Id);
        Assert.Equal(48, after.LooseCards().Values.Sum());
        Assert.Equal(100, after.Dp);
        Assert.Empty(after.Retail.Lines);
    }
}
