using System.Globalization;
using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Pre-parsed, zero-per-frame-GC view state for EgoPro's Full-Screen Flagship Card Shop &amp; Upgrade Blueprint Stage.
/// </summary>
public sealed class CardShopEgoUiState
{
	public sealed record ShelfSlotVm(
		int SlotIndex,
		bool Occupied,
		int CardCode,
		string Name,
		string Rarity,
		string RarityLabel,
		int AskPrice,
		int PriceDown,
		int PriceUp,
		int MarketPrice,
		bool IsHotTrend,
		int CardType,
		int Attribute,
		int Level,
		int Attack,
		int Defense);

	public sealed record CustomerVm(
		string CustomerId,
		string Name,
		string ArchetypeLabel,
		string BotDeckId,
		string AccentHex,
		int TargetSlotIndex,
		int CardCode,
		string CardName,
		int CardType,
		int Attribute,
		int Level,
		int Attack,
		int Defense,
		string Rarity,
		string RarityLabel,
		int OfferPrice,
		int AskPrice,
		int MarketPrice,
		float Patience,
		int HaggleCount,
		string Speech);

	public sealed record PackVm(
		string Id,
		string Name,
		string Subtitle,
		int Cost,
		int BaseCost,
		string MinRarity,
		string AccentHex,
		int BoxStock,
		bool CanOpen,
		int BatchCount,
		int BatchCost,
		int RestockQuota);

	public sealed record InventoryItemVm(
		int CardCode,
		string Name,
		string Rarity,
		string RarityLabel,
		int Quantity,
		int MarketPrice,
		int ListingPrice,
		int PremiumPrice,
		bool IsHotTrend,
		int CardType,
		int Attribute,
		int Level,
		int Attack,
		int Defense);

	public sealed record PulledCardVm(
		int CardCode,
		string Name,
		string Rarity,
		string RarityLabel,
		int MarketPrice,
		bool IsHotTrend,
		int CardType,
		int Attribute,
		int Level,
		int Attack,
		int Defense);

	public sealed record ShopTierVm(
		int Level,
		string Title,
		int ShelfCapacity,
		int MaxCustomers,
		int UpgradeCost,
		int RequiredRep,
		int PriceTolerancePct,
		string Perk,
		bool IsCurrent,
		bool IsUnlocked);

	public sealed record ShopFacilityVm(
		string Id,
		string Name,
		string Category,
		string Subtitle,
		string IconKey,
		string AccentHex,
		int Level,
		int MaxLevel,
		int NextCost,
		string CurrentBonusLabel,
		string NextBonusLabel,
		int UnlockShopLevel,
		bool IsUnlocked);

	public sealed record StaffCandidateVm(
		string NpcId,
		string Name,
		string Title,
		string AccentHex,
		int Favorability,
		bool IsCardSpirit,
		bool AssignedToShop);

	// 0 = ① 营业展厅 & 收银台, 1 = ② 拆包鉴赏台, 2 = ③ 藏卡金库 & 行情, 3 = ④ 店铺升级 & 装潢蓝图
	public int ActiveTab;
	public float ShelfScroll;
	public float CustomerScroll;
	public float PullShowcaseScroll;
	public float InventoryScroll;
	public float UpgradeScroll;
	public float StaffScroll;
	public float LogScroll;

	// Vault Filtering & Target Shelf Selection
	public int VaultRarityFilter; // 0 = All, 1 = SER, 2 = UR, 3 = SR, 4 = R, 5 = N
	public int VaultSortMode;     // 0 = Market Price Desc, 1 = Rarity Desc, 2 = Quantity Desc
	public bool VaultOnlyHotTrend;
	public int SelectedTargetShelf = -1; // -1 = auto first empty

