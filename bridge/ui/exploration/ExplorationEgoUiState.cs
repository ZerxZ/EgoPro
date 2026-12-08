using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 探索界面的三种独立交互模式（顶栏一键无损切换，全部共用实时主题、纯 C# 后端状态与解耦弹窗）：
/// <list type="number">
///   <item><see cref="GalSlg"/> — 传统 SLG / Gal 立绘互动模式（全幅 16:9 场景原画 + 差分立绘舞台 + 底部对话栏 + 右上肉鸽小地图 + 分类 12 按钮）；</item>
///   <item><see cref="ThreeColumnChronicle"/> — 参考三栏书页模式（Lilith's Throne 经典三栏：左栏角色数值/左下肉鸽方格地图，中栏彩色小说文本流+底部 5×3 1-5/Shift/Ctrl 快捷键动作矩阵，右栏安全区/在场角色/附近设施/事件日志）；</item>
///   <item><see cref="EraClassic"/> — eraOCG2 经典纯文指令模式（左 72% 连续终端 + [100]~[400] 指令矩阵，右 28% MASTER/TARGET/肉鸽小地图/星辉电报）。</item>
/// </list>
/// </summary>
public enum ExplorationInteractionMode
{
    GalSlg = 0,
    ThreeColumnChronicle = 1,
    EraClassic = 2,
}

/// <summary>
/// Pre-allocated, zero-GC view state for <see cref="ExplorationEgoUiHost"/>.
/// All dynamic display strings, icon IDs, radar cells, and radial menu descriptors are cached
/// exclusively inside <see cref="ApplySnapshot"/> whenever the backend pushes a new immutable
/// <see cref="ExplorationUiSnapshot"/> — guaranteeing 0 string/array/closure allocations per frame at 120Hz+.
/// </summary>
public sealed class ExplorationEgoUiState
{
    public const int MaxCachedLogs = 64;
    public const int MaxCachedIncidents = 8;
    public const int MaxCachedNpcs = 12;
    public const int MaxCachedDistricts = 48;
    public const int MaxCachedRadarNodes = 32;
    public const int MaxCommandCategories = 8;
    public const int MaxCommandsPerCategory = 15;

    public readonly EgoOrbitalMotionPool Motion = new(384);
    public readonly EgoDialogueState VnDialogue = new();
    public bool VnTheaterActive;
    public EgoDialogueScriptRunner? ActiveVnRunner;
    private int _lastVnSyncedLogSeq;

    public ExplorationUiSnapshot? Snapshot { get; private set; }
    public int AppliedRevision { get; private set; } = -1;

    // Pre-formatted zero-GC strings (rebuilt ONLY on snapshot change)
    public string DayText { get; private set; } = "第 1 日";
    public string ClockText { get; private set; } = "08:30";
    public string FullDateClockText { get; private set; } = "第 1 日 周一 08:30 · 清晨";
    public string DayWeatherText { get; private set; } = "周一 · 清晨 · 晴朗";
    public string LocationCoordText { get; private set; } = "星辉城区 · 星辉决斗大厅 (1,1)";
    public string MasterHeaderText { get; private set; } = "MASTER · 玩家 (男性)";
    public string StaminaText { get; private set; } = "100/100";
    public float StaminaRatio { get; private set; } = 1f;
    public string SpiritText { get; private set; } = "100/100";
    public float SpiritRatio { get; private set; } = 1f;
    public string DpText { get; private set; } = "420 DP";
    public string RepText { get; private set; } = "口碑 10";
    public string PartySummaryText { get; private set; } = "同行 0/3";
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

    public readonly ulong[] CommandIconIds = new ulong[MaxCommandsPerCategory];
    public readonly EgoColor[] CommandAccents = new EgoColor[MaxCommandsPerCategory];
    public readonly ulong[,] CategoryCommandIconIds = new ulong[MaxCommandCategories, MaxCommandsPerCategory];
    public readonly EgoColor[,] CategoryCommandAccents = new EgoColor[MaxCommandCategories, MaxCommandsPerCategory];
    public readonly ulong[] CategoryTabIconIds = new ulong[MaxCommandCategories];
    public readonly EgoColor[] CategoryTabAccents = new EgoColor[MaxCommandCategories];
    public int ActiveCommandCategoryIdx;

