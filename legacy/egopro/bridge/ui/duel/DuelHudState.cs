using EgoGui.Core;
using EgoGui.Spine;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Clean state container for Duel HUD sub-views (separates view-model state from EgoGui rendering and Godot bridge signals).
/// </summary>
public sealed class DuelHudState
{
	public sealed record DeckItem(
		string Id,
		string Name,
		string SourceKind = "",
		int MainCount = 0,
		int ExtraCount = 0,
		int SideCount = 0,
		int[]? PickupCodes = null);
	public sealed record ExternalSourceUiItem(
		string Id,
		string Path,
		string Kind,
		string Label,
		string DetectedKind,
		bool Enabled,
		bool Available,
		string StatusNote);
	public sealed record ContextAction(int ActionIndex, string Kind, string Verb);
	public sealed record ModalChoiceItem(
		int ActionIndex,
		string Kind,
		string Label,
		string Badge,
		ulong TextureId,
		float TextureAspect,
		string HoverDesc,
		Godot.Collections.Dictionary CardDetail,
		bool IsOpponent = false,
		bool PreSelected = false,
		string ZoneKey = "",
		string StatLine = "",
		int CardType = 0,
		int SumVal1 = 0,
		int SumVal2 = 0,
		int MaxCounters = 0,
		string ShortEffect = "",
		int TributeWeight = 1,
		string Position = "");
	public sealed record SumMustItem(string Name, int Val1, int Val2, string Zone);
	public sealed record LogItem(string Side, string CardTitle, string Summary, string ZoneTag, ulong TextureId, float TextureAspect, Godot.Collections.Dictionary CardData, bool IsHeader = false, bool IsChainIndent = false);
	public sealed record PileItem(string Name, string Meta, ulong TextureId, float TextureAspect, bool IsHidden, Godot.Collections.Dictionary CardData, int CardType = 0);
	public sealed record ChainLinkItem(int ChainIndex, string Side, string CardName, ulong TextureId, float TextureAspect = 1f, int CardType = 0);

	public static readonly string[] PhaseOrder = ["Draw", "Standby", "Main1", "Battle", "Main2", "End"];
	public static readonly (string Key, string Short)[] PhaseChips =
	[
		("Draw", "DP"), ("Standby", "SP"), ("Main1", "M1"),
		("Battle", "BP"), ("Main2", "M2"), ("End", "EP"),
	];

	public string SelfName = EgoPro.Backend.EraGenderRules.DefaultPlayerName;
	public string PlayerGender = "male";
	public string PlayerGenderLabel = "男性";
	public bool HasExternalEraScript;
	public string LauncherNotice = EraGenderRules.LauncherComplianceNotice;
	public string OppName = "试作型决斗机 · 雷欧";
	public string PartnerName = "搭档 · 艾莉娅";
	public string Opp2Name = "凯尔 (WindBot)";
	public bool IsTagDuel;
	public bool IsMatchDuel;
	public bool IsSolitaireHandTest;
	public bool SettingsTagMode;
	public bool SettingsMatchMode;
	public bool DeveloperMode;
	public string SettingsOcgEngine = "native";
	public string ActiveOcgEngine = "";
	public int StartLp = 8000;
	public bool ActiveTagDeckIsMine = true;
	public string CurrentTurnRelation = "self"; // "self" | "teammate" | "enemy"
	public int CurrentActiveSeat;
	public int LastActiveEnemySlot; // 0 = Opp1 (Seat 2) in front, 1 = Opp2 (Seat 3) in front
	public string ActiveActorName = "";
	public string NextTurnHint = "";

	// Smooth 2v2 Stacked Dual-Plate Depth Swap Animations [0 = primary in front, 1 = partner/opp2 in front]
	public float SelfTagActiveAnim01;
	public float OppTagActiveAnim01;
	public float SelfTagSwapFlashTimer;
	public float OppTagSwapFlashTimer;

	// Duelist Avatar Texture IDs & BYOD file paths
	public ulong PlayerAvatarTexId;
	public ulong PartnerAvatarTexId;
	public ulong Opp1AvatarTexId;
	public ulong Opp2AvatarTexId;
	public string PlayerAvatarPath = "";
	public string PartnerAvatarPath = "";
	public string Opp1AvatarPath = "";
	public string Opp2AvatarPath = "";

