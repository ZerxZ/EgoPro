using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	public IReadOnlyDictionary<string, object?> ServeCustomer(string customerId, string action)
	{
		lock (_sync)
		{
			PlayerCardShopCustomer? cust = _customers.FirstOrDefault(c => string.Equals(c.CustomerId, customerId, StringComparison.Ordinal));
			if (cust is null)
				return BuildActionResult(false, _shopContent.UiText("shop.customer.gone"));

			string act = (action ?? "").Trim().ToLowerInvariant();
			PlayerCardShopShelfSlot? shelf = _state.Shelves.FirstOrDefault(s => s.SlotIndex == cust.TargetSlotIndex && s.CardCode == cust.TargetCardCode);

			switch (act)
			{
				case "accept":
				{
					if (shelf is null)
					{
						_customers.Remove(cust);
						return BuildActionResult(false, _shopContent.UiText("shop.customer.unavailable"));
					}

					int earned = Math.Clamp(cust.OfferPrice, 1, PriceLimit);
					int repGain = RuleInt("calc_sale_rep_gain", 0, 0, 1_000_000, cust.TargetRarity.ToString());
					_state.Coins += earned;
					_state.Reputation += repGain;
					_state.TotalSalesCount++;
					_state.TotalRevenue += earned;
					_state.TodayRevenue += earned;
					RegisterSale(shelf);
					_state.Shelves.Remove(shelf);
					_customers.Remove(cust);
					RemoveCustomersTargetingSlot(shelf.SlotIndex);
					SaveStateSafe();

					string msg = _shopContent.FormatText("shop.customer.purchase", ("name", cust.DisplayName), ("kind", ShelfBadge(shelf)), ("product", MerchandiseName(shelf)), ("coins", earned), ("reputation", repGain));
					AppendLog(msg);
					var res = BuildActionResult(true, msg);
					res["sold_coins"] = earned;
					res["rep_gain"] = repGain;
					return res;
				}

				case "haggle":
				{
					if (shelf is null)
					{
						_customers.Remove(cust);
						return BuildActionResult(false, _shopContent.UiText("shop.customer.sold"));
					}

					cust.HaggleCount++;
					int desiredRaise = RuleInt("calc_haggle_raise_price", cust.OfferPrice, 1, PriceLimit, cust.OfferPrice);
					int limit = RuleInt("shop_haggle_limit", 0, 0, 100);
					bool accepted = desiredRaise > cust.OfferPrice && desiredRaise <= cust.MaxWillingPrice && cust.HaggleCount <= limit;
					float remaining = RuleSeconds("shop_patience_after_offer", cust.RemainingSeconds,
						accepted, (double)cust.RemainingSeconds, (double)cust.Patience);
					if (accepted)
					{
						cust.OfferPrice = desiredRaise;
						cust.RemainingSeconds = remaining;
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = _shopContent.FormatText("shop.customer.accept_line", ("price", cust.OfferPrice));
						string msg = _shopContent.FormatText("shop.customer.accept", ("name", cust.DisplayName), ("price", cust.OfferPrice));
						AppendLog(msg);
						return BuildActionResult(true, msg);
					}
					else
					{
						if (cust.HaggleCount >= limit || remaining <= 0f)
						{
							_customers.Remove(cust);
							string msg = _shopContent.FormatText("shop.customer.leave", ("name", cust.DisplayName));
							AppendLog(msg);
							return BuildActionResult(false, msg);
						}

						cust.RemainingSeconds = remaining;
						cust.Patience = Math.Clamp(cust.RemainingSeconds / cust.MaxPatienceSeconds, 0f, 1f);
						cust.SpeechLine = _shopContent.FormatText("shop.customer.refuse_line", ("price", cust.OfferPrice));
						string warn = _shopContent.FormatText("shop.customer.refuse", ("name", cust.DisplayName), ("price", cust.OfferPrice));
						AppendLog(warn);
						return BuildActionResult(false, warn);
					}
				}

				case "duel":
				{
					string msg = _shopContent.FormatText("shop.customer.challenge", ("name", cust.DisplayName));
					AppendLog(msg);
					var res = BuildActionResult(true, msg);
					res["launch_duel"] = true;
					res["customer_id"] = cust.CustomerId;
					res["customer_name"] = cust.DisplayName;
					res["bot_deck_id"] = cust.BotDeckId;
					return res;
				}

				case "refuse":
				default:
				{
					_customers.Remove(cust);
					string msg = _shopContent.FormatText("shop.customer.dismiss", ("name", cust.DisplayName));
					AppendLog(msg);
					return BuildActionResult(true, msg);
				}
			}
		}
	}
}
