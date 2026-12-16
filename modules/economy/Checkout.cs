using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

public sealed record CartLine(bool Box, string Id, int Count)
{
    public const int MaxCount = 999;
}

public sealed record CheckoutQuote(Guid Owner, int Before, int Total, int After, ImmutableArray<CartLine> Lines);

/// <summary>逐项复用整盒和卡包的在售报价与密封库存规则。全单通过后才交由世界会话写档。</summary>
public sealed class Checkout(BoosterCatalog boosters, PersonalBoxes boxes)
{
    public CheckoutQuote Quote(Duelist player, IEnumerable<CartLine> lines)
    {
        if (lines is null or ImmutableArray<CartLine> { IsDefault: true }) throw new CampaignException("error.intent");
        var items = lines.ToImmutableArray();
        var next = Apply(player, items);
        return new CheckoutQuote(player.Id, player.Dp, player.Dp - next.Dp, next.Dp, items);
    }

    public Duelist Confirm(Duelist player, CheckoutQuote quote)
    {
        if (player.Id != quote.Owner || player.Dp != quote.Before) throw new CampaignException("error.stale");
        var next = Apply(player, quote.Lines);
        if (next.Dp != quote.After || player.Dp - next.Dp != quote.Total) throw new CampaignException("error.stale");
        return next;
    }

    private Duelist Apply(Duelist player, ImmutableArray<CartLine> items)
    {
        if (items.IsDefaultOrEmpty) throw new CampaignException("error.intent");
        var seen = new HashSet<(bool Box, string Id)>();
        foreach (var line in items)
        {
            if (string.IsNullOrWhiteSpace(line?.Id) || line.Count is < 1 or > CartLine.MaxCount ||
                !seen.Add((line.Box, line.Id))) throw new CampaignException("error.intent");
            if (line.Box)
            {
                player = boxes.BuySealed(player, line.Id, line.Count);
                continue;
            }

            player = boosters.BuyOrder(player, line.Id, line.Count);
        }
        return player;
    }
}
