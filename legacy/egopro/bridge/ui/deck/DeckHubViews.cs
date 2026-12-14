using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 赛博电竞风全屏「我的牌组」大厅（图 1）+ 居中「牌组菜单」饰品总览弹层（图 2）+ 牌组缩略图全览/新建弹窗：
/// - 4–5 列 45° 斜切黑底牌组方卡（首格霓虹主题色「+」新建卡，悬停/激活态呈现主题色发光底晕 + 3 卡扇形封面展台）
/// - 居中满高毛玻璃「牌组菜单」：顶部电光青辉光分割线 + 6 格饰品/构成横向陈列条 + 3 枚纯黑银边椭圆大胶囊按钮 + 底部斜切「取消」
/// - 100% 原创零第三方版权资产与商标
/// </summary>
public static class DeckHubViews
{
	public static void RenderDeckHub(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool isCompact = vpW < 960f || EgoGuiCanvasHost.IsMobilePlatform;

		using (ui.Column("hub_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BgCyberTop).Grad(ui, DeckEditorTheme.BgCyberBot, 135f)
			.ZIndex(70).CapturePointer())
		{
			DeckEditorTheme.RenderCyberBackdrop(ui, vpW, vpH, "hub_bg");

			float padL = 16f + s.SafeLeft;
			float padR = 16f + s.SafeRight;
			float padT = 8f + s.SafeTop;
			float padB = 10f + s.SafeBottom;
			float usableW = MathF.Max(320f, vpW - padL - padR);
			float topBarH = 56f;

			// =================================================================
			// 1. Top Header Bar (Circle Lime Back + "我的牌组" + Deck Counters + Tools)
			// =================================================================
			using (ui.Column("hub_hdr_wrap")
				.Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, topBarH + 4f))
			{
				using (ui.Row("hub_hdr")
					.Size(vpW, topBarH).Pad(6f, padL)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgHeaderBar))
				{
					using (CyberPrimitives.SectionRibbon(ui, "hub_hdr_l", 46f))
					{
						if (DeckEditorTheme.RenderCircleBackButton(ui, "hub_back", 38f))
							cb.RequestExit(false);

						ui.Label("hub_title", s.IsStoryOwnedPoolMode ? ViewText.Get("ui.deck.deck_hub.deck_hub.hub_title") : ViewText.Get("deck_editor.my_decks"))
							.Bold().FontSize(isCompact ? 18f : 21f).Color(EgoColor.White).MinWidth(0f).Ellipsis(1);

						if (s.IsStoryOwnedPoolMode)
						{
							int ownedSpecies = s.OwnedCardCodeSet?.Count ?? 0;
							using (ui.Row("hub_story_pill").Pad(4f, 10f).Align(EgoAlign.Center)
								.Bg(DeckEditorTheme.LimeSelectedTint).Border(1.2f, DeckEditorTheme.Gold).Radius(6f))
							{
								ui.Label("hub_story_pl", ViewText.Format("ui.deck.deck_hub.deck_hub.hub_story_pl", ("owned_species", ownedSpecies)))
									.Bold().FontSize(11.6f).Color(DeckEditorTheme.Gold);
							}
						}
					}

					// Right: Counts + Filter Toggle + Batch Delete Pill + >>> YDKE Import CTA
					int localCount = 0;
					for (int i = 0; i < s.AllDecks.Count; i++)
						if (s.AllDecks[i].IsEditable) localCount++;

					using (ui.Row("hub_hdr_r").Gap(10f).Align(EgoAlign.Center))
					{
						if (!isCompact && CyberPrimitives.ThemeQuickPill(ui, "hub_theme", 34f))
							EgoProThemes.CycleNext(showToast: true, persist: true);

						if (!isCompact)
						{
							using (ui.Row("hub_cnt_r").Gap(5f).Align(EgoAlign.Center))
							{
								CyberIcons.Render(ui, "hub_cnt_ic", CyberIcon.Layers, 16f, DeckEditorTheme.CyanBright);
								ui.Label("hub_cnt_all", ViewText.Format("ui.deck.deck_hub.deck_hub.hub_cnt_all", ("count", s.AllDecks.Count)))
									.Bold().FontSize(16f).Color(DeckEditorTheme.TextPrimary);
							}
							using (ui.Row("hub_loc_r").Gap(4f).Align(EgoAlign.Center))
							{
								CyberIcons.Render(ui, "hub_loc_ic", CyberIcon.Star, 14f, DeckEditorTheme.CyanBright);
								ui.Label("hub_cnt_loc", ViewText.Format("ui.deck.deck_hub.deck_hub.hub_cnt_loc", ("local_count", localCount)))
									.Bold().FontSize(14f).Color(DeckEditorTheme.CyanBright);
							}
						}

						// Batch Manage Oval Pill (SVG Trash2 / Check)
						if (DeckEditorTheme.RenderOvalPillButton(
							ui, "hub_batch",
							s.BatchSelectMode ? ViewText.Get("ui.deck.deck_hub.deck_hub.hub_batch") : ViewText.Get("ui.deck.deck_hub.deck_hub.hub_batch.2"),
							isCompact ? 98f : 116f, 34f,
							activeLime: s.BatchSelectMode,
							fontSize: 13f,
							icon: s.BatchSelectMode ? CyberIcon.Check : CyberIcon.Trash2))
						{
							s.BatchSelectMode = !s.BatchSelectMode;
							if (!s.BatchSelectMode)
								s.BatchSelectedIds.Clear();
						}

						// Right Cyan Chevron CTA (Original EgoPro YDKE / Clipboard Import)
						using var impBtn = ui.Row("hub_imp_cta")
							.Height(36f).Pad(0f, 14f).Gap(8f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(DeckEditorTheme.BgBlackBtn)
							.Border(1.4f, DeckEditorTheme.SilverBorder)
							.Chamfer(10f, 10f, 10f, 10f)
							.Interactive();
						if (impBtn.Result().Hovered)
						{
							ref EgoNodeStyle st = ref ui.Arena.Get(impBtn.NodeIndex).Style;
							st.BorderColor = DeckEditorTheme.CyanBright;
							st.Background = CyberTokens.BgBlackBtnHover;
						}
						ui.Label("hub_imp_arr", ">>>").Bold().FontSize(15f).Color(DeckEditorTheme.CyanBright);
						ui.Label("hub_imp_txt", isCompact ? "YDKE" : ViewText.Get("ui.deck.deck_hub.deck_hub.hub_imp_txt")).Bold().FontSize(13.5f).Color(DeckEditorTheme.TextPrimary);
						if (impBtn.Clicked())
						{
							s.YdkeInputText = "";
							s.RequestFocusYdke = true;
							s.YdkeModalOpen = true;
						}
					}
				}

				// Thin metallic cyan header separator
				using (ui.Div("hub_hdr_line").Size(vpW, 1.5f).Bg(DeckEditorTheme.CyanHairline)) { }
			}

			// =================================================================
			// 2. Filter Strip + Main Deck Tile Grid
			// =================================================================
			float contentTop = padT + topBarH + 14f;
			float footerH = 62f;
			float usedFilterH = 0f;

			using (ui.Column("hub_body")
				.Position(EgoPosition.Absolute).Inset(contentTop, padL)
				.Size(usableW, MathF.Max(200f, vpH - contentTop - footerH - padB)).Gap(10f))
			{
				// Row A: Search input + Source Filter pills + Local Group chips
				using (ui.Row("hub_flt_row").Width(usableW).Height(38f).Shrink(0f).Gap(10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					// Search Input Box
					float searchW = isCompact ? MathF.Min(210f, usableW * 0.45f) : Math.Clamp(usableW * 0.28f, 240f, 360f);
					using (ui.Row("hub_s_wrap").Size(searchW, 34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var sSlot = ui.Div("hub_s_slot").Grow(1f).Height(34f)
							.Bg(DeckEditorTheme.BgInputDark)
							.Border(1.2f, DeckEditorTheme.SilverBorderDim).Radius(6f))
						{
							s.DeckSearchRect = ui.GetLastRect(ui.Arena.Get(sSlot.NodeIndex).Id);
						}
						if (!string.IsNullOrEmpty(s.DeckSearchText))
						{
							if (CyberPrimitives.CompactIconButton(ui, "hub_s_clr", CyberIcon.X, 30f, 32f,
								borderColor: DeckEditorTheme.SilverBorder, iconColor: DeckEditorTheme.TextMuted, iconSize: 14f, radius: 5f))
							{
								s.DeckSearchText = "";
								s.DeckModalScroll.ResetScroll();
							}
						}
					}

					// Source Filter Pills
					using (ui.Row("hub_src_pills").Grow(1f).Height(34f).Gap(6f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
					{
						(string Id, string Lbl)[] srcTabs =
						[
							("all", ViewText.Get("ui.deck.deck_hub.deck_hub.src_tabs")),
							("local", ViewText.Get("ui.deck.deck_hub.deck_hub.src_tabs.2")),
							("external", ViewText.Get("ui.deck.deck_hub.deck_hub.src_tabs.3")),
							("builtin", ViewText.Get("ui.deck.deck_hub.deck_hub.src_tabs.4")),
						];
						foreach ((string id, string lbl) in srcTabs)
						{
							bool on = s.DeckModalFilter == id;
							if (DeckEditorTheme.RenderOvalPillButton(ui, $"hsrc_{id}", lbl, isCompact ? 76f : 94f, 30f, activeLime: on, fontSize: 12.5f))
							{
								s.DeckModalFilter = id;
								if (id != "local" && id != "all")
									s.DeckGroupFilter = "";
								s.DeckModalScroll.ResetScroll();
							}
						}

						// Local Group Chips (inline when groups exist)
						if (!isCompact && s.LocalGroups.Count > 0 && s.DeckModalFilter is "all" or "local")
						{
							using (ui.Div("hgrp_sep").Size(1.5f, 20f).Bg(DeckEditorTheme.SilverBorderDim)) { }
							if (RenderMiniFilterTag(ui, "hgrp_all", ViewText.Get("ui.deck.deck_hub.deck_hub.hgrp_all"), s.DeckGroupFilter == ""))
							{
								s.DeckGroupFilter = "";
								s.DeckModalScroll.ResetScroll();
							}
							if (RenderMiniFilterTag(ui, "hgrp_rt", ViewText.Get("ui.deck.deck_hub.deck_hub.hgrp_rt"), s.DeckGroupFilter == "__root__"))
							{
								s.DeckGroupFilter = "__root__";
								s.DeckModalScroll.ResetScroll();
							}
							for (int gi = 0; gi < s.LocalGroups.Count; gi++)
							{
								string grp = s.LocalGroups[gi];
								if (RenderMiniFilterTag(ui, $"hgrp_{gi}", grp, string.Equals(s.DeckGroupFilter, grp, StringComparison.OrdinalIgnoreCase)))
								{
									s.DeckGroupFilter = grp;
									s.DeckModalScroll.ResetScroll();
								}
							}
						}
					}
				}
				usedFilterH += 48f;

				// Optional Batch Operations Bar
				if (s.BatchSelectMode)
				{
					using (ui.Row("hub_batch_bar").Width(usableW).Height(42f).Shrink(0f).Pad(4f, 12f).Gap(10f)
						.Align(EgoAlign.Center)
						.Bg(DeckEditorTheme.LimeSelectedTint)
						.Border(1.5f, DeckEditorTheme.Lime).Chamfer(8f, 8f, 8f, 8f))
					{
						ui.Label("hbb_cnt", ViewText.Format("ui.deck.deck_hub.deck_hub.hbb_cnt", ("count", s.BatchSelectedIds.Count)))
							.Bold().FontSize(13.5f).Color(DeckEditorTheme.LimeBright);

						using (var gslot = ui.Div("hbb_gslot").Width(MathF.Min(260f, usableW * 0.3f)).Height(30f)
							.Bg(DeckEditorTheme.BgInputDark).Border(1.1f, DeckEditorTheme.SilverBorder).Radius(5f))
						{
							s.BatchMoveGroupRect = ui.GetLastRect(ui.Arena.Get(gslot.NodeIndex).Id);
						}

						bool hasSel = s.BatchSelectedIds.Count > 0;
						if (DeckEditorTheme.RenderOvalPillButton(ui, "hbb_mv", ViewText.Get("ui.deck.deck_hub.deck_hub.hbb_mv"), 96f, 30f, activeLime: false, borderOverride: hasSel ? DeckEditorTheme.CyanBright : DeckEditorTheme.SilverBorderDim, fontSize: 12.5f) && hasSel)
						{
							cb.BatchMoveDecks([.. s.BatchSelectedIds], s.BatchMoveGroupText);
							s.BatchSelectedIds.Clear();
						}
						if (DeckEditorTheme.RenderOvalPillButton(ui, "hbb_del", ViewText.Get("ui.deck.deck_hub.deck_hub.hbb_del"), 96f, 30f, activeLime: false, borderOverride: hasSel ? DeckEditorTheme.Danger : DeckEditorTheme.SilverBorderDim, fontSize: 12.5f) && hasSel)
						{
							cb.BatchDeleteDecks([.. s.BatchSelectedIds]);
							s.BatchSelectedIds.Clear();
						}
					}
					usedFilterH += 52f;
				}

				// Filter decks list
				List<DeckListItem> filtered = FilterDecks(s);
				bool showAddTile = !s.BatchSelectMode;
				int totalCells = filtered.Count + (showAddTile ? 1 : 0);

				float gridH = MathF.Max(180f, vpH - contentTop - footerH - padB - usedFilterH);
				int cols = usableW >= 1160f ? 5 : (usableW >= 880f ? 4 : (usableW >= 600f ? 3 : 2));
				float colGap = isCompact ? 12f : 18f;
				float rowGap = isCompact ? 12f : 18f;
				float cellW = MathF.Floor((usableW - 14f - colGap * (cols - 1)) / cols);
				float cellH = Math.Clamp(MathF.Floor(cellW * 0.94f), 164f, 232f);

				string currentDeckId = s.Session?.DeckId ?? "";
				DeckCosmeticsCatalog? cosmetics = cb.GetCosmeticsCatalog();

				EgoVirtualGrid.Render(
					ui, host, "hub_deck_vg", s.DeckModalScroll,
					totalItemCount: totalCells,
					columnCount: cols,
					cellHeight: cellH,
					rowGap: rowGap,
					colGap: colGap,
					viewportWidth: usableW,
					viewportHeight: gridH,
					renderCell: (u, idx, cw, ch) =>
					{
						if (showAddTile && idx == 0)
						{
							RenderNewDeckPlusTile(u, s, cw, ch);
							return;
						}

						int deckIdx = showAddTile ? idx - 1 : idx;
						if ((uint)deckIdx >= (uint)filtered.Count)
							return;

						DeckListItem d = filtered[deckIdx];
						bool isCur = string.Equals(d.Id, currentDeckId, StringComparison.OrdinalIgnoreCase);
						bool isBatchSel = s.BatchSelectMode && s.BatchSelectedIds.Contains(d.Id);
						RenderDeckHubTile(u, host, s, cb, cosmetics, d, isCur, isBatchSel, cw, ch);
					},
					allowScroll: !s.HasDeckHubChildOverlayOpen);
			}

			// =================================================================
			// 3. Bottom-Right Angled Chamfered Footer Bar (Screenshot 0 Signature!)
			// =================================================================
			float barW = isCompact ? MathF.Min(vpW - 16f, 440f) : Math.Clamp(vpW * 0.56f, 520f, 760f);
			float btnW = MathF.Floor((barW - 56f) * 0.5f);
			using (ui.Row("hub_footer")
				.Position(EgoPosition.Absolute).Inset(vpH - footerH, vpW - barW)
				.Size(barW, footerH).Pad(10f, 22f).Gap(14f)
				.Justify(EgoJustify.End).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(1.4f, DeckEditorTheme.CyanHairline)
				.Chamfer(24f, 0f, 0f, 0f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "hub_ft_clip", ViewText.Get("ui.deck.deck_hub.deck_hub.hub_ft_clip"), btnW, 40f, primary: false, fontSize: 14f))
				{
					cb.CreateNewDeck("", true);
				}

				string curLbl = s.Session is not null
					? ViewText.Format("ui.deck.deck_hub.deck_hub.cur_lbl", ("truncate", Truncate(s.Session.DeckName, 10)))
					: ViewText.Get("ui.deck.deck_hub.deck_hub.cur_lbl.2");
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "hub_ft_cur", curLbl, btnW, 40f, primary: true, fontSize: 14f))
				{
					s.DeckHubOpen = false;
				}
			}
		}

		// Centered Deck Menu Overlay (Screenshot 1)
		if (!string.IsNullOrEmpty(s.DeckMenuTargetId))
			RenderDeckMenuOverlay(ui, host, s, cb);

		// Visual Deck Preview Overlay (from "查看牌组 / 复制 / 删除")
		if (s.DeckVisualPreviewOpen)
			RenderDeckVisualPreviewModal(ui, host, s, cb);

		// New Deck Prompt Modal (from clicking big "+" card)
		if (s.NewDeckPromptOpen)
			RenderNewDeckPromptModal(ui, host, s, cb);
	}

