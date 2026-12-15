using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;

namespace EgoPro.Duel.Protocol;

/// <summary>严格白名单投影。不持有观众连接的原始对象、手牌、提示或事件文本。</summary>
internal sealed class PublicBoard(PileKnowledge piles)
{
    private SpectatorFrame? _last;

    public SpectatorFrame? Observe(AgentObservation view, TurnOrder turns, bool awaitingPhase, SpectatorVoice? voice = null,
        ImmutableArray<DuelCue> cues = default, long openChainId = 0)
    {
        if (view.State is not (AgentSessionState.InDuel or AgentSessionState.DuelEnded) || view.TurnCount < 1)
            return null;
        if (awaitingPhase && voice is null && cues.IsDefaultOrEmpty && view.State == AgentSessionState.InDuel) return null;
        if (view.State == AgentSessionState.DuelEnded) openChainId = 0;
        var active = view.CurrentTurnOwner switch { "self" => "A", "opponent" => "B", _ => "" };
        int actor = turns.Actor(view.TurnCount, active);
        if (actor < 0) return null;
        string phase = !awaitingPhase && Enum.TryParse<DuelPhase>(view.CurrentPhase, out var value) && Enum.IsDefined(value)
            ? value.ToString() : "";
        var a = piles.Project(0, VisibleSide(view.SelfSide));
        var b = piles.Project(1, VisibleSide(view.OpponentSide));
        if (voice is null && cues.IsDefaultOrEmpty && _last is not null && _last.OpenChainId == openChainId &&
            _last.Turn == view.TurnCount && _last.ActiveTeam == active &&
            _last.ActiveSeat == actor && _last.Phase == phase && Unchanged(_last.TeamA, a) && Unchanged(_last.TeamB, b))
            return _last;
        _last = new SpectatorFrame(view.SessionId, (_last?.Sequence ?? 0) + 1, view.TurnCount,
            phase, active, a, b, actor, turns.FirstTeam)
        {
            Voices = voice is { } line && line.Turn == view.TurnCount ? [line] : [],
            Cues = cues.IsDefault ? [] : cues,
            OpenChainId = openChainId
        };
        return _last;
    }

    private static bool Unchanged(SpectatorSide previous, SpectatorSide current) =>
        previous.Lp == current.Lp && previous.HandCount == current.HandCount &&
        previous.DeckCount == current.DeckCount && previous.ExtraCount == current.ExtraCount &&
        previous.GraveCount == current.GraveCount && previous.BanishedCount == current.BanishedCount &&
        previous.Monsters.AsSpan().SequenceEqual(current.Monsters.AsSpan()) &&
        previous.Spells.AsSpan().SequenceEqual(current.Spells.AsSpan());

    internal static SpectatorSide VisibleSide(AgentFieldSideView view) =>
        new(view.LifePoints, view.HandCount, view.DeckCount, view.ExtraCount, view.GraveCount,
            view.BanishedCount, [.. view.MonsterZone.Select(c => VisibleCard(c, "MonsterZone"))],
            [.. view.SpellZone.Select(c => VisibleCard(c, "SpellZone"))]);

    private static SpectatorCard VisibleCard(AgentCardView card, string zone)
    {
        // 上游可能保留刚翻回里侧的旧卡号，仅凭 Code 或 IsHidden 不能判断能否展示。
        bool publicFace = card.Location == zone && !card.IsHidden && card.Code > 0 &&
            card.Position is nameof(CardPosition.FaceUpAttack) or nameof(CardPosition.FaceUpDefence)
                or nameof(CardPosition.FaceUp);
        bool defending = card.Position is nameof(CardPosition.FaceUpDefence) or nameof(CardPosition.FaceDownDefence);
        return publicFace
            ? new SpectatorCard(card.Sequence, card.Code, card.Attack ?? 0, card.Defense ?? 0, false, defending)
            : new SpectatorCard(card.Sequence, 0, 0, 0, true, defending);
    }
}
