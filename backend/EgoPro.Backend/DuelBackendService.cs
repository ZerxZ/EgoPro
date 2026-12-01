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
	string PlayerName = "Player",
	string? PlayerDeckId = null,
	string? BotDeckId = null,
	string OpponentName = "雷欧 (WindBot)",
	string ChainMode = "auto",
	bool AiVsAiSpectate = false);

/// <summary>
/// 纯 C# 决斗后端编排服务（零 Godot 依赖）：
/// 组合 <see cref="ExternalDataMount"/>、<see cref="YGOProSharpServerHost"/>、<see cref="WindBotService"/>、
/// <see cref="AgentDuelSession"/> 与 <see cref="EraDuelCutinEngine"/>，向前端提供线程安全的事件流与操作响应通道。
/// </summary>
public sealed class DuelBackendService : IDisposable, IAsyncDisposable
{
	public const uint ProtocolClientVersion = 0x1362;

	private readonly ExternalDataMount _mount;
	private readonly INamedCardRepository _namedCards;
	private readonly ICardRepository _baseAndOriginalCards;
	private readonly EraDuelCutinEngine _cutinEngine;
	private readonly ConcurrentQueue<BackendOutboundEvent> _outbound = new();
	private readonly SemaphoreSlim _sessionGate = new(1, 1);

	private int _presentationSeq;
	private ActiveDuelInstance? _activeDuel;
	private bool _disposed;

	public DuelBackendService(string? explicitExternalRoot = null, string? kojoFilePath = null, string locale = "zh-CN")
	{
		OcgNativeResolver.EnsureInitialized();

		_mount = new ExternalDataMount(explicitExternalRoot, locale);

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

		_cutinEngine = new EraDuelCutinEngine(kojoFilePath);
	}

	public ExternalDataMount Mount => _mount;
	public INamedCardRepository NamedCards => _namedCards;
	public int AriaFavor => _cutinEngine.CurrentAriaFavor;

	public bool TryDequeueEvent(out BackendOutboundEvent? ev) => _outbound.TryDequeue(out ev);

