using EgoPro.Backend.Content;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Tests;

public sealed class StarterDeckQualityTests
{
	[Theory]
	[InlineData("builtin:astral_mecha")]
	[InlineData("builtin:lyra_magica")]
	[InlineData("builtin:chrono_dragon")]
	[InlineData("builtin:ego_resonance")]
	[InlineData("builtin:starlight_aria")]
	[InlineData("builtin:vanguard_leon")]
	public void StarterDeck_ResolvesAllCardsAndOffersPlayableOpeners(string id)
	{
		var content = EraGameContentRegistry.GetOrLoadDefault();
		var deck = Assert.Single(content.StarterDecks, d => d.Id == id);
		var definitions = content.Cards.ToDictionary(c => c.Id);
		Assert.Equal(40, deck.MainCardCodes.Count);
		int[] allCodes = [..deck.MainCardCodes, ..deck.ExtraCardCodes, ..deck.SideCardCodes];
		foreach (int code in allCodes)
		{
			Assert.True(definitions.TryGetValue(code, out var card), $"{id} 使用了未定义的卡片 {code}");
			Assert.False(string.IsNullOrWhiteSpace(card.Name), $"{id} 使用了未命名的卡片 {code}");
		}

		foreach (var group in allCodes.GroupBy(code => definitions[code].Name.Trim(), StringComparer.OrdinalIgnoreCase))
			Assert.True(group.Count() <= 3, $"{id} 的「{group.Key}」合计 {group.Count()} 张，超过同名上限");

		// 开局质量检查只约束这六套示例预组，玩家和 Mod 构筑仍由各自的规则校验。
		var starters = deck.MainCardCodes.Select(code => definitions[code]).Where(IsLowLevelStarter).ToArray();
		Assert.True(starters.Length >= 15, $"{id} 只有 {starters.Length} 张可通常召唤的低星怪兽");
		int minimumOpening = id is "builtin:ego_resonance" or "builtin:starlight_aria" or "builtin:vanguard_leon" ? 2 : 1;
		Assert.True(deck.MainCardCodes.Take(5).Count(code => IsLowLevelStarter(definitions[code])) >= minimumOpening,
			$"{id} 不洗牌试手的前五张应有至少 {minimumOpening} 张可通常召唤的低星怪兽");
		var playable = id switch
		{
			"builtin:astral_mecha" => OriginalEgoArchetypePack.CreateAstralMechaDeck(content),
			"builtin:lyra_magica" => OriginalEgoArchetypePack.CreateLyraMagicaDeck(content),
			"builtin:chrono_dragon" => OriginalEgoArchetypePack.CreateChronoDragonDeck(content),
			"builtin:ego_resonance" => OriginalEgoArchetypePack.CreateEgoResonanceDeck(content),
			"builtin:starlight_aria" => OriginalStarlightPack.CreateAriaStarterDeck(content),
			_ => OriginalStarlightPack.CreateLeonVanguardDeck(content)
		};
		Assert.Equal(deck.MainCardCodes, playable.Main);
	}

	private static bool IsLowLevelStarter(EraCardDef card)
	{
		const CardType special = CardType.SpSummon | CardType.Token | CardType.Fusion | CardType.Ritual
		                       | CardType.Synchro | CardType.Xyz | CardType.Link;
		return ((CardType)card.Type & (CardType.Monster | special)) == CardType.Monster
		       && (card.Level & 0xFF) is >= 1 and <= 4;
	}
}
