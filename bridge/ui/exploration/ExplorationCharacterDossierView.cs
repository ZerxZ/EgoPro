using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Complete eraOCG2-Inspired Character Intelligence &amp; Roster Dossier (<c>人物情报界面 · PRINT_STATE</c>).
/// <para>
/// Faithfully brings together the information architecture of classic Era RPG character dossiers with
/// EgoPro's unified Dark / Warm Ivory Light design system:
/// <list type="bullet">
///   <item><b>Left Roster Sidebar</b>: native CJK keyword search, 5 quick filters (<c>全部/同室/同行/喜爱/卡灵</c>),
///     show-locked toggle, color-coded status legend, 4-stage story pips, and pinned <c>[-1] 玩家 (MASTER)</c> entry;</item>
///   <item><b>Tab ① 综合情报 (PRINT_STATE)</b>: Avatar + Vitals (<c>体力/精气/好感/心情</c>) + Duel Rating/Height/Origin,
///     4-group categorized <c>□ 特性 □</c>, 3-column <c>F~Ex</c> <c>□ 能力 □</c> matrix, 6-column <c>□ 专长 □</c> strip,
///     affinity-gated <c>□ 深度情报 □</c>, and right-side full-height Portrait Showcase with Zoom &amp; Outfit switcher;</item>
///   <item><b>Tab ② 卡组与剧情</b>: Signature Deck + Ace Card + 6-tier Bond Ladder + 4-stage Personal Story Milestones;</item>
///   <item><b>Tab ③ 台词与配色</b>: 12 Speech Archetypes + Preset/Custom Dialogue Color Picker with live sample preview;</item>
///   <item><b>Tab ④ 卡灵与驻店</b>: Spirit Summoning Chamber &amp; Shop Staff Assignment;</item>
///   <item><b>Sticky Footer</b>: Favorite Slots 1–5 (<c>设为喜爱1~5号</c>), Prev/Next Character stepper, and contextual actions.</item>
/// </list>
/// </para>
/// </summary>
internal static class ExplorationCharacterDossierView
{
	private static readonly (string Label, int MinFav)[] s_favorLadder =
	[
		("E · 萍水相逢", 0),
		("D · 初识牌手", 40),
		("C · 熟络常客", 120),
		("B · 默契牌友", 240),
		("A · 挚友羁绊", 400),
		("S · 灵魂共鸣", 600),
	];

	private static readonly string[] s_rosterFilters = ["全部", "同室", "同行", "喜爱", "卡灵"];

	private static readonly string[] s_speechArchetypes =
	[
		"元气轻盈", "沉稳知性", "冷酷犀利", "温柔内敛",
		"俏皮灵动", "端庄高傲", "坦率自然", "骑士风范",
		"优雅执事", "热血决斗", "神秘星语", "古风雅韵",
	];

	private static readonly (string Name, string Hex)[] s_colorPresets =
	[
		("星辉青", "#38E1FF"),
		("香槟金", "#F5C451"),
		("蔷薇粉", "#F472B6"),
		("翡翠绿", "#4ADEB8"),
		("星云紫", "#C084FC"),
		("绯红焰", "#FB7185"),
		("琥珀橙", "#FBBF24"),
		("晴空蓝", "#60A5FA"),
		("月光银", "#E2E8F0"),
		("薄荷青", "#2DD4BF"),
	];

	private static readonly string[] s_storyStageTitles =
	[
		"阶段 I · 初遇相识",
		"阶段 II · 牌桌切磋",
		"阶段 III · 并肩同行",
		"阶段 IV · 灵魂共鸣",
	];

	private static readonly int[] s_storyStageReqs = [40, 160, 320, 520];

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.CharInfoOverlayProgress;
		state.DossierSearchInputRect = default;

