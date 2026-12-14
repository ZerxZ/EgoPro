using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public enum DungeonNodeKind
{
	NormalDuel = 0,
	EliteDuel = 1,
	RestSite = 2,
	Treasure = 3,
	MysteryEvent = 4,
	BossDuel = 5,
	Merchant = 6,
}

public sealed record DungeonRelicDef(
	string Id,
	string Name,
	string ShortTag,
	string Description,
	string AccentHex,
	string IconKey = "gem",
	int Price = 165,
	int MaxLpBonus = 0,
	int PostWinHeal = 0,
	int StartHandBonus = 0,
	float DpBonusMultiplier = 0f);

public sealed record DungeonMysteryDef(
	string Id,
	string Title,
	string Body,
	string OptionALabel,
	string OptionADesc,
	string OptionBLabel,
	string OptionBDesc,
	string OptionCLabel = "",
	string OptionCDesc = "");

public sealed class DungeonMerchantCardItemState
{
	public int OfferIndex { get; set; }
	public int CardCode { get; set; }
	public int PriceDp { get; set; }
	public bool IsOnSale { get; set; }
	public bool Sold { get; set; }
}

public sealed class DungeonMerchantRelicItemState
{
	public string RelicId { get; set; } = "";
	public int PriceDp { get; set; }
	public bool Sold { get; set; }
}

public sealed class DungeonNodeState
{
	public string NodeId { get; set; } = "";
	public int Floor { get; set; }
	public int Column { get; set; }
	public float NormalizedX { get; set; } = 0.5f;
	public float JitterY { get; set; }
	public DungeonNodeKind Kind { get; set; }
	public string Title { get; set; } = "";
	public string EnemyId { get; set; } = "";
	public string OpponentName { get; set; } = "";
	public string BotDeckId { get; set; } = "builtin:vanguard_leon";
	public List<string> NextNodeIds { get; set; } = [];
	public bool Cleared { get; set; }
}

public sealed class RoguelikeDungeonRun
{
	public string RunId { get; set; } = "";
	public int Seed { get; set; }
	public long StartedAtUnixSeconds { get; set; }
	public bool IsActive { get; set; }
	public bool IsCompleted { get; set; }
	public bool IsFailed { get; set; }
	public int CurrentFloor { get; set; } = -1;
	public string CurrentNodeId { get; set; } = "";
	public string ActiveDuelNodeId { get; set; } = "";
	public int CurrentLp { get; set; } = 8000;
	public int MaxLp { get; set; } = 8000;
	public int StartHandBonus { get; set; }
	public int EarnedDp { get; set; }
	public int BattlesWon { get; set; }
	public int PurgesUsed { get; set; }
	public string SourceDeckId { get; set; } = "builtin:ego_resonance";
	public string SourceDeckName { get; set; } = "";
	public List<int> RunMainDeck { get; set; } = [];
	public List<int> RunExtraDeck { get; set; } = [];
	public List<int> RunSideDeck { get; set; } = [];
	public List<string> RelicIds { get; set; } = [];
	public List<DungeonNodeState> Nodes { get; set; } = [];
	public string PendingEventKind { get; set; } = ""; // "" | "rest" | "treasure" | "mystery" | "merchant"
	public string PendingEventNodeId { get; set; } = "";
	public List<string> PendingRelicOptions { get; set; } = [];
	public string PendingMysteryId { get; set; } = "";
	public List<DungeonMerchantCardItemState> PendingMerchantCards { get; set; } = [];
	public List<DungeonMerchantRelicItemState> PendingMerchantRelics { get; set; } = [];
	public bool MerchantPurgeUsed { get; set; }
	public List<string> RunLog { get; set; } = [];
}

public sealed class RoguelikeDungeonSaveData
{
	public int SchemaVersion { get; set; } = 2;
	public int TotalRunsStarted { get; set; }
	public int TotalClears { get; set; }
	public int BestFloorReached { get; set; }
	public RoguelikeDungeonRun? ActiveRun { get; set; }
}

public sealed record DungeonNodeSnapshot(
	string NodeId,
	int Floor,
	int Column,
	DungeonNodeKind Kind,
	string KindGlyph,
	string Title,
	string OpponentName,
	string AccentHex,
	bool Cleared,
	bool IsCurrent,
	bool IsReachable,
	IReadOnlyList<string> NextNodeIds,
	float NormalizedX = 0.5f,
	float JitterY = 0f);

public sealed record DungeonDeckCardSummary(
	int CardCode,
	string CardName,
	int Quantity,
	int CardType = 0,
	int Attribute = 0,
	int Level = 0,
	int Attack = 0,
	int Defense = 0,
	bool IsExtra = false);

public sealed record DungeonMerchantCardOffer(
	int OfferIndex,
	int CardCode,
	string CardName,
	int CardType,
	int Attribute,
	int Level,
	int Attack,
	int Defense,
	bool IsExtra,
	int PriceDp,
	bool IsOnSale,
	bool Sold);

public sealed record DungeonMerchantRelicOffer(
	string RelicId,
	DungeonRelicDef Relic,
	int PriceDp,
	bool Sold);

public sealed record DungeonRunSnapshot(
	bool HasActiveRun,
	bool IsCompleted,
	bool IsFailed,
	int TotalRunsStarted,
	int TotalClears,
	int BestFloorReached,
	int CurrentFloor,
	int TotalFloors,
	int CurrentLp,
	int MaxLp,
	int StartHand,
	int EarnedDp,
	int BattlesWon,
	string SourceDeckName,
	int MainDeckCount,
	int ExtraDeckCount,
	IReadOnlyList<DungeonRelicDef> OwnedRelics,
	IReadOnlyList<DungeonNodeSnapshot> Nodes,
	string PendingEventKind,
	string PendingEventNodeId,
	IReadOnlyList<DungeonRelicDef> PendingRelicChoices,
	DungeonMysteryDef? PendingMystery,
	IReadOnlyList<DungeonDeckCardSummary> PurgeableDeckCards,
	IReadOnlyList<string> RunLog,
	string LastStatusMessage,
	int WalletCoins = 0,
	string SeedCode = "",
	int ElapsedSeconds = 0,
	IReadOnlyList<DungeonDeckCardSummary>? AllRunDeckCards = null,
	IReadOnlyList<DungeonMerchantCardOffer>? PendingMerchantCards = null,
	IReadOnlyList<DungeonMerchantRelicOffer>? PendingMerchantRelics = null,
	int MerchantPurgeCost = 75,
	bool MerchantPurgeUsed = false,
	int RestHealAmount = 0);

public sealed record DungeonLaunchDuelDescriptor(
	string NodeId,
	int Floor,
	DungeonNodeKind Kind,
	string OpponentName,
	string BotDeckId,
	int StartLp,
	int StartHand,
	YdkDeckData InlineDeck);

public sealed record DungeonActionOutcome(
	bool Success,
	string Message,
	DungeonRunSnapshot Snapshot,
	DungeonLaunchDuelDescriptor? DuelLaunch = null,
	bool TriggeredSpiritResonance = false);
