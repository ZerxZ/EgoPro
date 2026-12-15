using System.Threading.Channels;
using EgoPro.Game.Checks;
using Xunit;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeGuardTests
{
    [Fact]
    public async Task PartnerAsksAgainAfterDeclineAndRepricesHalfLifeAfterEachHandoff()
    {
        var (files, decks) = GuardExercise.Create();
        var arena = new NativeArena(files, decks);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var replies = Channel.CreateUnbounded<PlayerReply>();
        var turns = new List<(int Seat, int Mine, int Opponent)>();
        var payments = new List<int>();
        var declared = new List<int>();
        long last = 0;
        var report = await arena.PlayTagAsync(["player", "ally", "passive", "passive"],
            PartnerMode.Guard, replies.Reader, Receive, limit.Token);

        Assert.Equal(report.FirstTeam == "A" ? 11 : 12, report.Turns);
        Assert.Equal([
            (0, 16000, 16000), (1, 16000, 16000), // 拒绝，场面与共享 LP 不变。
            (0, 16000, 16000), (1, 16000, 16000),
            (0, 8000, 6000), (1, 8000, 6000)
        ], turns);
        Assert.Equal([8000, 4000], payments);
        Assert.Equal([10000, 6000], declared);
        Assert.Equal((Outcome.TeamA, 4000, 0), (report.Winner, report.TeamALp, report.TeamBLp));
        Assert.All(report.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            foreach (var cue in frame.Cues.Where(c => c.Kind == "cost"))
            {
                Assert.Equal("A", cue.Side);
                payments.Add(cue.Amount);
            }
            if (frame.Proposal.IsEmpty) Assert.Null(frame.SharedCost);
            if (frame.Prompt is not { } ask) return;
            Assert.Null(frame.Error);
            Assert.InRange(ask.Id, last + 1, 100);
            last = ask.Id;
            var board = frame.Board;
            void Reply(params int[] picks) => replies.Writer.TryWrite(new(board.Session, ask.Id, picks));
            if (ask.Type == "announce_number")
            {
                Assert.True(frame.Reviewing && frame.Manual && frame.LocalSeat == 1);
                var source = Assert.IsType<EffectActivation>(ask.ResolvingEffect);
                Assert.Equal(("A", 0), (source.Side, source.Index));
                Assert.Contains(source.Code, decks[1].Main);
                Assert.Empty(frame.Proposal);
                Assert.Equal([6000, 8000, 10000], ask.Choices.Select(choice => choice.Value));
                Assert.Equal(declared.Count == 0 ? 8000 : 4000, board.TeamA.Lp);
                var pick = declared.Count == 0 ? ask.Choices[^1] : ask.Choices[0];
                declared.Add(pick.Value);
                Reply(pick.Index);
                return;
            }
            if (ask.Type != "select_idle_cmd")
            {
                Assert.Empty(frame.Proposal);
                var pass = ask.Choices.FirstOrDefault(c => c.Kind is "pass_chain" or "no" or "finish");
                if (pass != null) Reply(pass.Index);
                else Reply([.. ask.Choices.Take(Math.Max(1, ask.Min)).Select(c => c.Index)]);
                return;
            }

            Assert.Equal("A", board.ActiveTeam);
            Assert.Equal(board.ActiveSeat, frame.LocalSeat);
            Assert.False(frame.Manual);
            Assert.NotEmpty(frame.Hand);
            Assert.All(frame.Hand, code => Assert.Contains(code, decks[frame.LocalSeat].Main));
            var ally = Assert.IsType<SeatCards>(frame.Partner);
            Assert.Equal(frame.LocalSeat == 1, ally.Active);
            Assert.All(ally.Hand, code => Assert.Contains(code, decks[1].Main));
            turns.Add((frame.LocalSeat, board.TeamA.Lp, board.TeamB.Lp));
            int end = ask.Choices.First(c => c.Kind == "to_end_phase").Index;
            if (frame.LocalSeat == 0)
            {
                Assert.False(frame.Reviewing);
                Assert.Empty(frame.Proposal);
                Reply(end);
                return;
            }

            Assert.True(frame.Reviewing);
            Assert.Equal(frame.Hand.ToArray(), ally.Hand.ToArray());
            int proposed = Assert.Single(frame.Proposal);
            var action = ask.Choices[proposed];
            Assert.Equal(("activate", "Hand", 0), (action.Kind, action.Zone, action.EffectIndex));
            Assert.Equal(frame.Hand[action.Slot], action.Code);
            var cost = Assert.IsType<PartnerLpPreview>(frame.SharedCost);
            int before = board.TeamA.Lp;
            Assert.Equal((before, before / 2, before - before / 2, true),
                (cost.Before, cost.Amount, cost.After, cost.Half));

            // 第一次改选，之后两次同意。跨席位迟到的相反答复不能替下一张票据作答。
            bool decline = turns.Count == 2;
            Reply(decline ? end : proposed);
            Reply(decline ? proposed : end);
        }
    }
}
