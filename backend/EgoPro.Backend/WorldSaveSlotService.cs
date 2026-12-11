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
	string PlayerPortraitId = "");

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
	WorldSaveSlotMeta? LatestSlot);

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
	int SecondsUntilNextAutoSave = 600);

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
	public RoguelikeDungeonSaveData DungeonState { get; set; } = new();
	public AlterSphereSaveData? AlterSphereState { get; set; }
}

/// <summary>
/// Pure C# 14 / .NET 10 two-tier unlimited Save/Load &amp; New Game orchestrator:
/// <list type="bullet">
///   <item><b>Tier 1 — Unlimited Character Profiles</b> (<c>saves/characters/&lt;characterId&gt;/profile.json</c>);</item>
///   <item><b>Tier 2 — Unlimited Manual Save Slots</b> (<c>manual/slot_NNNN.json</c>, no upper limit) + <b>Max 10 Rolling Auto-Saves</b> (<c>auto/auto_latest.json</c> + <c>auto_01..09.json</c>);</item>
///   <item><b>10-Minute Periodic Auto-Save</b> (<see cref="PeriodicAutoSaveIntervalSeconds"/> = 600s) driven via <see cref="TickPeriodicAutoSave"/>;</item>
///   <item><b>Story Mode Deck Isolation</b>: snapshots &amp; restores each character's dedicated <c>decks/</c> directory atomically alongside their owned card inventory.</item>
/// </list>
/// </summary>
public sealed class WorldSaveSlotService
{
	public const int SlotsPerPage = 10;
	public const int ManualPageCount = 10;
	public const int ManualSlotCount = ManualPageCount * SlotsPerPage; // Baseline paged window (01..100); manual saves grow infinitely past 100!
	public const int AutoSlotBase = 901;
	public const int AutoRollingSlotCount = 9; // A01..A09 + Latest Auto (#999) = strictly 10 auto saves max
	public const int MaxAutoSaveCount = AutoRollingSlotCount + 1;
	public const int LatestAutoSlotId = 999;
	public const double PeriodicAutoSaveIntervalSeconds = 600.0; // Every 10 minutes
	public const string DefaultCharacterId = "char_default";

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly WorldStarterDeckPreset s_customByodDeckPreset = new(
		Id: "custom",
		Title: "沿用当前主战卡组（自由构筑）",
		ShortTag: "自由 BYOD",
		Description: "保留你在大厅/卡组编辑器中选定的任意本地或外挂 BYOD 主战卡组踏入星辉城（不额外领取新手卡组补贴）。",
		BonusStartDp: 0,
		AccentHex: "#4ADEB8");

	private readonly object _sync = new();
	private readonly string _savesRootDir;
	private readonly string _legacySlotsDir;
	private readonly string _charactersRootDir;
	private readonly EraRpgWorldService _world;
	private readonly PlayerCardShopService _cardShop;
	private readonly RoguelikeDungeonService _dungeon;
	private readonly AlterSphereService? _alterSphere;
	private readonly Func<EraPlayerProfile> _getPlayerProfile;
	private readonly Action<string, EraGender, string?> _setPlayerProfile;
	private readonly Func<string> _getSelectedDeckId;
	private readonly Action<string> _setSelectedDeckId;
	private readonly Func<string, IReadOnlyList<int>?>? _resolveDeckCardCodes;
	private readonly Action<string, string?>? _onActiveCharacterChanged;
	private readonly Func<string, string, (string StoryDeckId, string StoryDeckName)>? _materializeStarterStoryDeck;

	private string _activeCharacterId = DefaultCharacterId;
	private int _activeSlotId = 1;
	private int _rollingAutoCursor;
	private string _selectedDeckName = "Ego · 自我共鸣";
	private string _activeStoryDeckId = "";
	private bool _safeStreamMode = true;
	private double _periodicAutoSaveElapsedSec;

	public bool SafeStreamMode
	{
		get { lock (_sync) return _safeStreamMode; }
	}

	public void SetSafeStreamMode(bool enabled)
	{
		lock (_sync) _safeStreamMode = enabled;
	}

	public string ActiveCharacterId
	{
		get { lock (_sync) return _activeCharacterId; }
	}

	public string ActiveStoryDeckId
	{
		get { lock (_sync) return _activeStoryDeckId; }
	}

	public int ActiveSlotId
	{
		get { lock (_sync) return _activeSlotId; }
	}

	public int SecondsUntilNextAutoSave
	{
		get
		{
			lock (_sync)
				return Math.Max(0, (int)Math.Ceiling(PeriodicAutoSaveIntervalSeconds - _periodicAutoSaveElapsedSec));
		}
	}

	public WorldSaveSlotService(
		string savesRootDir,
		EraRpgWorldService world,
		PlayerCardShopService cardShop,
		RoguelikeDungeonService dungeon,
		Func<EraPlayerProfile> getPlayerProfile,
		Action<string, EraGender> setPlayerProfile,
		Func<string> getSelectedDeckId,
		Action<string> setSelectedDeckId,
		Func<string, IReadOnlyList<int>?>? resolveDeckCardCodes = null,
		Action<string, EraGender, string?>? setPlayerProfileWithPortrait = null,
		Action<string, string?>? onActiveCharacterChanged = null,
		Func<string, string, (string StoryDeckId, string StoryDeckName)>? materializeStarterStoryDeck = null,
		AlterSphereService? alterSphere = null)
	{
		_savesRootDir = Path.GetFullPath(savesRootDir);
		_legacySlotsDir = Path.Combine(_savesRootDir, "world_slots");
		_charactersRootDir = Path.Combine(_savesRootDir, "characters");
		_world = world;
		_cardShop = cardShop;
		_dungeon = dungeon;
		_alterSphere = alterSphere;
		_getPlayerProfile = getPlayerProfile;
		_setPlayerProfile = setPlayerProfileWithPortrait ?? ((name, gender, _) => setPlayerProfile(name, gender));
		_getSelectedDeckId = getSelectedDeckId;
		_setSelectedDeckId = setSelectedDeckId;
		_resolveDeckCardCodes = resolveDeckCardCodes;
		_onActiveCharacterChanged = onActiveCharacterChanged;
		_materializeStarterStoryDeck = materializeStarterStoryDeck;

		_world.OnAutoSaveRequested = reason => PerformAutoSave(reason);
		EnsureLegacyWorldMigrated();
		LoadMostRecentCharacterStateOnStartup();
	}

	public static IReadOnlyList<WorldStarterDeckPreset> StarterDeckPresets
	{
		get
		{
			EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
			var list = new List<WorldStarterDeckPreset>(snap.StarterDecks.Count + 1);
			foreach (EraStarterDeckDef d in snap.StarterDecks)
			{
				list.Add(new WorldStarterDeckPreset(
					Id: d.Id,
					Title: d.Title,
					ShortTag: d.ShortTag,
					Description: d.Description,
					BonusStartDp: d.BonusStartDp,
					AccentHex: d.AccentHex));
			}
			list.Add(s_customByodDeckPreset);
			return list;
		}
	}

	/// <summary>Returns the isolated Story Mode decks directory for the specified (or active) character.</summary>
	public string GetCharacterDecksDir(string? characterId = null)
	{
		lock (_sync)
		{
			string cid = NormalizeCharacterId(characterId ?? _activeCharacterId);
			return Path.Combine(GetCharacterDir(cid), "decks");
		}
	}

