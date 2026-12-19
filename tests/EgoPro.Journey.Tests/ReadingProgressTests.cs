using EgoPro.Domain;
using EgoPro.Lobby;
using EgoPro.Profiles;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ReadingProgressTests : StarCityCase
{
    private Prologue StartAtShop()
    {
        var story = StartDay();
        Do(story, "district_move", "shop");
        return story;
    }

    [Fact]
    public void ResumeInsideFirstLineRestoresOnlyTheSceneAndDoesNotAdvanceTheReadBoundary()
    {
        var reading = new Reading(Pack, ProfileRoot);
        reading.Open("intro");
        Assert.Throws<CampaignException>(() => reading.RecordBeat(2));
        reading.RecordBeat(1);
        Assert.Throws<CampaignException>(() => reading.RecordBeat(1));
        var resumed = new Reading(Pack, ProfileRoot);
        resumed.Open("intro");
        Assert.True(resumed.Resumed);
        Assert.Equal(0, resumed.Index);
        Assert.Equal(1, resumed.Beat);
        Assert.Equal("harbor", resumed.Background);
        Assert.False(resumed.CanSkipRead);
        Assert.Empty(resumed.History("星", null));
        Assert.True(resumed.Next());
        Assert.Equal(0, resumed.Beat);
        Assert.Equal("harbor", resumed.Background);
        Assert.True(resumed.Handle("rewind", "0"));
        Assert.Null(resumed.Background);
        resumed.Close();
        Assert.Throws<CampaignException>(() => resumed.RecordBeat(1));
    }

    [Fact]
    public void MidLineResumeRestoresTheWholeCompositionAndRewindDropsLaterShots()
    {
        var reading = new Reading(Pack, ProfileRoot);
        reading.Open("intro");
        reading.Next();
        reading.RecordBeat(1);
        var resumed = new Reading(Pack, ProfileRoot);
        resumed.Open("intro");
        Assert.True(resumed.Resumed);
        Assert.Equal(new StoryCamera("left", 1.12, 0.3), resumed.Stage.Camera);
        Assert.Contains(resumed.Stage.Cast!, actor => actor.Id == "shiori" && actor.Position == "left");
        Assert.Contains(resumed.Stage.Cast!, actor => actor.Id == "hayate" && actor.Position == "right" && actor.Expression == "normal");
        Assert.True(resumed.Next());
        Assert.Equal("left", resumed.Stage.Camera!.Anchor);
        Assert.True(resumed.Handle("rewind", "0"));
        Assert.Null(resumed.Stage.Camera);
        Assert.Null(resumed.Stage.Cast);
    }

    [Fact]
    public void ResumeKeepsTheOutfitAndReplacingItInvalidatesTheBookmark()
    {
        StoryPack WithLook(string look)
        {
            var scenes = new Dictionary<string, StoryLine[]>(Pack.Scenes);
            var first = scenes["intro"][0];
            var beats = first.Beats.ToArray();
            beats[0] = beats[0] with { Directions = [new(null, null)
            {
                Cast = [new("hayate", "smile", "right", 0) { Appearance = look, BlendSeconds = 0.4 }]
            }] };
            scenes["intro"] = [first with { Beats = beats }, .. scenes["intro"].Skip(1)];
            return Pack with { Scenes = scenes };
        }

        var reading = new Reading(WithLook("coat"), ProfileRoot);
        reading.Open("intro");
        reading.RecordBeat(1);
        var resumed = new Reading(WithLook("coat"), ProfileRoot);
        resumed.Open("intro");
        Assert.True(resumed.Resumed);
        Assert.Equal("coat", Assert.Single(resumed.Stage.Cast!).Appearance);
        var changed = new Reading(WithLook("jacket"), ProfileRoot);
        changed.Open("intro");
        Assert.False(changed.Resumed);
    }

    [Fact]
    public void CorruptBeatsAndChangedStandaloneDirectionsInvalidatePosition()
    {
        var reading = new Reading(Pack, ProfileRoot);
        reading.Open("intro");
        reading.RecordBeat(1);
        var store = new ReadingStore(ProfileRoot, Pack.Id, lobby: false);
        var save = store.Load(null);
        foreach (int index in new[] { -1, 2, int.MaxValue })
        {
            Assert.True(store.TryWrite(null, save with { Position = save.Position! with { Beat = index } }));
            reading.Open("intro");
            Assert.False(reading.Resumed);
        }
        Assert.True(store.TryWrite(null, save));
        var scenes = new Dictionary<string, StoryLine[]>(Pack.Scenes);
        var first = scenes["intro"][0];
        var beats = first.Beats.ToArray();
        beats[0] = beats[0] with { Directions = [new(new("shop", "cut", 0), null)] };
        scenes["intro"] = [first with { Beats = beats }, .. scenes["intro"].Skip(1)];
        var changed = new Reading(Pack with { Scenes = scenes }, ProfileRoot);
        changed.Open("intro");
        Assert.False(changed.Resumed);
        Assert.Equal(0, changed.Beat);
    }

    [Fact]
    public void RewindPersistsTheFirstLineWithoutDroppingReadProgressOrSettlingTwice()
    {
        var story = StartAtShop();
        var visitor = story.Current!;
        Do(story, "visit", "shop");
        Reject(story, "intent", "rewind", "0");
        Do(story, "advance_auto");
        Do(story, "advance_auto");
        Assert.True(story.Dialogue.RequiresSettlement);
        Reject(story, "intent", "rewind", "-1");
        Reject(story, "intent", "rewind", "2");
        Reject(story, "intent", "rewind", "bad");
        long oldRevision = story.Revision;
        Do(story, "rewind", "0");
        Assert.Throws<CampaignException>(() => story.Act(oldRevision, "advance"));
        Assert.False(story.Dialogue.AutoPlay);
        Assert.Equal(visitor.Dp, story.Current!.Dp);
        var resumed = NewGame();
        Do(resumed, "resume", visitor.Id.ToString("N"));
        Assert.True(resumed.Dialogue.Resumed);
        Assert.Equal(0, resumed.Dialogue.Index);
        Do(resumed, "skip_read");
        Assert.True(resumed.Dialogue.RequiresSettlement);
        Do(resumed, "advance");
        Assert.Equal(visitor.Dp + 200, resumed.Current!.Dp);
        Reject(resumed, "intent", "rewind", "0");
        Assert.Equal(visitor.Dp + 200, resumed.Current.Dp);
    }

    [Fact]
    public void RestartResumesAtNextLineAndNeverAutoSettlesAnActivity()
    {
        var story = StartAtShop();
        var visitor = story.Current!;
        Do(story, "visit", "shop");
        Reject(story, "intent", "skip_read");
        Do(story, "advance_auto");
        Assert.True(story.Dialogue.AutoPlay);
        var resumed = NewGame();
        Do(resumed, "resume", visitor.Id.ToString("N"));
        Assert.Equal(Page.Dialogue, resumed.Screen);
        Assert.True(resumed.Dialogue.Resumed);
        Assert.False(resumed.Dialogue.AutoPlay);
        Assert.Equal(1, resumed.Dialogue.Index);
        Assert.Single(resumed.Dialogue.History(visitor.Name, visitor));
        Do(resumed, "advance_auto");
        Assert.True(resumed.Dialogue.RequiresSettlement);
        Assert.False(resumed.Dialogue.AutoPlay);
        Reject(resumed, "intent", "advance_auto");
        Reject(resumed, "intent", "skip_read");
        Assert.Equal(visitor.Dp, resumed.Current!.Dp);
        var store = new ReadingStore(ProfileRoot, Pack.Id, lobby: false);
        var old = store.Load(visitor.Id);
        Do(resumed, "advance");
        Assert.Equal(visitor.Dp + 200, resumed.Current!.Dp);
        Assert.True(store.TryWrite(visitor.Id, old));
        var after = NewGame();
        Do(after, "resume", visitor.Id.ToString("N"));
        Assert.Equal(Page.City, after.Screen);
        Reject(after, "completed", "visit", "shop");
    }

    [Fact]
    public void BackClearsPositionButReadSkipStopsAtNewTextAndAtSettlement()
    {
        var run = StartAtShop();
        Do(run, "visit", "shop");
        Do(run, "advance");
        Do(run, "back");
        var restored = NewGame();
        Do(restored, "resume", run.Current!.Id.ToString("N"));
        Assert.Equal(Page.City, restored.Screen);
        Do(restored, "visit", "shop");
        Do(restored, "skip_read");
        Assert.Equal(1, restored.Dialogue.Index);
        Reject(restored, "intent", "skip_read");
        Do(restored, "advance");
        Do(restored, "advance");
        Do(restored, "rest");
        Do(restored, "confirm");
        Do(restored, "district_move", "shop");
        Do(restored, "visit", "shop");
        Assert.Equal("shop_round", restored.Dialogue.Scene);
        Reject(restored, "intent", "skip_read");
        Do(restored, "advance");
        Assert.True(restored.Dialogue.RequiresSettlement);
        Assert.Empty(restored.Current!.CompletedToday);
    }

    [Fact]
    public void WholeSceneSkipDoesNotReadLinesAndLobbyBookmarksAreIsolated()
    {
        var desk = NewLobby();
        void Act(string action) => desk.Act(desk.Revision, action);
        Act("enter");
        Act("new");
        Act("skip");
        Act("back");
        Act("new");
        Assert.False(desk.Reception.Conversation.CanSkipRead);
        Act("advance");
        desk = NewLobby();
        Act("enter");
        Act("new");
        Assert.Equal(1, desk.Reception.Conversation.Index);
        Assert.True(desk.Reception.Conversation.Resumed);
        Act("back");
        Act("new");
        Act("skip_read");
        Assert.False(desk.Reception.Conversation.CanSkipRead);
        Assert.Equal(1, desk.Reception.Conversation.Index);
        Assert.Null(new ReadingStore(ProfileRoot, Pack.Id, lobby: false).Load(null).Position);
    }

    [Fact]
    public void StaleContentCorruptFilesAndOtherProfilesCannotRestoreProgress()
    {
        var first = StartAtShop();
        Do(first, "visit", "shop");
        Do(first, "advance");
        var second = StartAtShop();
        Do(second, "visit", "shop");
        Assert.False(second.Dialogue.CanSkipRead);
        Assert.False(second.Dialogue.Resumed);

        var scenes = new Dictionary<string, StoryLine[]>(Pack.Scenes);
        scenes["shop"] = [.. scenes["shop"]];
        scenes["shop"][0] = scenes["shop"][0] with { Text = "改写过的第一句。" };
        var changed = new Prologue(Pack with { Scenes = scenes }, Cards, ProfileRoot);
        Do(changed, "resume", first.Current!.Id.ToString("N"));
        Assert.Equal(Page.City, changed.Screen);
        Do(changed, "visit", "shop");
        Assert.False(changed.Dialogue.CanSkipRead);
        string file = Directory.GetFiles(Path.Combine(ProfileRoot, "reading"), $"*{first.Current.Id:N}.reading").Single();
        File.WriteAllText(file, "{");
        var recovered = NewGame();
        Do(recovered, "resume", first.Current.Id.ToString("N"));
        Assert.Equal(Page.City, recovered.Screen);
        Assert.Equal(first.Current.Dp, recovered.Current!.Dp);
    }
}
