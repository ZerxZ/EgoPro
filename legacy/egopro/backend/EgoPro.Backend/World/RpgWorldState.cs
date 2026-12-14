using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

/// <summary>
/// Semantic role of a 2D room tile inside a Starlight City District (drives NPC daily routines &amp; event placement).
/// </summary>
public enum RpgRoomPoiKind
{
	Plaza = 0,
	ArenaCourt = 1,
	ShopCounter = 2,
	ShelterRest = 3,
	RaidEntry = 4,
	DropPodSpot = 5,
	CaravanPlaza = 6,
	HomeBedroom = 7,
}

public sealed record RpgDistrictDef(
	string Id,
	string Name,
	string Subtitle,
	string Icon,
	string AccentHex,
	float NodeX,
	float NodeY,
	string EntryRoomId,
	string[] ConnectedDistrictIds,
	string CityId = "city_starlight",
	string BackgroundKey = "");

public sealed record RpgRoomDef(
	string Id,
	string DistrictId,
	int GridX,
	int GridY,
	string Name,
	string Icon,
	string Description,
	RpgRoomPoiKind PoiKind,
	bool CanSleepHere = false,
	bool HasCardShopCounter = false,
	bool IsTransitStation = false,
	float NodeX = 0.5f,
	float NodeY = 0.5f,
	string[]? ConnectedRoomIds = null);

public enum RpgNpcJobKind
{
	WanderSocialize = 0,
	VisitCardShop = 1,
	SeekDuelArena = 2,
	RestAtShelter = 3,
	FollowingPlayer = 4,
}

public sealed class RpgNpcState
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Title { get; set; } = "";
	public EraGender Gender { get; set; } = EraGender.Female;
	public string AvatarKey { get; set; } = "";
	public string AccentHex { get; set; } = "#38BDF8";
	public string PreferredDeckId { get; set; } = "builtin:ego_resonance";
	public string HomeDistrictId { get; set; } = "dist_starlight_city";
	public string CurrentRoomId { get; set; } = "city_hall";
	public int Favorability { get; set; } = 120;
	public float DuelDrive { get; set; } = 55f;
	public float ShopCuriosity { get; set; } = 45f;
	public float Rest { get; set; } = 82f;
	public float Mood { get; set; } = 78f;
	public RpgNpcJobKind CurrentJob { get; set; } = RpgNpcJobKind.WanderSocialize;
	public string ThoughtTag { get; set; } = "";
	public int TalkStage { get; set; }
	public int DuelsFought { get; set; }
	public bool IsFollowingPlayer { get; set; }
	public int CompanionOrder { get; set; }
	public bool IsCardSpirit { get; set; }
	public bool IsUnlocked { get; set; } = true;
	public bool IsFavorite { get; set; }
	public int FavoriteSlot { get; set; }
	public bool AssignedToShop { get; set; }
	public string CustomDeckLabel { get; set; } = "";
	public Dictionary<string, int> ReceivedGoods { get; set; } = [];
	public Dictionary<string, PartnerActivityProgress> Activities { get; set; } = [];
	public string OutfitTag { get; set; } = "BODY";
	public int LinkedCardCode { get; set; }
	public string PersonalityArchetype { get; set; } = "energetic";
	public string SpeechStyleKey { get; set; } = "";
	public string CustomDialogColorHex { get; set; } = "";
}

/// <summary>
/// Structured narrative entry rendered by the 2D Stationery Dialogue Feed:
/// <c>npc_speech</c> (left card), <c>player_speech</c> (right mirrored card),
/// <c>narration</c> (prose with inline highlight quote), <c>thought</c> (dashed ✦ 心声 bar),
/// <c>incident</c> (Storyteller dispatch), or <c>system</c> (timestamped log).
/// </summary>
public sealed class RpgFeedEntry
{
	public int Seq { get; set; }
	public string Kind { get; set; } = "system";
	public string Timestamp { get; set; } = "08:30";
	public string SpeakerId { get; set; } = "";
	public string SpeakerName { get; set; } = "";
	public string AvatarKey { get; set; } = "";
	public string AccentHex { get; set; } = "#94A3B8";
	public int Favorability { get; set; } = -1;
	public string MoodGlyph { get; set; } = "☀";
	public string Text { get; set; } = "";
	public string HighlightQuote { get; set; } = "";
	public string TagLabel { get; set; } = "";
}

public sealed class EraRpgSaveData
{
	public CircuitProgress Circuit { get; set; } = new();
	public EraVnCheckpoint? VnCheckpoint { get; set; }
	public string ActiveCgId { get; set; } = "";
	public string ActiveCgCaption { get; set; } = "";
	public HashSet<string> VnVisitedChoices { get; set; } = [];
	public List<PlayerBuilding> Buildings { get; set; } = [];
	public int LastPropertyDay { get; set; }
	public int LastPropertyIncome { get; set; }
	public int SchemaVersion { get; set; } = 3;
	public EraWorldGameMode GameMode { get; set; } = EraWorldGameMode.Story;
	public bool AutoGenericKojo { get; set; } = true;
	public int ActiveSaveSlotId { get; set; } = 1;
	public int OverworldSeed { get; set; } = 202607;
	public int Day { get; set; } = 1;
	public int MinuteOfDay { get; set; } = 8 * 60 + 30;
	public int WeatherIndex { get; set; }
	public string CurrentRoomId { get; set; } = "city_hall";
	public string SelectedTargetNpcId { get; set; } = "";
	public bool IsGroupInteractionMode { get; set; }
	public string[] InteractionMemberIds { get; set; } = [];
	public int Stamina { get; set; } = 100;
	public int MaxStamina { get; set; } = 100;
	public int Spirit { get; set; } = 100;
	public int MaxSpirit { get; set; } = 100;
	public int Mood { get; set; } = 86;
	public int TotalDuelsPlayed { get; set; }
	public int TotalDuelsWon { get; set; }
	public int TotalExplorations { get; set; }
	public List<string> VisitedRoomIds { get; set; } = ["city_hall"];
	public List<RpgNpcState> Npcs { get; set; } = [];
	public List<RpgFeedEntry> RecentFeed { get; set; } = [];
	public Dictionary<string, string> ScriptFlags { get; set; } = new(StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, WorldCommissionProgress> Commissions { get; set; } = [];
	public NpcCalendar NpcCalendar { get; set; } = new();
}
