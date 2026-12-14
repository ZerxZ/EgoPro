using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;

namespace EgoPro.GodotBridge.UI;

/// <summary>Managed modal / overlay layer keys driven by <see cref="EgoScreenStack{TScreen}"/>.</summary>
public enum ExplorationOverlayKind : byte
{
    None = 0,
    RadialMenu = 1,
    TransitOverworld = 2,
    CharacterDossier = 3,
    PlayerSheet = 4,
    DungeonTower = 5,
    SaveLoad = 6,
    WagerLaunch = 7,
    IncidentDetail = 8,
    ShortcutHelp = 9,
    CgGallery = 10,
    AlterSphereGrid = 11,
}

/// <summary>Pending confirmation dialog for AlterSphere retrieve/overwrite when unsettled pending yield exists.</summary>
public sealed record PendingAlterSphereConfirm(
    bool IsOverwrite,
    string HandInstanceId,
    int TargetX,
    int TargetY,
    string Prompt);

/// <summary>Pending destructive-action confirmation for Save Overwrite or Save Deletion (H5 Error Prevention).</summary>
public sealed record PendingSaveSlotConfirm(
    int SlotId,
    bool IsDelete,
    string SlotLabel,
    string DetailSummary,
    bool IsAutoSlot = false,
    string CharacterId = "",
    bool IsDeleteCharacter = false);

/// <summary>
/// Pre-allocated, zero-GC view state for <see cref="ExplorationEgoUiHost"/>.
/// All dynamic display strings, icon IDs, radar cells, and radial menu descriptors are cached
/// exclusively inside <see cref="ApplySnapshot"/> whenever the backend pushes a new immutable
/// <see cref="ExplorationUiSnapshot"/> — guaranteeing 0 string/array/closure allocations per frame at 120Hz+.
/// </summary>
public sealed class ExplorationEgoUiState
{
	public bool SuppressChoiceInput;
    public bool LargeText { get; set; }

    public const int MaxCachedLogs = 64;
    public const int MaxCachedIncidents = 8;
    public const int MaxCachedNpcs = 128;
    public const int MaxCachedDistricts = 48;
    public const int MaxCachedRadarNodes = 32;
    public const int MaxCommandCategories = 8;
    public const int MaxCommandsPerCategory = 15;

    public readonly EgoOrbitalMotionPool Motion = new(384);
    public readonly EgoDialogueState VnDialogue = new();
    public bool VnTheaterActive;
    public string VnBackground = "";
    public string VnBackgroundDistrict = "";
    public string VnMusic = "";
    public float VnZoom = 1f;
    public float VnZoomTarget = 1f;
    public string VnLastLineId = "";
    public string VnActiveEventKey = "";
    public string VnLastSpeakerNpcId = "";
    public readonly List<string> VnStageCastIds = new(6);
    private int _lastVnSyncedLogSeq;
    private readonly Queue<EgoDialogueLine> _pendingGalKojoBeats = new();

    public bool HasPendingGalKojoBeats => _pendingGalKojoBeats.Count > 0;

    public bool TryAdvancePendingGalKojoBeat()
    {
        if (_pendingGalKojoBeats.Count == 0)
            return false;
        EgoDialogueLine next = _pendingGalKojoBeats.Dequeue();
        VnDialogue.SetLine(next, instant: false);
        return true;
    }

    public void ClearPendingGalKojoBeats() => _pendingGalKojoBeats.Clear();

    public ExplorationUiSnapshot? Snapshot { get; private set; }
    public int AppliedRevision { get; private set; } = -1;

    // Pre-formatted zero-GC strings (rebuilt ONLY on snapshot change)
    public string DayText { get; private set; } = "第 1 日";
    public string ClockText { get; private set; } = "08:30";
    public string FullDateClockText { get; private set; } = "第 1 日 周一 08:30 · 清晨";
    public string DayWeatherText { get; private set; } = "周一 · 清晨 · 晴朗";
    public string LocationCoordText { get; private set; } = "星辉城区 · 星辉决斗大厅 (1,1)";
    public string MasterHeaderText { get; private set; } = "MASTER · 决斗者 (男性)";
    public string StaminaText { get; private set; } = "100/100";
    public float StaminaRatio { get; private set; } = 1f;
    public string SpiritText { get; private set; } = "100/100";
    public float SpiritRatio { get; private set; } = 1f;
    public string DpText { get; private set; } = "420 DP";
    public string RepText { get; private set; } = "口碑 10";
    public string PartySummaryText { get; private set; } = "同行 0 人";
    public string ShopBadgeText { get; private set; } = "卡店 [K]";
    public string ResonanceBuffText { get; private set; } = "";
    public string FocusedFavorPercentText { get; private set; } = "0%";
    public string FocusedFavorDetailText { get; private set; } = "好感 0";
    public string FocusedMetaText { get; private set; } = "";
    public string FocusedDeckText { get; private set; } = "";
    public string FocusedMoodText { get; private set; } = "";
    public float FocusedMoodRatio { get; private set; } = 0.8f;
    public string PresentCountText { get; private set; } = "同室 0 人";
    public ulong WeatherIconId { get; private set; }

    // Fixed pre-allocated draw buffers (0 allocations per frame)
    public readonly EgoRadarCell[] RadarCells = new EgoRadarCell[MaxCachedRadarNodes];
    public readonly string[] RadarNpcTexts = new string[MaxCachedRadarNodes];
    public int RadarCellCount { get; private set; }

    public readonly EgoRadialItem[] RadialItems = new EgoRadialItem[8];
    public int RadialItemCount { get; private set; }

