using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	public IReadOnlyDictionary<string, object?> ListCardOnShelf(int slotIndex, int cardCode, CardShopRarity rarity, int askPrice)
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			if (slotIndex < 0 || slotIndex >= tier.ShelfCapacity)
				return BuildActionResult(false, _shopContent.FormatText("shop.counter.bounds", ("count", tier.ShelfCapacity)));

			PlayerCardShopInventoryItem? inv = _state.Inventory.FirstOrDefault(i => i.CardCode == cardCode && i.Rarity == rarity && i.Quantity > 0);
			if (inv is null)
				return BuildActionResult(false, _shopContent.UiText("shop.counter.no_card"));

			PlayerCardShopShelfSlot? existing = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (existing is not null)
			{
				ReturnMerchandise(existing);
				_state.Shelves.Remove(existing);
				RemoveCustomersTargetingSlot(slotIndex);
			}

			int market = ComputeMarketPrice(cardCode, rarity);
			int clampedPrice = Math.Clamp(askPrice <= 0 ? market : askPrice, MinimumAsk, PriceLimit);

			inv.Quantity--;
			if (inv.Quantity <= 0)
				_state.Inventory.Remove(inv);

			_state.Shelves.Add(new PlayerCardShopShelfSlot
			{
				SlotIndex = slotIndex,
				CardCode = cardCode,
				Rarity = rarity,
				AskPrice = clampedPrice,
				MarketPriceAtList = market,
			});
			_state.Shelves.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
			SaveStateSafe();

			string cardName = ResolveCardName(cardCode);
			string msg = _shopContent.FormatText("shop.counter.list", ("rarity", rarity), ("name", cardName), ("slot", slotIndex + 1), ("price", clampedPrice));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>Updates the asking price of an already-listed shelf card on the fly without removing it.</summary>
	public IReadOnlyDictionary<string, object?> RepriceShelfItem(int slotIndex, int newAskPrice)
	{
		lock (_sync)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (slot is null)
				return BuildActionResult(false, _shopContent.UiText("shop.counter.no_product"));

			int clamped = Math.Clamp(newAskPrice, MinimumAsk, PriceLimit);
			slot.AskPrice = clamped;
			SaveStateSafe();
			string msg = _shopContent.FormatText("shop.counter.reprice", ("slot", slotIndex + 1), ("name", MerchandiseName(slot)), ("price", clamped));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public IReadOnlyDictionary<string, object?> AutoStockEmptyShelves()
	{
		lock (_sync)
		{
			ShopTierDefinition tier = GetCurrentTier();
			int showcaseLv = GetFacilityLevelInternal("showcase_lighting");
			int filled = 0;
			var quotes = new CardQuotes(this);

			for (int slot = 0; slot < tier.ShelfCapacity; slot++)
			{
				if (_state.Shelves.Any(s => s.SlotIndex == slot))
					continue;
				if (_state.Inventory.Count == 0)
					break;

				PlayerCardShopInventoryItem best = _state.Inventory
					.OrderByDescending(i => quotes.Get(i.CardCode, i.Rarity))
					.First();
				int market = quotes.Get(best.CardCode, best.Rarity);
				int smartPrice = Math.Max(MinimumAsk, RuleInt("calc_shelf_smart_price", market, 1, PriceLimit, market, showcaseLv));

				best.Quantity--;
				if (best.Quantity <= 0)
					_state.Inventory.Remove(best);

				_state.Shelves.Add(new PlayerCardShopShelfSlot
				{
					SlotIndex = slot,
					CardCode = best.CardCode,
					Rarity = best.Rarity,
					AskPrice = smartPrice,
					MarketPriceAtList = market,
				});
				filled++;
			}

			if (filled == 0)
				return BuildActionResult(false, _state.Inventory.Count == 0 ? _shopContent.UiText("shop.counter.no_stock") : _shopContent.UiText("shop.counter.full"));

			_state.Shelves.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
			SaveStateSafe();
			string msg = _shopContent.FormatText("shop.counter.auto", ("count", filled));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	public IReadOnlyDictionary<string, object?> RemoveShelfItem(int slotIndex)
	{
		lock (_sync)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == slotIndex);
			if (slot is null)
				return BuildActionResult(false, _shopContent.UiText("shop.counter.slot_empty"));

			ReturnMerchandise(slot);
			_state.Shelves.Remove(slot);
			RemoveCustomersTargetingSlot(slotIndex);
			SaveStateSafe();

			string msg = _shopContent.FormatText("shop.counter.remove", ("slot", slotIndex + 1), ("name", MerchandiseName(slot)));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>
	/// Ensures the player owns at least the required copy count of every card in their chosen starter deck
	/// inside <see cref="PlayerCardShopSaveData.Inventory"/> (used by Story Mode owned-card-pool deck building).
	/// </summary>
	public void SeedDeckCardsIntoInventory(IEnumerable<int> cardCodes)
	{
		if (cardCodes is null)
			return;

		lock (_sync)
		{
			var requiredByCode = new Dictionary<int, int>();
			foreach (int code in cardCodes)
			{
				if (code <= 0)
					continue;
				requiredByCode[code] = requiredByCode.GetValueOrDefault(code, 0) + 1;
			}

			if (requiredByCode.Count == 0)
				return;

			var rarity = ReadRarity("shop_starter_deck_rarity", CardShopRarity.N);
			bool changed = false;
			foreach ((int code, int requiredQty) in requiredByCode)
			{
				int currentQty = 0;
				foreach (PlayerCardShopInventoryItem item in _state.Inventory)
				{
					if (item.CardCode == code && item.Quantity > 0)
						currentQty += item.Quantity;
				}

				if (currentQty < requiredQty)
				{
					AddInventoryItemInternal(code, rarity, requiredQty - currentQty);
					changed = true;
				}
			}

			if (changed)
				SaveStateSafe();
		}
	}

	/// <summary>
	/// Returns the player's owned card quantities grouped by card code across all rarities in personal inventory.
	/// </summary>
	public IReadOnlyDictionary<int, int> GetOwnedCardCountsByCode()
	{
		lock (_sync)
		{
			var counts = new Dictionary<int, int>();
			foreach (PlayerCardShopInventoryItem item in _state.Inventory)
			{
				if (item.CardCode > 0 && item.Quantity > 0)
					counts[item.CardCode] = counts.GetValueOrDefault(item.CardCode, 0) + item.Quantity;
			}
			return counts;
		}
	}
}