	public void SetActiveStoryDeck(string storyDeckId, string? displayName = null)
	{
		lock (_sync)
		{
			if (!string.IsNullOrWhiteSpace(storyDeckId))
				_activeStoryDeckId = storyDeckId.Trim();
			if (!string.IsNullOrWhiteSpace(displayName))
				_selectedDeckName = displayName.Trim();

			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(_activeCharacterId);
			if (prof is not null)
			{
				prof.ActiveStoryDeckId = _activeStoryDeckId;
				if (!string.IsNullOrWhiteSpace(_selectedDeckName))
					prof.ActiveStoryDeckName = _selectedDeckName;
				WriteCharacterProfileInternal(prof);
			}
		}
	}

	/// <summary>Updates the active character profile's saved metadata when player changes portrait/name/gender mid-game.</summary>
	public void SyncActiveCharacterProfileFromPlayer()
	{
		lock (_sync)
		{
			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(_activeCharacterId);
			if (prof is null)
				return;
			EraPlayerProfile cur = _getPlayerProfile();
			prof.PlayerName = cur.Name;
			prof.PlayerGender = cur.Gender;
			if (!string.IsNullOrWhiteSpace(cur.PortraitId))
				prof.PlayerPortraitId = cur.PortraitId;
			WriteCharacterProfileInternal(prof);
		}
	}

	/// <summary>
	/// Advances the 10-minute periodic auto-save timer while in World Exploration.
	/// Returns the auto-save result when the 10-minute threshold fires (max 10 rolling auto-saves per character), otherwise null.
	/// </summary>
	public WorldSaveActionResult? TickPeriodicAutoSave(double deltaSeconds)
	{
		if (deltaSeconds <= 0.0)
			return null;
		lock (_sync)
		{
			_periodicAutoSaveElapsedSec += deltaSeconds;
			if (_periodicAutoSaveElapsedSec < PeriodicAutoSaveIntervalSeconds)
				return null;
			_periodicAutoSaveElapsedSec = 0.0;
			return PerformAutoSaveInternal("定时自动存档（每10分钟）");
		}
	}

	public void ResetPeriodicAutoSaveTimer()
	{
		lock (_sync) _periodicAutoSaveElapsedSec = 0.0;
	}

	public WorldSaveSlotCatalog ListAllSlots(string? viewedCharacterId = null)
	{
		lock (_sync)
		{
			return BuildCatalogInternal(viewedCharacterId);
		}
	}

	public IReadOnlyList<WorldCharacterProfileSummary> ListCharacters()
	{
		lock (_sync)
		{
			return BuildCharacterSummariesInternal();
		}
	}

