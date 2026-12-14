using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器前端视图状态容器（仅持有 UI 展示/滚动/弹窗/草稿输入、收藏/历史标签、相关卡与试手分析视图态；所有规则与持久化在纯 C# 后端）。
/// </summary>
public sealed class DeckEditorState
{
	public const int MaxInspectHistory = 300;
	public const int MaxCardHistoryMru = 120;

	// Backend snapshots
	public DeckEditSession? Session;
	public IReadOnlyList<DeckListItem> AllDecks = [];
	public IReadOnlyList<string> LocalGroups = [];
	public IReadOnlyList<BanlistSummary> Banlists = [];
	public DeckBreakdownStats Breakdown = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
	public IReadOnlyDictionary<int, int> CopyCounts = new Dictionary<int, int>();
	public int CopiesOf(int code) => Session is null ? 0 : CopyCounts.GetValueOrDefault(Session.GetCanonicalRuleCode(code));
	public DeckValidationSummary Validation = new(true, [], []);
	public CardSearchQuery Query = new();
	public CardSearchResult SearchResult = new(0, []);

	// P1: 3-Tab Right Catalog (0 = 卡池, 1 = 收藏, 2 = 历史) & Bookmarks
	public int CatalogTab;
	public IReadOnlyList<(string Name, int Count)> BookmarkLists = [];
	public string ActiveBookmarkListName = CardBookmarkStore.DefaultListName;
	public readonly List<int> CardHistoryMru = new(128);

	// P1: Related Cards Mode (MDPro3-style RelatedArea banner)
	public bool RelatedModeActive;
	public int RelatedAnchorCode;
	public string RelatedAnchorName = "";
	public IReadOnlyList<RelatedCardEntry> RelatedEntries = [];

	// P1: CardInfoType 3-Mode Thumbnail Overlay (0 = 简洁, 1 = 详情角标, 2 = 卡池OT)
	public int CardInfoMode;

	// Story Mode Owned-Card-Pool Deck Building State (inactive in Free Mode & Main Lobby)
	public bool IsStoryOwnedPoolMode;
	public bool FilterOwnedOnly;
	public IReadOnlyDictionary<int, int>? OwnedCardCounts;
	public HashSet<int>? OwnedCardCodeSet;

	// Scroll, Drag & FLIP Animator states
	public readonly EgoVirtualGridState CatalogScroll = new();
	public int CatalogFirstVisible;
	public EgoRect CatalogTabRect;
	public readonly EgoVirtualGridState DeckModalScroll = new();
	public readonly EgoClampedScrollState DeckPreviewScroll = new();
	public readonly EgoClampedScrollState InspectorDescScroll = new();
	public readonly EgoClampedScrollState FilterDrawerScroll = new();
	public readonly EgoClampedScrollState MobileDeckScroll = new();
	public readonly EgoVirtualGridState OddsListScroll = new();
	public readonly EgoClampedScrollState AnalyticsScroll = new();
	public readonly EgoClampedScrollState SideRefScroll = new();
	public readonly EgoClampedScrollState CosmeticsScroll = new();
	public readonly EgoClampedScrollState CardExpandDescScroll = new();
	public readonly EgoDeckDragState Drag = new();
	public readonly DeckFlipAnimator FlipAnimator = new();

	// P2: Match Bo3 ChangeSide Mode + sideReference Opponent Intel
	public bool IsChangeSideMode;
	public SideDeckChangeSession? SideSession;
	public SideChangeValidation SideValidation = new(true, 0, 0, 0, true, "");
	public SideChangeDiffSummary? SideDiff;
	public float SideRemainingSeconds = 120f;
	public int SideTotalSeconds = 120;
	public IReadOnlyList<(int Code, string SourceNote)> OpponentExposedCards = [];

