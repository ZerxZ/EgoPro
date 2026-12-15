using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class PackInventoryTests : StarCityCase
{
    private static string Name(int code) => Cards[code].Name;

    [Fact]
    public void FirstWinGrantsOneSealedPackAndStockOpeningNeverChargesDp()
    {
        var world = new Campaign(Pack with { StartingDp = 0 }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        Duelist Finish(ChallengeOutcome outcome) => world.RecordChallenge(player.Id, Pack.Challenge!.Id,
            Guid.NewGuid().ToString("N"), outcome, 4);
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() => world.BuySealedBooster()).Key);
        Assert.Equal("error.dp", Assert.Throws<CampaignException>(() => world.OpenBooster(false, Name)).Key);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => world.OpenBooster(true, Name)).Key);
        Assert.Equal(0, Finish(ChallengeOutcome.Loss).Inventory.Sealed);
        Assert.Equal(1, Finish(ChallengeOutcome.Win).Inventory.Sealed);
        Assert.Null(world.NextDay().Inventory.Last);
        Assert.Equal(1, world.Resume(player.Id).Inventory.Sealed);
        var opened = world.OpenBooster(true, Name);
        Assert.Equal(Pack.Challenge!.RewardDp, opened.Dp);
        Assert.Equal(0, opened.Inventory.Last!.Paid);
        Assert.Equal(0, Finish(ChallengeOutcome.Win).Inventory.Sealed);
        Assert.Equal("error.intent", Assert.Throws<CampaignException>(() => world.OpenBooster(true, Name)).Key);
        var other = world.Create("夕", EraGender.Male, Pack.Decks[1].Id);
        Assert.Empty(other.Inventory.Cards);
        Assert.Null(other.Inventory.Last);
        Assert.Equal(opened.Inventory.Last.Id, world.Resume(player.Id).Inventory.Last!.Id);
    }

    [Fact]
    public void PurchasesPreserveDuplicatesAndReceiptSurvivesRepricingAndRestocking()
    {
        // 每档只保留一张卡，五次抽取必有重复。验证不依赖随机种子。
        var source = Pack.Booster!;
        var pack = source with
        {
            Cover = source.Common[0], Common = [source.Common[0]], Rare = [source.Rare[0]],
            Super = [source.Super[0]], Ultra = [source.Ultra[0]]
        };
        Assert.Equal([52, 34, 12, 2], BoosterOdds.For(pack, false).Select(x => x.Percent));
        Assert.Equal([0, 86, 12, 2], BoosterOdds.For(pack, true).Select(x => x.Percent));
        var world = new Campaign(Pack with { Booster = pack }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var opened = world.OpenBooster(false, Name);
        var receipt = opened.Inventory.Last!;
        Assert.Equal((pack.Price, player.Dp - pack.Price), (receipt.Paid, receipt.Balance));
        Assert.Equal(5, receipt.Pulls.Length);
        Assert.NotEqual("N", receipt.Pulls[^1].Rarity);
        foreach (var group in receipt.Pulls.GroupBy(c => (c.Code, c.Rarity)))
        {
            Assert.Equal(Enumerable.Range(0, group.Count()), group.Select(c => c.Before));
            Assert.Contains(new StockCard(group.Key.Code, group.Key.Rarity, group.Count()), opened.Inventory.Cards);
        }
        var stocked = world.BuySealedBooster();
        Assert.Equal(receipt.Balance - pack.Price, stocked.Dp);
        Assert.Equal(1, stocked.Inventory.Sealed);
        Assert.Same(receipt, stocked.Inventory.Last);
        var read = new Campaign(Pack with { Booster = pack with { Name = "新版", Price = 90 } }, ProfileRoot);
        var restored = read.Resume(player.Id).Inventory.Last!;
        Assert.Equal(receipt.PackName, restored.PackName);
        Assert.Equal(receipt.Paid, restored.Paid);
        Assert.Equal(receipt.Pulls.ToArray(), restored.Pulls.ToArray());
        var next = read.OpenBooster(true, Name);
        Assert.Equal(stocked.Dp, next.Dp);
        Assert.Equal(2, next.Inventory.Opened);
        Assert.Equal(10, next.Inventory.Cards.Sum(c => c.Quantity));
        Assert.Equal(next.Inventory.Last!.Id, read.Resume(player.Id).Inventory.Last!.Id);
    }

    [Fact]
    public void LockedFileAndStaleSessionCannotIssueOrConsumeCards()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var other = new Campaign(Pack, ProfileRoot);
        other.Resume(player.Id);
        var before = world.BuySealedBooster();
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => world.OpenBooster(true, Name));
            Assert.ThrowsAny<IOException>(() => world.OpenBooster(false, Name));
        }
        Assert.Same(before.Inventory, world.Current!.Inventory);
        Assert.Equal(before.Dp, world.Current!.Dp);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => other.OpenBooster(false, Name)).Key);
        Assert.Equal(1, world.Resume(player.Id).Inventory.Sealed);
        Assert.Empty(world.Current!.Inventory.Cards);
        Assert.Null(world.Current.Inventory.Last);
    }

    [Fact]
    public void RejectsInconsistentStockAndTamperedReceipts()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.OpenBooster(false, Name);
        var path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        var original = File.ReadAllText(path);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            inventory => inventory["Sealed"] = -1,
            inventory => inventory["Opened"] = 2,
            inventory => inventory["Cards"]![0]!["Quantity"] = 0,
            inventory => inventory["Cards"]![0] = null,
            inventory => inventory["Last"]!["Pulls"]![0]!["Before"] = 9,
            inventory => inventory["Last"]!["Pulls"]![0] = null,
            inventory => inventory["Last"]!["Paid"] = -1,
            inventory => inventory.Remove("Last")
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["Inventory"]!.AsObject());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
        }
    }
}
