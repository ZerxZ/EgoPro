using EgoPro.Backend.Content;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	private sealed record CustomerArchetype(
		string Id,
		string Label,
		string[] Names,
		string AccentHex,
		string HairHex,
		string CloakHex,
		float BaseWillingMult,
		float MaxWillingMult,
		float PatienceSeconds,
		string BotDeckId,
		string[] BrowseLines);

	public static IReadOnlyList<BoosterPackDefinition> PackCatalog =>
		MapPacks(EraGameContentRegistry.GetOrLoadDefault());

	public static IReadOnlyList<ShopTierDefinition> TierCatalog =>
		MapTiers(EraGameContentRegistry.GetOrLoadDefault());

	private static List<BoosterPackDefinition> MapPacks(EraGameContentSnapshot data) =>
		data.ShopPacks.Select(p => new BoosterPackDefinition(
			Id: p.Id,
			Name: data.UiText($"shop.pack.{p.Id}.name", p.Name),
			Subtitle: data.UiText($"shop.pack.{p.Id}.subtitle", p.Subtitle),
			Cost: Math.Clamp(p.Cost, 1, PriceLimit),
			CardsPerPack: Math.Clamp(p.CardsPerPack, 1, 100),
			GuaranteedMinRarity: Enum.TryParse<CardShopRarity>(p.GuaranteedMinRarity, ignoreCase: true, out var r) ? r : CardShopRarity.R,
			AccentHex: p.AccentHex,
			DefaultQuota: Math.Clamp(p.DefaultQuota, 1, 1000),
			PoolTag: p.PoolTag)).ToList();

	private static List<ShopTierDefinition> MapTiers(EraGameContentSnapshot data) =>
		data.ShopTiers.Where(static t => t.Level > 0).OrderBy(static t => t.Level)
			.Select(t => new ShopTierDefinition(
				Level: t.Level,
				Title: data.UiText($"shop.tier.{t.Level}.title", t.Title),
				ShelfCapacity: Math.Clamp(t.ShelfCapacity, 1, 256),
				MaxCustomers: Math.Clamp(t.MaxCustomers, 1, 256),
				UpgradeCost: Math.Max(0, t.UpgradeCost),
				RequiredReputation: Math.Max(0, t.RequiredReputation),
				PriceToleranceBonus: Math.Max(0f, t.PriceToleranceBonus),
				PerkSummary: data.UiText($"shop.tier.{t.Level}.perk", t.PerkSummary))).ToList();

	public void ReloadFromContent(EraGameContentSnapshot? content)
	{
		var data = content ?? EraGameContentRegistry.GetOrLoadDefault();
		lock (_sync)
		{
			_shopContent = data;
			_pendingPackPurchase = null;
			_tradeDecks = data.StarterDecks.Where(d => d.MainCardCodes.Count > 0).ToArray();
			_packs = MapPacks(data);
			EnsureDefaultBoxStockInternal(resetStockToQuota: false);
			_tiers = MapTiers(data);
			if (_tiers.Count == 0)
				_tiers.Add(new(1, data.UiText("shop.start.fallback_tier", ""), 1, 1, 0, 0, 0, ""));

			_facilities = data.ShopFacilities.Select(f => new ShopFacilityDefinition(
				f.Id,
				data.UiText($"shop.facility.{f.Id}.name", f.Name),
				data.UiText($"shop.facility.{f.Id}.category", f.Category),
				data.UiText($"shop.facility.{f.Id}.subtitle", f.Subtitle),
				f.IconKey, f.AccentHex, Math.Clamp(f.MaxLevel, 1, 100),
				Math.Clamp(f.BaseCost, 0, 1_000_000), Math.Clamp(f.CostStep, 0, 1_000_000),
				Math.Clamp(f.EffectPerLevel, 0, 1_000_000),
				data.UiText($"shop.facility.{f.Id}.unit", f.EffectUnit),
				Math.Max(1, f.UnlockShopLevel))).ToList();

			_archetypes = data.ShopCustomers.Select(c =>
			{
				string prefix = $"shop.customer.{c.Id}";
				string label = data.UiText($"{prefix}.label", c.Label);
				return new CustomerArchetype(
					c.Id, label,
					c.Names.Count > 0 ? c.Names.Select((v, i) => data.UiText($"{prefix}.name.{i}", v)).ToArray() : [label],
					c.AccentHex, c.HairHex, c.CloakHex,
					c.BaseWillingMult, Math.Max(c.BaseWillingMult, c.MaxWillingMult),
					Math.Clamp(c.PatienceSeconds, 1f, 86400f),
					string.IsNullOrWhiteSpace(c.BotDeckId) ? _tradeDecks.FirstOrDefault()?.Id ?? "" : c.BotDeckId,
					c.BrowseLines.Count > 0 ? c.BrowseLines.Select((v, i) => data.UiText($"{prefix}.line.{i}", v)).ToArray()
						: [data.UiText("shop.customer.browse")]);
			}).ToList();
		}
	}

	public void RefreshCardPool(INamedCardRepository cardRepo)
	{
		lock (_sync)
		{
			RebuildCardPool(cardRepo);
		}
	}

	private void RebuildCardPool(INamedCardRepository cardRepo)
	{
		_pendingPackPurchase = null;
		_cardRepo = cardRepo;
		_cardById.Clear();
		var list = new List<NamedCard>();
		foreach (NamedCard c in cardRepo.GetAllCards())
		{
			if (c.Id <= 0 || c.HasType(CardType.Token))
				continue;
			_cardById[c.Id] = c;
			list.Add(c);
		}
		list.Sort(static (a, b) => a.Id.CompareTo(b.Id));
		_playablePool = list.ToArray();
	}

	public ShopTierDefinition GetCurrentTier()
	{
		lock (_sync) return _tiers.LastOrDefault(t => t.Level <= _state.ShopLevel) ?? _tiers[0];
	}

	public ShopTierDefinition? GetNextTier()
	{
		lock (_sync) return _tiers.FirstOrDefault(t => t.Level > _state.ShopLevel);
	}

	private int GetFacilityLevelInternal(string facilityId) =>
		_state.FacilityLevels.TryGetValue(facilityId, out int lv) ? Math.Max(0, lv) : 0;

	public IReadOnlyDictionary<string, object?> UpgradeShopTier()
	{
		lock (_sync)
		{
			ShopTierDefinition? next = GetNextTier();
			if (next is null)
				return BuildActionResult(false, _shopContent.UiText("shop.facility.max_shop"));

			if (_state.Coins < next.UpgradeCost)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.tier_cost", ("cost", next.UpgradeCost), ("coins", _state.Coins)));

			if (_state.Reputation < next.RequiredReputation)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.reputation", ("required", next.RequiredReputation), ("reputation", _state.Reputation)));

			_state.Coins -= next.UpgradeCost;
			_state.ShopLevel = next.Level;
			SaveStateSafe();

			string msg = _shopContent.FormatText("shop.facility.tier_up", ("title", next.Title), ("perk", next.PerkSummary));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}

	/// <summary>按当前经营配置和存档中的设施等级结算升级费用。</summary>
	public IReadOnlyDictionary<string, object?> UpgradeFacility(string facilityId)
	{
		lock (_sync)
		{
			ShopFacilityDefinition? fac = _facilities.FirstOrDefault(f => string.Equals(f.Id, facilityId, StringComparison.OrdinalIgnoreCase));
			if (fac is null)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.unknown", ("id", facilityId)));

			if (_state.ShopLevel < fac.UnlockShopLevel)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.locked", ("name", fac.Name), ("level", fac.UnlockShopLevel)));

			int curLv = GetFacilityLevelInternal(fac.Id);
			if (curLv >= fac.MaxLevel)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.max", ("name", fac.Name), ("level", fac.MaxLevel)));

			int cost = fac.BaseCost + curLv * fac.CostStep;
			if (_state.Coins < cost)
				return BuildActionResult(false, _shopContent.FormatText("shop.facility.cost", ("name", fac.Name), ("cost", cost), ("coins", _state.Coins)));

			_state.Coins -= cost;
			int nextLv = curLv + 1;
			_state.FacilityLevels[fac.Id] = nextLv;
			if (string.Equals(fac.Id, "auto_logistics", StringComparison.OrdinalIgnoreCase))
			{
				int bonus = Math.Max(0, QuotaBonus(nextLv) - QuotaBonus(curLv));
				int limit = QuotaLimit;
				int minimum = Math.Min(QuotaMinimum, limit);
				foreach (BoosterPackDefinition p in _packs)
				{
					_state.PackRestockQuota[p.Id] = Math.Clamp(_state.PackRestockQuota.GetValueOrDefault(p.Id, p.DefaultQuota) + bonus, minimum, limit);
					_state.PackBoxStock[p.Id] = _state.PackBoxStock.GetValueOrDefault(p.Id, 0) + bonus;
				}
			}

			SaveStateSafe();
			string msg = _shopContent.FormatText("shop.facility.level_up", ("name", fac.Name), ("level", nextLv), ("bonus", nextLv * fac.EffectPerLevel), ("unit", fac.EffectUnit));
			AppendLog(msg);
			return BuildActionResult(true, msg);
		}
	}
}
