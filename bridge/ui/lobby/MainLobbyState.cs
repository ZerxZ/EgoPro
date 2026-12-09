using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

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
		IReadOnlyList<SoloNodeItem> Nodes);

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

	// Safe Area Insets
	public float SafeLeft;
	public float SafeTop;
	public float SafeRight;
	public float SafeBottom;

	// Visual Animation Clocks
	public float PulseClock;
	public float CarouselTimer;
	public int CarouselIndex;

	// Player & Catalog Snapshot (Synced from BackendBridge)
	public string PlayerName = "玩家";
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
	public string LauncherNotice = "仅供个人学习、技术研究与免费游玩，严禁用于任何商业用途 · 零第三方版权素材";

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

	// Missions (Image 3)
	public int MissionCategoryIdx; // 0=全部, 1=日常, 2=决斗里程碑, 3=构筑探索, 4=系统指引
	public readonly EgoClampedScrollState MissionScroll = new();
	public readonly List<MissionItem> Missions = CreateDefaultMissions();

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

	// eraOCG2-style World Entry / New Game Wizard / Multi-Slot Load State
	public WorldSaveSlotCatalog? WorldSaveCatalog;
	public int NewGameStep; // 0=模式, 1=主角档案, 2=初始卡组, 3=存档位与启程
	public EraWorldGameMode NewGameMode = EraWorldGameMode.Story;
	public string NewGamePlayerName = EraGenderRules.DefaultPlayerName;
	public EraGender NewGamePlayerGender = EraGenderRules.DefaultPlayerGender;
	public string NewGameStarterDeckId = "builtin:ego_resonance";
	public bool NewGameAutoGenericKojo = true;
	public bool NewGameSafeStreamMode = true;
	public int NewGameTargetSlot = 1;
	public int NewGameSlotPageIndex; // 0..9 (10 pages × 10 slots = 01..100)
	public EgoRect NewGameNameInputRect;
	public int LoadSaveAreaTab; // 0 = 手动保存区域 (10页 01..100), 1 = 自动保存区域 (#AUTO + A01..A09)
	public int LoadSavePageIndex; // 0..9 (Page 1..Page 10)
	public int PendingDeleteWorldSaveSlotId;
	public string PendingDeleteWorldSaveSummary = "";
	public readonly EgoClampedScrollState WorldSaveListScroll = new();

	// Session telemetry (updates Missions organically)
	public int SessionDuelsPlayed;
	public int SessionPracticeRuns;
	public int SessionDeckEdits;

	public bool HasAnyModalOverlay =>
		SubmenuOpen || NoticeDialogOpen || PendingDeleteWorldSaveSlotId > 0 || !string.IsNullOrEmpty(ActiveDeckPickerSeat)
		|| InspectedFeaturedCardCode > 0 || CreditsPanel.HasModalOpen;

	public void NavigateTo(LobbyScreen next)
	{
		if (CurrentScreen != next)
		{
			History.Push(CurrentScreen);
			CurrentScreen = next;
		}
		SubmenuOpen = false;
		SoloNodeDrawerOpen = false;
		InspectedFeaturedCardCode = 0;
		CreditsPanel.CloseOverlayIfOpen();
		if (next == LobbyScreen.MissionBoard)
			MarkMissionProgress("visit_mission", 1);
	}

	public bool NavigateBack()
	{
		if (PendingDeleteWorldSaveSlotId > 0)
		{
			PendingDeleteWorldSaveSlotId = 0;
			PendingDeleteWorldSaveSummary = "";
			return true;
		}
		if (CreditsPanel.CloseOverlayIfOpen())
			return true;
		if (InspectedFeaturedCardCode > 0)
		{
			InspectedFeaturedCardCode = 0;
			return true;
		}
		if (!string.IsNullOrEmpty(ActiveDeckPickerSeat))
		{
			ActiveDeckPickerSeat = "";
			return true;
		}
		if (NoticeDialogOpen)
		{
			NoticeDialogOpen = false;
			return true;
		}
		if (SubmenuOpen)
		{
			SubmenuOpen = false;
			return true;
		}
		if (CurrentScreen == LobbyScreen.SoloGateDetail && SoloNodeDrawerOpen)
		{
			SoloNodeDrawerOpen = false;
			return true;
		}
		if (History.Count > 0)
		{
			CurrentScreen = History.Pop();
			return true;
		}
		if (CurrentScreen != LobbyScreen.Home && CurrentScreen != LobbyScreen.Title)
		{
			CurrentScreen = LobbyScreen.Home;
			return true;
		}
		return false;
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

	public void Tick(float dt)
	{
		PulseClock += dt;
		if (CurrentScreen == LobbyScreen.Home && !HasAnyModalOverlay)
		{
			CarouselTimer += dt;
			if (CarouselTimer >= 5.5f)
			{
				CarouselTimer = 0f;
				CarouselIndex = (CarouselIndex + 1) % 4;
			}
		}
	}

	private static List<MissionItem> CreateDefaultMissions() =>
	[
		new()
		{
			Id = "visit_mission",
			Category = "daily",
			Title = "查看任务与系统指引",
			Current = 1,
			Target = 1,
			RewardGlyph = "✦",
			RewardText = "已就绪",
			RightMeta = "日常热身",
		},
		new()
		{
			Id = "play_duel",
			Category = "milestone",
			Title = "完成自由决斗对局（1v1 / Bo3 / 2v2）",
			Current = 0,
			Target = 1,
			RewardGlyph = "⚔",
			RewardText = "决斗徽章",
			RightMeta = "决斗里程碑",
		},
		new()
		{
			Id = "open_deck_editor",
			Category = "deck",
			Title = "进入卡组编辑器浏览或构筑牌组",
			Current = 0,
			Target = 1,
			RewardGlyph = "▤",
			RewardText = "构筑达人",
			RightMeta = "构筑探索",
		},
		new()
		{
			Id = "solo_practice",
			Category = "daily",
			Title = "通过单人模式完成展开试手或 AI 演练",
			Current = 0,
			Target = 1,
			RewardGlyph = "🎓",
			RewardText = "演练认证",
			RightMeta = "单人挑战",
		},
		new()
		{
			Id = "byod_mount",
			Category = "guide",
			Title = "挂载本机 BYOD 卡库 / 外部 EraScript 项目",
			Current = 0,
			Target = 1,
			RewardGlyph = "◈",
			RewardText = "开放生态",
			RightMeta = "系统指引",
		},
	];
}
