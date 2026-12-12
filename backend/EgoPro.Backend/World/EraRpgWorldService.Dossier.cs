using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private string FormatFavorRank(int fav) => fav switch
	{
		>= 600 => _worldContent.UiText("world.rank.s"),
		>= 400 => _worldContent.UiText("world.rank.a"),
		>= 240 => _worldContent.UiText("world.rank.b"),
		>= 120 => _worldContent.UiText("world.rank.c"),
		>= 40 => _worldContent.UiText("world.rank.d"),
		_ => _worldContent.UiText("world.rank.e"),
	};

	private string FormatGenderLabel(EraGender g) => g switch
	{
		EraGender.Male => _worldContent.UiText("world.gender.male"),
		EraGender.Female => _worldContent.UiText("world.gender.female"),
		EraGender.Futanari => _worldContent.UiText("world.gender.futanari"),
		_ => _worldContent.UiText("world.gender.genderless"),
	};

	private IReadOnlyList<string> BuildPlayerKeyItemsLocked(int unlockedSpirits, IReadOnlyDictionary<string, object?> shopSnap)
	{
		var items = new List<string>(6)
		{
			_worldContent.UiText("world.item.board"),
			_worldContent.UiText("world.item.terminal"),
			_worldContent.UiText("world.item.license"),
		};
		if (unlockedSpirits > 0)
			items.Add(_worldContent.FormatText("world.item.crystal", ("unlockedSpirits", unlockedSpirits)));
		if (shopSnap.TryGetValue("shop_level", out object? lvlObj) && Convert.ToInt32(lvlObj) >= 2)
			items.Add(_worldContent.UiText("world.item.badge"));
		items.Add(_worldContent.UiText("world.item.ticket"));
		return items;
	}

	private IReadOnlyList<string> BuildPlayerOutfitTagsLocked(string roomId, int day)
	{
		if (roomId.Contains("bedroom", StringComparison.OrdinalIgnoreCase))
			return [_worldContent.UiText("world.outfit.home"), _worldContent.UiText("world.outfit.slippers"), _worldContent.UiText("world.outfit.wrist")];
		return day % 2 == 0
			? [_worldContent.UiText("world.outfit.jacket"), _worldContent.UiText("world.outfit.gloves"), _worldContent.UiText("world.outfit.pouch"), _worldContent.UiText("world.outfit.goggles")]
			: [_worldContent.UiText("world.outfit.casual"), _worldContent.UiText("world.outfit.shirt"), _worldContent.UiText("world.outfit.pants"), _worldContent.UiText("world.outfit.holder")];
	}

	private string ResolveDefaultSpeechStyleLabel(string archetype) => (archetype ?? "").Trim().ToLowerInvariant() switch
	{
		"energetic" => _worldContent.UiText("world.voice.energetic"),
		"calm" or "mentor" => _worldContent.UiText("world.voice.scholar"),
		"cool" or "rival" => _worldContent.UiText("world.voice.cool"),
		"shy" or "gentle" => _worldContent.UiText("world.voice.elegant"),
		"playful" or "teasing" => _worldContent.UiText("world.voice.playful"),
		"noble" or "proud" => _worldContent.UiText("world.voice.sovereign"),
		_ => _worldContent.UiText("world.voice.natural"),
	};

	private static double ComputeDeterministicHeightCm(string id, EraGender gender, bool isSpirit)
	{
		int h = 0;
		foreach (char ch in id ?? "")
			h = unchecked(h * 31 + ch);
		int span = Math.Abs(h) % 18;
		double baseH = gender switch
		{
			EraGender.Male => 170.0,
			EraGender.Female => 155.0,
			EraGender.Futanari => 162.0,
			_ => isSpirit ? 156.0 : 164.0,
		};
		return Math.Round(baseH + span + (Math.Abs(h / 19) % 10) * 0.1, 1);
	}

	private static int ComputeStoryStageCompleted(RpgNpcState n)
	{
		int stages = 0;
		if (n.Favorability >= 40 || n.TalkStage >= 1) stages++;
		if (n.Favorability >= 160 || n.DuelsFought >= 1) stages++;
		if (n.Favorability >= 320 || n.IsFollowingPlayer) stages++;
		if (n.Favorability >= 520) stages++;
		return stages;
	}

	private IReadOnlyList<string> BuildOutfitTags(RpgNpcState n, string outfitLabel)
	{
		if (n.AssignedToShop)
			return [outfitLabel, _worldContent.UiText("world.outfit.apron"), _worldContent.UiText("world.outfit.staff_badge"), _worldContent.UiText("world.outfit.travel_case")];
		if (n.IsCardSpirit)
			return [outfitLabel, _worldContent.UiText("world.outfit.shawl"), _worldContent.UiText("world.outfit.ribbon"), _worldContent.UiText("world.outfit.wristband")];
		return [outfitLabel, _worldContent.UiText("world.outfit.cape"), _worldContent.UiText("world.outfit.battle_case"), _worldContent.UiText("world.outfit.boots")];
	}

	private IReadOnlyList<NpcTraitGroupSnapshot> BuildTraitGroups(
		RpgNpcState n,
		IReadOnlyList<string> rawTalents,
		string speechStyle,
		string cityName)
	{
		var identityTags = new List<string>(4)
		{
			n.IsCardSpirit ? _worldContent.UiText("world.trait.spirit") : _worldContent.UiText("world.trait.duelist"),
			FormatGenderLabel(n.Gender),
			cityName,
		};
		if (n.LinkedCardCode > 0)
			identityTags.Add(_worldContent.FormatText("world.trait.ace", ("linkedCardCode", n.LinkedCardCode)));

		var mindTags = new List<string>(5) { speechStyle };
		if (n.Mood >= 75) mindTags.Add(_worldContent.UiText("world.trait.cheerful"));
		else if (n.Mood >= 50) mindTags.Add(_worldContent.UiText("world.trait.calm"));
		else mindTags.Add(_worldContent.UiText("world.trait.thoughtful"));
		if (n.DuelDrive >= 60) mindTags.Add(_worldContent.UiText("world.trait.enthusiast"));
		if (n.ShopCuriosity >= 50) mindTags.Add(_worldContent.UiText("world.trait.curious"));

		var bondTags = new List<string>(4) { FormatFavorRank(n.Favorability) };
		if (n.IsFollowingPlayer) bondTags.Add(_worldContent.UiText("world.trait.partner"));
		if (n.AssignedToShop) bondTags.Add(_worldContent.UiText("world.trait.staff"));
		if (n.FavoriteSlot > 0) bondTags.Add(_worldContent.FormatText("world.trait.favorite", ("favoriteSlot", n.FavoriteSlot)));
		else if (n.IsFavorite) bondTags.Add(_worldContent.UiText("world.trait.star"));

		var skillTags = new List<string>(rawTalents.Take(6));
		if (n.DuelsFought >= 3) skillTags.Add(_worldContent.UiText("world.trait.veteran"));

		return
		[
			new(_worldContent.UiText("world.trait.identity"), "#38E1FF", identityTags),
			new(_worldContent.UiText("world.trait.personality"), "#C084FC", mindTags),
			new(_worldContent.UiText("world.trait.bonds"), "#F472B6", bondTags),
			new(_worldContent.UiText("world.trait.specialty"), "#FBBF24", skillTags),
		];
	}

	private static NpcAbilityRatingSnapshot MakeAbility(string key, string label, int level)
	{
		int lv = Math.Clamp(level, 0, 9);
		var grade = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
		return new NpcAbilityRatingSnapshot(key, label, lv, grade.Rank, grade.ColorHex);
	}

	private IReadOnlyList<NpcAbilityRatingSnapshot> BuildAbilityMatrix(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 80, 0, 7);
		int duelTier = Math.Clamp(1 + n.DuelsFought + (int)(n.DuelDrive / 25f), 0, 9);
		int shopTier = Math.Clamp((n.AssignedToShop ? 3 : 1) + (int)(n.ShopCuriosity / 28f), 0, 9);
		int moodBonus = n.Mood >= 80 ? 1 : 0;
		int spiritBonus = n.IsCardSpirit ? 2 : 0;

		return
		[
			MakeAbility("duel_skill", _worldContent.UiText("world.ability.duel"), duelTier),
			MakeAbility("chain_read", _worldContent.UiText("world.ability.chain_read"), Math.Min(9, duelTier + (n.DuelsFought > 0 ? 1 : 0))),
			MakeAbility("deck_craft", _worldContent.UiText("world.ability.deck_craft"), Math.Min(9, 2 + favTier / 2 + (n.IsCardSpirit ? 1 : 0))),
			MakeAbility("intimacy", _worldContent.UiText("world.ability.intimacy"), Math.Min(9, favTier + moodBonus)),
			MakeAbility("synergy", _worldContent.UiText("world.ability.synergy"), Math.Min(9, favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("speech", _worldContent.UiText("world.ability.speech"), Math.Min(9, 1 + (n.TalkStage / 2) + favTier / 2)),
			MakeAbility("knowledge", _worldContent.UiText("world.ability.knowledge"), Math.Min(9, 2 + spiritBonus + favTier / 3)),
			MakeAbility("shop_ops", _worldContent.UiText("world.ability.shop_ops"), shopTier),
			MakeAbility("explore", _worldContent.UiText("world.ability.explore"), Math.Min(9, 1 + (int)(n.Rest / 25f) + favTier / 3)),
			MakeAbility("endurance", _worldContent.UiText("world.ability.endurance"), Math.Min(9, 2 + (int)(n.Rest / 22f))),
			MakeAbility("hospitality", _worldContent.UiText("world.ability.hospitality"), Math.Min(9, 1 + shopTier / 2 + moodBonus)),
			MakeAbility("resonance", _worldContent.UiText("world.ability.resonance"), Math.Min(9, spiritBonus + favTier + (n.IsFavorite ? 1 : 0))),
		];
	}

	private IReadOnlyList<NpcAbilityRatingSnapshot> BuildSpecialties(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 100, 0, 6);
		return
		[
			MakeAbility("sp_deck", _worldContent.UiText("world.specialty.deck"), Math.Min(9, 2 + n.DuelsFought / 2 + favTier / 2)),
			MakeAbility("sp_tag", _worldContent.UiText("world.specialty.tag"), Math.Min(9, 1 + favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("sp_shop", _worldContent.UiText("world.specialty.shop"), Math.Min(9, (n.AssignedToShop ? 4 : 1) + favTier / 2)),
			MakeAbility("sp_intel", _worldContent.UiText("world.specialty.intel"), Math.Min(9, 1 + n.TalkStage / 2 + favTier / 2)),
			MakeAbility("sp_scout", _worldContent.UiText("world.specialty.scout"), Math.Min(9, 2 + (int)(n.Rest / 30f))),
			MakeAbility("sp_bond", _worldContent.UiText("world.specialty.bond"), Math.Min(9, (n.IsCardSpirit ? 3 : 1) + favTier)),
		];
	}

	private IReadOnlyList<NpcSecretNoteSnapshot> BuildSecretNotes(RpgNpcState n, string deckName, string cityName)
	{
		return
		[
			new(
				Title: _worldContent.UiText("world.profile.basic_title"),
				RequiredFavor: 80,
				Unlocked: n.Favorability >= 80,
				Text: _worldContent.FormatText("world.profile.basic_text", ("deckName", deckName), ("cityName", cityName))),
			new(
				Title: _worldContent.UiText("world.profile.close_title"),
				RequiredFavor: 240,
				Unlocked: n.Favorability >= 240,
				Text: _worldContent.UiText("world.profile.close_text")),
			new(
				Title: _worldContent.UiText("world.profile.bond_title"),
				RequiredFavor: 480,
				Unlocked: n.Favorability >= 480,
				Text: _worldContent.UiText("world.profile.bond_text")),
		];
	}

	private string FormatDeckDisplayName(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return _worldContent.UiText("world.profile.free_deck");
		var configured = _worldContent.StarterDecks.FirstOrDefault(d => d.Id.Equals(deckId.Trim(), StringComparison.OrdinalIgnoreCase));
		if (configured is not null) return _worldContent.UiText($"deck.{configured.Id}.title", configured.Title);
		return deckId.Trim() switch
		{
			var raw when raw.StartsWith("story:", StringComparison.OrdinalIgnoreCase) => raw["story:".Length..].Trim(),
			var raw when raw.StartsWith("local:", StringComparison.OrdinalIgnoreCase) => raw["local:".Length..].Trim(),
			var raw when raw.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase) => raw["builtin:".Length..].Trim(),
			var raw when raw.StartsWith("external:", StringComparison.OrdinalIgnoreCase) => raw["external:".Length..].Trim(),
			var raw => raw,
		};
	}
}