	public float SelfLpDisplay = 8000f;
	public int SelfLpTarget = 8000;
	public float OppLpDisplay = 8000f;
	public int OppLpTarget = 8000;
	public int AriaFavor = 50;
	public int TurnCount = 1;
	public string Phase = "Main1";
	public bool IsSelfTurn = true;
	public string ChainMode = "auto";
	public string ChainHoldOverride = "";
	public bool IsPaused;
	public bool IsFast;
	public bool Is2DView;

	// Mobile Safe Area insets (0 on desktop; populated automatically from DisplayServer.GetDisplaySafeArea() on Android/iOS)
	public float SafeLeft;
	public float SafeTop;
	public float SafeRight;
	public float SafeBottom;

	public string SelfLpDeltaText = "";
	public bool SelfLpDeltaHeal;
	public float SelfLpDeltaTimer;
	public string OppLpDeltaText = "";
	public bool OppLpDeltaHeal;
	public float OppLpDeltaTimer;
	public string BannerText = "";
	public float BannerTimer;
	public float BannerTotalDuration = 0.9f;

	// MDPro3 smooth drawer slide animations [0..1]
	public float InspectorSlide01;
	public float PileSlide01;
	public float LogSlide01;

	// MDPro3 DamageFrame + Action Hint + PlaceCount Hover Tooltip
	public float DamageFlashTimer;
	public bool DamageFlashHeal;
	public float DamageFlashIntensity;
	public float LowLpPulseClock;
	public string ActionHintText = "";
	public bool HoverTooltipVisible;
	public string HoverTooltipText = "";
	public EgoVec2 HoverTooltipPos;

	public bool BoardPromptVisible;
	public int BoardPromptId;
	public string BoardPromptText = "";
	public bool BoardPromptShowConfirm;
	public bool BoardPromptConfirmEnabled;
	public int BoardPromptCancelIdx = -999;
	public bool BoardPromptCanSwitchList;
	public bool BoardUndoAvailable;
	public string BoardPromptConfirmLabel = "确认选择";

	// MDPro3 Boss / Extra Deck Summon Cut-In Banner
	public float SummonCutInTimer;
	public float SummonCutInDuration = 1.0f;
	public string SummonCutInCategory = "";
	public string SummonCutInBadge = "";
	public string SummonCutInName = "";
	public string SummonCutInStats = "";
	public ulong SummonCutInTexId;
	public float SummonCutInAspect = 1f;
	public ISpineSkeletonInstance? SummonCutInSpine;

	// MDPro3 Turn Transition Slash Banner (DuelTurnChange00 / 01)
	public float TurnBannerTimer;
	public float TurnBannerDuration = 0.95f;
	public int TurnBannerNumber = 1;
	public bool TurnBannerIsSelf = true;
	public bool TurnBannerIsTeammate;
	public string TurnBannerActorName = "";
	public string TurnBannerSubOverride = "";

	// Rock-Paper-Scissors Clash Result Reveal Overlay
	public float RpsResultTimer;
	public float RpsResultDuration = 1.45f;
	public int RpsResultRound = 1;
	public int RpsSelfHand;
	public int RpsOppHand;
	public string RpsSelfLabel = "";
	public string RpsOppLabel = "";
	public string RpsOutcome = ""; // "win" | "lose" | "draw"
	public string RpsVerdict = "";
	public string RpsReason = "";
	public string RpsNextHint = "";

	// MDPro3 Chain Resolution Highlight (ShowChainResolve / Negate)
	public int SolvingChainIndex;
	public float ChainSolveTimer;
	public string ChainSolveCardName = "";
	public bool ChainSolveNegated;

	// MDPro3 Direct Attack & Final Blow Callout (DuelFinalBlow)
	public float BattleCalloutTimer;
	public float BattleCalloutDuration = 0.85f;
	public string BattleCalloutTitle = "";
	public string BattleCalloutSub = "";
	public bool BattleCalloutIsFinalBlow;

	// MDPro3 / YGOPro2 ConfirmCards / Revealed Card Showcase Strip (P2 pan_mode hold-until-ack support)
	public float RevealToastTimer;
	public bool RevealToastHold;
	public string RevealToastTitle = "";
	public readonly List<PileItem> RevealCards = [];