	public string ShopName = "";
	public string TierTitle = "";
	public string TierPerk = "";
	public bool IsOpen;
	public int Coins;
	public int Reputation;
	public int ShopLevel = 1;
	public int MaxShopLevel;
	public int ShelfCapacity;
	public int MaxCustomers;
	public int TotalSales;
	public int TotalRevenue;
	public int TodayRevenue;
	public int PacksOpened;
	public int ShopDuelsWon;
	public int MarketDay = 1;
	public string MarketTrendTitle = "";
	public string MarketTrendDetail = "";
	public int RecyclableSurplusCount;
	public int AssignedStaffCount;
	public int MaxStaff;
	public int PlayableCardPoolCount;
	public string StaffSummaryText = "";

	public bool HasNextTier;
	public string NextTierTitle = "";
	public string NextTierPerk = "";
	public int NextTierCost;
	public int NextTierRep;

	public string LastPullSpiritBanner = "";
	public int LastPullTotalValuation;

	public string RenameDraft = "";
	public bool RenameDraftInitialized;
	public EgoRect RenameInputRect;

	public readonly List<ShelfSlotVm> Shelves = new(16);
	public readonly List<CustomerVm> Customers = new(10);
	public readonly List<PackVm> Packs = new(6);
	public readonly List<InventoryItemVm> Inventory = new(128);
	public readonly List<PulledCardVm> LastPulledCards = new(32);
	private string _receiptId = "";
	public readonly List<ShopTierVm> Tiers = new(6);
	public readonly List<ShopFacilityVm> Facilities = new(6);
	public readonly List<StaffCandidateVm> StaffCandidates = new(24);
	public readonly List<string> Logs = new(20);

	public int OccupiedShelfCount
	{
		get
		{
			int c = 0;
			for (int i = 0; i < Shelves.Count; i++)
			{
				if (Shelves[i].Occupied) c++;
			}
			return c;
		}
	}

	public int FirstEmptyShelfSlot
	{
		get
		{
			for (int i = 0; i < Shelves.Count; i++)
			{
				if (!Shelves[i].Occupied)
					return Shelves[i].SlotIndex;
			}
			return -1;
		}
	}

	public int ResolveTargetShelfForListing()
	{
		if (SelectedTargetShelf >= 0 && SelectedTargetShelf < Shelves.Count)
			return SelectedTargetShelf;
		int empty = FirstEmptyShelfSlot;
		return empty >= 0 ? empty : 0;
	}