    public readonly record struct DockItem(string Label, CyberIcon Icon, EgoColor Accent, int CmdCode, bool Enabled, string Panel = "");
    private readonly List<DockItem> _dock = [];
    private int _dockRevision = -1;
    public IReadOnlyList<DockItem> DockItems(ExplorationUiSnapshot snap)
    {
        if (_dockRevision == EgoProThemes.Revision) return _dock;
        _dockRevision = EgoProThemes.Revision;
        _dock.Clear();
        foreach (var item in MainLobbyViews.StageDock)
        {
            if (item.Action is "player_sheet" or "transit" or "circuit")
            {
                var icon = item.Action switch
                {
                    "player_sheet" => CyberIcon.UserRound,
                    "circuit" => CyberIcon.Link2,
                    _ => CyberIcon.Map
                };
                _dock.Add(new DockItem(item.Label, icon, EgoOrbitalPalette.ElectricCyan, 0, true, item.Action));
                continue;
            }
            var cmd = snap.Commands.FirstOrDefault(c => c.ActionId == item.Action)
                ?? snap.CommandCategories?.SelectMany(c => c.Commands).FirstOrDefault(c => c.ActionId == item.Action);
            if (cmd is null) continue;
            _dock.Add(new DockItem(string.IsNullOrEmpty(item.Label) ? cmd.Label : item.Label,
                CyberIcons.ResolveByKey(cmd.IconKey), EgoColor.FromHex(cmd.AccentHex, EgoOrbitalPalette.ElectricCyan),
                cmd.Code, cmd.Enabled));
        }
        return _dock;
    }
    public int ActiveCommandCategoryIdx;
    public int CompactCommandPage;

    public bool SystemMenuOpen;
    public EgoRect SystemMenuTriggerRect;
    public EgoId SystemMenuReturnFocusId;
    public EgoId LastBaseFocusId;

    public readonly EgoColor[] PresentNpcColors = new EgoColor[MaxCachedNpcs];
    public readonly ulong[] PresentNpcMoodIconIds = new ulong[MaxCachedNpcs];
    public readonly string[] PresentNpcBadgeLabels = new string[MaxCachedNpcs];
    public readonly string[] PresentNpcFavorTexts = new string[MaxCachedNpcs];

    public readonly EgoColor[] PartyColors = new EgoColor[MaxCachedNpcs];
    public readonly string[] PartyRoleTexts = new string[MaxCachedNpcs];

    public readonly string[] LogHeaderTexts = new string[MaxCachedLogs];
    public readonly string[] LogFavorTexts = new string[MaxCachedLogs];
    public readonly EgoColor[] LogAccentColors = new EgoColor[MaxCachedLogs];

    public readonly string[] IncidentSubTexts = new string[MaxCachedIncidents];
    public readonly string[] IncidentRewardTexts = new string[MaxCachedIncidents];
    public readonly EgoColor[] IncidentColors = new EgoColor[MaxCachedIncidents];

    public readonly string[] TransitMetaTexts = new string[MaxCachedDistricts];
    public readonly EgoColor[] TransitColors = new EgoColor[MaxCachedDistricts];

    // Unified Zero-GC Screen Stack replacing ad-hoc independent boolean overlay soup (supports nested push/pop & Back restoration)
    public readonly EgoScreenStack<ExplorationOverlayKind> OverlayStack = new(initialCapacity: 12, baseZIndex: 310, zStep: 12);

