using EgoPro.Domain;
using EgoPro.Lobby;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class FamilyMatchTests : StarCityCase
{
    [Theory]
    [InlineData("demo", "swap")]
    [InlineData("draw", "keep")]
    public void PracticeBorrowsHerChoiceOnlyAtHomeAndReturnsWithoutChallengeOrInventoryChanges(
        string breakfast, string decision)
    {
        var desk = NewLobby();
        void Act(string action, string id = "") => desk.Act(desk.Revision, action, id);
        void Refuse(string reason)
        {
            var revision = desk.Revision;
            Assert.Equal(reason, Assert.Throws<CampaignException>(() => Act("family_tag")).Key);
            Assert.Equal(revision, desk.Revision);
            Assert.Null(desk.FamilyPractice);
            Assert.Equal(Area.Story, desk.Area);
        }
        void SleepUntil(int day)
        {
            while (desk.Story.Current!.Day < day)
            {
                Act("rest");
                Act("confirm");
            }
        }

        var slot = StartDay().Current!.Id.ToString("N");
        Act("enter");
        var home = desk.Selection.Deck;
        Act("resume", slot);
        Refuse("error.intent");
        Act("home_walk", "lounge");
        Act("family_act", "start|小满|妈妈");
        Act("home_walk", "kitchen");
        Act("family_act", breakfast);
        SleepUntil(8);
        Act("home_walk", "kitchen");
        var first = desk.Story.Family!.FirstCard!;
        Act("family_act", $"first_card|{first.Code}|art");
        Refuse("error.intent");
        SleepUntil(15);
        Act("home_walk", "kitchen");
        Refuse("error.intent");
        Act("family_act", "deck_advice|swap");
        var view = desk.Story.Family!.Deck!;
        Assert.Equal(decision, view.Decision);
        // 页面拿到的预览不能反向修改随后借用的定稿。
        var preview = desk.Story.Family!.Deck!;
        int firstCode = view.Final.Main[0];
        preview.Final.Main[0] = 0;
        Assert.Equal(firstCode, desk.Story.Family!.Deck!.Final.Main[0]);
        Act("home_walk", "lounge");
        Refuse("error.not_here");
        Act("home_walk", "kitchen");

        var player = desk.Story.Current!;
        var revision = desk.Story.Revision;
        var path = Path.Combine(ProfileRoot, slot + ".json");
        var before = File.ReadAllBytes(path);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Act("family_tag");
            var practice = Assert.IsType<FamilyMatch>(desk.FamilyPractice);
            Assert.Equal(Area.Duel, desk.Area);
            Assert.Equal("小满", practice.Daughter);
            Assert.Equal(first.Code, practice.Keepsake);
            Assert.Null(desk.Borrowed);
            Assert.Null(desk.TrialDeck);
            Assert.False(desk.LocalTrial);
            Assert.Equal(4, desk.DuelDecks.Length);
            Assert.Equal(player.DeckId, practice.Seats[0].Id);
            Assert.NotSame(desk.Story.ActiveDeck.Main, practice.Seats[0].Main);
            Assert.Equal(view.Final.Main, practice.Seats[1].Main);
            Assert.Equal(view.Final.Extra, practice.Seats[1].Extra);
            Assert.Contains(first.Code, practice.Seats[1].Main);
            Assert.Equal(Pack.Rivals.Select(r => player.RivalDecks[r.Id]), practice.Seats.Skip(2).Select(d => d.Id));
            Assert.Throws<CampaignException>(() => Act("retry_challenge"));
            Assert.Throws<CampaignException>(() => Act("family_tag"));
            Act("back");
            Assert.Null(desk.FamilyPractice);
            Assert.Equal(Area.Story, desk.Area);
            Assert.Equal(Page.City, desk.Story.Screen);
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Equal(view, desk.Story.Family!.Deck);
            Assert.Equal(player.Dp, desk.Story.Current!.Dp);
            Assert.Equal(player.Clock, desk.Story.Current.Clock);
            Assert.Equal(player.Challenge, desk.Story.Current.Challenge);
            Assert.Equal(revision, desk.Story.Revision);
            Assert.Equal(home.Id, desk.Selection.Deck.Id);
        }
    }
}
