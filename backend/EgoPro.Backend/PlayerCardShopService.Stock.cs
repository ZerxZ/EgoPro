using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	private void EnsureDefaultBoxStockInternal(bool resetStockToQuota)
	{
		int logisticsLv = GetFacilityLevelInternal("auto_logistics");
		int bonus = QuotaBonus(logisticsLv);
		int limit = QuotaLimit;
		int minimum = Math.Min(QuotaMinimum, limit);
		foreach (BoosterPackDefinition pack in _packs)
		{
			int defaultQuota = Math.Clamp(pack.DefaultQuota + bonus, minimum, limit);
			if (!_state.PackRestockQuota.TryGetValue(pack.Id, out int quota) || quota < 1)
			{
				quota = defaultQuota;
				_state.PackRestockQuota[pack.Id] = quota;
			}
			if (resetStockToQuota || !_state.PackBoxStock.ContainsKey(pack.Id))
			{
				_state.PackBoxStock[pack.Id] = quota;
			}
		}
	}

	private void GrantStarterStock()
	{
		if (_playablePool.Length == 0)
			return;
		if (!_rulesEngine.TryInvokeString("shop_initial_rarities", out string stock)) return;
		foreach (string item in stock.Split(',', 256, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
		{
			if (!Enum.TryParse<CardShopRarity>(item, true, out var rarity) || !Enum.IsDefined(rarity)) continue;
			AddInventoryItemInternal(PickRandomCardForRarity(rarity).Id, rarity, 1);
		}

		int displayCount = RuleInt("shop_initial_display_count", 0, 0, GetCurrentTier().ShelfCapacity);
		for (int slot = 0; slot < displayCount && _state.Inventory.Count > 0; slot++)
		{
			var item = _state.Inventory[0];
			int market = ComputeMarketPrice(item.CardCode, item.Rarity);
			item.Quantity--;
			if (item.Quantity <= 0)
				_state.Inventory.RemoveAt(0);
			_state.Shelves.Add(new PlayerCardShopShelfSlot
			{
				SlotIndex = slot,
				CardCode = item.CardCode,
				Rarity = item.Rarity,
				AskPrice = Math.Max(market, MinimumAsk),
				MarketPriceAtList = market,
			});
		}
	}

	/// <summary>拆包数量、保底和卡池取自当前项目。</summary>
	public IReadOnlyDictionary<string, object?> BuyAndOpenPack(string packId) =>
		BuyAndOpenPackBatch(packId, 1);

	/// <summary>Buys and opens 1 or multiple booster packs (e.g. 5-pack bulk pull) in one ceremony.</summary>
	public IReadOnlyDictionary<string, object?> BuyAndOpenPackBatch(string packId, int requestedCount) => OpenPack(packId, requestedCount, false);

	private IReadOnlyDictionary<string, object?> OpenPack(string packId, int requestedCount, bool owned)
	{
		lock (_sync)
		{
			if (requestedCount < 1) return BuildActionResult(false, _shopContent.UiText("shop.pack.invalid_count"));
			int packCount = Math.Min(requestedCount, PurchaseBatchLimit);
			BoosterPackDefinition? pack = _packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, _shopContent.FormatText("shop.pack.unknown", ("id", packId)));

			if (_playablePool.Length == 0)
				return BuildActionResult(false, _shopContent.UiText("shop.pack.no_cards"));

			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int stock = owned ? _state.SealedStock.GetValueOrDefault("pack:" + pack.Id) : _state.PackBoxStock.GetValueOrDefault(pack.Id, 0);
			if (stock <= 0)
				return BuildActionResult(false, _shopContent.FormatText("shop.pack.empty", ("name", pack.Name)));

			int actualPacks = Math.Min(packCount, stock);
			int unitCost = owned ? 0 : ComputePackEffectiveCost(pack);
			int totalCost = unitCost * actualPacks;
			if (_state.Coins < totalCost)
			{
				if (actualPacks > 1 && _state.Coins >= unitCost)
				{
					actualPacks = Math.Max(1, _state.Coins / unitCost);
					totalCost = unitCost * actualPacks;
				}
				else
				{
					return BuildActionResult(false, _shopContent.FormatText("shop.pack.insufficient", ("cost", totalCost), ("coins", _state.Coins)));
				}
			}

			_state.Coins -= totalCost;
			if (owned) _state.SealedStock["pack:" + pack.Id] = stock - actualPacks;
			else _state.PackBoxStock[pack.Id] = stock - actualPacks;
			_state.PacksOpened += actualPacks;

			var pulledCards = new List<object?>(pack.CardsPerPack * actualPacks);
			var unlockedSpirits = new List<string>();
			CardShopRarity bestPull = CardShopRarity.N;

			for (int p = 0; p < actualPacks; p++)
			{
				for (int i = 0; i < pack.CardsPerPack; i++)
				{
					bool isGuaranteedSlot = i == pack.CardsPerPack - 1;
					CardShopRarity rarity = RollPackRarity(pack, isGuaranteedSlot);
					if (rarity > bestPull)
						bestPull = rarity;

					NamedCard card = PickPackCard(pack, rarity);
					AddInventoryItemInternal(card.Id, rarity, 1);

					int market = ComputeMarketPrice(card.Id, rarity);
					pulledCards.Add(SerializeCardMeta(card.Id, rarity, market));

					string? awakened = CardPulledResonanceResolver?.Invoke(card.Id, rarity);
					if (!string.IsNullOrWhiteSpace(awakened) && !unlockedSpirits.Contains(awakened, StringComparer.Ordinal))
						unlockedSpirits.Add(awakened);
				}
			}

			SaveStateSafe();
			string bestTag = FormatRarityBadge(bestPull);
			string spiritSuffix = unlockedSpirits.Count > 0
				? _shopContent.FormatText("shop.pack.resonance", ("names", string.Join("、", unlockedSpirits)))
				: "";
			string packLabel = actualPacks > 1 ? _shopContent.FormatText("shop.pack.batch", ("count", actualPacks), ("name", pack.Name)) : _shopContent.FormatText("shop.pack.single", ("name", pack.Name));
			string msg = _shopContent.FormatText("shop.pack.result", ("pack", packLabel), ("count", pulledCards.Count), ("cost", totalCost), ("rarity", bestTag), ("spirits", spiritSuffix));
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["pulled_cards"] = pulledCards;
			res["packs_opened_now"] = actualPacks;
			res["best_rarity"] = bestPull.ToString();
			res["unlocked_spirits"] = unlockedSpirits.Cast<object?>().ToList();
			return res;
		}
	}

	/// <summary>按当前回收规则处理超过保留数量的卡片。</summary>
	public IReadOnlyDictionary<string, object?> RecycleSurplusCommonCards(int? keepPerStack = null)
	{
		lock (_sync)
		{
			int safeKeep = Math.Clamp(keepPerStack ?? RecycleKeep, 1, 5);
			var maxRarity = RecycleMaxRarity;
			int logisticsLv = GetFacilityLevelInternal("auto_logistics");

			int recycledCount = 0;
			int gainedDp = 0;
			for (int i = _state.Inventory.Count - 1; i >= 0; i--)
			{
				PlayerCardShopInventoryItem item = _state.Inventory[i];
				if (item.Rarity > maxRarity || item.Quantity <= safeKeep)
					continue;

				int surplus = item.Quantity - safeKeep;
				int market = ComputeMarketPrice(item.CardCode, item.Rarity);
				int unitRecycle = RuleInt("calc_recycle_unit_price", 0, 0, PriceLimit, market, logisticsLv);
				if (unitRecycle == 0) continue;
				item.Quantity = safeKeep;
				recycledCount += surplus;
				gainedDp += surplus * unitRecycle;
			}

			if (recycledCount <= 0)
				return BuildActionResult(false, _shopContent.FormatText("shop.pack.no_surplus", ("keep", safeKeep)));

			_state.Coins += gainedDp;
			_state.TotalRevenue += gainedDp;
			_state.TodayRevenue += gainedDp;
			SaveStateSafe();

			string msg = _shopContent.FormatText("shop.pack.recycled", ("count", recycledCount), ("amount", gainedDp));
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["recycled_count"] = recycledCount;
			res["coins_gained"] = gainedDp;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> RestockAllBoxes(bool isDailyAutoRestock = false)
	{
		lock (_sync)
		{
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int missingTotal = 0;
			foreach (BoosterPackDefinition pack in _packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
				int cur = _state.PackBoxStock.GetValueOrDefault(pack.Id, 0);
				if (cur < quota)
					missingTotal += (quota - cur);
			}

			if (missingTotal <= 0)
				return BuildActionResult(true, _shopContent.UiText("shop.pack.full"));

			int logisticsLv = GetFacilityLevelInternal("auto_logistics");
			int expressFee = RuleInt("shop_express_fee", -1, 0, PriceLimit, logisticsLv);
			if (!isDailyAutoRestock)
			{
				if (expressFee < 0) return BuildActionResult(false, _shopContent.UiText("shop.pack.failed"));
				if (_state.Coins < expressFee)
					return BuildActionResult(false, _shopContent.FormatText("shop.pack.express_cost", ("fee", expressFee), ("coins", _state.Coins)));
				_state.Coins -= expressFee;
			}

			foreach (BoosterPackDefinition pack in _packs)
			{
				int quota = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
				_state.PackBoxStock[pack.Id] = Math.Max(_state.PackBoxStock.GetValueOrDefault(pack.Id, 0), quota);
			}
			_state.RestockCyclesCompleted++;
			SaveStateSafe();

			string msg = isDailyAutoRestock
				? _shopContent.FormatText("shop.pack.delivered", ("count", missingTotal))
				: _shopContent.FormatText("shop.pack.restocked", ("fee", expressFee), ("count", missingTotal));
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["restocked_packs"] = missingTotal;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> AdjustPackQuota(string packId, int delta)
	{
		lock (_sync)
		{
			BoosterPackDefinition? pack = _packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
			if (pack is null)
				return BuildActionResult(false, _shopContent.FormatText("shop.pack.unknown", ("id", packId)));
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			int cur = _state.PackRestockQuota.GetValueOrDefault(pack.Id, pack.DefaultQuota);
			int limit = QuotaLimit;
			int next = (int)Math.Clamp((long)cur + delta, Math.Min(QuotaMinimum, limit), limit);
			_state.PackRestockQuota[pack.Id] = next;
			SaveStateSafe();
			string msg = _shopContent.FormatText("shop.pack.quota", ("name", pack.Name), ("count", next));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	private void AddInventoryItemInternal(int cardCode, CardShopRarity rarity, int deltaQty)
	{
		if (deltaQty <= 0)
			return;
		PlayerCardShopInventoryItem? existing = _state.Inventory.FirstOrDefault(i => i.CardCode == cardCode && i.Rarity == rarity);
		if (existing is not null)
		{
			existing.Quantity += deltaQty;
		}
		else
		{
			_state.Inventory.Add(new PlayerCardShopInventoryItem
			{
				CardCode = cardCode,
				Rarity = rarity,
				Quantity = deltaQty,
			});
		}
	}
}