	public IReadOnlyDictionary<string, object?> GetCatalogSnapshot()
	{
		return new Dictionary<string, object?>
		{
			["has_external_data"] = _mount.HasExternalData,
			["mounted_root"] = _mount.MountedRoot ?? "",
			["total_card_count"] = _namedCards.GetAllCards().Count,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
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

			// Seat 0: 人类玩家（或 AI 观战模式下的首名 AI）
			AgentDuelSession? humanSession = null;
			if (request.AiVsAiSpectate)
			{
				string p1YdkPath = _mount.MaterializeTempYdk(playerYdk, "SpectateP1Deck");
				InMemoryNetworkTransport bot1Transport = host.CreateLocalTransport();
				windBotService.StartBot(new WindBotInfo
				{
					Name = string.IsNullOrWhiteSpace(request.PlayerName) ? "艾莉娅 (AI)" : request.PlayerName,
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
					playerName: string.IsNullOrWhiteSpace(request.PlayerName) ? "Player" : request.PlayerName.Trim(),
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

			var instance = new ActiveDuelInstance(ocgRuntime, host, windBotService, humanSession!, request.ChainMode);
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

		duel.Session.Surrender();
		duel.WakeMonitor();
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

	private async Task RunDuelMonitorLoopAsync(ActiveDuelInstance duel, CancellationToken ct)
	{
		bool firedStartCutin = false;
		bool firedAceCutin = false;
		bool firedEndCutin = false;
		int prevSelfLp = 8000;
		long lastEmittedEventSeq = -1;
		string lastBoardDigest = string.Empty;

		try
		{
			while (!ct.IsCancellationRequested)
			{
				AgentObservation obs = duel.Session.GetObservation(AgentObservationDetail.Standard);

				// 1. 首次进入对局时触发 Era 开局口上
				if (!firedStartCutin && obs.State == AgentSessionState.InDuel && obs.TurnCount >= 1)
				{
					firedStartCutin = true;
					prevSelfLp = obs.SelfSide.LifePoints;
					await EmitEraCutinsAsync("duel_start", ct).ConfigureAwait(false);
				}

				// 2. 检测大额伤害触发 Era 受击鼓舞口上
				if (firedStartCutin && obs.State == AgentSessionState.InDuel)
				{
					int lpDrop = prevSelfLp - obs.SelfSide.LifePoints;
					prevSelfLp = obs.SelfSide.LifePoints;
					if (lpDrop >= 1500)
						await EmitEraCutinsAsync("duel_heavy_damage", ct).ConfigureAwait(false);

					// 检测王牌或高星怪兽登场触发 Era 召唤口上
					if (!firedAceCutin && obs.SelfSide.MonsterZone.Any(m => !m.IsHidden && (m.Code == OriginalStarlightPack.AriaAceCode || (m.Attack ?? 0) >= 2400)))
					{
						firedAceCutin = true;
						await EmitEraCutinsAsync("duel_ace_summon", ct).ConfigureAwait(false);
					}
				}

				// 3. 推送增量日志与盘面状态快照
				string digest = BuildQuickStateSignature(obs);
				if (obs.LastEventSeq != lastEmittedEventSeq || !string.Equals(digest, lastBoardDigest, StringComparison.Ordinal))
				{
					lastEmittedEventSeq = obs.LastEventSeq;
					lastBoardDigest = digest;
					EnqueuePresentation("board_updated", BuildBoardSnapshotPayload(obs, duel.ChainMode));
				}

				// 4. 推送待决玩家询问（如猜拳、先后攻、主阶操作、连锁、选卡、选位置等）
				if (obs.HasPendingAction && obs.PendingPrompt is not null)
				{
					EmitPromptEvent(duel, obs.PendingPrompt, forceReemit: false);
				}

				// 5. 对局结束结算
				if (obs.State is AgentSessionState.DuelEnded or AgentSessionState.Disconnected)
				{
					if (!firedEndCutin)
					{
						firedEndCutin = true;
						bool won = (obs.DuelResult ?? string.Empty).Contains("Win", StringComparison.OrdinalIgnoreCase) ||
								   (obs.DuelResult ?? string.Empty).Contains("胜", StringComparison.OrdinalIgnoreCase);
						await EmitEraCutinsAsync(won ? "duel_victory" : "duel_defeat", ct).ConfigureAwait(false);
					}

					EnqueuePresentation("duel_ended", new Dictionary<string, object?>
					{
						["result"] = obs.DuelResult ?? "Duel Ended",
						["turn_count"] = obs.TurnCount,
						["self_lp"] = obs.SelfSide.LifePoints,
						["oppo_lp"] = obs.OpponentSide.LifePoints,
						["aria_favor"] = _cutinEngine.CurrentAriaFavor,
					});
					break;
				}

				await duel.WaitTickOrWakeAsync(35, ct).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		catch (Exception ex)
		{
			EnqueueSystem("duel_runtime_error", new Dictionary<string, object?>
			{
				["message"] = ex.Message,
			});
		}
	}

	private void EmitPromptEvent(ActiveDuelInstance duel, AgentPendingPrompt prompt, bool forceReemit)
	{
		if (!forceReemit && duel.LastEmittedPromptId == prompt.PromptId)
			return;

		duel.LastEmittedPromptId = prompt.PromptId;

		List<object?> choices = new(prompt.Choices.Count);
		foreach (AgentLegalActionChoice c in prompt.Choices)
		{
			string? artPath = null;
			if (c.CardCode is > 0)
			{
				int alias = _namedCards.TryGetCard(c.CardCode.Value, out NamedCard? nc) ? nc.Alias : 0;
				artPath = _mount.ResolveCardArtPath(c.CardCode.Value, alias);
			}

			choices.Add(new Dictionary<string, object?>
			{
				["action_index"] = c.ActionIndex,
				["kind"] = c.Kind,
				["label"] = c.Label,
				["card_code"] = c.CardCode ?? 0,
				["card_name"] = c.CardName ?? "",
				["zone"] = c.Zone ?? "",
				["effect_description"] = c.EffectDescription ?? 0,
				["attack"] = c.Attack ?? -1,
				["defense"] = c.Defense ?? -1,
				["short_effect"] = c.ShortEffect ?? "",
				["effect_text"] = c.EffectText ?? "",
				["art_path"] = artPath ?? "",
			});
		}

		var payload = new Dictionary<string, object?>
		{
			["prompt_id"] = (int)prompt.PromptId,
			["prompt_type"] = prompt.PromptType,
			["hint_text"] = prompt.HintText,
			["can_cancel"] = prompt.CanCancel,
			["min_select"] = prompt.MinSelect,
			["max_select"] = prompt.MaxSelect,
			["supports_multi_select"] = prompt.SupportsMultiSelect,
			["submit_field"] = prompt.SubmitField,
			["after_seq_id"] = Volatile.Read(ref _presentationSeq),
			["choices"] = choices,
		};

		_outbound.Enqueue(new BackendOutboundEvent(
			BackendEventChannel.DuelPrompt,
			(int)prompt.PromptId,
			prompt.PromptType,
			payload));
	}

	private async Task EmitEraCutinsAsync(string eventName, CancellationToken ct)
	{
		IReadOnlyList<EraCutinMessage> cutins = await _cutinEngine.TriggerEventAsync(eventName, ct).ConfigureAwait(false);
		foreach (EraCutinMessage msg in cutins)
		{
			EnqueuePresentation("era_duel_cutin", new Dictionary<string, object?>
			{
				["speaker_key"] = msg.SpeakerKey,
				["speaker_name"] = msg.SpeakerName,
				["expression"] = msg.Expression,
				["text"] = msg.Text,
				["aria_favor"] = msg.AriaFavor,
				["favor_delta"] = msg.FavorDelta,
			});
		}
	}

	private Dictionary<string, object?> BuildBoardSnapshotPayload(AgentObservation obs, string chainMode)
	{
		return new Dictionary<string, object?>
		{
			["state"] = obs.State.ToString(),
			["turn_count"] = obs.TurnCount,
			["phase"] = obs.CurrentPhase,
			["turn_owner"] = obs.CurrentTurnOwner,
			["duel_result"] = obs.DuelResult ?? "",
			["last_error"] = obs.LastError ?? "",
			["chain_mode"] = chainMode,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
			["self"] = BuildFieldSideDict(obs.SelfSide),
			["opponent"] = BuildFieldSideDict(obs.OpponentSide),
			["chain"] = obs.CurrentChain.Select(c => (object?)new Dictionary<string, object?>
			{
				["chain_index"] = c.ChainIndex,
				["side"] = c.Side,
				["card_code"] = c.CardCode,
				["card_name"] = c.CardName ?? "",
				["location"] = c.Location,
				["effect_text"] = c.EffectText ?? "",
			}).ToList(),
			["new_events"] = (obs.NewEvents ?? []).Cast<object?>().ToList(),
			["recent_events"] = obs.RecentEvents.TakeLast(24).Cast<object?>().ToList(),
			["chats"] = (obs.RecentChats ?? []).TakeLast(8).Select(static ch => (object?)new Dictionary<string, object?>
			{
				["speaker"] = ch.SpeakerName,
				["relation"] = ch.SpeakerRelation,
				["text"] = ch.Text,
			}).ToList(),
		};
	}

	private Dictionary<string, object?> BuildFieldSideDict(AgentFieldSideView side)
	{
		return new Dictionary<string, object?>
		{
			["lp"] = side.LifePoints,
			["deck_count"] = side.DeckCount,
			["hand_count"] = side.HandCount,
			["extra_count"] = side.ExtraCount,
			["faceup_extra_count"] = side.FaceUpExtraCount,
			["grave_count"] = side.GraveCount,
			["banished_count"] = side.BanishedCount,
			["hand"] = side.Hand.Select(EnrichCardView).ToList(),
			["monsters"] = side.MonsterZone.Select(EnrichCardView).ToList(),
			["spells"] = side.SpellZone.Select(EnrichCardView).ToList(),
			["graveyard"] = (side.Graveyard ?? []).Select(EnrichCardView).ToList(),
			["banished"] = (side.Banished ?? []).Select(EnrichCardView).ToList(),
			["known_extra"] = (side.KnownExtraDeck ?? []).Select(EnrichCardView).ToList(),
		};
	}

	private object? EnrichCardView(AgentCardView cv)
	{
		NamedCard? nc = null;
		if (cv.Code > 0)
			_namedCards.TryGetCard(cv.Code, out nc);

		int alias = nc?.Alias ?? 0;
		string? artPath = cv.Code > 0 ? _mount.ResolveCardArtPath(cv.Code, alias) : null;
		string? closeupPath = cv.Code > 0 ? _mount.ResolveCloseupPath(cv.Code, alias) : null;

		return new Dictionary<string, object?>
		{
			["index"] = cv.Index,
			["code"] = cv.Code,
			["name"] = cv.Name ?? nc?.Name ?? (cv.IsHidden ? "里侧表示" : $"#{cv.Code}"),
			["location"] = cv.Location,
			["sequence"] = cv.Sequence,
			["position"] = cv.Position,
			["is_hidden"] = cv.IsHidden,
			["attack"] = cv.Attack ?? nc?.Attack ?? 0,
			["defense"] = cv.Defense ?? nc?.Defense ?? 0,
			["base_attack"] = nc?.Attack ?? 0,
			["base_defense"] = nc?.Defense ?? 0,
			["level"] = cv.Level ?? (nc is not null ? (nc.Level & 0xFF) : 0),
			["type"] = nc?.Type ?? 0,
			["attribute"] = nc?.Attribute ?? 0,
			["race"] = nc?.Race ?? 0,
			["link_marker"] = nc?.LinkMarker ?? 0,
			["l_scale"] = nc?.LScale ?? 0,
			["r_scale"] = nc?.RScale ?? 0,
			["overlay_count"] = cv.OverlayCount,
			["short_effect"] = cv.ShortEffect ?? "",
			["desc"] = nc?.Description ?? cv.ShortEffect ?? "",
			["art_path"] = artPath ?? "",
			["closeup_path"] = closeupPath ?? "",
		};
	}

	private Dictionary<string, object?> BuildCardMetadataDict(NamedCard card)
	{
		return new Dictionary<string, object?>
		{
			["code"] = card.Id,
			["found"] = true,
			["name"] = card.Name,
			["desc"] = card.Description,
			["type"] = card.Type,
			["attribute"] = card.Attribute,
			["race"] = card.Race,
			["level"] = card.Level & 0xFF,
			["l_scale"] = card.LScale,
			["r_scale"] = card.RScale,
			["link_marker"] = card.LinkMarker,
			["attack"] = card.Attack,
			["defense"] = card.Defense,
			["art_path"] = _mount.ResolveCardArtPath(card.Id, card.Alias) ?? "",
			["closeup_path"] = _mount.ResolveCloseupPath(card.Id, card.Alias) ?? "",
		};
	}

	private static string BuildQuickStateSignature(AgentObservation obs)
	{
		return $"{obs.State}|{obs.TurnCount}|{obs.CurrentPhase}|{obs.CurrentTurnOwner}|" +
			   $"{obs.SelfSide.LifePoints}:{obs.SelfSide.HandCount}:{obs.SelfSide.MonsterZone.Count}:{obs.SelfSide.SpellZone.Count}:{obs.SelfSide.GraveCount}:{obs.SelfSide.BanishedCount}|" +
			   $"{obs.OpponentSide.LifePoints}:{obs.OpponentSide.HandCount}:{obs.OpponentSide.MonsterZone.Count}:{obs.OpponentSide.SpellZone.Count}:{obs.OpponentSide.GraveCount}:{obs.OpponentSide.BanishedCount}|" +
			   $"C{obs.CurrentChain.Count}|P{obs.PendingPrompt?.PromptId ?? -1}";
	}

	private static void ApplyChainModeToSession(AgentDuelSession session, string? chainMode)
	{
		string normalized = (chainMode ?? "auto").Trim().ToLowerInvariant();
		switch (normalized)
		{
			case "off":
				session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: true, silenceChainPrompts: 99);
				break;
			case "on":
				session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: false, silenceChainPrompts: 0);
				break;
			default: // "auto"
				session.ConfigurePolicy(autoConfirmSingleForced: false, suppressRepeatedChainPass: true, silenceChainPrompts: 0);
				break;
		}
	}

	private static string GuessExecutorHint(string? deckId, string? ydkName)
	{
		if (!string.IsNullOrWhiteSpace(deckId))
		{
			int colon = deckId.IndexOf(':');
			string raw = colon >= 0 ? deckId[(colon + 1)..] : deckId;
			if (!string.IsNullOrWhiteSpace(raw) && !raw.StartsWith("starlight", StringComparison.OrdinalIgnoreCase) && !raw.StartsWith("vanguard", StringComparison.OrdinalIgnoreCase))
				return raw;
		}

		if (!string.IsNullOrWhiteSpace(ydkName) && ydkName.StartsWith("AI_", StringComparison.OrdinalIgnoreCase))
			return ydkName;

		return "Lucky";
	}

	private void HandleServerPublicDuelEvent(DuelPublicActionEventArgs e)
	{
		string side = e.LobbyTeamId == 0 ? "self" : "oppo";
		string actor = string.IsNullOrWhiteSpace(e.ActorName)
			? (side == "self" ? "我方" : "对手")
			: e.ActorName!;

		switch (e.Kind)
		{
			case "duel.turn":
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "turn_start",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["actor_name"] = actor,
					["duration_ms"] = 850,
				});
				break;

			case "duel.phase":
			{
				string phaseLabel = DecodePhaseMask(e.Value);
				if (phaseLabel is "BattleStep" or "Damage" or "DamageCal")
					return;
				int dur = phaseLabel is "Main1" or "Battle" or "Main2" or "End" ? 340 : 150;
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "phase_change",
					["turn_count"] = e.TurnCount,
					["side"] = side,
					["phase"] = phaseLabel,
					["duration_ms"] = dur,
				});
				break;
			}

			case "duel.summon":
			case "duel.spsummon":
			case "duel.flipsummon":
			{
				string sumType = e.Kind switch
				{
					"duel.spsummon" => "special",
					"duel.flipsummon" => "flip",
					_ => "normal",
				};
				Dictionary<string, object?> cardMeta = LookupCardStepDict(e.CardCode);
				string zoneKey = ResolveMonsterZoneKey(side, e.Sequence);
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "summon",
					["summon_type"] = sumType,
					["side"] = side,
					["actor_name"] = actor,
					["zone_key"] = zoneKey,
					["sequence"] = e.Sequence,
					["card"] = cardMeta,
					["duration_ms"] = sumType == "special" ? 780 : 640,
				});
				break;
			}

			case "duel.chain":
			{
				Dictionary<string, object?> cardMeta = LookupCardStepDict(e.CardCode);
				string effHint = "";
				if (e.CardCode > 0 && e.Value >= 10000 && (e.Value >> 4) == e.CardCode && _namedCards.TryGetCard(e.CardCode, out NamedCard? nc))
					effHint = nc.GetEffectString(e.Value & 0xF) ?? "";

				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "chain_activate",
					["side"] = side,
					["actor_name"] = actor,
					["location"] = e.Location,
					["effect_hint"] = effHint,
					["card"] = cardMeta,
					["duration_ms"] = 700,
				});
				break;
			}

			case "duel.attack":
			{
				string atkZone = ResolveMonsterZoneKey(side, e.Sequence);
				bool isDirect = e.Location == 0;
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "attack",
					["side"] = side,
					["actor_name"] = actor,
					["attacker_zone"] = atkZone,
					["is_direct"] = isDirect,
					["duration_ms"] = 580,
				});
				break;
			}

			case "duel.damage":
			case "duel.pay_lp":
			case "duel.recover":
			{
				string lpKind = e.Kind switch
				{
					"duel.recover" => "recover",
					"duel.pay_lp" => "cost",
					_ => "damage",
				};
				EnqueuePresentation("duel_step", new Dictionary<string, object?>
				{
					["step_kind"] = "lp_change",
					["lp_kind"] = lpKind,
					["side"] = side,
					["amount"] = e.Value,
					["self_lp"] = e.Team0Lp,
					["oppo_lp"] = e.Team1Lp,
					["duration_ms"] = 480,
				});
				break;
			}
		}
	}

	private Dictionary<string, object?> LookupCardStepDict(int code)
	{
		if (code > 0 && _namedCards.TryGetCard(code, out NamedCard? card))
			return BuildCardMetadataDict(card);

		return new Dictionary<string, object?>
		{
			["code"] = code,
			["found"] = false,
			["name"] = code > 0 ? $"Card #{code}" : "神秘卡片",
			["desc"] = "",
			["type"] = 0,
			["attribute"] = 0,
			["level"] = 0,
			["attack"] = 0,
			["defense"] = 0,
			["art_path"] = "",
			["closeup_path"] = "",
		};
	}

	private static string ResolveMonsterZoneKey(string side, int seq)
	{
		if (seq is >= 0 and <= 4)
			return $"{side}:M{seq + 1}";
		if (side == "self")
			return seq == 5 ? "shared:EMZ_L" : "shared:EMZ_R";
		return seq == 5 ? "shared:EMZ_R" : "shared:EMZ_L";
	}

	private static string DecodePhaseMask(int phase) => phase switch
	{
		0x01 => "Draw",
		0x02 => "Standby",
		0x04 => "Main1",
		0x08 => "Battle",
		0x10 => "BattleStep",
		0x20 => "Damage",
		0x40 => "DamageCal",
		0x80 => "Battle",
		0x100 => "Main2",
		0x200 => "End",
		_ => $"Phase({phase})",
	};

	private void EnqueuePresentation(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		int seq = Interlocked.Increment(ref _presentationSeq);
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.DuelPresentation, seq, eventType, payload));
	}

	private void EnqueueSystem(string eventType, IReadOnlyDictionary<string, object?> payload)
	{
		_outbound.Enqueue(new BackendOutboundEvent(BackendEventChannel.System, 0, eventType, payload));
	}

	private async Task StopActiveDuelUnsafeAsync()
	{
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
		StopActiveDuelUnsafeAsync().GetAwaiter().GetResult();
		_cutinEngine.Dispose();
		_sessionGate.Dispose();
	}

	public async ValueTask DisposeAsync()
	{
		if (_disposed)
			return;

		_disposed = true;
		await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
		_cutinEngine.Dispose();
		_sessionGate.Dispose();
	}

	private sealed class ActiveDuelInstance(
		NativeOcgRuntime ocgRuntime,
		YGOProSharpServerHost host,
		WindBotService windBotService,
		AgentDuelSession session,
		string chainMode) : IAsyncDisposable
	{
		private readonly SemaphoreSlim _wakeSignal = new(0, 1);

		public NativeOcgRuntime OcgRuntime { get; } = ocgRuntime;
		public YGOProSharpServerHost Host { get; } = host;
		public WindBotService WindBotService { get; } = windBotService;
		public AgentDuelSession Session { get; } = session;
		public CancellationTokenSource Cts { get; } = new();
		public Task? PumpTask { get; set; }
		public string ChainMode { get; set; } = chainMode;
		public long LastEmittedPromptId { get; set; } = -1;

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
