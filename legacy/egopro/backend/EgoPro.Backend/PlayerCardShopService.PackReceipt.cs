namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	/// <summary>按需展开交易快照。返回副本，不重放规则、卡灵或奖励。</summary>
	public IReadOnlyDictionary<string, object?> GetPackReceipt(string expectedId = "")
	{
		lock (_sync)
		{
			var receipt = _state.LastPackReceipt;
			if (receipt is null || (!string.IsNullOrEmpty(expectedId) && receipt.Id != expectedId))
				return new Dictionary<string, object?>();
			var quantities = _state.Inventory.GroupBy(i => (i.CardCode, i.Rarity))
				.ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
			var groups = receipt.Cards.Select((card, index) => (card, index))
				.GroupBy(line => (line.card.Code, line.card.Rarity))
				.Select(group => new Dictionary<string, object?>
				{
					["first"] = group.First().index, ["quantity"] = group.Count(),
					["current"] = quantities.GetValueOrDefault(group.Key)
				}).ToArray();
			return new Dictionary<string, object?>
			{
				["id"] = receipt.Id, ["source"] = receipt.Source, ["pack_id"] = receipt.PackId,
				["name"] = receipt.PackName, ["count"] = receipt.PackCount, ["paid"] = receipt.Paid,
				["balance"] = receipt.Balance, ["cards_per_pack"] = receipt.CardsPerPack,
				["groups"] = groups,
				["cards"] = receipt.Cards.Select((card, index) => new Dictionary<string, object?>
				{
					["code"] = card.Code, ["name"] = card.Name, ["rarity"] = card.Rarity.ToString(),
					["rarity_label"] = FormatRarityBadge(card.Rarity), ["market_price"] = card.MarketPrice,
					["pack"] = index / receipt.CardsPerPack + 1, ["slot"] = index % receipt.CardsPerPack + 1,
					["guaranteed"] = (index + 1) % receipt.CardsPerPack == 0,
					["before"] = card.Before, ["after"] = card.Before + 1
				}).ToArray()
			};
		}
	}

	/// <summary>实时卡库与预组另行查询。仅接受当前收据上的位置，不猜测脚本随机卡池。</summary>
	public IReadOnlyDictionary<string, object?> InspectPackCard(string receiptId, int index)
	{
		lock (_sync)
		{
			var receipt = _state.LastPackReceipt;
			if (receipt is null || receipt.Id != receiptId || (uint)index >= (uint)receipt.Cards.Length)
				return new Dictionary<string, object?>();
			int code = receipt.Cards[index].Code;
			_cardById.TryGetValue(code, out var card);
			var sources = _tradeDecks.Select(d => new { d.Id, d.Title, Copies = DeckContents(d).Count(c => c == code) })
				.Where(d => d.Copies > 0).OrderByDescending(d => d.Copies).ToArray();
			return new Dictionary<string, object?>
			{
				["art_path"] = _artPathResolver(code, card?.Alias ?? 0) ?? "",
				["description"] = card?.Description ?? "",
				["card_type"] = card?.Type ?? 0, ["attribute"] = card?.Attribute ?? 0,
				["stock"] = _state.Inventory.Where(i => i.CardCode == code).Sum(i => i.Quantity),
				["product_id"] = sources.Length == 0 ? "" : "deck:" + sources[0].Id,
				["product_name"] = sources.Length == 0 ? "" : sources[0].Title,
				["decks"] = sources
					.Select(d => _shopContent.FormatText("shop.receipt.deck", ("name", d.Title), ("count", d.Copies)))
					.ToArray()
			};
		}
	}
}
