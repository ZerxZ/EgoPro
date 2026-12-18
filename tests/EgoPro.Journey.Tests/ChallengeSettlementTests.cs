using System.Text.Json.Nodes;
using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ChallengeSettlementTests : StarCityCase
{
    private static string Session() => Guid.NewGuid().ToString("N");

    [Fact]
    public void FirstWinIsPaidOnceAcrossRematchesRestAndReloadWithoutChangingTheLetter()
    {
        var rules = Pack.Challenge!;
        var world = new Campaign(Pack with { StartingDp = 0 }, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var loss = Session();
        var lost = world.RecordChallenge(player.Id, rules.Id, loss, ChallengeOutcome.Loss, 3);
        Assert.Equal(new ChallengeRecord(rules.Id, loss, ChallengeOutcome.Loss, 3, false) { RivalId = rules.RivalId }, lost.Challenge);
        Assert.Equal(0, lost.Dp);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() =>
            world.RecordChallenge(player.Id, rules.Id, loss, ChallengeOutcome.Win, 3)).Key);
        var won = world.RecordChallenge(player.Id, rules.Id, Session(), ChallengeOutcome.Win, 5);
        Assert.Equal(rules.RewardDp, won.Dp);
        Assert.Equal(player.Day, won.Day);
        Assert.Empty(won.Discovered);
        Assert.Empty(won.CompletedToday);
        Assert.Throws<CampaignException>(() => world.SubmitReply(Pack.Replies[0].Id));
        var draw = Session();
        world.RecordChallenge(player.Id, rules.Id, draw, ChallengeOutcome.Draw, 6);
        world.NextDay();

        var restored = new Campaign(Pack, ProfileRoot);
        Assert.Equal(new ChallengeRecord(rules.Id, draw, ChallengeOutcome.Draw, 6, true) { RivalId = rules.RivalId },
            restored.Resume(player.Id).Challenge);
        var again = restored.RecordChallenge(player.Id, rules.Id, Session(), ChallengeOutcome.Win, 4);
        Assert.Equal(rules.RewardDp, again.Dp);
        Assert.Equal(player.Day + 1, again.Day);
    }

    [Fact]
    public void FailedWriteStaleWorldAndWrongProfileCannotClaimAnAward()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var other = new Campaign(Pack, ProfileRoot);
        other.Resume(player.Id);
        var session = Session();
        Duelist Finish(Campaign target) =>
            target.RecordChallenge(player.Id, Pack.Challenge!.Id, session, ChallengeOutcome.Win, 2);

        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => Finish(world));
        Assert.Null(world.Current!.Challenge);
        Assert.Equal(player.Dp, world.Current.Dp);
        Assert.Equal(player.Dp + Pack.Challenge!.RewardDp, Finish(world).Dp);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => Finish(other)).Key);
        Assert.Null(other.Current!.Challenge);
        var second = other.Create("夜", EraGender.Male, Pack.Decks[1].Id);
        Assert.Equal("error.stale", Assert.Throws<CampaignException>(() => Finish(other)).Key);
        Assert.Null(other.Current.Challenge);
        Assert.Equal(second.Dp, other.Current.Dp);
    }

    [Fact]
    public void InvalidReceiptsAndDamagedRecordsAreRejected()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        var id = Pack.Challenge!.Id;
        var session = Session();
        Assert.Throws<CampaignException>(() => world.RecordChallenge(player.Id, id, session, ChallengeOutcome.Win, 0));
        Assert.Throws<CampaignException>(() => world.RecordChallenge(player.Id, id, session, (ChallengeOutcome)99, 2));
        Assert.Null(world.Current!.Challenge);
        world.RecordChallenge(player.Id, id, session, ChallengeOutcome.Win, 2);
        var path = Path.Combine(ProfileRoot, $"{player.Id:N}.json");
        var original = File.ReadAllText(path);
        foreach (Action<JsonObject> edit in new Action<JsonObject>[]
        {
            record => record["ChallengeId"] = "unknown",
            record => record["Session"] = "",
            record => record["Turns"] = -1,
            record => record["Outcome"] = 99,
            record => record["Won"] = false,
            record => record.Remove("Won")
        })
        {
            var file = JsonNode.Parse(original)!;
            edit(file["Profile"]!["Challenge"]!.AsObject());
            File.WriteAllText(path, file.ToJsonString());
            Assert.Equal("error.profile", Assert.Throws<CampaignException>(() => world.Resume(player.Id)).Key);
        }
    }
}