	private static void RenderNewDeckPlusTile(EgoUi ui, DeckEditorState s, float cw, float ch)
	{
		using var tile = ui.Column("hub_plus_tile")
			.Size(cw, ch).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(10f)
			.Bg(DeckEditorTheme.BgBlackBtn)
			.Border(1.4f, DeckEditorTheme.SilverBorder)
			.Chamfer(13f, 13f, 13f, 13f)
			.Interactive();

		bool hov = tile.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(tile.NodeIndex).Style;
			st.Background = DeckEditorTheme.LimeTileTop;
			st.GradientEnd = DeckEditorTheme.LimeTileBot;
			st.GradientAngleDeg = 90f;
			st.BorderWidth = 2.2f;
			st.BorderColor = DeckEditorTheme.LimeBright;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, DeckEditorTheme.LimeGlow);
		}

		float circleSz = Math.Clamp(MathF.Min(cw, ch) * 0.36f, 54f, 76f);
		using (ui.Row("hub_plus_c").Size(circleSz, circleSz).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(6, 12, 8, 220))
			.Border(2.5f, hov ? DeckEditorTheme.LimeBright : DeckEditorTheme.Lime)
			.Radius(circleSz * 0.5f))
		{
			ui.Label("hub_plus_g", "+").Bold().FontSize(circleSz * 0.62f).Color(hov ? DeckEditorTheme.LimeBright : DeckEditorTheme.Lime);
		}

		ui.Label("hub_plus_t", ViewText.Get("ui.deck.deck_hub.new_deck_plus_tile.hub_plus_t")).Bold().FontSize(13.5f).Color(hov ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted);

		if (tile.Clicked())
		{
			s.NewDeckNameText = "";
			s.NewDeckPromptOpen = true;
		}
	}

	private static void RenderDeckHubTile(
		EgoUi ui,
		EgoGuiCanvasHost host,
		DeckEditorState s,
		DeckEditorViews.Callbacks cb,
		DeckCosmeticsCatalog? cosmetics,
		DeckListItem d,
		bool isCur,
		bool isBatchSel,
		float cw,
		float ch)
	{
		using var tile = ui.Column("hub_dtile")
			.Size(cw, ch).Shrink(0f).Pad(10f, 10f).Gap(4f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(DeckEditorTheme.BgBlackBtn)
			.Border(1.4f, DeckEditorTheme.SilverBorder)
			.Chamfer(13f, 13f, 13f, 13f)
			.Interactive();

		EgoWidgetResult res = tile.Result();
		bool activeGlow = res.Hovered || isCur || isBatchSel;
		if (activeGlow)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(tile.NodeIndex).Style;
			st.Background = DeckEditorTheme.LimeTileTop;
			st.GradientEnd = DeckEditorTheme.LimeTileBot;
			st.GradientAngleDeg = 90f;
			st.BorderWidth = res.Hovered || isBatchSel ? 2.4f : 1.9f;
			st.BorderColor = res.Hovered ? DeckEditorTheme.LimeBright : DeckEditorTheme.Lime;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, DeckEditorTheme.LimeGlow);
		}

		// Top Row: Active/Batch indicator (left) + Format/Source cyber badge (right, like "STANDARD" in Screenshot 0)
		using (ui.Row("hdt_top").Width(cw - 20f).Height(22f).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			if (s.BatchSelectMode)
			{
				if (d.IsEditable)
				{
					using (ui.Row("hdt_chk").Size(22f, 22f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(isBatchSel ? DeckEditorTheme.Lime : DeckEditorTheme.BgBlackBtn)
						.Border(1.4f, DeckEditorTheme.Lime).Radius(4f))
					{
						if (isBatchSel)
							CyberIcons.Render(ui, "hdt_ckt", CyberIcon.Check, 13f, DeckEditorTheme.LimeTextDark);
					}
				}
				else
				{
					CyberIcons.Render(ui, "hdt_lk", CyberIcon.Lock, 13f, DeckEditorTheme.TextDim);
				}
			}
			else if (isCur)
			{
				ui.Label("hdt_cur", ViewText.Get("ui.deck.deck_hub.deck_hub_tile.hdt_cur")).Bold().FontSize(11.5f).Color(DeckEditorTheme.LimeBright);
			}
			else
			{
				using (ui.Div("hdt_sp").Size(4f, 4f)) { }
			}

			(string badgeLbl, EgoColor badgeCol) = ResolveSourceBadge(d);
			EgoColor badgeReadable = CyberTokens.ReadableAccent(badgeCol);
			using (ui.Row("hdt_bdg").Height(20f).Pad(0f, 7f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.IsLight ? badgeReadable.WithAlpha(0.10f) : EgoColor.FromRgba(12, 26, 46, 210))
				.Border(1f, badgeReadable).Radius(10f))
			{
				ui.Label("hdt_bdgt", badgeLbl).Bold().FontSize(10.5f).Color(badgeReadable).NoWrap();
			}
		}

		// Center: 3-Card #pickup Fan + Procedural Deck Case Showcase
		float showcaseW = cw - 24f;
		float labelH = ui.MeasureText(d.Name.AsSpan(), 14f, bold: true).Y + ui.MeasureText("主 40".AsSpan(), 11f).Y;
		float showcaseH = MathF.Max(50f, ch - 56f - labelH);
		EgoColor caseCol = DeckEditorTheme.ResolveDeckCaseColor(cosmetics, d.Id);
		DeckEditorTheme.RenderDeckShowcaseGraphic(ui, "hdt_gfx", showcaseW, showcaseH, caseCol, d.PickupCodes, cb);

		// Bottom: Centered Deck Name + subtle count
		using (ui.Column("hdt_bot").Width(cw - 16f).Shrink(0f).Align(EgoAlign.Center).Gap(1f))
		{
			ui.Label("hdt_nm", d.Name).MaxWidth(cw - 28f).Ellipsis().MaxLines(1).Bold().FontSize(14f)
				.Color(activeGlow ? (CyberTokens.IsLight ? DeckEditorTheme.LimeBright : EgoColor.White) : DeckEditorTheme.TextPrimary);
			ui.Label("hdt_cnt", ViewText.Format("ui.deck.deck_hub.deck_hub_tile.hdt_cnt", ("main_count", d.MainCount), ("extra_count", d.ExtraCount), ("side_count", d.SideCount)))
				.MaxWidth(cw - 28f).Ellipsis().MaxLines(1).FontSize(11f).Color(activeGlow ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted);
		}

		// Click Interactions
		if (!s.HasDeckHubChildOverlayOpen)
		{
			if (s.BatchSelectMode)
			{
				if (res.Clicked && d.IsEditable)
				{
					if (isBatchSel) s.BatchSelectedIds.Remove(d.Id);
					else s.BatchSelectedIds.Add(d.Id);
				}
			}
			else if (host.IsDoubleClicked(res))
			{
				cb.OpenDeck(d.Id);
				s.DeckMenuTargetId = "";
				s.DeckHubOpen = false;
			}
			else if (res.Clicked)
			{
				cb.PreviewDeck(d.Id);
				s.DeckMenuTargetId = d.Id;
			}
		}
	}

	// =========================================================================
	// Screenshot 1: Centered Full-Height "牌组菜单" Overlay
	// =========================================================================

	private static void RenderDeckMenuOverlay(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		DeckListItem? target = null;
		for (int i = 0; i < s.AllDecks.Count; i++)
		{
			if (string.Equals(s.AllDecks[i].Id, s.DeckMenuTargetId, StringComparison.OrdinalIgnoreCase))
			{
				target = s.AllDecks[i];
				break;
			}
		}

		if (target is null)
		{
			s.DeckMenuTargetId = "";
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float colW = Math.Clamp(vpW * 0.52f, 360f, 660f);
		float colX = (vpW - colW) * 0.5f;

		// Fullscreen darkened backdrop
		using (ui.Div("dmenu_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(74).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(colX, 0f, colW, vpH).Contains(host.PointerPosCanvas))
				s.DeckMenuTargetId = "";
		}

		DeckCosmeticsCatalog? cosmetics = cb.GetCosmeticsCatalog();
		EgoColor caseCol = DeckEditorTheme.ResolveDeckCaseColor(cosmetics, target.Id);
		DeckCustomAppearanceOverride ov = cosmetics?.GetDeckOverride(target.Id) ?? new DeckCustomAppearanceOverride();

		// Full-height centered dark steel glass column (Screenshot 1!)
		using (ui.Column("dmenu_col")
			.Position(EgoPosition.Fixed).Inset(0f, colX).Size(colW, vpH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(18f).ZIndex(76)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim)
			.Shadow(0f, 0f, 36f, MainLobbyViews.Shade)
			.CapturePointer())
		{
			float innerW = colW - 44f;

			// Header: "牌组菜单" + Glowing Electric-Cyan Horizontal Divider
			using (ui.Column("dmenu_hdr").Width(colW).Shrink(0f).Align(EgoAlign.Center).Gap(12f))
			{
				ui.Label("dmenu_ttl", ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_ttl")).Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
				DeckEditorTheme.RenderCyanGlowDivider(ui, "dmenu_div", colW);
			}

			// Deck Format Badge + Bold Name
			using (ui.Row("dmenu_name_row").Gap(10f).Align(EgoAlign.Center).Shrink(0f))
			{
				(string badgeLbl, EgoColor badgeCol) = ResolveSourceBadge(target);
				using (ui.Row("dmenu_bdg").Height(26f).Pad(0f, 10f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgInputDark).Border(1.4f, badgeCol).Radius(13f))
				{
					ui.Label("dmenu_bdgt", badgeLbl).Bold().FontSize(12.5f).Color(badgeCol);
				}
				ui.Label("dmenu_name", Truncate(target.Name, 22)).Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
			}

			// 6-Slot Horizontal Accessories & Summary Showcase Strip (EXACTLY like Screenshot 1!)
			float slotGap = 8f;
			float smallSlotW = Math.Clamp((innerW - 110f - slotGap * 5f) / 5f, 52f, 82f);
			float stripH = MathF.Max(82f, smallSlotW + 14f);
			using (ui.Row("dmenu_strip").Width(innerW).Height(stripH).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(slotGap))
			{
				// Slot 0: 3-card #pickup Fan + Deck Box
				DeckEditorTheme.RenderDeckShowcaseGraphic(ui, "dm_sh_fan", 104f, stripH, caseCol, target.PickupCodes, cb);

				// Slot 1: Field / 场地
				RenderAccessoryPreviewSlot(ui, "dm_acc_fld", smallSlotW, smallSlotW, ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_fld"),
					string.IsNullOrEmpty(ov.MatPath) ? ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_fld.2") : "BYOD", DeckEditorTheme.CyanBright, null);

				// Slot 2: Case / 卡盒
				RenderAccessoryPreviewSlot(ui, "dm_acc_cs", smallSlotW, smallSlotW, ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_cs"),
					ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_cs.2"), caseCol, null);

				// Slot 3: Protector / 卡套 (with "EX" tag like Screenshot 1!)
				RenderAccessoryPreviewSlot(ui, "dm_acc_pr", smallSlotW, smallSlotW, ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_pr"),
					string.IsNullOrEmpty(ov.CardBackPath) ? ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_pr.2") : "BYOD", DeckEditorTheme.Gold, "EX");

				// Slot 4: Mate / 搭档
				RenderAccessoryPreviewSlot(ui, "dm_acc_mt", smallSlotW, smallSlotW, ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_mt"),
					ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dm_acc_mt.2"), DeckEditorTheme.Violet, null);

				// Slot 5: Deck Counts Coin Badge
				using (ui.Column("dm_acc_cnt").Size(smallSlotW, smallSlotW).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(2f)
					.Bg(CyberTokens.BgSettingCard)
					.Border(1.4f, DeckEditorTheme.Gold).Radius(smallSlotW * 0.5f))
				{
					ui.Label("dmac_1", $"{target.MainCount}").Bold().FontSize(17f).Color(DeckEditorTheme.Gold);
					ui.Label("dmac_2", ViewText.Format("ui.deck.deck_hub.deck_menu_overlay.dmac_2", ("extra_count", target.ExtraCount), ("side_count", target.SideCount))).FontSize(10f).Color(DeckEditorTheme.TextMuted);
				}
			}

			// Subtle horizontal divider above action stack
			using (ui.Div("dmenu_mid_ln").Size(innerW, 1f).Bg(DeckEditorTheme.SilverBorderDim)) { }

			// 3 Large Stacked Black Silver-Bordered Oval Pill Buttons (Screenshot 1!)
			float pillW = MathF.Min(innerW - 24f, 470f);
			using (ui.Column("dmenu_btns").Width(pillW).Shrink(0f).Gap(14f).Align(EgoAlign.Center))
			{
				if (DeckEditorTheme.RenderOvalPillButton(ui, "dmenu_edit", ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_edit"), pillW, 48f, fontSize: 16f))
				{
					cb.OpenDeck(target.Id);
					s.DeckMenuTargetId = "";
					s.DeckHubOpen = false;
				}

				if (DeckEditorTheme.RenderOvalPillButton(ui, "dmenu_cosm", target.IsEditable ? ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_cosm") : ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_cosm.2"), pillW, 48f, fontSize: 16f))
				{
					if (target.IsEditable)
					{
						cb.OpenDeck(target.Id);
					}
					else
					{
						cb.DuplicateOrCloneDeck(target.Id);
					}
					s.DeckMenuTargetId = "";
					cb.OpenCosmetics();
				}

				if (DeckEditorTheme.RenderOvalPillButton(ui, "dmenu_view", ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_view"), pillW, 48f, fontSize: 16f))
				{
					cb.PreviewDeck(target.Id);
					s.DeckMenuTargetId = "";
					s.DeckVisualPreviewOpen = true;
				}

				if (DeckEditorTheme.RenderOvalPillButton(ui, "dmenu_duel", ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_duel"), pillW, 44f, borderOverride: DeckEditorTheme.Lime, fontSize: 15f, icon: CyberIcon.Swords))
				{
					cb.OpenDeck(target.Id);
					s.DeckMenuTargetId = "";
					s.DeckHubOpen = false;
					cb.RequestExit(true);
				}
			}

			// Bottom Chamfered "取消" Button with Acid-Lime Top-Left Slash
			using (ui.Div("dmenu_sp").Height(8f).Shrink(0f)) { }
			if (DeckEditorTheme.RenderChamferSlashButton(ui, "dmenu_cancel", ViewText.Get("ui.deck.deck_hub.deck_menu_overlay.dmenu_cancel"), pillW, 44f, primary: false, fontSize: 15.5f))
				s.DeckMenuTargetId = "";
		}
	}

	private static void RenderAccessoryPreviewSlot(
		EgoUi ui,
		string id,
		float w,
		float h,
		string title,
		string sub,
		EgoColor accent,
		string? topRightPill)
	{
		using (ui.Column(id).Size(w, h).Shrink(0f).Pad(4f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(3f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.2f, EgoColor.FromRgba(accent.R, accent.G, accent.B, 175))
			.Radius(6f))
		{
			if (!string.IsNullOrEmpty(topRightPill))
			{
				using (ui.Row($"{id}_tr").Position(EgoPosition.Absolute).Inset(2f, MathF.Max(2f, w - 26f)).Size(24f, 15f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1f, DeckEditorTheme.SilverBorder).Radius(3f))
				{
					ui.Label($"{id}_trt", topRightPill).Bold().FontSize(9.5f).Color(EgoColor.White);
				}
			}

			using (ui.Div($"{id}_sw").Size(MathF.Min(28f, w * 0.44f), MathF.Min(22f, h * 0.34f))
				.Bg(accent).Grad(ui, EgoColor.FromRgba((byte)(accent.R / 3), (byte)(accent.G / 3), (byte)(accent.B / 3), 240), 135f)
				.Border(1f, EgoColor.White).Chamfer(4f, 4f, 4f, 4f))
			{ }
			ui.Label($"{id}_t", title).Bold().FontSize(11.5f).Color(DeckEditorTheme.TextPrimary);
			ui.Label($"{id}_s", sub).FontSize(10f).Color(DeckEditorTheme.TextMuted);
		}
	}

	// =========================================================================
	// Visual 2D Thumbnail Preview + Copy/Clone/Delete Modal (from "查看牌组/复制/删除")
	// =========================================================================

	private static void RenderDeckVisualPreviewModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		DeckPreviewData? pv = s.DeckPreview;
		if (pv is null)
		{
			s.DeckVisualPreviewOpen = false;
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 56f, 380f, 1080f);
		float modalH = Math.Clamp(vpH - 52f, 420f, 780f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

		using (ui.Div("dvp_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.DeckVisualPreviewOpen = false;
		}

		using (ui.Column("dvp_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(16f).Gap(10f).ZIndex(80)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 36f, MainLobbyViews.Shade).CapturePointer())
		{
			float innerW = modalW - 32f;

			// Header + Cyan Divider
			using (ui.Row("dvp_hdr").Width(innerW).Height(40f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("dvp_ttl", ViewText.Format("ui.deck.deck_hub.deck_visual_preview_modal.dvp_ttl", ("truncate", Truncate(pv.DisplayName, 24)))).Bold().FontSize(18f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "dvp_cls", 34f))
					s.DeckVisualPreviewOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "dvp_div", innerW);

			// Breakdown Summary Strip
			DeckBreakdownStats b = pv.Breakdown;
			using (ui.Row("dvp_meta").Width(innerW).Height(34f).Shrink(0f).Pad(0f, 10f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(DeckEditorTheme.BgSteelDeep).Border(1f, DeckEditorTheme.SilverBorderDim).Radius(6f))
			{
				ui.Label("dvp_m1", ViewText.Format("ui.deck.deck_hub.deck_visual_preview_modal.dvp_m1", ("main_total", b.MainTotal), ("main_monsters", b.MainMonsters), ("main_spells", b.MainSpells), ("main_traps", b.MainTraps), ("extra_total", b.ExtraTotal), ("side_total", b.SideTotal)))
					.Bold().FontSize(13.5f).Color(DeckEditorTheme.CyanBright);
				ui.Label("dvp_m2", pv.IsEditable ? ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_m2") : ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_m2.2"))
					.FontSize(12.5f).Color(pv.IsEditable ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted);
			}

			// Scrollable 10-Column Visual Thumbnail Spread
			float spreadH = MathF.Max(180f, modalH - 188f);
			EgoClampedScroll.Render(ui, host, "dvp_sc", s.DeckPreviewScroll, innerW, spreadH, (u, cw) =>
			{
				using (u.Column("dvp_spr").Width(cw).Shrink(0f).Gap(12f))
				{
					RenderPreviewGrid(u, cb, ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_sc"), DeckEditorTheme.CyanBright, pv.Main, cw);
					if (pv.Extra.Length > 0)
						RenderPreviewGrid(u, cb, ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_sc.2"), DeckEditorTheme.Violet, pv.Extra, cw);
					if (pv.Side.Length > 0)
						RenderPreviewGrid(u, cb, ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_sc.3"), DeckEditorTheme.Gold, pv.Side, cw);
				}
			});

			// Sticky Bottom Action Bar: Delete (left) + Copy/Clone + Open Editor + Close (center/right)
			using (ui.Row("dvp_foot").Width(innerW).Height(44f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(10f))
			{
				if (pv.IsEditable)
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "dvp_del", ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_del"), 142f, 40f, danger: true, fontSize: 13.5f, icon: CyberIcon.Trash2))
					{
						cb.DeleteLocalDeck(pv.DeckId);
						s.DeckVisualPreviewOpen = false;
					}
				}
				else
				{
					using (ui.Div("dvp_sp").Size(10f, 10f)) { }
				}

				using (ui.Row("dvp_acts").Gap(10f).Align(EgoAlign.Center))
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "dvp_dup", pv.IsEditable ? ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_dup") : ViewText.Get("deck_editor.clone_local"), 148f, 40f, primary: false, fontSize: 14f))
					{
						cb.DuplicateOrCloneDeck(pv.DeckId);
						s.DeckVisualPreviewOpen = false;
						s.DeckHubOpen = false;
					}

					if (DeckEditorTheme.RenderChamferSlashButton(ui, "dvp_open", ViewText.Get("ui.deck.deck_hub.deck_visual_preview_modal.dvp_open"), 156f, 40f, primary: true, fontSize: 14.5f))
					{
						cb.OpenDeck(pv.DeckId);
						s.DeckVisualPreviewOpen = false;
						s.DeckHubOpen = false;
					}
				}
			}
		}
	}

	private static void RenderPreviewGrid(EgoUi ui, DeckEditorViews.Callbacks cb, string title, EgoColor accent, int[] codes, float width)
	{
		ui.Label($"dvpg_h_{title}", $"{title}  {codes.Length}").Bold().FontSize(14f).Color(accent);
		const int cols = 10;
		const float gap = 5f;
		float cardW = MathF.Max(34f, MathF.Floor((width - gap * (cols - 1)) / cols));
		float cardH = MathF.Floor(cardW * 1.44f);

		using (ui.Row($"dvpg_g_{title}").Width(width).Wrap().Gap(gap))
		{
			for (int i = 0; i < codes.Length; i++)
			{
				int code = codes[i];
				NamedCard? nc = cb.LookupCard(code);
				int ct = nc?.Type ?? 0;
				ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, ct, nc?.Attribute ?? 0, false);
				using (ui.Key(i))
					DeckEditorViews.RenderArtCardBox(
						ui, "dvpc", cardW, cardH, tex,
						DuelHudPrompts.GetCardFrameBg(ct),
						DuelHudPrompts.GetCardFrameBorder(ct),
						3, -1, -1, borderW: 1.1f);
			}
		}
	}

	// =========================================================================
	// New Deck Prompt Modal (Triggered by the big Acid-Lime "+" Tile)
	// =========================================================================

	private static void RenderNewDeckPromptModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(500f, vpW - 40f);
		float h = 236f;
		float x = (vpW - w) * 0.5f;
		float y = (vpH - h) * 0.5f;

		using (ui.Div("ndp_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(80).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, w, h).Contains(host.PointerPosCanvas))
				s.NewDeckPromptOpen = false;
		}

		using (ui.Column("ndp_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(18f).Gap(12f).ZIndex(82)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.Lime).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 14f, 32f, MainLobbyViews.Shade).CapturePointer())
		{
			float innerW = w - 36f;
			ui.Label("ndp_ttl", ViewText.Get("ui.deck.deck_hub.new_deck_prompt_modal.ndp_ttl")).Bold().FontSize(18f).Color(DeckEditorTheme.TextPrimary);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "ndp_div", innerW);

			ui.Label("ndp_lbl", ViewText.Get("ui.deck.deck_hub.new_deck_prompt_modal.ndp_lbl")).FontSize(13f).Color(DeckEditorTheme.TextMuted);
			using (var slot = ui.Div("ndp_slot").Width(innerW).Height(38f)
				.Bg(DeckEditorTheme.BgInputDark).Border(1.3f, DeckEditorTheme.Lime).Radius(6f))
			{
				s.NewDeckNameRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
			}

			using (ui.Row("ndp_btns").Width(innerW).Height(42f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(10f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ndp_can", ViewText.Get("ui.deck.deck_hub.new_deck_prompt_modal.ndp_can"), 112f, 38f, fontSize: 14f))
					s.NewDeckPromptOpen = false;

				using (ui.Row("ndp_r").Gap(10f))
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "ndp_clip", ViewText.Get("ui.deck.deck_hub.new_deck_prompt_modal.ndp_clip"), 156f, 38f, fontSize: 13.5f))
					{
						cb.CreateNewDeck(s.NewDeckNameText, true);
					}

					if (DeckEditorTheme.RenderChamferSlashButton(ui, "ndp_ok", ViewText.Get("ui.deck.deck_hub.new_deck_prompt_modal.ndp_ok"), 148f, 38f, primary: true, fontSize: 14f))
					{
						cb.CreateNewDeck(s.NewDeckNameText, false);
					}
				}
			}
		}
	}

	private static List<DeckListItem> FilterDecks(DeckEditorState s)
	{
		string kw = (s.DeckSearchText ?? "").Trim();
		var list = new List<DeckListItem>(s.AllDecks.Count);
		for (int i = 0; i < s.AllDecks.Count; i++)
		{
			DeckListItem d = s.AllDecks[i];
			bool pass = s.DeckModalFilter switch
			{
				"local" => d.IsEditable,
				"external" => d.SourceKind is "external_user" or "external_ai",
				"builtin" => d.SourceKind == "builtin",
				_ => true,
			};
			if (!pass) continue;

			if (!string.IsNullOrEmpty(s.DeckGroupFilter))
			{
				if (!d.IsEditable) continue;
				if (s.DeckGroupFilter == "__root__" && !string.IsNullOrEmpty(d.Group)) continue;
				if (s.DeckGroupFilter != "__root__" && !string.Equals(d.Group, s.DeckGroupFilter, StringComparison.OrdinalIgnoreCase)) continue;
			}

			if (kw.Length > 0 &&
				!d.DisplayName.Contains(kw, StringComparison.OrdinalIgnoreCase) &&
				!d.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) &&
				!d.Group.Contains(kw, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			list.Add(d);
		}
		return list;
	}

	private static (string Label, EgoColor Color) ResolveSourceBadge(DeckListItem d)
	{
		if (d.IsEditable)
			return (string.IsNullOrEmpty(d.Group) ? "STANDARD" : Truncate(d.Group, 8), DeckEditorTheme.CyanBright);
		if (d.SourceKind == "builtin")
			return ("ORIGINAL", DeckEditorTheme.Mint);
		return ("BYOD", DeckEditorTheme.Gold);
	}

	private static bool RenderMiniFilterTag(EgoUi ui, string id, string label, bool active) =>
		ui.Button(id, Truncate(label, 8)).Height(28f).Pad(5f).Bold().FontSize(12f)
			.Bg(active ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
			.Border(1.2f, active ? DeckEditorTheme.Lime : DeckEditorTheme.SilverBorderDim)
			.Color(active ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextMuted)
			.Radius(14f).Clicked();

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";
}
