using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器的筛选、排序和副菜单，选中项和主按钮跟随当前配色。
/// </summary>
public static partial class DeckEditorModals
{
	private static readonly (string Label, uint Bit)[] s_monsterSubtypes =
	[
		("通常", (uint)CardType.Normal),
		("效果", (uint)CardType.Effect),
		("融合", (uint)CardType.Fusion),
		("仪式", (uint)CardType.Ritual),
		("同调", (uint)CardType.Synchro),
		("超量", (uint)CardType.Xyz),
		("灵摆", (uint)CardType.Pendulum),
		("连接", (uint)CardType.Link),
		("调整", (uint)CardType.Tuner),
		("反转", (uint)CardType.Flip),
		("灵魂", (uint)CardType.Spirit),
		("同盟", (uint)CardType.Union),
		("二重", (uint)CardType.Dual),
		("卡通", (uint)CardType.Toon),
		("特殊召唤", (uint)CardType.SpSummon),
		("非效果", CardSearchQuery.NonEffectSubtypeBit),
	];

	private static readonly (string Label, SpellTrapSubtypeFilter Val)[] s_spellTrapSubtypes =
	[
		("全部魔陷", SpellTrapSubtypeFilter.All),
		("通常魔法", SpellTrapSubtypeFilter.NormalSpell),
		("场地魔法", SpellTrapSubtypeFilter.FieldSpell),
		("装备魔法", SpellTrapSubtypeFilter.EquipSpell),
		("永续魔法", SpellTrapSubtypeFilter.ContinuousSpell),
		("速攻魔法", SpellTrapSubtypeFilter.QuickPlaySpell),
		("仪式魔法", SpellTrapSubtypeFilter.RitualSpell),
		("通常陷阱", SpellTrapSubtypeFilter.NormalTrap),
		("永续陷阱", SpellTrapSubtypeFilter.ContinuousTrap),
		("反击陷阱", SpellTrapSubtypeFilter.CounterTrap),
	];

	private static readonly (string Label, int Bit, string Hex)[] s_attributes =
	[
		("光", (int)CardAttribute.Light, "#F4D35E"),
		("暗", (int)CardAttribute.Dark, "#B278F2"),
		("水", (int)CardAttribute.Water, "#48A8F0"),
		("炎", (int)CardAttribute.Fire, "#F06449"),
		("地", (int)CardAttribute.Earth, "#C99A5A"),
		("风", (int)CardAttribute.Wind, "#52D18A"),
		("神", (int)CardAttribute.Divine, "#FFE078"),
	];

	private static readonly (string Label, int Bit)[] s_races =
	[
		("战士", (int)CardRace.Warrior),
		("魔法师", (int)CardRace.SpellCaster),
		("天使", (int)CardRace.Fairy),
		("恶魔", (int)CardRace.Fiend),
		("不死", (int)CardRace.Zombie),
		("机械", (int)CardRace.Machine),
		("水", (int)CardRace.Aqua),
		("炎", (int)CardRace.Pyro),
		("岩石", (int)CardRace.Rock),
		("鸟兽", (int)CardRace.WindBeast),
		("植物", (int)CardRace.Plant),
		("昆虫", (int)CardRace.Insect),
		("雷", (int)CardRace.Thunder),
		("龙", (int)CardRace.Dragon),
		("兽", (int)CardRace.Beast),
		("兽战士", (int)CardRace.BeastWarrior),
		("恐龙", (int)CardRace.Dinosaur),
		("鱼", (int)CardRace.Fish),
		("海龙", (int)CardRace.SeaSerpent),
		("爬虫", (int)CardRace.Reptile),
		("念动力", (int)CardRace.Psycho),
		("幻神兽", (int)CardRace.DivineBeast),
		("创造神", (int)CardRace.CreatorGod),
		("幻龙", (int)CardRace.Wyrm),
		("电子界", (int)CardRace.Cyberse),
		("幻想魔", (int)CardRace.Illusion),
	];

	private static readonly (string Label, CardSortMode Desc, CardSortMode Asc)[] s_sortRows =
	[
		("默认顺序", CardSortMode.DefaultAsc, CardSortMode.DefaultDesc),
		("等级 · 阶级 · 连接", CardSortMode.LevelDesc, CardSortMode.LevelAsc),
		("攻击力 (ATK)", CardSortMode.AtkDesc, CardSortMode.AtkAsc),
		("守备力 (DEF)", CardSortMode.DefDesc, CardSortMode.DefAsc),
		("卡片名称", CardSortMode.NameAsc, CardSortMode.NameDesc),
		("卡片密码 (ID)", CardSortMode.IdDesc, CardSortMode.IdAsc),
	];

	public static string GetSortModeLabel(CardSortMode mode) => mode switch
	{
		CardSortMode.DefaultAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label"),
		CardSortMode.DefaultDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.2"),
		CardSortMode.LevelDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.3"),
		CardSortMode.LevelAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.4"),
		CardSortMode.AtkDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.5"),
		CardSortMode.AtkAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.6"),
		CardSortMode.DefDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.7"),
		CardSortMode.DefAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.8"),
		CardSortMode.NameAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.9"),
		CardSortMode.NameDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.10"),
		CardSortMode.IdAsc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.11"),
		CardSortMode.IdDesc => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label.12"),
		_ => ViewText.Get("ui.deck.deck_editor_modals.sort_mode_label"),
	};

	public static string GetShortSortLabel(CardSortMode mode) => mode switch
	{
		CardSortMode.DefaultAsc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label"),
		CardSortMode.DefaultDesc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.2"),
		CardSortMode.LevelDesc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.3"),
		CardSortMode.LevelAsc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.4"),
		CardSortMode.AtkDesc => "ATK↓",
		CardSortMode.AtkAsc => "ATK↑",
		CardSortMode.DefDesc => "DEF↓",
		CardSortMode.DefAsc => "DEF↑",
		CardSortMode.NameAsc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.5"),
		CardSortMode.NameDesc => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.6"),
		CardSortMode.IdAsc => "ID↑",
		CardSortMode.IdDesc => "ID↓",
		_ => ViewText.Get("ui.deck.deck_editor_modals.short_sort_label.7"),
	};

