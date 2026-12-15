using EgoPro.Domain;
using Xunit;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeShuffleTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task EachSeatRetainsItsOwnHandAfterShuffleAndSortedDraw(int count)
    {
        var (arena, lineup) = CreateArena(count);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var frames = new List<LocalWatchFrame>();
        var report = await arena.WatchLocalAsync(lineup, frames.Add, limit.Token);

        CheckPublic(report, frames.Select(frame => frame.Board).ToArray(), count);
        var opening = frames.First(f => f.Board.Voices.Any(v => v.Kind == "draw"));
        var first = opening.Seats[opening.Board.ActiveSeat];
        Assert.Equal((5, 37), (first.Hand.Length, first.Remaining));
        long sequence = -1;
        foreach (var frame in frames)
        {
            Assert.True(frame.Board.Sequence >= sequence);
            if (frame.Board.Sequence == sequence)
            {
                Assert.Empty(frame.Board.Voices);
                Assert.Empty(frame.Board.Cues);
            }
            sequence = frame.Board.Sequence;
            foreach (var seat in frame.Seats)
                Assert.All(seat.Hand.Where(code => code != 0),
                    code => Assert.InRange(code, First(seat.Seat), First(seat.Seat) + 13));
        }

        var seats = frames[^1].Seats;
        Assert.Equal(Enumerable.Range(0, count), seats.Select(seat => seat.Seat));
        Assert.Equal(2, seats.Count(seat => seat.Active));
        foreach (var seat in seats)
        {
            Assert.True(seat.Seen);
            Assert.Equal(36, seat.Remaining);
            Assert.Equal(Enumerable.Range(First(seat.Seat), 4), seat.Hand.Order());
        }
    }

    [Fact]
    public async Task PublicObserverNeverReceivesPrivateSortOrSetCardIdentity()
    {
        var (arena, lineup) = CreateArena(4);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var frames = new List<SpectatorFrame>();
        var report = await arena.WatchAsync(lineup, limit.Token, frames.Add);

        CheckPublic(report, frames, 4);
        Assert.Equal(Enumerable.Range(1, frames.Count).Select(n => (long)n),
            frames.Select(frame => frame.Sequence));
    }

    private static void CheckPublic(DuelReport report, IReadOnlyList<SpectatorFrame> frames, int count)
    {
        Assert.Equal((count, count, 0), (report.Turns, report.Chains, report.SpectatorPrompts));
        Assert.True(report.CheckedDraws >= 10 + 2 * count);
        Assert.Equal(report.FirstTeam == "A" ? Outcome.TeamB : Outcome.TeamA, report.Winner);
        Assert.All(report.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));
        Assert.Equal(Enumerable.Range(0, count), frames.SelectMany(frame => frame.Voices)
            .Where(voice => voice.Kind == "activate").Select(voice => voice.Seat).Order());
        var hidden = Enumerable.Range(0, count).Select(i => First(i) + 13).ToHashSet();
        var activations = frames.SelectMany(f => f.Cues).Where(c => c.Kind == "activate").ToArray();
        Assert.Equal(count, activations.Length);
        foreach (var cue in frames.SelectMany(f => f.Cues))
        {
            Assert.DoesNotContain(cue.Code, hidden);
            Assert.DoesNotContain(cue.TargetCode, hidden);
            Assert.DoesNotContain(cue.Activation?.Code ?? 0, hidden);
        }
        foreach (var spell in frames.SelectMany(frame => frame.TeamA.Spells.Concat(frame.TeamB.Spells)))
        {
            if (spell.FaceDown) Assert.Equal((0, 0, 0), (spell.Code, spell.Attack, spell.Defense));
            Assert.DoesNotContain(spell.Code, hidden);
        }
        foreach (var side in new[] { frames[^1].TeamA, frames[^1].TeamB })
        {
            Assert.Equal((4, 36), (side.HandCount, side.DeckCount));
            Assert.Equal(count / 2, side.Spells.Count(card => card.FaceDown));
        }
    }

    private static int First(int seat) => 90008001 + seat * 100;

    private static (NativeArena Arena, string[] Lineup) CreateArena(int count)
    {
        var files = new Dictionary<string, string>();
        Deck Recipe(int seat)
        {
            int first = First(seat);
            int[] codes = [.. Enumerable.Range(first, 14)];
            foreach (int id in codes)
            {
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("洗牌演练 · {id}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type(2)
                        set_effects(["换牌演练。"])
                    """;
                string effect = id == first + 13 ? "" : Effect(first, count);
                files[$"scripts/cards/c{id}.lua"] = $"function c{id}.initial_effect(c)\n{effect}\nend";
            }
            return new Deck($"seat{seat}", $"洗牌{seat}", "", "", "", first,
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }
        var decks = Enumerable.Range(0, count).Select(Recipe).ToArray();
        return (new NativeArena(files, decks), [.. decks.Select(deck => deck.Id)]);
    }

    // 每席只有最后一种卡的三张不能发动。其余共用一次机会，任意起手都能洗回余牌。
    // 四张指定卡先洗手，再把其中两张放回牌顶交给 WindBot 排序，抽完后顺序不限。
    private static string Effect(int first, int count) => $"""
        local e=Effect.CreateEffect(c)
        e:SetDescription(c:GetOriginalCode()*16)
        e:SetType(16)
        e:SetCode(1002)
        e:SetCountLimit(1,90008001)
        e:SetOperation(function(e,tp)
            Duel.SendtoDeck(Duel.GetFieldGroup(tp,2,0),tp,2,0x40)
            Duel.ShuffleDeck(tp)
            local function at(n)
                return Duel.GetMatchingGroup(Card.IsCode,tp,1,0,nil,{first}+n):GetFirst()
            end
            Duel.SSet(tp,at(13),tp,false)
            local covered=Duel.GetMatchingGroup(Card.IsFacedown,tp,8,0,nil)
            if covered:GetCount()>1 then Duel.ShuffleSetCard(covered) end
            local a,b,c1,d=at(0),at(1),at(2),at(3)
            Duel.SendtoHand(Group.FromCards(a,b,c1,d),tp,0x40)
            Duel.ShuffleHand(tp)
            Duel.DisableShuffleCheck()
            Duel.SendtoDeck(Group.FromCards(c1,d),tp,0,0x40)
            Duel.SortDecktop(tp,tp,2)
            Duel.Draw(tp,2,0x40)
            Duel.Damage(1-tp,Duel.GetTurnCount()=={count} and 16000 or 1000,0x40)
        end)
        c:RegisterEffect(e)
        """;
}
