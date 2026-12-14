using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	public (bool IsNowAssigned, string Message) ToggleShopStaff(string npcId, string displayName, string accentHex, int favorability)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return (false, _shopContent.UiText("shop.staff.invalid"));

		lock (_sync)
		{
			int maxStaff = ComputeMaxStaffCapacity(_state.ShopLevel);
			ShopStaffMember? existing = _state.AssignedStaff.FirstOrDefault(s => string.Equals(s.NpcId, npcId, StringComparison.Ordinal));
			if (existing is not null)
			{
				_state.AssignedStaff.Remove(existing);
				if (_state.AssignedStaff.Count == 0) _state.Delegated = false;
				SaveStateSafe();
				string offMsg = _shopContent.FormatText("shop.staff.leave", ("name", existing.DisplayName), ("count", _state.AssignedStaff.Count), ("max", maxStaff));
				AppendLog(offMsg);
				return (false, offMsg);
			}

			if (_state.AssignedStaff.Count >= maxStaff)
				return (false, _shopContent.FormatText("shop.staff.full", ("max", maxStaff)));

			_state.AssignedStaff.Add(new ShopStaffMember
			{
				NpcId = npcId,
				DisplayName = string.IsNullOrWhiteSpace(displayName) ? npcId : displayName,
				AccentHex = accentHex ?? "",
				Favorability = Math.Max(0, favorability),
			});
			SaveStateSafe();
			string onMsg = _shopContent.FormatText("shop.staff.arrive", ("name", displayName));
			AppendLog(onMsg);
			return (true, onMsg);
		}
	}

	public (int CoinsEarned, int RepEarned, int StaffCount, string Summary) ApplyDailyStaffPassiveRevenue()
		=> ApplyDailyStaffPassiveRevenue(null);

	internal (int CoinsEarned, int RepEarned, int StaffCount, string Summary) ApplyDailyStaffPassiveRevenue(
		IReadOnlyDictionary<string, int>? currentFavor)
	{
		lock (_sync)
		{
			_state.TodayRevenue = 0;
			_state.PurchasedOffers.Clear();
			int decay = RuleInt("shop_daily_heat_decay", 0, 0, HeatLimit);
			foreach (var key in _state.Popularity.Keys.ToArray())
			{
				int heat = Heat(key) - decay;
				if (heat > 0) _state.Popularity[key] = heat;
				else _state.Popularity.Remove(key);
			}
			_state.MarketDaySeed++;
			int count = _state.AssignedStaff.Count;
			if (count == 0)
			{
				SaveStateSafe();
				return (0, 0, 0, "");
			}

			int coins = 0;
			int rep = 0;
			foreach (ShopStaffMember staff in _state.AssignedStaff)
			{
				if (currentFavor is not null && currentFavor.TryGetValue(staff.NpcId, out int favor))
					staff.Favorability = Math.Max(0, favor);
				coins += RuleInt("calc_daily_staff_member_coins", 0, 0, 1_000_000, staff.Favorability, _state.ShopLevel);
				rep += RuleInt("calc_daily_staff_member_rep", 0, 0, 1_000_000, staff.Favorability, _state.ShopLevel);
			}
			_state.Coins += coins;
			_state.Reputation += rep;
			_state.TotalRevenue += coins;
			SaveStateSafe();

			string names = string.Join("、", _state.AssignedStaff.Select(static s => s.DisplayName.Split('·')[^1].Trim()));
			string summary = _shopContent.FormatText("shop.staff.income", ("names", names), ("coins", coins), ("reputation", rep));
			AppendLog(summary);
			return (coins, rep, count, summary);
		}
	}

	private int StaffThreshold() => RuleInt("shop_staff_minimum_percent", 100, 1, 200);

	private bool SettleDelegatedSales(float elapsed)
	{
		if (!_state.Delegated || _state.AssignedStaff.Count == 0) return false;
		int threshold = StaffThreshold();
		float delay = RuleSeconds("shop_staff_delay_seconds", 0f);
		bool changed = false;
		foreach (var customer in _customers.ToArray())
		{
			if (customer.MaxPatienceSeconds - customer.RemainingSeconds + MathF.Min(elapsed, customer.RemainingSeconds) < delay) continue;
			var slot = _state.Shelves.FirstOrDefault(s => s.SlotIndex == customer.TargetSlotIndex);
			if (slot is null || customer.OfferPrice * 100 < ShelfPrice(slot) * threshold) continue;
			// 同一展柜可能有多位顾客，按正常成交路径统一撤销其余报价。
			_state.StaffSales++;
			ServeCustomer(customer.CustomerId, "accept");
			AppendLog(_shopContent.FormatText("shop.staff.sold", ("product", MerchandiseName(slot)), ("amount", customer.OfferPrice)));
			changed = true;
		}
		return changed;
	}
}
