using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

public enum LobbyOverlayKind : byte
{
	None = 0,
	Submenu = 1,
	NoticeDialog = 2,
	DeckPicker = 3,
	SoloNodeDrawer = 4,
	FeaturedCardLightbox = 5,
	DeleteSaveConfirm = 6,
}

public enum LobbyScreen
{
	Title = 0,
	Home = 1,
	DuelModeHub = 2,
	MissionBoard = 3,
	SoloHub = 4,
	SoloGateList = 5,
	SoloGateDetail = 6,
	FeaturedCards = 7,
	Credits = 8,
	SpineGallery = 9,
	WorldEntry = 10,
	WorldNewGame = 11,
	WorldLoadGame = 12,
	CgGallery = 13,
}

/// <summary>
/// EgoPro 主界面 / 大厅视图状态容器（纯视图状态；所有卡库、卡组与规则真源由纯 C# 后端提供）。
/// </summary>
public sealed class MainLobbyState
{
	public sealed record SoloNodeItem(
		string Id,
		string KindLabel,     // "剧情" | "练习" | "决斗"
		string NodeKind,      // "story" | "practice" | "duel"
		string Glyph,
		int DifficultyStars,
		string Title,
		string Summary,
		string RewardLabel,
		bool Completed);

	public sealed record SoloGateItem(
		string Id,
		string Title,
		string CategoryTag,
		string ShortSubtitle,
		string Overview,
		EgoColor AccentTop,
		EgoColor AccentBot,
		int CoverCardCode,
		string PlayerDeckId,
		string BotDeckId,
		int[] FeaturedCardCodes,
		bool IsExternalEraScript,
		bool HasNewAlert,
		IReadOnlyList<SoloNodeItem> Nodes,
		string ModeKey = "single_1v1");

	public sealed class MissionItem
	{
		public required string Id;
		public required string Category; // "daily" | "milestone" | "deck" | "guide"
		public required string Title;
		public int Current;
		public int Target;
		public required string RewardGlyph;
		public required string RewardText;
		public required string RightMeta;
		public bool Claimed;

		public bool IsCompleted => Current >= Target && Target > 0;
		public bool IsClaimable => IsCompleted && !Claimed;
	}

	public LobbyScreen CurrentScreen = LobbyScreen.Title;
	public readonly Stack<LobbyScreen> History = new();
	public readonly Stack<EgoId> HistoryReturnFocus = new();
	public readonly EgoScreenStack<LobbyOverlayKind> OverlayStack = new(initialCapacity: 8, baseZIndex: 310, zStep: 10);
	public EgoId LastCapturedFocusId;

	// Safe Area Insets
	public float SafeLeft;
	public float SafeTop;
	public float SafeRight;
	public float SafeBottom;

	// Visual Animation Clocks
	public float PulseClock;
	public float CarouselTimer;
	public int CarouselIndex;
	public string[] LobbyPortraits = [];
	public bool CanChoosePortraits;
	public readonly EgoClampedScrollState SubmenuScroll = new();

	// Player & Catalog Snapshot (Synced from BackendBridge)
	public string PlayerName = EraGenderRules.DefaultPlayerName;
	public string PlayerGenderLabel = "男性";
	public ulong PlayerAvatarTexId;
	public int TotalCardCount;
	public bool HasExternalData;
	public string ExternalClientKind = "内置原创星光卡包";
	public bool HasExternalEraScript;
	public int LoadedScriptsCount;
	public int ModsCount;
	public bool DeveloperMode;
	public string OcgEngine = "native";
	public int TurnTimerSeconds;
	public string LauncherNotice = EraGenderRules.LauncherComplianceNotice;

	// Decks (shared model with DuelHudState.DeckItem)
	public readonly List<DuelHudState.DeckItem> PlayerDecks = [];
	public readonly List<DuelHudState.DeckItem> BotDecks = [];
	public int SelectedPlayerDeckIdx;
	public int SelectedPartnerDeckIdx;
	public int SelectedBotDeckIdx;
	public int SelectedOpp2DeckIdx;

