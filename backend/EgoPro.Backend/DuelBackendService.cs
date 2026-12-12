using System.Collections.Concurrent;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public enum BackendEventChannel
{
	EraView = 0,
	DuelPresentation = 1,
	DuelPrompt = 2,
	System = 3,
}

public sealed record BackendOutboundEvent(
	BackendEventChannel Channel,
	int Id,
	string EventType,
	IReadOnlyDictionary<string, object?> Payload);

public sealed record StartDuelRequest(
	string PlayerName = EraGenderRules.DefaultPlayerName,
	string? PlayerDeckId = null,
	string? BotDeckId = null,
	string OpponentName = "雷欧 (WindBot)",
	string ChainMode = "auto",
	bool AiVsAiSpectate = false,
	bool EnableInteractiveVn = false,
	EraGender PlayerGender = EraGenderRules.DefaultPlayerGender,
	int TurnTimerSeconds = 0,
	bool IsTag = false,
	string? PartnerDeckId = null,
	string PartnerName = "搭档 · 艾莉娅",
	string? Opponent2DeckId = null,
	string Opponent2Name = "凯尔 (WindBot)",
	string? OcgEngine = null,
	bool SolitaireHandTest = false,
	bool NoShuffleDeck = false,
	int StartHand = 5,
	int StartLp = 0,
	bool SolitaireGoFirst = true,
	YdkDeckData? InlinePlayerDeck = null,
	bool IsMatch = false,
	AlterSphereDuelModifierBundle? AlterSphereModifiers = null);

/// <summary>
/// 纯 C# 决斗后端编排服务（零 Godot 依赖）：
/// 组合 <see cref="ExternalDataMount"/>、<see cref="YGOProSharpServerHost"/>、<see cref="WindBotService"/>、
/// <see cref="AgentDuelSession"/> 与 <see cref="EraDuelCutinEngine"/>，向前端提供线程安全的事件流与操作响应通道。
/// </summary>
public sealed partial class DuelBackendService : IDisposable, IAsyncDisposable
{
	public const uint ProtocolClientVersion = 0x1362;

	private readonly ExternalDataMount _mount;
	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _baseAndOriginalCards;
	private readonly EraMonsterGenderRegistry _monsterGenders = new();
	private readonly BanlistCatalog _banlists;
	private readonly SetcodeCatalog _setcodes;
	private readonly IReadOnlyDictionary<int, uint> _cardCategories;
	private readonly CardBookmarkStore _bookmarks;
	private readonly DeckCosmeticsCatalog _cosmetics;
	private readonly CardRarityStore _rarities;
	private readonly RelatedCardsEngine _relatedCards;
	private readonly CardCatalogSearchService _cardSearch;
	private readonly DeckWorkspaceService _deckWorkspace;
	private DeckWorkspaceService _storyDeckWorkspace;
	private readonly PlayerPortraitCatalog _playerPortraits;
	private readonly ErcCharacterWorkspaceService _characterWorkspace;
	private readonly PlayerCardShopService _cardShop;
	private readonly EgoDuelStorytellerService _storyteller;
	private readonly EraCgGalleryService _cgGallery;
	private readonly EraRpgWorldService _rpgWorld;
	private readonly EraVnTheaterEngine _vnTheater;
	private readonly RoguelikeDungeonService _dungeon;
	private readonly AlterSphereService _alterSphere;
	private readonly WorldSaveSlotService _worldSaves;
	private readonly LobbyProgressionService _lobbyProgression;
	private readonly ExternalLocalizationManager _localization;
	private EraGameContentSnapshot _eraContent;
	private readonly EraDuelCutinEngine _cutinEngine;
	private readonly EraDuelBridgeService _duelBridge;
	private readonly EgoProWorkspaceLocator? _workspace;
	private readonly ExternalProjectHotReloader? _hotReloader;
	private readonly ConcurrentQueue<BackendOutboundEvent> _outbound = new();
	private readonly SemaphoreSlim _sessionGate = new(1, 1);
	private readonly CancellationTokenSource _lifetimeCts = new();
	private readonly string _externalLoadWarning = "";

	private int _presentationSeq;
	private int _lastAckPresentationSeq;
	private int _eraViewSeq;
	private int _talkCount;
	private bool _interactiveVnEnabled;
	private EraPlayerProfile _playerProfile = new();
	private int _turnTimerSeconds;
	private bool _isTagMode;
	private bool _isMatchMode;
	private bool _developerMode;
	private string _ocgEngine = "native";
	private string _selectedPlayerDeckId = "builtin:ego_resonance";
	private readonly Dictionary<string, string> _avatarPaths = new(StringComparer.OrdinalIgnoreCase);
	private ActiveDuelInstance? _activeDuel;
	private volatile bool _disposed;

	public DuelBackendService(
		string? explicitExternalRoot = null,
		string? kojoFilePath = null,
		string locale = "zh-CN",
		EgoProWorkspaceLocator? workspace = null,
		bool allowAutoDetectExternal = true,
		string? extraExpansionsDir = null,
		IReadOnlyList<ByodExternalSourceEntry>? explicitExternalSources = null)
	{
		OcgNativeResolver.EnsureInitialized();

		_workspace = workspace;
		_localization = new ExternalLocalizationManager(
			!string.IsNullOrWhiteSpace(workspace?.Manifest.DefaultLocale) ? workspace!.Manifest.DefaultLocale : locale);
		string? tempWorkRoot = workspace is not null ? Path.Combine(workspace.SavesRoot, ".runtime_cache") : null;
		_mount = new ExternalDataMount(
			explicitExternalRoot,
			_localization.ActiveLocale,
			allowAutoDetectExternal,
			extraExpansionsDir,
			tempWorkRoot,
			explicitExternalSources);

		INamedCardRepository diskNamed = EmptyNamedCardRepository.Instance;
		ICardRepository diskCards = EmptyCardRepository.Instance;
		IReadOnlyList<string> safeDbPaths = [];
		if (_mount.DatabasePaths.Count > 0)
		{
			safeDbPaths = _mount.PrepareSafeLocalDatabasePaths();
			if (safeDbPaths.Count > 0)
			{
				var dbManager = new SqliteCardDatabaseManager();
				try
				{
					diskNamed = dbManager.LoadNamedCards(safeDbPaths);
					// 单次 SQLite 扫描复用内存 NamedCard -> ICardRepository，避免启动时重复扫描 14,000+ 行 cards.cdb；
					// 若外部 .cdb 仅有 datas 表无 texts 表（diskNamed 为空），再回退 LoadCards。
					diskCards = diskNamed.GetAllCards().Count > 0
						? new NamedCardToCardRepositoryAdapter(diskNamed)
						: dbManager.LoadCards(safeDbPaths);
				}
				catch (Exception ex)
				{
					_externalLoadWarning = $"外部卡库加载失败（已自动回退内置卡库）：{ex.GetBaseException().Message}";
					diskNamed = EmptyNamedCardRepository.Instance;
					diskCards = EmptyCardRepository.Instance;
				}
			}
		}

		_eraContent = EraGameContentRegistry.LoadFromWorkspace(workspace);
		_namedCards = new CompositeNamedCardRepository(
			OriginalStarlightPack.CreateNamedCardRepository(_eraContent),
			diskNamed);
		_baseAndOriginalCards = new CompositeCardRepository(
			OriginalStarlightPack.CreateCardRepository(_eraContent),
			diskCards);

		IReadOnlyList<string>? initialScripts = null;
		if (workspace is not null)
		{
			_monsterGenders.ReloadFromDataFiles(workspace.EnumerateDataFiles());
			_localization.ReloadFromFiles(workspace.EnumerateLocalizationFiles(), workspace.GameRoot);
			bool loadWorkspaceScripts = workspace.IsExternalProjectSource ||
										!string.IsNullOrWhiteSpace(workspace.Manifest.EntryKojo) ||
										Directory.Exists(workspace.ScriptsRoot);
			if (loadWorkspaceScripts)
			{
				IReadOnlyList<string> discovered = workspace.EnumerateEraScriptFiles();
				if (discovered.Count > 0)
					initialScripts = discovered;
			}
		}

		IReadOnlyList<string> gameplayScripts = EraScriptFileLocator.DiscoverScriptFiles(workspace);
		_cutinEngine = new EraDuelCutinEngine(kojoFilePath, _monsterGenders, _playerProfile, initialScripts, _localization);
		_cutinEngine.VnEventEmitted += EnqueueEraView;
		_duelBridge = new EraDuelBridgeService(_monsterGenders, _eraContent, gameplayScripts);

		// 初始化卡组编辑器纯 C# 后端核心服务（禁限表 / 系列字段 / 32位效果分类 / 收藏夹 / 相关卡引擎 / 全卡库检索 / 本地可写卡组工作区）
		List<string> banlistFiles = [.. _mount.BanlistPaths];
		if (workspace is not null)
		{
			string wsLf = Path.Combine(workspace.DataRoot, "lflist.conf");
			if (File.Exists(wsLf)) banlistFiles.Insert(0, wsLf);
		}
		_banlists = BanlistCatalog.LoadFromSources(banlistFiles, _mount.ScriptArchives);
		string? wsStrings = workspace is not null ? Path.Combine(workspace.DataRoot, "strings.conf") : null;
		_setcodes = SetcodeCatalog.LoadFromMount(_mount, wsStrings);
		_cardCategories = CardCategorySideLoader.LoadCategories(safeDbPaths);
		string savesDir = workspace?.SavesRoot ?? Path.Combine(_mount.TempWorkingRoot, "saves");
		_bookmarks = new CardBookmarkStore(savesDir);
		_cosmetics = new DeckCosmeticsCatalog(_mount, savesDir, _eraContent);
		_rarities = new CardRarityStore(savesDir);
		_relatedCards = new RelatedCardsEngine(_namedCards, _mount, _setcodes);
		_cardSearch = new CardCatalogSearchService(_namedCards, _setcodes, _banlists, _monsterGenders, _cardCategories);
		string localDecksRoot = workspace?.DecksRoot ?? Path.Combine(_mount.TempWorkingRoot, "user_decks");
		_deckWorkspace = new DeckWorkspaceService(localDecksRoot, _mount, _namedCards, _baseAndOriginalCards, _banlists);
		_playerPortraits = new PlayerPortraitCatalog(savesDir, workspace?.GameRoot, workspace?.ModsRoot);
		string writableCharaDataRoot = (workspace is not null && workspace.ResolutionSource is not ("godot_project" or "fallback"))
			? workspace.DataRoot
			: Path.Combine(savesDir, "authoring_data");
		_characterWorkspace = new ErcCharacterWorkspaceService(writableCharaDataRoot, _monsterGenders, workspace);
		_cardShop = new PlayerCardShopService(
			Path.Combine(savesDir, "player_card_shop.json"),
			_namedCards,
			(id, alias) => _mount.ResolveCardArtPath(id, alias),
			initialContent: _eraContent,
			initialScripts: gameplayScripts);
		_storyteller = new EgoDuelStorytellerService(_cardShop, content: _eraContent);
		_cgGallery = new EraCgGalleryService(
			Path.Combine(savesDir, "cg_gallery.json"),
			initialContent: _eraContent,
			workspace: workspace);
		_rpgWorld = new EraRpgWorldService(
			Path.Combine(savesDir, "era_rpg_world.json"),
			_cardShop,
			_storyteller,
			() => _playerProfile,
			initialContent: _eraContent);
		_rpgWorld.AttachCgGallery(_cgGallery);
		_rpgWorld.BindExternalResolvers(
			activeDeckNameProvider: ResolveActiveWorldDeckDisplayName,
			cardNameResolver: code => _namedCards.TryGetCard(code, out NamedCard nc) ? nc.Name : $"Card #{code}",
			monsterGenderRegistry: _monsterGenders);
		if (gameplayScripts.Count > 0)
			_rpgWorld.AttachWorldScripts(gameplayScripts);
		_vnTheater = new EraVnTheaterEngine(
			_rpgWorld,
			snapshotProvider: () => _rpgWorld.GetExplorationSnapshot(),
			localization: _localization);
		_dungeon = new RoguelikeDungeonService(
			Path.Combine(savesDir, "roguelike_dungeon.json"),
			_namedCards,
			_cardShop,
			initialContent: _eraContent,
			initialScripts: gameplayScripts);
		_alterSphere = new AlterSphereService(
			initialContent: _eraContent,
			initialScripts: gameplayScripts);
		_alterSphere.BindWorldCallbacks(
			addWorldDp: (dp, reason) => ((IEraWorldScriptHost)_rpgWorld).AddDp(dp, reason),
			trySpendWorldDp: (cost, reason) => ((IEraWorldScriptHost)_rpgWorld).TrySpendDp(cost, reason),
			addWorldRep: (rep, reason) => ((IEraWorldScriptHost)_rpgWorld).AddReputation(rep, reason),
			addNpcFavor: (npcId, delta) => ((IEraWorldScriptHost)_rpgWorld).AddCharaFavor(npcId, delta),
			getWorldDp: () => ((IEraWorldScriptHost)_rpgWorld).PlayerDp,
			emitWorldLog: (title, text, accent) => ((IEraWorldScriptHost)_rpgWorld).EmitStoryIncidentLog(title, text, accent));
		_rpgWorld.OnWorldClockChanged = (day, slotLabel) =>
			_alterSphere.SyncWorldClock(day, AlterSphereFormatters.ParseTimeSlot(slotLabel));
		_rpgWorld.OnCrisisStarterDeckAdopted = AdoptCrisisStarterDeckForActiveSave;
		_rpgWorld.OnMissionProgressRecorded = (missionId, delta) => _lobbyProgression?.RecordMissionProgress(missionId, delta);
		_rpgWorld.OnMonthlyDebtBillResolved = reliefKey =>
			_alterSphere.ResolveMonthlyCollection(AlterSphereFormatters.ParseDebtRelief(reliefKey)).Message;
		_storyDeckWorkspace = CreateStoryDeckWorkspace(Path.Combine(savesDir, "characters", WorldSaveSlotService.DefaultCharacterId, "decks"));
		_worldSaves = new WorldSaveSlotService(
			savesDir,
			_rpgWorld,
			_cardShop,
			_dungeon,
			getPlayerProfile: () => _playerProfile,
			setPlayerProfile: (name, gender) => SetPlayerProfile(name, gender),
			getSelectedDeckId: () => _selectedPlayerDeckId,
			setSelectedDeckId: deckId => _selectedPlayerDeckId = string.IsNullOrWhiteSpace(deckId) ? "builtin:ego_resonance" : deckId.Trim(),
			resolveDeckCardCodes: ResolveDeckCardCodesForInventory,
			setPlayerProfileWithPortrait: (name, gender, portraitId) => SetPlayerProfile(name, gender, portraitId),
			onActiveCharacterChanged: (charId, _) => RebindStoryDeckWorkspaceForCharacter(charId),
			materializeStarterStoryDeck: MaterializeStarterStoryDeckForCharacter,
			alterSphere: _alterSphere);
		RebindStoryDeckWorkspaceForCharacter(_worldSaves.ActiveCharacterId);
		_lobbyProgression = new LobbyProgressionService(
			Path.Combine(savesDir, "lobby_progression.json"),
			_cardShop,
			initialContent: _eraContent);
		_alterSphere.SnapshotChanged += snap =>
		{
			if (snap.DebtLedger is { TotalPaidDp: > 0 })
				_lobbyProgression.RecordMissionProgress("tushan_first_debt_payment", 1);
		};
		if (_mount.HasExternalData || _cutinEngine.HasExternalScriptLoaded)
			_lobbyProgression.RecordMissionProgress("byod_mount", 1);

		if (workspace is not null)
		{
			_hotReloader = new ExternalProjectHotReloader(
				workspace,
				PerformWorkspaceHotReload,
				debounceMs: 180,
				startImmediately: workspace.Manifest.HotReloadEnabled);
			_hotReloader.Reloaded += OnHotReloadCompleted;
		}
	}

