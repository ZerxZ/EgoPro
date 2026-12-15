using System.Buffers.Binary;
using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel.Protocol;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core.Cards;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class NativeResolutionTests
{
    private const int FirstMonster = 90009201;
    private const int FirstSpell = 90009301;
    private const byte Monster = (byte)CardLocation.MonsterZone;
    private const byte Spell = (byte)CardLocation.SpellZone;
    private const byte Grave = (byte)CardLocation.Grave;
    private const byte Up = (byte)CardPosition.FaceUpAttack;
    private const byte Down = (byte)CardPosition.FaceDownDefence;

    [Fact]
    public async Task OpposingSpellExplainsTargetDestructionAndFatalDamageEvenInTheLastFrame()
    {
        var arena = CreateArena();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var input = Channel.CreateUnbounded<PlayerReply>();
        var frames = new List<PlayerFrame>();
        var result = await arena.PlayAsync("monsters", "spells", input.Reader, Receive, limit.Token);

        var before = Assert.Single(frames, f => f.Prompt?.Type == "select_idle_cmd" &&
            f.Board.TeamA.Monsters.Length == 1);
        var monster = Assert.Single(before.Board.TeamA.Monsters);
        Assert.InRange(monster.Code, FirstMonster, FirstMonster + 13);
        Assert.Equal(before.Board.Turn + 1, result.Turns);
        Assert.Equal((1, 1, 0), (result.Summons, result.Chains, result.Attacks));

        // 收包速度可能令多个事件合入一帧。整局串联后，每个步骤只应出现一次。
        var cues = frames.SelectMany(f => f.Cues)
            .Where(c => c.Kind is "activate" or "target" or "destroy" or "damage").ToArray();
        Assert.Equal(["activate", "target", "destroy", "damage"], cues.Select(c => c.Kind));
        long chain = Assert.Single(cues.Select(c => c.ChainId).Distinct());
        Assert.True(chain > 0);
        Assert.All(cues, cue => Assert.Equal(1, cue.Link));
        Assert.Equal("B", cues[0].Side);
        Assert.InRange(cues[0].Code, FirstSpell, FirstSpell + 13);
        var activation = Assert.Single(frames[^1].Activations);
        Assert.True(activation.Instance > 0);
        Assert.Equal(activation, cues[0].Activation);
        Assert.Equal(("A", "MonsterZone", monster.Zone), (cues[1].Side, cues[1].Zone, cues[1].Slot));
        Assert.Equal(monster.Code, cues[1].Code);
        Assert.Equal(("A", "MonsterZone", monster.Zone), (cues[2].Side, cues[2].Zone, cues[2].Slot));
        Assert.Equal((monster.Code, "A", "Grave"), (cues[2].Code, cues[2].DestinationSide, cues[2].Destination));
        Assert.Equal(("A", 8000), (cues[3].Side, cues[3].Amount));
        Assert.Equal(0L, frames[^1].OpenChainId);
        Assert.Empty(frames[^1].Board.TeamA.Monsters);
        Assert.Equal(monster.Code, Assert.Single(frames[^1].Grave));
        Assert.Equal((Outcome.TeamB, 0, 8000), (result.Winner, result.TeamALp, result.TeamBLp));
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));

        void Receive(PlayerFrame frame)
        {
            frames.Add(frame);
            if (frame.Prompt is not { } ask) return;
            Assert.True(ask.Id < 40, $"Repeated {ask.Type} / {frame.Error}");
            var choices = ask.Choices;
            // 赢拳选先攻。若电脑先攻，它没有合法对象，仍由真人先召唤。
            var pick = ask.Type == "select_idle_cmd"
                ? choices.First(c => c.Kind == (frame.Board.TeamA.Monsters.IsEmpty ? "summon" : "to_end_phase"))
                : choices.FirstOrDefault(c => c.Kind == "pass_chain") ?? choices[0];
            input.Writer.TryWrite(new(frame.Board.Session, ask.Id, [pick.Index]));
        }
    }

    [Fact]
    public void OneLinkDestroysTwoMonstersOnTheSameSideButEachReturnsToItsOwner()
    {
        const int destroyByEffect = 0x40 | 0x01;
        var trace = new ResolutionTrace();
        var ledger = new ActivationLedger();
        ledger.Confirmed += trace.Confirm;

        // 后攻视角。对方控制我方的表侧怪兽，另一张盖卡即使带有卡号也不能在选取或离场时露出。
        Send(GameMessage.Start, 1);
        Send(GameMessage.Move, [.. Number(FirstMonster), 1, Monster, 1, Up, 0, Monster, 2, Up, .. Number(0x40)]);
        var control = Assert.Single(trace.Drain());
        Assert.Equal(("control", "A", 1, FirstMonster, "B", 2, "MonsterZone"), (control.Kind, control.Side,
            control.Slot, control.Code, control.DestinationSide, control.TargetSlot, control.Destination));
        Send(GameMessage.Move, [.. Number(FirstMonster + 1), 0, (byte)CardLocation.Hand, 0, 0, 0, Monster, 4, Down, .. Number(0)]);
        Send(GameMessage.Chaining, [.. Number(FirstSpell), 0, Spell, 0, Up, 0, Spell, 0, .. Number(FirstSpell * 16), 1]);
        Send(GameMessage.PayLpCost, [0, .. Number(800)]);
        var cost = Assert.Single(trace.Drain());
        Send(GameMessage.BecomeTarget, 2, 0, Monster, 2, Up, 0, Monster, 4, Down);
        Send(GameMessage.Chained, 1);
        var opening = trace.Drain();
        var activation = Assert.Single(opening, c => c.Kind == "activate");
        Assert.True(activation.ChainId > 0);
        Assert.Equal(("cost", activation.ChainId, 1, 0), (cost.Kind, cost.ChainId, cost.Link, cost.Code));
        Assert.Equal([FirstMonster, 0], opening.Where(c => c.Kind == "target").Select(c => c.Code));

        Send(GameMessage.ChainSolving, 1);
        Send(GameMessage.Move, [.. Number(FirstMonster), 0, Monster, 2, Up, 1, Grave, 0, Up, .. Number(destroyByEffect)]);
        Send(GameMessage.Move, [.. Number(FirstMonster + 1), 0, Monster, 4, Down, 0, Grave, 0, Up, .. Number(destroyByEffect)]);
        var exits = trace.Drain();
        // 效果送墓需要展示。通常魔法处理完按规则进墓，不再补演一次离场。
        Send(GameMessage.Move, [.. Number(FirstSpell + 1), 0, Spell, 2, Up, 0, Grave, 1, Up, .. Number(0x40)]);
        Send(GameMessage.ChainSolved, 1);
        Send(GameMessage.Move, [.. Number(FirstSpell), 0, Spell, 0, Up, 0, Grave, 2, Up, .. Number(0x400)]);
        Send(GameMessage.ChainEnd);
        var sent = Assert.Single(trace.Drain());
        Assert.Equal(("depart", FirstSpell + 1, activation.ChainId, 1), (sent.Kind, sent.Code, sent.ChainId, sent.Link));
        Assert.Equal([(2, FirstMonster, "A"), (4, 0, "B")], exits.Select(c => (c.Slot, c.Code, c.DestinationSide)));
        Assert.All(exits, c => Assert.Equal(("destroy", "B", "Grave", activation.ChainId, 1),
            (c.Kind, c.Side, c.Destination, c.ChainId, c.Link)));

        Send(GameMessage.Damage, [1, .. Number(500)]);
        var damage = Assert.Single(trace.Drain());
        Assert.Equal((0L, 0), (damage.ChainId, damage.Link));

        void Send(GameMessage message, params byte[] body)
        {
            byte[] packet = [(byte)StocMessage.GameMsg, (byte)message, .. body];
            ledger.Observe(packet);
            trace.Observe(packet);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedSwapPreservesEachCardsOwnPositionThroughAgentBridge(bool observer)
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var host = server;
        var board = new PlayerBoard();
        INetworkTransport wire = observer
            ? new ObserverTransport(client, new SpectatorTrace(false))
            : new PlayerConnection(client, board);
        using var session = new AgentDuelSession("swap", Guid.Empty, "test", "local", "", wire,
            () => EmptyNamedCardRepository.Instance, 0x1362, joinAsObserver: observer, extendedJoinGame: true);
        byte side = observer ? (byte)0x11 : (byte)1;
        host.BeginSend([game, (byte)GameMessage.Start, side, 5, .. Number(8000), .. Number(8000), .. new byte[8]]);
        host.BeginSend([game, (byte)GameMessage.Move, .. Number(FirstMonster), 0, 0, 0, 0, 1, Monster, 1, Up, .. Number(0)]);
        host.BeginSend([game, (byte)GameMessage.Move, .. Number(0), 0, 0, 0, 0, 0, Monster, 3, Down, .. Number(0)]);
        // 传统核心的原始交换包即使对观众也携带两张卡号。里侧卡换到我方仍只按公开信息投影。
        host.BeginSend([game, (byte)GameMessage.Swap, .. Number(FirstMonster), 1, Monster, 1, Up,
            .. Number(FirstMonster + 1), 0, Monster, 3, Down]);
        if (wire is PlayerConnection player) player.Advance();
        var view = session.GetObservation(AgentObservationDetail.Full);
        Assert.Equal(0, Assert.Single(view.SelfSide.MonsterZone).Code);
        var covered = Assert.Single(PublicBoard.VisibleSide(view.SelfSide).Monsters);
        var visible = Assert.Single(PublicBoard.VisibleSide(view.OpponentSide).Monsters);
        Assert.Equal(new SpectatorCard(1, 0, 0, 0, true, true), covered);
        Assert.Equal((3, FirstMonster, false, false), (visible.Zone, visible.Code, visible.FaceDown, visible.Defending));
        if (observer) return;
        var cues = board.Capture(view, 1, 0, null).Cues;
        Assert.Equal([("A", 1, "B", 3, FirstMonster, false), ("B", 3, "A", 1, 0, true)],
            cues.Select(c => (c.Side, c.Slot, c.DestinationSide, c.TargetSlot, c.Code, c.TargetDefending)));
        Assert.All(cues, cue => Assert.Equal("control", cue.Kind));
    }

    [Theory]
    [InlineData(true, Spell)]
    [InlineData(false, Spell)]
    [InlineData(true, Monster)]
    [InlineData(false, Monster)]
    public void AnonymousShufflePreservesTheOccupiedRowAndOppositeFirstSlot(bool observer, byte row)
    {
        const byte game = (byte)StocMessage.GameMsg;
        var (client, server) = InMemoryNetworkTransport.CreatePair();
        using var host = server;
        INetworkTransport wire = observer
            ? new ObserverTransport(client, new SpectatorTrace(false))
            : new PlayerConnection(client, new PlayerBoard());
        using var session = new AgentDuelSession("set", Guid.Empty, "test", "local", "", wire,
            () => EmptyNamedCardRepository.Instance, 0x1362, joinAsObserver: observer, extendedJoinGame: true);
        host.BeginSend([game, (byte)GameMessage.Start, observer ? (byte)0x11 : (byte)1, 5,
            .. Number(8000), .. Number(8000), .. new byte[8]]);
        host.BeginSend([game, (byte)GameMessage.Move, .. Number(FirstMonster), 0, 0, 0, 0, 0, row, 0, Up, .. Number(0)]);
        foreach (byte slot in new byte[] { 1, 3, 4 })
            host.BeginSend([game, (byte)GameMessage.Move, .. Number(0), 0, 0, 0, 0, 1, row, slot, Down, .. Number(0)]);
        // 魔陷区全匿名，怪兽区混合一个带素材的公开去向。其余去向不能占用它的位置。
        byte[] destination = row == Monster ? [1, row, 3, Down] : new byte[4];
        host.BeginSend([game, (byte)GameMessage.ShuffleSetCard, row, 3, 1, row, 4, Down,
            1, row, 1, Down, 1, row, 3, Down, .. Number(0), .. destination, .. Number(0)]);
        if (wire is PlayerConnection player) player.Advance();
        var view = session.GetObservation(AgentObservationDetail.Full);
        var own = PublicBoard.VisibleSide(view.SelfSide);
        var other = PublicBoard.VisibleSide(view.OpponentSide);
        var hidden = row == Monster ? own.Monsters : own.Spells;
        Assert.Equal([1, 3, 4], hidden.Select(card => card.Zone).Order());
        Assert.All(hidden, card => Assert.Equal((true, 0, 0, 0), (card.FaceDown, card.Code, card.Attack, card.Defense)));
        var visible = Assert.Single(row == Monster ? other.Monsters : other.Spells);
        Assert.Equal((0, FirstMonster), (visible.Zone, visible.Code));
    }

    [Fact]
    public void ControlTracksOnlyCrossTeamFieldMovesAndNeverRecoversAStaleName()
    {
        var trace = new ResolutionTrace();
        Send(GameMessage.Start, 0);
        Send(GameMessage.Chaining, [.. Number(FirstSpell), 0, Spell, 0, Up, 0, Spell, 0, .. Number(FirstSpell * 16), 1]);
        Send(GameMessage.Chained, 1);
        Send(GameMessage.ChainSolving, 1);
        Send(GameMessage.Move, [.. Number(FirstSpell + 1), 1, Spell, 2, Up, 0, Spell, 3, Up, .. Number(0x40)]);
        var taken = Assert.Single(trace.Drain());
        Assert.Equal(("control", "B", "SpellZone", "A", "SpellZone", 1L, 1), (taken.Kind, taken.Side,
            taken.Zone, taken.DestinationSide, taken.Destination, taken.ChainId, taken.Link));
        Send(GameMessage.ChainEnd);
        Send(GameMessage.NewTurn, 1);
        Send(GameMessage.Move, [.. Number(0), 0, Spell, 3, Up, 1, Spell, 4, Up, .. Number(0)]);
        var returned = Assert.Single(trace.Drain());
        Assert.Equal(("A", 3, "B", 4, 0, 0L, 0), (returned.Side, returned.Slot, returned.DestinationSide,
            returned.TargetSlot, returned.Code, returned.ChainId, returned.Link));
        Send(GameMessage.Move, [.. Number(FirstSpell), 1, Spell, 4, Up, 1, Spell, 1, Up, .. Number(0)]);
        Send(GameMessage.Swap, [.. Number(FirstSpell), 1, Spell, 1, Up, .. Number(FirstSpell + 1), 1, Spell, 3, Up]);
        Send(GameMessage.Move, [.. Number(FirstSpell), 1, Spell, 3, Up, 0, Monster, 2, Up, .. Number(0)]);
        Assert.Empty(trace.Drain());
        Send(GameMessage.Move, [.. Number(FirstMonster), 0, Monster, 2, Up, 1, Monster, 3, Down, .. Number(0)]);
        var hidden = Assert.Single(trace.Drain());
        Assert.Equal((0, true), (hidden.Code, hidden.TargetDefending));

        void Send(GameMessage message, params byte[] body) =>
            trace.Observe([(byte)StocMessage.GameMsg, (byte)message, .. body]);
    }

    [Fact]
    public void AttackKeepsOnlyTheFacesVisibleAtDeclaration()
    {
        const byte game = (byte)StocMessage.GameMsg, hand = (byte)CardLocation.Hand;
        const int defender = FirstMonster + 1;
        var trace = new ResolutionTrace();
        trace.Observe([game, (byte)GameMessage.Start, 0]);
        trace.Observe([game, (byte)GameMessage.Move, .. Number(FirstMonster), 0, hand, 0, 0, 0, Monster, 1, Up, .. Number(0)]);
        trace.Observe([game, (byte)GameMessage.Move, .. Number(defender), 1, hand, 0, 0, 1, Monster, 3, Up, .. Number(0)]);
        trace.Observe([game, (byte)GameMessage.Attack, 0, Monster, 1, Up, 1, Monster, 3, Up]);
        trace.Observe([game, (byte)GameMessage.PosChange, .. Number(defender), 1, Monster, 3, Up, Down]);
        trace.Observe([game, (byte)GameMessage.Attack, 0, Monster, 1, Up, 1, Monster, 3, Down]);
        trace.Observe([game, (byte)GameMessage.PosChange, .. Number(defender), 1, Monster, 3, Down, Up]);
        Assert.Equal([(FirstMonster, 3, defender), (FirstMonster, 3, 0)],
            trace.Drain().Select(c => (c.Code, c.TargetSlot, c.TargetCode)));
    }

    private static byte[] Number(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }

    // 任意起手都是低星通常怪兽对取对象魔法。沿用正式卡包的目标选择与破坏逻辑。
    private static NativeArena CreateArena()
    {
        var files = new Dictionary<string, string>();
        foreach (var lib in new[] { "base", "target" })
        {
            string path = $"scripts/cards/lib/{lib}.lua";
            files[path] = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "starcity", path));
        }
        Deck Recipe(string name, int first, bool spell)
        {
            var codes = Enumerable.Range(first, 14).ToArray();
            foreach (int id in codes)
            {
                files[$"data/cards/{id}.erc"] = $"""
                    card("c{id}")
                        set_id({id})
                        set_name("结算演练 {id}")
                        set_print("TEST-{id}")
                        set_credit("EgoPro")
                        set_ot(4)
                        set_type({(spell ? 2 : 17)})
                        set_level({(spell ? 0 : 4)})
                        set_race({(spell ? 0 : 1)})
                        set_attribute({(spell ? 0 : 1)})
                        set_atk({(spell ? 0 : 1600)})
                        set_effects(["{(spell ? "破坏对方场上1只表侧怪兽，给予对方8000伤害。" : "用于演练的通常怪兽。")}"])
                    """;
                files[$"scripts/cards/c{id}.lua"] = spell
                    ? $"-- @egopro base target\nfunction c{id}.initial_effect(c)\n s.play(c,{id},s.remove(DESTROY,8000))\nend"
                    : $"function c{id}.initial_effect(c) end";
            }
            return new Deck(name, name, "", "", "", first,
                [.. codes.SelectMany(id => Enumerable.Repeat(id, 3))], [], []);
        }
        return new NativeArena(files, [Recipe("monsters", FirstMonster, false), Recipe("spells", FirstSpell, true)]);
    }
}