	// Duel Mode Hub (Image 4): 0=1v1, 1=Match Bo3, 2=2v2 Tag, 3=AI Spectate
	public int SelectedDuelModeIdx;
	public bool SubmenuOpen;
	public bool NoticeDialogOpen;
	public string NoticeDialogTitle = "";
	public string NoticeDialogBody = "";

	// Embedded Visual Deck Picker (reuses identical 3D Deck Box Grid!)
	public string ActiveDeckPickerSeat = ""; // "" | "player" | "partner" | "bot1" | "bot2"
	public readonly EgoVirtualGridState DeckPickerScroll = new();
	public string DeckPickerFilter = "all";
	public string DeckPickerSearch = "";
	public EgoRect DeckPickerSearchRect;

	// Missions (Image 3 — hydrated from data/missions/missions.erc & LobbyProgressionService)
	public int MissionCategoryIdx; // 0=全部, 1=日常, 2=决斗里程碑, 3=构筑探索, 4=系统指引
	public readonly EgoClampedScrollState MissionScroll = new();
	public readonly List<MissionItem> Missions = [];

	// Solo Mode & EraScript Gates (Images 5–9)
	public readonly List<SoloGateItem> SoloGates = [];
	public int SelectedSoloGateIdx;
	public int LastPlayedSoloGateIdx;
	public int SelectedChapterNodeIdx;
	public bool SoloNodeDrawerOpen;
	public string SoloFilterTag = "all"; // "all" | "practice" | "erascript"
	public readonly EgoClampedScrollState SoloGateListScroll = new();
	public readonly EgoClampedScrollState SoloOverviewScroll = new();
	public readonly EgoClampedScrollState SoloChapterTrackScroll = new();

	// Featured Cards Screen (Image 9)
	public string FeaturedCardsTitle = "登场卡片";
	public readonly List<int> FeaturedCardCodes = [];
	public bool ShowDeckOwnedCount = true;
	public int InspectedFeaturedCardCode;
	public readonly EgoClampedScrollState FeaturedCardsScroll = new();
	public readonly EgoClampedScrollState FeaturedCardDetailScroll = new();

	// Open-Source Licenses, Reference Projects & Acknowledgments Screen
	public readonly CyberCreditsPanel.State CreditsPanel = new();
	public readonly EgoClampedScrollState CreditsScroll = new();

	// Interactive BYOD Spine Cut-In & Portrait Preview Gallery
	public readonly MainLobbySpineGalleryViews.GalleryState SpineGallery = new();

	// CG Appreciation Room & Event Illustration Gallery
	public readonly CgGalleryUiState CgGallery = new();
	public readonly CyberCgGalleryView.CustomDrawer CgGalleryDrawer = new();
	public CgGallerySnapshot? CgGallerySnapshot;

	// Two-Tier Unlimited Character -> Save Slot & Portrait Picker State
	public WorldSaveSlotCatalog? WorldSaveCatalog;
	public int NewGameStep; // 0=模式, 1=主角档案与立绘, 2=签约启程
	public EraWorldGameMode NewGameMode = EraWorldGameMode.Story;
	public string NewGamePlayerName = EraGenderRules.DefaultPlayerName;
	public EraGender NewGamePlayerGender = EraGenderRules.DefaultPlayerGender;
	public string NewGamePlayerPortraitId = PlayerPortraitCatalog.DefaultMalePortraitId;
	public string NewGamePortraitFilter = "male"; // "male" | "female" | "all" | "custom"
	public bool NewGameShowMoreGenders; // Default false -> Male / Female; toggle reveals Futanari / Genderless
	public readonly EgoClampedScrollState NewGamePortraitScroll = new();
	public readonly EgoClampedScrollState NewGameStarterDeckScroll = new();
	public string NewGameStarterDeckId = "builtin:astral_mecha";
	public bool NewGameAutoGenericKojo = true;
	public bool NewGameSafeStreamMode = true;
	public int NewGameTargetSlot = 1;
	public int NewGameSlotPageIndex;
	public EgoRect NewGameNameInputRect;
	public string SelectedSaveCharacterId = "";
	public int LoadSaveAreaTab; // 0 = 手动存档位置 (无限), 1 = 自动存档 (最多10个 · 每10分钟)
	public int LoadSavePageIndex;
	public int PendingDeleteWorldSaveSlotId;
	public bool PendingDeleteWorldSaveIsAuto;
	public string PendingDeleteWorldSaveCharacterId = "";
	public string PendingDeleteWorldSaveSummary = "";
	public string PendingDeleteWorldCharacterId = "";
	public string PendingDeleteWorldCharacterName = "";
	public readonly EgoClampedScrollState CharacterListScroll = new();
	public readonly EgoClampedScrollState WorldSaveListScroll = new();

