using System.Collections.Concurrent;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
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
	EraGender PlayerGender = EraGenderRules.DefaultPlayerGender);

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
	private readonly ExternalLocalizationManager _localization;
	private readonly EraDuelCutinEngine _cutinEngine;
	private readonly EgoProWorkspaceLocator? _workspace;
	private readonly ExternalProjectHotReloader? _hotReloader;
	private readonly ConcurrentQueue<BackendOutboundEvent> _outbound = new();
	private readonly SemaphoreSlim _sessionGate = new(1, 1);

	private int _presentationSeq;
	private int _eraViewSeq;
	private int _talkCount;
	private bool _interactiveVnEnabled;
	private EraPlayerProfile _playerProfile = new();
	private ActiveDuelInstance? _activeDuel;
	private bool _disposed;

	public DuelBackendService(
		string? explicitExternalRoot = null,
		string? kojoFilePath = null,
		string locale = "zh-CN",
		EgoProWorkspaceLocator? workspace = null,
		bool allowAutoDetectExternal = true,
		string? extraExpansionsDir = null)
	{
		OcgNativeResolver.EnsureInitialized();

		_workspace = workspace;
		_localization = new ExternalLocalizationManager(
			!string.IsNullOrWhiteSpace(workspace?.Manifest.DefaultLocale) ? workspace!.Manifest.DefaultLocale : locale);
		_mount = new ExternalDataMount(explicitExternalRoot, _localization.ActiveLocale, allowAutoDetectExternal, extraExpansionsDir);

		var dbManager = new SqliteCardDatabaseManager();
		INamedCardRepository diskNamed = _mount.DatabasePaths.Count > 0
			? dbManager.LoadNamedCards(_mount.DatabasePaths)
			: EmptyNamedCardRepository.Instance;
		ICardRepository diskCards = _mount.DatabasePaths.Count > 0
			? dbManager.LoadCards(_mount.DatabasePaths)
			: EmptyCardRepository.Instance;

		_namedCards = new CompositeNamedCardRepository(
			OriginalStarlightPack.CreateNamedCardRepository(),
			diskNamed);
		_baseAndOriginalCards = new CompositeCardRepository(
			OriginalStarlightPack.CreateCardRepository(),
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

		_cutinEngine = new EraDuelCutinEngine(kojoFilePath, _monsterGenders, _playerProfile, initialScripts, _localization);
		_cutinEngine.VnEventEmitted += EnqueueEraView;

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
	public EraMonsterGenderRegistry MonsterGenders => _monsterGenders;
	public ExternalLocalizationManager Localization => _localization;
	public EraPlayerProfile PlayerProfile => _playerProfile;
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

		_monsterGenders.ReloadFromDataFiles(dataFiles);
		LocalizationSnapshot locSnap = _localization.ReloadFromFiles(locFiles, ws.GameRoot);

		bool shouldLoadScripts = ws.IsExternalProjectSource ||
								 !string.IsNullOrWhiteSpace(ws.Manifest.EntryKojo) ||
								 Directory.Exists(ws.ScriptsRoot);
		(bool ok, int loadedScripts, string err) = shouldLoadScripts
			? _cutinEngine.ReloadExternalScripts(scriptFiles)
			: (true, 0, "");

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

	public void SetPlayerProfile(string? name, EraGender gender)
	{
		string cleanName = string.IsNullOrWhiteSpace(name) ? EraGenderRules.DefaultPlayerName : name.Trim();
		_playerProfile = new EraPlayerProfile(cleanName, gender);
		_cutinEngine.SetPlayerProfile(cleanName, gender);
		EnqueueSystem("player_profile_changed", new Dictionary<string, object?>
		{
			["player_name"] = cleanName,
			["player_gender"] = gender.ToKey(),
			["player_gender_label"] = gender.ToDisplayName(),
		});
	}

	public bool TryDequeueEvent(out BackendOutboundEvent? ev) => _outbound.TryDequeue(out ev);

	public IReadOnlyDictionary<string, object?> GetCatalogSnapshot()
	{
		return new Dictionary<string, object?>
		{
			["has_external_data"] = _mount.HasExternalData,
			["mounted_root"] = _mount.MountedRoot ?? "",
			["external_client_kind"] = _mount.DetectedClientKind,
			["external_db_count"] = _mount.DatabasePaths.Count,
			["external_archive_count"] = _mount.ScriptArchives.Count,
			["external_art_dir_count"] = _mount.ArtDirectories.Count,
			["external_archive_art_count"] = _mount.ArchiveArtEntryCount,
			["external_sound_dir_count"] = _mount.SoundDirectories.Count,
			["card_back_path"] = _mount.CardBackPath ?? "",
			["total_card_count"] = _namedCards.GetAllCards().Count,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
			["player_name"] = _playerProfile.Name,
			["player_gender"] = _playerProfile.Gender.ToKey(),
			["player_gender_label"] = _playerProfile.Gender.ToDisplayName(),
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
			["player_decks"] = _mount.PlayerDecks.Select(static d => (object?)new Dictionary<string, object?>
			{
				["id"] = d.Id,
				["name"] = d.DisplayName,
				["source"] = d.SourceKind,
			}).ToList(),
			["bot_decks"] = _mount.BotDecks.Select(static d => (object?)new Dictionary<string, object?>
			{
				["id"] = d.Id,
				["name"] = d.DisplayName,
				["source"] = d.SourceKind,
			}).ToList(),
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

	public async Task StartDuelAsync(StartDuelRequest request, CancellationToken ct = default)
	{
		await _sessionGate.WaitAsync(ct).ConfigureAwait(false);
		try
		{
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);

			YdkDeckData playerYdk = _mount.LoadDeckData(request.PlayerDeckId, forBot: false);
			DeckOptionInfo? botOption = _mount.BotDecks.FirstOrDefault(d =>
				string.Equals(d.Id, request.BotDeckId, StringComparison.OrdinalIgnoreCase)) ?? _mount.BotDecks.FirstOrDefault();
			YdkDeckData botYdk = _mount.LoadDeckData(botOption?.Id ?? request.BotDeckId, forBot: true);
			string botYdkPath = botOption?.FilePath is { Length: > 0 } existingPath && File.Exists(existingPath)
				? existingPath
				: _mount.MaterializeTempYdk(botYdk, "ActiveBotDeck");

			InMemoryScriptProvider originalScripts = OriginalStarlightPack.CreateScriptProvider();
			string primaryDbFile = _mount.DatabasePaths.FirstOrDefault() ?? "cards.cdb";
			string[] extraDbs = _mount.DatabasePaths.Skip(1).ToArray();

			var serverOptions = new ServerOptions
			{
				RootPath = _mount.MountedRoot ?? _mount.TempWorkingRoot,
				DatabaseFile = primaryDbFile,
				BanlistFile = _mount.BanlistPaths.FirstOrDefault() ?? "lflist.conf",
				EnableNetworkListener = false,
				AutoLoadExpansions = false,
				ExtraDatabases = extraDbs,
				ExtraScriptDirectories = _mount.ScriptDirectories,
				ExtraScriptArchives = _mount.ScriptArchives,
				ExtraBanlistFiles = _mount.BanlistPaths,
				AdditionalCardRepositories = [OriginalStarlightPack.CreateCardRepository()],
				AdditionalScriptProviders = [originalScripts],
				AddonFactories = [game => new PublicDuelStepAddon(game, HandleServerPublicDuelEvent)],
				ClientVersion = ProtocolClientVersion,
				Game = new GameOptions
				{
					Mode = 0,
					Region = 3, // OCG + TCG + Custom/DIY
					MasterRule = 5,
					StartLp = 8000,
					StartHand = 5,
					DrawCount = 1,
					NoCheckDeck = true, // 允许自由体验所有外部/DIY/预组卡组而不因禁限表拒入
				},
			};

			var ocgRuntime = new NativeOcgRuntime();
			YGOProSharpServerHost host = YGOProSharpServer.CreateHost(serverOptions, ocgRuntime);
			host.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);

			var windBotService = new WindBotService(new WindBotRuntimeOptions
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
			AgentDuelSession? humanSession = null;
			if (request.AiVsAiSpectate)
			{
				string p1YdkPath = _mount.MaterializeTempYdk(playerYdk, "SpectateP1Deck");
				InMemoryNetworkTransport bot1Transport = host.CreateLocalTransport();
				windBotService.StartBot(new WindBotInfo
				{
					Name = string.IsNullOrWhiteSpace(request.PlayerName) ? "玩家 (AI托管)" : request.PlayerName.Trim(),
					Deck = GuessExecutorHint(request.PlayerDeckId, playerYdk.Name),
					DeckFile = p1YdkPath,
					Dialog = "default",
					Locale = _mount.Locale,
					Version = (int)ProtocolClientVersion,
					Chat = true,
				}, bot1Transport);

				// 等待 Seat 0 入座后再接入 Seat 1 对手与观战会话
				await Task.Delay(80, ct).ConfigureAwait(false);
			}
			else
			{
				InMemoryNetworkTransport playerTransport = host.CreateLocalTransport();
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
				bool joined = await humanSession.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
				if (!joined)
					throw new InvalidOperationException("本地内存决斗客户端未能加入房间。");

				humanSession.SubmitDeck(playerYdk);
			}

			// Seat 1: WindBot 对手
			InMemoryNetworkTransport opponentTransport = host.CreateLocalTransport();
			string opponentExecHint = botOption?.WindBotExecutorHint ?? GuessExecutorHint(request.BotDeckId, botYdk.Name);
			windBotService.StartBot(new WindBotInfo
			{
				Name = string.IsNullOrWhiteSpace(request.OpponentName) ? "雷欧 (WindBot)" : request.OpponentName.Trim(),
				Deck = opponentExecHint,
				DeckFile = botYdkPath,
				Dialog = "default",
				Locale = _mount.Locale,
				Version = (int)ProtocolClientVersion,
				Chat = true,
			}, opponentTransport);

			if (request.AiVsAiSpectate)
			{
				await Task.Delay(80, ct).ConfigureAwait(false);
				InMemoryNetworkTransport obsTransport = host.CreateLocalTransport();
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
				await humanSession.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
			}
			else if (humanSession is not null)
			{
				// 等待对手 Bot 完成卡组上传与准备，再由房主（玩家）准备并自动开局
				DateTime waitBotDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
				while (DateTime.UtcNow < waitBotDeadline && !ct.IsCancellationRequested)
				{
					AgentObservation lobbyObs = humanSession.GetObservation(AgentObservationDetail.Minimal);
					if (lobbyObs.LobbySlots.Count >= 2 && lobbyObs.LobbySlots[1].IsReady)
						break;
					await Task.Delay(25, ct).ConfigureAwait(false);
				}

				await humanSession.SetReadyAsync(ready: true, startIfHost: true, AgentObservationDetail.Standard, ct).ConfigureAwait(false);
			}

			_interactiveVnEnabled = request.EnableInteractiveVn;
			_talkCount = 0;
			var instance = new ActiveDuelInstance(
				ocgRuntime,
				host,
				windBotService,
				humanSession!,
				request.ChainMode,
				request.AiVsAiSpectate ? [] : playerYdk.Main.ToArray(),
				request.AiVsAiSpectate ? [] : playerYdk.Extra.ToArray());
			_activeDuel = instance;
			instance.PumpTask = Task.Run(() => RunDuelMonitorLoopAsync(instance, instance.Cts.Token), CancellationToken.None);

			EnqueueSystem("duel_session_created", new Dictionary<string, object?>
			{
				["session_id"] = humanSession!.SessionId,
				["player_deck"] = playerYdk.Name,
				["bot_deck"] = botYdk.Name,
				["spectate"] = request.AiVsAiSpectate,
				["mounted_root"] = _mount.MountedRoot ?? "",
			});
		}
		finally
		{
			_sessionGate.Release();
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

		duel.ChainMode = mode;
		ApplyChainModeToSession(duel.Session, mode);
		EnqueueSystem("chain_mode_changed", new Dictionary<string, object?> { ["mode"] = mode });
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
		if (_hotReloader is not null)
		{
			_hotReloader.Reloaded -= OnHotReloadCompleted;
			_hotReloader.Dispose();
		}
		_cutinEngine.VnEventEmitted -= EnqueueEraView;
		StopActiveDuelUnsafeAsync().GetAwaiter().GetResult();
		_cutinEngine.Dispose();
		_sessionGate.Dispose();
	}

	public async ValueTask DisposeAsync()
	{
		if (_disposed)
			return;

		_disposed = true;
		if (_hotReloader is not null)
		{
			_hotReloader.Reloaded -= OnHotReloadCompleted;
			_hotReloader.Dispose();
		}
		_cutinEngine.VnEventEmitted -= EnqueueEraView;
		await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
		_cutinEngine.Dispose();
		_sessionGate.Dispose();
	}

	private sealed class ActiveDuelInstance(
		NativeOcgRuntime ocgRuntime,
		YGOProSharpServerHost host,
		WindBotService windBotService,
		AgentDuelSession session,
		string chainMode,
		int[] playerMainDeckCodes,
		int[] playerExtraDeckCodes) : IAsyncDisposable
	{
		private readonly SemaphoreSlim _wakeSignal = new(0, 1);

		public NativeOcgRuntime OcgRuntime { get; } = ocgRuntime;
		public YGOProSharpServerHost Host { get; } = host;
		public WindBotService WindBotService { get; } = windBotService;
		public AgentDuelSession Session { get; } = session;
		public IReadOnlyList<int> PlayerMainDeckCodes { get; } = playerMainDeckCodes;
		public IReadOnlyList<int> PlayerExtraDeckCodes { get; } = playerExtraDeckCodes;
		public CancellationTokenSource Cts { get; } = new();
		public Task? PumpTask { get; set; }
		public string ChainMode { get; set; } = chainMode;
		public long LastEmittedPromptId { get; set; } = -1;
		public int TotalSummons;
		public int TotalChains;
		public int TotalAttacks;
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
			try { Cts.Cancel(); } catch { }
			if (PumpTask is not null)
			{
				try { await PumpTask.ConfigureAwait(false); } catch { }
			}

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
}
