using System.Collections.Concurrent;
using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Scripting;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Godot 4.7.2 <c>[Tool]</c> <see cref="EgoGuiCanvasHost"/> host for EgoPro's
/// Roguelike Exploration + SLG Daily Life + Multi-Character Orbital Ring stage.
/// <para>
/// • Pure outer-bridge architecture: subscribes to <see cref="BackendBridge.ExplorationSnapshotChanged"/>
///   (zero per-frame backend polling) and emits all orbital SDF / low-spec geometry inside a single
///   pre-allocated <see cref="IEgoCustomDrawer"/> (zero per-frame heap allocations at 120Hz+).
/// • Zero native Godot <c>Theme</c>/<c>StyleBoxFlat</c>/<c>Button</c> control trees.
/// </para>
/// </summary>
[Tool]
[GlobalClass]
public partial class ExplorationEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);
	[Signal] public delegate void OpenCardShopRequestedEventHandler();
	[Signal] public delegate void OpenDeckEditorRequestedEventHandler();
	[Signal] public delegate void OpenSettingsRequestedEventHandler();
	[Signal] public delegate void ReturnToLobbyRequestedEventHandler();
	[Signal] public delegate void LaunchExplorationDuelRequestedEventHandler(
		string modeKey,
		string opponentName,
		string botDeckId,
		string partnerDeckId,
		string opp2DeckId,
		string npcId,
		string partnerNpcId,
		string incidentId,
		string wagerKind,
		string dungeonNodeId);

	private sealed class OrbitalStageDrawer : IEgoCustomDrawer
	{
		private readonly ExplorationEgoUiHost _host;
		public OrbitalStageDrawer(ExplorationEgoUiHost host) => _host = host;

		public void EmitDrawCommands(EgoDrawBuffer buffer, EgoRect rect, float opacity, int zIndex)
		{
			ExplorationEgoUiViews.RenderAll(_host.Ui, _host._state, in _host._callbacks);
		}
	}

	private sealed record OutfitVariantEntry(string Tag, string DisplayLabel, string FilePath, bool IsSafeEveryday);
	private sealed record StandingCharaFolder(int SortKey, string FolderName, List<OutfitVariantEntry> Variants);

	private readonly ExplorationEgoUiState _state = new();
	private readonly ConcurrentQueue<Action> _vnMainThreadQueue = new();
	private readonly Dictionary<string, ulong> _avatarTextureIds = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, ulong> _npcPortraitCache = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ulong, float> _textureAspectCache = new();
	private readonly Dictionary<ulong, bool> _textureHasAlphaCache = new();
	private readonly Dictionary<string, ulong> _roomBannerCache = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, ulong> _sceneBackgroundCache = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, List<OutfitVariantEntry>> _customNpcOutfits = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<StandingCharaFolder> _externalStandingFolders = new(64);
	private readonly List<string> _externalPortraitFiles = new(64);
	private readonly List<string> _externalRoomBannerFiles = new(64);
	private string _detectedEraResourcesRoot = "";
	private readonly OrbitalStageDrawer _stageDrawer;
	private readonly Action<EgoUi> _cachedRenderCallback;
	private ExplorationEgoUiViews.Callbacks _callbacks;
	private BackendBridge? _bridge;
	private EraVnTheaterEngine? _vnEngine;
	private AsyncCardArtLoader? _cardArtLoader;
	private double _worldTickAccumulator;
	private bool _worldSimPaused;
	private bool _subscribedToBridge;
	private bool _subscribedToVnEngine;
	private bool _vnInstantNextLine;

	protected override bool NeedsContinuousRedraw => (!ReducedMotion && !LowEffectsMode) || _state.HasActiveTransitions;
	protected override EgoPlacement ToastPlacement => EgoPlacement.TopEnd;
	protected override float ToastEdgeOffset => _state.VnTheaterActive ? 54f : 62f;

	public ExplorationEgoUiHost()
	{
		_stageDrawer = new OrbitalStageDrawer(this);
		_cachedRenderCallback = RenderStageNode;
		_callbacks = BuildCallbacks();
		_state.VnDialogue.AdvanceRequested += OnVnDialogueAdvanceRequested;
		_state.VnDialogue.ResponseSelected += OnVnResponseSelected;
	}

	public override void _Ready()
	{
		RenderCallback = _cachedRenderCallback;

		if (Engine.IsEditorHint())
		{
			_state.ApplySnapshot(BuildEditorPreviewSnapshot());
		}
		else
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			if (_bridge is not null)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				bool lowFx = _bridge.GetLowEffectsMode();
				LowEffectsMode = lowFx;
				_state.LowEffectsMode = lowFx;

				_bridge.ExplorationSnapshotChanged += OnExplorationSnapshotChanged;
				_bridge.AlterSphereSnapshotChanged += OnAlterSphereSnapshotChanged;
				_bridge.SystemEventEmitted += OnBridgeSystemEvent;
				_subscribedToBridge = true;

				LoadOptionalExternalAvatars();
				if (_bridge.Service is { } svc)
				{
					_cardArtLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
					BindVnTheaterEngine(svc.VnTheater);
				}
				ExplorationUiSnapshot initial = _bridge.GetExplorationSnapshot();
				_state.ApplySnapshot(initial);
				_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
				_state.AlterSphereSnapshot = _bridge.GetAlterSphereSnapshot();
				_state.DungeonSnapshot = _bridge.GetDungeonSnapshot();
				_state.SafeStreamMode = _bridge.GetSafeStreamMode();
				_state.OnboardingDismissed = _bridge.get_onboarding_completed();

				// Fresh Save Opening Sequence: automatically launch Tushan Three Sisters Gal Onboarding & Crisis Deck Selection!
				string tushanStage = _bridge.GetTushanOnboardingStage();
				if (string.Equals(tushanStage, "pending_intro", StringComparison.OrdinalIgnoreCase) ||
					string.Equals(tushanStage, "crisis_active", StringComparison.OrdinalIgnoreCase))
				{
					_state.InteractionMode = ExplorationInteractionMode.GalSlg;
					StartVnTheater("tushan_newgame_onboarding", scriptRelativePath: "scripts/kojo/tushan_onboarding.erk");
				}
			}
			else
			{
				_state.ApplySnapshot(BuildEditorPreviewSnapshot());
			}
		}

		base._Ready();
	}

	public override void _ExitTree()
	{
		_state.VnDialogue.AdvanceRequested -= OnVnDialogueAdvanceRequested;
		_state.VnDialogue.ResponseSelected -= OnVnResponseSelected;
		if (_vnEngine is not null && _subscribedToVnEngine)
		{
			_vnEngine.StateChanged -= OnEraVnStateChanged;
			_vnEngine.StageCueEmitted -= OnEraVnStageCueEmitted;
			_vnEngine.SessionEnded -= OnEraVnSessionEnded;
			_vnEngine.Stop();
			_subscribedToVnEngine = false;
		}
		if (_bridge is not null && _subscribedToBridge)
		{
			_bridge.ExplorationSnapshotChanged -= OnExplorationSnapshotChanged;
			_bridge.AlterSphereSnapshotChanged -= OnAlterSphereSnapshotChanged;
			_bridge.SystemEventEmitted -= OnBridgeSystemEvent;
			_subscribedToBridge = false;
		}
		_cardArtLoader?.Dispose();
		_cardArtLoader = null;
		base._ExitTree();
	}

	public override void _Process(double delta)
	{
		DrainVnMainThreadQueue();
		float dt = (float)Math.Clamp(delta, 0.0001, 0.05);
		_state.Tick(dt, ReducedMotion);
		bool ctrlHeld = !Engine.IsEditorHint() && Input.IsKeyPressed(Key.Ctrl);
		_state.VnDialogue.Tick(dt, ctrlHeldForSkip: ctrlHeld);
		if (_state.VnDialogue.IsTyping || _state.VnDialogue.AutoMode || _state.VnDialogue.SkipMode ||
			_state.VnDialogue.StageShakeTimer > 0f || _state.VnDialogue.StageFlashAlpha > 0f)
		{
			QueueRedraw();
		}

		if (!Engine.IsEditorHint() && IsVisibleInTree() && _cardArtLoader?.PumpGpuUploads(this, 2) == true)
			QueueRedraw();

		// Drive low-frequency world simulation ticks (0.5s cadence) so storyteller & card-shop push updates organically.
		// Decoupled from _state.ExternalOverlayActive so non-pausing overlays never freeze background simulation unless _worldSimPaused is explicitly set!
		if (!Engine.IsEditorHint() && IsVisibleInTree() && _bridge is not null && !_worldSimPaused)
		{
			_worldTickAccumulator += delta;
			if (_worldTickAccumulator >= 0.5)
			{
				float step = (float)_worldTickAccumulator;
				_worldTickAccumulator = 0.0;
				string districtId = _state.Snapshot?.DistrictId ?? "zone_starlight_city";
				_bridge.shop_tick(step);
				if (!_state.DungeonOverlayOpen)
					_bridge.storyteller_tick(step, districtId);

				// Every 10 minutes (600s) perform rolling auto-save into current character (strictly capped at 10 auto-saves)
				WorldSaveActionResult? periodicAuto = _bridge.TickPeriodicWorldAutoSave(step);
				if (periodicAuto is { Success: true })
				{
					_state.WorldSaveCatalog = periodicAuto.Catalog;
					_state.ShowToast("💾 定时自动存档完成（每 10 分钟 · 最多保留 10 份）", 2.4f);
					QueueRedraw();
				}
				else if (_state.SaveLoadOverlayOpen)
				{
					_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog(
						string.IsNullOrWhiteSpace(_state.SaveLoadSelectedCharacterId) ? null : _state.SaveLoadSelectedCharacterId);
					QueueRedraw();
				}

				if (_state.DungeonOverlayOpen && _state.DungeonSnapshot is { HasActiveRun: true })
				{
					_state.DungeonSnapshot = _bridge.GetDungeonSnapshot();
					QueueRedraw();
				}
			}
		}

		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree() && !_state.ExternalOverlayActive)
		{
			if (!_state.HasModalOpen && !_state.SystemMenuOpen && FocusNavigator.FocusedId.IsValid)
				_state.LastBaseFocusId = FocusNavigator.FocusedId;
			SyncDossierSearchLineEdit();
			HandleRightClickRadialToggle();
			HandleKeyboardShortcuts();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	private void SyncDossierSearchLineEdit()
	{
		BeginNativeLineEditSync();
		bool showSearch = _state.CharInfoOverlayOpen && _state.DossierActiveTab != 1 && !_state.DossierPortraitZoomOpen && _state.DossierSearchInputRect.Width > 32f;
		if (showSearch)
		{
			SyncNativeLineEdit(
				"dossier_roster_search",
				_state.DossierSearchInputRect,
				_state.DossierSearchQuery,
				"搜索角色名 / ID / 特性...",
				onChanged: txt => { _state.DossierSearchQuery = txt; _state.DossierRosterScroll = 0f; MarkDirty(2); },
				onSubmitted: _ => MarkDirty(2),
				visible: true,
				fontSize: 12.2f);
		}
		EndNativeLineEditSync();
	}

	// =========================================================================
	// GDScript-Accessible Coordinator API
	// =========================================================================

	public void set_input_suspended(bool suspended) => set_input_suspended(suspended, false);

	public void set_input_suspended(bool suspended, bool pauseWorldSim)
	{
		_state.ExternalOverlayActive = suspended;
		_worldSimPaused = suspended && pauseWorldSim;
		if (suspended)
		{
			ReleaseAllNativeLineEditFocus();
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
			_state.CloseAllOverlays();
		}
		else
		{
			ClearPendingPointerInput();
		}
		QueueRedraw();
	}

	public void refresh_settings_from_bridge(bool rescanExternalAssets = false)
	{
		if (Engine.IsEditorHint())
			return;
		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge is null)
			return;
		UiFontScale = _bridge.UserSettings.UiFontScale;
		bool lowFx = _bridge.GetLowEffectsMode();
		LowEffectsMode = lowFx;
		_state.LowEffectsMode = lowFx;
		ReducedMotion = EgoProThemes.GlobalReducedMotion;
		if (_bridge.Service is { } svc)
			_cardArtLoader?.UpdateMount(svc.Mount);
		if (rescanExternalAssets)
		{
			CgImageTextureLoader.ClearCache();
			LoadOptionalExternalAvatars();
		}
		else if (_bridge.Service is not null)
		{
			string? playerPath = _bridge.Service.GetAvatarPath("player");
			if (!string.IsNullOrWhiteSpace(playerPath))
				TryRegisterAvatarFile("player", playerPath);
			else
				_avatarTextureIds.Remove("player");
		}
		_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
		_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		_state.DungeonSnapshot = _bridge.GetDungeonSnapshot();
		MarkDirty(3);
		QueueRedraw();
	}

	public void set_low_effects_mode(bool enabled)
	{
		LowEffectsMode = enabled;
		_state.LowEffectsMode = enabled;
		_bridge?.SetLowEffectsMode(enabled);
		QueueRedraw();
	}

	public void set_preview_overlay_for_test(
		bool showTransit,
		bool showSaveModal,
		int actionTabIdx = 0,
		string travelDistrictId = "",
		bool showCharDossier = false,
		bool showPlayerSheet = false,
		string previewCityId = "",
		bool atlasMode = false,
		int interactionMode = -1,
		int vnPreviewMode = 0)
	{
		if (!string.IsNullOrWhiteSpace(travelDistrictId) && _bridge is not null)
			_bridge.ExplorationTravelToDistrict(travelDistrictId);
		if (interactionMode is >= 0 and <= 2)
			_state.InteractionMode = (ExplorationInteractionMode)interactionMode;
		_state.CloseAllOverlays();
		_state.VnDialogue.UiHidden = false;
		if (vnPreviewMode == 0 && _state.VnTheaterActive)
			StopVnTheater();
		_state.ActiveCommandCategoryIdx = Math.Clamp(actionTabIdx, 0, ExplorationEgoUiState.MaxCommandCategories - 1);
		if (vnPreviewMode == 1)
		{
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterToChoicesForPreview();
		}
		else if (vnPreviewMode == 2)
		{
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterToChoicesForPreview();
			_state.VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
		}
		else if (vnPreviewMode == 3)
		{
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterOnceForPreview();
			_state.VnDialogue.BacklogOpen = true;
		}
		else if (vnPreviewMode == 4 || vnPreviewMode == 5)
		{
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("tushan_newgame_onboarding", instantFirstLine: true, waitSynchronously: true, scriptRelativePath: "scripts/kojo/tushan_onboarding.erk");
			if (vnPreviewMode == 5)
			{
				// Advance past the First-Encounter CG to Tushan trio standing stage + fire a toast to verify zero face overlap!
				for (int step = 0; step < 5; step++)
					AdvanceVnTheaterOnceForPreview();
				_state.ShowToast("危机平息！已适配「星钢机神 · 特摄多变形态」原创本家卡组（+300 DP）", 4.0f);
			}
		}
		else if (showTransit)
		{
			_state.ViewedOverworldCityId = previewCityId ?? "";
			_state.OverworldWorldAtlasMode = atlasMode;
			_state.TransitOverlayOpen = true;
			_state.TransitOverlayProgress = 1f;
		}
		else if (showCharDossier)
		{
			_state.DossierActiveTab = 0;
			_state.DossierRosterFilter = 0;
			_state.CharInfoOverlayOpen = true;
			_state.CharInfoOverlayProgress = 1f;
		}
		else if (showPlayerSheet)
		{
			_state.PlayerSheetOverlayOpen = true;
			_state.PlayerSheetOverlayProgress = 1f;
		}
		else if (showSaveModal)
		{
			if (_bridge is not null)
				_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			_state.SaveLoadSelectedCharacterId = _state.WorldSaveCatalog?.ActiveCharacterId ?? "";
			_state.SaveLoadModeTab = 0;
			_state.SaveLoadAreaTab = 0;
			_state.SaveLoadCharScroll = 0f;
			_state.SaveLoadSlotScroll = 0f;
			_state.SaveLoadOverlayOpen = true;
			_state.SaveLoadOverlayProgress = 1f;
		}
		QueueRedraw();
	}

	public void set_crowd_preview_for_test(int count, bool openRosterDrawer)
	{
		if (_state.Snapshot is not { } cur)
			return;
		List<TargetNpcSnapshot> basePool = (cur.AllRosterNpcs is { Count: > 0 } ? cur.AllRosterNpcs : cur.PresentNpcs).ToList();
		if (basePool.Count == 0)
			return;
		int targetCount = Math.Max(1, count);
		var roster = new List<TargetNpcSnapshot>(targetCount);
		for (int idx = 0; idx < targetCount; idx++)
		{
			TargetNpcSnapshot src = basePool[idx % basePool.Count];
			bool isExtra = idx >= basePool.Count;
			string extraName = isExtra ? $"{src.ShortName}·分身{idx - basePool.Count + 1}" : src.ShortName;
			roster.Add(src with
			{
				Id = isExtra ? $"{src.Id}_crowd_{idx}" : src.Id,
				Name = isExtra ? extraName : src.Name,
				ShortName = extraName,
				RoomId = cur.RoomId,
				RoomName = cur.RoomName,
				IsSelected = idx == 0,
				IsFollowing = idx < Math.Min(8, targetCount),
				IsLeadPartner = idx == 1,
			});
		}
		List<TargetNpcSnapshot> party = roster.Where(static n => n.IsFollowing).ToList();
		ExplorationUiSnapshot crowdSnap = cur with
		{
			Revision = cur.Revision + 1,
			PresentNpcs = roster,
			FocusedTarget = roster[0],
			SelectedTargetId = roster[0].Id,
			PartyCompanions = party,
			LeadCompanion = party.FirstOrDefault(static n => n.IsLeadPartner),
			PartyCount = party.Count,
			MaxPartySize = 0,
		};
		_state.ApplySnapshot(crowdSnap);
		_state.CloseAllOverlays(snapProgress: true);
		_state.RoomRosterDrawerOpen = openRosterDrawer;
		QueueRedraw();
	}

	public void set_help_or_onboarding_preview_for_test(bool showShortcutHelp, bool showOnboarding, int onboardingStep = 0)
	{
		_state.CloseAllOverlays(snapProgress: true);
		_state.OnboardingStep = Math.Clamp(onboardingStep, 0, 2);
		_state.OnboardingDismissed = !showOnboarding;
		if (showShortcutHelp)
		{
			_state.ShortcutHelpOverlayOpen = true;
			_state.ShortcutHelpOverlayProgress = 1f;
		}
		QueueRedraw();
	}

	public void set_dungeon_preview_for_test(bool open, float scrollY = -1f, bool showDeckViewer = false, bool forceNewRun = false)
	{
		_state.CloseAllOverlays(snapProgress: true);
		if (open)
		{
			if (_bridge is not null)
			{
				DungeonRunSnapshot cur = _bridge.GetDungeonSnapshot();
				if (forceNewRun || !cur.HasActiveRun)
					cur = _bridge.DungeonStartRun("builtin:ego_resonance").Snapshot;
				_state.DungeonSnapshot = cur;
			}
			_state.DungeonOverlayOpen = true;
			_state.DungeonOverlayProgress = 1f;
			_state.DungeonDeckViewerOpen = showDeckViewer;
			if (scrollY >= 0f)
			{
				_state.DungeonAutoFocusPending = false;
				_state.DungeonLastFocusedFloor = _state.DungeonSnapshot is { HasActiveRun: true } ? Math.Max(0, _state.DungeonSnapshot.CurrentFloor) : 0;
				_state.DungeonMapScrollY = scrollY;
			}
		}
		MarkDirty(3);
		QueueRedraw();
	}

	public void set_portrait_action_menu_for_test(bool open)
	{
		if (open && _state.Snapshot?.FocusedTarget is { } ft)
		{
			_state.PortraitActionMenuNpcId = ft.Id;
			_state.PortraitActionMenuProgress = 1f;
		}
		else
		{
			_state.PortraitActionMenuNpcId = "";
			_state.PortraitActionMenuProgress = 0f;
		}
		QueueRedraw();
	}

	public void set_gal_dialogue_visible_for_test(bool visible)
	{
		_state.GalDialogueVisible = visible;
		_state.GalDialogueProgress = visible ? 1f : 0f;
		QueueRedraw();
	}

	public void cycle_npc_outfit_for_test(string npcId)
	{
		if (!string.IsNullOrWhiteSpace(npcId))
			OnCycleNpcOutfit(npcId);
	}

	public void set_cast_preview_for_test(string npcIdsCsv, string focusId, string sampleSpeaker = "", string sampleLine = "")
	{
		if (_state.Snapshot is not { } cur)
			return;
		IReadOnlyList<TargetNpcSnapshot> pool = cur.AllRosterNpcs is { Count: > 0 } ? cur.AllRosterNpcs : cur.PresentNpcs;
		string[] ids = (npcIdsCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		var present = new List<TargetNpcSnapshot>(ids.Length);
		for (int i = 0; i < ids.Length; i++)
		{
			TargetNpcSnapshot? found = pool.FirstOrDefault(n => string.Equals(n.Id, ids[i], StringComparison.OrdinalIgnoreCase));
			if (found is not null)
			{
				present.Add(found with
				{
					RoomId = cur.RoomId,
					RoomName = cur.RoomName,
					IsSelected = string.Equals(found.Id, focusId, StringComparison.OrdinalIgnoreCase),
				});
			}
		}
		if (present.Count == 0)
			return;
		TargetNpcSnapshot focused = present.FirstOrDefault(n => n.IsSelected) ?? present[0];
		if (!focused.IsSelected)
			present[0] = focused = focused with { IsSelected = true };

		IReadOnlyList<ExplorationLogEntrySnapshot> logs = cur.NarrativeLogs;
		if (!string.IsNullOrWhiteSpace(sampleLine))
		{
			var nextLogs = logs.ToList();
			nextLogs.Add(new ExplorationLogEntrySnapshot(
				Seq: nextLogs.Count + 1,
				Kind: "npc_speech",
				Timestamp: cur.ClockText,
				SpeakerId: focused.Id,
				SpeakerName: string.IsNullOrWhiteSpace(sampleSpeaker) ? focused.Name : sampleSpeaker,
				AccentHex: focused.AccentHex,
				Favorability: focused.Favorability,
				Text: sampleLine,
				HighlightQuote: "",
				TagLabel: "对话"));
			logs = nextLogs;
		}

		ExplorationUiSnapshot nextSnap = cur with
		{
			Revision = cur.Revision + 1,
			PresentNpcs = present,
			FocusedTarget = focused,
			SelectedTargetId = focused.Id,
			NarrativeLogs = logs,
		};
		_state.ApplySnapshot(nextSnap);
		if (!string.IsNullOrWhiteSpace(sampleLine))
			_state.SyncLatestNarrativeToVn(nextSnap, forceInstant: true);
		_state.ToastTimer = 0f;
		EgoProThemes.GlobalToasts.Clear();
		MarkDirty(3);
		QueueRedraw();
	}

	public Godot.Collections.Dictionary get_debug_overlay_flags_for_test()
	{
		return new Godot.Collections.Dictionary
		{
			["player_sheet"] = _state.PlayerSheetOverlayOpen,
			["char_dossier"] = _state.CharInfoOverlayOpen,
			["dossier_tab"] = _state.DossierActiveTab,
			["dossier_zoom"] = _state.DossierPortraitZoomOpen,
			["dossier_npc"] = _state.DossierSelectedNpcId,
			["backlog"] = _state.VnDialogue.BacklogOpen,
			["backlog_filter"] = _state.BacklogFilterKind,
			["transit"] = _state.TransitOverlayOpen,
			["save_load"] = _state.SaveLoadOverlayOpen,
			["system_menu"] = _state.SystemMenuOpen,
			["interaction_mode"] = (int)_state.InteractionMode,
			["input_suspended"] = _state.ExternalOverlayActive,
		};
	}

	public void refresh_snapshot_from_bridge()
	{
		if (_bridge is null)
			return;
		_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
		QueueRedraw();
	}

	public int get_interaction_mode() => (int)_state.InteractionMode;

	public void set_interaction_mode(int mode)
	{
		_state.InteractionMode = (ExplorationInteractionMode)Math.Clamp(mode, 0, 2);
		QueueRedraw();
	}

	public void apply_duel_return(
		bool playerWon,
		bool isDraw,
		int turns,
		string npcId,
		string partnerNpcId,
		bool isTagDuel,
		string incidentId,
		string shopCustomerId,
		string wagerKind = "friendly",
		string dungeonNodeId = "",
		int remainingLp = 8000)
	{
		if (_bridge is null)
			return;

		if (!string.IsNullOrWhiteSpace(dungeonNodeId))
		{
			DungeonActionOutcome dOut = _bridge.DungeonRecordDuelResult(dungeonNodeId, playerWon, remainingLp, turns);
			_state.DungeonSnapshot = dOut.Snapshot;
			_state.CloseAllOverlays();
			_state.DungeonOverlayOpen = true;
			if (!string.IsNullOrWhiteSpace(dOut.Message))
				_state.ShowToast(dOut.Message, 4.4f);
			EmitSfx(playerWon ? "victory" : "cancel");
			QueueRedraw();
			return;
		}

		ExplorationActionOutcome outcome = _bridge.ExplorationRecordDuelOutcome(
			playerWon,
			isDraw,
			turns,
			npcId ?? "",
			partnerNpcId ?? "",
			isTagDuel,
			incidentId ?? "",
			shopCustomerId ?? "",
			string.IsNullOrWhiteSpace(wagerKind) ? "friendly" : wagerKind);

		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 4.0f);
		EmitSfx(playerWon ? "victory" : "button");
		QueueRedraw();
	}

	// =========================================================================
	// Zero-GC Render Hook & Event Push
	// =========================================================================

	private void RenderStageNode(EgoUi ui)
	{
		EgoVec2 vp = ui.Input.ViewportSize;
		ui.CustomDraw("exploration_orbital_stage", _stageDrawer).Size(vp.X, vp.Y);
	}

	private void OnExplorationSnapshotChanged(ExplorationUiSnapshot snapshot)
	{
		_state.ApplySnapshot(snapshot);
		if (_state.CgGalleryOverlayOpen && _bridge is not null)
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		QueueRedraw();
	}

	private void OnAlterSphereSnapshotChanged(AlterSphereSnapshot snapshot)
	{
		_state.AlterSphereSnapshot = snapshot;
		_state.AlterSphereLastPreviewKey = "";
		_state.AlterSphereCachedPreview = null;
		QueueRedraw();
	}

	private void OnBridgeSystemEvent(string eventType, Godot.Collections.Dictionary payload)
	{
		if (eventType is not ("mod_zip_imported" or "android_egopromobile_ready" or "project_hot_reloaded"))
			return;
		CgImageTextureLoader.ClearCache();
		LoadOptionalExternalAvatars();
		if (_bridge is not null)
		{
			if (_bridge.Service is { } svc)
				BindVnTheaterEngine(svc.VnTheater);
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		}
		if (payload.ContainsKey("message"))
		{
			string msg = payload["message"].AsString();
			if (!string.IsNullOrWhiteSpace(msg))
				_state.ShowToast(msg, 3.2f);
		}
		QueueRedraw();
	}

	private void HandleRightClickRadialToggle()
	{
		if (!RightPressedThisFrame)
			return;

		if (_state.PopTopOverlay(out EgoId restoreFocus))
		{
			if (restoreFocus.IsValid)
				RequestFocus(restoreFocus);
			EmitSfx("cancel");
			return;
		}

		if (_state.RadialMenuOpen)
		{
			_state.RadialMenuOpen = false;
			EmitSfx("cancel");
		}
		else
		{
			_state.RadialCenter = PointerPosCanvas;
			_state.RadialMenuOpen = true;
			EmitSfx("button");
		}
	}

	/// <summary>
	/// Unified back/cancel handler shared by desktop Escape, gamepad B, and Android system Back (<c>NOTIFICATION_WM_GO_BACK_REQUEST</c>).
	/// Closes the top-most active overlay or VN theater layer before returning to the main lobby.
	/// </summary>
	public bool handle_back_action()
	{
		if (_state.DossierPortraitZoomOpen)
		{
			_state.DossierPortraitZoomOpen = false;
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.VnDialogue.BacklogOpen)
		{
			_state.VnDialogue.BacklogOpen = false;
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.IsNvlOverlayOpen)
		{
			_state.VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.VnDialogue.UiHidden)
		{
			_state.VnDialogue.UiHidden = false;
			EmitSfx("button");
			QueueRedraw();
			return true;
		}
		if (_state.RoomRosterDrawerOpen)
		{
			_state.RoomRosterDrawerOpen = false;
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.ActionDockExpanded)
		{
			_state.ActionDockExpanded = false;
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.VnTheaterActive)
		{
			StopVnTheater();
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (_state.PopTopOverlay(out EgoId restoreFocus))
		{
			if (restoreFocus.IsValid)
				RequestFocus(restoreFocus);
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}
		if (!string.IsNullOrEmpty(_state.Snapshot?.ActiveCgId))
		{
			_bridge?.HideEventCg();
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}

		_bridge?.AutoSaveWorld("返回主大厅自动存档");
		EmitSfx("cancel");
		EmitSignal(SignalName.ReturnToLobbyRequested);
		return true;
	}

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeCancelAction(allowWhenLineEditFocused: true))
		{
			if (HasAnyNativeLineEditFocus())
			{
				ReleaseAllNativeLineEditFocus();
				QueueRedraw();
				return;
			}
			handle_back_action();
			return;
		}

		if (NavMenuThisFrame && !HasAnyNativeLineEditFocus())
		{
			if (_state.SystemMenuOpen)
			{
				_state.SystemMenuOpen = false;
				if (_state.SystemMenuReturnFocusId.IsValid)
					RequestFocus(_state.SystemMenuReturnFocusId);
				_state.SystemMenuReturnFocusId = default;
			}
			else
			{
				_state.SystemMenuReturnFocusId = FocusNavigator.FocusedId;
				_state.SystemMenuOpen = true;
			}
			EmitSfx("button");
			QueueRedraw();
			return;
		}

		// Gamepad LB/RB or PageUp/PageDown tab cycling inside active overlays
		int pageStep = ConsumePageStep();
		if (pageStep != 0)
		{
			if (_state.CgGalleryOverlayOpen && _state.CgGalleryState.IsViewerOpen)
			{
				if (_state.CgGalleryState.StepViewer(_state.CgGallerySnapshot, pageStep))
				{
					EmitSfx("button");
					QueueRedraw();
				}
				return;
			}
			if (_state.CharInfoOverlayOpen)
			{
				int[] tabOrder = [0, 2, 3, 1];
				int idx = Array.IndexOf(tabOrder, _state.DossierActiveTab);
				if (idx < 0) idx = 0;
				_state.DossierActiveTab = tabOrder[(idx + pageStep + tabOrder.Length) % tabOrder.Length];
				_state.DossierDetailScroll = 0f;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (_state.SaveLoadOverlayOpen)
			{
				_state.SaveLoadModeTab = (_state.SaveLoadModeTab + 1) % 2;
				_state.SaveLoadSlotScroll = 0f;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (!_state.HasModalOpen && (_state.Snapshot?.CommandCategories?.Count ?? 0) > 0)
			{
				int cnt = _state.Snapshot!.CommandCategories!.Count;
				_state.ActiveCommandCategoryIdx = (_state.ActiveCommandCategoryIdx + pageStep + cnt) % cnt;
				_state.CompactCommandPage = 0;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
		}

		if (_state.CgGalleryOverlayOpen && _state.CgGalleryState.IsViewerOpen)
		{
			if (ConsumeShortcut(Key.H))
			{
				_state.CgGalleryState.HideViewerHud = !_state.CgGalleryState.HideViewerHud;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if (NavDirThisFrame is EgoNavDir.Left or EgoNavDir.Right)
			{
				if (_state.CgGalleryState.StepViewer(_state.CgGallerySnapshot, NavDirThisFrame == EgoNavDir.Right ? 1 : -1))
				{
					EmitSfx("button");
					QueueRedraw();
				}
				return;
			}
		}

		if (ConsumeShortcut(Key.V))
		{
			if (_state.CgGalleryOverlayOpen)
				_state.CgGalleryOverlayOpen = false;
			else
				OnOpenCgGallery();
			QueueRedraw();
			return;
		}

		if (ConsumeShortcut(Key.G))
		{
			if (_state.AlterSphereOverlayOpen)
				_state.AlterSphereOverlayOpen = false;
			else
				OnOpenAlterSphereGrid();
			QueueRedraw();
			return;
		}

		if (ConsumeShortcut(Key.L))
		{
			bool next = !_state.VnDialogue.BacklogOpen;
			if (next) _state.CloseAllOverlays();
			_state.VnDialogue.BacklogOpen = next;
			EmitSfx("button");
			QueueRedraw();
			return;
		}

		if (ConsumeShortcut(Key.H) && !_state.HasModalOpen && !_state.SystemMenuOpen && _state.GalStagePortraitMode)
		{
			_state.ActionDockExpanded = false;
			_state.VnDialogue.UiHidden = !_state.VnDialogue.UiHidden;
			EmitSfx("button");
			QueueRedraw();
			return;
		}

		if (ConsumeShortcut(Key.Tab))
		{
			if (!_state.RadialMenuOpen)
			{
				EgoVec2 vp = Ui.Input.ViewportSize;
				_state.RadialCenter = new EgoVec2(vp.X * 0.42f, vp.Y * 0.54f);
				_state.CloseAllOverlays();
				_state.RadialMenuOpen = true;
			}
			else
			{
				_state.RadialMenuOpen = false;
			}
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.M))
		{
			bool next = !_state.TransitOverlayOpen;
			_state.CloseAllOverlays();
			_state.TransitOverlayOpen = next;
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.I))
		{
			bool next = !_state.CharInfoOverlayOpen;
			_state.CloseAllOverlays();
			_state.DossierActiveTab = 0;
			_state.CharInfoOverlayOpen = next;
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.C))
		{
			bool next = !(_state.CharInfoOverlayOpen && _state.DossierActiveTab == 1);
			_state.CloseAllOverlays();
			_state.DossierActiveTab = 1;
			_state.CharInfoOverlayOpen = next;
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.T))
		{
			OnOpenDungeonTower();
			return;
		}

		if (ConsumeShortcut(Key.K))
		{
			_state.CloseAllOverlays();
			EmitSfx("button");
			EmitSignal(SignalName.OpenCardShopRequested);
			return;
		}

		if (ConsumeShortcut(Key.F1) || ConsumeShortcut(Key.Question) || ConsumeShortcut(Key.Slash, shift: true))
		{
			bool next = !_state.ShortcutHelpOverlayOpen;
			_state.CloseAllOverlays();
			_state.ShortcutHelpOverlayOpen = next;
			EmitSfx("button");
			QueueRedraw();
			return;
		}

		if (ConsumeShortcut(Key.F10))
		{
			OnOpenGameSettings();
			return;
		}

		if (ConsumeShortcut(Key.F2))
		{
			OnTogglePresentationMode();
			return;
		}

		if (ConsumeShortcut(Key.G))
		{
			OnToggleGroupMode();
			return;
		}

		// VN / Galgame Keyboard Controls (H hides UI, Space/Enter skips typing or advances active VN line)
		if (_state.InteractionMode == ExplorationInteractionMode.GalSlg && !_state.VnDialogue.BacklogOpen && !_state.ExternalOverlayActive)
		{
			if (ConsumeShortcut(Key.H))
			{
				_state.VnDialogue.UiHidden = !_state.VnDialogue.UiHidden;
				EmitSfx("button");
				QueueRedraw();
				return;
			}
			if ((_state.VnDialogue.IsTyping || _state.VnTheaterActive || _state.IsNvlOverlayOpen) &&
				(ConsumeShortcut(Key.Space) || ConsumeShortcut(Key.Enter)))
			{
				_state.VnDialogue.HandlePrimaryAdvance();
				QueueRedraw();
				return;
			}
		}

		if (_state.CharInfoOverlayOpen && !_state.DossierPortraitZoomOpen && !HasAnyNativeLineEditFocus())
		{
			if (_state.DossierActiveTab != 1 && _state.Snapshot is { } dossierSnap)
			{
				if (NavDirThisFrame is EgoNavDir.Up or EgoNavDir.Down)
				{
					List<TargetNpcSnapshot> roster = ExplorationCharacterDossierView.BuildFilteredRoster(dossierSnap, _state);
					if (roster.Count > 0)
					{
						int curIdx = roster.FindIndex(n => string.Equals(n.Id, _state.DossierSelectedNpcId, StringComparison.OrdinalIgnoreCase));
						int step = NavDirThisFrame == EgoNavDir.Down ? 1 : -1;
						int nextIdx = curIdx < 0 ? 0 : (curIdx + step + roster.Count) % roster.Count;
						_state.DossierSelectedNpcId = roster[nextIdx].Id;
						_state.DossierDetailScroll = 0f;
						const float approxRowPitch = 64f;
						float targetY = nextIdx * approxRowPitch;
						if (targetY < _state.DossierRosterScroll)
							_state.DossierRosterScroll = targetY;
						else if (targetY + approxRowPitch > _state.DossierRosterScroll + 360f)
							_state.DossierRosterScroll = MathF.Max(0f, targetY + approxRowPitch - 360f);
						EmitSfx("button");
						QueueRedraw();
						return;
					}
				}
				if (ConsumeShortcut(Key.F) && !string.IsNullOrEmpty(_state.DossierSelectedNpcId))
				{
					OnToggleFavoriteNpc(_state.DossierSelectedNpcId);
					return;
				}
			}
		}

		if (_state.HasModalOpen)
			return;

		// Mode 2 (ThreeColumnChronicle): Q/E flips action category pages, and 1..5 / Shift+1..5 / Ctrl+1..5 trigger the 5×3 hotkey grid!
		if (_state.InteractionMode == ExplorationInteractionMode.ThreeColumnChronicle)
		{
			int catCount = _state.Snapshot?.CommandCategories?.Count ?? 0;
			if (catCount > 0)
			{
				if (ConsumeShortcut(Key.Q)) { _state.ActiveCommandCategoryIdx = (_state.ActiveCommandCategoryIdx + catCount - 1) % catCount; EmitSfx("button"); QueueRedraw(); return; }
				if (ConsumeShortcut(Key.E)) { _state.ActiveCommandCategoryIdx = (_state.ActiveCommandCategoryIdx + 1) % catCount; EmitSfx("button"); QueueRedraw(); return; }
			}

			int digit = -1;
			if (ConsumeShortcut(Key.Key1)) digit = 0;
			else if (ConsumeShortcut(Key.Key2)) digit = 1;
			else if (ConsumeShortcut(Key.Key3)) digit = 2;
			else if (ConsumeShortcut(Key.Key4)) digit = 3;
			else if (ConsumeShortcut(Key.Key5)) digit = 4;

			if (digit >= 0)
			{
				int rowOff = Input.IsKeyPressed(Key.Ctrl) ? 10 : (Input.IsKeyPressed(Key.Shift) ? 5 : 0);
				int slot = rowOff + digit;
				var cats = _state.Snapshot?.CommandCategories;
				var activeCmds = cats is { Count: > 0 }
					? cats[Math.Clamp(_state.ActiveCommandCategoryIdx, 0, cats.Count - 1)].Commands
					: _state.Snapshot?.Commands;
				if (activeCmds is not null && slot < activeCmds.Count)
				{
					OnExecuteCommand(activeCmds[slot].Code);
					return;
				}
				if (slot == 12) { _state.CloseAllOverlays(); _state.TransitOverlayOpen = true; EmitSfx("button"); return; }
				if (slot == 13) { _state.CloseAllOverlays(); _state.DossierActiveTab = 0; _state.CharInfoOverlayOpen = true; EmitSfx("button"); return; }
				if (slot == 14) { _state.CloseAllOverlays(); _state.PlayerSheetOverlayOpen = true; EmitSfx("button"); return; }
			}
		}

		// Compass movement (WASD / Arrow keys)
		if (ConsumeShortcut(Key.W) || ConsumeShortcut(Key.Up)) { OnStepCompass(0, -1); return; }
		if (ConsumeShortcut(Key.S) || ConsumeShortcut(Key.Down)) { OnStepCompass(0, 1); return; }
		if (ConsumeShortcut(Key.A) || ConsumeShortcut(Key.Left)) { OnStepCompass(-1, 0); return; }
		if (ConsumeShortcut(Key.D) || ConsumeShortcut(Key.Right)) { OnStepCompass(1, 0); return; }

		// Direct Era Command Matrix hotkeys 1..8 (SLG / Era modes)
		if (ConsumeShortcut(Key.Key1)) { OnExecuteCommand(100); return; }
		if (ConsumeShortcut(Key.Key2)) { OnExecuteCommand(101); return; }
		if (ConsumeShortcut(Key.Key3)) { OnExecuteCommand(102); return; }
		if (ConsumeShortcut(Key.Key4)) { OnExecuteCommand(103); return; }
		if (ConsumeShortcut(Key.Key5)) { OnExecuteCommand(104); return; }
		if (ConsumeShortcut(Key.Key6)) { OnExecuteCommand(200); return; }
		if (ConsumeShortcut(Key.Key7)) { OnExecuteCommand(300); return; }
		if (ConsumeShortcut(Key.Key8)) { OnExecuteCommand(400); return; }
	}

	// =========================================================================
	// Action Forwarding Callbacks (Thin Bridge, Zero Business Logic)
	// =========================================================================

	private ExplorationEgoUiViews.Callbacks BuildCallbacks() => new()
	{
		SelectTarget = OnSelectTarget,
		ToggleGroupMode = OnToggleGroupMode,
		MoveToRoom = OnMoveToRoom,
		MoveToRoomAndFocus = OnMoveToRoomAndFocus,
		StepCompass = OnStepCompass,
		TravelToDistrict = OnTravelToDistrict,
		TravelToCity = OnTravelToCity,
		ChangePlayerGender = OnChangePlayerGender,
		RerollOverworld = OnRerollOverworld,
		ExecuteCommand = OnExecuteCommand,
		ToggleCompanion = OnToggleCompanion,
		SetLeadCompanion = OnSetLeadCompanion,
		InviteAllCompanions = OnInviteAllCompanions,
		DismissAllCompanions = OnDismissAllCompanions,
		CycleStoryteller = OnCycleStoryteller,
		TriggerIncidentNow = OnTriggerIncidentNow,
		ExecuteIncidentAction = OnExecuteIncidentAction,
		DismissIncident = OnDismissIncident,
		ToggleLowEffects = OnToggleLowEffects,
		TogglePresentationMode = OnTogglePresentationMode,
		SetInteractionMode = OnSetInteractionMode,
		ToggleVnTheater = OnToggleVnTheater,
		ToggleSafeStreamMode = OnToggleSafeStreamMode,
		CycleNpcOutfit = OnCycleNpcOutfit,
		OpenDungeonTower = OnOpenDungeonTower,
		OpenSpiritChamber = OnOpenSpiritChamber,
		ConfirmWagerLaunch = OnConfirmWagerLaunch,
		SummonSpirit = OnSummonSpirit,
		DismissSpirit = OnDismissSpirit,
		BatchSummonFavorites = OnBatchSummonFavorites,
		ToggleFavoriteNpc = OnToggleFavoriteNpc,
		SetNpcFavoriteSlot = OnSetNpcFavoriteSlot,
		SetNpcSpeechProfile = OnSetNpcSpeechProfile,
		ToggleShopStaff = OnToggleShopStaff,
		DungeonStartRun = OnDungeonStartRun,
		DungeonEnterNode = OnDungeonEnterNode,
		DungeonRestHeal = OnDungeonRestHeal,
		DungeonRestPurgeCard = OnDungeonRestPurgeCard,
		DungeonPickRelic = OnDungeonPickRelic,
		DungeonMysteryChoice = OnDungeonMysteryChoice,
		DungeonAbandonRun = OnDungeonAbandonRun,
		DungeonMerchantBuyCard = OnDungeonMerchantBuyCard,
		DungeonMerchantBuyRelic = OnDungeonMerchantBuyRelic,
		DungeonMerchantPurgeCard = OnDungeonMerchantPurgeCard,
		DungeonMerchantLeave = OnDungeonMerchantLeave,
		OpenGameSettings = OnOpenGameSettings,
		OpenCardShop = OnOpenCardShop,
		SaveProgress = OnSaveProgress,
		SaveToWorldSlot = OnSaveToWorldSlot,
		QuickAutoSaveWorld = OnQuickAutoSaveWorld,
		LoadFromWorldSlot = OnLoadFromWorldSlot,
		DeleteWorldSlot = OnDeleteWorldSlot,
		CreateNewManualSaveSlot = OnCreateNewManualSaveSlot,
		SelectSaveCharacter = OnSelectSaveCharacter,
		LoadFromCharacterSlot = OnLoadFromCharacterSlot,
		DeleteFromCharacterSlot = OnDeleteFromCharacterSlot,
		DeleteCharacterProfile = OnDeleteCharacterProfile,
		ResolvePlayerPortrait = (portraitId, fallbackGender) =>
			PlayerPortraitTextureLoader.ResolveForHost(this, _bridge?.Service?.PlayerPortraits, portraitId, fallbackGender),
		ListPlayerPortraits = filter =>
			_bridge?.GetPlayerPortraitCatalog().ListPortraits(filter)
			?? PlayerPortraitCatalog.BuiltInPortraits.Where(p => p.MatchesGenderFilter(filter)).ToList(),
		SelectPlayerPortrait = OnSelectPlayerPortrait,
		ImportCustomPlayerPortrait = OnImportCustomPlayerPortrait,
		ReturnToLobby = OnReturnToLobby,
		SetOnboardingDismissed = dismissed =>
		{
			_state.OnboardingDismissed = dismissed;
			_bridge?.set_onboarding_completed(dismissed);
			QueueRedraw();
		},
		ResolveCardArtTextureId = (code, cardType, attribute) => _cardArtLoader?.RequestOrGetTextureId(this, code, 0, cardType, attribute, false) ?? 0UL,
		ResolveAvatarTextureId = ResolveAvatarTextureId,
		ResolveSpeakerAvatarTextureId = ResolveSpeakerAvatarTextureId,
		ResolvePortraitTextureId = ResolvePortraitTextureId,
		ResolvePortraitInfo = ResolvePortraitInfo,
		ResolveRoomBannerTextureId = ResolveRoomBannerTextureId,
		ResolveSceneBackgroundTextureId = ResolveSceneBackgroundTextureId,
		ResolveSignatureCardTextureId = ResolveSignatureCardTextureId,
		OpenCgGallery = OnOpenCgGallery,
		OpenAlterSphereGrid = OnOpenAlterSphereGrid,
		GetAlterSphereCallbacks = BuildAlterSphereCallbacks,
		DismissActiveEventCg = OnDismissActiveEventCg,
		ShowEventCgOnStage = OnShowEventCgOnStage,
		ToggleCgFavorite = OnToggleCgFavorite,
		UnlockAllCgs = OnUnlockAllCgs,
		ResolveCgTexture = (path, fullRes) => CgImageTextureLoader.ResolveForHost(this, path, fullRes),
		PlaySfx = EmitSfx,
	};

	private void OnOpenCgGallery()
	{
		_state.CloseAllOverlays();
		if (_bridge is not null)
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		_state.CgGalleryState.GridScrollY = 0f;
		_state.CgGalleryOverlayOpen = true;
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnOpenAlterSphereGrid()
	{
		_state.CloseAllOverlays();
		if (_bridge is not null)
			_state.AlterSphereSnapshot = _bridge.GetAlterSphereSnapshot();
		_state.AlterSpherePendingConfirm = null;
		_state.AlterSphereDragging = false;
		_state.AlterSphereMovingFromGrid = false;
		_state.AlterSphereSelectedHandInstanceId = "";
		_state.AlterSphereLastPreviewKey = "";
		_state.AlterSphereCachedPreview = null;
		_state.AlterSphereOverlayOpen = true;
		EmitSfx("button");
		QueueRedraw();
	}

	private void ApplyAlterSphereOutcomeUi(AlterSphereActionOutcome outcome, bool isOverwrite = false, string handId = "", int targetX = -1, int targetY = -1)
	{
		_state.AlterSphereSnapshot = outcome.Snapshot;
		_state.AlterSphereLastPreviewKey = "";
		_state.AlterSphereCachedPreview = null;
		if (outcome.RequiresConfirmation)
		{
			_state.AlterSpherePendingConfirm = new PendingAlterSphereConfirm(isOverwrite, handId, targetX, targetY, outcome.ConfirmationPrompt);
			EmitSfx("button");
		}
		else
		{
			_state.ShowToast(outcome.Message, outcome.Success ? 2.6f : 3.0f);
			EmitSfx(outcome.Success ? "button" : "cancel");
		}
		QueueRedraw();
	}

	private ExplorationAlterSphereView.Callbacks BuildAlterSphereCallbacks() => new()
	{
		PreviewOperation = (handId, fx, fy, tx, ty) =>
			_bridge is not null
				? _bridge.AlterSpherePreviewOperation(handId, fx, fy, tx, ty)
				: new AlterSphereHoverPreview(false, "", "桥接未就绪", tx, ty, false, false, false, false, AlterSphereResonanceTier.None, [], [], [], 0, 0, 0, []),
		PlaceFromHand = (handId, x, y) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSpherePlaceFromHand(handId, x, y));
		},
		MoveOrSwap = (fx, fy, tx, ty) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereMoveOrSwap(fx, fy, tx, ty));
		},
		RetrieveToStash = (x, y, force) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereRetrieveToStash(x, y, force), isOverwrite: false, targetX: x, targetY: y);
		},
		OverwriteWithCard = (handId, x, y, force) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereOverwriteWithCard(handId, x, y, force), isOverwrite: true, handId: handId, targetX: x, targetY: y);
		},
		ToggleTileLock = (x, y, locked) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereSetTileLock(x, y, locked, locked ? "玩家手动锁定保护" : ""));
		},
		ToggleHandPin = (handId, pinned) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereSetHandCardPinned(handId, pinned));
		},
		AdvanceCycle = () =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereAdvanceCycle());
		},
		CollectPendingYield = (x, y) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereCollectPendingYield(x, y));
		},
		CollectAllPendingYields = () =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereCollectAllPendingYields());
		},
		HandDestructionMulligan = () =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereHandDestructionMulligan());
		},
		TryDimensionalMerge = (x, y) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereTryDimensionalMerge(x, y));
		},
		LowCostReforgeTile = handId =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereLowCostReforgeTile(handId));
		},
		BanishRecycleTile = (x, y) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereBanishRecycleTile(x, y));
		},
		ClaimEmergencySupplyRescue = () =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereClaimEmergencySupplyRescue());
		},
		InteractWithCharacter = (x, y, npcId, action) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereInteractWithCharacter(x, y, npcId, action));
		},
		ExploreTileNode = (x, y, partnerId) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereExploreTileNode(x, y, partnerId));
		},
		SetManagementMode = mode =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereSetManagementMode(mode));
		},
		CompleteBondCommission = (x, y, npcId) =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereCompleteBondCommission(x, y, npcId));
		},
		RepayDebtFromWallet = amountDp =>
		{
			if (_bridge is not null)
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereRepayDebtFromWallet(amountDp));
		},
		OpenMonthlyCollectionEvent = () =>
		{
			_state.AlterSphereOverlayOpen = false;
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("tushan_monthly_collection", scriptRelativePath: "scripts/kojo/tushan_onboarding.erk");
			EmitSfx("button");
			QueueRedraw();
		},
		LaunchTileDuel = (x, y, partnerId) =>
		{
			if (_bridge is null)
				return;
			AlterSphereDuelModifierBundle bundle = _bridge.AlterSpherePrepareDuelModifiers(x, y, partnerId ?? "");
			AlterSphereCellSnapshot? cell = _state.AlterSphereSnapshot?.Cells.FirstOrDefault(c => c.X == x && c.Y == y);
			AlterSphereAttractedCharacter? opp = cell?.AttractedCharacters.FirstOrDefault();
			string oppName = opp is not null ? $"{opp.DisplayName}（{bundle.TileName}）" : $"星域守卫（{bundle.TileName}）";
			string botDeckId = !string.IsNullOrWhiteSpace(opp?.PreferredDeckId) ? opp.PreferredDeckId : "builtin:vanguard_leon";
			_state.ShowToast($"⚔ 载入星域决斗规则：{bundle.BuildCompactSummary()}", 3.0f);
			_state.AlterSphereOverlayOpen = false;
			EmitSfx("button");
			EmitSignal(
				SignalName.LaunchExplorationDuelRequested,
				"single_1v1",
				oppName,
				botDeckId,
				"",
				"",
				opp?.CharacterId ?? "",
				partnerId ?? "",
				$"altersphere:{x},{y}",
				"friendly",
				"");
		},
		PlaySfx = EmitSfx,
	};

	private void OnDismissActiveEventCg()
	{
		if (_bridge is null)
			return;
		_bridge.HideEventCg();
		EmitSfx("cancel");
		QueueRedraw();
	}

	private void OnShowEventCgOnStage(string cgId)
	{
		if (_bridge is null || string.IsNullOrWhiteSpace(cgId))
			return;
		var (shown, _, entry) = _bridge.ShowEventCg(cgId);
		if (shown && entry is not null)
		{
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
			_state.ShowToast($"✦ 舞台已投影 CG：{entry.Title}", 2.4f);
		}
		QueueRedraw();
	}

	private void OnToggleCgFavorite(string cgId)
	{
		if (_bridge is null || string.IsNullOrWhiteSpace(cgId))
			return;
		var (found, isFav) = _bridge.ToggleCgFavorite(cgId);
		if (found)
		{
			_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
			_state.ShowToast(isFav ? "★ 已加入 CG 收藏夹" : "☆ 已取消 CG 收藏", 1.8f);
		}
		QueueRedraw();
	}

	private void OnUnlockAllCgs()
	{
		if (_bridge is null)
			return;
		int count = _bridge.UnlockAllCgs();
		_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		_state.ShowToast(count > 0 ? $"✦ 已预览解锁全部 {count} 张未收集 CG！" : "全部 CG 均已解锁。", 2.6f);
		QueueRedraw();
	}

	private void OnOpenGameSettings()
	{
		_state.CloseAllOverlays();
		EmitSfx("button");
		EmitSignal(SignalName.OpenSettingsRequested);
	}

	private void OnSelectTarget(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		_bridge.ExplorationSelectTarget(npcId);
		EmitSfx("button");
	}

	private void OnToggleGroupMode()
	{
		if (_bridge is null)
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationToggleGroupMode();
		_state.ShowToast(outcome.Message, 2.2f);
		EmitSfx("button");
	}

	private void OnMoveToRoom(string roomId)
	{
		if (_bridge is null || string.IsNullOrEmpty(roomId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationMoveToRoom(roomId);
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.4f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnMoveToRoomAndFocus(string roomId, string focusNpcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(roomId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationMoveToRoomAndFocus(roomId, focusNpcId ?? "");
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.6f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnStepCompass(int dx, int dy)
	{
		ExplorationUiSnapshot? snap = _state.Snapshot;
		if (snap is null || _bridge is null)
			return;

		int tx = snap.GridX + dx;
		int ty = snap.GridY + dy;
		if (tx < 0 || ty < 0)
			return;

		for (int i = 0; i < snap.MinimapCells.Count; i++)
		{
			MinimapCellSnapshot cell = snap.MinimapCells[i];
			if (cell.GridX == tx && cell.GridY == ty && cell.Exists && !cell.IsCurrent)
			{
				OnMoveToRoom(cell.RoomId);
				return;
			}
		}
	}

	private void OnTravelToDistrict(string districtId)
	{
		if (_bridge is null || string.IsNullOrEmpty(districtId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationTravelToDistrict(districtId);
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.8f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnTravelToCity(string cityId)
	{
		if (_bridge is null || string.IsNullOrEmpty(cityId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationTravelToCity(cityId);
		_state.ViewedOverworldCityId = cityId;
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 3.0f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnChangePlayerGender(EraGender gender)
	{
		if (_bridge?.Service is null)
			return;
		string curName = _state.Snapshot?.PlayerName ?? EraGenderRules.DefaultPlayerName;
		_bridge.Service.SetPlayerProfile(curName, gender);
		_bridge.UserSettings.PlayerGender = gender.ToKey();
		_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
		_state.ShowToast($"主角性别已切换为【{gender.ToDisplayName()}】", 2.4f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnRerollOverworld()
	{
		if (_bridge is null)
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationRerollOverworld();
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.8f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnExecuteCommand(int code)
	{
		if (code == 200)
		{
			_state.CloseAllOverlays();
			_state.TransitOverlayOpen = true;
			EmitSfx("button");
			return;
		}
		if (code == 203)
		{
			OnOpenCardShop();
			return;
		}
		if (code == 300)
		{
			_state.CloseAllOverlays();
			EmitSfx("button");
			EmitSignal(SignalName.OpenDeckEditorRequested);
			return;
		}
		if (code == 400)
		{
			_state.CloseAllOverlays();
			_state.DossierActiveTab = 0;
			_state.CharInfoOverlayOpen = true;
			EmitSfx("button");
			return;
		}
		if (code == 450)
		{
			OnOpenSpiritChamber();
			return;
		}
		if (code == 459)
		{
			OnSaveProgress();
			return;
		}
		if (code == 460)
		{
			OnTogglePresentationMode();
			return;
		}
		if (code == 500)
		{
			OnOpenDungeonTower();
			return;
		}

		if (_bridge is null)
			return;

		ExplorationActionOutcome outcome = _bridge.ExplorationExecuteCommand(code);
		if (string.Equals(outcome.OpenPanelKey, "vn_theater", StringComparison.Ordinal))
		{
			_state.InteractionMode = ExplorationInteractionMode.GalSlg;
			StartVnTheater("vn_theater");
			EmitSfx("button");
			QueueRedraw();
			return;
		}
		if (string.Equals(outcome.OpenPanelKey, "cycle_outfit", StringComparison.Ordinal))
		{
			string? tgtId = _state.Snapshot?.FocusedTarget?.Id;
			if (!string.IsNullOrEmpty(tgtId))
				OnCycleNpcOutfit(tgtId);
			return;
		}
		if (outcome.DuelLaunch is { } duel)
		{
			_state.CloseAllOverlays();
			bool directLaunch = string.Equals(outcome.OpenPanelKey, "direct_wager_duel", StringComparison.Ordinal);
			// Open crisp Pre-Duel Wager selector modal for standard [101]/[102] duels; launch directly for direct wager actions [120]..[123]/[127]
			if (!directLaunch && string.IsNullOrEmpty(duel.IncidentId) && string.IsNullOrEmpty(duel.DungeonNodeId))
			{
				_state.PendingWagerLaunch = duel;
				EmitSfx("button");
				return;
			}
			EmitSfx("duel_start");
			EmitSignal(
				SignalName.LaunchExplorationDuelRequested,
				duel.ModeKey,
				duel.OpponentName,
				duel.BotDeckId,
				duel.PartnerDeckId,
				duel.Opp2DeckId,
				duel.NpcId,
				duel.PartnerNpcId,
				duel.IncidentId,
				duel.WagerKind,
				duel.DungeonNodeId);
			return;
		}

		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.8f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void BindVnTheaterEngine(EraVnTheaterEngine engine)
	{
		if (ReferenceEquals(_vnEngine, engine) && _subscribedToVnEngine)
			return;
		if (_vnEngine is not null && _subscribedToVnEngine)
		{
			_vnEngine.StateChanged -= OnEraVnStateChanged;
			_vnEngine.StageCueEmitted -= OnEraVnStageCueEmitted;
			_vnEngine.SessionEnded -= OnEraVnSessionEnded;
		}
		_vnEngine = engine;
		_vnEngine.StateChanged += OnEraVnStateChanged;
		_vnEngine.StageCueEmitted += OnEraVnStageCueEmitted;
		_vnEngine.SessionEnded += OnEraVnSessionEnded;
		_subscribedToVnEngine = true;
	}

	private void DrainVnMainThreadQueue()
	{
		bool changed = false;
		while (_vnMainThreadQueue.TryDequeue(out Action? action))
		{
			action();
			changed = true;
		}
		if (changed)
			QueueRedraw();
	}

	private void OnEraVnStateChanged(EraVnLineState vnLine)
	{
		_vnMainThreadQueue.Enqueue(() => ApplyEraVnLineOnMainThread(vnLine));
	}

	private void OnEraVnStageCueEmitted(EraVnStageCue cue)
	{
		_vnMainThreadQueue.Enqueue(() => ApplyEraVnStageCueOnMainThread(cue));
	}

	private void OnEraVnSessionEnded()
	{
		_vnMainThreadQueue.Enqueue(HandleEraVnSessionEndedOnMainThread);
	}

	private void ApplyEraVnLineOnMainThread(EraVnLineState vnLine)
	{
		if (!_state.VnTheaterActive)
			return;

		// Track active VN stage cast strictly from speakers participating in this scene (never unrelated room bystanders!)
		RegisterVnStageSpeaker(vnLine.SpeakerKey, updateLastSpeaker: true);
		if (vnLine.ConcurrentLines is { Count: > 0 })
		{
			for (int i = 0; i < vnLine.ConcurrentLines.Count; i++)
				RegisterVnStageSpeaker(vnLine.ConcurrentLines[i].SpeakerKey, updateLastSpeaker: false);
		}

		EgoDialogueLine line = EgoVnDialogueHostBridge.ToEgoDialogueLine(vnLine, _state.VnLastLineId);
		_state.VnLastLineId = line.Id;
		bool instant = vnLine.IsChoicePromptUpdate || _vnInstantNextLine;
		_vnInstantNextLine = false;
		_state.VnDialogue.SetLine(line, instant: instant);

		if (_bridge is not null)
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
	}

	private void RegisterVnStageSpeaker(string? speakerKey, bool updateLastSpeaker)
	{
		if (string.IsNullOrWhiteSpace(speakerKey) ||
			string.Equals(speakerKey, "player", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(speakerKey, "narrator", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(speakerKey, "system", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		if (updateLastSpeaker)
			_state.VnLastSpeakerNpcId = speakerKey;

		if (!_state.VnStageCastIds.Any(id => string.Equals(id, speakerKey, StringComparison.OrdinalIgnoreCase)) &&
			_state.VnStageCastIds.Count < 4)
		{
			_state.VnStageCastIds.Add(speakerKey);
		}
	}

	private void ApplyEraVnStageCueOnMainThread(EraVnStageCue cue)
	{
		switch (cue.Kind.ToLowerInvariant())
		{
			case "toast" when !string.IsNullOrWhiteSpace(cue.Value):
				_state.ShowToast(cue.Value, 3.0f);
				break;
			case "sfx" or "se":
				EmitSfx(string.IsNullOrWhiteSpace(cue.Value) ? "button" : cue.Value);
				break;
		}
	}

	private void HandleEraVnSessionEndedOnMainThread()
	{
		if (!_state.VnTheaterActive)
			return;

		StopVnTheater(stopEngine: false);
		if (_bridge is not null)
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
		_state.ShowToast("VN 互动剧场已告一段落。", 2.2f);
	}

	private void OnToggleVnTheater()
	{
		_state.ActionDockExpanded = false;
		if (_state.VnTheaterActive)
			StopVnTheater();
		else
			StartVnTheater("vn_theater");
		EmitSfx("button");
		QueueRedraw();
	}

	private void StartVnTheater(
		string eventName = "vn_theater",
		bool instantFirstLine = false,
		bool waitSynchronously = false,
		string? scriptRelativePath = null)
	{
		if (_vnEngine is null && _bridge?.Service is { } svc)
			BindVnTheaterEngine(svc.VnTheater);

		if (_vnEngine is null)
		{
			_state.ShowToast("EraScript 剧场引擎尚未就绪。", 2.4f);
			return;
		}

		string effectiveEvent = eventName;
		(string srcOrPath, bool isFilePath) = !string.IsNullOrWhiteSpace(scriptRelativePath)
			? EgoVnDialogueHostBridge.ResolveVnErkSource(_bridge, scriptRelativePath)
			: (string.Equals(eventName, "vn_theater", StringComparison.OrdinalIgnoreCase) && !waitSynchronously
				? EgoVnDialogueHostBridge.ResolveVnErkSourceForTarget(_bridge, _state.Snapshot?.FocusedTarget, out effectiveEvent)
				: EgoVnDialogueHostBridge.ResolveVnErkSource(_bridge));
		_state.VnTheaterActive = true;
		_state.VnLastLineId = "";
		_state.VnActiveEventKey = effectiveEvent;
		_state.VnLastSpeakerNpcId = "";
		_state.VnStageCastIds.Clear();
		if (effectiveEvent.StartsWith("tushan_newgame_onboarding", StringComparison.OrdinalIgnoreCase) ||
			effectiveEvent.StartsWith("tushan_monthly_collection", StringComparison.OrdinalIgnoreCase))
		{
			// Exact left-center-right trio cast matching cg_tushan_first_meeting (Feiying / Qingzhi / Ruotao)
			_state.VnStageCastIds.Add("tushan_feiying");
			_state.VnStageCastIds.Add("tushan_qingzhi");
			_state.VnStageCastIds.Add("tushan_ruotao");
		}
		else if (effectiveEvent.StartsWith("vn_theater_ryugu_trinity", StringComparison.OrdinalIgnoreCase))
		{
			// Left-center-right trio cast matching cg_ryugu_family_hall (Aone / Aori / Aoya)
			_state.VnStageCastIds.Add("ryugu_aone");
			_state.VnStageCastIds.Add("ryugu_aori");
			_state.VnStageCastIds.Add("ryugu_aoya");
		}
		else if (_state.Snapshot?.FocusedTarget is { } vnFocus && !string.IsNullOrWhiteSpace(vnFocus.Id) &&
			effectiveEvent.Contains(vnFocus.Id, StringComparison.OrdinalIgnoreCase))
		{
			_state.VnStageCastIds.Add(vnFocus.Id);
			_state.VnLastSpeakerNpcId = vnFocus.Id;
		}
		_state.ClearPendingGalKojoBeats();
		_state.ShowBacklogHistory = false;
		_state.VnDialogue.UiHidden = false;
		_state.VnDialogue.NvlPageLines.Clear();
		_vnInstantNextLine = instantFirstLine;

		Task<EraVnLineState?> startTask = _vnEngine.StartEventAsync(srcOrPath, effectiveEvent, isFilePath);
		if (waitSynchronously)
		{
			try
			{
				startTask.Wait(TimeSpan.FromSeconds(5));
			}
			catch
			{
				// Handled below via LastError / DrainVnMainThreadQueue
			}
			DrainVnMainThreadQueue();
			if (!_vnEngine.IsActive && _state.VnDialogue.CurrentLine is null)
			{
				string err = _vnEngine.LastError;
				StopVnTheater(stopEngine: false);
				if (!string.IsNullOrWhiteSpace(err))
					_state.ShowToast($"剧场脚本加载失败：{err}", 3.5f);
			}
			return;
		}

		_ = startTask.ContinueWith(t =>
		{
			if (t.IsFaulted || (t.IsCompletedSuccessfully && t.Result is null))
			{
				string err = t.Exception?.GetBaseException().Message ?? _vnEngine.LastError;
				_vnMainThreadQueue.Enqueue(() =>
				{
					if (_state.VnTheaterActive && !_vnEngine.IsActive)
					{
						StopVnTheater(stopEngine: false);
						if (!string.IsNullOrWhiteSpace(err))
							_state.ShowToast($"剧场脚本加载失败：{err}", 3.5f);
					}
				});
			}
		}, TaskScheduler.Default);
	}

	private void AdvanceVnTheaterOnceForPreview()
	{
		if (_vnEngine is null || !_vnEngine.IsActive)
			return;
		try
		{
			_vnInstantNextLine = true;
			_vnEngine.AdvanceAsync().Wait(TimeSpan.FromSeconds(3));
			DrainVnMainThreadQueue();
			_state.VnDialogue.SkipTyping();
		}
		catch
		{
			// Preview helper best-effort
		}
	}

	private void AdvanceVnTheaterToChoicesForPreview()
	{
		if (_vnEngine is null || !_vnEngine.IsActive)
			return;
		for (int guard = 0; guard < 6 && _vnEngine.IsActive; guard++)
		{
			if (_vnEngine.CurrentLine is { Choices.Count: > 0 })
				break;
			AdvanceVnTheaterOnceForPreview();
		}
		DrainVnMainThreadQueue();
		_state.VnDialogue.SkipTyping();
	}

	private void StopVnTheater(bool stopEngine = true)
	{
		if (stopEngine)
			_vnEngine?.Stop();

		_state.VnTheaterActive = false;
		_state.VnLastLineId = "";
		_state.VnActiveEventKey = "";
		_state.VnLastSpeakerNpcId = "";
		_state.VnStageCastIds.Clear();
		_vnInstantNextLine = false;
		_bridge?.HideEventCg();
		if (_state.VnDialogue.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen)
			_state.VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
		if (_state.Snapshot is not null)
			_state.SyncLatestNarrativeToVn(_state.Snapshot, forceInstant: true);
	}

	private void OnVnDialogueAdvanceRequested(string nextId)
	{
		if (!_state.VnTheaterActive || _vnEngine is null || !_vnEngine.IsActive)
		{
			if (_state.GalDialogueVisible)
			{
				if (_state.TryAdvancePendingGalKojoBeat())
				{
					EmitSfx("button");
					QueueRedraw();
					return;
				}
				_state.GalDialogueVisible = false;
				EmitSfx("button");
				QueueRedraw();
			}
			return;
		}

		EmitSfx("button");
		_ = _vnEngine.AdvanceAsync();
	}

	private void OnVnResponseSelected(EgoDialogueResponse response)
	{
		if (!_state.VnTheaterActive || _vnEngine is null || !_vnEngine.IsActive)
			return;

		EmitSfx("button");
		_ = _vnEngine.SelectChoiceAsync(response.Id);
	}

	private void OnToggleCompanion(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationToggleCompanion(npcId);
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.6f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnSetLeadCompanion(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationSetLeadCompanion(npcId);
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.4f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnInviteAllCompanions()
	{
		if (_bridge is null)
			return;
		ExplorationActionOutcome outcome = _bridge.ExplorationInviteAllPresentCompanions();
		if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.6f);
		EmitSfx(outcome.Success ? "button" : "cancel");
	}

	private void OnDismissAllCompanions()
	{
		if (_bridge is null)
			return;
		_bridge.ExplorationDismissAllCompanions();
		_state.ShowToast("已与全部同行伙伴暂别。", 2.2f);
		EmitSfx("cancel");
	}

	private void OnCycleStoryteller()
	{
		if (_bridge is null)
			return;
		_bridge.ExplorationCycleStoryteller();
		string name = _state.Snapshot?.StorytellerName ?? "";
		if (!string.IsNullOrEmpty(name))
			_state.ShowToast($"叙事调度已切换为：{name}", 2.4f);
		EmitSfx("button");
	}

	private void OnTriggerIncidentNow()
	{
		if (_bridge is null)
			return;
		_bridge.ExplorationTriggerIncidentNow();
		_state.ShowToast("已接收一条新的星辉城市通告。", 2.2f);
		EmitSfx("button");
	}

	private void OnExecuteIncidentAction(ExplorationIncidentSnapshot inc, bool useTagDuel)
	{
		if (_bridge is null)
			return;

		if (inc.RequiresDuel)
		{
			TargetNpcSnapshot? lead = _state.Snapshot?.LeadCompanion;
			bool runTag = useTagDuel && lead is not null;
			string modeKey = runTag ? "tag_2v2" : "single_1v1";
			string partnerDeck = runTag ? lead!.PreferredDeckId : "";
			string partnerId = runTag ? lead!.Id : "";
			string opp2Deck = runTag ? inc.BotDeckId : "";

			EmitSfx("duel_start");
			EmitSignal(
				SignalName.LaunchExplorationDuelRequested,
				modeKey,
				string.IsNullOrWhiteSpace(inc.OpponentName) ? inc.Title : inc.OpponentName,
				inc.BotDeckId,
				partnerDeck,
				opp2Deck,
				"",
				partnerId,
				inc.IncidentId,
				"friendly",
				"");
			return;
		}

		_bridge.ExplorationResolveIncident(inc.IncidentId, true);
		_state.ShowToast($"已处理通告「{inc.Title}」。", 2.8f);
		EmitSfx("button");
	}

	private void OnDismissIncident(string incidentId)
	{
		if (_bridge is null || string.IsNullOrEmpty(incidentId))
			return;
		_bridge.ExplorationDismissIncident(incidentId);
		EmitSfx("cancel");
	}

	private void OnToggleLowEffects()
	{
		bool next = !LowEffectsMode;
		set_low_effects_mode(next);
		_state.ShowToast(next ? "已开启低特效模式（原生几何降级渲染）" : "已开启高画质光学 SDF 材质模式", 2.4f);
		EmitSfx("button");
	}

	private void OnTogglePresentationMode()
	{
		ExplorationInteractionMode next = _state.InteractionMode switch
		{
			ExplorationInteractionMode.GalSlg => ExplorationInteractionMode.ThreeColumnChronicle,
			ExplorationInteractionMode.ThreeColumnChronicle => ExplorationInteractionMode.EraClassic,
			_ => ExplorationInteractionMode.GalSlg,
		};
		OnSetInteractionMode(next);
	}

	private void OnSetInteractionMode(ExplorationInteractionMode mode)
	{
		_state.InteractionMode = mode;
		_state.ShowBacklogHistory = false;
		_state.ShowToast(
			mode switch
			{
				ExplorationInteractionMode.GalSlg => _state.HasExternalPortraits
					? "已切换至【剧场模式】· SLG / Gal 立绘互动舞台（BYOD 外部立绘）"
					: "已切换至【剧场模式】· SLG / Gal 立绘互动舞台",
				ExplorationInteractionMode.ThreeColumnChronicle => "已切换至【书卷模式】· 沉浸小说阅读 + 1~5/Shift/Ctrl 快捷矩阵",
				_ => "已切换至【经典模式】· 复古纯文终端 + 编号指令流",
			},
			2.6f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnToggleSafeStreamMode()
	{
		_state.SafeStreamMode = !_state.SafeStreamMode;
		_bridge?.SetSafeStreamMode(_state.SafeStreamMode);
		_state.ShowToast(
			_state.SafeStreamMode
				? "安心模式已开启：仅展示日常安全服装差分（主播/全年龄友好）。"
				: "安心模式已关闭：已解锁泳装/礼服/自定义扩展服装差分。",
			2.6f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnCycleNpcOutfit(string npcId)
	{
		if (string.IsNullOrWhiteSpace(npcId))
			return;

		List<OutfitVariantEntry> allowed = GetFilteredOutfitsForNpc(npcId);
		if (allowed.Count == 0)
		{
			_state.ShowToast("当前角色暂无可切换的多套服装差分（可挂载外部立绘目录）。", 2.4f);
			EmitSfx("cancel");
			return;
		}

		string curTag = _state.SelectedNpcOutfitTags.TryGetValue(npcId, out string? saved) ? saved : allowed[0].Tag;
		int curIdx = allowed.FindIndex(v => string.Equals(v.Tag, curTag, StringComparison.OrdinalIgnoreCase));
		if (curIdx < 0)
			curIdx = 0;
		int nextIdx = (curIdx + 1) % allowed.Count;
		OutfitVariantEntry next = allowed[nextIdx];
		_state.SelectedNpcOutfitTags[npcId] = next.Tag;
		_bridge?.ExplorationSetNpcOutfit(npcId, next.Tag);
		_state.ShowToast($"服装已切换为：{next.DisplayLabel}（{nextIdx + 1}/{allowed.Count}）", 2.0f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnOpenDungeonTower()
	{
		bool next = !_state.DungeonOverlayOpen;
		_state.CloseAllOverlays();
		if (next && _bridge is not null)
			_state.DungeonSnapshot = _bridge.GetDungeonSnapshot();
		_state.DungeonOverlayOpen = next;
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnOpenSpiritChamber()
	{
		_state.CloseAllOverlays();
		_state.DossierActiveTab = 1;
		_state.CharInfoOverlayOpen = true;
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnConfirmWagerLaunch(string wagerKind)
	{
		PendingExplorationDuelLaunch? duel = _state.PendingWagerLaunch;
		if (duel is null)
			return;
		string chosen = string.IsNullOrWhiteSpace(wagerKind) ? "friendly" : wagerKind;
		_state.SelectedWagerKind = chosen;
		_state.CloseAllOverlays();
		EmitSfx("duel_start");
		EmitSignal(
			SignalName.LaunchExplorationDuelRequested,
			duel.ModeKey,
			duel.OpponentName,
			duel.BotDeckId,
			duel.PartnerDeckId,
			duel.Opp2DeckId,
			duel.NpcId,
			duel.PartnerNpcId,
			duel.IncidentId,
			chosen,
			"");
	}

	private void OnSummonSpirit(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationSummonSpirit(npcId);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
	}

	private void OnDismissSpirit(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationDismissSpirit(npcId);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.4f);
		EmitSfx("cancel");
	}

	private void OnBatchSummonFavorites()
	{
		if (_bridge is null)
			return;
		ExplorationActionOutcome res = _bridge.ExplorationBatchSummonFavorites();
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 3.0f);
		EmitSfx(res.Success ? "button" : "cancel");
	}

	private void OnToggleFavoriteNpc(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationToggleFavoriteNpc(npcId);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.2f);
		EmitSfx("button");
	}

	private void OnSetNpcFavoriteSlot(string npcId, int slot)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationSetNpcFavoriteSlot(npcId, slot);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.2f);
		EmitSfx("button");
	}

	private void OnSetNpcSpeechProfile(string npcId, string speechStyleKey, string customColorHex)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationSetNpcSpeechProfile(npcId, speechStyleKey, customColorHex);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.4f);
		EmitSfx("button");
	}

	private void OnToggleShopStaff(string npcId)
	{
		if (_bridge is null || string.IsNullOrEmpty(npcId))
			return;
		ExplorationActionOutcome res = _bridge.ExplorationToggleShopStaff(npcId);
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
	}

	private void OnDungeonStartRun()
	{
		if (_bridge is null)
			return;
		DungeonActionOutcome res = _bridge.DungeonStartRun();
		_state.DungeonSnapshot = res.Snapshot;
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.8f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnDungeonEnterNode(string nodeId)
	{
		if (_bridge is null || string.IsNullOrEmpty(nodeId))
			return;
		DungeonActionOutcome res = _bridge.DungeonEnterNode(nodeId);
		_state.DungeonSnapshot = res.Snapshot;
		if (res.DuelLaunch is { } launch)
		{
			_state.CloseAllOverlays();
			EmitSfx("duel_start");
			EmitSignal(
				SignalName.LaunchExplorationDuelRequested,
				"single_1v1",
				launch.OpponentName,
				launch.BotDeckId,
				"",
				"",
				"",
				"",
				"",
				"friendly",
				launch.NodeId);
			return;
		}
		if (!string.IsNullOrWhiteSpace(res.Message))
			_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDungeonRestHeal()
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonResolveRestHeal();
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.6f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnDungeonRestPurgeCard(int cardCode)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonResolveRestPurgeCard(cardCode);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDungeonPickRelic(string relicId)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonPickRelic(relicId);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 3.0f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnDungeonMysteryChoice(string choiceKey)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonResolveMystery(choiceKey);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 3.0f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnDungeonAbandonRun()
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonAbandonRun();
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.6f);
		EmitSfx("cancel");
		QueueRedraw();
	}

	private void OnDungeonMerchantBuyCard(int offerIndex)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonMerchantBuyCard(offerIndex);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.6f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDungeonMerchantBuyRelic(string relicId)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonMerchantBuyRelic(relicId);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDungeonMerchantPurgeCard(int cardCode)
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonMerchantPurgeCard(cardCode);
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDungeonMerchantLeave()
	{
		if (_bridge is null) return;
		DungeonActionOutcome res = _bridge.DungeonMerchantLeave();
		_state.DungeonSnapshot = res.Snapshot;
		_state.ShowToast(res.Message, 2.2f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnOpenCardShop()
	{
		_state.CloseAllOverlays();
		EmitSfx("button");
		EmitSignal(SignalName.OpenCardShopRequested);
	}

	private void OnSaveProgress()
	{
		if (_bridge is null)
			return;
		bool next = !_state.SaveLoadOverlayOpen;
		_state.CloseAllOverlays();
		if (next)
		{
			_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog();
			_state.SaveLoadSelectedCharacterId = _state.WorldSaveCatalog?.ActiveCharacterId ?? "";
			_state.SaveLoadModeTab = 0;
			_state.SaveLoadAreaTab = 0;
			_state.SaveLoadCharScroll = 0f;
			_state.SaveLoadSlotScroll = 0f;
			_state.SaveLoadOverlayOpen = true;
		}
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnCreateNewManualSaveSlot()
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.CreateNewWorldManualSlot("手动存档");
		_state.SaveLoadSelectedCharacterId = res.Catalog.ActiveCharacterId;
		_state.WorldSaveCatalog = res.Catalog;
		_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnSelectSaveCharacter(string charId)
	{
		if (_bridge is null)
			return;
		_state.SaveLoadSelectedCharacterId = charId;
		_state.SaveLoadSlotScroll = 0f;
		_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog(string.IsNullOrWhiteSpace(charId) ? null : charId);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnSaveToWorldSlot(int slotId)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.SaveWorldManualSlot(slotId, "手动存档");
		_state.SaveLoadSelectedCharacterId = res.Catalog.ActiveCharacterId;
		_state.WorldSaveCatalog = res.Catalog;
		_state.ShowToast(res.Message, 2.8f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnQuickAutoSaveWorld()
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.AutoSaveWorld("手动刷新自动存档");
		_state.SaveLoadSelectedCharacterId = res.Catalog.ActiveCharacterId;
		_state.WorldSaveCatalog = res.Catalog;
		_state.ShowToast(res.Message, 2.6f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnLoadFromWorldSlot(int slotId)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.LoadWorldFromSlot(slotId);
		FinishWorldLoadResult(res);
	}

	private void OnLoadFromCharacterSlot(string characterId, int slotId, bool isAuto)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = isAuto
			? _bridge.LoadWorldAutoSlot(characterId, slotId)
			: _bridge.LoadWorldManualSlot(characterId, slotId);
		FinishWorldLoadResult(res);
	}

	private void FinishWorldLoadResult(WorldSaveActionResult res)
	{
		_state.WorldSaveCatalog = res.Catalog;
		_state.SaveLoadSelectedCharacterId = res.Catalog.ActiveCharacterId;
		if (res.Success && _bridge is not null)
		{
			_state.DungeonSnapshot = _bridge.GetDungeonSnapshot();
			_state.SafeStreamMode = res.AppliedSafeStreamMode;
			_state.CloseAllOverlays();
		}
		_state.ShowToast(res.Message, 3.0f);
		EmitSfx(res.Success ? "button" : "cancel");
		QueueRedraw();
	}

	private void OnDeleteWorldSlot(int slotId)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.DeleteWorldSaveSlot(slotId);
		_state.WorldSaveCatalog = res.Catalog;
		_state.ShowToast(res.Message, 2.4f);
		EmitSfx("cancel");
		QueueRedraw();
	}

	private void OnDeleteFromCharacterSlot(string characterId, int slotId, bool isAuto)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = isAuto
			? _bridge.DeleteWorldAutoSlot(characterId, slotId)
			: _bridge.DeleteWorldManualSlot(characterId, slotId);
		_state.WorldSaveCatalog = _bridge.GetWorldSaveCatalog(characterId);
		_state.ShowToast(res.Message, 2.4f);
		EmitSfx("cancel");
		QueueRedraw();
	}

	private void OnDeleteCharacterProfile(string characterId)
	{
		if (_bridge is null)
			return;
		WorldSaveActionResult res = _bridge.DeleteWorldCharacter(characterId);
		_state.SaveLoadSelectedCharacterId = res.Catalog.ViewedCharacterId;
		_state.WorldSaveCatalog = res.Catalog;
		_state.ShowToast(res.Message, 2.6f);
		EmitSfx("cancel");
		QueueRedraw();
	}

	private void OnSelectPlayerPortrait(string portraitId)
	{
		if (_bridge is null || string.IsNullOrWhiteSpace(portraitId))
			return;
		_bridge.SetPlayerPortrait(portraitId);
		_state.ShowToast("已更新主角立绘。", 2.0f);
		EmitSfx("button");
		QueueRedraw();
	}

	private void OnImportCustomPlayerPortrait(string genderTag)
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
			_state.ShowToast(res.Message, 2.6f);
			if (res.Success)
			{
				_state.PlayerPortraitPickerFilter = "custom";
				EmitSfx("button");
			}
			else
			{
				EmitSfx("cancel");
			}
			QueueRedraw();
			dlg.QueueFree();
		};
		dlg.Canceled += () => dlg.QueueFree();
		AddChild(dlg);
		dlg.PopupCenteredRatio(0.68f);
	}

	private void OnReturnToLobby()
	{
		_bridge?.AutoSaveWorld("返回主大厅自动存档");
		_state.CloseAllOverlays();
		EmitSfx("cancel");
		EmitSignal(SignalName.ReturnToLobbyRequested);
	}

	private void EmitSfx(string key)
	{
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaySfxRequested, key);
	}

	// =========================================================================
	// Runtime Read-Only BYOD External Portrait & Room Banner Loader (Zero Repo Assets)
	// =========================================================================

	private void LoadOptionalExternalAvatars()
	{
		_avatarTextureIds.Clear();
		_npcPortraitCache.Clear();
		_textureAspectCache.Clear();
		_textureHasAlphaCache.Clear();
		_roomBannerCache.Clear();
		_sceneBackgroundCache.Clear();
		_customNpcOutfits.Clear();
		_externalStandingFolders.Clear();
		_externalPortraitFiles.Clear();
		_externalRoomBannerFiles.Clear();
		_detectedEraResourcesRoot = "";

		if (_bridge?.Service is null)
			return;

		string? playerPath = _bridge.Service.GetAvatarPath("player");
		TryRegisterAvatarFile("player", playerPath);

		string? gameRoot = _bridge.Workspace?.GameRoot;
		string? resRoot = null;
		try { resRoot = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\'); }
		catch { }

		// Tier 0: Built-in 100% original NPC standing portraits (<resRoot>/assets/portraits/npc/<npcId>/* & <gameRoot>/assets/portraits/npc/<npcId>/*)
		if (!string.IsNullOrWhiteSpace(resRoot))
			IndexCustomPortraitFolders(System.IO.Path.Combine(resRoot, "assets", "portraits", "npc"));
		if (!string.IsNullOrWhiteSpace(gameRoot))
			IndexCustomPortraitFolders(System.IO.Path.Combine(gameRoot, "assets", "portraits", "npc"));
		IndexBuiltInResNpcPortraits();

		// Tier 0a: Enabled Mod avatars & standing portraits (<ModDir>/avatars/* & <ModDir>/portraits/<npcId>/*)
		if (_bridge.Workspace is not null)
		{
			foreach (string modDir in _bridge.Workspace.EnumerateOrderedEnabledModDirectories())
			{
				IndexAvatarDirectory(System.IO.Path.Combine(modDir, "avatars"), overwriteExisting: true);
				IndexCustomPortraitFolders(System.IO.Path.Combine(modDir, "portraits"));
			}
		}
		else if (!string.IsNullOrWhiteSpace(resRoot))
		{
			string resModsDir = System.IO.Path.Combine(resRoot, "mods");
			if (System.IO.Directory.Exists(resModsDir))
			{
				try
				{
					foreach (string modDir in System.IO.Directory.EnumerateDirectories(resModsDir).OrderBy(static d => d, StringComparer.OrdinalIgnoreCase))
					{
						IndexAvatarDirectory(System.IO.Path.Combine(modDir, "avatars"), overwriteExisting: true);
						IndexCustomPortraitFolders(System.IO.Path.Combine(modDir, "portraits"));
					}
				}
				catch { }
			}
		}

		// Tier 0b: Optional user-provided root avatars & standing portraits (<GameRoot>/avatars/* & <GameRoot>/portraits/<npcId>/* — overrides Mods!)
		if (!string.IsNullOrWhiteSpace(gameRoot))
		{
			IndexAvatarDirectory(System.IO.Path.Combine(gameRoot, "avatars"), overwriteExisting: false);
			IndexCustomPortraitFolders(System.IO.Path.Combine(gameRoot, "portraits"));
		}

		_state.HasExternalPortraits =
			_customNpcOutfits.Count > 0 ||
			_avatarTextureIds.Count > 1;
		// Always enable full-bleed SLG/Galgame Stage by default (uses BYOD backgrounds or 100% original Starlight City 16:9 anime scenery!)
		_state.GalStagePortraitMode = true;

		// Tier 1 & Tier 2: Non-blocking background BYOD read-only discovery for external eraOCG2-format resources
		// (UFUFU/<NO>/<NO>_<OUTFIT>.* standing portraits, CHARA/*_FACE.*, ROOMS/*_ROOM.*).
		// Offloaded from the main UI thread so large 10,000+ file portrait packs on Android FUSE or HDD never stall startup or trigger ANR.
		_ = Task.Run(() =>
		{
			string detectedRoot = DiscoverExternalEraResourcesRoot(gameRoot, resRoot);
			if (string.IsNullOrEmpty(detectedRoot))
				return;

			var standing = new List<StandingCharaFolder>(64);
			var faces = new List<string>(64);
			var rooms = new List<string>(64);
			IndexExternalStandingFolders(System.IO.Path.Combine(detectedRoot, "UFUFU"), standing);
			IndexExternalEraImages(System.IO.Path.Combine(detectedRoot, "CHARA"), "_FACE", faces);
			IndexExternalEraImages(System.IO.Path.Combine(detectedRoot, "ROOMS"), "_ROOM", rooms);

			if (standing.Count == 0 && faces.Count == 0 && rooms.Count == 0)
				return;

			_vnMainThreadQueue.Enqueue(() =>
			{
				if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
					return;
				_detectedEraResourcesRoot = detectedRoot;
				_externalStandingFolders.Clear();
				_externalStandingFolders.AddRange(standing);
				_externalPortraitFiles.Clear();
				_externalPortraitFiles.AddRange(faces);
				_externalRoomBannerFiles.Clear();
				_externalRoomBannerFiles.AddRange(rooms);
				_npcPortraitCache.Clear();
				_roomBannerCache.Clear();
				_state.HasExternalPortraits = true;
				GD.Print($"[EgoPro] BYOD Era resources mounted read-only: {standing.Count} standing sets, {faces.Count} face cards, {rooms.Count} room banners ({detectedRoot})");
				MarkDirty(3);
			});
		});
	}

	private void IndexAvatarDirectory(string avatarsDir, bool overwriteExisting)
	{
		if (!System.IO.Directory.Exists(avatarsDir))
			return;
		try
		{
			foreach (string file in System.IO.Directory.EnumerateFiles(avatarsDir))
			{
				if (!IsSupportedImageExtension(System.IO.Path.GetExtension(file)))
					continue;
				string key = System.IO.Path.GetFileNameWithoutExtension(file);
				if (!string.IsNullOrEmpty(key) && (overwriteExisting || !_avatarTextureIds.ContainsKey(key)))
					TryRegisterAvatarFile(key, file);
			}
		}
		catch
		{
		}
	}

	private void IndexBuiltInResNpcPortraits()
	{
		// Packaged .pck / Android APK fallback when res://assets/portraits/npc/ is packed rather than loose on disk
		const string resBase = "res://assets/portraits/npc";
		try
		{
			using DirAccess? rootDir = DirAccess.Open(resBase);
			if (rootDir is null)
				return;
			rootDir.ListDirBegin();
			while (true)
			{
				string npcKey = rootDir.GetNext();
				if (string.IsNullOrEmpty(npcKey))
					break;
				if (!rootDir.CurrentIsDir() || npcKey.StartsWith(".", StringComparison.Ordinal))
					continue;
				if (_customNpcOutfits.ContainsKey(npcKey))
					continue;

				string subPath = $"{resBase}/{npcKey}";
				using DirAccess? subDir = DirAccess.Open(subPath);
				if (subDir is null)
					continue;
				var list = new List<OutfitVariantEntry>();
				subDir.ListDirBegin();
				while (true)
				{
					string fileName = subDir.GetNext();
					if (string.IsNullOrEmpty(fileName))
						break;
					if (subDir.CurrentIsDir() || fileName.StartsWith(".", StringComparison.Ordinal))
						continue;
					string cleanName = fileName.EndsWith(".import", StringComparison.OrdinalIgnoreCase)
						? fileName[..^".import".Length]
						: fileName;
					if (!IsSupportedImageExtension(System.IO.Path.GetExtension(cleanName)))
						continue;
					string rawTag = System.IO.Path.GetFileNameWithoutExtension(cleanName).Trim();
					if (string.IsNullOrEmpty(rawTag))
						continue;
					string normTag = rawTag.ToUpperInvariant();
					if (IsBlockedExplicitTag(normTag))
						continue;
					if (list.Any(v => string.Equals(v.Tag, normTag, StringComparison.OrdinalIgnoreCase)))
						continue;
					bool safeEveryday = !IsExtendedCostumeTag(normTag);
					list.Add(new OutfitVariantEntry(normTag, FormatOutfitLabel(normTag, rawTag), $"{subPath}/{cleanName}", safeEveryday));
				}
				subDir.ListDirEnd();

				if (list.Count > 0)
				{
					list.Sort((a, b) =>
					{
						int cmp = OutfitPriority(a.Tag).CompareTo(OutfitPriority(b.Tag));
						return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.DisplayLabel, b.DisplayLabel);
					});
					_customNpcOutfits[npcKey] = list;
				}
			}
			rootDir.ListDirEnd();
		}
		catch
		{
		}
	}

	private void IndexCustomPortraitFolders(string portraitsRoot)
	{
		if (!System.IO.Directory.Exists(portraitsRoot))
			return;
		try
		{
			foreach (string dir in System.IO.Directory.EnumerateDirectories(portraitsRoot))
			{
				string npcKey = System.IO.Path.GetFileName(dir);
				if (string.IsNullOrWhiteSpace(npcKey))
					continue;
				var list = new List<OutfitVariantEntry>();
				foreach (string file in System.IO.Directory.EnumerateFiles(dir))
				{
					if (!IsSupportedImageExtension(System.IO.Path.GetExtension(file)))
						continue;
					string rawTag = System.IO.Path.GetFileNameWithoutExtension(file).Trim();
					if (string.IsNullOrEmpty(rawTag))
						continue;
					string normTag = rawTag.ToUpperInvariant();
					if (IsBlockedExplicitTag(normTag))
						continue;
					bool safeEveryday = !IsExtendedCostumeTag(normTag);
					list.Add(new OutfitVariantEntry(normTag, FormatOutfitLabel(normTag, rawTag), file, safeEveryday));
				}
				if (list.Count > 0)
				{
					list.Sort((a, b) =>
					{
						int cmp = OutfitPriority(a.Tag).CompareTo(OutfitPriority(b.Tag));
						return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.DisplayLabel, b.DisplayLabel);
					});
					_customNpcOutfits[npcKey] = list;
				}
			}
		}
		catch
		{
		}
	}

	private static void IndexExternalStandingFolders(string ufufuRoot, List<StandingCharaFolder> targetList)
	{
		if (!System.IO.Directory.Exists(ufufuRoot))
			return;
		try
		{
			foreach (string dir in System.IO.Directory.EnumerateDirectories(ufufuRoot))
			{
				string folderName = System.IO.Path.GetFileName(dir);
				int sortKey = ParseLeadingNumber(folderName);
				if (sortKey == int.MaxValue)
					continue;

				var byTag = new Dictionary<string, OutfitVariantEntry>(StringComparer.OrdinalIgnoreCase);
				foreach (string file in System.IO.Directory.EnumerateFiles(dir))
				{
					if (!IsSupportedImageExtension(System.IO.Path.GetExtension(file)))
						continue;
					string stem = System.IO.Path.GetFileNameWithoutExtension(file);
					int us = stem.IndexOf('_');
					if (us <= 0 || us >= stem.Length - 1)
						continue;

					// Match exact base outfit files like 1000_BODY, 1000_MODN, 1000_MAID (skip multi-frame numbered suffixes)
					string rest = stem[(us + 1)..];
					if (rest.Contains('_'))
						continue;

					string tag = rest.ToUpperInvariant();
					if (!TryClassifyStandingOutfitTag(tag, out string label, out bool isSafeEveryday))
						continue;

					if (!byTag.ContainsKey(tag))
						byTag[tag] = new OutfitVariantEntry(tag, label, file, isSafeEveryday);
				}

				if (byTag.Count == 0)
					continue;

				// Only accept standing character folders that have at least 1 strict safe everyday outfit (BODY / MODN / MAID / UNIF / SANT / EVENT)
				if (!byTag.Values.Any(static v => v.IsSafeEveryday))
					continue;

				var variants = byTag.Values.ToList();
				variants.Sort((a, b) => OutfitPriority(a.Tag).CompareTo(OutfitPriority(b.Tag)));
				targetList.Add(new StandingCharaFolder(sortKey, folderName, variants));
			}

			targetList.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));
		}
		catch
		{
		}
	}

	private static bool TryClassifyStandingOutfitTag(string tag, out string label, out bool isSafeEveryday)
	{
		// Strict whitelist of standing costume tags (NEVER indexes explicit event CGs!)
		switch (tag)
		{
			case "BODY": label = "默认"; isSafeEveryday = true; return true;
			case "MODN": label = "私服"; isSafeEveryday = true; return true;
			case "MAID": label = "女仆"; isSafeEveryday = true; return true;
			case "UNIF": label = "制服"; isSafeEveryday = true; return true;
			case "SANT": label = "冬装"; isSafeEveryday = true; return true;
			case "EVENT": label = "礼装"; isSafeEveryday = true; return true;
			case "SUIT": label = "西装"; isSafeEveryday = true; return true;
			case "IDOL": label = "偶像"; isSafeEveryday = true; return true;
			case "MAGI": label = "魔导"; isSafeEveryday = true; return true;
			case "SWIM": label = "泳装"; isSafeEveryday = false; return true;
			case "BUNY": label = "兔装"; isSafeEveryday = false; return true;
			case "COWB": label = "牛仔"; isSafeEveryday = false; return true;
			case "GOLD": label = "金礼"; isSafeEveryday = false; return true;
			default:
				label = "";
				isSafeEveryday = false;
				return false;
		}
	}

	private static bool IsBlockedExplicitTag(string tag) =>
		tag.StartsWith("H_", StringComparison.Ordinal) ||
		tag is "H" or "NUDE" or "UNDR" or "HAME" or "FELA" or "PAIZ" or "INSA" or "INST" or "KIJO" or "AFTR" or "SHOK" or "BEAS" or "SELF" or "CHUH" or "SUMT" or "AMSK" or "HAND" or "FOOT" or "POLE" or "KISS" ||
		tag.StartsWith("CUM", StringComparison.Ordinal);

	private static bool IsExtendedCostumeTag(string tag) =>
		tag is "SWIM" or "BUNY" or "COWB" or "GOLD" or "TRIK" or "BIKI";

	private static string FormatOutfitLabel(string tag, string? rawTag = null) => tag switch
	{
		"BODY" or "DEFAULT" or "默认" => "默认",
		"DAILY" or "日常" or "日常形态" => "日常形态",
		"HOME" or "STREAM" or "宅家" or "宅家形态" => "宅家形态",
		"MODN" or "CASUAL" or "私服" => "私服",
		"LOUNGE" or "居家" => "居家",
		"QIPAO" or "CHEONGSAM" or "旗袍" or "旗袍装" => "旗袍装",
		"WEDDING" or "BRIDAL" or "婚纱" or "嫁衣" or "婚礼装" => "婚礼装",
		"SWIM" or "SWIMSUIT" or "泳装" => "泳装",
		"MAID" => "女仆",
		"UNIF" or "SCHOOL" => "制服",
		"SANT" or "WINTER" => "冬装",
		"EVENT" or "DRESS" or "礼装" => "礼装",
		"SUIT" => "西装",
		"IDOL" => "偶像",
		"MAGI" => "魔导",
		"BUNY" => "兔装",
		"COWB" => "牛仔",
		"GOLD" => "金礼",
		_ => !string.IsNullOrWhiteSpace(rawTag)
			? (rawTag.Length <= 6 ? rawTag : rawTag[..6])
			: (tag.Length <= 6 ? tag : tag[..6]),
	};

	private static int OutfitPriority(string tag) => tag switch
	{
		"BODY" or "DEFAULT" or "默认" => 0,
		"DAILY" or "日常" or "日常形态" => 0,
		"MODN" or "CASUAL" or "私服" => 1,
		"LOUNGE" or "居家" => 2,
		"UNIF" or "SCHOOL" => 2,
		"HOME" or "STREAM" or "宅家" or "宅家形态" => 2,
		"QIPAO" or "CHEONGSAM" or "旗袍" or "旗袍装" => 3,
		"EVENT" or "DRESS" or "礼装" => 4,
		"WEDDING" or "BRIDAL" or "婚纱" or "嫁衣" or "婚礼装" => 5,
		"泳装" or "SWIMSUIT" => 6,
		"MAID" => 7,
		"SANT" => 8,
		"SUIT" => 9,
		"IDOL" => 10,
		"MAGI" => 11,
		"SWIM" => 20,
		"BUNY" => 21,
		"COWB" => 22,
		"GOLD" => 23,
		_ => 30,
	};

	private static string DiscoverExternalEraResourcesRoot(string? gameRoot, string? resRoot = null)
	{
		var candidates = new List<string>(6);

		string? envDir = System.Environment.GetEnvironmentVariable("EGOPRO_ERA_RESOURCES_DIR");
		if (!string.IsNullOrWhiteSpace(envDir))
		{
			string trimmed = envDir.Trim().Trim('"');
			candidates.Add(trimmed);
			candidates.Add(System.IO.Path.Combine(trimmed, "resources"));
		}

		if (!string.IsNullOrWhiteSpace(gameRoot))
		{
			candidates.Add(System.IO.Path.Combine(gameRoot, "external_data", "resources"));
			candidates.Add(System.IO.Path.Combine(gameRoot, "external_data", "era_resources"));
			candidates.Add(System.IO.Path.Combine(gameRoot, "resources"));

			// Optional local dev sibling probe (never packaged, strictly runtime read-only)
			try
			{
				string? parent = System.IO.Directory.GetParent(gameRoot)?.FullName;
				if (!string.IsNullOrEmpty(parent))
					candidates.Add(System.IO.Path.Combine(parent, "EraScript", ".external", "[本体]eraOCG2", "resources"));
			}
			catch { }
		}

		// Also probe relative to res:// project root in case GameRoot points to user:// saves
		if (!string.IsNullOrWhiteSpace(resRoot))
		{
			try
			{
				string? resParent = System.IO.Directory.GetParent(resRoot)?.FullName;
				if (!string.IsNullOrEmpty(resParent))
					candidates.Add(System.IO.Path.Combine(resParent, "EraScript", ".external", "[本体]eraOCG2", "resources"));
			}
			catch { }
		}

		for (int i = 0; i < candidates.Count; i++)
		{
			string dir = candidates[i];
			try
			{
				if (!string.IsNullOrEmpty(dir) &&
					System.IO.Directory.Exists(dir) &&
					(System.IO.Directory.Exists(System.IO.Path.Combine(dir, "UFUFU")) ||
					 System.IO.Directory.Exists(System.IO.Path.Combine(dir, "CHARA")) ||
					 System.IO.Directory.Exists(System.IO.Path.Combine(dir, "ROOMS"))))
				{
					return dir;
				}
			}
			catch
			{
			}
		}

		return "";
	}

	private static void IndexExternalEraImages(string folder, string requiredToken, List<string> targetList)
	{
		if (!System.IO.Directory.Exists(folder))
			return;

		try
		{
			var numbered = new List<(int SortKey, string Path)>(128);
			foreach (string file in System.IO.Directory.EnumerateFiles(folder))
			{
				if (!IsSupportedImageExtension(System.IO.Path.GetExtension(file)))
					continue;
				string stem = System.IO.Path.GetFileNameWithoutExtension(file);
				if (!stem.Contains(requiredToken, StringComparison.OrdinalIgnoreCase))
					continue;
				// Prefer base _FACE / _ROOM files over variant suffixes (e.g. _FACE_1) so portraits look clean and uniform
				if (!stem.EndsWith(requiredToken, StringComparison.OrdinalIgnoreCase))
					continue;

				int sortKey = ParseLeadingNumber(stem);
				numbered.Add((sortKey, file));
			}

			numbered.Sort((a, b) =>
			{
				int cmp = a.SortKey.CompareTo(b.SortKey);
				return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
			});

			for (int i = 0; i < numbered.Count; i++)
				targetList.Add(numbered[i].Path);
		}
		catch
		{
		}
	}

	private static int ParseLeadingNumber(string stem)
	{
		int val = 0;
		bool any = false;
		for (int i = 0; i < stem.Length; i++)
		{
			char ch = stem[i];
			if (ch is >= '0' and <= '9')
			{
				any = true;
				val = val * 10 + (ch - '0');
			}
			else
			{
				break;
			}
		}
		return any ? val : int.MaxValue;
	}

	private static bool IsSupportedImageExtension(string ext) =>
		ext.Equals(".webp", StringComparison.OrdinalIgnoreCase) ||
		ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
		ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
		ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);

	private ulong LoadAndRegisterExternalImage(string regKey, string filePath, int maxDim)
	{
		if (string.IsNullOrWhiteSpace(filePath))
			return 0UL;

		try
		{
			if (filePath.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
			{
				if (ResourceLoader.Exists(filePath))
				{
					Texture2D? resTex = ResourceLoader.Load<Texture2D>(filePath);
					if (resTex is not null)
					{
						Vector2 sz = resTex.GetSize();
						float asp = sz.Y > 1f ? (sz.X / sz.Y) : 0.684f;
						bool resAlpha = true;
						try
						{
							using Image? rImg = resTex.GetImage();
							if (rImg is not null && !rImg.IsEmpty())
								resAlpha = DetectBorderTransparency(rImg);
						}
						catch { }
						ulong rId = RegisterTexture(regKey, resTex);
						if (rId != 0UL)
						{
							_textureAspectCache[rId] = asp;
							_textureHasAlphaCache[rId] = resAlpha;
						}
						return rId;
					}
				}
				filePath = ProjectSettings.GlobalizePath(filePath);
			}

			if (!System.IO.File.Exists(filePath))
				return 0UL;
			byte[] bytes = System.IO.File.ReadAllBytes(filePath);
			if (bytes.Length == 0)
				return 0UL;

			using var img = new Image();
			string ext = System.IO.Path.GetExtension(filePath);
			Error err = ext.ToLowerInvariant() switch
			{
				".webp" => img.LoadWebpFromBuffer(bytes),
				".png" => img.LoadPngFromBuffer(bytes),
				".jpg" or ".jpeg" => img.LoadJpgFromBuffer(bytes),
				_ => img.Load(filePath),
			};
			if (err != Error.Ok || img.IsEmpty())
				return 0UL;

			int w = img.GetWidth();
			int h = img.GetHeight();
			float aspect = h > 0 ? w / (float)h : 1f;
			bool hasBorderAlpha = DetectBorderTransparency(img);
			if (maxDim > 0 && (w > maxDim || h > maxDim))
			{
				float scale = maxDim / (float)Math.Max(w, h);
				img.Resize(Math.Max(1, (int)MathF.Round(w * scale)), Math.Max(1, (int)MathF.Round(h * scale)), Image.Interpolation.Lanczos);
			}

			var tex = ImageTexture.CreateFromImage(img);
			if (tex is null)
				return 0UL;
			ulong regId = RegisterTexture(regKey, tex);
			if (regId != 0UL)
			{
				_textureAspectCache[regId] = aspect;
				_textureHasAlphaCache[regId] = hasBorderAlpha;
			}
			return regId;
		}
		catch
		{
			return 0UL;
		}
	}

	/// <summary>
	/// Fast O(1) border alpha probe to distinguish true Galgame transparent cutout standing sprites
	/// from opaque full-scene illustrations (e.g. BYOD eraOCG2 UFUFU scenes with baked backgrounds).
	/// </summary>
	private static bool DetectBorderTransparency(Image img)
	{
		if (img is null || img.IsEmpty() || img.DetectAlpha() == Image.AlphaMode.None)
			return false;

		int w = img.GetWidth();
		int h = img.GetHeight();
		if (w < 4 || h < 4)
			return false;

		int maxX = w - 1;
		int maxY = h - 1;
		ReadOnlySpan<(int X, int Y)> probes =
		[
			(1, 1),
			(maxX - 1, 1),
			(w / 2, 1),
			(1, h / 4),
			(maxX - 1, h / 4),
			(1, h / 2),
			(maxX - 1, h / 2),
			(1, maxY - 1),
			(maxX - 1, maxY - 1),
		];
		int transparentHits = 0;
		for (int i = 0; i < probes.Length; i++)
		{
			if (img.GetPixel(probes[i].X, probes[i].Y).A < 0.85f)
			{
				transparentHits++;
				if (transparentHits >= 2)
					return true;
			}
		}
		return false;
	}

	private void TryRegisterAvatarFile(string key, string? filePath)
	{
		if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(filePath))
			return;
		ulong id = LoadAndRegisterExternalImage($"exp_avatar_{key}", filePath, maxDim: 384);
		if (id != 0UL)
			_avatarTextureIds[key] = id;
	}

	private ulong ResolveAvatarTextureId(string key)
	{
		if (string.IsNullOrEmpty(key))
			return 0UL;
		if (_avatarTextureIds.TryGetValue(key, out ulong id))
			return id;

		// Auto-generate a crisp head-centered circular avatar crop from custom/Mod standing portraits
		// so Top-Left Roster chips, Dialogue Backlog, and Character Dossier never fall back to letters or wrong faces!
		if (_customNpcOutfits.TryGetValue(key, out List<OutfitVariantEntry>? outfits) && outfits.Count > 0)
		{
			ulong cropped = TryBuildHeadCroppedAvatarTexture($"exp_facecrop_{key}", outfits[0].FilePath);
			_avatarTextureIds[key] = cropped;
			return cropped;
		}
		return 0UL;
	}

	private ulong TryBuildHeadCroppedAvatarTexture(string regKey, string filePath)
	{
		if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
			return 0UL;
		try
		{
			byte[] bytes = System.IO.File.ReadAllBytes(filePath);
			if (bytes.Length == 0)
				return 0UL;
			string ext = System.IO.Path.GetExtension(filePath).ToLowerInvariant();
			using var img = new Image();
			Error err = ext switch
			{
				".png" => img.LoadPngFromBuffer(bytes),
				".jpg" or ".jpeg" => img.LoadJpgFromBuffer(bytes),
				".webp" => img.LoadWebpFromBuffer(bytes),
				_ => img.Load(filePath),
			};
			if (err != Error.Ok || img.IsEmpty())
				return 0UL;

			int w = img.GetWidth();
			int h = img.GetHeight();
			if (w < 16 || h < 16)
				return 0UL;

			// Locate opaque silhouette bounds coarsely (stride 8px) so off-center poses & long hair still center on the face
			int minY = h, maxY = 0, minX = w, maxX = 0;
			bool hasAlpha = img.DetectAlpha() != Image.AlphaMode.None;
			if (hasAlpha)
			{
				for (int y = 0; y < h; y += 8)
				{
					for (int x = 0; x < w; x += 8)
					{
						if (img.GetPixel(x, y).A > 0.20f)
						{
							if (x < minX) minX = x;
							if (x > maxX) maxX = x;
							if (y < minY) minY = y;
							if (y > maxY) maxY = y;
						}
					}
				}
			}
			if (minY >= maxY || minX >= maxX)
			{
				minX = 0; maxX = w - 1; minY = 0; maxY = h - 1;
			}

			int opH = Math.Max(16, maxY - minY);
			int opW = Math.Max(16, maxX - minX);

			// Compute horizontal centroid of the top 28% head band for laser-accurate face framing
			int headBandEndY = Math.Min(h - 1, minY + Math.Max(16, (int)(opH * 0.28f)));
			long sumX = 0;
			long count = 0;
			if (hasAlpha)
			{
				for (int y = minY; y <= headBandEndY; y += 6)
				{
					for (int x = minX; x <= maxX; x += 6)
					{
						if (img.GetPixel(x, y).A > 0.25f)
						{
							sumX += x;
							count++;
						}
					}
				}
			}
			int headCx = count > 0 ? (int)(sumX / count) : (minX + maxX) / 2;
			int side = Math.Clamp((int)MathF.Round(MathF.Max(opH * 0.38f, opW * 0.44f)), 64, Math.Min(w, h));
			int cropX = Math.Clamp(headCx - side / 2, 0, Math.Max(0, w - side));
			int cropY = Math.Clamp(minY - (int)(side * 0.04f), 0, Math.Max(0, h - side));

			using Image cropped = img.GetRegion(new Rect2I(cropX, cropY, side, side));
			if (cropped.GetWidth() > 192 || cropped.GetHeight() > 192)
				cropped.Resize(192, 192, Image.Interpolation.Lanczos);

			var tex = ImageTexture.CreateFromImage(cropped);
			if (tex is null)
				return 0UL;
			ulong regId = RegisterTexture(regKey, tex);
			if (regId != 0UL)
			{
				_textureAspectCache[regId] = 1.0f;
				_textureHasAlphaCache[regId] = hasAlpha;
			}
			return regId;
		}
		catch
		{
			return 0UL;
		}
	}

	private ulong ResolveSpeakerAvatarTextureId(string speakerId, string speakerName)
	{
		if (!string.IsNullOrWhiteSpace(speakerId) && _avatarTextureIds.TryGetValue(speakerId, out ulong byId))
			return byId;

		if (string.Equals(speakerId, "player", StringComparison.OrdinalIgnoreCase))
			return _avatarTextureIds.TryGetValue("master", out ulong masterTex) ? masterTex : 0UL;

		ExplorationUiSnapshot? snap = _state.Snapshot;
		TargetNpcSnapshot? matched = null;
		IReadOnlyList<TargetNpcSnapshot>? roster = snap?.AllRosterNpcs ?? snap?.PresentNpcs;
		if (roster is not null)
		{
			if (!string.IsNullOrWhiteSpace(speakerId))
			{
				for (int i = 0; i < roster.Count; i++)
				{
					if (string.Equals(roster[i].Id, speakerId, StringComparison.OrdinalIgnoreCase))
					{
						matched = roster[i];
						break;
					}
				}
			}

			if (matched is null && !string.IsNullOrWhiteSpace(speakerName))
			{
				for (int i = 0; i < roster.Count; i++)
				{
					TargetNpcSnapshot n = roster[i];
					if (speakerName.Contains(n.Name, StringComparison.OrdinalIgnoreCase)
						|| (!string.IsNullOrWhiteSpace(n.ShortName) && speakerName.Contains(n.ShortName, StringComparison.OrdinalIgnoreCase)))
					{
						matched = n;
						break;
					}
				}
			}
		}

		if (matched is not null)
		{
			ulong face = ResolvePortraitTextureId(matched);
			if (face != 0UL)
				return face;
			return ResolveSignatureCardTextureId(matched);
		}

		// Do not assign a random character face portrait to pure location / narrator / system headers
		if (string.IsNullOrWhiteSpace(speakerId) &&
			(string.IsNullOrWhiteSpace(speakerName)
				|| speakerName.Contains(" · ", StringComparison.Ordinal)
				|| speakerName is "旁白" or "系统"))
		{
			return 0UL;
		}

		// Fallback for dynamic Mod / EraScript speakers without an NPC roster entry
		string seedKey = !string.IsNullOrWhiteSpace(speakerId) ? speakerId : speakerName;
		if (!string.IsNullOrWhiteSpace(seedKey) && _externalPortraitFiles.Count > 0)
		{
			string cacheKey = $"face_dyn|{seedKey}";
			if (_npcPortraitCache.TryGetValue(cacheKey, out ulong dynCached))
				return dynCached;
			int slot = ResolveDeterministicPortraitSlot(seedKey);
			string file = _externalPortraitFiles[slot % _externalPortraitFiles.Count];
			ulong texId = LoadAndRegisterExternalImage($"era_dyn_avatar_{slot}", file, maxDim: 256);
			_npcPortraitCache[cacheKey] = texId;
			return texId;
		}

		return 0UL;
	}

	private List<OutfitVariantEntry> GetFilteredOutfitsForNpc(string npcId)
	{
		List<OutfitVariantEntry>? source = null;
		if (_customNpcOutfits.TryGetValue(npcId, out List<OutfitVariantEntry>? custom) && custom.Count > 0)
		{
			source = custom;
		}
		else if (_externalStandingFolders.Count > 0)
		{
			int slot = ResolveDeterministicPortraitSlot(npcId);
			source = _externalStandingFolders[slot % _externalStandingFolders.Count].Variants;
		}

		if (source is null || source.Count == 0)
			return [];

		if (!_state.SafeStreamMode)
			return source;

		var safeList = new List<OutfitVariantEntry>(source.Count);
		for (int i = 0; i < source.Count; i++)
		{
			if (source[i].IsSafeEveryday)
				safeList.Add(source[i]);
		}
		return safeList.Count > 0 ? safeList : [source[0]];
	}

	private ExplorationEgoUiViews.PortraitVisualInfo ResolvePortraitInfo(TargetNpcSnapshot npc)
	{
		if (npc is null)
			return default;

		// Tier 0 & Tier 1: Multi-outfit standing portraits (custom <GameRoot>/portraits/<id>/* or BYOD UFUFU/<NO>/<NO>_<OUTFIT>.*)
		List<OutfitVariantEntry> outfits = GetFilteredOutfitsForNpc(npc.Id);
		if (outfits.Count > 0)
		{
			string desiredTag = _state.SelectedNpcOutfitTags.TryGetValue(npc.Id, out string? pickedTag)
				? pickedTag
				: outfits[0].Tag;
			OutfitVariantEntry chosen = outfits.FirstOrDefault(v => string.Equals(v.Tag, desiredTag, StringComparison.OrdinalIgnoreCase))
				?? outfits[0];

			string cacheKey = $"standing|{npc.Id}|{chosen.Tag}";
			if (!_npcPortraitCache.TryGetValue(cacheKey, out ulong texId))
			{
				texId = LoadAndRegisterExternalImage($"era_stand_{npc.Id}_{chosen.Tag}", chosen.FilePath, maxDim: 1024);
				_npcPortraitCache[cacheKey] = texId;
			}
			if (texId != 0UL)
			{
				float aspect = _textureAspectCache.TryGetValue(texId, out float a) ? a : 0.684f;
				bool hasAlpha = _textureHasAlphaCache.TryGetValue(texId, out bool ha) && ha;
				return new ExplorationEgoUiViews.PortraitVisualInfo(
					TextureId: texId,
					Aspect: aspect,
					OutfitTag: chosen.Tag,
					OutfitLabel: chosen.DisplayLabel,
					AvailableOutfitCount: outfits.Count,
					IsTallStanding: aspect < 0.85f,
					HasTransparency: hasAlpha);
			}
		}

		// Tier 2: Explicit avatars/ or CHARA/*_FACE (1:1 square)
		ulong faceTex = ResolvePortraitTextureId(npc);
		if (faceTex != 0UL)
		{
			float aspect = _textureAspectCache.TryGetValue(faceTex, out float a) ? a : 1.0f;
			bool hasAlpha = _textureHasAlphaCache.TryGetValue(faceTex, out bool ha) && ha;
			return new ExplorationEgoUiViews.PortraitVisualInfo(
				TextureId: faceTex,
				Aspect: aspect,
				OutfitTag: "FACE",
				OutfitLabel: "头像",
				AvailableOutfitCount: 0,
				IsTallStanding: aspect < 0.85f,
				HasTransparency: hasAlpha);
		}

		// Tier 3: Signature original ace card fallback
		ulong sigTex = ResolveSignatureCardTextureId(npc);
		return new ExplorationEgoUiViews.PortraitVisualInfo(
			TextureId: sigTex,
			Aspect: 1.0f,
			OutfitTag: "CARD",
			OutfitLabel: "卡面",
			AvailableOutfitCount: 0,
			IsTallStanding: false);
	}

	private ulong ResolvePortraitTextureId(TargetNpcSnapshot npc)
	{
		if (npc is null)
			return 0UL;

		if (!string.IsNullOrEmpty(npc.AvatarKey))
		{
			ulong explicitId = ResolveAvatarTextureId(npc.AvatarKey);
			if (explicitId != 0UL)
				return explicitId;
		}
		if (!string.IsNullOrEmpty(npc.Id))
		{
			ulong byId = ResolveAvatarTextureId(npc.Id);
			if (byId != 0UL)
				return byId;
		}

		string faceKey = $"face|{npc.Id}";
		if (_npcPortraitCache.TryGetValue(faceKey, out ulong cached))
			return cached;

		if (_externalPortraitFiles.Count == 0)
			return 0UL;

		int slot = ResolveDeterministicPortraitSlot(npc.Id);
		string file = _externalPortraitFiles[slot % _externalPortraitFiles.Count];
		ulong texId = LoadAndRegisterExternalImage($"era_portrait_{npc.Id}", file, maxDim: 384);
		_npcPortraitCache[faceKey] = texId;
		return texId;
	}

	private ulong ResolveRoomBannerTextureId(string roomId)
	{
		if (string.IsNullOrEmpty(roomId) || _externalRoomBannerFiles.Count == 0)
			return 0UL;

		if (_roomBannerCache.TryGetValue(roomId, out ulong cached))
			return cached;

		int hash = ComputeStableHash(roomId);
		string file = _externalRoomBannerFiles[hash % _externalRoomBannerFiles.Count];
		ulong texId = LoadAndRegisterExternalImage($"era_room_{roomId}", file, maxDim: 512);
		_roomBannerCache[roomId] = texId;
		return texId;
	}

	private (ulong TextureId, float Aspect) ResolveSceneBackgroundTextureId(string districtId, string roomId)
	{
		string key = $"{districtId}|{roomId}";
		if (_sceneBackgroundCache.TryGetValue(key, out ulong cached))
		{
			float asp = _textureAspectCache.TryGetValue(cached, out float a) ? a : (16f / 9f);
			return (cached, asp);
		}

		// Tier 1: Optional BYOD user override in <GameRoot>/backgrounds/<roomId>.* or <districtId>.*
		string? gameRoot = _bridge?.Workspace?.GameRoot;
		if (!string.IsNullOrWhiteSpace(gameRoot))
		{
			string bgDir = System.IO.Path.Combine(gameRoot, "backgrounds");
			if (System.IO.Directory.Exists(bgDir))
			{
				string[] stems = [roomId, districtId];
				string[] exts = [".png", ".jpg", ".jpeg", ".webp"];
				foreach (string st in stems)
				{
					if (string.IsNullOrWhiteSpace(st)) continue;
					foreach (string ext in exts)
					{
						string cand = System.IO.Path.Combine(bgDir, st + ext);
						if (System.IO.File.Exists(cand))
						{
							ulong extTex = LoadAndRegisterExternalImage($"bg_byod_{st}", cand, maxDim: 1600);
							if (extTex != 0UL)
							{
								_sceneBackgroundCache[key] = extTex;
								return (extTex, _textureAspectCache.TryGetValue(extTex, out float a1) ? a1 : (16f / 9f));
							}
						}
					}
				}
			}
		}

		// Tier 2: Built-in 100% original Starlight City 16:9 anime scenery (supports BackgroundKey mapping for multi-city districts!)
		string safeDist = string.IsNullOrWhiteSpace(districtId) ? "dist_starlight_city" : districtId;
		string mappedBg = _bridge?.Service?.RpgWorld.OpenWorld.FindDistrict(safeDist)?.BackgroundKey ?? safeDist;
		string[] resCandidates =
		[
			$"res://assets/backgrounds/{safeDist}.jpg",
			$"res://assets/backgrounds/{mappedBg}.jpg",
			$"res://assets/backgrounds/{safeDist}.png",
			$"res://assets/backgrounds/{mappedBg}.png",
			"res://assets/backgrounds/dist_starlight_city.jpg",
		];

		foreach (string resPath in resCandidates)
		{
			// Try fast direct file load first (works even before Godot finishes re-importing brand-new .jpg files!)
			try
			{
				string absPath = ProjectSettings.GlobalizePath(resPath);
				if (System.IO.File.Exists(absPath))
				{
					ulong loaded = LoadAndRegisterExternalImage($"bg_orig_{safeDist}", absPath, maxDim: 1600);
					if (loaded != 0UL)
					{
						_sceneBackgroundCache[key] = loaded;
						return (loaded, _textureAspectCache.TryGetValue(loaded, out float a2) ? a2 : (16f / 9f));
					}
				}
			}
			catch
			{
			}

			// Packaged .pck fallback via Godot ResourceLoader
			if (ResourceLoader.Exists(resPath))
			{
				Texture2D? tex = ResourceLoader.Load<Texture2D>(resPath);
				if (tex is not null)
				{
					ulong reg = RegisterTexture($"bg_res_{safeDist}", tex);
					if (reg != 0UL)
					{
						Vector2 sz = tex.GetSize();
						float asp = sz.Y > 1f ? (sz.X / sz.Y) : (16f / 9f);
						_textureAspectCache[reg] = asp;
						_sceneBackgroundCache[key] = reg;
						return (reg, asp);
					}
				}
			}
		}

		_sceneBackgroundCache[key] = 0UL;
		return (0UL, 16f / 9f);
	}

	private static int ResolveDeterministicPortraitSlot(string npcId) => npcId switch
	{
		"aria" => 0,
		"craft_ren" => 4,
		"challenger_leo" => 8,
		"architect_milo" => 12,
		"shion" => 2,
		"poet_lin" => 6,
		"scout_kairo" => 10,
		_ => ComputeStableHash(npcId),
	};

	private static int ComputeStableHash(string s)
	{
		unchecked
		{
			uint h = 2166136261u;
			for (int i = 0; i < s.Length; i++)
			{
				h ^= s[i];
				h *= 16777619u;
			}
			return (int)(h & 0x7FFFFFFFu);
		}
	}

	private ulong ResolveSignatureCardTextureId(TargetNpcSnapshot npc)
	{
		if (Engine.IsEditorHint() || _cardArtLoader is null)
			return 0UL;

		// Map each NPC to an original EgoPro signature ace card (90000101+ / 90000201+, zero copyrighted assets)
		int code = npc.Id switch
		{
			"aria" => OriginalStarlightPack.AriaAceCode,
			"challenger_leo" => 90000102,
			"craft_ren" => OriginalEgoArchetypePack.EgoAceDragonCode,
			"architect_milo" => 90000103,
			"shion" => 90000202,
			"poet_lin" => 90000104,
			"scout_kairo" => 90000203,
			_ => npc.PreferredDeckId switch
			{
				"builtin:vanguard_leon" => 90000102,
				"builtin:starlight_aria" => OriginalStarlightPack.AriaAceCode,
				_ => OriginalEgoArchetypePack.EgoAceDragonCode,
			},
		};

		int alias = 0;
		int ctype = 0x21;
		int attr = 0x10;
		if (_bridge?.Service?.NamedCards is { } repo && repo.TryGetCard(code, out YGOProSharp.Core.Cards.NamedCard? card) && card is not null)
		{
			alias = card.Alias;
			ctype = card.Type;
			attr = card.Attribute;
		}

		return _cardArtLoader.RequestOrGetTextureId(this, code, alias, ctype, attr, highRes: false);
	}

	// =========================================================================
	// Editor WYSIWYG Preview Snapshot (100% Original Placeholder Data)
	// =========================================================================

	private static ExplorationUiSnapshot BuildEditorPreviewSnapshot()
	{
		var npcs = new TargetNpcSnapshot[]
		{
			new(
				Id: "aria", Name: "星辉导师 · 艾莉亚", ShortName: "艾莉亚", Monogram: "艾",
				Title: "星辉城首席决斗导师", GenderLabel: "女性", AvatarKey: "aria", AccentHex: "#38BDF8",
				PreferredDeckId: "builtin:starlight_aria", PreferredDeckName: "星光魔导均衡",
				RoomId: "city_hall", RoomName: "星辉决斗大厅",
				Favorability: 85, FavorabilityRatio: 0.85f, FavorabilityPercent: 85, FavorRank: "星辰挚友",
				Mood: 88, MoodIconKey: "sparkles", StatusText: "在决斗台旁整理构筑笔记",
				DuelsFought: 4, IsSelected: true, IsFollowing: true, CompanionOrder: 0, IsLeadPartner: true),
			new(
				Id: "craft_ren", Name: "炼卡工匠 · 莲", ShortName: "莲", Monogram: "莲",
				Title: "定制箔膜与卡垫匠人", GenderLabel: "女性", AvatarKey: "craft_ren", AccentHex: "#F59E0B",
				PreferredDeckId: "builtin:ego_resonance", PreferredDeckName: "自我共鸣原典",
				RoomId: "city_hall", RoomName: "星辉决斗大厅",
				Favorability: 52, FavorabilityRatio: 0.52f, FavorabilityPercent: 52, FavorRank: "熟悉伙伴",
				Mood: 76, MoodIconKey: "sun", StatusText: "调校星轨箔膜样品",
				DuelsFought: 2, IsSelected: false, IsFollowing: false, CompanionOrder: -1, IsLeadPartner: false),
			new(
				Id: "challenger_leo", Name: "见习决斗者 · 雷欧", ShortName: "雷欧", Monogram: "雷",
				Title: "星辉城热血见习生", GenderLabel: "男性", AvatarKey: "challenger_leo", AccentHex: "#F97316",
				PreferredDeckId: "builtin:vanguard_leon", PreferredDeckName: "星辉先锋快攻",
				RoomId: "city_hall", RoomName: "星辉决斗大厅",
				Favorability: 38, FavorabilityRatio: 0.38f, FavorabilityPercent: 38, FavorRank: "友好同伴",
				Mood: 82, MoodIconKey: "flame", StatusText: "等待下一场决斗切磋",
				DuelsFought: 1, IsSelected: false, IsFollowing: false, CompanionOrder: -1, IsLeadPartner: false),
		};

		var commands = new CommandButtonSnapshot[]
		{
			new(100, "100", "talk", "日常对话", "与艾莉亚交流", "message", true, false, "#38BDF8", true),
			new(101, "101", "duel_1v1", "1v1 决斗", "单挑星光魔导", "swords", true, true, "#E8C57B", true),
			new(102, "102", "duel_2v2", "2v2 双打", "携艾莉亚联手", "shield", true, true, "#E8C57B", true),
			new(103, "103", "companion", "暂别同行", "管理同行队伍", "user", true, false, "#34D399", true),
			new(104, "104", "gift", "赠送卡包", "60 DP · 提升好感", "gift", true, false, "#F472B6", true),
			new(200, "200", "transit", "区域移动", "切换星辉城片区", "compass", true, false, "#818CF8", true),
			new(300, "300", "deck_editor", "卡组构筑", "编辑参战卡组", "layers", true, false, "#38BDF8", true),
			new(400, "400", "char_info", "角色情报", "同室与同行档案", "book", true, false, "#A78BFA", true),
		};

		var cells = new MinimapCellSnapshot[]
		{
			new(0, 0, true, "city_alley", "星辉后巷", "?", true, true, false, false, 0, false, false, "", "#A78BFA"),
			new(1, 0, true, "city_academy", "星辉研习室", "D", true, true, false, true, 1, false, false, "", "#38BDF8"),
			new(2, 0, true, "city_shop", "星辉卡店", "$", true, true, false, false, 1, false, false, "", "#E8C57B"),
			new(0, 1, true, "city_cafe", "星轨咖啡厅", "?", true, true, false, true, 1, false, false, "", "#34D399"),
			new(1, 1, true, "city_hall", "星辉决斗大厅", "@", true, true, true, false, 3, true, true, "邀战", "#38BDF8"),
			new(2, 1, true, "city_plaza", "星辉中庭", "D", true, true, false, true, 1, false, false, "", "#F97316"),
			new(0, 2, false, "", "", "", false, false, false, false, 0, false, false, "", "#334155"),
			new(1, 2, true, "city_arena_gate", "星辉角斗场", "B", false, true, false, true, 1, false, false, "", "#F43F5E"),
			new(2, 2, false, "", "", "", false, false, false, false, 0, false, false, "", "#334155"),
		};

		var logs = new ExplorationLogEntrySnapshot[]
		{
			new(1, "narration", "08:30", "", "星辉城晨报", "#94A3B8", 0,
				"清晨的星轨光柱点亮了穹顶。同室的艾莉亚、莲与雷欧正围绕决斗台交流卡组构筑。", "", "日常"),
			new(2, "npc", "08:32", "aria", "星辉导师 · 艾莉亚", "#38BDF8", 85,
				"早安，搭档。今天无论选 1v1 切磋还是 2v2 双打，我都随时待命。", "星轨同步完成", "对话"),
		};

		return new ExplorationUiSnapshot(
			Revision: 1,
			Day: 1,
			Weekday: "周一",
			ClockText: "08:30",
			TimeSlotLabel: "清晨",
			DayCycleRatio: (8f * 60f + 30f) / 1440f,
			WeatherLabel: "晴朗",
			WeatherIconKey: "sun",
			IsNight: false,
			PlayerName: EraGenderRules.DefaultPlayerName,
			PlayerGenderLabel: "男性",
			Stamina: 82,
			MaxStamina: 100,
			Spirit: 90,
			MaxSpirit: 100,
			Mood: 85,
			DpCoins: 420,
			Reputation: 14,
			ShopIsOpen: true,
			ShopCustomerCount: 2,
			DuelsWon: 3,
			DuelsPlayed: 4,
			DistrictId: "zone_starlight_city",
			DistrictName: "星辉城区",
			DistrictSubtitle: "星辉城核心决斗商圈",
			DistrictAccentHex: "#38BDF8",
			RoomId: "city_hall",
			RoomName: "星辉决斗大厅",
			RoomDescription: "星辉城最热闹的中心决斗大厅，高悬的星环屏幕滚动播放着本日赛程与街区通告。",
			GridX: 1,
			GridY: 1,
			CanSleepHere: false,
			HasShopHere: false,
			IsGroupInteractionMode: false,
			SelectedTargetId: "aria",
			PartyCount: 1,
			MaxPartySize: 0,
			StorytellerId: "order_cass",
			StorytellerName: "星轨司书 · 维拉",
			StorytellerShortLabel: "维拉",
			ResonanceBuffSeconds: 0,
			FocusedTarget: npcs[0],
			LeadCompanion: npcs[0],
			PresentNpcs: npcs,
			PartyCompanions: new[] { npcs[0] },
			Commands: commands,
			RadialCommands: commands,
			MinimapCells: cells,
			TransitDistricts: new[]
			{
				new TransitDistrictSnapshot("zone_starlight_city", "星辉城区", "核心商圈与卡店", "#38BDF8", 0.30f, 0.50f, "city_hall", true, true, 5, 1, new[] { "zone_starlight_harbor", "zone_crystal_observatory" }),
				new TransitDistrictSnapshot("zone_starlight_harbor", "星港码头", "海风卡市与擂台", "#22D3EE", 0.72f, 0.36f, "harbor_pier", false, true, 2, 0, new[] { "zone_starlight_city" }),
				new TransitDistrictSnapshot("zone_crystal_observatory", "晶塔观测台", "高阶研习与星象殿", "#A78BFA", 0.70f, 0.72f, "obs_hall", false, true, 2, 0, new[] { "zone_starlight_city" }),
			},
			NarrativeLogs: logs,
			Incidents: new[]
			{
				new ExplorationIncidentSnapshot(
					IncidentId: "preview_inc_1",
					Title: "星辉邀战函",
					ShortLabel: "星辉邀战",
					Body: "一名巡游决斗者在星辉决斗大厅发出了公开挑战。",
					Urgency: "challenge",
					AccentHex: "#E8C57B",
					RoomId: "city_hall",
					RoomName: "星辉决斗大厅",
					DistrictId: "zone_starlight_city",
					DistrictName: "星辉城区",
					IsInCurrentRoom: true,
					RequiresDuel: true,
					OpponentName: "巡游决斗者",
					BotDeckId: "builtin:vanguard_leon",
					RewardDp: 120,
					RewardReputation: 4,
					RewardCardName: "星轨龙骑",
					RewardCardRarity: "SR",
					ActionLabel: "发起迎战"),
			},
			LastStatusMessage: "欢迎来到星辉城。");
	}
}
