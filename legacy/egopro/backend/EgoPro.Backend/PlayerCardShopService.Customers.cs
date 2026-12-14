using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	/// <summary>Ticks customer arrivals &amp; live patience bars continuously while the shop is open (both in world and inside shop UI).</summary>
	public bool TickWorld(float deltaSeconds)
	{
		if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0f)
			return false;

		lock (_sync)
		{
			if (!_isOpen)
				return false;

			// 读档不会保留旧顾客。若店员正值班，第一段时间也允许接待并结算顾客。
			bool changed = _state.Delegated && _customers.Count == 0 && _spawnCooldownSeconds <= 0f
				&& TrySpawnCustomerInternal();
			if (changed) _spawnCooldownSeconds = RuleSeconds("shop_opening_delay", 0f);
			changed |= SettleDelegatedSales(deltaSeconds);

			for (int i = _customers.Count - 1; i >= 0; i--)
			{
				PlayerCardShopCustomer c = _customers[i];
				float beforePatience = c.Patience;
				c.RemainingSeconds = MathF.Max(0f, c.RemainingSeconds - deltaSeconds);
				c.Patience = c.MaxPatienceSeconds > 0.1f ? Math.Clamp(c.RemainingSeconds / c.MaxPatienceSeconds, 0f, 1f) : 0f;
				if (MathF.Abs(c.Patience - beforePatience) >= 0.004f)
					changed = true;

				if (c.RemainingSeconds <= 0f)
				{
					AppendLog(_shopContent.FormatText("shop.customer.timeout", ("name", c.DisplayName)));
					_customers.RemoveAt(i);
					changed = true;
				}
			}

			ShopTierDefinition tier = GetCurrentTier();
			if (_state.Shelves.Count > 0 && _customers.Count < tier.MaxCustomers)
			{
				_spawnCooldownSeconds -= deltaSeconds;
				if (_spawnCooldownSeconds <= 0f)
				{
					if (TrySpawnCustomerInternal())
						changed = true;

					int signboardLv = GetFacilityLevelInternal("holo_signboard");
					_spawnCooldownSeconds = RuleSeconds("shop_arrival_seconds", 1f, _state.ShopLevel,
						_state.AssignedStaff.Count, signboardLv * FacilityEffect("holo_signboard"), _rng.NextDouble());
				}
			}

			return changed;
		}
	}

	private bool TrySpawnCustomerInternal()
	{
		if (_state.Shelves.Count == 0 || _archetypes.Count == 0)
			return false;

		var targetedSlots = new HashSet<int>(_customers.Select(static c => c.TargetSlotIndex));
		var candidates = _state.Shelves.Where(s => !targetedSlots.Contains(s.SlotIndex)).ToList();
		if (candidates.Count == 0)
			candidates = [.. _state.Shelves];

		PlayerCardShopShelfSlot target = candidates[_rng.Next(candidates.Count)];
		int market = ShelfPrice(target);

		int roll = _rng.Next(100);
		_rulesEngine.TryInvokeString("shop_customer_kind", out string kind, target.Rarity.ToString(), _state.ShopLevel, roll);
		var arch = _archetypes.FirstOrDefault(c => c.Id == kind) ?? _archetypes[roll % _archetypes.Count];
		var tier = GetCurrentTier();
		int showcaseLv = GetFacilityLevelInternal("showcase_lighting");
		int signboardLv = GetFacilityLevelInternal("holo_signboard");
		int maxWilling = RuleInt("calc_customer_max_willing", market, 1, PriceLimit, market,
			(double)arch.MaxWillingMult, (double)tier.PriceToleranceBonus, _state.Reputation, _state.AssignedStaff.Count, showcaseLv);
		int initialOffer = RuleInt("calc_customer_initial_offer", Math.Min(target.AskPrice, maxWilling), 1, PriceLimit,
			market, target.AskPrice, maxWilling, (double)arch.BaseWillingMult, (double)tier.PriceToleranceBonus,
			_state.AssignedStaff.Count, showcaseLv);

		string name = arch.Names[_rng.Next(arch.Names.Length)];
		string line = target.AskPrice <= initialOffer
			? _shopContent.FormatText("shop.customer.pay_line", ("price", initialOffer))
			: arch.BrowseLines[_rng.Next(arch.BrowseLines.Length)];

		float boostedPatience = MathF.Max(1f, RuleSeconds("shop_patience_seconds", arch.PatienceSeconds,
			(double)arch.PatienceSeconds, _state.AssignedStaff.Count, signboardLv));
		var customer = new PlayerCardShopCustomer
		{
			CustomerId = $"cust_{++_customerSeq}",
			DisplayName = name,
			ArchetypeId = arch.Id,
			ArchetypeLabel = arch.Label,
			BotDeckId = PopularOpponentDeck(arch.BotDeckId),
			AccentHex = arch.AccentHex,
			HairHex = arch.HairHex,
			CloakHex = arch.CloakHex,
			TargetSlotIndex = target.SlotIndex,
			TargetCardCode = target.CardCode,
			TargetRarity = target.Rarity,
			OfferPrice = initialOffer,
			MaxWillingPrice = Math.Max(initialOffer, maxWilling),
			Patience = 1.0f,
			MaxPatienceSeconds = boostedPatience,
			RemainingSeconds = boostedPatience,
			SpeechLine = line,
		};

		_customers.Add(customer);
		AppendLog(_shopContent.FormatText("shop.customer.arrive", ("name", customer.DisplayName), ("slot", target.SlotIndex + 1), ("kind", ShelfBadge(target)), ("product", MerchandiseName(target)), ("price", customer.OfferPrice)));
		return true;
	}

	private void RemoveCustomersTargetingSlot(int slotIndex)
	{
		_customers.RemoveAll(c => c.TargetSlotIndex == slotIndex);
	}
}