	// P2: CardExpand HD Lightbox, Deck Cosmetics Modal & Keyboard/Gamepad Focus
	public bool CardExpandOpen;
	public bool CardExpandCompositeMode = true;
	public bool CosmeticsModalOpen;
	public int FocusZone = -1; // -1 = none, 0 = Main, 1 = Extra, 2 = Side
	public readonly int[] ZoneColumns = [10, 10, 10];
	public bool CompactLayout;
	public bool RevealFocus;
	public bool InspectorPinned;
	public EgoVec2 PreviousPointer = new(-9999f, -9999f);
	public bool PreviewUnderPointer;
	public bool ShiftRightClick;
	public bool SuppressRightClick;
	public int FocusIndex = -1;

	// Card inspection + 300-entry history (YGOPro2 pre_/next_)
	public int InspectedCardCode;
	public readonly List<int> InspectHistory = new(64);
	public int InspectHistoryIndex = -1;

	// Safe area insets
	public float SafeLeft;
	public float SafeTop;
	public float SafeRight;
	public float SafeBottom;

	// Responsive / Mobile state
	public int MobileActiveTab; // 0 = Deck, 1 = Catalog
	public bool MobileActionSheetOpen
	{
		get;
		set
		{
			// 切到新卡片时收起上一操作的提示，避免覆盖窄屏卡片标题。
			if (value && !field) ToastTimer = 0f;
			field = value;
		}
	}
	public DeckZoneKind MobileSheetSourceZone = DeckZoneKind.Main;
	public int MobileSheetSourceIndex = -1;
	public bool MobileSheetFromCatalog = true;

	// Popups, Drawers & Master-Style Fullscreen Hub
	public bool DeckHubOpen;
	public string DeckMenuTargetId = "";
	public bool DeckVisualPreviewOpen;
	public bool NewDeckPromptOpen;
	private bool _submenuOpen;
	public bool SubmenuOpen
	{
		get => _submenuOpen;
		set
		{
			if (value && !_submenuOpen) SubmenuScroll.ResetScroll();
			_submenuOpen = value;
		}
	}
	public readonly EgoClampedScrollState SubmenuScroll = new();
	public bool FilterDrawerOpen;
	internal DeckBanlistBrowserState? BanlistBrowser { get; private set; }
	public bool BanlistDropdownOpen
	{
		get => BanlistBrowser is not null;
		set
		{
			if (value) BanlistBrowser ??= new();
			else BanlistBrowser = null;
		}
	}
	private bool _sortDropdownOpen;
	public bool SortDropdownOpen
	{
		get => _sortDropdownOpen;
		set
		{
			if (value && !_sortDropdownOpen) SortScroll.ResetScroll();
			_sortDropdownOpen = value;
		}
	}
	public readonly EgoClampedScrollState SortScroll = new();
	public bool DeckModalOpen
	{
		get => DeckHubOpen;
		set => DeckHubOpen = value;
	}
	public string DeckModalFilter = "all"; // all | local | external | builtin
	public string DeckGroupFilter = "";    // "" = all local groups, else specific folder
	public string DeckPreviewId = "";
	public DeckPreviewData? DeckPreview;
	public bool BatchSelectMode;
	public readonly HashSet<string> BatchSelectedIds = new(StringComparer.OrdinalIgnoreCase);
	public bool RenameModalOpen;
	public bool YdkeModalOpen;
	public bool ClearConfirmOpen;
	public bool UnsavedExitConfirmOpen;
	public bool PendingStartDuelAfterExit;
	public bool PendingReturnToHubAfterSave;
	public bool BookmarkAssignOpen;
	public int BookmarkAssignCardCode;

	// P1: Dual-Mode Test Hand & Hypergeometric Analytics Modal
	public bool TestHandModalOpen;
	public int TestHandTab; // 0 = 起手试手 & 单人展开, 1 = 超几何概率 & 曲线
	public DeckAnalyticsReport? Analytics;
	public int[] TestHandOrder = [];
	public int TestHandDrawnCount = 5;
	public readonly HashSet<int> CustomOddsCodes = [];
	public bool SolitaireNoShuffle;
	public int SolitaireStartHand = 5;
	public bool SolitaireGoFirst = true;

