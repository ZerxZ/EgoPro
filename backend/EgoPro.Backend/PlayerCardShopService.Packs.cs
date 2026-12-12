using EgoPro.Backend.Content;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	private CardShopRarity ReadRarity(string rule, CardShopRarity fallback, params object?[] args) =>
		_rulesEngine.TryInvokeString(rule, out string value, args) &&
			Enum.TryParse<CardShopRarity>(value, true, out var rarity) && Enum.IsDefined(rarity) ? rarity : fallback;

	private CardShopRarity RollPackRarity(BoosterPackDefinition pack, bool guaranteed)
	{
		var rarity = ReadRarity("roll_pack_rarity", CardShopRarity.N, pack.Id, pack.GuaranteedMinRarity.ToString(), guaranteed, _rng.Next(100));
		return guaranteed && rarity < pack.GuaranteedMinRarity ? pack.GuaranteedMinRarity : rarity;
	}

	private NamedCard PickRandomCardForRarity(CardShopRarity rarity)
	{
		int attempts = RuleInt("shop_pool_attempts", 0, 0, 64, rarity.ToString(), _playablePool.Length);
		for (int i = 0; i < attempts; i++)
		{
			var card = _playablePool[_rng.Next(_playablePool.Length)];
			if (RuleInt("shop_preferred_card", 0, 0, 1, card.IsExtraCard(), card.Attack, card.Level) == 1)
				return card;
		}
		return _playablePool[_rng.Next(_playablePool.Length)];
	}

	private NamedCard PickPackCard(BoosterPackDefinition pack, CardShopRarity rarity)
	{
		int id = RuleInt("shop_pool_card", 0, 0, int.MaxValue, pack.PoolTag, rarity.ToString(), _rng.Next());
		if (id > 0)
		{
			if (_cardById.TryGetValue(id, out var loaded)) return loaded;
			var card = _shopContent.Cards.FirstOrDefault(c => c.Id == id)?.ToDiyCardEntry().ToNamedCard();
			if (card is not null && !card.HasType(CardType.Token)) return card;
		}
		return PickRandomCardForRarity(rarity);
	}
}
