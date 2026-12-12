using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	// 同一请求中，货架、库存和卡组里的重复卡片共享报价。下一次请求重新读取脚本。
	private sealed class CardQuotes(PlayerCardShopService shop)
	{
		private readonly Dictionary<(int, CardShopRarity), int> _prices = [];

		public int Get(int code, CardShopRarity rarity)
		{
			if (!_prices.TryGetValue((code, rarity), out int price))
				_prices[(code, rarity)] = price = shop.ComputeMarketPrice(code, rarity);
			return price;
		}
	}

	private int TrendIndex => RuleInt("shop_trend", 0, 0, 65535, _state.MarketDaySeed);

	private static string CardFamily(NamedCard? card)
	{
		if (card is null) return "";
		if (card.IsExtraCard()) return "extra";
		if (card.HasType(CardType.Spell)) return "spell";
		if (card.HasType(CardType.Trap)) return "trap";
		return card.HasType(CardType.Monster) ? "monster" : "";
	}

	private int SurgePercent(NamedCard? card) => card is null ? 0 :
		RuleInt("shop_surge_percent", 0, 0, 10000, TrendIndex, CardFamily(card),
			(card.Attribute & (int)CardAttribute.Light) != 0, (card.Attribute & (int)CardAttribute.Dark) != 0, card.Attack);

	/// <summary>同日同一张卡使用固定扰动值。反复查询报价不消耗交易或抽卡随机数。</summary>
	public int ComputeMarketPrice(int cardCode, CardShopRarity rarity)
	{
		lock (_sync)
		{
			_cardById.TryGetValue(cardCode, out var card);
			uint h = unchecked((uint)(cardCode * 73856093) ^ (uint)(_state.MarketDaySeed * 19349663) ^ (uint)((int)rarity * 83492791));
			h ^= h >> 16;
			h *= 0x85ebca6bU;
			return RuleInt("shop_card_price", MinimumAsk, 1, PriceLimit, rarity.ToString(), CardFamily(card),
				card?.Attack ?? 0, card?.Level ?? 0, (long)h, Heat($"card:{cardCode}"), SurgePercent(card));
		}
	}

	private int Price(string kind, int basis, int heat) =>
		RuleInt("calc_shop_quote", Math.Clamp(basis, 1, PriceLimit), 1, PriceLimit, kind, basis, heat);

	private int Heat(string key) =>
		_state.Popularity.TryGetValue(key, out int value) ? Math.Clamp(value, 0, HeatLimit) : 0;

	private void Boost(string key, int amount)
	{
		if (amount > 0) _state.Popularity[key] = Math.Min(HeatLimit, Heat(key) + amount);
	}

	private void RegisterSale(PlayerCardShopShelfSlot slot)
	{
		int linked = RuleInt("shop_sale_heat", 0, 0, HeatLimit, "linked");
		if (slot.ProductId.Length > 0) Boost(slot.ProductId, RuleInt("shop_sale_heat", 0, 0, HeatLimit, "sealed"));
		if (slot.ProductId.StartsWith("deck:", StringComparison.Ordinal))
		{
			var deck = _tradeDecks.FirstOrDefault(d => "deck:" + d.Id == slot.ProductId);
			if (deck is not null)
				foreach (int code in DeckContents(deck).Distinct()) Boost($"card:{code}", linked);
		}
		else if (slot.ProductId.Length == 0)
		{
			Boost($"card:{slot.CardCode}", RuleInt("shop_sale_heat", 0, 0, HeatLimit, "card"));
			foreach (var d in _tradeDecks.Where(d => d.MainCardCodes.Contains(slot.CardCode)))
				Boost("deck:" + d.Id, linked);
		}
		else if (_tradeDecks.Length > 0)
		{
			// 卡包流通带来新玩家，轮换一套入门构筑。
			Boost("deck:" + _tradeDecks[(_state.TotalSalesCount % _tradeDecks.Length)].Id, linked);
		}
	}

	private EraStarterDeckDef? LeadingDeck() => _tradeDecks.Where(d => Heat("deck:" + d.Id) > 0)
		.OrderByDescending(d => Heat("deck:" + d.Id)).FirstOrDefault();

	private string PopularOpponentDeck(string fallback) =>
		LeadingDeck() is { } d && _rng.Next(100) < RuleInt("shop_popular_deck_percent", 0, 0, 100, Heat("deck:" + d.Id))
			? d.Id : fallback;
}
