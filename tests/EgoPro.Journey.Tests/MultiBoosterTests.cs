using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class MultiBoosterTests : StarCityCase
{
    private static Booster Second => Pack.Booster! with { Id = "second", Name = "主题包", Size = 4, Price = 120 };
    private static string Name(int code) => Cards[code].Name;

    [Fact]
    public void SeparateStocksReceiptsAndFirstWinSurviveCatalogReordering()
    {
        var b = Second;
        var c = b with { Id = "third" };
        var pack = Pack with { ExtraBoosters = [b, c], StartingDp = 2000 };
        var world = new Campaign(pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        world.BuySealedBooster(b.Id, 3);
        var win = world.RecordChallenge(player.Id, pack.Challenge!.Id, Guid.NewGuid().ToString("N"), ChallengeOutcome.Win, 2);
        Assert.Equal(1, win.Inventory.Sealed);
        Assert.Equal(3, world.Boosters.Stock(win, b.Id).Sealed);
        var primary = world.OpenBooster(true, Name);
        var paid = world.OpenBooster(b.Id, false, Name, 2);
        Assert.Same(primary.Inventory, paid.Inventory);
        Assert.Equal(primary.Dp - 2 * b.Price, paid.Dp);
        var receipt = world.Boosters.Stock(paid, b.Id).Last!;
        Assert.Equal((b.Id, b.Size, b.Cover, b.Price), (receipt.PackId, receipt.Size, receipt.Cover, receipt.UnitPrice));
        Assert.Equal(2 * b.Price, receipt.Paid);
        Assert.All(receipt.Pulls.Chunk(b.Size), pulls => Assert.NotEqual("N", pulls[^1].Rarity));
        world.BuySealedBooster(c.Id);

        var read = new Campaign(pack with { ExtraBoosters = [c, b] }, ProfileRoot);
        var restored = read.Resume(player.Id);
        Assert.Equal(primary.Inventory.Last!.Id, restored.Inventory.Last!.Id);
        Assert.Equal(receipt.Id, read.Boosters.Stock(restored, b.Id).Last!.Id);
        Assert.Null(read.Boosters.Stock(restored, c.Id).Last);
        Assert.Throws<CampaignException>(() => read.OpenBooster(c.Id, true, Name, 2));
        var opened = read.OpenBooster(b.Id, true, Name, 3);
        Assert.Equal(restored.Dp, opened.Dp);
        Assert.Equal(1, read.Boosters.Stock(opened, c.Id).Sealed);
        var inventory = read.Boosters.Stock(opened, b.Id);
        Assert.Equal((0, 5, 0), (inventory.Sealed, inventory.Opened, inventory.Last!.UnitPrice));
        Assert.Equal(pack.Booster!.Size + 5 * b.Size, opened.LooseCards().Values.Sum());
        Assert.Empty(read.Create("夕", EraGender.Male, pack.Decks[1].Id).Supplements);
    }

    [Fact]
    public void RetiredPacksKeepCardsAndSealedBatchUntilRelisting()
    {
        var b = Second;
        var pack = Pack with { ExtraBoosters = [b], StartingDp = 2000 };
        var world = new Campaign(pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        world.BuySealedBooster();
        world.BuySealedBooster(b.Id, 2);
        var first = world.OpenBooster(b.Id, false, Name);
        var retired = new Campaign(pack with { Booster = null, ExtraBoosters = [] }, ProfileRoot);
        var saved = retired.Resume(player.Id);
        Assert.Equal(1, saved.Inventory.Sealed);
        Assert.Equal(2, retired.Boosters.Stock(saved, b.Id).Sealed);
        Assert.Equal(first.Supplements[0].Inventory.Last!.Id, saved.Supplements[0].Inventory.Last!.Id);
        Assert.Throws<CampaignException>(() => retired.BuySealedBooster(b.Id));
        Assert.Throws<CampaignException>(() => retired.OpenBooster(b.Id, true, Name));
        retired.NextDay();

        var newer = b with { Name = "新版", Price = 180, Size = 7, Cover = b.Common[0] };
        var read = new Campaign(pack with { ExtraBoosters = [newer] }, ProfileRoot);
        var prior = read.Boosters.Product(read.Resume(player.Id), b.Id);
        Assert.Equal((b.Size, b.Price), (prior.Size, prior.Price));
        var empty = read.OpenBooster(b.Id, true, Name, 2);
        Assert.Equal(newer.Price, read.Boosters.Product(empty, b.Id).Price);
        var reordered = read.BuySealedBooster(b.Id);
        Assert.Equal(b.Size, read.Boosters.Stock(reordered, b.Id).Last!.Size);
        read.OpenBooster(b.Id, false, Name);
        var final = read.Boosters.Stock(read.Resume(player.Id), b.Id);
        Assert.Equal(3 * b.Size + newer.Size, final.Cards.Sum(card => card.Quantity));
        Assert.Equal((newer.Size, newer.Cover, newer.Price), (final.Last!.Size, final.Last.Cover, final.Last.UnitPrice));
    }

    [Fact]
    public void ExistingPrimaryInventoryCanResumeAndAddOtherProductsWithoutReplaying()
    {
        var pack = Pack with { ExtraBoosters = [Second] };
        var world = new Campaign(pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, pack.Decks[0].Id);
        var original = world.OpenBooster(false, Name);
        string path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        var file = JsonNode.Parse(File.ReadAllText(path))!;
        var profile = file["Profile"]!.AsObject();
        profile.Remove("Supplements");
        profile.Remove("RecentPack");
        var stock = profile["Inventory"]!.AsObject();
        stock.Remove("Specification");
        stock.Remove("Editions");
        foreach (string field in new[] { "Size", "Cover", "UnitPrice" }) stock["Last"]!.AsObject().Remove(field);
        File.WriteAllText(path, file.ToJsonString());

        Assert.Equal(original.Dp, world.Resume(player.Id).Dp);
        world.BuySealedBooster(Second.Id);
        world.BuySealedBooster();
        var restored = world.Resume(player.Id);
        Assert.Equal(original.Inventory.Last!.Id, restored.Inventory.Last!.Id);
        Assert.Equal(1, restored.Inventory.Opened);
        Assert.Equal(pack.Booster!.Size, restored.Inventory.Last.Size);
    }

    [Fact]
    public void CorruptSupplementCannotHideBehindAnotherProductOrAStaleReceipt()
    {
        var b = Second;
        var world = new Campaign(Pack with { ExtraBoosters = [b] }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.BuySealedBooster(b.Id);
        world.OpenBooster(b.Id, false, Name);
        string path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        string original = File.ReadAllText(path);
        foreach (Action<JsonArray> edit in new Action<JsonArray>[]
        {
            rows => rows.Add(rows[0]!.DeepClone()),
            rows => rows[0]!["Id"] = Pack.Booster!.Id,
            rows => rows[0]!["Inventory"]!["Specification"]!["Price"] = -1,
            rows => rows[0]!["Inventory"]!["Editions"]![0]!["Opened"] = 2,
            rows => rows[0]!["Inventory"]!["Last"]!["Cover"] = 0,
            rows => rows[0]!["Inventory"]!["Last"]!["UnitPrice"] = 1,
            rows => rows[0]!["Inventory"]!["Last"]!["Size"] = 1,
            rows => rows[0]!["Inventory"]!["Last"]!["PackId"] = Pack.Booster!.Id
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["Supplements"]!.AsArray());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
        }
    }
}
