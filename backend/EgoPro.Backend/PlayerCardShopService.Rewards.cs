using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	public IReadOnlyDictionary<string, object?> ClaimDuelReward(string? customerId = null)
	{
		lock (_sync)
		{
			int tableLv = GetFacilityLevelInternal("vip_duel_table");
			int baseBounty = RuleInt("calc_shop_duel_bounty", 0, 0, 1_000_000, _state.ShopLevel, tableLv);
			int repGain = RuleInt("shop_duel_reputation", 0, 0, 1_000_000, tableLv, false);
			int saleCoins = 0;
			string extraDesc = "";

			if (!string.IsNullOrWhiteSpace(customerId))
			{
				PlayerCardShopCustomer? cust = _customers.FirstOrDefault(c => string.Equals(c.CustomerId, customerId, StringComparison.Ordinal));
				if (cust is not null)
				{
					PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == cust.TargetSlotIndex && s.CardCode == cust.TargetCardCode);
					if (shelf is not null)
					{
						saleCoins = RuleInt("shop_duel_sale", cust.OfferPrice, 1, 1_000_000, cust.OfferPrice);
						RegisterSale(shelf);
						_state.Shelves.Remove(shelf);
						RemoveCustomersTargetingSlot(shelf.SlotIndex);
						_state.TotalSalesCount++;
						_state.TotalRevenue += saleCoins;
						_state.TodayRevenue += saleCoins;
						extraDesc = _shopContent.FormatText("shop.customer.duel_purchase", ("name", cust.DisplayName), ("amount", saleCoins), ("product", MerchandiseName(shelf)));
					}
					_customers.Remove(cust);
					repGain = RuleInt("shop_duel_reputation", repGain, 0, 1_000_000, tableLv, true);
				}
			}

			int totalEarned = baseBounty + saleCoins;
			_state.Coins += totalEarned;
			_state.Reputation += repGain;
			_state.ShopDuelsWon++;
			SaveStateSafe();

			string msg = _shopContent.FormatText("shop.customer.reward", ("coins", baseBounty), ("reputation", repGain), ("sale", extraDesc));
			AppendLog(msg);
			var res = BuildActionResult(true, msg);
			res["total_coins_gained"] = totalEarned;
			res["rep_gain"] = repGain;
			return res;
		}
	}

	public IReadOnlyDictionary<string, object?> GrantStorytellerReward(
		int bonusCoins,
		int bonusReputation,
		int bonusCardCode = 0,
		CardShopRarity rarity = CardShopRarity.SR,
		string reason = "")
	{
		lock (_sync)
		{
			int safeCoins = Math.Max(0, bonusCoins);
			int safeRep = Math.Max(0, bonusReputation);
			_state.Coins += safeCoins;
			_state.Reputation += safeRep;

			string cardBonusText = "";
			Dictionary<string, object?>? cardMeta = null;
			if (bonusCardCode > 0)
			{
				AddInventoryItemInternal(bonusCardCode, rarity, 1);
				int market = ComputeMarketPrice(bonusCardCode, rarity);
				cardMeta = SerializeCardMeta(bonusCardCode, rarity, market);
				cardBonusText = _shopContent.FormatText("shop.reward.card", ("rarity", FormatRarityBadge(rarity)), ("name", ResolveCardName(bonusCardCode)));
			}

			SaveStateSafe();
			string title = string.IsNullOrWhiteSpace(reason) ? _shopContent.UiText("shop.reward.event_title") : reason.Trim();
			string msg = _shopContent.FormatText("shop.reward.event", ("title", title), ("coins", safeCoins), ("reputation", safeRep), ("card", cardBonusText));
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["coins_gained"] = safeCoins;
			res["rep_gained"] = safeRep;
			res["reward_card"] = cardMeta;
			return res;
		}
	}

	/// <summary>
	/// Credits Solo Mode / Mission Wall progression rewards (DP coins, free booster pack openings into player collection,
	/// and explicit reward cards) directly into <see cref="PlayerCardShopService"/>.
	/// </summary>
	public IReadOnlyDictionary<string, object?> GrantProgressionReward(
		int bonusCoins,
		string rewardPackId = "",
		int rewardPackCount = 0,
		int bonusCardCode = 0,
		CardShopRarity bonusCardRarity = CardShopRarity.UR,
		string reason = "")
	{
		lock (_sync)
		{
			int safeCoins = Math.Max(0, bonusCoins);
			_state.Coins += safeCoins;

			var parts = new List<string>();
			if (safeCoins > 0)
				parts.Add(_shopContent.FormatText("shop.reward.coins", ("coins", safeCoins)));

			var pulledCards = new List<object?>();
			int actualPacksGranted = 0;
			if (!string.IsNullOrWhiteSpace(rewardPackId) && rewardPackCount > 0)
			{
				int safePacks = Math.Clamp(rewardPackCount, 1, RuleInt("shop_reward_batch_limit", 1, 1, 100));
				BoosterPackDefinition? pack = _packs.FirstOrDefault(p =>
					string.Equals(p.Id, rewardPackId.Trim(), StringComparison.OrdinalIgnoreCase))
					?? _packs.FirstOrDefault();

				if (pack is not null)
				{
					actualPacksGranted = safePacks;
					EnsureDefaultBoxStockInternal(resetStockToQuota: false);
					if (_playablePool.Length > 0)
					{
						_state.PacksOpened += safePacks;
						for (int p = 0; p < safePacks; p++)
						{
							for (int i = 0; i < pack.CardsPerPack; i++)
							{
								bool isGuaranteedSlot = i == pack.CardsPerPack - 1;
								CardShopRarity rarity = RollPackRarity(pack, isGuaranteedSlot);
								NamedCard card = PickPackCard(pack, rarity);
								AddInventoryItemInternal(card.Id, rarity, 1);
								int market = ComputeMarketPrice(card.Id, rarity);
								pulledCards.Add(SerializeCardMeta(card.Id, rarity, market));
								CardPulledResonanceResolver?.Invoke(card.Id, rarity);
							}
						}
						parts.Add(_shopContent.FormatText("shop.reward.packs", ("name", pack.Name), ("count", safePacks), ("cards", pulledCards.Count)));
					}
					else
					{
						_state.PackBoxStock[pack.Id] = _state.PackBoxStock.GetValueOrDefault(pack.Id, 0) + safePacks;
						parts.Add(_shopContent.FormatText("shop.reward.pack", ("name", pack.Name), ("count", safePacks)));
					}
				}
			}

			if (bonusCardCode > 0)
			{
				AddInventoryItemInternal(bonusCardCode, bonusCardRarity, 1);
				parts.Add(_shopContent.FormatText("shop.reward.single", ("rarity", FormatRarityBadge(bonusCardRarity)), ("name", ResolveCardName(bonusCardCode))));
				CardPulledResonanceResolver?.Invoke(bonusCardCode, bonusCardRarity);
			}

			SaveStateSafe();
			string title = string.IsNullOrWhiteSpace(reason) ? _shopContent.UiText("shop.reward.task_title") : reason.Trim();
			string rewardSummary = parts.Count > 0 ? string.Join("、", parts) : _shopContent.UiText("shop.reward.progress");
			string msg = _shopContent.FormatText("shop.reward.task", ("title", title), ("details", rewardSummary));
			AppendLog(msg);

			var res = BuildActionResult(true, msg);
			res["coins_gained"] = safeCoins;
			res["packs_granted"] = actualPacksGranted;
			res["pulled_cards"] = pulledCards;
			res["reward_card_code"] = bonusCardCode;
			return res;
		}
	}
}