	// MDPro3 Turn Clock & Opponent Thinking Pulse (default TurnTimerSeconds = 0 => unlimited, hidden unless configured)
	public int TurnTimerSeconds;
	public int RemainingTimeSeconds = -1;
	public bool HasPendingAction;
	public float WaitingPulseClock;
	// Temporarily hides mid-flank Timer & Phase orbs during 3D summon close-up cinematics, then restores cleanly
	public float CinematicHideOrbsTimer;
	public bool CinematicHideOrbsManual;
	public bool HideFlankOrbs => CinematicHideOrbsManual || CinematicHideOrbsTimer > 0f;

	// MDPro3 Victory / Defeat / Draw Full Settlement Screen
	public bool DuelResultOpen;
	public bool DuelResultRecorded;
	public bool DuelResultWon;
	public bool DuelResultDraw;
	public bool IsSpectator;
	public bool IsWorldDuel;
	public bool IsDungeonTowerDuel;
	public bool IsWorldStakesDuel;
	public string WorldWagerLabel = "";
	public string WorldForfeitRiskNote = "";
	public string DuelResultTitle = "";
	public string DuelResultReason = "";
	public int DuelResultTurns;
	public int DuelResultSelfLp;
	public int DuelResultOppLp;
	public int DuelResultSummons;
	public int DuelResultChains;
	public int DuelResultAttacks;
	public int DuelResultAriaFavor;

	public bool ContextVisible;
	public int ContextPromptId;
	public string ContextTitle = "";
	public EgoVec2 ContextAnchor;
	public Rect2 FlatActionRect;
	public readonly List<ContextAction> ContextActions = [];

	public bool PhaseModalOpen;
	public int PhasePromptId;
	public readonly Dictionary<string, int> PhaseTransitions = new(StringComparer.Ordinal);

	public bool ModalOpen;
	public int ModalRevision;
	public bool DecisionIsTopmost => ModalOpen && !ModalPeeking && !HasPendingConfirm && !SettingsOpen &&
		!AndroidPermissionModalOpen && !CardDetailLightboxOpen && !DuelResultOpen;
	public bool IsTabbedOption => ModalMode == "option_list" && ModalPromptType == "select_option" &&
		!ModalMulti && ModalChoices.Count is >= 1 and <= 6;
	public bool ModalPeeking;
	public int ModalPromptId;
	public string ModalMode = "card_strip"; // "effect_yn" | "yes_no" | "position" | "card_strip" | "option_list"
	public string ModalPromptType = "";
	public string ModalTitle = "";
	public string ModalSub = "";
	public string ModalContext = "";
	public string ModalHoverDesc = "";
	public bool ModalCardGallery;
	public bool ModalMulti;
	public int ModalMinSel = 1;
	public int ModalMaxSel = 1;
	public int SelectionValue
	{
		get
		{
			if (ModalPromptType != "select_tribute") return ModalSelected.Count;
			int total = 0;
			foreach (var item in ModalChoices)
				if (ModalSelected.Contains(item.ActionIndex)) total += item.TributeWeight;
			return total;
		}
	}
	public bool MeetsSelectionBounds => SelectionValue >= ModalMinSel && ModalSelected.Count <= ModalMaxSel;
	public int ModalCancelIdx = -999;
	public string ModalCancelLabel = "取消 / 跳过";
	public int ModalFinishIdx = -999;
	public string ModalFinishLabel = "完成选择";
	public int ModalSinglePickedIdx = -1; // For MDPro3 single-click preview + confirm / double-click fast submit
	public int ModalOptionTabIdx; // Selected numbered tab index for Master-Duel style select_option effect picker
	public string ModalLastHoveredZone = "";
	public int ModalInspectedAction = -1;
	public readonly List<ModalChoiceItem> ModalChoices = [];
	public readonly List<int> ModalSelectedOrder = [];
	public readonly HashSet<int> ModalSelected = [];

