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

public sealed partial class DuelBackendService
{
	public async Task StartDuelAsync(StartDuelRequest request, CancellationToken ct = default)
	{
		// 先登记等待，再允许销毁。避免检查 _disposed 后令牌源或门闩被释放。
		Task enter;
		CancellationTokenSource linkedCts;
		lock (_sessionLifetime)
		{
			if (_disposed) return;
			linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);
			enter = _sessionGate.WaitAsync(linkedCts.Token);
		}
		CancellationToken runCt = linkedCts.Token;
		bool gateAcquired = false;
		bool started = false;
		try
		{
			await enter.ConfigureAwait(false);
			gateAcquired = true;
			if (_disposed) return;
			runCt.ThrowIfCancellationRequested();
			bool worldDuel = !string.IsNullOrEmpty(request.WorldDuelTicket);
			if (worldDuel && !WorldDuels.IsPending(request.WorldDuelTicket)) return;
			if (worldDuel && (request.AiVsAiSpectate || request.SolitaireHandTest))
			{
				// 旁观和试手不能占用世界约战凭据，更不能在赛后结算 NPC 战绩。
				WorldDuels.Take(request.WorldDuelTicket);
				EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
				{
					["message"] = _eraContent.UiText("duel.launch.world_participant_required"),
					["world_duel_ticket"] = request.WorldDuelTicket,
				});
				return;
			}
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
			runCt.ThrowIfCancellationRequested();

