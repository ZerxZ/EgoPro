using EgoPro.Journey;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ChapterSummaryTests : StarCityCase
{
    [Fact]
    public void UnregisteredPreviewDoesNotRevealTheCluesOrCreateASave()
    {
        var desk = NewLobby();
        var chapter = ChapterSummary.Read(Pack, desk.Active);
        Assert.Equal("title.story", chapter.StatusKey);
        Assert.Empty(chapter.Leads);
        Assert.Empty(desk.Story.Profiles);
    }

    [Fact]
    public void SummaryKeepsEarlierCluesAcrossDaysAndShowsTheSavedEnding()
    {
        var game = StartDay();
        foreach (var activity in Pack.Activities)
        {
            Do(game, "visit", activity.Id);
            while (game.Screen == Page.Dialogue) Do(game, "advance");
            Do(game, "rest");
            Do(game, "confirm");
        }
        Do(game, "back");
        var desk = NewLobby();
        var active = desk.Active!;
        Assert.Empty(active.CompletedToday);
        var ready = ChapterSummary.Read(Pack, active);
        Assert.Equal("letter.title", ready.StatusKey);
        Assert.All(ready.Leads, lead => Assert.True(lead.Found));
        Do(game, "resume", active.Id.ToString("N"));
        Do(game, "letter");
        Do(game, "reply", Pack.Replies[0].Id);
        var sent = ChapterSummary.Read(Pack, desk.Active);
        Assert.Equal("chapter.sent", sent.StatusKey);
        Assert.Equal(Pack.Replies[0].Title, sent.Reply);
        Assert.Equal(Pack.Activities.Length, sent.Found);
    }
}
