namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	private sealed record PackPurchase(string Token, BoosterPackDefinition Pack, int Count, int Cost);
	private PackPurchase? _pendingPackPurchase;

	/// <summary>每个卡店只保留一笔待确认报价。报价不扣款、不占用库存、不抽取卡片。</summary>
	public IReadOnlyDictionary<string, object?> QuotePackPurchase(string productId, int count)
	{
		lock (_sync)
		{
			_pendingPackPurchase = null;
			var pack = _packs.FirstOrDefault(p => "pack:" + p.Id == productId);
			if (pack is null)
				return QuoteError(_shopContent.UiText("shop.market.invalid"));
			if (count < 1 || count > PurchaseBatchLimit)
				return QuoteError(_shopContent.UiText("shop.pack.invalid_count"));
			if (_playablePool.Length == 0)
				return QuoteError(_shopContent.UiText("shop.pack.no_cards"));
			int available = _state.PackBoxStock.GetValueOrDefault(pack.Id);
			if (available < count)
				return QuoteError(_shopContent.FormatText("shop.receipt.low_stock", ("count", available)));
			int total = count * ComputePackEffectiveCost(pack);
			if (_state.Coins < total)
				return QuoteError(_shopContent.FormatText("shop.pack.insufficient", ("cost", total), ("coins", _state.Coins)));

			var quote = new PackPurchase(Guid.NewGuid().ToString("N"), pack, count, total);
			_pendingPackPurchase = quote;
			return new Dictionary<string, object?>
			{
				["success"] = true, ["token"] = quote.Token, ["name"] = pack.Name, ["count"] = count,
				["cost"] = total, ["cards"] = count * pack.CardsPerPack, ["balance"] = _state.Coins - total,
				["coins"] = _state.Coins,
				["minimum"] = FormatRarityBadge(pack.GuaranteedMinRarity)
			};
		}
	}

	private static Dictionary<string, object?> QuoteError(string message) =>
		new() { ["success"] = false, ["message"] = message };

	/// <summary>严格按报价结算。双击、换档和内容重载后，旧确认不能触发第二笔交易。</summary>
	public IReadOnlyDictionary<string, object?> ConfirmPackPurchase(string token)
	{
		lock (_sync)
		{
			var quote = _pendingPackPurchase;
			if (quote is null || quote.Token != token)
				return BuildActionResult(false, _shopContent.UiText("shop.receipt.expired"));
			_pendingPackPurchase = null;
			return OpenPack(quote.Pack.Id, quote.Count, false, quote);
		}
	}

	public void CancelPackPurchase(string token)
	{
		lock (_sync)
		{
			if (_pendingPackPurchase?.Token == token) _pendingPackPurchase = null;
		}
	}
}
