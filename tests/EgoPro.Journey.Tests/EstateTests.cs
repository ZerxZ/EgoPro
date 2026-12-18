using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class EstateTests : StarCityCase
{
    [Theory]
    [InlineData(10_000, false)]
    [InlineData(100_000, true)]
    [InlineData(1_000_000, false)]
    public void ContractUsesOneOpeningBalanceAndNeverRegrantsIt(int cash, bool skip)
    {
        var game = new Prologue(LivePack, Cards, ProfileRoot);
        Do(game, "new");
        Assert.Equal(10_000, game.Registration.Cash);
        Assert.Equal([10_000, 100_000, 1_000_000], LivePack.CashChoices);
        var choice = new Registration(" 海风公寓 ", "潮汐铺", cash);
        game.Act(game.Revision, "register", "星", "female", registration: choice);
        if (skip) Do(game, "skip");
        else while (game.Screen == Page.Dialogue) Do(game, "advance");
        Assert.Equal(Page.Draft, game.Screen);
        Assert.Empty(game.Profiles);
        Do(game, "back");
        Assert.Equal("海风公寓", game.Registration.Apartment);
        game.Act(game.Revision, "register", "星", "female", registration: game.Registration);
        Do(game, "skip");
        Do(game, "choose", LivePack.Decks[0].Id);
        if (skip) Do(game, "skip");
        else while (game.Screen == Page.Dialogue) Do(game, "advance");
        var p = Assert.Single(game.Profiles);
        Assert.Equal(new Estate("海风公寓", "潮汐铺", 3000, 199_997_000), p.Estate);
        Assert.Equal(cash, p.Dp);
        Assert.Equal(cash, p.Journal.Funds!.Opening);
        Assert.Equal(WarehouseStock.Empty, p.Warehouse);
        Assert.Empty(p.Tenancy.Leases);
        long revision = game.Revision;
        game.ManageEstate(revision, "estate_pay", "fees", "", 420, false);
        Assert.Throws<CampaignException>(() => game.ManageEstate(revision, "estate_pay", "fees", "", 420, false));
        game.ManageEstate(game.Revision, "estate_rename", "青松苑", "看海", 0, false);
        var world = new Campaign(LivePack, ProfileRoot);
        var saved = world.Resume(p.Id);
        Assert.Equal(cash - 420, saved.Dp);
        Assert.Equal(new Estate("青松苑", "看海", 2580, 199_997_000), saved.Estate);
        world.PayContract("fees", 2580);
        Assert.Equal(199_997_000, world.Current!.Estate!.Outstanding);
        Assert.Throws<CampaignException>(() => world.PayContract("fees", 1));
        Assert.Throws<CampaignException>(() => world.PayContract("principal", cash));
        Assert.Throws<CampaignException>(() => world.PayContract("principal", -10));
        world.PayContract("principal", 500);
        var next = world.NextDay();
        Assert.Equal(cash - 3500, next.Dp);
        Assert.Equal(199_996_500, next.Estate!.Outstanding);
        var report = ShopStatement.Read(next, true)!;
        Assert.Equal(3500, report.DebtPaid);
        Assert.Equal(0, report.Other);
    }

    [Fact]
    public void OpeningAnExistingCharacterKeepsTheWalletAndDoesNotRewriteTheFile()
    {
        var existing = StartDay().Current!;
        string path = Path.Combine(ProfileRoot, $"{existing.Id:N}.json");
        var document = JsonNode.Parse(File.ReadAllText(path))!;
        var profile = document["Profile"]!.AsObject();
        profile.Remove("Estate");
        profile.Remove("Warehouse");
        string original = document.ToJsonString();
        File.WriteAllText(path, original);

        var world = new Campaign(LivePack, ProfileRoot);
        var loaded = world.Resume(existing.Id);
        Assert.Equal(existing.Dp, loaded.Dp);
        Assert.Equal(existing.Journal.Funds, loaded.Journal.Funds);
        Assert.Equal(3000, loaded.Estate!.Arrears);
        Assert.Equal(0, loaded.Warehouse.UsedSlots());
        Assert.Equal(original, File.ReadAllText(path));
        world.PayContract("fees", 100);
        var saved = world.Resume(existing.Id);
        Assert.Equal(existing.Dp - 100, saved.Dp);
        Assert.Equal(2900, saved.Estate!.Arrears);
    }

    [Fact]
    public void InvalidRegistrationAndFailedPaymentLeaveTheOriginalUntouched()
    {
        var world = new Campaign(LivePack, ProfileRoot);
        var deck = LivePack.Decks[0].Id;
        foreach (var request in new Registration[] { new("甲", "乙", 600), new(" ", "乙", 10000), new("甲", "{id}", 10000) })
            Assert.Throws<CampaignException>(() => world.Create("我", EraGender.Male, deck, request));
        Assert.Empty(world.List());
        var first = world.Create("我", EraGender.Male, deck);
        Assert.Equal(new Estate("涂山公寓", "星辉卡店", 3000, 199_997_000), first.Estate);
        var parallel = new Campaign(LivePack, ProfileRoot);
        parallel.Resume(first.Id);
        world.RenameEstate("海棠", "月光");
        Assert.Throws<CampaignException>(() => parallel.PayContract("fees", 3000));
        Assert.Equal(first.Dp, parallel.Current!.Dp);
        Assert.Equal(3000, parallel.Resume(first.Id).Estate!.Arrears);
        Assert.Equal(first.Dp, parallel.Current!.Dp);
    }
}
