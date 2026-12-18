using System.Collections.Immutable;
using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>按实际拆封规格核对库存。改价、改包大小或暂停发售不重算历史所得。</summary>
internal static class BoosterArchive
{
    internal static bool Empty(PackInventory stock) => stock.Sealed == 0 && stock.Opened == 0 &&
        !stock.Cards.IsDefault && stock.Cards.IsEmpty && stock.Last == null &&
        stock.Specification == null && !stock.Editions.IsDefault && stock.Editions.IsEmpty;

    // 首批单包档只保存了收据。第一次交易补齐可由当时收据和默认商品恢复的字段。
    internal static PackInventory WithHistory(PackInventory stock, PackSpecification product)
    {
        if (!stock.Editions.IsEmpty || stock.Last is not { } last) return stock;
        int batch = last.Pulls.Length / product.Size;
        if (batch == 0) throw new CampaignException("error.profile");
        int unitPrice = last.Paid / batch;
        var old = product with { Name = last.PackName, Price = last.Paid == 0 ? product.Price : unitPrice };
        return stock with
        {
            Last = last with { Size = product.Size, Cover = product.Cover, UnitPrice = unitPrice },
            Editions = [new PackEdition(old, stock.Opened)]
        };
    }

    internal static ImmutableArray<PackEdition> Track(ImmutableArray<PackEdition> editions, PackSpecification product, int count)
    {
        for (int i = 0; i < editions.Length; i++)
        {
            var old = editions[i].Specification;
            if (old.Size != product.Size || !old.Common.SequenceEqual(product.Common) ||
                !old.Rare.SequenceEqual(product.Rare) || !old.Super.SequenceEqual(product.Super) ||
                !old.Ultra.SequenceEqual(product.Ultra)) continue;
            count += editions[i].Opened;
            editions = editions.RemoveAt(i);
            break;
        }
        return editions.Add(new PackEdition(product, count));
    }

    internal static bool Valid(PackInventory stock, string id, PackSpecification? legacy, int listed = 0)
    {
        if (stock.Sealed < 0 || stock.Opened < 0 || stock.Cards.IsDefault || stock.Editions.IsDefault) return false;
        if (listed < 0 || stock.Sealed > int.MaxValue - listed) return false;
        if (stock.Specification is { } sealedPack)
        {
            if (stock.Sealed + listed == 0 || !ValidProduct(sealedPack, id)) return false;
        }
        else if (listed > 0 || stock.Sealed > 0 && (legacy == null || !stock.Editions.IsEmpty)) return false;
        if (stock.Opened == 0) return stock.Cards.IsEmpty && stock.Last == null && stock.Editions.IsEmpty;
        if (stock.Last is not { } last || last.PackId != id || string.IsNullOrWhiteSpace(last.PackName) ||
            last.Id is not { Length: 32 } || !Guid.TryParseExact(last.Id, "N", out var guid) || guid == Guid.Empty ||
            last.Paid < 0 || last.Balance < 0 || (long)last.Balance + last.Paid > int.MaxValue ||
            last.Pulls.IsDefaultOrEmpty) return false;

        if (stock.Editions.IsEmpty)
        {
            if (legacy == null || stock.Specification != null || last.Size != 0 || last.Cover != 0 || last.UnitPrice != 0 ||
                last.Pulls.Length < legacy.Size) return false;
            stock = WithHistory(stock, legacy);
        }
        long opened = 0, expectedCards = 0;
        var allowed = new HashSet<(int, string)>();
        foreach (var edition in stock.Editions)
        {
            if (edition is not { Opened: > 0 } || !ValidProduct(edition.Specification, id)) return false;
            var spec = edition.Specification;
            opened += edition.Opened;
            expectedCards += (long)edition.Opened * spec.Size;
            foreach (var code in spec.Common) allowed.Add((code, "N"));
            foreach (var code in spec.Rare) allowed.Add((code, "R"));
            foreach (var code in spec.Super) allowed.Add((code, "SR"));
            foreach (var code in spec.Ultra) allowed.Add((code, "UR"));
        }
        if (opened != stock.Opened) return false;
        long rareOrBetter = 0;
        var counts = new Dictionary<(int, string), int>();
        foreach (var card in stock.Cards)
        {
            if (card is not { Quantity: > 0 } || !allowed.Contains((card.Code, card.Rarity)) ||
                !counts.TryAdd((card.Code, card.Rarity), card.Quantity)) return false;
            expectedCards -= card.Quantity;
            if (card.Rarity != "N") rareOrBetter += card.Quantity;
        }
        return expectedCards == 0 && ValidReceipt(stock, counts, rareOrBetter);
    }

    private static bool ValidReceipt(PackInventory stock, Dictionary<(int, string), int> counts, long rareOrBetter)
    {
        var edition = stock.Editions[^1];
        var spec = edition.Specification;
        var last = stock.Last!;
        if (last.PackName != spec.Name || last.Size != spec.Size || last.Cover != spec.Cover ||
            last.UnitPrice != (last.Paid == 0 ? 0 : spec.Price) || last.Pulls.Length % spec.Size != 0) return false;
        int batch = last.Pulls.Length / spec.Size;
        if (batch > BoosterShop.MaxBatch || batch > edition.Opened || last.Paid != (long)batch * last.UnitPrice)
            return false;

        // 整笔倒序核对，跨包重复卡也须逐张吻合。保底只认每包的末位。
        var product = spec.Product();
        for (int i = last.Pulls.Length - 1; i >= 0; i--)
        {
            var pull = last.Pulls[i];
            if (pull == null || string.IsNullOrWhiteSpace(pull.Name) || pull.Before < 0 ||
                (i + 1) % spec.Size == 0 && pull.Rarity == "N" ||
                !counts.TryGetValue((pull.Code, pull.Rarity), out int after) || pull.Before != after - 1 ||
                !product.Pool(pull.Rarity).Contains(pull.Code)) return false;
            counts[(pull.Code, pull.Rarity)] = pull.Before;
            if (pull.Rarity != "N") rareOrBetter--;
        }
        return rareOrBetter >= stock.Opened - batch;
    }

    private static bool ValidProduct(PackSpecification? spec, string id)
    {
        if (spec == null || spec.Id != id || spec.Common.IsDefaultOrEmpty || spec.Rare.IsDefaultOrEmpty ||
            spec.Super.IsDefaultOrEmpty || spec.Ultra.IsDefaultOrEmpty) return false;
        try { BoosterShop.ValidateProduct(spec.Product()); return true; }
        catch (CampaignException) { return false; }
    }
}
