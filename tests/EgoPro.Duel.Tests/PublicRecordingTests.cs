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

    [Fact]
    public void UnknownPileCountsFromGraveDeckSwapDecodeWhileInvalidCountsRemainBlocked()
    {
        var normal = new SpectatorSide(8000, 5, 35, 15, 0, 0, [], []);
        var replay = new PublicRecording();
        replay.Capture(new SpectatorFrame("swap", 1, 1, "Main1", "A", normal, normal, 0, "A"));
        replay.Capture(new SpectatorFrame("swap", 2, 1, "Main1", "A",
            normal with { DeckCount = -1, ExtraCount = -1, GraveCount = 20 }, normal, 0, "A"));
        replay.Capture(new SpectatorFrame("swap", 3, 2, "Main1", "B",
            normal with { DeckCount = -1, ExtraCount = -1, GraveCount = -1 },
            normal with { DeckCount = 18, ExtraCount = 4, GraveCount = -1 }, 1, "A"));
        var decoded = PublicRecording.Decode(replay.Encode("swap"), "swap", 2);
        Assert.Equal(3, decoded.Length);
        Assert.Equal((-1, -1, 20), (decoded[1].TeamA.DeckCount, decoded[1].TeamA.ExtraCount, decoded[1].TeamA.GraveCount));
        Assert.Equal((-1, -1, -1), (decoded[2].TeamA.DeckCount, decoded[2].TeamA.ExtraCount, decoded[2].TeamA.GraveCount));
        Assert.Equal((18, 4, -1), (decoded[2].TeamB.DeckCount, decoded[2].TeamB.ExtraCount, decoded[2].TeamB.GraveCount));

        foreach (var invalid in new[]
        {
            normal with { DeckCount = -1, ExtraCount = 3 },
            normal with { DeckCount = 10, ExtraCount = -1 },
            normal with { HandCount = -1 },
            normal with { BanishedCount = -1 },
            normal with { Lp = -1 },
            normal with { DeckCount = -2, ExtraCount = -2 },
            normal with { GraveCount = -2 },
            normal with { GraveCount = 201 },
            normal with { BanishedCount = 201 }
        })
        {
            var bad = new PublicRecording();
            bad.Capture(new SpectatorFrame("bad", 1, 1, "Main1", "A", invalid, normal, 0, "A"));
            Assert.Empty(PublicRecording.Decode(bad.Encode("bad"), "bad", 1));
        }
    }
}