	// P0 Complex Prompt Extensions: SelectSum / SortCard / SelectCounter / AnnounceCard Search
	public bool ModalSumActive;
	public bool ModalSumExact = true;
	public int ModalSumTarget;
	public readonly List<SumMustItem> ModalSumMustCards = [];
	public int ModalSumCacheVersion;
	public int ModalSumComputedVersion = -1;
	public readonly List<int> ModalSumCachedValues = [];
	public bool ModalSumCachedValid;
	public readonly HashSet<int> ModalSumCachedJoinable = [];

	public bool ModalSortActive;
	public bool ModalSortIsChain;
	public int ModalSortKeepDefaultIdx = -999;

	public bool ModalCounterActive;
	public int ModalCounterType;
	public int ModalCounterRequired;
	public readonly Dictionary<int, int> CounterPreview = [];

	public bool ModalSearchActive;
	public int ModalResultsRevision;
	public string ModalSearchQuery = "";
	public EgoRect ModalSearchBoxRect;

	// Guarded Destructive Action Confirmation Dialog State (Surrender / Quit Duel / Clear BYOD / Mid-Duel Restart)
	public string PendingConfirmAction = "";
	public string PendingConfirmTitle = "";
	public string PendingConfirmMessage = "";
	public string PendingConfirmPrimaryLabel = "确认";
	public bool PendingConfirmDanger = true;
	public bool HasPendingConfirm => !string.IsNullOrEmpty(PendingConfirmAction);

	public void RequestConfirm(string action, string title, string message, string primaryLabel = "确认执行", bool danger = true)
	{
		PendingConfirmAction = action;
		PendingConfirmTitle = title;
		PendingConfirmMessage = message;
		PendingConfirmPrimaryLabel = primaryLabel;
		PendingConfirmDanger = danger;
	}

	public void ClearConfirm()
	{
		PendingConfirmAction = "";
		PendingConfirmTitle = "";
		PendingConfirmMessage = "";
	}

	public void InvalidateSelectSumCache() => ModalSumCacheVersion++;

	public bool SettingsOpen;
	public bool SettingsIsLobbyMode; // True when hosted inside standalone Main scene (hides in-duel surrender button)
	public bool SettingsIsWorldOverlayMode; // True when hosted inside EraRpgStage story/world overlay (hides free-duel start/studio buttons)
	public int SettingsActiveTab; // 0=常规与画面, 1=决斗规则, 2=卡组与头像, 3=素材与系统, 4=许可与致谢
	public string SettingsActivePicker = ""; // Active RadioSheet or Visual Deck Grid picker key ("" = closed)
	public readonly EgoClampedScrollState SettingsRightScroll = new();
	public readonly EgoClampedScrollState SettingsRadioScroll = new();
	public readonly CyberCreditsPanel.State CreditsPanel = new();
	public readonly EgoVirtualGridState SettingsDeckGridScroll = new();
	public string SettingsDeckFilter = "all"; // "all" | "local" | "external" | "builtin"
	public string SettingsDeckSearch = "";
	public EgoRect SettingsDeckSearchRect;
	public float BgmVolume01 = 0.72f;
	public float SfxVolume01 = 0.85f;
	public float VoiceVolume01 = 0.90f;
	public int TargetMaxFps; // 0 = unlimited (desktop), 60 = mobile smooth default, 30 = mobile cool/power-save
	public string SummonCutinMode = "ace"; // "ace" | "all" | "off"
	public bool SmartAutoSelect = true;
	public bool AutoPlaceZone;
	public float UiFontScale; // 0 = platform auto (1.26 desktop / 1.08 mobile), or 1.00 / 1.26 / 1.42 / 1.58
	public bool ReducedMotion;
	public bool ConfirmHoldPause = true;
	public bool IsAndroidPlatform;
	public bool AndroidHasStoragePermission = true;
	public bool AndroidPermissionModalOpen;
	public string AndroidPermissionStatusNote = "";
	public bool HasExternalData;
	public string ExternalClientKind = "内置原创星光卡包";
	public string ExternalMountStats = "";
	public string ExternalMountFeedback = "";
	public string ByodGuidePath = "";
	public readonly List<ExternalSourceUiItem> ExternalSources = [];
	public string ActiveLocale = "zh-CN";
	public readonly List<string> AvailableLocales = ["zh-CN", "en-US", "ja-JP"];
	public string MountStatus = "正在扫描卡库...";
	public readonly List<DeckItem> PlayerDecks = [];
	public readonly List<DeckItem> BotDecks = [];
	public int SelectedPlayerDeckIdx;
	public int SelectedBotDeckIdx;
	public int SelectedPartnerDeckIdx;
	public int SelectedOpp2DeckIdx;

