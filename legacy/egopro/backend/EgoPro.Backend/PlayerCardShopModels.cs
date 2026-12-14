namespace EgoPro.Backend;

public enum CardShopRarity
{
	N = 0,
	R = 1,
	SR = 2,
	UR = 3,
	SER = 4,
}

public sealed record BoosterPackDefinition(
	string Id,
	string Name,
	string Subtitle,
	int Cost,
	int CardsPerPack,
	CardShopRarity GuaranteedMinRarity,
	string AccentHex,
	int DefaultQuota = 8,
	string PoolTag = "general");

public sealed record ShopTierDefinition(
	int Level,
	string Title,
	int ShelfCapacity,
	int MaxCustomers,
	int UpgradeCost,
	int RequiredReputation,
	float PriceToleranceBonus,
	string PerkSummary);

public sealed record ShopFacilityDefinition(
	string Id,
	string Name,
	string Category,
	string Subtitle,
	string IconKey,
	string AccentHex,
	int MaxLevel,
	int BaseCost,
	int CostStep,
	int EffectPerLevel,
	string EffectUnit,
	int UnlockShopLevel);

public sealed class PlayerCardShopInventoryItem
{
	public int CardCode { get; set; }
	public CardShopRarity Rarity { get; set; }
	public int Quantity { get; set; }
}

public sealed class PlayerCardShopShelfSlot
{
	public int SlotIndex { get; set; }
	public string ProductId { get; set; } = "";
	public int CardCode { get; set; }
	public CardShopRarity Rarity { get; set; }
	public int AskPrice { get; set; }
	public int MarketPriceAtList { get; set; }
}

public sealed class PlayerCardShopCustomer
{
	public string CustomerId { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public string ArchetypeId { get; set; } = "";
	public string ArchetypeLabel { get; set; } = "";
	public string BotDeckId { get; set; } = "";
	public string AccentHex { get; set; } = "";
	public string HairHex { get; set; } = "";
	public string CloakHex { get; set; } = "";
	public int TargetSlotIndex { get; set; }
	public int TargetCardCode { get; set; }
	public CardShopRarity TargetRarity { get; set; }
	public int OfferPrice { get; set; }
	public int MaxWillingPrice { get; set; }
	public float Patience { get; set; } = 1.0f;
	public float MaxPatienceSeconds { get; set; }
	public float RemainingSeconds { get; set; }
	public int HaggleCount { get; set; }
	public string SpeechLine { get; set; } = "";
}

public sealed class ShopStaffMember
{
	public string NpcId { get; set; } = "";
	public string DisplayName { get; set; } = "";
	public string AccentHex { get; set; } = "";
	public int Favorability { get; set; }
}

public sealed class PlayerCardShopSaveData
{
	public int Version { get; set; } = 4;
	public Dictionary<string, int> SealedStock { get; set; } = [];
	public Dictionary<string, int> Popularity { get; set; } = [];
	public HashSet<int> PurchasedOffers { get; set; } = [];
	public bool Delegated { get; set; }
	public bool ShopOpen { get; set; }
	public int StaffSales { get; set; }
	public string ShopName { get; set; } = "";
	public int Coins { get; set; }
	public int Reputation { get; set; }
	public int ShopLevel { get; set; } = 1;
	public int TotalSalesCount { get; set; }
	public int TotalRevenue { get; set; }
	public int TodayRevenue { get; set; }
	public int PacksOpened { get; set; }
	[System.Text.Json.Serialization.JsonConverter(typeof(ShopPackReceiptConverter))]
	public ShopPackReceipt? LastPackReceipt { get; set; }
	public int ShopDuelsWon { get; set; }
	public int MarketDaySeed { get; set; } = 1;
	public int RestockCyclesCompleted { get; set; }
	public Dictionary<string, int> PackBoxStock { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, int> PackRestockQuota { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, int> FacilityLevels { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public List<ShopStaffMember> AssignedStaff { get; set; } = [];
	public List<PlayerCardShopInventoryItem> Inventory { get; set; } = [];
	public List<PlayerCardShopShelfSlot> Shelves { get; set; } = [];
}
