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
	[Signal] public delegate void OpenCircuitRequestedEventHandler();
	[Signal] public delegate void OpenStoryMissionsRequestedEventHandler();
	[Signal] public delegate void OpenStorySoloRequestedEventHandler();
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
			_host._state.LargeText = _host.UiFontScale > 1.45f;
			ExplorationEgoUiViews.RenderAll(_host.Ui, _host._state, in _host._callbacks);
		}
	}

	internal sealed record OutfitVariantEntry(string Tag, string DisplayLabel, string FilePath, bool IsSafeEveryday);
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
	protected override bool SuppressToasts => _state.VnDialogue.CurrentLine is { Responses.Count: > 0 } && _state.VnTheaterActive;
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

				RestoreDialogueOrOpening();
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
			_vnEngine.Stop(keepCheckpoint: true);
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

	public override void _Input(InputEvent @event)
	{
		// 打开地图后由 GDScript 的原生 Control 处理触摸、焦点和手柄。
		if (!_state.TransitOverlayOpen && !_state.ActionDockExpanded && _state.PendingWagerLaunch is null)
			base._Input(@event);
	}

	public override void _Process(double delta)
	{
		DrainVnMainThreadQueue();
		float dt = (float)Math.Clamp(delta, 0.0001, 0.05);
		_state.SuppressChoiceInput = false;
		_state.Tick(dt, ReducedMotion);
		bool ctrlHeld = !Engine.IsEditorHint() && Input.IsKeyPressed(Key.Ctrl);
		if (!_state.OverlayStack.HasAnyOpen && !_state.ExternalOverlayActive && !_state.VnDialogue.BacklogOpen)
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
					_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.process"), 2.4f);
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
		if (!Engine.IsEditorHint())
		{
			SyncTransitView();
			SyncActionView();
			SyncDuelInvitation();
		}

		if (!Engine.IsEditorHint() && IsVisibleInTree() && !_state.ExternalOverlayActive)
		{
			if (!_state.HasModalOpen && !_state.SystemMenuOpen && FocusNavigator.FocusedId.IsValid)
				_state.LastBaseFocusId = FocusNavigator.FocusedId;
			SyncDossierSearchLineEdit();
			if (_state.TransitOverlayOpen || _state.ActionDockExpanded || _state.PendingWagerLaunch is not null) return;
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
				ViewText.Get("ui.hosts.exploration_ego_ui.sync_dossier_search_line_edit.dossier_roster_search"),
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
		int vnPreviewMode = 0)
	{
		if (!string.IsNullOrWhiteSpace(travelDistrictId) && _bridge is not null)
			_bridge.ExplorationTravelToDistrict(travelDistrictId);

		_state.CloseAllOverlays();
		_state.VnDialogue.UiHidden = false;
		if (vnPreviewMode == 0 && _state.VnTheaterActive)
			StopVnTheater();
		_state.ActiveCommandCategoryIdx = Math.Clamp(actionTabIdx, 0, ExplorationEgoUiState.MaxCommandCategories - 1);
		if (vnPreviewMode == 1)
		{

			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterToChoicesForPreview();
		}
		else if (vnPreviewMode == 2)
		{

			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterToChoicesForPreview();
			_state.VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.NvlFullscreen;
		}
		else if (vnPreviewMode == 3)
		{

			StartVnTheater("vn_theater", instantFirstLine: true, waitSynchronously: true);
			AdvanceVnTheaterOnceForPreview();
			_state.VnDialogue.BacklogOpen = true;
		}
		else if (vnPreviewMode == 4 || vnPreviewMode == 5)
		{

			StartOpening(preview: true);
			if (vnPreviewMode == 5)
			{
				// Advance past the First-Encounter CG to Tushan trio standing stage + fire a toast to verify zero face overlap!
				for (int step = 0; step < 5; step++)
					AdvanceVnTheaterOnceForPreview();
				_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.set_preview_overlay_for_test"), 4.0f);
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
			string extraName = isExtra ? ViewText.Format("ui.hosts.exploration_ego_ui.set_crowd_preview_for_test.extra_name", ("short_name", src.ShortName), ("value", idx - basePool.Count + 1)) : src.ShortName;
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
					cur = _bridge.DungeonStartRun(MainLobbyViews.PlayerDeck).Snapshot;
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
				TagLabel: ViewText.Get("ui.hosts.exploration_ego_ui.set_cast_preview_for_test")));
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
			["portrait_menu"] = _state.PortraitActionMenuNpcId,
			["solo"] = _state.SoloPortrait,
			["cast"] = _state.VisibleCast,
			["drag_cards"] = _state.DragCards,
			["dragging"] = _state.CastDragging,
			["stage_center"] = _state.SwipeBounds.Center.X,
			["focus_id"] = _state.Snapshot?.FocusedTarget?.Id ?? "",
			["action_dock"] = _state.ActionDockExpanded,
			["group"] = _state.Snapshot?.IsGroupInteractionMode == true,
			["members"] = _state.Snapshot?.InteractionMemberIds?.ToArray() ?? [],
			["speaker"] = _state.VnDialogue.CurrentLine?.SpeakerKey ?? "",
			["roster"] = _state.RoomRosterDrawerOpen,
			["dialogue"] = _state.DialogueActive,
			["vn"] = _state.VnTheaterActive,
			["vn_choices"] = _state.VnDialogue.CurrentLine?.Responses?.Count ?? 0,
			["vn_saved"] = _vnEngine?.SavedCheckpoint is not null,
			["vn_error"] = _vnEngine?.LastError ?? "",
			["vn_script"] = _bridge?.Service?.ResolveDialogueScene("vn_theater").Script ?? "",
			["ui_hidden"] = _state.VnDialogue.UiHidden,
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

		if (_state.DialogueActive || _state.VnDialogue.BacklogOpen)
		{
			handle_back_action();
			return;
		}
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
		if (_state.VnTheaterActive && !_state.SaveLoadOverlayOpen)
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
		if (_state.GalDialogueVisible)
		{
			_state.ClearPendingGalKojoBeats();
			_state.GalDialogueVisible = false;
			MarkDirty();
			return true;
		}
		if (!string.IsNullOrEmpty(_state.Snapshot?.ActiveCgId))
		{
			_bridge?.HideEventCg();
			EmitSfx("cancel");
			QueueRedraw();
			return true;
		}

		_bridge?.AutoSaveWorld(ViewText.Get("ui.hosts.exploration_ego_ui.handle_back_action"));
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

		if (HasAnyNativeLineEditFocus() || _state.ExternalOverlayActive) return;
		if (_state.DialogueActive && !_state.OverlayStack.HasAnyOpen)
		{
			if (_state.VnDialogue.BacklogOpen) return;
			if (_state.VnTheaterActive && ConsumeShortcut(Key.F5)) OnQuickAutoSaveWorld();
			else if (_state.VnTheaterActive && ConsumeShortcut(Key.F9)) OnSaveProgress();
			else if (ConsumeShortcut(Key.L)) _state.VnDialogue.BacklogOpen = true;
			else if (ConsumeShortcut(Key.H)) _state.VnDialogue.UiHidden = !_state.VnDialogue.UiHidden;
			else if (NavAcceptThisFrame || ConsumeShortcut(Key.Space) || ConsumeShortcut(Key.Enter))
			{
				_state.SuppressChoiceInput = _state.VnDialogue.UiHidden || _state.VnDialogue.IsTyping;
				if (_state.VnDialogue.UiHidden) _state.VnDialogue.UiHidden = false;
				else if (_state.VnDialogue.IsTyping || _state.VnDialogue.CurrentLine is not { Responses.Count: > 0 })
					_state.VnDialogue.HandlePrimaryAdvance();
			}
			MarkDirty();
			return;
		}
		if (NavMenuThisFrame)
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

		if (!_state.OverlayStack.HasAnyOpen && !_state.SystemMenuOpen && !_state.VnDialogue.BacklogOpen)
		{
			if (ConsumeShortcut(Key.Y)) { OpenStoryPanel(SignalName.OpenCircuitRequested); return; }
			if (ConsumeShortcut(Key.J)) { OpenStoryPanel(SignalName.OpenStoryMissionsRequested); return; }
			if (ConsumeShortcut(Key.U)) { OpenStoryPanel(SignalName.OpenStorySoloRequested); return; }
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

		if (ConsumeShortcut(Key.P))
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

		if (ConsumeShortcut(Key.H))
		{
			_state.CloseAllOverlays();
			_state.VnDialogue.UiHidden = true;
			MarkDirty();
			return;
		}
		if (ConsumeShortcut(Key.G))
		{
			OnToggleGroupMode();
			return;
		}
		if (ConsumeShortcut(Key.A))
		{
			_state.CloseAllOverlays();
			_state.ActionDockExpanded = true;
			MarkDirty();
		}
	}

	// =========================================================================
	// Action Forwarding Callbacks (Thin Bridge, Zero Business Logic)
	// =========================================================================

	private ExplorationEgoUiViews.Callbacks BuildCallbacks() => new()
	{
		SelectTarget = OnSelectTarget,
		BrowseCast = BrowseCast,
		ChatWithCast = ChatWithCast,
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
		ToggleVnTheater = OnToggleVnTheater,
		ToggleSafeStreamMode = OnToggleSafeStreamMode,
		CycleNpcOutfit = OnCycleNpcOutfit,
		OpenDungeonTower = OnOpenDungeonTower,
		OpenSpiritChamber = OnOpenSpiritChamber,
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
		OpenCircuit = () => OpenStoryPanel(SignalName.OpenCircuitRequested),
		OpenStoryMissions = () => OpenStoryPanel(SignalName.OpenStoryMissionsRequested),
		OpenStorySolo = () => OpenStoryPanel(SignalName.OpenStorySoloRequested),
		OpenAlterSphereGrid = OnOpenAlterSphereGrid,
		GetAlterSphereCallbacks = BuildAlterSphereCallbacks,
		DismissActiveEventCg = OnDismissActiveEventCg,
		ShowEventCgOnStage = OnShowEventCgOnStage,
		ToggleCgFavorite = OnToggleCgFavorite,
		UnlockAllCgs = OnUnlockAllCgs,
		ResolveCgTexture = (path, fullRes) => CgImageTextureLoader.ResolveForHost(this, path, fullRes),
		PlaySfx = EmitSfx,
	};

	private void OpenStoryPanel(StringName signal)
	{
		if (_state.DialogueActive || _state.ExternalOverlayActive) return;
		_state.CloseAllOverlays();
		ClearPendingPointerInput();
		EmitSfx("button");
		EmitSignal(signal);
		MarkDirty();
	}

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
		_state.TransitOverlayOpen = true;
		EmitSfx("button");
		MarkDirty();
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
				: new AlterSphereHoverPreview(false, "", ViewText.Get("ui.hosts.exploration_ego_ui.alter_sphere_callbacks"), tx, ty, false, false, false, false, AlterSphereResonanceTier.None, [], [], [], 0, 0, 0, []),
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
				ApplyAlterSphereOutcomeUi(_bridge.AlterSphereSetTileLock(x, y, locked, locked ? ViewText.Get("ui.hosts.exploration_ego_ui.alter_sphere_callbacks.2") : ""));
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

			StartVnTheater(_bridge?.Service?.RpgWorld.GetMonthlySceneKey() ?? "");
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
			string oppName = opp is not null ? $"{opp.DisplayName}（{bundle.TileName}）" : ViewText.Format("ui.hosts.exploration_ego_ui.alter_sphere_callbacks.opp_name", ("tile_name", bundle.TileName));
			string botDeckId = !string.IsNullOrWhiteSpace(opp?.PreferredDeckId) ? opp.PreferredDeckId : MainLobbyViews.BotDeck;
			_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.alter_sphere_callbacks.3", ("build_compact_summary", bundle.BuildCompactSummary())), 3.0f);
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
			_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.show_event_cg_on_stage", ("title", entry.Title)), 2.4f);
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
			_state.ShowToast(isFav ? ViewText.Get("ui.hosts.exploration_ego_ui.toggle_cg_favorite") : ViewText.Get("ui.hosts.exploration_ego_ui.toggle_cg_favorite.2"), 1.8f);
		}
		QueueRedraw();
	}

	private void OnUnlockAllCgs()
	{
		if (_bridge is null)
			return;
		int count = _bridge.UnlockAllCgs();
		_state.CgGallerySnapshot = _bridge.GetCgGallerySnapshot();
		_state.ShowToast(count > 0 ? ViewText.Format("ui.hosts.exploration_ego_ui.unlock_all_cgs", ("count", count)) : ViewText.Get("ui.hosts.exploration_ego_ui.unlock_all_cgs.2"), 2.6f);
		QueueRedraw();
	}

	private void OnOpenGameSettings()
	{
		_state.CloseAllOverlays();
		EmitSfx("button");
		EmitSignal(SignalName.OpenSettingsRequested);
	}

	private bool CanBrowseCast() =>
		IsVisibleInTree() && !_state.HasModalOpen && !_state.DialogueActive && !_state.ActionDockExpanded &&
		!_state.ShowBacklogHistory && !_state.RoomRosterDrawerOpen && !_state.VnDialogue.UiHidden &&
		_state.PortraitActionMenuNpcId.Length == 0 && _state.Snapshot is { PresentNpcs.Count: > 1, ActiveCgId.Length: 0 };

	public float cast_stride_at(Vector2 point) =>
		CanBrowseCast() && _state.SwipeBounds.Contains(new EgoVec2(point.X, point.Y)) ? _state.SwipeStride : 0f;

	// GDScript 处理手势与缓动。滑动只改变浏览位置，松手前不提交单人焦点。
	public bool drag_portraits(float cards, bool finish)
	{
		bool valid = CanBrowseCast();
		ClearPendingPointerInput();
		_state.CastDragging = valid && !finish;
		_state.DragCards = _state.CastDragging ? cards : 0;
		if (finish && valid && MathF.Abs(cards) >= 0.5f)
			BrowseCast((int)MathF.Round(cards));
		MarkDirty();
		return valid;
	}

	public bool browse_portraits(int step)
	{
		if (!CanBrowseCast() || _state.CastDragging) return false;
		ClearPendingPointerInput();
		BrowseCast(Math.Sign(step));
		return true;
	}

	private void BrowseCast(int step)
	{
		if (_state.Snapshot is not { } snap) return;
		IReadOnlyList<string> ids = snap.PresentNpcs.Select(n => n.Id).ToArray();
		if (ids is not { Count: > 1 }) return;
		if (_state.SoloPortrait && !snap.IsGroupInteractionMode)
		{
			int idx = snap.PresentNpcs.ToList().FindIndex(n => n.Id == snap.SelectedTargetId);
			OnSelectTarget(ids[(idx + step % ids.Count + ids.Count) % ids.Count]);
		}
		else
			_state.CastOffset = (_state.CastOffset + step % ids.Count + ids.Count) % ids.Count;
		MarkDirty();
	}

	private void ChatWithCast()
	{
		if (_bridge is null || _state.Snapshot is not { } snap) return;
		if (!snap.IsGroupInteractionMode)
		{
			var result = _bridge.ExplorationSetGroup(_state.VisibleCast);
			if (!result.Success) { _state.ShowToast(result.Message); return; }
			_state.CastOffset = 0;
			_state.ApplySnapshot(result.Snapshot);
		}
		OnExecuteCommand(100);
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
		if (_state.Snapshot is not { } snap) return;
		if (snap.PresentNpcs.Count < 2 && !snap.IsGroupInteractionMode)
		{
			_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.toggle_group_mode"), 2f);
			return;
		}
		_state.CloseAllOverlays();
		_state.PickingParticipants = true;
		_state.ActionDockExpanded = true;
		EmitSfx("button");
		MarkDirty();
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
		_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.change_player_gender", ("to_display_name", gender.ToDisplayName())), 2.4f);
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
		if (code == 112 && _state.Snapshot?.IsGroupInteractionMode != true)
		{
			OnToggleGroupMode();
			return;
		}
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
		if (code == 500)
		{
			OnOpenDungeonTower();
			return;
		}

		if (_bridge is null)
			return;

		ExplorationActionOutcome outcome = _bridge.ExplorationExecuteCommand(code);
		if (outcome.Success && outcome.OpenPanelKey is "commissions" or "partner_activity")
		{
			_state.CloseAllOverlays();
			SyncActionView();
			EmitSfx("button");
			EmitSignal(SignalName.ActivityPanelRequested, outcome.OpenPanelKey, code);
			return;
		}
		if (string.Equals(outcome.OpenPanelKey, "vn_theater", StringComparison.Ordinal))
		{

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
			// 有风险的快捷指令也应先展示代价，玩家确认后才开启对局。
			if ((!directLaunch || code is 121 or 122 or 123) && string.IsNullOrEmpty(duel.IncidentId) && string.IsNullOrEmpty(duel.DungeonNodeId))
			{
				_state.PendingWagerLaunch = duel;
				EmitSfx("button");
				MarkDirty();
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

		if (outcome.Success && code == 100)
			_state.GalDialogueVisible = true;
		else if (!string.IsNullOrWhiteSpace(outcome.Message))
			_state.ShowToast(outcome.Message, 2.8f);
		EmitSfx(outcome.Success ? "button" : "cancel");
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
		_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.dismiss_all_companions"), 2.2f);
		EmitSfx("cancel");
	}

	private void OnCycleStoryteller()
	{
		if (_bridge is null)
			return;
		_bridge.ExplorationCycleStoryteller();
		string name = _state.Snapshot?.StorytellerName ?? "";
		if (!string.IsNullOrEmpty(name))
			_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.cycle_storyteller", ("name", name)), 2.4f);
		EmitSfx("button");
	}

	private void OnTriggerIncidentNow()
	{
		if (_bridge is null)
			return;
		_bridge.ExplorationTriggerIncidentNow();
		_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.trigger_incident_now"), 2.2f);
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
		_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.execute_incident_action", ("title", inc.Title)), 2.8f);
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
		_state.ShowToast(next ? ViewText.Get("ui.hosts.exploration_ego_ui.toggle_low_effects") : ViewText.Get("ui.hosts.exploration_ego_ui.toggle_low_effects.2"), 2.4f);
		EmitSfx("button");
	}

	private void OnToggleSafeStreamMode()
	{
		_state.SafeStreamMode = !_state.SafeStreamMode;
		_bridge?.SetSafeStreamMode(_state.SafeStreamMode);
		_state.ShowToast(
			_state.SafeStreamMode
				? ViewText.Get("ui.hosts.exploration_ego_ui.toggle_safe_stream_mode")
				: ViewText.Get("ui.hosts.exploration_ego_ui.toggle_safe_stream_mode.2"),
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
			_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.cycle_npc_outfit"), 2.4f);
			EmitSfx("cancel");
			return;
		}

		EmitSignal(SignalName.PortraitPickerRequested, npcId);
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
		WorldSaveActionResult res = _bridge.CreateNewWorldManualSlot(ViewText.Get("ui.hosts.exploration_ego_ui.create_new_manual_save_slot.res"));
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
		WorldSaveActionResult res = _bridge.SaveWorldManualSlot(slotId, ViewText.Get("ui.hosts.exploration_ego_ui.save_to_world_slot.res"));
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
		WorldSaveActionResult res = _bridge.AutoSaveWorld(ViewText.Get("ui.hosts.exploration_ego_ui.quick_auto_save_world.res"));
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
			_state.CloseAllOverlays(snapProgress: true);
			_vnMainThreadQueue.Clear();
			ResetStagePresentation();
			_state.VnTheaterActive = false;
			_state.VnDialogue.AutoMode = _state.VnDialogue.SkipMode = false;
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
			RestoreDialogueOrOpening();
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
		_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.select_player_portrait"), 2.0f);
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
			Title = ViewText.Get("ui.hosts.exploration_ego_ui.import_custom_player_portrait.dlg"),
			Filters = [ViewText.Get("ui.hosts.exploration_ego_ui.import_custom_player_portrait.dlg.2")],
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
		_bridge?.AutoSaveWorld(ViewText.Get("ui.hosts.exploration_ego_ui.return_to_lobby"));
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
			IndexCustomPortraitFolders(_customNpcOutfits, System.IO.Path.Combine(resRoot, "assets", "portraits", "npc"));
		if (!string.IsNullOrWhiteSpace(gameRoot))
			IndexCustomPortraitFolders(_customNpcOutfits, System.IO.Path.Combine(gameRoot, "assets", "portraits", "npc"));
		IndexBuiltInResNpcPortraits(_customNpcOutfits);

		// Tier 0a: Enabled Mod avatars & standing portraits (<ModDir>/avatars/* & <ModDir>/portraits/<npcId>/*)
		if (_bridge.Workspace is not null)
		{
			foreach (string modDir in _bridge.Workspace.EnumerateOrderedEnabledModDirectories())
			{
				IndexAvatarDirectory(System.IO.Path.Combine(modDir, "avatars"), overwriteExisting: true);
				IndexCustomPortraitFolders(_customNpcOutfits, System.IO.Path.Combine(modDir, "portraits"));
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
						IndexCustomPortraitFolders(_customNpcOutfits, System.IO.Path.Combine(modDir, "portraits"));
					}
				}
				catch { }
			}
		}

		// Tier 0b: Optional user-provided root avatars & standing portraits (<GameRoot>/avatars/* & <GameRoot>/portraits/<npcId>/* — overrides Mods!)
		if (!string.IsNullOrWhiteSpace(gameRoot))
		{
			IndexAvatarDirectory(System.IO.Path.Combine(gameRoot, "avatars"), overwriteExisting: false);
			IndexCustomPortraitFolders(_customNpcOutfits, System.IO.Path.Combine(gameRoot, "portraits"));
		}

		_state.HasExternalPortraits =
			_customNpcOutfits.Count > 0 ||
			_avatarTextureIds.Count > 1;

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

	internal static void IndexBuiltInResNpcPortraits(Dictionary<string, List<OutfitVariantEntry>> catalog)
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
				if (catalog.ContainsKey(npcKey))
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
					catalog[npcKey] = list.DistinctBy(v => v.Tag, StringComparer.OrdinalIgnoreCase).ToList();
				}
			}
			rootDir.ListDirEnd();
		}
		catch
		{
		}
	}

	internal static void IndexCustomPortraitFolders(Dictionary<string, List<OutfitVariantEntry>> catalog, string portraitsRoot)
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
					catalog[npcKey] = list.DistinctBy(v => v.Tag, StringComparer.OrdinalIgnoreCase).ToList();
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
			case "BODY": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag"); isSafeEveryday = true; return true;
			case "MODN": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.2"); isSafeEveryday = true; return true;
			case "MAID": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.3"); isSafeEveryday = true; return true;
			case "UNIF": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.4"); isSafeEveryday = true; return true;
			case "SANT": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.5"); isSafeEveryday = true; return true;
			case "EVENT": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.6"); isSafeEveryday = true; return true;
			case "SUIT": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.7"); isSafeEveryday = true; return true;
			case "IDOL": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.8"); isSafeEveryday = true; return true;
			case "MAGI": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.9"); isSafeEveryday = true; return true;
			case "SWIM": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.10"); isSafeEveryday = false; return true;
			case "BUNY": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.11"); isSafeEveryday = false; return true;
			case "COWB": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.12"); isSafeEveryday = false; return true;
			case "GOLD": label = ViewText.Get("ui.hosts.exploration_ego_ui.try_classify_standing_outfit_tag.13"); isSafeEveryday = false; return true;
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
		"BODY" or "DEFAULT" or "默认" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label"),
		"DAILY" or "日常" or "日常形态" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.2"),
		"HOME" or "STREAM" or "宅家" or "宅家形态" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.3"),
		"MODN" or "CASUAL" or "私服" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.4"),
		"LOUNGE" or "居家" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.5"),
		"QIPAO" or "CHEONGSAM" or "旗袍" or "旗袍装" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.6"),
		"WEDDING" or "BRIDAL" or "婚纱" or "嫁衣" or "婚礼装" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.7"),
		"SWIM" or "SWIMSUIT" or "泳装" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.8"),
		"MAID" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.9"),
		"UNIF" or "SCHOOL" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.10"),
		"SANT" or "WINTER" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.11"),
		"EVENT" or "DRESS" or "礼装" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.12"),
		"SUIT" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.13"),
		"IDOL" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.14"),
		"MAGI" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.15"),
		"BUNY" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.16"),
		"COWB" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.17"),
		"GOLD" => ViewText.Get("ui.hosts.exploration_ego_ui.outfit_label.18"),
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
		return safeList;
	}

	private ExplorationEgoUiViews.PortraitVisualInfo ResolvePortraitInfo(TargetNpcSnapshot npc)
	{
		if (npc is null)
			return default;

		// Tier 0 & Tier 1: Multi-outfit standing portraits (custom <GameRoot>/portraits/<id>/* or BYOD UFUFU/<NO>/<NO>_<OUTFIT>.*)
		List<OutfitVariantEntry> outfits = GetFilteredOutfitsForNpc(npc.Id);
		if (outfits.Count > 0)
		{
			string desiredTag = npc.OutfitTag;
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
				OutfitLabel: ViewText.Get("ui.hosts.exploration_ego_ui.portrait_info"),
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
			OutfitLabel: ViewText.Get("ui.hosts.exploration_ego_ui.portrait_info.2"),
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
		// 进入建筑后沿用地图上的房间配图，未指定时按街区回退。
		if (_bridge?.Service?.RpgWorld.PropertyArt(roomId) is { Length: > 0 } finish) districtId = finish;
		else if (MainLobbyViews.Entry("map_" + roomId)?.Art is { Length: > 0 } art) districtId = art;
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
					if (string.IsNullOrWhiteSpace(st) || st != System.IO.Path.GetFileName(st)) continue;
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
			$"res://assets/backgrounds/{roomId}.jpg",
			$"res://assets/backgrounds/{roomId}.png",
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
					ulong loaded = LoadAndRegisterExternalImage($"bg_orig_{System.IO.Path.GetFileNameWithoutExtension(absPath)}", absPath, maxDim: 1600);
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
					ulong reg = RegisterTexture($"bg_res_{resPath}", tex);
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

		int code = _bridge?.Service?.EraContent.SignatureCard(npc.Id, npc.PreferredDeckId) ?? 0;
		if (code <= 0) return 0UL;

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
				Id: "aria", Name: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs"), ShortName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.2"), Monogram: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.3"),
				Title: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.4"), GenderLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.5"), AvatarKey: "aria", AccentHex: "#38BDF8",
				PreferredDeckId: MainLobbyViews.PlayerDeck, PreferredDeckName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.6"),
				RoomId: "city_hall", RoomName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"),
				Favorability: 85, FavorabilityRatio: 0.85f, FavorabilityPercent: 85, FavorRank: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.8"),
				Mood: 88, MoodIconKey: "sparkles", StatusText: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.9"),
				DuelsFought: 4, IsSelected: true, IsFollowing: true, CompanionOrder: 0, IsLeadPartner: true),
			new(
				Id: "craft_ren", Name: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.10"), ShortName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.11"), Monogram: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.11"),
				Title: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.12"), GenderLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.5"), AvatarKey: "craft_ren", AccentHex: "#F59E0B",
				PreferredDeckId: "builtin:ego_resonance", PreferredDeckName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.13"),
				RoomId: "city_hall", RoomName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"),
				Favorability: 52, FavorabilityRatio: 0.52f, FavorabilityPercent: 52, FavorRank: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.14"),
				Mood: 76, MoodIconKey: "sun", StatusText: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.15"),
				DuelsFought: 2, IsSelected: false, IsFollowing: false, CompanionOrder: -1, IsLeadPartner: false),
			new(
				Id: "challenger_leo", Name: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.16"), ShortName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.17"), Monogram: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.18"),
				Title: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.19"), GenderLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.20"), AvatarKey: "challenger_leo", AccentHex: "#F97316",
				PreferredDeckId: MainLobbyViews.BotDeck, PreferredDeckName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.21"),
				RoomId: "city_hall", RoomName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"),
				Favorability: 38, FavorabilityRatio: 0.38f, FavorabilityPercent: 38, FavorRank: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.22"),
				Mood: 82, MoodIconKey: "flame", StatusText: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.23"),
				DuelsFought: 1, IsSelected: false, IsFollowing: false, CompanionOrder: -1, IsLeadPartner: false),
		};

		var commands = new CommandButtonSnapshot[]
		{
			new(100, "100", "talk", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.2"), "message", true, false, "#38BDF8", true),
			new(101, "101", "duel_1v1", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.3"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.4"), "swords", true, true, "#E8C57B", true),
			new(102, "102", "duel_2v2", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.5"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.6"), "shield", true, true, "#E8C57B", true),
			new(103, "103", "companion", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.7"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.8"), "user", true, false, "#34D399", true),
			new(104, "104", "gift", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.9"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.10"), "gift", true, false, "#F472B6", true),
			new(200, "200", "transit", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.11"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.12"), "compass", true, false, "#818CF8", true),
			new(300, "300", "deck_editor", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.13"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.14"), "layers", true, false, "#38BDF8", true),
			new(400, "400", "char_info", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.15"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.commands.16"), "book", true, false, "#A78BFA", true),
		};

		var cells = new MinimapCellSnapshot[]
		{
			new(0, 0, true, "city_alley", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells"), "?", true, true, false, false, 0, false, false, "", "#A78BFA"),
			new(1, 0, true, "city_academy", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.2"), "D", true, true, false, true, 1, false, false, "", "#38BDF8"),
			new(2, 0, true, "city_shop", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.3"), "$", true, true, false, false, 1, false, false, "", "#E8C57B"),
			new(0, 1, true, "city_cafe", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.4"), "?", true, true, false, true, 1, false, false, "", "#34D399"),
			new(1, 1, true, "city_hall", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"), "@", true, true, true, false, 3, true, true, ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.5"), "#38BDF8"),
			new(2, 1, true, "city_plaza", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.6"), "D", true, true, false, true, 1, false, false, "", "#F97316"),
			new(0, 2, false, "", "", "", false, false, false, false, 0, false, false, "", "#334155"),
			new(1, 2, true, "city_arena_gate", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.cells.7"), "B", false, true, false, true, 1, false, false, "", "#F43F5E"),
			new(2, 2, false, "", "", "", false, false, false, false, 0, false, false, "", "#334155"),
		};

		var logs = new ExplorationLogEntrySnapshot[]
		{
			new(1, "narration", "08:30", "", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs"), "#94A3B8", 0,
				ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs.2"), "", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs.3")),
			new(2, "npc", "08:32", "aria", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs"), "#38BDF8", 85,
				ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs.4"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs.5"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.logs.6")),
		};

		return new ExplorationUiSnapshot(
			Revision: 1,
			Day: 1,
			Weekday: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot"),
			ClockText: "08:30",
			TimeSlotLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.2"),
			DayCycleRatio: (8f * 60f + 30f) / 1440f,
			WeatherLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.3"),
			WeatherIconKey: "sun",
			IsNight: false,
			PlayerName: EraGenderRules.DefaultPlayerName,
			PlayerGenderLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.20"),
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
			DistrictName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.4"),
			DistrictSubtitle: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.5"),
			DistrictAccentHex: "#38BDF8",
			RoomId: "city_hall",
			RoomName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"),
			RoomDescription: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.6"),
			GridX: 1,
			GridY: 1,
			CanSleepHere: false,
			HasShopHere: false,
			IsGroupInteractionMode: false,
			SelectedTargetId: "aria",
			PartyCount: 1,
			MaxPartySize: 0,
			StorytellerId: "order_cass",
			StorytellerName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.7"),
			StorytellerShortLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.8"),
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
				new TransitDistrictSnapshot("zone_starlight_city", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.4"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.9"), "#38BDF8", 0.30f, 0.50f, "city_hall", true, true, 5, 1, new[] { "zone_starlight_harbor", "zone_crystal_observatory" }),
				new TransitDistrictSnapshot("zone_starlight_harbor", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.10"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.11"), "#22D3EE", 0.72f, 0.36f, "harbor_pier", false, true, 2, 0, new[] { "zone_starlight_city" }),
				new TransitDistrictSnapshot("zone_crystal_observatory", ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.12"), ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.13"), "#A78BFA", 0.70f, 0.72f, "obs_hall", false, true, 2, 0, new[] { "zone_starlight_city" }),
			},
			NarrativeLogs: logs,
			Incidents: new[]
			{
				new ExplorationIncidentSnapshot(
					IncidentId: "preview_inc_1",
					Title: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.14"),
					ShortLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.15"),
					Body: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.16"),
					Urgency: "challenge",
					AccentHex: "#E8C57B",
					RoomId: "city_hall",
					RoomName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.npcs.7"),
					DistrictId: "zone_starlight_city",
					DistrictName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.4"),
					IsInCurrentRoom: true,
					RequiresDuel: true,
					OpponentName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.17"),
					BotDeckId: MainLobbyViews.BotDeck,
					RewardDp: 120,
					RewardReputation: 4,
					RewardCardName: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.18"),
					RewardCardRarity: "SR",
					ActionLabel: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.19")),
			},
			LastStatusMessage: ViewText.Get("ui.hosts.exploration_ego_ui.editor_preview_snapshot.20"));
	}
}
