using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器 Godot 4.7 <c>[Tool]</c> EgoGui 宿主控件：
/// 负责连接 <see cref="BackendBridge"/> 纯 C# 后端卡组/检索服务、<see cref="AsyncCardArtLoader"/> 异步卡图 LRU 流水线、
/// 多槽位原生 <see cref="LineEdit"/> CJK IME 叠层与桌面快捷键（<c>Ctrl+Z/Y/S/F</c>、<c>Tab</c>、<c>S</c>、<c>R</c>、<c>Esc</c>）。
/// </summary>
[Tool]
[GlobalClass]
public partial class DeckEditorEgoUiHost : EgoGuiCanvasHost
{
	[Signal] public delegate void CloseRequestedEventHandler();
	[Signal] public delegate void StartDuelWithDeckRequestedEventHandler(string deckId);
	[Signal] public delegate void StartSolitaireHandTestRequestedEventHandler(bool noShuffle, int startHand, bool goFirst);
	[Signal] public delegate void ChangeSideConfirmedEventHandler();
	[Signal] public delegate void PlaySfxRequestedEventHandler(string sfxKey);
	[Signal] public delegate void DeckCatalogChangedEventHandler();

	private DeckEditorState _state = new();
	private BackendBridge? _bridge;
	private AsyncCardArtLoader? _artLoader;
	private bool _initialized;
	private bool _searchDirty;
	private float _searchDebounceTimer;

	public override void _Ready()
	{
		DeckEditorViews.Callbacks callbacks = BuildCallbacks();
		RenderCallback = ui => DeckEditorViews.RenderAll(ui, this, _state, callbacks);

		if (!Engine.IsEditorHint())
		{
			_bridge = GetNodeOrNull<BackendBridge>("/root/BackendBridge");
			// 隐藏态挂载（如 DuelStage.UILayer 预挂）延迟到首次 open_editor() 再建工作线程与加载卡组，零启动开销
			if (Visible && _bridge?.Service is { } svc)
			{
				UiFontScale = _bridge.UserSettings.UiFontScale;
				_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
				EnsureSessionLoaded(null);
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
		bool toastVisible = _state.ToastTimer > 0;
		_state.TickTimers((float)delta);
		if (toastVisible && _state.ToastTimer <= 0) QueueRedraw();
		// Let DeckEditor's dedicated 2D card-zone gamepad cursor drive the main deck canvas;
		// engage EgoGui's automatic 2D focus ring whenever a modal dialog/lightbox is active!
		EnableAutoFocusNavigation = _state.HasAnyModalOpen;

		Vector4 sa = SafeAreaInsets;
		_state.SafeLeft = sa.X;
		_state.SafeTop = sa.Y;
		_state.SafeRight = sa.Z;
		_state.SafeBottom = sa.W;

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			if (_searchDirty)
			{
				_searchDebounceTimer -= dt;
				if (_searchDebounceTimer <= 0f)
				{
					_searchDirty = false;
					ExecuteSearch(resetScroll: true);
				}
			}

			int uploadBudget = IsMobilePlatform ? 2 : 4;
			if (_artLoader?.PumpGpuUploads(this, uploadBudget) == true)
				QueueRedraw();
		}

		bool hadModal = _state.HasAnyModalOpen;
		base._Process(delta);

		if (!Engine.IsEditorHint() && IsVisibleInTree())
		{
			_state.FlipAnimator.EndFrameAndTick(dt);
			if (_state.FlipAnimator.HasActiveAnimations || _state.IsChangeSideMode)
				QueueRedraw();

			if (IsInputBlockedByHigherHost())
			{
				_state.Drag.Cancel();
				return;
			}
			// A modal may close during the render callback. Its activation cannot also edit the deck.
			if (!hadModal || _state.HasAnyModalOpen)
				HandleKeyboardShortcuts();
			if (!hadModal && !_state.HasAnyModalOpen)
			{
				HandleGamepadNavigation();
				HandleDragAndDrop();
			}
			else _state.Drag.Cancel();
			if (RightReleasedThisFrame) _state.SuppressRightClick = false;
			SyncAllNativeLineEdits();
		}
		else if (!Engine.IsEditorHint())
		{
			BeginNativeLineEditSync();
			EndNativeLineEditSync();
		}
	}

	// =========================================================================
	// GDScript-Accessible Public API
	// =========================================================================

	public void open_editor() => open_editor("", false);

	public void open_editor(string preferredDeckId) => open_editor(preferredDeckId, false);

	public void open_editor(string preferredDeckId, bool openedFromWorld)
	{
		if (Engine.IsEditorHint())
			return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		if (_bridge?.Service is not { } svc)
			return;

		UiFontScale = _bridge.UserSettings.UiFontScale;
		if (_artLoader is null)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
		else
			_artLoader.UpdateMount(svc.Mount);

		if (_bridge.TakeDeckEditor(openedFromWorld) is { } draft)
		{
			_state = draft;
			_initialized = true;
			RefreshEditorData(svc);
			resume_from_solitaire();
			return;
		}

		if (openedFromWorld) svc.LobbyProgression.RecordMissionProgress("open_deck_editor", 1, additive: true);
		_state.IsChangeSideMode = false;
		_state.SideSession = null;
		_state.OpponentExposedCards = [];
		_state.FocusZone = -1;
		_state.FocusIndex = -1;
		_state.InspectorPinned = _state.RevealFocus = false;
		_state.FlipAnimator.Reset();
		_state.CloseAllPopups();
		_state.Drag.Cancel();
		_state.IsStoryOwnedPoolMode = openedFromWorld && svc.IsStoryModeOwnedCardPoolActive;
		string targetDeck;
		if (_state.IsStoryOwnedPoolMode)
		{
			targetDeck = svc.EnsureStoryStarterDeckMaterialized(preferredDeckId);
			_state.OwnedCardCounts = svc.GetOwnedCardPoolCounts();
			_state.OwnedCardCodeSet = new HashSet<int>(_state.OwnedCardCounts.Where(static kv => kv.Value > 0).Select(static kv => kv.Key));
			_state.FilterOwnedOnly = true;
		}
		else
		{
			targetDeck = !string.IsNullOrWhiteSpace(preferredDeckId)
				? preferredDeckId
				: _bridge.UserSettings.SelectedPlayerDeckId;
			_state.OwnedCardCounts = null;
			_state.OwnedCardCodeSet = null;
			_state.FilterOwnedOnly = false;
		}

		EnsureSessionLoaded(targetDeck, forceReload: true);
		_state.DeckHubOpen = true;
		Visible = true;
		QueueRedraw();
	}

	private DeckWorkspaceService? GetActiveDeckWorkspace() =>
		_bridge?.Service?.GetDeckWorkspace(_state.IsStoryOwnedPoolMode);

	private void PersistActiveDeckSelection(DeckEditSession session)
	{
		if (_state.IsStoryOwnedPoolMode)
			_bridge?.Service?.SetActiveStoryDeck(session.DeckId, session.DeckName);
		else
			_bridge?.set_selected_player_deck_id(session.DeckId);
	}

	/// <summary>
	/// Match 三局两胜局间换副卡组入口：复用整套卡组编辑器（锁定牌池防丢牌 + 右侧展示上局对手亮出卡牌情报 + 120 秒倒计时条 + 实时张数差值预校验）。
	/// </summary>
	public void open_change_side(int timeoutSeconds = 120)
	{
		if (Engine.IsEditorHint())
			return;

		_bridge ??= GetNodeOrNull<BackendBridge>("/root/BackendBridge");
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null)
			return;

		SideDeckChangeSession? sideSess = svc.CreateActiveSideDeckSession(timeoutSeconds);
		if (sideSess is null)
			return;

		UiFontScale = _bridge!.UserSettings.UiFontScale;
		if (_artLoader is null)
			_artLoader = new AsyncCardArtLoader(svc.Mount, IsMobilePlatform);
		else
			_artLoader.UpdateMount(svc.Mount);

		_state.CloseAllPopups();
		_state.Drag.Cancel();
		_state.FlipAnimator.Reset();
		_state.IsChangeSideMode = true;
		_state.SideSession = sideSess;
		_state.SideTotalSeconds = sideSess.TimeoutSeconds;
		_state.SideRemainingSeconds = sideSess.TimeoutSeconds;
		_state.OpponentExposedCards = svc.GetOpponentExposedForSide();
		_state.FocusZone = 0;
		_state.FocusIndex = sideSess.Main.Count > 0 ? 0 : -1;
		RefreshSessionMetrics();

		int firstCode = sideSess.Main.FirstOrDefault();
		if (firstCode <= 0) firstCode = sideSess.Side.FirstOrDefault();
		if (firstCode > 0) _state.InspectCard(firstCode);

		Visible = true;
		QueueRedraw();
	}