		EgoRect safe = ui.Input.SafeViewportRect;
		bool compact = safe.Height < 520f || safe.Width < 960f;
		bool isLight = EgoOrbitalPalette.CanvasVoid.RelativeLuminance() >= 0.35f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.78f * p),
			ZIndex = 320,
		});

		float mw = MathF.Min(1260f, safe.Width - (compact ? 14f : 36f));
		float mh = MathF.Min(760f, safe.Height - (compact ? 12f : 30f));
		var modal = new EgoRect(
			safe.X + (safe.Width - mw) * 0.5f,
			safe.Y + (safe.Height - mh) * 0.5f,
			mw,
			mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, compact ? 14f : 20f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.85f), EgoOrbitalPalette.ElectricCyan,
			1.4f, 0.20f, opacity: p, zIndex: 322);

		float padX = compact ? 12f : 18f;
		float hdrY = modal.Y + (compact ? 8f : 12f);
		float btnH = compact ? 28f : 32f;

		// Top-Right Action Buttons (dynamically measured -> 1.58x safe, consumes pointer release cleanly!)
		float rx = modal.Right - padX;
		string closeLbl = compact ? "关闭" : "关闭 [Esc]";
		float closeW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, closeLbl, hasIcon: true, btnH, minW: 72f);
		rx -= closeW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_close"), new EgoRect(rx, hdrY, closeW, btnH), closeLbl, CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, state.DossierPortraitZoomOpen, zIndex: 326))
		{
			state.DossierPortraitZoomOpen = false;
			state.CharInfoOverlayOpen = false;
			return;
		}

		string playerBtnLbl = compact ? "玩家档案" : "玩家人物界面 [-1]";
		float playerBtnW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, playerBtnLbl, hasIcon: true, btnH, minW: 108f);
		rx -= (playerBtnW + 8f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_to_player"), new EgoRect(rx, hdrY, playerBtnW, btnH), playerBtnLbl, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, state.DossierPortraitZoomOpen, zIndex: 326))
		{
			state.DossierPortraitZoomOpen = false;
			state.CharInfoOverlayOpen = false;
			state.PlayerSheetOverlayOpen = true;
			return;
		}

		// Top-Left Title
		int unlockedTotal = snap.AllRosterNpcs?.Count ?? snap.PresentNpcs.Count;
		int spiritTotal = snap.TotalSpiritCount;
		string titleTxt = compact
			? $"✦ 人物情报图鉴 ({unlockedTotal}人)"
			: $"✦ 人物情报图鉴 · eraOCG 角色档案与能力矩阵（已收录 {unlockedTotal} 人 · 卡灵 {snap.UnlockedSpiritCount}/{spiritTotal}）";
		float titFz = compact ? 13.6f : 15.6f;
		float titH = MathF.Max(titFz + 4f, ui.MeasureText(titleTxt.AsSpan(), titFz, bold: true).Y);
		EgoColor goldReadable = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + padX, hdrY + (btnH - titH) * 0.5f, MathF.Max(120f, rx - modal.X - padX - 10f), titH + 2f), ui.TextArena.Alloc(titleTxt), titFz, goldReadable.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		// 4-Page Unified Tab Strip
		float tabY = hdrY + btnH + (compact ? 6f : 9f);
		float tabH = compact ? 28f : 32f;
		float tabGap = compact ? 5f : 8f;
		float tx = modal.X + padX;
		float rightEdge = modal.Right - padX;

		if (snap.PartyCount > 0 && state.DossierActiveTab != 1 && !compact)
		{
			string disLbl = $"解散同行 ({snap.PartyCount})";
			float disW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, disLbl, hasIcon: true, tabH, minW: 108f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_disband_top"), new EgoRect(rightEdge - disW, tabY, disW, tabH), disLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, state.DossierPortraitZoomOpen, zIndex: 326))
				cb.DismissAllCompanions();
			rightEdge -= (disW + 8f);
		}

		ReadOnlySpan<(int TabId, string Label, CyberIcon Icon, EgoColor Accent)> pageTabs =
		[
			(0, compact ? "① 综合情报" : "① 综合情报 (能力/特性)", CyberIcon.BookOpen, EgoOrbitalPalette.ElectricCyan),
			(2, compact ? "② 卡组剧情" : "② 卡组·羁绊与剧情", CyberIcon.Layers, EgoOrbitalPalette.RoseOrbit),
			(3, compact ? "③ 台词配色" : "③ 通用台词与配色", CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow),
			(1, compact ? $"④ 卡灵({snap.UnlockedSpiritCount})" : $"④ 卡灵召唤与驻店 ({snap.UnlockedSpiritCount}/{spiritTotal})", CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold),
		];
		float availTabsW = MathF.Max(220f, rightEdge - tx);
		float maxPerTab = (availTabsW - tabGap * (pageTabs.Length - 1)) / pageTabs.Length;
		for (int i = 0; i < pageTabs.Length; i++)
		{
			var (tabId, lbl, ic, acc) = pageTabs[i];
			bool act = state.DossierActiveTab == tabId;
			string disp = act ? $"★ {lbl}" : lbl;
			float natW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, disp, hasIcon: !compact, tabH, minW: compact ? 76f : 124f);
			float tw = MathF.Min(natW, maxPerTab);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_pg").Combine(i), new EgoRect(tx, tabY, tw, tabH), disp, compact ? 0UL : CyberIcons.PackTextureId(ic, act ? acc : EgoOrbitalPalette.TextMuted), act ? acc : EgoOrbitalPalette.BorderDim, state.DossierPortraitZoomOpen, zIndex: 326))
			{
				state.DossierActiveTab = tabId;
				state.DossierDetailScroll = 0f;
			}
			tx += tw + tabGap;
		}

		float contentY = tabY + tabH + (compact ? 6f : 10f);
		if (state.DossierActiveTab == 1)
		{
			ExplorationEgoUiModals.RenderSpiritChamberDossierTab(ui, state, snap, modal, contentY, p, in cb);
			if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
				state.CharInfoOverlayOpen = false;
			return;
		}

		// Master-Detail Layout + Sticky Bottom Action Bar (eraOCG2 Shot 2!)
		float footerH = compact ? 38f : 44f;
		float contentH = MathF.Max(140f, modal.Bottom - contentY - footerH - (compact ? 12f : 18f));
		float rosterW = compact ? MathF.Min(212f, modal.Width * 0.28f) : Math.Clamp(modal.Width * 0.245f, 268f, 310f);
		float colGap = compact ? 8f : 12f;
		var rosterPane = new EgoRect(modal.X + padX, contentY, rosterW, contentH);
		var detailPane = new EgoRect(rosterPane.Right + colGap, contentY, MathF.Max(260f, modal.Width - padX * 2f - rosterW - colGap), contentH);
		var footerBar = new EgoRect(modal.X + padX, modal.Bottom - footerH - (compact ? 6f : 10f), modal.Width - padX * 2f, footerH);

		List<TargetNpcSnapshot> fullRoster = BuildFilteredRoster(snap, state);
		TargetNpcSnapshot? selected = ResolveSelectedCharacter(fullRoster, snap, state);
		int selectedIdx = selected is not null ? fullRoster.FindIndex(n => string.Equals(n.Id, selected.Id, StringComparison.OrdinalIgnoreCase)) : -1;

		RenderLeftRosterPane(ui, state, snap, fullRoster, selected, rosterPane, compact, isLight, p);
		RenderRightDetailPane(ui, state, snap, selected, detailPane, compact, isLight, p, in cb);
		RenderBottomFooterBar(ui, state, snap, fullRoster, selected, selectedIdx, footerBar, compact, p, in cb);

		// Optional High-Resolution Portrait Zoom Lightbox ("[体を眺める / 细看立绘]")
		if (state.DossierPortraitZoomOpen && selected is not null)
		{
			RenderPortraitZoomLightbox(ui, state, selected, new EgoRect(0f, 0f, vpW, vpH), p, in cb);
			return;
		}

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.CharInfoOverlayOpen = false;
	}

	private static List<TargetNpcSnapshot> BuildFilteredRoster(ExplorationUiSnapshot snap, ExplorationEgoUiState state)
	{
		var merged = new List<TargetNpcSnapshot>(32);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		IReadOnlyList<TargetNpcSnapshot> primary = snap.AllRosterNpcs is { Count: > 0 } ? snap.AllRosterNpcs : snap.PresentNpcs;
		foreach (TargetNpcSnapshot n in primary)
		{
			if (seen.Add(n.Id))
				merged.Add(n);
		}
		if (state.DossierShowLocked && snap.SpiritRoster is { Count: > 0 })
		{
			foreach (TargetNpcSnapshot sp in snap.SpiritRoster)
			{
				if (seen.Add(sp.Id))
					merged.Add(sp);
			}
		}

		IEnumerable<TargetNpcSnapshot> query = state.DossierRosterFilter switch
		{
			1 => snap.PresentNpcs,
			2 => snap.PartyCompanions,
			3 => merged.Where(static n => n.IsFavorite || n.FavoriteSlot > 0),
			4 => state.DossierShowLocked ? (snap.SpiritRoster ?? []) : merged.Where(static n => n.IsCardSpirit),
			_ => merged,
		};

		string kw = (state.DossierSearchQuery ?? "").Trim();
		if (!string.IsNullOrEmpty(kw))
		{
			query = query.Where(n =>
				n.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				n.ShortName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				n.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				n.NumericId.ToString().Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				(n.Talents?.Any(t => t.Contains(kw, StringComparison.OrdinalIgnoreCase)) ?? false));
		}

		return query
			.OrderBy(static n => n.FavoriteSlot > 0 ? n.FavoriteSlot : 99)
			.ThenByDescending(static n => n.IsFavorite)
			.ThenByDescending(static n => n.IsFollowing)
			.ThenByDescending(static n => n.Favorability)
			.ToList();
	}

	private static TargetNpcSnapshot? ResolveSelectedCharacter(List<TargetNpcSnapshot> list, ExplorationUiSnapshot snap, ExplorationEgoUiState state)
	{
		if (!string.IsNullOrEmpty(state.DossierSelectedNpcId))
		{
			TargetNpcSnapshot? match = list.FirstOrDefault(n => string.Equals(n.Id, state.DossierSelectedNpcId, StringComparison.OrdinalIgnoreCase));
			if (match is not null)
				return match;
		}
		if (snap.FocusedTarget is not null)
		{
			TargetNpcSnapshot? match = list.FirstOrDefault(n => string.Equals(n.Id, snap.FocusedTarget.Id, StringComparison.OrdinalIgnoreCase));
			if (match is not null)
			{
				state.DossierSelectedNpcId = match.Id;
				return match;
			}
		}
		if (list.Count > 0)
		{
			state.DossierSelectedNpcId = list[0].Id;
			return list[0];
		}
		return snap.FocusedTarget;
	}

	// =========================================================================
	// 1. LEFT ROSTER SIDEBAR (eraOCG2 Shot 1: Search + Filters + Legend + [-1] Player)
	// =========================================================================

	private static void RenderLeftRosterPane(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		List<TargetNpcSnapshot> roster,
		TargetNpcSnapshot? selected,
		EgoRect pane,
		bool compact,
		bool isLight,
		float p)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1.0f, 0f, opacity: p, zIndex: 323);

		float x = pane.X + 8f;
		float w = pane.Width - 16f;
		float y = pane.Y + 8f;
		bool blocked = state.DossierPortraitZoomOpen;

		// A. Keyword Search Slot + Clear Button (Synced with native CJK LineEdit!)
		float searchH = compact ? 26f : 30f;
		float clearW = 28f;
		var searchR = new EgoRect(x, y, MathF.Max(80f, w - clearW - 4f), searchH);
		state.DossierSearchInputRect = searchR;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = searchR,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(7f),
			ZIndex = 324,
		});
		if (string.IsNullOrEmpty(state.DossierSearchQuery))
		{
			ui.DrawBuffer.AddText(new EgoRect(searchR.X + 8f, searchR.Y + 5f, searchR.Width - 14f, searchH - 8f), ui.TextArena.Alloc("🔍 搜索角色名 / ID..."), 10.6f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_srch_clr"), new EgoRect(searchR.Right + 4f, y, clearW, searchH), "×", 0UL, string.IsNullOrEmpty(state.DossierSearchQuery) ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.AlertCrimson, blocked, zIndex: 326))
		{
			state.DossierSearchQuery = "";
			state.DossierRosterScroll = 0f;
		}
		y += searchH + 6f;

		// B. 5 Quick Filter Chips (全部 / 同室 / 同行 / 喜爱 / 卡灵)
		float fGap = 3f;
		float fw = (w - fGap * (s_rosterFilters.Length - 1)) / s_rosterFilters.Length;
		float fh = compact ? 22f : 24f;
		for (int i = 0; i < s_rosterFilters.Length; i++)
		{
			bool act = state.DossierRosterFilter == i;
			EgoColor fAcc = i == 3 ? EgoOrbitalPalette.ChampagneGold : (act ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_flt").Combine(i), new EgoRect(x + i * (fw + fGap), y, fw, fh), s_rosterFilters[i], 0UL, fAcc, blocked, zIndex: 326))
			{
				state.DossierRosterFilter = i;
				state.DossierRosterScroll = 0f;
			}
		}
		y += fh + 5f;

		// C. Show-Locked Toggle + Count Strip
		string lockedLbl = state.DossierShowLocked ? "■ 含未解锁卡灵" : "□ 仅显示已收录";
		float togH = compact ? 20f : 22f;
		float togW = MathF.Min(w * 0.62f, ExplorationEgoUiViews.MeasureCompactPillWidth(ui, lockedLbl, false, togH, minW: 92f));
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_show_lock"), new EgoRect(x, y, togW, togH), lockedLbl, 0UL, state.DossierShowLocked ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
			state.DossierShowLocked = !state.DossierShowLocked;
		ui.DrawBuffer.AddText(new EgoRect(x + togW + 4f, y + 3f, MathF.Max(36f, w - togW - 4f), 16f), ui.TextArena.Alloc($"{roster.Count} 人"), 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
		y += togH + 6f;

		// Reserve bottom for pinned [-1] 玩家 (MASTER) card + eraOCG2 3-Color Legend
		float legendH = compact ? 16f : 18f;
		float selfRowH = compact ? 30f : 34f;
		float bottomReserve = selfRowH + legendH + 14f;
		var listVp = new EgoRect(x, y, w, MathF.Max(64f, pane.Bottom - y - bottomReserve));

		float rowH = compact ? 48f : 56f;
		const float rowGap = 5f;
		float totalH = roster.Count * (rowH + rowGap);
		float maxScroll = MathF.Max(0f, totalH - listVp.Height);
		if (!blocked && ui.TryConsumeScrollWheel(listVp, out EgoVec2 delta))
			state.DossierRosterScroll -= delta.Y * 42f;
		state.DossierRosterScroll = Math.Clamp(state.DossierRosterScroll, 0f, maxScroll);

		if (roster.Count == 0)
		{
			ui.DrawBuffer.AddText(new EgoRect(listVp.X + 8f, listVp.Y + 20f, listVp.Width - 16f, 36f), ui.TextArena.Alloc("当前筛选条件下暂无角色\n点击「全部」或清空搜索框"), 11.0f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap, zIndex: 325);
		}
		else
		{
			var input = ui.Input;
			float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
			ui.DrawBuffer.PushClip(listVp);
			float cy = listVp.Y - state.DossierRosterScroll;
			bool inVp = !blocked && listVp.Contains(input.PointerPos);
			for (int i = 0; i < roster.Count; i++)
			{
				TargetNpcSnapshot npc = roster[i];
				var rr = new EgoRect(listVp.X + 1f, cy, listVp.Width - 7f, rowH);
				if (rr.Bottom >= listVp.Y - 4f && rr.Y <= listVp.Bottom + 4f)
				{
					bool isSel = selected is not null && string.Equals(selected.Id, npc.Id, StringComparison.OrdinalIgnoreCase);
					bool inRoom = string.Equals(npc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
					EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
					bool hov = inVp && rr.Contains(input.PointerPos);
					ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("ci_row").Combine(npc.Id), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: isSel);

					EgoColor rowBg = isSel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill;
					EgoOrbitalPrimitives.DrawRoundedPanel(
						ui, rr, 10f,
						rowBg,
						isSel ? accent.WithAlpha(0.20f) : EgoOrbitalPalette.ObsidianBot,
						isSel || hov ? accent : (npc.IsFavorite ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.50f)),
						accent, isSel ? 1.5f : 1.0f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 324);

					float ringSz = compact ? 32f : 38f;
					EgoOrbitalPrimitives.DrawRingGauge(
						ui, new EgoRect(rr.X + 6f, rr.Center.Y - ringSz * 0.5f, ringSz, ringSz),
						npc.IsUnlocked ? npc.FavorabilityRatio : 0.04f,
						npc.IsFavorite ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.RoseOrbit,
						accent, npc.IsUnlocked ? npc.Monogram : "?", "", 2.8f, drawOuterTicks: false, primaryFontSize: compact ? 11f : 12.2f, opacity: p, zIndex: 325);

					// eraOCG2 Color-Coded Name (Gold = Favorite, Cyan = Custom Kojo, Green = Same Room / Staff)
					EgoColor nameCol = !npc.IsUnlocked
						? EgoOrbitalPalette.TextDim
						: (npc.FavoriteSlot > 0 || npc.IsFavorite
							? EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(rowBg, 4.5f)
							: (!string.IsNullOrWhiteSpace(npc.KojoScript)
								? EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(rowBg, 4.5f)
								: (inRoom || npc.AssignedToShop
									? EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(rowBg, 4.5f)
									: EgoOrbitalPalette.TextBright)));

					float tx = rr.X + ringSz + 12f;
					string favPrefix = npc.FavoriteSlot > 0 ? $"★{npc.FavoriteSlot} " : (npc.IsFollowing ? "★ " : "");
					string nmTxt = $"{favPrefix}{npc.ShortName}";
					string rankLetter = ExtractRankLetter(npc.FavorRank);
					string favChip = npc.IsUnlocked ? $"♥{rankLetter}" : "未解锁";
					float favW = MathF.Max(34f, ui.MeasureText(favChip.AsSpan(), 10.2f, bold: true, monospace: true).X + 6f);
					ui.DrawBuffer.AddText(new EgoRect(tx, rr.Y + 5f, MathF.Max(40f, rr.Right - tx - favW - 8f), 17f), ui.TextArena.Alloc(nmTxt), compact ? 11.4f : 12.2f, nameCol.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
					ui.DrawBuffer.AddText(new EgoRect(rr.Right - favW - 6f, rr.Y + 6f, favW, 15f), ui.TextArena.Alloc(favChip), 10.2f, (npc.IsUnlocked ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.TextDim).EnsureReadableOn(rowBg, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

					// Row 2: Location + 4-stage story pips ●●○○ (eraOCG2 Shot 6!)
					string pips = FormatStoryPips(npc.StoryStageCompleted, npc.StoryStageTotal);
					float pipW = MathF.Max(42f, ui.MeasureText(pips.AsSpan(), 9.2f, bold: false).X + 4f);
					string locSub = !npc.IsUnlocked ? "卡包/决斗唤醒" : (inRoom ? $"◎ 同室 · {npc.RoomName}" : $"{npc.CityName}·{(string.IsNullOrEmpty(npc.RoomName) ? "待命" : npc.RoomName)}");
					ui.DrawBuffer.AddText(new EgoRect(tx, rr.Bottom - 20f, MathF.Max(30f, rr.Right - tx - pipW - 8f), 15f), ui.TextArena.Alloc(locSub), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
					ui.DrawBuffer.AddText(new EgoRect(rr.Right - pipW - 6f, rr.Bottom - 19f, pipW, 14f), ui.TextArena.Alloc(pips), 9.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(rowBg, 4.0f).WithAlpha(p), bold: false, textAlign: EgoAlign.End, zIndex: 325);

					if (hov && ui.TryConsumePointerRelease())
					{
						state.DossierSelectedNpcId = npc.Id;
						state.DossierDetailScroll = 0f;
					}
				}
				cy += rowH + rowGap;
			}
			ui.DrawBuffer.PopClip();

			// Slim scrollbar
			if (maxScroll > 1f)
			{
				float trackH = listVp.Height - 4f;
				float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, totalH)) * trackH, 24f, trackH);
				float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.DossierRosterScroll / maxScroll);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, listVp.Y + 2f, 3f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.35f), Radius = EgoCornerRadii.All(1.5f), ZIndex = 326 });
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, thumbY, 3f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.75f), Radius = EgoCornerRadii.All(1.5f), ZIndex = 327 });
			}
		}

		// D. Pinned [-1] 玩家 (MASTER) Row (eraOCG2 Shot 1!)
		float selfY = pane.Bottom - legendH - selfRowH - 8f;
		string selfLbl = $"[-1] {snap.PlayerName} [{snap.PlayerGenderLabel}]";
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_self_master"), new EgoRect(x, selfY, w, selfRowH), selfLbl, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
		{
			state.CharInfoOverlayOpen = false;
			state.PlayerSheetOverlayOpen = true;
			return;
		}

		// E. Compact Color Legend (eraOCG2 Shot 1: 金:喜爱 青:专属台词 绿:同室)
		float legY = pane.Bottom - legendH - 3f;
		EgoColor legSurface = isLight ? EgoOrbitalPalette.ObsidianTop : EgoOrbitalPalette.ObsidianBot;
		float thirdW = w / 3f;
		ui.DrawBuffer.AddText(new EgoRect(x, legY, thirdW, legendH), ui.TextArena.Alloc("●喜爱"), 9.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(legSurface, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(x + thirdW, legY, thirdW, legendH), ui.TextArena.Alloc("●专属口上"), 9.2f, EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(legSurface, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(x + thirdW * 2f, legY, thirdW, legendH), ui.TextArena.Alloc("●同室/驻店"), 9.2f, EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(legSurface, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
	}

	// =========================================================================
	// 2. RIGHT COMPLETE CHARACTER INTELLIGENCE SHEET (eraOCG2 Shots 2 & 3!)
	// =========================================================================

	private static void RenderRightDetailPane(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		TargetNpcSnapshot? npc,
		EgoRect pane,
		bool compact,
		bool isLight,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor rawAccent = npc is not null ? EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan) : EgoOrbitalPalette.ElectricCyan;
		EgoColor accent = rawAccent.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			rawAccent.WithAlpha(0.55f), rawAccent, 1.2f, 0f, opacity: p, zIndex: 323);

		if (npc is null)
		{
			ui.DrawBuffer.AddText(new EgoRect(pane.X + 20f, pane.Center.Y - 12f, pane.Width - 40f, 24f), ui.TextArena.Alloc("请在左侧角色名册选择任意角色查看完整情报档案。"), 13.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, zIndex: 325);
			return;
		}

		if (state.DossierActiveTab == 2)
		{
			RenderDeckAndStoryTab(ui, state, npc, pane, accent, rawAccent, compact, p, in cb);
			return;
		}
		if (state.DossierActiveTab == 3)
		{
			RenderSpeechAndColorTab(ui, state, npc, pane, accent, rawAccent, compact, p, in cb);
			return;
		}

		// Tab ① 综合情报 (PRINT_STATE): Left Scrollable Structured Dossier + Right Full-Height Portrait Frame (exact eraOCG2 Shot 2 geometry!)
		float pad = compact ? 10f : 14f;
		bool showRightPortraitCol = pane.Width >= 560f;
		float portColW = showRightPortraitCol ? Math.Clamp(pane.Width * 0.30f, 196f, 268f) : 0f;
		float gap = showRightPortraitCol ? (compact ? 10f : 14f) : 0f;

		var dossierVp = new EgoRect(pane.X + pad, pane.Y + pad, pane.Width - pad * 2f - portColW - gap, pane.Height - pad * 2f);
		if (showRightPortraitCol)
		{
			var portCol = new EgoRect(dossierVp.Right + gap, pane.Y + pad, portColW, pane.Height - pad * 2f);
			RenderRightPortraitShowcase(ui, state, npc, portCol, accent, rawAccent, compact, p, in cb);
		}

		// Scrollable Dossier Content (Pass 1: Estimate / Pass 2: Draw with clean scrollbar!)
		RenderPrintStateDossierScroll(ui, state, npc, dossierVp, accent, rawAccent, compact, isLight, p, in cb);
	}

	private static void RenderPrintStateDossierScroll(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		EgoRect vp,
		EgoColor accent,
		EgoColor rawAccent,
		bool compact,
		bool isLight,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float cw = MathF.Max(220f, vp.Width - 10f);
		bool blocked = state.DossierPortraitZoomOpen;

		// Compute exact content height so scroll clamp is pixel-accurate across all font scales (1.0x..1.58x)
		float hdrH = compact ? 128f : 142f;
		float bioH = MathF.Max(54f, ui.MeasureText((string.IsNullOrWhiteSpace(npc.Bio) ? "外置 EraScript 角色档案。" : npc.Bio).AsSpan(), 11.4f, bold: false, maxWidth: cw - 24f).Y + 34f);
		var traitGroups = npc.TraitGroups ?? [];
		float traitsH = 26f + Math.Max(1, traitGroups.Count) * 30f + 16f;
		var abilities = npc.Abilities ?? [];
		int abCols = cw >= 490f ? 3 : 2;
		int abRows = Math.Max(1, (abilities.Count + abCols - 1) / abCols);
		float abH = 28f + abRows * 32f + 10f;
		float specH = 58f;
		var secrets = npc.SecretNotes ?? [];
		float secH = 34f + secrets.Count * 58f + 10f;
		float totalH = hdrH + 10f + bioH + 10f + traitsH + 10f + abH + 10f + specH + 10f + secH + 16f;
		float maxScroll = MathF.Max(0f, totalH - vp.Height);

		if (!blocked && ui.TryConsumeScrollWheel(vp, out EgoVec2 wheel))
			state.DossierDetailScroll -= wheel.Y * 48f;
		state.DossierDetailScroll = Math.Clamp(state.DossierDetailScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(vp);
		float x = vp.X;
		float y = vp.Y - state.DossierDetailScroll;

		// --- A. Top Identity + 4 Vital Bars Card (eraOCG2 Shot 2 Header!) ---
		var hdrCard = new EgoRect(x, y, cw, hdrH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = hdrCard,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = rawAccent.WithAlpha(0.55f * p),
			BorderWidth = 1.15f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});

		// Square Face Avatar on left of header
		float avSz = compact ? 74f : 86f;
		var avR = new EgoRect(hdrCard.X + 10f, hdrCard.Y + 10f, avSz, avSz);
		ulong faceTex = cb.ResolvePortraitTextureId(npc);
		if (faceTex == 0UL) faceTex = cb.ResolvePortraitInfo(npc).TextureId;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = avR,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = rawAccent.WithAlpha(0.80f * p),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 325,
		});
		if (faceTex != 0UL)
			ui.DrawBuffer.AddImage(new EgoRect(avR.X + 2f, avR.Y + 2f, avR.Width - 4f, avR.Height - 4f), faceTex, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(8f), 326);
		else
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 18f, avR.Width, 36f), ui.TextArena.Alloc(npc.Monogram), 30f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 326);

		// Compact ID badge right below avatar
		ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Bottom + 5f, avSz, 16f), ui.TextArena.Alloc($"ID:{npc.NumericId}"), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 325);
		if (npc.FavoriteSlot > 0)
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Bottom + 20f, avSz, 15f), ui.TextArena.Alloc($"★喜爱{npc.FavoriteSlot}号"), 9.6f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);

		// Middle-Right of Header: Name (Gender) + Rank + Duel Rating + 4 Vital Bars + Meta Line
		float ix = avR.Right + 12f;
		float iw = MathF.Max(120f, hdrCard.Right - ix - 12f);
		float iy = hdrCard.Y + 8f;

		string nameHdr = $"{npc.Name}  [{npc.GenderLabel}]";
		string rankBadge = npc.FavorRank;
		float rkW = MathF.Max(82f, ui.MeasureText(rankBadge.AsSpan(), 10.2f, bold: true).X + 16f);
		float nmH = MathF.Max(20f, ui.MeasureText(nameHdr.AsSpan(), compact ? 14.4f : 16.4f, bold: true).Y);
		ui.DrawBuffer.AddText(new EgoRect(ix, iy, MathF.Max(80f, iw - rkW - 8f), nmH + 2f), ui.TextArena.Alloc(nameHdr), compact ? 14.4f : 16.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		var rkR = new EgoRect(hdrCard.Right - rkW - 10f, iy + 1f, rkW, 22f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = rkR, FillColor = rawAccent.WithAlpha(0.18f * p), BorderColor = rawAccent.WithAlpha(0.75f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(11f), ZIndex = 325 });
		ui.DrawBuffer.AddText(new EgoRect(rkR.X + 4f, rkR.Y + 3f, rkR.Width - 8f, 16f), ui.TextArena.Alloc(rankBadge), 10.0f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 326);
		iy += nmH + 3f;

		string subMeta = $"● 决斗等级:{npc.DuelRating}  ● 身高:{npc.HeightCm:0.0}cm  ● 卡片:[{(npc.LinkedCardCode > 0 ? $"#{npc.LinkedCardCode}" : "独立")}]  ● 来源:{npc.Origin}";
		ui.DrawBuffer.AddText(new EgoRect(ix, iy, iw, 16f), ui.TextArena.Alloc(subMeta), 10.0f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		iy += 20f;

		// 2×2 Vital Bars (体力 / 精气 / 好感 / 心情 — exact eraOCG2 density!)
		float barGap = 10f;
		float halfBw = (iw - barGap) * 0.5f;
		DrawDossierProgressBar(ui, new EgoRect(ix, iy, halfBw, 28f), "体力 (STA)", $"{npc.Stamina}/{npc.MaxStamina}", npc.Stamina / (float)Math.Max(1, npc.MaxStamina), EgoColor.FromHex("#F43F5E"), EgoColor.FromHex("#FB7185"), p);
		DrawDossierProgressBar(ui, new EgoRect(ix + halfBw + barGap, iy, halfBw, 28f), "精气 (ENE)", $"{npc.Energy}/{npc.MaxEnergy}", npc.Energy / (float)Math.Max(1, npc.MaxEnergy), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		iy += 32f;
		DrawDossierProgressBar(ui, new EgoRect(ix, iy, halfBw, 28f), "好感 (FAV)", $"{npc.Favorability} ({npc.FavorabilityPercent}%)", npc.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.ChampagneGold, p);
		DrawDossierProgressBar(ui, new EgoRect(ix + halfBw + barGap, iy, halfBw, 28f), "心情 (MOOD)", $"{npc.Mood}/100", Math.Clamp(npc.Mood / 100f, 0f, 1f), EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.EmeraldGlow, p);

		y += hdrH + 10f;

		// --- B. Profile Bio Card ---
		var bioCard = new EgoRect(x, y, cw, bioH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = bioCard, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(bioCard.X + 12f, bioCard.Y + 7f, bioCard.Width - 24f, 16f), ui.TextArena.Alloc($"□ 角色简介 · {npc.Title} □"), 10.6f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(bioCard.X + 12f, bioCard.Y + 26f, bioCard.Width - 24f, bioH - 30f), ui.TextArena.Alloc(string.IsNullOrWhiteSpace(npc.Bio) ? "外置 EraScript 角色档案。" : npc.Bio), 11.4f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, zIndex: 325);
		y += bioH + 10f;

		// --- C. □ 特性 □ Categorized Trait Table (exact eraOCG2 Shot 2!) ---
		var traitCard = new EgoRect(x, y, cw, traitsH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = traitCard, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(traitCard.X + 12f, traitCard.Y + 7f, traitCard.Width - 24f, 16f), ui.TextArena.Alloc("□ 特性与素質 (TRAITS) □"), 10.8f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);

		float ty = traitCard.Y + 28f;
		const float catColW = 86f;
		for (int g = 0; g < traitGroups.Count; g++)
		{
			NpcTraitGroupSnapshot grp = traitGroups[g];
			EgoColor gCol = EgoColor.FromHex(grp.AccentHex, EgoOrbitalPalette.ElectricCyan).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			ui.DrawBuffer.AddText(new EgoRect(traitCard.X + 12f, ty + 3f, catColW, 18f), ui.TextArena.Alloc($"{grp.CategoryLabel}："), 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 325);

			float cx = traitCard.X + 12f + catColW;
			for (int t = 0; t < grp.Tags.Count; t++)
			{
				string tag = $"[{grp.Tags[t]}]";
				float tw = Math.Clamp(ui.MeasureText(tag.AsSpan(), 10.2f, bold: true).X + 14f, 44f, 148f);
				if (cx + tw > traitCard.Right - 10f) break;
				var chipR = new EgoRect(cx, ty, tw, 22f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = chipR, FillColor = gCol.WithAlpha(isLight ? 0.14f : 0.16f), BorderColor = gCol.WithAlpha(0.55f), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(6f), ZIndex = 325 });
				ui.DrawBuffer.AddText(new EgoRect(chipR.X + 3f, chipR.Y + 3f, chipR.Width - 6f, 16f), ui.TextArena.Alloc(tag), 10.0f, gCol.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 326);
				cx += tw + 5f;
			}
			ty += 30f;
		}
		y += traitsH + 10f;

		// --- D. □ 能力 □ Multi-Column F~Ex Ability Matrix (exact eraOCG2 Shot 2!) ---
		var abCard = new EgoRect(x, y, cw, abH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = abCard, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(abCard.X + 12f, abCard.Y + 7f, abCard.Width - 24f, 16f), ui.TextArena.Alloc("□ 能力评级矩阵 (ABILITY · F~Ex) □"), 10.8f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);

		float cellGap = 8f;
		float cellW = (abCard.Width - 24f - cellGap * (abCols - 1)) / abCols;
		float ay = abCard.Y + 28f;
		for (int i = 0; i < abilities.Count; i++)
		{
			NpcAbilityRatingSnapshot ab = abilities[i];
			int r = i / abCols;
			int c = i % abCols;
			var cr = new EgoRect(abCard.X + 12f + c * (cellW + cellGap), ay + r * 32f, cellW, 26f);
			EgoColor rCol = EgoColor.FromHex(ab.RankColorHex, EgoOrbitalPalette.ElectricCyan).EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = cr, FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.60f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f * p), BorderWidth = 0.85f, Radius = EgoCornerRadii.All(6f), ZIndex = 325 });

			ui.DrawBuffer.AddText(new EgoRect(cr.X + 8f, cr.Y + 4f, cr.Width - 64f, 16f), ui.TextArena.Alloc(ab.Label), 10.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 326);
			ui.DrawBuffer.AddText(new EgoRect(cr.Right - 56f, cr.Y + 4f, 24f, 16f), ui.TextArena.Alloc(ab.RankLetter), 11.2f, rCol.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 326);
			ui.DrawBuffer.AddText(new EgoRect(cr.Right - 30f, cr.Y + 5f, 24f, 15f), ui.TextArena.Alloc($"{ab.Level}"), 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 326);

			// Mini fill underline along bottom of cell
			float fillW = MathF.Max(2f, (cr.Width - 12f) * (ab.Level / 9f));
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(cr.X + 6f, cr.Bottom - 3f, cr.Width - 12f, 2f), FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(0.65f), Radius = EgoCornerRadii.All(1f), ZIndex = 326 });
			if (ab.Level > 0)
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(cr.X + 6f, cr.Bottom - 3f, fillW, 2f), FillColor = rCol.WithAlpha(0.88f), Radius = EgoCornerRadii.All(1f), ZIndex = 327 });
		}
		y += abH + 10f;

		// --- E. □ 专长 □ 6-Column Horizontal Skill Strip ---
		var specCard = new EgoRect(x, y, cw, specH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = specCard, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(specCard.X + 12f, specCard.Y + 6f, specCard.Width - 24f, 16f), ui.TextArena.Alloc("□ 专长技艺 (SPECIALTIES) □"), 10.6f, EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);

		var specs = npc.Specialties ?? [];
		if (specs.Count > 0)
		{
			float sw = (specCard.Width - 24f - 6f * (specs.Count - 1)) / specs.Count;
			for (int i = 0; i < specs.Count; i++)
			{
				NpcAbilityRatingSnapshot sp = specs[i];
				var sr = new EgoRect(specCard.X + 12f + i * (sw + 6f), specCard.Y + 26f, sw, 24f);
				EgoColor sCol = EgoColor.FromHex(sp.RankColorHex, EgoOrbitalPalette.ElectricCyan).EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = sr, FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.65f * p), BorderColor = sCol.WithAlpha(0.45f * p), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(6f), ZIndex = 325 });
				ui.DrawBuffer.AddText(new EgoRect(sr.X + 4f, sr.Y + 4f, sr.Width - 8f, 16f), ui.TextArena.Alloc($"{sp.Label}:{sp.RankLetter} {sp.Level}"), 10.2f, sCol.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 326);
			}
		}
		y += specH + 10f;

		// --- F. □ 深度情报与个人剧情 □ Affinity-Gated Secret Notes (eraOCG2 Shot 2!) ---
		var secCard = new EgoRect(x, y, cw, secH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = secCard, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p), BorderColor = EgoOrbitalPalette.RoseOrbit.WithAlpha(0.45f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		string secHdr = $"□ 深度档案与个人剧情 ({FormatStoryPips(npc.StoryStageCompleted, npc.StoryStageTotal)}  {npc.StoryStageCompleted}/{npc.StoryStageTotal}) □";
		ui.DrawBuffer.AddText(new EgoRect(secCard.X + 12f, secCard.Y + 7f, secCard.Width - 24f, 16f), ui.TextArena.Alloc(secHdr), 10.6f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);

		float sy = secCard.Y + 28f;
		for (int i = 0; i < secrets.Count; i++)
		{
			NpcSecretNoteSnapshot note = secrets[i];
			var nr = new EgoRect(secCard.X + 12f, sy, secCard.Width - 24f, 52f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = nr,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(note.Unlocked ? 0.65f : 0.42f),
				BorderColor = (note.Unlocked ? rawAccent : EgoOrbitalPalette.BorderDim).WithAlpha(0.45f),
				BorderWidth = 0.9f,
				Radius = EgoCornerRadii.All(8f),
				ZIndex = 325,
			});
			ui.DrawBuffer.AddText(new EgoRect(nr.X + 10f, nr.Y + 5f, nr.Width - 20f, 16f), ui.TextArena.Alloc(note.Unlocked ? $"✓ {note.Title}" : $"🔒 {note.Title}"), 10.6f, (note.Unlocked ? accent : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: true, zIndex: 326);
			string body = note.Unlocked ? note.Text : $"● 需要 ({npc.Favorability}/{note.RequiredFavor}) 好感度才能解锁该段深度情报。";
			ui.DrawBuffer.AddText(new EgoRect(nr.X + 10f, nr.Y + 23f, nr.Width - 20f, 26f), ui.TextArena.Alloc(body), 10.2f, (note.Unlocked ? EgoOrbitalPalette.TextBody : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 326);
			sy += 58f;
		}

		ui.DrawBuffer.PopClip();

		// Scrollbar for Dossier Body
		if (maxScroll > 1f)
		{
			float trackH = vp.Height - 4f;
			float thumbH = Math.Clamp((vp.Height / MathF.Max(1f, totalH)) * trackH, 28f, trackH);
			float thumbY = vp.Y + 2f + (trackH - thumbH) * (state.DossierDetailScroll / maxScroll);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, vp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = 327 });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = rawAccent.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = 328 });
		}
	}

	private static void RenderRightPortraitShowcase(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		EgoRect col,
		EgoColor accent,
		EgoColor rawAccent,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		bool blocked = state.DossierPortraitZoomOpen;
		ExplorationEgoUiViews.PortraitVisualInfo pInfo = cb.ResolvePortraitInfo(npc);
		ulong tex = state.DossierPortraitMode switch
		{
			1 => cb.ResolvePortraitTextureId(npc) is var f && f != 0UL ? f : pInfo.TextureId,
			2 => cb.ResolveSignatureCardTextureId(npc) is var c && c != 0UL ? c : pInfo.TextureId,
			_ => pInfo.TextureId != 0UL ? pInfo.TextureId : cb.ResolveSignatureCardTextureId(npc),
		};

		float ctrlReserve = compact ? 102f : 124f;
		var frameR = new EgoRect(col.X, col.Y, col.Width, MathF.Max(150f, col.Height - ctrlReserve));
		bool frameHov = !blocked && frameR.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = frameR,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = (frameHov ? EgoOrbitalPalette.ChampagneGold : rawAccent).WithAlpha(0.85f * p),
			BorderWidth = frameHov ? 2.0f : 1.5f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});

		if (tex != 0UL)
		{
			var inner = new EgoRect(frameR.X + 3f, frameR.Y + 3f, frameR.Width - 6f, frameR.Height - 6f);
			ui.DrawBuffer.AddImage(inner, tex, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(9f), 325);
		}
		else
		{
			ui.DrawBuffer.AddText(new EgoRect(frameR.X, frameR.Center.Y - 32f, frameR.Width, 64f), ui.TextArena.Alloc(npc.Monogram), 52f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		}

		// Subtle Zoom Hint Pill in bottom-right of portrait
		var zoomBadge = new EgoRect(frameR.Right - 66f, frameR.Bottom - 26f, 60f, 20f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = zoomBadge, FillColor = EgoColor.FromRgba(8, 12, 24, 210), BorderColor = rawAccent.WithAlpha(0.75f), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 326 });
		ui.DrawBuffer.AddText(new EgoRect(zoomBadge.X, zoomBadge.Y + 3f, zoomBadge.Width, 14f), ui.TextArena.Alloc("🔍 细看"), 9.4f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: 327);

		if (frameHov && ui.TryConsumePointerRelease())
			state.DossierPortraitZoomOpen = true;

		// 3 Portrait Mode Pills (立绘 / 头像 / 王牌卡)
		float cy = frameR.Bottom + 7f;
		string[] pModes = ["立绘", "头像", "卡面"];
		float pmW = (col.Width - 8f) / 3f;
		for (int i = 0; i < 3; i++)
		{
			bool act = state.DossierPortraitMode == i;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_pm").Combine(i), new EgoRect(col.X + i * (pmW + 4f), cy, pmW, 24f), pModes[i], 0UL, act ? rawAccent : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
				state.DossierPortraitMode = i;
		}
		cy += 30f;

		// Outfit Switcher Pill
		string outfitBtn = pInfo.AvailableOutfitCount > 1 ? $"切换差分服装 ({pInfo.AvailableOutfitCount}套)" : $"当前衣装 · {npc.OutfitLabel}";
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_outfit_sw"), new EgoRect(col.X, cy, col.Width, 28f), outfitBtn, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, blocked, zIndex: 326))
			cb.CycleNpcOutfit(npc.Id);
		cy += 33f;

		// Outfit Tags + Location Summary
		string outfitLine = npc.OutfitTags is { Count: > 0 } ? string.Join(" ", npc.OutfitTags.Take(3).Select(static t => $"[{t}]")) : $"[{npc.OutfitLabel}]";
		ui.DrawBuffer.AddText(new EgoRect(col.X + 2f, cy, col.Width - 4f, 16f), ui.TextArena.Alloc(outfitLine), 9.6f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		cy += 17f;
		string locLine = $"📍 {npc.CityName} · {(string.IsNullOrEmpty(npc.RoomName) ? "卡片待命" : npc.RoomName)}";
		ui.DrawBuffer.AddText(new EgoRect(col.X + 2f, cy, col.Width - 4f, 16f), ui.TextArena.Alloc(locLine), 9.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
	}

	// =========================================================================
	// 3. TAB ② 卡组·羁绊与个人剧情 (eraOCG2 Shot 6!)
	// =========================================================================

	private static void RenderDeckAndStoryTab(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		EgoRect pane,
		EgoColor accent,
		EgoColor rawAccent,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float pad = compact ? 12f : 16f;
		float x = pane.X + pad;
		float y = pane.Y + pad;
		float w = pane.Width - pad * 2f;

		// Top Deck & Ace Card Banner
		float deckH = compact ? 86f : 104f;
		var deckBox = new EgoRect(x, y, w, deckH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = deckBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f * p), BorderWidth = 1.1f, Radius = EgoCornerRadii.All(12f), ZIndex = 324 });

		ulong aceTex = cb.ResolveSignatureCardTextureId(npc);
		float cardH = deckH - 16f;
		float cardW = MathF.Round(cardH * 0.69f);
		var aceR = new EgoRect(deckBox.X + 12f, deckBox.Y + 8f, cardW, cardH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = aceR, FillColor = EgoOrbitalPalette.CanvasVoid, BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.75f), BorderWidth = 1f, Radius = EgoCornerRadii.All(6f), ZIndex = 325 });
		if (aceTex != 0UL)
			ui.DrawBuffer.AddImage(new EgoRect(aceR.X + 1.5f, aceR.Y + 1.5f, aceR.Width - 3f, aceR.Height - 3f), aceTex, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(5f), 326);
		else
			ui.DrawBuffer.AddText(new EgoRect(aceR.X, aceR.Center.Y - 10f, aceR.Width, 20f), ui.TextArena.Alloc("✦"), 18f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, zIndex: 326);

		float dx = aceR.Right + 14f;
		float dw = MathF.Max(140f, deckBox.Right - dx - 14f);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 10f, dw, 16f), ui.TextArena.Alloc("■ 主战卡组与决斗履历 (DECK & RECORD)"), 10.8f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 32f, dw, 22f), ui.TextArena.Alloc($"{npc.PreferredDeckName}   (决斗等级 {npc.DuelRating})"), 13.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 58f, dw, 18f), ui.TextArena.Alloc($"累计交手：{npc.DuelsFought} 场  ·  {(npc.LinkedCardCode > 0 ? $"绑定王牌卡号 #{npc.LinkedCardCode}" : "星辉城独立牌手")}  ·  驻店：{(npc.AssignedToShop ? "旗舰卡店值班中" : "街区活动")}"), 11.0f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		y = deckBox.Bottom + 12f;
		float remainH = MathF.Max(120f, pane.Bottom - y - pad);
		float halfW = (w - 14f) * 0.5f;

		// Left Half: 6-Tier Bond Progression Ladder
		var leftCol = new EgoRect(x, y, halfW, remainH);
		ui.DrawBuffer.AddText(new EgoRect(leftCol.X, leftCol.Y, leftCol.Width, 18f), ui.TextArena.Alloc("■ 羁绊阶段解锁阶梯 (BOND LADDER)"), 11.2f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		float ly = leftCol.Y + 24f;
		float rowH = Math.Clamp((leftCol.Height - 26f - 5 * 5f) / 6f, 24f, 34f);
		for (int i = 0; i < s_favorLadder.Length; i++)
		{
			var (lbl, minFav) = s_favorLadder[i];
			bool reached = npc.Favorability >= minFav;
			var r = new EgoRect(leftCol.X, ly, leftCol.Width, rowH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = r, FillColor = reached ? rawAccent.WithAlpha(0.16f * p) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.76f * p), BorderColor = reached ? rawAccent.WithAlpha(0.68f * p) : EgoOrbitalPalette.BorderDim.WithAlpha(0.42f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(8f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(r.X + 10f, r.Center.Y - 8f, r.Width - 96f, 17f), ui.TextArena.Alloc(reached ? $"✓ {lbl}" : $"○ {lbl}"), 11.0f, (reached ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: reached, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(r.Right - 84f, r.Center.Y - 7f, 74f, 15f), ui.TextArena.Alloc($"需 {minFav}"), 10.0f, (reached ? accent : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			ly += rowH + 5f;
		}

		// Right Half: 4-Stage Personal Story Progress (eraOCG2 Shot 6 ○○○○!)
		var rightCol = new EgoRect(leftCol.Right + 14f, y, halfW, remainH);
		ui.DrawBuffer.AddText(new EgoRect(rightCol.X, rightCol.Y, rightCol.Width, 18f), ui.TextArena.Alloc($"■ 个人剧情进度 ({FormatStoryPips(npc.StoryStageCompleted, npc.StoryStageTotal)})"), 11.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		float sy = rightCol.Y + 24f;
		float sRowH = Math.Clamp((rightCol.Height - 26f - 3 * 8f) / 4f, 38f, 54f);
		for (int i = 0; i < 4; i++)
		{
			bool done = i < npc.StoryStageCompleted;
			var sr = new EgoRect(rightCol.X, sy, rightCol.Width, sRowH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = sr, FillColor = done ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.14f * p) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.76f * p), BorderColor = done ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.65f * p) : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(9f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(sr.X + 12f, sr.Y + 6f, sr.Width - 88f, 17f), ui.TextArena.Alloc(done ? $"● {s_storyStageTitles[i]}" : $"○ {s_storyStageTitles[i]}"), 11.4f, (done ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: done, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(sr.Right - 76f, sr.Y + 7f, 66f, 15f), ui.TextArena.Alloc(done ? "已达成" : $"好感 {s_storyStageReqs[i]}"), 9.8f, (done ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextDim).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.0f).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			string hint = done ? "已在星辉城经历该羁绊里程碑，可在剧情回顾中重温对话。" : $"通过日常对话、决斗切磋或同行探索提升好感度至 {s_storyStageReqs[i]} 解锁。";
			ui.DrawBuffer.AddText(new EgoRect(sr.X + 12f, sr.Y + 24f, sr.Width - 24f, 16f), ui.TextArena.Alloc(hint), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			sy += sRowH + 8f;
		}
	}

	// =========================================================================
	// 4. TAB ③ 通用台词与配色定制 (eraOCG2 Shot 3!)
	// =========================================================================

	private static void RenderSpeechAndColorTab(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		EgoRect pane,
		EgoColor accent,
		EgoColor rawAccent,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float pad = compact ? 12f : 16f;
		float x = pane.X + pad;
		float y = pane.Y + pad;
		float w = pane.Width - pad * 2f;

		// A. 12 Generic Speech Archetypes Grid (eraOCG2 Shot 3: [1]..[12] 通用台词!)
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc($"■ 通用台词口上风格（当前：[{npc.SpeechStyleKey}] · 点击立即生效并持久化）"), 11.4f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		y += 24f;

		int cols = w >= 620f ? 4 : 3;
		const float gGap = 7f;
		float bw = (w - gGap * (cols - 1)) / cols;
		float bh = compact ? 30f : 34f;
		for (int i = 0; i < s_speechArchetypes.Length; i++)
		{
			string style = s_speechArchetypes[i];
			bool active = string.Equals(npc.SpeechStyleKey, style, StringComparison.Ordinal);
			int r = i / cols;
			int c = i % cols;
			string lbl = $"[{i + 1:00}] {style}";
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_sp_st").Combine(i), new EgoRect(x + c * (bw + gGap), y + r * (bh + 6f), bw, bh), active ? $"★ {lbl}" : lbl, 0UL, active ? rawAccent : EgoOrbitalPalette.BorderDim, false, zIndex: 326))
				cb.SetNpcSpeechProfile(npc.Id, style, npc.CustomDialogColorHex);
		}
		int rows = (s_speechArchetypes.Length + cols - 1) / cols;
		y += rows * (bh + 6f) + 12f;

		// B. Dialogue Accent Color Presets (eraOCG2 Shot 3 Color Picker!)
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc($"■ 对话专属文字颜色（当前色值：{npc.AccentHex}）"), 11.4f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		y += 24f;

		int pCols = 5;
		float sw = (w - 8f * (pCols - 1)) / pCols;
		float sh = compact ? 28f : 32f;
		for (int i = 0; i < s_colorPresets.Length; i++)
		{
			var (cName, hex) = s_colorPresets[i];
			bool act = string.Equals(npc.AccentHex, hex, StringComparison.OrdinalIgnoreCase);
			EgoColor swatchCol = EgoColor.FromHex(hex, EgoOrbitalPalette.ElectricCyan);
			int r = i / pCols;
			int c = i % pCols;
			var sr = new EgoRect(x + c * (sw + 8f), y + r * (sh + 6f), sw, sh);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_col_pr").Combine(i), sr, act ? $"★ {cName}" : $"● {cName}", 0UL, swatchCol, false, zIndex: 326))
				cb.SetNpcSpeechProfile(npc.Id, npc.SpeechStyleKey, hex);
		}
		y += 2 * (sh + 6f) + 12f;

		// C. Live Dialogue Preview Box (eraOCG2 Shot 3: 示例文字 · 「示例对话」 · [示例按钮]!)
		float prevH = MathF.Max(82f, pane.Bottom - y - pad);
		var prevBox = new EgoRect(x, y, w, prevH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = prevBox, FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.84f * p), BorderColor = rawAccent.WithAlpha(0.75f * p), BorderWidth = 1.3f, Radius = EgoCornerRadii.All(12f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Y + 8f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc($"□ 实时台词配色预览 · {npc.Name} [{npc.SpeechStyleKey}] □"), 10.6f, accent.WithAlpha(p), bold: true, zIndex: 325);
		string sampleQuote = $"「今天星辉城的卡片共鸣也格外清晰呢，{npc.ShortName} 已经准备好和你来一场精彩的决斗了！」";
		ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Y + 30f, prevBox.Width - 28f, MathF.Max(22f, prevH - 60f)), ui.TextArena.Alloc(sampleQuote), 13.0f, accent.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 325);

		if (!string.IsNullOrWhiteSpace(npc.KojoScript))
			ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Bottom - 22f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc($"已绑定专属脚本：{npc.KojoScript}（支持 EraScript 热重载）"), 9.8f, EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f).WithAlpha(p), bold: false, zIndex: 325);
		else
			ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Bottom - 22f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc("当前使用三层性格通用口上（可在外置 data/characters/cast.erc 或 Mod 中绑定专属 .erk）"), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 325);
	}

	// =========================================================================
	// 5. STICKY BOTTOM FOOTER (eraOCG2 Shot 2: Favorite 1~5 + Prev/Next + Contextual Actions)
	// =========================================================================

	private static void RenderBottomFooterBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		List<TargetNpcSnapshot> roster,
		TargetNpcSnapshot? npc,
		int selectedIdx,
		EgoRect bar,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		bool blocked = state.DossierPortraitZoomOpen;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = bar,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = 324,
		});

		float btnH = bar.Height - 10f;
		float by = bar.Y + 5f;
		float lx = bar.X + 8f;

		// Left: Favorite Slots 1~5 (eraOCG2 Shot 2: [设为喜爱1号]..[设为喜爱5号]!)
		if (npc is not null)
		{
			int favSlots = compact ? 3 : 5;
			float slotW = compact ? 52f : 68f;
			for (int slot = 1; slot <= favSlots; slot++)
			{
				bool isSlot = npc.FavoriteSlot == slot;
				string lbl = compact ? $"★{slot}" : (isSlot ? $"★喜爱{slot}" : $"喜爱{slot}");
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_fav_s").Combine(slot), new EgoRect(lx, by, slotW, btnH), lbl, 0UL, isSlot ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
					cb.SetNpcFavoriteSlot(npc.Id, slot);
				lx += slotW + 5f;
			}
		}

		// Right: Contextual Action + Confirm Done
		float rx = bar.Right - 8f;
		string doneLbl = "确认完毕";
		float doneW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, doneLbl, hasIcon: true, btnH, minW: 86f);
		rx -= doneW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_done_foot"), new EgoRect(rx, by, doneW, btnH), doneLbl, CyberIcons.PackTextureId(CyberIcon.Check, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, blocked, zIndex: 326))
		{
			state.CharInfoOverlayOpen = false;
			return;
		}

		if (npc is not null && npc.IsUnlocked)
		{
			bool inSameRoom = string.Equals(npc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
			if (inSameRoom)
			{
				string compLbl = npc.IsFollowing ? "暂别同行" : "邀请同行";
				float compW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, compLbl, hasIcon: true, btnH, minW: 84f);
				rx -= (compW + 6f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_ft_comp"), new EgoRect(rx, by, compW, btnH), compLbl, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, blocked, zIndex: 326))
					cb.ToggleCompanion(npc.Id);

				string focLbl = "聚焦互动";
				float focW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, focLbl, hasIcon: true, btnH, minW: 84f);
				rx -= (focW + 6f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_ft_foc"), new EgoRect(rx, by, focW, btnH), focLbl, CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
				{
					cb.SelectTarget(npc.Id);
					state.CharInfoOverlayOpen = false;
				}
			}
			else if (npc.IsCardSpirit)
			{
				string sumLbl = "✦ 召唤至当前房间";
				float sumW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, sumLbl, hasIcon: false, btnH, minW: 112f);
				rx -= (sumW + 6f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_ft_sum"), new EgoRect(rx, by, sumW, btnH), sumLbl, 0UL, EgoOrbitalPalette.ChampagneGold, blocked, zIndex: 326))
				{
					cb.SummonSpirit(npc.Id);
					state.CharInfoOverlayOpen = false;
				}
			}
			else if (!string.IsNullOrEmpty(npc.RoomId))
			{
				string goLbl = "前往所在处";
				float goW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, goLbl, hasIcon: true, btnH, minW: 92f);
				rx -= (goW + 6f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_ft_goto"), new EgoRect(rx, by, goW, btnH), goLbl, CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
				{
					state.CharInfoOverlayOpen = false;
					cb.MoveToRoom(npc.RoomId);
				}
			}
		}

		// Center-Left/Available: Prev / Next Character Stepper (eraOCG2 Shot 2: [上一个角色] / [下一个角色]!)
		if (roster.Count > 1 && rx - lx >= 150f)
		{
			string prevLbl = compact ? "◀" : "◀ 上一角色";
			string nextLbl = compact ? "▶" : "下一角色 ▶";
			float pw = compact ? 38f : 92f;
			float nw = compact ? 38f : 92f;
			float midSpace = rx - lx;
			float cx = lx + MathF.Max(6f, (midSpace - (pw + nw + 48f)) * 0.5f);

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_prev_c"), new EgoRect(cx, by, pw, btnH), prevLbl, 0UL, EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
			{
				int nextI = (selectedIdx - 1 + roster.Count) % roster.Count;
				state.DossierSelectedNpcId = roster[nextI].Id;
				state.DossierDetailScroll = 0f;
			}
			ui.DrawBuffer.AddText(new EgoRect(cx + pw + 2f, by + (btnH - 16f) * 0.5f, 44f, 16f), ui.TextArena.Alloc($"{Math.Max(1, selectedIdx + 1)}/{roster.Count}"), 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 325);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_next_c"), new EgoRect(cx + pw + 48f, by, nw, btnH), nextLbl, 0UL, EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
			{
				int nextI = (selectedIdx + 1) % roster.Count;
				state.DossierSelectedNpcId = roster[nextI].Id;
				state.DossierDetailScroll = 0f;
			}
		}
	}

	private static void RenderPortraitZoomLightbox(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		EgoRect vp,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		const int z = 390;
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = vp, FillColor = EgoColor.FromRgba(6, 10, 20, 232), ZIndex = z });

		ExplorationEgoUiViews.PortraitVisualInfo info = cb.ResolvePortraitInfo(npc);
		ulong tex = info.TextureId != 0UL ? info.TextureId : cb.ResolveSignatureCardTextureId(npc);
		float maxH = vp.Height - 96f;
		float aspect = info.Aspect > 0.3f ? Math.Clamp(info.Aspect, 0.50f, 1.35f) : 0.70f;
		float drawH = MathF.Min(maxH, 760f);
		float drawW = MathF.Min(vp.Width - 64f, drawH * aspect);
		var imgR = new EgoRect(vp.Center.X - drawW * 0.5f, vp.Center.Y - drawH * 0.5f - 12f, drawW, drawH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(imgR.X - 4f, imgR.Y - 4f, imgR.Width + 8f, imgR.Height + 8f), FillColor = EgoOrbitalPalette.CanvasVoid, BorderColor = EgoOrbitalPalette.ChampagneGold, BorderWidth = 2f, Radius = EgoCornerRadii.All(14f), ZIndex = z + 1 });
		if (tex != 0UL)
			ui.DrawBuffer.AddImage(imgR, tex, EgoColor.White, EgoCornerRadii.All(10f), z + 2);
		else
			ui.DrawBuffer.AddText(new EgoRect(imgR.X, imgR.Center.Y - 36f, imgR.Width, 72f), ui.TextArena.Alloc(npc.Monogram), 68f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

		ui.DrawBuffer.AddText(new EgoRect(vp.X + 20f, imgR.Bottom + 14f, vp.Width - 40f, 22f), ui.TextArena.Alloc($"{npc.Name} · {npc.OutfitLabel}   （点击任意处或按 Esc 返回情报页）"), 13.0f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

		if (ui.TryConsumePointerRelease())
			state.DossierPortraitZoomOpen = false;
	}

	private static void DrawDossierProgressBar(EgoUi ui, EgoRect r, string label, string value, float ratio, EgoColor cStart, EgoColor cEnd, float p)
	{
		EgoColor readableVal = cStart.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, r.Width * 0.52f, 15f), ui.TextArena.Alloc(label), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.44f, r.Y, r.Width * 0.56f, 15f), ui.TextArena.Alloc(value), 9.8f, readableVal.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		var track = new EgoRect(r.X, r.Y + 17f, r.Width, 7f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = track, FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p), Radius = EgoCornerRadii.All(3.5f), ZIndex = 324 });
		float fw = Math.Clamp(ratio, 0f, 1f) * r.Width;
		if (fw >= 3f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(track.X, track.Y, fw, track.Height), FillColor = cStart.WithAlpha(p), GradientEndColor = cEnd.WithAlpha(p), GradientAngleDeg = 0f, Radius = EgoCornerRadii.All(3.5f), ZIndex = 325 });
	}

	private static string ExtractRankLetter(string favorRank)
	{
		if (string.IsNullOrWhiteSpace(favorRank)) return "E";
		char first = favorRank.Trim()[0];
		return char.IsLetter(first) ? char.ToUpperInvariant(first).ToString() : "E";
	}

	private static string FormatStoryPips(int completed, int total)
	{
		int t = Math.Clamp(total, 1, 6);
		int c = Math.Clamp(completed, 0, t);
		return new string('●', c) + new string('○', t - c);
	}
}
