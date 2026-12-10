using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 赛博电竞风卡组编辑器主视图（对齐三栏构筑布局与视觉体系，保留全部 P0/P1/P2 能力）：
/// - 顶栏：酸柠绿圆形返回钮 + 实时卡组构成计数条 + 禁限表胶囊 + 缩略图角标切换圆钮 + 斜切「保存」+ 「✦ 开局」+ 汉堡「≡」副菜单
/// - 左栏：按真实卡种渐变的卡名牌与圆形属性徽章 + 左卡图右星级/攻守/四性别分栏 + 【种族/效果】+ 滚轮穿透效果文 + 「+1/-1」「★/设封面/相关卡片」操作区
/// - 中栏：深钢蓝容器 + 迷你卡盒/可点击改名条 + 「排序/撤销/清空」胶囊工具 + 主/额外/副动态负间距压缩网格 + FLIP 丝滑插序
/// - 右栏：顶部三斜切文件夹标签（激活态酸柠绿实心 + 2.5px 酸柠绿分割线）+ 搜索框与酸柠绿「关联」胶囊 + 「筛选/排序/重置」三椭圆黑钮 + 相关卡横幅 + 虚拟化 4 列卡池
/// </summary>
public static class DeckEditorViews
{
	private static EgoColor BorderCyan => DeckEditorTheme.CyanBright;
	private static EgoColor BorderGold => DeckEditorTheme.Gold;
	private static EgoColor BorderMint => DeckEditorTheme.Mint;
	private static EgoColor BorderDanger => DeckEditorTheme.Danger;
	private static EgoColor TextMuted => DeckEditorTheme.TextMuted;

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
		Action<bool, bool> ConfirmExit,
		Func<string, string, string> Tr,
		Func<DeckCosmeticsCatalog?> GetCosmeticsCatalog,
		Action OpenCosmetics,
		Action<int, int, int, int> ApplyCosmetics,
		Action<DeckZoneKind, int> QuickSwapSideCard,
		Action ResetSideChanges,
		Action ConfirmSideChanges,
		Func<int, int, int>? ResolveGenesysPoints = null,
		Action<NamedCard, ulong, float, bool>? SaveCardImage = null,
		Func<int, CardFoilRarity>? ResolveCardRarity = null,
		Action<int, CardFoilRarity>? ToggleCardRarity = null,
		Action? ToggleOwnedOnlyFilter = null);

	public static void RenderAll(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		s.ResetLineEditRects();
		s.Drag.ResetFrameTargets();
		s.FlipAnimator.BeginFrame();

		bool isCompact = vpW < 1100f || EgoGuiCanvasHost.IsMobilePlatform;

		// Fullscreen Cyber-Space Backdrop + 3-Pane Editor (always rendered behind Deck Hub / overlays for instant return)
		if (!s.DeckHubOpen || s.IsChangeSideMode)
		{
			using (ui.Column("deck_root")
				.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
				.Bg(DeckEditorTheme.BgCyberTop).Grad(ui, DeckEditorTheme.BgCyberBot, 135f)
				.ZIndex(60).CapturePointer())
			{
				DeckEditorTheme.RenderCyberBackdrop(ui, vpW, vpH, "dk_bg");

				float padL = 12f + s.SafeLeft;
				float padR = 12f + s.SafeRight;
				float padT = 8f + s.SafeTop;
				float padB = 10f + s.SafeBottom;
				float usableW = MathF.Max(300f, vpW - padL - padR);
				float headerH = isCompact ? 50f : 54f;
				float bodyH = MathF.Max(200f, vpH - padT - padB - headerH - 10f);

				using (ui.Column("deck_shell")
					.Position(EgoPosition.Absolute).Inset(padT, padL)
					.Size(usableW, vpH - padT - padB).Gap(10f))
				{
					if (s.IsChangeSideMode)
						RenderChangeSideHeaderBar(ui, s, cb, usableW, headerH, isCompact);
					else
						RenderHeaderBar(ui, s, cb, usableW, headerH, isCompact);

					if (isCompact)
						RenderCompactBody(ui, host, s, cb, usableW, bodyH);
					else
						RenderDesktopThreePane(ui, host, s, cb, usableW, bodyH);
				}
			}
		}
		else
		{
			// Fullscreen "我的牌组" Deck Hub + Centered "牌组菜单"
			DeckHubViews.RenderDeckHub(ui, host, s, cb);
		}

		// Overlays / Popups / Modals / Submenu Drawer
		DeckEditorModals.RenderOverlays(ui, host, s, cb);

		// Floating Drag Ghost (topmost visual)
		if (s.Drag.IsDragging)
			RenderDragGhost(ui, host, s);

		// Toast Pill
		if (s.ToastTimer > 0f && !string.IsNullOrWhiteSpace(s.ToastText))
			RenderToast(ui, s);
	}

	// =========================================================================
	// Top Header Bar (Screenshot 2 & 6 Cyber-Esports Layout)
	// =========================================================================

	private static void RenderHeaderBar(EgoUi ui, DeckEditorState s, Callbacks cb, float width, float height, bool isCompact)
	{
		DeckEditSession? sess = s.Session;
		bool editable = sess?.IsEditable ?? false;
		bool dirty = sess?.IsDirty ?? false;
		DeckBreakdownStats b = s.Breakdown;

		using (ui.Row("dk_hdr")
			.Size(width, height).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			// Left cluster: Acid-Lime Circular Back (returns to Deck Hub) + Live Deck Composition Strip
			using (ui.Row("dk_hdr_l").Gap(10f).Align(EgoAlign.Center))
			{
				if (DeckEditorTheme.RenderCircleBackButton(ui, "hdr_back", 38f))
				{
					s.BanlistDropdownOpen = false;
					s.SortDropdownOpen = false;
					s.SubmenuOpen = false;
					cb.OpenDeckManager();
				}

				if (!isCompact)
				{
					// Recessed glass composition counter bar (replaces Konami CP counters with real EgoPro deck counts!)
					using (ui.Row("hdr_comp_bar").Height(40f).Pad(4f, 14f).Gap(16f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgSettingCard)
						.Border(1f, DeckEditorTheme.SilverBorderDim).Radius(6f))
					{
						RenderCompStatBadge(ui, "cst_m", "怪", b.MainMonsters, EgoColor.FromHex("#E69C54"));
						RenderCompStatBadge(ui, "cst_s", "魔", b.MainSpells, EgoColor.FromHex("#3CE0B2"));
						RenderCompStatBadge(ui, "cst_t", "陷", b.MainTraps, EgoColor.FromHex("#EC76C6"));
						RenderCompStatBadge(ui, "cst_e", "额", b.ExtraTotal, DeckEditorTheme.Violet);
						RenderCompStatBadge(ui, "cst_sd", "副", b.SideTotal, DeckEditorTheme.Gold);
					}
				}
				else
				{
					ui.Label("hdr_c_nm", Truncate(sess?.DeckName ?? "未加载卡组", 12))
						.Bold().FontSize(15f).Color(DeckEditorTheme.TextPrimary);
				}
			}

			// Right cluster: Story Owned-Pool Toggle + Banlist Chamfered Badge + Circular CardInfoType Toggle + Wide Chamfered Save + Start Duel + Hamburger Submenu
			using (ui.Row("dk_hdr_r").Gap(8f).Align(EgoAlign.Center))
			{
				if (s.IsStoryOwnedPoolMode)
				{
					int ownedSpecies = s.OwnedCardCodeSet?.Count ?? 0;
					string ownedLbl = s.FilterOwnedOnly
						? (isCompact ? $"已持有 ({ownedSpecies})" : $"✦ 仅看已持有 ({ownedSpecies}种)")
						: (isCompact ? "全卡池" : $"故事卡池 · 显示全部 ({ownedSpecies}种持有)");
					if (ui.Button("hdr_story_owned", ownedLbl)
						.Height(38f).Bold().FontSize(12.5f).Pad(10f)
						.Bg(s.FilterOwnedOnly ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
						.Border(1.4f, s.FilterOwnedOnly ? DeckEditorTheme.Lime : DeckEditorTheme.Gold)
						.Color(s.FilterOwnedOnly ? DeckEditorTheme.LimeBright : DeckEditorTheme.Gold)
						.Chamfer(9f, 9f, 9f, 9f)
						.Clicked())
					{
						cb.ToggleOwnedOnlyFilter?.Invoke();
					}
				}
				// Banlist selector (matches "STANDARD" chamfered dark badge in Screenshot 2!)
				BanlistSummary activeBan = FindBanlistSummary(s);
				string banText = isCompact ? Truncate(activeBan.Name, 8) : $"{Truncate(activeBan.Name, 12)} ▾";
				EgoLeafHandle banBtn = ui.Button("hdr_ban", banText)
					.Height(38f).Bold().FontSize(13f).Pad(10f)
					.Bg(s.BanlistDropdownOpen ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
					.Border(1.4f, s.BanlistDropdownOpen ? DeckEditorTheme.Lime : (activeBan.IsUnrestricted ? DeckEditorTheme.Gold : DeckEditorTheme.CyanRule))
					.Color(activeBan.IsUnrestricted ? DeckEditorTheme.Gold : DeckEditorTheme.CyanBright)
					.Chamfer(9f, 9f, 9f, 9f);
				s.BanlistButtonRect = ui.GetLastRect(ui.Arena.Get(banBtn.NodeIndex).Id);
				if (banBtn.Clicked())
				{
					s.SortDropdownOpen = false;
					s.SubmenuOpen = false;
					s.BanlistDropdownOpen = !s.BanlistDropdownOpen;
				}

				// Circular CardInfoType mode switcher (matches circular "(UR)" icon button in Screenshot 2!)
				string ovShort = s.CardInfoMode switch { 1 => "详", 2 => "池", _ => "简" };
				using (var ovBtn = ui.Row("hdr_ov").Size(38f, 38f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(s.CardInfoMode > 0 ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
					.Border(1.5f, s.CardInfoMode > 0 ? DeckEditorTheme.Lime : DeckEditorTheme.SilverBorder)
					.Radius(19f).Interactive())
				{
					ui.Label("hdr_ov_t", ovShort).Bold().FontSize(13.5f)
						.Color(s.CardInfoMode > 0 ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
					if (ovBtn.Clicked())
						s.CardInfoMode = (s.CardInfoMode + 1) % 3;
				}

				// Wide Chamfered Save / Clone Button (matches "保存" in Screenshot 2!)
				if (editable)
				{
					string saveLbl = dirty ? cb.Tr("deck_editor.save_dirty", "保存 *") : cb.Tr("deck_editor.save", "保存");
					using var svBtn = ui.Row("hdr_save").Size(isCompact ? 76f : 124f, 38f).Shrink(0f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(dirty ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
						.Border(dirty ? 1.8f : 1.4f, dirty ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder)
						.Chamfer(9f, 9f, 9f, 9f).Interactive();
					if (dirty)
					{
						ref EgoNodeStyle st = ref ui.Arena.Get(svBtn.NodeIndex).Style;
						st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, DeckEditorTheme.LimeGlow);
					}
					else if (svBtn.Result().Hovered)
					{
						ref EgoNodeStyle st = ref ui.Arena.Get(svBtn.NodeIndex).Style;
						st.BorderColor = DeckEditorTheme.Lime;
					}
					ui.Label("hdr_save_t", saveLbl).Bold().FontSize(14.5f)
						.Color(dirty ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
					if (svBtn.Clicked())
						cb.SaveDeck();
				}
				else if (sess is not null)
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "hdr_clone", isCompact ? "克隆" : "克隆到本地", isCompact ? 74f : 124f, 38f, primary: true, fontSize: 13.5f))
						cb.CloneCurrentToLocal();
				}

				// Compact Direct Duel CTA
				if (!isCompact)
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "hdr_duel", "开局", 98f, 38f, primary: false, fontSize: 14f, icon: CyberIcon.Swords))
						cb.RequestExit(true);
				}

				// Square Hamburger Menu Button (SVG Menu)
				using (var menuBtn = ui.Row("hdr_submenu").Size(40f, 38f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(s.SubmenuOpen ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
					.Border(1.5f, s.SubmenuOpen ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder)
					.Radius(6f).Interactive())
				{
					CyberIcons.Render(ui, "hdr_sub_ico", CyberIcon.Menu, 20f,
						s.SubmenuOpen ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
					if (menuBtn.Clicked())
					{
						s.BanlistDropdownOpen = false;
						s.SortDropdownOpen = false;
						s.SubmenuOpen = !s.SubmenuOpen;
					}
				}
			}
		}
	}

	private static void RenderCompStatBadge(EgoUi ui, string id, string tag, int value, EgoColor accent)
	{
		using (ui.Row(id).Gap(6f).Align(EgoAlign.Center))
		{
			using (ui.Row($"{id}_ic").Size(24f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba((byte)(accent.R / 4), (byte)(accent.G / 4), (byte)(accent.B / 4), 236))
				.Border(1.4f, accent).Chamfer(5f, 5f, 5f, 5f))
			{
				ui.Label($"{id}_it", tag).Bold().FontSize(11.5f).Color(accent);
			}
			ui.Label($"{id}_v", value.ToString()).Bold().FontSize(15f).Color(DeckEditorTheme.TextPrimary);
		}
	}

	private static void RenderChangeSideHeaderBar(EgoUi ui, DeckEditorState s, Callbacks cb, float width, float height, bool isCompact)
	{
		SideDeckChangeSession? sideSess = s.SideSession;
		SideChangeValidation val = s.SideValidation;
		int secLeft = Math.Max(0, (int)MathF.Ceiling(s.SideRemainingSeconds));
		string timerStr = $"{secLeft / 60:00}:{secLeft % 60:00}";
		float ratio = s.SideTotalSeconds > 0 ? Math.Clamp(s.SideRemainingSeconds / s.SideTotalSeconds, 0f, 1f) : 0f;
		EgoColor timerCol = secLeft <= 15 ? BorderDanger : (secLeft <= 30 ? BorderGold : DeckEditorTheme.LimeBright);

		using (ui.Row("cs_hdr")
			.Size(width, height).Pad(6f, 14f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(16, 20, 12, 246)).Grad(ui, EgoColor.FromRgba(8, 12, 20, 248), 90f)
			.Border(1.6f, BorderGold).Chamfer(10f, 10f, 10f, 10f))
		{
			using (ui.Row("cs_hdr_l").Gap(12f).Align(EgoAlign.Center))
			{
				int duelNo = sideSess?.DuelNumber ?? 2;
				using (ui.Row("cs_ttl_r").Gap(6f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "cs_ttl_ic", CyberIcon.Swords, 16f, BorderGold);
					string title = $"{cb.Tr("deck_editor.change_side_title", "Match 局间换副卡组").TrimStart('⚔', ' ')} · 第 {duelNo} 局";
					ui.Label("cs_ttl", title).Bold().FontSize(isCompact ? 14f : 16f).Color(BorderGold);
				}

				float barW = isCompact ? 92f : 156f;
				using (ui.Column("cs_tm_box").Width(barW).Gap(3f))
				{
					using (ui.Row("cs_tm_r").Gap(5f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "cs_tm_ic", CyberIcon.Clock, 13f, timerCol);
						ui.Label("cs_tm_txt", $"剩余 {timerStr}").Bold().FontSize(12.5f).Color(timerCol);
					}
					using (ui.Div("cs_tm_tr").Size(barW, 7f).Bg(DeckEditorTheme.BgBlackBtn).Radius(3f).Overflow(EgoOverflow.Hidden))
					{
						using (ui.Div("cs_tm_fl").Size(MathF.Max(2f, barW * ratio), 7f).Bg(timerCol).Radius(3f)) { }
					}
				}
			}

			using (ui.Row("cs_hdr_r").Gap(8f).Align(EgoAlign.Center))
			{
				bool canUndo = sideSess?.CanUndo ?? false;
				if (!isCompact)
				{
					if (DeckEditorTheme.RenderOvalPillButton(ui, "cs_undo", "撤销", 84f, 34f, borderOverride: canUndo ? DeckEditorTheme.SilverBorder : DeckEditorTheme.SilverBorderDim, fontSize: 13f, icon: CyberIcon.Undo2) && canUndo)
						cb.Undo();
					if (DeckEditorTheme.RenderOvalPillButton(ui, "cs_sort", "排序 [S]", 88f, 34f, fontSize: 13f))
						cb.SortDeck();
				}

				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cs_rst", "还原初始", 104f, 36f, danger: true, fontSize: 13f))
					cb.ResetSideChanges();

				string confirmLbl = val.IsValid ? "确认换备进入下一局" : "张数未平衡 (不可提交)";
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cs_ok", confirmLbl, isCompact ? 156f : 206f, 38f, primary: val.IsValid, danger: !val.IsValid, fontSize: 13.5f, icon: val.IsValid ? CyberIcon.Check : CyberIcon.TriangleAlert))
					cb.ConfirmSideChanges();
			}
		}
	}

	// =========================================================================
	// Desktop 3-Pane Split & Compact Mobile Body
	// =========================================================================

	private static void RenderDesktopThreePane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		float gap = 12f;
		float leftW = Math.Clamp(width * 0.228f, 304f, 376f);
		float rightW = Math.Clamp(width * 0.305f, 398f, 492f);
		float centerW = MathF.Max(390f, width - leftW - rightW - gap * 2f);

		using (ui.Row("dk_3pane").Size(width, height).Gap(gap).Align(EgoAlign.Stretch))
		{
			RenderInspectorPane(ui, host, s, cb, leftW, height);
			RenderDesktopDeckPane(ui, host, s, cb, centerW, height);

			if (s.IsChangeSideMode)
				RenderSideReferencePane(ui, host, s, cb, rightW, height);
			else
				RenderCatalogPane(ui, host, s, cb, rightW, height, isCompact: false);
		}
	}

	private static void RenderCompactBody(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		float tabH = 40f;
		float contentH = MathF.Max(140f, height - tabH - 6f);

		using (ui.Column("dk_mobile_col").Size(width, height).Gap(6f))
		{
			using (ui.Row("dk_mob_tabs").Size(width, tabH).Gap(6f).Align(EgoAlign.Center))
			{
				string deckTabLbl = $"牌组 ({s.Breakdown.MainTotal}/{s.Breakdown.ExtraTotal}/{s.Breakdown.SideTotal})";
				string catTabLbl = s.IsChangeSideMode
					? $"对手情报 ({s.OpponentExposedCards.Count})"
					: $"卡片列表 ({s.SearchResult.TotalCount})";

				if (DeckEditorTheme.RenderOvalPillButton(ui, "mtab_0", deckTabLbl, (width - 148f) * 0.5f, 36f, activeLime: s.MobileActiveTab == 0, fontSize: 13.5f))
					s.MobileActiveTab = 0;

				if (DeckEditorTheme.RenderOvalPillButton(ui, "mtab_1", catTabLbl, (width - 148f) * 0.5f, 36f, activeLime: s.MobileActiveTab == 1, fontSize: 13.5f))
					s.MobileActiveTab = 1;

				if (DeckEditorTheme.RenderOvalPillButton(ui, "m_sort", "排序", 64f, 34f, fontSize: 12.5f))
					cb.SortDeck();
				if (DeckEditorTheme.RenderOvalPillButton(ui, "m_undo", "撤销", 64f, 34f, fontSize: 12.5f))
					cb.Undo();
			}

			if (s.MobileActiveTab == 0)
				RenderMobileDeckPane(ui, host, s, cb, width, contentH);
			else if (s.IsChangeSideMode)
				RenderSideReferencePane(ui, host, s, cb, width, contentH);
			else
				RenderCatalogPane(ui, host, s, cb, width, contentH, isCompact: true);
		}
	}

	// =========================================================================
	// Left Pane: Master-Style Card Inspector (Matches Screenshot 6!)
	// =========================================================================

	private static void RenderInspectorPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("dk_insp")
			.Size(width, height).Pad(10f).Gap(8f)
			.Bg(DeckEditorTheme.BgSteelTop).Grad(ui, DeckEditorTheme.BgSteelBot, 90f)
			.Border(1.4f, DeckEditorTheme.SilverBorderDim).Chamfer(8f, 8f, 8f, 8f))
		{
			float innerW = width - 20f;
			bool hasRarityBar = cb.ToggleCardRarity is not null;
			float footerReserve = s.InspectedCardCode > 0
				? (s.IsChangeSideMode ? 48f : (hasRarityBar ? 198f : 148f))
				: 0f;
			float summaryH = MathF.Max(150f, height - 20f - footerReserve - (footerReserve > 0f ? 8f : 0f));

			RenderInspectorSummaryContent(ui, s, cb, innerW, summaryH, compactSheet: false, hostForScroll: host);

			// Bottom Master-Style Actions Stack (Matches Screenshot 6!)
			if (s.InspectedCardCode > 0)
			{
				if (s.IsChangeSideMode)
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_exp_cs", "高清卡图放大 [Space]", innerW, 40f, primary: false, fontSize: 13.5f, icon: CyberIcon.ZoomIn))
					{
						s.CardExpandDescScroll.ResetScroll();
						s.CardExpandOpen = true;
					}
				}
				else
				{
					int code = s.InspectedCardCode;
					int copies = s.Session?.CountEquivalentCopies(code) ?? 0;
					bool isBk = cb.IsCardBookmarked(code);
					bool isPickup = s.Session?.IsPickupCard(code) ?? false;
					bool canPickup = s.Session?.IsEditable ?? false;

					using (ui.Column("insp_acts_wrap").Width(innerW).Shrink(0f).Gap(7f))
					{
						// Row 1: "+1" and "-1" Oval Black Pills (EXACTLY like Screenshot 6!)
						float halfW = (innerW - 8f) * 0.5f;
						using (ui.Row("insp_pm_row").Width(innerW).Height(38f).Shrink(0f).Gap(8f).Align(EgoAlign.Center))
						{
							if (DeckEditorTheme.RenderOvalPillButton(ui, "ia_plus1", "+1", halfW, 36f, borderOverride: DeckEditorTheme.SilverBorder, fontSize: 14.5f, icon: CyberIcon.Plus))
								cb.AddCard(code, DeckZoneKind.Main, -1);

							bool hasInDeck = copies > 0;
							if (DeckEditorTheme.RenderOvalPillButton(ui, "ia_minus1", "-1", halfW, 36f, borderOverride: hasInDeck ? DeckEditorTheme.SilverBorder : DeckEditorTheme.SilverBorderDim, fontSize: 14.5f, icon: CyberIcon.Minus) && hasInDeck)
								RemoveOneCopyFromSession(s, cb, code);
						}

						// Row 2: [★] Bookmark Square + [设封面] + [相关卡片] (EXACTLY like Screenshot 6!)
						using (ui.Row("insp_mid_row").Width(innerW).Height(50f).Shrink(0f).Gap(7f).Align(EgoAlign.Center))
						{
							// Square Bookmark Toggle (Right-click assigns to specific Bookmark Lists!)
							using (var bkTile = ui.Row("ia_bk").Size(48f, 48f).Shrink(0f)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(isBk ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
								.Border(1.5f, isBk ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder)
								.Radius(7f).Interactive())
							{
								CyberIcons.Render(ui, "ia_bk_t", CyberIcon.Star, 22f,
									isBk ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
								EgoWidgetResult bkRes = bkTile.Result();
								if (host.IsRightClicked(bkRes))
								{
									s.BookmarkAssignCardCode = code;
									s.BookmarkAssignOpen = true;
								}
								else if (bkRes.Clicked)
								{
									cb.ToggleBookmark(code, null);
								}
							}

							float midBtnW = (innerW - 48f - 14f) * 0.5f;

							// Set Pickup Cover / Expand
							using (var pkTile = ui.Column("ia_pk").Size(midBtnW, 48f).Shrink(0f)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(3f)
								.Bg(isPickup ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
								.Border(1.4f, isPickup ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder)
								.Radius(7f).Interactive())
							{
								CyberIcons.Render(ui, "ia_pk_i", isPickup ? CyberIcon.Star : CyberIcon.Layers, 15f,
									isPickup ? DeckEditorTheme.LimeBright : DeckEditorTheme.CyanBright);
								ui.Label("ia_pk_t", canPickup ? (isPickup ? "封面卡" : "设为封面") : "高清大图")
									.Bold().FontSize(12f).Color(DeckEditorTheme.TextPrimary);
								if (pkTile.Clicked())
								{
									if (canPickup) cb.TogglePickupCard(code);
									else { s.CardExpandDescScroll.ResetScroll(); s.CardExpandOpen = true; }
								}
							}

							// Related Cards (triggers Right Pane Related Banner EXACTLY like Screenshot 6!)
							bool relOn = s.RelatedModeActive && s.RelatedAnchorCode == code;
							using (var relTile = ui.Column("ia_rel").Size(midBtnW, 48f).Shrink(0f)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(3f)
								.Bg(relOn ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
								.Border(1.4f, relOn ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder)
								.Radius(7f).Interactive())
							{
								CyberIcons.Render(ui, "ia_rel_i", CyberIcon.Compass, 15f,
									relOn ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
								ui.Label("ia_rel_t", "相关卡片").Bold().FontSize(12f)
									.Color(relOn ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
								if (relTile.Clicked())
								{
									if (relOn) cb.ExitRelatedCards();
									else cb.ShowRelatedCards(code);
								}
							}
						}

						// Row 3: "+ 副卡组" + "高清放大" Chamfered Utility Row
						using (ui.Row("insp_bot_row").Width(innerW).Height(38f).Shrink(0f).Gap(8f).Align(EgoAlign.Center))
						{
							if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_side", "加入副卡组", halfW, 36f, primary: false, fontSize: 13f, icon: CyberIcon.Plus))
								cb.AddCard(code, DeckZoneKind.Side, -1);

							if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_exp", "高清卡图", halfW, 36f, primary: false, fontSize: 13f, icon: CyberIcon.ZoomIn))
							{
								s.CardExpandDescScroll.ResetScroll();
								s.CardExpandOpen = true;
							}
						}

						// Row 4: 4-Pentagon Card Foil Rarity Toggle Bar (R / UR / GR / MR)
						if (cb.ToggleCardRarity is not null)
						{
							byte curRarity = (byte)(cb.ResolveCardRarity?.Invoke(code) ?? CardFoilRarity.Normal);
							CyberPrimitives.RaritySelectorBar(
								ui, "ia_rar_bar", curRarity, innerW,
								tier => cb.ToggleCardRarity(code, (CardFoilRarity)tier),
								orbSize: 42f);
						}
					}
				}
			}
		}
	}

	private static void RemoveOneCopyFromSession(DeckEditorState s, Callbacks cb, int code)
	{
		if (s.Session is null) return;
		int idx = s.Session.Main.LastIndexOf(code);
		if (idx >= 0) { cb.RemoveCard(DeckZoneKind.Main, idx); return; }
		idx = s.Session.Extra.LastIndexOf(code);
		if (idx >= 0) { cb.RemoveCard(DeckZoneKind.Extra, idx); return; }
		idx = s.Session.Side.LastIndexOf(code);
		if (idx >= 0) { cb.RemoveCard(DeckZoneKind.Side, idx); }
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
			using (ui.Column("insp_empty").Size(width, availHeight).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(10f))
			{
				ui.Label("ie_1", "悬停或点击卡片查看详情").Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);
				ui.Label("ie_2", "右键卡池：极速 +1 张\n右键卡组：极速移除\n中键 / 双击卡组：复制 +1 张\n点击卡图 / Space：高清放大")
					.FontSize(12.5f).Color(CyberTokens.TextMuted);
			}
			return;
		}

		ulong artTex = cb.RequestArtTexture(card.Id, card.Alias, card.Type, card.Attribute, true);
		int limit = s.Session?.GetCardLimit(card.Id) ?? 3;
		int ownedCopies = s.IsStoryOwnedPoolMode ? Math.Max(0, s.Session?.GetOwnedCopyCount(card.Id) ?? 0) : -1;
		int effectiveLimit = ownedCopies >= 0 ? Math.Min(limit, ownedCopies) : limit;
		int copiesInDeck = s.Session?.CountEquivalentCopies(card.Id) ?? 0;
		bool isMonster = card.HasType(CardType.Monster);
		bool isLink = card.HasType(CardType.Link);
		EraGender g = cb.ResolveMonsterGender(card.Id);
		IReadOnlyList<string> setNames = s.IsChangeSideMode ? [] : cb.ResolveSetcodes(card.Setcode);

		var model = new CyberCardDetailPanel.Model
		{
			CardCode = card.Id,
			Title = card.Name,
			CardType = card.Type,
			Attribute = card.Attribute,
			Race = card.Race,
			Level = card.Level & 0xFF,
			BaseLevel = card.Level & 0xFF,
			LinkMarker = card.LinkMarker,
			LScale = card.LScale,
			RScale = card.RScale,
			HasStats = isMonster,
			AtkDisplay = isMonster ? (card.Attack < 0 ? "?" : card.Attack.ToString()) : "",
			DefDisplay = isMonster && !isLink ? (card.Defense < 0 ? "?" : card.Defense.ToString()) : "",
			GenderLabel = isMonster ? g.ToDisplayName() : "",
			Description = card.Description,
			ArtTexId = artTex,
			ArtAspect = 0.69f,
			FoilRarity = (byte)(cb.ResolveCardRarity?.Invoke(card.Id) ?? CardFoilRarity.Normal),
			ShowDeckCopyBadge = true,
			CopiesInDeck = copiesInDeck,
			LimitCopies = effectiveLimit,
			FooterNote = ownedCopies >= 0
				? $"故事持有 ×{ownedCopies}  ·  已投入 {copiesInDeck}/{effectiveLimit}  ·  #{card.Id}"
				: $"已投入 {copiesInDeck} / 上限 {limit}  ·  #{card.Id}",
			ArchetypeTags = setNames.Count > 0 ? setNames : null,
		};

		Action? renderHistMini = compactSheet ? null : () =>
		{
			using (ui.Row("insp_hist_mini").Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				string histIdx = s.InspectHistory.Count > 0 ? $"{s.InspectHistoryIndex + 1}/{s.InspectHistory.Count}" : "0/0";
				ui.Label("ih_cnt", $"记录 {histIdx}").FontSize(11f).Color(CyberTokens.TextDim);

				using (ui.Row("ih_btns").Gap(4f))
				{
					if (CyberPrimitives.CompactIconButton(ui, "ih_prev", CyberIcon.ChevronLeft, 26f, 24f,
						borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f, enabled: s.CanHistoryBack))
						s.HistoryBack();

					if (CyberPrimitives.CompactIconButton(ui, "ih_next", CyberIcon.ChevronRight, 26f, 24f,
						borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f, enabled: s.CanHistoryForward))
						s.HistoryForward();
				}
			}
		};

		CyberCardDetailPanel.Interaction inter = CyberCardDetailPanel.Render(
			ui,
			"dk_insp",
			model,
			width: width,
			availHeight: availHeight,
			compactArt: compactSheet,
			hideHeader: false,
			renderStatsBottom: renderHistMini,
			hostForWheelScroll: hostForScroll,
			externalDescScroll: s.InspectorDescScroll,
			acceptGlobalWheel: !s.HasAnyModalOpen && !s.BanlistDropdownOpen);

		if (inter.ArtClicked)
		{
			s.CardExpandDescScroll.ResetScroll();
			s.CardExpandOpen = true;
		}
		if (!string.IsNullOrEmpty(inter.ClickedArchetype))
			cb.QuickSearchArchetype(inter.ClickedArchetype);
	}

	// =========================================================================
	// Center Pane (Desktop): Steel-Blue Container + Inner Deck Bar + Dynamic Zones (Screenshots 2 & 6!)
	// =========================================================================

	private static void RenderDesktopDeckPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("dk_center")
			.Size(width, height).Pad(10f, 12f).Gap(8f)
			.Bg(DeckEditorTheme.BgSteelTop).Grad(ui, DeckEditorTheme.BgSteelBot, 90f)
			.Border(1.4f, DeckEditorTheme.SilverBorderDim).Chamfer(8f, 8f, 8f, 8f))
		{
			float innerW = width - 24f;
			float topBarH = 40f;

			// Top Inner Deck Title & Quick Tools Bar (Matches Screenshot 2 & 6!)
			if (s.IsChangeSideMode)
			{
				RenderValidationBar(ui, s, innerW);
				topBarH = 38f;
			}
			else
			{
				RenderDeckInnerHeaderBar(ui, s, cb, innerW, topBarH);
			}

			// Optional compact Banlist Violation Alert Banner (only shown when invalid so valid decks stay super clean like Screenshot 2!)
			float warnH = 0f;
			if (!s.IsChangeSideMode && !s.Validation.IsValid)
			{
				warnH = 32f;
				string warnMsg = $"{s.Validation.Messages.FirstOrDefault() ?? "卡组不符合禁限规范"}{(s.Validation.Messages.Count > 1 ? $" (+{s.Validation.Messages.Count - 1}项)" : "")}";
				using (ui.Row("dk_val_warn").Size(innerW, 28f).Shrink(0f).Pad(2f, 10f).Gap(6f).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.DangerBg).Border(1.2f, DeckEditorTheme.Danger).Radius(5f))
				{
					CyberIcons.Render(ui, "dvw_ic", CyberIcon.TriangleAlert, 14f, EgoColor.FromHex("#FFE0D6"));
					ui.Label("dvw_t", warnMsg).Bold().FontSize(12.5f).Color(EgoColor.FromHex("#FFE0D6"));
				}
			}

			float availH = MathF.Max(220f, height - 20f - topBarH - warnH - 16f);
			float mainH = MathF.Floor(availH * 0.59f);
			float extraH = MathF.Floor((availH - mainH - 16f) * 0.5f);
			float sideH = MathF.Max(78f, availH - mainH - extraH - 16f);

			DeckBreakdownStats b = s.Breakdown;
			IReadOnlyList<int> mainList = s.IsChangeSideMode ? (s.SideSession?.Main ?? []) : (s.Session?.Main ?? []);
			IReadOnlyList<int> extraList = s.IsChangeSideMode ? (s.SideSession?.Extra ?? []) : (s.Session?.Extra ?? []);
			IReadOnlyList<int> sideList = s.IsChangeSideMode ? (s.SideSession?.Side ?? []) : (s.Session?.Side ?? []);

			string mainTitle = s.IsChangeSideMode && s.SideSession is not null
				? $"主牌组  {mainList.Count}/{s.SideSession.OriginalMain.Length}{FormatDeltaSuffix(s.SideValidation.MainDelta)}"
				: $"主牌组  {b.MainTotal}";
			string extraTitle = s.IsChangeSideMode && s.SideSession is not null
				? $"额外牌组  {extraList.Count}/{s.SideSession.OriginalExtra.Length}{FormatDeltaSuffix(s.SideValidation.ExtraDelta)}"
				: $"额外牌组  {b.ExtraTotal}";
			string sideTitle = s.IsChangeSideMode && s.SideSession is not null
				? $"副牌组  {sideList.Count}/{s.SideSession.OriginalSide.Length}{FormatDeltaSuffix(s.SideValidation.SideDelta)}"
				: $"副牌组  {b.SideTotal}";

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Main,
				dragZoneKind: DeckDragSourceKind.Main,
				title: mainTitle,
				subStats: $"怪 {b.MainMonsters} · 魔 {b.MainSpells} · 陷 {b.MainTraps}",
				accent: DeckEditorTheme.TextPrimary,
				cards: mainList,
				rows: 4,
				width: innerW,
				height: mainH,
				out s.Drag.MainZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Extra,
				dragZoneKind: DeckDragSourceKind.Extra,
				title: extraTitle,
				subStats: $"融 {b.ExtraFusion} · 同 {b.ExtraSynchro} · 超 {b.ExtraXyz} · 连 {b.ExtraLink}",
				accent: DeckEditorTheme.TextPrimary,
				cards: extraList,
				rows: 1,
				width: innerW,
				height: extraH,
				out s.Drag.ExtraZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Side,
				dragZoneKind: DeckDragSourceKind.Side,
				title: sideTitle,
				subStats: $"怪 {b.SideMonsters} · 魔 {b.SideSpells} · 陷 {b.SideTraps}",
				accent: DeckEditorTheme.Gold,
				cards: sideList,
				rows: 1,
				width: innerW,
				height: sideH,
				out s.Drag.SideZoneRect);
		}
	}

	private static void RenderDeckInnerHeaderBar(EgoUi ui, DeckEditorState s, Callbacks cb, float width, float height)
	{
		DeckEditSession? sess = s.Session;
		bool editable = sess?.IsEditable ?? false;
		bool canUndo = sess?.CanUndo ?? false;
		DeckCosmeticsCatalog? cosmetics = cb.GetCosmeticsCatalog();
		EgoColor caseCol = DeckEditorTheme.ResolveDeckCaseColor(cosmetics, sess?.DeckId ?? "", sess?.Metadata.CaseId ?? -1);

		using (ui.Row("dk_in_hdr").Size(width, height).Shrink(0f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			// Left: Mini Deck Case Icon + Clickable Deck Name (opens Rename/Group modal!)
			using (ui.Row("dih_l").Grow(1f).Gap(10f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
			{
				// Mini Deck Case badge (clickable to open Cosmetics!)
				using (var miniBox = ui.Row("dih_case").Size(26f, 34f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(caseCol).Grad(ui, EgoColor.FromRgba((byte)(caseCol.R / 3), (byte)(caseCol.G / 3), (byte)(caseCol.B / 3), 245), 135f)
					.Border(1.2f, EgoColor.White).Chamfer(4f, 4f, 3f, 3f).Interactive())
				{
					ui.Label("dih_cb", "◆").FontSize(9f).Color(EgoColor.White);
					if (miniBox.Clicked() && editable)
						cb.OpenCosmetics();
				}

				string nameDisplay = sess is null ? "未加载卡组" : $"{sess.DeckName}{(sess.IsDirty ? " *" : "")}{(!editable ? " [只读]" : "")}";
				using (var nameClk = ui.Row("dih_name_clk").Grow(1f).Height(32f).Pad(0f, 6f).Gap(6f)
					.Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(6, 12, 22, 110))
					.Border(1f, DeckEditorTheme.SilverBorderDim).Radius(4f).Interactive())
				{
					CyberIcons.Render(ui, "dih_pen", editable ? CyberIcon.Pencil : CyberIcon.Lock, 15f,
						editable ? DeckEditorTheme.TextPrimary : DeckEditorTheme.TextMuted);
					ui.Label("dih_nm", Truncate(nameDisplay, 26)).Bold().FontSize(15.5f)
						.Color(nameClk.Result().Hovered && editable ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);

					if (nameClk.Clicked())
					{
						if (editable && sess is not null)
						{
							s.RenameNameText = sess.DeckName;
							s.RenameGroupText = sess.Group;
							s.RequestFocusRename = true;
							s.RenameModalOpen = true;
						}
						else if (sess is not null)
						{
							cb.CloneCurrentToLocal();
						}
					}
				}
			}

			// Right: 3 Master-Style Black Silver-Bordered Pill Tools ("排序 [S]", Undo SVG, Trash SVG)
			using (ui.Row("dih_r").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
			{
				if (DeckEditorTheme.RenderOvalPillButton(ui, "dih_sort", "排序 [S]", 88f, 32f, fontSize: 13f))
					cb.SortDeck();

				if (CyberPrimitives.CompactIconButton(ui, "dih_undo", CyberIcon.Undo2, 42f, 32f,
					borderColor: canUndo ? DeckEditorTheme.SilverBorder : DeckEditorTheme.SilverBorderDim,
					iconColor: DeckEditorTheme.TextPrimary, iconSize: 16f, enabled: canUndo, radius: 16f))
					cb.Undo();

				if (CyberPrimitives.CompactIconButton(ui, "dih_clr", CyberIcon.Trash2, 42f, 32f,
					borderColor: DeckEditorTheme.SilverBorder,
					iconColor: DeckEditorTheme.TextPrimary, iconSize: 16f, radius: 16f))
					s.ClearConfirmOpen = true;
			}
		}
	}

	private static string FormatDeltaSuffix(int delta) => delta == 0 ? " ✓" : (delta > 0 ? $" (+{delta})" : $" ({delta})");

	private static void RenderValidationBar(EgoUi ui, DeckEditorState s, float width)
	{
		bool valid = s.IsChangeSideMode ? s.SideValidation.IsValid : s.Validation.IsValid;
		string msg = s.IsChangeSideMode
			? (string.IsNullOrWhiteSpace(s.SideValidation.Message) ? "右键卡片一键互换主/额外 ↔ 副卡组" : s.SideValidation.Message)
			: (valid
				? "符合禁限规范 · 拖拽排序 · 右键删 · 双击/中键复制"
				: (s.Validation.Messages.FirstOrDefault() ?? "卡组不符合规范"));

		EgoColor fg = valid ? DeckEditorTheme.LimeBright : EgoColor.FromHex("#FFE0D6");
		using (ui.Row("dk_val_bar").Size(width, 34f).Shrink(0f).Pad(4f, 10f).Gap(8f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(valid ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.DangerBg)
			.Border(1.3f, valid ? DeckEditorTheme.Lime : BorderDanger).Radius(6f))
		{
			CyberIcons.Render(ui, "dvb_ic", valid ? CyberIcon.Check : CyberIcon.TriangleAlert, 15f, fg);
			ui.Label("dvb_t", msg).Grow(1f).Bold().FontSize(13f).Color(fg);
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
		EgoColor zoneBorder = dragTargeting ? DeckEditorTheme.LimeBright : EgoColor.FromRgba(44, 82, 118, 120);

		using var zoneBox = ui.Column($"zone_{(int)zoneKind}")
			.Size(width, height).Pad(5f, 8f).Gap(4f)
			.Bg(dragTargeting ? DeckEditorTheme.LimeSelectedTint : EgoColor.FromRgba(6, 15, 28, 165))
			.Border(dragTargeting ? 2f : 1f, zoneBorder)
			.Radius(5f).CapturePointer();

		zoneRectOut = ui.GetLastRect(ui.Arena.Get(zoneBox.NodeIndex).Id);

		float innerW = width - 16f;
		float hdrH = 26f;
		float gridH = MathF.Max(46f, height - 14f - hdrH);

		// Clean Master-Style Zone Header Bar (dark subtle strip + bold title + count + compact breakdown)
		using (ui.Row($"zh_{(int)zoneKind}").Size(innerW, hdrH).Shrink(0f).Pad(0f, 6f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(26, 46, 70, 145)).Radius(3f))
		{
			ui.Label($"zh_t_{(int)zoneKind}", $"▤  {title}").Bold().FontSize(14f).Color(accent);
			ui.Label($"zh_s_{(int)zoneKind}", subStats).FontSize(12f).Color(TextMuted);
		}

		using (ui.Div($"zg_{(int)zoneKind}").Size(innerW, gridH).Overflow(EgoOverflow.Hidden))
		{
			if (cards.Count == 0)
			{
				using (ui.Row($"zg_e_{(int)zoneKind}").Size(innerW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					ui.Label($"zg_et_{(int)zoneKind}", "从右侧卡片列表右键或拖拽添加卡片").FontSize(12f).Color(DeckEditorTheme.TextDim);
				return;
			}

			int cols = Math.Max(10, (cards.Count + rows - 1) / rows);
			float rowGap = rows > 1 ? 3f : 0f;
			float maxCardH = (gridH - rowGap * (rows - 1)) / rows;
			float baseColGap = 3.5f;
			float maxCardWBy10 = (innerW - baseColGap * 9f) / 10f;
			float cardH = MathF.Min(maxCardH, maxCardWBy10 * 1.44f);
			float cardW = MathF.Max(28f, cardH / 1.44f);
			cardH = cardW * 1.44f;

			float stepX = cols <= 10
				? (cardW + baseColGap)
				: (cols > 1 ? (innerW - cardW) / (cols - 1) : cardW);
			float stepY = cardH + rowGap;

			Dictionary<int, int>? remainingDiffQuota = null;
			string diffBadgeLabel = "";
			if (s.IsChangeSideMode && s.SideDiff is not null)
			{
				IReadOnlyDictionary<int, int> srcMap = zoneKind switch
				{
					DeckZoneKind.Main => s.SideDiff.MainInExcessByCode,
					DeckZoneKind.Extra => s.SideDiff.ExtraInExcessByCode,
					_ => s.SideDiff.SideOutExcessByCode,
				};
				if (srcMap.Count > 0)
				{
					remainingDiffQuota = new Dictionary<int, int>(srcMap);
					diffBadgeLabel = zoneKind == DeckZoneKind.Side ? "OUT" : "+IN";
				}
			}

			var codeOrdinals = new Dictionary<int, int>(cards.Count);

			for (int i = 0; i < cards.Count; i++)
			{
				int code = cards[i];
				int ord = codeOrdinals.TryGetValue(code, out int prevOrd) ? prevOrd + 1 : 0;
				codeOrdinals[code] = ord;

				int r = i / cols;
				int c = i % cols;
				float targetX = c * stepX;
				float targetY = r * stepY;
				(float drawX, float drawY) = s.FlipAnimator.ResolvePosition(zoneKind, code, ord, targetX, targetY);

				NamedCard? card = cb.LookupCard(code);
				int cardType = card?.Type ?? 0;
				int attr = card?.Attribute ?? 0;
				int alias = card?.Alias ?? 0;
				string name = card?.Name ?? $"#{code}";
				ulong texId = cb.RequestArtTexture(code, alias, cardType, attr, false);
				int limit = s.IsChangeSideMode ? 3 : (s.Session?.GetCardLimit(code) ?? 3);

				string? badgeTag = null;
				if (remainingDiffQuota is not null && remainingDiffQuota.TryGetValue(code, out int qRem) && qRem > 0)
				{
					remainingDiffQuota[code] = qRem - 1;
					badgeTag = diffBadgeLabel;
				}
				else if (!s.IsChangeSideMode && (s.Session?.IsPickupCard(code) ?? false))
				{
					badgeTag = "★";
				}

				bool isGamepadFocused = s.FocusZone == (int)zoneKind && s.FocusIndex == i;

				using (ui.Key(i))
				using (var tile = ui.Div("dcard")
					.Position(EgoPosition.Absolute).Inset(drawY, drawX).Size(cardW, cardH)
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
						? DeckEditorTheme.LimeBright
						: (isGamepadFocused || hovered
							? DeckEditorTheme.LimeBright
							: (badgeTag == "+IN" ? BorderMint : (badgeTag == "OUT" ? BorderGold : DuelHudPrompts.GetCardFrameBorder(cardType))));

					RenderArtCardBox(
						ui, "dc_art", cardW, cardH, texId, fBg, fBorder, limit, -1, -1,
						borderW: hovered || isDropIndicator || isGamepadFocused || badgeTag is "+IN" or "OUT" ? 2.2f : 1f,
						overlayCard: card,
						cardInfoMode: s.CardInfoMode,
						topRightTag: badgeTag,
						foilRarity: (byte)(cb.ResolveCardRarity?.Invoke(code) ?? CardFoilRarity.Normal));

					if (hovered && host.LeftPressedThisFrame && !s.HasAnyModalOpen)
						s.Drag.BeginCandidate(dragZoneKind, i, code, name, cardType, texId, host.PointerPosCanvas);

					if (host.IsRightClicked(res) && !s.HasAnyModalOpen)
					{
						if (s.IsChangeSideMode) cb.QuickSwapSideCard(zoneKind, i);
						else cb.RemoveCard(zoneKind, i);
					}
					else if (!s.IsChangeSideMode && (host.IsMiddleClicked(res) || host.IsDoubleClicked(res)) && !s.HasAnyModalOpen)
					{
						cb.DuplicateCard(zoneKind, i);
					}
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
			.Bg(DeckEditorTheme.BgSteelTop).Grad(ui, DeckEditorTheme.BgSteelBot, 90f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim).Chamfer(8f, 8f, 8f, 8f))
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

					IReadOnlyList<int> mMain = s.IsChangeSideMode ? (s.SideSession?.Main ?? []) : (s.Session?.Main ?? []);
					IReadOnlyList<int> mExtra = s.IsChangeSideMode ? (s.SideSession?.Extra ?? []) : (s.Session?.Extra ?? []);
					IReadOnlyList<int> mSide = s.IsChangeSideMode ? (s.SideSession?.Side ?? []) : (s.Session?.Side ?? []);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Main, $"主牌组  {mMain.Count}", DeckEditorTheme.CyanBright, mMain, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Extra, $"额外牌组  {mExtra.Count}", DeckEditorTheme.Violet, mExtra, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Side, $"副牌组  {mSide.Count}", DeckEditorTheme.Gold, mSide, cardW, cardH, gap, cw);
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
						cardInfoMode: s.CardInfoMode,
						foilRarity: (byte)(cb.ResolveCardRarity?.Invoke(code) ?? CardFoilRarity.Normal));
					if (tile.Clicked())
					{
						if (s.IsChangeSideMode)
						{
							s.InspectCard(code);
							cb.QuickSwapSideCard(zone, i);
						}
						else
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
	}

	// =========================================================================
	// Right Pane (ChangeSide Mode): Opponent Revealed Cards + Live +IN/OUT Diff
	// =========================================================================

	private static void RenderSideReferencePane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height)
	{
		using (ui.Column("cs_ref_pane")
			.Size(width, height).Pad(10f).Gap(8f)
			.Bg(DeckEditorTheme.BgSteelTop).Grad(ui, DeckEditorTheme.BgSteelBot, 90f)
			.Border(1.4f, BorderGold).Chamfer(8f, 8f, 8f, 8f).CapturePointer())
		{
			float innerW = width - 20f;
			SideChangeDiffSummary? diff = s.SideDiff;
			int inCnt = diff?.SidedInToMainOrExtra.Count ?? 0;
			int outCnt = diff?.SidedOutToSide.Count ?? 0;

			using (ui.Column("cs_diff_box").Width(innerW).Shrink(0f).Pad(8f, 10f).Gap(5f)
				.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.Lime).Radius(6f))
			{
				ui.Label("cs_diff_hdr", $"⇄ 换备变更（换入 +IN {inCnt}  /  换出 OUT {outCnt}）").Bold().FontSize(13.5f).Color(DeckEditorTheme.LimeBright);
				if (inCnt == 0 && outCnt == 0)
				{
					ui.Label("cs_diff_none", "右键点击中栏任意卡片即可在 主/额外 ↔ 副卡组 间极速互换。").FontSize(12.5f).Color(TextMuted);
				}
				else
				{
					if (inCnt > 0 && diff is not null)
					{
						using (ui.Row("cs_in_row").Width(innerW - 20f).Wrap().Gap(4f))
						{
							for (int i = 0; i < diff.SidedInToMainOrExtra.Count; i++)
							{
								int c = diff.SidedInToMainOrExtra[i];
								string nm = cb.LookupCard(c)?.Name ?? $"#{c}";
								using (ui.Key(i))
								{
									if (ui.Button("csin", $"+IN {Truncate(nm, 8)}").Height(24f).Pad(4f).Bold().FontSize(11.5f)
										.Bg(DeckEditorTheme.LimeSelectedTint).Border(1f, DeckEditorTheme.Lime).Color(DeckEditorTheme.LimeBright).Radius(4f).Clicked())
										s.InspectCard(c);
								}
							}
						}
					}
					if (outCnt > 0 && diff is not null)
					{
						using (ui.Row("cs_out_row").Width(innerW - 20f).Wrap().Gap(4f))
						{
							for (int i = 0; i < diff.SidedOutToSide.Count; i++)
							{
								int c = diff.SidedOutToSide[i];
								string nm = cb.LookupCard(c)?.Name ?? $"#{c}";
								using (ui.Key(i))
								{
									if (ui.Button("csout", $"OUT {Truncate(nm, 8)}").Height(24f).Pad(4f).Bold().FontSize(11.5f)
										.Bg(EgoColor.FromRgba(64, 42, 12, 236)).Border(1f, BorderGold).Color(BorderGold).Radius(4f).Clicked())
										s.InspectCard(c);
								}
							}
						}
					}
				}
			}

			using (ui.Row("cs_opp_hr").Gap(6f).Align(EgoAlign.Center))
			{
				CyberIcons.Render(ui, "cs_opp_ic", CyberIcon.Eye, 16f, BorderGold);
				ui.Label("cs_opp_hdr", $"上局对手亮出卡牌情报 ({s.OpponentExposedCards.Count})")
					.Bold().FontSize(14f).Color(BorderGold);
			}

			float listH = MathF.Max(140f, height - 180f);
			if (s.OpponentExposedCards.Count == 0)
			{
				using (ui.Column("cs_opp_empty").Size(innerW, listH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Pad(14f))
					ui.Label("cs_oe_t", "上一局对手未亮出任何公开卡片。\n可结合经验调整先/后攻副卡组针对牌。").Width(innerW - 28f).FontSize(13f).Color(TextMuted);
			}
			else
			{
				EgoClampedScroll.Render(ui, host, "cs_ref_sc", s.SideRefScroll, innerW, listH, (u, cw) =>
				{
					int cols = cw >= 420f ? 4 : 3;
					float gap = 7f;
					float tileW = MathF.Floor((cw - gap * (cols - 1)) / cols);
					float artH = MathF.Floor(tileW * 1.44f);

					using (u.Row("cs_ref_grid").Width(cw).Shrink(0f).Wrap().Gap(gap))
					{
						for (int i = 0; i < s.OpponentExposedCards.Count; i++)
						{
							(int code, string note) = s.OpponentExposedCards[i];
							NamedCard? card = cb.LookupCard(code);
							int ct = card?.Type ?? 0;
							ulong tex = cb.RequestArtTexture(code, card?.Alias ?? 0, ct, card?.Attribute ?? 0, false);

							using (u.Key(i))
							using (var tile = u.Column("csr_t").Size(tileW, artH + 22f).Shrink(0f).Gap(2f).Interactive())
							{
								if (tile.Result().Hovered || tile.Clicked())
									s.InspectCard(code);
								RenderArtCardBox(
									u, "csr_art", tileW, artH, tex,
									DuelHudPrompts.GetCardFrameBg(ct),
									tile.Result().Hovered ? DeckEditorTheme.LimeBright : DuelHudPrompts.GetCardFrameBorder(ct),
									3, -1, -1,
									borderW: tile.Result().Hovered ? 2f : 1.2f,
									overlayCard: card,
									cardInfoMode: s.CardInfoMode,
									topRightTag: string.IsNullOrWhiteSpace(note) ? null : Truncate(note, 3));
								u.Label("csr_nm", Truncate(card?.Name ?? $"#{code}", 8)).Width(tileW).Height(18f).Shrink(0f).Bold().FontSize(11.5f).Color(EgoColor.White);
							}
						}
					}
				});
			}
		}
	}

	// =========================================================================
	// Right Pane: Acid-Lime Chamfered Folder Tabs + 3 Oval Pills + Related Banner + Grid (Screenshots 2 & 6!)
	// =========================================================================

	private static void RenderCatalogPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, Callbacks cb, float width, float height, bool isCompact)
	{
		bool dragDeleting = s.Drag.IsDragging && s.Drag.SourceKind != DeckDragSourceKind.Catalog && s.Drag.HoveredTargetKind == DeckDragSourceKind.Catalog;

		using var catOuter = ui.Column("dk_catalog_wrap").Size(width, height).Gap(0f).CapturePointer();
		s.Drag.CatalogZoneRect = ui.GetLastRect(ui.Arena.Get(catOuter.NodeIndex).Id);

		// Top Row: 3 Master-Style Chamfered Folder Tabs (Active = Solid Acid-Lime Gradient + Black Bold Text!)
		int totalBookmarks = 0;
		for (int bi = 0; bi < s.BookmarkLists.Count; bi++)
		{
			if (string.Equals(s.BookmarkLists[bi].Name, s.ActiveBookmarkListName, StringComparison.OrdinalIgnoreCase))
				totalBookmarks = s.BookmarkLists[bi].Count;
		}

		float tabH = 38f;
		using (ui.Row("cat_tabs").Size(width, tabH).Shrink(0f).Gap(4f).Align(EgoAlign.End))
		{
			void FolderTab(int idx, CyberIcon tabIcon, string label, float grow)
			{
				bool active = s.CatalogTab == idx;
				using var tbtn = ui.Row($"ctab_{idx}").Grow(grow).Height(active ? tabH : tabH - 3f).Gap(5f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(active ? DeckEditorTheme.LimeBright : DeckEditorTheme.BgTabInactive)
					.Border(active ? 1.4f : 1f, active ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
					.Chamfer(10f, 10f, 0f, 0f).Interactive();

				if (active)
					tbtn.Grad(ui, DeckEditorTheme.LimeDark, 90f);
				else if (tbtn.Result().Hovered)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(tbtn.NodeIndex).Style;
					st.Background = EgoColor.FromRgba(36, 58, 86, 246);
				}

				EgoColor fg = active ? DeckEditorTheme.LimeTextDark : DeckEditorTheme.TextPrimary;
				CyberIcons.Render(ui, $"ctab_i_{idx}", tabIcon, 14f, fg);
				ui.Label($"ctab_t_{idx}", label).Bold().FontSize(14f).Color(fg);

				if (tbtn.Clicked())
					cb.SwitchCatalogTab(idx);
			}

			FolderTab(0, CyberIcon.Layers, "卡片列表", 1.55f);
			FolderTab(1, CyberIcon.Star, $"收藏({totalBookmarks})", 1f);
			FolderTab(2, CyberIcon.Clock, $"历史({s.CardHistoryMru.Count})", 1f);
		}

		// Signature 2.5px Bright Acid-Lime Horizontal Divider Directly Below Folder Tabs (Screenshots 2 & 6!)
		using (ui.Div("cat_lime_rule").Size(width, 2.5f).Shrink(0f)
			.Bg(DeckEditorTheme.LimeBright).Shadow(0f, 0f, 8f, DeckEditorTheme.LimeGlow))
		{ }

		// Main Dark Steel Catalog Body
		float bodyH = MathF.Max(140f, height - tabH - 2.5f);
		using (ui.Column("dk_catalog")
			.Size(width, bodyH).Pad(8f, 10f).Gap(7f)
			.Bg(dragDeleting ? DeckEditorTheme.DangerBg : DeckEditorTheme.BgSteelTop)
			.Grad(ui, dragDeleting ? EgoColor.FromRgba(44, 10, 14, 248) : DeckEditorTheme.BgSteelBot, 90f)
			.Border(dragDeleting ? 2f : 1.2f, dragDeleting ? BorderDanger : DeckEditorTheme.SilverBorderDim))
		{
			float innerW = width - 20f;
			float usedHeaderH = 16f;

			// Row 1: Recessed Search Box + Signature Bright Acid-Lime Oval Toggle Pill (Screenshot 2 & 6!)
			using (ui.Row("cat_search_row").Size(innerW, 38f).Shrink(0f).Gap(8f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("cat_search_slot").Grow(1f).Height(36f)
					.Bg(DeckEditorTheme.BgInputDark)
					.Border(1.2f, DeckEditorTheme.SilverBorderDim).Radius(5f))
				{
					s.SearchBoxRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}

				// Signature Acid-Lime Pill on Right of Search Box (Toggles Related Cards for Inspected Card!)
				bool canRelated = s.InspectedCardCode > 0;
				string greenPillLbl = s.RelatedModeActive ? "退关联" : "关联";
				if (DeckEditorTheme.RenderOvalPillButton(
					ui, "cat_lime_tog", greenPillLbl, 84f, 36f,
					activeLime: s.RelatedModeActive || canRelated,
					fontSize: 13f,
					icon: s.RelatedModeActive ? CyberIcon.X : CyberIcon.Compass))
				{
					if (s.RelatedModeActive) cb.ExitRelatedCards();
					else if (canRelated) cb.ShowRelatedCards(s.InspectedCardCode);
				}
			}
			usedHeaderH += 45f;

			// Row 2: 3 Signature Black Silver-Bordered Oval Pill Action Buttons: [筛选] [排序] [重置]
			if (s.CatalogTab != 2)
			{
				int activeFilters = s.Query.CountActiveStructuredFilters();
				float pillW = (innerW - 14f) / 3f;
				using (ui.Row("cat_3pills").Size(innerW, 36f).Shrink(0f).Gap(7f).Align(EgoAlign.Center))
				{
					string fltLbl = activeFilters > 0 ? $"筛选({activeFilters})" : "筛选";
					if (DeckEditorTheme.RenderOvalPillButton(
						ui, "cat_flt_btn", fltLbl, pillW, 34f,
						activeLime: s.FilterDrawerOpen,
						borderOverride: activeFilters > 0 ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorder,
						fontSize: 13f,
						icon: CyberIcon.Filter))
					{
						s.BanlistDropdownOpen = false;
						s.SortDropdownOpen = false;
						s.SubmenuOpen = false;
						s.FilterDrawerOpen = !s.FilterDrawerOpen;
					}

					EgoLeafHandle sortDummy = ui.Label("sort_anch_sp", "").Size(0f, 0f);
					_ = sortDummy;
					if (DeckEditorTheme.RenderOvalPillButton(
						ui, "cat_sort_btn", Truncate(DeckEditorModals.GetShortSortLabel(s.Query.SortMode), 6), pillW, 34f,
						activeLime: s.SortDropdownOpen,
						fontSize: 13f,
						icon: CyberIcon.ArrowUpDown))
					{
						s.BanlistDropdownOpen = false;
						s.SubmenuOpen = false;
						s.SortDropdownOpen = !s.SortDropdownOpen;
					}

					bool hasAny = s.Query.HasAnyStructuredFilter || !string.IsNullOrWhiteSpace(s.SearchText) || s.RelatedModeActive;
					if (DeckEditorTheme.RenderOvalPillButton(
						ui, "cat_rst", "重置", pillW, 34f,
						borderOverride: hasAny ? DeckEditorTheme.Danger : DeckEditorTheme.SilverBorder,
						fontSize: 13f,
						icon: CyberIcon.Trash2))
					{
						if (s.RelatedModeActive) cb.ExitRelatedCards();
						cb.ResetAllFilters();
					}
				}
				usedHeaderH += 43f;
			}
			else
			{
				using (ui.Row("cat_hist_bar").Size(innerW, 32f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("chb_l", $"最近浏览 / 操作记录：{s.CardHistoryMru.Count} 张").FontSize(12.5f).Color(TextMuted);
					if (s.CardHistoryMru.Count > 0 && DeckEditorTheme.RenderOvalPillButton(ui, "cat_clr_hist", "清空历史", 98f, 28f, borderOverride: BorderDanger, fontSize: 12f, icon: CyberIcon.Trash2))
					{
						s.CardHistoryMru.Clear();
						s.CatalogScroll.ResetScroll();
					}
				}
				usedHeaderH += 39f;
			}

			// Related Cards Banner (EXACTLY like Screenshot 6: Mini Card Art + "“卡名” 的相关卡片" + Circular ^ Close Button!)
			if (s.RelatedModeActive)
			{
				NamedCard? anchor = s.RelatedAnchorCode > 0 ? cb.LookupCard(s.RelatedAnchorCode) : null;
				ulong anchorTex = anchor is not null
					? cb.RequestArtTexture(anchor.Id, anchor.Alias, anchor.Type, anchor.Attribute, false)
					: 0UL;

				using (ui.Row("rel_banner").Size(innerW, 42f).Shrink(0f).Pad(4f, 8f).Gap(8f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(8, 16, 26, 236))
					.Border(1.2f, DeckEditorTheme.CyanHairline).Radius(5f))
				{
					using (ui.Row("rel_bl").Grow(1f).Gap(8f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
					{
						RenderArtCardBox(
							ui, "rel_mini_a", 22f, 32f, anchorTex,
							DuelHudPrompts.GetCardFrameBg(anchor?.Type ?? 0),
							DeckEditorTheme.SilverBorder, 3, -1, -1, borderW: 1f);

						ui.Label("rel_ttl", $"“{Truncate(s.RelatedAnchorName, 12)}” 的相关卡片 ({s.RelatedEntries.Count})")
							.Bold().FontSize(13.5f).Color(DeckEditorTheme.TextPrimary);
					}

					using (var closeRel = ui.Row("rel_exit").Size(28f, 28f).Shrink(0f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(DeckEditorTheme.BgBlackBtn).Border(1.3f, DeckEditorTheme.SilverBorder).Radius(14f).Interactive())
					{
						CyberIcons.Render(ui, "rel_ex_g", CyberIcon.ChevronUp, 15f, DeckEditorTheme.TextPrimary);
						if (closeRel.Clicked())
							cb.ExitRelatedCards();
					}
				}
				usedHeaderH += 49f;
			}
			else
			{
				// Bookmark list selector & creator sub-bar (only on Bookmarks tab)
				if (s.CatalogTab == 1)
				{
					using (ui.Row("bk_lists_row").Width(innerW).Height(28f).Shrink(0f).Gap(5f).Overflow(EgoOverflow.Hidden).Align(EgoAlign.Center))
					{
						for (int i = 0; i < s.BookmarkLists.Count; i++)
						{
							(string listName, int cnt) = s.BookmarkLists[i];
							bool sel = string.Equals(listName, s.ActiveBookmarkListName, StringComparison.OrdinalIgnoreCase);
							if (ui.Button($"bkl_{i}", $"{Truncate(listName, 8)}({cnt})").Height(26f).Pad(5f).Bold().FontSize(11.5f)
								.Bg(sel ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
								.Border(1.2f, sel ? DeckEditorTheme.Lime : DeckEditorTheme.SilverBorderDim)
								.Color(sel ? DeckEditorTheme.LimeBright : TextMuted).Radius(13f).Clicked())
								cb.SelectBookmarkList(listName);
						}
					}
					usedHeaderH += 35f;

					using (ui.Row("bk_new_row").Size(innerW, 32f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var bslot = ui.Div("bk_new_slot").Grow(1f).Height(30f)
							.Bg(DeckEditorTheme.BgInputDark).Border(1.1f, DeckEditorTheme.SilverBorderDim).Radius(5f))
						{
							s.NewBookmarkListRect = ui.GetLastRect(ui.Arena.Get(bslot.NodeIndex).Id);
						}
						if (DeckEditorTheme.RenderOvalPillButton(ui, "bk_new_btn", "+新建", 64f, 30f, borderOverride: DeckEditorTheme.Lime, fontSize: 12f))
						{
							cb.CreateBookmarkList(s.NewBookmarkListText, 0);
							s.NewBookmarkListText = "";
						}
						if (s.BookmarkLists.Count > 1 && DeckEditorTheme.RenderOvalPillButton(ui, "bk_del_btn", "删表", 58f, 30f, borderOverride: BorderDanger, fontSize: 12f))
							cb.DeleteBookmarkList(s.ActiveBookmarkListName);
					}
					usedHeaderH += 39f;
				}

				// Active Filter Chips (only shown when filters are active!)
				if (s.CatalogTab != 2 && s.Query.HasAnyStructuredFilter)
				{
					RenderActiveFilterChips(ui, s, cb, innerW);
					usedHeaderH += 34f;
				}
			}

			// Drag-to-delete banner or compact count strip
			if (dragDeleting)
			{
				using (ui.Row("cat_del_bar").Size(innerW, 28f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.DangerBg).Border(1.2f, BorderDanger).Radius(4f))
				{
					ui.Label("cat_del_t", "松开鼠标即可从卡组移除该卡 ✕").Bold().FontSize(12.5f).Color(EgoColor.White);
				}
				usedHeaderH += 35f;
			}

			// Virtualized Card Grid (4-5 columns, crisp Master-style cards + yellow usage dots beneath!)
			float gridH = MathF.Max(120f, bodyH - usedHeaderH - 4f);
			int cols = isCompact ? (innerW >= 540f ? 4 : 3) : (innerW >= 440f ? 5 : 4);
			float colGap = 6f;
			float rowGap = 7f;
			float approxCellW = (innerW - 12f - colGap * (cols - 1)) / cols;
			float cellH = MathF.Floor(approxCellW * 1.44f + 22f);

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
					? "未发现直接关联卡片。"
					: (s.CatalogTab == 1
						? "当前收藏夹为空。\n点击左侧详情「☆」可一键收藏。"
						: (s.CatalogTab == 2
							? "暂无历史记录。"
							: "没有符合条件的卡片，请点击「重置」清空筛选。"));
				using (ui.Column("cat_empty_box").Size(innerW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Pad(16f))
					ui.Label("cat_empty_lbl", emptyMsg).Width(innerW - 32f).FontSize(13.5f).Color(TextMuted);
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
					float artH = MathF.Max(46f, ch - 20f);

					using var tile = u.Column("cc_tile")
						.Size(cw, ch).Shrink(0f).Gap(2f).Align(EgoAlign.Center).Interactive();

					EgoWidgetResult res = tile.Result();
					bool hovered = res.Hovered;
					if (hovered)
						s.InspectCard(code);

					EgoColor fBg = DuelHudPrompts.GetCardFrameBg(card.Type);
					EgoColor fBorder = hovered ? DeckEditorTheme.LimeBright : DuelHudPrompts.GetCardFrameBorder(card.Type);

					RenderArtCardBox(
						u, "cc_art", cw, artH, texId, fBg, fBorder, limit, copies, limit,
						borderW: hovered ? 2.2f : 1.1f,
						overlayCard: card,
						cardInfoMode: s.CardInfoMode,
						topRightTag: topRightTag,
						foilRarity: (byte)(cb.ResolveCardRarity?.Invoke(code) ?? CardFoilRarity.Normal));

					// Bottom Master-Style Usage Dots OR Crisp Short Name (matches Screenshot 6's golden-yellow dots beneath cards!)
					if (copies > 0)
					{
						EgoColor dotCol = copies > limit ? BorderDanger : (copies == limit ? DeckEditorTheme.Gold : DeckEditorTheme.LimeBright);
						string dots = copies >= 3 ? "● ● ●" : (copies == 2 ? "● ●" : "●");
						u.Label("cc_dots", dots).Height(18f).Shrink(0f).Bold().FontSize(11f).Color(dotCol);
					}
					else
					{
						u.Label("cc_nm", Truncate(card.Name, 7)).Width(cw).Height(18f).Shrink(0f).FontSize(11f)
							.Color(hovered ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted);
					}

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
	}

	private static void RenderActiveFilterChips(EgoUi ui, DeckEditorState s, Callbacks cb, float width)
	{
		CardSearchQuery q = s.Query;
		using (ui.Row("act_chips").Width(width).Height(28f).Shrink(0f).Gap(5f).Overflow(EgoOverflow.Hidden).Align(EgoAlign.Center))
		{
			void Chip(string id, string lbl, Action onRemove)
			{
				if (ui.Button(id, $"{lbl} ×").Height(26f).Pad(5f).Bold().FontSize(11.5f)
					.Bg(DeckEditorTheme.LimeSelectedTint).Border(1.1f, DeckEditorTheme.Lime)
					.Color(DeckEditorTheme.LimeBright).Radius(13f).Clicked())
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
	// Reusable Card Thumbnail Tile + Banlist Badge + Usage Counter Strip + CardInfoType Overlay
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
		float borderW = 1.1f,
		NamedCard? overlayCard = null,
		int cardInfoMode = 0,
		string? topRightTag = null,
		byte foilRarity = 0)
	{
		EgoColor effectiveBorder = foilRarity > 0 && borderW < 1.5f
			? CyberPrimitives.ResolveRarityStyle(foilRarity).Rim
			: frameBorder;
		using (ui.Div(id).Size(w, h).Shrink(0f).Bg(frameBg).Border(foilRarity > 0 ? MathF.Max(borderW, 1.4f) : borderW, effectiveBorder).Radius(3f).Overflow(EgoOverflow.Hidden))
		{
			if (texId != 0UL)
			{
				ui.Image("img", texId).Size(w, h).Foil(foilRarity, frameBorder);
			}
			else
			{
				using (ui.Div("ph").Position(EgoPosition.Absolute).Inset(4f, 4f).Size(MathF.Max(8f, w - 8f), MathF.Max(8f, h - 8f))
					.Bg(EgoColor.FromRgba(frameBorder.R, frameBorder.G, frameBorder.B, 34)).Radius(2f))
				{ }
			}

			// Top-Left Banlist Limit Circle (Matches Screenshot 2's red-ring (1)/(2)/⊘ badge!)
			if (banlistLimit is >= 0 and <= 2)
			{
				string badgeTxt = banlistLimit == 0 ? "⊘" : banlistLimit.ToString();
				EgoColor badgeRim = banlistLimit == 0 ? EgoColor.FromHex("#FF3B47") : (banlistLimit == 1 ? EgoColor.FromHex("#FF5232") : EgoColor.FromHex("#FFA828"));
				float bsz = Math.Clamp(w * 0.30f, 18f, 24f);
				using (ui.Row("bl_b").Position(EgoPosition.Absolute).Inset(2f, 2f).Size(bsz, bsz)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(12, 10, 14, 240)).Border(1.8f, badgeRim).Radius(bsz * 0.5f))
				{
					ui.Label("bl_t", badgeTxt).Bold().FontSize(MathF.Max(11f, bsz * 0.58f)).Color(EgoColor.FromHex("#FFE066"));
				}
			}

			// Top-Right micro tag (Related reason, Pickup ★, or ChangeSide +IN / OUT)
			if (!string.IsNullOrEmpty(topRightTag) && w >= 38f)
			{
				bool isStar = topRightTag == "★";
				bool isSideIn = topRightTag == "+IN";
				bool isSideOut = topRightTag == "OUT";
				float tw = isStar ? 18f : Math.Clamp(topRightTag.Length * 9.5f + 10f, 26f, w - 6f);
				EgoColor tagBg = isSideIn
					? EgoColor.FromRgba(14, 118, 80, 244)
					: (isSideOut ? EgoColor.FromRgba(165, 104, 14, 244)
						: (isStar ? EgoColor.FromRgba(168, 122, 12, 242) : EgoColor.FromRgba(8, 22, 38, 238)));
				EgoColor tagBorder = isSideIn ? DeckEditorTheme.LimeBright : (isSideOut || isStar ? BorderGold : DeckEditorTheme.CyanRule);
				using (ui.Row("tr_b").Position(EgoPosition.Absolute).Inset(2f, MathF.Max(2f, w - tw - 2f)).Size(tw, 17f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(tagBg).Border(1f, tagBorder).Radius(3f))
				{
					ui.Label("tr_t", topRightTag).Bold().FontSize(10f).Color(EgoColor.White);
				}
			}

			// CardInfoType Overlay (Mode 1 = Detail Attr+Lv/Rk/Link, Mode 2 = Pool OT)
			if (cardInfoMode > 0 && overlayCard is not null && w >= 44f)
			{
				(string ovTxt, EgoColor ovCol) = FormatCardOverlayBadge(overlayCard, cardInfoMode);
				if (ovTxt.Length > 0)
				{
					float ovY = copiesInDeck >= 0 ? MathF.Max(2f, h - 36f) : MathF.Max(2f, h - 19f);
					float ovW = MathF.Min(w - 4f, MathF.Max(32f, ovTxt.Length * 9f + 8f));
					using (ui.Row("ov_b").Position(EgoPosition.Absolute).Inset(ovY, 2f).Size(ovW, 17f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(6, 10, 18, 232)).Border(1f, ovCol).Radius(3f))
					{
						ui.Label("ov_t", ovTxt).Bold().FontSize(10f).Color(ovCol);
					}
				}
			}

			// Bottom Dark Translucent Usage Count Strip (Matches Screenshot 2 & 6 bottom-right count on catalog cards!)
			if (copiesInDeck >= 0 && w >= 42f)
			{
				EgoColor cntCol = copiesInDeck > maxLimitForPips
					? BorderDanger
					: (copiesInDeck > 0 ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted);
				using (ui.Row("cnt_bar").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, h - 16f), 0f)
					.Size(w, 16f).Pad(0f, 4f).Justify(EgoJustify.End).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(5, 8, 14, 188)))
				{
					ui.Label("cnt_t", copiesInDeck.ToString()).Bold().FontSize(11f).Color(cntCol);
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
		EgoColor border = deleting ? BorderDanger : DeckEditorTheme.LimeBright;

		using (ui.Column("drag_ghost")
			.Position(EgoPosition.Fixed).Inset(gy, gx).Size(gw, gh + 20f).Gap(2f).ZIndex(96))
		{
			RenderArtCardBox(ui, "dg_art", gw, gh, s.Drag.TextureId, DuelHudPrompts.GetCardFrameBg(s.Drag.CardType), border, 3, -1, -1, borderW: 2.4f);
			if (deleting)
			{
				using (ui.Row("dg_del").Width(gw).Height(18f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.DangerBg).Border(1f, BorderDanger).Radius(4f))
					ui.Label("dg_dt", "松开移除").Bold().FontSize(10.5f).Color(EgoColor.White);
			}
		}
	}

	private static void RenderToast(EgoUi ui, DeckEditorState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = Math.Clamp(s.ToastText.Length * 13f + 48f, 220f, MathF.Min(640f, vpW - 40f));
		using (ui.Row("dk_toast")
			.Position(EgoPosition.Fixed).Inset(vpH - 64f - s.SafeBottom, (vpW - w) * 0.5f)
			.Size(w, 38f).Pad(6f, 16f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(98)
			.Bg(s.ToastIsError ? DeckEditorTheme.DangerBg : DeckEditorTheme.BgBlackBtn)
			.Border(1.6f, s.ToastIsError ? BorderDanger : DeckEditorTheme.LimeBright)
			.Chamfer(10f, 4f, 10f, 4f)
			.Shadow(0f, 6f, 18f, s.ToastIsError ? EgoColor.FromRgba(240, 98, 86, 110) : DeckEditorTheme.LimeGlow))
		{
			ui.Label("dkt_t", s.ToastText).Bold().FontSize(13.5f)
				.Color(s.ToastIsError ? EgoColor.FromHex("#FFD6CC") : DeckEditorTheme.LimeBright);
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

	internal static string FormatMasterRaceBracket(NamedCard c)
	{
		if (c.HasType(CardType.Spell))
		{
			string sub = c.HasType(CardType.QuickPlay) ? "速攻魔法"
				: c.HasType(CardType.Continuous) ? "永续魔法"
				: c.HasType(CardType.Equip) ? "装备魔法"
				: c.HasType(CardType.Field) ? "场地魔法"
				: c.HasType(CardType.Ritual) ? "仪式魔法"
				: "通常魔法";
			return $"【{sub}】";
		}
		if (c.HasType(CardType.Trap))
		{
			string sub = c.HasType(CardType.Counter) ? "反击陷阱"
				: c.HasType(CardType.Continuous) ? "永续陷阱"
				: "通常陷阱";
			return $"【{sub}】";
		}

		var tags = new List<string>(5) { FormatRaceCn(c.Race) };
		if (c.HasType(CardType.Fusion)) tags.Add("融合");
		if (c.HasType(CardType.Synchro)) tags.Add("同调");
		if (c.HasType(CardType.Xyz)) tags.Add("超量");
		if (c.HasType(CardType.Link)) tags.Add("连接");
		if (c.HasType(CardType.Ritual)) tags.Add("仪式");
		if (c.HasType(CardType.Pendulum)) tags.Add("灵摆");
		if (c.HasType(CardType.Tuner)) tags.Add("调整");
		if (c.HasType(CardType.Flip)) tags.Add("反转");
		if (c.HasType(CardType.Spirit)) tags.Add("灵魂");
		if (c.HasType(CardType.Union)) tags.Add("同盟");
		if (c.HasType(CardType.Dual)) tags.Add("二重");
		if (c.HasType(CardType.Toon)) tags.Add("卡通");
		if (c.HasType(CardType.Effect)) tags.Add("效果");
		else if (c.HasType(CardType.Normal)) tags.Add("通常");
		return $"【{string.Join("/", tags)}】";
	}

	internal static string FormatCardTypeLine(NamedCard c)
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

	internal static string FormatMonsterStatsLine(NamedCard c)
	{
		string atk = c.Attack < 0 ? "?" : c.Attack.ToString();
		if (c.HasType(CardType.Link))
			return $"ATK {atk}  /  LINK-{c.Level & 0xFF}  {FormatLinkArrowsCompact(c.LinkMarker)}";
		string def = c.Defense < 0 ? "?" : c.Defense.ToString();
		return $"ATK {atk}  /  DEF {def}";
	}

	internal static string FormatLinkArrowsCompact(int m)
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

	internal static string FormatRaceCn(int race) => race switch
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
