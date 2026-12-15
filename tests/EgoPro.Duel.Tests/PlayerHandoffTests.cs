using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel.Protocol;
using EgoPro.Duel.Room;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class PlayerHandoffTests
{
    private const int Mine = 90009401;
    private const int Ally = 90009501;

    [Fact]
    public async Task ControlReturnsEachHandAndSharedLifeToTheNextHolderForTwoCycles()
    {
        var arena = Arena();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var replies = Channel.CreateUnbounded<PlayerReply>();
        var actors = new List<int>();
        var paid = new List<int>();
        long last = 0;
        int retry = 0;
        var report = await arena.PlayTagAsync(["mine", "ally", "opponent", "opponent"],
            PartnerMode.Control, replies.Reader, Receive, limit.Token);

        int[] order = report.FirstTeam == "A" ? [0, 2, 1, 3] : [2, 0, 3, 1];
        Assert.Equal(report.FirstTeam == "A" ? 7 : 8, report.Turns);
        Assert.Equal(Enumerable.Range(0, report.Turns).Select(i => order[i % 4]), actors);
        Assert.Equal([0, 1, 0, 1], paid);
        Assert.Equal(2, retry);
        Assert.Equal((Outcome.TeamA, 14000, 0), (report.Winner, report.TeamALp, report.TeamBLp));
        Assert.All(report.Seats, s => Assert.Equal(s.Requests, s.Replies));

        void Receive(PlayerFrame frame)
        {
            var board = frame.Board;
            if (board.Turn > 0)
            {
                if (board.Turn == actors.Count + 1)
                {
                    Assert.Equal("Draw", board.Phase);
                    actors.Add(board.ActiveSeat);
                }
                Assert.Equal(actors.Count, board.Turn);
                Assert.Equal(actors[^1], board.ActiveSeat);
                Assert.Equal(board.ActiveTeam == "A" ? frame.LocalSeat : frame.OpponentSeat, board.ActiveSeat);
            }
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id > last && ask.Id < 90, $"Unexpected ticket at turn {board.Turn} / {ask.Type}");
            last = ask.Id;
            void Reply(int index) => replies.Writer.TryWrite(new(board.Session, ask.Id, [index]));
            if (ask.Type != "select_idle_cmd")
            {
                var pass = ask.Choices.FirstOrDefault(c => c.Kind is "pass_chain" or "no" or "finish");
                Reply((pass ?? ask.Choices[0]).Index);
                return;
            }

            Assert.Equal("A", board.ActiveTeam);
            var partner = Assert.IsType<SeatCards>(frame.Partner);
            Assert.Equal(frame.LocalSeat == 1, partner.Active);
            int first = frame.LocalSeat == 0 ? Mine : Ally;
            Assert.NotEmpty(frame.Hand);
            Assert.All(frame.Hand, code => Assert.InRange(code, first, first + 13));
            Assert.All(partner.Hand, code => Assert.InRange(code, Ally, Ally + 13));
            if (partner.Active) Assert.Equal(frame.Hand.ToArray(), partner.Hand.ToArray());
            Assert.Equal((16000 - paid.Count * 500, 16000 - paid.Count * 4000), (board.TeamA.Lp, board.TeamB.Lp));

            if (frame.LocalSeat == 1 && retry == 0)
            {
                retry++;
                Reply(-1);
                return;
            }
            if (retry == 1)
            {
                Assert.Equal(1, frame.LocalSeat);
                Assert.Equal("error.choice", frame.Error);
                retry++;
            }
            else Assert.Null(frame.Error);

            if (paid.Count == (board.Turn + (board.FirstTeam == "A" ? 1 : 0)) / 2)
                Reply(ask.Choices.First(c => c.Kind == "to_end_phase").Index);
            else
            {
                var play = ask.Choices.First(c => c.Kind == "activate" && c.Zone == "Hand");
                Assert.Equal(frame.Hand[play.Slot], play.Code);
                paid.Add(frame.LocalSeat);
                Reply(play.Index);
            }
            // 重复回复即使留到伙伴上场，也不能占用新票据。
            Reply(-1);
        }
    }

    [Fact]
    public async Task EarlyDisconnectWakesAnUnansweredPartnerPromptWithoutSubmittingAnything()
    {
        using var input = new PlayerInput();
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var seat = client;
        using var host = server;
        input.Watch(seat);
        var replies = Channel.CreateUnbounded<PlayerReply>();
        var pending = input.ReadAsync(replies.Reader, "match", 7, CancellationToken.None).AsTask();
        Assert.False(pending.IsCompleted);
        host.Close();
        Assert.Null(await pending.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.True(input.Closed);
        Assert.False(replies.Reader.TryRead(out _));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            input.ReadAsync(replies.Reader, "match", 7, cancelled.Token).AsTask());
    }

    [Fact]
    public void DisconnectWaitsForFinalDamageAndResultOnThePlayerConnection()
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var host = server;
        using var seat = new PlayerConnection(client, new PlayerBoard(true));
        var received = new List<string>();
        seat.DataReceived += data => received.Add(data[0] == game
            ? ((GameMessage)data[1]).ToString() : ((StocMessage)data[0]).ToString());
        seat.Disconnected += _ => received.Add("closed");
        seat.BeginReceive();
        host.BeginSend([game, (byte)GameMessage.Start, 1, .. new byte[17]]);
        host.BeginSend([game, (byte)GameMessage.Damage, 0, 1, 0, 0, 0]);
        host.BeginSend([game, (byte)GameMessage.Win, 1, 1]);
        host.BeginSend([(byte)StocMessage.DuelEnd]);
        host.Close();
        Assert.True(seat.Advance());
        Assert.Equal(["Start", "Damage"], received);
        Assert.False(seat.Advance());
        Assert.Equal(["Start", "Damage", "Win", "DuelEnd", "closed"], received);
    }

    // 每位操作者任意起手都能支付一次费用，第四次必定结束。两名 AI 的相同预组无可造成伤害的效果。
    private static NativeArena Arena()
    {
        var files = new Dictionary<string, string>();
        Deck Recipe(string name, int first, bool active)
        {
            int[] codes = [.. Enumerable.Range(first, 14)];
            foreach (int id in codes)
            {
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("交接 {id}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type(0x20002)
                        set_activation_lp_cost({(active ? 500 : 0)})
                        set_effects(["交接。"])
                    """;
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{(active ? Effect : "")}\nend";
            }
            return new Deck(name, name, "", "", "", first,
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }
        return new NativeArena(files, [Recipe("mine", Mine, true), Recipe("ally", Ally, true),
            Recipe("opponent", 90009601, false)]);
    }

    private const string Effect = """
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
            if chk==0 then return Duel.CheckLPCost(tp,500) end
            Duel.PayLPCost(tp,500)
        end)
        e:SetOperation(function(e,tp) Duel.Damage(1-tp,4000,0x40) end)
        c:RegisterEffect(e)
        """;
}