    public readonly EgoColor[] PresentNpcColors = new EgoColor[MaxCachedNpcs];
    public readonly ulong[] PresentNpcMoodIconIds = new ulong[MaxCachedNpcs];
    public readonly string[] PresentNpcBadgeLabels = new string[MaxCachedNpcs];
    public readonly string[] PresentNpcFavorTexts = new string[MaxCachedNpcs];

    public readonly EgoColor[] PartyColors = new EgoColor[4];
    public readonly string[] PartyRoleTexts = new string[4];

    public readonly string[] LogHeaderTexts = new string[MaxCachedLogs];
    public readonly string[] LogFavorTexts = new string[MaxCachedLogs];
    public readonly EgoColor[] LogAccentColors = new EgoColor[MaxCachedLogs];

    public readonly string[] IncidentSubTexts = new string[MaxCachedIncidents];
    public readonly string[] IncidentRewardTexts = new string[MaxCachedIncidents];
    public readonly EgoColor[] IncidentColors = new EgoColor[MaxCachedIncidents];

    public readonly string[] TransitMetaTexts = new string[MaxCachedDistricts];
    public readonly EgoColor[] TransitColors = new EgoColor[MaxCachedDistricts];

    // Pure-float 120Hz animation channels (frame-rate independent exponential smoothing)
    public bool RadialMenuOpen;
    public float RadialMenuProgress;
    public EgoVec2 RadialCenter;

    public bool TransitOverlayOpen;
    public float TransitOverlayProgress;
    public string ViewedOverworldCityId = "";
    public bool OverworldWorldAtlasMode;

    public bool CharInfoOverlayOpen;
    public float CharInfoOverlayProgress;
    public int DossierActiveTab; // 0 = ① 基础情报与素質, 1 = ③ 卡灵召唤与店员 (450), 2 = ② 卡组与羁绊阶梯
    public string DossierSelectedNpcId = "";
    public int DossierRosterFilter; // 0 = 全部, 1 = 同室, 2 = 同行, 3 = 卡灵
    public float DossierRosterScroll;

    public bool PlayerSheetOverlayOpen;
    public float PlayerSheetOverlayProgress;

    public bool DungeonOverlayOpen;
    public float DungeonOverlayProgress;
    public DungeonRunSnapshot? DungeonSnapshot;

    public bool SaveLoadOverlayOpen;
    public float SaveLoadOverlayProgress;
    public int SaveLoadModeTab; // 0 = 保存存档, 1 = 读取存档
    public int SaveLoadAreaTab; // 0 = [101] 一般保存区域 (10 页 × 10 槽 = 01..100), 1 = [102] 自动保存区域 (#AUTO + A01..A09)
    public int SaveLoadPageIndex; // 0..9 (Page 1..Page 10)
    public WorldSaveSlotCatalog? WorldSaveCatalog;

    public PendingExplorationDuelLaunch? PendingWagerLaunch;
    public float WagerModalProgress;
    public string SelectedWagerKind = "friendly";

    public ExplorationIncidentSnapshot? ActiveIncidentModal;
    public float IncidentModalProgress;
    public string ActiveIncidentLocationText { get; private set; } = "";
    public string ActiveIncidentRewardText { get; private set; } = "";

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
    public ExplorationInteractionMode InteractionMode = ExplorationInteractionMode.GalSlg;
    public bool GalStagePortraitMode
    {
        get => InteractionMode == ExplorationInteractionMode.GalSlg;
        set => InteractionMode = value ? ExplorationInteractionMode.GalSlg : ExplorationInteractionMode.EraClassic;
    }
    public bool ShowBacklogHistory;
    public bool MiniRadarCollapsed;
    public readonly Dictionary<string, string> SelectedNpcOutfitTags = new(StringComparer.OrdinalIgnoreCase);
    public float AmbientOrbitAngle;
    public float FocusTransitionAlpha = 1f;
    public int HoveredRadarCellIndex = -1;

    private string _lastRoomId = "";
    private int _lastFeedTailSeq;

    public bool ExternalOverlayActive;

    public bool IsNvlOverlayOpen =>
        VnDialogue.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen && !VnDialogue.UiHidden;

    public bool HasModalOpen =>
        ExternalOverlayActive || RadialMenuOpen || TransitOverlayOpen || CharInfoOverlayOpen || PlayerSheetOverlayOpen || DungeonOverlayOpen || SaveLoadOverlayOpen || PendingWagerLaunch is not null || ActiveIncidentModal is not null || VnDialogue.BacklogOpen || IsNvlOverlayOpen;

