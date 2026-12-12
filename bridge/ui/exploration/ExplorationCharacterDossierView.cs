using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Era Character Intelligence &amp; Roster Dossier (<c>人物情报图鉴 · PRINT_STATE</c>).
/// <para>
/// Follows <c>$game-ui-ux</c> cross-device layout, contrast, dynamic text-measurement, and deduplicated control hierarchy:
/// <list type="bullet">
///   <item><b>Zero Duplicate Controls</b>: single top-right <c>玩家档案</c> switch, single <c>关闭</c> action, direct scrollable/navigable left roster (no truncated bottom stepper or duplicate close/player buttons);</item>
///   <item><b>Single Character-Side Favorite Toggle</b>: one crisp SVG <c>喜爱 / 已喜爱</c> pill directly on the character identity card;</item>
///   <item><b>Vector SVG Badges &amp; Geometric Progress Pips</b>: replaces raw Unicode <c>♥S</c>, <c>□</c>, and emojis with crisp Lucide SVG icons, semantic rank capsules, and anti-aliased progress pills;</item>
///   <item><b>Clean Letter-Only Ability &amp; Specialty Ranks</b>: displays clear <c>F~Ex</c> rank badges without redundant numeric levels, plus aspect-preserving portrait framing.</item>
/// </list>
/// </para>
/// </summary>
internal static class ExplorationCharacterDossierView
{
	private static readonly (string Label, int MinFav)[] s_favorLadder =
	[
		("E · 萍水相逢", 0),
		("D · 初识决斗者", 40),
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
		bool compact = safe.Height < 540f || safe.Width < 980f;
		bool isLight = EgoOrbitalPalette.CanvasVoid.RelativeLuminance() >= 0.35f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.78f * p),
			ZIndex = 320,
		});

		float mw = MathF.Min(1280f, safe.Width - (compact ? 14f : 36f));
		float mh = MathF.Min(780f, safe.Height - (compact ? 12f : 28f));
		var modal = new EgoRect(
			safe.X + (safe.Width - mw) * 0.5f,
			safe.Y + (safe.Height - mh) * 0.5f,
			mw,
			mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, compact ? 14f : 20f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.72f), EgoOrbitalPalette.ElectricCyan,
			1.3f, 0.16f, opacity: p, zIndex: 322);

		float padX = compact ? 12f : 18f;
		float hdrY = modal.Y + (compact ? 8f : 12f);
		float btnH = compact ? 28f : 32f;

		// Top-Right Single Canonical Header Actions (no duplicate footer close or duplicate [-1] player button)
		float rx = modal.Right - padX;
		string closeLbl = compact ? ViewText.Get("ui.exploration.exploration_character_dossier_view.render.close_lbl") : ViewText.Get("ui.exploration.exploration_character_dossier_view.render.close_lbl");
		float closeW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, closeLbl, hasIcon: true, btnH, minW: 76f);
		rx -= closeW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_close"), new EgoRect(rx, hdrY, closeW, btnH), closeLbl, CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, state.DossierPortraitZoomOpen, zIndex: 326))
		{
			state.DossierPortraitZoomOpen = false;
			state.CharInfoOverlayOpen = false;
			return;
		}

		string playerBtnLbl = compact ? ViewText.Get("ui.exploration.exploration_character_dossier_view.render.player_btn_lbl") : ViewText.Format("ui.exploration.exploration_character_dossier_view.render.player_btn_lbl.2", ("player_name", snap.PlayerName));
		float playerBtnW = MathF.Min(210f, ExplorationEgoUiViews.MeasureCompactPillWidth(ui, playerBtnLbl, hasIcon: true, btnH, minW: 106f));
		rx -= (playerBtnW + 8f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_to_player"), new EgoRect(rx, hdrY, playerBtnW, btnH), playerBtnLbl, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, state.DossierPortraitZoomOpen, zIndex: 326))
		{
			state.DossierPortraitZoomOpen = false;
			state.CharInfoOverlayOpen = false;
			state.PlayerSheetOverlayOpen = true;
			return;
		}

		// Top-Left Title with SVG Sparkles Icon
		int unlockedTotal = snap.AllRosterNpcs?.Count ?? snap.PresentNpcs.Count;
		int spiritTotal = snap.TotalSpiritCount;
		float titleIconSz = compact ? 15f : 17f;
		EgoColor goldReadable = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		ui.DrawBuffer.AddImage(
			new EgoRect(modal.X + padX, hdrY + (btnH - titleIconSz) * 0.5f, titleIconSz, titleIconSz),
			CyberIcons.PackTextureId(CyberIcon.Sparkles, goldReadable.WithAlpha(p)),
			EgoColor.White, default, 325);

		string titleTxt = compact
			? ViewText.Format("ui.exploration.exploration_character_dossier_view.render.title_txt", ("unlocked_total", unlockedTotal))
			: ViewText.Format("ui.exploration.exploration_character_dossier_view.render.title_txt.2", ("unlocked_total", unlockedTotal), ("unlocked_spirit_count", snap.UnlockedSpiritCount), ("spirit_total", spiritTotal));
		float titFz = compact ? 13.8f : 15.6f;
		float titH = MathF.Max(titFz + 4f, ui.MeasureText(titleTxt.AsSpan(), titFz, bold: true).Y);
		float titX = modal.X + padX + titleIconSz + 7f;
		ui.DrawBuffer.AddText(
			new EgoRect(titX, hdrY + (btnH - titH) * 0.5f, MathF.Max(120f, rx - titX - 10f), titH + 2f),
			ui.TextArena.Alloc(titleTxt), titFz, EgoOrbitalPalette.TextBright.WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		// 4-Page Unified Tab Strip
		float tabY = hdrY + btnH + (compact ? 6f : 9f);
		float tabH = compact ? 28f : 32f;
		float tabGap = compact ? 5f : 8f;
		float tx = modal.X + padX;
		float rightEdge = modal.Right - padX;

		if (snap.PartyCount > 1 && state.DossierActiveTab != 1 && !compact)
		{
			string disLbl = ViewText.Format("ui.exploration.exploration_character_dossier_view.render.dis_lbl", ("party_count", snap.PartyCount));
			float disW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, disLbl, hasIcon: true, tabH, minW: 108f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_disband_top"), new EgoRect(rightEdge - disW, tabY, disW, tabH), disLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, state.DossierPortraitZoomOpen, zIndex: 326))
				cb.DismissAllCompanions();
			rightEdge -= (disW + 8f);
		}

		ReadOnlySpan<(int TabId, string Label, CyberIcon Icon, EgoColor Accent)> pageTabs =
		[
			(0, compact ? ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs") : ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs.2"), CyberIcon.BookOpen, EgoOrbitalPalette.ElectricCyan),
			(2, compact ? ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs.3") : ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs.4"), CyberIcon.Layers, EgoOrbitalPalette.RoseOrbit),
			(3, compact ? ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs.5") : ViewText.Get("ui.exploration.exploration_character_dossier_view.render.page_tabs.6"), CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow),
			(1, compact ? ViewText.Format("ui.exploration.exploration_character_dossier_view.render.page_tabs.7", ("unlocked_spirit_count", snap.UnlockedSpiritCount)) : ViewText.Format("ui.exploration.exploration_character_dossier_view.render.page_tabs.8", ("unlocked_spirit_count", snap.UnlockedSpiritCount), ("spirit_total", spiritTotal)), CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold),
		];
		float availTabsW = MathF.Max(220f, rightEdge - tx);
		float maxPerTab = (availTabsW - tabGap * (pageTabs.Length - 1)) / pageTabs.Length;
		for (int i = 0; i < pageTabs.Length; i++)
		{
			var (tabId, lbl, ic, acc) = pageTabs[i];
			bool act = state.DossierActiveTab == tabId;
			float natW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, lbl, hasIcon: !compact, tabH, minW: compact ? 74f : 124f);
			float tw = MathF.Min(natW, maxPerTab);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_pg").Combine(i), new EgoRect(tx, tabY, tw, tabH), lbl, compact ? 0UL : CyberIcons.PackTextureId(ic, act ? acc : EgoOrbitalPalette.TextMuted), act ? acc : EgoOrbitalPalette.BorderDim, state.DossierPortraitZoomOpen, zIndex: 326))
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

		// Spacious Two-Pane Master-Detail Layout (redundant bottom footer removed -> +50px breathing room!)
		float bottomPad = compact ? 8f : 14f;
		float contentH = MathF.Max(180f, modal.Bottom - contentY - bottomPad);
		float rosterW = compact ? MathF.Min(218f, modal.Width * 0.28f) : Math.Clamp(modal.Width * 0.245f, 272f, 314f);
		float colGap = compact ? 8f : 12f;
		var rosterPane = new EgoRect(modal.X + padX, contentY, rosterW, contentH);
		var detailPane = new EgoRect(rosterPane.Right + colGap, contentY, MathF.Max(260f, modal.Width - padX * 2f - rosterW - colGap), contentH);

		List<TargetNpcSnapshot> fullRoster = BuildFilteredRoster(snap, state);
		TargetNpcSnapshot? selected = ResolveSelectedCharacter(fullRoster, snap, state);

		RenderLeftRosterPane(ui, state, snap, fullRoster, selected, rosterPane, compact, isLight, p, in cb);
		RenderRightDetailPane(ui, state, snap, selected, detailPane, compact, isLight, p, in cb);

		// Optional High-Resolution Portrait Zoom Lightbox
		if (state.DossierPortraitZoomOpen && selected is not null)
		{
			RenderPortraitZoomLightbox(ui, state, selected, new EgoRect(0f, 0f, vpW, vpH), p, in cb);
			return;
		}

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.CharInfoOverlayOpen = false;
	}

	internal static List<TargetNpcSnapshot> BuildFilteredRoster(ExplorationUiSnapshot snap, ExplorationEgoUiState state)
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
			.OrderByDescending(static n => n.IsFavorite || n.FavoriteSlot > 0)
			.ThenBy(static n => n.FavoriteSlot > 0 ? n.FavoriteSlot : 99)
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
	// 1. LEFT ROSTER SIDEBAR (Search + Filters + Clean SVG Rank Capsules)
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
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1.0f, 0f, opacity: p, zIndex: 323);

		float x = pane.X + 9f;
		float w = pane.Width - 18f;
		float y = pane.Y + 9f;
		bool blocked = state.DossierPortraitZoomOpen;

		// A. Keyword Search Slot + Clear Button (Synced with native CJK LineEdit)
		bool hasQuery = !string.IsNullOrEmpty(state.DossierSearchQuery);
		float searchH = compact ? 28f : 30f;
		float clearW = hasQuery ? 28f : 0f;
		var searchR = new EgoRect(x, y, MathF.Max(80f, w - (hasQuery ? clearW + 4f : 0f)), searchH);
		state.DossierSearchInputRect = searchR;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = searchR,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.48f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(8f),
			ZIndex = 324,
		});
		if (!hasQuery)
		{
			ui.DrawBuffer.AddImage(
				new EgoRect(searchR.X + 8f, searchR.Center.Y - 6.5f, 13f, 13f),
				CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.TextDim.WithAlpha(p)),
				EgoColor.White, default, 325);
			ui.DrawBuffer.AddText(
				new EgoRect(searchR.X + 25f, searchR.Y + 6f, searchR.Width - 30f, searchH - 10f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.false")), 11.0f,
				EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		}
		if (hasQuery && ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_srch_clr"), new EgoRect(searchR.Right + 4f, y, clearW, searchH), "", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.AlertCrimson, blocked, zIndex: 326))
		{
			state.DossierSearchQuery = "";
			state.DossierRosterScroll = 0f;
		}
		y += searchH + 7f;

		// B. 5 Quick Filter Chips (全部 / 同室 / 同行 / 喜爱 / 卡灵)
		float fGap = 4f;
		float fw = (w - fGap * (s_rosterFilters.Length - 1)) / s_rosterFilters.Length;
		float fh = compact ? 23f : 25f;
		for (int i = 0; i < s_rosterFilters.Length; i++)
		{
			bool act = state.DossierRosterFilter == i;
			EgoColor fAcc = act
				? (i == 3 ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.ElectricCyan)
				: EgoOrbitalPalette.BorderDim;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_flt").Combine(i), new EgoRect(x + i * (fw + fGap), y, fw, fh), s_rosterFilters[i], 0UL, fAcc, blocked, zIndex: 326))
			{
				state.DossierRosterFilter = i;
				state.DossierRosterScroll = 0f;
			}
		}
		y += fh + 6f;

		// C. Show-Locked Toggle + Roster Count Strip
		string lockedLbl = state.DossierShowLocked ? ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.locked_lbl") : ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.locked_lbl.2");
		float togH = compact ? 21f : 23f;
		CyberIcon lockIcon = state.DossierShowLocked ? CyberIcon.Eye : CyberIcon.Filter;
		float togW = MathF.Min(w * 0.66f, ExplorationEgoUiViews.MeasureCompactPillWidth(ui, lockedLbl, hasIcon: true, togH, minW: 96f));
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_show_lock"), new EgoRect(x, y, togW, togH), lockedLbl, CyberIcons.PackTextureId(lockIcon, state.DossierShowLocked ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted), state.DossierShowLocked ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
			state.DossierShowLocked = !state.DossierShowLocked;
		ui.DrawBuffer.AddText(
			new EgoRect(x + togW + 4f, y + 3f, MathF.Max(36f, w - togW - 4f), 17f),
			ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.left_roster_pane.true", ("count", roster.Count))), 10.6f,
			EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.End, zIndex: 325);
		y += togH + 7f;

		// Scrollable Roster List (fills down to subtle bottom status hint)
		float legendH = compact ? 18f : 20f;
		var listVp = new EgoRect(x, y, w, MathF.Max(80f, pane.Bottom - y - legendH - 8f));

		float rowH = compact ? 52f : 58f;
		const float rowGap = 6f;
		float totalH = roster.Count * (rowH + rowGap);
		float maxScroll = MathF.Max(0f, totalH - listVp.Height);
		if (!blocked && ui.TryConsumeScrollWheel(listVp, out EgoVec2 delta))
			state.DossierRosterScroll -= delta.Y * 44f;
		state.DossierRosterScroll = Math.Clamp(state.DossierRosterScroll, 0f, maxScroll);

		if (roster.Count == 0)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(listVp.X + 8f, listVp.Y + 26f, listVp.Width - 16f, 40f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.false.2")),
				11.4f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false,
				textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap, zIndex: 325);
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
					bool isFav = npc.IsFavorite || npc.FavoriteSlot > 0;
					EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
					bool hov = inVp && rr.Contains(input.PointerPos);
					ref EgoOrbitalElemState st = ref state.Motion.Step(
						EgoId.Hash("ci_row").Combine(npc.Id), hov, hov && input.PointerDown, hov && input.PointerPressed,
						0.5f, 0.5f, i, dt, forceSelectedSpin: isSel);

					EgoColor rowBg = isSel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill;
					EgoColor borderCol = isSel || hov
						? accent
						: (isFav ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.50f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f));
					EgoOrbitalPrimitives.DrawRoundedPanel(
						ui, rr, 11f,
						rowBg,
						isSel ? accent.WithAlpha(0.18f) : EgoOrbitalPalette.ObsidianBot,
						borderCol, accent, isSel ? 1.5f : 1.0f, 0f,
						st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 324);

					// Left Avatar Thumbnail (uses real face texture when loaded, clean ring monogram fallback otherwise)
					float avSz = compact ? 36f : 40f;
					var avRect = new EgoRect(rr.X + 8f, rr.Center.Y - avSz * 0.5f, avSz, avSz);
					ulong rowFaceTex = npc.IsUnlocked ? cb.ResolvePortraitTextureId(npc) : 0UL;
					if (rowFaceTex != 0UL)
					{
						ui.DrawBuffer.AddRect(new EgoDrawCmd
						{
							Kind = EgoDrawCmdKind.SdfRect,
							Rect = avRect,
							FillColor = EgoOrbitalPalette.CanvasVoid,
							BorderColor = (isFav ? EgoOrbitalPalette.ChampagneGold : accent).WithAlpha(0.82f * p),
							BorderWidth = 1.3f,
							Radius = EgoCornerRadii.All(10f),
							ZIndex = 325,
						});
						DrawAspectFittedImage(ui, new EgoRect(avRect.X + 1.5f, avRect.Y + 1.5f, avRect.Width - 3f, avRect.Height - 3f), rowFaceTex, 1f, coverTop: true, p, radius: 8.5f, zIndex: 326);
					}
					else
					{
						EgoOrbitalPrimitives.DrawRingGauge(
							ui, avRect,
							npc.IsUnlocked ? npc.FavorabilityRatio : 0.04f,
							isFav ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.RoseOrbit,
							accent, npc.IsUnlocked ? npc.Monogram : "?", "", 2.6f,
							drawOuterTicks: false, primaryFontSize: compact ? 11.4f : 12.6f, opacity: p, zIndex: 325);
					}

					// Top-Right Semantic Bond Rank Capsule (SVG Heart + Rank Letter, never weird Unicode "♥S"!)
					string rankLetter = ExtractRankLetter(npc.FavorRank);
					float badgeW = npc.IsUnlocked ? (rankLetter.Length > 1 ? 46f : 40f) : 48f;
					float badgeH = 19f;
					var badgeR = new EgoRect(rr.Right - badgeW - 8f, rr.Y + 7f, badgeW, badgeH);
					DrawBondRankCapsule(ui, badgeR, npc.IsUnlocked, rankLetter, rowBg, isLight, p, zIndex: 325);

					// Row 1: Character Name + Crisp SVG Favorite / Following Micro-Icon
					float tx = avRect.Right + 10f;
					if (isFav)
					{
						EgoColor favStarCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(rowBg, 4.2f);
						ui.DrawBuffer.AddImage(
							new EgoRect(tx, rr.Y + 9f, 12f, 12f),
							CyberIcons.PackTextureId(CyberIcon.Heart, favStarCol.WithAlpha(p)),
							EgoColor.White, default, 326);
						tx += 15f;
					}
					else if (npc.IsFollowing)
					{
						EgoColor followCol = EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(rowBg, 4.2f);
						ui.DrawBuffer.AddImage(
							new EgoRect(tx, rr.Y + 9f, 12f, 12f),
							CyberIcons.PackTextureId(CyberIcon.Users, followCol.WithAlpha(p)),
							EgoColor.White, default, 326);
						tx += 15f;
					}

					EgoColor nameCol = !npc.IsUnlocked
						? EgoOrbitalPalette.TextDim
						: (isFav
							? EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(rowBg, 4.5f)
							: EgoOrbitalPalette.TextBright);
					float maxNameW = MathF.Max(38f, badgeR.X - tx - 6f);
					ui.DrawBuffer.AddText(
						new EgoRect(tx, rr.Y + 6f, maxNameW, 18f),
						ui.TextArena.Alloc(npc.ShortName), compact ? 11.8f : 12.6f,
						nameCol.WithAlpha(p), bold: true,
						textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

					// Row 2: Location + Geometric 4-Stage Story Progress Pills (replaces uneven Unicode "●●○○")
					float subX = avRect.Right + 10f;
					float pipsW = DrawGeometricStoryPips(ui, rr.Right - 8f, rr.Bottom - 13f, npc.StoryStageCompleted, npc.StoryStageTotal, p, zIndex: 325);

					if (npc.IsUnlocked && (inRoom || npc.AssignedToShop))
					{
						EgoColor dotCol = EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(rowBg, 3.5f);
						ui.DrawBuffer.AddRect(new EgoDrawCmd
						{
							Kind = EgoDrawCmdKind.SdfRect,
							Rect = new EgoRect(subX, rr.Bottom - 15f, 6f, 6f),
							FillColor = dotCol.WithAlpha(p),
							Radius = EgoCornerRadii.All(3f),
							ZIndex = 325,
						});
						subX += 10f;
					}

					string locSub = !npc.IsUnlocked
						? ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.loc_sub")
						: (inRoom
							? ViewText.Format("ui.exploration.exploration_character_dossier_view.left_roster_pane.loc_sub.2", ("room_name", npc.RoomName))
							: $"{npc.CityName} · {(string.IsNullOrEmpty(npc.RoomName) ? "待命" : npc.RoomName)}");
					EgoColor locCol = (inRoom && npc.IsUnlocked)
						? EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(rowBg, 4.2f)
						: EgoOrbitalPalette.TextMuted;
					ui.DrawBuffer.AddText(
						new EgoRect(subX, rr.Bottom - 20f, MathF.Max(32f, rr.Right - 14f - pipsW - subX), 15f),
						ui.TextArena.Alloc(locSub), 10.2f, locCol.WithAlpha(p), bold: false,
						textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

					if (hov && ui.TryConsumePointerRelease())
					{
						state.DossierSelectedNpcId = npc.Id;
						state.DossierDetailScroll = 0f;
					}
				}
				cy += rowH + rowGap;
			}
			ui.DrawBuffer.PopClip();

			if (maxScroll > 1f)
			{
				float trackH = listVp.Height - 4f;
				float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, totalH)) * trackH, 24f, trackH);
				float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.DossierRosterScroll / maxScroll);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, listVp.Y + 2f, 3f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.35f), Radius = EgoCornerRadii.All(1.5f), ZIndex = 326 });
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, thumbY, 3f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.75f), Radius = EgoCornerRadii.All(1.5f), ZIndex = 327 });
			}
		}

		// Subtle Footer Hint Strip
		float legY = pane.Bottom - legendH - 3f;
		ui.DrawBuffer.AddText(
			new EgoRect(x, legY, w, legendH),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.left_roster_pane.false.3")),
			9.8f, EgoOrbitalPalette.TextDim.WithAlpha(p),
			bold: false, textAlign: EgoAlign.Center, zIndex: 325);
	}

	private static void DrawBondRankCapsule(
		EgoUi ui,
		EgoRect rect,
		bool isUnlocked,
		string rankLetter,
		EgoColor surfaceBg,
		bool isLight,
		float p,
		int zIndex)
	{
		if (!isUnlocked)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rect,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.55f * p),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f * p),
				BorderWidth = 0.9f,
				Radius = EgoCornerRadii.All(rect.Height * 0.5f),
				ZIndex = zIndex,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(rect.X + 2f, rect.Y + 2f, rect.Width - 4f, rect.Height - 4f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.bond_rank_capsule.true")), 9.4f, EgoOrbitalPalette.TextDim.WithAlpha(p),
				bold: true, textAlign: EgoAlign.Center, zIndex: zIndex + 1);
			return;
		}

		EgoColor rankTone = ResolveRankSemanticColor(rankLetter);
		EgoColor fg = rankTone.EnsureReadableOn(surfaceBg, 4.2f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = rankTone.WithAlpha((isLight ? 0.14f : 0.18f) * p),
			BorderColor = rankTone.WithAlpha(0.62f * p),
			BorderWidth = 0.95f,
			Radius = EgoCornerRadii.All(rect.Height * 0.5f),
			ZIndex = zIndex,
		});

		const float iconSz = 10.5f;
		float iconX = rect.X + 7f;
		float iconY = rect.Center.Y - iconSz * 0.5f;
		ui.DrawBuffer.AddImage(
			new EgoRect(iconX, iconY, iconSz, iconSz),
			CyberIcons.PackTextureId(CyberIcon.Heart, fg.WithAlpha(p)),
			EgoColor.White, default, zIndex + 1);

		ui.DrawBuffer.AddText(
			new EgoRect(iconX + iconSz + 2f, rect.Y + 2f, MathF.Max(12f, rect.Right - (iconX + iconSz + 5f)), rect.Height - 4f),
			ui.TextArena.Alloc(rankLetter), 10.8f, fg.WithAlpha(p),
			bold: true, textAlign: EgoAlign.Center, zIndex: zIndex + 1);
	}

	private static float DrawGeometricStoryPips(EgoUi ui, float rightEdge, float centerY, int completed, int total, float p, int zIndex)
	{
		int t = Math.Clamp(total, 1, 6);
		int c = Math.Clamp(completed, 0, t);
		const float pipW = 6.5f;
		const float pipH = 4.0f;
		const float gap = 3.0f;
		float totalW = t * pipW + (t - 1) * gap;
		float startX = rightEdge - totalW;
		float y = centerY - pipH * 0.5f;

		for (int i = 0; i < t; i++)
		{
			bool lit = i < c;
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(startX + i * (pipW + gap), y, pipW, pipH),
				FillColor = lit
					? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.92f * p)
					: EgoOrbitalPalette.BorderDim.WithAlpha(0.42f * p),
				Radius = EgoCornerRadii.All(2f),
				ZIndex = zIndex,
			});
		}
		return totalW;
	}

	private static EgoColor ResolveRankSemanticColor(string rankLetter) =>
		(rankLetter ?? "").Trim().ToUpperInvariant() switch
		{
			"EX" or "SS" or "S" => EgoOrbitalPalette.ChampagneGold,
			"A" => EgoOrbitalPalette.RoseOrbit,
			"B" => EgoOrbitalPalette.ElectricCyan,
			"C" => EgoOrbitalPalette.EmeraldGlow,
			"D" => EgoOrbitalPalette.SoftCyan,
			_ => EgoOrbitalPalette.TextMuted,
		};

	// =========================================================================
	// 2. RIGHT COMPLETE CHARACTER INTELLIGENCE SHEET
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
			rawAccent.WithAlpha(0.50f), rawAccent, 1.15f, 0f, opacity: p, zIndex: 323);

		if (npc is null)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(pane.X + 20f, pane.Center.Y - 12f, pane.Width - 40f, 24f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.right_detail_pane.false")),
				13.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, zIndex: 325);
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

		// Tab ① 综合情报: Left Scrollable Dossier + Right Full-Height Portrait & Contextual Actions
		float pad = compact ? 10f : 14f;
		bool showRightPortraitCol = pane.Width >= 560f;
		float portColW = showRightPortraitCol ? Math.Clamp(pane.Width * 0.305f, 204f, 276f) : 0f;
		float gap = showRightPortraitCol ? (compact ? 10f : 14f) : 0f;

		var dossierVp = new EgoRect(pane.X + pad, pane.Y + pad, pane.Width - pad * 2f - portColW - gap, pane.Height - pad * 2f);
		if (showRightPortraitCol)
		{
			var portCol = new EgoRect(dossierVp.Right + gap, pane.Y + pad, portColW, pane.Height - pad * 2f);
			RenderRightPortraitShowcase(ui, state, snap, npc, portCol, accent, rawAccent, compact, p, in cb);
		}

		RenderPrintStateDossierScroll(ui, state, snap, npc, dossierVp, accent, rawAccent, compact, isLight, !showRightPortraitCol, p, in cb);
	}

	private static void RenderPrintStateDossierScroll(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		TargetNpcSnapshot npc,
		EgoRect vp,
		EgoColor accent,
		EgoColor rawAccent,
		bool compact,
		bool isLight,
		bool includeInlineActions,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float cw = MathF.Max(220f, vp.Width - 10f);
		bool blocked = state.DossierPortraitZoomOpen;

		float hdrH = compact ? 132f : (includeInlineActions ? 176f : 144f);
		string bioText = string.IsNullOrWhiteSpace(npc.Bio) ? ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.bio_text") : npc.Bio;
		float bioH = MathF.Max(56f, ui.MeasureText(bioText.AsSpan(), 11.6f, bold: false, maxWidth: cw - 24f).Y + 38f);
		var traitGroups = npc.TraitGroups ?? [];
		float traitsH = 32f + Math.Max(1, traitGroups.Count) * 30f + 12f;
		var abilities = npc.Abilities ?? [];
		int abCols = cw >= 480f ? 3 : 2;
		int abRows = Math.Max(1, (abilities.Count + abCols - 1) / abCols);
		float abH = 34f + abRows * 33f + 10f;
		float specH = 64f;
		var secrets = npc.SecretNotes ?? [];
		float secH = 36f + secrets.Count * 58f + 10f;
		float totalH = hdrH + 10f + bioH + 10f + traitsH + 10f + abH + 10f + specH + 10f + secH + 14f;
		float maxScroll = MathF.Max(0f, totalH - vp.Height);

		if (!blocked && ui.TryConsumeScrollWheel(vp, out EgoVec2 wheel))
			state.DossierDetailScroll -= wheel.Y * 48f;
		state.DossierDetailScroll = Math.Clamp(state.DossierDetailScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(vp);
		float x = vp.X;
		float y = vp.Y - state.DossierDetailScroll;

		// --- A. Top Identity Card + Single Favorite Toggle Button + 4 Vital Bars ---
		var hdrCard = new EgoRect(x, y, cw, hdrH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = hdrCard,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = rawAccent.WithAlpha(0.50f * p),
			BorderWidth = 1.1f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});

		float avSz = compact ? 76f : 88f;
		var avR = new EgoRect(hdrCard.X + 12f, hdrCard.Y + 12f, avSz, avSz);
		ulong faceTex = cb.ResolvePortraitTextureId(npc);
		float faceAspect = 1f;
		if (faceTex == 0UL)
		{
			var pInfo = cb.ResolvePortraitInfo(npc);
			faceTex = pInfo.TextureId;
			faceAspect = pInfo.Aspect > 0.1f ? pInfo.Aspect : 1f;
		}
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = avR,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = rawAccent.WithAlpha(0.80f * p),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = 325,
		});
		if (faceTex != 0UL)
		{
			DrawAspectFittedImage(ui, new EgoRect(avR.X + 2f, avR.Y + 2f, avR.Width - 4f, avR.Height - 4f), faceTex, faceAspect, coverTop: true, p, radius: 9f, zIndex: 326);
		}
		else
		{
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 18f, avR.Width, 36f), ui.TextArena.Alloc(npc.Monogram), 30f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 326);
		}

		ui.DrawBuffer.AddText(
			new EgoRect(avR.X, avR.Bottom + 6f, avSz, 16f),
			ui.TextArena.Alloc($"NO.{npc.NumericId:000}"), 10.2f,
			EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 325);

		float ix = avR.Right + 14f;
		float iw = MathF.Max(120f, hdrCard.Right - ix - 12f);
		float iy = hdrCard.Y + 10f;

		// Top-Right of Character Card: Single Favorite Toggle Button + Bond Rank Pill
		bool isFav = npc.IsFavorite || npc.FavoriteSlot > 0;
		string favBtnLbl = isFav ? ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.fav_btn_lbl") : ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.fav_btn_lbl.2");
		EgoColor favAccent = isFav ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.RoseOrbit;
		float favBtnH = 26f;
		float favBtnW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, favBtnLbl, hasIcon: true, favBtnH, minW: 74f);
		var favBtnRect = new EgoRect(hdrCard.Right - favBtnW - 12f, iy, favBtnW, favBtnH);
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("ci_fav_single"), favBtnRect, favBtnLbl,
			CyberIcons.PackTextureId(CyberIcon.Heart, isFav ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.RoseOrbit),
			isFav ? favAccent : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
		{
			cb.ToggleFavoriteNpc(npc.Id);
		}

		string rankBadge = npc.FavorRank;
		float rkW = MathF.Max(82f, ui.MeasureText(rankBadge.AsSpan(), 10.4f, bold: true).X + 18f);
		var rkR = new EgoRect(favBtnRect.X - rkW - 8f, iy + 1.5f, rkW, 23f);
		if (rkR.X > ix + 90f)
		{
			EgoColor rankCol = ResolveRankSemanticColor(ExtractRankLetter(rankBadge));
			EgoColor rankFg = rankCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rkR,
				FillColor = rankCol.WithAlpha(0.16f * p),
				BorderColor = rankCol.WithAlpha(0.65f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(11.5f),
				ZIndex = 325,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(rkR.X + 6f, rkR.Y + 3f, rkR.Width - 12f, 17f),
				ui.TextArena.Alloc(rankBadge), 10.4f, rankFg.WithAlpha(p),
				bold: true, textAlign: EgoAlign.Center, zIndex: 326);
		}

		string nameHdr = $"{npc.Name}  ·  {npc.GenderLabel}";
		float nameRightLimit = rkR.X > ix + 90f ? rkR.X - 8f : favBtnRect.X - 8f;
		float nmFz = compact ? 14.6f : 16.4f;
		float nmH = MathF.Max(22f, ui.MeasureText(nameHdr.AsSpan(), nmFz, bold: true).Y);
		ui.DrawBuffer.AddText(
			new EgoRect(ix, iy + 1f, MathF.Max(72f, nameRightLimit - ix), nmH + 2f),
			ui.TextArena.Alloc(nameHdr), nmFz, EgoOrbitalPalette.TextBright.WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		iy += MathF.Max(nmH, favBtnH) + 4f;

		string cardMeta = npc.LinkedCardCode > 0 ? ViewText.Format("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.card_meta", ("linked_card_code", npc.LinkedCardCode)) : ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.card_meta.2");
		string subMeta = ViewText.Format("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.sub_meta", ("duel_rating", npc.DuelRating), ("height_cm", $"{npc.HeightCm:0.0}"), ("card_meta", cardMeta), ("origin", npc.Origin));
		ui.DrawBuffer.AddText(
			new EgoRect(ix, iy, iw, 16f),
			ui.TextArena.Alloc(subMeta), 10.6f,
			EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		iy += 21f;

		// 2×2 Vital Bars (体力 / 精气 / 好感 / 心情)
		float barGap = 12f;
		float halfBw = (iw - barGap) * 0.5f;
		DrawDossierProgressBar(ui, new EgoRect(ix, iy, halfBw, 28f), ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll"), $"{npc.Stamina}/{npc.MaxStamina}", npc.Stamina / (float)Math.Max(1, npc.MaxStamina), EgoColor.FromHex("#F43F5E"), EgoColor.FromHex("#FB7185"), p);
		DrawDossierProgressBar(ui, new EgoRect(ix + halfBw + barGap, iy, halfBw, 28f), ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.2"), $"{npc.Energy}/{npc.MaxEnergy}", npc.Energy / (float)Math.Max(1, npc.MaxEnergy), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		iy += 31f;
		DrawDossierProgressBar(ui, new EgoRect(ix, iy, halfBw, 28f), ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.3"), $"{npc.Favorability} ({npc.FavorabilityPercent}%)", npc.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.ChampagneGold, p);
		DrawDossierProgressBar(ui, new EgoRect(ix + halfBw + barGap, iy, halfBw, 28f), ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.4"), $"{npc.Mood}/100", Math.Clamp(npc.Mood / 100f, 0f, 1f), EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.EmeraldGlow, p);

		// Narrow-screen fallback for contextual character interaction buttons when right portrait column is hidden
		if (includeInlineActions && npc.IsUnlocked)
		{
			iy += 32f;
			RenderContextualCharacterActions(ui, state, snap, npc, new EgoRect(ix, iy, iw, 28f), blocked, in cb);
		}

		y += hdrH + 10f;

		// --- B. Profile Bio Card ---
		var bioCard = new EgoRect(x, y, cw, bioH);
		DrawSectionCardShell(ui, bioCard, ViewText.Format("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.5", ("title", npc.Title)), "", EgoOrbitalPalette.ChampagneGold, p);
		ui.DrawBuffer.AddText(
			new EgoRect(bioCard.X + 14f, bioCard.Y + 30f, bioCard.Width - 28f, bioH - 36f),
			ui.TextArena.Alloc(bioText), 11.6f, EgoOrbitalPalette.TextBody.WithAlpha(p),
			bold: false, textOverflow: EgoTextOverflow.Wrap, zIndex: 325);
		y += bioH + 10f;

		// --- C. Categorized Trait Chips (clean rounded pills without raw "[...]" brackets) ---
		var traitCard = new EgoRect(x, y, cw, traitsH);
		DrawSectionCardShell(ui, traitCard, ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.traits"), "TRAITS", EgoOrbitalPalette.SoftCyan, p);

		float ty = traitCard.Y + 32f;
		const float catColW = 84f;
		for (int g = 0; g < traitGroups.Count; g++)
		{
			NpcTraitGroupSnapshot grp = traitGroups[g];
			EgoColor gCol = EgoColor.FromHex(grp.AccentHex, EgoOrbitalPalette.ElectricCyan).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			ui.DrawBuffer.AddText(
				new EgoRect(traitCard.X + 14f, ty + 3f, catColW, 18f),
				ui.TextArena.Alloc(grp.CategoryLabel), 10.8f,
				EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 325);

			float cx = traitCard.X + 14f + catColW;
			for (int t = 0; t < grp.Tags.Count; t++)
			{
				string cleanTag = grp.Tags[t].Trim('[', ']', ' ');
				if (string.IsNullOrEmpty(cleanTag)) continue;
				float tw = Math.Clamp(ui.MeasureText(cleanTag.AsSpan(), 10.6f, bold: true).X + 18f, 48f, 156f);
				if (cx + tw > traitCard.Right - 12f) break;
				var chipR = new EgoRect(cx, ty, tw, 23f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = chipR,
					FillColor = gCol.WithAlpha(isLight ? 0.13f : 0.16f),
					BorderColor = gCol.WithAlpha(0.50f),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(11.5f),
					ZIndex = 325,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(chipR.X + 5f, chipR.Y + 3f, chipR.Width - 10f, 17f),
					ui.TextArena.Alloc(cleanTag), 10.5f, gCol.WithAlpha(p),
					bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 326);
				cx += tw + 6f;
			}
			ty += 30f;
		}
		y += traitsH + 10f;

		// --- D. Multi-Column Ability Matrix (Letter-Only F~Ex Rank Badge, NO numeric tail!) ---
		var abCard = new EgoRect(x, y, cw, abH);
		DrawSectionCardShell(ui, abCard, ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.6"), "F ~ Ex", EgoOrbitalPalette.ChampagneGold, p);

		float cellGap = 8f;
		float cellW = (abCard.Width - 28f - cellGap * (abCols - 1)) / abCols;
		float ay = abCard.Y + 33f;
		for (int i = 0; i < abilities.Count; i++)
		{
			NpcAbilityRatingSnapshot ab = abilities[i];
			int r = i / abCols;
			int c = i % abCols;
			var cr = new EgoRect(abCard.X + 14f + c * (cellW + cellGap), ay + r * 33f, cellW, 27f);
			EgoColor rCol = EgoColor.FromHex(ab.RankColorHex, ResolveRankSemanticColor(ab.RankLetter)).EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.62f * p),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.42f * p),
				BorderWidth = 0.85f,
				Radius = EgoCornerRadii.All(7f),
				ZIndex = 325,
			});

			ui.DrawBuffer.AddText(
				new EgoRect(cr.X + 9f, cr.Y + 4f, MathF.Max(36f, cr.Width - 46f), 17f),
				ui.TextArena.Alloc(ab.Label), 11.0f, EgoOrbitalPalette.TextBright.WithAlpha(p),
				bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 326);

			// Crisp Rank Letter Pill on Right (no number shown!)
			var letterPill = new EgoRect(cr.Right - 34f, cr.Y + 3.5f, 26f, 18f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = letterPill,
				FillColor = rCol.WithAlpha(0.16f * p),
				BorderColor = rCol.WithAlpha(0.55f * p),
				BorderWidth = 0.8f,
				Radius = EgoCornerRadii.All(5f),
				ZIndex = 326,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(letterPill.X, letterPill.Y + 1f, letterPill.Width, letterPill.Height - 2f),
				ui.TextArena.Alloc(ab.RankLetter), 11.2f, rCol.WithAlpha(p),
				bold: true, textAlign: EgoAlign.Center, zIndex: 327);

			// Subtle bottom rank bar
			float fillW = MathF.Max(2f, (cr.Width - 14f) * Math.Clamp(ab.Level / 9f, 0f, 1f));
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(cr.X + 7f, cr.Bottom - 2.5f, cr.Width - 14f, 1.8f), FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(0.55f), Radius = EgoCornerRadii.All(1f), ZIndex = 326 });
			if (ab.Level > 0)
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(cr.X + 7f, cr.Bottom - 2.5f, fillW, 1.8f), FillColor = rCol.WithAlpha(0.85f), Radius = EgoCornerRadii.All(1f), ZIndex = 327 });
		}
		y += abH + 10f;

		// --- E. 6-Column Specialties Strip (Letter-Only Rank, NO numeric tail!) ---
		var specCard = new EgoRect(x, y, cw, specH);
		DrawSectionCardShell(ui, specCard, ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.specialties"), "SPECIALTIES", EgoOrbitalPalette.EmeraldGlow, p);

		var specs = npc.Specialties ?? [];
		if (specs.Count > 0)
		{
			float sw = (specCard.Width - 28f - 6f * (specs.Count - 1)) / specs.Count;
			for (int i = 0; i < specs.Count; i++)
			{
				NpcAbilityRatingSnapshot sp = specs[i];
				var sr = new EgoRect(specCard.X + 14f + i * (sw + 6f), specCard.Y + 31f, sw, 25f);
				EgoColor sCol = EgoColor.FromHex(sp.RankColorHex, ResolveRankSemanticColor(sp.RankLetter)).EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = sr,
					FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.65f * p),
					BorderColor = sCol.WithAlpha(0.45f * p),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(7f),
					ZIndex = 325,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(sr.X + 8f, sr.Y + 4f, MathF.Max(20f, sr.Width - 30f), 17f),
					ui.TextArena.Alloc(sp.Label), 10.6f, EgoOrbitalPalette.TextBright.WithAlpha(p),
					bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 326);
				ui.DrawBuffer.AddText(
					new EgoRect(sr.Right - 24f, sr.Y + 4f, 18f, 17f),
					ui.TextArena.Alloc(sp.RankLetter), 11.2f, sCol.WithAlpha(p),
					bold: true, textAlign: EgoAlign.End, zIndex: 326);
			}
		}
		y += specH + 10f;

		// --- F. Affinity-Gated Secret Dossier Notes ---
		var secCard = new EgoRect(x, y, cw, secH);
		DrawSectionCardShell(ui, secCard, ViewText.Get("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.7"), ViewText.Format("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.8", ("story_stage_completed", npc.StoryStageCompleted), ("story_stage_total", npc.StoryStageTotal)), EgoOrbitalPalette.RoseOrbit, p);

		float sy = secCard.Y + 32f;
		for (int i = 0; i < secrets.Count; i++)
		{
			NpcSecretNoteSnapshot note = secrets[i];
			var nr = new EgoRect(secCard.X + 14f, sy, secCard.Width - 28f, 52f);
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

			EgoColor noteTitleCol = note.Unlocked ? accent : EgoOrbitalPalette.TextMuted;
			CyberIcon noteIcon = note.Unlocked ? CyberIcon.Check : CyberIcon.Lock;
			ui.DrawBuffer.AddImage(
				new EgoRect(nr.X + 10f, nr.Y + 6.5f, 13f, 13f),
				CyberIcons.PackTextureId(noteIcon, noteTitleCol.WithAlpha(p)),
				EgoColor.White, default, 326);
			ui.DrawBuffer.AddText(
				new EgoRect(nr.X + 27f, nr.Y + 5f, nr.Width - 37f, 16f),
				ui.TextArena.Alloc(note.Title), 10.8f, noteTitleCol.WithAlpha(p), bold: true, zIndex: 326);

			string body = note.Unlocked ? note.Text : ViewText.Format("ui.exploration.exploration_character_dossier_view.print_state_dossier_scroll.body", ("required_favor", note.RequiredFavor), ("favorability", npc.Favorability), ("required_favor2", note.RequiredFavor));
			ui.DrawBuffer.AddText(
				new EgoRect(nr.X + 10f, nr.Y + 24f, nr.Width - 20f, 25f),
				ui.TextArena.Alloc(body), 10.4f,
				(note.Unlocked ? EgoOrbitalPalette.TextBody : EgoOrbitalPalette.TextDim).WithAlpha(p),
				bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 326);
			sy += 58f;
		}

		ui.DrawBuffer.PopClip();

		if (maxScroll > 1f)
		{
			float trackH = vp.Height - 4f;
			float thumbH = Math.Clamp((vp.Height / MathF.Max(1f, totalH)) * trackH, 28f, trackH);
			float thumbY = vp.Y + 2f + (trackH - thumbH) * (state.DossierDetailScroll / maxScroll);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, vp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = 327 });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = rawAccent.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = 328 });
		}
	}

	private static void DrawSectionCardShell(EgoUi ui, EgoRect card, string title, string rightTag, EgoColor barColor, float p)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = card,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.50f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = 324,
		});

		EgoColor readable = barColor.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(card.X + 12f, card.Y + 9f, 3.5f, 14f),
			FillColor = readable.WithAlpha(p),
			Radius = EgoCornerRadii.All(1.75f),
			ZIndex = 325,
		});
		ui.DrawBuffer.AddText(
			new EgoRect(card.X + 21f, card.Y + 7f, MathF.Max(80f, card.Width - 168f), 18f),
			ui.TextArena.Alloc(title), 11.4f, readable.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		if (!string.IsNullOrEmpty(rightTag))
		{
			ui.DrawBuffer.AddText(
				new EgoRect(card.Right - 150f, card.Y + 8f, 136f, 16f),
				ui.TextArena.Alloc(rightTag), 10.0f, EgoOrbitalPalette.TextDim.WithAlpha(p),
				bold: true, textAlign: EgoAlign.End, monospace: true, maxLines: 1, zIndex: 325);
		}
	}

	private static void RenderRightPortraitShowcase(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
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
		ulong tex;
		float aspect;
		switch (state.DossierPortraitMode)
		{
			case 1:
				ulong f = cb.ResolvePortraitTextureId(npc);
				tex = f != 0UL ? f : pInfo.TextureId;
				aspect = f != 0UL ? 1f : (pInfo.Aspect > 0.1f ? pInfo.Aspect : 1f);
				break;
			case 2:
				ulong c = cb.ResolveSignatureCardTextureId(npc);
				tex = c != 0UL ? c : pInfo.TextureId;
				aspect = c != 0UL ? 1f : (pInfo.Aspect > 0.1f ? pInfo.Aspect : 1f);
				break;
			default:
				tex = pInfo.TextureId != 0UL ? pInfo.TextureId : cb.ResolveSignatureCardTextureId(npc);
				aspect = pInfo.TextureId != 0UL && pInfo.Aspect > 0.1f ? pInfo.Aspect : 1f;
				break;
		}

		// Reserve clean stacked controls below portrait: 3 mode tabs + outfit switcher + contextual actions + location
		bool hasActionRow = npc.IsUnlocked;
		float ctrlReserve = (compact ? 104f : 116f) + (hasActionRow ? 34f : 0f);
		var frameR = new EgoRect(col.X, col.Y, col.Width, MathF.Max(156f, col.Height - ctrlReserve));
		bool frameHov = !blocked && frameR.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = frameR,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = (frameHov ? EgoOrbitalPalette.ChampagneGold : rawAccent).WithAlpha(0.82f * p),
			BorderWidth = frameHov ? 1.9f : 1.35f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});

		if (tex != 0UL)
		{
			var inner = new EgoRect(frameR.X + 3f, frameR.Y + 3f, frameR.Width - 6f, frameR.Height - 6f);
			DrawAspectFittedImage(ui, inner, tex, aspect, coverTop: state.DossierPortraitMode == 0, p, radius: 9f, zIndex: 325);
		}
		else
		{
			ui.DrawBuffer.AddText(
				new EgoRect(frameR.X, frameR.Center.Y - 32f, frameR.Width, 64f),
				ui.TextArena.Alloc(npc.Monogram), 52f, accent.WithAlpha(p),
				bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		}

		// Clean Vector SVG Zoom Pill in bottom-right of portrait
		var zoomBadge = new EgoRect(frameR.Right - 72f, frameR.Bottom - 28f, 64f, 22f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = zoomBadge,
			FillColor = EgoColor.FromRgba(8, 12, 24, 214),
			BorderColor = (frameHov ? EgoOrbitalPalette.ChampagneGold : rawAccent).WithAlpha(0.75f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = 326,
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(zoomBadge.X + 8f, zoomBadge.Center.Y - 6f, 12f, 12f),
			CyberIcons.PackTextureId(CyberIcon.ZoomIn, EgoColor.White),
			EgoColor.White, default, 327);
		ui.DrawBuffer.AddText(
			new EgoRect(zoomBadge.X + 22f, zoomBadge.Y + 3f, zoomBadge.Width - 26f, 16f),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.true")), 10.0f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: 327);

		if (frameHov && ui.TryConsumePointerRelease())
			state.DossierPortraitZoomOpen = true;

		// 3 Portrait Mode Pills (立绘 / 头像 / 卡面)
		float cy = frameR.Bottom + 7f;
		string[] pModes = [ViewText.Get("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.p_modes"), ViewText.Get("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.p_modes.2"), ViewText.Get("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.p_modes.3")];
		float pmW = (col.Width - 8f) / 3f;
		for (int i = 0; i < 3; i++)
		{
			bool act = state.DossierPortraitMode == i;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_pm").Combine(i), new EgoRect(col.X + i * (pmW + 4f), cy, pmW, 24f), pModes[i], 0UL, act ? rawAccent : EgoOrbitalPalette.BorderDim, blocked, zIndex: 326))
				state.DossierPortraitMode = i;
		}
		cy += 29f;

		// Outfit Switcher Pill
		string outfitBtn = pInfo.AvailableOutfitCount > 1 ? ViewText.Format("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.outfit_btn", ("available_outfit_count", pInfo.AvailableOutfitCount)) : ViewText.Format("ui.exploration.exploration_character_dossier_view.right_portrait_showcase.outfit_btn.2", ("outfit_label", npc.OutfitLabel));
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_outfit_sw"), new EgoRect(col.X, cy, col.Width, 27f), outfitBtn, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, blocked, zIndex: 326))
			cb.CycleNpcOutfit(npc.Id);
		cy += 32f;

		// Contextual Character Actions right under the portrait (deduplicated from old footer!)
		if (hasActionRow)
		{
			RenderContextualCharacterActions(ui, state, snap, npc, new EgoRect(col.X, cy, col.Width, 28f), blocked, in cb);
			cy += 33f;
		}

		// Clean Outfit Summary + SVG Compass Location
		string outfitLine = npc.OutfitTags is { Count: > 0 }
			? string.Join(" · ", npc.OutfitTags.Take(3).Select(static t => t.Trim('[', ']', ' ')))
			: npc.OutfitLabel;
		ui.DrawBuffer.AddText(
			new EgoRect(col.X + 2f, cy, col.Width - 4f, 15f),
			ui.TextArena.Alloc(outfitLine), 10.0f,
			EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		cy += 17f;

		ui.DrawBuffer.AddImage(
			new EgoRect(col.X + 2f, cy + 1.5f, 12f, 12f),
			CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.TextMuted.WithAlpha(p)),
			EgoColor.White, default, 325);
		string locLine = $"{npc.CityName} · {(string.IsNullOrEmpty(npc.RoomName) ? "卡片待命" : npc.RoomName)}";
		ui.DrawBuffer.AddText(
			new EgoRect(col.X + 18f, cy, MathF.Max(40f, col.Width - 20f), 15f),
			ui.TextArena.Alloc(locLine), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
	}

	private static void RenderContextualCharacterActions(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		TargetNpcSnapshot npc,
		EgoRect row,
		bool blocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		bool inSameRoom = string.Equals(npc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
		if (inSameRoom)
		{
			float halfW = (row.Width - 6f) * 0.5f;
			if (ExplorationEgoUiViews.DrawCompactPill(
				ui, state, EgoId.Hash("ci_ft_foc"), new EgoRect(row.X, row.Y, halfW, row.Height),
				ViewText.Get("ui.exploration.exploration_character_dossier_view.contextual_character_actions"), CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.ElectricCyan),
				EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
			{
				cb.SelectTarget(npc.Id);
				state.CharInfoOverlayOpen = false;
			}

			string compLbl = npc.IsFollowing ? ViewText.Get("ui.exploration.exploration_character_dossier_view.contextual_character_actions.comp_lbl") : ViewText.Get("ui.exploration.exploration_character_dossier_view.contextual_character_actions.comp_lbl.2");
			EgoColor compCol = npc.IsFollowing ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.EmeraldGlow;
			if (ExplorationEgoUiViews.DrawCompactPill(
				ui, state, EgoId.Hash("ci_ft_comp"), new EgoRect(row.X + halfW + 6f, row.Y, halfW, row.Height),
				compLbl, CyberIcons.PackTextureId(CyberIcon.Users, compCol),
				compCol, blocked, zIndex: 326))
			{
				cb.ToggleCompanion(npc.Id);
			}
		}
		else if (npc.IsCardSpirit)
		{
			if (ExplorationEgoUiViews.DrawCompactPill(
				ui, state, EgoId.Hash("ci_ft_sum"), row,
				ViewText.Get("ui.exploration.exploration_character_dossier_view.contextual_character_actions.2"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold),
				EgoOrbitalPalette.ChampagneGold, blocked, zIndex: 326))
			{
				cb.SummonSpirit(npc.Id);
				state.CharInfoOverlayOpen = false;
			}
		}
		else if (!string.IsNullOrEmpty(npc.RoomId))
		{
			if (ExplorationEgoUiViews.DrawCompactPill(
				ui, state, EgoId.Hash("ci_ft_goto"), row,
				ViewText.Get("ui.exploration.exploration_character_dossier_view.contextual_character_actions.3"), CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan),
				EgoOrbitalPalette.ElectricCyan, blocked, zIndex: 326))
			{
				state.CharInfoOverlayOpen = false;
				if (cb.MoveToRoomAndFocus is not null)
					cb.MoveToRoomAndFocus(npc.RoomId, npc.Id);
				else
					cb.MoveToRoom(npc.RoomId);
			}
		}
	}

	private static void DrawAspectFittedImage(
		EgoUi ui,
		EgoRect box,
		ulong texId,
		float aspect,
		bool coverTop,
		float alpha,
		float radius,
		int zIndex)
	{
		if (box.Width <= 2f || box.Height <= 2f || texId == 0UL)
			return;

		float safeAspect = aspect > 0.1f ? Math.Clamp(aspect, 0.35f, 2.8f) : (box.Width / MathF.Max(1f, box.Height));
		float boxAspect = box.Width / box.Height;

		if (coverTop)
		{
			// Clip inside frame and scale proportionally (top-centered so character face/hat is never cut off or squished!)
			ui.DrawBuffer.PushClip(box);
			float drawW, drawH, drawX, drawY;
			if (safeAspect > boxAspect)
			{
				drawH = box.Height;
				drawW = drawH * safeAspect;
				drawX = box.Center.X - drawW * 0.5f;
				drawY = box.Y;
			}
			else
			{
				drawW = box.Width;
				drawH = drawW / safeAspect;
				drawX = box.X;
				drawY = box.Y;
			}
			ui.DrawBuffer.AddImage(new EgoRect(drawX, drawY, drawW, drawH), texId, EgoColor.White.WithAlpha(alpha), EgoCornerRadii.All(radius), zIndex);
			ui.DrawBuffer.PopClip();
		}
		else
		{
			float drawW, drawH;
			if (safeAspect > boxAspect)
			{
				drawW = box.Width;
				drawH = drawW / safeAspect;
			}
			else
			{
				drawH = box.Height;
				drawW = drawH * safeAspect;
			}
			var dst = new EgoRect(box.Center.X - drawW * 0.5f, box.Center.Y - drawH * 0.5f, drawW, drawH);
			ui.DrawBuffer.AddImage(dst, texId, EgoColor.White.WithAlpha(alpha), EgoCornerRadii.All(radius), zIndex);
		}
	}

	// =========================================================================
	// 3. TAB ② 卡组·羁绊与个人剧情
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

		float deckH = compact ? 88f : 106f;
		var deckBox = new EgoRect(x, y, w, deckH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = deckBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f * p), BorderWidth = 1.1f, Radius = EgoCornerRadii.All(12f), ZIndex = 324 });

		ulong aceTex = cb.ResolveSignatureCardTextureId(npc);
		float cardH = deckH - 16f;
		float cardW = MathF.Round(cardH * 0.69f);
		var aceR = new EgoRect(deckBox.X + 12f, deckBox.Y + 8f, cardW, cardH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = aceR, FillColor = EgoOrbitalPalette.CanvasVoid, BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.75f), BorderWidth = 1f, Radius = EgoCornerRadii.All(6f), ZIndex = 325 });
		if (aceTex != 0UL)
		{
			ui.DrawBuffer.AddImage(new EgoRect(aceR.X + 1.5f, aceR.Y + 1.5f, aceR.Width - 3f, aceR.Height - 3f), aceTex, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(5f), 326);
		}
		else
		{
			ui.DrawBuffer.AddImage(
				new EgoRect(aceR.Center.X - 10f, aceR.Center.Y - 10f, 20f, 20f),
				CyberIcons.PackTextureId(CyberIcon.Layers, EgoOrbitalPalette.ChampagneGold),
				EgoColor.White, default, 326);
		}

		float dx = aceR.Right + 14f;
		float dw = MathF.Max(140f, deckBox.Right - dx - 14f);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 10f, dw, 16f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true")), 11.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 32f, dw, 22f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.2", ("preferred_deck_name", npc.PreferredDeckName), ("duel_rating", npc.DuelRating))), 13.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(dx, deckBox.Y + 58f, dw, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.false", ("duels_fought", npc.DuelsFought), ("value", $"{(npc.LinkedCardCode > 0 ? $"绑定王牌卡号 #{npc.LinkedCardCode}" : "独立决斗者")}"), ("value2", $"{(npc.AssignedToShop ? "旗舰卡店值班中" : "街区活动")}"))), 11.0f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		y = deckBox.Bottom + 14f;
		float remainH = MathF.Max(120f, pane.Bottom - y - pad);
		float halfW = (w - 14f) * 0.5f;

		var leftCol = new EgoRect(x, y, halfW, remainH);
		ui.DrawBuffer.AddText(new EgoRect(leftCol.X, leftCol.Y, leftCol.Width, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.3")), 11.6f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		float ly = leftCol.Y + 26f;
		float rowH = Math.Clamp((leftCol.Height - 28f - 5 * 6f) / 6f, 26f, 38f);
		for (int i = 0; i < s_favorLadder.Length; i++)
		{
			var (lbl, minFav) = s_favorLadder[i];
			bool reached = npc.Favorability >= minFav;
			var r = new EgoRect(leftCol.X, ly, leftCol.Width, rowH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = r, FillColor = reached ? rawAccent.WithAlpha(0.16f * p) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.76f * p), BorderColor = reached ? rawAccent.WithAlpha(0.68f * p) : EgoOrbitalPalette.BorderDim.WithAlpha(0.42f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(8f), ZIndex = 324 });
			if (reached)
			{
				ui.DrawBuffer.AddImage(
					new EgoRect(r.X + 10f, r.Center.Y - 6.5f, 13f, 13f),
					CyberIcons.PackTextureId(CyberIcon.Check, accent.WithAlpha(p)),
					EgoColor.White, default, 325);
			}
			ui.DrawBuffer.AddText(new EgoRect(r.X + (reached ? 28f : 14f), r.Center.Y - 8f, r.Width - 108f, 17f), ui.TextArena.Alloc(lbl), 11.2f, (reached ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: reached, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(r.Right - 84f, r.Center.Y - 7f, 74f, 15f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.4", ("min_fav", minFav))), 10.2f, (reached ? accent : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			ly += rowH + 6f;
		}

		var rightCol = new EgoRect(leftCol.Right + 14f, y, halfW, remainH);
		ui.DrawBuffer.AddText(new EgoRect(rightCol.X, rightCol.Y, rightCol.Width - 60f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.5", ("story_stage_completed", npc.StoryStageCompleted), ("story_stage_total", npc.StoryStageTotal))), 11.6f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		DrawGeometricStoryPips(ui, rightCol.Right - 4f, rightCol.Y + 9f, npc.StoryStageCompleted, npc.StoryStageTotal, p, zIndex: 325);

		float sy = rightCol.Y + 26f;
		float sRowH = Math.Clamp((rightCol.Height - 28f - 3 * 8f) / 4f, 42f, 58f);
		for (int i = 0; i < 4; i++)
		{
			bool done = i < npc.StoryStageCompleted;
			var sr = new EgoRect(rightCol.X, sy, rightCol.Width, sRowH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = sr, FillColor = done ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.14f * p) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.76f * p), BorderColor = done ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.65f * p) : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(9f), ZIndex = 324 });
			CyberIcon stIcon = done ? CyberIcon.Check : CyberIcon.Lock;
			EgoColor stCol = (done ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextDim).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.0f);
			ui.DrawBuffer.AddImage(
				new EgoRect(sr.X + 12f, sr.Y + 7.5f, 13f, 13f),
				CyberIcons.PackTextureId(stIcon, stCol.WithAlpha(p)),
				EgoColor.White, default, 325);
			ui.DrawBuffer.AddText(new EgoRect(sr.X + 29f, sr.Y + 6f, sr.Width - 104f, 17f), ui.TextArena.Alloc(s_storyStageTitles[i]), 11.4f, (done ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: done, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(sr.Right - 76f, sr.Y + 7f, 66f, 15f), ui.TextArena.Alloc(done ? ViewText.Get("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.6") : ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.true.7", ("value", s_storyStageReqs[i]))), 10.0f, stCol.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			string hint = done ? ViewText.Get("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.hint") : ViewText.Format("ui.exploration.exploration_character_dossier_view.deck_and_story_tab.hint.2", ("value", s_storyStageReqs[i]));
			ui.DrawBuffer.AddText(new EgoRect(sr.X + 12f, sr.Y + 26f, sr.Width - 24f, 16f), ui.TextArena.Alloc(hint), 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			sy += sRowH + 8f;
		}
	}

	// =========================================================================
	// 4. TAB ③ 通用台词与配色定制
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

		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.true", ("speech_style_key", npc.SpeechStyleKey))), 11.6f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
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
			ulong ic = active ? CyberIcons.PackTextureId(CyberIcon.Check, rawAccent) : 0UL;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_sp_st").Combine(i), new EgoRect(x + c * (bw + gGap), y + r * (bh + 6f), bw, bh), style, ic, active ? rawAccent : EgoOrbitalPalette.BorderDim, false, zIndex: 326))
				cb.SetNpcSpeechProfile(npc.Id, style, npc.CustomDialogColorHex);
		}
		int rows = (s_speechArchetypes.Length + cols - 1) / cols;
		y += rows * (bh + 6f) + 14f;

		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.true.2", ("accent_hex", npc.AccentHex))), 11.6f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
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
			ulong ic = act ? CyberIcons.PackTextureId(CyberIcon.Check, swatchCol) : 0UL;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_col_pr").Combine(i), sr, cName, ic, swatchCol, false, zIndex: 326))
				cb.SetNpcSpeechProfile(npc.Id, npc.SpeechStyleKey, hex);
		}
		y += 2 * (sh + 6f) + 14f;

		float prevH = MathF.Max(86f, pane.Bottom - y - pad);
		var prevBox = new EgoRect(x, y, w, prevH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = prevBox, FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.84f * p), BorderColor = rawAccent.WithAlpha(0.70f * p), BorderWidth = 1.2f, Radius = EgoCornerRadii.All(12f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Y + 10f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.true.3", ("name", npc.Name), ("speech_style_key", npc.SpeechStyleKey))), 10.8f, accent.WithAlpha(p), bold: true, zIndex: 325);
		string sampleQuote = ViewText.Format("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.sample_quote", ("short_name", npc.ShortName));
		ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Y + 32f, prevBox.Width - 28f, MathF.Max(22f, prevH - 62f)), ui.TextArena.Alloc(sampleQuote), 13.0f, accent.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 325);

		if (!string.IsNullOrWhiteSpace(npc.KojoScript))
			ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Bottom - 24f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.false", ("kojo_script", npc.KojoScript))), 10.0f, EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f).WithAlpha(p), bold: false, zIndex: 325);
		else
			ui.DrawBuffer.AddText(new EgoRect(prevBox.X + 14f, prevBox.Bottom - 24f, prevBox.Width - 28f, 16f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_character_dossier_view.speech_and_color_tab.false.2")), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 325);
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
		float aspect = info.Aspect > 0.3f ? Math.Clamp(info.Aspect, 0.45f, 1.45f) : 0.70f;
		float drawH = MathF.Min(maxH, 760f);
		float drawW = MathF.Min(vp.Width - 64f, drawH * aspect);
		var imgR = new EgoRect(vp.Center.X - drawW * 0.5f, vp.Center.Y - drawH * 0.5f - 12f, drawW, drawH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(imgR.X - 4f, imgR.Y - 4f, imgR.Width + 8f, imgR.Height + 8f), FillColor = EgoOrbitalPalette.CanvasVoid, BorderColor = EgoOrbitalPalette.ChampagneGold, BorderWidth = 2f, Radius = EgoCornerRadii.All(14f), ZIndex = z + 1 });
		if (tex != 0UL)
			DrawAspectFittedImage(ui, imgR, tex, aspect, coverTop: false, 1f, radius: 10f, zIndex: z + 2);
		else
			ui.DrawBuffer.AddText(new EgoRect(imgR.X, imgR.Center.Y - 36f, imgR.Width, 72f), ui.TextArena.Alloc(npc.Monogram), 68f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

		ui.DrawBuffer.AddText(new EgoRect(vp.X + 20f, imgR.Bottom + 14f, vp.Width - 40f, 22f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_character_dossier_view.portrait_zoom_lightbox.true", ("name", npc.Name), ("outfit_label", npc.OutfitLabel))), 13.0f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

		if (ui.TryConsumePointerRelease())
			state.DossierPortraitZoomOpen = false;
	}

	private static void DrawDossierProgressBar(EgoUi ui, EgoRect r, string label, string value, float ratio, EgoColor cStart, EgoColor cEnd, float p)
	{
		EgoColor readableVal = cStart.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, r.Width * 0.44f, 15f), ui.TextArena.Alloc(label), 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.40f, r.Y, r.Width * 0.60f, 15f), ui.TextArena.Alloc(value), 10.2f, readableVal.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		var track = new EgoRect(r.X, r.Y + 17f, r.Width, 6.5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = track, FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p), Radius = EgoCornerRadii.All(3.25f), ZIndex = 324 });
		float fw = Math.Clamp(ratio, 0f, 1f) * r.Width;
		if (fw >= 3f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(track.X, track.Y, fw, track.Height), FillColor = cStart.WithAlpha(p), GradientEndColor = cEnd.WithAlpha(p), GradientAngleDeg = 0f, Radius = EgoCornerRadii.All(3.25f), ZIndex = 325 });
	}

	private static string ExtractRankLetter(string favorRank)
	{
		if (string.IsNullOrWhiteSpace(favorRank)) return "E";
		ReadOnlySpan<char> trimmed = favorRank.AsSpan().Trim();
		int end = 0;
		while (end < trimmed.Length && char.IsLetter(trimmed[end]))
			end++;
		return end > 0 ? trimmed[..end].ToString().ToUpperInvariant() : "E";
	}
}
