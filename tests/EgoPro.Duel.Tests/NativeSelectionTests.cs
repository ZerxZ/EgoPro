using System.Threading.Channels;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeSelectionTests
{
    [Fact]
    public async Task SameNameTargetsCounterSplitAndDeckOrderResolveOnTheChosenInstances()
    {
        var arena = CreateArena(Operation);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        long rejected = 0;
        int[] slots = [];
        int cost = 0;
        bool sorted = false;
        var result = await arena.PlayAsync("player", "passive", input.Reader, Receive, limit.Token);
        Assert.True(sorted);
        Assert.Equal(Outcome.TeamA, result.Winner);
        Assert.Equal(8000 - cost, result.TeamALp);
        Assert.Equal(0, result.TeamBLp);
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id < 40, $"Repeated {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            string session = frame.Board.Session;
            void Reply(params int[] picks) => input.Writer.TryWrite(new(session, ask.Id, picks));
            switch (ask.Type)
            {
                case "select_idle_cmd":
                    Reply(choices.First(c => c.Kind == "activate").Index);
                    break;
                case "select_card":
                    Assert.Equal(("target", 2, 2, true), (ask.Purpose, ask.Min, ask.Max, ask.Multi));
                    Assert.Equal(3, choices.Length);
                    Assert.Single(choices.Select(c => c.Code).Distinct());
                    Assert.All(choices, c => Assert.Equal(("A", "SpellZone"), (c.Side, c.Zone)));
                    Assert.Distinct(choices.Select(c => c.Slot));
                    if (rejected == 0)
                    {
                        rejected = ask.Id;
                        Reply(0, 0);
                        break;
                    }
                    Assert.Equal("error.choice", frame.Error);
                    Assert.True(ask.Id > rejected);
                    // 两个合法但已过期的选择都包含中间一张。下次询问会直接暴露误提交。
                    input.Writer.TryWrite(new(session, rejected, [0, 1]));
                    input.Writer.TryWrite(new("previous", ask.Id, [1, 2]));
                    slots = [choices[2].Slot, choices[0].Slot];
                    Reply(2, 0);
                    break;
                case "select_counter":
                    Assert.Equal((0x1001, 3, 3, true), (ask.CounterType, ask.Min, ask.Max, ask.Multi));
                    Assert.Equal(slots.Order(), choices.Select(c => c.Slot).Order());
                    Assert.All(choices, c => Assert.Equal(3, c.Value));
                    // 两张分别剩 2、1 个。默认从首张取尽和交换两张的数量都会算出不同的伤害。
                    cost = 200 * (choices[0].Slot + 1) + 100 * (choices[1].Slot + 1);
                    Reply(0, 1, 1);
                    break;
                case "sort_card":
                    Assert.True(cost > 0);
                    Assert.Equal(8000 - cost, frame.Board.TeamA.Lp);
                    Assert.Equal("keep_order", choices[^1].Kind);
                    Assert.Equal(3, choices.Count(c => c.Kind == "sort_item" && c.Code > 0));
                    sorted = true;
                    Reply(2, 0, 1);
                    break;
                default:
                    Reply((choices.FirstOrDefault(c => c.Kind == "pass_chain") ?? choices[0]).Index);
                    break;
            }
        }
    }

    [Fact]
    public async Task DualValueMaterialsRejectGapsAndRedundantCardsBeforeReachingTheCore()
    {
        var arena = CreateArena(SumOperation);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var attempts = new List<(int Target, string? Error)>();
        var result = await arena.PlayAsync("player", "passive", input.Reader, Receive, limit.Token);
        (int Target, string? Error)[] expected = [(10, null), (10, "error.choice"), (8, null), (8, "error.choice")];
        Assert.Equal(expected, attempts);
        Assert.Equal((Outcome.TeamA, 8000, 0), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));
        Assert.Equal(0, result.Seats.Single(s => s.Seat == 0).Retries);

        void Receive(PlayerFrame frame)
        {
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id < 40, $"Repeated {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            void Reply(params int[] picks) => input.Writer.TryWrite(new(frame.Board.Session, ask.Id, picks));
            if (ask.Type != "select_sum")
            {
                var pick = ask.Type == "select_idle_cmd" ? choices.First(c => c.Kind == "activate")
                    : choices.FirstOrDefault(c => c.Kind == "pass_chain") ?? choices[0];
                Reply(pick.Index);
                return;
            }

            var sum = Assert.IsType<SumRequirement>(ask.Sum);
            attempts.Add((sum.Target, frame.Error));
            Assert.Equal((2, 6), (sum.FixedMin, sum.FixedMax));
            Assert.Equal(3, choices.Length);
            Assert.All(choices, c => Assert.Equal(("A", "Hand"), (c.Side, c.Zone)));
            Assert.Distinct(choices.Select(c => c.Slot));
            int dual = choices.Single(c => c is { Value: 1, Alternative: 3 }).Index;
            int one = choices.Single(c => c is { Value: 1, Alternative: 0 }).Index;
            int six = choices.Single(c => c.Value == 6).Index;
            if (sum.Exact)
            {
                // 2/6 + 1/3 + 6 的范围覆盖 10，实际只能取 9、11、13、15。
                Assert.Equal((10, 2, 2), (sum.Target, ask.Min, ask.Max));
                Assert.Equal(one, Assert.Single(ask.AnalyzeSum([dual]).Selectable));
                Reply(dual, frame.Error == null ? six : one);
            }
            else
            {
                // 必选最小值 2 与 6 已达标，不能再多选 1。改用 6 + 3 可以超过 8。
                Assert.Equal(8, sum.Target);
                if (frame.Error == null) Reply(six, one);
                else Reply(dual);
            }
        }
    }

    [Fact]
    public async Task PartnerWaitsForSharedLpAndThenProposesBothCopiesOnTheField()
    {
        var arena = CreateArena(PartnerOperation, 600);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        int declined = 0, accepted = 0, multi = 0;
        var result = await arena.PlayTagAsync(["passive", "player", "passive", "passive"],
            PartnerMode.Guard, input.Reader, Receive, limit.Token);
        Assert.Equal((1, 1, 1), (declined, accepted, multi));
        Assert.Equal((Outcome.TeamA, 15400, 0), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            if (frame.Prompt is not { } ask) return;
            Assert.True(frame.Error == null && ask.Id < 80, $"Unexpected prompt {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            void Reply(params int[] picks) => input.Writer.TryWrite(new(frame.Board.Session, ask.Id, picks));
            if (frame.Reviewing && ask.Type == "select_idle_cmd" && !frame.Proposal.IsEmpty)
            {
                var suggestion = choices[Assert.Single(frame.Proposal)];
                Assert.Equal(("activate", "Hand", 0), (suggestion.Kind, suggestion.Zone, suggestion.EffectIndex));
                Assert.Equal(new PartnerLpPreview(16000, 600, false), frame.SharedCost);
                Assert.Equal(16000, frame.Board.TeamA.Lp);
                Assert.Empty(frame.Board.TeamA.Spells);
                if (declined == 0)
                {
                    declined++;
                    Reply(choices.First(c => c.Kind == "to_end_phase").Index);
                }
                else
                {
                    accepted++;
                    Reply(suggestion.Index);
                }
                return;
            }
            if (frame.Reviewing && ask.Type == "select_card" && ask.Purpose == "target")
            {
                Assert.Null(frame.SharedCost);
                Assert.Equal(15400, frame.Board.TeamA.Lp);
                Assert.Equal(2, frame.Proposal.Length);
                var selected = frame.Proposal.Select(i => choices[i]).ToArray();
                Assert.Single(selected.Select(c => c.Code).Distinct());
                Assert.Distinct(selected.Select(c => c.Slot));
                Assert.All(selected,c => Assert.Equal(("A","SpellZone"), (c.Side,c.Zone)));
                multi++;
                Reply([.. frame.Proposal]);
                return;
            }
            var move = choices.FirstOrDefault(c => c.Kind is "pass_chain" or "no" or "to_end_phase");
            if (move != null) Reply(move.Index);
            else Reply([.. choices.Take(Math.Max(1,ask.Min)).Select(c => c.Index)]);
        }
    }

    [Fact]
    public async Task AgreeingToActivateDoesNotAuthorizeTheNextCostOptionOrAmount()
    {
        var arena = CreateArena("""
            local e=Effect.CreateEffect(c)
            e:SetType(16)
            e:SetCode(1002)
            e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
                if chk==0 then return Duel.CheckLPCost(tp,900) end
                local option=Duel.SelectOption(tp,60,61)
                local fee=Duel.AnnounceNumber(tp,300,700)
                Duel.PayLPCost(tp,fee+option*200)
            end)
            e:SetOperation(function(e,tp) Duel.Damage(1-tp,16000,0x40) end)
            c:RegisterEffect(e)
            """);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var steps = new List<string>();
        var result = await arena.PlayTagAsync(["passive", "player", "passive", "passive"],
            PartnerMode.Guard, input.Reader, Receive, limit.Token);
        Assert.Equal(["select_idle_cmd", "select_option", "announce_number"], steps);
        Assert.Equal((Outcome.TeamA, 15100, 0), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            if (frame.Prompt is not { } ask) return;
            Assert.True(frame.Error == null && ask.Id < 60, $"Unexpected prompt {ask.Type} / {frame.Error}");
            var pick = ask.Choices.FirstOrDefault(c => c.Kind is "pass_chain" or "no" or "to_end_phase") ?? ask.Choices[0];
            if (frame.Reviewing && ask.Type is "select_idle_cmd" or "select_option" or "announce_number")
            {
                steps.Add(ask.Type);
                Assert.Null(frame.SharedCost); // 费用未声明，数字本身不能当作 LP 预览。
                Assert.Null(ask.ResolvingEffect); // 还在支付代价，不能提前提示确认发动。
                Assert.Equal(16000, frame.Board.TeamA.Lp);
                if (ask.Type == "select_idle_cmd")
                    pick = ask.Choices[Assert.Single(frame.Proposal)];
                else
                {
                    Assert.True(frame.Manual);
                    Assert.Empty(frame.Proposal);
                    pick = ask.Choices[1];
                    if (ask.Type == "announce_number") Assert.Equal(700, pick.Value);
                }
            }
            input.Writer.TryWrite(new(frame.Board.Session, ask.Id, [pick.Index]));
        }
    }

    // 每副 14 种永续魔法，各 3 张。任意起手都能发动，且卡组里必有完整的三张同名卡。
    private static NativeArena CreateArena(string operation, int lpCost = 0)
    {
        var files = new Dictionary<string, string>();
        Deck Recipe(string name, int first, string effect)
        {
            var codes = Enumerable.Range(first, 14).ToArray();
            foreach (int id in codes)
            {
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("试验台 {id}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type(0x20002)
                        set_activation_lp_cost({(effect.Length > 0 ? lpCost : 0)})
                        set_effects(["按提示选择卡片。"])
                    """;
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{effect}\nend";
            }
            return new Deck(name, name, "", "", "", first,
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }
        return new NativeArena(files, [Recipe("player", 90009001, operation), Recipe("passive", 90009101, "")]);
    }

    private const string SumOperation = """
        local e=Effect.CreateEffect(c)
        e:SetType(16)
        e:SetCode(1002)
        e:SetOperation(function(e,tp)
            local hand=Duel.GetFieldGroup(tp,2,0)
            local fixed,dual,one,six=hand:GetFirst(),hand:GetNext(),hand:GetNext(),hand:GetNext()
            local pool=Group.FromCards(fixed,dual,one,six)
            local function value(tc)
                if tc==fixed then return 2+6*65536 end
                if tc==dual then return 1+3*65536 end
                if tc==one then return 1 end
                return 6
            end
            -- 原生返回组只包含另选的卡。核对实体，避免同名或必选占位偏移掩盖错选。
            Duel.SetSelectedCard(fixed)
            local exact=pool:SelectWithSumEqual(tp,value,10,2,2)
            local ok=exact:GetCount()==2 and exact:IsContains(dual) and exact:IsContains(one)
            Duel.SetSelectedCard(fixed)
            local enough=pool:SelectWithSumGreater(tp,value,8)
            ok=ok and enough:GetCount()==1 and enough:IsContains(dual)
            Duel.Damage(ok and 1-tp or tp,8000,0x40)
        end)
        c:RegisterEffect(e)
        """;

    private const string ChooseCopies = """
            local copies
            for id=90009001,90009014 do
                copies=Duel.GetMatchingGroup(Card.IsCode,tp,1,0,nil,id)
                if copies:GetCount()==3 then break end
            end
            local card=copies:GetFirst()
            while card do
                Duel.MoveToField(card,tp,tp,8,1,true)
                card=copies:GetNext()
            end
            Duel.Hint(3,tp,514)
            local targets=copies:Select(tp,2,2,nil)
        """;

    private const string PartnerOperation = """
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
            if chk==0 then return Duel.CheckLPCost(tp,600) end
            Duel.PayLPCost(tp,600)
        end)
        e:SetOperation(function(e,tp)
        """ + "\n" + ChooseCopies + "\n" + """
            Duel.Damage(targets:GetCount()==2 and 1-tp or tp,16000,0x40)
        end)
        c:RegisterEffect(e)
        """;

    private const string Operation = """
        local e=Effect.CreateEffect(c)
        e:SetType(16)
        e:SetCode(1002)
        e:SetOperation(function(e,tp)
        """ + "\n" + ChooseCopies + "\n" + """
            local a,b=targets:GetFirst(),targets:GetNext()
            a:AddCounter(0x1001,3)
            b:AddCounter(0x1001,3)
            Duel.RemoveCounter(tp,8,0,0x1001,3,0x40)
            local function damage(source)
                return (source:GetSequence()+1)*source:GetCounter(0x1001)*100
            end
            Duel.Damage(tp,damage(a)+damage(b),0x40)

            -- 以真实对象比较排序前后的位置，即使牌顶三张恰好同名也不会误判。
            local n=Duel.GetFieldGroupCount(tp,1,0)
            local top=Duel.GetDecktopGroup(tp,3)
            local before={}
            card=top:GetFirst()
            while card do
                before[n-card:GetSequence()]=card
                card=top:GetNext()
            end
            Duel.SortDecktop(tp,tp,3)
            local ordered=before[3]:GetSequence()==n-1 and before[1]:GetSequence()==n-2
            Duel.Damage(ordered and 1-tp or tp,8000,0x40)
        end)
        c:RegisterEffect(e)
        """;
}
