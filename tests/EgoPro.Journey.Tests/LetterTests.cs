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
        foreach (var task in Pack.Activities) FollowLead(story, task.Id);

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
        Assert.Equal(Page.Letter, story.Screen);
        Assert.Equal(saved.Day, saved.PendingReplyDay);
        Reject(story, "reply", "reply", choice == "sail" ? "wait" : "sail");

        var restored = NewGame();
        Do(restored, "resume", saved.Id.ToString("N"));
        Do(restored, "letter");
        Assert.Equal(Page.Letter, restored.Screen);
        Do(restored, "back");
        Do(restored, "rest");
        Do(restored, "confirm");
        Assert.Equal(Page.City, restored.Screen);
        Assert.Equal(saved.Day, restored.Current!.PendingReplyDay);
        restored = NewGame();
        Do(restored, "resume", saved.Id.ToString("N"));
        int balance = restored.Current!.Dp;
        Do(restored, "letter");
        Assert.Equal(0, restored.Current!.PendingReplyDay);
        Assert.Equal(Page.Dialogue, restored.Screen);
        Assert.Equal(scene, restored.Dialogue.Scene);
        Do(restored, "skip");
        Assert.Equal(Page.City, restored.Screen);
        Assert.Equal(choice, restored.Current!.ReplyId);
        Do(restored, "letter");
        Assert.Equal(scene, restored.Dialogue.Scene);
        Do(restored, "skip");
        Assert.Equal(balance, restored.Current!.Dp);
    }
}