	public ExternalDataMount Mount => _mount;
	public INamedCardRepository NamedCards => _namedCards;
	public BanlistCatalog Banlists => _banlists;
	public SetcodeCatalog Setcodes => _setcodes;
	public IReadOnlyDictionary<int, uint> CardCategories => _cardCategories;
	public CardBookmarkStore Bookmarks => _bookmarks;
	public DeckCosmeticsCatalog Cosmetics => _cosmetics;
	public CardRarityStore Rarities => _rarities;
	public RelatedCardsEngine RelatedCards => _relatedCards;
	public CardCatalogSearchService CardSearch => _cardSearch;
	public DeckWorkspaceService DeckWorkspace => _deckWorkspace;
	public DeckWorkspaceService StoryDeckWorkspace => _storyDeckWorkspace;
	public DeckWorkspaceService GetDeckWorkspace(bool storyIsolated) => storyIsolated ? _storyDeckWorkspace : _deckWorkspace;
	public PlayerPortraitCatalog PlayerPortraits => _playerPortraits;
	public ErcCharacterWorkspaceService CharacterWorkspace => _characterWorkspace;
	public PlayerCardShopService CardShop => _cardShop;
	public EgoDuelStorytellerService Storyteller => _storyteller;
	public EraCgGalleryService CgGallery => _cgGallery;
	public EraRpgWorldService RpgWorld => _rpgWorld;
	public EraVnTheaterEngine VnTheater => _vnTheater;
	public EraGameContentSnapshot EraContent => _eraContent;

	public string? ResolveVnTheaterScriptPath(string relativePath = "scripts/kojo/starlight_vn_theater.erk")
	{
		string raw = (relativePath ?? "scripts/kojo/starlight_vn_theater.erk").Trim();
		if (Path.IsPathRooted(raw) && File.Exists(raw))
			return raw;

		string normalized = raw.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
		if (_workspace is not null)
		{
			if (!string.IsNullOrWhiteSpace(_workspace.GameRoot))
			{
				string wsPath = Path.Combine(_workspace.GameRoot, normalized);
				if (File.Exists(wsPath))
					return wsPath;
			}
			// Also check enabled Mod roots (supports both "mods/<id>/scripts/..." and Mod-relative "scripts/kojo/...")
			foreach (string modDir in _workspace.EnumerateOrderedEnabledModDirectories().Reverse())
			{
				string modCandidate = Path.Combine(modDir, normalized);
				if (File.Exists(modCandidate))
					return modCandidate;
			}
		}
		string cwdPath = Path.Combine(Directory.GetCurrentDirectory(), normalized);
		if (File.Exists(cwdPath))
			return cwdPath;
		string baseDirPath = Path.Combine(AppContext.BaseDirectory, normalized);
		if (File.Exists(baseDirPath))
			return baseDirPath;
		return null;
	}
	public string ResolveWritableWorldErcPath()
	{
		string dataDir = _workspace is not null ? _workspace.DataRoot : Path.Combine(Directory.GetCurrentDirectory(), "data");
		return Path.Combine(dataDir, "world", "open_world.erc");
	}
	public RoguelikeDungeonService Dungeon => _dungeon;
	public AlterSphereService AlterSphere => _alterSphere;
	public WorldSaveSlotService WorldSaves => _worldSaves;
	public LobbyProgressionService LobbyProgression => _lobbyProgression;
	public EraDuelBridgeService DuelBridge => _duelBridge;
	public bool IsStoryModeOwnedCardPoolActive => _rpgWorld.CurrentGameMode == EraWorldGameMode.Story;

	public string ActiveStoryDeckId => _worldSaves.ActiveStoryDeckId;

	public void SetActiveStoryDeck(string storyDeckId, string? displayName = null) =>
		_worldSaves.SetActiveStoryDeck(storyDeckId, displayName);

	public IReadOnlyDictionary<int, int> GetOwnedCardPoolCounts() =>
		_cardShop.GetOwnedCardCountsByCode();

	private DeckWorkspaceService CreateStoryDeckWorkspace(string decksDir) =>
		new(
			decksDir,
			_mount,
			_namedCards,
			_baseAndOriginalCards,
			_banlists,
			idPrefix: DeckWorkspaceService.StoryIdPrefix,
			includeExternalAndBuiltInDecks: false);

	private void RebindStoryDeckWorkspaceForCharacter(string characterId)
	{
		string dir = _worldSaves.GetCharacterDecksDir(characterId);
		_storyDeckWorkspace = CreateStoryDeckWorkspace(dir);
	}

	private (string StoryDeckId, string StoryDeckName) MaterializeStarterStoryDeckForCharacter(string characterId, string sourceDeckId)
	{
		string dir = _worldSaves.GetCharacterDecksDir(characterId);
		DeckWorkspaceService ws = CreateStoryDeckWorkspace(dir);
		_storyDeckWorkspace = ws;

		YdkDeckData sourceYdk = ResolveAnyDeckData(sourceDeckId);
		WorldStarterDeckPreset? preset = WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(p =>
			string.Equals(p.Id, sourceDeckId, StringComparison.OrdinalIgnoreCase));
		string desiredName = preset?.Title ?? (!string.IsNullOrWhiteSpace(sourceYdk.Name) ? sourceYdk.Name : "故事初始卡组");
		DeckEditSession mat = ws.MaterializeDeckFromData(desiredName, sourceYdk, _banlists.DefaultBanlistId);
		return (mat.DeckId, mat.DeckName);
	}

	/// <summary>
	/// Ensures the active Story Mode character has at least one editable isolated Story Deck in
	/// <c>saves/characters/&lt;charId&gt;/decks/</c> and that all its cards are seeded into their owned inventory.
	/// Returns the resolved <c>story:...</c> deck ID.
	/// </summary>
	public string EnsureStoryStarterDeckMaterialized(string? fallbackDeckId = null)
	{
		RebindStoryDeckWorkspaceForCharacter(_worldSaves.ActiveCharacterId);
		IReadOnlyList<DeckListItem> existing = _storyDeckWorkspace.ListAllDecks();
		string activeId = _worldSaves.ActiveStoryDeckId;
		if (!string.IsNullOrWhiteSpace(activeId) &&
			existing.Any(d => string.Equals(d.Id, activeId, StringComparison.OrdinalIgnoreCase)))
		{
			EnsureSelectedDeckSeededForStoryMode(activeId);
			return activeId;
		}
		if (existing.Count > 0)
		{
			_worldSaves.SetActiveStoryDeck(existing[0].Id, existing[0].Name);
			EnsureSelectedDeckSeededForStoryMode(existing[0].Id);
			return existing[0].Id;
		}

		string seedSource = !string.IsNullOrWhiteSpace(fallbackDeckId)
			? fallbackDeckId.Trim()
			: (!string.IsNullOrWhiteSpace(_selectedPlayerDeckId) ? _selectedPlayerDeckId : "builtin:ego_resonance");
		(string matId, string matName) = MaterializeStarterStoryDeckForCharacter(_worldSaves.ActiveCharacterId, seedSource);
		_worldSaves.SetActiveStoryDeck(matId, matName);
		EnsureSelectedDeckSeededForStoryMode(matId);
		return matId;
	}

