using EgoPro.Domain;
using EgoPro.World;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class PracticeInviteTests : StarCityCase
{
    [Fact]
    public void TwoRivalsShareOneCalendarButKeepTheirOwnDeckAndAttendance()
    {
        var game = StartDay();
        Do(game, "invite_book", "shiori|840");
        Reject(game, "intent", "invite_book", "hayate|840");
        Do(game, "invite_book", "hayate|1080");
        Reject(game, "intent", "invite_book", "shiori|1080");
        var saved = game.Current!;
        game = NewGame();
        Do(game, "resume", saved.Id.ToString("N"));
        Assert.Equal(2, game.Current!.Appointments.Count());
        Do(game, "invite_go", "shiori");
        Do(game, "district_wait");
        Reject(game, "intent", "invite_join", "hayate");
        Do(game, "invite_join", "shiori");
        Assert.Equal("shiori", game.Table!.Rival.Id);
        Do(game, "back");
        Do(game, "district_wait");
        Reject(game, "intent", "invite_table", "shiori");
        Do(game, "invite_join", "hayate");
        Assert.Equal(saved.RivalDecks["hayate"], game.Table!.Opponent.Id);
        game.Table.Borrow();
        game.Table.Active!.Finish(Guid.NewGuid().ToString("N"), ChallengeOutcome.Loss, 3);
        Assert.Equal("hayate", game.Current!.Challenge!.RivalId);
        Assert.All(game.Current.Appointments, b => Assert.Equal(PracticeState.Attended, b.State));
        var next = new Campaign(Pack, ProfileRoot);
        next.Resume(saved.Id);
        Assert.Equal(2, next.NextDay().Previous.Count());
    }

    [Fact]
    public void BothCanMoveToTomorrowButCannotOccupyTheSameTimeOrOverrideAChange()
    {
        var game = StartDay();
        Do(game, "invite_book", "shiori|840");
        Do(game, "invite_book", "hayate|1080");
        Do(game, "invite_book", "hayate|next_840");
        Reject(game, "intent", "invite_book", "shiori|next_840");
        Do(game, "invite_book", "shiori|next_1080");
        Do(game, "rest");
        Do(game, "confirm");
        Assert.Empty(game.Current!.Previous);
        Assert.Equal("hayate", game.Neighborhood!.Invite!.RivalId);
        Do(game, "invite_decline", "hayate");
        Assert.Equal("shiori", game.Neighborhood!.Invite!.RivalId);
        Do(game, "rest");
        Do(game, "confirm");
        Assert.Contains(game.Current!.Previous, b => b.RivalId == "shiori" && b.State == PracticeState.Missed);
        Assert.Contains(game.Current.Previous, b => b.RivalId == "hayate" && b.State == PracticeState.Declined);
    }

    [Fact]
    public void MissedPracticeCanBeRebookedWithoutChangingTodaysRecordOrInventingAResult()
    {
        var game = StartDay();
        var original = game.Current!;
        Reject(game, "intent", "invite_book", "next_840");
        Do(game, "invite_book", "840");
        Do(game, "district_wait");
        Do(game, "district_wait");
        Reject(game, "intent", "invite_decline");
        Reject(game, "intent", "invite_book", "next_540");
        long missed = game.Revision;
        Do(game, "invite_book", "next_1080");
        Reject(game, "stale", "invite_book", "next_840", revision: missed);
        Reject(game, "intent", "invite_go");
        Reject(game, "intent", "invite_join");
        Do(game, "invite_decline");
        Assert.Null(game.Current!.TomorrowPractice);
        Assert.Equal(PracticeState.Missed, game.Current.Practice!.State);
        Do(game, "invite_book", "next_1080");
        Do(game, "invite_book", "next_840");
        var resumed = NewGame();
        Do(resumed, "resume", original.Id.ToString("N"));
        Assert.Equal(840, resumed.Current!.TomorrowPractice!.Minute);
        Assert.Equal(1080, resumed.Current.Clock.Minute);
        Do(resumed, "rest");
        Do(resumed, "confirm");
        Assert.Equal(PracticeState.Missed, resumed.Current!.YesterdayPractice!.State);
        Assert.Null(resumed.Current.TomorrowPractice);
        Assert.Equal(PracticeState.Booked, resumed.Current.Practice!.State);
        Do(resumed, "invite_go");
        Reject(resumed, "intent", "invite_join");
        Do(resumed, "district_wait");
        Do(resumed, "invite_join");
        Assert.Equal(Page.Challenge, resumed.Screen);
        Assert.Equal(PracticeState.Attended, resumed.Current.Practice!.State);
        Assert.Equal(original.Dp, resumed.Current.Dp);
        Assert.Null(resumed.Current.Challenge);
    }

    [Fact]
    public void MovingFridaysAppointmentUsesSaturdayRouteAndBlocksACompetingShift()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var start = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        for (int day = 1; day < 5; day++) world.NextDay();
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "shiori", 204);
        world.BookPractice(1080);
        Assert.Equal("street", world.Current!.Practice!.Place);
        world.BookPractice("next_1080");
        Assert.Null(world.Current.Practice);
        Assert.Equal("shop", world.Current.TomorrowPractice!.Place);
        world.WaitUntilNextPeriod();
        world.WaitUntilNextPeriod();
        Assert.False(world.Neighborhood!.Invite!.Due(world.Current.Clock));
        Assert.Equal("street", Assert.Single(world.Neighborhood.Visitors, v => v.Id == "shiori").Place);
        world.NextDay();
        var resumed = world.Resume(start.Id);
        Assert.Null(resumed.YesterdayPractice);
        Assert.Equal("shop", resumed.Practice!.Place);
        Assert.Equal("error.invite_busy", Assert.Throws<CampaignException>(() =>
            world.ScheduleStaff(["shiori"], ["", "", "shiori"])).Key);
        world.DeclinePractice();
        world.ScheduleStaff(["shiori"], ["", "", "shiori"]);
        world.NextDay();
        world.BookPractice(840);
        world.BookPractice("next_1080");
        Assert.Equal("street", world.Current!.TomorrowPractice!.Place);
    }

    [Fact]
    public void RebookingSurvivesReloadAndAttendanceNeedsBothTimeAndPlace()
    {
        var game = StartDay();
        var original = game.Current!;
        Reject(game, "intent", "invite_book", "540");
        Do(game, "invite_book", "840");
        long old = game.Revision;
        Do(game, "invite_book", "1080");
        Reject(game, "stale", "invite_decline", revision: old);
        Do(game, "district_wait");
        Reject(game, "intent", "invite_join");
        Do(game, "district_wait");
        Reject(game, "intent", "invite_join");

        var resumed = NewGame();
        Do(resumed, "resume", original.Id.ToString("N"));
        Do(resumed, "invite_go");
        Assert.Equal(new DistrictClock("street", 1080), resumed.Current!.Clock);
        Assert.Equal(PracticeState.Booked, resumed.Current.Practice!.State);
        Do(resumed, "invite_join");
        Assert.Equal(Page.Challenge, resumed.Screen);
        Assert.Equal(PracticeState.Attended, resumed.Current.Practice!.State);
        Assert.Equal(original.Dp, resumed.Current.Dp);
        Assert.Null(resumed.Current.Challenge);
        Do(resumed, "back");
        Reject(resumed, "intent", "invite_join");
        Do(resumed, "rest");
        Do(resumed, "confirm");
        Assert.Equal(PracticeState.Attended, resumed.Current.YesterdayPractice!.State);
        Assert.Null(resumed.Current.Practice);
    }

    [Fact]
    public void WeekendShiftAndBookingCannotClaimTheSameResidentInEitherOrder()
    {
        var world = new Campaign(Pack, ProfileRoot);
        var player = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        for (int day = 1; day < 6; day++) world.NextDay();
        world.MoveTo("apartment");
        world.ChangeLease("housing_invite", "shiori", 204);
        world.ScheduleStaff(["shiori"], ["", "", "shiori"]);
        Assert.Equal(840, Assert.Single(world.Neighborhood!.Invite!.Options).Minute);
        Assert.Throws<CampaignException>(() => world.BookPractice(1080));
        world.ScheduleStaff(["shiori"], ["", "", ""]);
        world.BookPractice(1080);
        Assert.Equal("error.invite_busy", Assert.Throws<CampaignException>(() =>
            world.ScheduleStaff(["shiori"], ["", "", "shiori"])).Key);
        world.Resume(player.Id);
        world.WaitUntilNextPeriod();
        world.WaitUntilNextPeriod();
        var visit = Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori");
        Assert.Equal(("shop", false), (visit.Place, visit.OnDuty));
        Assert.DoesNotContain(world.Shoppers(), customer => customer.Id == "shiori");
        world.DeclinePractice();
        Assert.Equal("apartment", Assert.Single(world.Neighborhood!.Visitors, v => v.Id == "shiori").Place);
        world.NextDay();
        Assert.Equal(PracticeState.Declined, world.Current!.YesterdayPractice!.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PassingTimeOrSleepingBeforeMeetingDoesNotCreateAMatch(bool sleepEarly)
    {
        var world = new Campaign(Pack, ProfileRoot);
        var start = world.Create("晴", EraGender.Female, Pack.Decks[0].Id);
        world.BookPractice(840);
        if (!sleepEarly)
        {
            world.GoToPractice();
            Assert.Equal(540, world.Current!.Clock.Minute);
            world.WaitUntilNextPeriod();
            world.WaitUntilNextPeriod();
            Assert.Equal(PracticeState.Missed, world.Current.Practice!.State);
            Assert.Throws<CampaignException>(world.JoinPractice);
        }
        world.NextDay();
        var tomorrow = world.Resume(start.Id);
        Assert.Equal(PracticeState.Missed, tomorrow.YesterdayPractice!.State);
        Assert.Null(tomorrow.Practice);
        Assert.Null(tomorrow.Challenge);
        Assert.Equal(start.Dp, tomorrow.Dp);
        Assert.NotEmpty(world.Neighborhood!.Invite!.Options);
    }

    [Fact]
    public void OnlyConfirmingTheConflictingCommissionSpendsThePeriod()
    {
        var game = StartDay();
        int dp = game.Current!.Dp;
        Do(game, "invite_decline");
        Reject(game, "intent", "invite_book", "840");
        Do(game, "rest");
        Do(game, "confirm");
        Assert.Equal(PracticeState.Declined, game.Current!.YesterdayPractice!.State);
        Do(game, "invite_book", "840");
        Do(game, "invite_go");
        Do(game, "district_wait");
        Do(game, "visit", "shop");
        Do(game, "back");
        Assert.Equal((840, dp, PracticeState.Booked),
            (game.Current.Clock.Minute, game.Current.Dp, game.Current.Practice!.State));
        Do(game, "visit", "shop");
        for (int i = 0; i < 5 && game.Screen == Page.Dialogue; i++) Do(game, "advance");
        Assert.Equal(Page.City, game.Screen);
        Assert.Equal((1080, dp + 200, PracticeState.Missed),
            (game.Current.Clock.Minute, game.Current.Dp, game.Current.Practice!.State));
    }
}