	public void ApplySnapshot(IReadOnlyDictionary<string, object?>? snap)
	{
		if (snap is null || snap.Count == 0)
			return;

		ShopName = ReadStr(snap, "shop_name", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.shop_name"));
		TierTitle = ReadStr(snap, "tier_title", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.tier_title"));
		TierPerk = ReadStr(snap, "tier_perk", "");
		IsOpen = ReadBool(snap, "is_open", false);
		Coins = ReadInt(snap, "coins", 0);
		Reputation = ReadInt(snap, "reputation", 0);
		ShopLevel = ReadInt(snap, "shop_level", 1);
		MaxShopLevel = ReadInt(snap, "max_shop_level", 0);
		ShelfCapacity = ReadInt(snap, "shelf_capacity", 0);
		MaxCustomers = ReadInt(snap, "max_customers", 0);
		TotalSales = ReadInt(snap, "total_sales", 0);
		TotalRevenue = ReadInt(snap, "total_revenue", 0);
		TodayRevenue = ReadInt(snap, "today_revenue", 0);
		PacksOpened = ReadInt(snap, "packs_opened", 0);
		string receipt = ReadStr(snap, "receipt_id", "");
		if (_receiptId != receipt)
		{
			LastPulledCards.Clear();
			LastPullSpiritBanner = "";
			LastPullTotalValuation = 0;
			PullShowcaseScroll = 0f;
			_receiptId = receipt;
		}
		ShopDuelsWon = ReadInt(snap, "shop_duels_won", 0);
		MarketDay = ReadInt(snap, "market_day", 1);
		MarketTrendTitle = ReadStr(snap, "market_trend_title", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.market_trend_title"));
		MarketTrendDetail = ReadStr(snap, "market_trend_detail", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.market_trend_detail"));
		RecyclableSurplusCount = ReadInt(snap, "recyclable_surplus_count", 0);
		AssignedStaffCount = ReadInt(snap, "assigned_staff_count", 0);
		MaxStaff = ReadInt(snap, "max_staff", 0);
		PlayableCardPoolCount = ReadInt(snap, "playable_card_pool_count", 0);

		HasNextTier = ReadBool(snap, "has_next_tier", false);
		NextTierTitle = ReadStr(snap, "next_tier_title", "");
		NextTierPerk = ReadStr(snap, "next_tier_perk", "");
		NextTierCost = ReadInt(snap, "next_tier_cost", 0);
		NextTierRep = ReadInt(snap, "next_tier_rep", 0);

		if (!RenameDraftInitialized)
		{
			RenameDraft = ShopName;
			RenameDraftInitialized = true;
		}

		StaffSummaryText = ReadStr(snap, "staff_bonus_label", "");

		Shelves.Clear();
		if (snap.TryGetValue("shelves", out object? shObj) && shObj is IEnumerable<object?> shList)
		{
			foreach (object? item in shList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				Shelves.Add(new ShelfSlotVm(
					SlotIndex: ReadInt(d, "slot_index", 0),
					Occupied: ReadBool(d, "occupied", false),
					CardCode: ReadInt(d, "code", 0),
					Name: ReadStr(d, "name", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.name")),
					Rarity: ReadStr(d, "rarity", "N"),
					RarityLabel: ReadStr(d, "rarity_label", "N"),
					AskPrice: ReadInt(d, "ask_price", 0),
					PriceDown: ReadInt(d, "price_down", 0),
					PriceUp: ReadInt(d, "price_up", 0),
					MarketPrice: ReadInt(d, "market_price", 0),
					IsHotTrend: ReadBool(d, "is_hot_trend", false),
					CardType: ReadInt(d, "card_type", 0),
					Attribute: ReadInt(d, "attribute", 0),
					Level: ReadInt(d, "level", 0),
					Attack: ReadInt(d, "attack", 0),
					Defense: ReadInt(d, "defense", 0)));
			}
		}

		if (SelectedTargetShelf >= Shelves.Count)
			SelectedTargetShelf = -1;

		Customers.Clear();
		if (snap.TryGetValue("customers", out object? cObj) && cObj is IEnumerable<object?> cList)
		{
			foreach (object? item in cList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				Customers.Add(new CustomerVm(
					CustomerId: ReadStr(d, "customer_id", ""),
					Name: ReadStr(d, "name", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.name.2")),
					ArchetypeLabel: ReadStr(d, "archetype_label", ""),
					BotDeckId: ReadStr(d, "bot_deck_id", MainLobbyViews.BotDeck),
					AccentHex: ReadStr(d, "accent_hex", "#38BDF8"),
					TargetSlotIndex: ReadInt(d, "slot_index", 0),
					CardCode: ReadInt(d, "card_code", 0),
					CardName: ReadStr(d, "card_name", ""),
					CardType: ReadInt(d, "card_type", 0x21),
					Attribute: ReadInt(d, "attribute", 0x10),
					Level: ReadInt(d, "level", 4),
					Attack: ReadInt(d, "attack", 1600),
					Defense: ReadInt(d, "defense", 1200),
					Rarity: ReadStr(d, "rarity", "N"),
					RarityLabel: ReadStr(d, "rarity_label", "N"),
					OfferPrice: ReadInt(d, "offer_price", 0),
					AskPrice: ReadInt(d, "ask_price", 0),
					MarketPrice: ReadInt(d, "market_price", 0),
					Patience: ReadFloat(d, "patience", 1f),
					HaggleCount: ReadInt(d, "haggle_count", 0),
					Speech: ReadStr(d, "speech", "")));
			}
		}

		Packs.Clear();
		if (snap.TryGetValue("packs", out object? pObj) && pObj is IEnumerable<object?> pList)
		{
			foreach (object? item in pList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				int cost = ReadInt(d, "cost", 0);
				Packs.Add(new PackVm(
					Id: ReadStr(d, "id", ""),
					Name: ReadStr(d, "name", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.name.3")),
					Subtitle: ReadStr(d, "subtitle", ""),
					Cost: cost,
					BaseCost: ReadInt(d, "base_cost", cost),
					MinRarity: ReadStr(d, "min_rarity", "R"),
					AccentHex: ReadStr(d, "accent_hex", "#38BDF8"),
					BoxStock: ReadInt(d, "box_stock", 0),
					CanOpen: ReadBool(d, "can_open", false),
					BatchCount: ReadInt(d, "batch_count", 0),
					BatchCost: ReadInt(d, "batch_cost", 0),
					RestockQuota: ReadInt(d, "restock_quota", 0)));
			}
		}

		Inventory.Clear();
		if (snap.TryGetValue("inventory", out object? iObj) && iObj is IEnumerable<object?> iList)
		{
			foreach (object? item in iList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				Inventory.Add(new InventoryItemVm(
					CardCode: ReadInt(d, "code", 0),
					Name: ReadStr(d, "name", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.name")),
					Rarity: ReadStr(d, "rarity", "N"),
					RarityLabel: ReadStr(d, "rarity_label", "N"),
					Quantity: ReadInt(d, "quantity", 1),
					MarketPrice: ReadInt(d, "market_price", 0),
					ListingPrice: ReadInt(d, "listing_price", 0),
					PremiumPrice: ReadInt(d, "premium_price", 0),
					IsHotTrend: ReadBool(d, "is_hot_trend", false),
					CardType: ReadInt(d, "card_type", 0),
					Attribute: ReadInt(d, "attribute", 0),
					Level: ReadInt(d, "level", 0),
					Attack: ReadInt(d, "attack", 0),
					Defense: ReadInt(d, "defense", 0)));
			}
		}

		Tiers.Clear();
		if (snap.TryGetValue("tiers", out object? tObj) && tObj is IEnumerable<object?> tList)
		{
			foreach (object? item in tList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				Tiers.Add(new ShopTierVm(
					Level: ReadInt(d, "level", 1),
					Title: ReadStr(d, "title", ""),
					ShelfCapacity: ReadInt(d, "shelf_capacity", 4),
					MaxCustomers: ReadInt(d, "max_customers", 3),
					UpgradeCost: ReadInt(d, "upgrade_cost", 0),
					RequiredRep: ReadInt(d, "required_rep", 0),
					PriceTolerancePct: ReadInt(d, "price_tolerance", 0),
					Perk: ReadStr(d, "perk", ""),
					IsCurrent: ReadBool(d, "is_current", false),
					IsUnlocked: ReadBool(d, "is_unlocked", false)));
			}
		}

		Facilities.Clear();
		if (snap.TryGetValue("facilities", out object? fObj) && fObj is IEnumerable<object?> fList)
		{
			foreach (object? item in fList)
			{
				if (item is not IReadOnlyDictionary<string, object?> d) continue;
				Facilities.Add(new ShopFacilityVm(
					Id: ReadStr(d, "id", ""),
					Name: ReadStr(d, "name", ""),
					Category: ReadStr(d, "category", ""),
					Subtitle: ReadStr(d, "subtitle", ""),
					IconKey: ReadStr(d, "icon", "sparkles"),
					AccentHex: ReadStr(d, "accent_hex", "#38BDF8"),
					Level: ReadInt(d, "level", 0),
					MaxLevel: ReadInt(d, "max_level", 3),
					NextCost: ReadInt(d, "next_cost", 0),
					CurrentBonusLabel: ReadStr(d, "current_bonus_label", ViewText.Get("ui.shop.card_shop_ego_ui_state.apply_snapshot.current_bonus_label")),
					NextBonusLabel: ReadStr(d, "next_bonus_label", ""),
					UnlockShopLevel: ReadInt(d, "unlock_shop_level", 1),
					IsUnlocked: ReadBool(d, "is_unlocked", true)));
			}
		}

		Logs.Clear();
		if (snap.TryGetValue("logs", out object? lObj) && lObj is IEnumerable<object?> lList)
		{
			foreach (object? item in lList)
			{
				string line = item?.ToString() ?? "";
				if (!string.IsNullOrWhiteSpace(line))
					Logs.Add(line);
			}
		}
	}

	public void ApplyStaffCandidates(IReadOnlyList<TargetNpcSnapshot>? roster)
	{
		StaffCandidates.Clear();
		if (roster is null)
			return;
		foreach (TargetNpcSnapshot npc in roster)
		{
			if (!npc.IsUnlocked)
				continue;
			StaffCandidates.Add(new StaffCandidateVm(
				NpcId: npc.Id,
				Name: npc.Name,
				Title: npc.Title,
				AccentHex: npc.AccentHex,
				Favorability: npc.Favorability,
				IsCardSpirit: npc.IsCardSpirit,
				AssignedToShop: npc.AssignedToShop));
		}
	}

	public void ApplyPulledCards(object? pulledObj, object? unlockedSpiritsObj = null)
	{
		if (pulledObj is not IEnumerable<object?> list)
			return;
		var next = new List<PulledCardVm>(32);
		int totalVal = 0;
		foreach (object? item in list)
		{
			if (item is not IReadOnlyDictionary<string, object?> d) continue;
			int mp = ReadInt(d, "market_price", 0);
			totalVal += mp;
			next.Add(new PulledCardVm(
				CardCode: ReadInt(d, "code", 0),
				Name: ReadStr(d, "name", ""),
				Rarity: ReadStr(d, "rarity", "N"),
				RarityLabel: ReadStr(d, "rarity_label", "N"),
				MarketPrice: mp,
				IsHotTrend: ReadBool(d, "is_hot_trend", false),
				CardType: ReadInt(d, "card_type", 0),
				Attribute: ReadInt(d, "attribute", 0),
				Level: ReadInt(d, "level", 0),
				Attack: ReadInt(d, "attack", 0),
				Defense: ReadInt(d, "defense", 0)));
		}
		if (next.Count > 0)
		{
			LastPulledCards.Clear();
			LastPulledCards.AddRange(next);
			LastPullTotalValuation = totalVal;
			PullShowcaseScroll = 0f;
		}

		LastPullSpiritBanner = "";
		if (unlockedSpiritsObj is IEnumerable<object?> spList)
		{
			var names = spList.Select(static s => s?.ToString() ?? "").Where(static s => !string.IsNullOrWhiteSpace(s)).ToList();
			if (names.Count > 0)
				LastPullSpiritBanner = ViewText.Format("ui.shop.card_shop_ego_ui_state.apply_pulled_cards", ("join", string.Join("、", names)));
		}
	}

	private static string ReadStr(IReadOnlyDictionary<string, object?> d, string key, string fallback) =>
		d.TryGetValue(key, out object? v) && v is not null ? (v.ToString() ?? fallback) : fallback;

	private static int ReadInt(IReadOnlyDictionary<string, object?> d, string key, int fallback) =>
		d.TryGetValue(key, out object? v) && v is not null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback;

	private static float ReadFloat(IReadOnlyDictionary<string, object?> d, string key, float fallback) =>
		d.TryGetValue(key, out object? v) && v is not null ? Convert.ToSingle(v, CultureInfo.InvariantCulture) : fallback;

	private static bool ReadBool(IReadOnlyDictionary<string, object?> d, string key, bool fallback) =>
		d.TryGetValue(key, out object? v) && v is not null ? Convert.ToBoolean(v, CultureInfo.InvariantCulture) : fallback;
}