    public void Tick(float dt)
    {
        float safeDt = Math.Clamp(dt, 0.0001f, 0.05f);
        Motion.BeginFrame(safeDt);

        AmbientOrbitAngle += safeDt * 0.14f;
        if (AmbientOrbitAngle >= MathF.PI * 2f)
            AmbientOrbitAngle -= MathF.PI * 2f;

        RadialMenuProgress = EgoOrbitalMotionPool.ExpSmooth(RadialMenuProgress, RadialMenuOpen ? 1f : 0f, 16f, safeDt);
        if (RadialMenuProgress < 0.002f && !RadialMenuOpen) RadialMenuProgress = 0f;

        TransitOverlayProgress = EgoOrbitalMotionPool.ExpSmooth(TransitOverlayProgress, TransitOverlayOpen ? 1f : 0f, 15f, safeDt);
        if (TransitOverlayProgress < 0.002f && !TransitOverlayOpen) TransitOverlayProgress = 0f;

        CharInfoOverlayProgress = EgoOrbitalMotionPool.ExpSmooth(CharInfoOverlayProgress, CharInfoOverlayOpen ? 1f : 0f, 15f, safeDt);
        if (CharInfoOverlayProgress < 0.002f && !CharInfoOverlayOpen) CharInfoOverlayProgress = 0f;

        PlayerSheetOverlayProgress = EgoOrbitalMotionPool.ExpSmooth(PlayerSheetOverlayProgress, PlayerSheetOverlayOpen ? 1f : 0f, 15f, safeDt);
        if (PlayerSheetOverlayProgress < 0.002f && !PlayerSheetOverlayOpen) PlayerSheetOverlayProgress = 0f;

        DungeonOverlayProgress = EgoOrbitalMotionPool.ExpSmooth(DungeonOverlayProgress, DungeonOverlayOpen ? 1f : 0f, 15f, safeDt);
        if (DungeonOverlayProgress < 0.002f && !DungeonOverlayOpen) DungeonOverlayProgress = 0f;

        SaveLoadOverlayProgress = EgoOrbitalMotionPool.ExpSmooth(SaveLoadOverlayProgress, SaveLoadOverlayOpen ? 1f : 0f, 15f, safeDt);
        if (SaveLoadOverlayProgress < 0.002f && !SaveLoadOverlayOpen) SaveLoadOverlayProgress = 0f;

        WagerModalProgress = EgoOrbitalMotionPool.ExpSmooth(WagerModalProgress, PendingWagerLaunch is not null ? 1f : 0f, 16f, safeDt);
        if (WagerModalProgress < 0.002f && PendingWagerLaunch is null) WagerModalProgress = 0f;

        IncidentModalProgress = EgoOrbitalMotionPool.ExpSmooth(IncidentModalProgress, ActiveIncidentModal is not null ? 1f : 0f, 16f, safeDt);
        if (IncidentModalProgress < 0.002f && ActiveIncidentModal is null) IncidentModalProgress = 0f;

        FocusTransitionAlpha = EgoOrbitalMotionPool.ExpSmooth(FocusTransitionAlpha, 1f, 12f, safeDt);

        LogScrollOffset = EgoOrbitalMotionPool.ExpSmooth(LogScrollOffset, LogTargetScrollOffset, 18f, safeDt);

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
        ToastTimer = duration;
    }

    public void OpenIncidentModal(ExplorationIncidentSnapshot inc)
    {
        ActiveIncidentModal = inc;
        ActiveIncidentLocationText = $"发生地点：{inc.DistrictName} · {inc.RoomName}";
        ActiveIncidentRewardText = string.IsNullOrEmpty(inc.RewardCardName)
            ? $"结算奖励：+{inc.RewardDp} DP  ·  口碑 +{inc.RewardReputation}"
            : $"结算奖励：+{inc.RewardDp} DP  ·  口碑 +{inc.RewardReputation}  ·  [{inc.RewardCardRarity}]「{inc.RewardCardName}」";
    }

    public void CloseAllOverlays()
    {
        RadialMenuOpen = false;
        TransitOverlayOpen = false;
        CharInfoOverlayOpen = false;
        PlayerSheetOverlayOpen = false;
        DungeonOverlayOpen = false;
        SaveLoadOverlayOpen = false;
        PendingWagerLaunch = null;
        ActiveIncidentModal = null;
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
            Motion.TriggerStaggerWave();
        }
        if (targetChanged)
            FocusTransitionAlpha = 0.25f;

