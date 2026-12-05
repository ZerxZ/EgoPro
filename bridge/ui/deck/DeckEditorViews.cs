using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器主视图（融合 MDPro3 与 YGOPro2 核心交互精华）：
/// - 桌面三栏（左详情可滚轮穿透读长卡文 + 300 条历史 / 中卡组 4 行动态负间距压缩 / 右虚拟化卡池 + 活跃筛选 Chips）
/// - 移动/窄屏双标签 + 5 列无重叠触控网格 + 卡片操作弹层
/// - 右键极速加删、中键/双击复制、跨区拖拽插序与拖回卡池删除、3 点用量指示灯、禁限角标
/// </summary>
public static class DeckEditorViews
{
	private static readonly EgoColor BgCanvas = EgoColor.FromRgba(8, 12, 22, 252);
	private static readonly EgoColor BgPanel = EgoColor.FromRgba(14, 22, 38, 246);
	private static readonly EgoColor BgZone = EgoColor.FromRgba(18, 28, 48, 236);
	private static readonly EgoColor BgCard = EgoColor.FromRgba(26, 40, 62, 244);
	private static readonly EgoColor BtnBg = EgoColor.FromHex("#283E61");
	private static readonly EgoColor BtnPrimary = EgoColor.FromHex("#16687C");
	private static readonly EgoColor BtnBorder = EgoColor.FromHex("#6B97CE");
	private static readonly EgoColor BorderCyan = EgoColor.FromHex("#5CCBFF");
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#F2CE74");
	private static readonly EgoColor BorderMint = EgoColor.FromHex("#79F7CE");
	private static readonly EgoColor BorderDanger = EgoColor.FromHex("#F0785C");
	private static readonly EgoColor TextMuted = EgoColor.FromHex("#C2D6F2");

	public sealed record Callbacks(
		Func<int, NamedCard?> LookupCard,
		Func<int, int, int, int, bool, ulong> RequestArtTexture,
		Func<long, IReadOnlyList<string>> ResolveSetcodes,
		Func<int, EraGender> ResolveMonsterGender,
		Func<int, bool> IsCardBookmarked,
		Func<int, string, bool> IsCardInBookmarkList,
		Action<int, DeckZoneKind, int> AddCard,
		Action<DeckZoneKind, int> RemoveCard,
		Action<DeckZoneKind, int> DuplicateCard,
		Action<DeckZoneKind, int, DeckZoneKind, int> MoveCard,
		Action SortDeck,
		Action ShuffleMain,
		Action ClearDeck,
		Action Undo,
		Action Redo,
		Action SaveDeck,
		Action<string, string> SaveWithRename,
		Action OpenDeckManager,
		Action<string> PreviewDeck,
		Action<string> OpenDeck,
		Action<string, bool> CreateNewDeck,
		Action<string> DuplicateOrCloneDeck,
		Action CloneCurrentToLocal,
		Action<string> DeleteLocalDeck,
		Action<IReadOnlyCollection<string>, string> BatchMoveDecks,
		Action<IReadOnlyCollection<string>> BatchDeleteDecks,
		Action<string> SelectBanlist,
		Action<CardSearchQuery> UpdateQuery,
		Action ResetAllFilters,
		Action<string> QuickSearchArchetype,
		Action<int> SwitchCatalogTab,
		Action<int, string?> ToggleBookmark,
		Action<string> SelectBookmarkList,
		Action<string, int> CreateBookmarkList,
		Action<string> DeleteBookmarkList,
		Action<int> ShowRelatedCards,
		Action ExitRelatedCards,
		Action<int> TogglePickupCard,
		Action OpenTestHandModal,
		Action RedrawTestHand,
		Action<bool, int, bool> LaunchSolitaireHandTest,
		Action CopyYdkeToClipboard,
		Action CopyYdkToClipboard,
		Action<string> ImportDeckText,
		Action<float> AdjustUiFontScale,
		Action<bool> RequestExit,
		Action<bool, bool> ConfirmExit);

