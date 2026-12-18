using System.Collections.Immutable;

namespace EgoPro.Domain;

/// <summary>按固定配方保存持有盒数。只有拆封部分产生可构筑的副本。</summary>
public sealed record PersonalBox(string DeckId, int Sealed, int Opened, ImmutableArray<int> Cards);

public static class PersonalCollection
{
    public static IEnumerable<PackInventory> Packs(this Duelist player) =>
        player.Supplements.Select(s => s.Inventory).Prepend(player.Inventory);

    // 不含初始牌、在售库存和个人密封品。同号卡不因来自不同商品而分开占用构筑限额。
    public static Dictionary<int, int> LooseCards(this Duelist player)
    {
        var counts = new Dictionary<int, int>();
        foreach (var pack in player.Packs())
            foreach (var card in pack.Cards) Add(card.Code, card.Quantity);
        foreach (var box in player.Boxes)
            if (box.Opened > 0)
                foreach (int code in box.Cards) Add(code, box.Opened);
        foreach (var line in player.SingleAccounts) Add(line.Code, line.Bought - line.Sold);
        // 陈列先占用，成交后由售出账代替这一格。原始卡源和个人回购票据不变。
        foreach (var sale in player.Showcase.Sales) Add(sale.Code, -sale.Count);
        foreach (var slot in player.Showcase.Slots) Add(slot.Code, -1);
        if (player.Warehouse == null || player.Warehouse.Singles.IsDefault) throw new CampaignException("error.profile");
        foreach (var item in player.Warehouse.Singles)
        {
            if (item is not { Count: > 0 }) throw new CampaignException("error.profile");
            Add(item.Code, -item.Count);
        }
        // 每份自组商品占用一整副实物牌。成交只把在架量转成售出量，撤柜才归还未售部分。
        if (player.BuiltDecks.IsDefault) throw new CampaignException("error.profile");
        foreach (var deck in player.BuiltDecks)
        {
            if (deck?.Recipe is not { } recipe || recipe.Main.IsDefault || recipe.Extra.IsDefault ||
                recipe.Side.IsDefault || deck.Quantity < 0 || deck.Sold < 0)
                throw new CampaignException("error.profile");
            long used = (long)deck.Quantity + deck.Sold;
            foreach (int code in recipe.Main.Concat(recipe.Extra).Concat(recipe.Side)) Add(code, -used);
        }
        return counts;

        void Add(int code, long amount)
        {
            long total = (long)counts.GetValueOrDefault(code) + amount;
            if (total < 0) throw new CampaignException("error.profile");
            if (total > int.MaxValue) throw new CampaignException("error.limit");
            if (total == 0) counts.Remove(code);
            else counts[code] = (int)total;
        }
    }

    public static int[] RecentCards(this Duelist player)
    {
        if (player.RecentBox != "")
            return player.Boxes.First(b => b.DeckId == player.RecentBox).Cards.Distinct().ToArray();
        var receipt = player.RecentPack == "" ? player.Inventory.Last :
            player.Packs().FirstOrDefault(p => p.Last?.PackId == player.RecentPack)?.Last;
        return receipt?.Pulls.Select(p => p.Code).Distinct().ToArray() ?? [];
    }
}
