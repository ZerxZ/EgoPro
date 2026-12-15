using EgoPro.Duel.Cards;
using EgoPro.Headless;
using YGOProSharp.NativeApi;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Duel.Tests;

// WindBot 和原生卡库在进程内共享。让测试按局排队，避免其他用例的等待耗尽房间的超时预算。
[Collection(nameof(NativeArena))]
public sealed partial class NativeArenaTests(ITestOutputHelper log)
{
    private static NativeArena Open() => DuelProject.Open(Path.Combine(AppContext.BaseDirectory, "starcity"));

    [Fact]
    public async Task SingleAndTagFinishInSeparateNativeRoomsWithoutWorldOrStory()
    {
        var arena = Open();
        Assert.Equal(61, arena.CardCount);
        Assert.Equal(["astral_mecha", "lyra_magica", "chrono_dragon",
            "ego_resonance", "starlight_aria", "vanguard_leon"], arena.DeckIds);
        using var cancel = new CancellationTokenSource();
        var stopped = arena.WatchAsync(["astral_mecha", "lyra_magica"], cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stopped);

        var single = await Play("astral_mecha", "lyra_magica");
        var tag = await Play("chrono_dragon", "astral_mecha", "lyra_magica", "chrono_dragon");
        Assert.NotEqual(single.Session, tag.Session);
        var mixed = await Play("ego_resonance", "starlight_aria", "vanguard_leon", "astral_mecha");
        Assert.NotEqual(tag.Session, mixed.Session);

        async Task<DuelReport> Play(params string[] decks)
        {
            var frames = new List<SpectatorFrame>();
            var progress = new List<SpectatorProgress>();
            var result = await arena.WatchAsync(decks, publish: frames.Add, progress: progress.Add);
            Assert.NotEmpty(progress);
            for (int i = 0; i < progress.Count; i++)
            {
                var sample = progress[i];
                Assert.Equal(result.Session, sample.Session);
                Assert.Equal(i + 1L, sample.Sequence);
                Assert.All(sample.WaitingSeats, seat => Assert.InRange(seat, 0, decks.Length - 1));
            }
            Assert.NotEmpty(frames);
            Assert.Contains(result.FirstTeam, new[] { "A", "B" });
            Assert.Equal(result.Turns, frames[^1].Turn);
            Assert.Equal(result.TeamALp, frames[^1].TeamA.Lp);
            Assert.Equal(result.TeamBLp, frames[^1].TeamB.Lp);
            Assert.Equal(result.Chains, frames.Sum(f => f.Voices.Count(v => v.Kind is "activate" or "chain")));
            Assert.Equal(result.Chains, frames.Sum(f => f.Cues.Count(c => c.Kind == "activate")));
            Assert.Equal(result.Attacks, frames.Sum(f => f.Cues.Count(c => c.Kind == "attack")));
            Assert.Equal(0, frames[^1].OpenChainId);
            var spokenDraws = new HashSet<int>();
            for (int i = 0; i < frames.Count; i++)
            {
                var frame = frames[i];
                Assert.Equal(result.Session, frame.Session);
                Assert.Equal(i + 1L, frame.Sequence);
                Assert.InRange(frame.Turn, i == 0 ? 1 : frames[i - 1].Turn, result.Turns);
                Assert.Contains(frame.ActiveTeam, new[] { "A", "B" });
                Assert.Equal(result.FirstTeam, frame.FirstTeam);
                int team = (frame.FirstTeam == "A" ? 0 : 1) ^ ((frame.Turn - 1) % 2);
                Assert.Equal(team == 0 ? "A" : "B", frame.ActiveTeam);
                Assert.Equal(decks.Length == 2 ? team : team * 2 + (frame.Turn - 1) / 2 % 2, frame.ActiveSeat);
                foreach (var voice in frame.Voices)
                {
                    Assert.Equal(frame.Turn, voice.Turn);
                    Assert.InRange(voice.Seat, 0, decks.Length - 1);
                    if (voice.Kind != "draw") continue;
                    Assert.Equal("Draw", frame.Phase);
                    Assert.Equal(frame.ActiveSeat, voice.Seat);
                    Assert.True(spokenDraws.Add(voice.Turn));
                }
                Assert.All(new[] { frame.TeamA, frame.TeamB }, side =>
                {
                    Assert.True(side.HandCount >= 0);
                    foreach (var card in side.Monsters.Concat(side.Spells))
                    {
                        if (card.FaceDown) Assert.Equal((0, 0, 0), (card.Code, card.Attack, card.Defense));
                        else Assert.True(card.Code > 0);
                    }
                });
            }
            Assert.NotEmpty(spokenDraws);
            log.WriteLine($"frames={frames.Count} monsters={frames.Max(f => f.TeamA.Monsters.Length + f.TeamB.Monsters.Length)} " +
                $"phase={string.Join(",", frames.Select(f => f.Phase).Distinct())}");
            log.WriteLine($"native seats={decks.Length} first={result.FirstTeam} turns={result.Turns} winner={result.Winner} " +
                $"lp={result.TeamALp}/{result.TeamBLp} prompts={result.SpectatorPrompts} draws={result.CheckedDraws}");
            Assert.True(result.Turns > 0);
            Assert.True(result.Summons > 0);
            Assert.True(result.CheckedDraws >= 10);
            Assert.Equal(0, result.SpectatorPrompts);
            Assert.Equal(result.Turns - 1, result.CompletedTurns);
            Assert.InRange(result.EmptyTurns, 0, result.CompletedTurns);
            Assert.Equal(decks.Length, result.Seats.Count);
            Assert.All(result.Seats, s =>
            {
                log.WriteLine(s.ToString());
                Assert.Equal(s.Requests, s.Replies);
                Assert.Equal("None", s.Pending);
            });
            Assert.True(result.Seats.Sum(s => s.Actions) > 0);
            if (result.Reason == 1)
            {
                if (result.Winner == Outcome.TeamA) Assert.Equal(0, result.TeamBLp);
                if (result.Winner == Outcome.TeamB) Assert.Equal(0, result.TeamALp);
            }
            return result;
        }
    }

