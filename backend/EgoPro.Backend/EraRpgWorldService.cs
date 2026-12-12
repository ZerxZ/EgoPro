using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

/// <summary>
/// Pure C# 14 / .NET 10 Open-World Exploration + SLG Daily Life + Multi-Character World Simulation Engine:
/// zero Godot dependencies; loads Cities, Districts, Rooms &amp; Cast from external EraScript (.erc/.ers) via <see cref="World.OpenWorldCatalog"/>,
/// drives GoRogue 3×3 Nine-Grid per City, 24-hour time/weather/day cycle, autonomous NPC routines &amp; companion party, and JSON persistence.
/// </summary>
public sealed partial class EraRpgWorldService
{
	/// <summary>Traveling companion party limit (<c>0</c> = unlimited companions).</summary>
	public const int MaxPartySize = 0;
	private const int MaxFeedEntries = 56;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly string[] s_weathers = ["world.clock.clear", "world.clock.cloudy", "world.clock.breeze", "world.clock.rain"];
	private static readonly string[] s_weatherIconKeys = ["star", "sparkles", "sparkles", "zap"];
	private static readonly string[] s_weekdays = ["world.clock.monday", "world.clock.tuesday", "world.clock.wednesday", "world.clock.thursday", "world.clock.friday", "world.clock.saturday", "world.clock.sunday"];

	private IReadOnlyList<RpgDistrictDef> MinimalFallbackDistricts =>
	[
		new("dist_starlight_city", _worldContent.UiText("world.fallback.district"), _worldContent.UiText("world.fallback.subtitle"), "🏙", "#38BDF8", 0.50f, 0.50f, "city_hall", []),
	];

	private IReadOnlyList<RpgRoomDef> MinimalFallbackRooms =>
	[
		new("city_hall", "dist_starlight_city", 1, 1, _worldContent.UiText("world.fallback.room"), "★",
			_worldContent.UiText("world.fallback.description"), RpgRoomPoiKind.ArenaCourt),
	];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly PlayerCardShopService _cardShop;
	private readonly EgoDuelStorytellerService _storyteller;
	private readonly Func<EraPlayerProfile> _playerProfileProvider;
	private readonly Dictionary<string, RpgDistrictDef> _districtsById;
	private readonly Dictionary<string, RpgRoomDef> _roomsById;
	private readonly Dictionary<string, int> _npcStayMinutes = new(StringComparer.OrdinalIgnoreCase);
	private readonly Random _rng;
	private EraRpgSaveData _state = new();
	private int _feedSeq;
	private int _snapshotRevision = 1;
	private bool _loadedFromExistingSaveFile;
	private string _lastStatusMessage = "";
	private RoguelikeOverworldLayout _overworldLayout = null!;

	private EraPlayerProfile CurrentPlayerProfile => _playerProfileProvider();

	public EraWorldGameMode CurrentGameMode
	{
		get { lock (_sync) return _state.GameMode; }
	}

	public EraRpgWorldService(
		string saveFilePath,
		PlayerCardShopService cardShop,
		EgoDuelStorytellerService storyteller,
		Func<EraPlayerProfile> playerProfileProvider,
		int? seed = null,
		EraGameContentSnapshot? initialContent = null)
	{
		_saveFilePath = saveFilePath;
		_cardShop = cardShop;
		_storyteller = storyteller;
		_playerProfileProvider = playerProfileProvider;
		_rng = seed.HasValue ? new Random(seed.Value) : new Random();
		_districtsById = new Dictionary<string, RpgDistrictDef>(StringComparer.Ordinal);
		_roomsById = new Dictionary<string, RpgRoomDef>(StringComparer.Ordinal);

		InitializeOpenWorldCatalogInternal(initialContent);
		_lastStatusMessage = _worldContent.UiText("world.session.welcome");
		InitializeDefaultWorldScriptsInternal();
		LoadOrInitializeState();
		bool migrated = MigrateLegacyRenamedNpcIdsLocked();
		bool merged = MergeMissingCharactersFromCatalogLocked();
		InitializeNpcStayTimersLocked();
		RebuildOverworldLayoutInternal();
		if (migrated || merged)
			SaveStateSafe();
		_cardShop.CardPulledResonanceResolver = HandleCardPulledResonance;
	}