	public int SelfDeckCount = 40;
	public int SelfExtraCount = 15;
	public int SelfGraveCount;
	public int SelfBanishedCount;
	public int OppDeckCount = 40;
	public int OppExtraCount = 15;
	public int OppGraveCount;
	public int OppBanishedCount;
	public int SelfHandCount;
	public int SelfMonsterCount;
	public int SelfSpellCount;
	public int OppHandCount;
	public int OppMonsterCount;
	public int OppSpellCount;
	public bool SelfExtraActionable;
	public bool SelfGraveActionable;
	public bool SelfBanishedActionable;
	public readonly List<ChainLinkItem> ActiveChains = [];

	public bool InspectorOpen;
	public bool InspectorOverviewMode;
	public bool CardDetailLightboxOpen;
	public bool LightboxCompositeMode = true;
	public readonly EgoClampedScrollState LightboxDescScroll = new();
	public readonly List<Godot.Collections.Dictionary> InspectHistory = [];
	public int InspectHistoryIndex = -1;
	public readonly List<PileItem> OverviewSelfGy = [];
	public readonly List<PileItem> OverviewSelfBan = [];
	public readonly List<PileItem> OverviewSelfEx = [];
	public readonly List<PileItem> OverviewOppGy = [];
	public readonly List<PileItem> OverviewOppBan = [];
	public readonly List<PileItem> OverviewOppEx = [];
	public readonly List<PileItem> OverviewOppExposed = [];
	public string CardTitle = "点击或悬停任意卡片查看完整效果";
	public string CardMeta = "EgoGui 零 GC 大字检视器";
	public string CardStatBadge = "";
	public int CardStatTrend; // +1 = cyan buffed, -1 = red debuffed, 0 = base
	public string CardAtkText = "";
	public int CardAtkTrend;
	public string CardDefText = "";
	public int CardDefTrend;
	public bool CardIsDisabled;
	public string CardTreatedAsName = "";
	public string CardCountersSummary = "";
	public readonly List<PileItem> CardOverlays = [];
	public string CardDesc = "将鼠标移至手牌或点击场上任意卡片即可查看完整效果。";
	public ulong CardArtTextureId;
	public float CardArtAspect = 1f;
	public int CardArtType;
	public int CardCode;
	public int CardAttribute;
	public int CardRace;
	public int CardLevel;
	public int CardBaseLevel;
	public int CardLinkMarker;
	public int CardLScale;
	public int CardRScale;
	public int CardOverlayCount;
	public string CardGenderLabel = "无性别";
	public string CardLocationBadge = "";
	public bool CardIsFaceDownOnField;

	public bool PileModalOpen;
	public bool PileThreeCol = true;
	public bool PileActionableOnly;
	public string ActivePileKey = "self:GY";
	public string PileTitle = "区域查看器";
	public string PileSubtitle = "";
	public readonly List<PileItem> PileItems = [];
	public int PileActionPromptId;
	public readonly Dictionary<string, List<ContextAction>> PileActionsByZoneSeq = new(StringComparer.Ordinal);
	public readonly Dictionary<string, List<ContextAction>> PileActionsByZoneCode = new(StringComparer.Ordinal);

	public bool LogOpen;
	public readonly List<LogItem> LogItems = [];

	// Non-blocking Era ↔ Duel Card Spirit & Specific-Material Combo Callout Banner
	public float SpiritCalloutTimer;
	public float SpiritCalloutDuration = 3.2f;
	public string SpiritCalloutSpeaker = "";
	public string SpiritCalloutBadge = "";
	public string SpiritCalloutText = "";
	public string SpiritCalloutAccentHex = "#38E1FF";
	public int SpiritCalloutCardCode;
	public bool SpiritCalloutIsCombo;

	// MDPro3 CardList sits on the right side without blocking the 3D field or hand cards!
	public bool IsAnyModalOpen => HasPendingConfirm || (ModalOpen && !ModalPeeking) || PhaseModalOpen || SettingsOpen || AndroidPermissionModalOpen || CardDetailLightboxOpen || DuelResultOpen;