	// Session telemetry (updates Missions organically)
	public int SessionDuelsPlayed;
	public int SessionPracticeRuns;
	public int SessionDeckEdits;

	public bool HasAnyModalOverlay =>
		SubmenuOpen || NoticeDialogOpen || PendingDeleteWorldSaveSlotId > 0 || !string.IsNullOrEmpty(PendingDeleteWorldCharacterId)
		|| !string.IsNullOrEmpty(ActiveDeckPickerSeat)
		|| InspectedFeaturedCardCode > 0 || CreditsPanel.HasModalOpen || OverlayStack.HasAnyOpen;

	/// <summary>Synchronizes legacy boolean/string modal fields with <see cref="OverlayStack"/> and records <see cref="LastCapturedFocusId"/> on open.</summary>
	public void SyncOverlayStackWithFocus(EgoId currentFocusId)
	{
		SyncSingleOverlay(LobbyOverlayKind.Submenu, SubmenuOpen, currentFocusId);
		SyncSingleOverlay(LobbyOverlayKind.NoticeDialog, NoticeDialogOpen, currentFocusId);
		SyncSingleOverlay(LobbyOverlayKind.DeckPicker, !string.IsNullOrEmpty(ActiveDeckPickerSeat), currentFocusId);
		SyncSingleOverlay(LobbyOverlayKind.SoloNodeDrawer, CurrentScreen == LobbyScreen.SoloGateDetail && SoloNodeDrawerOpen, currentFocusId);
		SyncSingleOverlay(LobbyOverlayKind.FeaturedCardLightbox, InspectedFeaturedCardCode > 0, currentFocusId);
		SyncSingleOverlay(LobbyOverlayKind.DeleteSaveConfirm, PendingDeleteWorldSaveSlotId > 0 || !string.IsNullOrEmpty(PendingDeleteWorldCharacterId), currentFocusId);

		if (!HasAnyModalOverlay && currentFocusId.IsValid)
			LastCapturedFocusId = currentFocusId;
	}

	private void SyncSingleOverlay(LobbyOverlayKind kind, bool shouldBeOpen, EgoId fallbackFocus)
	{
		bool isOpen = OverlayStack.IsOpen(kind);
		if (shouldBeOpen && !isOpen)
			OverlayStack.Push(kind, LastCapturedFocusId.IsValid ? LastCapturedFocusId : fallbackFocus);
		else if (!shouldBeOpen && isOpen)
			OverlayStack.Close(kind, snap: true);
	}

	public void NavigateTo(LobbyScreen next, EgoId returnFocusId = default)
	{
		if (CurrentScreen != next)
		{
			History.Push(CurrentScreen);
			HistoryReturnFocus.Push(returnFocusId.IsValid ? returnFocusId : LastCapturedFocusId);
			CurrentScreen = next;
		}
		SubmenuOpen = false;
		SoloNodeDrawerOpen = false;
		InspectedFeaturedCardCode = 0;
		CreditsPanel.CloseOverlayIfOpen();
		OverlayStack.Clear(snap: true);
		LastCapturedFocusId = default;
		if (next == LobbyScreen.MissionBoard)
			MarkMissionProgress("visit_mission", 1);
	}

	public bool NavigateBack() => NavigateBack(out _);

