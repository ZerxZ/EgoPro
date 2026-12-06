using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 赛博电竞风卡组编辑器弹窗与抽屉套件（精准还原图 4「筛选菜单」、图 5「排序」、图 6「副菜单」及全部工具弹层）：
/// - 全宽结构化「筛选菜单」：左列分类标题 + 右列 4 列黑底银边按钮网格（选中态酸柠绿发光边框），底部斜切「重置 / 取消 / 确认」
/// - 居中满高「排序」弹窗：顶部电光青辉光分割线 + 每项「↓ 降序 / ↑ 升序」椭圆胶囊（激活态酸柠绿实心辉光）
/// - 右侧滑出「副菜单」抽屉：满高深海蓝面板 + 左侧 3.5px 酸柠绿竖条条目行
/// </summary>
public static class DeckEditorModals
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
		CardSortMode.DefaultAsc => "默认规范 ↑",
		CardSortMode.DefaultDesc => "默认规范 ↓",
		CardSortMode.LevelDesc => "星级/Link ↓",
		CardSortMode.LevelAsc => "星级/Link ↑",
		CardSortMode.AtkDesc => "攻击力 ↓",
		CardSortMode.AtkAsc => "攻击力 ↑",
		CardSortMode.DefDesc => "守备力 ↓",
		CardSortMode.DefAsc => "守备力 ↑",
		CardSortMode.NameAsc => "卡名 A→Z",
		CardSortMode.NameDesc => "卡名 Z→A",
		CardSortMode.IdAsc => "卡密 ↑",
		CardSortMode.IdDesc => "卡密 ↓",
		_ => "默认规范 ↑",
	};

	public static string GetShortSortLabel(CardSortMode mode) => mode switch
	{
		CardSortMode.DefaultAsc => "默认",
		CardSortMode.DefaultDesc => "默认↓",
		CardSortMode.LevelDesc => "星级↓",
		CardSortMode.LevelAsc => "星级↑",
		CardSortMode.AtkDesc => "ATK↓",
		CardSortMode.AtkAsc => "ATK↑",
		CardSortMode.DefDesc => "DEF↓",
		CardSortMode.DefAsc => "DEF↑",
		CardSortMode.NameAsc => "卡名↑",
		CardSortMode.NameDesc => "卡名↓",
		CardSortMode.IdAsc => "ID↑",
		CardSortMode.IdDesc => "ID↓",
		_ => "排序",
	};

	public static void RenderOverlays(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		if (s.BanlistDropdownOpen)
			RenderBanlistDropdown(ui, host, s, cb);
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
		if (s.MobileActionSheetOpen)
			RenderMobileActionSheet(ui, s, cb);
	}

	// =========================================================================
	// Screenshot 4: Centered Full-Height "排序" Modal
	// =========================================================================

	private static void RenderSortModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float colW = Math.Clamp(vpW * 0.46f, 360f, 560f);
		float colX = (vpW - colW) * 0.5f;

		using (ui.Div("sort_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(76).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(colX, 0f, colW, vpH).Contains(host.PointerPosCanvas))
				s.SortDropdownOpen = false;
		}

		using (ui.Column("sort_col")
			.Position(EgoPosition.Fixed).Inset(0f, colX).Size(colW, vpH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(18f).ZIndex(78)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim)
			.Shadow(0f, 0f, 36f, EgoColor.FromRgba(0, 0, 0, 220))
			.CapturePointer())
		{
			float innerW = colW - 44f;

			// Header + Glowing Cyan Divider
			using (ui.Column("sort_hdr").Width(colW).Shrink(0f).Align(EgoAlign.Center).Gap(12f))
			{
				ui.Label("sort_ttl", "排序").Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
				DeckEditorTheme.RenderCyanGlowDivider(ui, "sort_div", colW);
			}

			// Structured Sort Rows (Label left + 2 Oval Pills right: Desc / Asc)
			float labelW = MathF.Min(156f, innerW * 0.34f);
			float pillW = MathF.Floor((innerW - labelW - 22f) * 0.5f);

			using (ui.Column("sort_rows").Width(innerW).Shrink(0f).Gap(14f))
			{
				for (int i = 0; i < s_sortRows.Length; i++)
				{
					(string lbl, CardSortMode m1, CardSortMode m2) = s_sortRows[i];
					using (ui.Key(i))
					using (ui.Row("sr_row").Width(innerW).Height(42f).Shrink(0f).Gap(12f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						ui.Label("sr_lbl", lbl).Width(labelW).Bold().FontSize(14.5f).Color(DeckEditorTheme.TextPrimary);

						if (i == 0)
						{
							// Default order pill (single prominent pill + optional reverse!)
							bool selAsc = s.Query.SortMode == m1;
							bool selDesc = s.Query.SortMode == m2;
							if (DeckEditorTheme.RenderOvalPillButton(ui, "sr_b1", "≡↓ 标准序", pillW, 40f, activeLime: selAsc, fontSize: 14f))
							{
								cb.UpdateQuery(s.Query with { SortMode = m1 });
								s.SortDropdownOpen = false;
							}
							if (DeckEditorTheme.RenderOvalPillButton(ui, "sr_b2", "≡↑ 逆序", pillW, 40f, activeLime: selDesc, fontSize: 14f))
							{
								cb.UpdateQuery(s.Query with { SortMode = m2 });
								s.SortDropdownOpen = false;
							}
						}
						else
						{
							string lbl1 = i == 4 ? "A → Z" : "↓ 降序";
							string lbl2 = i == 4 ? "Z → A" : "↑ 升序";
							bool sel1 = s.Query.SortMode == m1;
							bool sel2 = s.Query.SortMode == m2;

							if (DeckEditorTheme.RenderOvalPillButton(ui, "sr_b1", lbl1, pillW, 40f, activeLime: sel1, fontSize: 14f))
							{
								cb.UpdateQuery(s.Query with { SortMode = m1 });
								s.SortDropdownOpen = false;
							}
							if (DeckEditorTheme.RenderOvalPillButton(ui, "sr_b2", lbl2, pillW, 40f, activeLime: sel2, fontSize: 14f))
							{
								cb.UpdateQuery(s.Query with { SortMode = m2 });
								s.SortDropdownOpen = false;
							}
						}
					}
				}
			}

			using (ui.Div("sort_sp").Height(8f).Shrink(0f)) { }
			if (DeckEditorTheme.RenderChamferSlashButton(ui, "sort_cancel", "取消", MathF.Min(innerW, 420f), 44f, primary: false, fontSize: 15.5f))
				s.SortDropdownOpen = false;
		}
	}

	// =========================================================================
	// Screenshot 3: Full-Width Structured "筛选菜单" Modal
	// =========================================================================

	private static void RenderFilterMenuModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 56f, 380f, 1180f);
		float modalH = Math.Clamp(vpH - 44f, 400f, 820f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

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
			.Shadow(0f, 16f, 36f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			// Top Header: Centered "筛选菜单" + Right Hit Count Chamfered Badge
			using (ui.Row("flt_hdr").Size(modalW, 56f).Shrink(0f).Pad(0f, 22f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				using (ui.Div("flt_hl_sp").Width(136f)) { }
				ui.Label("flt_ttl", "筛选菜单").Bold().FontSize(19.5f).Color(DeckEditorTheme.TextPrimary);

				using (ui.Row("flt_hr_bdg").Size(136f, 32f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.SilverBorder).Chamfer(8f, 8f, 8f, 8f))
				{
					ui.Label("flt_cnt_t", $"命中 {s.SearchResult.TotalCount} 张").Bold().FontSize(13f).Color(DeckEditorTheme.LimeBright);
				}
			}

			// Signature Glowing Cyan Horizontal Divider
			DeckEditorTheme.RenderCyanGlowDivider(ui, "flt_cyan_div", modalW);

			// Scrollable Two-Column Filter Categories
			float footerH = 66f;
			float bodyH = MathF.Max(180f, modalH - 58f - footerH);
			float scrollPadX = 24f;
			float scrollW = modalW - scrollPadX * 2f;
			bool wide = scrollW >= 680f;
			float leftColW = wide ? 190f : scrollW;

			using (ui.Column("flt_sc_wrap").Size(modalW, bodyH).Pad(12f, scrollPadX))
			{
				EgoClampedScroll.Render(ui, host, "flt_scroll", s.FilterDrawerScroll, scrollW, bodyH - 24f, (u, cw) =>
				{
					float rightColW = wide ? MathF.Max(300f, cw - leftColW - 18f) : cw;
					int gridCols = wide ? 4 : 3;

					using (u.Column("flt_body").Width(cw).Shrink(0f).Gap(14f))
					{
						// 1. 卡片类别
						RenderFilterRow(u, "fr", "▤", "卡片类别", null, cw, leftColW, rightColW, wide, () =>
						{
							(string Lbl, CardFrameFilter Val)[] frames =
							[
								("全部", CardFrameFilter.All),
								("怪兽", CardFrameFilter.Monster),
								("魔法", CardFrameFilter.Spell),
								("陷阱", CardFrameFilter.Trap),
								("仅主卡组", CardFrameFilter.MainDeckOnly),
								("仅额外卡组", CardFrameFilter.ExtraDeckOnly),
							];
							RenderUniformFilterGrid(u, "fr_g", rightColW, gridCols, frames.Length, (i, bw) =>
							{
								(string lbl, CardFrameFilter val) = frames[i];
								if (RenderMasterFilterButton(u, $"fr_{(int)val}", lbl, s.Query.Frame == val, bw))
									cb.UpdateQuery(s.Query with { Frame = val });
							});
						});

						// 2. 卡片边框 / 怪兽子类型
						RenderFilterRow(u, "ms", "◆", "卡片边框 / 子型", "OR", cw, leftColW, rightColW, wide, () =>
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
						RenderFilterRow(u, "at", "光", "属性", "OR", cw, leftColW, rightColW, wide, () =>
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
						RenderFilterRow(u, "st", "✦", "魔法 · 陷阱的种类", null, cw, leftColW, rightColW, wide, () =>
						{
							RenderUniformFilterGrid(u, "st_g", rightColW, gridCols, s_spellTrapSubtypes.Length, (i, bw) =>
							{
								(string lbl, SpellTrapSubtypeFilter val) = s_spellTrapSubtypes[i];
								if (RenderMasterFilterButton(u, $"st_{i}", lbl, s.Query.SpellTrapSubtype == val, bw))
									cb.UpdateQuery(s.Query with { SpellTrapSubtype = val });
							});
						});

						// 5. 种族
						RenderFilterRow(u, "rc", "❖", "种族", "OR", cw, leftColW, rightColW, wide, () =>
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
						RenderFilterRow(u, "nm", "★", "数值与连接箭头", "单填精确 / 支持 ?", cw, leftColW, rightColW, wide, () =>
						{
							using (u.Row("flt_num_link").Width(rightColW).Wrap().Gap(16f).Align(EgoAlign.Start))
							{
								float numW = MathF.Min(rightColW, 470f);
								using (u.Column("flt_nums").Width(numW).Gap(8f))
								{
									RenderRangeInputRow(u, "lv", "等级 / 阶级 / Link", out s.LevelMinRect, out s.LevelMaxRect);
									RenderRangeInputRow(u, "sc", "灵摆刻度 (Scale)", out s.ScaleMinRect, out s.ScaleMaxRect);
									RenderRangeInputRow(u, "atk", "攻击力 ATK (支持 ?)", out s.AtkMinRect, out s.AtkMaxRect);
									RenderRangeInputRow(u, "def", "守备力 DEF", out s.DefMinRect, out s.DefMaxRect);
								}

								using (u.Column("flt_link_box").Width(174f).Gap(5f))
								{
									u.Label("lm_ttl", "连接箭头 (全包含)").Bold().FontSize(12.5f).Color(DeckEditorTheme.CyanBright);
									(string Sym, int Bit)[][] grid =
									[
										[("↖", 0x040), ("↑", 0x080), ("↗", 0x100)],
										[("←", 0x008), ("清空", 0), ("→", 0x020)],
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
						RenderFilterRow(u, "bl", "⊘", "禁限 · 卡池 · 性别", null, cw, leftColW, rightColW, wide, () =>
						{
							using (u.Column("flt_misc_col").Width(rightColW).Gap(8f))
							{
								(string Lbl, int Bit)[] lims = [("禁止 (0)", 1), ("限制 (1)", 2), ("准限制 (2)", 4), ("无限制 (3)", 8)];
								RenderUniformFilterGrid(u, "lim_g", rightColW, 4, lims.Length, (i, bw) =>
								{
									(string lbl, int bit) = lims[i];
									bool on = (s.Query.BanlistLimitMask & bit) != 0;
									if (RenderMasterFilterButton(u, $"lim_{bit}", lbl, on, bw))
										cb.UpdateQuery(s.Query with { BanlistLimitMask = s.Query.BanlistLimitMask ^ bit });
								});

								(string Lbl, CardPoolFilter Val)[] pools =
								[
									("全部卡池", CardPoolFilter.All),
									("OCG", CardPoolFilter.Ocg),
									("TCG", CardPoolFilter.Tcg),
									("OCG+TCG", CardPoolFilter.OcgAndTcg),
									("DIY/自定义", CardPoolFilter.CustomDiy),
									("内置原创", CardPoolFilter.OriginalBuiltIn),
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
									if (RenderMasterFilterButton(u, "gn_all", "全部性别", !s.Query.Gender.HasValue, gbW))
										cb.UpdateQuery(s.Query with { Gender = null });
									foreach (EraGender g in EraGenderRules.AllGenders)
									{
										if (RenderMasterFilterButton(u, $"gn_{(int)g}", g.ToDisplayName(), s.Query.Gender == g, gbW))
											cb.UpdateQuery(s.Query with { Gender = g });
									}
									if (RenderMasterFilterButton(u, "opt_alt", s.Query.HideAltArts ? "✓ 折叠异画" : "折叠异画", s.Query.HideAltArts, gbW))
										cb.UpdateQuery(s.Query with { HideAltArts = !s.Query.HideAltArts });
									if (RenderMasterFilterButton(u, "opt_rx", s.Query.UseRegex ? "✓ 正则搜索" : "正则搜索", s.Query.UseRegex, gbW))
										cb.UpdateQuery(s.Query with { UseRegex = !s.Query.UseRegex });
								}
							}
						});

						// 8. 32 位效果分类（datas.category · AND）
						RenderFilterRow(u, "cat", "⚡", "效果分类 (32项)", "AND", cw, leftColW, rightColW, wide, () =>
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
			using (ui.Row("flt_footer").Size(modalW, footerH - 1f).Shrink(0f).Pad(10f, 24f).Gap(16f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(6, 12, 20, 248)))
			{
				// Left Chamfered Trash Reset Button
				using (var rstBtn = ui.Row("flt_reset").Size(124f, 42f).Shrink(0f).Gap(6f)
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
					CyberIcons.Render(ui, "flt_rst_i", CyberIcon.Trash2, 16f, rHov ? DeckEditorTheme.Danger : DeckEditorTheme.TextPrimary);
					ui.Label("flt_rst_t", "重置").Bold().FontSize(14.5f).Color(rHov ? DeckEditorTheme.Danger : DeckEditorTheme.TextPrimary);
					if (rstBtn.Clicked())
						cb.ResetAllFilters();
				}

				// Center Two Wide Chamfered Slash Buttons ("取消" & "确认")
				float actionW = Math.Clamp((modalW - 220f) * 0.44f, 128f, 248f);
				using (ui.Row("flt_ft_mid").Gap(18f).Align(EgoAlign.Center))
				{
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "flt_can", "取消", actionW, 42f, primary: false, fontSize: 15f))
						s.FilterDrawerOpen = false;
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "flt_ok", "确认", actionW, 42f, primary: true, fontSize: 15f))
						s.FilterDrawerOpen = false;
				}

				using (ui.Div("flt_ft_sp").Width(124f)) { }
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
							.Bg(EgoColor.FromRgba(18, 36, 58, 240)).Border(1.2f, DeckEditorTheme.CyanBright).Radius(13f))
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

	private static void RenderRangeInputRow(EgoUi ui, string key, string label, out EgoRect minRect, out EgoRect maxRect)
	{
		using (ui.Row($"rng_{key}").Gap(8f).Align(EgoAlign.Center))
		{
			ui.Label($"rng_l_{key}", label).Width(178f).Bold().FontSize(13f).Color(DeckEditorTheme.TextMuted);
			using (var minBox = ui.Div($"rng_min_{key}").Size(118f, 34f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(4f))
				minRect = ui.GetLastRect(ui.Arena.Get(minBox.NodeIndex).Id);
			ui.Label($"rng_sep_{key}", "~").Bold().FontSize(14f).Color(DeckEditorTheme.TextMuted);
			using (var maxBox = ui.Div($"rng_max_{key}").Size(118f, 34f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(4f))
				maxRect = ui.GetLastRect(ui.Arena.Get(maxBox.NodeIndex).Id);
		}
	}

	// =========================================================================
	// Screenshot 5: Right Slide-Out "副菜单" Drawer
	// =========================================================================

	private static void RenderSubmenuDrawer(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float drawerW = Math.Clamp(vpW * 0.34f, 304f, 430f);
		float drawerX = vpW - drawerW;

		using (ui.Div("sub_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(76).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(drawerX, 0f, drawerW, vpH).Contains(host.PointerPosCanvas))
				s.SubmenuOpen = false;
		}

		using (ui.Column("sub_panel")
			.Position(EgoPosition.Fixed).Inset(0f, drawerX).Size(drawerW, vpH)
			.Pad(28f, 24f).Gap(12f).ZIndex(78)
			.Bg(DeckEditorTheme.BgSubmenuPanel).Grad(ui, DeckEditorTheme.BgModalBot, 100f)
			.Border(1.2f, DeckEditorTheme.SilverBorderDim)
			.Shadow(-12f, 0f, 36f, EgoColor.FromRgba(0, 0, 0, 220))
			.CapturePointer())
		{
			float innerW = drawerW - 48f;
			bool editable = s.Session?.IsEditable ?? false;
			bool canRedo = s.Session?.CanRedo ?? false;

			using (ui.Row("sub_hdr").Width(innerW).Height(38f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("sub_ttl", "副菜单").Bold().FontSize(19f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "sub_cls", 32f))
					s.SubmenuOpen = false;
			}

			using (ui.Div("sub_ln").Size(innerW, 1.2f).Shrink(0f).Bg(DeckEditorTheme.CyanHairline)) { }

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_duel", "✦ 用此牌组开始决斗", innerW, accentPrimary: true))
			{
				s.SubmenuOpen = false;
				cb.RequestExit(true);
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_test", "模拟起手 · 超几何概率 · 单人试手", innerW))
			{
				s.SubmenuOpen = false;
				cb.OpenTestHandModal();
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_cosm", editable ? "饰品与封面变更" : "克隆到本地以变更饰品", innerW))
			{
				s.SubmenuOpen = false;
				if (editable) cb.OpenCosmetics();
				else cb.CloneCurrentToLocal();
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_ydke", "YDKE / Omega / .ydk 导入导出", innerW))
			{
				s.SubmenuOpen = false;
				s.YdkeInputText = "";
				s.RequestFocusYdke = true;
				s.YdkeModalOpen = true;
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_shuf", "洗牌打乱主牌组", innerW, rightHint: "[R]"))
			{
				s.SubmenuOpen = false;
				cb.ShuffleMain();
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_redo", "重做上一步操作", innerW, rightHint: canRedo ? "[Ctrl+Y]" : "无"))
			{
				if (canRedo) cb.Redo();
				s.SubmenuOpen = false;
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_hub", "切换牌组（返回我的牌组）", innerW))
			{
				s.SubmenuOpen = false;
				cb.OpenDeckManager();
			}

			if (DeckEditorTheme.RenderSubmenuRow(ui, "sub_exit", "离开牌组编辑（返回主界面）", innerW))
			{
				s.SubmenuOpen = false;
				cb.RequestExit(false);
			}

			// Bottom compact UI Font Zoom strip
			using (ui.Div("sub_sp").Grow(1f)) { }
			using (ui.Row("sub_zoom").Width(innerW).Height(40f).Shrink(0f).Pad(0f, 12f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(DeckEditorTheme.BgBlackBtn).Border(1f, DeckEditorTheme.SilverBorderDim).Radius(6f))
			{
				ui.Label("sub_zl", $"界面字号 ({MathF.Round(host.UiFontScale * 100f):0}%)").Bold().FontSize(13f).Color(DeckEditorTheme.TextMuted);
				using (ui.Row("sub_zb").Gap(8f))
				{
					if (DeckEditorTheme.RenderOvalPillButton(ui, "sub_zm", "A-", 48f, 28f, fontSize: 12.5f))
						cb.AdjustUiFontScale(-0.12f);
					if (DeckEditorTheme.RenderOvalPillButton(ui, "sub_zp", "A+", 48f, 28f, borderOverride: DeckEditorTheme.Lime, fontSize: 12.5f))
						cb.AdjustUiFontScale(+0.12f);
				}
			}
		}
	}

	// =========================================================================
	// Banlist Dropdown & Secondary Utility Modals (Harmonized Master Style)
	// =========================================================================

	private static void RenderBanlistDropdown(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = 360f;
		float h = Math.Clamp(s.Banlists.Count * 42f + 22f, 110f, MathF.Min(460f, vpH - 120f));
		float x = Math.Clamp(s.BanlistButtonRect.Right - w, 12f, MathF.Max(12f, vpW - w - 12f));
		float y = Math.Clamp(s.BanlistButtonRect.Bottom + 6f, 60f, MathF.Max(60f, vpH - h - 12f));

		using (ui.Div("dd_ban_bg").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, w, h).Contains(host.PointerPosCanvas))
				s.BanlistDropdownOpen = false;
		}

		using (ui.Column("dd_ban_pop")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(10f).Gap(4f).ZIndex(80)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 10f, 24f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			string activeId = s.Session?.ActiveBanlistId ?? BanlistCatalog.UnrestrictedId;
			EgoClampedScroll.Render(ui, host, "dd_ban_sc", s.BanlistDropdownScroll, w - 20f, h - 20f, (u, cw) =>
			{
				using (u.Column("dd_ban_col").Width(cw).Shrink(0f).Gap(6f))
				{
					for (int i = 0; i < s.Banlists.Count; i++)
					{
						BanlistSummary b = s.Banlists[i];
						bool sel = string.Equals(b.Id, activeId, StringComparison.OrdinalIgnoreCase);
						string label = b.IsUnrestricted ? b.Name : $"{b.Name}  (禁{b.BannedCount}/限{b.LimitedCount})";
						using (u.Key(i))
						{
							if (DeckEditorTheme.RenderOvalPillButton(u, "ban_opt", label, cw, 36f, activeLime: sel, fontSize: 13.5f))
							{
								s.BanlistDropdownOpen = false;
								cb.SelectBanlist(b.Id);
							}
						}
					}
				}
			});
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
			.Shadow(0f, 14f, 32f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			float innerW = w - 36f;
			using (ui.Row("bka_hdr").Width(innerW).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("bka_ttl", $"★ 分配收藏夹 · {Truncate(cardName, 14)}").Bold().FontSize(16f).Color(DeckEditorTheme.TextPrimary);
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
						if (DeckEditorTheme.RenderOvalPillButton(ui, "bka_item", $"{(has ? "✓ " : "○ ")}{listName}  ({count} 张)", innerW, 38f, activeLime: has, fontSize: 13.5f))
							cb.ToggleBookmark(code, listName);
					}
				}
			}

			using (ui.Row("bka_new").Width(innerW).Height(38f).Shrink(0f).Gap(8f).Align(EgoAlign.Center))
			{
				using (var nslot = ui.Div("bka_nslot").Grow(1f).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(5f))
					s.NewBookmarkListRect = ui.GetLastRect(ui.Arena.Get(nslot.NodeIndex).Id);
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "bka_nbtn", "+ 新建并加入", 128f, 36f, primary: true, fontSize: 13f))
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
			ui.Label("rn_ttl", "牌组名称与分组设置").Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "rn_div", innerW);

			ui.Label("rn_l1", "牌组名称").FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var nBox = ui.Div("rn_n_slot").Width(innerW).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.Lime).Radius(5f))
				s.RenameNameRect = ui.GetLastRect(ui.Arena.Get(nBox.NodeIndex).Id);

			ui.Label("rn_l2", "分组文件夹（留空表示默认根目录）").FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var gBox = ui.Div("rn_g_slot").Width(innerW).Height(36f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.SilverBorder).Radius(5f))
				s.RenameGroupRect = ui.GetLastRect(ui.Arena.Get(gBox.NodeIndex).Id);

			using (ui.Row("rn_btns").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "rn_cancel", "取消", 120f, 38f, fontSize: 14f))
					s.RenameModalOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "rn_ok", "保存修改", 136f, 38f, primary: true, fontSize: 14f))
				{
					s.RenameModalOpen = false;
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
				ui.Label("yd_ttl", "YDKE / Omega / .ydk 导入导出").Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "yd_x", 30f))
					s.YdkeModalOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "yd_div", innerW);

			using (ui.Row("yd_exp").Width(innerW).Wrap().Gap(10f))
			{
				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_cp_ydke", "复制 YDKE 链接", 162f, 36f, borderOverride: DeckEditorTheme.Lime, fontSize: 13.5f))
					cb.CopyYdkeToClipboard();

				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_cp_ydk", "复制 .ydk 文本", 156f, 36f, fontSize: 13.5f))
					cb.CopyYdkToClipboard();

				if (DeckEditorTheme.RenderOvalPillButton(ui, "yd_paste_imp", "直接导入剪贴板", 166f, 36f, borderOverride: DeckEditorTheme.CyanBright, fontSize: 13.5f))
				{
					string clip = DisplayServer.ClipboardGet() ?? "";
					cb.ImportDeckText(clip);
					s.YdkeModalOpen = false;
					s.DeckHubOpen = false;
				}
			}

			ui.Label("yd_lbl", "或粘贴 ydke:// 链接 / Omega 代码到下方输入框：").FontSize(12.5f).Color(DeckEditorTheme.TextMuted);
			using (var slot = ui.Div("yd_slot").Width(innerW).Height(38f).Bg(DeckEditorTheme.BgInputDark).Border(1.2f, DeckEditorTheme.CyanRule).Radius(5f))
				s.YdkeInputRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);

			using (ui.Row("yd_acts").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "yd_cls", "取消", 118f, 38f, fontSize: 14f))
					s.YdkeModalOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "yd_imp", "导入到当前牌组", 168f, 38f, primary: true, fontSize: 14f))
				{
					cb.ImportDeckText(s.YdkeInputText);
					s.YdkeModalOpen = false;
					s.DeckHubOpen = false;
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
			ui.Label("cl_t", "确认清空当前牌组？").Bold().FontSize(17f).Color(EgoColor.FromHex("#FFD6CC"));
			DeckEditorTheme.RenderCyanGlowDivider(ui, "cl_div", innerW);
			ui.Label("cl_d", "主牌组、额外牌组与副牌组将全部清空（清空后仍可按 Ctrl+Z 撤销）。").Width(innerW).FontSize(13f).Color(DeckEditorTheme.TextMuted);
			using (ui.Row("cl_r").Width(innerW).Justify(EgoJustify.End).Gap(12f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cl_no", "取消", 122f, 38f, fontSize: 14f))
					s.ClearConfirmOpen = false;
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "cl_yes", "确认清空", 136f, 38f, danger: true, fontSize: 14f))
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
			ui.Label("ue_t", "当前牌组存在未保存修改").Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary);
			DeckEditorTheme.RenderCyanGlowDivider(ui, "ue_div", innerW);
			ui.Label("ue_d", $"是否保存「{s.Session?.DeckName}」后再离开？").FontSize(13.5f).Color(DeckEditorTheme.TextMuted);
			using (ui.Row("ue_r").Width(innerW).Justify(EgoJustify.End).Gap(10f))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_cancel", "继续编辑", 118f, 38f, fontSize: 13.5f))
				{
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
				}
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_discard", "放弃修改", 118f, 38f, danger: true, fontSize: 13.5f))
				{
					bool startDuel = s.PendingStartDuelAfterExit;
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					cb.ConfirmExit(false, startDuel);
				}
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "ue_save", "保存并离开", 138f, 38f, primary: true, fontSize: 13.5f))
				{
					bool startDuel = s.PendingStartDuelAfterExit;
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					cb.ConfirmExit(true, startDuel);
				}
			}
		}
	}

	private static void RenderMobileActionSheet(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		if (s.InspectedCardCode <= 0) { s.MobileActionSheetOpen = false; return; }
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(540f, vpW - 24f);
		float h = MathF.Min(460f, vpH - 36f);
		float x = (vpW - w) * 0.5f;
		float y = (vpH - h) * 0.5f;

		using (ui.Div("mas_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(DeckEditorTheme.BackdropDim).ZIndex(82).CapturePointer()) { }
		using (ui.Column("mas_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(14f).Gap(10f).ZIndex(84)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(10f, 10f, 10f, 10f).CapturePointer())
		{
			DeckEditorViews.RenderInspectorSummaryContent(ui, s, cb, w - 28f, h - 88f, compactSheet: true);

			using (ui.Row("mas_acts").Width(w - 28f).Justify(EgoJustify.SpaceBetween).Gap(6f))
			{
				using (ui.Row("mas_left").Gap(6f).Wrap())
				{
					if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_add_m", "+ 主/额外", 96f, 34f, activeLime: true, fontSize: 12.5f))
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Main, -1);

					if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_add_s", "+ 副卡组", 86f, 34f, fontSize: 12.5f))
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Side, -1);

					bool isBk = cb.IsCardBookmarked(s.InspectedCardCode);
					if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_bk", isBk ? "★" : "☆", 44f, 34f, activeLime: isBk, fontSize: 14f))
						cb.ToggleBookmark(s.InspectedCardCode, null);

					if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_rel", "关联卡", 76f, 34f, fontSize: 12.5f))
					{
						s.MobileActionSheetOpen = false;
						cb.ShowRelatedCards(s.InspectedCardCode);
					}

					if (!s.MobileSheetFromCatalog && s.MobileSheetSourceIndex >= 0)
					{
						if (DeckEditorTheme.RenderOvalPillButton(ui, "mas_rm", "- 移除", 74f, 34f, borderOverride: DeckEditorTheme.Danger, fontSize: 12.5f))
						{
							cb.RemoveCard(s.MobileSheetSourceZone, s.MobileSheetSourceIndex);
							s.MobileActionSheetOpen = false;
						}
					}
				}

				if (DeckEditorTheme.RenderChamferSlashButton(ui, "mas_cls", "关闭", 74f, 34f, fontSize: 12.5f))
					s.MobileActionSheetOpen = false;
			}
		}
	}

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";
}
