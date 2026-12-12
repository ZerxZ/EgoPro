using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器共用标题栏和配色。左侧显示卡片信息，中间编辑主卡组、额外卡组与副卡组，
/// 右侧负责搜索、筛选和浏览卡池。卡种与属性继续使用独立语义色。
/// </summary>
public static partial class DeckEditorViews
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
		s.Drag.BeginFrame(host, s.CatalogScroll.LastViewportRect);
		s.FlipAnimator.BeginFrame();

		float safeW = vpW - s.SafeLeft - s.SafeRight;
		float safeH = vpH - s.SafeTop - s.SafeBottom;
		var layout = DeckEditorLayout.Choose(safeW, safeH, host.UiFontScale);
		bool isCompact = layout == DeckEditorLayout.Mode.Stacked;
		s.CompactLayout = isCompact;
		if (isCompact || s.HasAnyModalOpen || s.BanlistDropdownOpen) s.Drag.Cancel();
		if (s.IsChangeSideMode) s.Drag.CatalogZoneRect = EgoRect.Empty;
		if (s.Drag.IsDragging && s.Drag.HoveredTargetKind is DeckDragSourceKind.Main or DeckDragSourceKind.Extra)
		{
			bool? extra = s.IsChangeSideMode ? s.SideSession?.IsExtraCard(s.Drag.CardCode) : s.Session?.IsExtraCard(s.Drag.CardCode);
			if (extra != (s.Drag.HoveredTargetKind == DeckDragSourceKind.Extra)) s.Drag.HoveredTargetKind = DeckDragSourceKind.None;
		}
		s.PreviewUnderPointer = !s.HasAnyModalOpen && !s.Drag.IsDragging &&
			host.ActiveInputModality != EgoInputModality.Touch &&
			((!s.InspectorPinned && !s.PreviousPointer.Equals(host.PointerPosCanvas)) || host.LeftPressedThisFrame || host.RightPressedThisFrame);
		s.PreviousPointer = host.PointerPosCanvas;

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
						RenderHeaderBar(ui, s, cb, usableW, headerH, layout != DeckEditorLayout.Mode.Full);

					if (isCompact)
						RenderCompactBody(ui, host, s, cb, usableW, bodyH);
					else if (layout == DeckEditorLayout.Mode.Split)
						RenderSplitBody(ui, host, s, cb, usableW, bodyH);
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

				if (!isCompact || width >= 1120f)
				{
					// Recessed glass composition counter bar (replaces Konami CP counters with real EgoPro deck counts!)
					using (ui.Row("hdr_comp_bar").Height(40f).Pad(4f, 14f).Gap(16f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgSettingCard)
						.Border(1f, DeckEditorTheme.SilverBorderDim).Radius(6f))
					{
						RenderCompStatBadge(ui, "cst_m", ViewText.Get("ui.deck.deck_editor.header_bar.cst_m"), b.MainMonsters, EgoColor.FromHex("#E69C54"));
						RenderCompStatBadge(ui, "cst_s", ViewText.Get("ui.deck.deck_editor.header_bar.cst_s"), b.MainSpells, EgoColor.FromHex("#3CE0B2"));
						RenderCompStatBadge(ui, "cst_t", ViewText.Get("ui.deck.deck_editor.header_bar.cst_t"), b.MainTraps, EgoColor.FromHex("#EC76C6"));
						RenderCompStatBadge(ui, "cst_e", ViewText.Get("ui.deck.deck_editor.header_bar.cst_e"), b.ExtraTotal, DeckEditorTheme.Violet);
						RenderCompStatBadge(ui, "cst_sd", ViewText.Get("ui.deck.deck_editor.header_bar.cst_sd"), b.SideTotal, DeckEditorTheme.Gold);
					}
				}
				else
				{
					ui.Label("hdr_c_nm", Truncate(sess?.DeckName ?? ViewText.Get("ui.deck.deck_editor.header_bar.hdr_c_nm"), 12))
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
						? (isCompact ? ViewText.Format("ui.deck.deck_editor.header_bar.owned_lbl", ("owned_species", ownedSpecies)) : ViewText.Format("ui.deck.deck_editor.header_bar.owned_lbl.2", ("owned_species", ownedSpecies)))
						: (isCompact ? ViewText.Get("ui.deck.deck_editor.header_bar.owned_lbl.3") : ViewText.Format("ui.deck.deck_editor.header_bar.owned_lbl.4", ("owned_species", ownedSpecies)));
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
				string banText = ViewText.Format("deck_editor.banlist.button", ("name", Truncate(activeBan.Name, isCompact ? 8 : 12)));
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
				string ovShort = s.CardInfoMode switch { 1 => ViewText.Get("ui.deck.deck_editor.header_bar.ov_short"), 2 => ViewText.Get("ui.deck.deck_editor.header_bar.ov_short.2"), _ => ViewText.Get("ui.deck.deck_editor.header_bar.ov_short.3") };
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
					string saveLbl = dirty ? ViewText.Get("deck_editor.save_dirty") : ViewText.Get("deck_editor.save");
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
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "hdr_clone", isCompact ? ViewText.Get("ui.deck.deck_editor.header_bar.hdr_clone") : ViewText.Get("deck_editor.clone_local"), isCompact ? 74f : 124f, 38f, primary: true, fontSize: 13.5f))
						cb.CloneCurrentToLocal();
				}

				// 试手和对战相邻，直接使用当前草稿；窄屏保留菜单入口。
				if (width >= (s.IsStoryOwnedPoolMode ? 1430f : 1250f) &&
					DeckEditorTheme.RenderChamferSlashButton(ui, "hdr_test", ViewText.Get("deck_editor.try_hand"), 110f, 38f,
						primary: true, fontSize: 14f, icon: CyberIcon.Layers, keyHint: "T"))
					cb.OpenTestHandModal();
				if (!isCompact)
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "hdr_duel", ViewText.Get("ui.deck.deck_editor.header_bar.hdr_duel"), 98f, 38f, primary: false, fontSize: 14f, icon: CyberIcon.Swords))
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
			.Bg(CyberTokens.BgHeaderBar).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.6f, BorderGold).Chamfer(10f, 10f, 10f, 10f))
		{
			using (ui.Row("cs_hdr_l").Gap(12f).Align(EgoAlign.Center))
			{
				int duelNo = sideSess?.DuelNumber ?? 2;
				using (ui.Row("cs_ttl_r").Gap(6f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "cs_ttl_ic", CyberIcon.Swords, 16f, BorderGold);
					string title = ViewText.Format("ui.deck.deck_editor.change_side_header_bar.title", ("trim_start", ViewText.Get("deck_editor.change_side_title").TrimStart('⚔', ' ')), ("duel_no", duelNo));
					ui.Label("cs_ttl", title).Bold().FontSize(isCompact ? 14f : 16f).Color(BorderGold);
				}

				float barW = isCompact ? 92f : 156f;
				using (ui.Column("cs_tm_box").Width(barW).Gap(3f))
				{
					using (ui.Row("cs_tm_r").Gap(5f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "cs_tm_ic", CyberIcon.Clock, 13f, timerCol);
						ui.Label("cs_tm_txt", ViewText.Format("ui.deck.deck_editor.change_side_header_bar.cs_tm_txt", ("timer_str", timerStr))).Bold().FontSize(12.5f).Color(timerCol);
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
					if (DeckEditorTheme.RenderOvalPillButton(ui, "cs_undo", ViewText.Get("ui.deck.deck_editor.change_side_header_bar.cs_undo"), 84f, 34f, borderOverride: canUndo ? DeckEditorTheme.SilverBorder : DeckEditorTheme.SilverBorderDim, fontSize: 13f, icon: CyberIcon.Undo2) && canUndo)
						cb.Undo();
					if (DeckEditorTheme.RenderOvalPillButton(ui, "cs_sort", ViewText.Get("deck_editor.sort"), 88f, 34f, fontSize: 13f))
						cb.SortDeck();
				}

				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cs_rst", ViewText.Get("ui.deck.deck_editor.change_side_header_bar.cs_rst"), 104f, 36f, danger: true, fontSize: 13f))
					cb.ResetSideChanges();

				string confirmLbl = val.IsValid ? ViewText.Get("ui.deck.deck_editor.change_side_header_bar.confirm_lbl") : ViewText.Get("ui.deck.deck_editor.change_side_header_bar.confirm_lbl.2");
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
		float leftW = Math.Clamp(width * 0.228f, 304f, 420f);
		float rightW = Math.Clamp(width * 0.305f, 398f, 580f);
		float available = width - gap * 2f;
		float centerW = MathF.Min(available - leftW - rightW, MathF.Max(670f, height * 1.14f));
		// 超宽屏增大检索区，让中央十列卡面仍然相邻。
		rightW = available - leftW - centerW;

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
		float tabH = 48f;
		float contentH = MathF.Max(140f, height - tabH - 6f);

		using (ui.Column("dk_mobile_col").Size(width, height).Gap(6f))
		{
			using (ui.Row("dk_mob_tabs").Size(width, tabH).Gap(6f).Align(EgoAlign.Center))
			{
				bool narrow = width < 720f;
				string deckTabLbl = narrow ? ViewText.Format("ui.deck.deck_editor.compact_body.deck_tab_lbl", ("main_total", s.Breakdown.MainTotal)) : ViewText.Format("ui.deck.deck_editor.compact_body.deck_tab_lbl.2", ("main_total", s.Breakdown.MainTotal), ("extra_total", s.Breakdown.ExtraTotal), ("side_total", s.Breakdown.SideTotal));
				string catTabLbl = s.IsChangeSideMode
					? ViewText.Format("ui.deck.deck_editor.compact_body.cat_tab_lbl", ("count", s.OpponentExposedCards.Count))
					: narrow ? ViewText.Get("ui.deck.deck_editor.compact_body.cat_tab_lbl.2") : ViewText.Format("ui.deck.deck_editor.compact_body.cat_tab_lbl.3", ("total_count", s.SearchResult.TotalCount));

				if (DeckEditorTheme.RenderOvalPillButton(ui, "mtab_0", deckTabLbl, (width - 174f) * 0.5f, 46f, activeLime: s.MobileActiveTab == 0, fontSize: 13.5f))
					s.MobileActiveTab = 0;

				if (DeckEditorTheme.RenderOvalPillButton(ui, "mtab_1", catTabLbl, (width - 174f) * 0.5f, 46f, activeLime: s.MobileActiveTab == 1, fontSize: 13.5f))
					s.MobileActiveTab = 1;

				if (DeckEditorTheme.RenderOvalPillButton(ui, "m_sort", ViewText.Get("ui.deck.deck_editor.compact_body.m_sort"), 72f, 46f, fontSize: 12.5f))
					cb.SortDeck();
				if (DeckEditorTheme.RenderOvalPillButton(ui, "m_undo", ViewText.Get("ui.deck.deck_editor.compact_body.m_undo"), 72f, 46f, fontSize: 12.5f))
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
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_exp_cs", ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_exp_cs"), innerW, 40f, primary: false, fontSize: 13.5f, icon: CyberIcon.ZoomIn))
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
								ui.Label("ia_pk_t", canPickup ? (isPickup ? ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_pk_t") : ViewText.Get("deck_editor.pickup")) : ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_pk_t.2"))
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
								ui.Label("ia_rel_t", ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_rel_t")).Bold().FontSize(12f)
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
							if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_side", ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_side"), halfW, 36f, primary: false, fontSize: 13f, icon: CyberIcon.Plus))
								cb.AddCard(code, DeckZoneKind.Side, -1);

							if (DeckEditorTheme.RenderChamferSlashButton(ui, "ia_exp", ViewText.Get("ui.deck.deck_editor.inspector_pane.ia_exp"), halfW, 36f, primary: false, fontSize: 13f, icon: CyberIcon.ZoomIn))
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
		EgoGuiCanvasHost? hostForScroll = null,
		int previewCode = 0,
		EgoClampedScrollState? previewScroll = null)
	{
		int code = previewCode > 0 ? previewCode : s.InspectedCardCode;
		NamedCard? card = code > 0 ? cb.LookupCard(code) : null;
		if (card is null)
		{
			using (ui.Column("insp_empty").Size(width, availHeight).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(10f))
			{
				ui.Label("ie_1", ViewText.Get("ui.deck.deck_editor.inspector_summary_content.ie_1")).Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);
				ui.Label("ie_2", ViewText.Get("ui.deck.deck_editor.inspector_summary_content.ie_2"))
					.FontSize(12.5f).Color(CyberTokens.TextMuted);
			}
			return;
		}

		ulong artTex = cb.RequestArtTexture(card.Id, card.Alias, card.Type, card.Attribute, true);
		int limit = s.Session?.GetCardLimit(card.Id) ?? 3;
		// 规则表预览显示表中配额，故事背包数量只限制实际编辑时的可用张数。
		int ownedCopies = s.IsStoryOwnedPoolMode && previewCode == 0 ? Math.Max(0, s.Session?.GetOwnedCopyCount(card.Id) ?? 0) : -1;
		int effectiveLimit = ownedCopies >= 0 ? Math.Min(limit, ownedCopies) : limit;
		int copiesInDeck = s.Session?.CountEquivalentCopies(card.Id) ?? 0;
		bool isMonster = card.HasType(CardType.Monster);
		bool isLink = card.HasType(CardType.Link);
		EraGender g = cb.ResolveMonsterGender(card.Id);
		IReadOnlyList<string> setNames = s.IsChangeSideMode || previewCode > 0 ? [] : cb.ResolveSetcodes(card.Setcode);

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
				? ViewText.Format("ui.deck.deck_editor.inspector_summary_content.model", ("owned_copies", ownedCopies), ("copies_in_deck", copiesInDeck), ("effective_limit", effectiveLimit), ("id", card.Id))
				: ViewText.Format("ui.deck.deck_editor.inspector_summary_content.model.2", ("copies_in_deck", copiesInDeck), ("limit", limit), ("id", card.Id)),
			ArchetypeTags = setNames.Count > 0 ? setNames : null,
		};

		Action? renderHistMini = compactSheet ? null : () =>
		{
			using (ui.Row("insp_hist_mini").Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				string histIdx = s.InspectHistory.Count > 0 ? $"{s.InspectHistoryIndex + 1}/{s.InspectHistory.Count}" : "0/0";
				ui.Label("ih_cnt", ViewText.Format("ui.deck.deck_editor.inspector_summary_content.ih_cnt", ("hist_idx", histIdx))).FontSize(11f).Color(CyberTokens.TextDim);

				using (ui.Row("ih_btns").Gap(4f))
				{
					if (s.InspectorPinned && CyberPrimitives.CompactIconButton(ui, "ih_unpin", CyberIcon.Lock, 26f, 24f,
						borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f))
						s.InspectorPinned = false;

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
			previewCode > 0 ? "ban_insp" : "dk_insp",
			model,
			width: width,
			availHeight: availHeight,
			compactArt: compactSheet,
			hideHeader: false,
			renderStatsBottom: renderHistMini,
			hostForWheelScroll: hostForScroll,
			externalDescScroll: previewScroll ?? s.InspectorDescScroll,
			acceptGlobalWheel: !s.HasAnyModalOpen,
			allowScroll: !s.HasAnyModalOpen || compactSheet || previewCode > 0);

		if (previewCode > 0) return;
		if (inter.ArtClicked)
		{
			s.CardExpandDescScroll.ResetScroll();
			s.CardExpandOpen = true;
		}
		if (!string.IsNullOrEmpty(inter.ClickedArchetype))
		{
			if (compactSheet) s.MobileActionSheetOpen = false;
			cb.QuickSearchArchetype(inter.ClickedArchetype);
		}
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
				topBarH = 34f;
			}
			else
			{
				RenderDeckInnerHeaderBar(ui, s, cb, innerW, topBarH);
			}

			// Optional compact Banlist Violation Alert Banner (only shown when invalid so valid decks stay super clean like Screenshot 2!)
			float warnH = 0f;
			if (!s.IsChangeSideMode && !s.Validation.IsValid)
			{
				warnH = MathF.Max(28f, ui.MeasureText("M", 12.5f, bold: true).Y + 6f);
				string warnMsg = s.Validation.Messages.FirstOrDefault() ?? ViewText.Get("ui.deck.deck_editor.validation_bar.msg.3");
				if (s.Validation.Messages.Count > 1)
					warnMsg = ViewText.Format("deck_editor.more_errors", ("message", warnMsg), ("count", s.Validation.Messages.Count - 1));
				using (ui.Row("dk_val_warn").Size(innerW, warnH).Shrink(0f).Pad(2f, 10f).Gap(6f).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.DangerBg).Border(1.2f, DeckEditorTheme.Danger).Radius(5f))
				{
					CyberIcons.Render(ui, "dvw_ic", CyberIcon.TriangleAlert, 14f, CyberTokens.Danger);
					ui.Label("dvw_t", warnMsg).Width(innerW - 44f).Ellipsis().MaxLines(1).Bold().FontSize(12.5f).Color(CyberTokens.Danger);
				}
			}

			float gaps = warnH > 0 ? 32f : 24f;
			var grid = DeckGridLayout.Fit(ui, height - 20f - topBarH - warnH - gaps, dense: height < 590f);

			DeckBreakdownStats b = s.Breakdown;
			IReadOnlyList<int> mainList = s.IsChangeSideMode ? (s.SideSession?.Main ?? []) : (s.Session?.Main ?? []);
			IReadOnlyList<int> extraList = s.IsChangeSideMode ? (s.SideSession?.Extra ?? []) : (s.Session?.Extra ?? []);
			IReadOnlyList<int> sideList = s.IsChangeSideMode ? (s.SideSession?.Side ?? []) : (s.Session?.Side ?? []);

			string mainTitle = s.IsChangeSideMode && s.SideSession is not null
				? ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.main_title", ("count", mainList.Count), ("length", s.SideSession.OriginalMain.Length), ("format_delta_suffix", FormatDeltaSuffix(s.SideValidation.MainDelta)))
				: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.main_title.2", ("main_total", b.MainTotal));
			string extraTitle = s.IsChangeSideMode && s.SideSession is not null
				? ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.extra_title", ("count", extraList.Count), ("length", s.SideSession.OriginalExtra.Length), ("format_delta_suffix", FormatDeltaSuffix(s.SideValidation.ExtraDelta)))
				: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.extra_title.2", ("extra_total", b.ExtraTotal));
			string sideTitle = s.IsChangeSideMode && s.SideSession is not null
				? ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.side_title", ("count", sideList.Count), ("length", s.SideSession.OriginalSide.Length), ("format_delta_suffix", FormatDeltaSuffix(s.SideValidation.SideDelta)))
				: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.side_title.2", ("side_total", b.SideTotal));

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Main,
				dragZoneKind: DeckDragSourceKind.Main,
				title: mainTitle,
				subStats: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane", ("main_monsters", b.MainMonsters), ("main_spells", b.MainSpells), ("main_traps", b.MainTraps)),
				accent: DeckEditorTheme.TextPrimary,
				cards: mainList,
				rows: 4,
				width: innerW,
				grid: grid,
				out s.Drag.MainZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Extra,
				dragZoneKind: DeckDragSourceKind.Extra,
				title: extraTitle,
				subStats: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.2", ("extra_fusion", b.ExtraFusion), ("extra_synchro", b.ExtraSynchro), ("extra_xyz", b.ExtraXyz), ("extra_link", b.ExtraLink)),
				accent: DeckEditorTheme.TextPrimary,
				cards: extraList,
				rows: 1,
				width: innerW,
				grid: grid,
				out s.Drag.ExtraZoneRect);

			RenderCompressedDeckZone(
				ui, host, s, cb,
				zoneKind: DeckZoneKind.Side,
				dragZoneKind: DeckDragSourceKind.Side,
				title: sideTitle,
				subStats: ViewText.Format("ui.deck.deck_editor.desktop_deck_pane.3", ("side_monsters", b.SideMonsters), ("side_spells", b.SideSpells), ("side_traps", b.SideTraps)),
				accent: DeckEditorTheme.Gold,
				cards: sideList,
				rows: 1,
				width: innerW,
				grid: grid,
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

				string nameDisplay = sess is null
					? ViewText.Get("ui.deck.deck_editor.deck_inner_header_bar.name_display")
					: editable
						? sess.DeckName + (sess.IsDirty ? " *" : "")
						: ViewText.Format("deck_editor.read_only_name", ("name", sess.DeckName));
				using (var nameClk = ui.Row("dih_name_clk").Grow(1f).Height(32f).Pad(0f, 6f).Gap(6f)
					.Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgInputDark)
					.Border(1f, DeckEditorTheme.SilverBorderDim).Radius(4f).Interactive())
				{
					CyberIcons.Render(ui, "dih_pen", editable ? CyberIcon.Pencil : CyberIcon.Lock, 15f,
						editable ? DeckEditorTheme.TextPrimary : DeckEditorTheme.TextMuted);
					ui.Label("dih_nm", nameDisplay).Width(MathF.Max(36f, width - 310f)).Ellipsis(1).Bold().FontSize(15.5f)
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
				if (DeckEditorTheme.RenderOvalPillButton(ui, "dih_sort", ViewText.Get("deck_editor.sort"), 88f, 32f, fontSize: 13f))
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
			? (string.IsNullOrWhiteSpace(s.SideValidation.Message) ? ViewText.Get("ui.deck.deck_editor.validation_bar.msg") : s.SideValidation.Message)
			: (valid
				? (s.CompactLayout ? ViewText.Get("deck_editor.mobile_edit") : ViewText.Get("ui.deck.deck_editor.validation_bar.msg.2"))
				: (s.Validation.Messages.FirstOrDefault() ?? ViewText.Get("ui.deck.deck_editor.validation_bar.msg.3")));

		EgoColor fg = valid ? DeckEditorTheme.LimeBright : CyberTokens.Danger;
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
		DeckGridLayout grid,
		out EgoRect zoneRectOut)
	{
		bool dragTargeting = s.Drag.IsDragging && s.Drag.HoveredTargetKind == dragZoneKind;
		EgoColor zoneBorder = dragTargeting ? DeckEditorTheme.LimeBright : EgoColor.FromRgba(44, 82, 118, 120);

		using var zoneBox = (grid.Dense ? ui.Row($"zone_{(int)zoneKind}") : ui.Column($"zone_{(int)zoneKind}"))
			.Size(width, grid.Height(rows)).Shrink(0f).Pad(5f, 8f).Gap(4f)
			.Bg(dragTargeting ? DeckEditorTheme.LimeSelectedTint : CyberTokens.BgSettingCard)
			.Border(dragTargeting ? 2f : 1f, zoneBorder)
			.Radius(5f).CapturePointer();

		zoneRectOut = ui.GetLastRect(ui.Arena.Get(zoneBox.NodeIndex).Id);

		float legend = grid.Dense ? MathF.Min(width * .18f, MathF.Max(58f, ui.MeasureText(title, 12f, bold: true).X + 6f)) : 0f;
		float innerW = width - 16f - (grid.Dense ? legend + 4f : 0f);
		float hdrH = grid.Header;
		float gridH = grid.GridHeight(rows);

		if (grid.Dense)
		{
			using var compactTitle = ui.Row($"zh_{(int)zoneKind}").Size(legend, gridH).Shrink(0f)
				.Align(EgoAlign.Center).Justify(EgoJustify.Center).Bg(CyberTokens.BgTabInactive).Radius(4f);
			ui.Label("zone_name", title).Width(legend - 4f).FontSize(12f).Bold().Color(accent).Ellipsis(2);
		}
		else using (ui.Row($"zh_{(int)zoneKind}").Size(innerW, hdrH).Shrink(0f).Pad(0f, 6f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgTabInactive).Radius(3f))
		{
			float titleWidth = MathF.Min(innerW * 0.56f, ui.MeasureText($"▤  {title}", 14f, bold: true).X + 6f);
			ui.Label($"zh_t_{(int)zoneKind}", $"▤  {title}").Width(titleWidth).Ellipsis().MaxLines(1).Bold().FontSize(14f).Color(accent);
			float statsWidth = MathF.Min(innerW - titleWidth - 18f, ui.MeasureText(subStats, 12f, bold: false).X + 4f);
			ui.Label($"zh_s_{(int)zoneKind}", subStats).Width(statsWidth).Ellipsis().MaxLines(1).FontSize(12f).Color(TextMuted);
		}

		using (ui.Div($"zg_{(int)zoneKind}").Size(innerW, gridH).Overflow(EgoOverflow.Hidden))
		{
			if (cards.Count == 0)
			{
				using (ui.Row($"zg_e_{(int)zoneKind}").Size(innerW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					ui.Label($"zg_et_{(int)zoneKind}", ViewText.Get(grid.Dense ? "deck_editor.mobile_drop" : "ui.deck.deck_editor.compressed_deck_zone")).FontSize(12f).Color(DeckEditorTheme.TextDim);
				return;
			}

			var (cols, cardW, cardH, stepX) = grid.Arrange(cards.Count, rows, innerW);
			s.ZoneColumns[(int)zoneKind] = cols;
			float stepY = grid.RowHeight + grid.RowGap;
			float insetY = (grid.RowHeight - cardH) * 0.5f;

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
				float targetY = r * stepY + insetY;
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
					EgoWidgetResult res = s.Drag.TrackTile(tile.Result());
					bool hovered = res.Hovered;
					if (hovered && !s.HasAnyModalOpen)
					{
						if (s.PreviewUnderPointer) s.InspectCard(code);
						if (s.Drag.IsDragging && s.Drag.HoveredTargetKind == dragZoneKind)
							s.Drag.HoveredInsertIndex = i;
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

					if (hovered && host.LeftPressedThisFrame && !host.LeftDoubleClickedThisFrame && !s.HasAnyModalOpen)
					{
						s.FocusZone = (int)zoneKind;
						s.FocusIndex = i;
						s.Drag.BeginCandidate(dragZoneKind, i, code, name, cardType, texId, host.PointerPosCanvas);
					}

					if (host.IsRightClicked(res) && !s.HasAnyModalOpen && !s.SuppressRightClick)
					{
						if (s.IsChangeSideMode || s.ShiftRightClick) cb.QuickSwapSideCard(zoneKind, i);
						else cb.RemoveCard(zoneKind, i);
					}
					else if (!s.IsChangeSideMode && (host.IsMiddleClicked(res) || host.IsDoubleClicked(res)) && !s.HasAnyModalOpen)
					{
						cb.DuplicateCard(zoneKind, i);
					}
					else if (res.Clicked && host.ActiveInputModality == EgoInputModality.Touch && !s.HasAnyModalOpen && !s.Drag.IsDragging)
					{
						s.InspectCard(code);
						if (s.IsChangeSideMode) cb.QuickSwapSideCard(zoneKind, i);
						else
						{
							s.MobileSheetFromCatalog = false;
							s.MobileSheetSourceZone = zoneKind;
							s.MobileSheetSourceIndex = i;
							s.MobileActionSheetOpen = true;
						}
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
					Array.Fill(s.ZoneColumns, cols);
					float gap = 6f;
					float cardW = MathF.Floor((cw - gap * (cols - 1)) / cols);
					float cardH = MathF.Floor(cardW * 1.44f);

					IReadOnlyList<int> mMain = s.IsChangeSideMode ? (s.SideSession?.Main ?? []) : (s.Session?.Main ?? []);
					IReadOnlyList<int> mExtra = s.IsChangeSideMode ? (s.SideSession?.Extra ?? []) : (s.Session?.Extra ?? []);
					IReadOnlyList<int> mSide = s.IsChangeSideMode ? (s.SideSession?.Side ?? []) : (s.Session?.Side ?? []);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Main, ViewText.Format("ui.deck.deck_editor.mobile_deck_pane.dk_mob_sc", ("count", mMain.Count)), DeckEditorTheme.CyanBright, mMain, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Extra, ViewText.Format("ui.deck.deck_editor.mobile_deck_pane.dk_mob_sc.2", ("count", mExtra.Count)), DeckEditorTheme.Violet, mExtra, cardW, cardH, gap, cw);
					RenderMobileDeckSection(u, s, cb, DeckZoneKind.Side, ViewText.Format("ui.deck.deck_editor.mobile_deck_pane.dk_mob_sc.3", ("count", mSide.Count)), DeckEditorTheme.Gold, mSide, cardW, cardH, gap, cw);
				}
			}, allowScroll: !s.HasAnyModalOpen);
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
					bool focused = s.FocusZone == (int)zone && s.FocusIndex == i;
					if (focused && s.RevealFocus)
					{
						EgoRect rect = tile.Result().PrevRect;
						EgoRect clip = s.MobileDeckScroll.LastViewportRect;
						if (!rect.IsEmpty && !clip.IsEmpty)
						{
							float delta = rect.Y < clip.Y ? rect.Y - clip.Y : MathF.Max(0, rect.Bottom - clip.Bottom);
							s.MobileDeckScroll.ScrollY = Math.Clamp(s.MobileDeckScroll.ScrollY + delta, 0f, s.MobileDeckScroll.LastMaxScroll);
							s.RevealFocus = false;
						}
					}
					RenderArtCardBox(
						ui, "mdt_art", cardW, cardH, texId,
						DuelHudPrompts.GetCardFrameBg(ct), focused ? DeckEditorTheme.LimeBright : DuelHudPrompts.GetCardFrameBorder(ct),
						limit, -1, -1,
						borderW: focused ? 2.2f : 1f,
						overlayCard: card,
						cardInfoMode: s.CardInfoMode,
						foilRarity: (byte)(cb.ResolveCardRarity?.Invoke(code) ?? CardFoilRarity.Normal));
					if (tile.Clicked() && !s.HasAnyModalOpen)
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
				ui.Label("cs_diff_hdr", ViewText.Format("ui.deck.deck_editor.side_reference_pane.cs_diff_hdr", ("in_cnt", inCnt), ("out_cnt", outCnt))).Bold().FontSize(13.5f).Color(DeckEditorTheme.LimeBright);
				if (inCnt == 0 && outCnt == 0)
				{
					ui.Label("cs_diff_none", ViewText.Get("ui.deck.deck_editor.side_reference_pane.cs_diff_none")).FontSize(12.5f).Color(TextMuted);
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
										.Bg(CyberTokens.BgInputDark).Border(1f, BorderGold).Color(BorderGold).Radius(4f).Clicked())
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
				ui.Label("cs_opp_hdr", ViewText.Format("ui.deck.deck_editor.side_reference_pane.cs_opp_hdr", ("count", s.OpponentExposedCards.Count)))
					.Bold().FontSize(14f).Color(BorderGold);
			}

			float listH = MathF.Max(140f, height - 180f);
			if (s.OpponentExposedCards.Count == 0)
			{
				using (ui.Column("cs_opp_empty").Size(innerW, listH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Pad(14f))
					ui.Label("cs_oe_t", ViewText.Get("ui.deck.deck_editor.side_reference_pane.cs_oe_t")).Width(innerW - 28f).FontSize(13f).Color(TextMuted);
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
				}, allowScroll: !s.HasAnyModalOpen);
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
					.Bg(active ? DeckEditorTheme.Lime : DeckEditorTheme.BgTabInactive)
					.Border(active ? 1.4f : 1f, active ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
					.Chamfer(10f, 10f, 0f, 0f).Interactive();

				if (active)
					tbtn.Grad(ui, DeckEditorTheme.LimeDark, 90f);
				else if (tbtn.Result().Hovered)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(tbtn.NodeIndex).Style;
					st.Background = CyberTokens.BgSubmenuRowHover;
				}

				EgoColor fg = active ? DeckEditorTheme.LimeTextDark : DeckEditorTheme.TextPrimary;
				CyberIcons.Render(ui, $"ctab_i_{idx}", tabIcon, 14f, fg);
				ui.Label($"ctab_t_{idx}", label).Bold().FontSize(14f).Color(fg);

				if (tbtn.Clicked())
					cb.SwitchCatalogTab(idx);
			}

			FolderTab(0, CyberIcon.Layers, ViewText.Get("deck_editor.tab_catalog"), 1.55f);
			FolderTab(1, CyberIcon.Star, ViewText.Format("ui.deck.deck_editor.catalog_pane", ("total_bookmarks", totalBookmarks)), 1f);
			FolderTab(2, CyberIcon.Clock, ViewText.Format("ui.deck.deck_editor.catalog_pane.2", ("count", s.CardHistoryMru.Count)), 1f);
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
			.Grad(ui, dragDeleting ? CyberTokens.DangerBg : DeckEditorTheme.BgSteelBot, 90f)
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
				string greenPillLbl = s.RelatedModeActive ? ViewText.Get("ui.deck.deck_editor.catalog_pane.green_pill_lbl") : ViewText.Get("ui.deck.deck_editor.catalog_pane.green_pill_lbl.2");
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
					string fltLbl = activeFilters > 0 ? ViewText.Format("ui.deck.deck_editor.catalog_pane.flt_lbl", ("active_filters", activeFilters)) : ViewText.Get("deck_editor.filter");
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
						ui, "cat_rst", ViewText.Get("deck_editor.reset"), pillW, 34f,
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
					ui.Label("chb_l", ViewText.Format("ui.deck.deck_editor.catalog_pane.chb_l", ("count", s.CardHistoryMru.Count))).FontSize(12.5f).Color(TextMuted);
					if (s.CardHistoryMru.Count > 0 && DeckEditorTheme.RenderOvalPillButton(ui, "cat_clr_hist", ViewText.Get("ui.deck.deck_editor.catalog_pane.cat_clr_hist"), 98f, 28f, borderOverride: BorderDanger, fontSize: 12f, icon: CyberIcon.Trash2))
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
					.Bg(CyberTokens.BgSettingCard)
					.Border(1.2f, DeckEditorTheme.CyanHairline).Radius(5f))
				{
					using (ui.Row("rel_bl").Grow(1f).Gap(8f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
					{
						RenderArtCardBox(
							ui, "rel_mini_a", 22f, 32f, anchorTex,
							DuelHudPrompts.GetCardFrameBg(anchor?.Type ?? 0),
							DeckEditorTheme.SilverBorder, 3, -1, -1, borderW: 1f);

						ui.Label("rel_ttl", ViewText.Format("ui.deck.deck_editor.catalog_pane.rel_ttl", ("truncate", Truncate(s.RelatedAnchorName, 12)), ("count", s.RelatedEntries.Count)))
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
						if (DeckEditorTheme.RenderOvalPillButton(ui, "bk_new_btn", ViewText.Get("ui.deck.deck_editor.catalog_pane.bk_new_btn"), 64f, 30f, borderOverride: DeckEditorTheme.Lime, fontSize: 12f))
						{
							cb.CreateBookmarkList(s.NewBookmarkListText, 0);
							s.NewBookmarkListText = "";
						}
						if (s.BookmarkLists.Count > 1 && DeckEditorTheme.RenderOvalPillButton(ui, "bk_del_btn", ViewText.Get("ui.deck.deck_editor.catalog_pane.bk_del_btn"), 58f, 30f, borderOverride: BorderDanger, fontSize: 12f))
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
					ui.Label("cat_del_t", ViewText.Get("ui.deck.deck_editor.catalog_pane.cat_del_t")).Bold().FontSize(12.5f).Color(EgoColor.White);
				}
				usedHeaderH += 35f;
			}

			// 按安全区内的检索栏宽度决定列数，触屏滑动期间仅绘制可见行。
			float gridH = MathF.Max(120f, bodyH - usedHeaderH - 4f);
			int cols = Math.Clamp((int)(innerW / (isCompact ? 90f : 76f)), isCompact ? 3 : 4, 10);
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
					? ViewText.Get("ui.deck.deck_editor.catalog_pane.empty_msg")
					: (s.CatalogTab == 1
						? ViewText.Get("ui.deck.deck_editor.catalog_pane.empty_msg.2")
						: (s.CatalogTab == 2
							? ViewText.Get("ui.deck.deck_editor.catalog_pane.empty_msg.3")
							: ViewText.Get("ui.deck.deck_editor.catalog_pane.empty_msg.4")));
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
				allowScroll: !s.HasAnyModalOpen && !s.BanlistDropdownOpen && !s.Drag.IsDragging,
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

					EgoWidgetResult res = s.Drag.TrackTile(tile.Result(), catalog: true);
					bool hovered = res.Hovered;
					if (hovered && s.PreviewUnderPointer)
						s.InspectCard(code, recordRecent: s.CatalogTab != 2);

					EgoColor fBg = DuelHudPrompts.GetCardFrameBg(card.Type);
					bool highlighted = hovered || (s.InspectorPinned && s.InspectedCardCode == code);
					EgoColor fBorder = highlighted ? DeckEditorTheme.LimeBright : DuelHudPrompts.GetCardFrameBorder(card.Type);

					RenderArtCardBox(
						u, "cc_art", cw, artH, texId, fBg, fBorder, limit, copies, limit,
						borderW: highlighted ? 2.2f : 1.1f,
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
						if (!isCompact && hovered && host.LeftPressedThisFrame && !host.LeftDoubleClickedThisFrame)
							s.Drag.BeginCandidate(DeckDragSourceKind.Catalog, idx, code, card.Name, card.Type, texId, host.PointerPosCanvas);

						if ((isCompact || host.ActiveInputModality == EgoInputModality.Touch) && res.Clicked && !s.Drag.IsDragging)
						{
							s.InspectCard(code, recordRecent: s.CatalogTab != 2);
							s.MobileSheetFromCatalog = true;
							s.MobileSheetSourceIndex = -1;
							s.MobileActionSheetOpen = true;
						}
						else if (host.IsRightClicked(res) && !s.SuppressRightClick)
							cb.AddCard(code, s.ShiftRightClick ? DeckZoneKind.Side : DeckZoneKind.Main, -1);
						else if (host.IsDoubleClicked(res))
							cb.AddCard(code, DeckZoneKind.Main, -1);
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
				Chip("ac_fr", ViewText.Format("ui.deck.deck_editor.active_filter_chips.ac_fr", ("frame", q.Frame)), () => cb.UpdateQuery(q with { Frame = CardFrameFilter.All }));
			if (q.MonsterSubtypesMask != 0)
				Chip("ac_ms", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_ms"), () => cb.UpdateQuery(q with { MonsterSubtypesMask = 0 }));
			if (q.SpellTrapSubtype != SpellTrapSubtypeFilter.All)
				Chip("ac_st", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_st"), () => cb.UpdateQuery(q with { SpellTrapSubtype = SpellTrapSubtypeFilter.All }));
			if (q.AttributeMask != 0)
				Chip("ac_at", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_at"), () => cb.UpdateQuery(q with { AttributeMask = 0 }));
			if (q.RaceMask != 0)
				Chip("ac_rc", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_rc"), () => cb.UpdateQuery(q with { RaceMask = 0 }));
			if (q.LevelMin != CardSearchQuery.UnsetInt || q.LevelMax != CardSearchQuery.UnsetInt)
				Chip("ac_lv", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_lv"), () => { s.LevelMinText = ""; s.LevelMaxText = ""; cb.UpdateQuery(q with { LevelMin = CardSearchQuery.UnsetInt, LevelMax = CardSearchQuery.UnsetInt }); });
			if (q.ScaleMin != CardSearchQuery.UnsetInt || q.ScaleMax != CardSearchQuery.UnsetInt)
				Chip("ac_sc", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_sc"), () => { s.ScaleMinText = ""; s.ScaleMaxText = ""; cb.UpdateQuery(q with { ScaleMin = CardSearchQuery.UnsetInt, ScaleMax = CardSearchQuery.UnsetInt }); });
			if (q.AtkMin != CardSearchQuery.UnsetInt || q.AtkMax != CardSearchQuery.UnsetInt)
				Chip("ac_ak", "ATK", () => { s.AtkMinText = ""; s.AtkMaxText = ""; cb.UpdateQuery(q with { AtkMin = CardSearchQuery.UnsetInt, AtkMax = CardSearchQuery.UnsetInt }); });
			if (q.DefMin != CardSearchQuery.UnsetInt || q.DefMax != CardSearchQuery.UnsetInt)
				Chip("ac_df", "DEF", () => { s.DefMinText = ""; s.DefMaxText = ""; cb.UpdateQuery(q with { DefMin = CardSearchQuery.UnsetInt, DefMax = CardSearchQuery.UnsetInt }); });
			if (q.LinkMarkerMask != 0)
				Chip("ac_lm", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_lm"), () => cb.UpdateQuery(q with { LinkMarkerMask = 0 }));
			if (q.CategoryMask != 0)
				Chip("ac_cat", ViewText.Format("ui.deck.deck_editor.active_filter_chips.ac_cat", ("pop_count", System.Numerics.BitOperations.PopCount(q.CategoryMask))), () => cb.UpdateQuery(q with { CategoryMask = 0 }));
			if (q.BanlistLimitMask != 0)
				Chip("ac_bl", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_bl"), () => cb.UpdateQuery(q with { BanlistLimitMask = 0 }));
			if (q.Pool != CardPoolFilter.All)
				Chip("ac_pl", ViewText.Format("ui.deck.deck_editor.active_filter_chips.ac_pl", ("pool", q.Pool)), () => cb.UpdateQuery(q with { Pool = CardPoolFilter.All }));
			if (q.Gender.HasValue)
				Chip("ac_gn", q.Gender.Value.ToDisplayName(), () => cb.UpdateQuery(q with { Gender = null }));
			if (q.HideAltArts)
				Chip("ac_alt", ViewText.Get("ui.deck.deck_editor.active_filter_chips.ac_alt"), () => cb.UpdateQuery(q with { HideAltArts = false }));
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
				if (h < w * 1.32f)
				{
					float fullHeight = w * 1.44f;
					using var crop = ui.Div("art_crop").Position(EgoPosition.Absolute).Inset((h - fullHeight) * .45f, 0).Size(w, fullHeight);
					ui.Image("img", texId).Size(w, fullHeight).Foil(foilRarity, frameBorder);
				}
				else ui.Image("img", texId).Size(w, h).Foil(foilRarity, frameBorder);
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

			EgoColor overlayBg = EgoColor.FromRgba(6, 12, 24, 232);
			float countHeight = copiesInDeck >= 0 ? MathF.Max(18f, ui.MeasureText("0", 11.5f, bold: true).Y + 2f) : 0f;
			// CardInfoType Overlay (Mode 1 = Detail Attr+Lv/Rk/Link, Mode 2 = Pool OT)
			if (cardInfoMode > 0 && overlayCard is not null && w >= 44f)
			{
				(string ovTxt, EgoColor ovCol) = FormatCardOverlayBadge(overlayCard, cardInfoMode);
				if (ovTxt.Length > 0)
				{
					float ovY = MathF.Max(2f, h - countHeight - 19f);
					float ovW = MathF.Min(w - 4f, MathF.Max(32f, ovTxt.Length * 9f + 8f));
					using (ui.Row("ov_b").Position(EgoPosition.Absolute).Inset(ovY, 2f).Size(ovW, 17f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(overlayBg).Border(1f, ovCol).Radius(3f))
					{
						ui.Label("ov_t", ovTxt).Bold().FontSize(10f).Color(ovCol.EnsureReadableOn(overlayBg, 7f));
					}
				}
			}

			// Bottom Dark Translucent Usage Count Strip (Matches Screenshot 2 & 6 bottom-right count on catalog cards!)
			if (copiesInDeck >= 0 && w >= 42f)
			{
				EgoColor cntCol = copiesInDeck > maxLimitForPips
					? BorderDanger
					: (copiesInDeck > 0 ? DeckEditorTheme.LimeBright : EgoColor.White);
				using (ui.Row("cnt_bar").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, h - countHeight), 0f)
					.Size(w, countHeight).Pad(0f, 4f).Justify(EgoJustify.End).Align(EgoAlign.Center)
					.Bg(overlayBg))
				{
					ui.Label("cnt_t", copiesInDeck.ToString()).Bold().FontSize(11.5f).Color(cntCol.EnsureReadableOn(overlayBg, 7f));
				}
			}
		}
	}

	private static string ShortRelatedTag(string reason) => reason switch
	{
		"双向关联" => ViewText.Get("ui.deck.deck_editor.short_related_tag"),
		"脚本指定" => ViewText.Get("ui.deck.deck_editor.short_related_tag.2"),
		"卡文点名" => ViewText.Get("ui.deck.deck_editor.short_related_tag.3"),
		"提及此卡" => ViewText.Get("ui.deck.deck_editor.short_related_tag.4"),
		"异画同名" => ViewText.Get("ui.deck.deck_editor.short_related_tag.5"),
		"规则同名" => ViewText.Get("ui.deck.deck_editor.short_related_tag.6"),
		"同子系列" => ViewText.Get("ui.deck.deck_editor.short_related_tag.7"),
		"同系列" => ViewText.Get("ui.deck.deck_editor.short_related_tag.8"),
		_ => Truncate(reason, 3),
	};

	private static (string Text, EgoColor Color) FormatCardOverlayBadge(NamedCard c, int mode)
	{
		if (mode == 2)
		{
			if (c.Id >= 90000000) return (ViewText.Get("ui.deck.deck_editor.card_overlay_badge"), BorderMint);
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
			string st = c.HasType(CardType.QuickPlay) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.2")
				: c.HasType(CardType.Equip) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.3")
				: c.HasType(CardType.Field) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.4")
				: c.HasType(CardType.Ritual) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.5")
				: ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.6");
			return (st, EgoColor.FromHex("#5CE1B8"));
		}
		if (c.HasType(CardType.Trap))
		{
			string tr = c.HasType(CardType.Counter) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.tr")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.card_overlay_badge.st.2")
				: ViewText.Get("ui.deck.deck_editor.card_overlay_badge.tr.2");
			return (tr, EgoColor.FromHex("#F086D0"));
		}

		string attrShort = c.Attribute switch
		{
			(int)CardAttribute.Earth => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short"),
			(int)CardAttribute.Water => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.2"),
			(int)CardAttribute.Fire => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.3"),
			(int)CardAttribute.Wind => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.4"),
			(int)CardAttribute.Light => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.5"),
			(int)CardAttribute.Dark => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.6"),
			(int)CardAttribute.Divine => ViewText.Get("ui.deck.deck_editor.card_overlay_badge.attr_short.7"),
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
		float gx = Math.Clamp(host.PointerPosCanvas.X + 12f, 0f, MathF.Max(0f, ui.Input.ViewportSize.X - gw));
		float gy = Math.Clamp(host.PointerPosCanvas.Y - gh - 10f, 0f, MathF.Max(0f, ui.Input.ViewportSize.Y - gh - 20f));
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
					ui.Label("dg_dt", ViewText.Get("ui.deck.deck_editor.drag_ghost.dg_dt")).Bold().FontSize(10.5f).Color(BorderDanger);
			}
			else
			{
				string label = s.Drag.HoveredTargetKind switch
				{
					DeckDragSourceKind.Main => ViewText.Get("deck.workspace.zone.main"),
					DeckDragSourceKind.Extra => ViewText.Get("deck.workspace.zone.extra"),
					DeckDragSourceKind.Side => ViewText.Get("deck.workspace.zone.side"),
					_ => ViewText.Get("deck_editor.cancel_drop"),
				};
				using (ui.Row("dg_target").Width(gw).Height(20f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgSettingCard).Border(1f, border).Radius(4f))
					ui.Label("dg_label", label).Bold().FontSize(11f).Color(DeckEditorTheme.TextPrimary);
			}
		}
	}

	private static void RenderToast(EgoUi ui, DeckEditorState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float maxWidth = MathF.Max(120f, MathF.Min(780f, vpW - 40f - s.SafeLeft - s.SafeRight));
		float w = MathF.Min(maxWidth, MathF.Max(220f, ui.MeasureText(s.ToastText, 13.5f, bold: true).X + 44f));
		float h = MathF.Max(38f, ui.MeasureText(s.ToastText, 13.5f, bold: true, maxWidth: w - 36f).Y + 16f);
		float y = s.MobileActionSheetOpen ? s.SafeTop + 8f : vpH - h - 24f - s.SafeBottom;
		using (ui.Row("dk_toast")
			.Position(EgoPosition.Fixed).Inset(y, (vpW - w + s.SafeLeft - s.SafeRight) * 0.5f)
			.Size(w, h).Pad(6f, 16f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(98)
			.Bg(s.ToastIsError ? DeckEditorTheme.DangerBg : DeckEditorTheme.BgBlackBtn)
			.Border(1.6f, s.ToastIsError ? BorderDanger : DeckEditorTheme.LimeBright)
			.Chamfer(10f, 4f, 10f, 4f)
			.Shadow(0f, 6f, 18f, s.ToastIsError ? EgoColor.FromRgba(240, 98, 86, 110) : DeckEditorTheme.LimeGlow))
		{
			ui.Label("dkt_t", s.ToastText).Bold().FontSize(13.5f)
				.Color(s.ToastIsError ? BorderDanger : DeckEditorTheme.LimeBright);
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
			string sub = c.HasType(CardType.QuickPlay) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.2")
				: c.HasType(CardType.Equip) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.3")
				: c.HasType(CardType.Field) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.4")
				: c.HasType(CardType.Ritual) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.5")
				: ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.6");
			return $"【{sub}】";
		}
		if (c.HasType(CardType.Trap))
		{
			string sub = c.HasType(CardType.Counter) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.7")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.8")
				: ViewText.Get("ui.deck.deck_editor.master_race_bracket.sub.9");
			return $"【{sub}】";
		}

		var tags = new List<string>(5) { FormatRaceCn(c.Race) };
		if (c.HasType(CardType.Fusion)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket"));
		if (c.HasType(CardType.Synchro)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.2"));
		if (c.HasType(CardType.Xyz)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.3"));
		if (c.HasType(CardType.Link)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.4"));
		if (c.HasType(CardType.Ritual)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.5"));
		if (c.HasType(CardType.Pendulum)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.6"));
		if (c.HasType(CardType.Tuner)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.7"));
		if (c.HasType(CardType.Flip)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.8"));
		if (c.HasType(CardType.Spirit)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.9"));
		if (c.HasType(CardType.Union)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.10"));
		if (c.HasType(CardType.Dual)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.11"));
		if (c.HasType(CardType.Toon)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.12"));
		if (c.HasType(CardType.Effect)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.13"));
		else if (c.HasType(CardType.Normal)) tags.Add(ViewText.Get("ui.deck.deck_editor.master_race_bracket.14"));
		return $"【{string.Join("/", tags)}】";
	}

	internal static string FormatCardTypeLine(NamedCard c)
	{
		if (c.HasType(CardType.Spell))
		{
			string sub = c.HasType(CardType.QuickPlay) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.2")
				: c.HasType(CardType.Equip) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.3")
				: c.HasType(CardType.Field) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.4")
				: c.HasType(CardType.Ritual) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.5")
				: ViewText.Get("ui.deck.deck_editor.card_type_line.sub.6");
			return ViewText.Format("ui.deck.deck_editor.card_type_line", ("sub", sub));
		}
		if (c.HasType(CardType.Trap))
		{
			string sub = c.HasType(CardType.Counter) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.7")
				: c.HasType(CardType.Continuous) ? ViewText.Get("ui.deck.deck_editor.card_type_line.sub.8")
				: ViewText.Get("ui.deck.deck_editor.card_type_line.sub.9");
			return ViewText.Format("ui.deck.deck_editor.card_type_line.2", ("sub", sub));
		}

		string attr = FormatAttributeCn(c.Attribute);
		string race = FormatRaceCn(c.Race);
		var tags = new List<string>(4);
		if (c.HasType(CardType.Fusion)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.3"));
		if (c.HasType(CardType.Synchro)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.4"));
		if (c.HasType(CardType.Xyz)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.5"));
		if (c.HasType(CardType.Link)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.6"));
		if (c.HasType(CardType.Ritual)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.7"));
		if (c.HasType(CardType.Pendulum)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.8"));
		if (c.HasType(CardType.Tuner)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.9"));
		if (c.HasType(CardType.Effect)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.10"));
		else if (c.HasType(CardType.Normal)) tags.Add(ViewText.Get("ui.deck.deck_editor.card_type_line.11"));

		string lvTag = c.HasType(CardType.Link)
			? $"LINK-{c.Level & 0xFF}"
			: (c.HasType(CardType.Xyz) ? $"☆{c.Level & 0xFF}" : $"★{c.Level & 0xFF}");
		if (c.HasType(CardType.Pendulum))
			lvTag += ViewText.Format("ui.deck.deck_editor.card_type_line.12", ("lscale", c.LScale));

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
		(int)CardAttribute.Earth => ViewText.Get("ui.deck.deck_editor.attribute_cn"),
		(int)CardAttribute.Water => ViewText.Get("ui.deck.deck_editor.attribute_cn.2"),
		(int)CardAttribute.Fire => ViewText.Get("ui.deck.deck_editor.attribute_cn.3"),
		(int)CardAttribute.Wind => ViewText.Get("ui.deck.deck_editor.attribute_cn.4"),
		(int)CardAttribute.Light => ViewText.Get("ui.deck.deck_editor.attribute_cn.5"),
		(int)CardAttribute.Dark => ViewText.Get("ui.deck.deck_editor.attribute_cn.6"),
		(int)CardAttribute.Divine => ViewText.Get("ui.deck.deck_editor.attribute_cn.7"),
		_ => ViewText.Get("ui.deck.deck_editor.attribute_cn.8"),
	};

	internal static string FormatRaceCn(int race) => race switch
	{
		(int)CardRace.Warrior => ViewText.Get("ui.deck.deck_editor.race_cn"),
		(int)CardRace.SpellCaster => ViewText.Get("ui.deck.deck_editor.race_cn.2"),
		(int)CardRace.Fairy => ViewText.Get("ui.deck.deck_editor.race_cn.3"),
		(int)CardRace.Fiend => ViewText.Get("ui.deck.deck_editor.race_cn.4"),
		(int)CardRace.Zombie => ViewText.Get("ui.deck.deck_editor.race_cn.5"),
		(int)CardRace.Machine => ViewText.Get("ui.deck.deck_editor.race_cn.6"),
		(int)CardRace.Aqua => ViewText.Get("ui.deck.deck_editor.race_cn.7"),
		(int)CardRace.Pyro => ViewText.Get("ui.deck.deck_editor.race_cn.8"),
		(int)CardRace.Rock => ViewText.Get("ui.deck.deck_editor.race_cn.9"),
		(int)CardRace.WindBeast => ViewText.Get("ui.deck.deck_editor.race_cn.10"),
		(int)CardRace.Plant => ViewText.Get("ui.deck.deck_editor.race_cn.11"),
		(int)CardRace.Insect => ViewText.Get("ui.deck.deck_editor.race_cn.12"),
		(int)CardRace.Thunder => ViewText.Get("ui.deck.deck_editor.race_cn.13"),
		(int)CardRace.Dragon => ViewText.Get("ui.deck.deck_editor.race_cn.14"),
		(int)CardRace.Beast => ViewText.Get("ui.deck.deck_editor.race_cn.15"),
		(int)CardRace.BeastWarrior => ViewText.Get("ui.deck.deck_editor.race_cn.16"),
		(int)CardRace.Dinosaur => ViewText.Get("ui.deck.deck_editor.race_cn.17"),
		(int)CardRace.Fish => ViewText.Get("ui.deck.deck_editor.race_cn.18"),
		(int)CardRace.SeaSerpent => ViewText.Get("ui.deck.deck_editor.race_cn.19"),
		(int)CardRace.Reptile => ViewText.Get("ui.deck.deck_editor.race_cn.20"),
		(int)CardRace.Psycho => ViewText.Get("ui.deck.deck_editor.race_cn.21"),
		(int)CardRace.DivineBeast => ViewText.Get("ui.deck.deck_editor.race_cn.22"),
		(int)CardRace.CreatorGod => ViewText.Get("ui.deck.deck_editor.race_cn.23"),
		(int)CardRace.Wyrm => ViewText.Get("ui.deck.deck_editor.race_cn.24"),
		(int)CardRace.Cyberse => ViewText.Get("ui.deck.deck_editor.race_cn.25"),
		(int)CardRace.Illusion => ViewText.Get("ui.deck.deck_editor.race_cn.26"),
		_ => ViewText.Get("ui.deck.deck_editor.race_cn.27"),
	};
}