	public bool NavigateBack(out EgoId restoreFocusId)
	{
		restoreFocusId = default;
		if (!string.IsNullOrEmpty(PendingDeleteWorldCharacterId))
		{
			PendingDeleteWorldCharacterId = "";
			PendingDeleteWorldCharacterName = "";
			PopMatchingOverlayFocus(LobbyOverlayKind.DeleteSaveConfirm, out restoreFocusId);
			return true;
		}
		if (PendingDeleteWorldSaveSlotId > 0)
		{
			PendingDeleteWorldSaveSlotId = 0;
			PendingDeleteWorldSaveIsAuto = false;
			PendingDeleteWorldSaveCharacterId = "";
			PendingDeleteWorldSaveSummary = "";
			PopMatchingOverlayFocus(LobbyOverlayKind.DeleteSaveConfirm, out restoreFocusId);
			return true;
		}
		if (CreditsPanel.CloseOverlayIfOpen())
			return true;
		if (CurrentScreen == LobbyScreen.CgGallery && CgGallery.CloseViewerIfOpen())
			return true;
		if (InspectedFeaturedCardCode > 0)
		{
			InspectedFeaturedCardCode = 0;
			PopMatchingOverlayFocus(LobbyOverlayKind.FeaturedCardLightbox, out restoreFocusId);
			return true;
		}
		if (!string.IsNullOrEmpty(ActiveDeckPickerSeat))
		{
			ActiveDeckPickerSeat = "";
			PopMatchingOverlayFocus(LobbyOverlayKind.DeckPicker, out restoreFocusId);
			return true;
		}
		if (NoticeDialogOpen)
		{
			NoticeDialogOpen = false;
			PopMatchingOverlayFocus(LobbyOverlayKind.NoticeDialog, out restoreFocusId);
			return true;
		}
		if (SubmenuOpen)
		{
			SubmenuOpen = false;
			PopMatchingOverlayFocus(LobbyOverlayKind.Submenu, out restoreFocusId);
			return true;
		}
		if (CurrentScreen == LobbyScreen.SoloGateDetail && SoloNodeDrawerOpen)
		{
			SoloNodeDrawerOpen = false;
			PopMatchingOverlayFocus(LobbyOverlayKind.SoloNodeDrawer, out restoreFocusId);
			return true;
		}
		if (History.Count > 0)
		{
			CurrentScreen = History.Pop();
			restoreFocusId = HistoryReturnFocus.Count > 0 ? HistoryReturnFocus.Pop() : default;
			return true;
		}
		if (CurrentScreen != LobbyScreen.Home && CurrentScreen != LobbyScreen.Title)
		{
			CurrentScreen = LobbyScreen.Home;
			return true;
		}
		return false;
	}

	private void PopMatchingOverlayFocus(LobbyOverlayKind kind, out EgoId restoreFocusId)
	{
		restoreFocusId = default;
		if (OverlayStack.IsTop(kind))
		{
			OverlayStack.Pop(out restoreFocusId, snap: true);
			return;
		}
		ReadOnlySpan<EgoScreenStackEntry<LobbyOverlayKind>> entries = OverlayStack.Entries;
		for (int i = entries.Length - 1; i >= 0; i--)
		{
			if (entries[i].Screen == kind)
			{
				restoreFocusId = entries[i].ReturnFocusId;
				break;
			}
		}
		OverlayStack.Close(kind, snap: true);
	}

	public int CountOpenMissions() => Missions.Count(static m => !m.Claimed);
	public int CountClaimableMissions() => Missions.Count(static m => m.IsClaimable);

	public void MarkMissionProgress(string id, int newValue)
	{
		for (int i = 0; i < Missions.Count; i++)
		{
			if (Missions[i].Id == id)
			{
				Missions[i].Current = Math.Max(Missions[i].Current, newValue);
				break;
			}
		}
	}

	public void Tick(float dt, bool rotateBanner)
	{
		PulseClock += dt;
		if (rotateBanner && MainLobbyViews.HighlightCount > 1 && CurrentScreen == LobbyScreen.Home && !HasAnyModalOverlay)
		{
			CarouselTimer += dt;
			if (CarouselTimer >= 5.5f)
			{
				CarouselTimer = 0f;
				CarouselIndex = (CarouselIndex + 1) % MainLobbyViews.HighlightCount;
			}
		}
	}
}
