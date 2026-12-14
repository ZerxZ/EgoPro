using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class PlayerCardShopService
{
	// 规则只返回建议值。负价、非数值、越界值不直接进入账本。
	private int RuleInt(string rule, int fallback, int min, int max, params object?[] args) =>
		_rulesEngine.TryInvokeDouble(rule, out double value, args) && double.IsFinite(value) && value >= 0
			? (int)Math.Clamp(Math.Round(value), min, max)
			: fallback;

	private float RuleSeconds(string rule, float fallback, params object?[] args) =>
		_rulesEngine.TryInvokeDouble(rule, out double value, args) && double.IsFinite(value) && value >= 0
			? (float)Math.Min(value, 86400) : fallback;

	private const int PriceLimit = 99_999;
	internal float WorldSecondsPerMinute => RuleSeconds("world_seconds_per_minute", 1f);
	private int PriceStep => RuleInt("shop_ask_step", 1, 1, PriceLimit);
	private int PurchaseBatchLimit => RuleInt("shop_purchase_batch_limit", 1, 1, 100);
	private int MinimumAsk => RuleInt("shop_ask_minimum", 1, 1, PriceLimit);
	private int HeatLimit => RuleInt("shop_heat_limit", 1, 1, 10_000);
	private int RecycleKeep => RuleInt("shop_recycle_keep", 1, 1, 5);
	private CardShopRarity RecycleMaxRarity => ReadRarity("shop_recycle_max_rarity", CardShopRarity.N);
	private int QuotaMinimum => RuleInt("shop_quota_minimum", 1, 1, 1000);
	private int QuotaLimit => RuleInt("shop_quota_limit", 1000, 1, 1000);
	private int QuotaBonus(int level) => RuleInt("shop_quota_bonus", 0, 0, 1000, level);
	private int ComputeMaxStaffCapacity(int level) => RuleInt("shop_staff_capacity", 0, 0, 256, level);

	private int FacilityEffect(string id) =>
		_facilities.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase))?.EffectPerLevel ?? 0;

	private int ComputePackEffectiveCost(BoosterPackDefinition pack) =>
		RuleInt("shop_pack_cost", pack.Cost, 1, PriceLimit, pack.Cost,
			GetFacilityLevelInternal("auto_logistics"), FacilityEffect("auto_logistics"));

	internal (int Coins, int Reputation, string Name) StartingShop(bool freeMode, string? player = null)
	{
		lock (_sync)
		{
			int coins = RuleInt("shop_initial_coins", 0, 0, 100_000_000, freeMode);
			int reputation = RuleInt("shop_initial_reputation", 0, 0, 1_000_000, freeMode);
			string name = string.IsNullOrWhiteSpace(player)
				? _shopContent.UiText("shop.start.name", "Shop")
				: _shopContent.UiText("shop.start.player", "").Length == 0 ? player
				: _shopContent.FormatText("shop.start.player", ("player", player));
			return (coins, reputation, name);
		}
	}
}
