using System.Text.Json.Nodes;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class ProfileStoreTests : WorldCase
{
    [Fact]
    public void WriteFailureLeavesCurrentAndPersistedProfileUnchanged()
    {
        var world = NewCampaign();
        var first = world.Create("夜", EraGender.Genderless, "red");
        var path = SavePath(first.Id);
        var original = File.ReadAllBytes(path);
        using (File.Open(path + ".lock", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.Visit("work"));
        Assert.Equal(first.Dp, world.Current?.Dp);
        Assert.Empty(world.Current!.CompletedToday);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(15, world.Visit("work").Dp);
        Assert.Single(Directory.GetFiles(Root));
    }

    [Fact]
    public void StaleSessionCannotRevertAnotherSessionsProgress()
    {
        var a = NewCampaign();
        var profile = a.Create("光", EraGender.Male, "red");
        var b = NewCampaign();
        b.Resume(profile.Id);
        a.Visit("work");
        Reject("stale", () => b.NextDay());
        Assert.Equal(10, b.Current?.Dp);
        Assert.Equal(15, b.Resume(profile.Id).Dp);
        Assert.Equal(2, b.NextDay().Day);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"Profile\":null}")]
    [InlineData("null")]
    public void InvalidDataRemainsUntouchedAndHiddenFromListing(string bad)
    {
        var world = NewCampaign();
        var good = world.Create("白", EraGender.Male, "red");
        var damaged = world.Create("蓝", EraGender.Female, "blue");
        var path = SavePath(damaged.Id);
        File.WriteAllText(path, bad);
        Assert.Equal(good.Id, Assert.Single(world.List()).Id);
        Reject("profile", () => world.Resume(damaged.Id));
        Reject("stale", () => world.Visit("work"));
        Assert.Equal(bad, File.ReadAllText(path));
        Assert.Equal(damaged.Id, world.Current?.Id);
    }

    [Fact]
    public void CannotReuseSlotForOtherStoryOrChangedRecipe()
    {
        var world = NewCampaign();
        var player = world.Create("春", EraGender.Female, "green");
        var other = NewCampaign(MakePack() with { Id = "other" });
        Assert.Empty(other.List());
        Reject("profile", () => other.Resume(player.Id));
        var pack = MakePack();
        pack.Decks[1].Main[0]++;
        Reject("profile", () => NewCampaign(pack).Resume(player.Id));
        Assert.Equal(player.Id, world.Resume(player.Id).Id);
    }

    [Fact]
    public void RejectsInconsistentOrTamperedSaveFields()
    {
        var world = NewCampaign();
        var profile = world.Create("夏", EraGender.Female, "green");
        var file = SavePath(profile.Id);
        string original = File.ReadAllText(file);
        foreach (Action<JsonNode> edit in new Action<JsonNode>[]
        {
            doc => doc["Profile"]!["Id"] = Guid.NewGuid(),
            doc => doc["Profile"]!["Gender"] = 4,
            doc => doc["Profile"]!["Day"] = 0,
            doc => doc["Profile"]!["Dp"] = -1,
            doc => doc["Profile"]!["Name"] = " ",
            doc => doc["Profile"]!["CompletedToday"] = new JsonArray("work", "work"),
            doc => doc["Profile"]!["CompletedToday"] = new JsonArray("missing"),
            doc => doc["Profile"]!["RivalDecks"]!["one"] = "green",
            doc => doc["Cards"]![0]!["Main"]![0] = 999,
            doc => doc["Cards"]![1] = null,
            doc => doc["Unexpected"] = 0
        })
        {
            var doc = JsonNode.Parse(original)!;
            edit(doc);
            File.WriteAllText(file, doc.ToJsonString());
            Reject("profile", () => world.Resume(profile.Id));
            Assert.Empty(world.List());
        }
    }

    [Fact]
    public void LastRepresentableDayCannotWrapToNegative()
    {
        var world = NewCampaign();
        var profile = world.Create("夜", EraGender.Male, "blue");
        var file = SavePath(profile.Id);
        var doc = JsonNode.Parse(File.ReadAllText(file))!;
        doc["Profile"]!["Day"] = int.MaxValue;
        File.WriteAllText(file, doc.ToJsonString());
        world.Resume(profile.Id);
        Reject("limit", () => world.NextDay());
        Assert.Equal(int.MaxValue, world.Current?.Day);
    }
}