	// Native LineEdit text buffers & layout rects
	public string SearchText = "";
	public string LevelMinText = "";
	public string LevelMaxText = "";
	public string ScaleMinText = "";
	public string ScaleMaxText = "";
	public string AtkMinText = "";
	public string AtkMaxText = "";
	public string DefMinText = "";
	public string DefMaxText = "";
	public string RenameNameText = "";
	public string RenameGroupText = "";
	public string NewDeckNameText = "";
	public string DeckSearchText = "";
	public string BatchMoveGroupText = "";
	public string NewBookmarkListText = "";
	public string YdkeInputText = "";

	public bool RequestFocusSearch;
	public bool RequestFocusRename;
	public bool RequestFocusYdke;

	public EgoRect SearchBoxRect;
	internal int LevelMinNode = -1;
	internal int LevelMaxNode = -1;
	internal int ScaleMinNode = -1;
	internal int ScaleMaxNode = -1;
	internal int AtkMinNode = -1;
	internal int AtkMaxNode = -1;
	internal int DefMinNode = -1;
	internal int DefMaxNode = -1;
	public EgoRect RenameNameRect;
	public EgoRect RenameGroupRect;
	public EgoRect NewDeckNameRect;
	public EgoRect DeckSearchRect;
	public EgoRect BatchMoveGroupRect;
	public EgoRect NewBookmarkListRect;
	public EgoRect YdkeInputRect;

	// Anchor rects for dropdown popups
	public EgoRect BanlistButtonRect;
	public EgoRect SortButtonRect;

	// Toast feedback
	public string ToastText = "";
	public bool ToastIsError;
	public float ToastTimer;

	public bool HasAnyModalOpen =>
		DeckHubOpen || SubmenuOpen || !string.IsNullOrEmpty(DeckMenuTargetId) || DeckVisualPreviewOpen ||
		NewDeckPromptOpen || FilterDrawerOpen || BanlistDropdownOpen || SortDropdownOpen || RenameModalOpen || YdkeModalOpen ||
		ClearConfirmOpen || UnsavedExitConfirmOpen || MobileActionSheetOpen ||
		TestHandModalOpen || BookmarkAssignOpen || CardExpandOpen || CosmeticsModalOpen;

	public bool HasDeckHubChildOverlayOpen =>
		!string.IsNullOrEmpty(DeckMenuTargetId) || DeckVisualPreviewOpen || NewDeckPromptOpen ||
		CosmeticsModalOpen || YdkeModalOpen || ClearConfirmOpen || RenameModalOpen || UnsavedExitConfirmOpen;

	public void ResetLineEditRects()
	{
		SearchBoxRect = EgoRect.Empty;
		if (BanlistBrowser is { } banlist) banlist.SearchNode = -1;
		LevelMinNode = -1;
		LevelMaxNode = -1;
		ScaleMinNode = -1;
		ScaleMaxNode = -1;
		AtkMinNode = -1;
		AtkMaxNode = -1;
		DefMinNode = -1;
		DefMaxNode = -1;
		RenameNameRect = EgoRect.Empty;
		RenameGroupRect = EgoRect.Empty;
		NewDeckNameRect = EgoRect.Empty;
		DeckSearchRect = EgoRect.Empty;
		BatchMoveGroupRect = EgoRect.Empty;
		NewBookmarkListRect = EgoRect.Empty;
		YdkeInputRect = EgoRect.Empty;
	}

