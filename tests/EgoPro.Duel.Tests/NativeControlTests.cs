using System.Threading.Channels;
using EgoPro.Game.Checks;
using Xunit;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeControlTests
{
    [Fact]
    public async Task TemporaryControlMovesOnlyTheDefenderAndExpiresOnTheOpponentsTurn()
    {
        var (files, decks) = ControlExercise.Create();
        var arena = new NativeArena(files, decks);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var frames = new List<PlayerFrame>();
        var result = await arena.PlayAsync("player", "passive", input.Reader, Receive, limit.Token);

        // 两只同名怪兽并排时，不能按卡号选择原位。攻击表示保持在 A 的 1 号格。
        var holding = Assert.Single(frames, f => f.Prompt?.Type == "select_idle_cmd" &&
            f.Board.TeamA.Monsters.Length == 2).Board;
        Assert.Equal("A", holding.ActiveTeam);
        Assert.Empty(holding.TeamB.Monsters);
        var own = Assert.Single(holding.TeamA.Monsters, card => !card.Defending);
        var borrowed = Assert.Single(holding.TeamA.Monsters, card => card.Defending);
        Assert.Equal((ControlExercise.Monster, false, 1), (own.Code, own.FaceDown, own.Zone));
        Assert.Equal((ControlExercise.Monster, false, 3), (borrowed.Code, borrowed.FaceDown, borrowed.Zone));
        Assert.Contains(frames, f => f.Board.Turn == holding.Turn &&
            f.Board.TeamA.Monsters is [{ Zone: 1, Code: ControlExercise.Monster, Defending: false }] &&
            f.Board.TeamB.Monsters is [{ Zone: 2, Code: ControlExercise.Monster, Defending: true }]);

        var final = frames[^1].Board;
        Assert.Equal((holding.Turn + 1, "B"), (final.Turn, final.ActiveTeam));
        Assert.Equal(own, Assert.Single(final.TeamA.Monsters));
        var returned = Assert.Single(final.TeamB.Monsters);
        Assert.Equal(borrowed with { Zone = returned.Zone }, returned);
        Assert.InRange(returned.Zone, 0, 4);

        // 归还场格由核心和对手决定，事件必须与最终公开场面一致。
        var moves = frames.SelectMany(f => f.Cues.Where(c => c.Kind == "control")
            .Select(c => (f.Board.Turn, Cue: c))).ToArray();
        Assert.All(moves, move =>
        {
            Assert.Equal(("MonsterZone", "MonsterZone"), (move.Cue.Zone, move.Cue.Destination));
            Assert.True(move.Cue.TargetDefending);
            Assert.Equal(ControlExercise.Monster, move.Cue.Code);
        });
        Assert.Equal([
            (holding.Turn, "B", 2, "A", borrowed.Zone),
            (final.Turn, "A", borrowed.Zone, "B", returned.Zone)
        ], moves.Select(m => (m.Turn, m.Cue.Side, m.Cue.Slot, m.Cue.DestinationSide, m.Cue.TargetSlot)));
        Assert.Equal((Outcome.TeamA, 8000, 0), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            frames.Add(frame);
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id < 40, $"Repeated {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            var pick = ask.Type == "select_idle_cmd"
                ? choices.First(c => c.Kind == (frame.Board.TeamA.Monsters.IsEmpty ? "activate" : "to_end_phase"))
                : choices.FirstOrDefault(c => c.Kind is "pass_chain" or "no", choices[0]);
            input.Writer.TryWrite(new(frame.Board.Session, ask.Id, [pick.Index]));
        }
    }
}
