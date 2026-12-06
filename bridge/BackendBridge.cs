using EgoPro.Backend;
using Godot;

/// <summary>
/// Layer 2: Godot C# 极薄桥接单例（Autoload: <c>BackendBridge</c>）。
/// 严格仅负责主线程事件队列派发（<c>_Process</c>）与 GDScript 命令异步转发，不含任何 OCG/Era 业务计算。
/// </summary>
public partial class BackendBridge : Node
{
	[Signal]
	public delegate void EraViewUpdatedEventHandler(string eventType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void DuelPresentationEmittedEventHandler(int seqId, string eventType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void DuelPromptRequestedEventHandler(int promptId, string promptType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void SystemEventEmittedEventHandler(string eventType, Godot.Collections.Dictionary payload);

	private DuelBackendService? _service;
	private EgoPro.GodotBridge.Spine.GodotSpineAssetService? _spineService;
	private EgoProWorkspaceLocator? _workspace;
	private LauncherUserSettings _userSettings = new();
	private YGOProSharp.Core.YdkDeckData? _stagedSolitaireDeck;
	private readonly HashSet<string> _mountedPckPaths = new(StringComparer.OrdinalIgnoreCase);
	private int _lastAckSeqId;
	private int _externalReloadInFlight;
	private bool _androidDeferredMountScheduled;
	private bool _androidStartupPermissionPromptedThisSession;
	private volatile bool _exitingTree;

	public DuelBackendService? Service
	{
		get
		{
			EnsureBackendInitialized();
			return _service;
		}
	}

	public EgoProWorkspaceLocator? Workspace
	{
		get
		{
			EnsureBackendInitialized();
			return _workspace;
		}
	}

	public LauncherUserSettings UserSettings
	{
		get
		{
			EnsureBackendInitialized();
			return _userSettings;
		}
	}

	public EgoPro.GodotBridge.Spine.GodotSpineAssetService? SpineService
	{
		get
		{
			EnsureBackendInitialized();
			if (_spineService is null && _service is not null)
				_spineService = new EgoPro.GodotBridge.Spine.GodotSpineAssetService(_service.Mount.SpineCatalog, IsAndroidPlatform());
			return _spineService;
		}
	}

	public IReadOnlyCollection<string> MountedPackages => _mountedPckPaths;

	public override void _Ready()
	{
		EnsureBackendInitialized();
	}

	public override void _Process(double delta)
	{
		_spineService?.PumpMainThreadUploads(IsAndroidPlatform() ? 1 : 2);

		if (_service is null)
			return;

		// 每帧按上限在主线程安全消费后台队列，防止高并发连锁阻塞渲染帧
		const int maxPerFrame = 32;
		for (int i = 0; i < maxPerFrame && _service.TryDequeueEvent(out BackendOutboundEvent? ev); i++)
		{
			if (ev is null)
				continue;

			Godot.Collections.Dictionary gdPayload = ToGodotDict(ev.Payload);
			switch (ev.Channel)
			{
				case BackendEventChannel.EraView:
					EmitSignal(SignalName.EraViewUpdated, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.DuelPresentation:
					EmitSignal(SignalName.DuelPresentationEmitted, ev.Id, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.DuelPrompt:
					EmitSignal(SignalName.DuelPromptRequested, ev.Id, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.System:
					if (ev.EventType == "project_hot_reloaded" && _workspace is not null)
					{
						MountWorkspacePackages(_workspace);
						_service.Mount.ScanAdditionalSpineRoot(_workspace.GameRoot);
					}
					EmitSignal(SignalName.SystemEventEmitted, ev.EventType, gdPayload);
					break;
			}
		}
	}

	public override void _ExitTree()
	{
		_exitingTree = true;
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = null;
		_spineService?.Dispose();
		_spineService = null;
		DuelBackendService? svc = _service;
		_service = null;
		if (svc is not null)
		{
			try { svc.Dispose(); } catch { }
		}
	}

	// ---------------- GDScript 面向接口（统一 snake_case 契约） ----------------

	public Godot.Collections.Dictionary get_catalog_snapshot()
	{
		EnsureBackendInitialized();
		Godot.Collections.Dictionary dict = ToGodotDict(_service!.GetCatalogSnapshot());
		dict["is_android"] = IsAndroidPlatform();
		dict["android_has_storage_permission"] = HasAndroidAllFilesAccess();
		dict["summon_cutin_mode"] = NormalizeSummonCutinMode(_userSettings.SummonCutinMode);
		dict["spine_catalog_count"] = SpineService?.Catalog.Count ?? 0;
		dict["smart_auto_select"] = _userSettings.SmartAutoSelect;
		dict["auto_place_zone"] = _userSettings.AutoPlaceZone;
		dict["ui_font_scale"] = _userSettings.UiFontScale;
		dict["ui_theme"] = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(_userSettings.UiTheme);
		dict["confirm_hold_pause"] = _userSettings.ConfirmHoldPause;
		dict["selected_player_deck_id"] = _userSettings.SelectedPlayerDeckId ?? "";
		dict["selected_bot_deck_id"] = _userSettings.SelectedBotDeckId ?? "";
		dict["selected_partner_deck_id"] = _userSettings.SelectedPartnerDeckId ?? "";
		dict["selected_opp2_deck_id"] = _userSettings.SelectedOpp2DeckId ?? "";
		dict["active_banlist_id"] = _userSettings.ActiveBanlistId ?? "";
		dict["is_match"] = _service!.IsMatchMode;
		dict["duel_mode"] = _service.IsTagMode ? "tag_2v2" : (_service.IsMatchMode ? "match_bo3" : "single_1v1");
		return dict;
	}

	public void set_active_banlist_id(string banlistId)
	{
		EnsureBackendInitialized();
		_userSettings.ActiveBanlistId = (banlistId ?? "").Trim();
		SaveUserSettingsSafe();
	}

	public void set_selected_player_deck_id(string deckId)
	{
		EnsureBackendInitialized();
		_userSettings.SelectedPlayerDeckId = (deckId ?? "").Trim();
		SaveUserSettingsSafe();
	}

	public void notify_deck_catalog_updated()
	{
		EnsureBackendInitialized();
		EmitSignal(SignalName.SystemEventEmitted, "deck_catalog_updated", get_catalog_snapshot());
	}

	public int get_spine_catalog_count() => SpineService?.Catalog.Count ?? 0;

	public bool has_spine_asset(int cardCode, int alias = 0)
		=> SpineService?.Catalog.HasCard(cardCode, alias) ?? false;

	public void prewarm_spine_card(int cardCode, int alias = 0)
		=> SpineService?.PrewarmCard(cardCode, alias);

	public EgoPro.GodotBridge.Spine.GodotSpineStage3D? create_spine_stage_3d(
		int cardCode,
		int alias = 0,
		float targetWorldHeight = 1.28f,
		bool isOpponent = false)
	{
		var svc = SpineService;
		if (svc is null || !svc.Catalog.TryGetByCardId(cardCode, alias, out var desc) || desc is null)
			return null;

		var stage = new EgoPro.GodotBridge.Spine.GodotSpineStage3D
		{
			Name = $"SpineStage3D_{desc.Key}",
			TargetWorldHeight = Math.Clamp(targetWorldHeight, 0.55f, 3.0f),
			MaxWorldWidth = Math.Clamp(targetWorldHeight * 1.12f, 0.65f, 2.8f),
			FaceActiveCameraY = false,
			FlipX = isOpponent,
			Loop = true,
			TimeScale = 1.0f,
		};

		if (svc.TryGetCachedByKey(desc.Key, out var cached) && cached is not null)
		{
			stage.AttachSharedAsset(cached);
			return stage;
		}

		svc.RequestDescriptor(desc, generation: 1, (asset, _) =>
		{
			if (asset is not null && GodotObject.IsInstanceValid(stage))
				stage.AttachSharedAsset(asset);
		});
		return stage;
	}

	public EgoPro.GodotBridge.Spine.GodotSpineCanvasNode? create_spine_cutin_node(
		int cardCode,
		int alias = 0,
		float boxWidth = 960f,
		float boxHeight = 600f)
	{
		var svc = SpineService;
		if (svc is null || !svc.Catalog.TryGetByCardId(cardCode, alias, out var desc) || desc is null)
			return null;

		var node = new EgoPro.GodotBridge.Spine.GodotSpineCanvasNode
		{
			Name = $"SpineCutIn_{desc.Key}",
			AutoFitToViewportBox = true,
			FitBoxSize = new Vector2(MathF.Max(128f, boxWidth), MathF.Max(128f, boxHeight)),
			FillRatio = 0.85f,
			Loop = false,
			TimeScale = 1.0f,
		};

		if (svc.TryGetCachedByKey(desc.Key, out var cached) && cached is not null)
		{
			node.AttachSharedAsset(cached);
			return node;
		}

		// Load asynchronously if not prewarmed yet; attaches seamlessly once uploaded!
		svc.RequestDescriptor(desc, generation: 1, (asset, _) =>
		{
			if (asset is not null && GodotObject.IsInstanceValid(node))
				node.AttachSharedAsset(asset);
		});
		return node;
	}

	private static string NormalizeSummonCutinMode(string? mode) => (mode ?? "ace").Trim().ToLowerInvariant() switch
	{
		"all" => "all",
		"off" => "off",
		_ => "ace",
	};

	public void set_summon_cutin_mode(string mode)
	{
		EnsureBackendInitialized();
		_userSettings.SummonCutinMode = NormalizeSummonCutinMode(mode);
		SaveUserSettingsSafe();
	}

	public void set_smart_auto_select(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.SmartAutoSelect = enabled;
		SaveUserSettingsSafe();
	}

	public void set_auto_place_zone(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.AutoPlaceZone = enabled;
		SaveUserSettingsSafe();
	}

	public void set_ui_font_scale(float scale)
	{
		EnsureBackendInitialized();
		_userSettings.UiFontScale = scale <= 0.05f ? 0f : Math.Clamp(scale, 0.85f, 1.80f);
		SaveUserSettingsSafe();
	}

	public string get_ui_theme()
	{
		EnsureBackendInitialized();
		return EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(_userSettings.UiTheme);
	}

	public void set_ui_theme(string themeId)
	{
		EnsureBackendInitialized();
		string norm = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(themeId);
		bool wasDifferent = !string.Equals(EgoPro.GodotBridge.UI.EgoProThemes.ActiveId, norm, StringComparison.OrdinalIgnoreCase);
		_userSettings.UiTheme = norm;
		EgoPro.GodotBridge.UI.EgoProThemes.SetActive(norm, showToast: wasDifferent, persist: false);
		SaveUserSettingsSafe();
	}

	public void set_confirm_hold_pause(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.ConfirmHoldPause = enabled;
		SaveUserSettingsSafe();
	}

	public Godot.Collections.Dictionary get_card_detail(int code)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.GetCardDetail(code));
	}

	public void start_duel(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;

		string playerName = ReadString(options, "player_name", EraGenderRules.DefaultPlayerName);
		string playerGenderRaw = ReadString(options, "player_gender", EraGenderRules.DefaultPlayerGender.ToKey());
		EraGender playerGender = EraGenderRules.Parse(playerGenderRaw, EraGenderRules.DefaultPlayerGender);
		string playerDeckId = ReadString(options, "player_deck_id", "");
		string botDeckId = ReadString(options, "bot_deck_id", "");
		string opponentName = ReadString(options, "opponent_name", "雷欧 (WindBot)");
		string chainMode = ReadString(options, "chain_mode", "auto");
		bool spectate = ReadBool(options, "spectate", false) || ReadBool(options, "ai_vs_ai_spectate", false);
		bool enableInteractiveVn = ReadBool(options, "enable_interactive_vn", true);
		int turnTimerSeconds = ReadInt(options, "turn_timer_seconds", svc.TurnTimerSeconds);
		bool isTag = options.ContainsKey("is_tag") ? ReadBool(options, "is_tag", svc.IsTagMode) : svc.IsTagMode;
		bool isMatch = !isTag && (options.ContainsKey("is_match") ? ReadBool(options, "is_match", svc.IsMatchMode) : svc.IsMatchMode);
		string partnerDeckId = ReadString(options, "partner_deck_id", "");
		string partnerName = ReadString(options, "partner_name", "搭档 · 艾莉娅");
		string opponent2DeckId = ReadString(options, "opponent2_deck_id", "");
		string opponent2Name = ReadString(options, "opponent2_name", "凯尔 (WindBot)");
		string ocgEngine = ReadString(options, "ocg_engine", svc.OcgEngine);

		var req = new StartDuelRequest(
			PlayerName: playerName,
			PlayerDeckId: string.IsNullOrWhiteSpace(playerDeckId) ? null : playerDeckId,
			BotDeckId: string.IsNullOrWhiteSpace(botDeckId) ? null : botDeckId,
			OpponentName: opponentName,
			ChainMode: chainMode,
			AiVsAiSpectate: spectate,
			EnableInteractiveVn: enableInteractiveVn,
			PlayerGender: playerGender,
			TurnTimerSeconds: Math.Clamp(turnTimerSeconds, 0, 3600),
			IsTag: isTag,
			PartnerDeckId: string.IsNullOrWhiteSpace(partnerDeckId) ? null : partnerDeckId,
			PartnerName: partnerName,
			Opponent2DeckId: string.IsNullOrWhiteSpace(opponent2DeckId) ? null : opponent2DeckId,
			Opponent2Name: opponent2Name,
			OcgEngine: string.IsNullOrWhiteSpace(ocgEngine) ? null : ocgEngine,
			IsMatch: isMatch);

		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDuelAsync(req).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] Failed to start duel: {ex}");
				Callable.From(() =>
				{
					var errDict = new Godot.Collections.Dictionary
					{
						["message"] = ex.GetBaseException().Message,
						["detail"] = ex.ToString(),
					};
					EmitSignal(SignalName.SystemEventEmitted, "duel_start_failed", errDict);
				}).CallDeferred();
			}
		});
	}