	/// <summary>
	/// Returns true while any LP roll, drawer slide, tag depth-swap, or transient HUD banner/timer is still animating.
	/// Used by <see cref="DuelHudEgoUiHost"/> so <c>EgoDirtyFrameGate</c> never freezes under <c>ReducedMotion</c> / <c>LowEffectsMode</c>
	/// and cleanly sleeps at 0 idle redraws once animations settle!
	/// </summary>
	public bool HasActiveTransitions(bool reducedMotion)
	{
		if (MathF.Abs(SelfLpTarget - SelfLpDisplay) > 0.5f || MathF.Abs(OppLpTarget - OppLpDisplay) > 0.5f)
			return true;
		if (SelfLpDeltaTimer > 0f || OppLpDeltaTimer > 0f || BannerTimer > 0f || SummonCutInTimer > 0f
			|| TurnBannerTimer > 0f || RpsResultTimer > 0f || ChainSolveTimer > 0f || BattleCalloutTimer > 0f
			|| SpiritCalloutTimer > 0f || (!RevealToastHold && RevealToastTimer > 0f) || DamageFlashTimer > 0f
			|| CinematicHideOrbsTimer > 0f || SelfTagSwapFlashTimer > 0f || OppTagSwapFlashTimer > 0f)
			return true;

		float targetSelfTag = (IsTagDuel && !ActiveTagDeckIsMine) ? 1f : 0f;
		float targetOppTag = (IsTagDuel && LastActiveEnemySlot == 1) ? 1f : 0f;
		if (MathF.Abs(SelfTagActiveAnim01 - targetSelfTag) > 0.002f || MathF.Abs(OppTagActiveAnim01 - targetOppTag) > 0.002f)
			return true;

		float targetInsp = InspectorOpen ? 1f : 0f;
		float targetPile = PileModalOpen ? 1f : 0f;
		float targetLog = (LogOpen && !PileModalOpen) ? 1f : 0f;
		if (MathF.Abs(InspectorSlide01 - targetInsp) > 0.01f
			|| MathF.Abs(PileSlide01 - targetPile) > 0.01f
			|| MathF.Abs(LogSlide01 - targetLog) > 0.01f)
			return true;

		if (!reducedMotion)
		{
			int lowLpThreshold = Math.Max(2000, StartLp / 4);
			if (SelfLpTarget > 0 && SelfLpTarget <= lowLpThreshold)
				return true;
			bool isPartnerTurn = IsTagDuel && IsSelfTurn && string.Equals(CurrentTurnRelation, "teammate", StringComparison.OrdinalIgnoreCase);
			if ((!IsSelfTurn || isPartnerTurn) && !HasPendingAction && !BoardPromptVisible && !ModalOpen && !DuelResultOpen)
				return true;
		}
		return false;
	}