	/// <summary>
	/// 在开局危机选卡事件中将玩家选定的原创多变形态三本家卡组（星钢机神 / 星咏契约 / 宙隙时龙）
	/// 正式适配到当前角色：故事模式复制到独立卡盒并全量写入持有卡池，自由模式直接切换主战卡组。
	/// </summary>
	public string AdoptCrisisStarterDeckForActiveSave(string deckId)
	{
		string resolvedId = string.IsNullOrWhiteSpace(deckId)
			? EgoOriginalTriadCatalog.DeckIdAstralMecha
			: deckId.Trim();

		IReadOnlyList<int>? codes = ResolveDeckCardCodesForInventory(resolvedId);
		if (codes is { Count: > 0 })
			_cardShop.SeedDeckCardsIntoInventory(codes);

		if (IsStoryModeOwnedCardPoolActive)
		{
			(string matId, string matName) = MaterializeStarterStoryDeckForCharacter(_worldSaves.ActiveCharacterId, resolvedId);
			_worldSaves.SetActiveStoryDeck(matId, matName);
			return matName;
		}

		SetSelectedPlayerDeckId(resolvedId);
		return WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(d =>
			string.Equals(d.Id, resolvedId, StringComparison.OrdinalIgnoreCase))?.Title ?? resolvedId;
	}

	private string ResolveActiveWorldDeckDisplayName()
	{
		if (IsStoryModeOwnedCardPoolActive)
		{
			string sid = _worldSaves.ActiveStoryDeckId;
			if (!string.IsNullOrWhiteSpace(sid))
			{
				DeckListItem? match = _storyDeckWorkspace.ListAllDecks()
					.FirstOrDefault(d => string.Equals(d.Id, sid, StringComparison.OrdinalIgnoreCase));
				if (match is not null)
					return match.Name;
			}
		}
		return WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(d =>
			string.Equals(d.Id, _selectedPlayerDeckId, StringComparison.OrdinalIgnoreCase))?.Title
			?? _selectedPlayerDeckId;
	}

	/// <summary>
	/// Ensures the player's currently selected starter/active deck is seeded into <see cref="PlayerCardShopService"/>
	/// inventory when opening Deck Editor in Story Mode on legacy saves created before starter-deck seeding.
	/// </summary>
	public void EnsureSelectedDeckSeededForStoryMode(string? deckId = null)
	{
		string targetId = string.IsNullOrWhiteSpace(deckId)
			? (!string.IsNullOrWhiteSpace(_worldSaves.ActiveStoryDeckId) ? _worldSaves.ActiveStoryDeckId : _selectedPlayerDeckId)
			: deckId.Trim();
		IReadOnlyList<int>? codes = ResolveDeckCardCodesForInventory(targetId);
		if (codes is { Count: > 0 })
			_cardShop.SeedDeckCardsIntoInventory(codes);
	}

	public IReadOnlyList<DeckOptionInfo> GetNpcDeckOptions() =>
		_mount.BotDecks.Concat(_storyDeckWorkspace.GetLocalDeckOptions()).Concat(_deckWorkspace.GetLocalDeckOptions())
			.DistinctBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();

	public ExplorationActionOutcome AssignNpcDeck(string npcId, string deckId)
	{
		var choice = GetNpcDeckOptions().FirstOrDefault(d => d.Id == deckId);
		if (choice is not null)
		{
			var deck = ResolveAnyDeckData(choice.Id, forBot: true);
			if (deck.Main.Count is < 40 or > 60 || deck.Extra.Count > 15 || deck.Side.Count > 15)
				return new(false, "卡组张数不符合要求，请在编辑器中调整。", _rpgWorld.GetExplorationSnapshot());
		}
		return _rpgWorld.SetNpcDeck(npcId, choice);
	}

	public YdkDeckData ResolveAnyDeckData(string? deckId, bool forBot = false)
	{
		if (!string.IsNullOrWhiteSpace(deckId))
		{
			if (_storyDeckWorkspace.TryLoadDeckDataById(deckId, out YdkDeckData? storyYdk) && storyYdk is not null)
				return storyYdk;
			if (_deckWorkspace.TryLoadDeckDataById(deckId, out YdkDeckData? localYdk) && localYdk is not null)
				return localYdk;
		}
		return _mount.LoadDeckData(deckId, forBot: forBot);
	}

	private IReadOnlyList<int>? ResolveDeckCardCodesForInventory(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;
		try
		{
			YdkDeckData ydk = ResolveAnyDeckData(deckId, forBot: false);
			var all = new List<int>(ydk.Main.Count + ydk.Extra.Count + ydk.Side.Count);
			all.AddRange(ydk.Main);
			all.AddRange(ydk.Extra);
			all.AddRange(ydk.Side);
			return all.Count > 0 ? all : null;
		}
		catch
		{
			return null;
		}
	}
	public bool IsSolitaireHandTest => _activeDuel?.IsSolitaire ?? false;
	public bool IsMatchMode => _isMatchMode;
	public bool IsActiveDuelMatch => _activeDuel?.IsMatch ?? false;
	public string ExternalLoadWarning => _externalLoadWarning;
	public EraMonsterGenderRegistry MonsterGenders => _monsterGenders;
	public ExternalLocalizationManager Localization => _localization;
	public EraPlayerProfile PlayerProfile => _playerProfile;
	public string SelectedPlayerDeckId => _selectedPlayerDeckId;

	public void SetSelectedPlayerDeckId(string? deckId)
	{
		_selectedPlayerDeckId = string.IsNullOrWhiteSpace(deckId) ? "builtin:ego_resonance" : deckId.Trim();
	}
	public int TurnTimerSeconds => _turnTimerSeconds;
	public bool IsTagMode => _isTagMode;
	public bool DeveloperMode => _developerMode;
	public string OcgEngine => _developerMode ? _ocgEngine : "native";
	public string OcgEngineLabel => FormatOcgEngineLabel(OcgEngine);
	public string ActiveLocale => _localization.ActiveLocale;
	public bool HasExternalEraScript => _cutinEngine.HasExternalScriptLoaded;
	public bool IsHotReloadEnabled => _hotReloader?.IsEnabled ?? false;
	public int HotReloadCount => _hotReloader?.ReloadCount ?? 0;
	public int AriaFavor => _cutinEngine.CurrentAriaFavor;

	public void SetLocale(string locale)
	{
		_localization.SetLocale(locale);
		EnqueueSystem("locale_changed", new Dictionary<string, object?>
		{
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
		});
	}

	public string Translate(string key, string? fallback = null, string? explicitLocale = null) =>
		_localization.Translate(key, fallback, explicitLocale);

	public void SetHotReloadEnabled(bool enabled) => _hotReloader?.SetEnabled(enabled);

	public ExternalProjectReloadResult TriggerHotReloadNow()
	{
		if (_hotReloader is not null)
			return _hotReloader.TriggerManualReload();

		return new ExternalProjectReloadResult(
			Success: true,
			ReloadNumber: 0,
			ChangedFiles: [],
			ScriptsCount: _cutinEngine.LoadedScriptCount,
			DataCount: 0,
			PackageCount: 0,
			ModsCount: 0,
			ErrorMessage: "未绑定外部项目工作区");
	}

	private ExternalProjectReloadResult PerformWorkspaceHotReload(IReadOnlyList<string> changedFiles)
	{
		EgoProWorkspaceLocator ws = _workspace!;
		IReadOnlyList<string> dataFiles = ws.EnumerateDataFiles();
		IReadOnlyList<string> locFiles = ws.EnumerateLocalizationFiles();
		IReadOnlyList<string> scriptFiles = ws.EnumerateEraScriptFiles();
		IReadOnlyList<string> pckFiles = ws.EnumeratePackagePckFiles();
		IReadOnlyList<string> modDirs = ws.EnumerateModDirectories();

		EraGameContentRegistry.InvalidateCache();
		_eraContent = EraGameContentRegistry.LoadFromWorkspace(ws);
		_monsterGenders.ReloadFromDataFiles(dataFiles);
		_characterWorkspace.ReloadAll();
		_duelBridge.ReloadFromContent(_eraContent);
		_cosmetics.ReloadFromContent(_eraContent, _mount);
		_cardShop.ReloadFromContent(_eraContent);
		_dungeon.ReloadFromContent(_eraContent);
		_alterSphere.ReloadFromContent(_eraContent);
		_lobbyProgression.ReloadFromContent(_eraContent);
		_cgGallery.ReloadFromContent(_eraContent, ws);
		_rpgWorld.ReloadOpenWorldFromContent(_eraContent);
		LocalizationSnapshot locSnap = _localization.ReloadFromFiles(locFiles, ws.GameRoot);

		bool shouldLoadScripts = ws.IsExternalProjectSource ||
								 !string.IsNullOrWhiteSpace(ws.Manifest.EntryKojo) ||
								 Directory.Exists(ws.ScriptsRoot);
		(bool ok, int loadedScripts, string err) = shouldLoadScripts
			? _cutinEngine.ReloadExternalScripts(scriptFiles)
			: (true, 0, "");
		if (ok)
		{
			IReadOnlyList<string> gameplayScripts = EraScriptFileLocator.DiscoverScriptFiles(ws);
			if (gameplayScripts.Count > 0)
			{
				_duelBridge.ReloadScripts(gameplayScripts);
				_cardShop.ReloadScripts(gameplayScripts);
				_dungeon.ReloadScripts(gameplayScripts);
				_alterSphere.ReloadScripts(gameplayScripts);
				_rpgWorld.AttachWorldScripts(gameplayScripts);
			}
		}

		return new ExternalProjectReloadResult(
			Success: ok,
			ReloadNumber: (_hotReloader?.ReloadCount ?? 0) + (ok ? 1 : 0),
			ChangedFiles: changedFiles,
			ScriptsCount: loadedScripts,
			DataCount: dataFiles.Count,
			PackageCount: pckFiles.Count,
			ModsCount: modDirs.Count,
			ErrorMessage: err,
			LocalizationCount: locSnap.Sources.Count,
			LocalizationZipCount: locSnap.ZipPackCount,
			LocalizationEntryCount: locSnap.TotalEntryCount);
	}

	private void OnHotReloadCompleted(ExternalProjectReloadResult res)
	{
		EnqueueSystem("project_hot_reloaded", new Dictionary<string, object?>
		{
			["success"] = res.Success,
			["reload_count"] = res.ReloadNumber,
			["changed_files"] = res.ChangedFiles.Cast<object?>().ToList(),
			["scripts_count"] = res.ScriptsCount,
			["data_count"] = res.DataCount,
			["localization_count"] = res.LocalizationCount,
			["localization_zip_count"] = res.LocalizationZipCount,
			["localization_entries_count"] = res.LocalizationEntryCount,
			["package_count"] = res.PackageCount,
			["mods_count"] = res.ModsCount,
			["has_external_era_script"] = _cutinEngine.HasExternalScriptLoaded,
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
			["error"] = res.ErrorMessage,
		});
	}

	public void SetTurnTimerSeconds(int seconds)
	{
		_turnTimerSeconds = Math.Clamp(seconds, 0, 3600);
		EnqueueSystem("turn_timer_changed", new Dictionary<string, object?>
		{
			["turn_timer_seconds"] = _turnTimerSeconds,
		});
	}

	public void SetDuelMode(bool isTag)
	{
		_isTagMode = isTag;
		if (isTag) _isMatchMode = false;
		EnqueueSystem("duel_mode_changed", new Dictionary<string, object?>
		{
			["is_tag"] = _isTagMode,
			["is_match"] = _isMatchMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : (_isMatchMode ? "match_bo3" : "single_1v1"),
			["ocg_engine"] = _ocgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			["start_lp"] = _isTagMode ? 16000 : 8000,
		});
	}