	public static void RenderOverlays(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		if (s.BanlistBrowser is { } browser)
			RenderBanlistBrowser(ui, host, s, cb, browser);
		if (s.SortDropdownOpen)
			RenderSortModal(ui, host, s, cb);
		if (s.FilterDrawerOpen)
			RenderFilterMenuModal(ui, host, s, cb);
		if (s.SubmenuOpen)
			RenderSubmenuDrawer(ui, host, s, cb);
		if (s.RenameModalOpen)
			RenderRenameModal(ui, s, cb);
		if (s.YdkeModalOpen)
			RenderYdkeModal(ui, s, cb);
		if (s.ClearConfirmOpen)
			RenderClearConfirmModal(ui, s, cb);
		if (s.UnsavedExitConfirmOpen)
			RenderUnsavedExitModal(ui, s, cb);
		if (s.BookmarkAssignOpen)
			RenderBookmarkAssignModal(ui, host, s, cb);
		if (s.TestHandModalOpen)
			DeckTestHandModal.Render(ui, host, s, cb);
		if (s.CosmeticsModalOpen)
			DeckCosmeticsModal.RenderCosmeticsModal(ui, host, s, cb);
		if (s.CardExpandOpen)
			DeckCosmeticsModal.RenderCardExpandLightbox(ui, host, s, cb);
		if (s.MobileActionSheetOpen && !s.CardExpandOpen)
			DeckCardActions.Render(ui, host, s, cb);
	}

	// =========================================================================
	// Screenshot 4: Centered Full-Height "排序" Modal
	// =========================================================================

	private static void RenderSortModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		var vp = ui.Input.ViewportSize;
		float safeW = vp.X - s.SafeLeft - s.SafeRight;
		float safeH = vp.Y - s.SafeTop - s.SafeBottom;
		float colW = MathF.Min(safeW, Math.Clamp(safeW * 0.46f, 360f, 560f) + 108f * MathF.Max(0f, host.UiFontScale - 1f));
		float colX = s.SafeLeft + (safeW - colW) * 0.5f;
		float gap = safeH < 550f ? 8f : 16f;
		float innerW = colW - 28f;
		float headerH = MathF.Max(40f, ui.MeasureText("M", 19f, bold: true).Y + 6f);
		float buttonH = MathF.Max(44f, ui.MeasureText("M", 15.5f, bold: true).Y + 12f);
		float labelH = ui.MeasureText("M", 14.5f, bold: true).Y;
		float labelW = 0f;
		foreach (var item in s_sortRows)
			labelW = MathF.Max(labelW, ui.MeasureText(item.Label, 14.5f, bold: true).X + 6f);
		bool stacked = innerW - 12f < labelW + 16f + 2f * (58f * host.UiFontScale + 16f);
		float rowH = buttonH + (stacked ? labelH + 4f : 0f);
		float rowsH = s_sortRows.Length * rowH + (s_sortRows.Length - 1) * 12f;
		// 只滚动排序项，标题和取消按钮始终在安全区内。
		float listH = Math.Clamp(safeH - 24f - headerH - 2f - buttonH - gap * 3f, 1f, rowsH);

