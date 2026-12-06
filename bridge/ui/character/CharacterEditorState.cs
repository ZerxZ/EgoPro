using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 人物角色编辑器（<c>.erc</c>）纯视图状态容器。
/// </summary>
public sealed class CharacterEditorState
{
	public static readonly (string Key, string ShortLabel, string FullTitle)[] EditorTabs =
	[
		("identity", "① 基础档案", "基础档案与四性别归类"),
		("cards", "② 卡牌卡组", "关联卡片与决斗卡组联动"),
		("talents", "③ 特质归类", "基础数值池与 5 大类特质"),
		("abilities", "④ 能力评级", "能力等级与 F~Ex 评级"),
		("relations", "⑤ 经历相性", "经验计数、刻印与角色相性"),
		("erc_code", "⑥ 立绘·.erc", "立绘日程与 .erc 源码校验"),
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

	// Active tab / preview mode
	public int ActiveTabIdx; // 0..5
	public bool IsProfilePreviewMode;
	public int ProfilePreviewPage; // 0=档案与特质, 1=能力与经历
	public string ActiveTalentCategory = "body";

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

	// Custom portrait/avatar preview texture IDs
	public ulong CustomAvatarTexId;
	public ulong CustomPortraitTexId;

	// Live .erc source & EraCompiler diagnostics
	public string LiveErcSource = "";
	public readonly List<ErcDiagnosticItem> Diagnostics = [];
	public string StatusBanner = "";
	public bool StatusIsError;
	public float StatusTimer;
	public bool ConfirmDeleteModalOpen;

	// Clamped Scroll States (zero bleed-through!)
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

	public void LoadRecord(ErcCharacterRecord rec, bool isNewUnsaved, IReadOnlyList<EraScript.Semantics.EraTalentDefinition>? customTalents = null)
	{
		Draft = rec.Clone();
		OriginalKey = isNewUnsaved ? "" : rec.Key;
		OriginalFilePath = isNewUnsaved ? "" : rec.SourceFilePath;
		IsNewUnsaved = isNewUnsaved;
		IsDirty = isNewUnsaved;
		FormScroll.ResetScroll();
		ProfilePreviewScroll.ResetScroll();
		RefreshLiveSourceAndDiagnostics(customTalents);
	}

	public void RefreshLiveSourceAndDiagnostics(IReadOnlyList<EraScript.Semantics.EraTalentDefinition>? customTalents = null)
	{
		LiveErcSource = ErcCharacterCodec.EmitSource(Draft);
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