	public void StageSolitaireDeck(YGOProSharp.Core.YdkDeckData? deck)
	{
		_stagedSolitaireDeck = deck;
	}

	public void clear_staged_solitaire_deck()
	{
		_stagedSolitaireDeck = null;
	}

	public void start_solitaire_hand_test(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;

		string playerName = ReadString(options, "player_name", EraGenderRules.DefaultPlayerName);
		string playerGenderRaw = ReadString(options, "player_gender", EraGenderRules.DefaultPlayerGender.ToKey());
		EraGender playerGender = EraGenderRules.Parse(playerGenderRaw, EraGenderRules.DefaultPlayerGender);
		string playerDeckId = ReadString(options, "player_deck_id", "");
		bool noShuffle = ReadBool(options, "no_shuffle_deck", false);
		int startHand = Math.Clamp(ReadInt(options, "start_hand", 5), 1, 15);
		int startLp = Math.Clamp(ReadInt(options, "start_lp", 8000), 1000, 99999);
		bool goFirst = ReadBool(options, "solitaire_go_first", true);
		string ocgEngine = ReadString(options, "ocg_engine", svc.OcgEngine);

		var req = new StartDuelRequest(
			PlayerName: playerName,
			PlayerDeckId: string.IsNullOrWhiteSpace(playerDeckId) ? null : playerDeckId,
			ChainMode: "auto",
			AiVsAiSpectate: false,
			EnableInteractiveVn: false,
			PlayerGender: playerGender,
			TurnTimerSeconds: 0,
			IsTag: false,
			OcgEngine: string.IsNullOrWhiteSpace(ocgEngine) ? null : ocgEngine,
			SolitaireHandTest: true,
			NoShuffleDeck: noShuffle,
			StartHand: startHand,
			StartLp: startLp,
			SolitaireGoFirst: goFirst,
			InlinePlayerDeck: _stagedSolitaireDeck);

		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDuelAsync(req).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] Failed to start solitaire hand test: {ex}");
				Callable.From(() =>
				{
					var errDict = new Godot.Collections.Dictionary
					{
						["message"] = ex.GetBaseException().Message,
						["detail"] = ex.ToString(),
					};
					EmitSignal(SignalName.SystemEventEmitted, "duel_start_failed", errDict);
				}).CallDeferred();
			}
		});
	}

	public void submit_duel_response(int promptId, Godot.Collections.Dictionary response)
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		int? actionIndex = null;
		if (response.ContainsKey("action_index"))
		{
			Variant v = response["action_index"];
			if (v.VariantType != Variant.Type.Nil)
				actionIndex = v.AsInt32();
		}

		List<int>? multiIndices = null;
		if (response.ContainsKey("indices") && response["indices"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = response["indices"].AsGodotArray();
			multiIndices = new List<int>(arr.Count);
			foreach (Variant item in arr)
				multiIndices.Add(item.AsInt32());
		}

		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, actionIndex, multiIndices).ConfigureAwait(false);
		});
	}

	public void submit_duel_action(int promptId, int actionIndex)
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, actionIndex, null).ConfigureAwait(false);
		});
	}

	public void submit_duel_multi_action(int promptId, Godot.Collections.Array indices)
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		var list = new List<int>(indices.Count);
		foreach (Variant item in indices)
			list.Add(item.AsInt32());

		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, null, list).ConfigureAwait(false);
		});
	}

	public void auto_step_duel()
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.AutoStepCurrentPromptAsync().ConfigureAwait(false));
	}

	public void set_chain_mode(string mode)
	{
		_service?.SetChainMode(mode);
	}

	public void surrender_duel()
	{
		_service?.Surrender();
	}

	public void stop_duel()
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.StopDuelAsync().ConfigureAwait(false));
	}

	public void ack_duel_presentation(int seqId)
	{
		if (seqId > _lastAckSeqId)
			_lastAckSeqId = seqId;
		_service?.AckPresentationSeq(seqId);
	}

	public Godot.Collections.Array search_announce_cards(string query, int limit = 48)
	{
		EnsureBackendInitialized();
		var arr = new Godot.Collections.Array();
		List<object?> results = _service!.SearchAnnounceableCards(query, limit);
		foreach (object? item in results)
		{
			if (item is IReadOnlyDictionary<string, object?> dict)
				arr.Add(ToGodotDict(dict));
		}
		return arr;
	}

	public void trigger_era_talk(string eventName = "duel_talk")
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName;
		_ = Task.Run(async () =>
		{
			try
			{
				await svc.TriggerInteractiveVnAsync(ev).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] TriggerInteractiveVn failed: {ex}");
			}
		});
	}

	public void trigger_era_story_preview(string eventName, int selfLp = 8000, int turn = 1)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName.Trim();
		var simCtx = new DuelEraContext(
			Turn: Math.Max(1, turn),
			SelfLp: Math.Clamp(selfLp, 100, 99999),
			OppLp: 6800,
			Phase: "Main1",
			HandCount: 5,
			TalkCount: 1);

		_ = Task.Run(async () =>
		{
			try
			{
				bool played = await svc.TriggerInteractiveVnWithContextAsync(ev, simCtx).ConfigureAwait(false);
				if (!played)
				{
					Callable.From(() =>
					{
						if (_exitingTree) return;
						EmitSignal(SignalName.SystemEventEmitted, "story_playtest_empty", new Godot.Collections.Dictionary
						{
							["event"] = ev,
							["message"] = $"未在已加载的 EraScript 中找到可播放的 @EVENT(\"{ev}\") 事件（请先保存剧本并确认无语法错误）。",
						});
					}).CallDeferred();
				}
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] trigger_era_story_preview failed: {ex}");
				Callable.From(() =>
				{
					if (_exitingTree) return;
					EmitSignal(SignalName.SystemEventEmitted, "story_playtest_empty", new Godot.Collections.Dictionary
					{
						["event"] = ev,
						["message"] = $"剧情试玩执行异常：{ex.GetBaseException().Message}",
					});
				}).CallDeferred();
			}
		});
	}

	public void advance_era_vn()
	{
		_service?.AdvanceEraVn();
	}

	public void submit_era_vn_choice(string choiceId)
	{
		_service?.SubmitEraVnChoice(choiceId);
	}

	public void skip_era_vn()
	{
		_service?.SkipEraVn();
	}

	public void dispatch_system_command(string action, Godot.Collections.Dictionary args)
	{
		switch (action)
		{
			case "start_duel":
				start_duel(args);
				break;
			case "surrender":
				surrender_duel();
				break;
			case "stop_duel":
				stop_duel();
				break;
			case "auto_step":
				auto_step_duel();
				break;
			case "set_chain_mode":
				set_chain_mode(ReadString(args, "mode", "auto"));
				break;
		}
	}

	public void set_player_gender(string genderKey)
	{
		EnsureBackendInitialized();
		EraGender parsed = EraGenderRules.Parse(genderKey, EraGenderRules.DefaultPlayerGender);
		_service!.SetPlayerProfile(_service.PlayerProfile.Name, parsed);
		_userSettings.PlayerGender = parsed.ToKey();
		SaveUserSettingsSafe();
	}

	public void set_turn_timer_seconds(int seconds)
	{
		EnsureBackendInitialized();
		int clamped = Math.Clamp(seconds, 0, 3600);
		_service!.SetTurnTimerSeconds(clamped);
		_userSettings.TurnTimerSeconds = clamped;
		SaveUserSettingsSafe();
	}

	public void set_duel_mode(string mode)
	{
		EnsureBackendInitialized();
		string norm = (mode ?? "").Trim().ToLowerInvariant();
		bool isTag = norm is "tag_2v2" or "2v2" or "tag";
		bool isMatch = !isTag && norm is "match_bo3" or "match" or "bo3";
		if (isMatch)
		{
			_service!.SetMatchMode(true);
			_userSettings.DuelMode = "match_bo3";
		}
		else
		{
			_service!.SetMatchMode(false);
			_service!.SetDuelMode(isTag);
			_userSettings.DuelMode = isTag ? "tag_2v2" : "single_1v1";
		}
		SaveUserSettingsSafe();
	}

	public void set_ocg_engine(string engine)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeOcgEngine(engine);
		_service!.SetOcgEngine(norm);
		_userSettings.OcgEngine = norm;
		SaveUserSettingsSafe();
	}

	public string get_ocg_engine()
	{
		EnsureBackendInitialized();
		return _service!.OcgEngine;
	}

	public void set_avatar_path(string slot, string filePath)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		string clean = string.IsNullOrWhiteSpace(filePath) ? "" : filePath.Trim();
		if (clean.Length > 0 && !System.IO.File.Exists(clean))
			return;

		// Android 沙箱持久化：将外部选择的头像拷贝至应用专属 avatars/ 目录，避免系统重启后临时 URI 权限失效
		if (clean.Length > 0 && _workspace is not null &&
			(OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				string avatarsDir = System.IO.Path.Combine(_workspace.GameRoot, "avatars");
				System.IO.Directory.CreateDirectory(avatarsDir);
				string ext = System.IO.Path.GetExtension(clean);
				if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
				string dst = System.IO.Path.Combine(avatarsDir, norm + ext);
				if (!string.Equals(System.IO.Path.GetFullPath(clean), System.IO.Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
					System.IO.File.Copy(clean, dst, overwrite: true);
				clean = dst;
			}
			catch { }
		}

		_service!.SetAvatarPath(norm, clean, emitEvent: true);
		AssignUserAvatarPath(norm, clean);
		SaveUserSettingsSafe();
	}

	public void clear_avatar_path(string slot)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		_service!.SetAvatarPath(norm, "", emitEvent: true);
		AssignUserAvatarPath(norm, "");
		SaveUserSettingsSafe();
	}

	public void pick_avatar_file_async(string slot)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		string existing = _service!.GetAvatarPath(norm);
		string startDir = !string.IsNullOrWhiteSpace(existing) && System.IO.File.Exists(existing)
			? (System.IO.Path.GetDirectoryName(existing) ?? _workspace!.GameRoot)
			: _workspace!.GameRoot;

		string slotLabel = norm switch
		{
			"partner" => "搭档头像",
			"opp1" => "对手1头像",
			"opp2" => "对手2头像",
			_ => "玩家头像",
		};
		string[] filters = ["*.png,*.jpg,*.jpeg,*.webp ; 头像图片 (*.png, *.jpg, *.webp)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				$"选择自定义{slotLabel}（支持 PNG / JPG / WEBP）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedAvatarFile, norm, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			$"选择自定义{slotLabel}",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedAvatarFile(norm, path));
	}

	private void OnPickedAvatarFile(string slot, string filePath) => set_avatar_path(slot, filePath);

	private void AssignUserAvatarPath(string normSlot, string path)
	{
		switch (normSlot)
		{
			case "partner": _userSettings.PartnerAvatarPath = path; break;
			case "opp1": _userSettings.Opponent1AvatarPath = path; break;
			case "opp2": _userSettings.Opponent2AvatarPath = path; break;
			default: _userSettings.PlayerAvatarPath = path; break;
		}
	}

	public Godot.Collections.Dictionary get_workspace_info()
	{
		EnsureBackendInitialized();
		EgoProWorkspaceLocator ws = _workspace!;
		DuelBackendService svc = _service!;
		var mounted = new Godot.Collections.Array();
		foreach (string p in _mountedPckPaths.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase))
			mounted.Add(p);
		var locales = new Godot.Collections.Array();
		foreach (string loc in svc.Localization.GetAvailableLocales())
			locales.Add(loc);

		return new Godot.Collections.Dictionary
		{
			["game_root"] = ws.GameRoot,
			["scripts_root"] = ws.ScriptsRoot,
			["data_root"] = ws.DataRoot,
			["localization_root"] = ws.LocalizationRoot,
			["package_root"] = ws.PackageRoot,
			["mods_root"] = ws.ModsRoot,
			["content_root"] = ws.ContentRoot,
			["saves_root"] = ws.SavesRoot,
			["external_data_root"] = ws.ExternalDataRoot,
			["entry_kojo"] = ws.ResolveEntryKojoPath(),
			["title"] = ws.Manifest.Title,
			["version"] = ws.Manifest.Version,
			["author"] = ws.Manifest.Author,
			["package_mode"] = ws.Manifest.PackageMode,
			["resolution_source"] = ws.ResolutionSource,
			["hot_reload_enabled"] = svc.IsHotReloadEnabled,
			["hot_reload_count"] = svc.HotReloadCount,
			["locale"] = svc.ActiveLocale,
			["available_locales"] = locales,
			["scripts_count"] = ws.EnumerateEraScriptFiles().Count,
			["data_count"] = ws.EnumerateDataFiles().Count,
			["localization_count"] = svc.Localization.LoadedSourceCount,
			["localization_zip_count"] = svc.Localization.ZipPackCount,
			["localization_entries_count"] = svc.Localization.TotalEntryCount,
			["package_count"] = ws.EnumeratePackagePckFiles().Count,
			["mods_count"] = ws.EnumerateModDirectories().Count,
			["mounted_packages"] = mounted,
		};
	}

	public Godot.Collections.Dictionary reload_external_project()
	{
		EnsureBackendInitialized();
		int newlyMounted = _workspace is not null ? MountWorkspacePackages(_workspace) : 0;
		ExternalProjectReloadResult res = _service!.TriggerHotReloadNow();
		return new Godot.Collections.Dictionary
		{
			["success"] = res.Success,
			["reload_count"] = res.ReloadNumber,
			["scripts_count"] = res.ScriptsCount,
			["data_count"] = res.DataCount,
			["localization_count"] = res.LocalizationCount,
			["localization_zip_count"] = res.LocalizationZipCount,
			["localization_entries_count"] = res.LocalizationEntryCount,
			["package_count"] = res.PackageCount,
			["mods_count"] = res.ModsCount,
			["mounted_new_packages"] = newlyMounted,
			["error"] = res.ErrorMessage,
		};
	}

	public void set_hot_reload_enabled(bool enabled)
	{
		EnsureBackendInitialized();
		_service!.SetHotReloadEnabled(enabled);
	}

	public string set_locale(string locale)
	{
		EnsureBackendInitialized();
		_service!.SetLocale(locale);
		_userSettings.Locale = _service.ActiveLocale;
		SaveUserSettingsSafe();
		return _service.ActiveLocale;
	}

	// ---------------- BYOD MDPro3 / YGOPro / YGOMobile 外部素材导入与持久化设置 ----------------

	private static bool IsAndroidPlatform() =>
		OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase);

	private static bool HasAndroidAllFilesAccess()
	{
		if (!IsAndroidPlatform())
			return true;

		bool knownApi = TryGetAndroidApiLevel(out int apiLevel);
		bool isApi30Plus = !knownApi || apiLevel >= 30;

		try
		{
			// Godot 4.7.2 PermissionsUtil.getGrantedPermissions(context) 内部直接查询：
			// - API >= 30: Environment.isExternalStorageManager() -> 返回 "android.permission.MANAGE_EXTERNAL_STORAGE"
			// - API <  30: ContextCompat.checkSelfPermission(READ_EXTERNAL_STORAGE)
			// 绝对不以 Directory.Exists / File.Exists / pics 目录列举作假阳性兜底。
			string[] granted = OS.GetGrantedPermissions();
			if (isApi30Plus)
			{
				return granted.Any(static p =>
					p.Equals("android.permission.MANAGE_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase) ||
					p.EndsWith(".MANAGE_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase));
			}

			return granted.Any(static p =>
				p.Equals("android.permission.READ_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase) ||
				p.EndsWith(".READ_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase));
		}
		catch (Exception ex)
		{
			GD.PushWarning($"[BackendBridge] OS.GetGrantedPermissions() failed: {ex.Message}");
		}

		// 仅当 GetGrantedPermissions() 异常时才验证能否真正 open+read 非媒体核心文件
		string[] strictFiles =
		[
			"/storage/emulated/0/YGOMobile/cards.cdb",
			"/storage/emulated/0/YGOMobile/pics.zip",
			"/storage/emulated/0/ygocore/cards.cdb",
			"/storage/emulated/0/YGOPro/cards.cdb",
			"/storage/emulated/0/MDPro3/Data/locales/zh-CN/cards.cdb",
			"/storage/emulated/0/EgoPro/external_data/cards.cdb",
		];
		foreach (string file in strictFiles)
		{
			if (ExternalDataMount.CanOpenFileForRead(file))
				return true;
		}

		return false;
	}

	private static bool TryGetAndroidApiLevel(out int apiLevel)
	{
		apiLevel = 0;
		if (!IsAndroidPlatform())
			return false;
		try
		{
			string ver = OS.GetVersion();
			if (string.IsNullOrWhiteSpace(ver))
				return false;
			int dot = ver.IndexOf('.');
			string head = dot > 0 ? ver[..dot] : ver;
			if (int.TryParse(head, out int major))
			{
				// Godot OS.GetVersion() 在 Android 返回 Android 版本号（如 "13" / "14"）或 API 级别（如 "33"）
				apiLevel = major >= 21 ? major : major switch
				{
					>= 15 => 35,
					14 => 34,
					13 => 33,
					12 => 31,
					11 => 30,
					10 => 29,
					9 => 28,
					8 => 26,
					7 => 24,
					_ => 30,
				};
				return true;
			}
		}
		catch { }
		return false;
	}

	/// <summary>
	/// 统一触发 Android 外部存储授权请求：
	/// - Android 11+ (API 30+) 调用 <c>OS.RequestPermission("android.permission.MANAGE_EXTERNAL_STORAGE")</c>
	///   经 Godot <c>PermissionsUtil</c> 直接启动系统「所有文件访问权限 (EgoPro)」设置页；
	/// - Android 10 及以下 (API &lt; 30) 调用 <c>OS.RequestPermissions()</c> 弹出标准存储权限对话框（与 gEmuera 对齐）。
	/// 返回 <c>true</c> 表示当前已具备访问权限，无需再等待系统页返回。
	/// </summary>
	private static bool RequestAndroidStoragePermissionCore(string reason = "manual")
	{
		if (!IsAndroidPlatform())
			return true;

		bool knownApi = TryGetAndroidApiLevel(out int apiLevel);
		bool isApi30Plus = !knownApi || apiLevel >= 30;
		if (HasAndroidAllFilesAccess())
		{
			GD.Print($"[BackendBridge] Android storage permission already granted (reason={reason}, api={apiLevel}).");
			return true;
		}

		bool skippedOrAlreadyGranted = false;
		if (isApi30Plus)
		{
			try
			{
				skippedOrAlreadyGranted = OS.RequestPermission("android.permission.MANAGE_EXTERNAL_STORAGE");
				GD.Print($"[BackendBridge] OS.RequestPermission(MANAGE_EXTERNAL_STORAGE) => {skippedOrAlreadyGranted} (reason={reason}, api={apiLevel})");
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] RequestPermission(MANAGE_EXTERNAL_STORAGE) failed: {ex.Message}");
				skippedOrAlreadyGranted = true;
			}
		}

		// 在 Android 10 (API 29) 及以下，或 MANAGE_EXTERNAL_STORAGE 被跳过但仍无访问权限时，触发标准运行时权限弹窗（参考 gEmuera）
		if ((!isApi30Plus || skippedOrAlreadyGranted) && !HasAndroidAllFilesAccess())
		{
			try
			{
				bool allGranted = OS.RequestPermissions();
				GD.Print($"[BackendBridge] OS.RequestPermissions() fallback => {allGranted} (reason={reason}, api={apiLevel})");
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] RequestPermissions() fallback failed: {ex.Message}");
			}
		}

		return HasAndroidAllFilesAccess();
	}

	public bool is_android_platform() => IsAndroidPlatform();

	public bool has_android_all_files_access() => HasAndroidAllFilesAccess();

	public bool needs_android_storage_permission()
	{
		EnsureBackendInitialized();
		return IsAndroidPlatform() && !HasAndroidAllFilesAccess();
	}

	public bool should_request_android_storage_permission_on_startup()
	{
		EnsureBackendInitialized();
		if (!IsAndroidPlatform())
			return false;
		if (_androidStartupPermissionPromptedThisSession)
			return false;
		if (_userSettings.DisableAutoDetectExternalData)
			return false;
		return !HasAndroidAllFilesAccess();
	}

	public Godot.Collections.Dictionary request_android_storage_permission_on_startup()
	{
		EnsureBackendInitialized();
		_androidStartupPermissionPromptedThisSession = true;
		return RequestAndroidStoragePermissionWithPayload("startup");
	}

	public Godot.Collections.Dictionary request_android_storage_permission_now()
	{
		EnsureBackendInitialized();
		_androidStartupPermissionPromptedThisSession = true;
		return RequestAndroidStoragePermissionWithPayload("user_modal_tap");
	}

	private Godot.Collections.Dictionary RequestAndroidStoragePermissionWithPayload(string reason)
	{
		if (!IsAndroidPlatform())
		{
			return new Godot.Collections.Dictionary
			{
				["requested"] = false,
				["already_granted"] = true,
				["needs_permission"] = false,
			};
		}

		_userSettings.AndroidStoragePermissionPrompted = true;
		SaveUserSettingsSafe();

		bool granted = RequestAndroidStoragePermissionCore(reason);
		if (granted)
		{
			// 权限已具备，立刻在后台触发一次扫描
			reload_external_data();
			return new Godot.Collections.Dictionary
			{
				["requested"] = false,
				["already_granted"] = true,
				["needs_permission"] = false,
				["message"] = "已获得「所有文件访问权限」，正在后台加载 /storage/emulated/0/YGOMobile...",
			};
		}

		const string msg = "请在弹出的系统页开启「允许管理所有文件」（若未自动跳转：设置 → 应用 → EgoPro → 权限 → 所有文件访问），开启后返回本应用将自动加载 YGOMobile！";
		var payload = new Godot.Collections.Dictionary
		{
			["requested"] = true,
			["already_granted"] = false,
			["needs_permission"] = true,
			["message"] = msg,
		};
		EmitSignal(SignalName.SystemEventEmitted, "external_data_error", payload);
		return payload;
	}

	public bool has_external_data_mounted()
	{
		EnsureBackendInitialized();
		return _service!.Mount.HasExternalData;
	}

	public bool is_external_data_loading() => Volatile.Read(ref _externalReloadInFlight) != 0;

	public Godot.Collections.Dictionary scan_or_authorize_mobile_external_data()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			bool alreadyGranted = RequestAndroidStoragePermissionCore();

			if (!alreadyGranted && !HasAndroidAllFilesAccess())
			{
				const string msg = "请在弹出的系统页开启「允许管理所有文件」，切回 EgoPro 后将自动后台加载 /storage/emulated/0/YGOMobile！";
				var waitPayload = new Godot.Collections.Dictionary
				{
					["success"] = false,
					["needs_permission"] = true,
					["message"] = msg,
				};
				EmitSignal(SignalName.SystemEventEmitted, "external_data_error", waitPayload);
				return waitPayload;
			}
		}

		_userSettings.DisableAutoDetectExternalData = false;
		if (!string.IsNullOrWhiteSpace(_userSettings.ExternalDataRoot) &&
			(!System.IO.Directory.Exists(_userSettings.ExternalDataRoot) || !ExternalDataMount.HasReadablePayload(_userSettings.ExternalDataRoot)))
		{
			_userSettings.ExternalDataRoot = "";
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: IsAndroidPlatform()
				? "正在后台扫描 /storage/emulated/0/YGOMobile 卡库与卡图，请稍候..."
				: "正在后台扫描外部 MDPro3 / YGOPro / YGOMobile 卡库...",
			onBuilt: svc =>
			{
				if (svc.Mount.HasExternalData)
				{
					string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
					string okMsg = $"已挂载 {svc.Mount.DetectedClientKind}（{svc.Mount.MountedRoot} · {svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
					return (true, okMsg, true);
				}

				string failMsg = IsAndroidPlatform()
					? "未在 /storage/emulated/0/YGOMobile 等常用路径找到可读的 cards.cdb / pics.zip（请确认已授予「所有文件访问权限」或手动选择目录）"
					: "未自动检测到外部 MDPro3 / YGOPro / YGOMobile 目录，请点击「选择目录」手动指定。";
				return (false, failMsg, false);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台加载外部卡库..." : "已有外部卡库扫描任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary set_external_data_root(string folderPath)
	{
		EnsureBackendInitialized();
		string normalizedPath = ExternalDataMount.NormalizeSelectedRoot(folderPath ?? "");
		if (IsAndroidPlatform() &&
			!string.IsNullOrWhiteSpace(normalizedPath) &&
			System.IO.Directory.Exists(normalizedPath) &&
			!ExternalDataMount.HasReadablePayload(normalizedPath))
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			RequestAndroidStoragePermissionCore();

			var permErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["needs_permission"] = true,
				["path"] = normalizedPath,
				["message"] = $"Android 未授予「所有文件访问权限」，无法读取 {normalizedPath} 内的 cards.cdb / pics.zip。请在系统权限页开启后返回重试！",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", permErr);
			return permErr;
		}

		if (string.IsNullOrWhiteSpace(normalizedPath) || !System.IO.Directory.Exists(normalizedPath))
		{
			var missErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = folderPath ?? "",
				["message"] = $"目录不存在：{normalizedPath}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", missErr);
			return missErr;
		}

		if (!ExternalDataMount.LooksLikeCardDataDir(normalizedPath))
		{
			var invalidErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = folderPath ?? "",
				["message"] = "该目录中未检测到 YGOMobile / MDPro3 / YGOPro 结构（cards.cdb、pics.zip、scripts/、Data/、expansions/）。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", invalidErr);
			return invalidErr;
		}

		_userSettings.ExternalDataRoot = normalizedPath;
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台加载外部目录：{normalizedPath}...",
			onBuilt: svc =>
			{
				string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
				string summary = $"已挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
				return (true, summary, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台挂载外部目录..." : "已有外部卡库加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary clear_external_data_root()
	{
		EnsureBackendInitialized();
		_userSettings.ExternalDataRoot = "";
		_userSettings.DisableAutoDetectExternalData = true;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在切换回内置 100% 原创星光卡包...",
			onBuilt: _ => (true, "已切换回内置 100% 原创星光卡包（已卸载外部卡库）", true));

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在切换内置卡包..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary reload_external_data()
	{
		EnsureBackendInitialized();
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		bool prevHasExt = _service?.Mount.HasExternalData ?? false;
		string prevRoot = _service?.Mount.MountedRoot ?? "";

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在后台重新扫描外部卡库与卡图...",
			onBuilt: svc =>
			{
				bool changed = svc.Mount.HasExternalData != prevHasExt ||
					!string.Equals(svc.Mount.MountedRoot ?? "", prevRoot, StringComparison.OrdinalIgnoreCase);
				if (svc.Mount.HasExternalData)
				{
					string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
					return (true, $"已挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {svc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}", true);
				}

				string msg = IsAndroidPlatform() && !HasAndroidAllFilesAccess()
					? "Android 尚未授予「所有文件访问权限」，请点「一键读取 YGOMobile / 授权存储」开启权限"
					: "重新扫描完成：当前使用内置 100% 原创星光卡包";
				return (true, msg, changed);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台重新扫描..." : "已有扫描任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary import_external_archive(string archivePath)
	{
		EnsureBackendInitialized();
		string resolvedArchive = ExternalDataMount.TryConvertAndroidContentUriToPath(archivePath ?? "");
		if (string.IsNullOrWhiteSpace(resolvedArchive) || !System.IO.File.Exists(resolvedArchive))
		{
			var errPayload = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = archivePath ?? "",
				["message"] = $"卡包文件不存在：{resolvedArchive}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", errPayload);
			return errPayload;
		}

		string targetExternalRoot = _workspace!.ExternalDataRoot;
		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台导入扩展卡包：{System.IO.Path.GetFileName(resolvedArchive)}...",
			preBuildAction: () =>
			{
				ExternalArchiveImportResult res = ExternalDataMount.ImportExternalArchive(resolvedArchive, targetExternalRoot);
				return res.Success ? (true, res.Message) : (false, res.Message);
			},
			onBuilt: (_, preMsg) => (true, string.IsNullOrWhiteSpace(preMsg) ? "已导入扩展包" : preMsg, true),
			enableAutoDetectAfterPreBuild: true);

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在后台导入扩展包..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public void pick_external_data_folder_async()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			_userSettings.AndroidStoragePermissionPrompted = true;
			SaveUserSettingsSafe();
			if (!RequestAndroidStoragePermissionCore())
			{
				var permHint = new Godot.Collections.Dictionary
				{
					["success"] = false,
					["needs_permission"] = true,
					["message"] = "请先在系统页开启「允许管理所有文件」，返回后将自动读取 /storage/emulated/0/YGOMobile 或再选目录！",
				};
				EmitSignal(SignalName.SystemEventEmitted, "external_data_error", permHint);
				return;
			}
		}

		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: (IsAndroidPlatform()
				? (System.IO.Directory.Exists("/storage/emulated/0/YGOMobile") ? "/storage/emulated/0/YGOMobile" : "/storage/emulated/0")
				: _workspace!.GameRoot);

		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"选择本机 YGOMobile / MDPro3 / YGOPro 目录（只读挂载，绝不修改原目录）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenDir,
				[],
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalDataFolder, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"选择本机 YGOMobile / MDPro3 / YGOPro 目录",
			startDir,
			FileDialog.FileModeEnum.OpenDir,
			[],
			path => OnPickedExternalDataFolder(path));
	}

	public void pick_external_archive_file_async()
	{
		EnsureBackendInitialized();
		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: _workspace!.GameRoot;

		string[] filters = ["*.ypk,*.zip ; YGOPro / MDPro3 扩展卡包 (*.ypk, *.zip)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"导入 YGOPro / MDPro3 扩展卡包 (.ypk / .zip)",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalArchiveFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"导入 YGOPro / MDPro3 扩展卡包 (.ypk / .zip)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedExternalArchiveFile(path));
	}

	private void OnPickedExternalDataFolder(string folderPath) => set_external_data_root(folderPath);
	private void OnPickedExternalArchiveFile(string archivePath) => import_external_archive(archivePath);

	private void ShowFallbackFileDialog(
		string title,
		string startDir,
		FileDialog.FileModeEnum mode,
		string[] filters,
		Action<string> onSelected)
	{
		var dlg = new FileDialog
		{
			Title = title,
			Access = FileDialog.AccessEnum.Filesystem,
			FileMode = mode,
			CurrentDir = startDir,
			Filters = filters,
		};
		if (mode == FileDialog.FileModeEnum.OpenDir)
		{
			dlg.DirSelected += dir =>
			{
				dlg.QueueFree();
				onSelected(dir);
			};
		}
		else
		{
			dlg.FileSelected += file =>
			{
				dlg.QueueFree();
				onSelected(file);
			};
		}
		dlg.Canceled += () => dlg.QueueFree();
		GetTree().Root.AddChild(dlg);
		dlg.PopupCentered(new Vector2I(780, 520));
	}

	private Godot.Collections.Dictionary BuildExternalMountEventPayload(string message, bool restartDuel = false)
	{
		DuelBackendService svc = _service!;
		return new Godot.Collections.Dictionary
		{
			["success"] = true,
			["has_external_data"] = svc.Mount.HasExternalData,
			["mounted_root"] = svc.Mount.MountedRoot ?? "",
			["external_client_kind"] = svc.Mount.DetectedClientKind,
			["external_load_warning"] = svc.ExternalLoadWarning,
			["total_card_count"] = svc.NamedCards.GetAllCards().Count,
			["card_back_path"] = svc.Mount.CardBackPath ?? "",
			["restart_duel"] = restartDuel,
			["message"] = message,
		};
	}

	private static void DisposeServiceInBackground(DuelBackendService? oldSvc)
	{
		if (oldSvc is null)
			return;

		_ = Task.Run(async () =>
		{
			try { await oldSvc.DisposeAsync().ConfigureAwait(false); }
			catch { }
		});
	}

	private bool StartAsyncExternalRebuild(
		string loadingMessage,
		Func<DuelBackendService, (bool Ok, string Message, bool RestartDuel)> onBuilt)
	{
		return StartAsyncExternalRebuild(
			loadingMessage,
			preBuildAction: null,
			onBuilt: (svc, _) => onBuilt(svc),
			enableAutoDetectAfterPreBuild: false);
	}

	private bool StartAsyncExternalRebuild(
		string loadingMessage,
		Func<(bool Ok, string Message)>? preBuildAction,
		Func<DuelBackendService, string, (bool Ok, string Message, bool RestartDuel)> onBuilt,
		bool enableAutoDetectAfterPreBuild)
	{
		if (_workspace is null || _exitingTree)
			return false;
		if (Interlocked.CompareExchange(ref _externalReloadInFlight, 1, 0) != 0)
			return false;

		EgoProWorkspaceLocator ws = _workspace;
		LauncherUserSettings settingsSnapshot = CloneUserSettings(_userSettings);

		EmitSignal(SignalName.SystemEventEmitted, "external_data_loading", new Godot.Collections.Dictionary
		{
			["message"] = loadingMessage,
		});

		_ = Task.Run(() =>
		{
			try
			{
				string preMsg = "";
				if (preBuildAction is not null)
				{
					(bool preOk, string msg) = preBuildAction();
					if (!preOk)
					{
						Callable.From(() =>
						{
							Interlocked.Exchange(ref _externalReloadInFlight, 0);
							if (_exitingTree) return;
							EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
							{
								["success"] = false,
								["message"] = msg,
							});
						}).CallDeferred();
						return;
					}
					preMsg = msg;
					if (enableAutoDetectAfterPreBuild)
						settingsSnapshot.DisableAutoDetectExternalData = false;
				}

				DuelBackendService newSvc = CreateConfiguredServiceForWorkspace(ws, settingsSnapshot, skipExternalMount: false);

				Callable.From(() =>
				{
					try
					{
						if (_exitingTree)
						{
							DisposeServiceInBackground(newSvc);
							return;
						}

						if (enableAutoDetectAfterPreBuild)
						{
							_userSettings.DisableAutoDetectExternalData = false;
							SaveUserSettingsSafe();
						}

						DuelBackendService? oldSvc = _service;
						_service = newSvc;
						DisposeServiceInBackground(oldSvc);

						(bool ok, string finalMsg, bool restartDuel) = onBuilt(newSvc, preMsg);
						if (ok)
						{
							Godot.Collections.Dictionary payload = BuildExternalMountEventPayload(finalMsg, restartDuel);
							EmitSignal(SignalName.SystemEventEmitted, "external_data_changed", payload);
						}
						else
						{
							EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
							{
								["success"] = false,
								["message"] = finalMsg,
							});
						}
					}
					finally
					{
						Interlocked.Exchange(ref _externalReloadInFlight, 0);
					}
				}).CallDeferred();
			}
			catch (Exception ex)
			{
				string errMsg = $"加载外部素材异常：{ex.GetBaseException().Message}";
				Callable.From(() =>
				{
					Interlocked.Exchange(ref _externalReloadInFlight, 0);
					if (_exitingTree) return;
					EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
					{
						["success"] = false,
						["message"] = errMsg,
					});
				}).CallDeferred();
			}
		});

		return true;
	}

	private void ScheduleAndroidDeferredAutoMount(EgoProWorkspaceLocator ws)
	{
		if (_androidDeferredMountScheduled || _exitingTree)
			return;
		// Android 尚未授予所有文件访问权限时，不要在启动期抢跑扫描共享存储目录，避免与权限弹窗/设置页竞态
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
			return;
		_androidDeferredMountScheduled = true;

		LauncherUserSettings settingsSnapshot = CloneUserSettings(_userSettings);
		if (settingsSnapshot.DisableAutoDetectExternalData && string.IsNullOrWhiteSpace(settingsSnapshot.ExternalDataRoot))
			return;

		_ = Task.Run(() =>
		{
			try
			{
				(string? explicitExt, bool allowAutoDetect, string? extraExpDir) = ResolveExternalMountInputs(ws, settingsSnapshot);
				if (!ExternalDataMount.HasReadableExternalCandidate(explicitExt, allowAutoDetect, extraExpDir))
					return;

				if (Interlocked.CompareExchange(ref _externalReloadInFlight, 1, 0) != 0)
					return;

				try
				{
					Callable.From(() =>
					{
						if (_exitingTree) return;
						EmitSignal(SignalName.SystemEventEmitted, "external_data_loading", new Godot.Collections.Dictionary
						{
							["message"] = "检测到本机 YGOMobile / 外部卡库，正在后台加载卡库与卡图...",
						});
					}).CallDeferred();

					DuelBackendService newSvc = CreateConfiguredServiceForWorkspace(ws, settingsSnapshot, skipExternalMount: false);

					Callable.From(() =>
					{
						try
						{
							if (_exitingTree)
							{
								DisposeServiceInBackground(newSvc);
								return;
							}

							if (!newSvc.Mount.HasExternalData)
							{
								DisposeServiceInBackground(newSvc);
								return;
							}

							DuelBackendService? oldSvc = _service;
							_service = newSvc;
							DisposeServiceInBackground(oldSvc);

							string warnSuffix = string.IsNullOrWhiteSpace(newSvc.ExternalLoadWarning) ? "" : $"（{newSvc.ExternalLoadWarning}）";
							string okMsg = $"已自动挂载 {newSvc.Mount.DetectedClientKind}（{newSvc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {newSvc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
							Godot.Collections.Dictionary payload = BuildExternalMountEventPayload(okMsg, restartDuel: true);
							EmitSignal(SignalName.SystemEventEmitted, "external_data_changed", payload);
						}
						finally
						{
							Interlocked.Exchange(ref _externalReloadInFlight, 0);
						}
					}).CallDeferred();
				}
				catch
				{
					Interlocked.Exchange(ref _externalReloadInFlight, 0);
				}
			}
			catch
			{
			}
		});
	}

	private static LauncherUserSettings CloneUserSettings(LauncherUserSettings src) => new()
	{
		ExternalDataRoot = src.ExternalDataRoot,
		DisableAutoDetectExternalData = src.DisableAutoDetectExternalData,
		AndroidStoragePermissionPrompted = src.AndroidStoragePermissionPrompted,
		Locale = src.Locale,
		PlayerName = src.PlayerName,
		PlayerGender = src.PlayerGender,
		TurnTimerSeconds = src.TurnTimerSeconds,
		DuelMode = src.DuelMode,
		OcgEngine = src.OcgEngine,
		PlayerAvatarPath = src.PlayerAvatarPath,
		PartnerAvatarPath = src.PartnerAvatarPath,
		Opponent1AvatarPath = src.Opponent1AvatarPath,
		Opponent2AvatarPath = src.Opponent2AvatarPath,
		SummonCutinMode = src.SummonCutinMode,
		SmartAutoSelect = src.SmartAutoSelect,
		AutoPlaceZone = src.AutoPlaceZone,
		UiFontScale = src.UiFontScale,
		ConfirmHoldPause = src.ConfirmHoldPause,
		SelectedPlayerDeckId = src.SelectedPlayerDeckId,
		SelectedBotDeckId = src.SelectedBotDeckId,
		SelectedPartnerDeckId = src.SelectedPartnerDeckId,
		SelectedOpp2DeckId = src.SelectedOpp2DeckId,
		ActiveBanlistId = src.ActiveBanlistId,
	};

	private void SaveUserSettingsSafe()
	{
		if (_workspace is null)
			return;
		try { _userSettings.Save(_workspace.SavesRoot); }
		catch { }
	}

	public string translate_key(string key, string fallback = "")
	{
		EnsureBackendInitialized();
		return _service!.Translate(key, string.IsNullOrEmpty(fallback) ? null : fallback);
	}

	public Godot.Collections.Dictionary export_localization_zip(string locale, string outputZipPath)
	{
		EnsureBackendInitialized();
		string targetZip = string.IsNullOrWhiteSpace(outputZipPath)
			? System.IO.Path.Combine(_workspace!.LocalizationRoot, $"{(string.IsNullOrWhiteSpace(locale) ? "all" : ExternalLocalizationManager.NormalizeLocale(locale))}-pack.zip")
			: outputZipPath;
		(bool ok, string outPath, int count, string msg) = ExternalLocalizationManager.ExportLocaleToZip(_workspace!.LocalizationRoot, locale, targetZip);
		if (ok)
			_service!.TriggerHotReloadNow();
		return new Godot.Collections.Dictionary
		{
			["success"] = ok,
			["output_path"] = outPath,
			["file_count"] = count,
			["message"] = msg,
		};
	}

	public Godot.Collections.Dictionary create_external_project(string targetDir, string title, string author, bool switchToProject = true)
	{
		if (string.IsNullOrWhiteSpace(targetDir))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "目标工程路径不能为空。",
			};
		}

		try
		{
			EgoProWorkspaceLocator created = EgoProWorkspaceLocator.CreateExternalProjectScaffold(targetDir, title, author);
			if (switchToProject)
				return switch_project_root(created.GameRoot);

			return new Godot.Collections.Dictionary
			{
				["success"] = true,
				["game_root"] = created.GameRoot,
				["message"] = $"已创建外部工程：{created.GameRoot}",
			};
		}
		catch (Exception ex)
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = ex.Message,
			};
		}
	}

	public Godot.Collections.Dictionary switch_project_root(string projectDir)
	{
		if (string.IsNullOrWhiteSpace(projectDir) || !System.IO.Directory.Exists(projectDir))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = $"目录不存在：{projectDir}",
			};
		}

		DuelBackendService? oldSvc = _service;
		_service = null;
		DisposeServiceInBackground(oldSvc);

		_workspace = EgoProWorkspaceLocator.Resolve(explicitProjectRoot: projectDir);
		InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: false);

		Godot.Collections.Dictionary info = get_workspace_info();
		info["success"] = true;
		return info;
	}

	public Godot.Collections.Dictionary deploy_game(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		string srcRoot = ReadString(options, "source_root", _workspace!.GameRoot);
		string outDir = ReadString(options, "output_dir", "");
		string title = ReadString(options, "title", _workspace.Manifest.Title);
		string version = ReadString(options, "version", _workspace.Manifest.Version);
		string author = ReadString(options, "author", _workspace.Manifest.Author);
		string exeName = ReadString(options, "exe_name", "EgoPro");
		string pkgMode = ReadString(options, "package_mode", "open_folder");
		string templateDir = ReadString(options, "runtime_template_dir", "");
		bool includeMods = ReadBool(options, "include_mods", true);
		bool includeByod = ReadBool(options, "include_byod", true);
		bool cleanOut = ReadBool(options, "clean_output", false);

		DeployGameResult res = GameDeployService.DeployGame(new DeployGameOptions(
			SourceProjectRoot: srcRoot,
			OutputDirectory: outDir,
			GameTitle: title,
			Version: version,
			Author: author,
			ExecutableBaseName: exeName,
			PackageMode: pkgMode,
			RuntimeTemplateDir: string.IsNullOrWhiteSpace(templateDir) ? null : templateDir,
			IncludeModsFolder: includeMods,
			IncludeByodPlaceholder: includeByod,
			CleanOutputBeforeCopy: cleanOut));

		var warns = new Godot.Collections.Array();
		foreach (string w in res.Warnings)
			warns.Add(w);

		return new Godot.Collections.Dictionary
		{
			["success"] = res.Success,
			["output_directory"] = res.OutputDirectory,
			["copied_content_files"] = res.CopiedContentFiles,
			["copied_mod_files"] = res.CopiedModFiles,
			["copied_runtime_files"] = res.CopiedRuntimeFiles,
			["has_executable_runtime"] = res.HasExecutableRuntime,
			["warnings"] = warns,
			["summary"] = res.Summary,
		};
	}

	private void EnsureBackendInitialized()
	{
		if (_service is not null)
			return;

		bool isMobile = OS.HasFeature("android") || OS.HasFeature("ios")
			|| string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(OS.GetName(), "iOS", StringComparison.OrdinalIgnoreCase);

		string? userDataDir = OS.GetUserDataDir();
		string? mobileDataRoot = isMobile ? userDataDir : null;
		string exeDir = isMobile
			? (mobileDataRoot ?? AppContext.BaseDirectory)
			: (System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? AppContext.BaseDirectory);
		string? godotRoot = (!isMobile && OS.HasFeature("editor")) ? ProjectSettings.GlobalizePath("res://") : null;
		string[] allArgs = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();

		_workspace = EgoProWorkspaceLocator.Resolve(
			explicitProjectRoot: null,
			executableDir: exeDir,
			godotProjectRoot: godotRoot,
			commandLineArgs: allArgs,
			mobileUserDataRoot: mobileDataRoot,
			desktopFallbackUserDataRoot: isMobile ? null : userDataDir);

		InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: IsAndroidPlatform());
	}

	private void InitializeServiceFromWorkspace(EgoProWorkspaceLocator ws, bool deferExternalMountOnAndroid = false)
	{
		MountWorkspacePackages(ws);
		ExtractBundledByodPackIfPresent(ws.ExternalDataRoot);
		_userSettings = LauncherUserSettings.Load(ws.SavesRoot);
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = tid =>
		{
			if (_exitingTree) return;
			_userSettings.UiTheme = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(tid);
			SaveUserSettingsSafe();
		};
		EgoPro.GodotBridge.UI.EgoProThemes.SetActive(_userSettings.UiTheme, showToast: false, persist: false);

		// Android 首次启动优先以内置原创卡包秒开（<50ms，零 FUSE / 209MB pics.zip / SQLite 主线程卡顿与 ANR），
		// 随后在后台线程静默探测 /storage/emulated/0/YGOMobile 与外部扩展包，就绪后无缝热切换并重启对局。
		try
		{
			_service = CreateConfiguredServiceForWorkspace(ws, _userSettings, skipExternalMount: deferExternalMountOnAndroid);
		}
		catch (Exception ex)
		{
			GD.PushError($"[BackendBridge] Failed to initialize backend service, falling back to clean built-in pack: {ex}");
			_service = new DuelBackendService(
				explicitExternalRoot: null,
				kojoFilePath: null,
				locale: "zh-CN",
				workspace: ws,
				allowAutoDetectExternal: false,
				extraExpansionsDir: null);
		}

		_service.Mount.ScanAdditionalSpineRoot(ws.GameRoot);
		_service.Mount.ScanAdditionalSpineRoot(ws.ExternalDataRoot);

		if (deferExternalMountOnAndroid)
			ScheduleAndroidDeferredAutoMount(ws);
	}

	private static (string? ExplicitExt, bool AllowAutoDetect, string? ExtraExpansionsDir) ResolveExternalMountInputs(
		EgoProWorkspaceLocator ws,
		LauncherUserSettings settings)
	{
		bool allowAutoDetect = !settings.DisableAutoDetectExternalData;
		string? explicitExt = null;
		if (!string.IsNullOrWhiteSpace(settings.ExternalDataRoot) &&
			System.IO.Directory.Exists(settings.ExternalDataRoot))
		{
			explicitExt = settings.ExternalDataRoot;
		}
		else if (allowAutoDetect &&
				 System.IO.Directory.Exists(ws.ExternalDataRoot) &&
				 ExternalDataMount.LooksLikeCardDataDir(ws.ExternalDataRoot) &&
				 ExternalDataMount.HasReadablePayload(ws.ExternalDataRoot))
		{
			explicitExt = ws.ExternalDataRoot;
		}

		string? extraExpansionsDir = allowAutoDetect
			? System.IO.Path.Combine(ws.ExternalDataRoot, "expansions")
			: null;

		return (explicitExt, allowAutoDetect, extraExpansionsDir);
	}

	private static DuelBackendService CreateConfiguredServiceForWorkspace(
		EgoProWorkspaceLocator ws,
		LauncherUserSettings settings,
		bool skipExternalMount)
	{
		// EgoPro 本体是中立启动器 / 规则模拟器：仅当挂载了外部 EraScript 项目（--project / EGOPRO_PROJECT_DIR / 同级绿包项目）
		// 或项目清单显式声明了 entry_kojo 时才加载外部剧本，不向启动器本体硬编码角色剧情。
		string? kojoPath = (ws.IsExternalProjectSource || !string.IsNullOrWhiteSpace(ws.Manifest.EntryKojo))
			? ws.ResolveEntryKojoPath()
			: null;

		string? explicitExt = null;
		bool allowAutoDetect = false;
		string? extraExpansionsDir = null;
		if (!skipExternalMount)
			(explicitExt, allowAutoDetect, extraExpansionsDir) = ResolveExternalMountInputs(ws, settings);

		string initLocale = !string.IsNullOrWhiteSpace(settings.Locale)
			? settings.Locale
			: (string.IsNullOrWhiteSpace(ws.Manifest.DefaultLocale) ? "zh-CN" : ws.Manifest.DefaultLocale);

		var svc = new DuelBackendService(
			explicitExternalRoot: explicitExt,
			kojoFilePath: kojoPath,
			locale: initLocale,
			workspace: ws,
			allowAutoDetectExternal: allowAutoDetect,
			extraExpansionsDir: extraExpansionsDir);

		EraGender savedGender = EraGenderRules.Parse(settings.PlayerGender, EraGenderRules.DefaultPlayerGender);
		string savedName = string.IsNullOrWhiteSpace(settings.PlayerName)
			? EraGenderRules.DefaultPlayerName
			: settings.PlayerName;
		svc.SetPlayerProfile(savedName, savedGender);
		svc.SetTurnTimerSeconds(settings.TurnTimerSeconds);
		if (string.Equals(settings.DuelMode, "match_bo3", StringComparison.OrdinalIgnoreCase))
			svc.SetMatchMode(true);
		else
			svc.SetDuelMode(string.Equals(settings.DuelMode, "tag_2v2", StringComparison.OrdinalIgnoreCase));
		svc.SetOcgEngine(settings.OcgEngine);
		svc.SetAvatarPath("player", settings.PlayerAvatarPath, emitEvent: false);
		svc.SetAvatarPath("partner", settings.PartnerAvatarPath, emitEvent: false);
		svc.SetAvatarPath("opp1", settings.Opponent1AvatarPath, emitEvent: false);
		svc.SetAvatarPath("opp2", settings.Opponent2AvatarPath, emitEvent: false);
		return svc;
	}

	private int MountWorkspacePackages(EgoProWorkspaceLocator ws)
	{
		if (Engine.IsEditorHint())
			return 0;

		int newlyMounted = 0;
		foreach (string pckPath in ws.EnumeratePackagePckFiles())
		{
			if (_mountedPckPaths.Contains(pckPath) || !System.IO.File.Exists(pckPath))
				continue;
			try
			{
				if (ProjectSettings.LoadResourcePack(pckPath, replaceFiles: true))
				{
					_mountedPckPaths.Add(pckPath);
					newlyMounted++;
				}
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to mount package .pck '{pckPath}': {ex.Message}");
			}
		}

		return newlyMounted;
	}

	/// <summary>
	/// 若发行包（主要为可选 BYOD 私有构建的 Android APK）内嵌了 <c>res://byod_pack/</c>，
	/// 首次启动时按 256 KiB 分块流式释放到开放目录 <c>external_data/</c>，
	/// 后续启动按文件字节大小跳过已释放文件，避免重复拷贝与高内存峰值。
	/// 默认零版权公开发行包不含 <c>res://byod_pack/</c>，此方法直接 0 开销返回。
	/// </summary>
	private static void ExtractBundledByodPackIfPresent(string targetExternalDataRoot)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(targetExternalDataRoot))
			return;

		const string PackRoot = "res://byod_pack";
		const string ManifestResPath = PackRoot + "/byod_manifest.json";

		bool hasManifest = Godot.FileAccess.FileExists(ManifestResPath);
		bool hasPackDir = DirAccess.DirExistsAbsolute(PackRoot);
		if (!hasManifest && !hasPackDir)
			return;

		var relativeFiles = new List<string>();
		if (hasManifest)
		{
			try
			{
				string json = Godot.FileAccess.GetFileAsString(ManifestResPath);
				string[]? entries = System.Text.Json.JsonSerializer.Deserialize<string[]>(json);
				if (entries is not null)
				{
					foreach (string raw in entries)
					{
						string? norm = NormalizeRelativeByodPath(raw);
						if (norm is not null)
							relativeFiles.Add(norm);
					}
				}
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to parse '{ManifestResPath}': {ex.Message}");
			}
		}

		if (relativeFiles.Count == 0 && hasPackDir)
		{
			CollectBundledByodFilesRecursive(PackRoot, string.Empty, relativeFiles);
		}

		if (relativeFiles.Count == 0)
			return;

		string targetFullRoot = System.IO.Path.GetFullPath(targetExternalDataRoot);
		System.IO.Directory.CreateDirectory(targetFullRoot);

		int extractedCount = 0;
		const int ChunkSize = 256 * 1024;
		foreach (string relPath in relativeFiles.Distinct(StringComparer.Ordinal))
		{
			string resPath = $"{PackRoot}/{relPath}";
			string destPath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(targetFullRoot, relPath.Replace('/', System.IO.Path.DirectorySeparatorChar)));

			// 路径穿越防护：确保所有释放文件严格落在 external_data/ 目录内
			string rootPrefix = targetFullRoot.EndsWith(System.IO.Path.DirectorySeparatorChar)
				? targetFullRoot
				: targetFullRoot + System.IO.Path.DirectorySeparatorChar;
			if (!destPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
				continue;

			try
			{
				using Godot.FileAccess? src = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
				if (src is null)
					continue;

				ulong srcLength = src.GetLength();
				if (System.IO.File.Exists(destPath))
				{
					var existingInfo = new System.IO.FileInfo(destPath);
					if ((ulong)existingInfo.Length == srcLength)
						continue;
				}

				string? parentDir = System.IO.Path.GetDirectoryName(destPath);
				if (!string.IsNullOrEmpty(parentDir))
					System.IO.Directory.CreateDirectory(parentDir);

				string tempPath = destPath + ".extracting";
				using (var dst = new System.IO.FileStream(
					tempPath,
					System.IO.FileMode.Create,
					System.IO.FileAccess.Write,
					System.IO.FileShare.None,
					bufferSize: ChunkSize))
				{
					ulong remaining = srcLength;
					while (remaining > 0)
					{
						int toRead = (int)Math.Min((ulong)ChunkSize, remaining);
						byte[] chunk = src.GetBuffer(toRead);
						if (chunk.Length == 0)
							break;
						dst.Write(chunk, 0, chunk.Length);
						remaining -= (ulong)chunk.Length;
					}
				}

				System.IO.File.Move(tempPath, destPath, overwrite: true);
				extractedCount++;
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to extract bundled BYOD file '{resPath}': {ex.Message}");
			}
		}

		if (extractedCount > 0)
			GD.Print($"[BackendBridge] Extracted {extractedCount} bundled BYOD pack file(s) into '{targetFullRoot}'.");
	}

	private static string? NormalizeRelativeByodPath(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return null;

		string normalized = raw.Trim().Replace('\\', '/').TrimStart('/');
		if (normalized.Length == 0 ||
			normalized.Equals("byod_manifest.json", StringComparison.OrdinalIgnoreCase) ||
			normalized.EndsWith(".import", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0)
			return null;

		foreach (string part in parts)
		{
			if (part == "." || part == ".." || part.Contains(':'))
				return null;
		}

		return string.Join('/', parts);
	}

	private static void CollectBundledByodFilesRecursive(string resDir, string relPrefix, List<string> output)
	{
		using DirAccess? dir = DirAccess.Open(resDir);
		if (dir is null)
			return;

		dir.ListDirBegin();
		while (true)
		{
			string entry = dir.GetNext();
			if (string.IsNullOrEmpty(entry))
				break;
			if (entry == "." || entry == "..")
				continue;

			string childRes = $"{resDir}/{entry}";
			string childRel = string.IsNullOrEmpty(relPrefix) ? entry : $"{relPrefix}/{entry}";
			if (dir.CurrentIsDir())
			{
				CollectBundledByodFilesRecursive(childRes, childRel, output);
			}
			else
			{
				string? norm = NormalizeRelativeByodPath(childRel);
				if (norm is not null)
					output.Add(norm);
			}
		}
		dir.ListDirEnd();
	}

	private static string ReadString(Godot.Collections.Dictionary dict, string key, string fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsString();
	}

	private static bool ReadBool(Godot.Collections.Dictionary dict, string key, bool fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsBool();
	}

	private static int ReadInt(Godot.Collections.Dictionary dict, string key, int fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsInt32();
	}

	private static Godot.Collections.Dictionary ToGodotDict(IReadOnlyDictionary<string, object?> src)
	{
		var dst = new Godot.Collections.Dictionary();
		foreach (KeyValuePair<string, object?> kv in src)
			dst[kv.Key] = ToVariant(kv.Value);
		return dst;
	}

	private static Variant ToVariant(object? value)
	{
		return value switch
		{
			null => default,
			bool b => b,
			int i => i,
			long l => l,
			float f => f,
			double d => d,
			string s => s,
			IReadOnlyDictionary<string, object?> dict => ToGodotDict(dict),
			System.Collections.IEnumerable seq => ToGodotArray(seq),
			_ => value.ToString() ?? string.Empty,
		};
	}

	private static Godot.Collections.Array ToGodotArray(System.Collections.IEnumerable seq)
	{
		var arr = new Godot.Collections.Array();
		foreach (object? item in seq)
			arr.Add(ToVariant(item));
		return arr;
	}
}
