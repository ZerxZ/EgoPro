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
	public readonly EgoVirtualGridState DeckModalScroll = new();
	public readonly EgoClampedScrollState DeckPreviewScroll = new();
	public readonly EgoClampedScrollState BanlistDropdownScroll = new();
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
	public int FocusZone = -1; // -1 = none, 0 = Main, 1 = Extra, 2 = Side, 3 = Catalog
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
	public bool MobileActionSheetOpen;
	public DeckZoneKind MobileSheetSourceZone = DeckZoneKind.Main;
	public int MobileSheetSourceIndex = -1;
	public bool MobileSheetFromCatalog = true;

	// Popups, Drawers & Master-Style Fullscreen Hub
	public bool DeckHubOpen;
	public string DeckMenuTargetId = "";
	public bool DeckVisualPreviewOpen;
	public bool NewDeckPromptOpen;
	public bool SubmenuOpen;
	public bool FilterDrawerOpen;
	public bool BanlistDropdownOpen;
	public bool SortDropdownOpen;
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
	public EgoRect LevelMinRect;
	public EgoRect LevelMaxRect;
	public EgoRect ScaleMinRect;
	public EgoRect ScaleMaxRect;
	public EgoRect AtkMinRect;
	public EgoRect AtkMaxRect;
	public EgoRect DefMinRect;
	public EgoRect DefMaxRect;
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
		NewDeckPromptOpen || FilterDrawerOpen || SortDropdownOpen || RenameModalOpen || YdkeModalOpen ||
		ClearConfirmOpen || UnsavedExitConfirmOpen || MobileActionSheetOpen ||
		TestHandModalOpen || BookmarkAssignOpen || CardExpandOpen || CosmeticsModalOpen;

	public bool HasDeckHubChildOverlayOpen =>
		!string.IsNullOrEmpty(DeckMenuTargetId) || DeckVisualPreviewOpen || NewDeckPromptOpen ||
		CosmeticsModalOpen || YdkeModalOpen || ClearConfirmOpen || RenameModalOpen;

	public void ResetLineEditRects()
	{
		SearchBoxRect = EgoRect.Empty;
		LevelMinRect = EgoRect.Empty;
		LevelMaxRect = EgoRect.Empty;
		ScaleMinRect = EgoRect.Empty;
		ScaleMaxRect = EgoRect.Empty;
		AtkMinRect = EgoRect.Empty;
		AtkMaxRect = EgoRect.Empty;
		DefMinRect = EgoRect.Empty;
		DefMaxRect = EgoRect.Empty;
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

	public void InspectCard(int code, bool pushHistory = true)
	{
		if (code <= 0)
			return;
		if (InspectedCardCode == code)
			return;

		InspectedCardCode = code;
		InspectorDescScroll.ResetScroll();
		RecordCardHistory(code);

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
		1 => "角标:详情",
		2 => "角标:卡池",
		_ => "角标:简洁",
	};
}
