namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	// 自购、库存和奖励走同一套卡池与保底规则。回看没有入口调用这里。
	private ShopPackReceipt DrawIntoStock(BoosterPackDefinition pack, int count, int paid, string source)
	{
		var quantities = _state.Inventory.GroupBy(i => i.CardCode)
			.ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
		var cards = new ShopPackPull[count * pack.CardsPerPack];
		for (int index = 0; index < cards.Length; index++)
		{
			bool guaranteed = (index + 1) % pack.CardsPerPack == 0;
			var rarity = RollPackRarity(pack, guaranteed);
			var card = PickPackCard(pack, rarity);
			int before = quantities.GetValueOrDefault(card.Id);
			AddInventoryItemInternal(card.Id, rarity, 1);
			quantities[card.Id] = before + 1;
			cards[index] = new(card.Id, card.Name, rarity, before, ComputeMarketPrice(card.Id, rarity));
		}

		_pendingPackPurchase = null;
		_state.PacksOpened += count;
		return _state.LastPackReceipt = new(Guid.NewGuid().ToString("N"), source, pack.Id, pack.Name,
			count, pack.CardsPerPack, paid, _state.Coins, cards);
	}

	private List<string> ResolvePackResonance(ShopPackReceipt receipt)
	{
		var awakened = new List<string>();
		foreach (var card in receipt.Cards)
		{
			string? spirit = CardPulledResonanceResolver?.Invoke(card.Code, card.Rarity);
			if (!string.IsNullOrWhiteSpace(spirit) && !awakened.Contains(spirit, StringComparer.Ordinal))
				awakened.Add(spirit);
		}
		return awakened;
	}

	private List<object?> SerializePulls(ShopPackReceipt receipt) => receipt.Cards.Select(
		card => (object?)SerializeCardMeta(card.Code, card.Rarity, card.MarketPrice)).ToList();
}