	public static void RenderAll(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		s.ResetLineEditRects();
		s.Drag.ResetFrameTargets();

		bool isCompact = vpW < 1100f || EgoGuiCanvasHost.IsMobilePlatform;

		// Fullscreen opaque-glass backdrop (blocks clicks from leaking to DuelStage beneath)
		using (ui.Column("deck_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(BgCanvas).ZIndex(60).CapturePointer())
		{
			float padL = 10f + s.SafeLeft;
			float padR = 10f + s.SafeRight;
			float padT = 8f + s.SafeTop;
			float padB = 8f + s.SafeBottom;
			float usableW = MathF.Max(300f, vpW - padL - padR);
			float headerH = isCompact ? 54f : 60f;
			float bodyH = MathF.Max(200f, vpH - padT - padB - headerH - 8f);

			using (ui.Column("deck_shell")
				.Position(EgoPosition.Absolute).Inset(padT, padL)
				.Size(usableW, vpH - padT - padB).Gap(8f))
			{
				RenderHeaderBar(ui, s, cb, usableW, headerH, isCompact);

				if (isCompact)
					RenderCompactBody(ui, host, s, cb, usableW, bodyH);
				else
					RenderDesktopThreePane(ui, host, s, cb, usableW, bodyH);
			}
		}

		// Overlays / Popups / Modals
		DeckEditorModals.RenderOverlays(ui, host, s, cb);

		// Floating Drag Ghost (topmost visual)
		if (s.Drag.IsDragging)
			RenderDragGhost(ui, host, s);

		// Toast Pill
		if (s.ToastTimer > 0f && !string.IsNullOrWhiteSpace(s.ToastText))
			RenderToast(ui, s);
	}

	private static void RenderHeaderBar(EgoUi ui, DeckEditorState s, Callbacks cb, float width, float height, bool isCompact)
	{
		DeckEditSession? sess = s.Session;
		bool editable = sess?.IsEditable ?? false;
		string dirtyMark = (sess?.IsDirty ?? false) ? " *" : "";
		string deckLabel = sess is null ? "未加载卡组" : $"{sess.DeckName}{dirtyMark}";
		if (!editable && sess is not null)
			deckLabel += " [只读]";

		using (ui.Row("dk_hdr")
			.Size(width, height).Pad(6f, 10f).Gap(8f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(BgPanel).Border(1.5f, EgoColor.FromRgba(86, 134, 190, 224)).Radius(10f))
		{
			// Left cluster: Back + Deck Picker + Rename/Clone + Banlist
			using (ui.Row("dk_hdr_l").Gap(6f).Align(EgoAlign.Center))
			{
				if (ui.Button("hdr_back", "← 返回").Bold().FontSize(14.5f).Pad(8f)
					.Bg(BtnBg).Border(1.4f, BtnBorder).Color(EgoColor.White).Radius(7f).Clicked())
					cb.RequestExit(false);

				if (ui.Button("hdr_deck", $"▤ {Truncate(deckLabel, isCompact ? 12 : 18)}").Bold().FontSize(14.5f).Pad(8f)
					.Bg(EgoColor.FromHex("#1D3C62")).Border(1.5f, BorderGold).Color(BorderGold).Radius(7f).Clicked())
				{
					s.BanlistDropdownOpen = false;
					s.SortDropdownOpen = false;
					cb.OpenDeckManager();
				}

				if (editable && !isCompact)
				{
					if (ui.Button("hdr_rename", "改名").Bold().FontSize(13.5f).Pad(7f)
						.Bg(BtnBg).Border(1.2f, BtnBorder).Color(EgoColor.White).Radius(6f).Clicked())
					{
						s.RenameNameText = sess?.DeckName ?? "";
						s.RenameGroupText = sess?.Group ?? "";
						s.RequestFocusRename = true;
						s.RenameModalOpen = true;
					}
				}
				else if (!editable && sess is not null)
				{
					if (ui.Button("hdr_clone", "克隆到本地").Bold().FontSize(13.5f).Pad(8f)
						.Bg(BtnPrimary).Border(1.5f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
						cb.CloneCurrentToLocal();
				}

				// Banlist selector button
				BanlistSummary activeBan = FindBanlistSummary(s);
				string banText = isCompact ? $"禁表:{Truncate(activeBan.Name, 8)}" : $"禁限表: {Truncate(activeBan.Name, 14)} ▾";
				EgoLeafHandle banBtn = ui.Button("hdr_ban", banText).Bold().FontSize(13.5f).Pad(7f)
					.Bg(s.BanlistDropdownOpen ? BtnPrimary : BtnBg)
					.Border(1.3f, activeBan.IsUnrestricted ? BorderGold : BorderCyan)
					.Color(activeBan.IsUnrestricted ? BorderGold : EgoColor.FromHex("#E6F7FF"))
					.Radius(6f);
				s.BanlistButtonRect = ui.GetLastRect(ui.Arena.Get(banBtn.NodeIndex).Id);
				if (banBtn.Clicked())
				{
					s.SortDropdownOpen = false;
					s.BanlistDropdownOpen = !s.BanlistDropdownOpen;
				}
			}

			// Right cluster: Undo/Redo + Sort/Shuffle/Clear + YDKE + Save + Start Duel
			using (ui.Row("dk_hdr_r").Gap(6f).Align(EgoAlign.Center))
			{
				if (!isCompact)
				{
					bool canUndo = sess?.CanUndo ?? false;
					bool canRedo = sess?.CanRedo ?? false;
					if (ui.Button("hdr_undo", "↶ 撤销").Bold().FontSize(13.5f).Pad(7f)
						.Bg(canUndo ? BtnBg : EgoColor.FromRgba(24, 34, 48, 170))
						.Border(1.2f, canUndo ? BtnBorder : EgoColor.FromRgba(70, 86, 112, 130))
						.Color(canUndo ? EgoColor.White : EgoColor.FromHex("#7B93B2")).Radius(6f).Clicked() && canUndo)
						cb.Undo();

					if (ui.Button("hdr_redo", "↷ 重做").Bold().FontSize(13.5f).Pad(7f)
						.Bg(canRedo ? BtnBg : EgoColor.FromRgba(24, 34, 48, 170))
						.Border(1.2f, canRedo ? BtnBorder : EgoColor.FromRgba(70, 86, 112, 130))
						.Color(canRedo ? EgoColor.White : EgoColor.FromHex("#7B93B2")).Radius(6f).Clicked() && canRedo)
						cb.Redo();

					if (ui.Button("hdr_sort", "排序 [S]").Bold().FontSize(13.5f).Pad(7f)
						.Bg(BtnBg).Border(1.2f, BtnBorder).Color(EgoColor.White).Radius(6f).Clicked())
						cb.SortDeck();

					if (ui.Button("hdr_shuf", "洗牌 [R]").Bold().FontSize(13.5f).Pad(7f)
						.Bg(BtnBg).Border(1.2f, BtnBorder).Color(EgoColor.White).Radius(6f).Clicked())
						cb.ShuffleMain();

					if (ui.Button("hdr_clr", "清空").Bold().FontSize(13.5f).Pad(7f)
						.Bg(EgoColor.FromHex("#52232F")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(6f).Clicked())
						s.ClearConfirmOpen = true;
				}

				if (ui.Button("hdr_ydke", "YDKE").Bold().FontSize(13.5f).Pad(7f)
					.Bg(BtnBg).Border(1.3f, BorderCyan).Color(EgoColor.FromHex("#E2F6FF")).Radius(6f).Clicked())
				{
					s.YdkeInputText = "";
					s.RequestFocusYdke = true;
					s.YdkeModalOpen = true;
				}

				if (ui.Button("hdr_test", isCompact ? "试手" : "试手/分析").Bold().FontSize(13.5f).Pad(7f)
					.Bg(EgoColor.FromHex("#24486E")).Border(1.4f, BorderGold).Color(BorderGold).Radius(6f).Clicked())
				{
					cb.OpenTestHandModal();
				}

				if (editable)
				{
					bool dirty = sess?.IsDirty ?? false;
					if (ui.Button("hdr_save", dirty ? "保存 *" : "保存").Bold().FontSize(14f).Pad(8f)
						.Bg(dirty ? EgoColor.FromHex("#1D7A68") : BtnBg)
						.Border(1.5f, dirty ? BorderMint : BtnBorder)
						.Color(dirty ? BorderMint : EgoColor.White).Radius(7f).Clicked())
						cb.SaveDeck();
				}

				if (ui.Button("hdr_duel", isCompact ? "开局" : "✦ 用此卡组开局").Bold().FontSize(14f).Pad(8f)
					.Bg(BtnPrimary).Border(1.6f, BorderMint).Color(BorderMint).Radius(7f).Clicked())
					cb.RequestExit(true);
			}
		}
	}

	private static void RenderDesktopThreePane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		float gap = 8f;
		float leftW = Math.Clamp(width * 0.225f, 305f, 368f);
		float rightW = Math.Clamp(width * 0.29f, 396f, 476f);
		float centerW = MathF.Max(380f, width - leftW - rightW - gap * 2f);

		using (ui.Row("dk_3pane").Size(width, height).Gap(gap).Align(EgoAlign.Stretch))
		{
			// 1. Left: Card Inspector (with 300-entry history & YGOPro2 global wheel scroll)
			RenderInspectorPane(ui, host, s, cb, leftW, height);

			// 2. Center: MDPro3-style Dynamic Negative-Spacing Deck Zones
			RenderDesktopDeckPane(ui, host, s, cb, centerW, height);

			// 3. Right: Virtualized Card Catalog + Search + Active Filter Chips
			RenderCatalogPane(ui, host, s, cb, rightW, height, isCompact: false);
		}
	}

	private static void RenderCompactBody(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		float tabH = 38f;
		float contentH = MathF.Max(140f, height - tabH - 6f);

		using (ui.Column("dk_mobile_col").Size(width, height).Gap(6f))
		{
			using (ui.Row("dk_mob_tabs").Size(width, tabH).Gap(8f).Align(EgoAlign.Center))
			{
				string deckTabLbl = $"卡组 ({s.Breakdown.MainTotal}/{s.Breakdown.ExtraTotal}/{s.Breakdown.SideTotal})";
				string catTabLbl = $"卡池检索 ({s.SearchResult.TotalCount})";

				if (ui.Button("mtab_0", deckTabLbl).Grow(1f).Height(38f).Bold().FontSize(14f).Pad(4f)
					.Bg(s.MobileActiveTab == 0 ? BtnPrimary : BgPanel)
					.Border(1.4f, s.MobileActiveTab == 0 ? BorderMint : BtnBorder)
					.Color(s.MobileActiveTab == 0 ? BorderMint : EgoColor.White).Radius(8f).Clicked())
					s.MobileActiveTab = 0;

				if (ui.Button("mtab_1", catTabLbl).Grow(1f).Height(38f).Bold().FontSize(14f).Pad(4f)
					.Bg(s.MobileActiveTab == 1 ? BtnPrimary : BgPanel)
					.Border(1.4f, s.MobileActiveTab == 1 ? BorderCyan : BtnBorder)
					.Color(s.MobileActiveTab == 1 ? BorderCyan : EgoColor.White).Radius(8f).Clicked())
					s.MobileActiveTab = 1;

				if (s.MobileActiveTab == 0)
				{
					if (ui.Button("m_sort", "排序").Height(34f).Pad(6f).FontSize(12.5f).Bg(BtnBg).Border(1.1f, BtnBorder).Radius(7f).Clicked())
						cb.SortDeck();
					if (ui.Button("m_undo", "撤销").Height(34f).Pad(6f).FontSize(12.5f).Bg(BtnBg).Border(1.1f, BtnBorder).Radius(7f).Clicked())
						cb.Undo();
				}
			}

			if (s.MobileActiveTab == 0)
				RenderMobileDeckPane(ui, host, s, cb, width, contentH);
			else
				RenderCatalogPane(ui, host, s, cb, width, contentH, isCompact: true);
		}
	}

	// =========================================================================
	// Left Pane: Card Inspector (300-entry history + Archetype search + Global wheel scroll)
	// =========================================================================

	private static void RenderInspectorPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("dk_insp")
			.Size(width, height).Pad(10f).Gap(8f)
			.Bg(BgPanel).Border(1.3f, EgoColor.FromRgba(70, 108, 156, 195)).Radius(10f))
		{
			float innerW = width - 20f;

			// Top bar: title + A-/A+ quick font zoom + ◀ / ▶ history
			using (ui.Row("insp_top").Width(innerW).Height(32f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("insp_t", "卡片详情").Bold().FontSize(15f).Color(BorderGold);
				using (ui.Row("insp_hist").Gap(4f).Align(EgoAlign.Center))
				{
					if (ui.Button("ih_zm", "A-").Size(34f, 28f).Pad(2f).Bold().FontSize(12.5f)
						.Bg(BtnBg).Border(1.1f, BtnBorder).Color(EgoColor.White).Radius(5f).Clicked())
						cb.AdjustUiFontScale(-0.12f);
					if (ui.Button("ih_zp", "A+").Size(34f, 28f).Pad(2f).Bold().FontSize(12.5f)
						.Bg(BtnBg).Border(1.1f, BorderCyan).Color(BorderMint).Radius(5f).Clicked())
						cb.AdjustUiFontScale(+0.12f);

					if (ui.Button("ih_prev", "◀").Size(30f, 28f).Pad(2f).FontSize(13f)
						.Bg(s.CanHistoryBack ? BtnBg : EgoColor.FromRgba(20, 28, 42, 160))
						.Border(1.1f, s.CanHistoryBack ? BorderCyan : EgoColor.FromRgba(60, 74, 96, 120))
						.Color(s.CanHistoryBack ? EgoColor.White : TextMuted).Radius(5f).Clicked() && s.CanHistoryBack)
						s.HistoryBack();

					string histIdx = s.InspectHistory.Count > 0 ? $"{s.InspectHistoryIndex + 1}/{s.InspectHistory.Count}" : "0/0";
					ui.Label("ih_cnt", histIdx).FontSize(12f).Color(TextMuted);

					if (ui.Button("ih_next", "▶").Size(30f, 28f).Pad(2f).FontSize(13f)
						.Bg(s.CanHistoryForward ? BtnBg : EgoColor.FromRgba(20, 28, 42, 160))
						.Border(1.1f, s.CanHistoryForward ? BorderCyan : EgoColor.FromRgba(60, 74, 96, 120))
						.Color(s.CanHistoryForward ? EgoColor.White : TextMuted).Radius(5f).Clicked() && s.CanHistoryForward)
						s.HistoryForward();
				}
			}

			RenderInspectorSummaryContent(ui, s, cb, innerW, MathF.Max(130f, height - 148f), compactSheet: false, hostForScroll: host);

			// Quick P1 actions (Bookmark LMB/RMB + Related Cards + Pickup Cover) + Add actions
			if (s.InspectedCardCode > 0)
			{
				bool isBk = cb.IsCardBookmarked(s.InspectedCardCode);
				bool isPickup = s.Session?.IsPickupCard(s.InspectedCardCode) ?? false;
				bool canPickup = s.Session?.IsEditable ?? false;

				using (ui.Row("insp_p1_acts").Width(innerW).Height(34f).Shrink(0f).Gap(6f))
				{
					EgoLeafHandle bkBtn = ui.Button("ia_bk", isBk ? "★ 已收藏" : "☆ 收藏")
						.Grow(1f).Height(32f).Pad(4f).Bold().FontSize(13f)
						.Bg(isBk ? EgoColor.FromHex("#4B3C1A") : BtnBg)
						.Border(1.3f, isBk ? BorderGold : BtnBorder)
						.Color(isBk ? BorderGold : EgoColor.White).Radius(6f);
					EgoWidgetResult bkRes = bkBtn.Result();
					if (host.IsRightClicked(bkRes))
					{
						s.BookmarkAssignCardCode = s.InspectedCardCode;
						s.BookmarkAssignOpen = true;
					}
					else if (bkRes.Clicked)
					{
						cb.ToggleBookmark(s.InspectedCardCode, null);
					}

					if (ui.Button("ia_rel", "关联卡").Grow(1f).Height(32f).Pad(4f).Bold().FontSize(13f)
						.Bg(s.RelatedModeActive && s.RelatedAnchorCode == s.InspectedCardCode ? BtnPrimary : BtnBg)
						.Border(1.3f, BorderCyan).Color(EgoColor.FromHex("#E4F7FF")).Radius(6f).Clicked())
						cb.ShowRelatedCards(s.InspectedCardCode);

					if (canPickup)
					{
						if (ui.Button("ia_pk", isPickup ? "★ 封面" : "设封面").Grow(1f).Height(32f).Pad(4f).Bold().FontSize(13f)
							.Bg(isPickup ? EgoColor.FromHex("#1D5C6E") : BtnBg)
							.Border(1.3f, isPickup ? BorderMint : BtnBorder)
							.Color(isPickup ? BorderMint : TextMuted).Radius(6f).Clicked())
							cb.TogglePickupCard(s.InspectedCardCode);
					}
				}

				using (ui.Row("insp_acts").Width(innerW).Height(36f).Shrink(0f).Gap(8f))
				{
					if (ui.Button("ia_main", "+ 主/额外").Grow(1f).Height(35f).Pad(4f).Bold().FontSize(14f)
						.Bg(BtnPrimary).Border(1.4f, BorderMint).Color(BorderMint).Radius(7f).Clicked())
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Main, -1);

					if (ui.Button("ia_side", "+ 副卡组").Grow(1f).Height(35f).Pad(4f).Bold().FontSize(14f)
						.Bg(BtnBg).Border(1.4f, BorderGold).Color(BorderGold).Radius(7f).Clicked())
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Side, -1);
				}
			}
		}
	}

	internal static void RenderInspectorSummaryContent(
		EgoUi ui,
		DeckEditorState s,
		Callbacks cb,
		float width,
		float availHeight,
		bool compactSheet,
		EgoGuiCanvasHost? hostForScroll = null)
	{
		NamedCard? card = s.InspectedCardCode > 0 ? cb.LookupCard(s.InspectedCardCode) : null;
		if (card is null)
		{
			using (ui.Column("insp_empty").Size(width, availHeight).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(8f))
			{
				ui.Label("ie_1", "悬停或点击任意卡片查看详情").Bold().FontSize(13.5f).Color(TextMuted);
				ui.Label("ie_2", "右键卡池：极速 +1 张\n右键卡组：极速移除\n中键/双击卡组：复制 +1 张\n任意位置滚轮：直接翻阅长效果文").FontSize(12f).Color(EgoColor.FromHex("#7B93B4"));
			}
			return;
		}

		EgoColor frameBg = DuelHudPrompts.GetCardFrameBg(card.Type);
		EgoColor frameBorder = DuelHudPrompts.GetCardFrameBorder(card.Type);
		ulong artTex = cb.RequestArtTexture(card.Id, card.Alias, card.Type, card.Attribute, true);
		int limit = s.Session?.GetCardLimit(card.Id) ?? 3;
		int copiesInDeck = s.Session?.CountEquivalentCopies(card.Id) ?? 0;

		float artW = compactSheet ? 124f : Math.Clamp(width * 0.62f, 156f, 204f);
		float artH = artW * 1.44f;

		if (compactSheet)
		{
			using (ui.Row("insp_sheet_top").Width(width).Shrink(0f).Gap(12f).Align(EgoAlign.Start))
			{
				RenderArtCardBox(ui, "ish_art", artW, artH, artTex, frameBg, frameBorder, limit, -1, -1);
				using (ui.Column("ish_meta").Grow(1f).Gap(5f))
				{
					ui.Label("ish_name", card.Name).Bold().FontSize(16.5f).Color(EgoColor.White);
					ui.Label("ish_type", FormatCardTypeLine(card)).FontSize(13.5f).Color(BorderCyan);
					if (card.HasType(CardType.Monster))
						ui.Label("ish_stat", FormatMonsterStatsLine(card)).Bold().FontSize(14.5f).Color(BorderGold);
					ui.Label("ish_copies", $"卡组已投入: {copiesInDeck} / 上限 {limit}  ·  ID #{card.Id}").FontSize(13f).Color(TextMuted);
				}
			}
		}
		else
		{
			// Card Name Plate
			using (ui.Column("insp_nameplate").Width(width).Shrink(0f).Pad(7f, 10f).Bg(frameBg).Border(1.5f, frameBorder).Radius(7f))
			{
				ui.Label("in_name", card.Name).Bold().FontSize(16f).Color(EgoColor.White);
			}

			// Centered Art
			using (ui.Row("insp_art_row").Width(width).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(8f))
			{
				RenderArtCardBox(ui, "in_art", artW, artH, artTex, frameBg, frameBorder, limit, -1, -1);
			}

			// Stats & Metadata badges
			using (ui.Column("insp_meta_box").Width(width).Shrink(0f).Pad(8f, 10f).Gap(4f)
				.Bg(BgZone).Border(1.2f, EgoColor.FromRgba(78, 114, 164, 195)).Radius(7f))
			{
				ui.Label("im_type", FormatCardTypeLine(card)).Bold().FontSize(13.5f).Color(BorderCyan);
				if (card.HasType(CardType.Monster))
				{
					ui.Label("im_stat", FormatMonsterStatsLine(card)).Bold().FontSize(14.5f).Color(BorderGold);
					EraGender gender = cb.ResolveMonsterGender(card.Id);
					string genderTxt = $"性别: {gender.ToDisplayName()}  ·  已投入 {copiesInDeck}/{limit}  ·  #{card.Id}";
					ui.Label("im_gen", genderTxt).FontSize(12.5f).Color(TextMuted);
				}
				else
				{
					ui.Label("im_st_cnt", $"已投入 {copiesInDeck}/{limit}  ·  ID #{card.Id}").FontSize(12.5f).Color(TextMuted);
				}

				// Clickable Setcode / Archetype tags -> 1-click @Setcode search!
				IReadOnlyList<string> setNames = cb.ResolveSetcodes(card.Setcode);
				if (setNames.Count > 0)
				{
					using (ui.Row("im_sets").Width(width - 20f).Wrap().Gap(5f))
					{
						for (int i = 0; i < setNames.Count; i++)
						{
							string sn = setNames[i];
							if (ui.Button($"ims_{i}", $"@{sn}").Bold().FontSize(12.5f).Pad(4f)
								.Bg(EgoColor.FromRgba(34, 68, 108, 232)).Border(1.1f, BorderCyan).Color(BorderMint).Radius(5f).Clicked())
								cb.QuickSearchArchetype(sn);
						}
					}
				}
			}
		}

		// Effect description scroll box (supports YGOPro2 global unconsumed wheel forwarding!)
		float usedH = compactSheet ? (artH + 16f) : (artH + 178f);
		float descH = MathF.Max(92f, availHeight - usedH);
		string descText = string.IsNullOrWhiteSpace(card.Description) ? "（暂无卡片效果文本）" : card.Description;

		using (ui.Column("insp_desc_frame").Width(width).Height(descH).Shrink(0f).Pad(8f, 10f)
			.Bg(EgoColor.FromRgba(8, 13, 24, 234)).Border(1.2f, EgoColor.FromRgba(74, 110, 158, 195)).Radius(7f))
		{
			if (hostForScroll is not null)
			{
				EgoClampedScroll.Render(ui, hostForScroll, "insp_desc_sc", s.InspectorDescScroll, width - 20f, descH - 16f, (u, cw) =>
				{
					u.Label("id_txt", descText).Width(cw).FontSize(14f).Color(EgoColor.FromHex("#F4F8FF"));
				}, acceptUnconsumedGlobalWheel: !s.HasAnyModalOpen && !s.BanlistDropdownOpen && !s.SortDropdownOpen);
			}
			else
			{
				using (ui.Scroll("insp_desc_sc2").Size(width - 20f, descH - 16f))
				{
					ui.Label("id_txt2", descText).Width(width - 24f).FontSize(14f).Color(EgoColor.FromHex("#F4F8FF"));
				}
			}
		}
	}

	// =========================================================================
	// Center Pane (Desktop): MDPro3-style 4-Row Dynamic Negative-Spacing Compression
	// =========================================================================

	private static void RenderDesktopDeckPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("dk_center")
			.Size(width, height).Pad(10f).Gap(8f)
			.Bg(BgPanel).Border(1.3f, EgoColor.FromRgba(70, 108, 156, 195)).Radius(10f))
		{
			float innerW = width - 20f;

			// Top Live Validation Status Strip
			RenderValidationBar(ui, s, innerW);

			float availH = MathF.Max(220f, height - 20f - 36f - 16f);
			// Allocate vertical budget cleanly: Main ~59% (4 rows), Extra ~20.5% (1 row), Side ~20.5% (1 row)
			float mainH = MathF.Floor(availH * 0.59f);
			float extraH = MathF.Floor((availH - mainH - 16f) * 0.5f);
			float sideH = MathF.Max(80f, availH - mainH - extraH - 16f);

			DeckBreakdownStats b = s.Breakdown;
			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Main,
				dragZoneKind: DeckDragSourceKind.Main,
				title: $"主卡组  {b.MainTotal}/60",
				subStats: $"怪兽 {b.MainMonsters} · 魔法 {b.MainSpells} · 陷阱 {b.MainTraps}",
				accent: BorderCyan,
				cards: s.Session?.Main ?? [],
				rows: 4,
				width: innerW,
				height: mainH,
				out s.Drag.MainZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Extra,
				dragZoneKind: DeckDragSourceKind.Extra,
				title: $"额外卡组  {b.ExtraTotal}/15",
				subStats: $"融合 {b.ExtraFusion} · 同调 {b.ExtraSynchro} · 超量 {b.ExtraXyz} · 连接 {b.ExtraLink}",
				accent: EgoColor.FromHex("#C084FC"),
				cards: s.Session?.Extra ?? [],
				rows: 1,
				width: innerW,
				height: extraH,
				out s.Drag.ExtraZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Side,
				dragZoneKind: DeckDragSourceKind.Side,
				title: $"副卡组  {b.SideTotal}/15",
				subStats: $"怪兽 {b.SideMonsters} · 魔法 {b.SideSpells} · 陷阱 {b.SideTraps}",
				accent: BorderGold,
				cards: s.Session?.Side ?? [],
				rows: 1,
				width: innerW,
				height: sideH,
				out s.Drag.SideZoneRect);
		}
	}

	private static void RenderValidationBar(EgoUi ui, DeckEditorState s, float width)
	{
		bool valid = s.Validation.IsValid;
		string msg = valid
			? "✓ 符合禁限规范 · 拖拽排序 · 右键删 · 双击/中键复制"
			: $"⚠ {s.Validation.Messages.FirstOrDefault() ?? "卡组不符合规范"}{(s.Validation.Messages.Count > 1 ? $" (+{s.Validation.Messages.Count - 1}项)" : "")}";

		using (ui.Row("dk_val_bar").Size(width, 36f).Shrink(0f).Pad(4f, 10f).Gap(8f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(valid ? EgoColor.FromRgba(16, 62, 54, 224) : EgoColor.FromRgba(78, 28, 32, 232))
			.Border(1.4f, valid ? BorderMint : BorderDanger).Radius(7f))
		{
			ui.Label("dvb_t", msg).Grow(1f).Bold().FontSize(13f).Color(valid ? BorderMint : EgoColor.FromHex("#FFE0D6"));

			// MDPro3 CardInfoType 3-Mode Thumbnail Overlay Switcher
			if (ui.Button("dvb_ov", s.GetCardInfoModeLabel()).Height(26f).Shrink(0f).Pad(6f).Bold().FontSize(12f)
				.Bg(s.CardInfoMode == 0 ? BtnBg : BtnPrimary)
				.Border(1.2f, s.CardInfoMode == 0 ? BtnBorder : BorderGold)
				.Color(s.CardInfoMode == 0 ? EgoColor.White : BorderGold).Radius(5f).Clicked())
			{
				s.CardInfoMode = (s.CardInfoMode + 1) % 3;
			}
		}
	}

	private static void RenderCompressedDeckZone(
		EgoUi ui,
		EgoGuiCanvasHost host,
		DeckEditorState s,
		Callbacks cb,
		DeckZoneKind zoneKind,
		DeckDragSourceKind dragZoneKind,
		string title,
		string subStats,
		EgoColor accent,
		IReadOnlyList<int> cards,
		int rows,
		float width,
		float height,
		out EgoRect zoneRectOut)
	{
		bool dragTargeting = s.Drag.IsDragging && s.Drag.HoveredTargetKind == dragZoneKind;
		EgoColor zoneBorder = dragTargeting ? BorderMint : EgoColor.FromRgba(accent.R, accent.G, accent.B, 145);

		using var zoneBox = ui.Column($"zone_{(int)zoneKind}")
			.Size(width, height).Pad(6f, 8f).Gap(4f)
			.Bg(dragTargeting ? EgoColor.FromRgba(20, 54, 72, 240) : BgZone)
			.Border(dragTargeting ? 2f : 1.2f, zoneBorder)
			.Radius(8f).CapturePointer();

		zoneRectOut = ui.GetLastRect(ui.Arena.Get(zoneBox.NodeIndex).Id);

		float innerW = width - 16f;
		float hdrH = 26f;
		float gridH = MathF.Max(46f, height - 16f - hdrH);

		// Zone Header
		using (ui.Row($"zh_{(int)zoneKind}").Size(innerW, hdrH).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			ui.Label($"zh_t_{(int)zoneKind}", title).Bold().FontSize(14.5f).Color(accent);
			ui.Label($"zh_s_{(int)zoneKind}", subStats).Bold().FontSize(12.5f).Color(TextMuted);
		}

		// MDPro3 Dynamic Negative-Spacing Grid:
		// Always fits rows (4 for Main, 1 for Extra/Side); 10 cards/row at full spacing,
		// compresses horizontal step smoothly when Main > 40 (up to 15/row) or Extra/Side > 10 (up to 15/row)!
		using (ui.Div($"zg_{(int)zoneKind}").Size(innerW, gridH).Overflow(EgoOverflow.Hidden))
		{
			if (cards.Count == 0)
			{
				using (ui.Row($"zg_e_{(int)zoneKind}").Size(innerW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					ui.Label($"zg_et_{(int)zoneKind}", "从右侧卡池右键点击或拖拽卡片到此处").FontSize(12f).Color(EgoColor.FromHex("#6B82A2"));
				return;
			}

			int cols = Math.Max(10, (cards.Count + rows - 1) / rows);
			float rowGap = rows > 1 ? 4f : 0f;
			float maxCardH = (gridH - rowGap * (rows - 1)) / rows;
			// Base 10-column card width at standard aspect ratio 1 : 1.44
			float baseColGap = 4f;
			float maxCardWBy10 = (innerW - baseColGap * 9f) / 10f;
			float cardH = MathF.Min(maxCardH, maxCardWBy10 * 1.44f);
			float cardW = MathF.Max(28f, cardH / 1.44f);
			cardH = cardW * 1.44f;

			// Compute stepX: normal spacing when cols == 10, smooth overlap when cols > 10
			float stepX = cols <= 10
				? (cardW + baseColGap)
				: (cols > 1 ? (innerW - cardW) / (cols - 1) : cardW);
			float stepY = cardH + rowGap;

			for (int i = 0; i < cards.Count; i++)
			{
				int code = cards[i];
				int r = i / cols;
				int c = i % cols;
				float cx = c * stepX;
				float cy = r * stepY;

				NamedCard? card = cb.LookupCard(code);
				int cardType = card?.Type ?? 0;
				int attr = card?.Attribute ?? 0;
				int alias = card?.Alias ?? 0;
				string name = card?.Name ?? $"#{code}";
				ulong texId = cb.RequestArtTexture(code, alias, cardType, attr, false);
				int limit = s.Session?.GetCardLimit(code) ?? 3;

				using (ui.Key(i))
				using (var tile = ui.Div("dcard")
					.Position(EgoPosition.Absolute).Inset(cy, cx).Size(cardW, cardH)
					.Interactive())
				{
					EgoWidgetResult res = tile.Result();
					bool hovered = res.Hovered;
					if (hovered)
					{
						s.InspectCard(code);
						if (s.Drag.IsDragging)
						{
							s.Drag.HoveredTargetKind = dragZoneKind;
							s.Drag.HoveredInsertIndex = i;
						}
					}

					bool isDropIndicator = s.Drag.IsDragging && s.Drag.HoveredTargetKind == dragZoneKind && s.Drag.HoveredInsertIndex == i;
					EgoColor fBg = DuelHudPrompts.GetCardFrameBg(cardType);
					EgoColor fBorder = isDropIndicator
						? BorderMint
						: (hovered ? BorderGold : DuelHudPrompts.GetCardFrameBorder(cardType));

					bool isPickup = s.Session?.IsPickupCard(code) ?? false;
					RenderArtCardBox(
						ui, "dc_art", cardW, cardH, texId, fBg, fBorder, limit, -1, -1,
						borderW: hovered || isDropIndicator ? 2.2f : 1.1f,
						overlayCard: card,
						cardInfoMode: s.CardInfoMode,
						topRightTag: isPickup ? "★" : null);

					// Interactions: LMB drag start / Double-click duplicate / MMB duplicate / RMB instant remove!
					if (hovered && host.LeftPressedThisFrame && !s.HasAnyModalOpen)
						s.Drag.BeginCandidate(dragZoneKind, i, code, name, cardType, texId, host.PointerPosCanvas);

					if (host.IsRightClicked(res) && !s.HasAnyModalOpen)
						cb.RemoveCard(zoneKind, i);
					else if ((host.IsMiddleClicked(res) || host.IsDoubleClicked(res)) && !s.HasAnyModalOpen)
						cb.DuplicateCard(zoneKind, i);
				}
			}
		}
	}

	// =========================================================================
	// Mobile Deck Pane: 5-Column Non-Overlapping Touch Grid
	// =========================================================================

	private static void RenderMobileDeckPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("dk_mob_deck")
			.Size(width, height).Pad(8f).Gap(6f)
			.Bg(BgPanel).Border(1.2f, EgoColor.FromRgba(70, 108, 156, 195)).Radius(10f))
		{
			float innerW = width - 16f;
			RenderValidationBar(ui, s, innerW);

			float scH = MathF.Max(120f, height - 52f);
			EgoClampedScroll.Render(ui, host, "dk_mob_sc", s.MobileDeckScroll, innerW, scH, (u, cw) =>
			{
				using (u.Column("dk_mob_in").Width(cw).Shrink(0f).Gap(10f))
				{
					int cols = cw >= 620f ? 7 : 5;
					float gap = 6f;
					float cardW = MathF.Floor((cw - gap * (cols - 1)) / cols);
					float cardH = MathF.Floor(cardW * 1.44f);

					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Main, $"主卡组 {s.Breakdown.MainTotal}/60", BorderCyan, s.Session?.Main ?? [], cols, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Extra, $"额外卡组 {s.Breakdown.ExtraTotal}/15", EgoColor.FromHex("#C084FC"), s.Session?.Extra ?? [], cols, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Side, $"副卡组 {s.Breakdown.SideTotal}/15", BorderGold, s.Session?.Side ?? [], cols, cardW, cardH, gap, cw);
				}
			});
		}
	}

	private static void RenderMobileDeckSection(
		EgoUi ui,
		DeckEditorState s,
		Callbacks cb,
		DeckZoneKind zone,
		string title,
		EgoColor accent,
		IReadOnlyList<int> cards,
		int cols,
		float cardW,
		float cardH,
		float gap,
		float width)
	{
		ui.Label($"ms_h_{(int)zone}", title).Bold().FontSize(13.5f).Color(accent);
		using (ui.Row($"ms_g_{(int)zone}").Width(width).Wrap().Gap(gap))
		{
			for (int i = 0; i < cards.Count; i++)
			{
				int code = cards[i];
				NamedCard? card = cb.LookupCard(code);
				int ct = card?.Type ?? 0;
				ulong texId = cb.RequestArtTexture(code, card?.Alias ?? 0, ct, card?.Attribute ?? 0, false);
				int limit = s.Session?.GetCardLimit(code) ?? 3;

				using (ui.Key(i))
				using (var tile = ui.Div("md_tile").Size(cardW, cardH).Interactive())
				{
					RenderArtCardBox(
						ui, "mdt_art", cardW, cardH, texId,
						DuelHudPrompts.GetCardFrameBg(ct), DuelHudPrompts.GetCardFrameBorder(ct),
						limit, -1, -1,
						overlayCard: card,
						cardInfoMode: s.CardInfoMode);
					if (tile.Clicked())
					{
						s.InspectCard(code);
						s.MobileSheetFromCatalog = false;
						s.MobileSheetSourceZone = zone;
						s.MobileSheetSourceIndex = i;
						s.MobileActionSheetOpen = true;
					}
				}
			}
		}
	}

	// =========================================================================
	// Right Pane: 3-Tabs (卡池 / 收藏 / 历史) + Related Cards Banner + Virtualized Grid
	// =========================================================================

	private static void RenderCatalogPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height, bool isCompact)
	{
		bool dragDeleting = s.Drag.IsDragging && s.Drag.SourceKind != DeckDragSourceKind.Catalog && s.Drag.HoveredTargetKind == DeckDragSourceKind.Catalog;

		using var catBox = ui.Column("dk_catalog")
			.Size(width, height).Pad(10f).Gap(6f)
			.Bg(dragDeleting ? EgoColor.FromRgba(62, 20, 26, 240) : BgPanel)
			.Border(dragDeleting ? 2f : 1.3f, dragDeleting ? BorderDanger : EgoColor.FromRgba(70, 108, 156, 195))
			.Radius(10f).CapturePointer();

		s.Drag.CatalogZoneRect = ui.GetLastRect(ui.Arena.Get(catBox.NodeIndex).Id);
		float innerW = width - 20f;
		float usedHeaderH = 20f;

		// Row 0: 3-Tab Switcher (卡池 / 收藏 / 历史)
		int totalBookmarks = 0;
		for (int bi = 0; bi < s.BookmarkLists.Count; bi++)
		{
			if (string.Equals(s.BookmarkLists[bi].Name, s.ActiveBookmarkListName, StringComparison.OrdinalIgnoreCase))
				totalBookmarks = s.BookmarkLists[bi].Count;
		}
		using (ui.Row("cat_tabs").Size(innerW, 34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
		{
			void TabBtn(int tabIdx, string label, EgoColor accent)
			{
				bool active = !s.RelatedModeActive && s.CatalogTab == tabIdx;
				if (ui.Button($"ctab_{tabIdx}", label).Grow(1f).Height(32f).Pad(4f).Bold().FontSize(13.5f)
					.Bg(active ? BtnPrimary : BgZone)
					.Border(active ? 1.5f : 1.1f, active ? accent : BtnBorder)
					.Color(active ? accent : TextMuted).Radius(6f).Clicked())
				{
					cb.SwitchCatalogTab(tabIdx);
				}
			}

			TabBtn(0, "卡池", BorderCyan);
			TabBtn(1, $"★ 收藏({totalBookmarks})", BorderGold);
			TabBtn(2, $"历史({s.CardHistoryMru.Count})", BorderMint);
		}
		usedHeaderH += 40f;

		// Mode A: MDPro3-style Related Cards Banner
		if (s.RelatedModeActive)
		{
			using (ui.Row("rel_banner").Size(innerW, 40f).Shrink(0f).Pad(4f, 8f).Gap(6f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(20, 56, 76, 240)).Border(1.5f, BorderGold).Radius(7f))
			{
				ui.Label("rel_ttl", $"✦ 「{Truncate(s.RelatedAnchorName, 11)}」相关卡 ({s.RelatedEntries.Count})")
					.Grow(1f).Bold().FontSize(13.5f).Color(BorderGold);
				if (ui.Button("rel_exit", "退出关联 ✕").Height(28f).Shrink(0f).Pad(6f).Bold().FontSize(12.5f)
					.Bg(EgoColor.FromHex("#522430")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(5f).Clicked())
					cb.ExitRelatedCards();
			}
			usedHeaderH += 46f;
		}
		else
		{
			// Bookmark list selector & creator sub-bar (only on Bookmarks tab)
			if (s.CatalogTab == 1)
			{
				using (ui.Row("bk_lists_row").Width(innerW).Height(30f).Shrink(0f).Gap(5f).Overflow(EgoOverflow.Hidden).Align(EgoAlign.Center))
				{
					for (int i = 0; i < s.BookmarkLists.Count; i++)
					{
						(string listName, int cnt) = s.BookmarkLists[i];
						bool sel = string.Equals(listName, s.ActiveBookmarkListName, StringComparison.OrdinalIgnoreCase);
						if (ui.Button($"bkl_{i}", $"{Truncate(listName, 8)}({cnt})").Height(28f).Pad(5f).Bold().FontSize(12f)
							.Bg(sel ? EgoColor.FromHex("#4B3C1A") : BgZone)
							.Border(1.2f, sel ? BorderGold : BtnBorder)
							.Color(sel ? BorderGold : TextMuted).Radius(5f).Clicked())
							cb.SelectBookmarkList(listName);
					}
				}
				usedHeaderH += 36f;

				using (ui.Row("bk_new_row").Size(innerW, 34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					using (var bslot = ui.Div("bk_new_slot").Grow(1f).Height(32f)
						.Bg(EgoColor.FromRgba(8, 13, 24, 224)).Border(1.2f, BorderGold).Radius(6f))
					{
						s.NewBookmarkListRect = ui.GetLastRect(ui.Arena.Get(bslot.NodeIndex).Id);
					}
					if (ui.Button("bk_new_btn", "+新建").Height(32f).Shrink(0f).Pad(6f).Bold().FontSize(12.5f)
						.Bg(BtnPrimary).Border(1.2f, BorderMint).Color(BorderMint).Radius(5f).Clicked())
					{
						cb.CreateBookmarkList(s.NewBookmarkListText, 0);
						s.NewBookmarkListText = "";
					}
					if (s.BookmarkLists.Count > 1)
					{
						if (ui.Button("bk_del_btn", "删表").Height(32f).Shrink(0f).Pad(6f).Bold().FontSize(12.5f)
							.Bg(EgoColor.FromHex("#522430")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(5f).Clicked())
							cb.DeleteBookmarkList(s.ActiveBookmarkListName);
					}
				}
				usedHeaderH += 40f;
			}

			// Row 1: Native LineEdit Search Slot + Filter Toggle
			using (ui.Row("cat_search_row").Size(innerW, 38f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("cat_search_slot").Grow(1f).Height(36f)
					.Bg(EgoColor.FromRgba(8, 13, 24, 224)).Border(1.4f, BorderCyan).Radius(6f))
				{
					s.SearchBoxRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}

				if (s.CatalogTab != 2)
				{
					int activeFilters = s.Query.CountActiveStructuredFilters();
					string fltLabel = activeFilters > 0 ? $"筛选({activeFilters})" : "筛选";
					if (ui.Button("cat_flt_btn", fltLabel).Height(36f).Bold().FontSize(14f).Pad(8f)
						.Bg(activeFilters > 0 || s.FilterDrawerOpen ? BtnPrimary : BtnBg)
						.Border(1.4f, activeFilters > 0 ? BorderMint : BorderCyan)
						.Color(activeFilters > 0 ? BorderMint : EgoColor.White).Radius(6f).Clicked())
					{
						s.BanlistDropdownOpen = false;
						s.SortDropdownOpen = false;
						s.FilterDrawerOpen = !s.FilterDrawerOpen;
					}
				}
				else if (s.CardHistoryMru.Count > 0)
				{
					if (ui.Button("cat_clr_hist", "清空").Height(36f).Bold().FontSize(13.5f).Pad(8f)
						.Bg(EgoColor.FromHex("#522430")).Border(1.3f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(6f).Clicked())
					{
						s.CardHistoryMru.Clear();
						s.CatalogScroll.ResetScroll();
					}
				}
			}
			usedHeaderH += 44f;

			// Row 2: Hit count + Sort Dropdown + Reset Filters
			if (s.CatalogTab != 2)
			{
				using (ui.Row("cat_ctrl_row").Size(innerW, 32f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					string hitText = dragDeleting ? "松开鼠标删除该卡 ✕" : $"结果: {s.SearchResult.TotalCount} 张";
					ui.Label("cat_cnt", hitText).Bold().FontSize(13.5f).Color(dragDeleting ? EgoColor.FromHex("#FFA696") : TextMuted);

					using (ui.Row("cat_ctrl_r").Gap(6f).Align(EgoAlign.Center))
					{
						EgoLeafHandle sortBtn = ui.Button("cat_sort_btn", $"{DeckEditorModals.GetSortModeLabel(s.Query.SortMode)} ▾")
							.Height(30f).Bold().FontSize(13f).Pad(6f)
							.Bg(s.SortDropdownOpen ? BtnPrimary : BtnBg).Border(1.2f, BtnBorder).Color(EgoColor.White).Radius(5f);
						s.SortButtonRect = ui.GetLastRect(ui.Arena.Get(sortBtn.NodeIndex).Id);
						if (sortBtn.Clicked())
						{
							s.BanlistDropdownOpen = false;
							s.SortDropdownOpen = !s.SortDropdownOpen;
						}

						if (s.Query.HasAnyStructuredFilter || !string.IsNullOrWhiteSpace(s.SearchText))
						{
							if (ui.Button("cat_rst", "重置").Height(30f).Bold().FontSize(13f).Pad(6f)
								.Bg(EgoColor.FromHex("#522430")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(5f).Clicked())
								cb.ResetAllFilters();
						}
					}
				}
				usedHeaderH += 38f;

				// Row 3 (Optional): Persistent Active Filter Chips
				if (s.Query.HasAnyStructuredFilter)
				{
					RenderActiveFilterChips(ui, s, cb, innerW);
					usedHeaderH += 36f;
				}
			}
		}

		// Row 4: Virtualized Card Grid (supports Catalog / Bookmarks / History / Related Modes seamlessly!)
		float gridH = MathF.Max(120f, height - usedHeaderH - 4f);
		int cols = isCompact ? (innerW >= 540f ? 4 : 3) : (innerW >= 460f ? 4 : 3);
		float colGap = 8f;
		float rowGap = 8f;
		float approxCellW = (innerW - 14f - colGap * (cols - 1)) / cols;
		float cellH = MathF.Floor(approxCellW * 1.44f + 26f);

		// Resolve unified display list for the active catalog view
		int totalCount;
		List<int>? historyFiltered = null;
		if (s.RelatedModeActive)
		{
			totalCount = s.RelatedEntries.Count;
		}
		else if (s.CatalogTab == 2)
		{
			string kw = (s.SearchText ?? "").Trim();
			if (kw.Length == 0)
			{
				totalCount = s.CardHistoryMru.Count;
			}
			else
			{
				historyFiltered = new List<int>(s.CardHistoryMru.Count);
				for (int hi = 0; hi < s.CardHistoryMru.Count; hi++)
				{
					int hc = s.CardHistoryMru[hi];
					NamedCard? hcard = cb.LookupCard(hc);
					if (hcard is not null &&
						(hcard.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
						 hc.ToString().Contains(kw, StringComparison.Ordinal)))
					{
						historyFiltered.Add(hc);
					}
				}
				totalCount = historyFiltered.Count;
			}
		}
		else
		{
			totalCount = s.SearchResult.Items.Count;
		}

		if (totalCount == 0)
		{
			string emptyMsg = s.RelatedModeActive
				? "未在当前卡库与脚本中发现关联卡片。"
				: (s.CatalogTab == 1
					? "当前收藏夹为空。\n在左侧详情点「☆ 收藏」可一键加入，右键可分配到多个收藏夹。"
					: (s.CatalogTab == 2
						? "暂无浏览/操作历史卡片。"
						: "没有符合条件的卡片，可点击「重置」清空筛选条件。"));
			using (ui.Column("cat_empty_box").Size(innerW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Pad(16f))
			{
				ui.Label("cat_empty_lbl", emptyMsg).Width(innerW - 32f).FontSize(13.5f).Color(TextMuted);
			}
			return;
		}

		EgoVirtualGrid.Render(
			ui, host, "cat_vgrid", s.CatalogScroll,
			totalItemCount: totalCount,
			columnCount: cols,
			cellHeight: cellH,
			rowGap: rowGap,
			colGap: colGap,
			viewportWidth: innerW,
			viewportHeight: gridH,
			renderCell: (u, idx, cw, ch) =>
			{
				NamedCard? card;
				int code;
				int alias;
				int limit;
				string? topRightTag = null;

				if (s.RelatedModeActive)
				{
					RelatedCardEntry re = s.RelatedEntries[idx];
					card = re.Card;
					code = card.Id;
					alias = card.Alias;
					limit = s.Session?.GetCardLimit(code) ?? 3;
					topRightTag = ShortRelatedTag(re.Reason);
				}
				else if (s.CatalogTab == 2)
				{
					code = historyFiltered is not null ? historyFiltered[idx] : s.CardHistoryMru[idx];
					card = cb.LookupCard(code);
					alias = card?.Alias ?? 0;
					limit = s.Session?.GetCardLimit(code) ?? 3;
				}
				else
				{
					CardCatalogEntry entry = s.SearchResult.Items[idx];
					card = entry.Card;
					code = entry.Code;
					alias = entry.Alias;
					limit = entry.BanlistLimit;
				}

				if (card is null)
					return;

				ulong texId = cb.RequestArtTexture(code, alias, card.Type, card.Attribute, false);
				int copies = s.Session?.CountEquivalentCopies(code) ?? 0;
				float artH = MathF.Max(48f, ch - 24f);

				using var tile = u.Column("cc_tile")
					.Size(cw, ch).Shrink(0f).Gap(2f).Interactive();

				EgoWidgetResult res = tile.Result();
				bool hovered = res.Hovered;
				if (hovered)
					s.InspectCard(code);

				EgoColor fBg = DuelHudPrompts.GetCardFrameBg(card.Type);
				EgoColor fBorder = hovered ? BorderGold : DuelHudPrompts.GetCardFrameBorder(card.Type);

				RenderArtCardBox(
					u, "cc_art", cw, artH, texId, fBg, fBorder, limit, copies, limit,
					borderW: hovered ? 2.3f : 1.2f,
					overlayCard: card,
					cardInfoMode: s.CardInfoMode,
					topRightTag: topRightTag);

				// Crisp readable card name footer
				u.Label("cc_nm", Truncate(card.Name, 9)).Width(cw).Height(20f).Shrink(0f).Bold().FontSize(12.5f)
					.Color(hovered ? BorderGold : EgoColor.FromHex("#F2F7FF"));

				if (!s.HasAnyModalOpen)
				{
					if (isCompact)
					{
						if (res.Clicked)
						{
							s.InspectCard(code);
							s.MobileSheetFromCatalog = true;
							s.MobileSheetSourceIndex = -1;
							s.MobileActionSheetOpen = true;
						}
					}
					else
					{
						if (hovered && host.LeftPressedThisFrame)
							s.Drag.BeginCandidate(DeckDragSourceKind.Catalog, idx, code, card.Name, card.Type, texId, host.PointerPosCanvas);

						if (host.IsRightClicked(res) || host.IsDoubleClicked(res))
							cb.AddCard(code, DeckZoneKind.Main, -1);
					}
				}
			});
	}

	private static void RenderActiveFilterChips(EgoUi ui, DeckEditorState s, Callbacks cb, float width)
	{
		CardSearchQuery q = s.Query;
		using (ui.Row("act_chips").Width(width).Height(30f).Shrink(0f).Gap(5f).Overflow(EgoOverflow.Hidden).Align(EgoAlign.Center))
		{
			void Chip(string id, string lbl, Action onRemove)
			{
				if (ui.Button(id, $"{lbl} ×").Height(28f).Pad(4f).Bold().FontSize(12f)
					.Bg(EgoColor.FromRgba(24, 62, 86, 236)).Border(1.1f, BorderCyan).Color(BorderMint).Radius(5f).Clicked())
					onRemove();
			}

			if (q.Frame != CardFrameFilter.All)
				Chip("ac_fr", $"类:{q.Frame}", () => cb.UpdateQuery(q with { Frame = CardFrameFilter.All }));
			if (q.MonsterSubtypesMask != 0)
				Chip("ac_ms", "怪兽子型", () => cb.UpdateQuery(q with { MonsterSubtypesMask = 0 }));
			if (q.SpellTrapSubtype != SpellTrapSubtypeFilter.All)
				Chip("ac_st", "魔陷种类", () => cb.UpdateQuery(q with { SpellTrapSubtype = SpellTrapSubtypeFilter.All }));
			if (q.AttributeMask != 0)
				Chip("ac_at", "属性", () => cb.UpdateQuery(q with { AttributeMask = 0 }));
			if (q.RaceMask != 0)
				Chip("ac_rc", "种族", () => cb.UpdateQuery(q with { RaceMask = 0 }));
			if (q.LevelMin != CardSearchQuery.UnsetInt || q.LevelMax != CardSearchQuery.UnsetInt)
				Chip("ac_lv", "星/Link", () => { s.LevelMinText = ""; s.LevelMaxText = ""; cb.UpdateQuery(q with { LevelMin = CardSearchQuery.UnsetInt, LevelMax = CardSearchQuery.UnsetInt }); });
			if (q.ScaleMin != CardSearchQuery.UnsetInt || q.ScaleMax != CardSearchQuery.UnsetInt)
				Chip("ac_sc", "刻度", () => { s.ScaleMinText = ""; s.ScaleMaxText = ""; cb.UpdateQuery(q with { ScaleMin = CardSearchQuery.UnsetInt, ScaleMax = CardSearchQuery.UnsetInt }); });
			if (q.AtkMin != CardSearchQuery.UnsetInt || q.AtkMax != CardSearchQuery.UnsetInt)
				Chip("ac_ak", "ATK", () => { s.AtkMinText = ""; s.AtkMaxText = ""; cb.UpdateQuery(q with { AtkMin = CardSearchQuery.UnsetInt, AtkMax = CardSearchQuery.UnsetInt }); });
			if (q.DefMin != CardSearchQuery.UnsetInt || q.DefMax != CardSearchQuery.UnsetInt)
				Chip("ac_df", "DEF", () => { s.DefMinText = ""; s.DefMaxText = ""; cb.UpdateQuery(q with { DefMin = CardSearchQuery.UnsetInt, DefMax = CardSearchQuery.UnsetInt }); });
			if (q.LinkMarkerMask != 0)
				Chip("ac_lm", "连接箭头", () => cb.UpdateQuery(q with { LinkMarkerMask = 0 }));
			if (q.CategoryMask != 0)
				Chip("ac_cat", $"效果({System.Numerics.BitOperations.PopCount(q.CategoryMask)})", () => cb.UpdateQuery(q with { CategoryMask = 0 }));
			if (q.BanlistLimitMask != 0)
				Chip("ac_bl", "禁限", () => cb.UpdateQuery(q with { BanlistLimitMask = 0 }));
			if (q.Pool != CardPoolFilter.All)
				Chip("ac_pl", $"池:{q.Pool}", () => cb.UpdateQuery(q with { Pool = CardPoolFilter.All }));
			if (q.Gender.HasValue)
				Chip("ac_gn", q.Gender.Value.ToDisplayName(), () => cb.UpdateQuery(q with { Gender = null }));
			if (q.HideAltArts)
				Chip("ac_alt", "折异画", () => cb.UpdateQuery(q with { HideAltArts = false }));
		}
	}

	// =========================================================================
	// Reusable Card Thumbnail Tile + Banlist Badge + MDPro3 3-Pip Usage Dots + CardInfoType Overlay
	// =========================================================================

	internal static void RenderArtCardBox(
		EgoUi ui,
		string id,
		float w,
		float h,
		ulong texId,
		EgoColor frameBg,
		EgoColor frameBorder,
		int banlistLimit,
		int copiesInDeck,
		int maxLimitForPips,
		float borderW = 1.2f,
		NamedCard? overlayCard = null,
		int cardInfoMode = 0,
		string? topRightTag = null)
	{
		using (ui.Div(id).Size(w, h).Shrink(0f).Bg(frameBg).Border(borderW, frameBorder).Radius(4f).Overflow(EgoOverflow.Hidden))
		{
			if (texId != 0UL)
			{
				ui.Image("img", texId).Size(w, h);
			}
			else
			{
				// Crisp card-frame placeholder while async LIFO art loads
				using (ui.Div("ph").Position(EgoPosition.Absolute).Inset(4f, 4f).Size(MathF.Max(8f, w - 8f), MathF.Max(8f, h - 8f))
					.Bg(EgoColor.FromRgba(frameBorder.R, frameBorder.G, frameBorder.B, 34)).Radius(3f))
				{
				}
			}

			// Top-Left Banlist badge (0=⊘ Red, 1=1 Gold, 2=2 Cyan)
			if (banlistLimit is >= 0 and <= 2)
			{
				string badgeTxt = banlistLimit == 0 ? "⊘" : banlistLimit.ToString();
				EgoColor badgeBg = banlistLimit switch
				{
					0 => EgoColor.FromRgba(185, 28, 36, 238),
					1 => EgoColor.FromRgba(196, 132, 18, 238),
					_ => EgoColor.FromRgba(26, 118, 178, 238),
				};
				float bsz = Math.Clamp(w * 0.32f, 20f, 28f);
				using (ui.Row("bl_b").Position(EgoPosition.Absolute).Inset(2f, 2f).Size(bsz, bsz)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(badgeBg).Border(1.2f, EgoColor.White).Radius(bsz * 0.5f))
				{
					ui.Label("bl_t", badgeTxt).Bold().FontSize(MathF.Max(12f, bsz * 0.58f)).Color(EgoColor.White);
				}
			}

			// Top-Right micro tag (Related reason or Pickup ★)
			if (!string.IsNullOrEmpty(topRightTag) && w >= 42f)
			{
				bool isStar = topRightTag == "★";
				float tw = isStar ? 20f : Math.Clamp(topRightTag.Length * 11f + 10f, 28f, w - 6f);
				using (ui.Row("tr_b").Position(EgoPosition.Absolute).Inset(2f, MathF.Max(2f, w - tw - 2f)).Size(tw, 18f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(isStar ? EgoColor.FromRgba(175, 126, 14, 240) : EgoColor.FromRgba(14, 48, 76, 236))
					.Border(1f, isStar ? BorderGold : BorderCyan).Radius(4f))
				{
					ui.Label("tr_t", topRightTag).Bold().FontSize(10.5f).Color(isStar ? EgoColor.White : BorderMint);
				}
			}

			// CardInfoType Overlay (Mode 1 = Detail Attr+Lv/Rk/Link, Mode 2 = Pool OT)
			if (cardInfoMode > 0 && overlayCard is not null && w >= 46f)
			{
				(string ovTxt, EgoColor ovCol) = FormatCardOverlayBadge(overlayCard, cardInfoMode);
				if (ovTxt.Length > 0)
				{
					float ovY = copiesInDeck > 0 ? MathF.Max(2f, h - 40f) : MathF.Max(2f, h - 20f);
					float ovW = MathF.Min(w - 4f, MathF.Max(34f, ovTxt.Length * 9.5f + 10f));
					using (ui.Row("ov_b").Position(EgoPosition.Absolute).Inset(ovY, 2f).Size(ovW, 18f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(8, 12, 22, 228)).Border(1f, ovCol).Radius(4f))
					{
						ui.Label("ov_t", ovTxt).Bold().FontSize(10.5f).Color(ovCol);
					}
				}
			}

			// Bottom-Right MDPro3 3-Pip Usage Indicator (only on Catalog cards when copiesInDeck >= 0)
			if (copiesInDeck > 0)
			{
				EgoColor pipColor = copiesInDeck > maxLimitForPips
					? EgoColor.FromHex("#FF5E5E")
					: (copiesInDeck == maxLimitForPips ? BorderGold : EgoColor.White);

				float barW = MathF.Min(w - 4f, 46f);
				using (ui.Row("pip_b").Position(EgoPosition.Absolute).Inset(MathF.Max(2f, h - 20f), MathF.Max(2f, w - barW - 2f))
					.Size(barW, 18f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(8, 12, 22, 232)).Border(1.2f, pipColor).Radius(5f))
				{
					string dots = copiesInDeck >= 3 ? "●●●" : (copiesInDeck == 2 ? "●●" : "●");
					ui.Label("pip_t", dots).Bold().FontSize(12f).Color(pipColor);
				}
			}
		}
	}

	private static string ShortRelatedTag(string reason) => reason switch
	{
		"双向关联" => "双向",
		"脚本指定" => "脚本",
		"卡文点名" => "点名",
		"提及此卡" => "提及",
		"异画同名" => "异画",
		"规则同名" => "同名",
		"同子系列" => "子系",
		"同系列" => "系列",
		_ => Truncate(reason, 3),
	};

	private static (string Text, EgoColor Color) FormatCardOverlayBadge(NamedCard c, int mode)
	{
		if (mode == 2)
		{
			if (c.Id >= 90000000) return ("原创", BorderMint);
			return (c.Ot & 0x7) switch
			{
				1 => ("OCG", BorderCyan),
				2 => ("TCG", BorderGold),
				3 => ("O/T", EgoColor.FromHex("#E2F2FF")),
				4 => ("DIY", EgoColor.FromHex("#E2A8FF")),
				_ => ("DIY", EgoColor.FromHex("#E2A8FF")),
			};
		}

		// Mode 1: Detail Badge (Monster Attr + ★Lv/☆Rk/L-N or Spell/Trap Subtype)
		if (c.HasType(CardType.Spell))
		{
			string st = c.HasType(CardType.QuickPlay) ? "速攻"
				: c.HasType(CardType.Continuous) ? "永续"
				: c.HasType(CardType.Equip) ? "装备"
				: c.HasType(CardType.Field) ? "场地"
				: c.HasType(CardType.Ritual) ? "仪式"
				: "魔法";
			return (st, EgoColor.FromHex("#5CE1B8"));
		}
		if (c.HasType(CardType.Trap))
		{
			string tr = c.HasType(CardType.Counter) ? "反击"
				: c.HasType(CardType.Continuous) ? "永续"
				: "陷阱";
			return (tr, EgoColor.FromHex("#F086D0"));
		}

		string attrShort = c.Attribute switch
		{
			(int)CardAttribute.Earth => "地",
			(int)CardAttribute.Water => "水",
			(int)CardAttribute.Fire => "炎",
			(int)CardAttribute.Wind => "风",
			(int)CardAttribute.Light => "光",
			(int)CardAttribute.Dark => "暗",
			(int)CardAttribute.Divine => "神",
			_ => "",
		};
		int lv = c.Level & 0xFF;
		string lvPart = c.HasType(CardType.Link) ? $"L{lv}" : (c.HasType(CardType.Xyz) ? $"☆{lv}" : $"★{lv}");
		string scPart = c.HasType(CardType.Pendulum) ? $"/{c.LScale}" : "";
		EgoColor col = c.Attribute switch
		{
			(int)CardAttribute.Light => BorderGold,
			(int)CardAttribute.Dark => EgoColor.FromHex("#D29CFF"),
			(int)CardAttribute.Fire => EgoColor.FromHex("#FF8A70"),
			(int)CardAttribute.Water => BorderCyan,
			(int)CardAttribute.Wind => BorderMint,
			(int)CardAttribute.Earth => EgoColor.FromHex("#E5BA7C"),
			_ => EgoColor.White,
		};
		return ($"{attrShort}{lvPart}{scPart}", col);
	}

	private static void RenderDragGhost(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s)
	{
		const float gw = 72f;
		const float gh = 104f;
		float gx = host.PointerPosCanvas.X - gw * 0.5f;
		float gy = host.PointerPosCanvas.Y - gh * 0.5f;
		bool deleting = s.Drag.SourceKind != DeckDragSourceKind.Catalog && s.Drag.HoveredTargetKind == DeckDragSourceKind.Catalog;
		EgoColor border = deleting ? BorderDanger : BorderMint;

		using (ui.Column("drag_ghost")
			.Position(EgoPosition.Fixed).Inset(gy, gx).Size(gw, gh + 20f).Gap(2f).ZIndex(96))
		{
			RenderArtCardBox(ui, "dg_art", gw, gh, s.Drag.TextureId, DuelHudPrompts.GetCardFrameBg(s.Drag.CardType), border, 3, -1, -1, borderW: 2.4f);
			if (deleting)
			{
				using (ui.Row("dg_del").Width(gw).Height(18f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(140, 24, 30, 235)).Radius(4f))
					ui.Label("dg_dt", "松开移除").Bold().FontSize(10.5f).Color(EgoColor.White);
			}
		}
	}

	private static void RenderToast(EgoUi ui, DeckEditorState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = Math.Clamp(s.ToastText.Length * 13f + 44f, 220f, MathF.Min(640f, vpW - 40f));
		using (ui.Row("dk_toast")
			.Position(EgoPosition.Fixed).Inset(vpH - 64f - s.SafeBottom, (vpW - w) * 0.5f)
			.Size(w, 38f).Pad(6f, 14f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(98)
			.Bg(s.ToastIsError ? EgoColor.FromRgba(78, 22, 28, 242) : EgoColor.FromRgba(14, 44, 58, 242))
			.Border(1.5f, s.ToastIsError ? BorderDanger : BorderMint).Radius(18f).Shadow(0f, 6f, 16f))
		{
			ui.Label("dkt_t", s.ToastText).Bold().FontSize(13f).Color(s.ToastIsError ? EgoColor.FromHex("#FFD6CC") : BorderMint);
		}
	}

	private static BanlistSummary FindBanlistSummary(DeckEditorState s)
	{
		string activeId = s.Session?.ActiveBanlistId ?? BanlistCatalog.UnrestrictedId;
		foreach (BanlistSummary b in s.Banlists)
			if (string.Equals(b.Id, activeId, StringComparison.OrdinalIgnoreCase))
				return b;
		return s.Banlists.Count > 0 ? s.Banlists[0] : new BanlistSummary(BanlistCatalog.UnrestrictedId, "N/A", 0, false, true, 0, 0, 0);
	}

	private static string FormatCardTypeLine(NamedCard c)
	{
		if (c.HasType(CardType.Spell))
		{
			string sub = c.HasType(CardType.QuickPlay) ? "速攻魔法"
				: c.HasType(CardType.Continuous) ? "永续魔法"
				: c.HasType(CardType.Equip) ? "装备魔法"
				: c.HasType(CardType.Field) ? "场地魔法"
				: c.HasType(CardType.Ritual) ? "仪式魔法"
				: "通常魔法";
			return $"[魔法] {sub}";
		}
		if (c.HasType(CardType.Trap))
		{
			string sub = c.HasType(CardType.Counter) ? "反击陷阱"
				: c.HasType(CardType.Continuous) ? "永续陷阱"
				: "通常陷阱";
			return $"[陷阱] {sub}";
		}

		string attr = FormatAttributeCn(c.Attribute);
		string race = FormatRaceCn(c.Race);
		var tags = new List<string>(4);
		if (c.HasType(CardType.Fusion)) tags.Add("融合");
		if (c.HasType(CardType.Synchro)) tags.Add("同调");
		if (c.HasType(CardType.Xyz)) tags.Add("超量");
		if (c.HasType(CardType.Link)) tags.Add("连接");
		if (c.HasType(CardType.Ritual)) tags.Add("仪式");
		if (c.HasType(CardType.Pendulum)) tags.Add("灵摆");
		if (c.HasType(CardType.Tuner)) tags.Add("调整");
		if (c.HasType(CardType.Effect)) tags.Add("效果");
		else if (c.HasType(CardType.Normal)) tags.Add("通常");

		string lvTag = c.HasType(CardType.Link)
			? $"LINK-{c.Level & 0xFF}"
			: (c.HasType(CardType.Xyz) ? $"☆{c.Level & 0xFF}" : $"★{c.Level & 0xFF}");
		if (c.HasType(CardType.Pendulum))
			lvTag += $" · 刻度{c.LScale}";

		return $"{attr} · {race} · {string.Join("/", tags)} · {lvTag}";
	}

	private static string FormatMonsterStatsLine(NamedCard c)
	{
		string atk = c.Attack < 0 ? "?" : c.Attack.ToString();
		if (c.HasType(CardType.Link))
			return $"ATK {atk}  /  LINK-{c.Level & 0xFF}  {FormatLinkArrowsCompact(c.LinkMarker)}";
		string def = c.Defense < 0 ? "?" : c.Defense.ToString();
		return $"ATK {atk}  /  DEF {def}";
	}

	private static string FormatLinkArrowsCompact(int m)
	{
		if (m == 0) return "";
		var s = new System.Text.StringBuilder(8);
		if ((m & 0x040) != 0) s.Append('↖');
		if ((m & 0x080) != 0) s.Append('↑');
		if ((m & 0x100) != 0) s.Append('↗');
		if ((m & 0x008) != 0) s.Append('←');
		if ((m & 0x020) != 0) s.Append('→');
		if ((m & 0x001) != 0) s.Append('↙');
		if ((m & 0x002) != 0) s.Append('↓');
		if ((m & 0x004) != 0) s.Append('↘');
		return s.ToString();
	}

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";

	private static string FormatAttributeCn(int attr) => attr switch
	{
		(int)CardAttribute.Earth => "地属性",
		(int)CardAttribute.Water => "水属性",
		(int)CardAttribute.Fire => "炎属性",
		(int)CardAttribute.Wind => "风属性",
		(int)CardAttribute.Light => "光属性",
		(int)CardAttribute.Dark => "暗属性",
		(int)CardAttribute.Divine => "神属性",
		_ => "未知属性",
	};

	private static string FormatRaceCn(int race) => race switch
	{
		(int)CardRace.Warrior => "战士族",
		(int)CardRace.SpellCaster => "魔法师族",
		(int)CardRace.Fairy => "天使族",
		(int)CardRace.Fiend => "恶魔族",
		(int)CardRace.Zombie => "不死族",
		(int)CardRace.Machine => "机械族",
		(int)CardRace.Aqua => "水族",
		(int)CardRace.Pyro => "炎族",
		(int)CardRace.Rock => "岩石族",
		(int)CardRace.WindBeast => "鸟兽族",
		(int)CardRace.Plant => "植物族",
		(int)CardRace.Insect => "昆虫族",
		(int)CardRace.Thunder => "雷族",
		(int)CardRace.Dragon => "龙族",
		(int)CardRace.Beast => "兽族",
		(int)CardRace.BeastWarrior => "兽战士族",
		(int)CardRace.Dinosaur => "恐龙族",
		(int)CardRace.Fish => "鱼族",
		(int)CardRace.SeaSerpent => "海龙族",
		(int)CardRace.Reptile => "爬虫类族",
		(int)CardRace.Psycho => "念动力族",
		(int)CardRace.DivineBeast => "幻神兽族",
		(int)CardRace.CreatorGod => "创造神族",
		(int)CardRace.Wyrm => "幻龙族",
		(int)CardRace.Cyberse => "电子界族",
		(int)CardRace.Illusion => "幻想魔族",
		_ => "未知种族",
	};
}
