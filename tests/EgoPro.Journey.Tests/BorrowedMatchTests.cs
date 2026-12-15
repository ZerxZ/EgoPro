using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class BorrowedMatchTests : StarCityCase
{
    [Fact]
    public void BorrowUsesStoryAssignmentAndRejectsLateOrRepeatedResults()
    {
        var player = StartDay().Current!;
        var desk = NewLobby();
        void Act(string action, string id = "") => desk.Act(desk.Revision, action, id);
        Act("enter");
        var homeDeck = desk.Selection.Deck.Id;
        Act("resume", player.Id.ToString("N"));
        Assert.Throws<CampaignException>(() => Act("borrow"));
        Act("challenge");
        var table = desk.Story.Table!;
        var rules = Pack.Challenge!;
        Assert.Equal(player.RivalDecks[rules.RivalId], table.Opponent.Id);
        Assert.Equal(rules.DeckId, table.Loan.Id);
        Act("practice");
        Act("practice");
        Assert.Equal(5, desk.Story.Hand.Count);
        Assert.All(desk.Story.Hand, code => Assert.Contains(code, table.Loan.Main));
        Assert.Throws<CampaignException>(() => Act("borrow"));
        Act("back");
        Assert.Empty(desk.Story.Hand);
        Assert.Equal(Page.Challenge, desk.Story.Screen);
        Act("borrow");
        var cancelled = desk.Borrowed!;
        Assert.Equal(Area.Duel, desk.Area);
        Assert.True(cancelled.Matches(table.Loan.Id, table.Opponent.Id));
        Assert.False(cancelled.Matches(player.DeckId, table.Opponent.Id));
        Assert.Throws<CampaignException>(() => Act("retry_challenge"));
        Act("back");
        Assert.Null(desk.Story.Current!.Challenge);
        Assert.Equal(Page.Challenge, desk.Story.Screen);
        Act("borrow");
        var session = Guid.NewGuid().ToString("N");
        Assert.Throws<CampaignException>(() => cancelled.Finish(session, ChallengeOutcome.Win, 2));
        var round = desk.Borrowed!;
        round.Finish(session, ChallengeOutcome.Win, 5);
        Assert.False(round.Matches(table.Loan.Id, table.Opponent.Id));
        Assert.Throws<CampaignException>(() => round.Finish(session, ChallengeOutcome.Loss, 9));
        Act("back");
        Assert.Equal(rules.RewardDp, table.Earned);
        Assert.Equal(player.Dp + rules.RewardDp, desk.Story.Current!.Dp);
        Assert.Same(table, desk.Story.Table);
        Assert.Null(desk.Borrowed);
        Act("back");
        Assert.Equal(Page.City, desk.Story.Screen);
        Assert.Equal(player.DeckId, desk.Story.ActiveDeck.Id);
        Assert.Equal(homeDeck, desk.Selection.Deck.Id);
        Act("challenge");
        Assert.Null(desk.Story.Table!.Earned);
        Assert.True(desk.Story.Current!.Challenge!.Won);
    }

    [Fact]
    public void WriteRetryUsesOnlyTheFailedReceipt()
    {
        var player = StartDay().Current!;
        var desk = NewLobby();
        desk.Act(0, "enter");
        desk.Act(1, "resume", player.Id.ToString("N"));
        desk.Act(2, "challenge");
        desk.Act(3, "borrow");
        var round = desk.Borrowed!;
        var session = Guid.NewGuid().ToString("N");
        using (File.Open(Path.Combine(ProfileRoot, $"{player.Id:N}.json.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => round.Finish(session, ChallengeOutcome.Loss, 4));
            Assert.ThrowsAny<IOException>(() => desk.Act(4, "retry_challenge"));
            Assert.True(round.NeedsSave);
            Assert.Null(desk.Story.Current!.Challenge);
        }
        Assert.Throws<CampaignException>(() => round.Finish(session, ChallengeOutcome.Win, 4));
        desk.Act(4, "retry_challenge");
        Assert.Equal(Area.Story, desk.Area);
        Assert.Equal(ChallengeOutcome.Loss, desk.Story.Current!.Challenge!.Outcome);
        Assert.Equal(0, desk.Story.Table!.Earned);
        Assert.Throws<CampaignException>(() => desk.Act(4, "retry_challenge"));
    }
}
