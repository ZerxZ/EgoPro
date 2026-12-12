using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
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
	private EgoPro.Backend.Content.EraGameContentSnapshot? _uiContent;

	// 热重载和切换工作区均会发布新快照。Godot 控件和主题只在主线程更新。
	private void SyncUiContent()
	{
		var content = _service?.EraContent;
		if (content is null || ReferenceEquals(content, _uiContent)) return;
		_uiContent = content;
		EgoPro.GodotBridge.UI.MainLobbyViews.LoadCatalog(content);
		EgoPro.GodotBridge.UI.EgoProThemes.LoadCatalog(content, _userSettings.UiTheme);
	}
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

		SyncUiContent();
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
						ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
						AlterSphereSnapshotChanged?.Invoke(_service.AlterSphere.GetSnapshot());
					}
					EmitSignal(SignalName.SystemEventEmitted, ev.EventType, gdPayload);
					break;
			}
		}
	}

	public override void _Notification(int what)
	{
		base._Notification(what);
		if (what == (int)NotificationApplicationResumed || what == (int)NotificationApplicationFocusIn)
		{
			if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
				TryPromoteAndroidWorkspaceToPublicRoot();
		}
	}

	public override void _ExitTree()
	{
		_exitingTree = true;
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = null;
		EgoPro.GodotBridge.UI.EgoProThemes.PersistReducedMotionCallback = null;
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
		dict["reduced_motion"] = _userSettings.ReducedMotion;
		dict["onboarding_completed"] = _userSettings.OnboardingCompleted;
		dict["confirm_hold_pause"] = _userSettings.ConfirmHoldPause;
		dict["selected_player_deck_id"] = _userSettings.SelectedPlayerDeckId ?? "";
		dict["active_world_duel_deck_id"] = get_active_world_duel_deck_id();
		dict["player_portrait_id"] = _service?.PlayerProfile.PortraitId ?? _userSettings.PlayerPortraitId ?? PlayerPortraitCatalog.DefaultMalePortraitId;
		dict["selected_bot_deck_id"] = _userSettings.SelectedBotDeckId ?? "";
		dict["selected_partner_deck_id"] = _userSettings.SelectedPartnerDeckId ?? "";
		dict["selected_opp2_deck_id"] = _userSettings.SelectedOpp2DeckId ?? "";
		dict["active_banlist_id"] = _userSettings.ActiveBanlistId ?? "";
		dict["developer_mode"] = _userSettings.DeveloperMode;
		dict["ocg_engine"] = _userSettings.DeveloperMode ? _service!.OcgEngine : "native";
		dict["ocg_engine_label"] = DuelBackendService.FormatOcgEngineLabel(_userSettings.DeveloperMode ? _service!.OcgEngine : "native");
		dict["is_match"] = _service!.IsMatchMode;
		dict["duel_mode"] = _service.IsTagMode ? "tag_2v2" : (_service.IsMatchMode ? "match_bo3" : "single_1v1");
		dict["byod_guide_path"] = _workspace is not null
			? System.IO.Path.Combine(_workspace.ExternalDataRoot, "README_BYOD外挂使用指南.md")
			: "";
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
		string clean = (deckId ?? "").Trim();
		if (clean.StartsWith(DeckWorkspaceService.StoryIdPrefix, StringComparison.OrdinalIgnoreCase))
		{
			_service?.SetActiveStoryDeck(clean);
			return;
		}
		_userSettings.SelectedPlayerDeckId = clean;
		_service?.SetSelectedPlayerDeckId(clean);
		SaveUserSettingsSafe();
	}

	/// <summary>
	/// Returns the active deck ID for World/Exploration duels:
	/// in Story Mode returns the active character's isolated <c>story:...</c> deck (never mixed with Lobby decks);
	/// in Free Mode falls back to the player's global selected deck.
	/// </summary>
	public string get_active_world_duel_deck_id()
	{
		EnsureBackendInitialized();
		if (_service!.IsStoryModeOwnedCardPoolActive)
			return _service.EnsureStoryStarterDeckMaterialized();
		return !string.IsNullOrWhiteSpace(_userSettings.SelectedPlayerDeckId)
			? _userSettings.SelectedPlayerDeckId
			: "builtin:ego_resonance";
	}

	public PlayerPortraitCatalog GetPlayerPortraitCatalog()
	{
		EnsureBackendInitialized();
		return _service!.PlayerPortraits;
	}

	public CgGallerySnapshot GetCgGallerySnapshot()
	{
		EnsureBackendInitialized();
		return _service!.CgGallery.GetSnapshot();
	}

	public (bool Found, bool NewlyUnlocked, EraCgViewEntry? Entry) UnlockCg(string cgId)
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.UnlockCg(cgId);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public int UnlockAllCgs()
	{
		EnsureBackendInitialized();
		int unlocked = _service!.CgGallery.UnlockAll();
		PushExplorationSnapshotIfReady();
		return unlocked;
	}

	public (bool Found, bool IsFavorite) ToggleCgFavorite(string cgId)
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.ToggleFavorite(cgId);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public (bool Shown, bool NewlyUnlocked, EraCgViewEntry? Entry) ShowEventCg(string cgId, string caption = "")
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.ShowEventCg(cgId, caption);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public bool HideEventCg()
	{
		EnsureBackendInitialized();
		bool hidden = _service!.CgGallery.HideEventCg();
		if (hidden)
			PushExplorationSnapshotIfReady();
		return hidden;
	}

	public void SetPlayerPortrait(string portraitId)
	{
		EnsureBackendInitialized();
		if (string.IsNullOrWhiteSpace(portraitId))
			return;
		string clean = portraitId.Trim();
		_userSettings.PlayerPortraitId = clean;
		_service!.SetPlayerPortrait(clean);
		SaveUserSettingsSafe();
		PushExplorationSnapshotIfReady();
	}

	public (bool Success, string Message, PlayerPortraitOption? Option) ImportCustomPlayerPortrait(string sourceFilePath, string? genderTag = null)
	{
		EnsureBackendInitialized();
		var res = _service!.PlayerPortraits.ImportCustomPortrait(sourceFilePath, genderTag);
		if (res.Success && res.Option is not null)
		{
			EgoPro.GodotBridge.UI.PlayerPortraitTextureLoader.ClearCache();
			SetPlayerPortrait(res.Option.Id);
		}
		return res;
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
		_userSettings.UiFontScale = scale <= 0.05f ? 0f : Math.Clamp(scale, 0.85f, EgoPro.GodotBridge.UI.EgoGuiCanvasHost.MaxAccessibleFontScale);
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

	public bool get_reduced_motion()
	{
		EnsureBackendInitialized();
		return _userSettings.ReducedMotion;
	}

	public void set_reduced_motion(bool enabled)
	{
		EnsureBackendInitialized();
		bool wasDifferent = _userSettings.ReducedMotion != enabled;
		_userSettings.ReducedMotion = enabled;
		EgoPro.GodotBridge.UI.EgoProThemes.SetReducedMotion(enabled, showToast: wasDifferent, persist: false);
		SaveUserSettingsSafe();
	}

	public bool get_onboarding_completed()
	{
		EnsureBackendInitialized();
		return _userSettings.OnboardingCompleted;
	}

	public void set_onboarding_completed(bool completed)
	{
		EnsureBackendInitialized();
		if (_userSettings.OnboardingCompleted == completed)
			return;
		_userSettings.OnboardingCompleted = completed;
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
		string ocgEngine = _userSettings.DeveloperMode
			? ReadString(options, "ocg_engine", svc.OcgEngine)
			: "native";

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
		string ocgEngine = _userSettings.DeveloperMode
			? ReadString(options, "ocg_engine", svc.OcgEngine)
			: "native";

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

	// =========================================================================
	// Open-World Player Card Shop Bridge (thin forwarding to pure C# backend)
	// =========================================================================

	public Godot.Collections.Dictionary get_card_shop_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.CardShop.GetSnapshot());
	}

	public Godot.Collections.Dictionary housing_view(string buildingId, int floor)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.RpgWorld.GetHousingView(buildingId, floor));
	}

	public Godot.Collections.Dictionary housing_action(string action, string id, int slot, string target)
	{
		EnsureBackendInitialized();
		var outcome = DispatchExplorationOutcome(_service!.RpgWorld.ManageBuilding(action, id, slot, target));
		return new Godot.Collections.Dictionary { ["success"] = outcome.Success, ["message"] = outcome.Message };
	}

	public Godot.Collections.Dictionary shop_market_view()
	{
		EnsureBackendInitialized();
		var view = _service!.CardShop.GetMarketView();
		view["decks"] = _service.GetNpcDeckOptions().Select(d => new Dictionary<string, object?>
		{
			["id"] = d.Id, ["name"] = d.DisplayName, ["source"] = d.SourceKind
		}).ToArray();
		return ToGodotDict(view);
	}

	public Godot.Collections.Dictionary shop_trade(string action, string id)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.Trade(action, id));
	}

	public Godot.Collections.Dictionary shop_social(string action, string npc, string item)
	{
		EnsureBackendInitialized();
		var outcome = action switch
		{
			"gift" => DispatchExplorationOutcome(_service!.RpgWorld.GiveShopItem(npc, item)),
			"deck" => DispatchExplorationOutcome(_service!.AssignNpcDeck(npc, item)),
			"staff" => ExplorationToggleShopStaff(npc),
			_ => throw new ArgumentException(nameof(action))
		};
		return new Godot.Collections.Dictionary { ["success"] = outcome.Success, ["message"] = outcome.Message };
	}

	public Godot.Collections.Dictionary shop_set_open(bool isOpen)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.SetOpen(isOpen));
	}

	public Godot.Collections.Dictionary shop_rename(string newName)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RenameShop(newName));
	}

	public Godot.Collections.Dictionary shop_buy_and_open_pack(string packId)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.BuyAndOpenPack(packId));
	}

	public Godot.Collections.Dictionary shop_buy_and_open_pack_batch(string packId, int count)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.BuyAndOpenPackBatch(packId, count));
	}

	public Godot.Collections.Dictionary shop_restock_boxes()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RestockAllBoxes(isDailyAutoRestock: false));
	}

	public Godot.Collections.Dictionary shop_adjust_pack_quota(string packId, int delta)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.AdjustPackQuota(packId, delta));
	}

	public Godot.Collections.Dictionary shop_list_card(int slotIndex, int cardCode, string rarity, int askPrice)
	{
		EnsureBackendInitialized();
		CardShopRarity parsedRarity = Enum.TryParse<CardShopRarity>(rarity, ignoreCase: true, out var r)
			? r
			: CardShopRarity.N;
		return EmitCardShopResult(_service!.CardShop.ListCardOnShelf(slotIndex, cardCode, parsedRarity, askPrice));
	}

	public Godot.Collections.Dictionary shop_reprice_shelf(int slotIndex, int newAskPrice)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RepriceShelfItem(slotIndex, newAskPrice));
	}

	public Godot.Collections.Dictionary shop_recycle_surplus(int keepPerStack = 2)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RecycleSurplusCommonCards(keepPerStack));
	}

	public Godot.Collections.Dictionary shop_auto_stock_shelves()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.AutoStockEmptyShelves());
	}

	public Godot.Collections.Dictionary shop_remove_shelf(int slotIndex)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.RemoveShelfItem(slotIndex));
	}

	public Godot.Collections.Dictionary shop_serve_customer(string customerId, string action)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.ServeCustomer(customerId, action));
	}

	public Godot.Collections.Dictionary shop_upgrade_tier()
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.UpgradeShopTier());
	}

	public Godot.Collections.Dictionary shop_upgrade_facility(string facilityId)
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.UpgradeFacility(facilityId));
	}

	public Godot.Collections.Dictionary shop_claim_duel_reward(string customerId = "")
	{
		EnsureBackendInitialized();
		return EmitCardShopResult(_service!.CardShop.ClaimDuelReward(customerId));
	}

	public void shop_tick(float deltaSeconds)
	{
		if (_service is null)
			return;
		if (_service.CardShop.TickWorld(deltaSeconds))
		{
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
	}

	private Godot.Collections.Dictionary EmitCardShopResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", snapVar.AsGodotDictionary());
		PushExplorationSnapshotIfReady();
		return gdRes;
	}

	// =========================================================================
	// Starlight City Storyteller Bridge (thin forwarding to pure C#)
	// =========================================================================

	public Godot.Collections.Dictionary get_storyteller_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.Storyteller.GetSnapshot());
	}

	public Godot.Collections.Dictionary set_storyteller(string storytellerId)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.SetStoryteller(storytellerId));
	}

	public Godot.Collections.Dictionary storyteller_trigger_now(string activeZoneId = "zone_starlight_city", string forcedKind = "")
	{
		EnsureBackendInitialized();
		EgoIncidentKind? parsed = !string.IsNullOrWhiteSpace(forcedKind) && Enum.TryParse<EgoIncidentKind>(forcedKind, ignoreCase: true, out var k)
			? k
			: null;
		return EmitStorytellerResult(_service!.Storyteller.TriggerNow(activeZoneId, parsed));
	}

	public Godot.Collections.Dictionary storyteller_resolve_incident(string incidentId, bool playerWon = true)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.ResolveIncident(incidentId, playerWon));
	}

	public Godot.Collections.Dictionary storyteller_dismiss_incident(string incidentId)
	{
		EnsureBackendInitialized();
		return EmitStorytellerResult(_service!.Storyteller.DismissIncident(incidentId));
	}

	public void storyteller_tick(float deltaSeconds, string activeZoneId = "zone_starlight_city")
	{
		if (_service is null)
			return;
		if (_service.Storyteller.Tick(deltaSeconds, activeZoneId))
		{
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", ToGodotDict(_service.Storyteller.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
	}

	private Godot.Collections.Dictionary EmitStorytellerResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", snapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("card_shop_snapshot", out Variant shopSnapVar) && shopSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", shopSnapVar.AsGodotDictionary());
		if (_service is not null)
		{
			EmitSignal(SignalName.SystemEventEmitted, "rpg_world_updated", ToGodotDict(_service.RpgWorld.GetSnapshot()));
			PushExplorationSnapshotIfReady();
		}
		return gdRes;
	}

	// =========================================================================
	// Roguelike Exploration + SLG Daily Life + Multi-Character Thin Bridge
	// =========================================================================

	public event Action<ExplorationUiSnapshot>? ExplorationSnapshotChanged;

	[Signal]
	public delegate void ExplorationSnapshotPushedEventHandler(int revision, string statusMessage);

	public event Action<AlterSphereSnapshot>? AlterSphereSnapshotChanged;

	[Signal]
	public delegate void AlterSphereUpdatedEventHandler(int revision, string statusMessage);

	public AlterSphereSnapshot GetAlterSphereSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.AlterSphere.GetSnapshot();
	}

	public AlterSphereHoverPreview AlterSpherePreviewOperation(string? handInstanceId, int? fromX, int? fromY, int targetX, int targetY)
	{
		EnsureBackendInitialized();
		return _service!.AlterSphere.PreviewOperation(handInstanceId, fromX, fromY, targetX, targetY);
	}

	public AlterSphereActionOutcome AlterSpherePlaceFromHand(string handInstanceId, int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.PlaceFromHand(handInstanceId, x, y));
	}

	public AlterSphereActionOutcome AlterSphereMoveOrSwap(int fromX, int fromY, int toX, int toY)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.MoveOrSwap(fromX, fromY, toX, toY));
	}

	public AlterSphereActionOutcome AlterSphereRetrieveToStash(int x, int y, bool confirmForfeitPendingYield = false)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.RetrieveToStash(x, y, confirmForfeitPendingYield));
	}

	public AlterSphereActionOutcome AlterSphereOverwriteWithCard(string handInstanceId, int x, int y, bool confirmForfeitPendingYield = false)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.OverwriteWithCard(handInstanceId, x, y, confirmForfeitPendingYield));
	}

	public AlterSphereActionOutcome AlterSphereSetTileLock(int x, int y, bool isLocked, string reason = "关键剧情/首领战进行中")
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetTileLock(x, y, isLocked, reason));
	}

	public AlterSphereActionOutcome AlterSphereSetHandCardPinned(string handInstanceId, bool isPinned)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetHandCardPinned(handInstanceId, isPinned));
	}

	public AlterSphereActionOutcome AlterSphereAdvanceCycle()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.AdvanceCycle());
	}

	public AlterSphereActionOutcome AlterSphereCollectPendingYield(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CollectPendingYield(x, y));
	}

	public AlterSphereActionOutcome AlterSphereCollectAllPendingYields()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CollectAllPendingYields());
	}

	public AlterSphereActionOutcome AlterSphereHandDestructionMulligan()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.HandDestructionMulligan());
	}

	public AlterSphereActionOutcome AlterSphereTryDimensionalMerge(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.TryDimensionalMerge(x, y));
	}

	public AlterSphereActionOutcome AlterSphereLowCostReforgeTile(string handInstanceId, AlterSphereAttribute? desiredAttribute = null)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.LowCostReforgeTile(handInstanceId, desiredAttribute));
	}

	public AlterSphereActionOutcome AlterSphereBanishRecycleTile(int x, int y)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.BanishRecycleTile(x, y));
	}

	public AlterSphereActionOutcome AlterSphereClaimEmergencySupplyRescue()
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ClaimEmergencySupplyRescue());
	}

	public AlterSphereActionOutcome AlterSphereInteractWithCharacter(int x, int y, string npcId, AlterSphereGalActionKind action)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.InteractWithCharacterOnTile(x, y, npcId, action));
	}

	public AlterSphereActionOutcome AlterSphereExploreTileNode(int x, int y, string? partnerNpcId = null)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ExploreTileNode(x, y, partnerNpcId));
	}

	public AlterSphereActionOutcome AlterSphereSetManagementMode(AlterSphereManagementMode mode)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SetManagementMode(mode));
	}

	public AlterSphereActionOutcome AlterSphereCompleteBondCommission(int x, int y, string npcId)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.CompleteBondCommission(x, y, npcId));
	}

	public AlterSphereActionOutcome AlterSphereSubmitDuelBounty(long bountyDp, string sourceLabel = "决斗悬赏委托")
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.SubmitDuelBountyForDebt(bountyDp, sourceLabel));
	}

	public AlterSphereActionOutcome AlterSphereRepayDebtFromWallet(long amountDp = 0)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.RepayDebtFromWallet(amountDp));
	}

	public AlterSphereActionOutcome AlterSphereResolveMonthlyCollection(AlterSphereDebtReliefKind reliefKind)
	{
		EnsureBackendInitialized();
		return DispatchAlterSphereOutcome(_service!.AlterSphere.ResolveMonthlyCollection(reliefKind));
	}

	public string GetTushanOnboardingStage()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.GetTushanOnboardingStage();
	}

	public string AdoptCrisisStarterDeck(string deckId)
	{
		EnsureBackendInitialized();
		string adopted = _service!.RpgWorld.AdoptCrisisStarterDeck(deckId);
		ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
		return adopted;
	}

	public AlterSphereDuelModifierBundle AlterSpherePrepareDuelModifiers(int x, int y, string partnerNpcId = "")
	{
		EnsureBackendInitialized();
		AlterSphereDuelModifierBundle bundle = _service!.AlterSphere.BuildDuelModifierBundle(x, y, partnerNpcId);
		_service.DuelBridge.SetActiveAlterSphereModifiers(bundle);
		return bundle;
	}

	public AlterSphereActionOutcome AlterSphereRecordDuelOutcome(int x, int y, bool playerWon, string? partnerNpcId = null)
	{
		EnsureBackendInitialized();
		_service!.DuelBridge.SetActiveAlterSphereModifiers(null);
		return DispatchAlterSphereOutcome(_service.AlterSphere.RecordTileDuelOutcome(x, y, playerWon, partnerNpcId));
	}

	private AlterSphereActionOutcome DispatchAlterSphereOutcome(AlterSphereActionOutcome outcome)
	{
		AlterSphereSnapshotChanged?.Invoke(outcome.Snapshot);
		EmitSignal(SignalName.AlterSphereUpdated, outcome.Snapshot.Revision, outcome.Message);
		if (outcome.GrantedDp != 0 || outcome.GrantedRep != 0 || outcome.GrantedFavor != 0)
			ExplorationSnapshotChanged?.Invoke(_service!.RpgWorld.GetExplorationSnapshot());
		return outcome;
	}

	public bool GetLowEffectsMode()
	{
		EnsureBackendInitialized();
		return _userSettings.LowEffectsMode;
	}

	public void SetLowEffectsMode(bool enabled)
	{
		EnsureBackendInitialized();
		if (_userSettings.LowEffectsMode == enabled)
			return;
		_userSettings.LowEffectsMode = enabled;
		SaveUserSettingsSafe();
	}

	public ExplorationUiSnapshot GetExplorationSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.GetExplorationSnapshot();
	}

	public string get_rpg_npc_display_name(string npcId)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return "";
		EnsureBackendInitialized();
		ExplorationUiSnapshot snap = _service!.RpgWorld.GetExplorationSnapshot();
		if (snap.AllRosterNpcs is { } roster)
		{
			foreach (TargetNpcSnapshot n in roster)
			{
				if (string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase))
					return n.Name;
			}
		}
		return "";
	}

	public ExplorationActionOutcome ExplorationMoveToRoom(string roomId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.MoveToRoomTyped(roomId));
	}

	public ExplorationActionOutcome ExplorationMoveToRoomAndFocus(string roomId, string focusNpcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.MoveToRoomAndFocusTyped(roomId, focusNpcId));
	}

	public ExplorationActionOutcome ExplorationTravelToDistrict(string districtId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.TravelToDistrictTyped(districtId));
	}

	public ExplorationActionOutcome ExplorationTravelToCity(string cityId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.TravelToCityTyped(cityId));
	}

	public EgoPro.Backend.World.OpenWorldCatalog StudioGetOpenWorldCatalog()
	{
		EnsureBackendInitialized();
		return _service!.RpgWorld.OpenWorld;
	}

	public (bool Success, string Path, string Message) StudioSaveOpenWorldErc(string? explicitPath = null)
	{
		EnsureBackendInitialized();
		try
		{
			string path = string.IsNullOrWhiteSpace(explicitPath) ? _service!.ResolveWritableWorldErcPath() : explicitPath!;
			_service!.RpgWorld.OpenWorld.SaveToErcFile(path);
			var reloaded = EgoPro.Backend.Content.EraGameContentRegistry.LoadFromWorkspace(_workspace);
			_service.RpgWorld.ReloadOpenWorldFromContent(reloaded);
			return (true, path, $"已保存开放世界地图至 {Path.GetFileName(path)} 并即时热重载！");
		}
		catch (Exception ex)
		{
			return (false, explicitPath ?? "", $"保存失败：{ex.Message}");
		}
	}

	public ExplorationActionOutcome ExplorationRerollOverworld()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.RerollOverworldTopologyTyped());
	}

	public ExplorationActionOutcome ExplorationSelectTarget(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SelectTargetNpcTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetGroup(string[] ids)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetInteractionGroup(ids));
	}

	public ExplorationActionOutcome ExplorationToggleGroupMode()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleGroupInteractionMode());
	}

	public ExplorationActionOutcome ExplorationExecuteCommand(int commandCode)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ExecuteCommandByCode(commandCode));
	}

	public ExplorationActionOutcome ExplorationToggleCompanion(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleCompanionTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetLeadCompanion(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetLeadCompanionTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationInviteAllPresentCompanions()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.InviteAllPresentCompanionsTyped());
	}

	public void ExplorationDismissAllCompanions()
	{
		EnsureBackendInitialized();
		EmitRpgWorldResult(_service!.RpgWorld.DismissCompanion("all"));
	}

	public ExplorationActionOutcome ExplorationRecordDuelOutcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string npcId = "",
		string partnerNpcId = "",
		bool isTagDuel = false,
		string incidentId = "",
		string shopCustomerId = "",
		string wagerKind = "friendly")
	{
		EnsureBackendInitialized();
		TrySettleAlterSphereIncident(incidentId, playerWon, partnerNpcId);
		return DispatchExplorationOutcome(_service!.RpgWorld.RecordDuelOutcomeTyped(
			playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId, wagerKind));
	}

	private void TrySettleAlterSphereIncident(string? incidentId, bool playerWon, string? partnerNpcId)
	{
		if (_service is null)
			return;
		_service.DuelBridge.SetActiveAlterSphereModifiers(null);
		if (string.IsNullOrWhiteSpace(incidentId) || !incidentId.StartsWith("altersphere:", StringComparison.OrdinalIgnoreCase))
			return;
		string[] coords = incidentId["altersphere:".Length..].Split(',');
		if (coords.Length == 2 &&
		    int.TryParse(coords[0].Trim(), out int ax) &&
		    int.TryParse(coords[1].Trim(), out int ay))
		{
			DispatchAlterSphereOutcome(_service.AlterSphere.RecordTileDuelOutcome(ax, ay, playerWon, partnerNpcId));
		}
	}

	public ExplorationActionOutcome ExplorationSummonSpirit(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SummonSpiritToCurrentRoomTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationDismissSpirit(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.DismissSpiritToCardTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationBatchSummonFavorites()
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.BatchSummonFavoritesTyped());
	}

	public ExplorationActionOutcome ExplorationToggleFavoriteNpc(string npcId)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.ToggleFavoriteNpcTyped(npcId));
	}

	public ExplorationActionOutcome ExplorationSetNpcFavoriteSlot(string npcId, int slot)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcFavoriteSlotTyped(npcId, slot));
	}

	public ExplorationActionOutcome ExplorationSetNpcSpeechProfile(string npcId, string speechStyleKey, string customColorHex)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcSpeechProfileTyped(npcId, speechStyleKey, customColorHex));
	}

	public ExplorationActionOutcome ExplorationToggleShopStaff(string npcId)
	{
		EnsureBackendInitialized();
		var outcome = DispatchExplorationOutcome(_service!.RpgWorld.ToggleShopStaffTyped(npcId));
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		return outcome;
	}

	public ExplorationActionOutcome ExplorationSetNpcOutfit(string npcId, string outfitTag)
	{
		EnsureBackendInitialized();
		return DispatchExplorationOutcome(_service!.RpgWorld.SetNpcOutfitTagTyped(npcId, outfitTag));
	}

	// =========================================================================
	// Roguelike Branching Dungeon Duel Tower Thin Bridge
	// =========================================================================

	public DungeonRunSnapshot GetDungeonSnapshot()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.GetSnapshot();
	}

	public DungeonActionOutcome DungeonStartRun(string playerDeckId = "")
	{
		EnsureBackendInitialized();
		string resolvedDeck = !string.IsNullOrWhiteSpace(playerDeckId)
			? playerDeckId
			: get_active_world_duel_deck_id();
		return _service!.StartDungeonRunWithDeck(resolvedDeck);
	}

	public DungeonActionOutcome DungeonEnterNode(string nodeId)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.EnterNode(nodeId);
	}

	public DungeonActionOutcome DungeonResolveRestHeal()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveRestHeal();
	}

	public DungeonActionOutcome DungeonResolveRestPurgeCard(int cardCode)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveRestPurgeCard(cardCode);
	}

	public DungeonActionOutcome DungeonPickRelic(string relicId)
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveTreasurePickRelic(relicId);
	}

	public DungeonActionOutcome DungeonResolveMystery(string choiceKey)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMysteryChoice(choiceKey);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantBuyCard(int offerIndex)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantBuyCard(offerIndex);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantBuyRelic(string relicId)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantBuyRelic(relicId);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantPurgeCard(int cardCode)
	{
		EnsureBackendInitialized();
		var res = _service!.Dungeon.ResolveMerchantPurgeCard(cardCode);
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return res;
	}

	public DungeonActionOutcome DungeonMerchantLeave()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.ResolveMerchantLeave();
	}

	public DungeonActionOutcome DungeonAbandonRun()
	{
		EnsureBackendInitialized();
		return _service!.Dungeon.AbandonActiveRun();
	}

	public DungeonActionOutcome DungeonRecordDuelResult(string nodeId, bool playerWon, int remainingPlayerLp, int turns)
	{
		EnsureBackendInitialized();
		DungeonActionOutcome outcome = _service!.Dungeon.RecordDuelResult(nodeId, playerWon, remainingPlayerLp, turns);
		if (playerWon && outcome.TriggeredSpiritResonance)
			_service.RpgWorld.UnlockNextSpiritForMilestone("在星轨分支迷宫塔突破强敌后与卡片产生了共鸣");
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
		return outcome;
	}

	public void start_dungeon_duel(string nodeId)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDungeonNodeDuelAsync(nodeId, "auto").ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				Callable.From(() =>
				{
					EmitSignal(SignalName.SystemEventEmitted, "duel_runtime_error", new Godot.Collections.Dictionary
					{
						["message"] = ex.Message,
					});
				}).CallDeferred();
			}
		});
	}

	public void ExplorationCycleStoryteller()
	{
		EnsureBackendInitialized();
		string cur = _service!.Storyteller.ActiveStorytellerId;
		string next = cur switch
		{
			"order_cass" => "chill_phoebe",
			"chill_phoebe" => "chaos_randy",
			_ => "order_cass",
		};
		EmitStorytellerResult(_service.Storyteller.SetStoryteller(next));
	}

	public void ExplorationTriggerIncidentNow()
	{
		EnsureBackendInitialized();
		var snap = _service!.RpgWorld.GetExplorationSnapshot();
		EmitStorytellerResult(_service.Storyteller.TriggerNow(snap.DistrictId, null));
	}

	public void ExplorationResolveIncident(string incidentId, bool playerWon = true)
	{
		EnsureBackendInitialized();
		EmitStorytellerResult(_service!.Storyteller.ResolveIncident(incidentId, playerWon));
	}

	public void ExplorationDismissIncident(string incidentId)
	{
		EnsureBackendInitialized();
		EmitStorytellerResult(_service!.Storyteller.DismissIncident(incidentId));
	}

	private ExplorationActionOutcome DispatchExplorationOutcome(ExplorationActionOutcome outcome)
	{
		ExplorationSnapshotChanged?.Invoke(outcome.Snapshot);
		EmitSignal(SignalName.ExplorationSnapshotPushed, outcome.Snapshot.Revision, outcome.Message);
		return outcome;
	}

	private void PushExplorationSnapshotIfReady()
	{
		if (_service is null)
			return;
		var snap = _service.RpgWorld.GetExplorationSnapshot();
		ExplorationSnapshotChanged?.Invoke(snap);
		EmitSignal(SignalName.ExplorationSnapshotPushed, snap.Revision, snap.LastStatusMessage);
	}

	public Godot.Collections.Dictionary get_rpg_world_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.RpgWorld.GetSnapshot());
	}

	public Godot.Collections.Dictionary rpg_move_to_room(string roomId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.MoveToRoom(roomId));
	}

	public Godot.Collections.Dictionary rpg_travel_to_district(string districtId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.TravelToDistrict(districtId));
	}

	public Godot.Collections.Dictionary rpg_select_target(string npcId)
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.SelectTargetNpc(npcId));
	}

	public Godot.Collections.Dictionary rpg_invite_companion(string npcId = "")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.InviteCompanion(npcId));
	}

	public Godot.Collections.Dictionary rpg_dismiss_companion(string npcId = "all")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.DismissCompanion(npcId));
	}

	public Godot.Collections.Dictionary rpg_execute_action(string actionId, string targetNpcId = "")
	{
		EnsureBackendInitialized();
		return EmitRpgWorldResult(_service!.RpgWorld.ExecuteAction(actionId, targetNpcId));
	}

	public Godot.Collections.Dictionary rpg_record_duel_outcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string npcId = "",
		string incidentId = "",
		string shopCustomerId = "",
		string partnerNpcId = "",
		bool isTagDuel = false)
	{
		EnsureBackendInitialized();
		TrySettleAlterSphereIncident(incidentId, playerWon, partnerNpcId);
		if (isTagDuel || !string.IsNullOrWhiteSpace(partnerNpcId))
		{
			var outcome = DispatchExplorationOutcome(_service!.RpgWorld.RecordDuelOutcomeTyped(
				playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId));
			return new Godot.Collections.Dictionary
			{
				["success"] = outcome.Success,
				["message"] = outcome.Message,
			};
		}
		return EmitRpgWorldResult(_service!.RpgWorld.RecordDuelOutcome(playerWon, isDraw, turns, npcId, incidentId, shopCustomerId));
	}

	// =========================================================================
	// Multi-Slot World Save / Load & eraOCG2 New Game Flow (Thin Bridge)
	// =========================================================================

	public WorldSaveSlotCatalog GetWorldSaveCatalog(string? viewedCharacterId = null)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.ListAllSlots(viewedCharacterId);
	}

	public bool GetSafeStreamMode()
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.SafeStreamMode;
	}

	public void SetSafeStreamMode(bool enabled)
	{
		EnsureBackendInitialized();
		_service!.WorldSaves.SetSafeStreamMode(enabled);
	}

	public WorldSaveActionResult StartNewWorldGame(WorldNewGameOptions options)
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		WorldSaveActionResult res = _service.WorldSaves.StartNewGame(options);
		if (res.Success)
		{
			ApplyLoadedWorldProfileToSettings(res);
		}
		return res;
	}

	public WorldSaveActionResult CreateNewWorldManualSlot(string note = "手动存档")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.CreateNewManualSlot(note, alsoUpdateAuto: true);
	}

	public WorldSaveActionResult SaveWorldManualSlot(int slotId, string note = "")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.SaveManualSlot(slotId, alsoUpdateAuto: true, note: note);
	}

	public WorldSaveActionResult SaveWorldToSlot(int slotId, string note = "")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.SaveToSlot(slotId, alsoUpdateAuto99: true, note: note);
	}

	public WorldSaveActionResult AutoSaveWorld(string reason = "离开世界自动存档")
	{
		EnsureBackendInitialized();
		_service!.SetSelectedPlayerDeckId(_userSettings.SelectedPlayerDeckId);
		return _service.WorldSaves.PerformAutoSave(reason);
	}

	public WorldSaveActionResult? TickPeriodicWorldAutoSave(double deltaSeconds)
	{
		if (_service is null)
			return null;
		return _service.WorldSaves.TickPeriodicAutoSave(deltaSeconds);
	}

	public WorldSaveActionResult LoadWorldFromSlot(int slotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadFromSlot(slotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult LoadWorldManualSlot(string characterId, int slotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadManualSlot(characterId, slotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult LoadWorldAutoSlot(string characterId, int autoSlotId)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.LoadAutoSlot(characterId, autoSlotId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult QuickContinueLatestWorld(string? characterId = null)
	{
		EnsureBackendInitialized();
		WorldSaveActionResult res = _service!.WorldSaves.QuickContinueLatest(characterId);
		if (res.Success)
			ApplyLoadedWorldProfileToSettings(res);
		return res;
	}

	public WorldSaveActionResult DeleteWorldSaveSlot(int slotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteSlot(slotId);
	}

	public WorldSaveActionResult DeleteWorldManualSlot(string characterId, int slotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteManualSlot(characterId, slotId);
	}

	public WorldSaveActionResult DeleteWorldAutoSlot(string characterId, int autoSlotId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteAutoSlot(characterId, autoSlotId);
	}

	public WorldSaveActionResult DeleteWorldCharacter(string characterId)
	{
		EnsureBackendInitialized();
		return _service!.WorldSaves.DeleteCharacterProfile(characterId);
	}

	private void ApplyLoadedWorldProfileToSettings(WorldSaveActionResult res)
	{
		if (_service is null)
			return;
		// Story Mode decks ("story:...") remain strictly isolated per character and NEVER overwrite Main Lobby's deck!
		if (!string.IsNullOrWhiteSpace(res.AppliedDeckId) &&
			!res.AppliedDeckId.StartsWith(DeckWorkspaceService.StoryIdPrefix, StringComparison.OrdinalIgnoreCase))
		{
			_userSettings.SelectedPlayerDeckId = res.AppliedDeckId;
		}
		_userSettings.PlayerName = _service.PlayerProfile.Name;
		_userSettings.PlayerGender = _service.PlayerProfile.Gender.ToKey();
		if (!string.IsNullOrWhiteSpace(_service.PlayerProfile.PortraitId))
			_userSettings.PlayerPortraitId = _service.PlayerProfile.PortraitId;
		SaveUserSettingsSafe();
		EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", ToGodotDict(_service.CardShop.GetSnapshot()));
		PushExplorationSnapshotIfReady();
	}

	public void rpg_save_now()
	{
		EnsureBackendInitialized();
		_service!.RpgWorld.SaveNow();
		_service.WorldSaves.PerformAutoSave("快速同步存档");
	}

	private Godot.Collections.Dictionary EmitRpgWorldResult(IReadOnlyDictionary<string, object?> result)
	{
		Godot.Collections.Dictionary gdRes = ToGodotDict(result);
		if (gdRes.TryGetValue("snapshot", out Variant snapVar) && snapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "rpg_world_updated", snapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("card_shop_snapshot", out Variant shopSnapVar) && shopSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "card_shop_updated", shopSnapVar.AsGodotDictionary());
		if (gdRes.TryGetValue("storyteller_snapshot", out Variant stSnapVar) && stSnapVar.VariantType == Variant.Type.Dictionary)
			EmitSignal(SignalName.SystemEventEmitted, "storyteller_updated", stSnapVar.AsGodotDictionary());
		PushExplorationSnapshotIfReady();
		return gdRes;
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

	public void set_developer_mode(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.DeveloperMode = enabled;
		if (!enabled && string.Equals(_userSettings.OcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase))
			_userSettings.OcgEngine = "native";
		_service!.SetDeveloperMode(enabled);
		SaveUserSettingsSafe();
	}

	public bool get_developer_mode()
	{
		EnsureBackendInitialized();
		return _userSettings.DeveloperMode;
	}

	public void set_ocg_engine(string engine)
	{
		EnsureBackendInitialized();
		_service!.SetOcgEngine(engine, requireDeveloperMode: true);
		_userSettings.OcgEngine = _service.OcgEngine;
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
			_ => "决斗者头像",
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
			bool promoted = TryPromoteAndroidWorkspaceToPublicRoot();
			// 权限已具备，立刻在后台触发一次扫描
			reload_external_data();
			return new Godot.Collections.Dictionary
			{
				["requested"] = false,
				["already_granted"] = true,
				["needs_permission"] = false,
				["egopromobile_ready"] = promoted || IsUsingAndroidPublicWorkspace(),
				["message"] = "已获得「所有文件访问权限」，已自动创建 /storage/emulated/0/EgoProMobile/mods/ 并开始后台加载卡库与 Mod...",
			};
		}

		const string msg = "请在弹出的系统页开启「允许管理所有文件」（设置 → 应用 → EgoPro → 权限 → 所有文件访问），开启后返回将自动创建 /storage/emulated/0/EgoProMobile/mods/ 并加载 YGOMobile！";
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

		_userSettings.AddOrUpdateExternalSource(normalizedPath, "folder", enabled: true);
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台叠加加载外部目录：{normalizedPath}...",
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

	public Godot.Collections.Dictionary add_external_data_source(string rawPath, string kind = "", string label = "")
	{
		EnsureBackendInitialized();
		string normKind = ByodExternalSourceEntry.NormalizeKind(kind, rawPath);
		if (normKind == "folder")
			return set_external_data_root(rawPath);

		string resolvedPath = ExternalDataMount.TryConvertAndroidContentUriToPath(rawPath ?? "");
		if (string.IsNullOrWhiteSpace(resolvedPath) || !System.IO.File.Exists(resolvedPath))
		{
			var missErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = rawPath ?? "",
				["message"] = $"外部来源文件不存在：{resolvedPath}",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", missErr);
			return missErr;
		}

		string ext = System.IO.Path.GetExtension(resolvedPath);
		if (normKind == "archive" && !ext.Equals(".ypk", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
		{
			var extErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = resolvedPath,
				["message"] = "仅支持挂载 .ypk 或 .zip 扩展包/卡图包/脚本包。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", extErr);
			return extErr;
		}
		if (normKind == "database" && !ext.Equals(".cdb", StringComparison.OrdinalIgnoreCase))
		{
			var extErr = new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = resolvedPath,
				["message"] = "仅支持挂载 .cdb SQLite 卡片数据库文件。",
			};
			EmitSignal(SignalName.SystemEventEmitted, "external_data_error", extErr);
			return extErr;
		}

		_userSettings.AddOrUpdateExternalSource(resolvedPath, normKind, label, enabled: true);
		_userSettings.DisableAutoDetectExternalData = false;
		SaveUserSettingsSafe();

		string fileName = System.IO.Path.GetFileName(resolvedPath);
		bool started = StartAsyncExternalRebuild(
			loadingMessage: $"正在后台叠加挂载外部来源：{fileName}...",
			onBuilt: svc =>
			{
				string warnSuffix = string.IsNullOrWhiteSpace(svc.ExternalLoadWarning) ? "" : $"（{svc.ExternalLoadWarning}）";
				string summary = $"已叠加挂载 {fileName} · 当前共 {svc.NamedCards.GetAllCards().Count} 张卡{warnSuffix}";
				return (true, summary, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? $"正在叠加挂载 {fileName}..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary remove_external_data_source(string idOrPath)
	{
		EnsureBackendInitialized();
		if (!_userSettings.RemoveExternalSource(idOrPath))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "未找到指定的外部素材来源。",
			};
		}

		if (_userSettings.ExternalDataSources.Count == 0)
			_userSettings.DisableAutoDetectExternalData = true;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在更新外部素材来源列表...",
			onBuilt: svc =>
			{
				string msg = svc.Mount.HasExternalData
					? $"已移除指定来源 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）"
					: "已移除全部外部来源，切换回内置 100% 原创星光卡包";
				return (true, msg, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在更新外部来源..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary toggle_external_data_source(string idOrPath)
	{
		EnsureBackendInitialized();
		if (!_userSettings.ToggleExternalSource(idOrPath))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "未找到指定的外部素材来源。",
			};
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在切换外部素材来源启停状态...",
			onBuilt: svc =>
			{
				string msg = svc.Mount.HasExternalData
					? $"已更新启停状态 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）"
					: "所有外部来源已停用 · 当前使用内置 100% 原创星光卡包";
				return (true, msg, true);
			});

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在应用来源启停..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary move_external_data_source(string idOrPath, int delta)
	{
		EnsureBackendInitialized();
		if (!_userSettings.MoveExternalSource(idOrPath, delta))
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["message"] = "该来源已位于边界位置。",
			};
		}
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在按新优先级重新叠加外部来源...",
			onBuilt: svc => (true, $"已调整来源优先级 · 当前挂载 {svc.Mount.DetectedClientKind}（{svc.NamedCards.GetAllCards().Count} 张卡）", true));

		return new Godot.Collections.Dictionary
		{
			["success"] = started,
			["async"] = true,
			["message"] = started ? "正在调整优先级..." : "已有加载任务正在进行，请稍候。",
		};
	}

	public Godot.Collections.Dictionary open_external_data_directory()
	{
		EnsureBackendInitialized();
		if (_workspace is null)
			return new Godot.Collections.Dictionary { ["success"] = false, ["message"] = "工作区未初始化。" };

		WorkspaceBootstrapService.EnsureInitialLayoutAndGuides(_workspace);
		string dir = _workspace.ExternalDataRoot;
		try
		{
			OS.ShellOpen(dir);
			return new Godot.Collections.Dictionary
			{
				["success"] = true,
				["path"] = dir,
				["message"] = $"已打开 BYOD 外部素材目录：{dir}",
			};
		}
		catch (Exception ex)
		{
			return new Godot.Collections.Dictionary
			{
				["success"] = false,
				["path"] = dir,
				["message"] = $"目录路径：{dir}（打开文件管理器失败：{ex.Message}）",
			};
		}
	}

	public Godot.Collections.Dictionary clear_external_data_root()
	{
		EnsureBackendInitialized();
		_userSettings.ClearAllExternalSources();
		_userSettings.DisableAutoDetectExternalData = true;
		SaveUserSettingsSafe();

		bool started = StartAsyncExternalRebuild(
			loadingMessage: "正在切换回内置 100% 原创星光卡包...",
			onBuilt: _ => (true, "已切换回内置 100% 原创星光卡包（已卸载全部外部来源）", true));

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

	public (bool Success, string Message) InstallModZipAndHotReload(string zipPath)
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			TryPromoteAndroidWorkspaceToPublicRoot();
		if (_workspace is null)
			return (false, "工作区尚未就绪。");

		var (ok, _, msg) = EgoPro.Backend.Studio.StudioManifestService.InstallModFromZip(zipPath, _workspace.ModsRoot);
		if (ok && _service is not null)
		{
			MountWorkspacePackages(_workspace);
			_service.TriggerHotReloadNow();
			ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
		}
		return (ok, msg);
	}

	public void pick_mod_zip_file_async()
	{
		EnsureBackendInitialized();
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
		{
			RequestAndroidStoragePermissionWithPayload("mod_zip_import");
			return;
		}
		if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			TryPromoteAndroidWorkspaceToPublicRoot();

		string startDir = IsAndroidPlatform()
			? (System.IO.Directory.Exists("/storage/emulated/0/Download")
				? "/storage/emulated/0/Download"
				: (System.IO.Directory.Exists(EgoProWorkspaceLocator.AndroidPublicRootPath) ? EgoProWorkspaceLocator.AndroidPublicRootPath : "/storage/emulated/0"))
			: (_workspace?.ModsRoot ?? _workspace?.GameRoot ?? "");

		string[] filters = ["*.zip ; EgoPro Mod 压缩包 (*.zip)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"导入 EgoPro Mod 压缩包 (*.zip) — 将自动解压至 mods/ 并热重载",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedModZipFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"导入 EgoPro Mod 压缩包 (*.zip)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedModZipFile(path));
	}

	private void OnPickedModZipFile(string filePath)
	{
		var (ok, msg) = InstallModZipAndHotReload(filePath);
		var payload = new Godot.Collections.Dictionary
		{
			["success"] = ok,
			["message"] = msg,
			["mods_root"] = _workspace?.ModsRoot ?? "",
		};
		EmitSignal(SignalName.SystemEventEmitted, "mod_zip_imported", payload);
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

	public void pick_external_source_file_async()
	{
		EnsureBackendInitialized();
		string startDir = !string.IsNullOrWhiteSpace(_service?.Mount.MountedRoot) && System.IO.Directory.Exists(_service.Mount.MountedRoot)
			? _service.Mount.MountedRoot
			: _workspace!.ExternalDataRoot;

		string[] filters = ["*.ypk,*.zip,*.cdb ; BYOD 外部来源 (*.ypk, *.zip, *.cdb)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				"外链添加外部扩展包 / 卡图包 / 卡库文件（只读挂载，不复制原文件）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedExternalSourceFile, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			"外链添加外部扩展包 / 卡库文件 (.ypk / .zip / .cdb)",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedExternalSourceFile(path));
	}

	private void OnPickedExternalDataFolder(string folderPath) => add_external_data_source(folderPath, "folder");
	private void OnPickedExternalArchiveFile(string archivePath) => import_external_archive(archivePath);
	private void OnPickedExternalSourceFile(string filePath) => add_external_data_source(filePath, "");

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
		if (settingsSnapshot.DisableAutoDetectExternalData &&
			string.IsNullOrWhiteSpace(settingsSnapshot.ExternalDataRoot) &&
			settingsSnapshot.ExternalDataSources.Count == 0)
			return;

		_ = Task.Run(() =>
		{
			try
			{
				(string? explicitExt, bool allowAutoDetect, string? extraExpDir, List<ByodExternalSourceEntry> explicitSources) =
					ResolveExternalMountInputs(ws, settingsSnapshot);
				if (!ExternalDataMount.HasReadableExternalCandidate(explicitExt, allowAutoDetect, extraExpDir, explicitSources))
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
		ExternalDataSources = src.GetNormalizedExternalSources().Select(static s => s.Clone()).ToList(),
		DisableAutoDetectExternalData = src.DisableAutoDetectExternalData,
		DeveloperMode = src.DeveloperMode,
		AndroidStoragePermissionPrompted = src.AndroidStoragePermissionPrompted,
		Locale = src.Locale,
		PlayerName = src.PlayerName,
		PlayerGender = src.PlayerGender,
		PlayerPortraitId = src.PlayerPortraitId,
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
		UiTheme = src.UiTheme,
		LowEffectsMode = src.LowEffectsMode,
		ReducedMotion = src.ReducedMotion,
		OnboardingCompleted = src.OnboardingCompleted,
		ConfirmHoldPause = src.ConfirmHoldPause,
		SelectedPlayerDeckId = src.SelectedPlayerDeckId,
		SelectedBotDeckId = src.SelectedBotDeckId,
		SelectedPartnerDeckId = src.SelectedPartnerDeckId,
		SelectedOpp2DeckId = src.SelectedOpp2DeckId,
		ActiveBanlistId = src.ActiveBanlistId,
	};

	internal void SaveLobbyPortraits(string[] ids)
	{
		_userSettings.LobbyPortraits = ids;
		SaveUserSettingsSafe();
	}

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

	private bool IsUsingAndroidPublicWorkspace() =>
		_workspace is not null &&
		string.Equals(_workspace.ResolutionSource, "android_egopromobile", StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Android 授予所有文件访问权限后，自动在共享存储创建并切换至 <c>/storage/emulated/0/EgoProMobile</c>
	/// （与 <c>/storage/emulated/0/YGOMobile</c> 同级，方便用户用文件管理器直接投放 Mod 文件夹至 <c>EgoProMobile/mods/</c>）。
	/// </summary>
	public bool TryPromoteAndroidWorkspaceToPublicRoot()
	{
		if (!IsAndroidPlatform() || !HasAndroidAllFilesAccess())
			return false;
		if (IsUsingAndroidPublicWorkspace())
			return false;

		string? sandboxRoot = OS.GetUserDataDir();
		EgoProWorkspaceLocator? publicWs = EgoProWorkspaceLocator.TryEnsureAndroidPublicWorkspace(sandboxRoot);
		if (publicWs is null)
			return false;

		_workspace = publicWs;
		if (_service is not null)
		{
			DuelBackendService oldSvc = _service;
			_service = null;
			try { oldSvc.Dispose(); } catch { }
			InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: false);
			ExplorationSnapshotChanged?.Invoke(_service!.RpgWorld.GetExplorationSnapshot());
			EmitSignal(SignalName.SystemEventEmitted, "android_egopromobile_ready", new Godot.Collections.Dictionary
			{
				["game_root"] = _workspace.GameRoot,
				["mods_root"] = _workspace.ModsRoot,
				["mods_count"] = _workspace.EnumerateModDirectories().Count,
				["message"] = $"已挂载安卓公共目录 {_workspace.GameRoot}（可直接将 Mod 放入 mods/）！",
			});
		}
		return true;
	}

	private void EnsureBackendInitialized()
	{
		if (_service is not null)
			return;

		bool isMobile = OS.HasFeature("android") || OS.HasFeature("ios")
			|| string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(OS.GetName(), "iOS", StringComparison.OrdinalIgnoreCase);

		string? userDataDir = OS.GetUserDataDir();
		EgoProWorkspaceLocator? androidPublicWs = (IsAndroidPlatform() && HasAndroidAllFilesAccess())
			? EgoProWorkspaceLocator.TryEnsureAndroidPublicWorkspace(userDataDir)
			: null;

		if (androidPublicWs is not null)
		{
			_workspace = androidPublicWs;
		}
		else
		{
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
		}

		InitializeServiceFromWorkspace(_workspace, deferExternalMountOnAndroid: IsAndroidPlatform());
	}

	private void InitializeServiceFromWorkspace(EgoProWorkspaceLocator ws, bool deferExternalMountOnAndroid = false)
	{
		// 首次打开游戏自动创建全部标准开放目录（external_data/、decks/、avatars/、scripts/、data/voxels/、mods/ 等）与中文使用指南（幂等不覆盖）
		try { WorkspaceBootstrapService.EnsureInitialLayoutAndGuides(ws); }
		catch (Exception ex) { GD.PushWarning($"[BackendBridge] Workspace bootstrap skipped: {ex.Message}"); }

		MountWorkspacePackages(ws);
		ExtractBundledCoreContentIfNeeded(ws);
		ExtractBundledByodPackIfPresent(ws.ExternalDataRoot);
		_userSettings = LauncherUserSettings.Load(ws.SavesRoot);
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = tid =>
		{
			if (_exitingTree) return;
			_userSettings.UiTheme = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(tid);
			SaveUserSettingsSafe();
		};
		EgoPro.GodotBridge.UI.EgoProThemes.PersistReducedMotionCallback = enabled =>
		{
			if (_exitingTree) return;
			_userSettings.ReducedMotion = enabled;
			SaveUserSettingsSafe();
		};
		EgoPro.GodotBridge.UI.EgoProThemes.SetReducedMotion(_userSettings.ReducedMotion, showToast: false, persist: false);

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

		SyncUiContent();
		_service.Mount.ScanAdditionalSpineRoot(ws.GameRoot);
		_service.Mount.ScanAdditionalSpineRoot(ws.ExternalDataRoot);

		if (deferExternalMountOnAndroid)
			ScheduleAndroidDeferredAutoMount(ws);
	}

	private static (string? ExplicitExt, bool AllowAutoDetect, string? ExtraExpansionsDir, List<ByodExternalSourceEntry> ExplicitSources) ResolveExternalMountInputs(
		EgoProWorkspaceLocator ws,
		LauncherUserSettings settings)
	{
		bool allowAutoDetect = !settings.DisableAutoDetectExternalData;
		List<ByodExternalSourceEntry> sources = settings.GetNormalizedExternalSources();

		// 若便携 external_data/ 中用户直接放入了可读的卡库/卡图/脚本/皮肤，且尚未显式列入多源列表，则自动附加叠加
		if (allowAutoDetect &&
			System.IO.Directory.Exists(ws.ExternalDataRoot) &&
			ExternalDataMount.LooksLikeCardDataDir(ws.ExternalDataRoot) &&
			ExternalDataMount.HasReadablePayload(ws.ExternalDataRoot))
		{
			string fullPortable = System.IO.Path.GetFullPath(ws.ExternalDataRoot);
			bool alreadyInList = sources.Any(s =>
				string.Equals(s.Kind, "folder", StringComparison.OrdinalIgnoreCase) &&
				string.Equals(ExternalDataMount.NormalizeSelectedRoot(s.Path), fullPortable, StringComparison.OrdinalIgnoreCase));
			if (!alreadyInList)
			{
				sources.Add(new ByodExternalSourceEntry
				{
					Id = "portable_external_data",
					Path = fullPortable,
					Kind = "folder",
					Label = "external_data (便携目录)",
					Enabled = true,
				});
			}
		}

		string? explicitExt = null;
		if (sources.Count == 0 && !string.IsNullOrWhiteSpace(settings.ExternalDataRoot) && System.IO.Directory.Exists(settings.ExternalDataRoot))
			explicitExt = settings.ExternalDataRoot;

		string? extraExpansionsDir = allowAutoDetect
			? System.IO.Path.Combine(ws.ExternalDataRoot, "expansions")
			: null;

		return (explicitExt, allowAutoDetect, extraExpansionsDir, sources);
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
		List<ByodExternalSourceEntry>? explicitSources = null;
		if (!skipExternalMount)
			(explicitExt, allowAutoDetect, extraExpansionsDir, explicitSources) = ResolveExternalMountInputs(ws, settings);

		string initLocale = !string.IsNullOrWhiteSpace(settings.Locale)
			? settings.Locale
			: (string.IsNullOrWhiteSpace(ws.Manifest.DefaultLocale) ? "zh-CN" : ws.Manifest.DefaultLocale);

		var svc = new DuelBackendService(
			explicitExternalRoot: explicitExt,
			kojoFilePath: kojoPath,
			locale: initLocale,
			workspace: ws,
			allowAutoDetectExternal: allowAutoDetect,
			extraExpansionsDir: extraExpansionsDir,
			explicitExternalSources: explicitSources);

		EraGender savedGender = EraGenderRules.Parse(settings.PlayerGender, EraGenderRules.DefaultPlayerGender);
		string savedName = string.IsNullOrWhiteSpace(settings.PlayerName)
			? EraGenderRules.DefaultPlayerName
			: settings.PlayerName;
		string savedPortrait = !string.IsNullOrWhiteSpace(settings.PlayerPortraitId)
			? settings.PlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(savedGender);
		svc.SetPlayerProfile(savedName, savedGender, savedPortrait);
		svc.SetTurnTimerSeconds(settings.TurnTimerSeconds);
		if (string.Equals(settings.DuelMode, "match_bo3", StringComparison.OrdinalIgnoreCase))
			svc.SetMatchMode(true);
		else
			svc.SetDuelMode(string.Equals(settings.DuelMode, "tag_2v2", StringComparison.OrdinalIgnoreCase));
		svc.SetDeveloperMode(settings.DeveloperMode);
		svc.SetOcgEngine(settings.OcgEngine, requireDeveloperMode: true);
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
	/// 在 Android APK（或未附带散装外置目录的单包发行版）首次启动时，将包内 <c>res://data/</c>、<c>res://scripts/</c>、
	/// <c>res://localization/</c> 幂等释放到可写工作区目录（不覆盖用户已自定义修改的同名文件），
	/// 确保纯 C# 后端 <see cref="DuelBackendService"/> 在移动端沙箱下 100% 完整加载外置 <c>.erc</c>/<c>.ers</c>/<c>.erk</c>/<c>.lua</c>。
	/// </summary>
	private static void ExtractBundledCoreContentIfNeeded(EgoProWorkspaceLocator ws)
	{
		if (Engine.IsEditorHint() || ws.ResolutionSource is "godot_project" or "explicit" or "cli_arg" or "env_var")
			return;

		ExtractResDirectoryIfMissing("res://data", ws.DataRoot);
		ExtractResDirectoryIfMissing("res://scripts", ws.ScriptsRoot);
		ExtractResDirectoryIfMissing("res://localization", ws.LocalizationRoot);
		ExtractResDirectoryIfMissing("res://mods", ws.ModsRoot);
	}

	private static void ExtractResDirectoryIfMissing(string resRoot, string destRoot)
	{
		if (string.IsNullOrWhiteSpace(destRoot))
			return;

		using DirAccess? check = DirAccess.Open(resRoot);
		if (check is null)
			return;

		var relFiles = new List<string>();
		CollectBundledResFilesRecursive(resRoot, string.Empty, relFiles);
		if (relFiles.Count == 0)
			return;

		string fullDestRoot;
		try
		{
			fullDestRoot = System.IO.Path.GetFullPath(destRoot);
			System.IO.Directory.CreateDirectory(fullDestRoot);
		}
		catch
		{
			return;
		}

		string rootPrefix = fullDestRoot.EndsWith(System.IO.Path.DirectorySeparatorChar)
			? fullDestRoot
			: fullDestRoot + System.IO.Path.DirectorySeparatorChar;

		foreach (string rel in relFiles)
		{
			if (rel.EndsWith(".import", StringComparison.OrdinalIgnoreCase) ||
				rel.EndsWith(".uid", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			string destPath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(fullDestRoot, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)));
			if (!destPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
				continue;

			// 幂等保护：用户已在开放目录编辑或放置的文件绝不覆盖
			if (System.IO.File.Exists(destPath))
				continue;

			try
			{
				using Godot.FileAccess? src = Godot.FileAccess.Open($"{resRoot}/{rel}", Godot.FileAccess.ModeFlags.Read);
				if (src is null)
					continue;

				string? parent = System.IO.Path.GetDirectoryName(destPath);
				if (!string.IsNullOrEmpty(parent))
					System.IO.Directory.CreateDirectory(parent);

				byte[] bytes = src.GetBuffer((long)src.GetLength());
				System.IO.File.WriteAllBytes(destPath, bytes);
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to extract core content '{resRoot}/{rel}': {ex.Message}");
			}
		}
	}

	private static void CollectBundledResFilesRecursive(string resDir, string relPrefix, List<string> output)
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
			if (entry is "." or "..")
				continue;

			string childRes = $"{resDir}/{entry}";
			string childRel = string.IsNullOrEmpty(relPrefix) ? entry : $"{relPrefix}/{entry}";
			if (dir.CurrentIsDir())
			{
				CollectBundledResFilesRecursive(childRes, childRel, output);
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
