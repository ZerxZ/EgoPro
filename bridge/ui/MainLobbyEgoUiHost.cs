using EgoGui.Core;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 赛博电竞风主界面 / 大厅 Godot 4.7 <c>[Tool]</c> EgoGui 宿主控件：
/// 承载标题页、主大厅、决斗模式台、任务墙、单人训练/外置 EraScript 篇章、登场卡片画廊、右侧滑出副菜单与嵌入式 3D 卡盒选择墙。
/// </summary>
[Tool]
[GlobalClass]
public partial class MainLobbyEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void StartDuelFromLobbyRequestedEventHandler(
		string modeKey, string playerDeckId, string botDeckId, string partnerDeckId, string opp2DeckId, bool spectate, bool startVnStory);
	[Signal] public delegate void OpenDeckEditorRequestedEventHandler();
	[Signal] public delegate void OpenCharacterEditorRequestedEventHandler();
	[Signal] public delegate void OpenSettingsRequestedEventHandler();
	[Signal] public delegate void StartSolitairePracticeRequestedEventHandler(string deckId);
	[Signal] public delegate void LobbyActionRequestedEventHandler(string action);
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);

	private int _editorPreviewScreen = (int)LobbyScreen.Home;

	[Export(PropertyHint.Enum, "Title,Home,DuelModeHub,MissionBoard,SoloHub,SoloGateList,SoloGateDetail,FeaturedCards,Credits,SpineGallery,WorldEntry,WorldNewGame,WorldLoadGame,CgGallery")]
	public int EditorPreviewScreen
	{
		get => _editorPreviewScreen;
		set
		{
			_editorPreviewScreen = Math.Clamp(value, 0, (int)LobbyScreen.CgGallery);
			if (Engine.IsEditorHint())
			{
				_state.CurrentScreen = (LobbyScreen)_editorPreviewScreen;
				ApplyEditorPreviewState();
			}
		}
	}

	private readonly MainLobbyState _state = new();
	private readonly Dictionary<string, (Texture2D? Texture, float Aspect)> _staticArtCache = new(StringComparer.OrdinalIgnoreCase);
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;

	protected override bool NeedsContinuousRedraw => !ReducedMotion && !LowEffectsMode;
	private string _playerGenderKey = "male";
	private string _playerAvatarPath = "";

	public override void _Ready()
	{
		MainLobbyViews.Callbacks callbacks = BuildCallbacks();
		RenderCallback = ui => MainLobbyViews.RenderAll(ui, this, _state, in callbacks);

		if (Engine.IsEditorHint())
		{
			_state.CurrentScreen = (LobbyScreen)_editorPreviewScreen;
			ApplyEditorPreviewState();
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				sync_catalog_snapshot(_bridge.get_catalog_snapshot());
				_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
				_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
			}
			else
			{
				RefreshPlayerAvatarTexture();
				BuildSoloGates();
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_artLoader?.Dispose();
		_artLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		float dt = (float)Math.Clamp(delta, 0.0001, 0.05);
		_state.Tick(dt, IsVisibleInTree() && !ReducedMotion && !LowEffectsMode && !LeftDownThisFrame);

		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			int uploadBudget = IsMobilePlatform ? 2 : 4;
			if (_artLoader?.PumpGpuUploads(this, uploadBudget) == true)
				QueueRedraw();
			else if (_state.CurrentScreen == LobbyScreen.Title && !ReducedMotion && !LowEffectsMode)
				QueueRedraw();

			if (_state.CurrentScreen == LobbyScreen.SpineGallery)
			{
				var g = _state.SpineGallery;
				if (g.ActiveInstance is { } inst && !g.Paused)
				{
					inst.TimeScale = g.TimeScale;
					inst.Update(dt);
					QueueRedraw();
				}
			}
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			_state.SyncOverlayStackWithFocus(FocusNavigator.FocusedId);
			HandleKeyboardShortcuts();
			SyncLobbyNativeLineEdits();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeCancelAction(allowWhenLineEditFocused: true))
		{
			handle_back_action();
			return;
		}

		if (NavMenuThisFrame && !HasAnyNativeLineEditFocus())
		{
			if (_state.CurrentScreen == LobbyScreen.Title)
			{
				_state.NavigateTo(LobbyScreen.Home);
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (!_state.NoticeDialogOpen && string.IsNullOrEmpty(_state.ActiveDeckPickerSeat))
			{
				_state.SubmenuOpen = !_state.SubmenuOpen;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
		}

		int pageStep = ConsumePageStep();
		if (pageStep != 0 && !_state.HasAnyModalOverlay)
		{
			if (_state.CurrentScreen == LobbyScreen.CgGallery && _state.CgGallery.IsViewerOpen)
			{
				if (_state.CgGallery.StepViewer(_state.CgGallerySnapshot, pageStep))
				{
					EmitSfx("button");
					QueueRedraw();
				}
				return;
			}
			if (_state.CurrentScreen == LobbyScreen.MissionBoard)
			{
				_state.MissionCategoryIdx = (_state.MissionCategoryIdx + pageStep + 5) % 5;
				_state.MissionScroll.ResetScroll();
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (_state.CurrentScreen == LobbyScreen.WorldLoadGame && _state.LoadSaveAreaTab == 0)
			{
				_state.LoadSavePageIndex = (_state.LoadSavePageIndex + pageStep + 10) % 10;
				_state.WorldSaveListScroll.ResetScroll();
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (_state.CurrentScreen == LobbyScreen.WorldNewGame && !_state.HasAnyModalOverlay)
			{
				_state.NewGameStep = Math.Clamp(_state.NewGameStep + pageStep, 0, 2);
				EmitSfx("button");
				QueueRedraw();
				return;
			}
		}

		if (_state.CurrentScreen == LobbyScreen.CgGallery && _state.CgGallery.IsViewerOpen && !_state.HasAnyModalOverlay)
		{
			if (ConsumeShortcut(Key.H))
			{
				_state.CgGallery.HideViewerHud = !_state.CgGallery.HideViewerHud;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (NavDirThisFrame is EgoNavDir.Left or EgoNavDir.Right)
			{
				if (_state.CgGallery.StepViewer(_state.CgGallerySnapshot, NavDirThisFrame == EgoNavDir.Right ? 1 : -1))
				{
					EmitSfx("button");
					QueueRedraw();
				}
				return;
			}
		}

		if (_state.CurrentScreen == LobbyScreen.Title &&
			!_state.HasAnyModalOverlay && !FocusNavigator.ActivatedId.IsValid &&
			(NavAcceptThisFrame || ConsumeShortcut(Key.Enter) || ConsumeShortcut(Key.KpEnter) || ConsumeShortcut(Key.Space)))
		{
			_state.NavigateTo(LobbyScreen.Home);
			EmitSfx("button");
			QueueRedraw();
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_lobby(bool startAtTitle = false)
	{
		if (Engine.IsEditorHint()) return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			UiFontScale = _bridge.UserSettings.UiFontScale;
			if (_artLoader is null)
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
			else
				_artLoader.UpdateMount(svc.Mount);
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		}

		_state.SubmenuOpen = false;
		_state.ActiveDeckPickerSeat = "";
		_state.NoticeDialogOpen = false;
		_state.SoloNodeDrawerOpen = false;
		_state.InspectedFeaturedCardCode = 0;
		_state.CreditsPanel.CloseOverlayIfOpen();
		_state.History.Clear();
		_state.HistoryReturnFocus.Clear();
		_state.OverlayStack.Clear(snap: true);
		_state.LastCapturedFocusId = default;
		_state.CurrentScreen = startAtTitle ? LobbyScreen.Title : LobbyScreen.Home;
		Visible = true;
		QueueRedraw();
	}

	public void close_lobby()
	{
		_state.SubmenuOpen = false;
		_state.ActiveDeckPickerSeat = "";
		_state.NoticeDialogOpen = false;
		_state.CreditsPanel.CloseOverlayIfOpen();
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	public bool is_lobby_open() => Visible;

	public bool is_on_title_screen() => Visible && _state.CurrentScreen == LobbyScreen.Title;

	public void open_credits(string inspectLicenseId = "")
	{
		_state.CreditsPanel.ActiveSectionIdx = 0;
		_state.CreditsScroll.ResetScroll();
		_state.NavigateTo(LobbyScreen.Credits);
		if (!string.IsNullOrWhiteSpace(inspectLicenseId))
		{
			_state.CreditsPanel.SelectedLicenseId = inspectLicenseId;
			_state.CreditsPanel.LicenseModalScroll.ResetScroll();
		}
		Visible = true;
		QueueRedraw();
	}

	public bool handle_back_action()
	{
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return true;
		}
		if (_state.NavigateBack(out EgoId restoreFocus))
		{
			if (restoreFocus.IsValid)
				RequestFocus(restoreFocus);
			else
				MarkDirty(2);
			EmitSfx("button");
			return true;
		}
		return false;
	}

	public override void set_ui_font_scale(float uiFontScale)
	{
		UiFontScale = uiFontScale <= 0.05f ? 0f : Math.Clamp(uiFontScale, 0.85f, MaxAccessibleFontScale);
		QueueRedraw();
	}

	public void select_player_deck_by_id(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId)) return;
		for (int i = 0; i < _state.PlayerDecks.Count; i++)
		{
			if (string.Equals(_state.PlayerDecks[i].Id, deckId, StringComparison.OrdinalIgnoreCase))
			{
				_state.SelectedPlayerDeckIdx = i;
				break;
			}
		}
		QueueRedraw();
	}

	public void notify_duel_completed()
	{
		_state.SessionDuelsPlayed++;
		_bridge?.Service?.LobbyProgression.RecordMissionProgress("play_duel", 1, additive: true);
		SyncLobbyProgressionFromBackend(showPendingToasts: true);
	}

	public void notify_deck_editor_visited()
	{
		_state.SessionDeckEdits++;
		_bridge?.Service?.LobbyProgression.RecordMissionProgress("open_deck_editor", 1, additive: true);
		SyncLobbyProgressionFromBackend(showPendingToasts: false);
	}

	public void sync_session_progress(int duelsPlayed, int practiceRuns, int deckEdits)
	{
		DuelBackendService? svc = _bridge?.Service;
		if (duelsPlayed > _state.SessionDuelsPlayed)
		{
			_state.SessionDuelsPlayed = duelsPlayed;
			svc?.LobbyProgression.RecordMissionProgress("play_duel", duelsPlayed);
		}
		if (practiceRuns > _state.SessionPracticeRuns)
		{
			_state.SessionPracticeRuns = practiceRuns;
			svc?.LobbyProgression.RecordMissionProgress("solo_practice", practiceRuns);
		}
		if (deckEdits > _state.SessionDeckEdits)
		{
			_state.SessionDeckEdits = deckEdits;
			svc?.LobbyProgression.RecordMissionProgress("open_deck_editor", deckEdits);
		}
		SyncLobbyProgressionFromBackend(showPendingToasts: true);
		QueueRedraw();
	}

	public void refresh_after_external_data_change()
	{
		if (Engine.IsEditorHint()) return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is { } svc)
		{
			_artLoader?.ClearPendingQueue();
			_artLoader?.UpdateMount(svc.Mount);
			ClearDynamicLruTextures();
			CgImageTextureLoader.ClearCache();
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		}
		QueueRedraw();
	}

	public void sync_catalog_snapshot(Godot.Collections.Dictionary cat)
	{
		if (cat.Count == 0) return;
		RefreshLobbyCast();

		_state.PlayerName = ReadStr(cat, "player_name", EraGenderRules.DefaultPlayerName);
		_playerGenderKey = ReadStr(cat, "player_gender", "male");
		_state.PlayerGenderLabel = ReadStr(cat, "player_gender_label", "男性");
		_state.TotalCardCount = ReadInt(cat, "total_card_count", 0);
		_state.HasExternalData = ReadBool(cat, "has_external_data", false);
		_state.ExternalClientKind = ReadStr(cat, "external_client_kind", "内置原创星光卡包");
		_state.HasExternalEraScript = ReadBool(cat, "has_external_era_script", false);
		_state.LoadedScriptsCount = ReadInt(cat, "loaded_scripts_count", 0);
		_state.ModsCount = ReadInt(cat, "mods_count", 0);
		_state.DeveloperMode = ReadBool(cat, "developer_mode", false);
		_state.OcgEngine = _state.DeveloperMode ? ReadStr(cat, "ocg_engine", "native") : "native";
		_state.TurnTimerSeconds = ReadInt(cat, "turn_timer_seconds", 0);

		string notice = ReadStr(cat, "launcher_notice", "");
		if (!string.IsNullOrWhiteSpace(notice))
			_state.LauncherNotice = notice;

		if (cat.ContainsKey("avatars") && cat["avatars"].VariantType == Variant.Type.Dictionary)
		{
			var av = cat["avatars"].AsGodotDictionary();
			_playerAvatarPath = ReadStr(av, "player", "");
		}
		RefreshPlayerAvatarTexture();

		if (_state.HasExternalData || _state.HasExternalEraScript)
			_bridge?.Service?.LobbyProgression.RecordMissionProgress("byod_mount", 1);

		string prevPlayerId = MainLobbyViews.GetSelectedPlayerDeck(_state)?.Id ?? "";
		string prevBotId = MainLobbyViews.GetSelectedBotDeck(_state)?.Id ?? "";

		_state.PlayerDecks.Clear();
		if (cat.ContainsKey("player_decks") && cat["player_decks"].VariantType == Variant.Type.Array)
		{
			foreach (Variant v in cat["player_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.PlayerDecks.Add(ParseDeckItem(v.AsGodotDictionary()));
		}

		_state.BotDecks.Clear();
		if (cat.ContainsKey("bot_decks") && cat["bot_decks"].VariantType == Variant.Type.Array)
		{
			foreach (Variant v in cat["bot_decks"].AsGodotArray())
				if (v.VariantType == Variant.Type.Dictionary)
					_state.BotDecks.Add(ParseDeckItem(v.AsGodotDictionary()));
		}

		string prefPlayerId = ReadStr(cat, "selected_player_deck_id", prevPlayerId);
		string prefBotId = ReadStr(cat, "selected_bot_deck_id", prevBotId);
		string prefPartnerId = ReadStr(cat, "selected_partner_deck_id", "");
		string prefOpp2Id = ReadStr(cat, "selected_opp2_deck_id", "");

		_state.SelectedPlayerDeckIdx = FindDeckIndex(_state.PlayerDecks, prefPlayerId, _state.SelectedPlayerDeckIdx);
		_state.SelectedBotDeckIdx = FindDeckIndex(_state.BotDecks, prefBotId, _state.SelectedBotDeckIdx);
		_state.SelectedPartnerDeckIdx = FindDeckIndex(_state.PlayerDecks, prefPartnerId, _state.SelectedPartnerDeckIdx);
		_state.SelectedOpp2DeckIdx = FindDeckIndex(_state.BotDecks, prefOpp2Id, _state.BotDecks.Count > 1 ? 1 : 0);

		string duelMode = ReadStr(cat, "duel_mode", "single_1v1");
		if (duelMode == "tag_2v2") _state.SelectedDuelModeIdx = 2;
		else if (duelMode == "match_bo3") _state.SelectedDuelModeIdx = 1;

		if (_bridge?.Service is { } svc && _artLoader is not null)
			_artLoader.UpdateMount(svc.Mount);

		BuildSoloGates();
		QueueRedraw();
	}

	// =========================================================================
	// Callbacks & Art / Data Resolution
	// =========================================================================

	private MainLobbyViews.Callbacks BuildCallbacks() => new(
		StartDuel: (modeKey, pDeck, bDeck, ptDeck, b2Deck, spectate, startVn) =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.StartDuelFromLobbyRequested, modeKey, pDeck, bDeck, ptDeck, b2Deck, spectate, startVn);
		},
		OpenDeckEditor: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenDeckEditorRequested);
		},
		OpenCharacterEditor: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenCharacterEditorRequested);
		},
		OpenSettings: () =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.OpenSettingsRequested);
		},
		StartSolitairePractice: deckId =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.StartSolitairePracticeRequested, deckId ?? "");
		},
		EmitLobbyAction: action =>
		{
			if (Engine.IsEditorHint()) return;
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, action ?? "");
		},
		ResolveCardArt: ResolveCardArtVisual,
		LookupCard: code =>
		{
			if (code <= 0) return null;
			if (Engine.IsEditorHint())
				return BuildEditorPreviewCard(code);
			DuelBackendService? svc = _bridge?.Service;
			return svc is not null && svc.NamedCards.TryGetCard(code, out NamedCard? nc) ? nc : null;
		},
		ResolveMonsterGender: code =>
			_bridge?.Service?.MonsterGenders.GetMonsterGender(code) ?? EraGenderRules.DefaultMonsterGender,
		GetCosmetics: () => _bridge?.Service?.Cosmetics,
		GetSpineCatalog: () => _bridge?.SpineService?.Catalog ?? SpineAssetCatalog.Empty,
		SelectSpineDescriptor: SelectSpineGalleryDescriptor,
		RefreshWorldSaves: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			QueueRedraw();
		},
		QuickContinueWorld: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.QuickContinueLatestWorld();
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("继续游戏", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		StartNewWorldGame: opts =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.StartNewWorldGame(opts);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("开始新游戏", res.Message, EgoStatusIntent.Danger, 3.0f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("duel_start");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		LoadWorldSaveSlot: slotId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.LoadWorldFromSlot(slotId);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("读取存档", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		DeleteWorldSaveSlot: slotId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.DeleteWorldSaveSlot(slotId);
			_state.WorldSaveCatalog = res.Catalog;
			EgoProThemes.NotifyToast("删除存档", res.Message, res.Success ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.2f);
			EmitSfx(res.Success ? "cancel" : "button");
			QueueRedraw();
		},
		ClaimMission: missionId =>
		{
			if (Engine.IsEditorHint() || _bridge?.Service is not { } svc) return;
			svc.LobbyProgression.RecordMissionProgress("visit_mission", 1);
			LobbyRewardClaimResult res = svc.LobbyProgression.ClaimMission(missionId);
			SyncLobbyProgressionFromBackend(showPendingToasts: false);
			if (res.Success)
			{
				EgoProThemes.NotifyToast("任务奖励已领取", res.Message, EgoStatusIntent.Success, 3.2f);
				EmitSfx("button");
			}
			else
			{
				EgoProThemes.NotifyToast("任务提示", res.Message, EgoStatusIntent.Info, 2.2f);
			}
			QueueRedraw();
		},
		ClaimAllMissions: () =>
		{
			if (Engine.IsEditorHint() || _bridge?.Service is not { } svc) return;
			svc.LobbyProgression.RecordMissionProgress("visit_mission", 1);
			LobbyRewardClaimResult res = svc.LobbyProgression.ClaimAllMissions();
			SyncLobbyProgressionFromBackend(showPendingToasts: false);
			if (res.Success)
			{
				EgoProThemes.NotifyToast("全部任务奖励已领取", res.Message, EgoStatusIntent.Success, 3.5f);
				EmitSfx("button");
			}
			QueueRedraw();
		},
		NotifySoloNodeLaunched: nodeId =>
		{
			if (Engine.IsEditorHint() || _bridge?.Service is not { } svc) return;
			LobbyRewardClaimResult? res = svc.LobbyProgression.RecordSoloNodeLaunched(nodeId);
			SyncLobbyProgressionFromBackend(showPendingToasts: false);
			if (res is { Success: true })
			{
				svc.LobbyProgression.ConsumePendingRewardToasts();
				EgoProThemes.NotifyToast("单人演练首通奖励", res.Message, EgoStatusIntent.Success, 3.2f);
			}
			QueueRedraw();
		},
		NotifyMissionProgress: missionId =>
		{
			if (Engine.IsEditorHint() || _bridge?.Service is not { } svc) return;
			svc.LobbyProgression.RecordMissionProgress(missionId, 1, additive: true);
			SyncLobbyProgressionFromBackend(showPendingToasts: false);
			QueueRedraw();
		},
		ListPlayerPortraits: filter =>
			_bridge?.GetPlayerPortraitCatalog().ListPortraits(filter)
			?? PlayerPortraitCatalog.BuiltInPortraits.Where(p => p.MatchesGenderFilter(filter)).ToList(),
		ResolvePlayerPortrait: (portraitId, fallbackGender) =>
			PlayerPortraitTextureLoader.ResolveForHost(this, _bridge?.Service?.PlayerPortraits, portraitId, fallbackGender),
		ImportCustomPlayerPortrait: genderTag => OpenCustomPortraitPickerDialog(genderTag),
		RefreshWorldSavesForCharacter: charId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			_state.SelectedSaveCharacterId = charId ?? "";
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog(string.IsNullOrWhiteSpace(charId) ? null : charId);
			QueueRedraw();
		},
		LoadWorldCharacterSlot: (charId, slotId, isAuto) =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = isAuto
				? _bridge.LoadWorldAutoSlot(charId, slotId)
				: _bridge.LoadWorldManualSlot(charId, slotId);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("读取存档", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		DeleteWorldCharacterSlot: (charId, slotId, isAuto) =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = isAuto
				? _bridge.DeleteWorldAutoSlot(charId, slotId)
				: _bridge.DeleteWorldManualSlot(charId, slotId);
			_state.WorldSaveCatalog = res.Catalog;
			EgoProThemes.NotifyToast("删除存档", res.Message, res.Success ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.2f);
			EmitSfx(res.Success ? "cancel" : "button");
			QueueRedraw();
		},
		DeleteWorldCharacter: charId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.DeleteWorldCharacter(charId);
			_state.WorldSaveCatalog = res.Catalog;
			_state.SelectedSaveCharacterId = res.Catalog.ViewedCharacterId;
			EgoProThemes.NotifyToast("删除角色存档", res.Message, res.Success ? EgoStatusIntent.Info : EgoStatusIntent.Warning, 2.6f);
			EmitSfx(res.Success ? "cancel" : "button");
			QueueRedraw();
		},
		QuickContinueCharacter: charId =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			WorldSaveActionResult res = _bridge.QuickContinueLatestWorld(charId);
			_state.WorldSaveCatalog = res.Catalog;
			if (!res.Success)
			{
				EgoProThemes.NotifyToast("继续游戏", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
				return;
			}
			sync_catalog_snapshot(_bridge.get_catalog_snapshot());
			EmitSfx("button");
			EmitSignal(SignalName.LobbyActionRequested, "open_rpg_world");
		},
		RefreshCgGallery: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
			QueueRedraw();
		},
		ToggleCgFavorite: cgId =>
		{
			if (Engine.IsEditorHint() || _bridge is null || string.IsNullOrWhiteSpace(cgId)) return;
			var (found, isFav) = _bridge.ToggleCgFavorite(cgId);
			if (found)
			{
				_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
				EgoProThemes.NotifyToast("CG 收藏", isFav ? "已加入个人 CG 收藏夹" : "已取消收藏", EgoStatusIntent.Info, 1.8f);
			}
			QueueRedraw();
		},
		UnlockAllCgs: () =>
		{
			if (Engine.IsEditorHint() || _bridge is null) return;
			int n = _bridge.UnlockAllCgs();
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
			EgoProThemes.NotifyToast("CG 鉴赏室", n > 0 ? $"已预览解锁全部 {n} 张未收集 CG！" : "全部 CG 均已解锁", EgoStatusIntent.Success, 2.4f);
			QueueRedraw();
		},
		ResolveCgTexture: (path, fullRes) => CgImageTextureLoader.ResolveForHost(this, path, fullRes),
		ResolveStaticArt: ResolveLobbyStaticArt,
		OpenPortraitPicker: () => EmitSignal(SignalName.PortraitPickerRequested, ""),
		PlaySfx: EmitSfx);

	private (ulong TextureId, float Aspect) ResolveLobbyStaticArt(string key)
	{
		if (string.IsNullOrWhiteSpace(key))
			return (0UL, 16f / 9f);

		if (!_staticArtCache.TryGetValue(key, out var cached))
		{
			string resPath = _lobbyArtPaths.TryGetValue(key, out string? portraitPath) ? portraitPath : key switch
			{
				"bg:academy" => "res://assets/backgrounds/dist_academy.jpg",
				"bg:observatory" => "res://assets/backgrounds/dist_observatory.jpg",
				"brand:title" => "res://assets/branding/egoaltersphere_logo_zh.png",
				"bg:registration" => "res://assets/backgrounds/dist_starlight_city.jpg",
				"cg:tushan_first_meeting" => "res://assets/cg/cg_tushan_first_meeting.png",
				_ => "",
			};

			Texture2D? tex = null;
			float asp = key.StartsWith("npc:", StringComparison.Ordinal) ? 0.684f : (16f / 9f);
			if (!string.IsNullOrEmpty(resPath))
			{
				try
				{
					string abs = System.IO.Path.IsPathRooted(resPath) ? resPath : ProjectSettings.GlobalizePath(resPath);
					if (System.IO.File.Exists(abs))
					{
						byte[] bytes = System.IO.File.ReadAllBytes(abs);
						using var img = new Image();
						string ext = System.IO.Path.GetExtension(abs).ToLowerInvariant();
						Error err = ext switch
						{
							".png" => img.LoadPngFromBuffer(bytes),
							".jpg" or ".jpeg" => img.LoadJpgFromBuffer(bytes),
							".webp" => img.LoadWebpFromBuffer(bytes),
							_ => img.Load(abs),
						};
						if (err == Error.Ok && !img.IsEmpty())
						{
							int w = img.GetWidth();
							int h = img.GetHeight();
							asp = h > 0 ? w / (float)h : asp;
							int maxDim = key.StartsWith("npc:", StringComparison.Ordinal) ? 1024 : 1600;
							if (w > maxDim || h > maxDim)
							{
								float sc = maxDim / (float)Math.Max(w, h);
								img.Resize(Math.Max(1, (int)MathF.Round(w * sc)), Math.Max(1, (int)MathF.Round(h * sc)), Image.Interpolation.Lanczos);
							}
							tex = ImageTexture.CreateFromImage(img);
						}
					}
					else if (ResourceLoader.Exists(resPath))
					{
						tex = ResourceLoader.Load<Texture2D>(resPath);
						if (tex is not null)
						{
							Vector2 sz = tex.GetSize();
							if (sz.Y > 1f) asp = sz.X / sz.Y;
						}
					}
				}
				catch
				{
				}
			}
			cached = (tex, asp);
			_staticArtCache[key] = cached;
		}

		if (cached.Texture is null)
			return (0UL, cached.Aspect);
		ulong tid = RegisterTexture($"lobby_static:{key}", cached.Texture);
		return (tid, cached.Aspect);
	}

	private void OpenCustomPortraitPickerDialog(string genderTag)
	{
		if (Engine.IsEditorHint() || _bridge is null)
			return;
		var dlg = new FileDialog
		{
			FileMode = FileDialog.FileModeEnum.OpenFile,
			Access = FileDialog.AccessEnum.Filesystem,
			Title = "导入自定义玩家立绘（PNG / JPG / WebP）",
			Filters = ["*.png, *.jpg, *.jpeg, *.webp ; 立绘图片"],
			UseNativeDialog = true,
		};
		dlg.FileSelected += path =>
		{
			var res = _bridge.ImportCustomPlayerPortrait(path, genderTag);
			if (res.Success && res.Option is not null)
			{
				_state.NewGamePlayerPortraitId = res.Option.Id;
				_state.NewGamePortraitFilter = "custom";
				EgoProThemes.NotifyToast("导入自定义立绘", res.Message, EgoStatusIntent.Success, 2.6f);
				EmitSfx("button");
			}
			else
			{
				EgoProThemes.NotifyToast("导入失败", res.Message, EgoStatusIntent.Warning, 2.8f);
				EmitSfx("cancel");
			}
			QueueRedraw();
			dlg.QueueFree();
		};
		dlg.Canceled += () => dlg.QueueFree();
		AddChild(dlg);
		dlg.PopupCenteredRatio(0.68f);
	}

	private void SelectSpineGalleryDescriptor(SpineAssetDescriptor desc)
	{
		var g = _state.SpineGallery;
		var svc = _bridge?.SpineService;
		if (svc is null)
		{
			g.StatusMessage = "Spine 服务尚未初始化";
			return;
		}

		int gen = ++g.LoadGeneration;
		g.ActiveKey = desc.Key;
		g.ActiveDescriptor = desc;
		g.ActiveInstance = null;
		g.IsLoading = true;
		g.StatusMessage = $"正在加载 {desc.Key}...";

		svc.RequestDescriptor(desc, gen, (asset, error) =>
		{
			if (g.LoadGeneration != gen)
				return;

			g.IsLoading = false;
			if (asset is null)
			{
				g.StatusMessage = string.IsNullOrWhiteSpace(error) ? $"加载失败: {desc.Key}" : $"加载失败: {error}";
				QueueRedraw();
				return;
			}

			var inst = asset.CreateInstance();
			inst.TimeScale = g.TimeScale;
			if (!string.IsNullOrWhiteSpace(desc.PreferredSkin))
				inst.SetSkin(desc.PreferredSkin);
			string? anim = inst.ResolveDefaultAnimationName(desc.PreferredAnimation);
			if (anim is not null)
				inst.SetAnimation(0, anim, g.Loop, 0f);

			g.ActiveInstance = inst;
			g.Paused = false;
			g.StatusMessage = "";
			QueueRedraw();
		});
		QueueRedraw();
	}

	private CyberDeckBoxCard.CardVisual ResolveCardArtVisual(int code)
	{
		if (code <= 0 || Engine.IsEditorHint())
			return default;

		int cardType = 0;
		int attr = 0;
		int alias = 0;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out NamedCard? nc) && nc is not null)
		{
			cardType = nc.Type;
			attr = nc.Attribute;
			alias = nc.Alias;
		}

		if (_artLoader is null && _bridge?.Service is { } svc)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);

		ulong texId = _artLoader is not null
			? _artLoader.RequestOrGetTextureId(this, code, alias, cardType, attr, highRes: false)
			: 0UL;
		return new CyberDeckBoxCard.CardVisual(texId, cardType);
	}

	private void SyncLobbyNativeLineEdits()
	{
		BeginNativeLineEditSync();
		bool showNewGameName = IsVisibleInTree()
			&& _state.CurrentScreen == LobbyScreen.WorldNewGame
			&& !_state.HasAnyModalOverlay
			&& _state.NewGameStep == 1
			&& _state.NewGameNameInputRect.Width > 20f;
		if (showNewGameName)
		{
			SyncNativeLineEdit(
				"newgame_player_name",
				_state.NewGameNameInputRect,
				_state.NewGamePlayerName,
				$"输入姓名（默认{EraGenderRules.DefaultPlayerName}）",
				onChanged: txt => _state.NewGamePlayerName = txt,
				visible: true,
				fontSize: 14f);
		}
		bool showDeckSearch = IsVisibleInTree()
			&& !string.IsNullOrEmpty(_state.ActiveDeckPickerSeat)
			&& !_state.NoticeDialogOpen
			&& _state.DeckPickerSearchRect.Width > 20f;
		if (showDeckSearch)
		{
			SyncNativeLineEdit(
				"lobby_deck_search",
				_state.DeckPickerSearchRect,
				_state.DeckPickerSearch,
				"输入卡组名关键词筛选...",
				onChanged: txt =>
				{
					_state.DeckPickerSearch = txt;
					_state.DeckPickerScroll.ResetScroll();
				},
				visible: true,
				fontSize: 13.5f);
		}
		bool showSpineSearch = IsVisibleInTree()
			&& _state.CurrentScreen == LobbyScreen.SpineGallery
			&& !_state.HasAnyModalOverlay
			&& _state.SpineGallery.SearchBoxRect.Width > 20f;
		if (showSpineSearch)
		{
			SyncNativeLineEdit(
				"lobby_spine_search",
				_state.SpineGallery.SearchBoxRect,
				_state.SpineGallery.SearchQuery,
				"搜索卡密 / 卡名 / 骨骼 ID...",
				onChanged: txt =>
				{
					_state.SpineGallery.SearchQuery = txt;
					_state.SpineGallery.ListScroll.ResetScroll();
				},
				visible: true,
				fontSize: 13f);
		}
		EndNativeLineEditSync();
	}

	private void RefreshPlayerAvatarTexture()
	{
		Texture2D tex = DuelAvatarRegistry.ResolveAvatarTexture("player", _playerAvatarPath, _playerGenderKey);
		_state.PlayerAvatarTexId = RegisterTexture("lobby_avatar:player", tex);
	}

	private void EmitSfx(string key)
	{
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaySfxRequested, key);
	}

	// =========================================================================
	// Declarative Solo Gates & Missions Sync (data/solo/gates.erc + data/missions/missions.erc)
	// =========================================================================

	private void BuildSoloGates() =>
		SyncLobbyProgressionFromBackend(showPendingToasts: true);

	private void SyncLobbyProgressionFromBackend(bool showPendingToasts)
	{
		_state.SoloGates.Clear();
		_state.Missions.Clear();

		string firstPlayerDeck = _state.PlayerDecks.Count > 0 ? _state.PlayerDecks[0].Id : "builtin:starlight_aria";
		string firstBotDeck = _state.BotDecks.Count > 0 ? _state.BotDecks[0].Id : "builtin:vanguard_leon";

		if (!Engine.IsEditorHint() && _bridge?.Service is { } svc)
		{
			IReadOnlyList<LobbySoloGateView> gates = svc.LobbyProgression.GetSoloGates(
				_state.HasExternalEraScript,
				_state.LoadedScriptsCount);

			foreach (LobbySoloGateView g in gates)
			{
				string resolvedPlayerDeck = !string.IsNullOrWhiteSpace(g.PlayerDeckId) ? g.PlayerDeckId : firstPlayerDeck;
				string resolvedBotDeck = !string.IsNullOrWhiteSpace(g.BotDeckId) ? g.BotDeckId : firstBotDeck;
				int[] featured = g.FeaturedCardCodes.Count > 0
					? CollectFeaturedCards(resolvedPlayerDeck, g.FeaturedCardCodes.ToArray())
					: CollectFeaturedCards(resolvedPlayerDeck, _state.PlayerDecks.FirstOrDefault()?.PickupCodes);
				int cover = g.CoverCardCode > 0 ? g.CoverCardCode : (featured.Length > 0 ? featured[0] : 0);

				var nodes = g.Nodes.Select(static n => new MainLobbyState.SoloNodeItem(
					Id: n.Id,
					KindLabel: n.KindLabel,
					NodeKind: n.NodeKind,
					Glyph: n.Glyph,
					DifficultyStars: n.DifficultyStars,
					Title: n.Title,
					Summary: n.Summary,
					RewardLabel: n.RewardLabel,
					Completed: n.Completed)).ToList();

				_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
					Id: g.Id,
					Title: g.Title,
					CategoryTag: g.CategoryTag,
					ShortSubtitle: g.ShortSubtitle,
					Overview: g.Overview,
					AccentTop: EgoColor.FromHex(g.AccentTopHex),
					AccentBot: EgoColor.FromHex(g.AccentBotHex),
					CoverCardCode: cover,
					PlayerDeckId: resolvedPlayerDeck,
					BotDeckId: resolvedBotDeck,
					FeaturedCardCodes: featured,
					IsExternalEraScript: g.IsExternalEraScript,
					HasNewAlert: g.HasNewAlert,
					Nodes: nodes,
					ModeKey: g.ModeKey));
			}

			string lastGateId = svc.LobbyProgression.LastPlayedSoloGateId;
			if (!string.IsNullOrWhiteSpace(lastGateId))
			{
				int lastIdx = _state.SoloGates.FindIndex(x => string.Equals(x.Id, lastGateId, StringComparison.OrdinalIgnoreCase));
				if (lastIdx >= 0)
					_state.LastPlayedSoloGateIdx = lastIdx;
			}

			foreach (LobbyMissionView m in svc.LobbyProgression.GetMissions())
			{
				_state.Missions.Add(new MainLobbyState.MissionItem
				{
					Id = m.Id,
					Category = m.Category,
					Title = m.Title,
					Current = m.Current,
					Target = m.Target,
					RewardGlyph = m.RewardGlyph,
					RewardText = m.RewardText,
					RightMeta = m.RightMeta,
					Claimed = m.Claimed,
				});
			}

			if (showPendingToasts)
			{
				foreach (string toast in svc.LobbyProgression.ConsumePendingRewardToasts())
				{
					EgoProThemes.NotifyToast("单人试炼首通奖励", toast, EgoStatusIntent.Success, 3.6f);
				}
			}
		}
		else
		{
			// Minimal Godot Editor [Tool] WYSIWYG preview sample when BackendBridge is inactive
			_state.SoloGates.Add(new MainLobbyState.SoloGateItem(
				Id: "preview_gate",
				Title: "星光咏叹 · 展开入门 (预览)",
				CategoryTag: "基础训练 · 单人试手",
				ShortSubtitle: "编辑器预览样本 · 运行时从 data/solo/gates.erc 加载",
				Overview: "运行时由纯 C# LobbyProgressionService 从 data/solo/gates.erc 加载并持久化通关奖励。",
				AccentTop: EgoColor.FromRgba(16, 62, 86, 244),
				AccentBot: EgoColor.FromRgba(8, 22, 42, 248),
				CoverCardCode: 90000101,
				PlayerDeckId: firstPlayerDeck,
				BotDeckId: firstBotDeck,
				FeaturedCardCodes: [90000101, 90000102],
				IsExternalEraScript: false,
				HasNewAlert: true,
				Nodes:
				[
					new("preview_1", "练习", "practice", "⚔", 1, "单人试手 (预览)", "编辑器预览关卡节点。", "+120 DP", false),
				]));

			_state.Missions.Add(new MainLobbyState.MissionItem
			{
				Id = "preview_mission",
				Category = "daily",
				Title = "查看任务与系统指引 (预览)",
				Current = 1,
				Target = 1,
				RewardGlyph = "✦",
				RewardText = "+100 DP",
				RightMeta = "日常热身",
			});
		}

		_state.SelectedSoloGateIdx = Math.Clamp(_state.SelectedSoloGateIdx, 0, Math.Max(0, _state.SoloGates.Count - 1));
		_state.LastPlayedSoloGateIdx = Math.Clamp(_state.LastPlayedSoloGateIdx, 0, Math.Max(0, _state.SoloGates.Count - 1));
	}

	private int[] CollectFeaturedCards(string deckId, int[]? fallbackPickups)
	{
		var ordered = new List<int>(24);
		var seen = new HashSet<int>();

		if (_bridge?.Service is { } svc && !string.IsNullOrWhiteSpace(deckId))
		{
			try
			{
				DeckPreviewData? preview = svc.DeckWorkspace.QuickLoadDeckPreview(deckId);
				if (preview is not null)
				{
					foreach (int c in preview.PickupCodes)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Extra)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Main)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
					foreach (int c in preview.Side)
						if (c > 0 && seen.Add(c)) ordered.Add(c);
				}
			}
			catch
			{
				// 某些内置/外部只读卡组若预览不可用则平滑回退到 PickupCodes / 全部卡库前若干张
			}
		}

		if (fallbackPickups is not null)
		{
			foreach (int c in fallbackPickups)
				if (c > 0 && seen.Add(c)) ordered.Add(c);
		}

		if (ordered.Count < 8 && _bridge?.Service?.NamedCards is { } repo)
		{
			foreach (NamedCard nc in repo.GetAllCards())
			{
				if (nc.Id > 0 && seen.Add(nc.Id))
				{
					ordered.Add(nc.Id);
					if (ordered.Count >= 24) break;
				}
			}
		}

		return ordered.Count > 36 ? ordered.GetRange(0, 36).ToArray() : ordered.ToArray();
	}

	// =========================================================================
	// Godot Editor WYSIWYG Preview Data (100% Original Mock Samples)
	// =========================================================================

	public void set_preview_screen_for_test(int screenEnum, int newGameStep = 0)
	{
		if (_bridge is not null)
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
		_state.CurrentScreen = (LobbyScreen)screenEnum;
		_state.NewGameStep = Math.Clamp(newGameStep, 0, 2);
		_state.NewGamePlayerName = string.IsNullOrWhiteSpace(_state.PlayerName) ? EraGenderRules.DefaultPlayerName : _state.PlayerName;
		QueueRedraw();
	}

	private void ApplyEditorPreviewState()
	{
		if (!Engine.IsEditorHint()) return;

		_state.PlayerName = "决斗者 (预览)";
		_state.PlayerGenderLabel = "男性";
		_state.TotalCardCount = 128;
		_state.HasExternalData = false;
		_state.ExternalClientKind = "内置原创星光卡包";
		_state.HasExternalEraScript = false;
		_state.LoadedScriptsCount = 0;
		_state.ModsCount = 0;
		_state.OcgEngine = "native";
		RefreshPlayerAvatarTexture();

		_state.PlayerDecks.Clear();
		_state.PlayerDecks.Add(new DuelHudState.DeckItem("builtin:starlight_aria", "星光咏叹 · 初始构造", "builtin", 40, 15, 0, [90000001, 90000002, 90000003]));
		_state.PlayerDecks.Add(new DuelHudState.DeckItem("local:cyber_tempest", "苍穹疾风 · 自定义构筑", "local", 42, 15, 15, [90000004, 90000005, 90000006]));
		_state.BotDecks.Clear();
		_state.BotDecks.Add(new DuelHudState.DeckItem("builtin:vanguard_leon", "苍雷战骑 · 试作机", "builtin", 40, 10, 0, [90000007, 90000008, 90000009]));

		BuildSoloGates();

		if (_state.CurrentScreen == LobbyScreen.FeaturedCards && _state.FeaturedCardCodes.Count == 0)
		{
			_state.FeaturedCardsTitle = "星光咏叹 · 登场卡片 (预览)";
			_state.FeaturedCardCodes.AddRange([90000001, 90000002, 90000003, 90000004, 90000005, 90000006, 90000007, 90000008]);
		}

		RequestEditorPreviewRefresh();
	}

	private static NamedCard BuildEditorPreviewCard(int code) => new(
		id: code,
		ot: 3,
		alias: 0,
		setcode: 0,
		type: 0x21,
		level: 7,
		lScale: 0,
		rScale: 0,
		race: 0x2,
		attribute: 0x10,
		attack: 2500,
		defense: 2000,
		linkMarker: 0,
		name: $"星光试作卡牌 #{code % 100}",
		description: "（编辑器预览样本）①：展示 EgoPro 组件化赛博 UI 卡牌详情、光效卡框与自动换行排版效果。");

	// =========================================================================
	// Helpers
	// =========================================================================

	private static DuelHudState.DeckItem ParseDeckItem(Godot.Collections.Dictionary d)
	{
		int[]? pickups = null;
		if (d.ContainsKey("pickup_codes") && d["pickup_codes"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = d["pickup_codes"].AsGodotArray();
			if (arr.Count > 0)
			{
				pickups = new int[arr.Count];
				for (int i = 0; i < arr.Count; i++)
					pickups[i] = arr[i].AsInt32();
			}
		}

		return new DuelHudState.DeckItem(
			ReadStr(d, "id", ""),
			ReadStr(d, "name", ""),
			ReadStr(d, "source", ""),
			ReadInt(d, "main_count", 0),
			ReadInt(d, "extra_count", 0),
			ReadInt(d, "side_count", 0),
			pickups);
	}

	private static int FindDeckIndex(List<DuelHudState.DeckItem> list, string targetId, int fallback)
	{
		if (list.Count == 0) return 0;
		if (!string.IsNullOrWhiteSpace(targetId))
		{
			for (int i = 0; i < list.Count; i++)
				if (string.Equals(list[i].Id, targetId, StringComparison.OrdinalIgnoreCase))
					return i;
		}
		return Math.Clamp(fallback, 0, list.Count - 1);
	}

	private static string ReadStr(Godot.Collections.Dictionary d, string key, string fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsString() : fallback;

	private static int ReadInt(Godot.Collections.Dictionary d, string key, int fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsInt32() : fallback;

	private static bool ReadBool(Godot.Collections.Dictionary d, string key, bool fallback) =>
		d.ContainsKey(key) && d[key].VariantType != Variant.Type.Nil ? d[key].AsBool() : fallback;
}
