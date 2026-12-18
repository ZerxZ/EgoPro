using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;
using YGOProSharp.Protocol.Enums;
using System.Collections.Immutable;

namespace EgoPro.Duel.Protocol;

/// <summary>真人席的私有投影。对方场上只用与观众相同的公开白名单。</summary>
internal sealed class PlayerBoard
{
    private readonly PromptLocations _locations = new();

    private readonly ActivationLedger _effects = new();
    private readonly ResolutionTrace _trace = new();
    private readonly TurnPhase _phase = new();
    private readonly PileKnowledge _piles = new();
    private readonly Lock _gate = new();
    private string _firstTeam = "";
    private OpeningHands? _opening;

    private readonly bool _tag;
    private int _local, _rival = 1;
    private readonly TurnOrder _turns = new(true);
    public PlayerBoard(bool tag = false)
    {
        _tag = tag;
        _effects.Confirmed += _trace.Confirm;
    }

    public void Observe(byte[] packet, ReadOnlySpan<byte> following = default)
    {
        lock (_gate)
        {
            ObserveRoom(packet);
            _phase.Observe(packet);
            _piles.Observe(packet);
            _trace.Observe(packet, following);
        }
    }

    private void ObserveRoom(byte[] packet)
    {
        // 房间已按收件席换向。只读取双方都出拳后的公开结果，平局重猜也只播一次。
        if (packet is [(byte)StocMessage.HandResult, var mine, var other, ..] &&
            mine is >= 1 and <= 3 && other is >= 1 and <= 3)
            Interlocked.Exchange(ref _opening, new OpeningHands(mine - 1, other - 1));
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Start, var side, ..])
        {
            _firstTeam = side == 0 ? "A" : "B";
            if (_tag)
            {
                _turns.Start(side == 1);
                (_local, _rival) = (side, 2 + (1 - side));
            }
        }
        if (_tag && packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.NewTurn, var turn, ..] && turn <= 1)
            _turns.BeginTurn(turn);
        if (_tag && packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.TagSwap, var team, ..] && team <= 1)
        {
            _turns.Swap(team);
            if (team == (_firstTeam == "A" ? 0 : 1)) _local ^= 1;
            else _rival ^= 1;
        }
        _locations.Observe(packet);
        _effects.Observe(packet);
    }

    // 换手与阶段消息可以跨两次轮询。真实询问无需等下一阶段，尤其不能预设一定会进入抽卡阶段。
    public bool AwaitingTurn(AgentObservation view) =>
        !view.HasPendingAction && view.State == AgentSessionState.InDuel &&
        (_phase.Pending || _tag && view.TurnCount > 1 && _turns.Holder() < 0);

    public PlayerFrame Capture(AgentObservation view, long sequence, long ticket, string? error)
    {
        lock (_gate) return Project(view, sequence, ticket, error);
    }

    private PlayerFrame Project(AgentObservation view, long sequence, long ticket, string? error)
    {
        var me = view.SelfSide;
        var other = _piles.Project(1, PublicBoard.VisibleSide(view.OpponentSide));
        var active = view.CurrentTurnOwner switch { "self" => "A", "opponent" => "B", _ => "" };
        var own = new SpectatorSide(me.LifePoints, me.HandCount, me.DeckCount, me.ExtraCount,
            me.GraveCount, me.BanishedCount, [.. me.MonsterZone.Select(PrivateCard)], [.. me.SpellZone.Select(PrivateCard)]);
        own = _piles.Project(0, own);
        int actor = view.TurnCount < 1 ? -1 : active == "A" ? _local : _rival;
        var board = new SpectatorFrame(view.SessionId, sequence, view.TurnCount, _phase.Pending ? "" : view.CurrentPhase, active, own, other,
            actor, _firstTeam);

        var prompt = view.PendingPrompt;
        var decision = prompt == null ? null : PlayerQuestions.Project(prompt, _locations.Message, ticket,
            choice => Choice(choice, prompt.Choices.Count, other, view.OpponentSide));
        if (decision is { Type: "select_card" or "select_sum" or "select_yes_no" or "select_effect_yn" } &&
            _locations.Purpose.Length > 0)
            decision = decision with { Purpose = _locations.Purpose };
        if (decision is { Type: "announce_number" or "select_option" } && _trace.ResolvingEffect is { } resolving)
            decision = decision with { ResolvingEffect = resolving };
        if (decision is { Type: "select_chain" } && _trace.ResponseTo is { } response)
            decision = decision with { ResponseTo = response };
        var (activations, tracked) = _effects.Capture();
        var visible = ImmutableArray.CreateBuilder<CardIdentity>();
        foreach (var id in tracked)
        {
            var side = id.Side == "A" ? own : other;
            var row = id.Zone == "MonsterZone" ? side.Monsters : side.Spells;
            if (id.Zone is "MonsterZone" or "SpellZone" &&
                row.Any(c => c.Zone == id.Slot && !c.FaceDown && c.Code == id.Code))
                visible.Add(id);
        }

        ImmutableArray<int> Pile(string side, string zone, IEnumerable<AgentCardView> cards)
        {
            var codes = ImmutableArray.CreateBuilder<int>();
            foreach (var card in cards)
            {
                if (!card.IsHidden && card.Code > 0 && card.Location == zone)
                    foreach (var id in tracked)
                        if (id.Side == side && id.Zone == zone && id.Slot == card.Sequence && id.Code == card.Code)
                            visible.Add(id with { DisplaySlot = codes.Count });
                codes.Add(card.IsHidden ? 0 : card.Code);
            }
            return codes.ToImmutable();
        }

        return new PlayerFrame(board, Pile("A", "Hand", me.Hand), decision, error,
            Pile("A", "Grave", (me.Graveyard ?? []).Where(c => !c.IsHidden)),
            Pile("A", "Removed", (me.Banished ?? []).Where(c => !c.IsHidden && FaceUp(c))),
            Pile("A", "Extra", (me.KnownExtraDeck ?? []).Where(c => !c.IsHidden)), activations,
            Pile("B", "Grave", (view.OpponentSide.Graveyard ?? []).Where(c => Visible(c, "Grave"))),
            Pile("B", "Removed", (view.OpponentSide.Banished ?? []).Where(c => Visible(c, "Removed"))),
            Interlocked.Exchange(ref _opening, null)) {
                Instances = visible.ToImmutable(), Cues = _trace.Drain(), LocalSeat = _local, OpponentSeat = _rival,
                OpenChainId = view.State == AgentSessionState.DuelEnded ? 0 : _trace.OpenChainId
            };
    }

    internal static ImmutableArray<int> PublicPile(IReadOnlyList<AgentCardView>? cards, string zone) =>
        [.. (cards ?? []).Where(c => Visible(c, zone)).Select(c => c.Code)];

    private static bool Visible(AgentCardView c, string zone) =>
        zone is "Grave" or "Removed" && c.Location == zone && !c.IsHidden && c.Code > 0 && FaceUp(c);

    private PlayerChoice Choice(AgentLegalActionChoice choice, int count, SpectatorSide other, AgentFieldSideView view)
    {
        var (side, zone, slot, position) = _locations.Resolve(choice, count);
        // 选取暗卡时上游可能带有旧卡号和名称，不能通过候选文案恢复。
        bool hidden = side == "B" && zone switch
        {
            "MonsterZone" => !other.Monsters.Any(c => c.Zone == slot && !c.FaceDown && c.Code == choice.CardCode),
            "SpellZone" => !other.Spells.Any(c => c.Zone == slot && !c.FaceDown && c.Code == choice.CardCode),
            "Grave" or "Removed" => (zone == "Grave" ? view.Graveyard : view.Banished)?.Any(c =>
                c.Sequence == slot && c.Code == choice.CardCode && Visible(c, zone)) != true,
            _ => true
        };
        int code = hidden ? 0 : choice.CardCode ?? 0;
        // 只有本席可见且按原卡号编码的描述才指向具体效果。通用描述号不参与匹配。
        int index = code > 0 && choice.Kind is "activate" or "chain_activate" or "yes" &&
            choice.EffectDescription is int description && description >>> 4 == code ? description & 15 : -1;
        return new PlayerChoice(choice.ActionIndex, choice.Kind, hidden ? "" : choice.Label,
            code, zone, hidden ? "" : choice.EffectText ?? "", side, slot, position) { EffectIndex = index };
    }

    private static SpectatorCard PrivateCard(AgentCardView card) => new(card.Sequence, card.IsHidden ? 0 : card.Code,
        card.Attack ?? 0, card.Defense ?? 0, !FaceUp(card),
        card.Position is nameof(CardPosition.FaceDownDefence) or nameof(CardPosition.FaceUpDefence));

    private static bool FaceUp(AgentCardView card) =>
        card.Position is nameof(CardPosition.FaceUpAttack) or nameof(CardPosition.FaceUpDefence) or nameof(CardPosition.FaceUp);
}
