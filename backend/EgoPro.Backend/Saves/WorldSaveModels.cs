using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>
/// World progression mode inspired by eraOCG2's <c>@EVENTFIRST</c> mode picker:
/// <list type="bullet">
///   <item><see cref="Story"/>: 故事模式 — 独立卡组盒与持有卡池，循序渐进解锁卡灵、街区委托、卡店升星与星轨迷宫塔；</item>
///   <item><see cref="Free"/>: 自由模式 — 开局即解锁全部卡灵与高额启动资金，全要素自由探索。</item>
/// </list>
/// </summary>
public enum EraWorldGameMode
{
	Story = 0,
	Free = 1,
}

public sealed record WorldStarterDeckPreset(
	string Id,
	string Title,
	string ShortTag,
	string Description,
	int BonusStartDp,
	string AccentHex);

public sealed record WorldNewGameOptions(
	EraWorldGameMode GameMode = EraWorldGameMode.Story,
	string PlayerName = EraGenderRules.DefaultPlayerName,
	EraGender PlayerGender = EraGenderRules.DefaultPlayerGender,
	string StarterDeckId = "builtin:ego_resonance",
	string StarterDeckDisplayName = "Ego · 自我共鸣",
	bool AutoGenericKojo = true,
	bool SafeStreamMode = true,
	int TargetSaveSlot = 1,
	string PlayerPortraitId = "",
	bool CreateNewCharacter = false,
	string? TargetCharacterId = null);

public sealed record WorldSaveSlotMeta(
	int SlotId,
	bool IsAutoSlot,
	bool Exists,
	string Label,
	string SavedAtText,
	string PlayerName,
	string PlayerGenderLabel,
	EraWorldGameMode GameMode,
	string GameModeLabel,
	int Day,
	string Weekday,
	string ClockText,
	string LocationLabel,
	int DpCoins,
	int Reputation,
	int DuelsWon,
	int UnlockedSpiritCount,
	int TotalSpiritCount,
	string StarterDeckId,
	string StarterDeckName,
	int TowerBestFloor,
	bool IsActiveSlot,
	string Note = "",
	string CharacterId = "",
	string PlayerPortraitId = "")
{
	public EraGender PlayerGender { get; init; } = EraGenderRules.DefaultPlayerGender;
	public int ShopLevel { get; init; }
	public int Stamina { get; init; }
	public int MaxStamina { get; init; }
	public int Spirit { get; init; }
	public int MaxSpirit { get; init; }
	public string SavedAtIso { get; init; } = "";
}

public sealed record WorldCharacterProfileSummary(
	string CharacterId,
	string PlayerName,
	EraGender PlayerGender,
	string PlayerGenderLabel,
	string PlayerPortraitId,
	EraWorldGameMode GameMode,
	string GameModeLabel,
	int Day,
	string Weekday,
	string ClockText,
	string LocationLabel,
	int DpCoins,
	int Reputation,
	int UnlockedSpiritCount,
	int TotalSpiritCount,
	int TowerBestFloor,
	string ActiveDeckName,
	int ManualSaveCount,
	int AutoSaveCount,
	string LastPlayedText,
	string LastPlayedIso,
	bool IsActiveCharacter,
	WorldSaveSlotMeta? LatestSlot)
{
	/// <summary>角色实际选择的续玩位置，可能是比最新存档更早的一个分支。</summary>
	public WorldSaveSlotMeta? ResumeSlot { get; init; }
}

public sealed record WorldSaveSlotCatalog(
	IReadOnlyList<WorldSaveSlotMeta> ManualSlots,
	IReadOnlyList<WorldSaveSlotMeta> AutoSlots,
	WorldSaveSlotMeta? LatestSlot,
	int ActiveSlotId,
	bool HasAnySave,
	IReadOnlyList<WorldCharacterProfileSummary>? Characters = null,
	string ActiveCharacterId = "",
	string ViewedCharacterId = "",
	IReadOnlyList<WorldSaveSlotMeta>? ExistingManualSlots = null,
	int NextManualSlotId = 1,
	int SecondsUntilNextAutoSave = 600)
{
	/// <summary>与无参 QuickContinueLatest 一致。浏览其他角色的档位不会切换它。</summary>
	public WorldSaveSlotMeta? CurrentSlot { get; init; }
}

public sealed record WorldSaveActionResult(
	bool Success,
	string Message,
	WorldSaveSlotMeta? SlotMeta,
	WorldSaveSlotCatalog Catalog,
	string AppliedDeckId = "",
	bool AppliedSafeStreamMode = true,
	string AppliedCharacterId = "",
	string AppliedPortraitId = "");

public sealed class WorldCharacterProfileData
{
	public int SchemaVersion { get; set; } = 2;
	public string CharacterId { get; set; } = "char_default";
	public string PlayerName { get; set; } = EraGenderRules.DefaultPlayerName;
	public EraGender PlayerGender { get; set; } = EraGenderRules.DefaultPlayerGender;
	public string PlayerPortraitId { get; set; } = PlayerPortraitCatalog.DefaultMalePortraitId;
	public EraWorldGameMode GameMode { get; set; } = EraWorldGameMode.Story;
	public string CreatedAtIso { get; set; } = "";
	public string LastPlayedIso { get; set; } = "";
	public string LastPlayedText { get; set; } = "";
	public int ActiveManualSlotId { get; set; } = 1;
	public int ResumeSlotId { get; set; }
	public bool ResumeIsAuto { get; set; }
	public int RollingAutoCursor { get; set; }
	public string ActiveStoryDeckId { get; set; } = "";
	public string ActiveStoryDeckName { get; set; } = "";
}

public sealed class WorldSaveSlotBundle
{
	public int SchemaVersion { get; set; } = 2;
	public string CharacterId { get; set; } = "char_default";
	public int SlotId { get; set; }
	public bool IsAutoSlot { get; set; }
	public string SavedAtIso { get; set; } = "";
	public string SavedAtText { get; set; } = "";
	public string Note { get; set; } = "";
	public string PlayerName { get; set; } = EraGenderRules.DefaultPlayerName;
	public EraGender PlayerGender { get; set; } = EraGenderRules.DefaultPlayerGender;
	public string PlayerPortraitId { get; set; } = "";
	public string SelectedPlayerDeckId { get; set; } = "builtin:ego_resonance";
	public string SelectedPlayerDeckName { get; set; } = "Ego · 自我共鸣";
	public string StoryActiveDeckId { get; set; } = "";
	public Dictionary<string, string>? StoryDeckFiles { get; set; }
	public EraWorldGameMode GameMode { get; set; } = EraWorldGameMode.Story;
	public bool AutoGenericKojo { get; set; } = true;
	public bool SafeStreamMode { get; set; } = true;
	public EraRpgSaveData WorldState { get; set; } = new();
	public PlayerCardShopSaveData ShopState { get; set; } = new();
	public LobbyProgressionSaveData? ProgressionState { get; set; }
	public RoguelikeDungeonSaveData DungeonState { get; set; } = new();
	public AlterSphereSaveData? AlterSphereState { get; set; }
}