		using (ui.Div("sort_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vp.X, vp.Y)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(76).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(colX, s.SafeTop, colW, safeH).Contains(host.PointerPosCanvas))
				s.SortDropdownOpen = false;
		}

		using var panel = ui.Column("sort_col")
			.Position(EgoPosition.Fixed).Inset(s.SafeTop, colX).Size(colW, safeH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(gap).ZIndex(78)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim)
			.Shadow(0f, 0f, 36f, MainLobbyViews.Shade).CapturePointer();
		using (ui.Row("sort_hdr").Size(colW, headerH).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			ui.Label("sort_ttl", ViewText.Get("ui.deck.deck_editor_modals.sort_modal.sort_ttl")).Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
		DeckEditorTheme.RenderCyanGlowDivider(ui, "sort_div", colW);

		EgoClampedScroll.Render(ui, host, "sort_scroll", s.SortScroll, innerW, listH, (u, width) =>
		{
			float pillW = MathF.Floor((width - (stacked ? 8f : labelW + 16f)) * 0.5f);
			using var rows = u.Column("sort_rows").Width(width).Shrink(0f).Gap(12f);
			for (int i = 0; i < s_sortRows.Length; i++)
			{
				(string label, CardSortMode first, CardSortMode second) = s_sortRows[i];
				using var key = u.Key(i);
				using var group = u.Column("sr_group").Size(width, rowH).Shrink(0f).Gap(4f);
				if (stacked)
					u.Label("sr_lbl", label).Width(width).Height(labelH).Bold().FontSize(14.5f).Color(DeckEditorTheme.TextPrimary);
				using var row = u.Row("sr_row").Size(width, buttonH).Shrink(0f).Gap(8f).Align(EgoAlign.Center);
				if (!stacked)
					u.Label("sr_lbl", label).Width(labelW).Bold().FontSize(14.5f).Color(DeckEditorTheme.TextPrimary);
				string left = i == 0 ? ViewText.Get("ui.deck.deck_editor_modals.sort_modal.sr_b1")
					: i == 4 ? "A → Z" : ViewText.Get("ui.deck.deck_editor_modals.sort_modal.lbl1");
				string right = i == 0 ? ViewText.Get("ui.deck.deck_editor_modals.sort_modal.sr_b2")
					: i == 4 ? "Z → A" : ViewText.Get("ui.deck.deck_editor_modals.sort_modal.lbl2");
				if (DeckEditorTheme.RenderOvalPillButton(u, "sr_b1", left, pillW, buttonH, activeLime: s.Query.SortMode == first, fontSize: 14f))
				{
					cb.UpdateQuery(s.Query with { SortMode = first });
					s.SortDropdownOpen = false;
				}
				if (DeckEditorTheme.RenderOvalPillButton(u, "sr_b2", right, pillW, buttonH, activeLime: s.Query.SortMode == second, fontSize: 14f))
				{
					cb.UpdateQuery(s.Query with { SortMode = second });
					s.SortDropdownOpen = false;
				}
			}
		});
		if (DeckEditorTheme.RenderChamferSlashButton(ui, "sort_cancel", ViewText.Get("ui.deck.deck_editor_modals.sort_modal.sort_cancel"), MathF.Min(innerW, 420f), buttonH, primary: false, fontSize: 15.5f))
			s.SortDropdownOpen = false;
	}

	// =========================================================================
	// Screenshot 3: Full-Width Structured "筛选菜单" Modal
	// =========================================================================

	private static void RenderFilterMenuModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float safeW = vpW - s.SafeLeft - s.SafeRight;
		float safeH = vpH - s.SafeTop - s.SafeBottom;
		float modalW = MathF.Min(safeW, Math.Clamp(safeW - 56f, 380f, 1180f));
		float modalH = MathF.Min(safeH, Math.Clamp(safeH - 44f, 400f, 820f));
		float x = s.SafeLeft + (safeW - modalW) * 0.5f;
		float y = s.SafeTop + (safeH - modalH) * 0.5f;
		bool compact = modalW < 620f;
		float padX = compact ? 10f : 24f;
		float headerH = MathF.Max(56f, ui.MeasureText("M", 19.5f, bold: true).Y + 10f);
		float actionH = MathF.Max(44f, ui.MeasureText("M", 15f, bold: true).Y + 10f);

		using (ui.Div("flt_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(74).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.FilterDrawerOpen = false;
		}

		using (ui.Column("flt_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).ZIndex(76)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.4f, DeckEditorTheme.SilverBorderDim).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 36f, MainLobbyViews.Shade).CapturePointer())
		{
			// Top Header: Centered "筛选菜单" + Right Hit Count Chamfered Badge
			using (ui.Row("flt_hdr").Size(modalW, headerH).Shrink(0f).Pad(0f, padX)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				if (!compact)
					using (ui.Div("flt_hl_sp").Width(136f)) { }
				ui.Label("flt_ttl", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_ttl")).MinWidth(0f).Ellipsis(1).Bold().FontSize(19.5f).Color(DeckEditorTheme.TextPrimary);

				using (ui.Row("flt_hr_bdg").Size(136f, headerH - 12f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.SilverBorder).Chamfer(8f, 8f, 8f, 8f))
				{
					ui.Label("flt_cnt_t", ViewText.Format("ui.deck.deck_editor_modals.filter_menu_modal.flt_cnt_t", ("total_count", s.SearchResult.TotalCount))).Ellipsis(1).Bold().FontSize(13f).Color(DeckEditorTheme.LimeBright);
				}
			}

			// Signature Glowing Cyan Horizontal Divider
			DeckEditorTheme.RenderCyanGlowDivider(ui, "flt_cyan_div", modalW);

			// Scrollable Two-Column Filter Categories
			float footerH = actionH + 22f;
			float bodyH = MathF.Max(40f, modalH - headerH - 2f - footerH);
			float scrollW = modalW - padX * 2f;
			bool wide = scrollW >= 680f;
			float leftColW = wide ? 190f : scrollW;

			using (ui.Column("flt_sc_wrap").Size(modalW, bodyH).Pad(12f, padX))
			{
				EgoClampedScroll.Render(ui, host, "flt_scroll", s.FilterDrawerScroll, scrollW, bodyH - 24f, (u, cw) =>
				{
					float rightColW = wide ? MathF.Max(300f, cw - leftColW - 18f) : cw;
					int gridCols = wide ? 4 : 3;

					using (u.Column("flt_body").Width(cw).Shrink(0f).Gap(14f))
					{
						// 1. 卡片类别
						RenderFilterRow(u, "fr", "▤", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null"), null, cw, leftColW, rightColW, wide, () =>
						{
							(string Lbl, CardFrameFilter Val)[] frames =
							[
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.2"), CardFrameFilter.All),
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.3"), CardFrameFilter.Monster),
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.4"), CardFrameFilter.Spell),
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.5"), CardFrameFilter.Trap),
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.6"), CardFrameFilter.MainDeckOnly),
								(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.7"), CardFrameFilter.ExtraDeckOnly),
							];
							RenderUniformFilterGrid(u, "fr_g", rightColW, gridCols, frames.Length, (i, bw) =>
							{
								(string lbl, CardFrameFilter val) = frames[i];
								if (RenderMasterFilterButton(u, $"fr_{(int)val}", lbl, s.Query.Frame == val, bw))
									cb.UpdateQuery(s.Query with { Frame = val });
							});
						});

						// 2. 卡片边框 / 怪兽子类型
						RenderFilterRow(u, "ms", "◆", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll"), "OR", cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "ms_g", rightColW, gridCols, s_monsterSubtypes.Length, (i, bw) =>
							{
								(string lbl, uint bit) = s_monsterSubtypes[i];
								bool on = (s.Query.MonsterSubtypesMask & bit) != 0;
								if (RenderMasterFilterButton(u, $"ms_{i}", lbl, on, bw))
									cb.UpdateQuery(s.Query with { MonsterSubtypesMask = s.Query.MonsterSubtypesMask ^ bit });
							});
						});

						// 3. 属性
						RenderFilterRow(u, "at", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.2"), ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.3"), "OR", cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "at_g", rightColW, gridCols, s_attributes.Length, (i, bw) =>
							{
								(string lbl, int bit, _) = s_attributes[i];
								bool on = (s.Query.AttributeMask & bit) != 0;
								if (RenderMasterFilterButton(u, $"at_{i}", lbl, on, bw))
									cb.UpdateQuery(s.Query with { AttributeMask = s.Query.AttributeMask ^ bit });
							});
						});

						// 4. 魔法·陷阱的种类
						RenderFilterRow(u, "st", "✦", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.8"), null, cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "st_g", rightColW, gridCols, s_spellTrapSubtypes.Length, (i, bw) =>
							{
								(string lbl, SpellTrapSubtypeFilter val) = s_spellTrapSubtypes[i];
								if (RenderMasterFilterButton(u, $"st_{i}", lbl, s.Query.SpellTrapSubtype == val, bw))
									cb.UpdateQuery(s.Query with { SpellTrapSubtype = val });
							});
						});

						// 5. 种族
						RenderFilterRow(u, "rc", "❖", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.4"), "OR", cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "rc_g", rightColW, gridCols, s_races.Length, (i, bw) =>
							{
								(string lbl, int bit) = s_races[i];
								bool on = (s.Query.RaceMask & bit) != 0;
								if (RenderMasterFilterButton(u, $"rc_{i}", lbl, on, bw))
									cb.UpdateQuery(s.Query with { RaceMask = s.Query.RaceMask ^ bit });
							});
						});

						// 6. 数值条件与 8 向连接箭头
						RenderFilterRow(u, "nm", "★", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.5"), ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.6"), cw, leftColW, rightColW, wide, () =>
						{
							using (u.Row("flt_num_link").Width(rightColW).Wrap().Gap(16f).Align(EgoAlign.Start))
							{
								float numW = MathF.Min(rightColW, 470f);
								using (u.Column("flt_nums").Width(numW).Gap(8f))
								{
									RenderRangeInputRow(u, numW, "lv", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.7"), out s.LevelMinNode, out s.LevelMaxNode);
									RenderRangeInputRow(u, numW, "sc", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_scroll.8"), out s.ScaleMinNode, out s.ScaleMaxNode);
									RenderRangeInputRow(u, numW, "atk", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.atk"), out s.AtkMinNode, out s.AtkMaxNode);
									RenderRangeInputRow(u, numW, "def", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.def"), out s.DefMinNode, out s.DefMaxNode);
								}

								using (u.Column("flt_link_box").Width(174f).Gap(5f))
								{
									u.Label("lm_ttl", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.lm_ttl")).Bold().FontSize(12.5f).Color(DeckEditorTheme.CyanBright);
									(string Sym, int Bit)[][] grid =
									[
										[("↖", 0x040), ("↑", 0x080), ("↗", 0x100)],
										[("←", 0x008), (ViewText.Get("deck_editor.clear"), 0), ("→", 0x020)],
										[("↙", 0x001), ("↓", 0x002), ("↘", 0x004)],
									];
									for (int r = 0; r < 3; r++)
									{
										using (u.Row($"lm_r{r}").Gap(5f))
										{
											for (int c = 0; c < 3; c++)
											{
												(string sym, int bit) = grid[r][c];
												if (bit == 0)
												{
													if (RenderMasterFilterButton(u, "lm_clr", sym, false, 54f, 34f))
														cb.UpdateQuery(s.Query with { LinkMarkerMask = 0 });
												}
												else
												{
													bool on = (s.Query.LinkMarkerMask & bit) != 0;
													if (RenderMasterFilterButton(u, $"lm_{r}_{c}", sym, on, 54f, 34f, fontSize: 16f))
														cb.UpdateQuery(s.Query with { LinkMarkerMask = s.Query.LinkMarkerMask ^ bit });
												}
											}
										}
									}
								}
							}
						});

						// 7. 禁限状态 · 卡池 · Era 四性别
						RenderFilterRow(u, "bl", "⊘", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.9"), null, cw, leftColW, rightColW, wide, () =>
						{
							using (u.Column("flt_misc_col").Width(rightColW).Gap(8f))
							{
								(string Lbl, int Bit)[] lims = [(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.10"), 1), (ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.11"), 2), (ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.12"), 4), (ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.13"), 8)];
								RenderUniformFilterGrid(u, "lim_g", rightColW, 4, lims.Length, (i, bw) =>
								{
									(string lbl, int bit) = lims[i];
									bool on = (s.Query.BanlistLimitMask & bit) != 0;
									if (RenderMasterFilterButton(u, $"lim_{bit}", lbl, on, bw))
										cb.UpdateQuery(s.Query with { BanlistLimitMask = s.Query.BanlistLimitMask ^ bit });
								});

								(string Lbl, CardPoolFilter Val)[] pools =
								[
									(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.14"), CardPoolFilter.All),
									("OCG", CardPoolFilter.Ocg),
									("TCG", CardPoolFilter.Tcg),
									("OCG+TCG", CardPoolFilter.OcgAndTcg),
									(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.15"), CardPoolFilter.CustomDiy),
									(ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.null.16"), CardPoolFilter.OriginalBuiltIn),
								];
								RenderUniformFilterGrid(u, "pl_g", rightColW, gridCols, pools.Length, (i, bw) =>
								{
									(string lbl, CardPoolFilter val) = pools[i];
									if (RenderMasterFilterButton(u, $"pl_{(int)val}", lbl, s.Query.Pool == val, bw))
										cb.UpdateQuery(s.Query with { Pool = val });
								});

								// Era 4-Gender + Search Options
								using (u.Row("flt_gen_row").Width(rightColW).Wrap().Gap(8f))
								{
									float gbW = MathF.Floor((rightColW - 24f) / 4f);
									if (RenderMasterFilterButton(u, "gn_all", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.gn_all"), !s.Query.Gender.HasValue, gbW))
										cb.UpdateQuery(s.Query with { Gender = null });
									foreach (EraGender g in EraGenderRules.AllGenders)
									{
										if (RenderMasterFilterButton(u, $"gn_{(int)g}", g.ToDisplayName(), s.Query.Gender == g, gbW))
											cb.UpdateQuery(s.Query with { Gender = g });
									}
									if (RenderMasterFilterButton(u, "opt_alt", s.Query.HideAltArts ? ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.opt_alt") : ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.opt_alt.2"), s.Query.HideAltArts, gbW))
										cb.UpdateQuery(s.Query with { HideAltArts = !s.Query.HideAltArts });
									if (RenderMasterFilterButton(u, "opt_rx", s.Query.UseRegex ? ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.opt_rx") : ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.opt_rx.2"), s.Query.UseRegex, gbW))
										cb.UpdateQuery(s.Query with { UseRegex = !s.Query.UseRegex });
								}
							}
						});

						// 8. 32 位效果分类（datas.category · AND）
						RenderFilterRow(u, "cat", "⚡", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.cat"), "AND", cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "cat_g", rightColW, gridCols, CardCategorySideLoader.AllCategories.Length, (i, bw) =>
							{
								(string lbl, uint bit) = CardCategorySideLoader.AllCategories[i];
								bool on = (s.Query.CategoryMask & bit) != 0;
								if (RenderMasterFilterButton(u, $"cat_{i}", lbl, on, bw))
									cb.UpdateQuery(s.Query with { CategoryMask = s.Query.CategoryMask ^ bit });
							});
						}, isLast: true);
					}
				});
			}

			// Sticky Bottom Footer Bar (EXACTLY like Screenshot 3: Left Chamfered Trash Reset + Center Chamfered Slash "取消" & "确认"!)
			using (ui.Div("flt_ft_ln").Size(modalW, 1f).Bg(DeckEditorTheme.SilverBorderDim)) { }
			using (ui.Row("flt_footer").Size(modalW, footerH - 1f).Shrink(0f).Pad(10f, padX).Gap(8f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgInputDark))
			{
				// Left Chamfered Trash Reset Button
				float resetW = compact ? MathF.Min(124f, (scrollW - 16f) / 3f) : 124f;
				using (var rstBtn = ui.Row("flt_reset").Size(resetW, actionH).Shrink(0f).Gap(6f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1.4f, DeckEditorTheme.SilverBorder)
					.Chamfer(10f, 4f, 10f, 4f).Interactive())
				{
					bool rHov = rstBtn.Result().Hovered;
					if (rHov)
					{
						ref EgoNodeStyle st = ref ui.Arena.Get(rstBtn.NodeIndex).Style;
						st.BorderColor = DeckEditorTheme.Danger;
					}
					if (resetW >= 118f)
						CyberIcons.Render(ui, "flt_rst_i", CyberIcon.Trash2, 16f, rHov ? DeckEditorTheme.Danger : DeckEditorTheme.TextPrimary);
					ui.Label("flt_rst_t", ViewText.Get("deck_editor.reset")).Bold().FontSize(14.5f).Color(rHov ? DeckEditorTheme.Danger : DeckEditorTheme.TextPrimary);
					if (rstBtn.Clicked())
						cb.ResetAllFilters();
				}

				// Center Two Wide Chamfered Slash Buttons ("取消" & "确认")
				float actionW = MathF.Min(248f, (scrollW - (compact ? resetW + 16f : resetW * 2f + 24f)) * 0.5f);
				using (ui.Row("flt_ft_mid").Gap(8f).Align(EgoAlign.Center))
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "flt_can", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_can"), actionW, actionH, primary: false, fontSize: 15f))
						s.FilterDrawerOpen = false;
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "flt_ok", ViewText.Get("ui.deck.deck_editor_modals.filter_menu_modal.flt_ok"), actionW, actionH, primary: true, fontSize: 15f))
						s.FilterDrawerOpen = false;
				}

				if (!compact)
					using (ui.Div("flt_ft_sp").Width(resetW)) { }
			}
		}
	}

	private static CyberIcon ResolveFilterRowIcon(string icon) => icon switch
	{
		"▤" => CyberIcon.Layers,
		"◆" => CyberIcon.Gem,
		"✦" => CyberIcon.Sparkles,
		"❖" => CyberIcon.Users,
		"★" => CyberIcon.Star,
		"⊘" => CyberIcon.Ban,
		"⚡" => CyberIcon.Zap,
		_ => CyberIcon.Filter,
	};

	private static void RenderFilterRow(
		EgoUi ui,
		string key,
		string icon,
		string title,
		string? modeTag,
		float totalW,
		float leftW,
		float rightW,
		bool wide,
		Action renderContent,
		bool isLast = false)
	{
		CyberIcon svgIcon = ResolveFilterRowIcon(icon);
		if (wide)
		{
			using (ui.Row($"frow_{key}").Width(totalW).Shrink(0f).Gap(18f).Align(EgoAlign.Start))
			{
				using (ui.Column($"fl_{key}").Width(leftW).Shrink(0f).Gap(10f))
				{
					using (ui.Row($"flh_{key}").Gap(8f).Align(EgoAlign.Center))
					{
						using (ui.Row($"fli_{key}").Size(26f, 26f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgTabInactive).Border(1.2f, DeckEditorTheme.CyanBright).Radius(13f))
						{
							CyberIcons.Render(ui, $"flit_{key}", svgIcon, 14f, DeckEditorTheme.Gold);
						}
						ui.Label($"flt_{key}", title).Bold().FontSize(14.5f).Color(DeckEditorTheme.TextPrimary);
					}

					if (!string.IsNullOrEmpty(modeTag))
					{
						using (ui.Row($"flm_{key}").Size(MathF.Min(leftW - 10f, 148f), 32f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(16f))
						{
							ui.Label($"flmt_{key}", modeTag).Bold().FontSize(12.5f).Color(DeckEditorTheme.LimeBright);
						}
					}
				}

				using (ui.Column($"fr_{key}").Width(rightW).Shrink(0f))
					renderContent();
			}
		}
		else
		{
			using (ui.Column($"frow_{key}").Width(totalW).Shrink(0f).Gap(8f))
			{
				using (ui.Row($"flth_{key}").Gap(6f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, $"flti_{key}", svgIcon, 14f, DeckEditorTheme.Gold);
					ui.Label($"flt_{key}", $"{title}{(modeTag is not null ? $" ({modeTag})" : "")}")
						.Bold().FontSize(14f).Color(DeckEditorTheme.CyanBright);
				}
				renderContent();
			}
		}

		if (!isLast)
		{
			using (ui.Div($"fdiv_{key}").Size(totalW, 1f).Shrink(0f).Bg(DeckEditorTheme.CyanHairline)) { }
		}
	}

	private static void RenderUniformFilterGrid(EgoUi ui, string id, float width, int cols, int count, Action<int, float> renderItem)
	{
		const float gap = 8f;
		float cellW = MathF.Floor((width - gap * (cols - 1)) / cols);
		using (ui.Row(id).Width(width).Wrap().Gap(gap))
		{
			for (int i = 0; i < count; i++)
			{
				using (ui.Key(i))
					renderItem(i, cellW);
			}
		}
	}

	private static bool RenderMasterFilterButton(EgoUi ui, string id, string label, bool selected, float width, float height = 36f, float fontSize = 13.5f)
	{
		using var btn = ui.Row(id).Size(width, height).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(selected ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
			.Border(selected ? 2f : 1.1f, selected ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
			.Radius(3f).Interactive();

		if (selected)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, DeckEditorTheme.LimeGlow);
		}
		else if (btn.Result().Hovered)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = DeckEditorTheme.BgBlackBtnHover;
			st.BorderColor = DeckEditorTheme.Lime;
		}

		ui.Label($"{id}_t", label).Bold().FontSize(fontSize).Color(selected ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
		return btn.Clicked();
	}

	private static void RenderRangeInputRow(EgoUi ui, float width, string key, string label, out int minNode, out int maxNode)
	{
		float labelW = MathF.Min(width * 0.39f, 178f);
		bool stacked = width < 360f || ui.MeasureText(label, 13f, bold: true).X > labelW;
		float fieldH = MathF.Max(38f, ui.MeasureText("M", 14f).Y + 10f);
		float separatorW = ui.MeasureText("~", 14f, bold: true).X + 4f;
		float fieldsW = width - separatorW - (stacked ? 12f : 18f + labelW);
		float fieldW = MathF.Max(24f, MathF.Floor(fieldsW * 0.5f));

		using var group = ui.Column($"rng_group_{key}").Width(width).Shrink(0f).Gap(4f);
		if (stacked)
			ui.Label($"rng_l_{key}", label).Width(width).Bold().FontSize(13f).Color(DeckEditorTheme.TextMuted);
		using var row = ui.Row($"rng_{key}").Width(width).Height(fieldH).Shrink(0f).Gap(6f).Align(EgoAlign.Center);
		if (!stacked)
			ui.Label($"rng_l_{key}", label).Width(labelW).Bold().FontSize(13f).Color(DeckEditorTheme.TextMuted);
		using (var minBox = ui.Div($"rng_min_{key}").Size(fieldW, fieldH).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(4f))
			minNode = minBox.NodeIndex;
		ui.Label($"rng_sep_{key}", "~").Width(separatorW).Bold().FontSize(14f).Color(DeckEditorTheme.TextMuted);
		using (var maxBox = ui.Div($"rng_max_{key}").Size(fieldW, fieldH).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(4f))
			maxNode = maxBox.NodeIndex;
	}

	// =========================================================================
	// Screenshot 5: Right Slide-Out "副菜单" Drawer
	// =========================================================================

	private static void RenderSubmenuDrawer(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		var vp = ui.Input.ViewportSize;
		float safeW = vp.X - s.SafeLeft - s.SafeRight;
		float safeH = vp.Y - s.SafeTop - s.SafeBottom;
		float drawerW = MathF.Min(safeW, Math.Clamp(safeW * 0.34f, 304f, 430f) + 108f * MathF.Max(0f, host.UiFontScale - 1f));
		float drawerX = vp.X - s.SafeRight - drawerW;
		float padX = drawerW < 360f ? 12f : 18f;
		float padY = safeH < 680f ? 10f : 22f;
		float gap = safeH < 680f ? 6f : 10f;
		float innerW = drawerW - padX * 2f;
		float headerH = MathF.Max(44f, ui.MeasureText("M", 19f, bold: true).Y + 4f);
		float rowH = MathF.Max(50f, ui.MeasureText("M", 15f, bold: true).Y + 12f);
		float zoomH = MathF.Max(54f, ui.MeasureText("M", 13f, bold: true).Y + 14f);
		const float dividerH = 1.2f;
		float available = safeH - padY * 2f - headerH - dividerH - zoomH - gap * 3f;
		// 保留至少一行可滑动空间。极矮窗口把两个返回入口也放回列表，关闭与字号始终可见。
		bool pinNavigation = available >= rowH * 3f + gap * 2f;
		float listH = MathF.Max(1f, available - (pinNavigation ? (rowH + gap) * 2f : 0f));

		using (ui.Div("sub_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vp.X, vp.Y)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(76).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(drawerX, s.SafeTop, drawerW, safeH).Contains(host.PointerPosCanvas))
				s.SubmenuOpen = false;
		}

		using var panel = ui.Column("sub_panel")
			.Position(EgoPosition.Fixed).Inset(s.SafeTop, drawerX).Size(drawerW, safeH)
			.Pad(padY, padX).Gap(gap).ZIndex(78)
			.Bg(DeckEditorTheme.BgSubmenuPanel).Grad(ui, DeckEditorTheme.BgModalBot, 100f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim)
			.Shadow(-12f, 0f, 36f, MainLobbyViews.Shade)
			.CapturePointer();

		using (ui.Row("sub_hdr").Size(innerW, headerH).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			ui.Label("sub_ttl", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_ttl"))
				.MinWidth(0f).Grow(1f).Ellipsis(1).Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
			if (DeckEditorTheme.RenderCircleCloseButton(ui, "sub_cls", 44f))
				s.SubmenuOpen = false;
		}
		using (ui.Div("sub_ln").Size(innerW, dividerH).Shrink(0f).Bg(DeckEditorTheme.CyanHairline)) { }

		EgoClampedScroll.Render(ui, host, "sub_scroll", s.SubmenuScroll, innerW, listH, (u, width) =>
		{
			using var items = u.Column("sub_items").Width(width).Shrink(0f).Gap(gap);
			RenderSubmenuCommands(u, s, cb, width, rowH);
			if (!pinNavigation) RenderSubmenuNavigation(u, s, cb, width, rowH);
		});
		if (pinNavigation) RenderSubmenuNavigation(ui, s, cb, innerW, rowH);

		using var zoom = ui.Row("sub_zoom").Size(innerW, zoomH).Shrink(0f).Pad(0f, 8f).Gap(8f)
			.Align(EgoAlign.Center).Bg(DeckEditorTheme.BgBlackBtn)
			.Border(1f, DeckEditorTheme.SilverBorderDim).Radius(6f);
		ui.Label("sub_zl", ViewText.Format("ui.deck.deck_editor_modals.submenu_drawer.sub_zl", ("round", $"{MathF.Round(host.UiFontScale * 100f):0}")))
			.MinWidth(0f).Grow(1f).Ellipsis(1).Bold().FontSize(13f).Color(DeckEditorTheme.TextMuted);
		if (DeckEditorTheme.RenderOvalPillButton(ui, "sub_zm", "A-", 54f, zoomH - 10f, fontSize: 12.5f))
			cb.AdjustUiFontScale(-0.12f);
		if (DeckEditorTheme.RenderOvalPillButton(ui, "sub_zp", "A+", 54f, zoomH - 10f, borderOverride: DeckEditorTheme.Lime, fontSize: 12.5f))
			cb.AdjustUiFontScale(+0.12f);
	}

	private static void RenderSubmenuCommands(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb, float width, float rowH)
	{
		bool editable = s.Session?.IsEditable ?? false;
		bool canRedo = s.Session?.CanRedo ?? false;
		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_duel", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_duel"), width, rowH, accentPrimary: true))
		{
			s.SubmenuOpen = false;
			cb.RequestExit(true);
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_test", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_test"), width, rowH))
		{
			s.SubmenuOpen = false;
			cb.OpenTestHandModal();
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_cosm", editable ? ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_cosm") : ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_cosm.2"), width, rowH))
		{
			s.SubmenuOpen = false;
			if (editable) cb.OpenCosmetics();
			else cb.CloneCurrentToLocal();
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_ydke", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_ydke"), width, rowH))
		{
			s.SubmenuOpen = false;
			s.YdkeInputText = "";
			s.RequestFocusYdke = true;
			s.YdkeModalOpen = true;
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_shuf", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_shuf"), width, rowH, rightHint: "[R]"))
		{
			s.SubmenuOpen = false;
			cb.ShuffleMain();
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_redo", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_redo"), width, rowH, rightHint: canRedo ? "[Ctrl+Y]" : ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_redo.2")))
		{
			if (canRedo) cb.Redo();
			s.SubmenuOpen = false;
		}
	}

	private static void RenderSubmenuNavigation(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb, float width, float rowH)
	{
		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_hub", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_hub"), width, rowH))
		{
			s.SubmenuOpen = false;
			cb.OpenDeckManager();
		}

		if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_exit", ViewText.Get("ui.deck.deck_editor_modals.submenu_drawer.sub_exit"), width, rowH))
		{
			s.SubmenuOpen = false;
			cb.RequestExit(false);
		}
	}

	private static void RenderBookmarkAssignModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		int code = s.BookmarkAssignCardCode;
		if (code <= 0) { s.BookmarkAssignOpen = false; return; }
		NamedCard? card = cb.LookupCard(code);
		string cardName = card?.Name ?? $"#{code}";

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(460f, vpW - 40f);
		float h = Math.Clamp(184f + s.BookmarkLists.Count * 44f, 240f, MathF.Min(540f, vpH - 60f));
		float x = (vpW - w) * 0.5f;
		float y = (vpH - h) * 0.5f;

		using (ui.Div("bka_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(84).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, w, h).Contains(host.PointerPosCanvas))
				s.BookmarkAssignOpen = false;
		}

		using (ui.Column("bka_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(18f).Gap(10f).ZIndex(86)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.Lime).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 14f, 32f, MainLobbyViews.Shade).CapturePointer())
		{
			float innerW = w - 36f;
			using (ui.Row("bka_hdr").Width(innerW).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("bka_ttl", ViewText.Format("ui.deck.deck_editor_modals.bookmark_assign_modal.bka_ttl", ("truncate", Truncate(cardName, 14)))).Bold().FontSize(16f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "bka_cls", 30f))
					s.BookmarkAssignOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "bka_div", innerW);

			using (ui.Column("bka_list").Width(innerW).Grow(1f).Gap(7f))
			{
				for (int i = 0; i < s.BookmarkLists.Count; i++)
				{
					(string listName, int count) = s.BookmarkLists[i];
					bool has = cb.IsCardInBookmarkList(code, listName);
					using (ui.Key(i))
					{
						if (DeckEditorTheme.RenderOvalPillButton(ui, "bka_item", ViewText.Format("ui.deck.deck_editor_modals.bookmark_assign_modal.bka_item", ("value", $"{(has ? "✓ " : "○ ")}"), ("list_name", listName), ("count", count)), innerW, 38f, activeLime: has, fontSize: 13.5f))
							cb.ToggleBookmark(code, listName);
					}
				}
			}

			using (ui.Row("bka_new").Width(innerW).Height(38f).Shrink(0f).Gap(8f).Align(EgoAlign.Center))
			{
				using (var nslot = ui.Div("bka_nslot").Grow(1f).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(5f))
					s.NewBookmarkListRect = ui.GetLastRect(ui.Arena.Get(nslot.NodeIndex).Id);
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "bka_nbtn", ViewText.Get("ui.deck.deck_editor_modals.bookmark_assign_modal.bka_nbtn"), 128f, 36f, primary: true, fontSize: 13f))
				{
					cb.CreateBookmarkList(s.NewBookmarkListText, code);
					s.NewBookmarkListText = "";
				}
			}
		}
	}

	private static void RenderRenameModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(480f, vpW - 40f);
		float h = 264f;

		using (ui.Div("rn_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(82).CapturePointer()) { }
		using (ui.Column("rn_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(18f).Gap(10f).ZIndex(84)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(12f, 12f, 12f, 12f).CapturePointer())
		{
			float innerW = w - 36f;
			ui.Label("rn_ttl", ViewText.Get("ui.deck.deck_editor_modals.rename_modal.rn_ttl")).Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "rn_div", innerW);

			ui.Label("rn_l1", ViewText.Get("ui.deck.deck_editor_modals.rename_modal.rn_l1")).FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var nBox = ui.Div("rn_n_slot").Width(innerW).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.Lime).Radius(5f))
				s.RenameNameRect = ui.GetLastRect(ui.Arena.Get(nBox.NodeIndex).Id);

			ui.Label("rn_l2", ViewText.Get("ui.deck.deck_editor_modals.rename_modal.rn_l2")).FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var gBox = ui.Div("rn_g_slot").Width(innerW).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(5f))
				s.RenameGroupRect = ui.GetLastRect(ui.Arena.Get(gBox.NodeIndex).Id);

			using (ui.Row("rn_btns").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "rn_cancel", ViewText.Get("ui.deck.deck_editor_modals.rename_modal.rn_cancel"), 120f, 38f, fontSize: 14f))
					s.RenameModalOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "rn_ok", ViewText.Get("ui.deck.deck_editor_modals.rename_modal.rn_ok"), 136f, 38f, primary: true, fontSize: 14f))
				{
					cb.SaveWithRename(s.RenameNameText, s.RenameGroupText);
				}
			}
		}
	}

	private static void RenderYdkeModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(620f, vpW - 40f);
		float h = 282f;

		using (ui.Div("yd_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(82).CapturePointer()) { }
		using (ui.Column("yd_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(18f).Gap(12f).ZIndex(84)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(12f, 12f, 12f, 12f).CapturePointer())
		{
			float innerW = w - 36f;
			using (ui.Row("yd_hdr").Width(innerW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("yd_ttl", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_ttl")).Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "yd_x", 30f))
					s.YdkeModalOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "yd_div", innerW);

			using (ui.Row("yd_exp").Width(innerW).Wrap().Gap(10f))
			{
				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_cp_ydke", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_cp_ydke"), 162f, 36f, borderOverride: DeckEditorTheme.Lime, fontSize: 13.5f))
					cb.CopyYdkeToClipboard();

				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_cp_ydk", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_cp_ydk"), 156f, 36f, fontSize: 13.5f))
					cb.CopyYdkToClipboard();

				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_paste_imp", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_paste_imp"), 166f, 36f, borderOverride: DeckEditorTheme.CyanBright, fontSize: 13.5f))
				{
					string clip = DisplayServer.ClipboardGet() ?? "";
					cb.ImportDeckText(clip);
				}
			}

			ui.Label("yd_lbl", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_lbl")).FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var slot = ui.Div("yd_slot").Width(innerW).Height(38f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.CyanRule).Radius(5f))
				s.YdkeInputRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);

			using (ui.Row("yd_acts").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "yd_cls", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_cls"), 118f, 38f, fontSize: 14f))
					s.YdkeModalOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "yd_imp", ViewText.Get("ui.deck.deck_editor_modals.ydke_modal.yd_imp"), 168f, 38f, primary: true, fontSize: 14f))
				{
					cb.ImportDeckText(s.YdkeInputText);
				}
			}
		}
	}

	private static void RenderClearConfirmModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(440f, vpW - 40f);
		float h = 192f;

		using (ui.Div("cl_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(84).CapturePointer()) { }
		using (ui.Column("cl_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(18f).Gap(12f).ZIndex(86)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.Danger).Chamfer(12f, 12f, 12f, 12f).CapturePointer())
		{
			float innerW = w - 36f;
			ui.Label("cl_t", ViewText.Get("ui.deck.deck_editor_modals.clear_confirm_modal.cl_t")).Bold().FontSize(17f).Color(CyberTokens.Danger);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "cl_div", innerW);
			ui.Label("cl_d", ViewText.Get("ui.deck.deck_editor_modals.clear_confirm_modal.cl_d")).Width(innerW).FontSize(13f).Color(DeckEditorTheme.TextMuted);
			using (ui.Row("cl_r").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cl_no", ViewText.Get("ui.deck.deck_editor_modals.clear_confirm_modal.cl_no"), 122f, 38f, fontSize: 14f))
					s.ClearConfirmOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cl_yes", ViewText.Get("ui.deck.deck_editor_modals.clear_confirm_modal.cl_yes"), 136f, 38f, danger: true, fontSize: 14f))
				{
					s.ClearConfirmOpen = false;
					cb.ClearDeck();
				}
			}
		}
	}

	private static void RenderUnsavedExitModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(490f, vpW - 40f);
		float h = 204f;

		using (ui.Div("ue_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(84).CapturePointer()) { }
		using (ui.Column("ue_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(18f).Gap(12f).ZIndex(86)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.Lime).Chamfer(12f, 12f, 12f, 12f).CapturePointer())
		{
			float innerW = w - 36f;
			ui.Label("ue_t", ViewText.Get("ui.deck.deck_editor_modals.unsaved_exit_modal.ue_t")).Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "ue_div", innerW);
			ui.Label("ue_d", ViewText.Format("ui.deck.deck_editor_modals.unsaved_exit_modal.ue_d", ("value", s.Session?.DeckName))).FontSize(13.5f).Color(DeckEditorTheme.TextMuted);
			using (ui.Row("ue_r").Width(innerW).Justify(EgoJustify.End).Gap(10f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_cancel", ViewText.Get("ui.deck.deck_editor_modals.unsaved_exit_modal.ue_cancel"), 118f, 38f, fontSize: 13.5f))
				{
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					s.PendingReturnToHubAfterSave = false;
				}
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_discard", ViewText.Get("ui.deck.deck_editor_modals.unsaved_exit_modal.ue_discard"), 118f, 38f, danger: true, fontSize: 13.5f))
				{
					bool startDuel = s.PendingStartDuelAfterExit;
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					cb.ConfirmExit(false, startDuel);
				}
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_save", ViewText.Get("ui.deck.deck_editor_modals.unsaved_exit_modal.ue_save"), 138f, 38f, primary: true, fontSize: 13.5f))
				{
					bool startDuel = s.PendingStartDuelAfterExit;
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					cb.ConfirmExit(true, startDuel);
				}
			}
		}
	}

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";
}