        // Top Bar pre-formatted strings (concise -> ZERO "..." clipping!)
        DayText = $"第 {snap.Day} 日";
        ClockText = snap.ClockText;
        FullDateClockText = $"第{snap.Day}日 {snap.Weekday} {snap.ClockText} · {snap.TimeSlotLabel}{snap.WeatherLabel[..1]}";
        DayWeatherText = $"{snap.Weekday} · {snap.TimeSlotLabel} · {snap.WeatherLabel}";
        LocationCoordText = $"{snap.CurrentCityName} · {snap.DistrictName} · {snap.RoomName}";
        MasterHeaderText = $"{snap.PlayerName} [{snap.PlayerGenderLabel}]";
        StaminaText = $"{snap.Stamina}/{snap.MaxStamina}";
        StaminaRatio = snap.MaxStamina > 0 ? Math.Clamp(snap.Stamina / (float)snap.MaxStamina, 0f, 1f) : 0f;
        SpiritText = $"{snap.Spirit}/{snap.MaxSpirit}";
        SpiritRatio = snap.MaxSpirit > 0 ? Math.Clamp(snap.Spirit / (float)snap.MaxSpirit, 0f, 1f) : 0f;
        DpText = $"{snap.DpCoins} DP";
        RepText = $"口碑 {snap.Reputation}";
        PartySummaryText = $"同行 {snap.PartyCount}/{snap.MaxPartySize}";
        ShopBadgeText = snap.ShopIsOpen && snap.ShopCustomerCount > 0
            ? $"卡店 ({snap.ShopCustomerCount}客)"
            : "卡店 [K]";
        ResonanceBuffText = snap.ResonanceBuffSeconds > 0 ? $"共鸣 +25% ({snap.ResonanceBuffSeconds}s)" : "";
        WeatherIconId = ResolveIcon(snap.WeatherIconKey, EgoOrbitalPalette.ChampagneGold);
        PresentCountText = $"同室 {snap.PresentNpcs.Count} 人";

        // Focused target strings
        if (snap.FocusedTarget is { } ft)
        {
            FocusedFavorPercentText = $"{ft.FavorabilityPercent}%";
            FocusedFavorDetailText = $"{ft.FavorabilityPercent}% · {ft.FavorRank}";
            FocusedMetaText = $"{ft.Title} · {ft.GenderLabel}";
            FocusedDeckText = $"卡组：{ft.PreferredDeckName}";
            FocusedMoodText = $"{ft.Mood}%";
            FocusedMoodRatio = Math.Clamp(ft.Mood / 100f, 0f, 1f);
        }
        else
        {
            FocusedFavorPercentText = "—";
            FocusedFavorDetailText = "暂无目标";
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
            PresentNpcFavorTexts[i] = $"好感 {n.FavorabilityPercent}%";
            if (!string.IsNullOrWhiteSpace(n.OutfitTag) && !SelectedNpcOutfitTags.ContainsKey(n.Id))
                SelectedNpcOutfitTags[n.Id] = n.OutfitTag;
        }

        // Party Companions cache
        int pCount = Math.Min(4, snap.PartyCompanions.Count);
        for (int i = 0; i < pCount; i++)
        {
            TargetNpcSnapshot c = snap.PartyCompanions[i];
            PartyColors[i] = EgoColor.FromHex(c.AccentHex, EgoOrbitalPalette.ElectricCyan);
            PartyRoleTexts[i] = c.IsLeadPartner ? $"{c.ShortName} · 主搭档" : $"{c.ShortName} · 同行";
        }

        // Command Matrix icons & accents (12 actions + 5 categorized tabs × 12 actions)
        int cCount = Math.Min(MaxCommandsPerCategory, snap.Commands.Count);
        for (int i = 0; i < cCount; i++)
        {
            CommandButtonSnapshot cmd = snap.Commands[i];
            EgoColor col = cmd.IsDuelPrimary
                ? EgoOrbitalPalette.ChampagneGold
                : EgoColor.FromHex(cmd.AccentHex, EgoOrbitalPalette.ElectricCyan);
            CommandAccents[i] = col;
            CommandIconIds[i] = ResolveIcon(cmd.IconKey, cmd.IsDuelPrimary ? EgoOrbitalPalette.WarmGold : EgoOrbitalPalette.SoftCyan);
        }

