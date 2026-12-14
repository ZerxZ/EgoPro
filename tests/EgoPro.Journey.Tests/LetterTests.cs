using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LetterTests : StarCityCase
{
    [Theory]
    [InlineData("wait")]
    [InlineData("sail")]
    public void CluesSpanDaysAndEndingsSurviveRestart(string choice)
    {
        var story = StartDay();
        Reject(story, "reply", "letter");
        foreach (var task in Pack.Activities)
        {
            Do(story, "visit", task.Id);
            while (story.Screen == Page.Dialogue) Do(story, "advance");
            Do(story, "rest");
            Do(story, "confirm");
        }

        Assert.True(story.CanWrite);
        Do(story, "letter");
        Do(story, "back");
        Assert.Empty(story.Current!.ReplyId);
        Do(story, "letter");
        Reject(story, "reply", "reply", "made-up");
        long old = story.Revision;
        Do(story, "reply", choice);
        Reject(story, "stale", "reply", choice, revision: old);
        var saved = story.Current!;
        var scene = Pack.Replies.Single(r => r.Id == choice).Scene;
        Assert.Equal(scene, story.Dialogue.Scene);

        var restored = NewGame();
        Do(restored, "resume", saved.Id.ToString("N"));
        Do(restored, "letter");
        Assert.Equal(Page.Dialogue, restored.Screen);
        Assert.Equal(scene, restored.Dialogue.Scene);
        Do(restored, "skip");
        Assert.Equal(Page.City, restored.Screen);
        Assert.Equal(choice, restored.Current!.ReplyId);
        Assert.Equal(saved.Dp, restored.Current.Dp);
    }
}
