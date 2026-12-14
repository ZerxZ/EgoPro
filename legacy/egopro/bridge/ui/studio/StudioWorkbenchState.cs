using EgoGui.Core;
using EgoGui.Spine;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Studio;

namespace EgoPro.GodotBridge.UI;

public enum StudioTopModule : byte
{
	ManifestManager = 0,     // 清单管理与分类启动
	ScriptEditor = 1,        // 剧本（LetsGal 四栏积木流）
	AssetsAndCharacters = 2, // 角色与资产总览（完整保留 .erc 数据库）
	NarrativeMap = 3,        // 叙事地图 / 变量管理 / 分支索引
	WorldMapEditor = 4,      // 开放世界多城市九宫格地图编辑器 (.erc)
	ModWorkshop = 5,         // Mod 编辑器与加载顺序管理
	ProjectSettings = 6,     // 工程清单设置与绿包发布
}

/// <summary>
/// 一体化「EgoPro 游戏与 Mod 创作工作台 & 清单管理器」统一状态容器（纯数据 + EgoGui 滚动状态）。
/// </summary>
public sealed class StudioWorkbenchState
{
	public readonly record struct ModuleTabMeta(StudioTopModule Module, string Label, CyberIcon Icon);

	public static readonly ModuleTabMeta[] TopModules =
	[
		new(StudioTopModule.ManifestManager, "清单管理", CyberIcon.Layers),
		new(StudioTopModule.ScriptEditor, "剧本", CyberIcon.ScrollText),
		new(StudioTopModule.AssetsAndCharacters, "资产与角色", CyberIcon.Users),
		new(StudioTopModule.NarrativeMap, "剧情图", CyberIcon.Sparkles),
		new(StudioTopModule.WorldMapEditor, "世界地图", CyberIcon.Compass),
		new(StudioTopModule.ModWorkshop, "Mod 工坊", CyberIcon.FolderOpen),
		new(StudioTopModule.ProjectSettings, "工程发布", CyberIcon.Settings),
	];

	public StudioTopModule ActiveModule = StudioTopModule.ScriptEditor;
	public string ActiveProjectRoot = "";
	public string ActiveProjectDisplayPath = ".";
	public string ActiveEditingScope = "core"; // "core" or selected Mod folder name
	public string ActiveEditingRoot = "";

	// Embedded full Character Database Editor state (100% preserved!)
	public readonly CharacterEditorState Characters = new();
	// Isolated Open-World Map Editor state
	public readonly StudioWorldMapEditorState WorldMap = new();

	// -------------------------------------------------------------------------
	// Module 0: Categorized Launch Manifests Manager
	// -------------------------------------------------------------------------
	public StudioLaunchManifestStoreFile ManifestStore = new();
	public string ManifestCategoryFilter = "all";
	public string SelectedManifestId = "";
	public StudioLaunchManifest ManifestDraft = new();
	public bool ManifestDraftDirty;
	public readonly EgoClampedScrollState ManifestListScroll = new();
	public readonly EgoClampedScrollState ManifestDetailScroll = new();

	public EgoRect MfNameRect;
	public EgoRect MfDescRect;
	public EgoRect MfRootRect;
	public EgoRect MfEntryRect;

	// New External Project quick form
	public bool ShowNewProjectModal;
	public string NewProjTitle = "我的星光物语";
	public string NewProjAuthor = "Creator";
	public string NewProjDir = "";
	public EgoRect NewProjTitleRect;
	public EgoRect NewProjAuthorRect;
	public EgoRect NewProjDirRect;

	// -------------------------------------------------------------------------
	// Module 1: Visual Script & Kojo Block Editor (LetsGal 4-Pane)
	// -------------------------------------------------------------------------
	public readonly List<StudioScriptDocument> Scripts = [];
	public int SelectedScriptIdx;
	public int SelectedBlockIdx;
	public int ScriptViewMode; // 0 = Visual Block Cards, 1 = Raw .erk/.ers Source
	public int PreviewTabIdx;  // 0 = 概览, 1 = 变量, 2 = 演出状态

