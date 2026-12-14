using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private static CardShopRarity ParseScriptCardRarity(string? rarity) => (rarity ?? "").Trim().ToUpperInvariant() switch
	{
		"SER" => CardShopRarity.SER,
		"UR" => CardShopRarity.UR,
		"SR" => CardShopRarity.SR,
		"R" => CardShopRarity.R,
		_ => CardShopRarity.N,
	};

	bool IEraWorldScriptHost.GrantCardToPlayer(int cardCode, string rarity)
	{
		if (cardCode <= 0) return false;
		CardShopRarity r = string.IsNullOrWhiteSpace(rarity) ? CardShopRarity.SR : ParseScriptCardRarity(rarity);
		_cardShop.GrantStorytellerReward(0, 0, cardCode, r, _worldContent.UiText("world.story.reward"));
		return true;
	}

	string IEraWorldScriptHost.GetCardName(int cardCode) =>
		_cardNameResolver?.Invoke(cardCode)
		?? OriginalEgoArchetypePack.Entries.FirstOrDefault(e => e.Id == cardCode)?.Name
		?? $"Card #{cardCode}";

	string IEraWorldScriptHost.GetMonsterGenderKey(int cardCode) =>
		(_monsterGenderRegistry?.GetMonsterGender(cardCode) ?? EraGender.Genderless).ToKey();

	bool IEraWorldScriptHost.SetMonsterGenderKey(int cardCode, string genderKey)
	{
		if (_monsterGenderRegistry is null || cardCode <= 0) return false;
		EraGender g = EraGenderRules.Parse(genderKey, EraGender.Genderless);
		_monsterGenderRegistry.SetMonsterGenderOverride(cardCode, g);
		return true;
	}
}
