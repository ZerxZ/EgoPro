using EgoPro.Cards;

namespace EgoPro.Duel.Protocol;

/// <summary>依据当前合法动作与已审阅的主包声明放行低风险提案。目标、素材、盖卡发动另行确认。</summary>
internal static class PartnerPolicy
{
    // 按这张票据上的共享 LP 估算，不能复用上次换手时的数值，也不能给素材和选卡套用发动费用。
    internal static PartnerLpPreview? Estimate(PlayerChoice choice, CardData card, int lp)
    {
        if (choice.Side != "A" || choice.Code != card.Id || choice.EffectIndex > 0 || lp <= 0 ||
            choice.Kind is not ("activate" or "chain_activate" or "yes")) return null;
        if (card.ActivationLpHalf) return new(lp, lp / 2, true);
        return card.ActivationLpCost > 0 ? new(lp, card.ActivationLpCost, false) : null;
    }

    internal static (bool Automatic, PartnerLpPreview? Cost) Review(PlayerFrame frame, CardBook book)
    {
        if (!frame.Reviewing || frame.Error != null || frame.Suggested < 0 ||
            frame.Prompt?.Choices.FirstOrDefault(c => c.Index == frame.Suggested) is not { } choice ||
            !book.Contains(choice.Code)) return default;
        var card = book[choice.Code];
        return (CanProceed(choice, card), Estimate(choice, card, frame.Board.TeamA.Lp));
    }

    internal static bool CanProceed(PlayerChoice choice, CardData card)
    {
        if (choice.Side != "A" || choice.Code != card.Id) return false;
        return choice.Kind switch
        {
            // 如有特殊解放要求，后续的 SelectTribute 仍然会拦截。
            "summon" or "set_monster" => choice.Zone == "Hand" && card.Level is >= 1 and <= 4,
            "set_spell" => (card.Type & 0x80000) == 0,
            "activate" or "chain_activate" or "yes" => SafeActivation(card, choice.Zone),
            _ => false
        };
    }

    private static bool SafeActivation(CardData card, string zone)
    {
        if (!card.KeepsField || card.AddonId != null || card.ActivationLpCost > 0 || card.ActivationLpHalf) return false;
        // 同一张通常魔法从手牌直接发动和消耗队友留下的盖卡，授权不同。
        if (card.Type == 0x2) return zone == "Hand";
        return (card.Type & 1) != 0 && zone is "Hand" or "MonsterZone" or "Grave";
    }
}