        IReadOnlyList<CommandCategorySnapshot> cats = snap.CommandCategories ?? [];
        int catCount = Math.Min(MaxCommandCategories, cats.Count);
        for (int ci = 0; ci < catCount; ci++)
        {
            CommandCategorySnapshot cat = cats[ci];
            EgoColor tCol = EgoColor.FromHex(cat.AccentHex, EgoOrbitalPalette.ElectricCyan);
            CategoryTabAccents[ci] = tCol;
            CategoryTabIconIds[ci] = ResolveIcon(cat.IconKey, tCol);
            int subCnt = Math.Min(MaxCommandsPerCategory, cat.Commands.Count);
            for (int j = 0; j < subCnt; j++)
            {
                CommandButtonSnapshot cmd = cat.Commands[j];
                EgoColor col = cmd.IsDuelPrimary
                    ? EgoOrbitalPalette.ChampagneGold
                    : EgoColor.FromHex(cmd.AccentHex, EgoOrbitalPalette.ElectricCyan);
                CategoryCommandAccents[ci, j] = col;
                CategoryCommandIconIds[ci, j] = ResolveIcon(cmd.IconKey, cmd.IsDuelPrimary ? EgoOrbitalPalette.WarmGold : EgoOrbitalPalette.SoftCyan);
            }
        }
        if (catCount > 0 && ActiveCommandCategoryIdx >= catCount)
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
            RadarNpcTexts[i] = m.NpcCount > 0 ? $"{m.NpcCount}人" : "";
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
                "thought" => string.IsNullOrEmpty(log.TagLabel) ? "✦ 心声" : log.TagLabel,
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
                ? $"{inc.RoomName} [同室] · +{inc.RewardDp} DP"
                : $"{inc.RoomName} · +{inc.RewardDp} DP";
            IncidentRewardTexts[i] = string.IsNullOrEmpty(inc.RewardCardName)
                ? $"+{inc.RewardDp} DP · 口碑 +{inc.RewardReputation}"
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
                ? $"常驻 {td.NpcCount} 人 · {td.IncidentCount} 紧急电报"
                : $"常驻 {td.NpcCount} 人";
        }

        SyncLatestNarrativeToVn(snap);
    }

    public void SyncLatestNarrativeToVn(ExplorationUiSnapshot snap, bool forceInstant = false)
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
                    ""));
            }
        }

        ExplorationLogEntrySnapshot? latestMain = null;
        ExplorationLogEntrySnapshot? latestThought = null;
        for (int i = snap.NarrativeLogs.Count - 1; i >= 0; i--)
        {
            ExplorationLogEntrySnapshot e = snap.NarrativeLogs[i];
            if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
            {
                latestThought ??= e;
                continue;
            }
            latestMain = e;
            break;
        }

        int latestSeq = latestMain?.Seq ?? -1;
        if (!forceInstant && VnDialogue.CurrentLine is not null && latestSeq == _lastVnSyncedLogSeq)
            return;

        bool firstSync = _lastVnSyncedLogSeq == 0 || forceInstant;
        _lastVnSyncedLogSeq = latestSeq;

        string speaker = latestMain is not null && !string.IsNullOrWhiteSpace(latestMain.SpeakerName)
            ? latestMain.SpeakerName
            : (snap.FocusedTarget?.Name ?? $"{snap.DistrictName} · {snap.RoomName}");
        string rawBody = latestMain is not null && !string.IsNullOrWhiteSpace(latestMain.Text)
            ? latestMain.Text
            : snap.RoomDescription;
        string accentHex = latestMain is not null && !string.IsNullOrWhiteSpace(latestMain.AccentHex)
            ? latestMain.AccentHex
            : snap.DistrictAccentHex;
        string ts = latestMain?.Timestamp ?? snap.ClockText;

        EgoDialogueLine line = EgoDialogueParser.ParseLine(
            id: $"log_{latestSeq}",
            character: speaker,
            rawText: rawBody,
            accentHex: string.IsNullOrWhiteSpace(accentHex) ? "#38BDF8" : accentHex,
            timestamp: ts,
            thoughtText: latestThought?.Text ?? "");

        VnDialogue.SetLine(line, instant: firstSync);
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
