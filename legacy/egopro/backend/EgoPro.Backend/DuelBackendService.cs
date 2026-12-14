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
	string OpponentName = "",
	string ChainMode = "auto",
	bool AiVsAiSpectate = false,
	bool EnableInteractiveVn = false,
	EraGender PlayerGender = EraGenderRules.DefaultPlayerGender,
	int TurnTimerSeconds = 0,
	bool IsTag = false,
	string? PartnerDeckId = null,
	string PartnerName = "",
	string? Opponent2DeckId = null,
	string Opponent2Name = "",
	string? OcgEngine = null,
	bool SolitaireHandTest = false,
	bool NoShuffleDeck = false,
	int StartHand = 0,
	int StartLp = 0,
	bool SolitaireGoFirst = true,
	YdkDeckData? InlinePlayerDeck = null,
	bool IsMatch = false,
	AlterSphereDuelModifierBundle? AlterSphereModifiers = null,
	string WorldDuelTicket = "");

/// <summary>
/// 纯 C# 决斗后端编排服务（零 Godot 依赖）：
/// 组合 <see cref="ExternalDataMount"/>、<see cref="YGOProSharpServerHost"/>、<see cref="WindBotService"/>、
/// <see cref="AgentDuelSession"/> 与 <see cref="EraDuelCutinEngine"/>，向前端提供线程安全的事件流与操作响应通道。
/// </summary>
public sealed partial class DuelBackendService : IDisposable, IAsyncDisposable
{
	public const uint ProtocolClientVersion = 0x1362;
	public WorldDuelTracker WorldDuels { get; } = new();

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
	private readonly Lock _sessionLifetime = new();
	private Task? _shutdown;
	private readonly SemaphoreSlim _sessionGate = new(1, 1);
	private readonly CancellationTokenSource _lifetimeCts = new();
	private readonly string _externalLoadWarning = "";

	private int _presentationSeq;
	private readonly Lock _presentationGate = new();
	private int _eraViewSeq;
	private int _talkCount;
	private bool _interactiveVnEnabled;
	private EraPlayerProfile _playerProfile = new();
	private int _turnTimerSeconds;
	private bool _isTagMode;
	private bool _isMatchMode;
	private bool _developerMode;
	private string _ocgEngine = "native";
	private string _selectedPlayerDeckId;
	private readonly Dictionary<string, string> _avatarPaths = new(StringComparer.OrdinalIgnoreCase);
	private ActiveDuelInstance? _activeDuel;
	private volatile bool _disposed;

	public DuelBackendService(
		string? explicitExternalRoot = null,
		string? kojoFilePath = null,
		string? locale = null,
		EgoProWorkspaceLocator? workspace = null,
		bool allowAutoDetectExternal = true,
		string? extraExpansionsDir = null,
		IReadOnlyList<ByodExternalSourceEntry>? explicitExternalSources = null)
	{
		OcgNativeResolver.EnsureInitialized();

		_workspace = workspace;
		_localization = new ExternalLocalizationManager(
			!string.IsNullOrWhiteSpace(locale) ? locale : workspace?.Manifest.DefaultLocale ?? "zh-CN");
		string? tempWorkRoot = workspace is not null ? Path.Combine(workspace.SavesRoot, ".runtime_cache") : null;
		_mount = new ExternalDataMount(
			explicitExternalRoot,
			_localization.ActiveLocale,
			allowAutoDetectExternal,
			extraExpansionsDir,
			tempWorkRoot,
			explicitExternalSources);
		if (workspace is not null) _mount.RefreshWorkspaceArt(workspace);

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

		_eraContent = EraGameContentRegistry.LoadFromWorkspace(workspace).WithLocalization(_localization);
		_selectedPlayerDeckId = _eraContent.PlayerDeckId;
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
		_deckWorkspace = new DeckWorkspaceService(localDecksRoot, _mount, _namedCards, _baseAndOriginalCards,
			_banlists, contentSource: () => _eraContent);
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
			localization: _localization,
			projectId: workspace?.Manifest.ProjectId);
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
		_lobbyProgression = new LobbyProgressionService(_cardShop, _eraContent,
			() => _mount.HasExternalData || _cutinEngine.HasExternalScriptLoaded);
		_rpgWorld.OnMissionProgressRecorded = (missionId, delta) => _lobbyProgression.RecordMissionProgress(missionId, delta);
		_rpgWorld.MonthlyDebtBillPending = () => _alterSphere.GetSnapshot().DebtLedger?.MonthlyBillDuePending == true;
		_rpgWorld.OnMonthlyDebtBillResolved = reliefKey =>
		{
			// 未识别的 Mod 操作不能误触发默认延期。
			var kind = AlterSphereFormatters.ParseDebtRelief(reliefKey, (AlterSphereDebtReliefKind)(-1));
			var bill = _alterSphere.ResolveMonthlyCollection(kind);
			return bill.Success ? bill.Message : "";
		};
		_storyDeckWorkspace = CreateStoryDeckWorkspace(Path.Combine(savesDir, "characters", WorldSaveSlotService.DefaultCharacterId, "decks"));
		_worldSaves = new WorldSaveSlotService(
			savesDir,
			_rpgWorld,
			_cardShop,
			_dungeon,
			getPlayerProfile: () => _playerProfile,
			setPlayerProfile: (name, gender) => SetPlayerProfile(name, gender),
			getSelectedDeckId: () => _selectedPlayerDeckId,
			setSelectedDeckId: deckId => _selectedPlayerDeckId = string.IsNullOrWhiteSpace(deckId) ? _eraContent.PlayerDeckId : deckId.Trim(),
			resolveDeckCardCodes: ResolveDeckCardCodesForInventory,
			setPlayerProfileWithPortrait: (name, gender, portraitId) => SetPlayerProfile(name, gender, portraitId),
			onActiveCharacterChanged: (charId, _) => RebindStoryDeckWorkspaceForCharacter(charId),
			materializeStarterStoryDeck: MaterializeStarterStoryDeckForCharacter,
			alterSphere: _alterSphere,
			progression: _lobbyProgression,
			beforeWorldReplace: () => _vnTheater.Stop(keepCheckpoint: true),
			getContent: () => _eraContent);
		RebindStoryDeckWorkspaceForCharacter(_worldSaves.ActiveCharacterId);
		long previousPaid = 0;
		_alterSphere.SnapshotChanged += snap =>
		{
			long paid = snap.DebtLedger?.TotalPaidDp ?? 0;
			if (Interlocked.Exchange(ref previousPaid, paid) == 0 && paid > 0)
				_rpgWorld.RecordFirstDebtPayment();
		};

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

	public string ResolveWritableWorldErcPath()
	{
		string dataDir = _workspace is not null ? _workspace.DataRoot : Path.Combine(Directory.GetCurrentDirectory(), "data");
		return World.OpenWorldCatalog.ResolveSavePath(dataDir);
	}
	public RoguelikeDungeonService Dungeon => _dungeon;
	public AlterSphereService AlterSphere => _alterSphere;
	public WorldSaveSlotService WorldSaves => _worldSaves;
	public LobbyProgressionService LobbyProgression => _lobbyProgression;
	public EraDuelBridgeService DuelBridge => _duelBridge;
	public bool IsStoryModeOwnedCardPoolActive => _rpgWorld.CurrentGameMode == EraWorldGameMode.Story;

}
