using System.Globalization;
using EgoPro.Domain;

namespace EgoPro.World;

internal static partial class FamilyStory
{
    private const int PreviewHandLimit = 5;

    private static FamilyCardView ProjectFirstCard(
        Duelist player,
        FamilyRecord f,
        FamilyLifeView life,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain)
    {
        if (f.FirstCardCode > 0)
        {
            return new(
                [f.FirstCardCode],
                f.FirstCardCode,
                f.FirstCardReason,
                f.FirstCardReply,
                f.FirstCardDay,
                f.FirstCardStarter,
                CanShare: false);
        }

        var (source, starter) = ResolveCardSource(player, starterMain, isPackageMain);
        if (!life.Here)
        {
            return new(
                [],
                0,
                life.Interest,
                "",
                0,
                starter,
                CanShare: false);
        }

        var (hand, code) = PreviewSelection(source, life.Interest);
        return new(
            Array.AsReadOnly(hand),
            code,
            life.Interest,
            "",
            0,
            starter,
            CanShare: true);
    }

    private static Duelist ShareFirstCard(
        Duelist player,
        FamilyRecord f,
        string input,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain)
    {
        if (!HasLife(player, f) || f.FirstCardCode != 0)
            throw new CampaignException("error.intent");

        var parts = input.Split('|');
        if (parts.Length != 3 || parts[0] != "first_card")
            throw new CampaignException("error.intent");
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int code) ||
            code <= 0 || parts[1] != code.ToString(CultureInfo.InvariantCulture))
            throw new CampaignException("error.intent");

        string reply = parts[2];
        if (!IsTopic(reply))
            throw new CampaignException("error.intent");

        var life = ProjectLife(player, f);
        if (!life.Here)
            throw new CampaignException("error.not_here");

        var (source, starter) = ResolveCardSource(player, starterMain, isPackageMain);
        var (_, selected) = PreviewSelection(source, life.Interest);
        if (code != selected)
            throw new CampaignException("error.intent");

        return player with
        {
            Family = f with
            {
                FirstCardCode = selected,
                FirstCardReason = life.Interest,
                FirstCardReply = reply,
                FirstCardDay = player.Day,
                FirstCardStarter = starter
            }
        };
    }

    private static (IReadOnlyList<int> Cards, bool Starter) ResolveCardSource(
        Duelist player,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain)
    {
        if (player.StoryDeck is { } saved)
        {
            var packageCards = new List<int>(saved.Main.Length);
            foreach (int code in saved.Main)
                if (isPackageMain(code)) packageCards.Add(code);
            if (packageCards.Count > 0)
                return (packageCards, false);
        }
        return (starterMain, true);
    }

    private static (int[] Hand, int Code) PreviewSelection(IReadOnlyList<int> source, string interest)
    {
        uint seed = 0x9e3779b9u;
        var seen = new HashSet<int>();
        var distinct = new List<int>();
        foreach (int card in source)
        {
            seed = Mix(seed ^ (uint)card);
            if (seen.Add(card)) distinct.Add(card);
        }

        distinct.Sort((a, b) =>
        {
            int cmp = Mix(seed ^ (uint)a).CompareTo(Mix(seed ^ (uint)b));
            return cmp != 0 ? cmp : a.CompareTo(b);
        });

        int count = Math.Min(PreviewHandLimit, distinct.Count);
        int[] hand = distinct.GetRange(0, count).ToArray();

        uint handSeed = 0x85ebca6bu;
        foreach (int card in hand)
            handSeed = Mix(handSeed ^ (uint)card);

        int pick = (int)((handSeed + (uint)TopicIndex(interest)) % (uint)hand.Length);
        return (hand, hand[pick]);
    }

    private static uint Mix(uint value)
    {
        value ^= value >> 16;
        value *= 0x7feb352du;
        value ^= value >> 15;
        value *= 0x846ca68bu;
        value ^= value >> 16;
        return value;
    }

    private static bool DefaultFirstCard(FamilyRecord f) =>
        f.FirstCardCode == 0 &&
        f.FirstCardReason is { Length: 0 } &&
        f.FirstCardReply is { Length: 0 } &&
        f.FirstCardDay == 0 &&
        !f.FirstCardStarter;

    private static bool ValidFirstCard(
        Duelist player,
        FamilyRecord f,
        IReadOnlyList<int> starterMain,
        Func<int, bool> isPackageMain)
    {
        if (f.FirstCardReason is null || f.FirstCardReply is null) return false;
        if (!HasLife(player, f) || f.FirstCardCode == 0)
            return DefaultFirstCard(f);

        if (f.FirstCardCode <= 0 || !isPackageMain(f.FirstCardCode)) return false;
        if (!IsTopic(f.FirstCardReason) || !IsTopic(f.FirstCardReply)) return false;
        if ((long)f.FirstCardDay < f.StartDay + 7L || f.FirstCardDay > player.Day) return false;
        if (f.JoinedWeek == 0 && f.FirstCardReason != InnateTopic(f.Choice)) return false;

        if (f.FirstCardStarter)
        {
            var (_, selected) = PreviewSelection(starterMain, f.FirstCardReason);
            if (selected != f.FirstCardCode) return false;
        }

        return true;
    }
}
