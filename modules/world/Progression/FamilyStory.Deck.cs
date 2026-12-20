using EgoPro.Domain;

namespace EgoPro.World;

internal static partial class FamilyStory
{
    private static long DeckUnlockDay(FamilyRecord f) =>
        Math.Max(f.StartDay + 14L, (long)f.FirstCardDay + (8 - Weekday(f.FirstCardDay)));

    private static bool HasDeckWindow(Duelist player, FamilyRecord f) =>
        HasLife(player, f) &&
        f.FirstCardCode > 0 &&
        f.FirstCardDay > 0 &&
        player.Day >= DeckUnlockDay(f);

    private static string DecideDeckAdvice(string advice, string firstCardReason) =>
        advice == "swap" && firstCardReason == "play" ? "swap" : "keep";

    private static FamilyDeckView? ProjectDeck(
        Duelist player,
        FamilyRecord f,
        FamilyLifeView life,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (!HasDeckWindow(player, f) || resolveDeck(f.FirstCardCode) is not { } plan)
            return null;

        // 目录缓存跨预览复用。Deck 的数组可写，不能让调用方改到下一次借出的牌。
        static Deck Snapshot(Deck source) => source with
        {
            Main = [.. source.Main], Extra = [.. source.Extra], RivalDeckIds = [.. source.RivalDeckIds]
        };
        var original = Snapshot(plan.Original);
        var suggested = Snapshot(plan.Suggested);
        return new(
            original,
            suggested,
            f.DeckDecision == "swap" ? suggested : original,
            plan.Hand,
            plan.OutCode,
            plan.InCode,
            f.DeckAdvice,
            f.DeckDecision,
            f.DeckDay,
            life.Here);
    }

    private static Duelist AdviseDeck(
        Duelist player,
        FamilyRecord f,
        string input,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (!HasDeckWindow(player, f) || f.DeckDay != 0 || f.DeckAdvice.Length != 0)
            throw new CampaignException("error.intent");

        var parts = input.Split('|');
        if (parts.Length != 2 || parts[0] != "deck_advice")
            throw new CampaignException("error.intent");

        string advice = parts[1];
        if (advice is not ("hand" or "swap" or "listen"))
            throw new CampaignException("error.intent");

        if (resolveDeck(f.FirstCardCode) is null)
            throw new CampaignException("error.intent");

        var life = ProjectLife(player, f);
        if (!life.Here)
            throw new CampaignException("error.not_here");

        string decision = DecideDeckAdvice(advice, f.FirstCardReason);
        return player with
        {
            Family = f with
            {
                DeckAdvice = advice,
                DeckDecision = decision,
                DeckDay = player.Day
            }
        };
    }

    private static bool DefaultDeck(FamilyRecord f) =>
        f.DeckAdvice is { Length: 0 } &&
        f.DeckDecision is { Length: 0 } &&
        f.DeckDay == 0;

    private static bool ValidDeck(
        Duelist player,
        FamilyRecord f,
        Func<int, FamilyDeckPlan?> resolveDeck)
    {
        if (f.DeckAdvice is null || f.DeckDecision is null) return false;
        if (f.DeckAdvice.Length == 0)
            return DefaultDeck(f);

        if (!HasDeckWindow(player, f)) return false;
        if (f.DeckAdvice is not ("hand" or "swap" or "listen")) return false;
        if (f.DeckDecision != DecideDeckAdvice(f.DeckAdvice, f.FirstCardReason)) return false;
        long unlockDay = DeckUnlockDay(f);
        if (f.DeckDay < unlockDay || f.DeckDay > player.Day) return false;
        return resolveDeck(f.FirstCardCode) is not null;
    }
}