	public void park_for_solitaire(bool fromWorld) => _bridge?.ParkDeckEditor(_state, fromWorld);

	public bool has_unsaved_changes() => _state.Session?.IsDirty == true;

	public void close_editor_immediate()
	{
		_state.CloseAllPopups();
		_state.Drag.Cancel();
		ReleaseAllNativeLineEditFocus();
		BeginNativeLineEditSync();
		EndNativeLineEditSync();
		Visible = false;
	}

	/// <summary>
	/// 单人试手返回时无缝恢复当前卡组编辑会话（完整保留未保存修改、滚动位置、收藏夹与筛选条件）。
	/// </summary>
	public void resume_from_solitaire()
	{
		if (Engine.IsEditorHint())
			return;
		_state.CloseAllPopups();
		_state.Drag.Cancel();
		Visible = true;
		QueueRedraw();
	}

	public void handle_back_action()
	{
		if (_state.Drag.HasCandidate)
		{
			_state.Drag.Cancel();
			QueueRedraw();
			return;
		}
		if (HasAnyNativeLineEditFocus())
		{
			ReleaseAllNativeLineEditFocus();
			return;
		}
		if (_state.BanlistBrowser?.BackToCards() == true) return;
		if (_state.CardExpandOpen)
		{
			_state.CardExpandOpen = false;
			return;
		}
		if (_state.SubmenuOpen)
		{
			_state.SubmenuOpen = false;
			return;
		}
		if (_state.DeckHubOpen)
		{
			if (_state.HasDeckHubChildOverlayOpen)
			{
				_state.CloseAllPopups(includeHub: false);
				return;
			}
			HandleExitRequest(startDuelAfter: false);
			return;
		}
		if (_state.HasAnyModalOpen || _state.BanlistDropdownOpen)
		{
			_state.CloseAllPopups(includeHub: false);
			return;
		}
		if (!_state.IsChangeSideMode)
		{
			OpenDeckManagerModal();
			return;
		}
		_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.handle_keyboard_shortcuts"));
	}

	public void refresh_after_external_data_change()
	{
		if (Engine.IsEditorHint() || _bridge?.Service is null)
			return;

		_state.Drag.Cancel();
		_state.MobileActionSheetOpen = false;
		_artLoader?.ClearPendingQueue();
		_artLoader?.UpdateMount(_bridge.Service.Mount);
		ClearDynamicLruTextures();
		if (_initialized && _state.Session is not null && !_state.IsChangeSideMode)
		{
			if (_state.Session.IsDirty)
				RefreshEditorData(_bridge.Service);
			else
				EnsureSessionLoaded(_state.Session.DeckId, forceReload: true);
		}
		QueueRedraw();
	}

	private void RefreshEditorData(DuelBackendService svc)
	{
		if (_state.IsStoryOwnedPoolMode)
		{
			_state.OwnedCardCounts = svc.GetOwnedCardPoolCounts();
			_state.OwnedCardCodeSet = new HashSet<int>(_state.OwnedCardCounts.Where(static kv => kv.Value > 0).Select(static kv => kv.Key));
		}
		DeckWorkspaceService ws = svc.GetDeckWorkspace(_state.IsStoryOwnedPoolMode);
		_state.Banlists = svc.Banlists.Summaries;
		_state.AllDecks = ws.ListAllDecks();
		_state.LocalGroups = ws.ListLocalGroups();
		RefreshBookmarksState();
		RefreshSessionMetrics();
		ExecuteSearch(resetScroll: false);
	}

	// =========================================================================
	// Backend Synchronization
	// =========================================================================

	private void EnsureSessionLoaded(string? deckId, bool forceReload = false)
	{
		DuelBackendService? svc = _bridge?.Service;
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (svc is null || ws is null) return;
		if (_initialized && !forceReload && _state.Session is not null)
			return;

		_state.Banlists = svc.Banlists.Summaries;
		_state.AllDecks = ws.ListAllDecks();
		_state.LocalGroups = ws.ListLocalGroups();
		RefreshBookmarksState();

		string savedBan = _bridge?.UserSettings.ActiveBanlistId ?? "";
		string banId = !string.IsNullOrWhiteSpace(savedBan) ? savedBan : svc.Banlists.DefaultBanlistId;

		_state.Session = ws.OpenDeck(deckId, banId);
		_state.Query = _state.Query with { BanlistId = _state.Session.ActiveBanlistId };
		RefreshSessionMetrics();
		ExecuteSearch(resetScroll: true);

		if (_state.InspectedCardCode <= 0)
		{
			int firstCode = _state.Session.Main.FirstOrDefault();
			if (firstCode <= 0 && _state.SearchResult.Items.Count > 0)
				firstCode = _state.SearchResult.Items[0].Code;
			if (firstCode > 0)
				_state.InspectCard(firstCode);
		}

		_initialized = true;
	}

