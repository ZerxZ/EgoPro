using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ReadingPacingTests : StarCityCase
{
    [Fact]
    public void HistoryDoesNotAdvanceOrRevealCurrentAndExcludedLines()
    {
        StoryLine[] lines =
        [
            new("两人", "早安，{name}。"),
            new("青音", "提示") { IncludeInBacklog = false },
            new("青夜", "稍等。"),
            new("青里", "下一句。")
        ];
        var reading = new Reading(Pack with { Scenes = new Dictionary<string, StoryLine[]> { ["visit"] = lines } });
        reading.Open("visit");
        Assert.Empty(reading.History("星", null));
        Assert.True(reading.Next());
        Assert.True(reading.Next());
        Assert.Equal(("两人", "早安，[>]{deck}。"), Assert.Single(reading.History("[>]{deck}", null)));
        Assert.Equal(2, reading.Index);
        Assert.Null(Assert.Single(reading.HistoryEntries("星", null)).Target);
        Assert.Throws<CampaignException>(() => reading.Handle("rewind", "0"));
        Assert.Throws<CampaignException>(() => reading.Handle("rewind", "1"));
        Assert.True(reading.Next(autoPlay: true));
        Assert.True(reading.Handle("rewind", "2"));
        Assert.False(reading.AutoPlay);
        reading.Close();
        Assert.Throws<CampaignException>(() => reading.Handle("rewind", "0"));
        reading.Open("visit");
        Assert.Empty(reading.History("星", null));
    }

    [Fact]
    public void FinalActivityAlwaysRequiresAPositiveConfirmation()
    {
        var activity = Pack.Activities[0];
        var line = new StoryLine("青音", "给{name}。") { Beats = [new StoryBeat("给{name}。", 0)] };
        var pack = Pack with { Scenes = new Dictionary<string, StoryLine[]> { [activity.Scene] = [line, line] } };
        var reading = new Reading(pack);
        reading.Open(activity.Scene, activity);
        Assert.Equal(0d, Assert.Single(reading.RenderBeats("星", null)).DelaySeconds);
        Assert.True(reading.Next());
        var beats = reading.RenderBeats("[>]{deck}", null);
        Assert.Equal("给[>]{deck}。", beats[0].Text);
        Assert.Null(beats[1].DelaySeconds);
        Assert.Equal(2, reading.Count);
        Assert.Single(line.Beats);
        reading.Open(activity.Scene);
        Assert.True(reading.Next());
        Assert.Single(reading.RenderBeats("星", null));
    }
}
