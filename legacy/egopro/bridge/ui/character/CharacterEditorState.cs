using EgoGui.Core;
using EgoGui.Spine;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 人物角色编辑器（<c>.erc</c>）纯视图状态容器（RPG Maker 数据库 × WebGAL Terre 现代工作台架构）。
/// </summary>
public sealed class CharacterEditorState
{
	public static readonly (string Key, string ShortLabel, string FullTitle, CyberIcon Icon)[] EditorTabs =
	[
		("identity", "基础设定", "角色基础档案、代表色取色器、棋盘格立绘与富文本简介", CyberIcon.UserRound),
		("curves", "数值曲线", "基础数值池、成长曲线预览与好感度配置", CyberIcon.Zap),
		("talents", "特质归类", "5 大类特质开关、分级与枚举特性矩阵", CyberIcon.Sparkles),
		("abilities", "能力评级", "能力等级 (F~Ex) 与多维能力雷达图", CyberIcon.Swords),
		("cards", "卡牌卡组", "OCG 关联卡片、怪兽性别同步与主/副出战卡组", CyberIcon.Layers),
		("relations", "相性经历", "刻印阶位、初始经验计数、角色相性与标签", CyberIcon.Heart),
		("visuals", "立绘日程", "头像/全身立绘/Spine 预览、表情白名单与每日日程", CyberIcon.Eye),
	];

	// Safe area
	public float SafeLeft;
	public float SafeTop;
	public float SafeRight;
	public float SafeBottom;

	// Workspace metadata & roster
	public string WorkspacePathDisplay = "";
	public readonly List<ErcCharacterRecord> Roster = [];
	public string RosterCategoryFilter = "all";
	public string RosterSearch = "";
	public EgoRect RosterSearchRect;

	// Active editing draft
	public ErcCharacterRecord Draft = new();
	public string OriginalKey = "";
	public string OriginalFilePath = "";
	public bool IsNewUnsaved = true;
	public bool IsDirty;

	// Deck-Editor-style 2-stage flow: true = Character Card Wall Hub ("角色大厅"), false = 3-Pane Character Workbench
	public bool CharacterHubOpen = true;

	// Workspace View Mode (WebGAL Terre style: 0=图形编辑器, 1=档案卡预览, 2=.erc 源码视图)
	public int WorkspaceMode;
	public int ActiveTabIdx; // 0..6
	public bool IsProfilePreviewMode
	{
		get => WorkspaceMode == 1;
		set => WorkspaceMode = value ? 1 : 0;
	}
	public int ProfilePreviewPage; // 0=档案与特质, 1=能力与经历
	public string ActiveTalentCategory = "body";

	// Rich Text Bio live preview & curve growth preset
	public bool ShowBioRichPreview = true;
	public int SelectedCurveStatIdx;
	public float CurveExponent = 1.0f;

	// Live Spine Preview bound to PrimaryCardCode (if BYOD Spine pack has this card!)
	public int SpinePreviewCardCode;
	public int SpineLoadGeneration;
	public ISpineSkeletonInstance? SpinePreviewInstance;
	public readonly EgoSpineDrawer SpinePreviewDrawer = new()
	{
		Options = new EgoSpineDrawOptions(EgoSpineFitMode.Contain, 0.90f, 1.0f, EgoVec2.Zero, EgoColor.White, true),
	};

	// Card & Deck binding helpers
	public string CardSearchKeyword = "";
	public EgoRect CardSearchRect;
	public readonly List<CardCatalogEntry> CardSearchHits = [];
	public readonly List<DuelHudState.DeckItem> AvailableDecks = [];
	public bool ShowDeckPickerModal;
	public bool PickingExtraDeck;

	// Custom entry quick-inputs
	public string NewRelationTargetKey = "";
	public int NewRelationPercent = 120;
	public EgoRect NewRelationKeyRect;
	public string NewTagText = "";
	public EgoRect NewTagRect;

	// Native LineEdit Rects (Active only on visible tab!)
	public EgoRect KeyInputRect;
	public EgoRect NameInputRect;
	public EgoRect CallNameInputRect;
	public EgoRect TitleInputRect;
	public EgoRect OriginInputRect;
	public EgoRect ColorInputRect;
	public EgoRect BioInputRect;
	public readonly Dictionary<string, EgoRect> ScheduleInputRects = new(StringComparer.Ordinal);