	public void CloseAllPopups(bool includeHub = true)
	{
		if (includeHub)
			DeckHubOpen = false;
		DeckMenuTargetId = "";
		DeckVisualPreviewOpen = false;
		NewDeckPromptOpen = false;
		SubmenuOpen = false;
		FilterDrawerOpen = false;
		BanlistDropdownOpen = false;
		SortDropdownOpen = false;
		RenameModalOpen = false;
		YdkeModalOpen = false;
		ClearConfirmOpen = false;
		UnsavedExitConfirmOpen = false;
		PendingReturnToHubAfterSave = false;
		PendingStartDuelAfterExit = false;
		MobileActionSheetOpen = false;
		TestHandModalOpen = false;
		BookmarkAssignOpen = false;
		CardExpandOpen = false;
		CosmeticsModalOpen = false;
	}

	public void ShowToast(string text, bool isError = false, float duration = 2.4f)
	{
		if (string.IsNullOrWhiteSpace(text))
			return;
		ToastText = text;
		ToastIsError = isError;
		ToastTimer = duration;
	}

	public void TickTimers(float dt)
	{
		if (ToastTimer > 0f)
			ToastTimer = MathF.Max(0f, ToastTimer - dt);
		if (IsChangeSideMode && SideRemainingSeconds > 0f)
			SideRemainingSeconds = MathF.Max(0f, SideRemainingSeconds - dt);
	}

	public void RecordCardHistory(int code)
	{
		if (code <= 0)
			return;
		int existing = CardHistoryMru.IndexOf(code);
		if (existing == 0)
			return;
		if (existing > 0)
			CardHistoryMru.RemoveAt(existing);
		CardHistoryMru.Insert(0, code);
		if (CardHistoryMru.Count > MaxCardHistoryMru)
			CardHistoryMru.RemoveAt(CardHistoryMru.Count - 1);
	}

	// 快捷增删后，移向左栏的途中经过其他卡片不改变操作对象。最近浏览页也不能在原位重排。
	public void PinCard(int code)
	{
		if (code <= 0) return;
		InspectCard(code, recordRecent: false);
		if (CatalogTab != 2) RecordCardHistory(code);
		InspectorPinned = true;
	}

	public void InspectCard(int code, bool pushHistory = true, bool recordRecent = true)
	{
		if (code <= 0)
			return;
		InspectorPinned = false;
		if (InspectedCardCode == code)
			return;

		InspectedCardCode = code;
		InspectorDescScroll.ResetScroll();
		if (recordRecent) RecordCardHistory(code);

		if (!pushHistory)
			return;

		if (InspectHistoryIndex >= 0 && InspectHistoryIndex < InspectHistory.Count - 1)
			InspectHistory.RemoveRange(InspectHistoryIndex + 1, InspectHistory.Count - 1 - InspectHistoryIndex);

		if (InspectHistory.Count == 0 || InspectHistory[^1] != code)
		{
			InspectHistory.Add(code);
			if (InspectHistory.Count > MaxInspectHistory)
				InspectHistory.RemoveAt(0);
		}
		InspectHistoryIndex = InspectHistory.Count - 1;
	}

	public bool CanHistoryBack => InspectHistoryIndex > 0;
	public bool CanHistoryForward => InspectHistoryIndex >= 0 && InspectHistoryIndex < InspectHistory.Count - 1;

	public void HistoryBack()
	{
		if (!CanHistoryBack) return;
		InspectHistoryIndex--;
		InspectCard(InspectHistory[InspectHistoryIndex], pushHistory: false);
	}

	public void HistoryForward()
	{
		if (!CanHistoryForward) return;
		InspectHistoryIndex++;
		InspectCard(InspectHistory[InspectHistoryIndex], pushHistory: false);
	}

	public string GetCardInfoModeLabel() => CardInfoMode switch
	{
		1 => ViewText.Get("ui.deck.deck_editor_state.card_info_mode_label"),
		2 => ViewText.Get("ui.deck.deck_editor_state.card_info_mode_label.2"),
		_ => ViewText.Get("ui.deck.deck_editor_state.card_info_mode_label.3"),
	};
}
