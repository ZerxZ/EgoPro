using System.Threading.Channels;
using EgoPro.Game.Checks;
using Xunit;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeChainTests
{
    [Fact]
    public async Task SimultaneousTriggersFollowTheChosenOrderAndNegationsReferToTheirOwnLinks()
    {
        var (files, decks) = ChainExercise.Create();
        var arena = new NativeArena(files, decks);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var cues = new List<DuelCue>();
        var prompts = new List<(int Choices, long OpenChain)>();
        var spectator = new List<SpectatorFrame>();
        var result = await arena.PlayAsync("player", "passive", input.Reader, Receive, limit.Token, observer: spectator.Add);

        var starts = cues.Where(c => c.Kind == "activate").ToArray();
        Assert.Equal([1, 1, 2, 3, 4, 5], starts.Select(c => c.Link));
        Assert.Equal([0, 5, 4, 3, 2, 1], starts.Select(c => c.Activation?.Index ?? -1));
        long instance = Assert.Single(starts.Select(c => c.Activation?.Instance ?? 0).Distinct());
        Assert.True(instance > 0);

        // 同一实例连续发起两条链。首个必发询问时上一条链已关闭，选定后跨帧保留新链。
        long chain = Assert.Single(starts.Skip(1).Select(c => c.ChainId).Distinct());
        Assert.True(starts[0].ChainId > 0 && chain > starts[0].ChainId);
        Assert.Equal([(5, 0L), (4, chain), (3, chain), (2, chain)], prompts);

        // 逆序处理时，无效消息指向被无效的环，不能错记成当前正在处理的环。
        var steps = cues.Where(c => c.Kind is "resolve" or "negated" or "disabled").ToArray();
        Assert.All(steps, step => Assert.Equal(chain, step.ChainId));
        Assert.Equal([5, 5, 4, 4, 1], steps.Select(c => c.ResolvingLink));
        Assert.Contains(5, steps[2].FinishedLinks);
        Assert.Contains(5, steps[4].FinishedLinks);
        Assert.Contains(4, steps[4].FinishedLinks);
        Assert.DoesNotContain(2, steps[4].FinishedLinks);
        Assert.DoesNotContain(3, steps[4].FinishedLinks);
        Assert.Equal([
            ("resolve", 5, 1), ("negated", 2, 4),
            ("resolve", 4, 2), ("disabled", 3, 3),
            ("resolve", 1, 5)
        ], steps.Select(c => (c.Kind, c.Link, c.Activation?.Index ?? -1)));
        var damage = Assert.Single(cues, c => c.Kind == "damage");
        Assert.Equal(("B", chain, 1, 8000), (damage.Side, damage.ChainId, damage.Link, damage.Amount));
        Assert.Equal((Outcome.TeamA, 8000, 0), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        var events = spectator.SelectMany(f => f.Cues).ToArray();
        Assert.Equal(starts.Select(c => c.Activation?.Index), events.Where(c => c.Kind == "activate").Select(c => c.Activation?.Index));
        Assert.Equal(steps.Select(c => (c.Kind, c.Link, c.ResolvingLink)), events
            .Where(c => c.ChainId == chain && c.Kind is "resolve" or "negated" or "disabled")
            .Select(c => (c.Kind, c.Link, c.ResolvingLink)));
        Assert.Equal(0, spectator[^1].OpenChainId);

        void Receive(PlayerFrame frame)
        {
            cues.AddRange(frame.Cues);
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id < 40, $"Repeated {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            PlayerChoice choice;
            if (ask.Type == "select_chain")
            {
                Assert.False(ask.CanCancel);
                Assert.All(choices, item => Assert.Equal("chain_activate", item.Kind));
                Assert.Equal(Enumerable.Range(1, choices.Length), choices.Select(c => c.EffectIndex));
                Assert.Single(choices.Select(item => (item.Code, item.Zone, item.Slot)).Distinct());
                prompts.Add((choices.Length, frame.OpenChainId));
                choice = choices[^1];
            }
            else
                choice = ask.Type == "select_idle_cmd" ? choices.First(c => c.Kind == "activate") : choices[0];
            input.Writer.TryWrite(new(frame.Board.Session, ask.Id, [choice.Index]));
        }
    }
}