	// Interactive Live VN Preview Player State
	public bool PreviewPlaying;
	public float PreviewTypewriterChars = 999f;
	public float PreviewAutoAdvanceTimer;
	public float PreviewFadeAlpha;
	public int PreviewLastBlockIdx = -1;
	public string PreviewLastActionNote = "";
	public readonly Dictionary<string, double> PreviewSimVars = new(StringComparer.OrdinalIgnoreCase)
	{
		["duel.turn"] = 3,
		["duel.self_lp"] = 4200,
		["duel.opp_lp"] = 6800,
		["duel.hand_count"] = 4,
		["aria.favor"] = 12,
	};
	public string PreviewActiveChoiceBranchExit = "";
	public int PreviewChoiceReturnBlock = -1;

	public string ScriptSearch = "";
	public string NewScriptStem = "chapter_01";
	public string NewScriptTitle = "新章节";
	public bool ShowNewScriptModal;
	public readonly EgoClampedScrollState ScriptListScroll = new();
	public readonly EgoClampedScrollState BlockTimelineScroll = new();
	public readonly EgoClampedScrollState InspectorScroll = new();
	public readonly EgoClampedScrollState ScriptSourceScroll = new();
	public readonly EgoCodeEditorState ScriptCodeEditor = new();

	// Global Ctrl+K Command Palette
	public bool ShowCommandPalette;
	public string CommandPaletteQuery = "";

	public EgoRect InspTitleRect;
	public EgoRect InspSpeakerRect;
	public EgoRect InspTextRect;
	public EgoRect InspParam1Rect;
	public EgoRect InspParam2Rect;
	public EgoRect InspParam3Rect;
	public EgoRect NewScriptStemRect;
	public EgoRect NewScriptTitleRect;

	// -------------------------------------------------------------------------
	// Module 2: Assets & Characters Hub
	// -------------------------------------------------------------------------
	public int AssetsSubTab; // 0 = 角色数据库 (.erc), 1 = 资产总览, 2 = Spine 动态图像
	public StudioAssetReport AssetReport = new(0, 0, 0, 0, new Dictionary<string, (int, long)>(), [], []);
	public string AssetCategoryFilter = "all";
	public string AssetRefFilter = "all"; // "all" | "ref" | "orphan"
	public string SelectedAssetRelPath = "";
	public readonly EgoClampedScrollState AssetOverviewScroll = new();
	public readonly EgoClampedScrollState AssetDetailScroll = new();

	// Spine asset browser inside Assets sub-tab 2
	public string SelectedSpineBrowserKey = "";
	public int SpineBrowserLoadGen;
	public ISpineSkeletonInstance? SpineBrowserInstance;
	public readonly EgoSpineDrawer SpineBrowserDrawer = new();
	public readonly EgoClampedScrollState SpineBrowserScroll = new();

	// -------------------------------------------------------------------------
	// Module 3: Story Flowchart, Narrative Map, Variables & Branch Index
	// -------------------------------------------------------------------------
	public int NarrativeSubTab; // 0 = 剧情流程图, 1 = 变量管理, 2 = 分支索引
	public int FlowchartViewMode; // 0 = 当前剧本细粒度流程图, 1 = 全局章节叙事地图
	public bool FlowchartHorizontal = true; // true = 横向 (左→右), false = 纵向 (上→下)
	public StudioNarrativeMap ScriptFlowchart = new([], [], []);
	public StudioNarrativeMap NarrativeMap = new([], [], []);
	public readonly List<StudioVariableEntry> Variables = [];
	public string VariableScopeFilter = "all";
	public float MapPanX = 24f;
	public float MapPanY = 24f;
	public float MapZoom = 0.95f;
	public bool MapDragging;
	public EgoVec2 MapDragLastPos;
	public string SelectedMapNodeId = "";
	public readonly EgoClampedScrollState VariableTableScroll = new();
	public readonly EgoClampedScrollState BranchIndexScroll = new();
	public readonly EgoClampedScrollState MapInspectorScroll = new();

