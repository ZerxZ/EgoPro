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
    private string _firstTeam = "";

    public void Observe(byte[] packet)
    {
        if (packet is [(byte)StocMessage.GameMsg, (byte)GameMessage.Start, var side, ..])
            _firstTeam = side == 0 ? "A" : "B";
        _locations.Observe(packet);
        _effects.Observe(packet);
    }

    public PlayerFrame Capture(AgentObservation view, long sequence, long ticket, string? error)
    {
        var me = view.SelfSide;
        var other = PublicBoard.VisibleSide(view.OpponentSide);
        var active = view.CurrentTurnOwner switch { "self" => "A", "opponent" => "B", _ => "" };
        var own = new SpectatorSide(me.LifePoints, me.HandCount, me.DeckCount, me.ExtraCount,
            me.GraveCount, me.BanishedCount, [.. me.MonsterZone.Select(PrivateCard)], [.. me.SpellZone.Select(PrivateCard)]);
        int actor = view.TurnCount < 1 ? -1 : active == "A" ? 0 : 1;
        var board = new SpectatorFrame(view.SessionId, sequence, view.TurnCount, view.CurrentPhase, active, own, other,
            actor, _firstTeam);

        var prompt = view.PendingPrompt;
        var decision = prompt == null ? null : PlayerQuestions.Project(prompt, _locations.Message, ticket,
            choice => Choice(choice, prompt.Choices.Count, other, view.OpponentSide));
        return new PlayerFrame(board, [.. me.Hand.Select(c => c.IsHidden ? 0 : c.Code)], decision, error,
            [.. (me.Graveyard ?? []).Where(c => !c.IsHidden).Select(c => c.Code)],
            [.. (me.Banished ?? []).Where(c => !c.IsHidden && FaceUp(c)).Select(c => c.Code)],
            [.. (me.KnownExtraDeck ?? []).Where(c => !c.IsHidden).Select(c => c.Code)], _effects.Snapshot(),
            PublicPile(view.OpponentSide.Graveyard, "Grave"), PublicPile(view.OpponentSide.Banished, "Removed"));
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
        return new PlayerChoice(choice.ActionIndex, choice.Kind, hidden ? "" : choice.Label,
            hidden ? 0 : choice.CardCode ?? 0, zone, hidden ? "" : choice.EffectText ?? "", side, slot, position);
    }

    private static SpectatorCard PrivateCard(AgentCardView card) => new(card.Sequence, card.IsHidden ? 0 : card.Code,
        card.Attack ?? 0, card.Defense ?? 0, !FaceUp(card),
        card.Position is nameof(CardPosition.FaceDownDefence) or nameof(CardPosition.FaceUpDefence));

    private static bool FaceUp(AgentCardView card) =>
        card.Position is nameof(CardPosition.FaceUpAttack) or nameof(CardPosition.FaceUpDefence) or nameof(CardPosition.FaceUp);
}