	private void RefreshSessionMetrics()
	{
		if (_state.IsChangeSideMode && _state.SideSession is not null)
		{
			_state.Breakdown = _state.SideSession.ComputeBreakdown();
			_state.SideValidation = _state.SideSession.Validate();
			_state.SideDiff = _state.SideSession.ComputeDiff();
			return;
		}
		if (_state.Session is null) return;
		_state.Session.OwnedCardLimits = _state.IsStoryOwnedPoolMode ? _state.OwnedCardCounts : null;
		_state.Breakdown = _state.Session.ComputeBreakdown();
		_state.CopyCounts = _state.Session.SnapshotCopyCounts();
		_state.Validation = _state.Session.Validate();
	}

	private void RefreshDeckCatalog()
	{
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (ws is null) return;
		_state.AllDecks = ws.ListAllDecks();
		_state.LocalGroups = ws.ListLocalGroups();
		if (_state.DeckModalOpen && !string.IsNullOrEmpty(_state.DeckPreviewId))
			_state.DeckPreview = ws.QuickLoadDeckPreview(_state.DeckPreviewId);
		if (!_state.IsStoryOwnedPoolMode)
			_bridge?.notify_deck_catalog_updated();
		EmitSignal(SignalName.DeckCatalogChanged);
	}

	private void RefreshBookmarksState()
	{
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null) return;
		_state.BookmarkLists = svc.Bookmarks.GetListSummaries();
		_state.ActiveBookmarkListName = svc.Bookmarks.ActiveListName;
	}

	private void ScheduleDebouncedSearch()
	{
		_searchDirty = true;
		_searchDebounceTimer = 0.08f;
	}

	private void ExecuteSearch(bool resetScroll)
	{
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null) return;

		IReadOnlySet<int>? allowedCodes = null;
		if (_state.CatalogTab == 1)
		{
			IReadOnlySet<int> bookmarked = svc.Bookmarks.GetCardSet(_state.ActiveBookmarkListName);
			if (_state.IsStoryOwnedPoolMode && _state.FilterOwnedOnly && _state.OwnedCardCodeSet is not null)
				allowedCodes = new HashSet<int>(bookmarked.Where(c => _state.OwnedCardCodeSet.Contains(c)));
			else
				allowedCodes = bookmarked;
		}
		else if (_state.IsStoryOwnedPoolMode && _state.FilterOwnedOnly && _state.OwnedCardCodeSet is not null)
		{
			allowedCodes = _state.OwnedCardCodeSet;
		}

		_state.Query = _state.Query with
		{
			Keyword = _state.SearchText,
			BanlistId = _state.Session?.ActiveBanlistId ?? svc.Banlists.DefaultBanlistId,
			AllowedCodes = allowedCodes,
			LevelMin = CardSearchQuery.ParseStatInput(_state.LevelMinText),
			LevelMax = CardSearchQuery.ParseStatInput(_state.LevelMaxText),
			ScaleMin = CardSearchQuery.ParseStatInput(_state.ScaleMinText),
			ScaleMax = CardSearchQuery.ParseStatInput(_state.ScaleMaxText),
			AtkMin = CardSearchQuery.ParseStatInput(_state.AtkMinText),
			AtkMax = CardSearchQuery.ParseStatInput(_state.AtkMaxText),
			DefMin = CardSearchQuery.ParseStatInput(_state.DefMinText),
			DefMax = CardSearchQuery.ParseStatInput(_state.DefMaxText),
		};

		_state.SearchResult = svc.CardSearch.Search(_state.Query);
		if (resetScroll)
		{
			_state.CatalogScroll.ResetScroll();
			_artLoader?.ClearPendingQueue();
		}
		QueueRedraw();
	}

	// =========================================================================
	// Shortcuts, Drag-Drop & Native LineEdit Overlays
	// =========================================================================

	private void HandleKeyboardShortcuts()
	{
		if (ConsumeCancelAction(allowWhenLineEditFocused: true))
		{
			handle_back_action();
			return;
		}
		if (_state.Drag.HasCandidate) return;

		if (_state.CardExpandOpen)
		{
			if (ConsumeShortcut(Key.Left) && _state.CanHistoryBack)
			{
				_state.HistoryBack();
				_state.CardExpandDescScroll.ResetScroll();
				EmitSfx("button");
				return;
			}
			if (ConsumeShortcut(Key.Right) && _state.CanHistoryForward)
			{
				_state.HistoryForward();
				_state.CardExpandDescScroll.ResetScroll();
				EmitSfx("button");
				return;
			}
		}

		if (_state.HasAnyModalOpen) return;

		if (ConsumeShortcut(Key.Space) && _state.InspectedCardCode > 0)
		{
			_state.CardExpandDescScroll.ResetScroll();
			_state.CardExpandOpen = true;
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.F, ctrl: true, allowWhenLineEditFocused: true) && !_state.IsChangeSideMode)
		{
			if (_state.CompactLayout) _state.MobileActiveTab = 1;
			_state.RequestFocusSearch = true;
			return;
		}

		if (ConsumeShortcut(Key.S, ctrl: true) && !_state.IsChangeSideMode)
		{
			SaveCurrentDeck();
			return;
		}

		if (ConsumeShortcut(Key.Z, ctrl: true))
		{
			bool undone = _state.IsChangeSideMode ? (_state.SideSession?.Undo() == true) : (_state.Session?.Undo() == true);
			if (undone)
			{
				RefreshSessionMetrics();
				EmitSfx("cardpick");
				_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.handle_keyboard_shortcuts.2"));
			}
			return;
		}

		if (ConsumeShortcut(Key.Y, ctrl: true) || ConsumeShortcut(Key.Z, ctrl: true, shift: true))
		{
			bool redone = _state.IsChangeSideMode ? (_state.SideSession?.Redo() == true) : (_state.Session?.Redo() == true);
			if (redone)
			{
				RefreshSessionMetrics();
				EmitSfx("carddrop");
				_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.handle_keyboard_shortcuts.3"));
			}
			return;
		}

		if (ConsumeShortcut(Key.T) && !_state.IsChangeSideMode)
		{
			OpenTestHandModalImpl();
			return;
		}

		if (ConsumeShortcut(Key.Tab) && !_state.IsChangeSideMode)
		{
			_state.FilterDrawerOpen = true;
			EmitSfx("button");
			return;
		}

		if (ConsumeShortcut(Key.S))
		{
			if (_state.IsChangeSideMode && _state.SideSession is not null)
			{
				_state.SideSession.Sort();
				RefreshSessionMetrics();
				EmitSfx("shuffle");
				_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.handle_keyboard_shortcuts.4"));
			}
			else if (_state.Session?.Sort() is { Success: true } r)
			{
				RefreshSessionMetrics();
				EmitSfx("shuffle");
				_state.ShowToast(r.Message);
			}
		}
		else if (ConsumeShortcut(Key.R) && !_state.IsChangeSideMode)
		{
			if (_state.Session?.ShuffleMain() is { Success: true } r)
			{
				RefreshSessionMetrics();
				EmitSfx("shuffle");
				_state.ShowToast(r.Message);
			}
		}
		else if (ConsumeShortcut(Key.Enter) || ConsumeShortcut(Key.KpEnter)) ActivateFocusedCard();
		else if (ConsumeShortcut(Key.Delete)) RemoveOrSwapFocusedCard();
		else if (ConsumeShortcut(Key.X) && _state.FocusZone >= 0) QuickSwapSideCardImpl((DeckZoneKind)_state.FocusZone, _state.FocusIndex);
	}

	// 原生 LineEdit 位于 EgoGui 裁剪层之外。读取本帧排版结果，滚出列表时立即隐藏并交还输入焦点。
	private EgoRect CurrentInputBounds(int nodeIndex)
	{
		if (nodeIndex <= 0 || nodeIndex >= Ui.Arena.Count) return EgoRect.Empty;
		ref readonly var slot = ref Ui.Arena.Get(nodeIndex);
		var box = slot.LayoutRect;
		var clip = slot.ClipRect;
		const float tolerance = 0.1f;
		return box.X >= clip.X - tolerance && box.Y >= clip.Y - tolerance &&
			box.Right <= clip.Right + tolerance && box.Bottom <= clip.Bottom + tolerance
			? box : EgoRect.Empty;
	}

	private void SyncAllNativeLineEdits()
	{
		BeginNativeLineEditSync();
		if (_state.BanlistBrowser is { ChoosingTable: false, DetailOnly: false } browser && browser.SearchNode > 0)
			SyncNativeLineEdit("deck_banlist_search", CurrentInputBounds(browser.SearchNode), browser.SearchText,
				ViewText.Get("deck_banlist.search"), text => _state.BanlistBrowser?.SetSearch(text),
				_ => ReleaseAllNativeLineEditFocus());

		bool blockBackgroundInputs = _state.HasAnyModalOpen || _state.IsChangeSideMode || _state.BanlistDropdownOpen;
		SyncNativeLineEdit(
			"catalog_search",
			_state.SearchBoxRect,
			_state.SearchText,
			ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.catalog_search"),
			text => { _state.RelatedModeActive = false; _state.SearchText = text; ScheduleDebouncedSearch(); },
			_ => { _searchDirty = false; ExecuteSearch(resetScroll: true); },
			visible: !blockBackgroundInputs && _state.SearchBoxRect.Width > 30f,
			requestFocus: _state.RequestFocusSearch,
			fontSize: 14.5f);
		if (_state.SearchBoxRect.Width > 30f || blockBackgroundInputs)
			_state.RequestFocusSearch = false;

		if (_state.FilterDrawerOpen)
		{
			SyncNativeLineEdit("flt_lv_min", CurrentInputBounds(_state.LevelMinNode), _state.LevelMinText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_lv_min"), t => { _state.LevelMinText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_lv_max", CurrentInputBounds(_state.LevelMaxNode), _state.LevelMaxText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_lv_max"), t => { _state.LevelMaxText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_sc_min", CurrentInputBounds(_state.ScaleMinNode), _state.ScaleMinText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_lv_min"), t => { _state.ScaleMinText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_sc_max", CurrentInputBounds(_state.ScaleMaxNode), _state.ScaleMaxText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_lv_max"), t => { _state.ScaleMaxText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_ak_min", CurrentInputBounds(_state.AtkMinNode), _state.AtkMinText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_ak_min"), t => { _state.AtkMinText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_ak_max", CurrentInputBounds(_state.AtkMaxNode), _state.AtkMaxText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_ak_max"), t => { _state.AtkMaxText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_df_min", CurrentInputBounds(_state.DefMinNode), _state.DefMinText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_df_min"), t => { _state.DefMinText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
			SyncNativeLineEdit("flt_df_max", CurrentInputBounds(_state.DefMaxNode), _state.DefMaxText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.flt_df_max"), t => { _state.DefMaxText = t; ScheduleDebouncedSearch(); }, _ => ExecuteSearch(true), true, false, 14f, false);
		}

		if (_state.DeckHubOpen && !_state.HasDeckHubChildOverlayOpen)
		{
			SyncNativeLineEdit(
				"deck_search",
				_state.DeckSearchRect,
				_state.DeckSearchText,
				ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.deck_search"),
				t => { _state.DeckSearchText = t; _state.DeckModalScroll.ResetScroll(); },
				_ => { },
				visible: _state.DeckSearchRect.Width > 30f,
				fontSize: 14f);

			if (_state.BatchSelectMode)
			{
				SyncNativeLineEdit(
					"batch_move_group",
					_state.BatchMoveGroupRect,
					_state.BatchMoveGroupText,
					ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.batch_move_group"),
					t => _state.BatchMoveGroupText = t,
					_ => { },
					visible: _state.BatchMoveGroupRect.Width > 30f,
					fontSize: 13f);
			}
		}

		if (_state.NewDeckPromptOpen)
		{
			SyncNativeLineEdit(
				"new_deck_name",
				_state.NewDeckNameRect,
				_state.NewDeckNameText,
				ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.new_deck_name"),
				t => _state.NewDeckNameText = t,
				_ => CreateNewDeck(_state.NewDeckNameText, importFromClipboard: false),
				visible: _state.NewDeckNameRect.Width > 30f,
				fontSize: 14f);
		}

		bool showBookmarkInput = _state.BookmarkAssignOpen || (!blockBackgroundInputs && !_state.RelatedModeActive && _state.CatalogTab == 1);
		if (showBookmarkInput && _state.NewBookmarkListRect.Width > 30f)
		{
			SyncNativeLineEdit(
				"new_bookmark_list",
				_state.NewBookmarkListRect,
				_state.NewBookmarkListText,
				ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.new_bookmark_list"),
				t => _state.NewBookmarkListText = t,
				_ =>
				{
					int initialCode = _state.BookmarkAssignOpen ? _state.BookmarkAssignCardCode : 0;
					CreateBookmarkListImpl(_state.NewBookmarkListText, initialCode);
					_state.NewBookmarkListText = "";
				},
				visible: true,
				fontSize: 13.5f);
		}

		if (_state.RenameModalOpen)
		{
			SyncNativeLineEdit("rn_name", _state.RenameNameRect, _state.RenameNameText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.rn_name"), t => _state.RenameNameText = t, _ => SaveWithRename(_state.RenameNameText, _state.RenameGroupText), true, _state.RequestFocusRename, 13.5f);
			SyncNativeLineEdit("rn_group", _state.RenameGroupRect, _state.RenameGroupText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.rn_group"), t => _state.RenameGroupText = t, _ => SaveWithRename(_state.RenameNameText, _state.RenameGroupText), true, false, 13.5f);
			_state.RequestFocusRename = false;
		}

		if (_state.YdkeModalOpen)
		{
			SyncNativeLineEdit("ydke_in", _state.YdkeInputRect, _state.YdkeInputText, ViewText.Get("ui.hosts.deck_editor_ego_ui.sync_all_native_line_edits.ydke_in"), t => _state.YdkeInputText = t, import_deck_text, true, _state.RequestFocusYdke, 13f);
			_state.RequestFocusYdke = false;
		}

		EndNativeLineEditSync();
	}

	// =========================================================================
	// Action Handlers
	// =========================================================================

	private DeckEditorViews.Callbacks BuildCallbacks() => new(
		LookupCard: code =>
		{
			DuelBackendService? svc = _bridge?.Service;
			return svc is not null && code > 0 && svc.NamedCards.TryGetCard(code, out NamedCard? nc) ? nc : null;
		},
		RequestArtTexture: (code, alias, type, attr, hiRes) =>
			_artLoader?.RequestOrGetTextureId(this, code, alias, type, attr, hiRes) ?? 0UL,
		ResolveSetcodes: setcode =>
			_bridge?.Service?.Setcodes.ResolveSetcodeNames(setcode) ?? [],
		ResolveMonsterGender: code =>
			_bridge?.Service?.MonsterGenders.GetMonsterGender(code) ?? EraGenderRules.DefaultMonsterGender,
		IsCardBookmarked: code =>
			_bridge?.Service?.Bookmarks.IsBookmarkedAnywhere(code) ?? false,
		IsCardInBookmarkList: (code, listName) =>
			_bridge?.Service?.Bookmarks.ContainsCard(code, listName) ?? false,
		AddCard: (code, zone, idx) =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.TryAddCard(code, zone, idx);
			if (r.Success) { _state.PinCard(code); RefreshSessionMetrics(); EmitSfx("carddrop"); }
			else _state.ShowToast(r.Message, isError: true);
		},
		RemoveCard: (zone, idx) =>
		{
			if (_state.Session is null) return;
			List<int> list = _state.Session.GetZoneList(zone);
			int removedCode = (uint)idx < (uint)list.Count ? list[idx] : 0;
			DeckMutationResult r = _state.Session.TryRemoveCard(zone, idx);
			if (r.Success) { _state.PinCard(removedCode); RefreshSessionMetrics(); EmitSfx("cardpick"); }
			else _state.ShowToast(r.Message, isError: true);
		},
		DuplicateCard: (zone, idx) =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.TryDuplicateCard(zone, idx);
			if (r.Success) { RefreshSessionMetrics(); EmitSfx("carddrop"); }
			else _state.ShowToast(r.Message, isError: true);
		},
		MoveCard: (fz, fi, tz, ti) =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.TryMoveCard(fz, fi, tz, ti);
			if (r.Success) { RefreshSessionMetrics(); EmitSfx("carddrop"); }
			else if (!string.IsNullOrWhiteSpace(r.Message)) _state.ShowToast(r.Message, isError: true);
		},
		SortDeck: () =>
		{
			if (_state.IsChangeSideMode && _state.SideSession is not null)
			{
				_state.SideSession.Sort();
				RefreshSessionMetrics();
				EmitSfx("shuffle");
				_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks"));
				return;
			}
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.Sort();
			if (r.Success) { RefreshSessionMetrics(); EmitSfx("shuffle"); _state.ShowToast(r.Message); }
			else _state.ShowToast(r.Message, isError: true);
		},
		ShuffleMain: () =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.ShuffleMain();
			if (r.Success) { RefreshSessionMetrics(); EmitSfx("shuffle"); _state.ShowToast(r.Message); }
			else _state.ShowToast(r.Message, isError: true);
		},
		ClearDeck: () =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.Clear();
			if (r.Success) { RefreshSessionMetrics(); EmitSfx("flip"); _state.ShowToast(r.Message); }
			else _state.ShowToast(r.Message, isError: true);
		},
		Undo: () =>
		{
			bool ok = _state.IsChangeSideMode ? (_state.SideSession?.Undo() == true) : (_state.Session?.Undo() == true);
			if (ok) { RefreshSessionMetrics(); EmitSfx("cardpick"); _state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.2")); }
		},
		Redo: () =>
		{
			bool ok = _state.IsChangeSideMode ? (_state.SideSession?.Redo() == true) : (_state.Session?.Redo() == true);
			if (ok) { RefreshSessionMetrics(); EmitSfx("carddrop"); _state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.3")); }
		},
		SaveDeck: () => SaveCurrentDeck(),
		SaveWithRename: SaveWithRename,
		OpenDeckManager: OpenDeckManagerModal,
		PreviewDeck: LoadDeckPreview,
		OpenDeck: id =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null) return;
			_state.Session = ws.OpenDeck(id, _state.Session?.ActiveBanlistId);
			PersistActiveDeckSelection(_state.Session);
			RefreshSessionMetrics();
			EmitSfx("button");
			_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.4", ("deck_name", _state.Session.DeckName)));
		},
		CreateNewDeck: CreateNewDeck,
		DuplicateOrCloneDeck: id =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null) return;
			(DeckEditSession? dup, string msg) = ws.DuplicateLocalDeck(id, _state.Session?.ActiveBanlistId);
			if (dup is not null)
			{
				_state.Session = dup;
				PersistActiveDeckSelection(dup);
				RefreshSessionMetrics();
				RefreshDeckCatalog();
				EmitSfx("button");
				_state.ShowToast(msg);
			}
		},
		CloneCurrentToLocal: () =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null || _state.Session is null) return;
			DeckEditSession cloned = ws.CloneToLocal(_state.Session);
			_state.Session = cloned;
			PersistActiveDeckSelection(cloned);
			RefreshSessionMetrics();
			RefreshDeckCatalog();
			EmitSfx("button");
			_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.5", ("deck_name", cloned.DeckName)));
		},
		DeleteLocalDeck: id =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null) return;
			(bool ok, string msg) = ws.DeleteLocalDeck(id);
			_state.ShowToast(msg, isError: !ok);
			if (ok)
			{
				if (string.Equals(_state.DeckPreviewId, id, StringComparison.OrdinalIgnoreCase))
				{
					_state.DeckPreviewId = "";
					_state.DeckPreview = null;
				}
				RefreshDeckCatalog();
				if (string.Equals(_state.Session?.DeckId, id, StringComparison.OrdinalIgnoreCase))
				{
					_state.Session = ws.OpenDeck(null, _state.Session?.ActiveBanlistId);
					PersistActiveDeckSelection(_state.Session);
					RefreshSessionMetrics();
				}
			}
		},
		BatchMoveDecks: (ids, targetGroup) =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null) return;
			(_, _, string msg) = ws.BatchMoveLocalDecksToGroup(ids, targetGroup);
			RefreshDeckCatalog();
			EmitSfx("button");
			_state.ShowToast(msg);
		},
		BatchDeleteDecks: ids =>
		{
			DeckWorkspaceService? ws = GetActiveDeckWorkspace();
			if (ws is null) return;
			(int deleted, _, string msg) = ws.BatchDeleteLocalDecks(ids);
			if (deleted > 0)
			{
				_state.DeckPreviewId = "";
				_state.DeckPreview = null;
				RefreshDeckCatalog();
				if (_state.Session is not null && ids.Contains(_state.Session.DeckId, StringComparer.OrdinalIgnoreCase))
				{
					_state.Session = ws.OpenDeck(null, _state.Session.ActiveBanlistId);
					PersistActiveDeckSelection(_state.Session);
					RefreshSessionMetrics();
				}
			}
			EmitSfx("button");
			_state.ShowToast(msg);
		},
		SelectBanlist: banId =>
		{
			if (_state.Session is not null)
				_state.Session.ActiveBanlistId = banId;
			_bridge?.set_active_banlist_id(banId);
			RefreshSessionMetrics();
			ExecuteSearch(resetScroll: false);
			EmitSfx("button");
		},
		UpdateQuery: next =>
		{
			_state.Query = next;
			ExecuteSearch(resetScroll: true);
		},
		ResetAllFilters: () =>
		{
			_state.SearchText = "";
			_state.LevelMinText = "";
			_state.LevelMaxText = "";
			_state.ScaleMinText = "";
			_state.ScaleMaxText = "";
			_state.AtkMinText = "";
			_state.AtkMaxText = "";
			_state.DefMinText = "";
			_state.DefMaxText = "";
			_state.Query = new CardSearchQuery { BanlistId = _state.Session?.ActiveBanlistId };
			ExecuteSearch(resetScroll: true);
			EmitSfx("button");
		},
		QuickSearchArchetype: archetypeName =>
		{
			_state.RelatedModeActive = false;
			_state.CatalogTab = 0;
			_state.SearchText = $"@{archetypeName}";
			_state.MobileActiveTab = 1;
			ExecuteSearch(resetScroll: true);
			EmitSfx("button");
			_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.6", ("archetype_name", archetypeName)));
		},
		SwitchCatalogTab: tabIdx =>
		{
			// 当前标签的向上箭头只做回顶，保留输入和筛选并跳过全库检索。
			if (tabIdx == _state.CatalogTab && !_state.RelatedModeActive && _state.CatalogScroll.ScrollY > 0f)
			{
				_state.CatalogScroll.ResetScroll();
				_artLoader?.ClearPendingQueue();
				EmitSfx("button");
				return;
			}
			_state.RelatedModeActive = false;
			_state.CatalogTab = Math.Clamp(tabIdx, 0, 2);
			_state.CatalogScroll.ResetScroll();
			if (_state.CatalogTab is 0 or 1)
				ExecuteSearch(resetScroll: true);
			EmitSfx("button");
		},
		ToggleBookmark: (code, listName) =>
		{
			DuelBackendService? svc = _bridge?.Service;
			if (svc is null || code <= 0) return;
			(bool added, string targetList) = svc.Bookmarks.ToggleCard(code, listName);
			RefreshBookmarksState();
			if (_state.CatalogTab == 1)
				ExecuteSearch(resetScroll: false);
			EmitSfx("button");
			_state.ShowToast(added ? ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.7", ("target_list", targetList)) : ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.8", ("target_list", targetList)));
		},
		SelectBookmarkList: listName =>
		{
			DuelBackendService? svc = _bridge?.Service;
			if (svc is null) return;
			svc.Bookmarks.ActiveListName = listName;
			RefreshBookmarksState();
			ExecuteSearch(resetScroll: true);
			EmitSfx("button");
		},
		CreateBookmarkList: CreateBookmarkListImpl,
		DeleteBookmarkList: listName =>
		{
			DuelBackendService? svc = _bridge?.Service;
			if (svc is null) return;
			(bool ok, string msg) = svc.Bookmarks.DeleteList(listName);
			RefreshBookmarksState();
			if (ok && _state.CatalogTab == 1)
				ExecuteSearch(resetScroll: true);
			EmitSfx("button");
			_state.ShowToast(msg, isError: !ok);
		},
		ShowRelatedCards: code =>
		{
			DuelBackendService? svc = _bridge?.Service;
			if (svc is null || code <= 0) return;
			IReadOnlyList<RelatedCardEntry> related = svc.RelatedCards.FindRelatedCards(code);
			string anchorName = svc.NamedCards.TryGetCard(code, out NamedCard? nc) ? nc.Name : $"#{code}";
			_state.RelatedModeActive = true;
			_state.RelatedAnchorCode = code;
			_state.RelatedAnchorName = anchorName;
			_state.RelatedEntries = related;
			_state.MobileActiveTab = 1;
			_state.CatalogScroll.ResetScroll();
			EmitSfx("button");
			_state.ShowToast(related.Count > 0 ? ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.9", ("anchor_name", anchorName), ("count", related.Count)) : ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.10", ("anchor_name", anchorName)));
		},
		ExitRelatedCards: () =>
		{
			_state.RelatedModeActive = false;
			_state.CatalogScroll.ResetScroll();
			EmitSfx("button");
		},
		TogglePickupCard: code =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.TogglePickupCard(code);
			EmitSfx("button");
			_state.ShowToast(r.Message, isError: !r.Success);
		},
		OpenTestHandModal: OpenTestHandModalImpl,
		RedrawTestHand: RedrawTestHandImpl,
		LaunchSolitaireHandTest: launch_solitaire_hand_test,
		CopyYdkeToClipboard: () =>
		{
			if (_state.Session is null) return;
			string ydke = _state.Session.ExportYdke();
			DisplayServer.ClipboardSet(ydke);
			EmitSfx("button");
			_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.11"));
		},
		CopyYdkToClipboard: () =>
		{
			if (_state.Session is null) return;
			string ydk = export_deck_text();
			DisplayServer.ClipboardSet(ydk);
			EmitSfx("button");
			_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.12"));
		},
		ImportDeckText: import_deck_text,
		AdjustUiFontScale: delta =>
		{
			float next = Math.Clamp(UiFontScale + delta, 0.85f, MaxAccessibleFontScale);
			UiFontScale = next;
			_bridge?.set_ui_font_scale(next);
			EmitSfx("button");
			_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.13", ("round", $"{MathF.Round(next * 100f):0}")));
		},
		RequestExit: HandleExitRequest,
		ConfirmExit: ConfirmExit,
		GetCosmeticsCatalog: () => _bridge?.Service?.Cosmetics,
		OpenCosmetics: () =>
		{
			if (_state.Session is null || !_state.Session.IsEditable) return;
			_state.CosmeticsScroll.ResetScroll();
			_state.CosmeticsModalOpen = true;
			EmitSfx("button");
		},
		ApplyCosmetics: (caseId, protId, fieldId, mateId) =>
		{
			if (_state.Session is null) return;
			DeckMutationResult r = _state.Session.SetCosmetics(caseId, protId, fieldId, mateId);
			EmitSfx("button");
			_state.ShowToast(r.Message, isError: !r.Success);
		},
		QuickSwapSideCard: QuickSwapSideCardImpl,
		ResetSideChanges: () =>
		{
			if (_state.SideSession is null) return;
			_state.SideSession.ResetToOriginal();
			RefreshSessionMetrics();
			EmitSfx("shuffle");
			_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.14"));
		},
		ConfirmSideChanges: ConfirmSideChangesImpl,
		ResolveGenesysPoints: (code, alias) =>
			_bridge?.Service?.Banlists.TryGetGenesysPoints(code, alias, out int pts) == true ? pts : 0,
		SaveCardImage: (card, artTexId, artAspect, exportComposite) =>
		{
			var spec = new CyberProceduralCardRenderer.CardRenderSpec(
				Code: card.Id,
				Alias: card.Alias,
				Name: card.Name,
				Description: card.Description,
				CardType: card.Type,
				Attribute: card.Attribute,
				Race: card.Race,
				Level: card.Level,
				Attack: card.Attack,
				Defense: card.Defense,
				LinkMarker: card.LinkMarker,
				LScale: card.LScale,
				RScale: card.RScale,
				Ot: card.Ot,
				ArtTextureId: artTexId,
				ArtAspect: artAspect);
			CyberProceduralCardRenderer.RequestSaveCardImage(
				this,
				_bridge?.Service?.Mount,
				_bridge?.Workspace?.SavesRoot ?? "",
				in spec,
				exportComposite,
				(ok, msg) =>
				{
					EmitSfx(ok ? "button" : "cancel");
					_state.ShowToast(msg, isError: !ok, duration: 3.4f);
				});
		},
		ResolveCardRarity: code => _bridge?.Service?.Rarities.GetRarity(code) ?? CardFoilRarity.Normal,
		ToggleCardRarity: (code, targetRarity) =>
		{
			if (_bridge?.Service is null) return;
			CardFoilRarity next = _bridge.Service.Rarities.ToggleRarity(code, targetRarity);
			EmitSfx("button");
			string label = next switch
			{
				CardFoilRarity.Shine => ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.label"),
				CardFoilRarity.Royal => ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.label.2"),
				CardFoilRarity.Gold => ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.label.3"),
				CardFoilRarity.Millennium => ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.label.4"),
				_ => ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.label.5"),
			};
			_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.callbacks.15", ("label", label)), duration: 2.0f);
		},
		ToggleOwnedOnlyFilter: () =>
		{
			if (!_state.IsStoryOwnedPoolMode) return;
			_state.FilterOwnedOnly = !_state.FilterOwnedOnly;
			ExecuteSearch(resetScroll: true);
			EmitSfx("button");
			_state.ShowToast(_state.FilterOwnedOnly ? ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.16") : ViewText.Get("ui.hosts.deck_editor_ego_ui.callbacks.17"), duration: 2.2f);
		});

	private void QuickSwapSideCardImpl(DeckZoneKind fromZone, int fromIndex)
	{
		DeckMutationResult? r = _state.IsChangeSideMode
			? _state.SideSession?.TryQuickSwap(fromZone, fromIndex)
			: _state.Session?.TryMoveCard(fromZone, fromIndex, fromZone == DeckZoneKind.Side ? DeckZoneKind.Main : DeckZoneKind.Side);
		if (r is null) return;
		if (r.Success) { RefreshSessionMetrics(); FocusCard((int)r.AffectedZone, r.AffectedIndex); EmitSfx("carddrop"); }
		else if (!string.IsNullOrWhiteSpace(r.Message)) _state.ShowToast(r.Message, isError: true);
	}

	private void ConfirmSideChangesImpl()
	{
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null || _state.SideSession is null) return;
		SideChangeValidation val = _state.SideSession.Validate();
		if (!val.IsValid)
		{
			_state.ShowToast(val.Message, isError: true, duration: 3.2f);
			return;
		}
		(bool ok, string msg) = svc.SubmitSideDeckChange(_state.SideSession.ToYdkDeckData());
		if (!ok)
		{
			_state.ShowToast(msg, isError: true, duration: 3.2f);
			return;
		}
		_state.IsChangeSideMode = false;
		_state.SideSession = null;
		_state.OpponentExposedCards = [];
		close_editor_immediate();
		EmitSfx("button");
		EmitSignal(SignalName.ChangeSideConfirmed);
	}

	private void OpenDeckManagerModal()
	{
		if (_state.Session is { IsEditable: true, IsDirty: true })
		{
			_state.PendingReturnToHubAfterSave = true;
			_state.PendingStartDuelAfterExit = false;
			_state.UnsavedExitConfirmOpen = true;
			return;
		}
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (ws is null) return;
		_state.AllDecks = ws.ListAllDecks();
		_state.LocalGroups = ws.ListLocalGroups();
		_state.BatchSelectedIds.Clear();
		_state.DeckModalOpen = true;
		string initId = _state.Session?.DeckId ?? (_state.AllDecks.FirstOrDefault()?.Id ?? "");
		if (!string.IsNullOrEmpty(initId))
			LoadDeckPreview(initId);
		EmitSfx("button");
	}

	private void LoadDeckPreview(string deckId)
	{
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (ws is null || string.IsNullOrWhiteSpace(deckId)) return;
		_state.DeckPreviewId = deckId;
		_state.DeckPreview = ws.QuickLoadDeckPreview(deckId);
		_state.DeckPreviewScroll.ResetScroll();
		QueueRedraw();
	}

	private void CreateBookmarkListImpl(string name, int initialCardCode)
	{
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null) return;
		(bool ok, string msg) = svc.Bookmarks.CreateList(name, initialCardCode);
		RefreshBookmarksState();
		if (ok && _state.CatalogTab == 1)
			ExecuteSearch(resetScroll: true);
		EmitSfx("button");
		_state.ShowToast(msg, isError: !ok);
	}

	private void OpenTestHandModalImpl()
	{
		DuelBackendService? svc = _bridge?.Service;
		if (svc is null || _state.Session is null) return;
		_state.Analytics = DeckAnalyticsService.AnalyzeDeck(_state.Session, svc.NamedCards, svc.Setcodes, svc.CardCategories);
		// 清理已经不在当前主卡组里的自定义勾选卡密
		var mainSet = new HashSet<int>(_state.Session.Main);
		_state.CustomOddsCodes.RemoveWhere(c => !mainSet.Contains(c));
		RedrawTestHandImpl();
		_state.OddsListScroll.ResetScroll();
		_state.TestHandModalOpen = true;
	}

	private void RedrawTestHandImpl()
	{
		if (_state.Session is null) return;
		_state.TestHandOrder = DeckAnalyticsService.DrawShuffledDeckOrder(_state.Session.Main);
		_state.TestHandDrawnCount = Math.Min(5, _state.TestHandOrder.Length);
		EmitSfx("shuffle");
		QueueRedraw();
	}

	public void launch_solitaire_hand_test(bool noShuffle, int startHand, bool goFirst)
	{
		if (_state.Session is null || _bridge is null || _state.IsChangeSideMode || !Visible) return;
		if (_state.Session.Main.Count < 5)
		{
			_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.launch_solitaire_hand_test_impl.true"), isError: true);
			return;
		}
		_bridge.StageSolitaireDeck(_state.Session.ToYdkDeckData());
		close_editor_immediate();
		EmitSignal(SignalName.StartSolitaireHandTestRequested, noShuffle, Math.Clamp(startHand, 1, 15), goFirst);
	}

	private void CreateNewDeck(string name, bool importFromClipboard)
	{
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (ws is null) return;
		string? clip = importFromClipboard ? DisplayServer.ClipboardGet() : null;
		if (importFromClipboard && !DeckWorkspaceService.TryParseAnyDeckText(clip ?? "", name, out _, out _, out string? error, _bridge?.Service?.EraContent))
		{
			_state.ShowToast(error ?? ViewText.Get("deck.workspace.import.invalid"), isError: true);
			return;
		}
		DeckEditSession created = ws.CreateNewDeck(
			name, "", _state.Session?.ActiveBanlistId, clip,
			ownedCardLimits: _state.IsStoryOwnedPoolMode ? _state.OwnedCardCounts : null);
		_state.NewDeckNameText = "";
		_state.CloseAllPopups();
		_state.Session = created;
		PersistActiveDeckSelection(created);
		RefreshSessionMetrics();
		RefreshDeckCatalog();
		EmitSfx("button");
		string suffix = created.Main.Count + created.Extra.Count + created.Side.Count > 0
			? ViewText.Format("ui.hosts.deck_editor_ego_ui.create_new_deck.suffix", ("count", created.Main.Count), ("count2", created.Extra.Count), ("count3", created.Side.Count))
			: "";
		string storyLabel = _state.IsStoryOwnedPoolMode ? ViewText.Get("deck.workspace.file.story_label") : "";
		_state.ShowToast(ViewText.Format("ui.hosts.deck_editor_ego_ui.create_new_deck",
			("value", storyLabel), ("deck_name", created.DeckName), ("suffix", suffix)));
	}

	private bool SaveCurrentDeck()
	{
		DuelBackendService? svc = _bridge?.Service;
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (svc is null || ws is null || _state.Session is null) return false;
		if (!_state.Session.IsEditable)
		{
			_state.ShowToast(ViewText.Get("ui.hosts.deck_editor_ego_ui.save_current_deck.true"), isError: true);
			return false;
		}
		(bool ok, string msg) = ws.SaveSession(_state.Session);
		_state.ShowToast(msg, isError: !ok);
		if (ok)
		{
			svc.Cosmetics.SaveDeckAppearance(_state.Session.DeckId, _state.Session.Metadata);
			PersistActiveDeckSelection(_state.Session);
			RefreshDeckCatalog();
			EmitSfx("button");
		}
		return ok;
	}

	private void SaveWithRename(string newName, string newGroup)
	{
		DuelBackendService? svc = _bridge?.Service;
		DeckWorkspaceService? ws = GetActiveDeckWorkspace();
		if (svc is null || ws is null || _state.Session is null) return;
		(bool ok, string msg) = ws.SaveSession(_state.Session, renameTo: newName, moveToGroup: newGroup);
		_state.ShowToast(msg, isError: !ok);
		if (ok)
		{
			_state.RenameModalOpen = false;
			svc.Cosmetics.SaveDeckAppearance(_state.Session.DeckId, _state.Session.Metadata);
			PersistActiveDeckSelection(_state.Session);
			RefreshDeckCatalog();
			EmitSfx("button");
		}
	}

	public string export_deck_text() => _state.Session?.ExportYdkText() ?? "";

	public void import_deck_text(string raw)
	{
		if (_state.Session is null || _state.IsChangeSideMode || !Visible) return;
		if (!_state.Session.IsEditable && GetActiveDeckWorkspace() is { } ws)
		{
			// 输入无效时不能创建本地副本或修改当前选择。
			if (!DeckWorkspaceService.TryParseAnyDeckText(raw, _state.Session.DeckName, out _, out _, out string? error, _bridge?.Service?.EraContent))
			{
				_state.ShowToast(error ?? "", isError: true);
				return;
			}
			_state.Session = ws.CloneToLocal(_state.Session);
			PersistActiveDeckSelection(_state.Session);
			RefreshDeckCatalog();
		}
		_state.Session.OwnedCardLimits = _state.IsStoryOwnedPoolMode ? _state.OwnedCardCounts : null;
		DeckMutationResult r = _state.Session.TryImportFromText(raw);
		if (r.Success)
		{
			_state.CloseAllPopups();
			_state.Drag.Cancel();
			_state.FocusZone = _state.FocusIndex = -1;
			_state.InspectorPinned = _state.RevealFocus = false;
			RefreshSessionMetrics();
			EmitSfx("shuffle");
			_state.ShowToast(r.Message);
			QueueRedraw();
		}
		else
		{
			_state.ShowToast(r.Message, isError: true);
		}
	}

	private void ConfirmExit(bool saveFirst, bool startDuelAfter)
	{
		bool toHub = _state.PendingReturnToHubAfterSave;
		_state.PendingReturnToHubAfterSave = false;
		if (saveFirst && !SaveCurrentDeck()) return;
		if (toHub)
		{
			if (!saveFirst) EnsureSessionLoaded(_state.Session?.DeckId, forceReload: true);
			OpenDeckManagerModal();
			return;
		}
		FinishExit(startDuelAfter);
	}

	private void HandleExitRequest(bool startDuelAfter)
	{
		_state.PendingReturnToHubAfterSave = false;
		if (_state.Session is { IsEditable: true, IsDirty: true })
		{
			_state.PendingStartDuelAfterExit = startDuelAfter;
			_state.UnsavedExitConfirmOpen = true;
			return;
		}
		FinishExit(startDuelAfter);
	}

	private void FinishExit(bool startDuelAfter)
	{
		string activeDeckId = _state.Session?.DeckId ?? "";
		if (_state.Session is { } current && !string.IsNullOrWhiteSpace(activeDeckId))
			PersistActiveDeckSelection(current);

		close_editor_immediate();
		if (startDuelAfter && !string.IsNullOrWhiteSpace(activeDeckId))
			EmitSignal(SignalName.StartDuelWithDeckRequested, activeDeckId);
		else
			EmitSignal(SignalName.CloseRequested);
	}

	private void EmitSfx(string key)
	{
		if (!Engine.IsEditorHint())
			EmitSignal(SignalName.PlaySfxRequested, key);
	}
}
