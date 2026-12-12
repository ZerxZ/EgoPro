using System.Text.Json;
using System.Text.Json.Serialization;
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
	public string ThoughtTag { get; set; } = "🃏 调试 Ego 卡组";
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
	public string SelectedTargetNpcId { get; set; } = "aria";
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
}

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

	private static readonly string[] s_weathers = ["晴朗", "微云", "樱风晴空", "细雨微凉"];
	private static readonly string[] s_weatherIconKeys = ["star", "sparkles", "sparkles", "zap"];
	private static readonly string[] s_weekdays = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];

	private static readonly IReadOnlyList<RpgDistrictDef> s_minimalFallbackDistricts =
	[
		new("dist_starlight_city", "星辉城区", "现代决斗核心街区 · 决斗馆与中央大厅", "🏙", "#38BDF8", 0.50f, 0.50f, "city_hall", []),
	];

	private static readonly IReadOnlyList<RpgRoomDef> s_minimalFallbackRooms =
	[
		new("city_hall", "dist_starlight_city", 1, 1, "星辉决斗大厅", "★",
			"星辉城区的交通与社交枢纽。", RpgRoomPoiKind.ArenaCourt),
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
	private string _lastStatusMessage = "欢迎回到星辉城。";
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

	private void RebuildOverworldLayoutInternal(bool proceduralCluster = false)
	{
		if (_state.OverworldSeed == 0)
			_state.OverworldSeed = 202607;
		_openWorld.RebuildAllCityLayouts(_state.OverworldSeed, proceduralCluster);
		string curCity = _openWorld.ResolveCityIdForRoom(GetCurrentRoomInternal().Id);
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCity);
	}

	private string BuildDistrictRoomMaskInternal(string districtId) =>
		_openWorld.BuildDistrictRoomMask(districtId);

	/// <summary>Regenerates an organic Roguelike Grid-Room overworld floorplan, orthogonal corridors, and daily biome modifiers with a fresh seed.</summary>
	public ExplorationActionOutcome RerollOverworldTopologyTyped()
	{
		lock (_sync)
		{
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal(proceduralCluster: true);
			AppendSystemEntry($"✦ 肉鸽格子大地图已按新种子 #{_state.OverworldSeed} 重新生成有机正交地牢结构与今日区域词缀！");
			_lastStatusMessage = $"已生成全新肉鸽格子地图与词缀（种子 #{_state.OverworldSeed}）！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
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

	public const string FlagOnboardingStage = "tushan_onboarding_stage";
	public const string FlagStarterArchetype = "tushan_starter_archetype";
	public const string FlagLegacyShopAssigned = "tushan_legacy_shop_assigned";
	public const string FlagApartmentRoom = "tushan_apartment_room";
	public const string FlagStarterQuestsCreated = "tushan_starter_quests_created";

	public string GetTushanOnboardingStage()
	{
		lock (_sync)
		{
			return _state.ScriptFlags.TryGetValue(FlagOnboardingStage, out string? stage) && !string.IsNullOrWhiteSpace(stage)
				? stage
				: "completed";
		}
	}

	/// <summary>
	/// 涂山三姐妹开局 Gal 建档完成：登记红帽特异点决斗者身份、移交上一任决斗者遗产卡店与涂山公寓 204 室、
	/// 亮明 2 亿 DP 债务与每月催债/利息滚动规则，并创建开局主线任务，转入开局危机选卡阶段。
	/// </summary>
	public bool CompleteTushanDuelistRegistration()
	{
		lock (_sync)
		{
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			_state.ScriptFlags[FlagApartmentRoom] = "tushan_apt_204";
			_state.ScriptFlags[FlagStarterQuestsCreated] = "true";
			if (!_state.ScriptFlags.TryGetValue(FlagOnboardingStage, out string? cur) ||
				!string.Equals(cur, "completed", StringComparison.OrdinalIgnoreCase))
			{
				_state.ScriptFlags[FlagOnboardingStage] = "crisis_active";
			}

			// Boost initial acquaintance with the Tushan Three Sisters
			foreach (string sisterId in new[] { "tushan_qingzhi", "tushan_feiying", "tushan_ruotao" })
			{
				RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, sisterId, StringComparison.OrdinalIgnoreCase));
				if (npc is not null)
					npc.Favorability = Math.Min(999, npc.Favorability + 6);
			}

			AppendIncidentEntry(
				"✦ 涂山建档完成 · 开局任务已创建",
				"已登记决斗者档案、交接【遗产卡店营业厅】与【涂山公寓 204 室】，背负 2 亿 DP 遗产债务（每月上门催债，可利息滚动或三姐妹抵息；经营完全可选）。新任务：【平息空白契约裂隙，完成多变形态原创本家适配】！",
				"#34D399");
			_lastStatusMessage = "已完成涂山建档与遗产交接，准备应对开局空白契约危机！";
			_snapshotRevision++;
			SaveStateSafe();
		}
		OnMissionProgressRecorded?.Invoke("tushan_register_duelist", 1);
		return true;
	}

	/// <summary>
	/// 开局危机事件中完成卡组适配：发放并绑定完全原创多变形态本家三件套之一（星钢机神 / 星咏契约 / 宙隙时龙），
	/// 同步发放空白契约原胚、隔离复制进故事模式卡盒并标记开局引导完成。
	/// </summary>
	public string AdoptCrisisStarterDeck(string deckId)
	{
		string resolvedId = string.IsNullOrWhiteSpace(deckId)
			? AlterSphere.EgoOriginalTriadCatalog.DeckIdAstralMecha
			: deckId.Trim();

		string displayTitle = AlterSphere.EgoOriginalTriadCatalog.TryGetTriadByDeckId(resolvedId, out var triad) && triad is not null
			? triad.Title
			: FormatDeckDisplayName(resolvedId);

		// Materialize deck into active Story character's isolated deck workspace & seed owned inventory!
		string? materializedTitle = OnCrisisStarterDeckAdopted?.Invoke(resolvedId);
		if (!string.IsNullOrWhiteSpace(materializedTitle))
			displayTitle = materializedTitle;

		lock (_sync)
		{
			_state.ScriptFlags[FlagStarterArchetype] = resolvedId;
			_state.ScriptFlags[FlagOnboardingStage] = "completed";
			_state.ScriptFlags[FlagStarterQuestsCreated] = "true";
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			_state.ScriptFlags[FlagApartmentRoom] = "tushan_apt_204";

			_cardShop.GrantStorytellerReward(300, 12, AlterSphere.EgoOriginalTriadCatalog.CardBlankPactPrototype, CardShopRarity.UR, $"开局危机卡组适配：{displayTitle}");
			AppendIncidentEntry(
				$"⚔ 开局危机平息 · 已适配【{displayTitle}】",
				$"空白契约卡回应了你的特异点波动，整套 40 张原创多变形态本家卡组已写入你的独立卡盒与持有卡池（额外获赠 +300 DP 与 UR「空白契约卡 · 特异点未定原胚」）。此后打牌、探索、委托、可选经营或与涂山三姐妹互动均可自由推进 2 亿 DP 债务！",
				triad?.AccentHex ?? "#38E1FF");
			_lastStatusMessage = $"已平息开局危机并适配原创本家卡组「{displayTitle}」！";
			_snapshotRevision++;
			SaveStateSafe();
		}

		OnMissionProgressRecorded?.Invoke("tushan_register_duelist", 1);
		OnMissionProgressRecorded?.Invoke("tushan_crisis_deck_adapt", 1);
		OnAutoSaveRequested?.Invoke($"涂山开局引导与危机选卡完成（{displayTitle}）");
		return displayTitle;
	}

	/// <summary>在世界对话或事件中直接调用涂山月度催债结算/利息滚动/三姐妹抵息。</summary>
	public string ResolveMonthlyDebtBill(string reliefKey)
	{
		string summary = OnMonthlyDebtBillResolved?.Invoke(reliefKey) ?? "";
		if (!string.IsNullOrWhiteSpace(summary))
		{
			lock (_sync)
			{
				AppendIncidentEntry("✦ 涂山月度催收处置", summary, "#FBBF24");
				_lastStatusMessage = summary;
				_snapshotRevision++;
				SaveStateSafe();
			}
			OnMissionProgressRecorded?.Invoke("tushan_first_debt_payment", 1);
		}
		return summary;
	}

	public EraRpgSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			return JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
		}
	}

	public void ImportSaveData(EraRpgSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			EraRpgSaveData copy = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
			copy.VisitedRoomIds ??= [];
			copy.Npcs ??= [];
			copy.RecentFeed ??= [];
			_state = copy;
			RestoreBuildings();
			if (!_roomsById.ContainsKey(copy.CurrentRoomId))
				copy.CurrentRoomId = "city_hall";
			MarkRoomVisitedInternal(_state.CurrentRoomId);
			EnsureDefaultCardSpiritsPresent();
			MigrateLegacyRenamedNpcIdsLocked();
			MergeMissingCharactersFromCatalogLocked();
			InitializeNpcStayTimersLocked();
			if (_state.OverworldSeed == 0) _state.OverworldSeed = 202607;
			RebuildOverworldLayoutInternal();
			_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = $"已读取存档：第 {_state.Day} 日 ({GetWeekdayLabel()}) {FormatClock()} · {GetCurrentRoomInternal().Name}";
			_snapshotRevision++;
			SaveStateSafe();
		}
	}

	public void ResetForNewGame(WorldNewGameOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			_feedSeq = 0;
			_state = CreateFreshInitialState(options.GameMode, options.AutoGenericKojo, options.TargetSaveSlot);
			RestoreBuildings();
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal();
			EnsureDefaultCardSpiritsPresent();
			MergeMissingCharactersFromCatalogLocked();
			InitializeNpcStayTimersLocked();

			if (options.GameMode == EraWorldGameMode.Free)
			{
				foreach (RpgNpcState npc in _state.Npcs)
				{
					if (npc.IsCardSpirit)
					{
						npc.IsUnlocked = true;
						npc.ThoughtTag = "自由模式已解锁 · 可随时召唤具现";
					}
				}
			}

			string pName = string.IsNullOrWhiteSpace(options.PlayerName) ? EraGenderRules.DefaultPlayerName : options.PlayerName.Trim();
			string modeLabel = options.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式";
			string deckLabel = FormatDeckDisplayName(options.StarterDeckId);

			_state.ScriptFlags[FlagOnboardingStage] = "pending_intro";
			_state.ScriptFlags[FlagStarterArchetype] = options.StarterDeckId ?? "";
			_state.ScriptFlags[FlagLegacyShopAssigned] = "true";
			_state.ScriptFlags[FlagApartmentRoom] = "tushan_apt_204";
			_state.ScriptFlags[FlagStarterQuestsCreated] = "false";

			// Anchor Tushan Three Sisters in the hub/shop so the opening handover & registration feel immediate
			RpgNpcState? qingzhi = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, "tushan_qingzhi", StringComparison.OrdinalIgnoreCase));
			RpgNpcState? feiying = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, "tushan_feiying", StringComparison.OrdinalIgnoreCase));
			RpgNpcState? ruotao = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, "tushan_ruotao", StringComparison.OrdinalIgnoreCase));
			if (qingzhi is not null) { qingzhi.CurrentRoomId = "city_hall"; AnchorNpcInCurrentRoomLocked(qingzhi.Id, 240); }
			if (feiying is not null) { feiying.CurrentRoomId = "city_hall"; AnchorNpcInCurrentRoomLocked(feiying.Id, 240); }
			if (ruotao is not null) { ruotao.CurrentRoomId = "city_hall"; AnchorNpcInCurrentRoomLocked(ruotao.Id, 240); }

			AppendNarrationEntry(
				$"【{modeLabel} · EgoAlterSphere 新档启幕】清晨日光落进【星辉城区 · 星辉决斗大厅】。顶着一顶略显寒酸的红帽、表面只是普通路人决斗者的 {pName}，刚刚接手上一任失踪决斗者遗留的街角卡店与 200,000,000 DP（2 亿决斗信用点）巨额契约债务——而守在登记台前的涂山清芷、涂山绯樱与涂山若桃正准备为你办理建档、递交涂山公寓 204 室钥匙，并带你直面即将爆发的空白契约危机。",
				$"“经营可选 · 多路线还清 2 亿 DP · 特异点物语启幕”");
			RpgNpcState greeter = qingzhi ?? _state.Npcs[0];
			AppendNpcSpeechEntry(greeter,
				$"咳、新来的红帽决斗者 {pName} 对吧？账本、遗产店面交接单和涂山公寓 204 室钥匙都在这里——先按流程完成决斗者建档与危机卡组适配（当前预设「{deckLabel}」），至于这 2 亿 DP 债务，每月上门催收时还不上也能走利息滚动或找我们姐妹抵息，经营不是强制的，靠打牌、探索或委托都行！");
			if (options.GameMode == EraWorldGameMode.Free)
				AppendSystemEntry("✦ 自由模式特权已生效：全部星辉/Ego 卡灵已解锁，初始资金与卡店启动资源已全部到位！");
			AppendThoughtEntry("口袋干瘪还背上 2 亿 DP 债务……但掌心里这张微微发烫的「空白契约卡」，似乎正在呼应整个自我异界箱庭的拼图规则。");

			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = $"欢迎开启{modeLabel}新旅程，{pName}！涂山三姐妹正在大厅等候建档引导。";
			_snapshotRevision++;
			SaveStateSafe();
		}
	}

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

	/// <summary>按勾选顺序设置本轮同室互动成员，第一位继续作为单人行动焦点。</summary>
	public ExplorationActionOutcome SetInteractionGroup(IReadOnlyList<string> memberIds)
	{
		lock (_sync)
		{
			string[] ids = memberIds.Distinct(StringComparer.Ordinal).ToArray();
			var available = GetOrderedRoomNpcsLocked(_state.CurrentRoomId)
				.Where(static n => n.IsUnlocked).Select(static n => n.Id).ToHashSet(StringComparer.Ordinal);
			if (ids.Length < 2 || !ids.All(available.Contains))
				return FailCommand("请至少选择两位已解锁且同室的角色。");
			_state.InteractionMemberIds = ids;
			_state.IsGroupInteractionMode = true;
			_state.SelectedTargetNpcId = ids[0];
			_lastStatusMessage = $"已选择 {ids.Length} 人，可以一起聊天或赠礼。";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	private string[] InteractionIdsLocked()
	{
		var room = GetOrderedRoomNpcsLocked(_state.CurrentRoomId).Where(static n => n.IsUnlocked)
			.Select(static n => n.Id);
		if (!_state.IsGroupInteractionMode || _state.InteractionMemberIds is not { Length: > 0 })
			return room.ToArray();
		var available = room.ToHashSet(StringComparer.Ordinal);
		return _state.InteractionMemberIds.Where(available.Contains).Distinct(StringComparer.Ordinal).ToArray();
	}

	private int GiftCostLocked() =>
		_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_cost", out int cost) ? cost : 60;

	public ExplorationActionOutcome ToggleGroupInteractionMode()
	{
		lock (_sync)
		{
			if (!_state.IsGroupInteractionMode)
				return SetInteractionGroup(GetOrderedRoomNpcsLocked(_state.CurrentRoomId)
					.Where(static n => n.IsUnlocked).Select(static n => n.Id).ToArray());
			_state.IsGroupInteractionMode = false;
			_state.InteractionMemberIds = [];
			string msg = "已切换回单人焦点模式：指令将面向当前选定目标。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Promotes a traveling companion to lead 2v2 Tag Duel partner (<c>CompanionOrder = 1</c>).</summary>
	public ExplorationActionOutcome SetLeadCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return new ExplorationActionOutcome(false, "该角色目前不在同行队伍中。", BuildExplorationSnapshotInternal());

			int order = 2;
			foreach (RpgNpcState other in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				if (other.Id == npc.Id)
				{
					other.CompanionOrder = 1;
					other.ThoughtTag = "主搭档 · 随时可 2v2 联手";
				}
				else
				{
					other.CompanionOrder = order++;
				}
			}
			_state.SelectedTargetNpcId = npc.Id;
			string msg = $"已将「{npc.Name}」设为 2v2 双打主搭档。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SelectTargetNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "该角色当前不在同一地点。", BuildExplorationSnapshotInternal());

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(npc.Id, 180);
			string msg = $"当前焦点已切换为「{npc.Name}」。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome MoveToRoomTyped(string targetRoomId)
	{
		_cgGallery?.HideEventCg();
		var legacy = MoveToRoom(targetRoomId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Travels directly to the specified room (anchoring its occupants so nobody vanishes en route)
	/// and immediately focuses <paramref name="focusNpcId"/> on arrival.
	/// </summary>
	public ExplorationActionOutcome MoveToRoomAndFocusTyped(string targetRoomId, string focusNpcId)
	{
		_cgGallery?.HideEventCg();
		string resolvedRoomId = targetRoomId ?? "";
		lock (_sync)
		{
			if (!string.IsNullOrWhiteSpace(focusNpcId))
			{
				RpgNpcState? targetNpc = _state.Npcs.FirstOrDefault(n =>
					string.Equals(n.Id, focusNpcId, StringComparison.OrdinalIgnoreCase));
				if (targetNpc is not null && !string.IsNullOrWhiteSpace(targetNpc.CurrentRoomId) && _roomsById.ContainsKey(targetNpc.CurrentRoomId))
					resolvedRoomId = targetNpc.CurrentRoomId;
				AnchorNpcInCurrentRoomLocked(focusNpcId, 180);
			}
			if (!string.IsNullOrWhiteSpace(resolvedRoomId))
				AnchorRoomNpcsLocked(resolvedRoomId, 180);
		}

		bool alreadyHere;
		lock (_sync)
			alreadyHere = string.Equals(_state.CurrentRoomId, resolvedRoomId, StringComparison.Ordinal);

		bool ok = true;
		string msg = "";
		if (!alreadyHere)
		{
			var legacy = MoveToRoom(resolvedRoomId);
			ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
			msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		}

		lock (_sync)
		{
			if (ok && !string.IsNullOrWhiteSpace(focusNpcId))
			{
				RpgNpcState? present = _state.Npcs.FirstOrDefault(n =>
					string.Equals(n.Id, focusNpcId, StringComparison.OrdinalIgnoreCase) &&
					string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
				if (present is not null)
				{
					_state.SelectedTargetNpcId = present.Id;
					_state.IsGroupInteractionMode = false;
					AnchorNpcInCurrentRoomLocked(present.Id, 180);
					RpgRoomDef curRoom = GetCurrentRoomInternal();
					msg = alreadyHere
						? $"当前已在【{curRoom.Name}】，已聚焦「{present.Name}」。"
						: $"已抵达【{curRoom.Name}】并聚焦「{present.Name}」。";
				}
			}

			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome TravelToDistrictTyped(string districtId)
	{
		_cgGallery?.HideEventCg();
		var legacy = TravelToDistrict(districtId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return new ExplorationActionOutcome(false, "当前房间没有可同行或暂别的角色。", BuildExplorationSnapshotInternal());

			bool wasFollowing = npc.IsFollowingPlayer;
			var res = wasFollowing ? DismissCompanion(npc.Id) : InviteCompanion(npc.Id);
			bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
			string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Dispatches Era-numbered commands (<c>[100]</c>–<c>[400]</c>) and returns an immutable <see cref="ExplorationActionOutcome"/>
	/// with optional <see cref="PendingExplorationDuelLaunch"/> or modal panel trigger.
	/// </summary>
	public ExplorationActionOutcome ExecuteCommandByCode(int commandCode)
	{
		(EraCommandDef Cmd, string RoomId, string TargetId)? pendingEraCmd = null;
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(null);
			var party = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();

			switch (commandCode)
			{
				case 100: // 日常对话 / 全员畅谈
				{
					string act = _state.IsGroupInteractionMode ? "group_chat" : "talk";
					var res = ExecuteAction(act, target?.Id);
					return WrapLegacyOutcome(res);
				}
				case 101: // 1v1 决斗
				{
					var roomIncs = GetMappedIncidentsForRoomInternal(room.Id);
					var duelInc = roomIncs.FirstOrDefault(static i => i.RequiresDuel);
					if (duelInc is not null && target is null)
					{
						var launch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: duelInc.OpponentName,
							BotDeckId: duelInc.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: duelInc.IncidentId,
							ShopCustomerId: "");
						string msg = $"迎战「{duelInc.OpponentName}」，展开 1v1 决斗！";
						_lastStatusMessage = msg;
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal(), DuelLaunch: launch);
					}

					if (target is null)
					{
						const string emptyMsg = "当前房间暂无可切磋的决斗对手，可先在右侧雷达图移动寻找决斗者。";
						_lastStatusMessage = emptyMsg;
						return new ExplorationActionOutcome(false, emptyMsg, BuildExplorationSnapshotInternal());
					}

					var duel1v1 = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: target.Name,
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "");
					string okMsg = $"已向「{target.Name}」发起 1v1 决斗！";
					_lastStatusMessage = okMsg;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, okMsg, BuildExplorationSnapshotInternal(), DuelLaunch: duel1v1);
				}
				case 102: // 2v2 双打
				{
					RpgNpcState? partner = party.Count > 0 ? party[0] : target;
					if (partner is null)
					{
						const string needPartner = "需要先邀请一位伙伴同行（或在有角色同室时）才能展开 2v2 搭档双打。";
						_lastStatusMessage = needPartner;
						return new ExplorationActionOutcome(false, needPartner, BuildExplorationSnapshotInternal());
					}

					// Choose primary rival: non-partner NPC in room, or room incident challenger, or district sparring rival
					RpgNpcState? rival1 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));
					RpgNpcState? rival2 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						(rival1 is null || n.Id != rival1.Id) &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));

					string oppName = rival1?.Name ?? "星辉双打挑战组";
					string opp1Deck = rival1?.PreferredDeckId ?? "builtin:ego_resonance";
					string opp2Deck = rival2?.PreferredDeckId ?? "builtin:vanguard_leon";
					var launch2v2 = new PendingExplorationDuelLaunch(
						ModeKey: "tag_2v2",
						OpponentName: oppName,
						BotDeckId: opp1Deck,
						PartnerName: partner.Name,
						PartnerDeckId: partner.PreferredDeckId,
						Opp2DeckId: opp2Deck,
						NpcId: rival1?.Id ?? "",
						PartnerNpcId: partner.Id,
						IncidentId: "",
						ShopCustomerId: "");
					string msg2v2 = $"与搭档「{partner.Name}」联手，展开 2v2 双打对决！";
					_lastStatusMessage = msg2v2;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, msg2v2, BuildExplorationSnapshotInternal(), DuelLaunch: launch2v2);
				}
				case 103: // 邀请同行 / 暂别同行
				{
					if (target is null)
					{
						const string noTgt = "当前房间没有可邀请同行的角色。";
						_lastStatusMessage = noTgt;
						return new ExplorationActionOutcome(false, noTgt, BuildExplorationSnapshotInternal());
					}
					return ToggleCompanionTyped(target.Id);
				}
				case 104: // 赠送卡包
				{
					if (_state.IsGroupInteractionMode)
						return WrapLegacyOutcome(ExecuteGroupGiftInternal(room));
					return WrapLegacyOutcome(ExecuteAction("gift", target?.Id));
				}
				case 105: // 咖啡闲聊
				{
					if (target is null)
						return FailCommand("当前房间没有可一起喝咖啡闲聊的对象。");
					return RunScriptedExplorationCommand("on_cmd_cafe_chat", room.Id, target.Id, $"已与「{target.Name}」闲聊。");
				}
				case 106: // 交换卡谱
				{
					if (target is null)
						return FailCommand("当前房间没有可交换卡谱心得的对象。");
					if (_state.Stamina < 6)
						return FailCommand("体力不足，先休整片刻再钻研卡谱吧。");
					return RunScriptedExplorationCommand("on_cmd_exchange_notes", room.Id, target.Id, $"已与「{target.Name}」交换卡谱。");
				}
				case 107: // 构筑探讨
				{
					if (target is null)
						return FailCommand("当前房间没有可探讨卡组的对象。");
					return RunScriptedExplorationCommand("on_cmd_deck_talk", room.Id, target.Id, $"已与「{target.Name}」探讨构筑。");
				}
				case 108: // 赠送星辉礼盒
				{
					if (target is null)
						return FailCommand("当前房间没有可赠送星辉礼盒的对象。");
					(int curDp, _, _) = _cardShop.GetEconomySummary();
					if (curDp < 180)
						return FailCommand($"DP 不足（需要 180 DP，当前 {curDp} DP）。");
					return RunScriptedExplorationCommand("on_cmd_luxury_gift", room.Id, target.Id, $"已向「{target.Name}」赠送礼盒。");
				}
				case 109: // 切换同室目标服装差分
				{
					if (target is null)
						return FailCommand("当前房间没有可切换服装造型的角色。");
					_lastStatusMessage = $"正在为「{target.Name}」切换服装造型…";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "cycle_outfit");
				}
				case 110: // 设为主搭档
				{
					if (target is null)
						return FailCommand("当前房间没有可设为主搭档的角色。");
					if (!target.IsFollowingPlayer)
						ToggleCompanionTyped(target.Id);
					return SetLeadCompanionTyped(target.Id);
				}
				case 111: // 解散同行队伍
				{
					if (party.Count == 0)
						return FailCommand("当前没有正在同行的伙伴。");
					return WrapLegacyOutcome(DismissCompanion("all"));
				}
				case 112: // 全员互动开关
					return ToggleGroupInteractionMode();
				case 120: // 零风险切磋战 (直接带 friendly 赌约)
				case 121: // 筹码赌斗 (dp_double)
				case 122: // 卡牌赌约战 (card_ante)
				case 123: // 荣耀赌斗 (reputation_clash)
				{
					if (target is null)
						return FailCommand("当前房间暂无决斗对手，可先移动或召唤卡灵后再约战。");
					string wKey = commandCode switch
					{
						121 => "dp_double",
						122 => "card_ante",
						123 => "reputation_clash",
						_ => "friendly",
					};
					DuelWagerDefinition wDef = EraDuelBridgeService.GetWagerDefinition(wKey);
					var wLaunch = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: target.Name,
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "",
						WagerKind: wKey);
					_lastStatusMessage = $"向「{target.Name}」发起【{wDef.Label}】！";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: wLaunch, OpenPanelKey: "direct_wager_duel");
				}
				case 124: // 牌技单人特训
				{
					if (_state.Stamina < 14)
						return FailCommand("体力不足（需要 14 体力），先休整调牌或就寝恢复吧。");
					return RunScriptedExplorationCommand("on_cmd_solo_drill", room.Id, "", "已完成牌技特训。");
				}
				case 125: // 观摩街头牌局
					return RunScriptedExplorationCommand("on_cmd_watch_duel", room.Id, "", "已完成牌局观摩。");
				case 126: // 整理卡盒调手感
					return RunScriptedExplorationCommand("on_cmd_tune_hand", room.Id, "", "已整理卡盒。");
				case 127: // 迎战最新决斗电报
				{
					var allIncs = BuildMappedIncidentsInternal(room.Id);
					ExplorationIncidentSnapshot? best = allIncs.FirstOrDefault(static i => i.IsInCurrentRoom && i.RequiresDuel)
						?? allIncs.FirstOrDefault(static i => i.RequiresDuel)
						?? allIncs.FirstOrDefault();
					if (best is null)
						return FailCommand("当前暂无活跃星辉电报，可在「卡店与卡灵」标签点击接收新电报。");
					if (!best.IsInCurrentRoom)
					{
						MoveToRoom(best.RoomId);
					}
					if (best.RequiresDuel)
					{
						var incLaunch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: string.IsNullOrWhiteSpace(best.OpponentName) ? best.Title : best.OpponentName,
							BotDeckId: best.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: best.IncidentId,
							ShopCustomerId: "");
						_lastStatusMessage = $"直奔【{best.RoomName}】迎战电报「{best.Title}」！";
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: incLaunch, OpenPanelKey: "direct_wager_duel");
					}
					_storyteller.ResolveIncident(best.IncidentId, true);
					return CommitCommand($"已抵达【{best.RoomName}】并处理星辉电报「{best.Title}」！");
				}
				case 200: // 开放世界节点大地图区域移动
				{
					_lastStatusMessage = "已展开开放世界节点大地图，点击任意城市或片区节点即刻前往。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "transit_map");
				}
				case 201: // 探索搜寻
					return WrapLegacyOutcome(ExecuteAction("explore"));
				case 202: // 休整调牌
					return WrapLegacyOutcome(ExecuteAction("rest"));
				case 203: // 经营卡店
				{
					_lastStatusMessage = "打开决斗者旗舰卡店柜台。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "card_shop");
				}
				case 204: // 就寝至次日
					return WrapLegacyOutcome(ExecuteAction("sleep"));
				case 210: return TravelToDistrictTyped("dist_starlight_city");
				case 211: return TravelToDistrictTyped("dist_home_shop");
				case 212: return TravelToDistrictTyped("dist_academy");
				case 213: return TravelToDistrictTyped("dist_commercial");
				case 214: return TravelToDistrictTyped("dist_waterfront");
				case 215: return TravelToDistrictTyped("dist_amphitheater");
				case 216: // 搜寻隐藏卡包
				{
					if (_state.Stamina < 16)
						return FailCommand("体力不足（需要 16 体力），先休整恢复后再搜寻隐藏补给吧。");
					return RunScriptedExplorationCommand("on_cmd_hunt_pack", room.Id, "", "已完成隐藏补给搜寻。");
				}
				case 217: // 街头打听情报
					return RunScriptedExplorationCommand("on_cmd_gather_intel", room.Id, "", "已完成本区情报打听。");
				case 300: // 卡组构筑
				{
					SaveStateSafe();
					_lastStatusMessage = "正在前往卡组构筑工坊…";
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "deck_editor");
				}
				case 400: // 角色情报
				{
					_lastStatusMessage = "已展开同室与同行队伍角色档案。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "character_info");
				}
				case 450: // 卡灵召唤室（灵感源自 eraOCG2 COMF450）
				{
					_lastStatusMessage = "已开启卡灵召唤与星辉店员调度台。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "spirit_chamber");
				}
				case 451: // 一键召唤收藏卡灵
					return BatchSummonFavoritesTyped();
				case 452: // 派驻/撤回当前目标为卡店店员
				{
					if (target is null)
						return FailCommand("当前房间没有可派驻/撤回的伙伴或卡灵。");
					return ToggleShopStaffTyped(target.Id);
				}
				case 453: // 收回同室所有卡灵回卡中
				{
					var roomSpirits = _state.Npcs.Where(n => n.IsCardSpirit && string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal)).ToList();
					if (roomSpirits.Count == 0)
						return FailCommand("当前房间暂无已具现的卡灵。");
					foreach (var sp in roomSpirits)
					{
						sp.CurrentRoomId = "";
						sp.IsFollowingPlayer = false;
						sp.CompanionOrder = 0;
						sp.ThoughtTag = "静候于卡组之中";
					}
					EnsureValidTargetInCurrentRoom();
					AppendSystemEntry($"已将同室 {roomSpirits.Count} 位卡灵安然收回卡片。");
					return CommitCommand($"已将同室 {roomSpirits.Count} 位卡灵收回卡片。");
				}
				case 454: // 店铺货架巡检
					return RunScriptedExplorationCommand("on_cmd_inspect_shop", room.Id, "", "已完成店铺巡检。");
				case 455: // 街头宣传卡店
				{
					if (_state.Stamina < 12)
						return FailCommand("体力不足（需要 12 体力），先休息一下再发传单吧。");
					return RunScriptedExplorationCommand("on_cmd_promote_shop", room.Id, "", "已完成街头宣传。");
				}
				case 456: // 珍稀闪卡布展
					return RunScriptedExplorationCommand("on_cmd_foil_showcase", room.Id, "", "已完成闪卡布展。");
				case 457: // 切换叙事司书（动态遍历 EraScript data/storytellers/*.erc 注册的全部司书！）
				{
					IReadOnlyList<EgoStorytellerProfile> allProfiles = _storyteller.Profiles;
					int curIdx = -1;
					for (int i = 0; i < allProfiles.Count; i++)
					{
						if (allProfiles[i].Id.Equals(_storyteller.ActiveStorytellerId, StringComparison.OrdinalIgnoreCase))
						{ curIdx = i; break; }
					}
					string nextSt = allProfiles.Count > 0
						? allProfiles[(curIdx + 1 + allProfiles.Count) % allProfiles.Count].Id
						: "order_cass";
					_storyteller.SetStoryteller(nextSt);
					var snapSt = _storyteller.GetSnapshot();
					string stLabel = snapSt.TryGetValue("storyteller_name", out var nm) ? nm?.ToString() ?? nextSt : nextSt;
					return CommitCommand($"叙事司书已切换为：{stLabel}。");
				}
				case 458: // 立即接收新街区电报
				{
					_storyteller.TriggerNow(room.DistrictId, null);
					return CommitCommand("已接收一条新的星辉城市通告电报！");
				}
				case 459: // 打开世界多槽位存档窗
				{
					_lastStatusMessage = "已打开世界多槽位存读档管理面板。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "save_load_modal");
				}
				case 500: // 星轨分支迷宫塔
				{
					_lastStatusMessage = "已接入星轨分支迷宫塔终端。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "dungeon_tower");
				}
				default:
					if (TryPrepareEraScriptCommandLocked(commandCode, out EraCommandDef? eraCmd, out string eraRoomId, out string eraTargetId) && eraCmd is not null)
					{
						// Break out of lock to invoke EraScript command hook safely!
						pendingEraCmd = (eraCmd, eraRoomId, eraTargetId);
						break;
					}
					return new ExplorationActionOutcome(false, $"未知指令编号：[{commandCode}]", BuildExplorationSnapshotInternal());
			}
		}

		if (pendingEraCmd is { } exec)
			return ExecutePreparedEraScriptCommand(exec.Cmd, exec.RoomId, exec.TargetId);
		return new ExplorationActionOutcome(false, $"未知指令编号：[{commandCode}]", GetExplorationSnapshot());
	}

	private ExplorationActionOutcome FailCommand(string message)
	{
		_lastStatusMessage = message;
		return new ExplorationActionOutcome(false, message, BuildExplorationSnapshotInternal());
	}

	private ExplorationActionOutcome CommitCommand(string message)
	{
		_lastStatusMessage = message;
		_snapshotRevision++;
		SaveStateSafe();
		return new ExplorationActionOutcome(true, message, BuildExplorationSnapshotInternal());
	}

	private ExplorationActionOutcome RunScriptedExplorationCommand(string ruleFunctionName, string roomId, string targetId, string fallbackStatus)
	{
		if (!string.IsNullOrWhiteSpace(targetId))
			AnchorRoomNpcsLocked(roomId, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule(ruleFunctionName, roomId, targetId);
		if (!handled)
			return FailCommand($"未找到或未能执行外部指令规则：{ruleFunctionName}");

		string msg = string.IsNullOrWhiteSpace(_lastStatusMessage) ? fallbackStatus : _lastStatusMessage;
		return CommitCommand(msg);
	}

	/// <summary>Summons an unlocked Card Spirit directly into the player's current room.</summary>
	public ExplorationActionOutcome SummonSpiritToCurrentRoomTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, "未找到该卡灵档案。", BuildExplorationSnapshotInternal());
			if (!spirit.IsUnlocked)
				return new ExplorationActionOutcome(false, $"「{spirit.Name}」尚未唤醒！可通过卡店拆包、卡灵共鸣赌约或迷宫塔精锐战唤醒。", BuildExplorationSnapshotInternal());

			RpgRoomDef room = GetCurrentRoomInternal();
			spirit.CurrentRoomId = room.Id;
			spirit.ThoughtTag = "卡灵具现中 · 响应主人的召唤";
			spirit.Mood = MathF.Min(100f, spirit.Mood + 8f);
			_state.SelectedTargetNpcId = spirit.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(spirit.Id, 240);

			bool kojoPlayed = _worldScriptEngine is not null &&
				_worldScriptEngine.TryInvokeKojoEvent([$"world_spirit_summon_{spirit.Id}", "world_spirit_summon_default"], spirit.Id);
			if (!kojoPlayed)
				AppendSystemEntry($"已将卡灵「{spirit.Name}」召唤至【{room.Name}】。");

			_lastStatusMessage = $"✦ 已将卡灵「{spirit.Name}」召唤至【{room.Name}】！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Returns a summoned Card Spirit back into card form (removes from room &amp; party cleanly).</summary>
	public ExplorationActionOutcome DismissSpiritToCardTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, "未找到该卡灵。", BuildExplorationSnapshotInternal());

			spirit.CurrentRoomId = "";
			spirit.IsFollowingPlayer = false;
			spirit.CompanionOrder = 0;
			spirit.ThoughtTag = "静候于卡组之中";
			EnsureValidTargetInCurrentRoom();

			AppendSystemEntry($"卡灵「{spirit.Name}」化作星辉流光，安然回归卡片之中。");
			_lastStatusMessage = $"已将「{spirit.Name}」收回卡片。";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Batch-summons all favorited unlocked Card Spirits (or all unlocked Card Spirits if none favorited) into the current room.</summary>
	public ExplorationActionOutcome BatchSummonFavoritesTyped()
	{
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			var targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked && n.IsFavorite).ToList();
			if (targets.Count == 0)
				targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked).ToList();

			if (targets.Count == 0)
				return new ExplorationActionOutcome(false, "目前还没有已唤醒的卡灵可供召唤。", BuildExplorationSnapshotInternal());

			foreach (RpgNpcState s in targets)
			{
				s.CurrentRoomId = room.Id;
				s.ThoughtTag = "卡灵具现中 · 全员集结";
				s.Mood = MathF.Min(100f, s.Mood + 6f);
				AnchorNpcInCurrentRoomLocked(s.Id, 240);
			}
			_state.SelectedTargetNpcId = targets[0].Id;
			string names = string.Join("、", targets.Select(static s => s.Name.Split('·')[^1].Trim()));
			AppendNarrationEntry($"你展开卡灵共鸣阵，{names} 同时自卡牌光幕中现身于【{room.Name}】！", $"一键召唤 {targets.Count} 位卡灵");
			_lastStatusMessage = $"✦ 已召唤 {targets.Count} 位卡灵至【{room.Name}】：{names}！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleFavoriteNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.IsFavorite = !npc.IsFavorite;
			if (!npc.IsFavorite)
				npc.FavoriteSlot = 0;
			else if (npc.FavoriteSlot <= 0)
				npc.FavoriteSlot = FindFirstFreeFavoriteSlotLocked();
			_lastStatusMessage = npc.IsFavorite
				? $"★ 已将「{npc.Name}」加入星辉收藏（喜爱{(npc.FavoriteSlot > 0 ? $"{npc.FavoriteSlot}号" : "名单")} · 支持一键召唤）。"
				: $"已取消收藏「{npc.Name}」。";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	private int FindFirstFreeFavoriteSlotLocked()
	{
		for (int slot = 1; slot <= 5; slot++)
		{
			if (!_state.Npcs.Any(n => n.FavoriteSlot == slot))
				return slot;
		}
		return 0;
	}

	public ExplorationActionOutcome SetNpcFavoriteSlotTyped(string npcId, int slot)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			int clamped = Math.Clamp(slot, 0, 5);
			if (clamped == 0 || npc.FavoriteSlot == clamped)
			{
				npc.FavoriteSlot = 0;
				npc.IsFavorite = false;
				_lastStatusMessage = $"已取消「{npc.Name}」的喜爱槽位标记。";
			}
			else
			{
				foreach (RpgNpcState other in _state.Npcs)
				{
					if (!ReferenceEquals(other, npc) && other.FavoriteSlot == clamped)
						other.FavoriteSlot = 0;
				}
				npc.FavoriteSlot = clamped;
				npc.IsFavorite = true;
				_lastStatusMessage = $"★ 已将「{npc.Name}」设为喜爱 {clamped} 号！";
			}
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcSpeechProfileTyped(string npcId, string speechStyleKey, string customColorHex)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.SpeechStyleKey = (speechStyleKey ?? "").Trim();
			string cleanHex = (customColorHex ?? "").Trim();
			if (!string.IsNullOrEmpty(cleanHex) && !cleanHex.StartsWith('#'))
				cleanHex = "#" + cleanHex;
			npc.CustomDialogColorHex = cleanHex.Length is 7 or 9 ? cleanHex : "";
			if (!string.IsNullOrEmpty(npc.CustomDialogColorHex))
				npc.AccentHex = npc.CustomDialogColorHex;

			string styleLabel = string.IsNullOrEmpty(npc.SpeechStyleKey) ? "默认口上" : npc.SpeechStyleKey;
			_lastStatusMessage = $"✦ 已更新「{npc.Name}」的通用台词与配色：[{styleLabel}]";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome GiveShopItem(string npcId, string productId)
	{
		lock (_sync)
		{
			var npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id == npcId);
			if (npc is null) return new(false, "没有可收礼的角色。", BuildExplorationSnapshotInternal());
			var (name, amount) = _cardShop.ConsumeGift(productId);
			if (amount == 0) return new(false, "该商品已不在库存中。", BuildExplorationSnapshotInternal());
			npc.ReceivedGoods ??= [];
			npc.ReceivedGoods[productId] = npc.ReceivedGoods.GetValueOrDefault(productId) + 1;
			int delta = Math.Min(999 - npc.Favorability, amount);
			npc.Favorability += delta;
			return RecordMarketInteraction($"{npc.Name} 收下了「{name}」 · 好感 +{delta}");
		}
	}

	internal ExplorationActionOutcome SetNpcDeck(string npcId, DeckOptionInfo? option)
	{
		lock (_sync)
		{
			var npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id == npcId);
			if (npc is null || option is null)
				return new(false, "角色或可用卡组不存在。", BuildExplorationSnapshotInternal());
			npc.PreferredDeckId = option.Id;
			npc.CustomDeckLabel = option.DisplayName;
			return RecordMarketInteraction($"{npc.Name} 下次决斗将使用「{option.DisplayName}」。");
		}
	}

	private ExplorationActionOutcome RecordMarketInteraction(string message)
	{
		AppendSystemEntry(message);
		_lastStatusMessage = message;
		_snapshotRevision++;
		SaveStateSafe();
		return new(true, message, BuildExplorationSnapshotInternal());
	}

	public ExplorationActionOutcome ToggleShopStaffTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());
			if (!npc.IsUnlocked)
				return new ExplorationActionOutcome(false, "尚未唤醒该卡灵，无法派遣驻店。", BuildExplorationSnapshotInternal());

			(bool assigned, string msg) = _cardShop.ToggleShopStaff(npc.Id, npc.Name, npc.AccentHex, npc.Favorability);
			if (!assigned && !npc.AssignedToShop)
				return new(false, msg, BuildExplorationSnapshotInternal());
			npc.AssignedToShop = assigned;
			if (assigned && !npc.IsFollowingPlayer)
			{
				npc.CurrentRoomId = "home_shop_floor";
				npc.ThoughtTag = "驻守星辉卡店 · 招呼来客";
			}
			else if (!assigned)
			{
				npc.ThoughtTag = npc.IsCardSpirit ? "卡灵待命中" : "自由活动";
			}
			AppendSystemEntry(msg);
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcOutfitTagTyped(string npcId, string outfitTag)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.OutfitTag = string.IsNullOrWhiteSpace(outfitTag) ? "BODY" : outfitTag.Trim().ToUpperInvariant();
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, $"已保存「{npc.Name}」的服装设定。", BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Attempts to awaken a locked Card Spirit matching a pulled card code (or next locked spirit on SR/UR/SER resonance).
	/// Returns the awakened spirit's display name if newly unlocked, else null.
	/// </summary>
	public string? HandleCardPulledResonance(int cardCode, CardShopRarity rarity)
	{
		lock (_sync)
		{
			// 1. Direct linked card code match always awakens that Card Spirit!
			RpgNpcState? direct = _state.Npcs.FirstOrDefault(n =>
				n.IsCardSpirit && !n.IsUnlocked && n.LinkedCardCode == cardCode);
			if (direct is not null)
				return UnlockSpiritInternal(direct, "从卡包抽出的对应实体卡片中感受到了强烈的灵魂共鸣");

			// 2. High-rarity pulls (UR/SER, or 35% on SR) awaken the next locked Card Spirit!
			bool rollResonance = rarity >= CardShopRarity.UR || (rarity == CardShopRarity.SR && _rng.Next(100) < 35);
			if (!rollResonance)
				return null;

			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;

			return UnlockSpiritInternal(nextLocked, $"从 [{rarity}] 罕贵闪卡中感受到了跨越次元的灵魂共鸣");
		}
	}

	/// <summary>Awakens the next locked Card Spirit from a major milestone (Dungeon Elite/Boss or Spirit Resonance Wager).</summary>
	public string? UnlockNextSpiritForMilestone(string reason)
	{
		lock (_sync)
		{
			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;
			return UnlockSpiritInternal(nextLocked, reason);
		}
	}

	private string UnlockSpiritInternal(RpgNpcState spirit, string reason)
	{
		spirit.IsUnlocked = true;
		spirit.ThoughtTag = "灵魂共鸣已唤醒 · 可在 [卡灵] 面板召唤";
		AppendIncidentEntry(
			$"✦ 卡灵唤醒 · {spirit.Name}",
			$"你{reason}——感受到了《{spirit.Name}》的灵魂共鸣！现在可在【卡灵召唤 [450]】面板随时将之具现至当前房间。",
			spirit.AccentHex);
		_snapshotRevision++;
		SaveStateSafe();
		return spirit.Name;
	}

	private ExplorationActionOutcome WrapLegacyOutcome(IReadOnlyDictionary<string, object?> res)
	{
		bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
		string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
		_lastStatusMessage = msg;
		_snapshotRevision++;
		return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
	}

	/// <summary>Moves the player to another room inside the current district (+5 min) or across a connected district (+15 min).</summary>
	public IReadOnlyDictionary<string, object?> MoveToRoom(string targetRoomId)
	{
		lock (_sync)
		{
			if (!_roomsById.TryGetValue(targetRoomId ?? "", out RpgRoomDef? target))
				return BuildResult(false, $"未找到目标地点：{targetRoomId}");

			if (string.Equals(_state.CurrentRoomId, target.Id, StringComparison.Ordinal))
				return BuildResult(true, $"你已经在【{target.Name}】了。");

			RpgRoomDef current = GetCurrentRoomInternal();
			bool sameDistrict = string.Equals(current.DistrictId, target.DistrictId, StringComparison.Ordinal);

			// Move all accompanying party members synchronously with the player!
			var companions = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();
			foreach (RpgNpcState comp in companions)
				comp.CurrentRoomId = target.Id;

			string partySuffix = companions.Count == 0
				? ""
				: (companions.Count <= 3
					? $"（与 {string.Join("、", companions.Select(static c => c.Name.Split('·')[^1].Trim()))} 同行）"
					: $"（与 {string.Join("、", companions.Take(3).Select(static c => c.Name.Split('·')[^1].Trim()))} 等 {companions.Count} 人同行）");

			if (sameDistrict)
			{
				int manhattan = Math.Abs(current.GridX - target.GridX) + Math.Abs(current.GridY - target.GridY);
				int mins = manhattan <= 1 ? 5 : 10;
				// Anchor everyone already waiting in the destination room so they never vanish on the tick you arrive!
				AnchorRoomNpcsLocked(target.Id, 150);
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				AppendDividerEntry($"{GetDistrictInternal(target.DistrictId).Name} · {target.Name}{partySuffix}  ·  +{mins}分");
				AppendNarrationEntry(target.Description);
				AdvanceTimeInternal(mins);
			}
			else
			{
				int mins = 15;
				AnchorRoomNpcsLocked(target.Id, 150);
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				RpgDistrictDef destDist = GetDistrictInternal(target.DistrictId);
				string curCityId = _openWorld.ResolveCityIdForRoom(current.Id);
				if (!string.Equals(curCityId, destDist.CityId, StringComparison.OrdinalIgnoreCase))
					_overworldLayout = _openWorld.GetCityOverworldLayout(destDist.CityId);
				AppendDividerEntry($"磁浮抵达 · {destDist.Name} · {target.Name}{partySuffix}  ·  +{mins}分");
				AppendNarrationEntry(target.Description);
				if (companions.Count > 0)
				{
					AppendNpcSpeechEntry(companions[0], $"抵达{destDist.Name}了！{CurrentPlayerProfile.Name}，看看周围有哪些决斗者或新鲜委托吧。");
				}
				AdvanceTimeInternal(mins);
			}

			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"已抵达【{target.Name}】{partySuffix}");
		}
	}

	/// <summary>Invites a character in the current room to join the player's traveling companion party (unlimited companions).</summary>
	public IReadOnlyDictionary<string, object?> InviteCompanion(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return BuildResult(false, "当前地点没有可邀请同行的角色。");
			if (npc.IsFollowingPlayer)
				return BuildResult(true, $"「{npc.Name}」已经在你的同行队伍中了。");

			int curCount = _state.Npcs.Count(static n => n.IsFollowingPlayer);
			int nextOrder = _state.Npcs.Where(static n => n.IsFollowingPlayer).Select(static n => n.CompanionOrder).DefaultIfEmpty(0).Max() + 1;
			npc.IsFollowingPlayer = true;
			npc.CompanionOrder = nextOrder;
			npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
			npc.ThoughtTag = nextOrder == 1 ? "主搭档 · 随时可 2v2 联手" : "同行中 · 随你漫步星辉城";
			npc.Mood = MathF.Min(100f, npc.Mood + 10f);
			npc.Favorability = Math.Clamp(npc.Favorability + 8, 0, 999);
			_state.SelectedTargetNpcId = npc.Id;

			AppendNarrationEntry(
				$"你向 {npc.Name} 发出同行邀请。对方轻快地将卡组收进腰间卡盒，自然地迈步站到你的身侧。",
				"“一起去逛逛街区、顺便打双打吧”");
			AppendNpcSpeechEntry(npc,
				$"好呀，{CurrentPlayerProfile.Name}！跟你一起在星辉城里到处转转肯定比一个人有趣多了。要是遇到强敌或踢馆的，随时拉我一起打 2v2 搭档双打哦！");
			AppendThoughtEntry($"队伍里多了一位默契搭档（当前同行 {curCount + 1} 人），不管是切磋还是逛店都更热闹了。");

			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"「{npc.Name}」已加入同行队伍（当前 {curCount + 1} 人）。");
		}
	}

	/// <summary>Invites every unlocked character currently in the player's room to join the traveling party (unlimited).</summary>
	public ExplorationActionOutcome InviteAllPresentCompanionsTyped()
	{
		lock (_sync)
		{
			List<RpgNpcState> candidates = _state.Npcs
				.Where(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal) && !n.IsFollowingPlayer)
				.OrderByDescending(static n => n.Favorability)
				.ToList();
			if (candidates.Count == 0)
			{
				string msgNone = "当前房间内所有角色都已在同行队伍中。";
				_lastStatusMessage = msgNone;
				return new ExplorationActionOutcome(false, msgNone, BuildExplorationSnapshotInternal());
			}

			int nextOrder = _state.Npcs.Where(static n => n.IsFollowingPlayer).Select(static n => n.CompanionOrder).DefaultIfEmpty(0).Max() + 1;
			foreach (RpgNpcState npc in candidates)
			{
				npc.IsFollowingPlayer = true;
				npc.CompanionOrder = nextOrder++;
				npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
				npc.ThoughtTag = npc.CompanionOrder == 1 ? "主搭档 · 随时可 2v2 联手" : "同行中 · 随你漫步星辉城";
				npc.Mood = MathF.Min(100f, npc.Mood + 6f);
			}

			int totalParty = _state.Npcs.Count(static n => n.IsFollowingPlayer);
			string summary = candidates.Count <= 3
				? string.Join("、", candidates.Select(static n => n.Name.Split('·')[^1].Trim()))
				: $"{string.Join("、", candidates.Take(3).Select(static n => n.Name.Split('·')[^1].Trim()))} 等 {candidates.Count} 人";
			string msg = $"已邀请 {summary} 一起同行（当前同行共 {totalParty} 人）。";
			AppendDividerEntry($"全室集结同行 · +{candidates.Count} 人（队伍共 {totalParty} 人）");
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Politely parts ways with one traveling companion (or <c>"all"</c> to dissolve the entire party).</summary>
	public IReadOnlyDictionary<string, object?> DismissCompanion(string npcId)
	{
		lock (_sync)
		{
			if (string.Equals(npcId, "all", StringComparison.OrdinalIgnoreCase))
			{
				var allComps = _state.Npcs.Where(static n => n.IsFollowingPlayer).ToList();
				if (allComps.Count == 0)
					return BuildResult(false, "当前没有正在同行的角色。");
				foreach (var c in allComps)
				{
					c.IsFollowingPlayer = false;
					c.CompanionOrder = 0;
					c.CurrentJob = RpgNpcJobKind.WanderSocialize;
					c.ThoughtTag = "自由活动 · 漫步街区";
					AnchorNpcInCurrentRoomLocked(c.Id, 120);
				}
				AppendDividerEntry($"已解散同行队伍（{allComps.Count} 位伙伴各自自由活动）");
				_snapshotRevision++;
				SaveStateSafe();
				return BuildResult(true, "已与所有同行伙伴暂别。");
			}

			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return BuildResult(false, "该角色目前不在同行队伍中。");

			npc.IsFollowingPlayer = false;
			npc.CompanionOrder = 0;
			npc.CurrentJob = RpgNpcJobKind.WanderSocialize;
			npc.ThoughtTag = "自由活动 · 整理卡组";
			AnchorNpcInCurrentRoomLocked(npc.Id, 120);

			// Re-compact CompanionOrder so slot #1 stays valid lead partner
			int ord = 1;
			foreach (RpgNpcState rem in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				rem.CompanionOrder = ord++;
				if (rem.CompanionOrder == 1)
					rem.ThoughtTag = "主搭档 · 随时可 2v2 联手";
			}

			AppendNpcSpeechEntry(npc, $"今天一路同行很开心，{CurrentPlayerProfile.Name}！我先在这附近逛逛，想找我打牌随时再叫我。");
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"已与「{npc.Name}」暂别同行。");
		}
	}

	/// <summary>Transits to another District on the Cross-District Orbital Transit map (lands at its entry room, +15 min).</summary>
	public IReadOnlyDictionary<string, object?> TravelToDistrict(string districtId)
	{
		if (!_districtsById.TryGetValue(districtId ?? "", out RpgDistrictDef? dist))
		{
			lock (_sync)
				return BuildResult(false, $"未知城区：{districtId}");
		}
		return MoveToRoom(dist.EntryRoomId);
	}

	/// <summary>Selects a present NPC in the current room as the active <c>TARGET</c>.</summary>
	public IReadOnlyDictionary<string, object?> SelectTargetNpc(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return BuildResult(false, "该角色当前不在同一地点。");

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			AnchorNpcInCurrentRoomLocked(npc.Id, 180);
			_snapshotRevision++;
			return BuildResult(true, $"已将对话与互动对象切换为「{npc.Name}」。");
		}
	}

	/// <summary>Executes an exploration action command and appends structured narrative entries.</summary>
	public IReadOnlyDictionary<string, object?> ExecuteAction(string actionId, string? targetNpcId = null)
	{
		lock (_sync)
		{
			string act = (actionId ?? "").Trim().ToLowerInvariant();
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(targetNpcId);

			switch (act)
			{
				case "talk":
					return ExecuteTalkInternal(room, target);

				case "group_chat":
					return ExecuteGroupChatInternal(room);

				case "gift":
					return ExecuteGiftInternal(room, target);

				case "explore":
					return ExecuteExploreInternal(room);

				case "rest":
					return ExecuteRestInternal(room);

				case "sleep":
					return ExecuteSleepInternal(room);

				case "train_deck":
					return ExecuteTrainDeckInternal(room);

				case "wait":
					AppendSystemEntry($"你在【{room.Name}】稍作停留，静观往来决斗者（+20 分钟）。");
					AdvanceTimeInternal(20);
					EnsureValidTargetInCurrentRoom();
					_snapshotRevision++;
					SaveStateSafe();
					return BuildResult(true, "时间推进了 20 分钟。");

				default:
					return BuildResult(false, $"未知指令：{actionId}");
			}
		}
	}

	public ExplorationActionOutcome RecordDuelOutcomeTyped(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? partnerNpcId = null,
		bool isTagDuel = false,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly")
	{
		var res = RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId, wagerKind);
		return WrapLegacyOutcome(res);
	}

	/// <summary>
	/// Records the true outcome of a 1v1 or 2v2 duel launched from the exploration world, updates stats/favorability/storyteller,
	/// and appends a rich post-duel narrative scene into the feed.
	/// </summary>
	public IReadOnlyDictionary<string, object?> RecordDuelOutcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly") =>
		RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId: null, isTagDuel: false, incidentId, shopCustomerId, wagerKind);

	private Dictionary<string, object?> RecordDuelOutcomeInternal(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId,
		string? partnerNpcId,
		bool isTagDuel,
		string? incidentId,
		string? shopCustomerId,
		string wagerKind = "friendly")
	{
		lock (_sync)
		{
			int stamCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_stamina_cost", out int sc)) ? sc : 14;
			int spirCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_spirit_cost", out int spc)) ? spc : 10;
			int moodDelta = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_mood_delta", out int md, playerWon)) ? md : (playerWon ? 10 : -4);

			_state.TotalDuelsPlayed++;
			if (playerWon) _state.TotalDuelsWon++;
			_state.Stamina = Math.Max(0, _state.Stamina - stamCost);
			_state.Spirit = Math.Max(0, _state.Spirit - spirCost);
			_state.Mood = Math.Clamp(_state.Mood + moodDelta, 0, 100);

			IReadOnlyDictionary<string, object?>? shopSnap = null;
			IReadOnlyDictionary<string, object?>? stSnap = null;
			string headline;
			string modeTag = isTagDuel ? "2v2 双打" : "1v1 决斗";
			DuelWagerDefinition wager = EraDuelBridgeService.GetWagerDefinition(wagerKind);

			if (!string.IsNullOrWhiteSpace(incidentId))
			{
				var res = _storyteller.ResolveIncident(incidentId, playerWon || isDraw);
				headline = res.TryGetValue("message", out var m) && m is string s ? s : (playerWon ? "事件决斗胜利！" : "事件决斗惜败。");
				if (res.TryGetValue("card_shop_snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
					shopSnap = sdict;
				if (res.TryGetValue("snapshot", out var sts) && sts is IReadOnlyDictionary<string, object?> stdict)
					stSnap = stdict;

				AppendIncidentEntry(
					playerWon ? $"事件{modeTag}凯旋" : $"事件{modeTag}惜败",
					$"经过 {Math.Max(1, turns)} 回合的激战——{headline}",
					playerWon ? "#4ADEB8" : "#F26D7D");
				AppendThoughtEntry(playerWon
					? "果然在星辉城里，没有什么麻烦是一副顺手的「Ego」卡组解决不了的……今天又进账不少。"
					: "刚才的展开差了一点点节奏……回去在卡组构筑里微调几张 Ego 魔陷，下次一定赢回来。");
			}
			else if (!string.IsNullOrWhiteSpace(shopCustomerId))
			{
				if (playerWon)
				{
					var res = _cardShop.ClaimDuelReward(shopCustomerId);
					headline = res.TryGetValue("message", out var m) && m is string s ? s : "以牌促单成功！";
					if (res.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
						shopSnap = sdict;
					AppendIncidentEntry("以牌促单大成功", headline, "#E6C682");
				}
				else
				{
					headline = "以牌促单惜败，顾客笑着收起卡组离开了柜台。";
					AppendSystemEntry(headline);
				}
			}
			else
			{
				RpgNpcState? npc = !string.IsNullOrWhiteSpace(npcId)
					? _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal))
					: ResolveTargetInternal(null);

				int baseCoins = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_base_coins", out int bc, playerWon, isTagDuel))
					? bc
					: (playerWon ? (isTagDuel ? 160 : 120) : 45);
				int baseRep = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_base_rep", out int br, playerWon, isTagDuel))
					? br
					: (playerWon ? (isTagDuel ? 12 : 8) : 2);
				int bonusCoins = playerWon ? wager.WinDpBonus : 0;
				int bonusRep = playerWon ? wager.WinRepBonus : 0;
				int bonusCard = (playerWon && wager.GrantsBonusCardOnWin) ? OriginalEgoArchetypePack.EgoAceDragonCode : 0;
				int totalCoins = baseCoins + bonusCoins;
				int totalRep = baseRep + bonusRep;

				string wagerNote = "";
				if (!playerWon && !isDraw && wager.Kind != DuelWagerKind.Friendly)
				{
					if (wager.LoseDpPenalty > 0)
					{
						(int curCoins, _, _) = _cardShop.GetEconomySummary();
						int deduct = Math.Min(curCoins, wager.LoseDpPenalty);
						if (deduct > 0)
							_cardShop.TrySpendCoins(deduct, $"【{wager.Label}】赌约履约结算");
					}
					if (wager.LoseStaminaPenalty > 0)
						_state.Stamina = Math.Max(0, _state.Stamina - wager.LoseStaminaPenalty);
					if (wager.LoseSpiritPenalty > 0)
						_state.Spirit = Math.Max(0, _state.Spirit - wager.LoseSpiritPenalty);
					wagerNote = $" · 赌约履约（{wager.RiskSummary}）";
				}
				else if (playerWon && wager.Kind != DuelWagerKind.Friendly)
				{
					wagerNote = $" · 【{wager.Label}】大胜（{wager.RewardSummary}）";
				}

				var reward = _cardShop.GrantStorytellerReward(totalCoins, totalRep, bonusCard, wager.WinCardRarity,
					playerWon ? $"街区{modeTag}·{wager.Label}" : "切磋参与奖");
				if (reward.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
					shopSnap = sdict;

				headline = playerWon
					? $"{modeTag}胜利（{Math.Max(1, turns)} 回合）！获得 +{totalCoins} DP、口碑 +{totalRep}{wagerNote}。"
					: $"{modeTag}落幕（{Math.Max(1, turns)} 回合），获得切磋经验{wagerNote}。";

				AppendIncidentEntry(
					playerWon ? $"{modeTag}凯旋 · {wager.ShortBadge}" : $"{modeTag}复盘 · {wager.ShortBadge}",
					headline,
					playerWon ? wager.AccentHex : "#8497B8");
				if (npc is not null)
				{
					npc.DuelsFought++;
					int favDelta = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_duel_npc_favor_delta", out int fd, playerWon, wager.WinFavorBonus))
						? fd
						: (playerWon ? 24 + wager.WinFavorBonus : 14);
					npc.Favorability = Math.Clamp(npc.Favorability + favDelta, 0, 999);
					npc.DuelDrive = MathF.Max(12f, npc.DuelDrive - 35f);
					npc.Mood = MathF.Min(100f, npc.Mood + 12f);

					int safeTurns = Math.Max(1, turns);
					_worldScriptEngine?.TryInvokeKojoEvent(
						[$"world_duel_aftermath_{npc.Id}", "world_duel_aftermath_default"],
						npc.Id,
						rt =>
						{
							rt.SetGlobal("duel_won", playerWon);
							rt.SetGlobal("duel_turns", safeTurns);
						});
				}

				// Spirit Resonance Wager / Shadow Trial win awakens a locked Card Spirit!
				if (playerWon && wager.BoostsSpiritUnlock)
				{
					RpgNpcState? lockedSpirit = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
					if (lockedSpirit is not null)
						UnlockSpiritInternal(lockedSpirit, $"在【{wager.Label}】的激烈决斗胜利后与卡片产生了深层共鸣");
				}
			}

			// Award 2v2 Tag Duel bond bonus & celebratory dialogue to participating companion!
			if (isTagDuel && !string.IsNullOrWhiteSpace(partnerNpcId))
			{
				RpgNpcState? partner = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, partnerNpcId, StringComparison.Ordinal));
				if (partner is not null)
				{
					int bondGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_tag_partner_bond_gain", out int bg, playerWon))
						? bg
						: (playerWon ? 32 : 18);
					partner.DuelsFought++;
					partner.Favorability = Math.Clamp(partner.Favorability + bondGain, 0, 999);
					partner.Mood = MathF.Min(100f, partner.Mood + 15f);
					_worldScriptEngine?.TryInvokeKojoEvent(
						[$"world_tag_partner_{partner.Id}", "world_tag_partner_aftermath"],
						partner.Id,
						rt =>
						{
							rt.SetGlobal("duel_won", playerWon);
							rt.SetGlobal("duel_bond_gain", bondGain);
						});
				}
			}

			AnchorRoomNpcsLocked(_state.CurrentRoomId, 180);
			AdvanceTimeInternal(25);
			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			SaveStateSafe();

			var outRes = BuildResult(true, headline);
			if (shopSnap is not null) outRes["card_shop_snapshot"] = shopSnap;
			if (stSnap is not null) outRes["storyteller_snapshot"] = stSnap;
			return outRes;
		}
	}

	/// <summary>Finds which 2D room a Storyteller incident occupies right now (used for glowing cell markers &amp; quick travel).</summary>
	public string ResolveRoomForIncident(IReadOnlyDictionary<string, object?> incident)
	{
		string zoneId = incident.TryGetValue("zone_id", out var z) ? z?.ToString() ?? "" : "";
		string poiKind = incident.TryGetValue("poi_kind", out var p) ? p?.ToString() ?? "" : "";

		string distId = zoneId switch
		{
			"zone_home_shop" or "dist_home_shop" => "dist_home_shop",
			"zone_duel_academy" or "dist_academy" => "dist_academy",
			"zone_commercial_plaza" or "dist_commercial" => "dist_commercial",
			"zone_east_waterfront" or "dist_waterfront" => "dist_waterfront",
			"zone_south_amphitheater" or "dist_amphitheater" => "dist_amphitheater",
			_ => "dist_starlight_city",
		};

		RpgRoomPoiKind desired = poiKind switch
		{
			"RaidEntry" => RpgRoomPoiKind.RaidEntry,
			"DropPodSpot" => RpgRoomPoiKind.DropPodSpot,
			"CaravanPlaza" => RpgRoomPoiKind.CaravanPlaza,
			"ArenaCourt" => RpgRoomPoiKind.ArenaCourt,
			"ShopCounter" => RpgRoomPoiKind.ShopCounter,
			_ => RpgRoomPoiKind.CaravanPlaza,
		};

		RpgRoomDef? match = _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId && r.PoiKind == desired)
			?? _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId);
		return match?.Id ?? "city_hall";
	}

	public void SaveNow()
	{
		lock (_sync)
			SaveStateSafe();
	}

	// -------------------------------------------------------------------------
	// Action Implementations (Stationery Dialogue Beats!)
	// -------------------------------------------------------------------------

	private Dictionary<string, object?> ExecuteTalkInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, $"【{room.Name}】目前没有可以交谈的角色。试试移动去其他房间吧！");

		if (_state.Spirit < 5)
			return BuildResult(false, "精气不足，先休息片刻或回据点睡一觉再聊天吧！");

		// Anchor target and roommates BEFORE executing kojo / World.advance_time so nobody walks out mid-conversation!
		AnchorRoomNpcsLocked(room.Id, 180);
		AnchorNpcInCurrentRoomLocked(target.Id, 180);

		int favGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("on_action_talk_stats", out int scriptedFav, target.Id))
			? scriptedFav
			: 14;
		int stageForBeat = target.TalkStage;
		target.TalkStage++;

		string arch = (target.PersonalityArchetype ?? "").Trim().ToLowerInvariant();
		bool kojoPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(
				[$"world_talk_{target.Id}", $"world_talk_arch_{arch}", "world_talk_default"],
				target.Id,
				rt => rt.SetGlobal("talk_stage", stageForBeat));
		if (!kojoPlayed)
		{
			AppendNarrationEntry($"你在【{room.Name}】与 {target.Name} 进行了交流。");
			AppendNpcSpeechEntry(target, $"你好，{CurrentPlayerProfile.Name}。");
			AppendThoughtEntry("交谈加深了彼此的了解。");
			AppendPlayerSpeechEntry("有空一起切磋一局吧。");
		}

		if (_worldScriptEngine is null || !_worldScriptEngine.TryInvokeBoolRule("on_action_talk_complete", target.Id, favGain))
		{
			AppendSystemEntry($"与「{target.Name}」交流完毕（好感度 +{favGain} → {target.Favorability} · 耗时 15 分钟）。");
			AdvanceTimeInternal(15);
			_lastStatusMessage = $"与「{target.Name}」畅聊了一番（好感度 +{favGain}）。";
		}

		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteGroupChatInternal(RpgRoomDef room)
	{
		int inRoomCount = InteractionIdsLocked().Length;
		if (inRoomCount < 2)
			return BuildResult(false, "需要至少 2 位角色同处一室才能开启全员畅谈，先邀请伙伴同行或前往热闹的决斗大厅吧。");

		if (_state.Spirit < 8)
			return BuildResult(false, "精气不足，先休息片刻再一起聊天吧！");

		AnchorRoomNpcsLocked(room.Id, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_group_chat", room.Id);
		if (!handled)
			return BuildResult(false, "未能执行全员畅谈脚本规则。");

		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteGroupGiftInternal(RpgRoomDef room)
	{
		int inRoomCount = InteractionIdsLocked().Length;
		if (inRoomCount < 2)
			return BuildResult(false, "参与角色已离开，请重新选择多人互动对象。");

		int unitCost = GiftCostLocked();
		int totalCost = unitCost * inRoomCount;
		(int coins, _, _) = _cardShop.GetEconomySummary();
		if (coins < totalCost)
			return BuildResult(false, $"DP 不足（全员赠礼需要 {totalCost} DP）。");

		AnchorRoomNpcsLocked(room.Id, 180);
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_group_gift", room.Id);
		if (!handled)
			return BuildResult(false, $"DP 不足（全员赠礼需要 {totalCost} DP）。");

		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteGiftInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, $"【{room.Name}】当前没有可赠礼的对象。");

		(int coins, _, _) = _cardShop.GetEconomySummary();
		int giftCost = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_cost", out int gc)) ? gc : 60;
		if (coins < giftCost)
			return BuildResult(false, $"DP 不足（选购一份限定 Ego 卡包礼盒需要 {giftCost} DP，当前 {coins} DP）。");

		bool paid = _cardShop.TrySpendCoins(giftCost, $"向「{target.Name}」赠送限定 Ego 主题卡包礼盒");
		if (!paid)
			return BuildResult(false, $"DP 不足（需要 {giftCost} DP）。");

		int favGain = (_worldScriptEngine is not null && _worldScriptEngine.TryInvokeInt("calc_gift_favor_gain", out int fg)) ? fg : 34;
		target.Favorability = Math.Clamp(target.Favorability + favGain, 0, 999);
		target.Mood = MathF.Min(100f, target.Mood + 16f);
		_state.Mood = Math.Min(100, _state.Mood + 8);

		bool kojoPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(
				[$"world_gift_{target.Id}", "world_gift_default"],
				target.Id,
				rt => rt.SetGlobal("gift_cost", giftCost));
		if (!kojoPlayed)
			AppendNpcSpeechEntry(target, $"谢谢你的礼物，{CurrentPlayerProfile.Name}！");

		AppendSystemEntry($"赠礼成功！「{target.Name}」好感度 +{favGain}（当前 {target.Favorability}）。");
		AnchorRoomNpcsLocked(room.Id, 180);
		AnchorNpcInCurrentRoomLocked(target.Id, 180);
		AdvanceTimeInternal(10);
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, $"向「{target.Name}」送出卡包礼盒，好感度 +{favGain}！");
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteExploreInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 12)
			return BuildResult(false, "体力不足（需要至少 12 点体力），先休整或回家睡一觉吧！");

		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_explore", room.Id);
		if (!handled)
			return BuildResult(false, "未能执行街区探索脚本规则。");

		EnsureValidTargetInCurrentRoom();
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		res["storyteller_snapshot"] = _storyteller.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteRestInternal(RpgRoomDef room)
	{
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_rest", room.Id);
		if (!handled)
		{
			_state.Stamina = Math.Min(_state.MaxStamina, _state.Stamina + 20);
			_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 20);
			_lastStatusMessage = $"在【{room.Name}】休整完成。";
		}

		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, _lastStatusMessage);
	}

	private Dictionary<string, object?> ExecuteTrainDeckInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 8)
			return BuildResult(false, "体力不足，先休息一下再模拟演练卡组吧！");

		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_train_deck", room.Id);
		if (!handled)
			return BuildResult(false, "未能执行牌序演练脚本规则。");

		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, _lastStatusMessage);
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteSleepInternal(RpgRoomDef room)
	{
		_lastStatusMessage = "";
		bool handled = _worldScriptEngine is not null && _worldScriptEngine.TryInvokeBoolRule("on_action_sleep", room.Id);
		if (!handled)
		{
			((IEraWorldScriptHost)this).EnsureSleepBedroom();
			((IEraWorldScriptHost)this).AdvanceNextMorning(18, 65, 6);
			_lastStatusMessage = $"已迎来第 {_state.Day} 天清晨。";
		}

		_snapshotRevision++;
		SaveStateSafe();
		OnAutoSaveRequested?.Invoke($"第 {_state.Day} 天清晨自动存档");
		var outRes = BuildResult(true, _lastStatusMessage);
		outRes["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return outRes;
	}

	// -------------------------------------------------------------------------
	// Time Clock & Autonomous Room-Level NPC Daily Routines
	// -------------------------------------------------------------------------

	private void AdvanceTimeInternal(int minutes)
	{
		if (minutes <= 0)
			return;

		_state.MinuteOfDay += minutes;
		if (_state.MinuteOfDay >= 24 * 60)
		{
			_state.MinuteOfDay -= 24 * 60;
			_state.Day++;
			SettleProperties();
			_cardShop.ApplyDailyStaffPassiveRevenue();
			_state.WeatherIndex = _rng.Next(s_weathers.Length);
			AppendSystemEntry($"午夜钟声敲响，迎来第 {_state.Day} 天（{GetWeekdayLabel()} · {GetWeatherLabel()}）。");
		}
		OnWorldClockChanged?.Invoke(_state.Day, GetTimeSlotLabel());

		float simSeconds = minutes * 1.4f;
		_cardShop.TickWorld(simSeconds);
		string activeDist = GetCurrentRoomInternal().DistrictId;
		if (_storyteller.Tick(simSeconds, activeDist))
		{
			var stSnap = _storyteller.GetSnapshot();
			if (stSnap.TryGetValue("incidents", out var listObj) && listObj is List<object?> list && list.Count > 0)
			{
				if (list[^1] is IReadOnlyDictionary<string, object?> latest)
				{
					string incRoom = ResolveRoomForIncident(latest);
					string rName = _roomsById.TryGetValue(incRoom, out var rd) ? rd.Name : "星辉城区";
					AppendIncidentEntry(
						$"星辉电报 · {latest["title"]}",
						$"地点：【{rName}】 · 点击右侧电报详情或前往该街区以决斗解决。",
						latest["accent_hex"]?.ToString() ?? "#38E1FF");
				}
			}
		}

		TickNpcRoomRoutines(minutes, emitPlayerRoomLogs: true);
	}

	private void InitializeNpcStayTimersLocked(int minMinutes = 120)
	{
		_npcStayMinutes.Clear();
		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (!string.IsNullOrWhiteSpace(npc.Id))
				_npcStayMinutes[npc.Id] = minMinutes + _rng.Next(60);
		}
	}

	private void AnchorNpcInCurrentRoomLocked(string? npcId, int minMinutes = 180)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return;
		int cur = _npcStayMinutes.TryGetValue(npcId, out int rem) ? rem : 0;
		if (cur < minMinutes)
			_npcStayMinutes[npcId] = minMinutes;
	}

	private void AnchorRoomNpcsLocked(string? roomId, int minMinutes = 150)
	{
		if (string.IsNullOrWhiteSpace(roomId))
			return;
		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (npc.IsUnlocked && string.Equals(npc.CurrentRoomId, roomId, StringComparison.Ordinal))
				AnchorNpcInCurrentRoomLocked(npc.Id, minMinutes);
		}
	}

	private string? ResolveCanonicalHomeRoomLocked(RpgNpcState npc)
	{
		if (Lease(npc.Id).Building is { } home && _roomsById.ContainsKey(home.Id)) return home.Id;
		EraCharaDef? eraDef = _openWorld.FindCharacter(npc.Id);
		if (eraDef is not null && !string.IsNullOrWhiteSpace(eraDef.HomeRoomId) && _roomsById.ContainsKey(eraDef.HomeRoomId))
			return eraDef.HomeRoomId;
		if (_districtsById.TryGetValue(npc.HomeDistrictId, out RpgDistrictDef? dist) && _roomsById.ContainsKey(dist.EntryRoomId))
			return dist.EntryRoomId;
		return null;
	}

	private void TickNpcRoomRoutines(int minutesElapsed, bool emitPlayerRoomLogs)
	{
		(_, _, bool isShopOpen) = _cardShop.GetEconomySummary();
		bool isNight = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60;
		float scale = minutesElapsed / 10f;

		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (!npc.IsUnlocked || (npc.IsCardSpirit && string.IsNullOrWhiteSpace(npc.CurrentRoomId)))
				continue;

			if (npc.IsFollowingPlayer)
			{
				npc.CurrentRoomId = _state.CurrentRoomId;
				npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
				npc.Mood = Math.Clamp(npc.Mood + 2.0f * scale, 40f, 100f);
				npc.DuelDrive = Math.Clamp(npc.DuelDrive + 4f * scale, 0f, 100f);
				npc.ThoughtTag = npc.CompanionOrder == 1 ? "主搭档 · 跃跃欲试 2v2 双打" : "同行中 · 随你漫步星辉城";
				continue;
			}

			if (npc.AssignedToShop)
			{
				npc.CurrentRoomId = "home_shop_floor";
				npc.CurrentJob = RpgNpcJobKind.VisitCardShop;
				npc.ThoughtTag = "驻守星辉卡店 · 招呼来客";
				continue;
			}

			int stayLeft = _npcStayMinutes.TryGetValue(npc.Id, out int remStay) ? remStay : 120;
			stayLeft = Math.Max(0, stayLeft - Math.Max(0, minutesElapsed));
			_npcStayMinutes[npc.Id] = stayLeft;

			npc.DuelDrive = Math.Clamp(npc.DuelDrive + (npc.CurrentJob == RpgNpcJobKind.SeekDuelArena ? -8f : 7f) * scale, 0f, 100f);
			npc.ShopCuriosity = Math.Clamp(npc.ShopCuriosity + (npc.CurrentJob == RpgNpcJobKind.VisitCardShop ? -10f : (isShopOpen ? 10f : -3f)) * scale, 0f, 100f);
			npc.Rest = Math.Clamp(npc.Rest + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 14f : (isNight ? -9f : -4f)) * scale, 0f, 100f);
			npc.Mood = Math.Clamp(npc.Mood + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 4f : 1.5f) * scale, 20f, 100f);

			RpgNpcJobKind chosenJob;
			RpgRoomPoiKind desiredPoi;
			string thoughtTag;

			if (isShopOpen && npc.ShopCuriosity >= 58f)
			{
				chosenJob = RpgNpcJobKind.VisitCardShop;
				desiredPoi = RpgRoomPoiKind.ShopCounter;
				thoughtTag = "逛决斗者卡店 · 淘选 Ego 单卡";
			}
			else if (npc.DuelDrive >= 66f)
			{
				chosenJob = RpgNpcJobKind.SeekDuelArena;
				desiredPoi = RpgRoomPoiKind.ArenaCourt;
				thoughtTag = $"战意 {(int)MathF.Round(npc.DuelDrive)}% · 决斗场寻战";
			}
			else if (npc.Rest <= 30f || (isNight && npc.Rest <= 58f))
			{
				chosenJob = RpgNpcJobKind.RestAtShelter;
				desiredPoi = RpgRoomPoiKind.ShelterRest;
				thoughtTag = isNight ? "夜间休整 · 构筑新卡组" : "稍作休息 · 整理手牌";
			}
			else
			{
				chosenJob = RpgNpcJobKind.WanderSocialize;
				desiredPoi = RpgRoomPoiKind.CaravanPlaza;
				thoughtTag = "漫步街区 · 交流 Ego 构筑";
			}

			npc.CurrentJob = chosenJob;
			npc.ThoughtTag = thoughtTag;

			// 3. Hard stay-lock guarantees:
			//    • Never walk out while the player is focused on this NPC in the same room.
			//    • Never teleport away while stay-cooldown is active (2–3.5h per room stay, refreshed on interaction/arrival).
			string oldRoomId = npc.CurrentRoomId;
			bool inPlayerRoom = string.Equals(oldRoomId, _state.CurrentRoomId, StringComparison.Ordinal);
			if (inPlayerRoom && string.Equals(npc.Id, _state.SelectedTargetNpcId, StringComparison.OrdinalIgnoreCase))
			{
				_npcStayMinutes[npc.Id] = Math.Max(stayLeft, 90);
				continue;
			}
			if (stayLeft > 0)
				continue;

			// Gentle departure probability once stay timer finally expires (10% in player's room, 30% elsewhere)
			int moveChance = inPlayerRoom ? 10 : 30;
			if (_rng.Next(100) >= moveChance)
			{
				_npcStayMinutes[npc.Id] = inPlayerRoom ? (60 + _rng.Next(60)) : (45 + _rng.Next(45));
				continue;
			}

			// Prefer returning to canonical home room (45%) or staying inside home district (85%) so NPCs stay easy to find!
			RpgRoomDef? dest = null;
			string? canonicalHomeId = ResolveCanonicalHomeRoomLocked(npc);
			if (!string.IsNullOrEmpty(canonicalHomeId) &&
				!string.Equals(canonicalHomeId, oldRoomId, StringComparison.Ordinal) &&
				_roomsById.TryGetValue(canonicalHomeId, out RpgRoomDef? homeRoomDef) &&
				_rng.Next(100) < 45)
			{
				dest = homeRoomDef;
			}

			if (dest is null)
			{
				string homeCityId = _districtsById.TryGetValue(npc.HomeDistrictId, out var hDist) ? hDist.CityId : "city_starlight";
				var homeDistrictRooms = _dynamicRooms
					.Where(r => string.Equals(r.DistrictId, npc.HomeDistrictId, StringComparison.Ordinal))
					.ToList();
				var homeDistrictPoi = homeDistrictRooms.Where(r => r.PoiKind == desiredPoi).ToList();

				if (homeDistrictRooms.Count > 0 && _rng.Next(100) < 85)
				{
					var pool = homeDistrictPoi.Count > 0 ? homeDistrictPoi : homeDistrictRooms;
					dest = pool[_rng.Next(pool.Count)];
				}
				else
				{
					var cityCandidates = _dynamicRooms.Where(r =>
						r.PoiKind == desiredPoi &&
						_districtsById.TryGetValue(r.DistrictId, out var rDist) &&
						string.Equals(rDist.CityId, homeCityId, StringComparison.OrdinalIgnoreCase)).ToList();
					if (cityCandidates.Count > 0)
						dest = cityCandidates[_rng.Next(cityCandidates.Count)];
				}
			}

			if (dest is null || string.Equals(dest.Id, oldRoomId, StringComparison.Ordinal))
			{
				_npcStayMinutes[npc.Id] = 60 + _rng.Next(60);
				continue;
			}

			npc.CurrentRoomId = dest.Id;
			_npcStayMinutes[npc.Id] = 120 + _rng.Next(90);
			if (emitPlayerRoomLogs)
			{
				if (string.Equals(dest.Id, _state.CurrentRoomId, StringComparison.Ordinal))
					AppendSystemEntry($"{npc.Name} 走进了【{dest.Name}】（{npc.ThoughtTag}）。");
				else if (inPlayerRoom)
					AppendSystemEntry($"{npc.Name} 挥手告别，动身前往了【{dest.Name}】。");
			}
		}
	}

	// -------------------------------------------------------------------------
	// Feed Helpers, Initialization & Serialization
	// -------------------------------------------------------------------------

	private void AppendNpcSpeechEntry(RpgNpcState npc, string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "npc_speech",
		Timestamp = FormatClock(),
		SpeakerId = npc.Id,
		SpeakerName = npc.Name,
		AvatarKey = npc.AvatarKey,
		AccentHex = npc.AccentHex,
		Favorability = npc.Favorability,
		MoodGlyph = npc.Mood >= 75f ? "☀" : (npc.Mood >= 45f ? "☁" : "💧"),
		Text = text,
	});

	private void AppendPlayerSpeechEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "player_speech",
		Timestamp = FormatClock(),
		SpeakerId = "player",
		SpeakerName = CurrentPlayerProfile.Name,
		AvatarKey = "player",
		AccentHex = "#FBBF24",
		MoodGlyph = "☀",
		Text = text,
	});

	private void AppendNarrationEntry(string text, string highlightQuote = "") => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "narration",
		Timestamp = FormatClock(),
		Text = text,
		HighlightQuote = highlightQuote,
	});

	private void AppendThoughtEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "thought",
		Timestamp = FormatClock(),
		TagLabel = "✦ 心声",
		Text = text,
	});

	private void AppendIncidentEntry(string title, string text, string accentHex) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "incident",
		Timestamp = FormatClock(),
		TagLabel = title,
		AccentHex = accentHex,
		Text = text,
	});

	private void AppendSystemEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "system",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AppendDividerEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "divider",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AddFeedEntry(RpgFeedEntry entry)
	{
		_feedSeq++;
		entry.Seq = _feedSeq;
		_state.RecentFeed.Add(entry);
		while (_state.RecentFeed.Count > MaxFeedEntries)
			_state.RecentFeed.RemoveAt(0);
	}

	private void LoadOrInitializeState()
	{
		try
		{
			if (File.Exists(_saveFilePath))
			{
				string json = File.ReadAllText(_saveFilePath);
				EraRpgSaveData? loaded = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions);
				if (loaded is not null && loaded.Npcs.Count > 0 && (_roomsById.ContainsKey(loaded.CurrentRoomId) || loaded.Buildings?.Any(b => b.Id == loaded.CurrentRoomId) == true))
				{
					_state = loaded;
					RestoreBuildings();
					if (!_roomsById.ContainsKey(_state.CurrentRoomId)) _state.CurrentRoomId = _homeEntry?.Action ?? "city_hall";
					_state.VisitedRoomIds ??= [];
					MarkRoomVisitedInternal(_state.CurrentRoomId);
					EnsureDefaultCardSpiritsPresent();
					_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
					EnsureValidTargetInCurrentRoom();
					_loadedFromExistingSaveFile = true;
					return;
				}
			}
		}
		catch
		{
			// Fall through to fresh initialization cleanly
		}

		_state = CreateFreshInitialState(EraWorldGameMode.Story, autoGenericKojo: true, activeSlotId: 1);
		RestoreBuildings();
		EnsureDefaultCardSpiritsPresent();

		// Delegate fresh world opening scene to external EraScript (.erk) kojo
		bool openingPlayed = _worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeKojoEvent(["world_opening"], _state.Npcs.FirstOrDefault()?.Id ?? "aria");
		if (!openingPlayed)
			AppendSystemEntry("世界探索会话已初始化。");

		SaveStateSafe();
	}

	private static EraRpgSaveData CreateFreshInitialState(EraWorldGameMode gameMode, bool autoGenericKojo, int activeSlotId) => new()
	{
		SchemaVersion = 3,
		GameMode = gameMode,
		AutoGenericKojo = autoGenericKojo,
		ActiveSaveSlotId = Math.Clamp(activeSlotId, 1, 99),
		Day = 1,
		MinuteOfDay = 8 * 60 + 30,
		WeatherIndex = 0,
		CurrentRoomId = "city_hall",
		SelectedTargetNpcId = "aria",
		IsGroupInteractionMode = false,
		Stamina = 100,
		MaxStamina = 100,
		Spirit = 100,
		MaxSpirit = 100,
		Mood = 88,
		VisitedRoomIds = ["city_hall"],
		Npcs =
		[
			new() { Id = "aria", Name = "星辉导师 · 艾莉亚", Title = "星辉决斗馆首席导师", Gender = EraGender.Female, AvatarKey = "duelist_aria", AccentHex = "#38E1FF", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "city_hall", Favorability = 240, DuelDrive = 72f, ThoughtTag = "在决斗大厅等待切磋", LinkedCardCode = OriginalStarlightPack.AriaAceCode, PersonalityArchetype = "elegant" },
			new() { Id = "challenger_leo", Name = "学院王牌 · 雷欧", Title = "红宿实战特训代表", Gender = EraGender.Male, AvatarKey = "challenger_leo", AccentHex = "#E68BB8", PreferredDeckId = "builtin:vanguard_leon", HomeDistrictId = "dist_academy", CurrentRoomId = "city_hall", Favorability = 140, DuelDrive = 84f, ThoughtTag = "寻找势均力敌的强敌", LinkedCardCode = OriginalStarlightPack.LeonAceCode, PersonalityArchetype = "knight" },
			new() { Id = "craft_ren", Name = "工坊牌匠 · 莲", Title = "星辉卡牌精品店主", Gender = EraGender.Male, AvatarKey = "duelist_ren", AccentHex = "#E6C682", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "city_hall", Favorability = 180, ShopCuriosity = 66f, ThoughtTag = "打听最新 Ego 单卡行情", PersonalityArchetype = "cool" },
			new() { Id = "architect_milo", Name = "空间设计师 · 米洛", Title = "星辉卡店设计顾问", Gender = EraGender.Male, AvatarKey = "architect_milo", AccentHex = "#4ADEB8", PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_home_shop", CurrentRoomId = "home_shop_floor", Favorability = 160, ThoughtTag = "规划卡店展柜陈列", PersonalityArchetype = "scholar" },
			new() { Id = "shion", Name = "滨水歌者 · 汐音", Title = "清溪玻璃天桥决斗者", Gender = EraGender.Female, AvatarKey = "duelist_sakura", AccentHex = "#68D3E8", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_waterfront", CurrentRoomId = "water_glass_bridge", Favorability = 195, ThoughtTag = "溪畔调试水韵卡组", PersonalityArchetype = "elegant" },
			new() { Id = "poet_lin", Name = "观景亭词人 · 凛", Title = "东岸亲水亭常客", Gender = EraGender.Female, AvatarKey = "poet_lin", AccentHex = "#D89CE6", PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_waterfront", CurrentRoomId = "water_pavilion", Favorability = 130, ThoughtTag = "赏樱构思卡组连锁", PersonalityArchetype = "scholar" },
			new() { Id = "scout_kairo", Name = "星轨学者 · 凯洛", Title = "南区古符文柱考据者", Gender = EraGender.Genderless, AvatarKey = "duelist_kairo", AccentHex = "#9EA8FF", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_amphitheater", CurrentRoomId = "amph_center_stage", Favorability = 150, ThoughtTag = "研究星轨符文共鸣", PersonalityArchetype = "scholar" },
		],
	};

	private void EnsureDefaultCardSpiritsPresent()
	{
		// 100% original Starlight / Ego Card Spirits (obeys AGENTS.md §3 & §3.5: monsters default to Genderless!)
		RpgNpcState[] defaultSpirits =
		[
			new()
			{
				Id = "spirit_amber", Name = "卡灵 · 星光见习生 琥珀", Title = "星光咖啡馆投影卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_amber", AccentHex = "#FBBF24",
				PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_home_shop", CurrentRoomId = "",
				Favorability = 120, Mood = 88f, ThoughtTag = "已唤醒 · 可在 [卡灵] 随时具现",
				IsCardSpirit = true, IsUnlocked = true, IsFavorite = true, LinkedCardCode = 90000103, PersonalityArchetype = "energetic",
			},
			new()
			{
				Id = "spirit_iris", Name = "卡灵 · 星光司书 鸢尾", Title = "星象古籍守护卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_iris", AccentHex = "#A78BFA",
				PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_academy", CurrentRoomId = "",
				Favorability = 80, Mood = 82f, ThoughtTag = "拆包或共鸣赌约唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = 90000104, PersonalityArchetype = "scholar",
			},
			new()
			{
				Id = "spirit_ego_observer", Name = "卡灵 · Ego 初醒观测者", Title = "自我共鸣观测卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_ego_observer", AccentHex = "#38BDF8",
				PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "",
				Favorability = 90, Mood = 80f, ThoughtTag = "拆开 Ego 补充包唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = 90000201, PersonalityArchetype = "scholar",
			},
			new()
			{
				Id = "spirit_ego_dragon", Name = "卡灵 · Ego 终焉箱庭龙", Title = "箱庭王牌龙魂卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_ego_dragon", AccentHex = "#E6C682",
				PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_amphitheater", CurrentRoomId = "",
				Favorability = 100, Mood = 85f, ThoughtTag = "UR/SER 抽卡或迷宫塔唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = OriginalEgoArchetypePack.EgoAceDragonCode, PersonalityArchetype = "sovereign",
			},
		];

		foreach (RpgNpcState sp in defaultSpirits)
		{
			if (!_state.Npcs.Any(n => string.Equals(n.Id, sp.Id, StringComparison.Ordinal)))
				_state.Npcs.Add(sp);
		}
	}

	private void MarkRoomVisitedInternal(string roomId)
	{
		if (string.IsNullOrWhiteSpace(roomId))
			return;
		if (!_state.VisitedRoomIds.Contains(roomId, StringComparer.Ordinal))
			_state.VisitedRoomIds.Add(roomId);
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			File.WriteAllText(_saveFilePath, JsonSerializer.Serialize(_state, s_jsonOptions));
		}
		catch
		{
			// Keep simulation resilient if disk is temporarily locked
		}
	}

	private RpgRoomDef GetCurrentRoomInternal() =>
		_roomsById.TryGetValue(_state.CurrentRoomId, out var r) ? r : (_dynamicRooms.Count > 0 ? _dynamicRooms[0] : s_minimalFallbackRooms[0]);

	private RpgDistrictDef GetDistrictInternal(string districtId) =>
		_districtsById.TryGetValue(districtId, out var d) ? d : (_dynamicDistricts.Count > 0 ? _dynamicDistricts[0] : s_minimalFallbackDistricts[0]);

	private RpgNpcState? ResolveTargetInternal(string? explicitNpcId)
	{
		string id = !string.IsNullOrWhiteSpace(explicitNpcId) ? explicitNpcId! : _state.SelectedTargetNpcId;
		RpgNpcState? found = _state.Npcs.FirstOrDefault(n =>
			string.Equals(n.Id, id, StringComparison.Ordinal) &&
			string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
		return found ?? _state.Npcs.FirstOrDefault(n => string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
	}

	private void EnsureValidTargetInCurrentRoom()
	{
		if (_state.IsGroupInteractionMode && InteractionIdsLocked().Length < 2)
		{
			_state.IsGroupInteractionMode = false;
			_state.InteractionMemberIds = [];
		}
		RpgNpcState? inRoom = ResolveTargetInternal(_state.SelectedTargetNpcId);
		_state.SelectedTargetNpcId = inRoom?.Id ?? "";
	}

	private string FormatClock()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		int m = _state.MinuteOfDay % 60;
		return $"{h:D2}:{m:D2}";
	}

	private string GetTimeSlotLabel()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		return h switch
		{
			< 6 => "深夜",
			< 9 => "清晨",
			< 12 => "上午",
			< 14 => "正午",
			< 18 => "午后",
			< 21 => "傍晚",
			_ => "夜晚",
		};
	}

	private string GetWeekdayLabel() => s_weekdays[Math.Max(0, _state.Day - 1) % s_weekdays.Length];
	private string GetWeatherLabel() => s_weathers[Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1)];

	private static string FormatFavorRank(int fav) => fav switch
	{
		>= 600 => "S · 灵魂共鸣",
		>= 400 => "A · 挚友羁绊",
		>= 240 => "B · 默契牌友",
		>= 120 => "C · 熟络常客",
		>= 40 => "D · 初识决斗者",
		_ => "E · 萍水相逢",
	};

	private static string FormatGenderLabel(EraGender g) => g switch
	{
		EraGender.Male => "男性",
		EraGender.Female => "女性",
		EraGender.Futanari => "扶她",
		_ => "无性别",
	};

	private Dictionary<string, object?> BuildResult(bool success, string message) => new()
	{
		["success"] = success,
		["message"] = message,
		["snapshot"] = BuildSnapshotInternal(),
	};

	private Dictionary<string, object?> BuildSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(_state.SelectedTargetNpcId);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();

		// Map active Storyteller incidents onto concrete 2D rooms & districts!
		var stSnap = _storyteller.GetSnapshot();
		var incidentsByRoom = new Dictionary<string, List<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
		var incidentsByDistrict = new Dictionary<string, int>(StringComparer.Ordinal);
		var mappedIncidents = new List<object?>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";

				if (!incidentsByRoom.TryGetValue(roomId, out var rlist))
				{
					rlist = [];
					incidentsByRoom[roomId] = rlist;
				}
				rlist.Add(inc);
				incidentsByDistrict[distId] = incidentsByDistrict.GetValueOrDefault(distId) + 1;

				var enriched = new Dictionary<string, object?>(inc)
				{
					["room_id"] = roomId,
					["room_name"] = rdef?.Name ?? "星辉大厅",
					["district_id"] = distId,
					["district_name"] = GetDistrictInternal(distId).Name,
					["is_in_current_room"] = string.Equals(roomId, curRoom.Id, StringComparison.Ordinal),
				};
				mappedIncidents.Add(enriched);
			}
		}

		// Build 3x3 District Tile Grid for current District
		var gridCells = new List<object?>(9);
		for (int gy = 0; gy < 3; gy++)
		{
			for (int gx = 0; gx < 3; gx++)
			{
				RpgRoomDef? cellRoom = _dynamicRooms.FirstOrDefault(r =>
					r.DistrictId == curDist.Id && r.GridX == gx && r.GridY == gy);
				if (cellRoom is null)
				{
					gridCells.Add(new Dictionary<string, object?>
					{
						["gx"] = gx,
						["gy"] = gy,
						["exists"] = false,
					});
					continue;
				}

				var npcsHere = _state.Npcs.Where(n => n.CurrentRoomId == cellRoom.Id).ToList();
				bool hasInc = incidentsByRoom.TryGetValue(cellRoom.Id, out var incList) && incList.Count > 0;
				string incUrgency = hasInc ? (incList![0].TryGetValue("urgency", out var u) ? u?.ToString() ?? "" : "") : "";
				string incShort = hasInc ? (incList![0].TryGetValue("short_label", out var sl) ? sl?.ToString() ?? "" : "") : "";
				int distSteps = Math.Abs(cellRoom.GridX - curRoom.GridX) + Math.Abs(cellRoom.GridY - curRoom.GridY);

				gridCells.Add(new Dictionary<string, object?>
				{
					["gx"] = gx,
					["gy"] = gy,
					["exists"] = true,
					["room_id"] = cellRoom.Id,
					["name"] = cellRoom.Name,
					["icon"] = cellRoom.Icon,
					["poi_kind"] = cellRoom.PoiKind.ToString(),
					["is_current"] = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.Ordinal),
					["is_adjacent"] = distSteps == 1,
					["npc_count"] = npcsHere.Count,
					["npc_names"] = npcsHere.Select(static n => (object?)n.Name.Split('·')[^1].Trim()).ToList(),
					["has_incident"] = hasInc,
					["incident_urgency"] = incUrgency,
					["incident_short"] = incShort,
					["can_sleep"] = cellRoom.CanSleepHere,
					["has_shop"] = cellRoom.HasCardShopCounter,
					["is_station"] = cellRoom.IsTransitStation,
				});
			}
		}

		// Build Cross-District Transit Node Graph for current city
		var curCityDistricts = _dynamicDistricts
			.Where(d => string.Equals(d.CityId, curDist.CityId, StringComparison.OrdinalIgnoreCase))
			.ToList();
		var transitNodes = new List<object?>(curCityDistricts.Count);
		foreach (RpgDistrictDef d in curCityDistricts)
		{
			int npcCountInDist = _state.Npcs.Count(n => _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == d.Id);
			transitNodes.Add(new Dictionary<string, object?>
			{
				["district_id"] = d.Id,
				["name"] = d.Name,
				["subtitle"] = d.Subtitle,
				["icon"] = d.Icon,
				["accent_hex"] = d.AccentHex,
				["node_x"] = d.NodeX,
				["node_y"] = d.NodeY,
				["entry_room_id"] = d.EntryRoomId,
				["is_current"] = string.Equals(d.Id, curDist.Id, StringComparison.Ordinal),
				["is_connected"] = curDist.ConnectedDistrictIds.Contains(d.Id),
				["connected_ids"] = d.ConnectedDistrictIds.Cast<object?>().ToList(),
				["npc_count"] = npcCountInDist,
				["incident_count"] = incidentsByDistrict.GetValueOrDefault(d.Id),
			});
		}

		var partyList = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();

		var presentNpcs = _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var partyCompanions = partyList
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var nearbyNpcHints = _dynamicRooms
			.Where(r => r.DistrictId == curDist.Id && r.Id != curRoom.Id)
			.Select(r => new
			{
				Room = r,
				Npcs = _state.Npcs.Where(n => n.CurrentRoomId == r.Id).ToList(),
			})
			.Where(static x => x.Npcs.Count > 0)
			.Take(4)
			.Select(static x => (object?)new Dictionary<string, object?>
			{
				["room_id"] = x.Room.Id,
				["room_name"] = x.Room.Name,
				["icon"] = x.Room.Icon,
				["npc_names"] = string.Join("、", x.Npcs.Select(static n => n.Name.Split('·')[^1].Trim())),
			})
			.ToList();

		var roomIncidents = incidentsByRoom.TryGetValue(curRoom.Id, out var hereIncs)
			? hereIncs.Select(inc => (object?)new Dictionary<string, object?>(inc)).ToList()
			: [];

		return new Dictionary<string, object?>
		{
			["day"] = _state.Day,
			["weekday"] = GetWeekdayLabel(),
			["clock"] = FormatClock(),
			["time_slot"] = GetTimeSlotLabel(),
			["weather"] = GetWeatherLabel(),
			["is_night"] = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			["player_name"] = CurrentPlayerProfile.Name,
			["player_gender"] = FormatGenderLabel(CurrentPlayerProfile.Gender),
			["stamina"] = _state.Stamina,
			["max_stamina"] = _state.MaxStamina,
			["spirit"] = _state.Spirit,
			["max_spirit"] = _state.MaxSpirit,
			["mood"] = _state.Mood,
			["coins"] = coins,
			["reputation"] = rep,
			["shop_is_open"] = isShopOpen,
			["duels_played"] = _state.TotalDuelsPlayed,
			["duels_won"] = _state.TotalDuelsWon,
			["current_district_id"] = curDist.Id,
			["current_district_name"] = curDist.Name,
			["current_district_icon"] = curDist.Icon,
			["current_district_accent"] = curDist.AccentHex,
			["current_room_id"] = curRoom.Id,
			["current_room_name"] = curRoom.Name,
			["current_room_icon"] = curRoom.Icon,
			["current_room_desc"] = curRoom.Description,
			["can_sleep_here"] = curRoom.CanSleepHere,
			["has_shop_here"] = curRoom.HasCardShopCounter,
			["grid_cells"] = gridCells,
			["transit_nodes"] = transitNodes,
			["present_npcs"] = presentNpcs,
			["present_npc_count"] = presentNpcs.Count,
			["party_companions"] = partyCompanions,
			["party_count"] = partyList.Count,
			["max_party_size"] = MaxPartySize,
			["can_group_chat"] = presentNpcs.Count >= 2,
			["can_tag_duel"] = partyList.Count >= 1,
			["lead_companion"] = partyList.Count > 0 ? SerializeNpc(partyList[0], selectedTarget?.Id == partyList[0].Id) : null,
			["nearby_npc_hints"] = nearbyNpcHints,
			["selected_target"] = selectedTarget is not null ? SerializeNpc(selectedTarget, true) : null,
			["room_incidents"] = roomIncidents,
			["all_incidents"] = mappedIncidents,
			["feed"] = _state.RecentFeed.Select(static f => (object?)new Dictionary<string, object?>
			{
				["seq"] = f.Seq,
				["kind"] = f.Kind,
				["timestamp"] = f.Timestamp,
				["speaker_id"] = f.SpeakerId,
				["speaker_name"] = f.SpeakerName,
				["avatar_key"] = f.AvatarKey,
				["accent_hex"] = f.AccentHex,
				["favorability"] = f.Favorability,
				["mood_glyph"] = f.MoodGlyph,
				["text"] = f.Text,
				["highlight_quote"] = f.HighlightQuote,
				["tag_label"] = f.TagLabel,
			}).ToList(),
		};
	}

	private Dictionary<string, object?> SerializeNpc(RpgNpcState n, bool isSelected)
	{
		RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
		return new Dictionary<string, object?>
		{
			["id"] = n.Id,
			["name"] = n.Name,
			["short_name"] = n.Name.Split('·')[^1].Trim(),
			["title"] = n.Title,
			["gender"] = FormatGenderLabel(n.Gender),
			["avatar_key"] = n.AvatarKey,
			["accent_hex"] = n.AccentHex,
			["preferred_deck_id"] = n.PreferredDeckId,
			["room_id"] = n.CurrentRoomId,
			["room_name"] = rm?.Name ?? "",
			["favorability"] = n.Favorability,
			["favor_rank"] = FormatFavorRank(n.Favorability),
			["mood"] = (int)MathF.Round(n.Mood),
			["duel_drive"] = (int)MathF.Round(n.DuelDrive),
			["job"] = n.CurrentJob.ToString(),
			["thought_tag"] = n.ThoughtTag,
			["duels_fought"] = n.DuelsFought,
			["is_following"] = n.IsFollowingPlayer,
			["companion_order"] = n.CompanionOrder,
			["is_selected"] = isSelected,
		};
	}

	// -------------------------------------------------------------------------
	// Strongly-Typed Immutable ExplorationUiSnapshot Builder (0 Godot Refs)
	// -------------------------------------------------------------------------

	private List<ExplorationIncidentSnapshot> BuildMappedIncidentsInternal(string curRoomId)
	{
		var stSnap = _storyteller.GetSnapshot();
		var result = new List<ExplorationIncidentSnapshot>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";
				result.Add(new ExplorationIncidentSnapshot(
					IncidentId: inc.TryGetValue("incident_id", out var iid) ? iid?.ToString() ?? "" : "",
					Title: inc.TryGetValue("title", out var t) ? t?.ToString() ?? "街区电报" : "街区电报",
					ShortLabel: inc.TryGetValue("short_label", out var sl) ? sl?.ToString() ?? "事件" : "事件",
					Body: inc.TryGetValue("body", out var b) ? b?.ToString() ?? "" : "",
					Urgency: inc.TryGetValue("urgency", out var u) ? u?.ToString() ?? "positive_cyan" : "positive_cyan",
					AccentHex: inc.TryGetValue("accent_hex", out var ah) ? ah?.ToString() ?? "#38E1FF" : "#38E1FF",
					RoomId: roomId,
					RoomName: rdef?.Name ?? "星辉决斗大厅",
					DistrictId: distId,
					DistrictName: GetDistrictInternal(distId).Name,
					IsInCurrentRoom: string.Equals(roomId, curRoomId, StringComparison.Ordinal),
					RequiresDuel: inc.TryGetValue("requires_duel", out var rd) && rd is bool bRd && bRd,
					OpponentName: inc.TryGetValue("opponent_name", out var on) ? on?.ToString() ?? "" : "",
					BotDeckId: inc.TryGetValue("bot_deck_id", out var bd) ? bd?.ToString() ?? "builtin:ego_resonance" : "builtin:ego_resonance",
					RewardDp: inc.TryGetValue("reward_coins", out var rc) && rc is int rci ? rci : 0,
					RewardReputation: inc.TryGetValue("reward_reputation", out var rr) && rr is int rri ? rri : 0,
					RewardCardName: inc.TryGetValue("reward_card_name", out var cn) ? cn?.ToString() ?? "" : "",
					RewardCardRarity: inc.TryGetValue("reward_card_rarity", out var cr) ? cr?.ToString() ?? "SR" : "SR",
					ActionLabel: inc.TryGetValue("action_label", out var al) ? al?.ToString() ?? "应对事件" : "应对事件"));
			}
		}
		return result;
	}

	private List<ExplorationIncidentSnapshot> GetMappedIncidentsForRoomInternal(string roomId) =>
		BuildMappedIncidentsInternal(roomId).Where(i => string.Equals(i.RoomId, roomId, StringComparison.Ordinal)).ToList();

	private ExplorationUiSnapshot BuildExplorationSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(_state.SelectedTargetNpcId);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();
		var shopSnap = _cardShop.GetSnapshot();
		int shopCustomerCount = shopSnap.TryGetValue("customers", out var cObj) && cObj is List<object?> clist ? clist.Count : 0;

		var stSnap = _storyteller.GetSnapshot();
		string stId = stSnap.TryGetValue("storyteller_id", out var stid) ? stid?.ToString() ?? "order_cass" : "order_cass";
		string stName = stSnap.TryGetValue("storyteller_name", out var stnm) ? stnm?.ToString() ?? "星轨司书 · 维拉" : "星轨司书 · 维拉";
		string stShort = stSnap.TryGetValue("storyteller_short", out var stsh) ? stsh?.ToString() ?? "司书 · 维拉" : "司书 · 维拉";
		int resSec = stSnap.TryGetValue("resonance_buff_seconds", out var rb) && rb is int rbi ? rbi : 0;

		var incidents = BuildMappedIncidentsInternal(curRoom.Id);
		var visitedSet = new HashSet<string>(_state.VisitedRoomIds ?? [], StringComparer.Ordinal) { curRoom.Id };

		// 1. Free District Room Node-Graph Minimap (arbitrary N room nodes, explicit links + Fog of War, ZERO 3×3 cap!)
		var distRooms = _dynamicRooms
			.Where(r => string.Equals(r.DistrictId, curDist.Id, StringComparison.OrdinalIgnoreCase))
			.ToList();
		Dictionary<string, List<string>> roomAdj = _openWorld.BuildRoomAdjacency(curDist.Id);
		HashSet<string> curNeighbors = roomAdj.TryGetValue(curRoom.Id, out List<string>? curAdjList)
			? new HashSet<string>(curAdjList, StringComparer.OrdinalIgnoreCase)
			: [];

		var cells = new List<MinimapCellSnapshot>(distRooms.Count);
		foreach (RpgRoomDef cellRoom in distRooms)
		{
			List<string> connectedIds = roomAdj.TryGetValue(cellRoom.Id, out List<string>? adjList) ? adjList : [];
			bool isCurrent = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.OrdinalIgnoreCase);
			bool isAdjacent = curNeighbors.Contains(cellRoom.Id);
			bool isVisited = visitedSet.Contains(cellRoom.Id);
			bool hasInc = incidents.Any(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));
			var firstInc = hasInc ? incidents.First(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase)) : null;
			bool isUrgent = firstInc is not null && string.Equals(firstInc.Urgency, "urgent_red", StringComparison.Ordinal);
			bool adjacentToVisited = connectedIds.Any(visitedSet.Contains);
			bool isRevealed = isVisited || isAdjacent || adjacentToVisited || hasInc;

			int npcCount = _state.Npcs.Count(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));

			string marker;
			if (isCurrent)
				marker = "@";
			else if (!isVisited)
				marker = "?";
			else if (isUrgent)
				marker = "B";
			else if (cellRoom.HasCardShopCounter)
				marker = "$";
			else if (cellRoom.PoiKind == RpgRoomPoiKind.ArenaCourt)
				marker = "D";
			else if (cellRoom.CanSleepHere)
				marker = "H";
			else if (cellRoom.IsTransitStation)
				marker = "T";
			else
				marker = "·";

			cells.Add(new MinimapCellSnapshot(
				GridX: cellRoom.GridX,
				GridY: cellRoom.GridY,
				Exists: true,
				RoomId: cellRoom.Id,
				RoomName: isRevealed || isCurrent ? cellRoom.Name : "未探明节点",
				MarkerGlyph: marker,
				IsVisited: isVisited,
				IsRevealed: isRevealed,
				IsCurrent: isCurrent,
				IsAdjacent: isAdjacent,
				NpcCount: isRevealed ? npcCount : 0,
				HasIncident: hasInc,
				IsUrgentIncident: isUrgent,
				IncidentShortLabel: firstInc?.ShortLabel ?? "",
				AccentHex: isCurrent ? "#E6C682" : (isUrgent ? "#F26D7D" : curDist.AccentHex),
				NodeX: cellRoom.NodeX,
				NodeY: cellRoom.NodeY,
				ConnectedRoomIds: connectedIds));
		}

		// 2. Multi-City Open-World + GoRogue 3×3 Nine-Grid Overworld Sectors per City
		string curCityId = _openWorld.ResolveCityIdForRoom(curRoom.Id);
		EraCityDef? curCityDef = _openWorld.FindCity(curCityId);
		string curCityName = curCityDef?.Name ?? "星辉主城";
		string curCityRegion = curCityDef?.RegionTag ?? "中央星轨环带";
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCityId);

		var (citySnaps, transitList, allCityTransitList) = BuildMultiCityOverworldSnapshotsLocked(
			curDist, curCityId, visitedSet, incidents);

		// 3. Present NPCs & Traveling Companions
		var partyStates = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();
		string? leadId = partyStates.Count > 0 ? partyStates[0].Id : null;

		TargetNpcSnapshot ToTargetSnap(RpgNpcState n)
		{
			int npcIdx = _state.Npcs.IndexOf(n);
			int numericId = n.LinkedCardCode > 0 ? n.LinkedCardCode : (1001 + Math.Max(0, npcIdx));
			string shortName = n.Name.Split('·')[^1].Trim();
			string mono = shortName.Length > 0 ? shortName[..1] : "星";
			float favRatio = Math.Clamp(n.Favorability / 600f, 0f, 1f);
			int favPct = Math.Clamp((int)MathF.Round(favRatio * 100f), 0, 100);
			string moodIcon = n.Mood >= 78f ? "sparkles" : (n.Mood >= 48f ? "heart" : "clock");
			RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
			RpgDistrictDef? nDist = rm is not null ? _districtsById.GetValueOrDefault(rm.DistrictId) : null;
			string nCityId = nDist?.CityId ?? "city_starlight";
			string nCityName = _openWorld.FindCity(nCityId)?.Name ?? "星辉主城";
			EraCharaDef? eraCh = _openWorld.FindCharacter(n.Id);
			string effectiveAccent = !string.IsNullOrWhiteSpace(n.CustomDialogColorHex) ? n.CustomDialogColorHex : n.AccentHex;
			string speechStyle = !string.IsNullOrWhiteSpace(n.SpeechStyleKey)
				? n.SpeechStyleKey
				: ResolveDefaultSpeechStyleLabel(n.PersonalityArchetype);
			IReadOnlyList<string> rawTalents = eraCh?.Talents is { Count: > 0 }
				? eraCh.Talents
				: [n.IsCardSpirit ? "卡灵具现" : "星辉决斗者", FormatFavorRank(n.Favorability)];
			string deckDisp = !string.IsNullOrEmpty(n.CustomDeckLabel) ? n.CustomDeckLabel : eraCh is { PreferredDeckName.Length: > 0 } ? eraCh.PreferredDeckName : FormatDeckDisplayName(n.PreferredDeckId);
			string outfitDisp = eraCh?.OutfitLabel ?? "日常常服";
			int duelRating = 2800 + Math.Min(3200, n.DuelsFought * 140 + (n.Favorability / 2) + (n.IsCardSpirit ? 600 : 200));
			double heightCm = ComputeDeterministicHeightCm(n.Id, n.Gender, n.IsCardSpirit);
			int maxSta = n.IsCardSpirit ? 1800 : 2000;
			int curSta = Math.Clamp((int)MathF.Round(maxSta * Math.Clamp(n.Rest / 100f, 0.25f, 1f)), 200, maxSta);
			int maxEne = n.IsCardSpirit ? 1600 : 1800;
			int curEne = Math.Clamp((int)MathF.Round(maxEne * Math.Clamp((n.Mood * 0.65f + n.Rest * 0.35f) / 100f, 0.25f, 1f)), 200, maxEne);
			int storyDone = ComputeStoryStageCompleted(n);

			return new TargetNpcSnapshot(
				Id: n.Id,
				Name: n.Name,
				ShortName: shortName,
				Monogram: mono,
				Title: n.Title,
				GenderLabel: FormatGenderLabel(n.Gender),
				AvatarKey: n.AvatarKey,
				AccentHex: effectiveAccent,
				PreferredDeckId: n.PreferredDeckId,
				PreferredDeckName: deckDisp,
				RoomId: n.CurrentRoomId,
				RoomName: CurrentAddress(n, rm),
				Favorability: n.Favorability,
				FavorabilityRatio: favRatio,
				FavorabilityPercent: favPct,
				FavorRank: FormatFavorRank(n.Favorability),
				Mood: (int)MathF.Round(n.Mood),
				MoodIconKey: moodIcon,
				StatusText: n.ThoughtTag,
				DuelsFought: n.DuelsFought,
				IsSelected: !_state.IsGroupInteractionMode && selectedTarget?.Id == n.Id,
				IsFollowing: n.IsFollowingPlayer,
				CompanionOrder: n.CompanionOrder,
				IsLeadPartner: leadId == n.Id,
				IsCardSpirit: n.IsCardSpirit,
				IsUnlocked: n.IsUnlocked,
				IsFavorite: n.IsFavorite,
				AssignedToShop: n.AssignedToShop,
				OutfitTag: string.IsNullOrWhiteSpace(n.OutfitTag) ? "BODY" : n.OutfitTag,
				LinkedCardCode: n.LinkedCardCode,
				CityId: nCityId,
				CityName: nCityName,
				DistrictName: nDist?.Name ?? "",
				Personality: eraCh?.Personality ?? n.PersonalityArchetype,
				Bio: eraCh?.Bio ?? $"{n.Title}，常活动于{nCityName}的决斗者。",
				Talents: rawTalents,
				OutfitLabel: outfitDisp,
				KojoScript: eraCh?.KojoScript ?? "",
				UnlockHint: eraCh?.UnlockHint ?? n.ThoughtTag,
				NumericId: numericId,
				FavoriteSlot: n.FavoriteSlot,
				DuelRating: duelRating,
				HeightCm: heightCm,
				Origin: n.IsCardSpirit ? $"{nCityName} · 原创星辉卡灵" : $"{nCityName} · {nDist?.Name ?? "决斗街区"}",
				Stamina: curSta,
				MaxStamina: maxSta,
				Energy: curEne,
				MaxEnergy: maxEne,
				SpeechStyleKey: speechStyle,
				CustomDialogColorHex: n.CustomDialogColorHex ?? "",
				StoryStageCompleted: storyDone,
				StoryStageTotal: 4,
				OutfitTags: BuildOutfitTags(n, outfitDisp),
				TraitGroups: BuildTraitGroups(n, rawTalents, speechStyle, nCityName),
				Abilities: BuildAbilityMatrix(n),
				Specialties: BuildSpecialties(n),
				SecretNotes: BuildSecretNotes(n, deckDisp, nCityName),
				DistrictId: nDist?.Id ?? "");
		}

		var presentSnaps = _state.Npcs
			.Where(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(ToTargetSnap)
			.ToList();
		var partySnaps = partyStates.Select(ToTargetSnap).ToList();
		var spiritSnaps = _state.Npcs
			.Where(static n => n.IsCardSpirit)
			.OrderByDescending(static n => n.IsUnlocked)
			.ThenByDescending(static n => n.IsFavorite)
			.Select(ToTargetSnap)
			.ToList();
		var allRosterSnaps = _state.Npcs
			.Where(static n => n.IsUnlocked)
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenByDescending(static n => n.AssignedToShop)
			.ThenByDescending(static n => n.Favorability)
			.Select(ToTargetSnap)
			.ToList();
		int unlockedSpirits = spiritSnaps.Count(static s => s.IsUnlocked);
		int shopStaffCnt = _cardShop.AssignedStaffCount;
		TargetNpcSnapshot? focusedSnap = selectedTarget is not null ? ToTargetSnap(selectedTarget) : null;
		TargetNpcSnapshot? leadSnap = partySnaps.Count > 0 ? partySnaps[0] : null;

		// 4. Era Categorized 15-Button Command Matrix (5 Tabs × 15 Declarative .erc Commands) + Radial Quick Wheel
		bool hasTarget = focusedSnap is not null;
		bool hasRoomDuelInc = incidents.Any(i => i.IsInCurrentRoom && i.RequiresDuel);
		bool hasAnyInc = incidents.Count > 0;
		string[] group = _state.IsGroupInteractionMode ? InteractionIdsLocked() : [];
		bool canTalk = _state.IsGroupInteractionMode ? group.Length >= 2 : hasTarget;
		bool can2v2 = partySnaps.Count > 0 || hasTarget;
		bool targetFollowing = focusedSnap is { IsFollowing: true };
		bool hasRoomSpirit = presentSnaps.Any(static n => n.IsCardSpirit);

		(List<CommandCategorySnapshot> commandCategories, List<CommandButtonSnapshot> catAll, List<CommandButtonSnapshot> radialCommands) =
			BuildDeclarativeCommandMatrixLocked(
				curCityName: curCityName,
				curDist: curDist,
				curRoom: curRoom,
				focusedSnap: focusedSnap,
				leadSnap: leadSnap,
				presentCount: _state.IsGroupInteractionMode ? group.Length : presentSnaps.Count,
				partyCount: partySnaps.Count,
				unlockedSpirits: unlockedSpirits,
				totalSpirits: spiritSnaps.Count,
				shopCustomerCount: shopCustomerCount,
				shopStaffCnt: shopStaffCnt,
				incidentCount: incidents.Count,
				stShort: stShort,
				coins: coins,
				hasTarget: hasTarget,
				hasRoomDuelInc: hasRoomDuelInc,
				hasAnyInc: hasAnyInc,
				canTalk: canTalk,
				can2v2: can2v2,
				targetFollowing: targetFollowing,
				hasRoomSpirit: hasRoomSpirit);

		var logs = _state.RecentFeed
			.Select(static f => new ExplorationLogEntrySnapshot(
				f.Seq, f.Kind, f.Timestamp, f.SpeakerId, f.SpeakerName, f.AccentHex, f.Favorability, f.Text, f.HighlightQuote, f.TagLabel))
			.ToList();

		int weatherIdx = Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1);
		float dayRatio = Math.Clamp((_state.MinuteOfDay % (24 * 60)) / (24f * 60f), 0f, 1f);
		(string activeCgId, string activeCgTitle, string activeCgCaption, string activeCgPath, int unlockedCgCount, int totalCgCount) =
			_cgGallery?.GetActiveStageState() ?? ("", "", "", "", 0, 0);

		return new ExplorationUiSnapshot(
			Revision: _snapshotRevision,
			Day: _state.Day,
			Weekday: GetWeekdayLabel(),
			ClockText: FormatClock(),
			TimeSlotLabel: GetTimeSlotLabel(),
			DayCycleRatio: dayRatio,
			WeatherLabel: s_weathers[weatherIdx],
			WeatherIconKey: s_weatherIconKeys[weatherIdx],
			IsNight: _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			PlayerName: CurrentPlayerProfile.Name,
			PlayerGenderLabel: FormatGenderLabel(CurrentPlayerProfile.Gender),
			Stamina: _state.Stamina,
			MaxStamina: _state.MaxStamina,
			Spirit: _state.Spirit,
			MaxSpirit: _state.MaxSpirit,
			Mood: _state.Mood,
			DpCoins: coins,
			Reputation: rep,
			ShopIsOpen: isShopOpen,
			ShopCustomerCount: shopCustomerCount,
			DuelsWon: _state.TotalDuelsWon,
			DuelsPlayed: _state.TotalDuelsPlayed,
			DistrictId: curDist.Id,
			DistrictName: curDist.Name,
			DistrictSubtitle: curDist.Subtitle,
			DistrictAccentHex: curDist.AccentHex,
			RoomId: curRoom.Id,
			RoomName: curRoom.Name,
			RoomDescription: curRoom.Description,
			GridX: curRoom.GridX,
			GridY: curRoom.GridY,
			CanSleepHere: curRoom.CanSleepHere,
			HasShopHere: curRoom.HasCardShopCounter,
			IsGroupInteractionMode: _state.IsGroupInteractionMode,
			SelectedTargetId: selectedTarget?.Id ?? "",
			PartyCount: partySnaps.Count,
			MaxPartySize: MaxPartySize,
			StorytellerId: stId,
			StorytellerName: stName,
			StorytellerShortLabel: stShort,
			ResonanceBuffSeconds: resSec,
			FocusedTarget: focusedSnap,
			LeadCompanion: leadSnap,
			PresentNpcs: presentSnaps,
			PartyCompanions: partySnaps,
			Commands: catAll,
			RadialCommands: radialCommands,
			MinimapCells: cells,
			TransitDistricts: transitList,
			NarrativeLogs: logs,
			Incidents: incidents,
			LastStatusMessage: _lastStatusMessage,
			SpiritRoster: spiritSnaps,
			AllRosterNpcs: allRosterSnaps,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: spiritSnaps.Count,
			ShopStaffCount: shopStaffCnt,
			CommandCategories: commandCategories,
			OverworldSeed: _overworldLayout.Seed,
			CurrentCityId: curCityId,
			CurrentCityName: curCityName,
			CurrentCityRegion: curCityRegion,
			Cities: citySnaps,
			AllCityTransitDistricts: allCityTransitList,
			ActiveDeckName: _activeDeckNameProvider?.Invoke() ?? "Ego · 自我共鸣构筑",
			DuelistRankTitle: ComputeDuelistRankTitleLocked(rep),
			PlayerTalents: BuildPlayerTalentsLocked(unlockedSpirits, rep),
			VisitedRoomCount: visitedSet.Count,
			TotalRoomCount: Math.Max(1, _dynamicRooms.Count),
			PlayerKeyItems: BuildPlayerKeyItemsLocked(unlockedSpirits, _cardShop.GetSnapshot()),
			PlayerOutfitTags: BuildPlayerOutfitTagsLocked(curRoom.Id, _state.Day),
			PlayerPortraitId: !string.IsNullOrWhiteSpace(CurrentPlayerProfile.PortraitId)
				? CurrentPlayerProfile.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(CurrentPlayerProfile.Gender),
			ActiveCgId: activeCgId,
			ActiveCgTitle: activeCgTitle,
			ActiveCgCaption: activeCgCaption,
			ActiveCgImagePath: activeCgPath,
			UnlockedCgCount: unlockedCgCount,
			TotalCgCount: totalCgCount,
			InteractionMemberIds: group);
	}

	private static IReadOnlyList<string> BuildPlayerKeyItemsLocked(int unlockedSpirits, IReadOnlyDictionary<string, object?> shopSnap)
	{
		var items = new List<string>(6)
		{
			"星辉决斗盘（原创）",
			"星轨个人终端",
			"卡店特许经营证",
		};
		if (unlockedSpirits > 0)
			items.Add($"卡灵共鸣晶石 ×{unlockedSpirits}");
		if (shopSnap.TryGetValue("shop_level", out object? lvlObj) && Convert.ToInt32(lvlObj) >= 2)
			items.Add("星辉旗舰商徽");
		items.Add("跨城磁浮通票");
		return items;
	}

	private static IReadOnlyList<string> BuildPlayerOutfitTagsLocked(string roomId, int day)
	{
		if (roomId.Contains("bedroom", StringComparison.OrdinalIgnoreCase))
			return ["星辉居家服", "休闲拖鞋", "腕式卡组盒"];
		return day % 2 == 0
			? ["星辉决斗风衣", "战术手套", "卡盒腰包", "星轨护目镜"]
			: ["都市休闲夹克", "决斗者衬衫", "星辉长裤", "卡组收纳扣"];
	}

	private static string ResolveDefaultSpeechStyleLabel(string archetype) => (archetype ?? "").Trim().ToLowerInvariant() switch
	{
		"energetic" => "元气轻盈",
		"calm" or "mentor" => "沉稳知性",
		"cool" or "rival" => "冷酷犀利",
		"shy" or "gentle" => "温柔内敛",
		"playful" or "teasing" => "俏皮灵动",
		"noble" or "proud" => "端庄高傲",
		_ => "坦率自然",
	};

	private static double ComputeDeterministicHeightCm(string id, EraGender gender, bool isSpirit)
	{
		int h = 0;
		foreach (char ch in id ?? "")
			h = unchecked(h * 31 + ch);
		int span = Math.Abs(h) % 18;
		double baseH = gender switch
		{
			EraGender.Male => 170.0,
			EraGender.Female => 155.0,
			EraGender.Futanari => 162.0,
			_ => isSpirit ? 156.0 : 164.0,
		};
		return Math.Round(baseH + span + (Math.Abs(h / 19) % 10) * 0.1, 1);
	}

	private static int ComputeStoryStageCompleted(RpgNpcState n)
	{
		int stages = 0;
		if (n.Favorability >= 40 || n.TalkStage >= 1) stages++;
		if (n.Favorability >= 160 || n.DuelsFought >= 1) stages++;
		if (n.Favorability >= 320 || n.IsFollowingPlayer) stages++;
		if (n.Favorability >= 520) stages++;
		return stages;
	}

	private static IReadOnlyList<string> BuildOutfitTags(RpgNpcState n, string outfitLabel)
	{
		if (n.AssignedToShop)
			return [outfitLabel, "星辉店员围裙", "店务胸牌", "随身卡盒"];
		if (n.IsCardSpirit)
			return [outfitLabel, "卡灵辉光披肩", "星光丝带", "投影腕环"];
		return [outfitLabel, "决斗者披风", "战术卡组盒", "星辉鞋靴"];
	}

	private static IReadOnlyList<NpcTraitGroupSnapshot> BuildTraitGroups(
		RpgNpcState n,
		IReadOnlyList<string> rawTalents,
		string speechStyle,
		string cityName)
	{
		var identityTags = new List<string>(4)
		{
			n.IsCardSpirit ? "卡片精灵" : "决斗者",
			FormatGenderLabel(n.Gender),
			cityName,
		};
		if (n.LinkedCardCode > 0)
			identityTags.Add($"王牌 #{n.LinkedCardCode}");

		var mindTags = new List<string>(5) { speechStyle };
		if (n.Mood >= 75) mindTags.Add("阳光开朗");
		else if (n.Mood >= 50) mindTags.Add("沉稳冷静");
		else mindTags.Add("若有所思");
		if (n.DuelDrive >= 60) mindTags.Add("决斗热忱");
		if (n.ShopCuriosity >= 50) mindTags.Add("好奇心旺");

		var bondTags = new List<string>(4) { FormatFavorRank(n.Favorability) };
		if (n.IsFollowingPlayer) bondTags.Add("同行搭档");
		if (n.AssignedToShop) bondTags.Add("卡店驻守");
		if (n.FavoriteSlot > 0) bondTags.Add($"喜爱{n.FavoriteSlot}号");
		else if (n.IsFavorite) bondTags.Add("特别收藏");

		var skillTags = new List<string>(rawTalents.Take(6));
		if (n.DuelsFought >= 3) skillTags.Add("身经百战");

		return
		[
			new("属性与身份", "#38E1FF", identityTags),
			new("精神与性格", "#C084FC", mindTags),
			new("羁绊与定位", "#F472B6", bondTags),
			new("专长与素質", "#FBBF24", skillTags),
		];
	}

	private static NpcAbilityRatingSnapshot MakeAbility(string key, string label, int level)
	{
		int lv = Math.Clamp(level, 0, 9);
		var grade = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
		return new NpcAbilityRatingSnapshot(key, label, lv, grade.Rank, grade.ColorHex);
	}

	private static IReadOnlyList<NpcAbilityRatingSnapshot> BuildAbilityMatrix(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 80, 0, 7);
		int duelTier = Math.Clamp(1 + n.DuelsFought + (int)(n.DuelDrive / 25f), 0, 9);
		int shopTier = Math.Clamp((n.AssignedToShop ? 3 : 1) + (int)(n.ShopCuriosity / 28f), 0, 9);
		int moodBonus = n.Mood >= 80 ? 1 : 0;
		int spiritBonus = n.IsCardSpirit ? 2 : 0;

		return
		[
			MakeAbility("duel_skill", "决斗技巧", duelTier),
			MakeAbility("chain_read", "连锁洞察", Math.Min(9, duelTier + (n.DuelsFought > 0 ? 1 : 0))),
			MakeAbility("deck_craft", "构筑素养", Math.Min(9, 2 + favTier / 2 + (n.IsCardSpirit ? 1 : 0))),
			MakeAbility("intimacy", "亲密信赖", Math.Min(9, favTier + moodBonus)),
			MakeAbility("synergy", "双打默契", Math.Min(9, favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("speech", "表达话术", Math.Min(9, 1 + (n.TalkStage / 2) + favTier / 2)),
			MakeAbility("knowledge", "教养学识", Math.Min(9, 2 + spiritBonus + favTier / 3)),
			MakeAbility("shop_ops", "店务经营", shopTier),
			MakeAbility("explore", "街区洞察", Math.Min(9, 1 + (int)(n.Rest / 25f) + favTier / 3)),
			MakeAbility("endurance", "体能耐力", Math.Min(9, 2 + (int)(n.Rest / 22f))),
			MakeAbility("hospitality", "茶艺招待", Math.Min(9, 1 + shopTier / 2 + moodBonus)),
			MakeAbility("resonance", "灵魂共鸣", Math.Min(9, spiritBonus + favTier + (n.IsFavorite ? 1 : 0))),
		];
	}

	private static IReadOnlyList<NpcAbilityRatingSnapshot> BuildSpecialties(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 100, 0, 6);
		return
		[
			MakeAbility("sp_deck", "构筑", Math.Min(9, 2 + n.DuelsFought / 2 + favTier / 2)),
			MakeAbility("sp_tag", "双打", Math.Min(9, 1 + favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("sp_shop", "迎客", Math.Min(9, (n.AssignedToShop ? 4 : 1) + favTier / 2)),
			MakeAbility("sp_intel", "情报", Math.Min(9, 1 + n.TalkStage / 2 + favTier / 2)),
			MakeAbility("sp_scout", "探索", Math.Min(9, 2 + (int)(n.Rest / 30f))),
			MakeAbility("sp_bond", "共鸣", Math.Min(9, (n.IsCardSpirit ? 3 : 1) + favTier)),
		];
	}

	private static IReadOnlyList<NpcSecretNoteSnapshot> BuildSecretNotes(RpgNpcState n, string deckName, string cityName)
	{
		return
		[
			new(
				Title: "初阶档案 · 日常习惯与偏好",
				RequiredFavor: 80,
				Unlocked: n.Favorability >= 80,
				Text: $"偏爱使用「{deckName}」，空闲时常在{cityName}的决斗角复盘起手概率与连锁时点。"),
			new(
				Title: "深阶档案 · 羁绊心声",
				RequiredFavor: 240,
				Unlocked: n.Favorability >= 240,
				Text: $"对你已产生深度信赖；在 2v2 双打中会主动为你保留关键手坑与反击资源，并愿意常驻你的卡店帮忙。"),
			new(
				Title: "终阶档案 · 灵魂共鸣誓约",
				RequiredFavor: 480,
				Unlocked: n.Favorability >= 480,
				Text: $"与你的决斗频率完全同步——无论前往哪座都市，都会第一时间响应你的召唤与切磋邀约。"),
		];
	}

	private static string FormatDeckDisplayName(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return "自由构筑";
		return deckId.Trim() switch
		{
			"builtin:astral_mecha" => "星钢机神 · 特摄多变形态",
			"builtin:lyra_magica" => "星咏契约 · 魔法少女多变形态",
			"builtin:chrono_dragon" => "宙隙时龙 · 时空龙多变形态",
			"builtin:ego_resonance" => "Ego · 自我共鸣",
			"builtin:vanguard_leon" => "星辉先锋快攻",
			"builtin:starlight_aria" => "星光魔导均衡",
			var raw when raw.StartsWith("story:", StringComparison.OrdinalIgnoreCase) => raw["story:".Length..].Trim(),
			var raw when raw.StartsWith("local:", StringComparison.OrdinalIgnoreCase) => raw["local:".Length..].Trim(),
			var raw when raw.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase) => raw["builtin:".Length..].Trim(),
			var raw when raw.StartsWith("external:", StringComparison.OrdinalIgnoreCase) => raw["external:".Length..].Trim(),
			var raw => raw,
		};
	}
}
