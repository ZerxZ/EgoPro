using Xunit;

namespace EgoPro.Duel.Tests;

public sealed class PublicRecordingTests
{
    [Fact]
    public void ReplayDiscardsHiddenIdentitiesAndDoesNotAdvanceForPrivateChanges()
    {
        var replay = new PublicRecording();
        var side = new SpectatorSide(8000, 5, 35, 3, 0, 0, [new(1, 90000099, 2100, 1600, true, true)], []);
        var turn = new SpectatorFrame("match", 17, 1, "Main1", "A", side, side, 0)
            { Voices = [new(0, 1, "draw")], Cues = [new("activate", "A", Code: 90000099)], OpenChainId = 1 };
        replay.Capture(turn);
        replay.Capture(turn with { Sequence = 28, TeamA = side with { Monsters = [new(1, 90000101, 0, 0, true, true)] } });
        replay.Capture(turn with { Sequence = 32, TeamB = side with { Lp = 7100 } });
        var data = replay.Encode("match");
        Assert.Empty(PublicRecording.Decode(data, "other", 1));
        Assert.Empty(PublicRecording.Decode([1, 2, 3], "match", 1));
        var frames = PublicRecording.Decode(data, "match", 1);
        Assert.Equal(2, frames.Length);
        Assert.Empty(frames[0].Voices);
        Assert.Empty(frames[0].Cues);
        Assert.Equal(0, frames[0].OpenChainId);
        Assert.Equal(new SpectatorCard(1, 0, 0, 0, true, true), Assert.Single(frames[0].TeamA.Monsters));
        Assert.Equal(0, Assert.Single(frames[0].TeamB.Monsters).Code);
        Assert.Equal(7100, frames[1].TeamB.Lp);
    }
}