	public void SetMatchMode(bool isMatch)
	{
		_isMatchMode = isMatch;
		if (isMatch) _isTagMode = false;
		EnqueueSystem("duel_mode_changed", new Dictionary<string, object?>
		{
			["is_tag"] = _isTagMode,
			["is_match"] = _isMatchMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : (_isMatchMode ? "match_bo3" : "single_1v1"),
			["ocg_engine"] = _ocgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			["start_lp"] = _isTagMode ? 16000 : 8000,
		});
	}

	public static string NormalizeOcgEngine(string? raw) => (raw ?? "native").Trim().ToLowerInvariant() switch
	{
		"ego_ocg" or "egoocg" or "ego" or "csharp" or "managed" => "ego_ocg",
		_ => "native",
	};

	public static string FormatOcgEngineLabel(string? engine) =>
		NormalizeOcgEngine(engine) == "ego_ocg"
			? "EgoOCG [实验性] (纯 C# 规则引擎)"
			: "OCGCore (原生 C++)";

	public void SetDeveloperMode(bool enabled)
	{
		_developerMode = enabled;
		if (!_developerMode && _ocgEngine != "native")
		{
			_ocgEngine = "native";
			EnqueueSystem("ocg_engine_changed", new Dictionary<string, object?>
			{
				["ocg_engine"] = _ocgEngine,
				["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			});
		}
		EnqueueSystem("developer_mode_changed", new Dictionary<string, object?>
		{
			["developer_mode"] = _developerMode,
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
		});
	}

	public void SetOcgEngine(string? engine, bool requireDeveloperMode = false)
	{
		string normalized = NormalizeOcgEngine(engine);
		if (requireDeveloperMode && !_developerMode && normalized == "ego_ocg")
			normalized = "native";
		_ocgEngine = normalized;
		EnqueueSystem("ocg_engine_changed", new Dictionary<string, object?>
		{
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
		});
	}

	public static string NormalizeAvatarSlot(string? slot) => (slot ?? "").Trim().ToLowerInvariant() switch
	{
		"player" or "self" or "p0" => "player",
		"partner" or "teammate" or "p1" => "partner",
		"opp1" or "opponent" or "opponent1" or "p2" => "opp1",
		"opp2" or "opponent2" or "p3" => "opp2",
		_ => "player",
	};

	public void SetAvatarPath(string slot, string? filePath, bool emitEvent = true)
	{
		string normSlot = NormalizeAvatarSlot(slot);
		string clean = string.IsNullOrWhiteSpace(filePath) ? "" : filePath.Trim();
		if (clean.Length > 0 && !File.Exists(clean))
			clean = "";

		if (clean.Length == 0)
			_avatarPaths.Remove(normSlot);
		else
			_avatarPaths[normSlot] = clean;

		if (emitEvent)
		{
			EnqueueSystem("avatar_changed", new Dictionary<string, object?>
			{
				["slot"] = normSlot,
				["path"] = GetAvatarPath(normSlot),
				["avatars"] = GetResolvedAvatarMap(),
			});
		}
	}

	public string GetAvatarPath(string slot)
	{
		string normSlot = NormalizeAvatarSlot(slot);
		if (_avatarPaths.TryGetValue(normSlot, out string? explicitPath) &&
			!string.IsNullOrWhiteSpace(explicitPath) &&
			File.Exists(explicitPath))
		{
			return explicitPath;
		}

		// Optional BYOD auto-discovery: workspace avatars/, external_data/avatars/, or any mounted BYOD source avatars/
		var searchRoots = new List<string>();
		if (!string.IsNullOrWhiteSpace(_workspace?.GameRoot)) searchRoots.Add(_workspace!.GameRoot);
		if (!string.IsNullOrWhiteSpace(_workspace?.ExternalDataRoot)) searchRoots.Add(_workspace!.ExternalDataRoot);
		foreach (string r in _mount.MountedRoots)
		{
			if (!string.IsNullOrWhiteSpace(r))
				searchRoots.Add(r);
		}
		string[] exts = [".png", ".jpg", ".jpeg", ".webp"];
		foreach (string root in searchRoots)
		{
			if (string.IsNullOrWhiteSpace(root)) continue;
			string dir = Path.Combine(root, "avatars");
			if (!Directory.Exists(dir)) continue;
			foreach (string ext in exts)
			{
				string candidate = Path.Combine(dir, normSlot + ext);
				if (File.Exists(candidate))
					return candidate;
			}
		}

		return "";
	}

	public Dictionary<string, object?> GetResolvedAvatarMap() => new()
	{
		["player"] = GetAvatarPath("player"),
		["partner"] = GetAvatarPath("partner"),
		["opp1"] = GetAvatarPath("opp1"),
		["opp2"] = GetAvatarPath("opp2"),
	};

	public void SetPlayerProfile(string? name, EraGender gender, string? portraitId = null)
	{
		string cleanName = string.IsNullOrWhiteSpace(name) ? EraGenderRules.DefaultPlayerName : name.Trim();
		string resolvedPortrait = !string.IsNullOrWhiteSpace(portraitId)
			? portraitId.Trim()
			: (!string.IsNullOrWhiteSpace(_playerProfile.PortraitId)
				? _playerProfile.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(gender));
		_playerProfile = new EraPlayerProfile(cleanName, gender, resolvedPortrait);
		_cutinEngine.SetPlayerProfile(cleanName, gender);
		_worldSaves?.SyncActiveCharacterProfileFromPlayer();
		EnqueueSystem("player_profile_changed", new Dictionary<string, object?>
		{
			["player_name"] = cleanName,
			["player_gender"] = gender.ToKey(),
			["player_gender_label"] = gender.ToDisplayName(),
			["player_portrait_id"] = resolvedPortrait,
		});
	}

	public void SetPlayerPortrait(string portraitId)
	{
		if (string.IsNullOrWhiteSpace(portraitId))
			return;
		SetPlayerProfile(_playerProfile.Name, _playerProfile.Gender, portraitId.Trim());
	}

	public bool TryDequeueEvent(out BackendOutboundEvent? ev) => _outbound.TryDequeue(out ev);

	public IReadOnlyDictionary<string, object?> GetCatalogSnapshot()
	{
		return new Dictionary<string, object?>
		{
			["has_external_data"] = _mount.HasExternalData,
			["mounted_root"] = _mount.MountedRoot ?? "",
			["mounted_roots"] = _mount.MountedRoots.Cast<object?>().ToList(),
			["external_sources"] = _mount.MountedSources.Select(static s => (object?)new Dictionary<string, object?>
			{
				["id"] = s.Id,
				["path"] = s.Path,
				["kind"] = s.Kind,
				["label"] = s.Label,
				["detected_kind"] = s.DetectedKind,
				["enabled"] = s.Enabled,
				["available"] = s.IsAvailable,
				["db_count"] = s.DatabaseCount,
				["script_count"] = s.ScriptSourceCount,
				["art_count"] = s.ArtSourceCount,
				["deck_count"] = s.DeckCount,
				["status_note"] = s.StatusNote,
			}).ToList(),
			["external_source_count"] = _mount.MountedSources.Count(static s => s.Enabled && s.IsAvailable),
			["external_client_kind"] = _mount.DetectedClientKind,
			["external_load_warning"] = _externalLoadWarning,
			["external_db_count"] = _mount.DatabasePaths.Count,
			["external_archive_count"] = _mount.ScriptArchives.Count,
			["external_script_dir_count"] = _mount.ScriptDirectories.Count,
			["external_art_dir_count"] = _mount.ArtDirectories.Count,
			["external_field_art_dir_count"] = _mount.FieldArtDirectories.Count,
			["external_archive_art_count"] = _mount.ArchiveArtEntryCount,
			["external_sound_dir_count"] = _mount.SoundDirectories.Count,
			["external_audio_sfx_count"] = _mount.Audio.SfxCount,
			["external_audio_bgm_count"] = _mount.Audio.BgmCount,
			["external_single_puzzle_count"] = _mount.SinglePuzzleCount,
			["external_pack_deck_count"] = _mount.PackDeckCount,
			["card_back_path"] = _mount.CardBackPath ?? "",
			["opp_card_back_path"] = _mount.Skin.OpponentCardBackPath ?? _mount.CardBackPath ?? "",
			["skin_name"] = _mount.Skin.SkinName,
			["skin_source"] = _mount.Skin.SourceKind,
			["skin_mat_path"] = _mount.Skin.MatTexturePath ?? "",
			["skin_field_overlay_path"] = _mount.Skin.FieldOverlayPath ?? "",
			["skin_phase_orb_path"] = _mount.Skin.PhaseOrbTexturePath ?? "",
			["audio_sfx"] = _mount.Audio.SfxPaths.ToDictionary(static kv => kv.Key, static kv => (object?)kv.Value),
			["audio_bgm"] = _mount.Audio.BgmByMood.ToDictionary(static kv => kv.Key, static kv => (object?)kv.Value.Cast<object?>().ToList()),
			["total_card_count"] = _namedCards.GetAllCards().Count,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
			["player_name"] = _playerProfile.Name,
			["player_gender"] = _playerProfile.Gender.ToKey(),
			["player_gender_label"] = _playerProfile.Gender.ToDisplayName(),
			["turn_timer_seconds"] = _turnTimerSeconds,
			["is_tag"] = _isTagMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : "single_1v1",
			["developer_mode"] = _developerMode,
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
			["avatars"] = GetResolvedAvatarMap(),
			["default_monster_gender"] = EraGenderRules.DefaultMonsterGender.ToKey(),
			["default_monster_gender_label"] = EraGenderRules.DefaultMonsterGender.ToDisplayName(),
			["monster_gender_override_count"] = _monsterGenders.OverrideCount,
			["has_external_era_script"] = _cutinEngine.HasExternalScriptLoaded,
			["loaded_scripts_count"] = _cutinEngine.LoadedScriptCount,
			["hot_reload_enabled"] = IsHotReloadEnabled,
			["hot_reload_count"] = HotReloadCount,
			["scripts_count"] = _workspace?.EnumerateEraScriptFiles().Count ?? _cutinEngine.LoadedScriptCount,
			["data_count"] = _workspace?.EnumerateDataFiles().Count ?? 0,
			["localization_count"] = _localization.LoadedSourceCount,
			["localization_zip_count"] = _localization.ZipPackCount,
			["localization_entries_count"] = _localization.TotalEntryCount,
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
			["package_count"] = _workspace?.EnumeratePackagePckFiles().Count ?? 0,
			["mods_count"] = _workspace?.EnumerateModDirectories().Count ?? 0,
			["launcher_notice"] = EraGenderRules.LauncherComplianceNotice,
			["player_decks"] = _deckWorkspace.GetLocalDeckOptions()
				.Concat(_mount.PlayerDecks)
				.Select(d =>
				{
					(int m, int e, int s, int[] pickups) = DeckWorkspaceService.QuickInspectDeckOption(d, _mount, forBot: false);
					return (object?)new Dictionary<string, object?>
					{
						["id"] = d.Id,
						["name"] = d.DisplayName,
						["source"] = d.SourceKind,
						["main_count"] = m,
						["extra_count"] = e,
						["side_count"] = s,
						["pickup_codes"] = pickups.Select(static c => (object?)c).ToList(),
					};
				}).ToList(),
			["bot_decks"] = _mount.BotDecks.Select(d =>
			{
				(int m, int e, int s, int[] pickups) = DeckWorkspaceService.QuickInspectDeckOption(d, _mount, forBot: true);
				return (object?)new Dictionary<string, object?>
				{
					["id"] = d.Id,
					["name"] = d.DisplayName,
					["source"] = d.SourceKind,
					["main_count"] = m,
					["extra_count"] = e,
					["side_count"] = s,
					["pickup_codes"] = pickups.Select(static c => (object?)c).ToList(),
				};
			}).ToList(),
			["local_decks_root"] = _deckWorkspace.LocalDecksRoot,
			["banlist_count"] = _banlists.Summaries.Count,
			["setcode_count"] = _setcodes.SetnameCount,
		};
	}

	public IReadOnlyDictionary<string, object?> GetCardDetail(int code)
	{
		if (code <= 0 || !_namedCards.TryGetCard(code, out NamedCard? card))
		{
			return new Dictionary<string, object?>
			{
				["code"] = code,
				["found"] = false,
				["name"] = code > 0 ? $"Card #{code}" : "里侧表示卡片",
				["desc"] = code > 0 ? "未在当前挂载卡库中找到该卡文本。" : "当前处于里侧/未知状态。",
			};
		}

		return BuildCardMetadataDict(card);
	}

	public DungeonActionOutcome StartDungeonRunWithDeck(string? playerDeckId = null, int? explicitSeed = null)
	{
		string reqDeckId = !string.IsNullOrWhiteSpace(playerDeckId)
			? playerDeckId.Trim()
			: (IsStoryModeOwnedCardPoolActive && !string.IsNullOrWhiteSpace(_worldSaves.ActiveStoryDeckId)
				? _worldSaves.ActiveStoryDeckId
				: "builtin:ego_resonance");
		YdkDeckData sourceDeck = ResolveAnyDeckData(reqDeckId, forBot: false);
		return _dungeon.StartNewRun(reqDeckId, sourceDeck, explicitSeed);
	}

	public Task StartDungeonNodeDuelAsync(string nodeId, string? chainMode = null, CancellationToken ct = default)
	{
		DungeonLaunchDuelDescriptor? launch = _dungeon.GetPendingLaunchForNode(nodeId);
		if (launch is null)
		{
			EnqueueSystem("duel_runtime_error", new Dictionary<string, object?> { ["message"] = $"未找到可开启决斗的迷宫节点：{nodeId}" });
			return Task.CompletedTask;
		}

		var req = new StartDuelRequest(
			PlayerName: _playerProfile.Name,
			PlayerDeckId: null,
			BotDeckId: launch.BotDeckId,
			OpponentName: launch.OpponentName,
			ChainMode: string.IsNullOrWhiteSpace(chainMode) ? "auto" : chainMode,
			AiVsAiSpectate: false,
			EnableInteractiveVn: false,
			PlayerGender: _playerProfile.Gender,
			TurnTimerSeconds: _turnTimerSeconds,
			IsTag: false,
			OcgEngine: OcgEngine,
			StartHand: launch.StartHand,
			StartLp: launch.StartLp,
			InlinePlayerDeck: launch.InlineDeck,
			IsMatch: false);
		return StartDuelAsync(req, ct);
	}

	public async Task StartDuelAsync(StartDuelRequest request, CancellationToken ct = default)
	{
		if (_disposed)
			return;

		using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);
		CancellationToken runCt = linkedCts.Token;

		bool gateAcquired = false;
		try
		{
			await _sessionGate.WaitAsync(runCt).ConfigureAwait(false);
			gateAcquired = true;
		}
		catch (OperationCanceledException) when (_disposed || _lifetimeCts.IsCancellationRequested)
		{
			return;
		}
		catch (ObjectDisposedException)
		{
			return;
		}

		try
		{
			if (_disposed)
				return;

			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
			if (_disposed)
				return;

			bool isSolitaire = request.SolitaireHandTest;
			bool isTag = !isSolitaire && request.IsTag;
			bool isMatch = !isSolitaire && !isTag && request.IsMatch;
			AlterSphereDuelModifierBundle? alterMods = request.AlterSphereModifiers ?? _duelBridge.ActiveAlterSphereModifiers;
			_duelBridge.SetActiveAlterSphereModifiers(alterMods);
			int baseStartLp = request.StartLp > 0 ? Math.Clamp(request.StartLp, 500, 99999) : (isTag ? 16000 : 8000);
			int startLp = Math.Clamp(baseStartLp + (alterMods?.BonusStartLp ?? 0), 500, 99999);
			int startHand = Math.Clamp(request.StartHand + (alterMods?.BonusStartHand ?? 0), 1, 15);
			if (alterMods is not null)
			{
				EnqueueSystem("altersphere_duel_modifiers_applied", new Dictionary<string, object?>
				{
					["x"] = alterMods.X,
					["y"] = alterMods.Y,
					["tile_id"] = alterMods.TileDefId,
					["tile_name"] = alterMods.TileName,
					["resonance_tier"] = alterMods.ResonanceTier.ToString(),
					["attribute_atk_bonus"] = alterMods.AttributeAtkBonus,
					["reaction_count"] = alterMods.ActiveReactions.Count,
					["rule_hooks"] = alterMods.RuleHookIds.Cast<object?>().ToList(),
					["summary"] = alterMods.BuildCompactSummary(),
					["bonus_start_lp"] = alterMods.BonusStartLp,
					["bonus_start_hand"] = alterMods.BonusStartHand,
				});
			}
			_isTagMode = isTag;
			_isMatchMode = isMatch;

			YdkDeckData playerYdk = request.InlinePlayerDeck is not null
				? request.InlinePlayerDeck
				: ResolveAnyDeckData(request.PlayerDeckId, forBot: false);
			var npcOptions = GetNpcDeckOptions();
			DeckOptionInfo? botOption = isSolitaire
				? null
				: (npcOptions.FirstOrDefault(d =>
					string.Equals(d.Id, request.BotDeckId, StringComparison.OrdinalIgnoreCase)) ?? _mount.BotDecks.FirstOrDefault());
			YdkDeckData botYdk = isSolitaire
				? new YdkDeckData("单人试手木桩卡组", Enumerable.Repeat(OriginalStarlightPack.AriaAceCode, 40).ToList(), [], [], [])
				: ResolveAnyDeckData(botOption?.Id ?? request.BotDeckId, forBot: true);
			string botYdkPath = isSolitaire
				? ""
				: (botOption?.FilePath is { Length: > 0 } existingPath && File.Exists(existingPath)
					? existingPath
					: _mount.MaterializeTempYdk(botYdk, "ActiveBotDeck"));

			// 2v2 Tag extra seats: Seat 1 Partner + Seat 3 Opponent 2
			string partnerDeckReqId = string.IsNullOrWhiteSpace(request.PartnerDeckId) ? (request.PlayerDeckId ?? "") : request.PartnerDeckId;
			DeckOptionInfo? partnerOption = npcOptions.FirstOrDefault(d =>
				string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase))
				?? _deckWorkspace.GetLocalDeckOptions().FirstOrDefault(d => string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase))
				?? _mount.PlayerDecks.FirstOrDefault(d => string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase));
			YdkDeckData partnerYdk = isTag
				? ResolveAnyDeckData(partnerDeckReqId, forBot: false)
				: playerYdk;
			string partnerYdkPath = isTag
				? (partnerOption?.FilePath is { Length: > 0 } pPath && File.Exists(pPath) ? pPath : _mount.MaterializeTempYdk(partnerYdk, "ActivePartnerDeck"))
				: "";

			string opp2DeckReqId = string.IsNullOrWhiteSpace(request.Opponent2DeckId) ? (botOption?.Id ?? request.BotDeckId ?? "") : request.Opponent2DeckId;
			DeckOptionInfo? opp2Option = npcOptions.FirstOrDefault(d =>
				string.Equals(d.Id, opp2DeckReqId, StringComparison.OrdinalIgnoreCase)) ?? botOption;
			YdkDeckData opp2Ydk = isTag ? ResolveAnyDeckData(opp2Option?.Id ?? opp2DeckReqId, forBot: true) : botYdk;
			string opp2YdkPath = isTag
				? (opp2Option?.FilePath is { Length: > 0 } o2Path && File.Exists(o2Path) ? o2Path : _mount.MaterializeTempYdk(opp2Ydk, "ActiveOpp2Deck"))
				: "";

			string resolvedPartnerName = string.IsNullOrWhiteSpace(request.PartnerName) ? "搭档 · 艾莉娅" : request.PartnerName.Trim();
			string resolvedOpponentName = isSolitaire
				? "木桩标靶 (单人试手)"
				: (string.IsNullOrWhiteSpace(request.OpponentName) ? "雷欧 (WindBot)" : request.OpponentName.Trim());
			string resolvedOpponent2Name = string.IsNullOrWhiteSpace(request.Opponent2Name) ? "凯尔 (WindBot)" : request.Opponent2Name.Trim();

			InMemoryScriptProvider originalScripts = OriginalStarlightPack.CreateScriptProvider(_eraContent, _workspace);

			// 直接复用内存已加载的 _baseAndOriginalCards，禁止 YGOProSharpServer.CreateHost 再次重复扫描 cards.cdb
			var serverOptions = new ServerOptions
			{
				RootPath = _mount.MountedRoot ?? _mount.TempWorkingRoot,
				DatabaseFile = "__egopro_preloaded_in_memory__.cdb",
				BanlistFile = _mount.BanlistPaths.FirstOrDefault() ?? "lflist.conf",
				EnableNetworkListener = false,
				AutoLoadExpansions = false,
				ExtraDatabases = [],
				ExtraScriptDirectories = _mount.ScriptDirectories,
				ExtraScriptArchives = _mount.ScriptArchives,
				ExtraBanlistFiles = _mount.BanlistPaths,
				AdditionalCardRepositories = [_baseAndOriginalCards],
				AdditionalScriptProviders = [originalScripts],
				AddonFactories = [game => new PublicDuelStepAddon(game, HandleServerPublicDuelEvent)],
				ClientVersion = ProtocolClientVersion,
				Game = new GameOptions
				{
					Mode = isTag ? 2 : (isMatch ? 1 : 0),
					Region = 3, // OCG + TCG + Custom/DIY
					MasterRule = 5,
					StartLp = startLp,
					StartHand = startHand,
					DrawCount = 1,
					NoShuffleDeck = request.NoShuffleDeck,
					GameTimer = isSolitaire ? 0 : Math.Clamp(request.TurnTimerSeconds >= 0 ? request.TurnTimerSeconds : _turnTimerSeconds, 0, 3600),
					NoCheckDeck = true, // 允许自由体验所有外部/DIY/预组卡组而不因禁限表拒入
				},
			};

			string resolvedEngine = NormalizeOcgEngine(string.IsNullOrWhiteSpace(request.OcgEngine) ? OcgEngine : request.OcgEngine);
			_ocgEngine = resolvedEngine;

			IOcgRuntime? ocgRuntime = null;
			YGOProSharpServerHost? host = null;
			WindBotService? windBotService = null;
			AgentDuelSession? humanSession = null;
			AgentDuelSession? solitaireDummySession = null;
			InMemoryNetworkTransport? observedClientTransport = null;
			Action<byte[]>? rpsSniffer = null;
			bool ownershipTransferred = false;
			try
			{
				if (resolvedEngine == "ego_ocg")
				{
					ocgRuntime = new EgoOcgCompatRuntime();
				}
				else
				{
					ocgRuntime = new NativeOcgRuntime();
				}
				host = YGOProSharpServer.CreateHost(serverOptions, ocgRuntime);
				host.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);

				windBotService = new WindBotService(new WindBotRuntimeOptions
				{
					CardRepository = _namedCards,
					Locale = _mount.Locale,
					ChatIntervalMilliseconds = 600,
					DuelStartChatDelayMilliseconds = 400,
				});

				// 同步本次对局玩家身份与性别（玩家始终是玩家，支持四性别自由切换）
				string resolvedPlayerName = string.IsNullOrWhiteSpace(request.PlayerName)
					? EraGenderRules.DefaultPlayerName
					: request.PlayerName.Trim();
				_playerProfile = new EraPlayerProfile(resolvedPlayerName, request.PlayerGender);
				_cutinEngine.SetPlayerProfile(resolvedPlayerName, request.PlayerGender);

				// Seat 0: 人类玩家（或 AI 观战模式下的首名 AI）
				var rpsState = new RpsStateBox();
				var chainTimingState = new ChainTimingStateBox();
				var packetTracker = new DuelClientPacketTracker();
				rpsSniffer = packet => HandleClientTransportPacket(packet, rpsState, chainTimingState, packetTracker);
				if (request.AiVsAiSpectate)
				{
					string p1YdkPath = _mount.MaterializeTempYdk(playerYdk, "SpectateP1Deck");
					InMemoryNetworkTransport bot1Transport = host.CreateLocalTransport();
					windBotService.StartBot(new WindBotInfo
					{
						Name = string.IsNullOrWhiteSpace(request.PlayerName) ? "决斗者 (AI托管)" : request.PlayerName.Trim(),
						Deck = GuessExecutorHint(request.PlayerDeckId, playerYdk.Name),
						DeckFile = p1YdkPath,
						Dialog = "default",
						Locale = _mount.Locale,
						Version = (int)ProtocolClientVersion,
						Chat = true,
					}, bot1Transport);

					// 等待 Seat 0 入座后再依次接入后续席位
					await Task.Delay(90, runCt).ConfigureAwait(false);
				}
				else
				{
					InMemoryNetworkTransport playerTransport = host.CreateLocalTransport();
					observedClientTransport = playerTransport;
					playerTransport.DataReceived += rpsSniffer;
					humanSession = new AgentDuelSession(
						sessionId: Guid.NewGuid().ToString("N"),
						ownerTokenId: Guid.Empty,
						playerName: resolvedPlayerName,
						roomName: "local",
						joinSpec: "",
						transport: playerTransport,
						cardRepositoryProvider: () => _namedCards,
						clientVersion: ProtocolClientVersion,
						joinAsObserver: false);

					ApplyChainModeToSession(humanSession, request.ChainMode);
					bool joined = await humanSession.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), runCt).ConfigureAwait(false);
					if (!joined)
						throw new InvalidOperationException("本地内存决斗客户端未能加入房间。");