	public void TickTimers(float dt)
	{
		float k = MathF.Min(1f, dt * 16f);
		if (MathF.Abs(SelfLpTarget - SelfLpDisplay) <= 0.5f) SelfLpDisplay = SelfLpTarget;
		else SelfLpDisplay += (SelfLpTarget - SelfLpDisplay) * MathF.Min(1f, dt * 10f);
		if (MathF.Abs(OppLpTarget - OppLpDisplay) <= 0.5f) OppLpDisplay = OppLpTarget;
		else OppLpDisplay += (OppLpTarget - OppLpDisplay) * MathF.Min(1f, dt * 10f);
		if (SelfLpDeltaTimer > 0f) SelfLpDeltaTimer = MathF.Max(0f, SelfLpDeltaTimer - dt);
		if (OppLpDeltaTimer > 0f) OppLpDeltaTimer = MathF.Max(0f, OppLpDeltaTimer - dt);
		if (BannerTimer > 0f) BannerTimer = MathF.Max(0f, BannerTimer - dt);
		if (SummonCutInTimer > 0f)
		{
			SummonCutInTimer = MathF.Max(0f, SummonCutInTimer - dt);
			SummonCutInSpine?.Update(dt);
			if (SummonCutInTimer <= 0f)
				SummonCutInSpine = null;
		}
		if (TurnBannerTimer > 0f) TurnBannerTimer = MathF.Max(0f, TurnBannerTimer - dt);
		if (RpsResultTimer > 0f) RpsResultTimer = MathF.Max(0f, RpsResultTimer - dt);
		if (ChainSolveTimer > 0f)
		{
			ChainSolveTimer = MathF.Max(0f, ChainSolveTimer - dt);
			if (ChainSolveTimer <= 0f) { SolvingChainIndex = 0; ChainSolveNegated = false; }
		}
		if (BattleCalloutTimer > 0f) BattleCalloutTimer = MathF.Max(0f, BattleCalloutTimer - dt);
		if (SpiritCalloutTimer > 0f) SpiritCalloutTimer = MathF.Max(0f, SpiritCalloutTimer - dt);
		if (!RevealToastHold && RevealToastTimer > 0f) RevealToastTimer = MathF.Max(0f, RevealToastTimer - dt);
		if (DamageFlashTimer > 0f) DamageFlashTimer = MathF.Max(0f, DamageFlashTimer - dt);
		if (CinematicHideOrbsTimer > 0f) CinematicHideOrbsTimer = MathF.Max(0f, CinematicHideOrbsTimer - dt);
		int lowLpThreshold = Math.Max(2000, StartLp / 4);
		if (SelfLpTarget > 0 && SelfLpTarget <= lowLpThreshold) LowLpPulseClock += dt * 3.6f;
		else LowLpPulseClock = 0f;
		WaitingPulseClock += dt * 3.2f;

		// Smooth 2v2 stacked nameplate depth-swap animations (0.42s graceful arc front <-> back + swap glow)
		float targetSelfTag = (IsTagDuel && !ActiveTagDeckIsMine) ? 1f : 0f;
		if (MathF.Abs(SelfTagActiveAnim01 - targetSelfTag) > 0.001f)
		{
			float step = MathF.Min(1f, dt * 2.4f);
			if (SelfTagActiveAnim01 < targetSelfTag)
				SelfTagActiveAnim01 = MathF.Min(targetSelfTag, SelfTagActiveAnim01 + step);
			else
				SelfTagActiveAnim01 = MathF.Max(targetSelfTag, SelfTagActiveAnim01 - step);
		}
		float targetOppTag = (IsTagDuel && LastActiveEnemySlot == 1) ? 1f : 0f;
		if (MathF.Abs(OppTagActiveAnim01 - targetOppTag) > 0.001f)
		{
			float step = MathF.Min(1f, dt * 2.4f);
			if (OppTagActiveAnim01 < targetOppTag)
				OppTagActiveAnim01 = MathF.Min(targetOppTag, OppTagActiveAnim01 + step);
			else
				OppTagActiveAnim01 = MathF.Max(targetOppTag, OppTagActiveAnim01 - step);
		}
		if (SelfTagSwapFlashTimer > 0f) SelfTagSwapFlashTimer = MathF.Max(0f, SelfTagSwapFlashTimer - dt);
		if (OppTagSwapFlashTimer > 0f) OppTagSwapFlashTimer = MathF.Max(0f, OppTagSwapFlashTimer - dt);

		// Smooth MDPro3-style slide-in / slide-out drawer interpolation (snaps cleanly to 0 or 1 so dirty-frame gate sleeps!)
		InspectorSlide01 += ((InspectorOpen ? 1f : 0f) - InspectorSlide01) * k;
		PileSlide01 += ((PileModalOpen ? 1f : 0f) - PileSlide01) * k;
		LogSlide01 += (((LogOpen && !PileModalOpen) ? 1f : 0f) - LogSlide01) * k;
		if (!InspectorOpen && InspectorSlide01 < 0.01f) InspectorSlide01 = 0f;
		else if (InspectorOpen && InspectorSlide01 > 0.99f) InspectorSlide01 = 1f;
		if (!PileModalOpen && PileSlide01 < 0.01f) PileSlide01 = 0f;
		else if (PileModalOpen && PileSlide01 > 0.99f) PileSlide01 = 1f;
		if ((!LogOpen || PileModalOpen) && LogSlide01 < 0.01f) LogSlide01 = 0f;
		else if (LogOpen && !PileModalOpen && LogSlide01 > 0.99f) LogSlide01 = 1f;
	}
}