    public bool RadialMenuOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.RadialMenu);
        set => SetOverlayOpen(ExplorationOverlayKind.RadialMenu, value);
    }
    public float RadialMenuProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.RadialMenu);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.RadialMenu, value);
    }
    public EgoVec2 RadialCenter;

    public bool TransitOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.TransitOverworld);
        set => SetOverlayOpen(ExplorationOverlayKind.TransitOverworld, value);
    }
    public float TransitOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.TransitOverworld);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.TransitOverworld, value);
    }
    public string ViewedOverworldCityId = "";
    public bool OverworldWorldAtlasMode;
    public float OverworldLocatorScroll;

    public bool CharInfoOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.CharacterDossier);
        set => SetOverlayOpen(ExplorationOverlayKind.CharacterDossier, value);
    }
    public float CharInfoOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.CharacterDossier);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.CharacterDossier, value);
    }
    public int DossierActiveTab; // 0 = ① 综合情报 (PRINT_STATE), 1 = ④ 卡灵召唤与店员 (450), 2 = ② 卡组·羁绊与剧情, 3 = ③ 台词与配色
    public string DossierSelectedNpcId = "";
    public int DossierRosterFilter; // 0 = 全部, 1 = 同室, 2 = 同行, 3 = 喜爱, 4 = 卡灵
    public bool DossierShowLocked;
    public int DossierPortraitMode; // 0 = 全身立绘, 1 = 头像特写, 2 = 王牌卡面
    public bool DossierPortraitZoomOpen;
    public string DossierSearchQuery = "";
    public EgoRect DossierSearchInputRect;
    public float DossierRosterScroll;
    public float DossierDetailScroll;
    public int BacklogFilterKind; // 0 = 全部, 1 = 对话, 2 = 旁白/行动, 3 = 电报/事件

    public bool PlayerSheetOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.PlayerSheet);
        set
        {
            if (!value) PlayerPortraitPickerOpen = false;
            SetOverlayOpen(ExplorationOverlayKind.PlayerSheet, value);
        }
    }
    public float PlayerSheetOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.PlayerSheet);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.PlayerSheet, value);
    }

    public bool DungeonOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.DungeonTower);
        set
        {
            SetOverlayOpen(ExplorationOverlayKind.DungeonTower, value);
            if (value)
            {
                DungeonAutoFocusPending = true;
                DungeonDeckViewerOpen = false;
                DungeonCampfirePurgeOpen = false;
                DungeonMerchantPurgeOpen = false;
            }
        }
    }
    public float DungeonOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.DungeonTower);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.DungeonTower, value);
    }
    public DungeonRunSnapshot? DungeonSnapshot;
    public float DungeonMapScrollY;
    public bool DungeonAutoFocusPending = true;
    public int DungeonLastFocusedFloor = -99;
    public bool DungeonMapViewOverride; // Allows peeking at the map scroll even while at a Merchant / Campfire / Treasure
    public bool DungeonDeckViewerOpen;
    public float DungeonDeckViewerScrollY;
    public bool DungeonCampfirePurgeOpen;
    public bool DungeonMerchantPurgeOpen;
    public float DungeonPurgeGridScrollY;
    public int DungeonHighlightKind = -1; // -1 = none, else (int)DungeonNodeKind from Legend hover/toggle
    public string DungeonHoveredNodeId = "";
    public string DungeonHoveredRelicId = "";
    public int DungeonAnnotationTool; // 0 = Navigate/Pan, 1 = Feather Pen, 2 = Eraser
    public bool DungeonIsPanningMap;
    public float DungeonPanStartPointerY;
    public float DungeonPanStartScrollY;
    public bool DungeonIsDrawingStroke;
    public readonly List<List<EgoVec2>> DungeonMapStrokes = new(16); // Scroll-local (normX 0..1, localY px)

    public bool SaveLoadOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.SaveLoad);
        set
        {
            if (!value) PendingSaveConfirm = null;
            SetOverlayOpen(ExplorationOverlayKind.SaveLoad, value);
        }
    }
    public float SaveLoadOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.SaveLoad);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.SaveLoad, value);
    }

    public bool ShortcutHelpOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.ShortcutHelp);
        set => SetOverlayOpen(ExplorationOverlayKind.ShortcutHelp, value);
    }
    public float ShortcutHelpOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.ShortcutHelp);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.ShortcutHelp, value);
    }

    public bool CgGalleryOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.CgGallery);
        set
        {
            if (!value) CgGalleryState.CloseViewerIfOpen();
            SetOverlayOpen(ExplorationOverlayKind.CgGallery, value);
        }
    }
    public float CgGalleryOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.CgGallery);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.CgGallery, value);
    }
    public readonly CgGalleryUiState CgGalleryState = new();
    public CgGallerySnapshot? CgGallerySnapshot;

    public bool AlterSphereOverlayOpen
    {
        get => OverlayStack.IsOpen(ExplorationOverlayKind.AlterSphereGrid);
        set
        {
            if (!value)
            {
                AlterSpherePendingConfirm = null;
                AlterSphereDragging = false;
            }
            SetOverlayOpen(ExplorationOverlayKind.AlterSphereGrid, value);
        }
    }
    public float AlterSphereOverlayProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.AlterSphereGrid);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.AlterSphereGrid, value);
    }
    public AlterSphereSnapshot? AlterSphereSnapshot;
    public int AlterSphereSelectedX = 1;
    public int AlterSphereSelectedY = 1;
    public string AlterSphereSelectedHandInstanceId = "";
    public bool AlterSphereMovingFromGrid;
    public int AlterSphereMoveFromX = -1;
    public int AlterSphereMoveFromY = -1;
    public bool AlterSphereDragging;
    public EgoVec2 AlterSphereDragStartPos;
    public bool AlterSphereDragIsHand;
    public string AlterSphereDragHandInstanceId = "";
    public int AlterSphereDragFromX = -1;
    public int AlterSphereDragFromY = -1;
    public string AlterSphereLastPreviewKey = "";
    public AlterSphereHoverPreview? AlterSphereCachedPreview;
    public PendingAlterSphereConfirm? AlterSpherePendingConfirm;
    public float AlterSphereInspectorScroll;
    public float AlterSphereHandScroll;

    public bool OnboardingDismissed = true;
    public int OnboardingStep; // 0..2 (3-step light onboarding tour)
    public int SaveLoadModeTab; // 0 = 保存存档, 1 = 读取存档
    public int SaveLoadAreaTab; // 0 = 手动存档位置 (无限), 1 = 自动存档 (最多10个 · 每10分钟)
    public int SaveLoadPageIndex;
    public string SaveLoadSelectedCharacterId = "";
    public float SaveLoadCharScroll;
    public float SaveLoadSlotScroll;
    public bool PlayerPortraitPickerOpen;
    public string PlayerPortraitPickerFilter = "all";
    public float PlayerPortraitPickerScroll;
    public bool PlayerSheetShowMoreGenders;
    public WorldSaveSlotCatalog? WorldSaveCatalog;
    public PendingSaveSlotConfirm? PendingSaveConfirm;

    private PendingExplorationDuelLaunch? _pendingWagerLaunch;
    public PendingExplorationDuelLaunch? PendingWagerLaunch
    {
        get => _pendingWagerLaunch;
        set
        {
            _pendingWagerLaunch = value;
            SetOverlayOpen(ExplorationOverlayKind.WagerLaunch, value is not null);
        }
    }

    private ExplorationIncidentSnapshot? _activeIncidentModal;
    public ExplorationIncidentSnapshot? ActiveIncidentModal
    {
        get => _activeIncidentModal;
        set
        {
            _activeIncidentModal = value;
            SetOverlayOpen(ExplorationOverlayKind.IncidentDetail, value is not null);
        }
    }
    public float IncidentModalProgress
    {
        get => OverlayStack.GetProgress(ExplorationOverlayKind.IncidentDetail);
        set => OverlayStack.SetProgressImmediate(ExplorationOverlayKind.IncidentDetail, value);
    }
    public string ActiveIncidentLocationText { get; private set; } = "";
    public string ActiveIncidentRewardText { get; private set; } = "";

    private void SetOverlayOpen(ExplorationOverlayKind kind, bool open)
    {
        if (open)
            OverlayStack.Push(kind, LastBaseFocusId);
        else
            OverlayStack.Close(kind);
    }

    public void OpenOverlayWithReturnFocus(ExplorationOverlayKind kind, EgoId returnFocusId)
    {
        OverlayStack.Push(kind, returnFocusId.IsValid ? returnFocusId : LastBaseFocusId);
    }

    public bool PopTopOverlay(out EgoId restoreFocusId)
    {
        if (SystemMenuOpen)
        {
            SystemMenuOpen = false;
            restoreFocusId = SystemMenuReturnFocusId;
            SystemMenuReturnFocusId = default;
            return true;
        }
        if (PendingSaveConfirm is not null)
        {
            PendingSaveConfirm = null;
            restoreFocusId = default;
            return true;
        }
        if (AlterSpherePendingConfirm is not null)
        {
            AlterSpherePendingConfirm = null;
            restoreFocusId = default;
            return true;
        }
        if (CgGalleryOverlayOpen && CgGalleryState.CloseViewerIfOpen())
        {
            restoreFocusId = default;
            return true;
        }
        if (PlayerPortraitPickerOpen)
        {
            PlayerPortraitPickerOpen = false;
            restoreFocusId = default;
            return true;
        }
        if (!string.IsNullOrEmpty(PortraitActionMenuNpcId))
        {
            PortraitActionMenuNpcId = "";
            restoreFocusId = default;
            return true;
        }
        if (ShowBacklogHistory)
        {
            ShowBacklogHistory = false;
            restoreFocusId = default;
            return true;
        }
        if (GalDialogueVisible && !VnTheaterActive)
        {
            GalDialogueVisible = false;
            restoreFocusId = default;
            return true;
        }
        if (!OverlayStack.TryGetTop(out ExplorationOverlayKind top))
        {
            restoreFocusId = default;
            return false;
        }
        OverlayStack.Pop(out restoreFocusId);
        if (top == ExplorationOverlayKind.WagerLaunch)
            _pendingWagerLaunch = null;
        else if (top == ExplorationOverlayKind.IncidentDetail)
            _activeIncidentModal = null;
        else if (top == ExplorationOverlayKind.SaveLoad)
            PendingSaveConfirm = null;
        else if (top == ExplorationOverlayKind.PlayerSheet)
            PlayerPortraitPickerOpen = false;
        else if (top == ExplorationOverlayKind.CgGallery)
            CgGalleryState.CloseViewerIfOpen();
        return true;
    }

    public float LogScrollOffset;
    public float LogTargetScrollOffset;
    public float LogMaxScroll;
    public bool AutoPinLogBottom = true;

    public string ToastText = "";
    public float ToastTimer;
    public float ToastAlpha;

    public bool LowEffectsMode;
    public bool SafeStreamMode = true;
    public bool HasExternalPortraits;
    public bool DialogueActive => VnTheaterActive || GalDialogueVisible || VnDialogue.UiHidden;
    public bool ShowBacklogHistory;
    public bool MiniRadarCollapsed;
    public bool SideRailCollapsed;
    public bool RightRailCollapsed;
    public bool ActionDockExpanded;
    public bool PickingParticipants;
    public bool RoomRosterDrawerOpen;
    public float RoomRosterDrawerScroll;
    public bool SoloPortrait;
    public int CastOffset;
    public EgoRect SwipeBounds;
    public float SwipeStride;
    public float DragCards;
    public bool CastDragging;
    public string CastRoom = "";
    public string[] VisibleCast = [];
    public string PortraitActionMenuNpcId = "";
    public float PortraitActionMenuProgress;
    public bool GalDialogueVisible;
    public float GalDialogueProgress;

    public float GalNpcStripScroll;
    public float ClassicNpcStripScroll;
    public float WheelPageAccum;
    private float _wheelPageIdleTimer;

    /// <summary>
    /// Accumulates frame-smoothed wheel slices so discrete page flippers advance exactly 1 page per wheel notch.
    /// </summary>
    public int ConsumeDiscreteWheelPageStep(float deltaY)
    {
        if (MathF.Abs(deltaY) <= 0.0001f)
            return 0;
        _wheelPageIdleTimer = 0f;
        if (WheelPageAccum * deltaY < 0f)
            WheelPageAccum = 0f;
        WheelPageAccum += deltaY;
        if (MathF.Abs(WheelPageAccum) >= 0.52f)
        {
            int dir = WheelPageAccum < 0f ? 1 : -1;
            WheelPageAccum = 0f;
            return dir;
        }
        return 0;
    }
    public float AmbientOrbitAngle;
    public float FocusTransitionAlpha = 1f;
    public int HoveredRadarCellIndex = -1;

    private string _lastRoomId = "";
    private int _lastFeedTailSeq;

    public bool ExternalOverlayActive;

    public bool IsNvlOverlayOpen =>
        VnDialogue.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen && !VnDialogue.UiHidden;

    public bool HasModalOpen =>
        ExternalOverlayActive || OverlayStack.HasAnyOpen || PendingSaveConfirm is not null || VnDialogue.BacklogOpen || IsNvlOverlayOpen;

    public bool HasActiveTransitions =>
        OverlayStack.HasAnimating ||
        MathF.Abs(VnZoom - VnZoomTarget) > 0.001f ||
        VnDialogue.IsTyping || VnDialogue.AutoMode || VnDialogue.SkipMode ||
        VnDialogue.StageShakeTimer > 0f || VnDialogue.StageFlashAlpha > 0f ||
        FocusTransitionAlpha < 0.995f ||
        MathF.Abs(PortraitActionMenuProgress - (string.IsNullOrEmpty(PortraitActionMenuNpcId) ? 0f : 1f)) > 0.005f ||
        MathF.Abs(GalDialogueProgress - (GalDialogueVisible ? 1f : 0f)) > 0.005f ||
        MathF.Abs(LogScrollOffset - LogTargetScrollOffset) > 0.5f;

    public void Tick(float dt, bool reducedMotion = false)
    {
        float safeDt = Math.Clamp(dt, 0.0001f, 0.05f);
        Motion.BeginFrame(safeDt);

        if (!reducedMotion)
        {
            AmbientOrbitAngle += safeDt * 0.14f;
            if (AmbientOrbitAngle >= MathF.PI * 2f)
                AmbientOrbitAngle -= MathF.PI * 2f;
        }

        OverlayStack.Tick(safeDt, reducedMotion);
        if (VnZoom != VnZoomTarget)
        {
            VnZoom = reducedMotion ? VnZoomTarget : EgoOrbitalMotionPool.ExpSmooth(VnZoom, VnZoomTarget, 12f, safeDt);
            if (MathF.Abs(VnZoom - VnZoomTarget) <= 0.001f) VnZoom = VnZoomTarget;
        }

        FocusTransitionAlpha = reducedMotion ? 1f : EgoOrbitalMotionPool.ExpSmooth(FocusTransitionAlpha, 1f, 12f, safeDt);
        float portraitMenuTarget = string.IsNullOrEmpty(PortraitActionMenuNpcId) ? 0f : 1f;
        PortraitActionMenuProgress = reducedMotion
            ? portraitMenuTarget
            : EgoOrbitalMotionPool.ExpSmooth(PortraitActionMenuProgress, portraitMenuTarget, 18f, safeDt);
        if (portraitMenuTarget == 0f && PortraitActionMenuProgress < 0.004f)
            PortraitActionMenuProgress = 0f;

        float galDialogTarget = GalDialogueVisible ? 1f : 0f;
        GalDialogueProgress = reducedMotion
            ? galDialogTarget
            : EgoOrbitalMotionPool.ExpSmooth(GalDialogueProgress, galDialogTarget, 16f, safeDt);
        if (galDialogTarget == 0f && GalDialogueProgress < 0.004f)
            GalDialogueProgress = 0f;

        LogScrollOffset = reducedMotion ? LogTargetScrollOffset : EgoOrbitalMotionPool.ExpSmooth(LogScrollOffset, LogTargetScrollOffset, 18f, safeDt);

        if (WheelPageAccum != 0f)
        {
            _wheelPageIdleTimer += safeDt;
            if (_wheelPageIdleTimer >= 0.28f)
            {
                WheelPageAccum = 0f;
                _wheelPageIdleTimer = 0f;
            }
        }

        if (ToastTimer > 0f)
        {
            ToastTimer -= safeDt;
            ToastAlpha = EgoOrbitalMotionPool.ExpSmooth(ToastAlpha, 1f, 14f, safeDt);
        }
        else
        {
            ToastAlpha = EgoOrbitalMotionPool.ExpSmooth(ToastAlpha, 0f, 10f, safeDt);
            if (ToastAlpha < 0.005f) ToastAlpha = 0f;
        }
    }

    public void ShowToast(string message, float duration = 3.2f)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        ToastText = message;
        ToastTimer = 0f;
        ToastAlpha = 0f;
        EgoProThemes.NotifyToast(message, "", EgoStatusIntent.Info, MathF.Max(1.8f, duration));
    }

    public void OpenIncidentModal(ExplorationIncidentSnapshot inc)
    {
        ActiveIncidentModal = inc;
        ActiveIncidentLocationText = ViewText.Format("ui.exploration.exploration_ego_ui_state.open_incident_modal", ("district_name", inc.DistrictName), ("room_name", inc.RoomName));
        ActiveIncidentRewardText = string.IsNullOrEmpty(inc.RewardCardName)
            ? ViewText.Format("ui.exploration.exploration_ego_ui_state.open_incident_modal.2", ("reward_dp", inc.RewardDp), ("reward_reputation", inc.RewardReputation))
            : ViewText.Format("ui.exploration.exploration_ego_ui_state.open_incident_modal.3", ("reward_dp", inc.RewardDp), ("reward_reputation", inc.RewardReputation), ("reward_card_rarity", inc.RewardCardRarity), ("reward_card_name", inc.RewardCardName));
    }

    public void CloseAllOverlays(bool snapProgress = false)
    {
        SystemMenuOpen = false;
        ActionDockExpanded = false;
        PickingParticipants = false;
        RoomRosterDrawerOpen = false;
        PortraitActionMenuNpcId = "";
        if (snapProgress) PortraitActionMenuProgress = 0f;
        PlayerPortraitPickerOpen = false;
        CgGalleryState.CloseViewerIfOpen();
        PendingSaveConfirm = null;
        AlterSpherePendingConfirm = null;
        AlterSphereDragging = false;
        _pendingWagerLaunch = null;
        _activeIncidentModal = null;
        OverlayStack.Clear(snapProgress);
        VnDialogue.BacklogOpen = false;
        if (VnDialogue.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen)
            VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
    }

    public void ApplySnapshot(ExplorationUiSnapshot snap)
    {
        bool roomChanged = !string.Equals(_lastRoomId, snap.RoomId, StringComparison.Ordinal);
        bool targetChanged = Snapshot is null || !string.Equals(Snapshot.SelectedTargetId, snap.SelectedTargetId, StringComparison.Ordinal);
        Snapshot = snap;
        AppliedRevision = snap.Revision;

        if (roomChanged)
        {
            _lastRoomId = snap.RoomId;
            PortraitActionMenuNpcId = "";
            GalDialogueVisible = false;
            _pendingGalKojoBeats.Clear();
            Motion.TriggerStaggerWave();
        }
        else if (!string.IsNullOrEmpty(PortraitActionMenuNpcId) &&
                 !snap.PresentNpcs.Any(n => string.Equals(n.Id, PortraitActionMenuNpcId, StringComparison.Ordinal)))
        {
            PortraitActionMenuNpcId = "";
        }

        if (targetChanged)
            FocusTransitionAlpha = 0.25f;

        // Top Bar pre-formatted strings (concise -> ZERO "..." clipping!)
        DayText = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot", ("day", snap.Day));
        ClockText = snap.ClockText;
        FullDateClockText = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.2", ("day", snap.Day), ("weekday", snap.Weekday), ("clock_text", snap.ClockText), ("time_slot_label", snap.TimeSlotLabel), ("weather_label", snap.WeatherLabel));
        DayWeatherText = $"{snap.Weekday} · {snap.TimeSlotLabel} · {snap.WeatherLabel}";
        LocationCoordText = $"{snap.CurrentCityName} · {snap.DistrictName} · {snap.RoomName}";
        MasterHeaderText = $"{snap.PlayerName} [{snap.PlayerGenderLabel}]";
        StaminaText = $"{snap.Stamina}/{snap.MaxStamina}";
        StaminaRatio = snap.MaxStamina > 0 ? Math.Clamp(snap.Stamina / (float)snap.MaxStamina, 0f, 1f) : 0f;
        SpiritText = $"{snap.Spirit}/{snap.MaxSpirit}";
        SpiritRatio = snap.MaxSpirit > 0 ? Math.Clamp(snap.Spirit / (float)snap.MaxSpirit, 0f, 1f) : 0f;
        DpText = $"{snap.DpCoins} DP";
        RepText = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.3", ("reputation", snap.Reputation));
        PartySummaryText = snap.MaxPartySize > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.4", ("party_count", snap.PartyCount), ("max_party_size", snap.MaxPartySize)) : ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.5", ("party_count", snap.PartyCount));
        ShopBadgeText = snap.ShopIsOpen && snap.ShopCustomerCount > 0
            ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.6", ("shop_customer_count", snap.ShopCustomerCount))
            : ViewText.Get("ui.exploration.exploration_ego_ui_state.apply_snapshot.7");
        ResonanceBuffText = snap.ResonanceBuffSeconds > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.8", ("resonance_buff_seconds", snap.ResonanceBuffSeconds)) : "";
        WeatherIconId = ResolveIcon(snap.WeatherIconKey, EgoOrbitalPalette.ChampagneGold);
        PresentCountText = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.9", ("count", snap.PresentNpcs.Count));

        // Focused target strings
        if (snap.FocusedTarget is { } ft)
        {
            FocusedFavorPercentText = $"{ft.FavorabilityPercent}%";
            FocusedFavorDetailText = $"{ft.FavorabilityPercent}% · {ft.FavorRank}";
            FocusedMetaText = $"{ft.Title} · {ft.GenderLabel}";
            FocusedDeckText = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.10", ("preferred_deck_name", ft.PreferredDeckName));
            FocusedMoodText = $"{ft.Mood}%";
            FocusedMoodRatio = Math.Clamp(ft.Mood / 100f, 0f, 1f);
        }
        else
        {
            FocusedFavorPercentText = "—";
            FocusedFavorDetailText = ViewText.Get("ui.exploration.exploration_ego_ui_state.apply_snapshot.11");
            FocusedMetaText = snap.RoomName;
            FocusedDeckText = "";
            FocusedMoodText = "";
            FocusedMoodRatio = 0f;
        }

        // Present NPCs cache
        int npCount = Math.Min(MaxCachedNpcs, snap.PresentNpcs.Count);
        for (int i = 0; i < npCount; i++)
        {
            TargetNpcSnapshot n = snap.PresentNpcs[i];
            EgoColor col = EgoColor.FromHex(n.AccentHex, EgoOrbitalPalette.ElectricCyan);
            PresentNpcColors[i] = col;
            PresentNpcMoodIconIds[i] = ResolveIcon(n.MoodIconKey, EgoOrbitalPalette.SoftCyan);
            PresentNpcBadgeLabels[i] = n.IsSelected ? $"★ {n.ShortName}" : n.ShortName;
            PresentNpcFavorTexts[i] = ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.12", ("favorability_percent", n.FavorabilityPercent));
        }

        // Party Companions cache (unlimited companions, up to MaxCachedNpcs = 128!)
        int pCount = Math.Min(MaxCachedNpcs, snap.PartyCompanions.Count);
        for (int i = 0; i < pCount; i++)
        {
            TargetNpcSnapshot c = snap.PartyCompanions[i];
            PartyColors[i] = EgoColor.FromHex(c.AccentHex, EgoOrbitalPalette.ElectricCyan);
            PartyRoleTexts[i] = c.IsLeadPartner ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.13", ("short_name", c.ShortName)) : ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.14", ("short_name", c.ShortName));
        }

        _dockRevision = -1;
        if (ActiveCommandCategoryIdx >= (snap.CommandCategories?.Count ?? 0))
            ActiveCommandCategoryIdx = 0;

        // Radial Menu items cache
        RadialItemCount = Math.Min(8, snap.RadialCommands.Count);
        for (int i = 0; i < RadialItemCount; i++)
        {
            CommandButtonSnapshot rc = snap.RadialCommands[i];
            EgoColor col = rc.IsDuelPrimary
                ? EgoOrbitalPalette.ChampagneGold
                : EgoColor.FromHex(rc.AccentHex, EgoOrbitalPalette.ElectricCyan);
            ulong iconId = ResolveIcon(rc.IconKey, EgoColor.White);
            RadialItems[i] = new EgoRadialItem(rc.Code, rc.Label, rc.CodeText, iconId, col, rc.Enabled);
        }

        // Radar Node-Graph Minimap cache (supports arbitrary N room nodes!)
        RadarCellCount = Math.Min(MaxCachedRadarNodes, snap.MinimapCells.Count);
        for (int i = 0; i < RadarCellCount; i++)
        {
            MinimapCellSnapshot m = snap.MinimapCells[i];
            RadarCells[i] = new EgoRadarCell(
                m.GridX, m.GridY, m.Exists, m.IsVisited, m.IsRevealed, m.IsCurrent, m.IsAdjacent,
                m.NpcCount, m.HasIncident, m.IsUrgentIncident, m.MarkerGlyph, m.RoomName,
                EgoColor.FromHex(m.AccentHex, EgoOrbitalPalette.ElectricCyan));
            RadarNpcTexts[i] = m.NpcCount > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.15", ("npc_count", m.NpcCount)) : "";
        }

        // Narrative Logs pre-formatted headers
        int lCount = Math.Min(MaxCachedLogs, snap.NarrativeLogs.Count);
        int startOffset = snap.NarrativeLogs.Count - lCount;
        int tailSeq = lCount > 0 ? snap.NarrativeLogs[^1].Seq : 0;
        for (int i = 0; i < lCount; i++)
        {
            ExplorationLogEntrySnapshot log = snap.NarrativeLogs[startOffset + i];
            LogAccentColors[i] = EgoColor.FromHex(log.AccentHex, EgoOrbitalPalette.ElectricCyan);
            LogHeaderTexts[i] = log.Kind switch
            {
                "divider" => $"{log.Timestamp}  ·  {log.Text}",
                "incident" => $"{log.TagLabel}  ·  {log.Timestamp}",
                "npc_speech" => log.SpeakerName,
                "player_speech" => log.SpeakerName,
                "thought" => string.IsNullOrEmpty(log.TagLabel) ? ViewText.Get("ui.exploration.exploration_ego_ui_state.apply_snapshot.16") : log.TagLabel,
                _ => $"{log.Timestamp}  {log.Text}",
            };
            LogFavorTexts[i] = log.Favorability >= 0 ? $"♡ {log.Favorability}" : "";
        }
        if (tailSeq != _lastFeedTailSeq)
        {
            _lastFeedTailSeq = tailSeq;
            AutoPinLogBottom = true;
        }

        // Incidents cache
        int incCount = Math.Min(MaxCachedIncidents, snap.Incidents.Count);
        for (int i = 0; i < incCount; i++)
        {
            ExplorationIncidentSnapshot inc = snap.Incidents[i];
            IncidentColors[i] = EgoColor.FromHex(inc.AccentHex, EgoOrbitalPalette.ElectricCyan);
            IncidentSubTexts[i] = inc.IsInCurrentRoom
                ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.17", ("room_name", inc.RoomName), ("reward_dp", inc.RewardDp))
                : $"{inc.RoomName} · +{inc.RewardDp} DP";
            IncidentRewardTexts[i] = string.IsNullOrEmpty(inc.RewardCardName)
                ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.18", ("reward_dp", inc.RewardDp), ("reward_reputation", inc.RewardReputation))
                : $"+{inc.RewardDp} DP · [{inc.RewardCardRarity}] {inc.RewardCardName}";
        }

        // Keep active incident modal synchronized if resolved externally
        if (ActiveIncidentModal is not null)
        {
            ExplorationIncidentSnapshot? stillActive = null;
            for (int i = 0; i < snap.Incidents.Count; i++)
            {
                if (string.Equals(snap.Incidents[i].IncidentId, ActiveIncidentModal.IncidentId, StringComparison.Ordinal))
                {
                    stillActive = snap.Incidents[i];
                    break;
                }
            }
            ActiveIncidentModal = stillActive;
        }

        // Transit districts cache
        int tCount = Math.Min(MaxCachedDistricts, snap.TransitDistricts.Count);
        for (int i = 0; i < tCount; i++)
        {
            TransitDistrictSnapshot td = snap.TransitDistricts[i];
            TransitColors[i] = EgoColor.FromHex(td.AccentHex, EgoOrbitalPalette.ElectricCyan);
            TransitMetaTexts[i] = td.IncidentCount > 0
                ? ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.19", ("npc_count", td.NpcCount), ("incident_count", td.IncidentCount))
                : ViewText.Format("ui.exploration.exploration_ego_ui_state.apply_snapshot.20", ("npc_count", td.NpcCount));
        }

        SyncLatestNarrativeToVn(snap, revealSpeech: !roomChanged && !HasModalOpen);
    }

    public void SyncLatestNarrativeToVn(ExplorationUiSnapshot snap, bool forceInstant = false, bool revealSpeech = false)
    {
        if (VnTheaterActive)
            return;

        // Seed initial VN backlog from recent narrative logs once so "回顾" is never empty
        if (VnDialogue.Backlog.Count == 0 && snap.NarrativeLogs.Count > 0)
        {
            int seedStart = Math.Max(0, snap.NarrativeLogs.Count - 24);
            for (int i = seedStart; i < snap.NarrativeLogs.Count; i++)
            {
                ExplorationLogEntrySnapshot entry = snap.NarrativeLogs[i];
                if (string.Equals(entry.Kind, "divider", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.Kind, "thought", StringComparison.OrdinalIgnoreCase)
                    || string.IsNullOrWhiteSpace(entry.Text))
                {
                    continue;
                }
                string spk = !string.IsNullOrWhiteSpace(entry.SpeakerName)
                    ? entry.SpeakerName
                    : $"{snap.DistrictName} · {snap.RoomName}";
                VnDialogue.Backlog.Add(new EgoDialogueBacklogEntry(
                    $"log_{entry.Seq}",
                    $"log_{entry.Seq}",
                    spk,
                    entry.Text,
                    string.IsNullOrWhiteSpace(entry.AccentHex) ? "#38BDF8" : entry.AccentHex,
                    entry.Timestamp ?? snap.ClockText,
                    "",
                    "",
                    "",
                    entry.SpeakerId ?? ""));
            }
        }

        // Find latest seq overall so we detect ALL newly appended kojo beats from an interaction
        int maxLogSeq = -1;
        for (int i = snap.NarrativeLogs.Count - 1; i >= 0; i--)
        {
            if (snap.NarrativeLogs[i].Seq > maxLogSeq)
                maxLogSeq = snap.NarrativeLogs[i].Seq;
        }
        if (maxLogSeq < 0)
            return;

        if (!forceInstant && VnDialogue.CurrentLine is not null && maxLogSeq == _lastVnSyncedLogSeq)
            return;

        bool initialSeed = _lastVnSyncedLogSeq <= 0 || forceInstant;
        int prevSeq = _lastVnSyncedLogSeq;
        _lastVnSyncedLogSeq = maxLogSeq;

        // Helper to build a single EgoDialogueLine from a narrative log entry (+ optional attached thought)
        EgoDialogueLine BuildLineFromLog(ExplorationLogEntrySnapshot entry, string thoughtText)
        {
            bool isNarration = string.Equals(entry.Kind, "narration", StringComparison.OrdinalIgnoreCase);
            bool isSystem = string.Equals(entry.Kind, "system", StringComparison.OrdinalIgnoreCase);
            string speaker = !string.IsNullOrWhiteSpace(entry.SpeakerName)
                ? entry.SpeakerName
                : (isNarration
                    ? $"{snap.DistrictName} · {snap.RoomName}"
                    : (isSystem ? ViewText.Get("ui.exploration.exploration_ego_ui_state.sync_latest_narrative_to_vn.speaker") : (snap.FocusedTarget?.Name ?? $"{snap.DistrictName} · {snap.RoomName}")));
            string rawBody = !string.IsNullOrWhiteSpace(entry.Text) ? entry.Text : snap.RoomDescription;
            if (isNarration && !string.IsNullOrWhiteSpace(entry.HighlightQuote) &&
                !rawBody.Contains(entry.HighlightQuote, StringComparison.Ordinal))
            {
                rawBody = $"{rawBody}\n{entry.HighlightQuote}";
            }
            string accentHex = !string.IsNullOrWhiteSpace(entry.AccentHex) ? entry.AccentHex : snap.DistrictAccentHex;
            string ts = entry.Timestamp ?? snap.ClockText;
            string speakerKey = !string.IsNullOrWhiteSpace(entry.SpeakerName)
                ? (entry.SpeakerId ?? "")
                : (isNarration || isSystem ? "" : (snap.FocusedTarget?.Id ?? ""));

            return EgoDialogueParser.ParseLine(
                id: $"log_{entry.Seq}",
                character: speaker,
                rawText: rawBody,
                accentHex: string.IsNullOrWhiteSpace(accentHex) ? "#38BDF8" : accentHex,
                timestamp: ts,
                thoughtText: thoughtText,
                speakerKey: speakerKey);
        }

        // 1. Multi-beat kojo playback when new entries arrive after player interaction!
        if (!initialSeed && maxLogSeq > prevSeq)
        {
            var storyBeats = new List<(ExplorationLogEntrySnapshot Entry, string Thought)>(8);
            ExplorationLogEntrySnapshot? fallbackSystem = null;
            for (int i = 0; i < snap.NarrativeLogs.Count; i++)
            {
                ExplorationLogEntrySnapshot e = snap.NarrativeLogs[i];
                if (e.Seq <= prevSeq || string.IsNullOrWhiteSpace(e.Text))
                    continue;
                if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
                {
                    if (storyBeats.Count > 0)
                    {
                        var last = storyBeats[^1];
                        storyBeats[^1] = (last.Entry, string.IsNullOrEmpty(last.Thought) ? e.Text : $"{last.Thought} / {e.Text}");
                    }
                    continue;
                }
                if (string.Equals(e.Kind, "system", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackSystem = e;
                    continue;
                }
                // narration / npc_speech / player_speech / incident -> play every kojo beat in order!
                storyBeats.Add((e, ""));
            }

            if (storyBeats.Count > 0)
            {
                // 一次互动可以在台词后追加心声、时间变化及系统结算。按整批判断是否需要显示对话。
                if (revealSpeech && storyBeats.Any(b => b.Entry.Kind is "npc_speech" or "player_speech" || !string.IsNullOrEmpty(b.Entry.SpeakerId)))
                    GalDialogueVisible = true;
                _pendingGalKojoBeats.Clear();
                for (int i = 1; i < storyBeats.Count; i++)
                    _pendingGalKojoBeats.Enqueue(BuildLineFromLog(storyBeats[i].Entry, storyBeats[i].Thought));

                VnDialogue.SetLine(BuildLineFromLog(storyBeats[0].Entry, storyBeats[0].Thought), instant: false);
                return;
            }
            if (fallbackSystem is not null)
            {
                _pendingGalKojoBeats.Clear();
                VnDialogue.SetLine(BuildLineFromLog(fallbackSystem, ""), instant: false);
                return;
            }
        }

        // 2. Initial / forceInstant sync: prefer the latest real story/speech line over trailing system summary
        ExplorationLogEntrySnapshot? latestStory = null;
        ExplorationLogEntrySnapshot? latestAny = null;
        ExplorationLogEntrySnapshot? latestThought = null;
        for (int i = snap.NarrativeLogs.Count - 1; i >= 0; i--)
        {
            ExplorationLogEntrySnapshot e = snap.NarrativeLogs[i];
            if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(e.Text))
                continue;
            if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
            {
                latestThought ??= e;
                continue;
            }
            latestAny ??= e;
            if (!string.Equals(e.Kind, "system", StringComparison.OrdinalIgnoreCase))
            {
                latestStory = e;
                break;
            }
        }

        ExplorationLogEntrySnapshot? chosen = latestStory ?? latestAny;
        if (chosen is not null)
        {
            VnDialogue.SetLine(BuildLineFromLog(chosen, latestThought?.Text ?? ""), instant: initialSeed);
        }
        else
        {
            EgoDialogueLine fallbackLine = EgoDialogueParser.ParseLine(
                id: $"log_{maxLogSeq}",
                character: snap.FocusedTarget?.Name ?? $"{snap.DistrictName} · {snap.RoomName}",
                rawText: snap.RoomDescription,
                accentHex: string.IsNullOrWhiteSpace(snap.DistrictAccentHex) ? "#38BDF8" : snap.DistrictAccentHex,
                timestamp: snap.ClockText,
                thoughtText: "",
                speakerKey: snap.FocusedTarget?.Id ?? "");
            VnDialogue.SetLine(fallbackLine, instant: initialSeed);
        }
    }

    public static ulong ResolveIcon(string key, EgoColor tint)
    {
        CyberIcon icon = key switch
        {
            "swords" => CyberIcon.Swords,
            "shield" => CyberIcon.Shield,
            "users" => CyberIcon.Users,
            "user-round" => CyberIcon.UserRound,
            "gem" => CyberIcon.Gem,
            "compass" => CyberIcon.Compass,
            "layers" => CyberIcon.Layers,
            "book-open" => CyberIcon.BookOpen,
            "scroll-text" => CyberIcon.ScrollText,
            "search" => CyberIcon.Search,
            "sparkles" => CyberIcon.Sparkles,
            "crown" => CyberIcon.Crown,
            "home" => CyberIcon.Home,
            "heart" => CyberIcon.Heart,
            "clock" => CyberIcon.Clock,
            "star" => CyberIcon.Star,
            "zap" => CyberIcon.Zap,
            "save" => CyberIcon.Save,
            "x" => CyberIcon.X,
            "triangle-alert" => CyberIcon.TriangleAlert,
            _ => CyberIcon.Sparkles,
        };
        return CyberIcons.PackTextureId(icon, tint);
    }
}
