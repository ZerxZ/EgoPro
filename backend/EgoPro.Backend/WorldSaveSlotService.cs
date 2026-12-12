using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>
/// Pure C# 14 / .NET 10 two-tier unlimited Save/Load &amp; New Game orchestrator:
/// <list type="bullet">
///   <item><b>Tier 1 — Unlimited Character Profiles</b> (<c>saves/characters/&lt;characterId&gt;/profile.json</c>);</item>
///   <item><b>Tier 2 — Unlimited Manual Save Slots</b> (<c>manual/slot_NNNN.json</c>, no upper limit) + <b>Max 10 Rolling Auto-Saves</b> (<c>auto/auto_latest.json</c> + <c>auto_01..09.json</c>);</item>
///   <item><b>10-Minute Periodic Auto-Save</b> (<see cref="PeriodicAutoSaveIntervalSeconds"/> = 600s) driven via <see cref="TickPeriodicAutoSave"/>;</item>
///   <item><b>Story Mode Deck Isolation</b>: snapshots &amp; restores each character's dedicated <c>decks/</c> directory atomically alongside their owned card inventory.</item>
/// </list>
/// </summary>
public sealed partial class WorldSaveSlotService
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

	private readonly object _sync = new();
	private readonly string _savesRootDir;
	private readonly string _legacySlotsDir;
	private readonly string _charactersRootDir;
	private readonly EraRpgWorldService _world;
	private readonly PlayerCardShopService _cardShop;
	private readonly LobbyProgressionService? _progression;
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

	private readonly Action? _beforeWorldReplace;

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
		AlterSphereService? alterSphere = null,
		Func<EraGameContentSnapshot>? getContent = null,
		Action? beforeWorldReplace = null,
		LobbyProgressionService? progression = null)
	{
		_beforeWorldReplace = beforeWorldReplace;
		_getContent = getContent ?? EraGameContentRegistry.GetOrLoadDefault;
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

		_progression = progression;
		_progression?.BindWorldSlots(_sync, () => PerformAutoSave());
		_world.OnAutoSaveRequested = reason => PerformAutoSave(reason);
		if (!EnsureLegacyWorldMigrated())
			LoadMostRecentCharacterStateOnStartup();
	}

	private readonly Func<EraGameContentSnapshot> _getContent;

}
