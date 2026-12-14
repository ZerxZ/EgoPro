using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	public IReadOnlyDictionary<string, object?> GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	private string ResolveCardName(int cardCode) =>
		_cardById.TryGetValue(cardCode, out NamedCard? card) && !string.IsNullOrWhiteSpace(card.Name)
			? card.Name
			: _shopContent.FormatText("shop.market.unknown_card", ("code", cardCode));

	private string FormatRarityBadge(CardShopRarity rarity) =>
		_shopContent.UiText($"shop.market.rarity_{rarity.ToString().ToLowerInvariant()}", rarity.ToString());

	private Dictionary<string, object?> SerializeCardMeta(int cardCode, CardShopRarity rarity, int marketPrice)
	{
		_cardById.TryGetValue(cardCode, out NamedCard? card);
		string? artPath = card is not null ? _artPathResolver(card.Id, card.Alias) : _artPathResolver(cardCode, 0);
		bool isHot = SurgePercent(card) > 0;
		return new Dictionary<string, object?>
		{
			["code"] = cardCode,
			["name"] = ResolveCardName(cardCode),
			["rarity"] = rarity.ToString(),
			["rarity_label"] = FormatRarityBadge(rarity),
			["market_price"] = marketPrice,
			["is_hot_trend"] = isHot,
			["card_type"] = card?.Type ?? 0,
			["attribute"] = card?.Attribute ?? 0,
			["attack"] = card?.Attack ?? 0,
			["defense"] = card?.Defense ?? 0,
			["level"] = card?.Level ?? 0,
			["art_path"] = artPath ?? "",
		};
	}

	private Dictionary<string, object?> BuildActionResult(bool success, string message) => new()
	{
		["success"] = success,
		["message"] = message,
		["snapshot"] = BuildSnapshotInternal(),
	};

	private Dictionary<string, object?> BuildSnapshotInternal(CardQuotes? quotes = null)
	{
		quotes ??= new CardQuotes(this);
		ShopTierDefinition tier = GetCurrentTier();
		ShopTierDefinition? next = GetNextTier();
		int trend = TrendIndex;
		string trendTitle = _shopContent.UiText($"shop.market.trend_{trend}", "");
		string trendDetail = _shopContent.UiText($"shop.market.detail_{trend}", "");
		int step = PriceStep;
		int minimum = MinimumAsk;

		var shelfList = new List<object?>(tier.ShelfCapacity);
		for (int i = 0; i < tier.ShelfCapacity; i++)
		{
			PlayerCardShopShelfSlot? slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == i);
			if (slot is null)
			{
				shelfList.Add(new Dictionary<string, object?>
				{
					["slot_index"] = i,
					["occupied"] = false,
				});
			}
			else
			{
				int liveMarket = ShelfPrice(slot, quotes);
				Dictionary<string, object?> d = SerializeCardMeta(slot.CardCode, slot.Rarity, liveMarket);
				d["name"] = MerchandiseName(slot);
				d["product_id"] = slot.ProductId;
				d["slot_index"] = i;
				d["occupied"] = true;
				d["ask_price"] = slot.AskPrice;
				int down = (int)Math.Clamp((long)slot.AskPrice - step, minimum, PriceLimit);
				int up = (int)Math.Clamp((long)slot.AskPrice + step, minimum, PriceLimit);
				d["price_down"] = down;
				d["price_up"] = up;
				d["price_down_delta"] = down - slot.AskPrice;
				d["price_up_delta"] = up - slot.AskPrice;
				d["listed_market_price"] = slot.MarketPriceAtList;
				shelfList.Add(d);
			}
		}

		var invList = _state.Inventory
			.Where(static i => i.Quantity > 0)
			.OrderByDescending(i => (int)i.Rarity)
			.ThenByDescending(i => quotes.Get(i.CardCode, i.Rarity))
			.Select(i =>
			{
				int m = quotes.Get(i.CardCode, i.Rarity);
				Dictionary<string, object?> d = SerializeCardMeta(i.CardCode, i.Rarity, m);
				d["quantity"] = i.Quantity;
				d["listing_price"] = Math.Max(minimum, m);
				d["premium_price"] = Math.Max(minimum, RuleInt("shop_premium_ask", m, 1, PriceLimit, m));
				return (object?)d;
			})
			.ToList();

		var custList = _customers.Select(c =>
		{

			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == c.TargetSlotIndex);
			_cardById.TryGetValue(c.TargetCardCode, out NamedCard? tc);
			return (object?)new Dictionary<string, object?>
			{
				["customer_id"] = c.CustomerId,
				["name"] = c.DisplayName,
				["archetype_id"] = c.ArchetypeId,
				["archetype_label"] = c.ArchetypeLabel,
				["bot_deck_id"] = c.BotDeckId,
				["accent_hex"] = c.AccentHex,
				["hair_hex"] = c.HairHex,
				["cloak_hex"] = c.CloakHex,
				["slot_index"] = c.TargetSlotIndex,
				["card_code"] = c.TargetCardCode,
				["card_name"] = shelf is null ? "" : MerchandiseName(shelf),
				["card_type"] = tc?.Type ?? 0,
				["attribute"] = tc?.Attribute ?? 0,
				["level"] = tc?.Level ?? 0,
				["attack"] = tc?.Attack ?? 0,
				["defense"] = tc?.Defense ?? 0,
				["rarity"] = c.TargetRarity.ToString(),
				["rarity_label"] = FormatRarityBadge(c.TargetRarity),
				["ask_price"] = shelf?.AskPrice ?? c.OfferPrice,
				["market_price"] = shelf is null ? 0 : ShelfPrice(shelf, quotes),
				["offer_price"] = c.OfferPrice,
				["patience"] = c.Patience,
				["haggle_count"] = c.HaggleCount,
				["speech"] = c.SpeechLine,
			};
		}).ToList();

		int preferredBatch = RuleInt("shop_purchase_batch_size", 1, 1, PurchaseBatchLimit);
		var packList = _packs.Select(p =>
		{
			int effCost = ComputePackEffectiveCost(p);
			int stock = Math.Max(0, _state.PackBoxStock.GetValueOrDefault(p.Id, 0));
			int available = _playablePool.Length == 0 ? 0 : Math.Min(stock, Math.Max(0, _state.Coins) / effCost);
			int batch = Math.Min(available, preferredBatch);
			return (object?)new Dictionary<string, object?>
			{
				["id"] = p.Id,
				["name"] = p.Name,
				["subtitle"] = p.Subtitle,
				["cost"] = effCost,
				["base_cost"] = p.Cost,
				["cards_per_pack"] = p.CardsPerPack,
				["min_rarity"] = p.GuaranteedMinRarity.ToString(),
				["accent_hex"] = p.AccentHex,
				["box_stock"] = stock,
				["can_open"] = available > 0,
				["batch_count"] = batch,
				["batch_cost"] = batch * effCost,
				["restock_quota"] = _state.PackRestockQuota.GetValueOrDefault(p.Id, p.DefaultQuota),
			};
		}).ToList();

		var tierList = _tiers.Select(t => (object?)new Dictionary<string, object?>
		{
			["level"] = t.Level,
			["title"] = t.Title,
			["shelf_capacity"] = t.ShelfCapacity,
			["max_customers"] = t.MaxCustomers,
			["upgrade_cost"] = t.UpgradeCost,
			["required_rep"] = t.RequiredReputation,
			["price_tolerance"] = (int)MathF.Round(t.PriceToleranceBonus * 100f),
			["perk"] = t.PerkSummary,
			["is_current"] = t.Level == _state.ShopLevel,
			["is_unlocked"] = t.Level <= _state.ShopLevel,
		}).ToList();

		var facilityList = _facilities.Select(f =>
		{
			int lv = GetFacilityLevelInternal(f.Id);
			int nextCost = lv < f.MaxLevel ? f.BaseCost + lv * f.CostStep : 0;
			return (object?)new Dictionary<string, object?>
			{
				["id"] = f.Id,
				["name"] = f.Name,
				["category"] = f.Category,
				["subtitle"] = f.Subtitle,
				["icon"] = f.IconKey,
				["accent_hex"] = f.AccentHex,
				["level"] = lv,
				["max_level"] = f.MaxLevel,
				["next_cost"] = nextCost,
				["effect_per_level"] = f.EffectPerLevel,
				["effect_unit"] = f.EffectUnit,
				["current_bonus_label"] = lv > 0 ? _shopContent.FormatText("shop.facility.current", ("bonus", lv * f.EffectPerLevel), ("unit", f.EffectUnit)) : _shopContent.UiText("shop.facility.not_built"),
				["next_bonus_label"] = lv < f.MaxLevel ? _shopContent.FormatText("shop.facility.next", ("bonus", (lv + 1) * f.EffectPerLevel), ("unit", f.EffectUnit)) : _shopContent.UiText("shop.facility.completed"),
				["unlock_shop_level"] = f.UnlockShopLevel,
				["is_unlocked"] = _state.ShopLevel >= f.UnlockShopLevel,
			};
		}).ToList();

		var staffList = _state.AssignedStaff.Select(static s => (object?)new Dictionary<string, object?>
		{
			["npc_id"] = s.NpcId,
			["name"] = s.DisplayName,
			["accent_hex"] = s.AccentHex,
			["favorability"] = s.Favorability,
		}).ToList();

		int maxStaff = ComputeMaxStaffCapacity(_state.ShopLevel);
		string staffBonusLabel = _state.AssignedStaff.Count > 0
			? _shopContent.FormatText("shop.staff.active", ("count", _state.AssignedStaff.Count), ("max", maxStaff))
			: _shopContent.FormatText("shop.staff.idle", ("max", maxStaff));

		int keep = RecycleKeep;
		var maxRarity = RecycleMaxRarity;
		int recyclableSurplusCount = _state.Inventory
			.Where(i => i.Rarity <= maxRarity && i.Quantity > keep)
			.Sum(i => i.Quantity - keep);

		return new Dictionary<string, object?>
		{
			["shop_name"] = _state.ShopName,
			["is_open"] = _isOpen,
			["coins"] = _state.Coins,
			["reputation"] = _state.Reputation,
			["shop_level"] = _state.ShopLevel,
			["max_shop_level"] = _tiers[^1].Level,
			["tier_title"] = tier.Title,
			["tier_perk"] = tier.PerkSummary,
			["shelf_capacity"] = tier.ShelfCapacity,
			["max_customers"] = tier.MaxCustomers,
			["total_sales"] = _state.TotalSalesCount,
			["total_revenue"] = _state.TotalRevenue,
			["today_revenue"] = _state.TodayRevenue,
			["packs_opened"] = _state.PacksOpened,
			["receipt_id"] = _state.LastPackReceipt?.Id ?? "",
			["purchase_batch_limit"] = PurchaseBatchLimit,
			["shop_duels_won"] = _state.ShopDuelsWon,
			["restock_cycles"] = _state.RestockCyclesCompleted,
			["market_day"] = _state.MarketDaySeed,
			["market_trend_title"] = trendTitle,
			["market_trend_detail"] = trendDetail,
			["recyclable_surplus_count"] = recyclableSurplusCount,
			["assigned_staff"] = staffList,
			["assigned_staff_count"] = _state.AssignedStaff.Count,
			["max_staff"] = maxStaff,
			["staff_bonus_label"] = staffBonusLabel,
			["delegated"] = _state.Delegated,
			["staff_sales"] = _state.StaffSales,
			["playable_card_pool_count"] = _playablePool.Length,
			["has_next_tier"] = next is not null,
			["next_tier_title"] = next?.Title ?? _shopContent.UiText("shop.facility.highest"),
			["next_tier_cost"] = next?.UpgradeCost ?? 0,
			["next_tier_rep"] = next?.RequiredReputation ?? 0,
			["next_tier_perk"] = next?.PerkSummary ?? _shopContent.UiText("shop.facility.all"),
			["shelves"] = shelfList,
			["inventory"] = invList,
			["customers"] = custList,
			["packs"] = packList,
			["tiers"] = tierList,
			["facilities"] = facilityList,
			["logs"] = _recentLog.Cast<object?>().ToList(),
		};
	}
}