	// Custom portrait/avatar & per-expression portrait preview texture IDs
	public ulong CustomAvatarTexId;
	public ulong CustomPortraitTexId;
	public string ActivePreviewExpression = "normal";
	public readonly Dictionary<string, ulong> ExpressionPortraitTexIds = new(StringComparer.OrdinalIgnoreCase);

	public ulong ResolveActivePortraitTextureId()
	{
		if (!string.IsNullOrWhiteSpace(ActivePreviewExpression) &&
			ExpressionPortraitTexIds.TryGetValue(ActivePreviewExpression, out ulong exprTex) && exprTex != 0UL)
			return exprTex;
		if (ExpressionPortraitTexIds.TryGetValue("normal", out ulong normTex) && normTex != 0UL)
			return normTex;
		if (CustomPortraitTexId != 0UL)
			return CustomPortraitTexId;
		return CustomAvatarTexId;
	}

	// Live .erc source & EraCompiler diagnostics
	public string LiveErcSource = "";
	public bool ErcSourceDirty;
	public readonly EgoCodeEditorState ErcCodeEditor = new();
	public readonly List<ErcDiagnosticItem> Diagnostics = [];
	public string StatusBanner = "";
	public bool StatusIsError;
	public float StatusTimer;
	public bool ConfirmDeleteModalOpen;

	// Clamped Scroll States (zero bleed-through!)
	public readonly EgoVirtualGridState HubGridScroll = new();
	public readonly EgoClampedScrollState RosterScroll = new();
	public readonly EgoClampedScrollState FormScroll = new();
	public readonly EgoClampedScrollState CardHitsScroll = new();
	public readonly EgoClampedScrollState ErcSourceScroll = new();
	public readonly EgoClampedScrollState ProfilePreviewScroll = new();
	public readonly EgoClampedScrollState RightRailScroll = new();
	public readonly EgoClampedScrollState DeckModalScroll = new();

	public bool HasModalOpen => ConfirmDeleteModalOpen || ShowDeckPickerModal;

	public void ClearFrameInputRects()
	{
		RosterSearchRect = default;
		CardSearchRect = default;
		KeyInputRect = default;
		NameInputRect = default;
		CallNameInputRect = default;
		TitleInputRect = default;
		OriginInputRect = default;
		ColorInputRect = default;
		BioInputRect = default;
		NewRelationKeyRect = default;
		NewTagRect = default;
		ScheduleInputRects.Clear();
	}

	public void MarkEdited()
	{
		IsDirty = true;
		RefreshLiveSourceAndDiagnostics();
	}

	public void LoadRecord(
		ErcCharacterRecord rec,
		bool isNewUnsaved,
		IReadOnlyList<EraScript.Semantics.EraTalentDefinition>? customTalents = null,
		bool? markDirty = null)
	{
		Draft = rec.Clone();
		OriginalKey = isNewUnsaved ? "" : rec.Key;
		OriginalFilePath = isNewUnsaved ? "" : rec.SourceFilePath;
		IsNewUnsaved = isNewUnsaved;
		IsDirty = markDirty ?? isNewUnsaved;
		ActivePreviewExpression = Draft.Expressions.Count > 0 ? Draft.Expressions[0] : "normal";
		FormScroll.ResetScroll();
		ProfilePreviewScroll.ResetScroll();
		ErcSourceScroll.ResetScroll();
		ErcCodeEditor.ScrollY = ErcCodeEditor.TargetScrollY = 0f;
		ErcCodeEditor.ScrollX = ErcCodeEditor.TargetScrollX = 0f;
		ErcCodeEditor.CaretOffset = ErcCodeEditor.SelectionAnchor = 0;
		ErcSourceDirty = false;
		RefreshLiveSourceAndDiagnostics(customTalents);
	}

	public void RefreshLiveSourceAndDiagnostics(IReadOnlyList<EraScript.Semantics.EraTalentDefinition>? customTalents = null)
	{
		LiveErcSource = ErcCharacterCodec.EmitSource(Draft);
		ErcSourceDirty = false;
		Diagnostics.Clear();
		Diagnostics.AddRange(ErcCharacterCodec.ValidateRecord(Draft, customTalents));
	}

	public void ShowToast(string message, bool isError = false)
	{
		StatusBanner = message;
		StatusIsError = isError;
		StatusTimer = isError ? 6.0f : 3.8f;
	}
}