    [Fact]
    public void BrokenEffectFailsDuringNativeRegistration()
    {
        const string card = "data/cards/astral_mecha/90000305.erc";
        var files = new Dictionary<string, string>
        {
            [card] = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "starcity", card)),
            ["scripts/cards/c90000305.lua"] = "function c90000305.initial_effect(c)"
        };
        var catalog = new ArenaCatalog(files, []);
        using var runtime = new NativeOcgRuntime();
        catalog.Initialize(runtime);
        Assert.Throws<InvalidDataException>(() => catalog.VerifyScripts(runtime.DuelFactory));
    }

    [Theory]
    [InlineData("-- @egopro base base")]
    [InlineData("-- @egopro ../outside")]
    [InlineData("-- @egopro missing")]
    public void InvalidFragmentsAbortBeforeStartingASeat(string declaration)
    {
        var files = new Dictionary<string,string>
        {
            ["scripts/cards/c90000305.lua"] = declaration + "\nfunction c90000305.initial_effect(c) end",
            ["scripts/cards/lib/base.lua"] = "-- fixture"
        };
        Assert.Throws<InvalidDataException>(() => ScriptLibrary.Bind([90000305], files));
    }

    [Fact]
    public async Task InvalidAndCancelledTablesNeverReturnAPretendOutcome()
    {
        var arena = Open();
        await Assert.ThrowsAsync<ArgumentException>(() => arena.WatchAsync(["astral_mecha"]));
        await Assert.ThrowsAsync<ArgumentException>(() => arena.WatchAsync(["unknown", "lyra_magica"]));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            arena.WatchAsync(["astral_mecha", "lyra_magica"], new CancellationToken(true)));
    }
}
