using System.Threading.Channels;
using EgoPro.Headless;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class PlayerSeatTests(ITestOutputHelper log)
{
    [Fact]
    public async Task PrivateSeatPlaysAnEntireSingleWithStaleInputAndExplicitDecisions()
    {
        var arena = DuelProject.Open(Path.Combine(AppContext.BaseDirectory, "starcity"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var frames = new List<PlayerFrame>();
        var seen = new HashSet<string>();
        long lastTicket = 0;
        var result = await arena.PlayAsync("astral_mecha", "vanguard_leon", input.Reader, Receive, limit.Token);
        Assert.Contains(frames, f => f.Hand.Length >= 5 && f.Hand.All(code => code > 0));
        Assert.Contains("select_idle_cmd", seen);
        var rounds = frames.Select(f => f.Opening).OfType<OpeningHands>().ToArray();
        Assert.NotEmpty(rounds);
        Assert.All(rounds, hands => Assert.Equal(0, hands.Mine));
        Assert.All(rounds.SkipLast(1), hands => Assert.Equal("draw", hands.Outcome));
        Assert.Equal(rounds[^1].Outcome == "win", seen.Contains("select_turn_order"));
        Assert.NotEqual("draw", rounds[^1].Outcome);
        Assert.Equal(result.TeamALp, frames[^1].Board.TeamA.Lp);
        Assert.Equal(result.TeamBLp, frames[^1].Board.TeamB.Lp);
        if (result.Reason == 1)
            Assert.Equal(0, result.Winner == Outcome.TeamA ? result.TeamBLp : result.TeamALp);
        Assert.All(result.Seats, s => Assert.Equal(s.Requests, s.Replies));
        log.WriteLine($"winner={result.Winner} turns={result.Turns} attacks={result.Attacks} summons={result.Summons}");

        void Receive(PlayerFrame frame)
        {
            frames.Add(frame);
            Assert.All(frame.Board.TeamB.Monsters.Concat(frame.Board.TeamB.Spells).Where(c => c.FaceDown),
                card => Assert.Equal(0, card.Code));
            if (frame.Prompt is not { } prompt) return;
            Assert.True(prompt.Id < 450, $"Repeated {prompt.Type} / {frame.Error} / {frame.Board.Turn}");
            if (seen.Add(prompt.Type))
                log.WriteLine($"turn={frame.Board.Turn} {prompt.Type} {prompt.Min}/{prompt.Max} hand={frame.Hand.Length} extra={frame.Extra.Length} " +
                    string.Join("; ", prompt.Choices.Select(c => $"{c.Index} {c.Kind} {c.Code} {c.Side}.{c.Zone}[{c.Slot}] {c.Position}")));
            Assert.True(prompt.Id > lastTicket);
            lastTicket = prompt.Id;
            string session = frame.Board.Session;
            if (lastTicket == 1)
            {
                input.Writer.TryWrite(new("old-match", prompt.Id, [0]));
                input.Writer.TryWrite(new(session, prompt.Id, [-1]));
                return;
            }
            if (lastTicket == 2) Assert.Equal("error.choice", frame.Error);
            int[] indices = Pick(prompt);
            input.Writer.TryWrite(new(session, prompt.Id, indices));
            input.Writer.TryWrite(new(session, prompt.Id, indices));
        }
    }

    [Fact]
    public async Task LeavingAtFirstQuestionReleasesTheRoomWithoutAnswering()
    {
        var arena = DuelProject.Open(Path.Combine(AppContext.BaseDirectory, "starcity"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var input = Channel.CreateUnbounded<PlayerReply>();
        string? previous = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var leave = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
            string? session = null;
            var task = arena.PlayAsync("lyra_magica", "chrono_dragon", input.Reader, frame =>
            {
                if (frame.Prompt is null) return;
                session = frame.Board.Session;
                leave.Cancel();
            }, leave.Token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
            Assert.NotNull(session);
            Assert.NotEqual(previous, session);
            previous = session;
        }
    }

    [Theory]
    [InlineData(PartnerMode.Control)]
    [InlineData(PartnerMode.Guard)]
    [InlineData(PartnerMode.Independent)]
    [InlineData(PartnerMode.Share)]
    public async Task TagKeepsPrivateHandsAndReplyTicketsBoundToTheSeat(PartnerMode mode)
    {
        var arena = DuelProject.Open(Path.Combine(AppContext.BaseDirectory, "starcity"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var asked = new HashSet<int>();
        var holders = new HashSet<int>();
        long last = 0;
        bool seen = false;
        int reviews = 0;
        var report = await arena.PlayTagAsync(["astral_mecha","vanguard_leon","vanguard_leon","astral_mecha"],
            mode, input.Reader, Receive, limit.Token);
        Assert.Equal(4, report.Seats.Count);
        Assert.Contains(0, asked);
        Assert.Contains(1, holders);
        Assert.Equal(mode != PartnerMode.Independent, seen);
        if (mode == PartnerMode.Control) Assert.Contains(1, asked);
        if (mode is PartnerMode.Share or PartnerMode.Independent) Assert.DoesNotContain(1, asked);
        Assert.All(report.Seats, s => Assert.Equal(s.Requests, s.Replies));
        log.WriteLine($"turns={report.Turns} tickets={last} review={reviews} winner={report.Winner}");

        void Receive(PlayerFrame frame)
        {
            if (frame.Board.Turn > 0) holders.Add(frame.Board.ActiveSeat);
            if (frame.Partner is { } partner)
            {
                Assert.NotEqual(PartnerMode.Independent, mode);
                Assert.Equal(1, partner.Seat);
                seen |= partner.Hand.Any(code => code > 0);
            }
            if (frame.LocalSeat == 1 && mode == PartnerMode.Independent) Assert.Empty(frame.Hand);
            if (frame.Prompt is not { } prompt) return;
            Assert.True(prompt.Id > last && prompt.Id < 500, $"stale or repeated {prompt.Type} / {frame.Error}");
            last = prompt.Id;
            if (frame.Reviewing)
            {
                reviews++;
                Assert.Equal(PartnerMode.Guard, mode);
                Assert.Equal(1, frame.LocalSeat);
            }
            if (frame.Board.Turn > 0) asked.Add(frame.LocalSeat);
            if (!frame.Reviewing || frame.Manual || frame.Error != null) Assert.Empty(frame.Proposal);
            int[] choice = frame.Proposal.IsEmpty ? Pick(prompt) : [.. frame.Proposal];
            input.Writer.TryWrite(new(frame.Board.Session, last - 1, [0]));
            input.Writer.TryWrite(new(frame.Board.Session, last, choice));
        }
    }

    [Fact]
    public async Task LocalAnalysisUsesSeparateSeatHandsEvenWhenDecksRepeat()
    {
        var arena = DuelProject.Open(Path.Combine(AppContext.BaseDirectory, "starcity"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var seen = new HashSet<int>();
        await arena.WatchLocalAsync(Enumerable.Repeat("vanguard_leon", 4).ToArray(), frame =>
        {
            Assert.Equal(4, frame.Seats.Length);
            Assert.True(frame.Seats[frame.Board.ActiveSeat].Active);
            foreach (var s in frame.Seats.Where(s => s.Hand.Any(c => c > 0))) seen.Add(s.Seat);
        }, limit.Token);
        Assert.Equal(4, seen.Count);
    }

    // 简短的操作脚本，只存在于测试项目。真人席在正式游戏中必须等待操作。
    private static int[] Pick(PlayerPrompt prompt)
    {
        string[] priority = ["pass_chain", "finish", "no", "summon", "attack", "to_battle_phase", "to_end_phase"];
        foreach (var kind in priority)
        {
            var chosen = prompt.Choices.FirstOrDefault(c => c.Kind == kind);
            if (chosen != null) return [chosen.Index];
        }
        return prompt.Choices.Take(Math.Max(1, prompt.Min)).Select(c => c.Index).ToArray();
    }
}