	public IReadOnlyList<RpgDistrictDef> Districts => _dynamicDistricts;
	public IReadOnlyList<RpgRoomDef> Rooms => _dynamicRooms;

	/// <summary>Optional hook invoked after sleeping/advancing to a new day so <see cref="WorldSaveSlotService"/> can rotate autosaves.</summary>
	public Action<string>? OnAutoSaveRequested { get; set; }

	/// <summary>Optional hook invoked whenever world Day or TimeSlot changes so <see cref="EgoPro.Backend.AlterSphere.AlterSphereService"/> synchronizes cycles.</summary>
	public Action<int, string>? OnWorldClockChanged { get; set; }

	/// <summary>Optional hook invoked when the player selects &amp; adapts a Multi-Form Original Archetype Starter Deck during the opening crisis event.</summary>
	public Func<string, string>? OnCrisisStarterDeckAdopted { get; set; }

	/// <summary>Optional hook invoked when story/onboarding events advance persistent mission progress.</summary>
	public Action<string, int>? OnMissionProgressRecorded { get; set; }

	/// <summary>Optional hook invoked when Tushan Three Sisters monthly debt collection is resolved via Gal dialogue or UI.</summary>
	public Func<string, string>? OnMonthlyDebtBillResolved { get; set; }

	public bool HasExistingWorldSaveFile() => _loadedFromExistingSaveFile;

	/// <summary>
	/// Returns the immutable strongly-typed <see cref="ExplorationUiSnapshot"/> for the Orbital Ring UI.
	/// Strictly omits Duel LP. Zero Godot dependencies.
	/// </summary>
	public ExplorationUiSnapshot GetExplorationSnapshot()
	{
		lock (_sync)
		{
			return BuildExplorationSnapshotInternal();
		}
	}

	public IReadOnlyDictionary<string, object?> GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	private ExplorationActionOutcome WrapLegacyOutcome(IReadOnlyDictionary<string, object?> res)
	{
		bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
		string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
		_lastStatusMessage = msg;
		_snapshotRevision++;
		return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
	}

	private RpgRoomDef GetCurrentRoomInternal() =>
		_roomsById.TryGetValue(_state.CurrentRoomId, out var r) ? r : (_dynamicRooms.Count > 0 ? _dynamicRooms[0] : MinimalFallbackRooms[0]);

	private RpgDistrictDef GetDistrictInternal(string districtId) =>
		_districtsById.TryGetValue(districtId, out var d) ? d : (_dynamicDistricts.Count > 0 ? _dynamicDistricts[0] : MinimalFallbackDistricts[0]);

	private RpgNpcState? ResolveTargetInternal(string? explicitNpcId)
	{
		string id = !string.IsNullOrWhiteSpace(explicitNpcId) ? explicitNpcId! : _state.SelectedTargetNpcId;
		RpgNpcState? found = _state.Npcs.FirstOrDefault(n =>
			string.Equals(n.Id, id, StringComparison.Ordinal) &&
			string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
		// 明确点名时不能把礼物、邀约或交谈转给另一位同室角色。浏览时允许自动选人。
		if (!string.IsNullOrWhiteSpace(explicitNpcId)) return found;
		return found ?? _state.Npcs.FirstOrDefault(n => string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
	}

	private void EnsureValidTargetInCurrentRoom()
	{
		if (_state.IsGroupInteractionMode && InteractionIdsLocked().Length < 2)
		{
			_state.IsGroupInteractionMode = false;
			_state.InteractionMemberIds = [];
		}
		RpgNpcState? inRoom = ResolveTargetInternal(null);
		_state.SelectedTargetNpcId = inRoom?.Id ?? "";
	}
}
