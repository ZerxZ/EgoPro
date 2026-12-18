using System.Text.Json.Nodes;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class ReplyTests : WorldCase
{
    private static StoryPack Letters() => MakePack() with
    {
        Replies = [new Reply("sea", "航线", "route"), new Reply("clock", "时差", "time")]
    };

    [Fact]
    public void UnlocksThroughDistinctVisitsAcrossDaysAndPersistsOneReply()
    {
        var world = NewCampaign(Letters());
        var first = world.Create("晴", EraGender.Female, "red");
        Assert.Empty(first.Discovered);
        Reject("reply", () => world.SubmitReply("sea"));
        Reject("dp", () => world.Visit("play"));
        Assert.Empty(world.Current!.Discovered);
        world.Visit("work").Discovered[0] = "changed";
        world.Current.Discovered[0] = "changed";
        Assert.Equal(["work"], world.NextDay().Discovered);
        world.Visit("work");
        world.Visit("play");
        Assert.Equal(["work", "play"], world.Current.Discovered);
        Reject("reply", () => world.SubmitReply("clock"));

        var restored = NewCampaign(Letters());
        restored.Resume(first.Id).Discovered[0] = "changed";
        restored.Visit("rest");
        Assert.Equal(["work", "play", "rest"], restored.Current!.Discovered);
        Reject("reply", () => restored.SubmitReply("unknown"));
        Reject("reply", () => restored.SubmitReply(""));
        Assert.Equal("clock", restored.SubmitReply("clock").ReplyId);
        Reject("reply", restored.OpenReply);
        Reject("reply", () => restored.SubmitReply("clock"));
        restored.NextDay();
        var reopened = NewCampaign(Letters());
        Assert.Equal("clock", reopened.Resume(first.Id).ReplyId);
        reopened.OpenReply();
        Assert.Equal(0, NewCampaign(Letters()).Resume(first.Id).PendingReplyDay);
        Reject("reply", reopened.OpenReply);
        Reject("reply", () => reopened.SubmitReply("sea"));
        var other = reopened.Create("月", EraGender.Male, "blue");
        Assert.Empty(other.Discovered);
        Assert.Empty(other.ReplyId);
    }

    [Fact]
    public void WriteFailureAndStaleSessionCannotChangeTheChosenReply()
    {
        var world = NewCampaign(Letters());
        var first = world.Create("潮", EraGender.Female, "red");
        foreach (var activity in Letters().Activities) world.Visit(activity.Id);
        var other = NewCampaign(Letters());
        other.Resume(first.Id);
        using (File.Open(SavePath(first.Id) + ".lock", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => world.SubmitReply("clock"));
        Assert.Empty(world.Current!.ReplyId);
        Assert.Empty(NewCampaign(Letters()).Resume(first.Id).ReplyId);
        world.SubmitReply("sea");
        Reject("stale", () => other.SubmitReply("clock"));
        Assert.Equal("sea", other.Resume(first.Id).ReplyId);
    }

    [Fact]
    public void RejectsInconsistentOrMissingLetterProgress()
    {
        var world = NewCampaign(Letters());
        var first = world.Create("光", EraGender.Male, "blue");
        world.Visit("work");
        string file = SavePath(first.Id);
        string initial = File.ReadAllText(file);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            p => p["PendingReplyDay"] = 1,
            p => p["PendingReplyDay"] = -1,
            p => p.Remove("ReplyId"),
            p => p.Remove("Discovered"),
            p => p["Discovered"] = new JsonArray(),
            p => p["Discovered"] = new JsonArray("work", "work"),
            p => p["Discovered"] = new JsonArray("work", "missing"),
            p => p["CompletedToday"] = new JsonArray("work", "work"),
            p => p["ReplyId"] = "clock",
            p => { p["Discovered"] = new JsonArray("work", "rest", "play"); p["ReplyId"] = "unknown"; }
        })
        {
            var doc = JsonNode.Parse(initial)!;
            edit(doc["Profile"]!.AsObject());
            File.WriteAllText(file, doc.ToJsonString());
            Reject("profile", () => world.Resume(first.Id));
            Assert.Empty(world.List());
        }
    }
}