	// -------------------------------------------------------------------------
	// Module 4: Mod Workshop & Load-Order Manager
	// -------------------------------------------------------------------------
	public readonly List<StudioModManifest> Mods = [];
	public string ModCategoryFilter = "all";
	public int SelectedModIdx = -1;
	public StudioModManifest ModDraft = new();
	public bool ModDraftDirty;
	public bool ModOrderDirty;
	public bool ShowNewModModal;
	public string NewModId = "my_story_mod";
	public string NewModName = "星光扩展剧情包";
	public string NewModAuthor = "Creator";
	public string NewModKind = "content";
	public bool ConfirmDeleteModModal;
	public readonly EgoClampedScrollState ModListScroll = new();
	public readonly EgoClampedScrollState ModDetailScroll = new();

	public EgoRect ModNameRect;
	public EgoRect ModVersionRect;
	public EgoRect ModAuthorRect;
	public EgoRect ModDescRect;
	public EgoRect NewModIdRect;
	public EgoRect NewModNameRect;
	public EgoRect NewModAuthorRect;

	// -------------------------------------------------------------------------
	// Module 5: Project Settings & Green Package Deploy
	// -------------------------------------------------------------------------
	public int ProjectSubTab; // 0 = 基础信息, 1 = 目录与热重载, 2 = 打包发布游戏
	public EgoProProjectManifest ProjectDraft = new();
	public bool ProjectDraftDirty;
	public string DeployOutDir = "";
	public string DeployExeName = "EgoPro";
	public bool DeployIncludeMods = true;
	public string LastDeploySummary = "";
	public readonly EgoClampedScrollState ProjectSettingsScroll = new();

	public EgoRect ProjTitleRect;
	public EgoRect ProjIdRect;
	public EgoRect ProjVersionRect;
	public EgoRect ProjAuthorRect;
	public EgoRect ProjDescRect;
	public EgoRect ProjEntryRect;
	public EgoRect DeployOutDirRect;
	public EgoRect DeployExeNameRect;

	public bool HasAnyStudioModalOpen =>
		ShowCommandPalette || ShowNewProjectModal || ShowNewScriptModal || ShowNewModModal || ConfirmDeleteModModal || Characters.HasModalOpen;

	public StudioScriptDocument? CurrentScript =>
		SelectedScriptIdx >= 0 && SelectedScriptIdx < Scripts.Count ? Scripts[SelectedScriptIdx] : null;

	public StudioScriptBlock? CurrentBlock
	{
		get
		{
			var doc = CurrentScript;
			if (doc is null || SelectedBlockIdx < 0 || SelectedBlockIdx >= doc.Blocks.Count)
				return null;
			return doc.Blocks[SelectedBlockIdx];
		}
	}

	public StudioModManifest? CurrentMod =>
		SelectedModIdx >= 0 && SelectedModIdx < Mods.Count ? Mods[SelectedModIdx] : null;

	public void ClearStudioInputRects()
	{
		Characters.ClearFrameInputRects();
		WorldMap.ClearInputRects();
		MfNameRect = MfDescRect = MfRootRect = MfEntryRect = default;
		NewProjTitleRect = NewProjAuthorRect = NewProjDirRect = default;
		InspTitleRect = InspSpeakerRect = InspTextRect = InspParam1Rect = InspParam2Rect = InspParam3Rect = default;
		NewScriptStemRect = NewScriptTitleRect = default;
		ModNameRect = ModVersionRect = ModAuthorRect = ModDescRect = default;
		NewModIdRect = NewModNameRect = NewModAuthorRect = default;
		ProjTitleRect = ProjIdRect = ProjVersionRect = ProjAuthorRect = ProjDescRect = ProjEntryRect = default;
		DeployOutDirRect = DeployExeNameRect = default;
	}

	public void SelectManifest(StudioLaunchManifest? mf)
	{
		if (mf is null)
		{
			SelectedManifestId = "";
			ManifestDraft = new StudioLaunchManifest();
			ManifestDraftDirty = false;
			return;
		}
		SelectedManifestId = mf.Id;
		ManifestDraft = mf.Clone();
		ManifestDraftDirty = false;
	}

	public void SelectModIndex(int index)
	{
		if (index < 0 || index >= Mods.Count)
		{
			SelectedModIdx = -1;
			ModDraft = new StudioModManifest();
			ModDraftDirty = false;
			return;
		}
		SelectedModIdx = index;
		ModDraft = Mods[index].Clone();
		ModDraftDirty = false;
	}

	public void ShowToast(string msg, bool isError = false)
		=> Characters.ShowToast(msg, isError);
}