	/// <summary>
	/// Executes the full New Game flow: optionally creates a brand-new unlimited Character Profile folder,
	/// binds player identity + portrait + isolated Story Mode starter deck, seeds owned inventory,
	/// and writes both the initial manual save and #AUTO.
	/// </summary>
	public WorldSaveActionResult StartNewGame(WorldNewGameOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			string cleanName = string.IsNullOrWhiteSpace(options.PlayerName)
				? EraGenderRules.DefaultPlayerName
				: options.PlayerName.Trim();
			if (cleanName.Length > 16)
				cleanName = cleanName[..16];

			string resolvedPortrait = !string.IsNullOrWhiteSpace(options.PlayerPortraitId)
				? options.PlayerPortraitId.Trim()
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(options.PlayerGender);

			// Determine Character ID: UI New Game Wizard sets CreateNewCharacter=true -> unlimited separate character profiles!
			string charId;
			if (options.CreateNewCharacter)
			{
				charId = AllocateNewCharacterId();
			}
			else if (!string.IsNullOrWhiteSpace(options.TargetCharacterId))
			{
				charId = NormalizeCharacterId(options.TargetCharacterId);
			}
			else
			{
				charId = NormalizeCharacterId(_activeCharacterId);
			}

			int targetSlot = Math.Max(1, options.TargetSaveSlot);

			// Resolve starter deck vs current custom deck
			bool useCustom = string.Equals(options.StarterDeckId, "custom", StringComparison.OrdinalIgnoreCase);
			string resolvedDeckId = useCustom
				? (!string.IsNullOrWhiteSpace(_getSelectedDeckId()) ? _getSelectedDeckId() : "builtin:ego_resonance")
				: (string.IsNullOrWhiteSpace(options.StarterDeckId) ? "builtin:ego_resonance" : options.StarterDeckId.Trim());

			WorldStarterDeckPreset? preset = StarterDeckPresets.FirstOrDefault(p =>
				string.Equals(p.Id, options.StarterDeckId, StringComparison.OrdinalIgnoreCase));
			string resolvedDeckName = !string.IsNullOrWhiteSpace(options.StarterDeckDisplayName)
				? options.StarterDeckDisplayName.Trim()
				: (preset?.Title ?? resolvedDeckId);

			int baseCoins = options.GameMode == EraWorldGameMode.Free ? 1200 : 420;
			int startCoins = baseCoins + (preset?.BonusStartDp ?? 0);
			int startRep = options.GameMode == EraWorldGameMode.Free ? 50 : 10;

			// Initialize / update Character Profile directory
			_activeCharacterId = charId;
			EnsureCharacterDirectories(charId);
			_rollingAutoCursor = 0;
			_periodicAutoSaveElapsedSec = 0.0;

			// Apply profile, deck, and fresh world/shop/dungeon state atomically
			_setPlayerProfile(cleanName, options.PlayerGender, resolvedPortrait);
			if (options.GameMode == EraWorldGameMode.Free)
				_setSelectedDeckId(resolvedDeckId);

			_selectedDeckName = resolvedDeckName;
			_safeStreamMode = options.SafeStreamMode;
			_activeSlotId = targetSlot;

			// Story Mode: materialize an isolated editable copy of the starter deck inside saves/characters/<charId>/decks/
			string storyDeckId = resolvedDeckId;
			if (options.GameMode == EraWorldGameMode.Story && _materializeStarterStoryDeck is not null)
			{
				(string matId, string matName) = _materializeStarterStoryDeck(charId, resolvedDeckId);
				if (!string.IsNullOrWhiteSpace(matId))
				{
					storyDeckId = matId;
					if (!string.IsNullOrWhiteSpace(matName))
						resolvedDeckName = matName;
				}
			}
			_activeStoryDeckId = options.GameMode == EraWorldGameMode.Story ? storyDeckId : "";
			_selectedDeckName = resolvedDeckName;

			// Notify host/backend that active character changed (switches StoryDeckWorkspace root!)
			_onActiveCharacterChanged?.Invoke(charId, _activeStoryDeckId);

			// Free mode keeps global selected deck; Story mode uses isolated story deck!
			string appliedDeckId = options.GameMode == EraWorldGameMode.Story ? storyDeckId : resolvedDeckId;
			if (options.GameMode == EraWorldGameMode.Story && _materializeStarterStoryDeck is null)
				_setSelectedDeckId(resolvedDeckId);

			_cardShop.ResetForNewGame(startCoins, startRep, $"{cleanName}的星辉卡店");
			IReadOnlyList<int>? starterCards = ResolveStarterDeckCardCodes(resolvedDeckId);
			if (starterCards is { Count: > 0 })
				_cardShop.SeedDeckCardsIntoInventory(starterCards);

			_dungeon.ResetForNewGame();
			_alterSphere?.ResetForNewGame();
			_world.ResetForNewGame(options with
			{
				PlayerName = cleanName,
				PlayerPortraitId = resolvedPortrait,
				StarterDeckId = appliedDeckId,
				StarterDeckDisplayName = resolvedDeckName,
				TargetSaveSlot = targetSlot,
			});

			DateTime now = DateTime.Now;
			var prof = ReadCharacterProfileInternal(charId) ?? new WorldCharacterProfileData
			{
				CharacterId = charId,
				CreatedAtIso = now.ToString("O"),
			};
			prof.PlayerName = cleanName;
			prof.PlayerGender = options.PlayerGender;
			prof.PlayerPortraitId = resolvedPortrait;
			prof.GameMode = options.GameMode;
			prof.LastPlayedIso = now.ToString("O");
			prof.LastPlayedText = now.ToString("yyyy-MM-dd HH:mm");
			prof.ActiveManualSlotId = targetSlot;
			prof.RollingAutoCursor = 0;
			prof.ActiveStoryDeckId = _activeStoryDeckId;
			prof.ActiveStoryDeckName = resolvedDeckName;
			WriteCharacterProfileInternal(prof);

			WorldSaveSlotMeta savedMeta = WriteSlotInternal(charId, targetSlot, isAuto: false, note: options.GameMode == EraWorldGameMode.Free ? "自由模式新开局" : "故事模式新开局");
			WriteSlotInternal(charId, LatestAutoSlotId, isAuto: true, note: "新开局自动存档");

			string modeText = options.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式";
			return new WorldSaveActionResult(
				Success: true,
				Message: $"✦ 已创建角色「{cleanName}」并开启「{modeText}」（存档位 #{targetSlot:D2} · 初始资金 {startCoins} DP）！",
				SlotMeta: savedMeta,
				Catalog: BuildCatalogInternal(charId),
				AppliedDeckId: appliedDeckId,
				AppliedSafeStreamMode: _safeStreamMode,
				AppliedCharacterId: charId,
				AppliedPortraitId: resolvedPortrait);
		}
	}

	/// <summary>Creates a brand-new manual save slot at the next available index (1, 2, ... ∞) for the active character.</summary>
	public WorldSaveActionResult CreateNewManualSlot(string note = "手动存档", bool alsoUpdateAuto = true)
	{
		lock (_sync)
		{
			EnsureCharacterProfileExists(_activeCharacterId);
			int nextSlotId = FindNextManualSlotIdInternal(_activeCharacterId);
			return SaveManualSlotInternal(_activeCharacterId, nextSlotId, alsoUpdateAuto, note);
		}
	}

	/// <summary>Saves into ANY manual slot ID (&gt;= 1, unlimited!) for the active character.</summary>
	public WorldSaveActionResult SaveManualSlot(int slotId, bool alsoUpdateAuto = true, string note = "")
	{
		if (slotId < 1)
		{
			lock (_sync)
				return new WorldSaveActionResult(false, $"无效的手动存档编号：{slotId}", null, BuildCatalogInternal());
		}

		lock (_sync)
		{
			EnsureCharacterProfileExists(_activeCharacterId);
			return SaveManualSlotInternal(_activeCharacterId, slotId, alsoUpdateAuto, note);
		}
	}

	/// <summary>Backwards-compatible slot save (supports unlimited manual slot IDs &gt;= 1, plus legacy auto IDs).</summary>
	public WorldSaveActionResult SaveToSlot(int slotId, bool alsoUpdateAuto99 = true, string note = "")
	{
		if (slotId < 1)
		{
			lock (_sync)
				return new WorldSaveActionResult(false, $"无效的存档槽位编号：{slotId}", null, BuildCatalogInternal());
		}

		lock (_sync)
		{
			EnsureCharacterProfileExists(_activeCharacterId);
			bool isLegacyAuto = slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount);
			if (!isLegacyAuto)
				return SaveManualSlotInternal(_activeCharacterId, slotId, alsoUpdateAuto99, note);

			WorldSaveSlotMeta meta = WriteSlotInternal(_activeCharacterId, slotId, isAuto: true, string.IsNullOrWhiteSpace(note) ? "自动存档" : note);
			_periodicAutoSaveElapsedSec = 0.0;
			return new WorldSaveActionResult(
				Success: true,
				Message: $"💾 已保存至【{meta.Label}】（第 {meta.Day} 日 {meta.ClockText} · {meta.LocationLabel}）。",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(_activeCharacterId),
				AppliedDeckId: meta.StarterDeckId,
				AppliedSafeStreamMode: _safeStreamMode,
				AppliedCharacterId: _activeCharacterId,
				AppliedPortraitId: meta.PlayerPortraitId);
		}
	}

	private WorldSaveActionResult SaveManualSlotInternal(string charId, int slotId, bool alsoUpdateAuto, string note)
	{
		_activeSlotId = slotId;
		_periodicAutoSaveElapsedSec = 0.0;
		string cleanNote = string.IsNullOrWhiteSpace(note) ? "手动存档" : note.Trim();
		WorldSaveSlotMeta meta = WriteSlotInternal(charId, slotId, isAuto: false, cleanNote);
		if (alsoUpdateAuto)
			WriteSlotInternal(charId, LatestAutoSlotId, isAuto: true, $"同步自存档 #{slotId:D2}");

		UpdateCharacterProfileAfterSave(charId, slotId, isAuto: false);
		return new WorldSaveActionResult(
			Success: true,
			Message: $"💾 已保存至【{meta.Label}】（第 {meta.Day} 日 {meta.ClockText} · {meta.LocationLabel}）。",
			SlotMeta: meta,
			Catalog: BuildCatalogInternal(charId),
			AppliedDeckId: meta.StarterDeckId,
			AppliedSafeStreamMode: _safeStreamMode,
			AppliedCharacterId: charId,
			AppliedPortraitId: meta.PlayerPortraitId);
	}

	public WorldSaveActionResult PerformAutoSave(string reason = "自动存档")
	{
		lock (_sync)
		{
			return PerformAutoSaveInternal(reason);
		}
	}

	private WorldSaveActionResult PerformAutoSaveInternal(string reason)
	{
		EnsureCharacterProfileExists(_activeCharacterId);
		_periodicAutoSaveElapsedSec = 0.0;

		WorldSaveSlotMeta latest = WriteSlotInternal(_activeCharacterId, LatestAutoSlotId, isAuto: true, reason);
		int rollingSlot = AutoSlotBase + (_rollingAutoCursor % AutoRollingSlotCount);
		_rollingAutoCursor = (_rollingAutoCursor + 1) % AutoRollingSlotCount;
		WriteSlotInternal(_activeCharacterId, rollingSlot, isAuto: true, reason);

		UpdateCharacterProfileAfterSave(_activeCharacterId, _activeSlotId, isAuto: true);
		return new WorldSaveActionResult(
			Success: true,
			Message: $"自动存档已更新（#AUTO & A{rollingSlot - AutoSlotBase + 1:D2}，最多保留 {MaxAutoSaveCount} 份）。",
			SlotMeta: latest,
			Catalog: BuildCatalogInternal(_activeCharacterId),
			AppliedDeckId: latest.StarterDeckId,
			AppliedSafeStreamMode: _safeStreamMode,
			AppliedCharacterId: _activeCharacterId,
			AppliedPortraitId: latest.PlayerPortraitId);
	}

	public WorldSaveActionResult LoadFromSlot(int slotId) =>
		LoadSlotInternal(null, slotId, forceManual: false);

	public WorldSaveActionResult LoadManualSlot(string characterId, int slotId) =>
		LoadSlotInternal(characterId, slotId, forceManual: true);

	public WorldSaveActionResult LoadAutoSlot(string characterId, int autoSlotId) =>
		LoadSlotInternal(characterId, autoSlotId, forceManual: false, forceAuto: true);

	private WorldSaveActionResult LoadSlotInternal(string? characterId, int slotId, bool forceManual, bool forceAuto = false)
	{
		lock (_sync)
		{
			string charId = NormalizeCharacterId(characterId ?? _activeCharacterId);
			bool isAuto = forceAuto || (!forceManual && (slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount)));

			WorldSaveSlotBundle? bundle = ReadSlotBundleInternal(charId, slotId, isAuto);
			if (bundle is null)
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 为空或无法读取。", null, BuildCatalogInternal(charId));

			_activeCharacterId = charId;
			string portraitId = !string.IsNullOrWhiteSpace(bundle.PlayerPortraitId)
				? bundle.PlayerPortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(bundle.PlayerGender);

			_setPlayerProfile(bundle.PlayerName, bundle.PlayerGender, portraitId);

			// Restore isolated Story Mode decks atomically if present in the save bundle
			if (bundle.GameMode == EraWorldGameMode.Story)
			{
				RestoreStoryDeckFilesInternal(charId, bundle.StoryDeckFiles);
				_activeStoryDeckId = !string.IsNullOrWhiteSpace(bundle.StoryActiveDeckId)
					? bundle.StoryActiveDeckId
					: bundle.SelectedPlayerDeckId;
				_onActiveCharacterChanged?.Invoke(charId, _activeStoryDeckId);
				if (_materializeStarterStoryDeck is null && !string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckId))
					_setSelectedDeckId(bundle.SelectedPlayerDeckId);
			}
			else
			{
				_activeStoryDeckId = "";
				_onActiveCharacterChanged?.Invoke(charId, null);
				if (!string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckId))
					_setSelectedDeckId(bundle.SelectedPlayerDeckId);
			}

			_selectedDeckName = string.IsNullOrWhiteSpace(bundle.SelectedPlayerDeckName) ? bundle.SelectedPlayerDeckId : bundle.SelectedPlayerDeckName;
			_safeStreamMode = bundle.SafeStreamMode;
			_periodicAutoSaveElapsedSec = 0.0;

			_cardShop.ImportSaveData(bundle.ShopState);
			_dungeon.ImportSaveData(bundle.DungeonState);
			_alterSphere?.ImportSaveData(bundle.AlterSphereState);
			_world.ImportSaveData(bundle.WorldState);

			if (!isAuto && slotId >= 1)
				_activeSlotId = slotId;
			else if (bundle.WorldState.ActiveSaveSlotId >= 1)
				_activeSlotId = bundle.WorldState.ActiveSaveSlotId;

			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(charId);
			if (prof is not null)
			{
				_rollingAutoCursor = Math.Clamp(prof.RollingAutoCursor, 0, AutoRollingSlotCount - 1);
				prof.PlayerName = bundle.PlayerName;
				prof.PlayerGender = bundle.PlayerGender;
				prof.PlayerPortraitId = portraitId;
				prof.ActiveManualSlotId = _activeSlotId;
				prof.ActiveStoryDeckId = _activeStoryDeckId;
				prof.LastPlayedIso = DateTime.Now.ToString("O");
				prof.LastPlayedText = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
				WriteCharacterProfileInternal(prof);
			}

			string appliedDeck = bundle.GameMode == EraWorldGameMode.Story && !string.IsNullOrWhiteSpace(_activeStoryDeckId)
				? _activeStoryDeckId
				: bundle.SelectedPlayerDeckId;

			WorldSaveSlotMeta meta = BuildMetaFromBundle(bundle, charId);
			return new WorldSaveActionResult(
				Success: true,
				Message: $"▶ 已读取【{meta.PlayerName} · {meta.Label}】：第 {meta.Day} 日 ({meta.Weekday}) {meta.ClockText} · {meta.LocationLabel}",
				SlotMeta: meta,
				Catalog: BuildCatalogInternal(charId),
				AppliedDeckId: appliedDeck,
				AppliedSafeStreamMode: bundle.SafeStreamMode,
				AppliedCharacterId: charId,
				AppliedPortraitId: portraitId);
		}
	}

	/// <summary>Loads the globally most recent save across ALL characters (or a specific character if provided).</summary>
	public WorldSaveActionResult QuickContinueLatest(string? characterId = null)
	{
		lock (_sync)
		{
			if (!string.IsNullOrWhiteSpace(characterId))
			{
				WorldSaveSlotCatalog charCat = BuildCatalogInternal(characterId);
				if (charCat.LatestSlot is null || !charCat.LatestSlot.Exists)
					return new WorldSaveActionResult(false, "该角色尚无已保存的世界存档。", null, charCat);
				return LoadSlotInternal(characterId, charCat.LatestSlot.SlotId, forceManual: !charCat.LatestSlot.IsAutoSlot, forceAuto: charCat.LatestSlot.IsAutoSlot);
			}

			IReadOnlyList<WorldCharacterProfileSummary> chars = BuildCharacterSummariesInternal();
			WorldCharacterProfileSummary? newestChar = chars.FirstOrDefault(static c => c.LatestSlot is { Exists: true });
			if (newestChar?.LatestSlot is not { Exists: true } bestSlot)
			{
				WorldSaveSlotCatalog empty = BuildCatalogInternal();
				return new WorldSaveActionResult(false, "当前尚无已保存的世界存档，请先点击「开始新游戏」创建角色与旅程。", null, empty);
			}

			return LoadSlotInternal(newestChar.CharacterId, bestSlot.SlotId, forceManual: !bestSlot.IsAutoSlot, forceAuto: bestSlot.IsAutoSlot);
		}
	}

	public WorldSaveActionResult DeleteSlot(int slotId) =>
		DeleteSlotInternal(null, slotId, forceManual: false);

	public WorldSaveActionResult DeleteManualSlot(string characterId, int slotId) =>
		DeleteSlotInternal(characterId, slotId, forceManual: true);

	public WorldSaveActionResult DeleteAutoSlot(string characterId, int autoSlotId) =>
		DeleteSlotInternal(characterId, autoSlotId, forceManual: false, forceAuto: true);

	private WorldSaveActionResult DeleteSlotInternal(string? characterId, int slotId, bool forceManual, bool forceAuto = false)
	{
		lock (_sync)
		{
			string charId = NormalizeCharacterId(characterId ?? _activeCharacterId);
			bool isAuto = forceAuto || (!forceManual && (slotId == LatestAutoSlotId || (slotId >= AutoSlotBase && slotId < AutoSlotBase + AutoRollingSlotCount)));
			string path = GetSlotPath(charId, slotId, isAuto);
			if (!File.Exists(path))
				return new WorldSaveActionResult(false, $"存档位 #{slotId:D2} 本身为空。", null, BuildCatalogInternal(charId));

			try
			{
				File.Delete(path);
			}
			catch (Exception ex)
			{
				return new WorldSaveActionResult(false, $"删除存档位 #{slotId:D2} 失败：{ex.Message}", null, BuildCatalogInternal(charId));
			}

			return new WorldSaveActionResult(
				Success: true,
				Message: $"🗑 已清空存档位 #{slotId:D2}。",
				SlotMeta: null,
				Catalog: BuildCatalogInternal(charId));
		}
	}

	/// <summary>Deletes an entire Character Profile (including its manual saves, auto saves, and isolated story decks).</summary>
	public WorldSaveActionResult DeleteCharacterProfile(string characterId)
	{
		lock (_sync)
		{
			string charId = NormalizeCharacterId(characterId);
			string dir = GetCharacterDir(charId);
			if (!Directory.Exists(dir))
				return new WorldSaveActionResult(false, "未找到该角色存档目录。", null, BuildCatalogInternal());

			string dispName = ReadCharacterProfileInternal(charId)?.PlayerName ?? charId;
			try
			{
				Directory.Delete(dir, recursive: true);
			}
			catch (Exception ex)
			{
				return new WorldSaveActionResult(false, $"删除角色存档「{dispName}」失败：{ex.Message}", null, BuildCatalogInternal());
			}

			IReadOnlyList<WorldCharacterProfileSummary> remaining = BuildCharacterSummariesInternal();
			if (string.Equals(_activeCharacterId, charId, StringComparison.OrdinalIgnoreCase))
			{
				_activeCharacterId = remaining.FirstOrDefault()?.CharacterId ?? DefaultCharacterId;
				_activeSlotId = 1;
				_activeStoryDeckId = "";
				_onActiveCharacterChanged?.Invoke(_activeCharacterId, null);
			}

			return new WorldSaveActionResult(
				Success: true,
				Message: $"🗑 已删除角色存档「{dispName}」及其全部手动/自动存档。",
				SlotMeta: null,
				Catalog: BuildCatalogInternal(remaining.FirstOrDefault()?.CharacterId));
		}
	}

	// =========================================================================
	// Migration & Disk Internals
	// =========================================================================

	private void EnsureLegacyWorldMigrated()
	{
		try
		{
			Directory.CreateDirectory(_charactersRootDir);

			bool hasAnyCharacterDir = Directory.EnumerateDirectories(_charactersRootDir).Any();
			if (hasAnyCharacterDir)
				return;

			// 1. Migrate legacy world_slots/*.json into saves/characters/char_default/
			if (Directory.Exists(_legacySlotsDir))
			{
				string[] legacyFiles = Directory.GetFiles(_legacySlotsDir, "slot_*.json");
				if (legacyFiles.Length > 0)
				{
					EnsureCharacterDirectories(DefaultCharacterId);
					WorldSaveSlotBundle? latestBundle = null;
					DateTime latestDt = DateTime.MinValue;

					foreach (string file in legacyFiles)
					{
						try
						{
							string json = File.ReadAllText(file);
							WorldSaveSlotBundle? b = JsonSerializer.Deserialize<WorldSaveSlotBundle>(json, s_jsonOptions);
							if (b is null) continue;

							b.CharacterId = DefaultCharacterId;
							if (string.IsNullOrWhiteSpace(b.PlayerPortraitId))
								b.PlayerPortraitId = PlayerPortraitCatalog.ResolveDefaultPortraitId(b.PlayerGender);

							bool isAuto = b.IsAutoSlot;
							int slotId = b.SlotId;
							if (isAuto && slotId == 99) slotId = LatestAutoSlotId;
							else if (isAuto && slotId is >= 51 and <= 59) slotId = AutoSlotBase + (slotId - 51);
							b.SlotId = slotId;

							string dest = GetSlotPath(DefaultCharacterId, slotId, isAuto);
							File.WriteAllText(dest, JsonSerializer.Serialize(b, s_jsonOptions));

							DateTime dt = DateTime.TryParse(b.SavedAtIso, out DateTime parsed) ? parsed : DateTime.MinValue;
							if (latestBundle is null || dt > latestDt)
							{
								latestBundle = b;
								latestDt = dt;
							}
						}
						catch
						{
						}
					}

					if (latestBundle is not null)
					{
						var prof = new WorldCharacterProfileData
						{
							CharacterId = DefaultCharacterId,
							PlayerName = latestBundle.PlayerName,
							PlayerGender = latestBundle.PlayerGender,
							PlayerPortraitId = latestBundle.PlayerPortraitId,
							GameMode = latestBundle.GameMode,
							CreatedAtIso = latestBundle.SavedAtIso,
							LastPlayedIso = latestBundle.SavedAtIso,
							LastPlayedText = latestBundle.SavedAtText,
							ActiveManualSlotId = Math.Max(1, latestBundle.WorldState.ActiveSaveSlotId),
						};
						WriteCharacterProfileInternal(prof);
						return;
					}
				}
			}

			// 2. Migrate single-file legacy era_rpg_world.json into char_default/#AUTO
			if (_world.HasExistingWorldSaveFile())
			{
				EnsureCharacterProfileExists(DefaultCharacterId);
				WriteSlotInternal(DefaultCharacterId, LatestAutoSlotId, isAuto: true, note: "自动迁移既有星辉城进度");
			}
		}
		catch
		{
		}
	}

	private void LoadMostRecentCharacterStateOnStartup()
	{
		try
		{
			IReadOnlyList<WorldCharacterProfileSummary> chars = BuildCharacterSummariesInternal();
			if (chars.Count == 0)
				return;
			WorldCharacterProfileSummary top = chars[0];
			_activeCharacterId = top.CharacterId;
			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(top.CharacterId);
			if (prof is not null)
			{
				_activeSlotId = Math.Max(1, prof.ActiveManualSlotId);
				_rollingAutoCursor = Math.Clamp(prof.RollingAutoCursor, 0, AutoRollingSlotCount - 1);
				_activeStoryDeckId = prof.ActiveStoryDeckId ?? "";
				if (!string.IsNullOrWhiteSpace(prof.ActiveStoryDeckName))
					_selectedDeckName = prof.ActiveStoryDeckName;
			}
		}
		catch
		{
		}
	}

	private IReadOnlyList<int>? ResolveStarterDeckCardCodes(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;

		IReadOnlyList<int>? customResolved = _resolveDeckCardCodes?.Invoke(deckId);
		if (customResolved is { Count: > 0 })
			return customResolved;

		EraGameContentSnapshot snap = EraGameContentRegistry.GetOrLoadDefault();
		EraStarterDeckDef? ercDeck = snap.StarterDecks.FirstOrDefault(d =>
			string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase));
		if (ercDeck is null)
			return null;

		var all = new List<int>(ercDeck.MainCardCodes.Count + ercDeck.ExtraCardCodes.Count + ercDeck.SideCardCodes.Count);
		all.AddRange(ercDeck.MainCardCodes);
		all.AddRange(ercDeck.ExtraCardCodes);
		all.AddRange(ercDeck.SideCardCodes);
		return all;
	}

	private WorldSaveSlotMeta WriteSlotInternal(string charId, int slotId, bool isAuto, string note)
	{
		EnsureCharacterDirectories(charId);
		EraPlayerProfile profile = _getPlayerProfile();
		string portraitId = !string.IsNullOrWhiteSpace(profile.PortraitId)
			? profile.PortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(profile.Gender);

		EraRpgSaveData worldData = _world.ExportSaveDataCopy();
		worldData.ActiveSaveSlotId = isAuto ? _activeSlotId : slotId;
		PlayerCardShopSaveData shopData = _cardShop.ExportSaveDataCopy();
		RoguelikeDungeonSaveData dungeonData = _dungeon.ExportSaveDataCopy();

		string deckId = worldData.GameMode == EraWorldGameMode.Story && !string.IsNullOrWhiteSpace(_activeStoryDeckId)
			? _activeStoryDeckId
			: _getSelectedDeckId();
		if (string.IsNullOrWhiteSpace(deckId))
			deckId = "builtin:ego_resonance";

		Dictionary<string, string>? storyDeckFiles = worldData.GameMode == EraWorldGameMode.Story
			? SnapshotStoryDeckFilesInternal(charId)
			: null;

		DateTime now = DateTime.Now;
		var bundle = new WorldSaveSlotBundle
		{
			SchemaVersion = 2,
			CharacterId = charId,
			SlotId = slotId,
			IsAutoSlot = isAuto,
			SavedAtIso = now.ToString("O"),
			SavedAtText = now.ToString("yyyy-MM-dd HH:mm"),
			Note = note,
			PlayerName = profile.Name,
			PlayerGender = profile.Gender,
			PlayerPortraitId = portraitId,
			SelectedPlayerDeckId = deckId,
			SelectedPlayerDeckName = string.IsNullOrWhiteSpace(_selectedDeckName) ? deckId : _selectedDeckName,
			StoryActiveDeckId = _activeStoryDeckId,
			StoryDeckFiles = storyDeckFiles,
			GameMode = worldData.GameMode,
			AutoGenericKojo = worldData.AutoGenericKojo,
			SafeStreamMode = _safeStreamMode,
			WorldState = worldData,
			ShopState = shopData,
			DungeonState = dungeonData,
			AlterSphereState = _alterSphere?.ExportSaveData(),
		};

		try
		{
			string path = GetSlotPath(charId, slotId, isAuto);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, JsonSerializer.Serialize(bundle, s_jsonOptions));
		}
		catch
		{
		}

		return BuildMetaFromBundle(bundle, charId);
	}

	private Dictionary<string, string> SnapshotStoryDeckFilesInternal(string charId)
	{
		var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string decksDir = Path.Combine(GetCharacterDir(charId), "decks");
		if (!Directory.Exists(decksDir))
			return map;
		try
		{
			foreach (string file in Directory.EnumerateFiles(decksDir, "*.ydk", SearchOption.AllDirectories))
			{
				string rel = Path.GetRelativePath(decksDir, file).Replace('\\', '/');
				map[rel] = File.ReadAllText(file);
			}
		}
		catch
		{
		}
		return map;
	}

	private void RestoreStoryDeckFilesInternal(string charId, Dictionary<string, string>? deckFiles)
	{
		if (deckFiles is null)
			return;
		string decksDir = Path.Combine(GetCharacterDir(charId), "decks");
		try
		{
			if (Directory.Exists(decksDir))
			{
				foreach (string existing in Directory.EnumerateFiles(decksDir, "*.ydk", SearchOption.AllDirectories))
					File.Delete(existing);
			}
			Directory.CreateDirectory(decksDir);
			foreach ((string rel, string content) in deckFiles)
			{
				if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..", StringComparison.Ordinal))
					continue;
				string dest = Path.Combine(decksDir, rel.Replace('/', Path.DirectorySeparatorChar));
				Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
				File.WriteAllText(dest, content);
			}
		}
		catch
		{
		}
	}

	private WorldSaveSlotCatalog BuildCatalogInternal(string? viewedCharacterId = null)
	{
		IReadOnlyList<WorldCharacterProfileSummary> characters = BuildCharacterSummariesInternal();
		string resolvedViewChar = !string.IsNullOrWhiteSpace(viewedCharacterId)
			? NormalizeCharacterId(viewedCharacterId)
			: (characters.Any(c => string.Equals(c.CharacterId, _activeCharacterId, StringComparison.OrdinalIgnoreCase))
				? _activeCharacterId
				: (characters.FirstOrDefault()?.CharacterId ?? _activeCharacterId));

		(List<WorldSaveSlotMeta> existingManual, List<WorldSaveSlotMeta> auto, WorldSaveSlotMeta? charLatest, int highestManualId) =
			ScanCharacterSlotsInternal(resolvedViewChar);

		// Dynamic unlimited manual slots: always exposes at least ManualSlotCount (100) for legacy paged compatibility,
		// and seamlessly expands to highestManualId whenever players save beyond slot 100!
		int paddedCount = Math.Max(ManualSlotCount, highestManualId);
		var manualById = new Dictionary<int, WorldSaveSlotMeta>(existingManual.Count);
		foreach (WorldSaveSlotMeta m in existingManual)
			manualById[m.SlotId] = m;

		var paddedManual = new List<WorldSaveSlotMeta>(paddedCount);
		for (int id = 1; id <= paddedCount; id++)
		{
			paddedManual.Add(manualById.TryGetValue(id, out WorldSaveSlotMeta? found)
				? found
				: BuildEmptyMeta(id, isAuto: false, resolvedViewChar));
		}

		// Latest slot across ALL characters if viewedCharacterId wasn't explicitly pinned and current char has none
		WorldSaveSlotMeta? effectiveLatest = charLatest;
		if (effectiveLatest is null && string.IsNullOrWhiteSpace(viewedCharacterId))
			effectiveLatest = characters.FirstOrDefault(static c => c.LatestSlot is { Exists: true })?.LatestSlot;

		bool hasAny = effectiveLatest is not null || characters.Any(static c => c.LatestSlot is { Exists: true });
		int nextSlotId = highestManualId + 1;
		int secsLeft = Math.Max(0, (int)Math.Ceiling(PeriodicAutoSaveIntervalSeconds - _periodicAutoSaveElapsedSec));

		return new WorldSaveSlotCatalog(
			ManualSlots: paddedManual,
			AutoSlots: auto,
			LatestSlot: effectiveLatest,
			ActiveSlotId: _activeSlotId,
			HasAnySave: hasAny,
			Characters: characters,
			ActiveCharacterId: _activeCharacterId,
			ViewedCharacterId: resolvedViewChar,
			ExistingManualSlots: existingManual,
			NextManualSlotId: nextSlotId,
			SecondsUntilNextAutoSave: secsLeft);
	}

	private IReadOnlyList<WorldCharacterProfileSummary> BuildCharacterSummariesInternal()
	{
		var list = new List<WorldCharacterProfileSummary>();
		if (!Directory.Exists(_charactersRootDir))
			return list;

		foreach (string dir in Directory.EnumerateDirectories(_charactersRootDir))
		{
			string charId = Path.GetFileName(dir);
			if (string.IsNullOrWhiteSpace(charId) || charId.StartsWith('.'))
				continue;

			WorldCharacterProfileData? prof = ReadCharacterProfileInternal(charId);
			(List<WorldSaveSlotMeta> existingManual, List<WorldSaveSlotMeta> auto, WorldSaveSlotMeta? latest, _) = ScanCharacterSlotsInternal(charId);
			int autoCount = auto.Count(static a => a.Exists);
			if (prof is null && existingManual.Count == 0 && autoCount == 0)
				continue;

			string name = latest?.PlayerName ?? prof?.PlayerName ?? EraGenderRules.DefaultPlayerName;
			EraGender gender = prof?.PlayerGender ?? EraGenderRules.DefaultPlayerGender;
			if (latest is not null && !string.IsNullOrWhiteSpace(latest.PlayerGenderLabel))
				gender = EraGenderRules.Parse(latest.PlayerGenderLabel, gender);
			string portraitId = !string.IsNullOrWhiteSpace(latest?.PlayerPortraitId)
				? latest.PlayerPortraitId
				: (!string.IsNullOrWhiteSpace(prof?.PlayerPortraitId)
					? prof.PlayerPortraitId
					: PlayerPortraitCatalog.ResolveDefaultPortraitId(gender));

			EraWorldGameMode mode = latest?.GameMode ?? prof?.GameMode ?? EraWorldGameMode.Story;
			string lastIso = prof?.LastPlayedIso ?? "";
			string lastTxt = latest?.SavedAtText ?? prof?.LastPlayedText ?? "----";
			if (latest is not null)
			{
				WorldSaveSlotBundle? lb = ReadSlotBundleInternal(charId, latest.SlotId, latest.IsAutoSlot);
				if (lb is not null && !string.IsNullOrWhiteSpace(lb.SavedAtIso))
					lastIso = lb.SavedAtIso;
			}

			list.Add(new WorldCharacterProfileSummary(
				CharacterId: charId,
				PlayerName: name,
				PlayerGender: gender,
				PlayerGenderLabel: gender.ToDisplayName(),
				PlayerPortraitId: portraitId,
				GameMode: mode,
				GameModeLabel: mode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
				Day: latest?.Day ?? 1,
				Weekday: latest?.Weekday ?? "周一",
				ClockText: latest?.ClockText ?? "08:00",
				LocationLabel: latest?.LocationLabel ?? "星辉主城",
				DpCoins: latest?.DpCoins ?? 0,
				Reputation: latest?.Reputation ?? 0,
				UnlockedSpiritCount: latest?.UnlockedSpiritCount ?? 0,
				TotalSpiritCount: latest?.TotalSpiritCount ?? 4,
				TowerBestFloor: latest?.TowerBestFloor ?? 0,
				ActiveDeckName: latest?.StarterDeckName ?? prof?.ActiveStoryDeckName ?? "Ego · 自我共鸣",
				ManualSaveCount: existingManual.Count,
				AutoSaveCount: autoCount,
				LastPlayedText: lastTxt,
				LastPlayedIso: lastIso,
				IsActiveCharacter: string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase),
				LatestSlot: latest));
		}

		list.Sort(static (a, b) =>
		{
			DateTime ta = DateTime.TryParse(a.LastPlayedIso, out DateTime pa) ? pa : DateTime.MinValue;
			DateTime tb = DateTime.TryParse(b.LastPlayedIso, out DateTime pb) ? pb : DateTime.MinValue;
			int cmp = tb.CompareTo(ta);
			return cmp != 0 ? cmp : string.Compare(a.CharacterId, b.CharacterId, StringComparison.OrdinalIgnoreCase);
		});

		return list;
	}

	private (List<WorldSaveSlotMeta> ExistingManual, List<WorldSaveSlotMeta> AutoSlots, WorldSaveSlotMeta? Latest, int HighestManualId)
		ScanCharacterSlotsInternal(string charId)
	{
		var existingManual = new List<WorldSaveSlotMeta>();
		var auto = new List<WorldSaveSlotMeta>(MaxAutoSaveCount);
		WorldSaveSlotMeta? latest = null;
		DateTime latestTime = DateTime.MinValue;
		int highestManualId = 0;

		void TrackLatest(WorldSaveSlotBundle? b, WorldSaveSlotMeta m)
		{
			if (!m.Exists || b is null)
				return;
			DateTime dt = DateTime.TryParse(b.SavedAtIso, out DateTime parsed) ? parsed : DateTime.MinValue;
			if (latest is null || dt > latestTime || (dt == latestTime && m.SlotId == LatestAutoSlotId))
			{
				latest = m;
				latestTime = dt;
			}
		}

		// 1. Scan ALL manual save files dynamically (unlimited!)
		string manualDir = Path.Combine(GetCharacterDir(charId), "manual");
		if (Directory.Exists(manualDir))
		{
			try
			{
				foreach (string file in Directory.EnumerateFiles(manualDir, "slot_*.json"))
				{
					WorldSaveSlotBundle? b = ReadBundleFromPath(file);
					if (b is null || b.SlotId < 1)
						continue;
					WorldSaveSlotMeta m = BuildMetaFromBundle(b, charId);
					existingManual.Add(m);
					if (b.SlotId > highestManualId)
						highestManualId = b.SlotId;
					TrackLatest(b, m);
				}
			}
			catch
			{
			}
		}
		existingManual.Sort(static (a, b) => a.SlotId.CompareTo(b.SlotId));

		// 2. Strictly max 10 auto-saves (#AUTO + A01..A09)
		WorldSaveSlotBundle? autoLatest = ReadSlotBundleInternal(charId, LatestAutoSlotId, isAuto: true);
		WorldSaveSlotMeta autoLatestMeta = autoLatest is not null
			? BuildMetaFromBundle(autoLatest, charId)
			: BuildEmptyMeta(LatestAutoSlotId, isAuto: true, charId);
		auto.Add(autoLatestMeta);
		TrackLatest(autoLatest, autoLatestMeta);

		for (int i = 0; i < AutoRollingSlotCount; i++)
		{
			int id = AutoSlotBase + i;
			WorldSaveSlotBundle? b = ReadSlotBundleInternal(charId, id, isAuto: true);
			WorldSaveSlotMeta m = b is not null
				? BuildMetaFromBundle(b, charId)
				: BuildEmptyMeta(id, isAuto: true, charId);
			auto.Add(m);
			TrackLatest(b, m);
		}

		return (existingManual, auto, latest, highestManualId);
	}

	private int FindNextManualSlotIdInternal(string charId)
	{
		int highest = 0;
		string manualDir = Path.Combine(GetCharacterDir(charId), "manual");
		if (Directory.Exists(manualDir))
		{
			try
			{
				foreach (string file in Directory.EnumerateFiles(manualDir, "slot_*.json"))
				{
					string stem = Path.GetFileNameWithoutExtension(file);
					if (stem.StartsWith("slot_", StringComparison.OrdinalIgnoreCase) &&
						int.TryParse(stem[5..], out int parsed) && parsed > highest)
					{
						highest = parsed;
					}
				}
			}
			catch
			{
			}
		}
		return highest + 1;
	}

	private void EnsureCharacterDirectories(string charId)
	{
		string root = GetCharacterDir(charId);
		Directory.CreateDirectory(Path.Combine(root, "manual"));
		Directory.CreateDirectory(Path.Combine(root, "auto"));
		Directory.CreateDirectory(Path.Combine(root, "decks"));
	}

	private void EnsureCharacterProfileExists(string charId)
	{
		EnsureCharacterDirectories(charId);
		if (ReadCharacterProfileInternal(charId) is not null)
			return;

		EraPlayerProfile p = _getPlayerProfile();
		DateTime now = DateTime.Now;
		WriteCharacterProfileInternal(new WorldCharacterProfileData
		{
			CharacterId = charId,
			PlayerName = p.Name,
			PlayerGender = p.Gender,
			PlayerPortraitId = !string.IsNullOrWhiteSpace(p.PortraitId)
				? p.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(p.Gender),
			GameMode = _world.CurrentGameMode,
			CreatedAtIso = now.ToString("O"),
			LastPlayedIso = now.ToString("O"),
			LastPlayedText = now.ToString("yyyy-MM-dd HH:mm"),
			ActiveManualSlotId = _activeSlotId,
			RollingAutoCursor = _rollingAutoCursor,
			ActiveStoryDeckId = _activeStoryDeckId,
			ActiveStoryDeckName = _selectedDeckName,
		});
	}

	private void UpdateCharacterProfileAfterSave(string charId, int activeManualSlotId, bool isAuto)
	{
		EraPlayerProfile p = _getPlayerProfile();
		DateTime now = DateTime.Now;
		WorldCharacterProfileData prof = ReadCharacterProfileInternal(charId) ?? new WorldCharacterProfileData
		{
			CharacterId = charId,
			CreatedAtIso = now.ToString("O"),
		};
		prof.PlayerName = p.Name;
		prof.PlayerGender = p.Gender;
		prof.PlayerPortraitId = !string.IsNullOrWhiteSpace(p.PortraitId)
			? p.PortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(p.Gender);
		prof.GameMode = _world.CurrentGameMode;
		prof.LastPlayedIso = now.ToString("O");
		prof.LastPlayedText = now.ToString("yyyy-MM-dd HH:mm");
		if (!isAuto && activeManualSlotId >= 1)
			prof.ActiveManualSlotId = activeManualSlotId;
		prof.RollingAutoCursor = _rollingAutoCursor;
		prof.ActiveStoryDeckId = _activeStoryDeckId;
		prof.ActiveStoryDeckName = _selectedDeckName;
		WriteCharacterProfileInternal(prof);
	}

	private WorldCharacterProfileData? ReadCharacterProfileInternal(string charId)
	{
		string path = Path.Combine(GetCharacterDir(charId), "profile.json");
		if (!File.Exists(path))
			return null;
		try
		{
			return JsonSerializer.Deserialize<WorldCharacterProfileData>(File.ReadAllText(path), s_jsonOptions);
		}
		catch
		{
			return null;
		}
	}

	private void WriteCharacterProfileInternal(WorldCharacterProfileData prof)
	{
		try
		{
			string dir = GetCharacterDir(prof.CharacterId);
			Directory.CreateDirectory(dir);
			File.WriteAllText(Path.Combine(dir, "profile.json"), JsonSerializer.Serialize(prof, s_jsonOptions));
		}
		catch
		{
		}
	}

	private WorldSaveSlotBundle? ReadSlotBundleInternal(string charId, int slotId, bool isAuto) =>
		ReadBundleFromPath(GetSlotPath(charId, slotId, isAuto));

	private static WorldSaveSlotBundle? ReadBundleFromPath(string path)
	{
		if (!File.Exists(path))
			return null;
		try
		{
			return JsonSerializer.Deserialize<WorldSaveSlotBundle>(File.ReadAllText(path), s_jsonOptions);
		}
		catch
		{
			return null;
		}
	}

	private WorldSaveSlotMeta BuildMetaFromBundle(WorldSaveSlotBundle b, string charId)
	{
		int day = Math.Max(1, b.WorldState.Day);
		string[] weekdays = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];
		string weekday = weekdays[(day - 1) % weekdays.Length];
		int hh = (b.WorldState.MinuteOfDay / 60) % 24;
		int mm = b.WorldState.MinuteOfDay % 60;
		string clock = $"{hh:D2}:{mm:D2}";

		RpgRoomDef? room = _world.Rooms.FirstOrDefault(r => string.Equals(r.Id, b.WorldState.CurrentRoomId, StringComparison.Ordinal));
		RpgDistrictDef? dist = room is not null
			? _world.Districts.FirstOrDefault(d => string.Equals(d.Id, room.DistrictId, StringComparison.Ordinal))
			: null;
		string loc = dist is not null && room is not null ? $"{dist.Name} · {room.Name}" : "星辉城区 · 星辉决斗大厅";

		int totalSpirits = b.WorldState.Npcs.Count(static n => n.IsCardSpirit);
		int unlockedSpirits = b.WorldState.Npcs.Count(static n => n.IsCardSpirit && n.IsUnlocked);
		string portraitId = !string.IsNullOrWhiteSpace(b.PlayerPortraitId)
			? b.PlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(b.PlayerGender);

		return new WorldSaveSlotMeta(
			SlotId: b.SlotId,
			IsAutoSlot: b.IsAutoSlot,
			Exists: true,
			Label: FormatSlotLabel(b.SlotId, b.IsAutoSlot),
			SavedAtText: b.SavedAtText,
			PlayerName: string.IsNullOrWhiteSpace(b.PlayerName) ? EraGenderRules.DefaultPlayerName : b.PlayerName,
			PlayerGenderLabel: b.PlayerGender.ToDisplayName(),
			GameMode: b.GameMode,
			GameModeLabel: b.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
			Day: day,
			Weekday: weekday,
			ClockText: clock,
			LocationLabel: loc,
			DpCoins: b.ShopState.Coins,
			Reputation: b.ShopState.Reputation,
			DuelsWon: b.WorldState.TotalDuelsWon,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: Math.Max(totalSpirits, unlockedSpirits),
			StarterDeckId: b.SelectedPlayerDeckId,
			StarterDeckName: string.IsNullOrWhiteSpace(b.SelectedPlayerDeckName) ? b.SelectedPlayerDeckId : b.SelectedPlayerDeckName,
			TowerBestFloor: b.DungeonState.BestFloorReached,
			IsActiveSlot: !b.IsAutoSlot && string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase) && b.SlotId == _activeSlotId,
			Note: b.Note,
			CharacterId: charId,
			PlayerPortraitId: portraitId);
	}

	private WorldSaveSlotMeta BuildEmptyMeta(int slotId, bool isAuto, string charId) => new(
		SlotId: slotId,
		IsAutoSlot: isAuto,
		Exists: false,
		Label: FormatSlotLabel(slotId, isAuto),
		SavedAtText: "----",
		PlayerName: "",
		PlayerGenderLabel: "",
		GameMode: EraWorldGameMode.Story,
		GameModeLabel: "",
		Day: 0,
		Weekday: "",
		ClockText: "",
		LocationLabel: "空存档位",
		DpCoins: 0,
		Reputation: 0,
		DuelsWon: 0,
		UnlockedSpiritCount: 0,
		TotalSpiritCount: 0,
		StarterDeckId: "",
		StarterDeckName: "",
		TowerBestFloor: 0,
		IsActiveSlot: !isAuto && string.Equals(charId, _activeCharacterId, StringComparison.OrdinalIgnoreCase) && slotId == _activeSlotId,
		Note: "",
		CharacterId: charId,
		PlayerPortraitId: "");

	private static string FormatSlotLabel(int slotId, bool isAuto) => isAuto
		? (slotId == LatestAutoSlotId ? "最新自动存档 #AUTO" : $"自动轮转 A{slotId - AutoSlotBase + 1:D2}")
		: $"手动存档 #{slotId:D2}";

	private string AllocateNewCharacterId()
	{
		string id;
		do
		{
			id = $"char_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
		}
		while (Directory.Exists(GetCharacterDir(id)));
		return id;
	}

	private static string NormalizeCharacterId(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return DefaultCharacterId;
		string trimmed = raw.Trim();
		foreach (char ch in trimmed)
		{
			if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '-')
				return DefaultCharacterId;
		}
		return trimmed;
	}

	private string GetCharacterDir(string charId) =>
		Path.Combine(_charactersRootDir, NormalizeCharacterId(charId));

	private string GetSlotPath(string charId, int slotId, bool isAuto)
	{
		string dir = GetCharacterDir(charId);
		if (isAuto)
		{
			string autoFile = slotId == LatestAutoSlotId
				? "auto_latest.json"
				: $"auto_{Math.Clamp(slotId - AutoSlotBase + 1, 1, AutoRollingSlotCount):D2}.json";
			return Path.Combine(dir, "auto", autoFile);
		}
		return Path.Combine(dir, "manual", $"slot_{slotId:D4}.json");
	}
}