					humanSession.SubmitDeck(playerYdk);
				}

				// Helper: wait until a specific lobby seat is populated so 2v2 seat order (0=Player, 1=Partner, 2=Opp1, 3=Opp2) is 100% deterministic
				async Task WaitSeatOccupiedAsync(int seatIdx)
				{
					if (humanSession is null)
					{
						await Task.Delay(90, runCt).ConfigureAwait(false);
						return;
					}
					DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
					while (DateTime.UtcNow < deadline && !runCt.IsCancellationRequested)
					{
						AgentObservation lo = humanSession.GetObservation(AgentObservationDetail.Minimal);
						if (lo.LobbySlots.Count > seatIdx && !string.IsNullOrWhiteSpace(lo.LobbySlots[seatIdx].PlayerName))
							return;
						await Task.Delay(20, runCt).ConfigureAwait(false);
					}
				}

				if (isTag)
				{
					// Seat 1 (Team 0): 搭档 WindBot
					InMemoryNetworkTransport partnerTransport = host.CreateLocalTransport();
					string partnerExecHint = partnerOption?.WindBotExecutorHint ?? GuessExecutorHint(partnerDeckReqId, partnerYdk.Name);
					windBotService.StartBot(new WindBotInfo
					{
						Name = resolvedPartnerName,
						Deck = partnerExecHint,
						DeckFile = partnerYdkPath,
						Dialog = "default",
						Locale = _mount.Locale,
						Version = (int)ProtocolClientVersion,
						Chat = true,
					}, partnerTransport);
					await WaitSeatOccupiedAsync(1).ConfigureAwait(false);
				}

				// Seat 1 (1v1) or Seat 2 (2v2 Team 1): 单人试手模式使用被动零干扰木桩 AgentDuelSession，常规模式使用 WindBot
				if (isSolitaire)
				{
					InMemoryNetworkTransport dummyTransport = host.CreateLocalTransport();
					solitaireDummySession = new AgentDuelSession(
						sessionId: Guid.NewGuid().ToString("N"),
						ownerTokenId: Guid.Empty,
						playerName: resolvedOpponentName,
						roomName: "local",
						joinSpec: "",
						transport: dummyTransport,
						cardRepositoryProvider: () => _namedCards,
						clientVersion: ProtocolClientVersion,
						joinAsObserver: false);
					bool dummyJoined = await solitaireDummySession.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), runCt).ConfigureAwait(false);
					if (!dummyJoined)
						throw new InvalidOperationException("单人试手木桩客户端未能加入内存房间。");
					solitaireDummySession.SubmitDeck(botYdk);
					await solitaireDummySession.SetReadyAsync(ready: true, startIfHost: false, AgentObservationDetail.Minimal, runCt).ConfigureAwait(false);
				}
				else
				{
					InMemoryNetworkTransport opponentTransport = host.CreateLocalTransport();
					string opponentExecHint = botOption?.WindBotExecutorHint ?? GuessExecutorHint(request.BotDeckId, botYdk.Name);
					windBotService.StartBot(new WindBotInfo
					{
						Name = resolvedOpponentName,
						Deck = opponentExecHint,
						DeckFile = botYdkPath,
						Dialog = "default",
						Locale = _mount.Locale,
						Version = (int)ProtocolClientVersion,
						Chat = true,
					}, opponentTransport);
				}

				if (isTag)
				{
					await WaitSeatOccupiedAsync(2).ConfigureAwait(false);

					// Seat 3 (2v2 Team 1): WindBot 对手 2
					InMemoryNetworkTransport opp2Transport = host.CreateLocalTransport();
					string opp2ExecHint = opp2Option?.WindBotExecutorHint ?? GuessExecutorHint(opp2DeckReqId, opp2Ydk.Name);
					windBotService.StartBot(new WindBotInfo
					{
						Name = resolvedOpponent2Name,
						Deck = opp2ExecHint,
						DeckFile = opp2YdkPath,
						Dialog = "default",
						Locale = _mount.Locale,
						Version = (int)ProtocolClientVersion,
						Chat = true,
					}, opp2Transport);
				}

				if (request.AiVsAiSpectate)
				{
					await Task.Delay(isTag ? 180 : 80, runCt).ConfigureAwait(false);
					InMemoryNetworkTransport obsTransport = host.CreateLocalTransport();
					observedClientTransport = obsTransport;
					obsTransport.DataReceived += rpsSniffer;
					humanSession = new AgentDuelSession(
						sessionId: Guid.NewGuid().ToString("N"),
						ownerTokenId: Guid.Empty,
						playerName: "Spectator",
						roomName: "local",
						joinSpec: "",
						transport: obsTransport,
						cardRepositoryProvider: () => _namedCards,
						clientVersion: ProtocolClientVersion,
						joinAsObserver: true);
					await humanSession.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), runCt).ConfigureAwait(false);
				}
				else if (humanSession is not null)
				{
					// 等待所有 Bot 席位完成卡组上传与准备，再由房主（玩家）准备并自动开局
					int requiredSlots = isTag ? 4 : 2;
					DateTime waitBotDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(isTag ? 6 : 3);
					while (DateTime.UtcNow < waitBotDeadline && !runCt.IsCancellationRequested)
					{
						AgentObservation lobbyObs = humanSession.GetObservation(AgentObservationDetail.Minimal);
						if (lobbyObs.LobbySlots.Count >= requiredSlots)
						{
							bool allBotsReady = true;
							for (int slot = 1; slot < requiredSlots; slot++)
							{
								if (!lobbyObs.LobbySlots[slot].IsReady)
								{
									allBotsReady = false;
									break;
								}
							}
							if (allBotsReady)
								break;
						}
						await Task.Delay(25, runCt).ConfigureAwait(false);
					}

					await humanSession.SetReadyAsync(ready: true, startIfHost: true, AgentObservationDetail.Standard, runCt).ConfigureAwait(false);
				}

				_interactiveVnEnabled = request.EnableInteractiveVn;
				_talkCount = 0;
				_duelBridge.ResetDuelContext();
				var instance = new ActiveDuelInstance(
					ocgRuntime,
					host,
					windBotService,
					humanSession!,
					solitaireDummySession,
					isSolitaire,
					request.SolitaireGoFirst,
					isMatch,
					playerYdk,
					request.ChainMode,
					request.AiVsAiSpectate ? [] : playerYdk.Main.ToArray(),
					request.AiVsAiSpectate ? [] : playerYdk.Extra.ToArray(),
					observedClientTransport,
					rpsSniffer,
					rpsState,
					chainTimingState,
					packetTracker,
					isTag,
					startLp,
					resolvedPartnerName,
					resolvedOpponentName,
					resolvedOpponent2Name);
				ownershipTransferred = true;
				if (_disposed || runCt.IsCancellationRequested)
				{
					await instance.DisposeAsync().ConfigureAwait(false);
					return;
				}
				_activeDuel = instance;
				if (solitaireDummySession is not null)
					instance.DummyPumpTask = Task.Run(() => RunSolitaireDummyLoopAsync(solitaireDummySession, instance.Cts.Token), CancellationToken.None);
				instance.PumpTask = Task.Run(() => RunDuelMonitorLoopAsync(instance, instance.Cts.Token), CancellationToken.None);

				DeckCustomAppearanceOverride deckCosm = _cosmetics.GetDeckOverride(request.PlayerDeckId);
				EnqueueSystem("duel_session_created", new Dictionary<string, object?>
				{
					["session_id"] = humanSession!.SessionId,
					["player_deck"] = playerYdk.Name,
					["bot_deck"] = botYdk.Name,
					["partner_deck"] = isTag ? partnerYdk.Name : "",
					["opp2_deck"] = isTag ? opp2Ydk.Name : "",
					["is_tag"] = isTag,
					["is_match"] = isMatch,
					["start_lp"] = startLp,
					["start_hand"] = startHand,
					["solitaire_hand_test"] = isSolitaire,
					["no_shuffle_deck"] = request.NoShuffleDeck,
					["partner_name"] = resolvedPartnerName,
					["opponent_name"] = resolvedOpponentName,
					["opponent2_name"] = resolvedOpponent2Name,
					["spectate"] = request.AiVsAiSpectate,
					["mounted_root"] = _mount.MountedRoot ?? "",
					["ocg_engine"] = resolvedEngine,
					["ocg_engine_label"] = FormatOcgEngineLabel(resolvedEngine),
					["deck_card_back_path"] = deckCosm.CardBackPath,
					["deck_mat_path"] = deckCosm.MatPath,
					["deck_accent_hex"] = deckCosm.AccentHex,
				});
			}
			finally
			{
				if (!ownershipTransferred)
				{
					if (observedClientTransport is not null && rpsSniffer is not null)
						observedClientTransport.DataReceived -= rpsSniffer;
					try { solitaireDummySession?.Dispose(); } catch { }
					try { humanSession?.Dispose(); } catch { }
					if (windBotService is not null)
					{
						try { await windBotService.DisposeAsync().ConfigureAwait(false); } catch { }
					}
					if (host is not null)
					{
						try { await host.DisposeAsync().ConfigureAwait(false); } catch { }
					}
					try { ocgRuntime?.Dispose(); } catch { }
				}
			}
		}
		catch (OperationCanceledException) when (_disposed || _lifetimeCts.IsCancellationRequested)
		{
			// 服务切换外部卡库时主动取消在途开局，静默退出绝不报错误弹窗
		}
		finally
		{
			if (gateAcquired)
			{
				try { _sessionGate.Release(); } catch (ObjectDisposedException) { }
			}
		}
	}

	public async Task<bool> SubmitPromptResponseAsync(
		long promptId,
		int? actionIndex,
		IReadOnlyList<int>? multiIndices = null,
		CancellationToken ct = default)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return false;

		AgentActionResult res = await duel.Session.SubmitActionAsync(
			actionIndex: actionIndex,
			indices: multiIndices,
			expectedPromptId: promptId > 0 ? promptId : null,
			detail: AgentObservationDetail.Standard,
			waitSettleMs: 60,
			cancellationToken: ct).ConfigureAwait(false);

		if (!res.Success)
		{
			EnqueueSystem("duel_action_rejected", new Dictionary<string, object?>
			{
				["prompt_id"] = promptId,
				["message"] = res.Message,
				["stop_reason"] = res.StopReason ?? "",
			});
			// 重新推送最新有效询问，避免前端悬空
			AgentPendingPrompt? latest = duel.Session.GetPendingPrompt();
			if (latest is not null)
				EmitPromptEvent(duel, latest, forceReemit: true);
			return false;
		}

		duel.WakeMonitor();
		return true;
	}

	/// <summary>
	/// 一键智能代打一步（供新手提示或快速自动应答当前询问）。
	/// </summary>
	public async Task<bool> AutoStepCurrentPromptAsync(CancellationToken ct = default)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return false;

		AgentPendingPrompt? prompt = duel.Session.GetPendingPrompt();
		if (prompt is null || prompt.Choices.Count == 0)
			return false;

		if (prompt.SupportsMultiSelect)
		{
			List<AgentLegalActionChoice> realCards = prompt.Choices
				.Where(static c => c.Kind is not ("cancel" or "finish" or "pass_chain"))
				.ToList();
			int takeCount = Math.Clamp(prompt.MinSelect > 0 ? prompt.MinSelect : 1, 1, realCards.Count);
			List<int> picks = realCards.Take(takeCount).Select(static c => c.ActionIndex).ToList();
			return await SubmitPromptResponseAsync(prompt.PromptId, null, picks, ct).ConfigureAwait(false);
		}

		// 单选启发式：优先召唤/特殊召唤/发动/攻击，其次进战阶/进结束阶段
		AgentLegalActionChoice chosen = prompt.Choices
			.OrderBy(static c => c.Kind switch
			{
				"spsummon" => 0,
				"summon" => 1,
				"activate" or "chain_activate" or "yes" => 2,
				"attack" => 3,
				"set_monster" => 4,
				"set_spell" => 5,
				"to_battle_phase" => 6,
				"to_m2" => 7,
				"to_end_phase" => 8,
				"pass_chain" or "no" or "cancel" => 9,
				_ => 5,
			})
			.First();

		return await SubmitPromptResponseAsync(prompt.PromptId, chosen.ActionIndex, null, ct).ConfigureAwait(false);
	}

	public void SetChainMode(string mode)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return;

		string norm = (mode ?? "auto").Trim().ToLowerInvariant() switch
		{
			"off" => "off",
			"on" => "on",
			_ => "auto",
		};
		duel.ChainMode = norm;
		ApplyChainModeToSession(duel.Session, norm);
		duel.WakeMonitor();
		EnqueueSystem("chain_mode_changed", new Dictionary<string, object?> { ["mode"] = norm });
	}

	public void AckPresentationSeq(int seqId)
	{
		if (seqId <= 0) return;
		int prev;
		do
		{
			prev = Volatile.Read(ref _lastAckPresentationSeq);
			if (seqId <= prev) return;
		} while (Interlocked.CompareExchange(ref _lastAckPresentationSeq, seqId, prev) != prev);
	}

	public int LastAckPresentationSeq => Volatile.Read(ref _lastAckPresentationSeq);

	/// <summary>
	/// 供 <c>MSG_ANNOUNCE_CARD</c> 全卡库搜索框实时检索符合本次 OCG opcode 过滤条件的合法卡。
	/// 选中后前端可直接把 <c>card_code (&gt; 1000)</c> 提交至 <c>SubmitPromptResponseAsync</c>，精准对接上游 <c>AgentDuelSession</c>。
	/// </summary>
	public List<object?> SearchAnnounceableCards(string? query, int limit = 48)
	{
		IReadOnlyList<int> opcodes = _activeDuel?.PacketTracker.GetLatestAnnounceCard()?.Opcodes ?? [];
		string q = (query ?? "").Trim();
		bool hasQuery = !string.IsNullOrEmpty(q);
		int queryId = 0;
		bool isExactId = hasQuery && int.TryParse(q, out queryId) && queryId > 0;
		int cap = Math.Clamp(limit, 1, 100);

		var results = new List<object?>(Math.Min(cap, 48));
		foreach (NamedCard card in _namedCards.GetAllCards())
		{
			if (card.HasType(YGOProSharp.Abstractions.Ocg.Enums.CardType.Token) || NamedCard.IsAltartAlias(card.Id, card.Alias))
				continue;
			if (!DuelClientPacketTracker.MatchesAnnounceOpcodes(card, opcodes))
				continue;
			if (hasQuery)
			{
				bool match = (isExactId && card.Id == queryId)
					|| card.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
					|| card.Id.ToString().Contains(q, StringComparison.Ordinal);
				if (!match)
					continue;
			}

			string? artPath = _mount.ResolveCardArtPath(card.Id, card.Alias);
			results.Add(new Dictionary<string, object?>
			{
				["action_index"] = card.Id, // > 1000: AgentDuelSession.ParseAnnounceCardLocked 直接按卡密提交！
				["kind"] = "announce_card",
				["label"] = card.Name,
				["card_code"] = card.Id,
				["card_name"] = card.Name,
				["zone"] = "",
				["attack"] = (card.Type & 0x1) != 0 ? card.Attack : -1,
				["defense"] = (card.Type & 0x1) != 0 ? card.Defense : -1,
				["level"] = card.Level & 0xFF,
				["type"] = card.Type,
				["attribute"] = card.Attribute,
				["art_path"] = artPath ?? "",
				["effect_text"] = card.Description,
				["short_effect"] = $"#{card.Id}",
			});

			if (results.Count >= cap)
				break;
		}
		return results;
	}

	public void Surrender()
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return;

		_cutinEngine.SkipVn();
		duel.Session.Surrender();
		duel.WakeMonitor();
	}

	/// <summary>
	/// Match 局间换副卡组阶段：基于当前活跃对局卡组构建权威 <see cref="SideDeckChangeSession"/>。
	/// </summary>
	public SideDeckChangeSession? CreateActiveSideDeckSession(int timeoutSeconds = 120)
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return null;
		return new SideDeckChangeSession(duel.CurrentPlayerDeck, _namedCards, duel.MatchDuelNumber, timeoutSeconds);
	}

	/// <summary>
	/// 获取上一局对手暴露过的所有卡片情报（供换备右侧 <c>sideReference</c> 情报窗参考）。
	/// </summary>
	public IReadOnlyList<(int Code, string SourceNote)> GetOpponentExposedForSide()
	{
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return [];
		return duel.PacketTracker.GetOpponentExposedSnapshot()
			.Select(static e => (e.Code, e.SourceNote))
			.ToArray();
	}

	/// <summary>
	/// 提交 Match 局间换备后的卡组并进入下一局（内置与服务端 <c>Deck.Check</c> 等价的前置校验）。
	/// </summary>
	public (bool Success, string Message) SubmitSideDeckChange(YdkDeckData updatedDeck)
	{
		ArgumentNullException.ThrowIfNull(updatedDeck);
		ActiveDuelInstance? duel = _activeDuel;
		if (duel is null)
			return (false, "当前没有正在进行的 Match 对局。");

		var verifier = new SideDeckChangeSession(duel.CurrentPlayerDeck, _namedCards, duel.MatchDuelNumber);
		verifier.Main.Clear(); verifier.Main.AddRange(updatedDeck.Main);
		verifier.Extra.Clear(); verifier.Extra.AddRange(updatedDeck.Extra);
		verifier.Side.Clear(); verifier.Side.AddRange(updatedDeck.Side);
		SideChangeValidation check = verifier.Validate();
		if (!check.IsValid)
			return (false, check.Message);

		(bool ok, string msg) = duel.Session.SubmitDeck(updatedDeck);
		if (!ok)
			return (false, msg);

		duel.CurrentPlayerDeck = updatedDeck;
		duel.PlayerMainDeckCodes = updatedDeck.Main.ToArray();
		duel.PlayerExtraDeckCodes = updatedDeck.Extra.ToArray();
		duel.SideDeckingEmitted = false;
		duel.WakeMonitor();
		EnqueueSystem("side_decking_submitted", new Dictionary<string, object?>
		{
			["duel_number"] = duel.MatchDuelNumber,
			["main_count"] = updatedDeck.Main.Count,
			["extra_count"] = updatedDeck.Extra.Count,
			["side_count"] = updatedDeck.Side.Count,
		});
		return (true, $"已提交第 {duel.MatchDuelNumber} 局换备卡组，正在进入下一局！");
	}

	/// <summary>
	/// 决斗中随时由前端触发一次交互式 Gal 剧情/对话（支持 EraScript <c>@CHOICE</c> 分支选项与好感实时写回）。
	/// </summary>
	public Task<bool> TriggerInteractiveVnAsync(string eventName = "duel_talk", CancellationToken ct = default)
	{
		if (string.Equals(eventName, "duel_talk", StringComparison.Ordinal))
			Interlocked.Increment(ref _talkCount);

		DuelEraContext ctx = CaptureDuelEraContext();
		return _cutinEngine.RunInteractiveVnEventAsync(eventName, ctx, ct);
	}

	/// <summary>
	/// 供「游戏与 Mod 创作工作台」脱离决斗直接进行实机剧情模式试玩，支持自定义模拟 LP / 回合上下文。
	/// </summary>
	public Task<bool> TriggerInteractiveVnWithContextAsync(
		string eventName,
		DuelEraContext contextOverride,
		CancellationToken ct = default)
	{
		return _cutinEngine.RunInteractiveVnEventAsync(eventName, contextOverride, ct);
	}

	/// <summary>
	/// 触发非阻塞 EraScript 侧边事件演出（并返回生成的台词列表，方便 UI 与自动化测试直接校验热重载效果）。
	/// </summary>
	public Task<IReadOnlyList<EraCutinMessage>> TriggerEraCutinAsync(string eventName, CancellationToken ct = default)
	{
		DuelEraContext ctx = CaptureDuelEraContext();
		return _cutinEngine.TriggerEventAsync(eventName, ctx, ct);
	}

	public void AdvanceEraVn() => _cutinEngine.AdvanceVn();
	public void SubmitEraVnChoice(string choiceId) => _cutinEngine.SubmitVnChoice(choiceId);
	public void SkipEraVn() => _cutinEngine.SkipVn();

	private DuelEraContext CaptureDuelEraContext(AgentObservation? obs = null)
	{
		obs ??= _activeDuel?.Session.GetObservation(AgentObservationDetail.Minimal);
		if (obs is null)
			return new DuelEraContext(TalkCount: Volatile.Read(ref _talkCount));

		return new DuelEraContext(
			Turn: Math.Max(1, obs.TurnCount),
			SelfLp: obs.SelfSide.LifePoints,
			OppLp: obs.OpponentSide.LifePoints,
			Phase: string.IsNullOrWhiteSpace(obs.CurrentPhase) ? "Main1" : obs.CurrentPhase,
			HandCount: obs.SelfSide.HandCount,
			TalkCount: Volatile.Read(ref _talkCount));
	}

	public async Task StopDuelAsync()
	{
		await _sessionGate.WaitAsync().ConfigureAwait(false);
		try
		{
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
		}
		finally
		{
			_sessionGate.Release();
		}
	}

	/// <summary>
	/// 供无头测试直接读取当前人类/观战会话快照。
	/// </summary>
	public AgentObservation? GetCurrentObservation() =>
		_activeDuel?.Session.GetObservation(AgentObservationDetail.Standard);

	private async Task StopActiveDuelUnsafeAsync()
	{
		_cutinEngine.SkipVn();
		ActiveDuelInstance? prev = Interlocked.Exchange(ref _activeDuel, null);
		if (prev is null)
			return;

		await prev.DisposeAsync().ConfigureAwait(false);
	}

	public void Dispose()
	{
		if (_disposed)
			return;

		_disposed = true;
		try { _lifetimeCts.Cancel(); } catch { }
		if (_hotReloader is not null)
		{
			_hotReloader.Reloaded -= OnHotReloadCompleted;
			_hotReloader.Dispose();
		}
		_cutinEngine.VnEventEmitted -= EnqueueEraView;
		_vnTheater.Dispose();
		_alterSphere.Dispose();

		bool acquired = false;
		try { acquired = _sessionGate.Wait(TimeSpan.FromSeconds(1.5)); } catch { }
		try
		{
			StopActiveDuelUnsafeAsync().GetAwaiter().GetResult();
		}
		finally
		{
			if (acquired)
			{
				try { _sessionGate.Release(); } catch { }
			}
		}

		_cutinEngine.Dispose();
		_duelBridge.RulesEngine.Dispose();
		_cardShop.RulesEngine.Dispose();
		_dungeon.RulesEngine.Dispose();
		_rpgWorld.WorldScriptEngine?.Dispose();
		_mount.Dispose();
		try { _lifetimeCts.Dispose(); } catch { }
		try { _sessionGate.Dispose(); } catch { }
	}

	public async ValueTask DisposeAsync()
	{
		if (_disposed)
			return;

		_disposed = true;
		try { _lifetimeCts.Cancel(); } catch { }
		if (_hotReloader is not null)
		{
			_hotReloader.Reloaded -= OnHotReloadCompleted;
			_hotReloader.Dispose();
		}
		_cutinEngine.VnEventEmitted -= EnqueueEraView;
		_vnTheater.Dispose();
		_alterSphere.Dispose();

		bool acquired = false;
		try { acquired = await _sessionGate.WaitAsync(TimeSpan.FromSeconds(1.5)).ConfigureAwait(false); } catch { }
		try
		{
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
		}
		finally
		{
			if (acquired)
			{
				try { _sessionGate.Release(); } catch { }
			}
		}

		_cutinEngine.Dispose();
		_duelBridge.RulesEngine.Dispose();
		_cardShop.RulesEngine.Dispose();
		_dungeon.RulesEngine.Dispose();
		_rpgWorld.WorldScriptEngine?.Dispose();
		_mount.Dispose();
		try { _lifetimeCts.Dispose(); } catch { }
		try { _sessionGate.Dispose(); } catch { }
	}

	private sealed class RpsStateBox
	{
		public int Round;
		public int LastSelfHand;
		public int LastOppHand;
		public volatile string LastOutcome = "";
		public volatile string LastReason = "";
		public volatile string LastSelfLabel = "";
		public volatile string LastOppLabel = "";
	}

	private sealed class ChainTimingStateBox
	{
		public int LastCount;
		public int LastSpeCount;
		public int LastWinReason = -1;
		public int RetryCount;
	}

	private static async Task RunSolitaireDummyLoopAsync(AgentDuelSession dummy, CancellationToken ct)
	{
		long lastHandledPromptId = -1;
		try
		{
			while (!ct.IsCancellationRequested)
			{
				AgentPendingPrompt? prompt = dummy.GetPendingPrompt();
				if (prompt is not null && prompt.PromptId != lastHandledPromptId && prompt.Choices.Count > 0)
				{
					lastHandledPromptId = prompt.PromptId;
					string ptype = (prompt.PromptType ?? "").Trim().ToLowerInvariant();

					if (ptype is "rock_paper_scissors" or "duel_rps")
					{
						// 始终出布 (2)，保证玩家出剪刀 (0) 首轮必胜不平局
						int pick = prompt.Choices.Count > 2 ? 2 : 0;
						await dummy.SubmitActionAsync(actionIndex: pick, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else if (ptype == "select_turn_order")
					{
						// 若意外获得先后攻权，让玩家先攻 (1 = 后攻)
						int pick = prompt.Choices.Count > 1 ? 1 : 0;
						await dummy.SubmitActionAsync(actionIndex: pick, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else if (prompt.SupportsMultiSelect)
					{
						if (prompt.CanCancel)
						{
							AgentLegalActionChoice? cancel = prompt.Choices.FirstOrDefault(static c => c.Kind is "cancel" or "finish" or "pass_chain");
							if (cancel is not null)
							{
								await dummy.SubmitActionAsync(actionIndex: cancel.ActionIndex, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
								continue;
							}
						}
						List<AgentLegalActionChoice> realCards = prompt.Choices
							.Where(static c => c.Kind is not ("cancel" or "finish" or "pass_chain"))
							.ToList();
						int takeCount = Math.Clamp(prompt.MinSelect > 0 ? prompt.MinSelect : 1, 1, Math.Max(1, realCards.Count));
						List<int> picks = realCards.Take(takeCount).Select(static c => c.ActionIndex).ToList();
						await dummy.SubmitActionAsync(actionIndex: null, indices: picks, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
					else
					{
						// 零干扰木桩策略：跳过所有连锁、直接结束回合、拒绝所有可选发动
						AgentLegalActionChoice chosen = prompt.Choices
							.OrderBy(static c => c.Kind switch
							{
								"pass_chain" => 0,
								"to_end_phase" => 1,
								"no" => 2,
								"cancel" => 3,
								"finish" => 4,
								"to_m2" => 5,
								_ => 10,
							})
							.First();
						await dummy.SubmitActionAsync(actionIndex: chosen.ActionIndex, indices: null, expectedPromptId: prompt.PromptId, detail: AgentObservationDetail.Minimal, waitSettleMs: 15, cancellationToken: ct).ConfigureAwait(false);
					}
				}
				await Task.Delay(25, ct).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		catch
		{
		}
	}

	private sealed class ActiveDuelInstance(
		IOcgRuntime ocgRuntime,
		YGOProSharpServerHost host,
		WindBotService windBotService,
		AgentDuelSession session,
		AgentDuelSession? dummySession,
		bool isSolitaire,
		bool solitaireGoFirst,
		bool isMatch,
		YdkDeckData initialPlayerDeck,
		string chainMode,
		int[] playerMainDeckCodes,
		int[] playerExtraDeckCodes,
		InMemoryNetworkTransport? observedClientTransport,
		Action<byte[]>? rpsSniffer,
		RpsStateBox rpsState,
		ChainTimingStateBox chainTimingState,
		DuelClientPacketTracker packetTracker,
		bool isTag,
		int startLp,
		string partnerName,
		string opponentName,
		string opponent2Name) : IAsyncDisposable
	{
		private readonly SemaphoreSlim _wakeSignal = new(0, 1);

		public IOcgRuntime OcgRuntime { get; } = ocgRuntime;
		public YGOProSharpServerHost Host { get; } = host;
		public WindBotService WindBotService { get; } = windBotService;
		public AgentDuelSession Session { get; } = session;
		public AgentDuelSession? DummySession { get; } = dummySession;
		public bool IsSolitaire { get; } = isSolitaire;
		public bool SolitaireGoFirst { get; } = solitaireGoFirst;
		public bool IsMatch { get; } = isMatch;
		public YdkDeckData CurrentPlayerDeck { get; set; } = initialPlayerDeck;
		public int MatchDuelNumber { get; set; } = 1;
		public bool SideDeckingEmitted { get; set; }
		public IReadOnlyList<int> PlayerMainDeckCodes { get; set; } = playerMainDeckCodes;
		public IReadOnlyList<int> PlayerExtraDeckCodes { get; set; } = playerExtraDeckCodes;
		public RpsStateBox RpsState { get; } = rpsState;
		public ChainTimingStateBox ChainTimingState { get; } = chainTimingState;
		public DuelClientPacketTracker PacketTracker { get; } = packetTracker;
		public bool IsTag { get; } = isTag;
		public int StartLp { get; } = startLp;
		public string PartnerName { get; } = partnerName;
		public string OpponentName { get; } = opponentName;
		public string Opponent2Name { get; } = opponent2Name;
		public CancellationTokenSource Cts { get; } = new();
		public Task? PumpTask { get; set; }
		public Task? DummyPumpTask { get; set; }
		public string ChainMode { get; set; } = chainMode;
		public long LastEmittedPromptId { get; set; } = -1;
		public int TotalSummons;
		public int ActiveChainCounter;
		public volatile AgentObservation? LatestObservation;

		public void WakeMonitor()
		{
			if (_wakeSignal.CurrentCount == 0)
			{
				try { _wakeSignal.Release(); } catch (SemaphoreFullException) { } catch (ObjectDisposedException) { }
			}
		}

		public async Task WaitTickOrWakeAsync(int delayMs, CancellationToken ct)
		{
			try
			{
				await _wakeSignal.WaitAsync(delayMs, ct).ConfigureAwait(false);
			}
			catch (ObjectDisposedException)
			{
			}
		}

		public async ValueTask DisposeAsync()
		{
			if (observedClientTransport is not null && rpsSniffer is not null)
				observedClientTransport.DataReceived -= rpsSniffer;
			try { Cts.Cancel(); } catch { }
			if (DummyPumpTask is not null)
			{
				try { await DummyPumpTask.ConfigureAwait(false); } catch { }
			}
			if (PumpTask is not null)
			{
				try { await PumpTask.ConfigureAwait(false); } catch { }
			}

			try { DummySession?.Dispose(); } catch { }
			try { Session.Dispose(); } catch { }
			try { await WindBotService.DisposeAsync().ConfigureAwait(false); } catch { }
			try { await Host.DisposeAsync().ConfigureAwait(false); } catch { }
			try { OcgRuntime.Dispose(); } catch { }
			Cts.Dispose();
			_wakeSignal.Dispose();
		}
	}

	private sealed class PublicDuelStepAddon : AddonBase
	{
		private readonly Action<DuelPublicActionEventArgs> _callback;

		public PublicDuelStepAddon(Game game, Action<DuelPublicActionEventArgs> callback)
			: base(game)
		{
			_callback = callback;
			game.OnPublicDuelEvent += HandlePublicEvent;
		}

		private void HandlePublicEvent(object sender, DuelPublicActionEventArgs e)
		{
			_callback(e);
		}

		public override void Dispose()
		{
			Game.OnPublicDuelEvent -= HandlePublicEvent;
			base.Dispose();
		}
	}

	private sealed class NamedCardToCardRepositoryAdapter(INamedCardRepository inner) : ICardRepository
	{
		private readonly Lazy<Card[]> _all = new(() => inner.GetAllCards().Cast<Card>().ToArray());

		public bool TryGetCard(int id, out Card card)
		{
			if (inner.TryGetCard(id, out NamedCard named))
			{
				card = named;
				return true;
			}
			card = null!;
			return false;
		}

		public IReadOnlyCollection<Card> GetAllCards() => _all.Value;
	}
}