			bool isSolitaire = request.SolitaireHandTest;
			bool isTag = !isSolitaire && request.IsTag;
			bool isMatch = !isSolitaire && !isTag && request.IsMatch;
			AlterSphereDuelModifierBundle? alterMods = request.AlterSphereModifiers ?? _duelBridge.ActiveAlterSphereModifiers;
			_duelBridge.SetActiveAlterSphereModifiers(alterMods);
			var (startLp, startHand) = _eraContent.DuelDefaults.Resolve(isTag, isSolitaire, request.StartLp,
				request.StartHand, alterMods?.BonusStartLp ?? 0, alterMods?.BonusStartHand ?? 0);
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
			YdkDeckData? preparedDeck = request.InlinePlayerDeck;
			if (!worldDuel)
			{
				_isTagMode = isTag;
				_isMatchMode = isMatch;
			}
			else if (preparedDeck is null && IsStoryModeOwnedCardPoolActive)
			{
				var (deck, warning) = InspectStoryDuelDeck();
				if (warning.Length != 0)
				{
					EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
					{
						["message"] = warning, ["world_duel_ticket"] = request.WorldDuelTicket,
					});
					return;
				}
				request = request with { PlayerDeckId = deck.DeckId };
				preparedDeck = deck.ToYdkDeckData();
			}
			else if (preparedDeck is null)
				request = request with { PlayerDeckId = SelectedPlayerDeckId };

			YdkDeckData playerYdk = preparedDeck ?? ResolveAnyDeckData(
				string.IsNullOrWhiteSpace(request.PlayerDeckId) ? _selectedPlayerDeckId : request.PlayerDeckId, forBot: false);
			var npcOptions = GetNpcDeckOptions();
			string defaultBot = string.IsNullOrWhiteSpace(request.BotDeckId) ? _eraContent.BotDeckId : request.BotDeckId;
			DeckOptionInfo? botOption = isSolitaire
				? null
				: (npcOptions.FirstOrDefault(d =>
					string.Equals(d.Id, defaultBot, StringComparison.OrdinalIgnoreCase)) ?? _mount.BotDecks.FirstOrDefault());
			YdkDeckData botYdk = isSolitaire
				? new YdkDeckData(_eraContent.UiText("duel.players.practice_target"), Enumerable.Repeat(OriginalStarlightPack.AriaAceCode, 40).ToList(), [], [], [])
				: ResolveAnyDeckData(botOption?.Id ?? defaultBot, forBot: true);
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

			string resolvedPartnerName = string.IsNullOrWhiteSpace(request.PartnerName) ? _eraContent.UiText("duel.players.partner") : request.PartnerName.Trim();
			string resolvedOpponentName = isSolitaire
				? _eraContent.UiText("duel.players.practice_target")
				: (string.IsNullOrWhiteSpace(request.OpponentName) ? _eraContent.UiText("duel.players.opponent") : request.OpponentName.Trim());
			string resolvedOpponent2Name = string.IsNullOrWhiteSpace(request.Opponent2Name) ? _eraContent.UiText("duel.players.opponent_partner") : request.Opponent2Name.Trim();

			InMemoryScriptProvider originalScripts = OriginalStarlightPack.CreateScriptProvider(_eraContent, _workspace);
			runCt.ThrowIfCancellationRequested();

			// 直接复用内存已加载的 _baseAndOriginalCards，禁止 YGOProSharpServer.CreateHost 再次重复扫描 cards.cdb
			string sessionId = Guid.NewGuid().ToString("N");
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
				AddonFactories = [game => new PublicDuelStepAddon(game, e => HandleServerPublicDuelEvent(sessionId, e, isTag))],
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
			LocalPlayerDuelTransport? localPlayer = null;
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
				runCt.ThrowIfCancellationRequested();
				host.StartBackgroundLoop(tickDelayMilliseconds: 2, embedded: true);

				windBotService = new WindBotService(new WindBotRuntimeOptions
				{
					CardRepository = _namedCards,
					Locale = _mount.Locale,
					ChatIntervalMilliseconds = 600,
					DuelStartChatDelayMilliseconds = 400,
				});

				// 席位名只属于本局。观战时首个席位是 AI，不能将其身份写入玩家或角色档案。
				string resolvedPlayerName = string.IsNullOrWhiteSpace(request.PlayerName)
					? (request.AiVsAiSpectate ? $"{EraGenderRules.DefaultPlayerName} (AI托管)" : _playerProfile.Name)
					: request.PlayerName.Trim();
				if (request.AiVsAiSpectate)
					_cutinEngine.SetPlayerProfile(_playerProfile.Name, _playerProfile.Gender);
				else
					_cutinEngine.SetPlayerProfile(resolvedPlayerName, request.PlayerGender);

				// Seat 0: 人类玩家（或 AI 观战模式下的首名 AI）
				var rpsState = new RpsStateBox();
				var chainTimingState = new ChainTimingStateBox();
				var packetTracker = new DuelClientPacketTracker();
				rpsSniffer = packet => HandleClientTransportPacket(sessionId, packet, rpsState, chainTimingState, packetTracker);
				if (request.AiVsAiSpectate)
				{
					string p1YdkPath = _mount.MaterializeTempYdk(playerYdk, "SpectateP1Deck");
					InMemoryNetworkTransport bot1Transport = host.CreateLocalTransport();
					windBotService.StartBot(new WindBotInfo
					{
						Name = resolvedPlayerName,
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
					localPlayer = new LocalPlayerDuelTransport(playerTransport);
					humanSession = new AgentDuelSession(
						sessionId: sessionId,
						ownerTokenId: Guid.Empty,
						playerName: resolvedPlayerName,
						roomName: "local",
						joinSpec: "",
						transport: localPlayer,
						cardRepositoryProvider: () => _namedCards,
						clientVersion: ProtocolClientVersion,
						joinAsObserver: false);

					ApplyChainModeToSession(humanSession, request.ChainMode);
					await RequireJoinedAsync(humanSession, "本地内存决斗客户端未能加入房间。", runCt).ConfigureAwait(false);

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
					runCt.ThrowIfCancellationRequested();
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
					await RequireJoinedAsync(solitaireDummySession, "单人试手木桩客户端未能加入内存房间。", runCt).ConfigureAwait(false);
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
						sessionId: sessionId,
						ownerTokenId: Guid.Empty,
						playerName: "Spectator",
						roomName: "local",
						joinSpec: "",
						transport: obsTransport,
						cardRepositoryProvider: () => _namedCards,
						clientVersion: ProtocolClientVersion,
						joinAsObserver: true);
					await RequireJoinedAsync(humanSession, "观战客户端未能加入内存房间。", runCt).ConfigureAwait(false);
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

					runCt.ThrowIfCancellationRequested();
					await humanSession.SetReadyAsync(ready: true, startIfHost: true, AgentObservationDetail.Standard, runCt).ConfigureAwait(false);
				}

				runCt.ThrowIfCancellationRequested();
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
					localPlayer,
					rpsSniffer,
					rpsState,
					chainTimingState,
					packetTracker,
					isTag,
					startLp,
					resolvedPartnerName,
					resolvedOpponentName,
					resolvedOpponent2Name)
				{
					IsSpectator = request.AiVsAiSpectate,
					SeatZeroName = resolvedPlayerName,
					SeatZeroGender = request.PlayerGender,
				};
				ownershipTransferred = true;
				if (_disposed || runCt.IsCancellationRequested ||
					(worldDuel && !WorldDuels.Attach(request.WorldDuelTicket, humanSession!.SessionId)))
				{
					await instance.DisposeAsync().ConfigureAwait(false);
					runCt.ThrowIfCancellationRequested();
					return;
				}
				_activeDuel = instance;
				started = true;
				if (solitaireDummySession is not null)
					instance.DummyPumpTask = Task.Run(() => RunSolitaireDummyLoopAsync(solitaireDummySession, instance.Cts.Token), CancellationToken.None);

				DeckCustomAppearanceOverride deckCosm = _cosmetics.GetDeckOverride(request.PlayerDeckId);
				EnqueueSystem("duel_session_created", new Dictionary<string, object?>
				{
					["session_id"] = humanSession!.SessionId,
					["world_duel_ticket"] = request.WorldDuelTicket,
					["player_deck_id"] = request.PlayerDeckId ?? "",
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
				instance.PumpTask = Task.Run(() => RunDuelMonitorLoopAsync(instance, instance.Cts.Token), CancellationToken.None);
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
		catch (OperationCanceledException) when (_disposed && runCt.IsCancellationRequested)
		{
			// 服务切换外部卡库时主动取消在途开局，静默退出绝不报错误弹窗
		}
		finally
		{
			linkedCts.Dispose();
			if (gateAcquired)
			{
				if (!started) _lobbyProgression.CancelPendingSoloNode();
				_sessionGate.Release();
			}
		}
	}

	private static async Task RequireJoinedAsync(AgentDuelSession session, string failure, CancellationToken ct)
	{
		// 上游在等待循环条件处发现取消时返回当前入座状态，只有在 Delay 内取消才会抛异常。
		ct.ThrowIfCancellationRequested();
		bool joined = await session.WaitUntilJoinedAsync(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
		ct.ThrowIfCancellationRequested();
		if (!joined) throw new InvalidOperationException(failure);
	}
}
