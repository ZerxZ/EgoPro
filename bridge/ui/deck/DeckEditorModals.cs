using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器弹窗与抽屉模块：
/// - 14 维高级筛选抽屉（关闭不清空条件！含 8 向连接箭头 3×3 矩阵、智能单值/区间输入框、禁限/卡池/Era 四性别）
/// - 本地/BYOD 卡组切换与管理弹窗（新建并自动检测剪贴板导入、克隆到本地、复制、删除）
/// - 重命名/分组弹窗、YDKE/.ydk 导入导出弹窗、清空确认/未保存离开确认、移动端卡片操作面板
/// </summary>
public static class DeckEditorModals
{
	private static readonly EgoColor Backdrop = EgoColor.FromRgba(4, 8, 16, 178);
	private static readonly EgoColor ModalBg = EgoColor.FromRgba(12, 18, 32, 248);
	private static readonly EgoColor CardBg = EgoColor.FromRgba(22, 33, 52, 244);
	private static readonly EgoColor BtnBg = EgoColor.FromHex("#243652");
	private static readonly EgoColor BtnActiveBg = EgoColor.FromHex("#1A5D75");
	private static readonly EgoColor BtnBorder = EgoColor.FromHex("#5C84B8");
	private static readonly EgoColor BorderCyan = EgoColor.FromHex("#54C4EE");
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#E9C46A");
	private static readonly EgoColor BorderMint = EgoColor.FromHex("#6FF2C6");
	private static readonly EgoColor BorderDanger = EgoColor.FromHex("#E76F51");
	private static readonly EgoColor TextMuted = EgoColor.FromHex("#C2D6F2");

	private static readonly (string Label, uint Bit)[] s_monsterSubtypes =
	[
		("通常", (uint)CardType.Normal),
		("效果", (uint)CardType.Effect),
		("仪式", (uint)CardType.Ritual),
		("融合", (uint)CardType.Fusion),
		("同调", (uint)CardType.Synchro),
		("超量", (uint)CardType.Xyz),
		("连接", (uint)CardType.Link),
		("灵摆", (uint)CardType.Pendulum),
		("调整", (uint)CardType.Tuner),
		("反转", (uint)CardType.Flip),
		("灵魂", (uint)CardType.Spirit),
		("同盟", (uint)CardType.Union),
		("二重", (uint)CardType.Dual),
		("卡通", (uint)CardType.Toon),
		("特召", (uint)CardType.SpSummon),
		("非效果", CardSearchQuery.NonEffectSubtypeBit),
	];

	private static readonly (string Label, SpellTrapSubtypeFilter Val)[] s_spellTrapSubtypes =
	[
		("全部", SpellTrapSubtypeFilter.All),
		("通常魔", SpellTrapSubtypeFilter.NormalSpell),
		("速攻魔", SpellTrapSubtypeFilter.QuickPlaySpell),
		("永续魔", SpellTrapSubtypeFilter.ContinuousSpell),
		("装备魔", SpellTrapSubtypeFilter.EquipSpell),
		("场地魔", SpellTrapSubtypeFilter.FieldSpell),
		("仪式魔", SpellTrapSubtypeFilter.RitualSpell),
		("通常陷", SpellTrapSubtypeFilter.NormalTrap),
		("永续陷", SpellTrapSubtypeFilter.ContinuousTrap),
		("反击陷", SpellTrapSubtypeFilter.CounterTrap),
	];

	private static readonly (string Label, int Bit, string Hex)[] s_attributes =
	[
		("地", (int)CardAttribute.Earth, "#C99A5A"),
		("水", (int)CardAttribute.Water, "#48A8F0"),
		("炎", (int)CardAttribute.Fire, "#F06449"),
		("风", (int)CardAttribute.Wind, "#52D18A"),
		("光", (int)CardAttribute.Light, "#F4D35E"),
		("暗", (int)CardAttribute.Dark, "#B278F2"),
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

	private static readonly (string Label, CardSortMode Mode)[] s_sortModes =
	[
		("默认规范 ↑", CardSortMode.DefaultAsc),
		("默认规范 ↓", CardSortMode.DefaultDesc),
		("星级/Link ↓", CardSortMode.LevelDesc),
		("星级/Link ↑", CardSortMode.LevelAsc),
		("攻击力 ↓", CardSortMode.AtkDesc),
		("攻击力 ↑", CardSortMode.AtkAsc),
		("守备力 ↓", CardSortMode.DefDesc),
		("守备力 ↑", CardSortMode.DefAsc),
		("卡名 A→Z", CardSortMode.NameAsc),
		("卡名 Z→A", CardSortMode.NameDesc),
		("卡密 ↑", CardSortMode.IdAsc),
		("卡密 ↓", CardSortMode.IdDesc),
	];

	public static string GetSortModeLabel(CardSortMode mode)
	{
		foreach ((string lbl, CardSortMode m) in s_sortModes)
			if (m == mode) return lbl;
		return "默认规范 ↑";
	}

	public static void RenderOverlays(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		if (s.BanlistDropdownOpen)
			RenderBanlistDropdown(ui, host, s, cb);
		if (s.SortDropdownOpen)
			RenderSortDropdown(ui, host, s, cb);
		if (s.FilterDrawerOpen)
			RenderFilterDrawer(ui, host, s, cb);
		if (s.DeckModalOpen)
			RenderDeckManagerModal(ui, host, s, cb);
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
		if (s.MobileActionSheetOpen)
			RenderMobileActionSheet(ui, s, cb);
	}

	private static void RenderBanlistDropdown(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = 350f;
		float h = Math.Clamp(s.Banlists.Count * 42f + 20f, 110f, MathF.Min(460f, vpH - 120f));
		float x = Math.Clamp(s.BanlistButtonRect.X, 12f, MathF.Max(12f, vpW - w - 12f));
		float y = Math.Clamp(s.BanlistButtonRect.Bottom + 6f, 60f, MathF.Max(60f, vpH - h - 12f));

		using (var bg = ui.Div("dd_ban_bg").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame)
			{
				EgoRect popRect = new(x, y, w, h);
				if (!popRect.Contains(host.PointerPosCanvas))
					s.BanlistDropdownOpen = false;
			}
		}

		using (ui.Column("dd_ban_pop")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(8f).Gap(4f).ZIndex(80)
			.Bg(ModalBg).Border(1.8f, BorderCyan).Radius(10f).Shadow(0f, 8f, 20f).CapturePointer())
		{
			string activeId = s.Session?.ActiveBanlistId ?? BanlistCatalog.UnrestrictedId;
			EgoClampedScroll.Render(ui, host, "dd_ban_sc", s.BanlistDropdownScroll, w - 16f, h - 16f, (u, cw) =>
			{
				using (u.Column("dd_ban_col").Width(cw).Shrink(0f).Gap(5f))
				{
					for (int i = 0; i < s.Banlists.Count; i++)
					{
						BanlistSummary b = s.Banlists[i];
						bool sel = string.Equals(b.Id, activeId, StringComparison.OrdinalIgnoreCase);
						string label = b.IsUnrestricted ? b.Name : $"{b.Name}  (禁{b.BannedCount}/限{b.LimitedCount})";
						using (u.Key(i))
						{
							if (u.Button("ban_opt", label).Width(cw).Height(38f).Pad(4f).Shrink(0f).Bold().FontSize(14f)
								.Bg(sel ? BtnActiveBg : CardBg)
								.Border(1.3f, sel ? BorderMint : BtnBorder)
								.Color(sel ? BorderMint : EgoColor.White)
								.Radius(6f).Clicked())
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

	private static void RenderSortDropdown(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = 224f;
		float h = MathF.Min(s_sortModes.Length * 36f + 20f, vpH - 120f);
		float x = Math.Clamp(s.SortButtonRect.Right - w, 12f, MathF.Max(12f, vpW - w - 12f));
		float y = Math.Clamp(s.SortButtonRect.Bottom + 6f, 60f, MathF.Max(60f, vpH - h - 12f));

		using (ui.Div("dd_sort_bg").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame)
			{
				EgoRect popRect = new(x, y, w, h);
				if (!popRect.Contains(host.PointerPosCanvas))
					s.SortDropdownOpen = false;
			}
		}

		using (ui.Column("dd_sort_pop")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(8f).Gap(4f).ZIndex(80)
			.Bg(ModalBg).Border(1.8f, BorderCyan).Radius(10f).Shadow(0f, 8f, 20f).CapturePointer())
		{
			for (int i = 0; i < s_sortModes.Length; i++)
			{
				(string lbl, CardSortMode m) = s_sortModes[i];
				bool sel = s.Query.SortMode == m;
				using (ui.Key(i))
				{
					if (ui.Button("sort_opt", lbl).Width(w - 16f).Height(32f).Pad(4f).Shrink(0f).Bold().FontSize(13.5f)
						.Bg(sel ? BtnActiveBg : CardBg)
						.Border(1.2f, sel ? BorderMint : BtnBorder)
						.Color(sel ? BorderMint : EgoColor.White)
						.Radius(5f).Clicked())
					{
						s.SortDropdownOpen = false;
						cb.UpdateQuery(s.Query with { SortMode = m });
					}
				}
			}
		}
	}

	private static void RenderFilterDrawer(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 64f, 360f, 920f);
		float modalH = Math.Clamp(vpH - 52f, 380f, 810f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

		using (ui.Div("flt_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(74).CapturePointer())
		{
			if (host.LeftPressedThisFrame)
			{
				EgoRect box = new(x, y, modalW, modalH);
				if (!box.Contains(host.PointerPosCanvas))
					s.FilterDrawerOpen = false;
			}
		}

		using (ui.Column("flt_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(14f).Gap(10f).ZIndex(76)
			.Bg(ModalBg).Border(2f, BorderCyan).Radius(12f).Shadow(0f, 12f, 28f).CapturePointer())
		{
			// Header
			using (ui.Row("flt_hdr").Width(modalW - 28f).Height(42f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("flt_ttl", $"✦ 15 维高级筛选（命中 {s.SearchResult.TotalCount} 张 · 含 32 项效果分类 · 关闭保留条件）")
					.Bold().FontSize(16.5f).Color(BorderGold);

				using (ui.Row("flt_hdr_acts").Gap(8f).Align(EgoAlign.Center))
				{
					if (ui.Button("flt_reset", "全部重置").Bold().FontSize(14f).Pad(8f)
						.Bg(EgoColor.FromHex("#522430")).Border(1.3f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(6f).Clicked())
					{
						cb.ResetAllFilters();
					}
					if (ui.Button("flt_close", "完成 ✓").Bold().FontSize(14f).Pad(8f)
						.Bg(BtnActiveBg).Border(1.5f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
					{
						s.FilterDrawerOpen = false;
					}
				}
			}

			float bodyW = modalW - 28f;
			float bodyH = MathF.Max(140f, modalH - 94f);

			EgoClampedScroll.Render(ui, host, "flt_scroll", s.FilterDrawerScroll, bodyW, bodyH, (u, cw) =>
			{
				using (u.Column("flt_body").Width(cw).Shrink(0f).Gap(10f))
				{
					// 1. 卡片大类
					RenderSectionLabel(u, "卡片类别");
					using (u.Row("flt_frame").Width(cw).Wrap().Gap(6f))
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
						foreach ((string lbl, CardFrameFilter val) in frames)
						{
							bool on = s.Query.Frame == val;
							if (RenderChip(u, $"fr_{(int)val}", lbl, on, BorderCyan))
								cb.UpdateQuery(s.Query with { Frame = val });
						}
					}

					// 2. 怪兽子类型（多选 OR）
					RenderSectionLabel(u, "怪兽子类型（可多选）");
					using (u.Row("flt_msub").Width(cw).Wrap().Gap(6f))
					{
						for (int i = 0; i < s_monsterSubtypes.Length; i++)
						{
							(string lbl, uint bit) = s_monsterSubtypes[i];
							bool on = (s.Query.MonsterSubtypesMask & bit) != 0;
							if (RenderChip(u, $"ms_{i}", lbl, on, BorderGold))
								cb.UpdateQuery(s.Query with { MonsterSubtypesMask = s.Query.MonsterSubtypesMask ^ bit });
						}
					}

					// 3. 魔法 / 陷阱种类
					RenderSectionLabel(u, "魔法 / 陷阱种类");
					using (u.Row("flt_st").Width(cw).Wrap().Gap(6f))
					{
						for (int i = 0; i < s_spellTrapSubtypes.Length; i++)
						{
							(string lbl, SpellTrapSubtypeFilter val) = s_spellTrapSubtypes[i];
							bool on = s.Query.SpellTrapSubtype == val;
							if (RenderChip(u, $"st_{i}", lbl, on, EgoColor.FromHex("#5CE1B8")))
								cb.UpdateQuery(s.Query with { SpellTrapSubtype = val });
						}
					}

					// 4. 属性（多选 OR）
					RenderSectionLabel(u, "怪兽属性（可多选）");
					using (u.Row("flt_attr").Width(cw).Wrap().Gap(6f))
					{
						for (int i = 0; i < s_attributes.Length; i++)
						{
							(string lbl, int bit, string hex) = s_attributes[i];
							bool on = (s.Query.AttributeMask & bit) != 0;
							if (RenderChip(u, $"at_{i}", lbl, on, EgoColor.FromHex(hex)))
								cb.UpdateQuery(s.Query with { AttributeMask = s.Query.AttributeMask ^ bit });
						}
					}

					// 5. 种族（多选 OR）
					RenderSectionLabel(u, "怪兽种族（可多选）");
					using (u.Row("flt_race").Width(cw).Wrap().Gap(5f))
					{
						for (int i = 0; i < s_races.Length; i++)
						{
							(string lbl, int bit) = s_races[i];
							bool on = (s.Query.RaceMask & bit) != 0;
							if (RenderChip(u, $"rc_{i}", lbl, on, BorderCyan))
								cb.UpdateQuery(s.Query with { RaceMask = s.Query.RaceMask ^ bit });
						}
					}

					// 6. 数值区间（单填精确 / 双填闭区间，ATK/DEF 支持输入 ?） + 8 向连接箭头矩阵
					using (u.Row("flt_num_link").Width(cw).Wrap().Gap(14f).Align(EgoAlign.Start))
					{
						float numW = MathF.Min(cw, 470f);
						using (u.Column("flt_nums").Width(numW).Gap(8f))
						{
							RenderSectionLabel(u, "数值条件（只填一格 = 精确匹配；填两格 = 闭区间；攻守可填 ?）");
							RenderRangeInputRow(u, "lv", "星级 / 阶级 / Link", out s.LevelMinRect, out s.LevelMaxRect);
							RenderRangeInputRow(u, "sc", "灵摆刻度 (Scale)", out s.ScaleMinRect, out s.ScaleMaxRect);
							RenderRangeInputRow(u, "atk", "攻击力 ATK (支持 ?)", out s.AtkMinRect, out s.AtkMaxRect);
							RenderRangeInputRow(u, "def", "守备力 DEF (排除连接)", out s.DefMinRect, out s.DefMaxRect);
						}

						// 8 向连接箭头 3×3 矩阵（AND 严格子集）
						using (u.Column("flt_link_box").Width(178f).Gap(6f))
						{
							RenderSectionLabel(u, "连接箭头 (全包含)");
							(string Sym, int Bit)[][] grid =
							[
								[("↖", 0x040), ("↑", 0x080), ("↗", 0x100)],
								[("←", 0x008), ("清空", 0), ("→", 0x020)],
								[("↙", 0x001), ("↓", 0x002), ("↘", 0x004)],
							];
							for (int r = 0; r < 3; r++)
							{
								using (u.Row($"lm_r{r}").Gap(6f))
								{
									for (int c = 0; c < 3; c++)
									{
										(string sym, int bit) = grid[r][c];
										if (bit == 0)
										{
											if (u.Button("lm_clr", sym).Size(56f, 36f).Pad(2f).Bold().FontSize(12.5f)
												.Bg(CardBg).Border(1.1f, BtnBorder).Color(TextMuted).Radius(6f).Clicked())
												cb.UpdateQuery(s.Query with { LinkMarkerMask = 0 });
										}
										else
										{
											bool on = (s.Query.LinkMarkerMask & bit) != 0;
											if (u.Button($"lm_{r}_{c}", sym).Size(56f, 36f).Pad(2f).Bold().FontSize(17f)
												.Bg(on ? EgoColor.FromHex("#194C80") : CardBg)
												.Border(1.5f, on ? BorderMint : BtnBorder)
												.Color(on ? BorderMint : EgoColor.White).Radius(6f).Clicked())
												cb.UpdateQuery(s.Query with { LinkMarkerMask = s.Query.LinkMarkerMask ^ bit });
										}
									}
								}
							}
						}
					}

					// 7. 禁限状态 + 卡池/OT + Era 四性别 + 检索选项
					RenderSectionLabel(u, "禁限状态（按当前禁限表，可多选）");
					using (u.Row("flt_lim").Width(cw).Wrap().Gap(6f))
					{
						(string Lbl, int Bit, EgoColor Col)[] lims =
						[
							("禁止 (0)", 1, BorderDanger),
							("限制 (1)", 2, BorderGold),
							("准限制 (2)", 4, BorderCyan),
							("无限制 (3)", 8, BorderMint),
						];
						foreach ((string lbl, int bit, EgoColor col) in lims)
						{
							bool on = (s.Query.BanlistLimitMask & bit) != 0;
							if (RenderChip(u, $"lim_{bit}", lbl, on, col))
								cb.UpdateQuery(s.Query with { BanlistLimitMask = s.Query.BanlistLimitMask ^ bit });
						}
					}

					RenderSectionLabel(u, "发行卡池 / OT 与 Era 怪兽四性别");
					using (u.Row("flt_pool").Width(cw).Wrap().Gap(6f))
					{
						(string Lbl, CardPoolFilter Val)[] pools =
						[
							("全部卡池", CardPoolFilter.All),
							("OCG", CardPoolFilter.Ocg),
							("TCG", CardPoolFilter.Tcg),
							("OCG+TCG", CardPoolFilter.OcgAndTcg),
							("DIY/自定义", CardPoolFilter.CustomDiy),
							("内置原创", CardPoolFilter.OriginalBuiltIn),
						];
						foreach ((string lbl, CardPoolFilter val) in pools)
						{
							if (RenderChip(u, $"pl_{(int)val}", lbl, s.Query.Pool == val, BorderCyan))
								cb.UpdateQuery(s.Query with { Pool = val });
						}
					}

					using (u.Row("flt_gen").Width(cw).Wrap().Gap(6f))
					{
						if (RenderChip(u, "gn_all", "全部性别", !s.Query.Gender.HasValue, BorderGold))
							cb.UpdateQuery(s.Query with { Gender = null });
						foreach (EraGender g in EraGenderRules.AllGenders)
						{
							if (RenderChip(u, $"gn_{(int)g}", g.ToDisplayName(), s.Query.Gender == g, EgoColor.FromHex("#D68CE8")))
								cb.UpdateQuery(s.Query with { Gender = g });
						}

						if (RenderChip(u, "opt_alt", s.Query.HideAltArts ? "✓ 折叠异画" : "折叠异画", s.Query.HideAltArts, BorderMint))
							cb.UpdateQuery(s.Query with { HideAltArts = !s.Query.HideAltArts });
						if (RenderChip(u, "opt_rx", s.Query.UseRegex ? "✓ 正则搜索" : "正则搜索", s.Query.UseRegex, BorderGold))
							cb.UpdateQuery(s.Query with { UseRegex = !s.Query.UseRegex });
					}

					// 8. 32 位效果分类（datas.category，多选 AND）
					using (u.Row("flt_cat_hdr").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						RenderSectionLabel(u, "效果分类（datas.category · 多选同时满足 AND）");
						if (s.Query.CategoryMask != 0)
						{
							if (u.Button("flt_cat_clr", "清空分类").Height(26f).Pad(5f).Bold().FontSize(12f)
								.Bg(EgoColor.FromHex("#522430")).Border(1.1f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(5f).Clicked())
								cb.UpdateQuery(s.Query with { CategoryMask = 0 });
						}
					}
					using (u.Row("flt_cat_grid").Width(cw).Wrap().Gap(5f))
					{
						for (int i = 0; i < CardCategorySideLoader.AllCategories.Length; i++)
						{
							(string lbl, uint bit) = CardCategorySideLoader.AllCategories[i];
							bool on = (s.Query.CategoryMask & bit) != 0;
							if (RenderChip(u, $"cat_{i}", lbl, on, BorderMint))
								cb.UpdateQuery(s.Query with { CategoryMask = s.Query.CategoryMask ^ bit });
						}
					}
				}
			});
		}
	}

	private static void RenderRangeInputRow(EgoUi ui, string key, string label, out EgoRect minRect, out EgoRect maxRect)
	{
		using (ui.Row($"rng_{key}").Gap(8f).Align(EgoAlign.Center))
		{
			ui.Label($"rng_l_{key}", label).Width(205f).Bold().FontSize(13.5f).Color(TextMuted);
			using (var minBox = ui.Div($"rng_min_{key}").Size(124f, 34f).Bg(EgoColor.FromRgba(8, 12, 22, 226)).Border(1.2f, BtnBorder).Radius(5f))
				minRect = ui.GetLastRect(ui.Arena.Get(minBox.NodeIndex).Id);
			ui.Label($"rng_sep_{key}", "~").Bold().FontSize(14f).Color(TextMuted);
			using (var maxBox = ui.Div($"rng_max_{key}").Size(124f, 34f).Bg(EgoColor.FromRgba(8, 12, 22, 226)).Border(1.2f, BtnBorder).Radius(5f))
				maxRect = ui.GetLastRect(ui.Arena.Get(maxBox.NodeIndex).Id);
		}
	}

	private static void RenderDeckManagerModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 44f, 360f, 1180f);
		float modalH = Math.Clamp(vpH - 44f, 400f, 790f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;
		bool twoPane = modalW >= 820f;

		using (ui.Div("dm_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(74).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.DeckModalOpen = false;
		}

		using (ui.Column("dm_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(14f).Gap(10f).ZIndex(76)
			.Bg(ModalBg).Border(2f, BorderGold).Radius(12f).Shadow(0f, 12f, 28f).CapturePointer())
		{
			float innerW = modalW - 28f;
			using (ui.Row("dm_hdr").Width(innerW).Height(40f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("dm_ttl", $"✦ 卡组管理（共 {s.AllDecks.Count} 套 · 本地目录 decks/）").Bold().FontSize(16.5f).Color(BorderGold);
				using (ui.Row("dm_hdr_r").Gap(8f).Align(EgoAlign.Center))
				{
					if (ui.Button("dm_batch_tog", s.BatchSelectMode ? "退出批量" : "批量管理").Bold().FontSize(13.5f).Pad(8f)
						.Bg(s.BatchSelectMode ? BtnActiveBg : BtnBg)
						.Border(1.3f, s.BatchSelectMode ? BorderMint : BorderCyan)
						.Color(s.BatchSelectMode ? BorderMint : EgoColor.White).Radius(6f).Clicked())
					{
						s.BatchSelectMode = !s.BatchSelectMode;
						if (!s.BatchSelectMode)
							s.BatchSelectedIds.Clear();
					}
					if (ui.Button("dm_close", "关闭").Bold().FontSize(14f).Pad(8f).Bg(BtnBg).Border(1.3f, BtnBorder).Color(EgoColor.White).Radius(6f).Clicked())
						s.DeckModalOpen = false;
				}
			}

			float bodyH = MathF.Max(220f, modalH - 78f);
			float leftW = twoPane ? MathF.Floor(innerW * 0.52f) : innerW;
			float rightW = twoPane ? MathF.Max(280f, innerW - leftW - 12f) : 0f;

			using (ui.Row("dm_split").Size(innerW, bodyH).Gap(12f).Align(EgoAlign.Stretch))
			{
				// LEFT PANE: Search + New + Source/Group Tabs + Batch Bar + Virtualized Deck List
				using (ui.Column("dm_left").Size(leftW, bodyH).Gap(8f))
				{
					float usedLeftH = 0f;

					// Search & New Deck rows
					using (ui.Row("dm_search_row").Width(leftW).Height(36f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var searchSlot = ui.Div("dm_search_slot").Grow(1f).Height(34f).Bg(CardBg).Border(1.3f, BorderCyan).Radius(6f))
							s.DeckSearchRect = ui.GetLastRect(ui.Arena.Get(searchSlot.NodeIndex).Id);
						if (!string.IsNullOrEmpty(s.DeckSearchText))
						{
							if (ui.Button("dm_s_clr", "清空").Height(34f).Pad(6f).FontSize(12.5f).Bg(BtnBg).Border(1.1f, BtnBorder).Color(TextMuted).Radius(6f).Clicked())
							{
								s.DeckSearchText = "";
								s.DeckModalScroll.ResetScroll();
							}
						}
					}
					usedLeftH += 44f;

					using (ui.Row("dm_new_row").Width(leftW).Height(36f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var nameSlot = ui.Div("dm_new_slot").Grow(1f).Height(34f).Bg(CardBg).Border(1.2f, BtnBorder).Radius(6f))
							s.NewDeckNameRect = ui.GetLastRect(ui.Arena.Get(nameSlot.NodeIndex).Id);

						if (ui.Button("dm_new_btn", "+ 新建").Height(34f).Bold().FontSize(13f).Pad(8f)
							.Bg(BtnActiveBg).Border(1.3f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
						{
							cb.CreateNewDeck(s.NewDeckNameText, false);
							s.NewDeckNameText = "";
							s.DeckModalOpen = false;
						}
						if (ui.Button("dm_new_clip", "剪贴板新建").Height(34f).Bold().FontSize(13f).Pad(8f)
							.Bg(EgoColor.FromHex("#2C3E66")).Border(1.3f, BorderGold).Color(BorderGold).Radius(6f).Clicked())
						{
							cb.CreateNewDeck(s.NewDeckNameText, true);
							s.NewDeckNameText = "";
							s.DeckModalOpen = false;
						}
					}
					usedLeftH += 44f;

					// Source Filter tabs
					using (ui.Row("dm_tabs").Width(leftW).Height(34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						(string Id, string Lbl)[] tabs =
						[
							("all", "全部"),
							("local", "★ 本地可写"),
							("external", "外部 BYOD"),
							("builtin", "内置原创"),
						];
						foreach ((string id, string lbl) in tabs)
						{
							if (RenderChip(ui, $"dmt_{id}", lbl, s.DeckModalFilter == id, BorderCyan))
							{
								s.DeckModalFilter = id;
								if (id != "local" && id != "all")
									s.DeckGroupFilter = "";
								s.DeckModalScroll.ResetScroll();
							}
						}
					}
					usedLeftH += 42f;

					// Local Group filter chips (when local folders exist)
					if (s.LocalGroups.Count > 0 && s.DeckModalFilter is "all" or "local")
					{
						using (ui.Row("dm_grps").Width(leftW).Height(30f).Shrink(0f).Gap(5f).Overflow(EgoOverflow.Hidden).Align(EgoAlign.Center))
						{
							if (RenderChip(ui, "dmg_all", "全部分组", s.DeckGroupFilter == "", BorderGold))
							{
								s.DeckGroupFilter = "";
								s.DeckModalScroll.ResetScroll();
							}
							if (RenderChip(ui, "dmg_root", "未分组", s.DeckGroupFilter == "__root__", BorderGold))
							{
								s.DeckGroupFilter = "__root__";
								s.DeckModalScroll.ResetScroll();
							}
							for (int gi = 0; gi < s.LocalGroups.Count; gi++)
							{
								string grp = s.LocalGroups[gi];
								if (RenderChip(ui, $"dmg_{gi}", grp, string.Equals(s.DeckGroupFilter, grp, StringComparison.OrdinalIgnoreCase), BorderMint))
								{
									s.DeckGroupFilter = grp;
									s.DeckModalScroll.ResetScroll();
								}
							}
						}
						usedLeftH += 38f;
					}

					// Batch operation bar (only visible in BatchSelectMode)
					if (s.BatchSelectMode)
					{
						using (ui.Row("dm_batch_bar").Width(leftW).Height(38f).Shrink(0f).Pad(3f, 6f).Gap(6f).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(24, 42, 68, 236)).Border(1.2f, BorderMint).Radius(7f))
						{
							ui.Label("dmb_cnt", $"已选 {s.BatchSelectedIds.Count}").Shrink(0f).Bold().FontSize(12.5f).Color(BorderMint);
							using (var gslot = ui.Div("dmb_grp_slot").Grow(1f).Height(30f).Bg(CardBg).Border(1.1f, BtnBorder).Radius(5f))
								s.BatchMoveGroupRect = ui.GetLastRect(ui.Arena.Get(gslot.NodeIndex).Id);

							bool hasSel = s.BatchSelectedIds.Count > 0;
							if (ui.Button("dmb_mv", "移至分组").Height(30f).Shrink(0f).Pad(6f).Bold().FontSize(12f)
								.Bg(hasSel ? BtnActiveBg : CardBg).Border(1.1f, hasSel ? BorderCyan : BtnBorder)
								.Color(hasSel ? EgoColor.White : TextMuted).Radius(5f).Clicked() && hasSel)
							{
								cb.BatchMoveDecks([.. s.BatchSelectedIds], s.BatchMoveGroupText);
								s.BatchSelectedIds.Clear();
							}
							if (ui.Button("dmb_del", "批量删").Height(30f).Shrink(0f).Pad(6f).Bold().FontSize(12f)
								.Bg(hasSel ? EgoColor.FromHex("#5C202A") : CardBg).Border(1.1f, hasSel ? BorderDanger : BtnBorder)
								.Color(hasSel ? EgoColor.FromHex("#FFE0D6") : TextMuted).Radius(5f).Clicked() && hasSel)
							{
								cb.BatchDeleteDecks([.. s.BatchSelectedIds]);
								s.BatchSelectedIds.Clear();
							}
						}
						usedLeftH += 46f;
					}

					// Filter deck list by source, local group, and inline search text
					string deckKw = (s.DeckSearchText ?? "").Trim();
					var filteredDecks = new List<DeckListItem>(s.AllDecks.Count);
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

						if (deckKw.Length > 0 &&
							!d.DisplayName.Contains(deckKw, StringComparison.OrdinalIgnoreCase) &&
							!d.Name.Contains(deckKw, StringComparison.OrdinalIgnoreCase) &&
							!d.Group.Contains(deckKw, StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}

						filteredDecks.Add(d);
					}

					float listH = MathF.Max(120f, bodyH - usedLeftH);
					if (filteredDecks.Count == 0)
					{
						using (ui.Column("dm_empty_box").Size(leftW, listH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
							ui.Label("dm_empty", "当前条件下暂无卡组，可在上方新建或清空筛选。").FontSize(14f).Color(TextMuted);
					}
					else
					{
						string currentId = s.Session?.DeckId ?? "";
						string previewId = s.DeckPreviewId;
						EgoVirtualGrid.Render(
							ui, host, "dm_list_vg", s.DeckModalScroll,
							totalItemCount: filteredDecks.Count,
							columnCount: 1,
							cellHeight: 70f,
							rowGap: 6f,
							colGap: 0f,
							viewportWidth: leftW,
							viewportHeight: listH,
							renderCell: (u, idx, cw, ch) =>
							{
								DeckListItem d = filteredDecks[idx];
								bool isCur = string.Equals(d.Id, currentId, StringComparison.OrdinalIgnoreCase);
								bool isPrev = string.Equals(d.Id, previewId, StringComparison.OrdinalIgnoreCase);
								bool isChecked = s.BatchSelectedIds.Contains(d.Id);

								using var row = u.Row("dm_row").Size(cw, ch).Shrink(0f).Pad(7f, 10f).Gap(8f)
									.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
									.Bg(isPrev ? EgoColor.FromRgba(26, 62, 92, 248) : (isCur ? EgoColor.FromRgba(22, 52, 74, 244) : CardBg))
									.Border(isPrev ? 1.8f : 1.2f, isPrev ? BorderGold : (isCur ? BorderMint : EgoColor.FromRgba(74, 102, 146, 195)))
									.Radius(8f).Interactive();

								EgoWidgetResult rowRes = row.Result();
								if (rowRes.Clicked && !s.BatchSelectMode)
									cb.PreviewDeck(d.Id);
								if (host.IsDoubleClicked(rowRes) && !s.BatchSelectMode)
								{
									cb.OpenDeck(d.Id);
									s.DeckModalOpen = false;
								}

								if (s.BatchSelectMode)
								{
									if (d.IsEditable)
									{
										if (u.Button("dm_chk", isChecked ? "✓" : "").Size(28f, 28f).Shrink(0f).Pad(2f).Bold().FontSize(14f)
											.Bg(isChecked ? BtnActiveBg : ModalBg)
											.Border(1.4f, isChecked ? BorderMint : BtnBorder)
											.Color(BorderMint).Radius(5f).Clicked())
										{
											if (isChecked) s.BatchSelectedIds.Remove(d.Id);
											else s.BatchSelectedIds.Add(d.Id);
										}
									}
									else
									{
										u.Label("dm_ro_ck", "🔒").Width(28f).Shrink(0f).FontSize(13f).Color(TextMuted);
									}
								}

								using (u.Column("dm_info").Grow(1f).Gap(2f).Overflow(EgoOverflow.Hidden))
								{
									u.Label("dm_n", d.DisplayName).Bold().FontSize(14.5f).Color(isCur ? BorderMint : EgoColor.White);
									string meta = $"主 {d.MainCount} · 额 {d.ExtraCount} · 副 {d.SideCount}   |   {(d.IsEditable ? (string.IsNullOrEmpty(d.Group) ? "★ 本地" : $"★ [{d.Group}]") : d.Group)}";
									u.Label("dm_m", meta).FontSize(12.5f).Color(TextMuted);
								}

								using (u.Row("dm_acts").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
								{
									if (u.Button("dm_open", isCur ? "编辑中" : "打开").Height(34f).Bold().FontSize(13f).Pad(6f)
										.Bg(BtnActiveBg).Border(1.2f, BorderCyan).Color(EgoColor.White).Radius(6f).Clicked())
									{
										cb.OpenDeck(d.Id);
										s.DeckModalOpen = false;
									}
									if (!twoPane)
									{
										if (u.Button("dm_dup", d.IsEditable ? "复制" : "克隆").Height(34f).Bold().FontSize(13f).Pad(6f)
											.Bg(BtnBg).Border(1.2f, BorderGold).Color(BorderGold).Radius(6f).Clicked())
										{
											cb.DuplicateOrCloneDeck(d.Id);
											s.DeckModalOpen = false;
										}
									}
								}
							});
					}
				}

				// RIGHT PANE: YGOPro2-Style Visual 2D Thumbnail Deck Preview + MDPro3 #pickup 3-Card Showcase
				if (twoPane)
					RenderDeckVisualPreviewPane(ui, host, s, cb, rightW, bodyH);
			}
		}
	}

	private static void RenderDeckVisualPreviewPane(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb, float width, float height)
	{
		using (ui.Column("dm_prev_box").Size(width, height).Pad(12f).Gap(8f)
			.Bg(EgoColor.FromRgba(16, 26, 44, 240)).Border(1.4f, EgoColor.FromRgba(82, 122, 174, 210)).Radius(10f))
		{
			float innerW = width - 24f;
			DeckPreviewData? pv = s.DeckPreview;
			if (pv is null)
			{
				using (ui.Column("dm_pv_none").Size(innerW, height - 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					ui.Label("dm_pv_nt", "点击左侧任意卡组查看实时卡图构成与封面卡预览").FontSize(14f).Color(TextMuted);
				return;
			}

			// Preview Header + Actions
			using (ui.Row("dm_pv_hdr").Width(innerW).Height(38f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				ui.Label("dm_pv_name", Truncate(pv.DisplayName, 20)).Grow(1f).Bold().FontSize(15.5f).Color(BorderGold);
				using (ui.Row("dm_pv_acts").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					if (ui.Button("pv_open", "打开编辑").Height(32f).Bold().FontSize(13f).Pad(7f)
						.Bg(BtnActiveBg).Border(1.3f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
					{
						cb.OpenDeck(pv.DeckId);
						s.DeckModalOpen = false;
					}
					if (ui.Button("pv_dup", pv.IsEditable ? "复制" : "克隆到本地").Height(32f).Bold().FontSize(13f).Pad(7f)
						.Bg(BtnBg).Border(1.2f, BorderGold).Color(BorderGold).Radius(6f).Clicked())
					{
						cb.DuplicateOrCloneDeck(pv.DeckId);
						s.DeckModalOpen = false;
					}
					if (pv.IsEditable)
					{
						if (ui.Button("pv_del", "删").Height(32f).Bold().FontSize(13f).Pad(6f)
							.Bg(EgoColor.FromHex("#54222D")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(6f).Clicked())
						{
							cb.DeleteLocalDeck(pv.DeckId);
						}
					}
				}
			}

			// MDPro3 #pickup 3-Card Cover Banner + Breakdown Summary
			using (ui.Row("dm_pv_cover").Width(innerW).Height(106f).Shrink(0f).Pad(6f, 10f).Gap(10f).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(10, 18, 32, 232)).Border(1.2f, EgoColor.FromRgba(92, 126, 174, 180)).Radius(8f))
			{
				using (ui.Row("dm_pv_pks").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					int pkCount = Math.Min(3, pv.PickupCodes.Length);
					for (int i = 0; i < pkCount; i++)
					{
						int code = pv.PickupCodes[i];
						NamedCard? nc = cb.LookupCard(code);
						ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, nc?.Type ?? 0, nc?.Attribute ?? 0, false);
						using (ui.Key(i))
							DeckEditorViews.RenderArtCardBox(
								ui, "pv_pk", 62f, 90f, tex,
								DuelHudPrompts.GetCardFrameBg(nc?.Type ?? 0),
								BorderGold, 3, -1, -1, borderW: 1.4f, topRightTag: "★");
					}
					if (pkCount == 0)
					{
						using (ui.Row("pv_pk_empty").Size(62f, 90f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CardBg).Border(1.1f, BtnBorder).Radius(4f))
							ui.Label("pv_pk_et", "空").FontSize(13f).Color(TextMuted);
					}
				}

				DeckBreakdownStats b = pv.Breakdown;
				using (ui.Column("dm_pv_stats").Grow(1f).Gap(4f))
				{
					ui.Label("pvs_1", $"主卡组 {b.MainTotal} 张（怪 {b.MainMonsters} / 魔 {b.MainSpells} / 陷 {b.MainTraps}）").Bold().FontSize(13.5f).Color(BorderCyan);
					ui.Label("pvs_2", $"额外 {b.ExtraTotal} 张（融 {b.ExtraFusion} · 同 {b.ExtraSynchro} · 超 {b.ExtraXyz} · 连 {b.ExtraLink}）").FontSize(12.5f).Color(EgoColor.FromHex("#D6B4FF"));
					ui.Label("pvs_3", $"副卡组 {b.SideTotal} 张  ·  {(pv.IsEditable ? "本地可编辑 (.ydk)" : "只读外部/预组")}").FontSize(12.5f).Color(TextMuted);
				}
			}

			// Scrollable Visual Thumbnail Spread (Main / Extra / Side)
			float spreadH = MathF.Max(140f, height - 196f);
			EgoClampedScroll.Render(ui, host, "dm_pv_sc", s.DeckPreviewScroll, innerW, spreadH, (u, cw) =>
			{
				using (u.Column("dm_pv_spread").Width(cw).Shrink(0f).Gap(10f))
				{
					RenderPreviewCardGrid(u, cb, "主卡组", BorderCyan, pv.Main, cw);
					if (pv.Extra.Length > 0)
						RenderPreviewCardGrid(u, cb, "额外卡组", EgoColor.FromHex("#C084FC"), pv.Extra, cw);
					if (pv.Side.Length > 0)
						RenderPreviewCardGrid(u, cb, "副卡组", BorderGold, pv.Side, cw);
				}
			});
		}
	}

	private static void RenderPreviewCardGrid(EgoUi ui, DeckEditorViews.Callbacks cb, string title, EgoColor accent, int[] codes, float width)
	{
		ui.Label($"pvg_h_{title}", $"{title} ({codes.Length})").Bold().FontSize(13f).Color(accent);
		const int cols = 10;
		const float gap = 4f;
		float cardW = MathF.Max(28f, MathF.Floor((width - gap * (cols - 1)) / cols));
		float cardH = MathF.Floor(cardW * 1.44f);

		using (ui.Row($"pvg_g_{title}").Width(width).Wrap().Gap(gap))
		{
			for (int i = 0; i < codes.Length; i++)
			{
				int code = codes[i];
				NamedCard? nc = cb.LookupCard(code);
				int ct = nc?.Type ?? 0;
				ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, ct, nc?.Attribute ?? 0, false);
				using (ui.Key(i))
					DeckEditorViews.RenderArtCardBox(
						ui, "pvc", cardW, cardH, tex,
						DuelHudPrompts.GetCardFrameBg(ct),
						DuelHudPrompts.GetCardFrameBorder(ct),
						3, -1, -1, borderW: 1f);
			}
		}
	}

	private static void RenderBookmarkAssignModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		int code = s.BookmarkAssignCardCode;
		if (code <= 0)
		{
			s.BookmarkAssignOpen = false;
			return;
		}
		NamedCard? card = cb.LookupCard(code);
		string cardName = card?.Name ?? $"#{code}";

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(440f, vpW - 40f);
		float h = Math.Clamp(164f + s.BookmarkLists.Count * 42f, 220f, MathF.Min(520f, vpH - 60f));
		float x = (vpW - w) * 0.5f;
		float y = (vpH - h) * 0.5f;

		using (ui.Div("bka_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(84).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, w, h).Contains(host.PointerPosCanvas))
				s.BookmarkAssignOpen = false;
		}

		using (ui.Column("bka_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(16f).Gap(10f).ZIndex(86)
			.Bg(ModalBg).Border(2f, BorderGold).Radius(12f).Shadow(0f, 10f, 24f).CapturePointer())
		{
			float innerW = w - 32f;
			using (ui.Row("bka_hdr").Width(innerW).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("bka_ttl", $"★ 分配收藏夹 · {Truncate(cardName, 14)}").Bold().FontSize(15f).Color(BorderGold);
				if (ui.Button("bka_cls", "完成").Height(30f).Pad(6f).Bold().FontSize(13f)
					.Bg(BtnActiveBg).Border(1.2f, BorderMint).Color(BorderMint).Radius(5f).Clicked())
					s.BookmarkAssignOpen = false;
			}

			using (ui.Column("bka_list").Width(innerW).Grow(1f).Gap(6f))
			{
				for (int i = 0; i < s.BookmarkLists.Count; i++)
				{
					(string listName, int count) = s.BookmarkLists[i];
					bool has = cb.IsCardInBookmarkList(code, listName);
					using (ui.Key(i))
					{
						if (ui.Button("bka_item", $"{(has ? "✓ " : "○ ")}{listName}  ({count} 张)")
							.Width(innerW).Height(36f).Shrink(0f).Pad(6f).Bold().FontSize(13.5f)
							.Bg(has ? EgoColor.FromHex("#3B3318") : CardBg)
							.Border(1.3f, has ? BorderGold : BtnBorder)
							.Color(has ? BorderGold : EgoColor.White).Radius(6f).Clicked())
						{
							cb.ToggleBookmark(code, listName);
						}
					}
				}
			}

			using (ui.Row("bka_new").Width(innerW).Height(36f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
			{
				using (var nslot = ui.Div("bka_nslot").Grow(1f).Height(34f).Bg(CardBg).Border(1.2f, BorderCyan).Radius(6f))
					s.NewBookmarkListRect = ui.GetLastRect(ui.Arena.Get(nslot.NodeIndex).Id);
				if (ui.Button("bka_nbtn", "+新建并加入").Height(34f).Shrink(0f).Pad(8f).Bold().FontSize(13f)
					.Bg(BtnActiveBg).Border(1.3f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
				{
					cb.CreateBookmarkList(s.NewBookmarkListText, code);
					s.NewBookmarkListText = "";
				}
			}
		}
	}

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";

	private static void RenderRenameModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(460f, vpW - 40f);
		float h = 230f;

		using (ui.Div("rn_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(82).CapturePointer()) { }
		using (ui.Column("rn_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(16f).Gap(10f).ZIndex(84)
			.Bg(ModalBg).Border(2f, BorderCyan).Radius(12f).CapturePointer())
		{
			ui.Label("rn_ttl", "重命名与分组设置").Bold().FontSize(15f).Color(BorderGold);

			ui.Label("rn_l1", "卡组名称").FontSize(12.5f).Color(TextMuted);
			using (var nBox = ui.Div("rn_n_slot").Width(w - 32f).Height(34f).Bg(CardBg).Border(1.2f, BorderCyan).Radius(6f))
				s.RenameNameRect = ui.GetLastRect(ui.Arena.Get(nBox.NodeIndex).Id);

			ui.Label("rn_l2", "分组文件夹（留空表示默认根目录）").FontSize(12.5f).Color(TextMuted);
			using (var gBox = ui.Div("rn_g_slot").Width(w - 32f).Height(34f).Bg(CardBg).Border(1.2f, BtnBorder).Radius(6f))
				s.RenameGroupRect = ui.GetLastRect(ui.Arena.Get(gBox.NodeIndex).Id);

			using (ui.Row("rn_btns").Width(w - 32f).Justify(EgoJustify.End).Gap(8f))
			{
				if (ui.Button("rn_cancel", "取消").FontSize(13f).Pad(7f).Bg(BtnBg).Border(1.2f, BtnBorder).Radius(6f).Clicked())
					s.RenameModalOpen = false;
				if (ui.Button("rn_ok", "保存修改").Bold().FontSize(13f).Pad(7f).Bg(BtnActiveBg).Border(1.4f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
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
		float w = MathF.Min(600f, vpW - 40f);
		float h = 250f;

		using (ui.Div("yd_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(82).CapturePointer()) { }
		using (ui.Column("yd_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(16f).Gap(10f).ZIndex(84)
			.Bg(ModalBg).Border(2f, BorderCyan).Radius(12f).CapturePointer())
		{
			ui.Label("yd_ttl", "✦ YDKE / Omega / .ydk 导入导出").Bold().FontSize(15f).Color(BorderGold);

			using (ui.Row("yd_exp").Width(w - 32f).Wrap().Gap(8f))
			{
				if (ui.Button("yd_cp_ydke", "复制 YDKE 链接").Bold().FontSize(13f).Pad(7f)
					.Bg(BtnActiveBg).Border(1.3f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
					cb.CopyYdkeToClipboard();

				if (ui.Button("yd_cp_ydk", "复制 .ydk 文本").FontSize(13f).Pad(7f)
					.Bg(BtnBg).Border(1.2f, BorderCyan).Radius(6f).Clicked())
					cb.CopyYdkToClipboard();

				if (ui.Button("yd_paste_imp", "直接导入系统剪贴板").Bold().FontSize(13f).Pad(7f)
					.Bg(EgoColor.FromHex("#2A3D68")).Border(1.3f, BorderGold).Color(BorderGold).Radius(6f).Clicked())
				{
					string clip = DisplayServer.ClipboardGet() ?? "";
					cb.ImportDeckText(clip);
					s.YdkeModalOpen = false;
				}
			}

			ui.Label("yd_lbl", "或粘贴 ydke:// 链接 / Omega 代码到下方输入框后点击导入：").FontSize(12f).Color(TextMuted);
			using (var slot = ui.Div("yd_slot").Width(w - 32f).Height(36f).Bg(CardBg).Border(1.2f, BorderCyan).Radius(6f))
				s.YdkeInputRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);

			using (ui.Row("yd_acts").Width(w - 32f).Justify(EgoJustify.End).Gap(8f))
			{
				if (ui.Button("yd_cls", "关闭").FontSize(13f).Pad(7f).Bg(BtnBg).Border(1.2f, BtnBorder).Radius(6f).Clicked())
					s.YdkeModalOpen = false;
				if (ui.Button("yd_imp", "导入到当前卡组").Bold().FontSize(13f).Pad(7f)
					.Bg(BtnActiveBg).Border(1.4f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
				{
					cb.ImportDeckText(s.YdkeInputText);
					s.YdkeModalOpen = false;
				}
			}
		}
	}

	private static void RenderClearConfirmModal(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(400f, vpW - 40f);
		float h = 152f;

		using (ui.Div("cl_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(84).CapturePointer()) { }
		using (ui.Column("cl_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(16f).Gap(12f).ZIndex(86)
			.Bg(ModalBg).Border(2f, BorderDanger).Radius(12f).CapturePointer())
		{
			ui.Label("cl_t", "确认清空当前卡组？").Bold().FontSize(15f).Color(EgoColor.FromHex("#FFD6CC"));
			ui.Label("cl_d", "主卡组、额外卡组与副卡组将全部清空（清空后仍可按 Ctrl+Z 一键撤销）。").FontSize(12.5f).Color(TextMuted);
			using (ui.Row("cl_r").Width(w - 32f).Justify(EgoJustify.End).Gap(8f))
			{
				if (ui.Button("cl_no", "取消").FontSize(13f).Pad(7f).Bg(BtnBg).Border(1.2f, BtnBorder).Radius(6f).Clicked())
					s.ClearConfirmOpen = false;
				if (ui.Button("cl_yes", "确认清空").Bold().FontSize(13f).Pad(7f)
					.Bg(EgoColor.FromHex("#6B1E28")).Border(1.4f, BorderDanger).Color(EgoColor.White).Radius(6f).Clicked())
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
		float w = MathF.Min(450f, vpW - 40f);
		float h = 160f;

		using (ui.Div("ue_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(84).CapturePointer()) { }
		using (ui.Column("ue_box")
			.Position(EgoPosition.Fixed).Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(16f).Gap(12f).ZIndex(86)
			.Bg(ModalBg).Border(2f, BorderGold).Radius(12f).CapturePointer())
		{
			ui.Label("ue_t", "当前卡组存在未保存的修改").Bold().FontSize(15f).Color(BorderGold);
			ui.Label("ue_d", $"是否保存「{s.Session?.DeckName}」后再离开？").FontSize(13f).Color(TextMuted);
			using (ui.Row("ue_r").Width(w - 32f).Justify(EgoJustify.End).Gap(8f))
			{
				if (ui.Button("ue_cancel", "继续编辑").FontSize(13f).Pad(7f).Bg(BtnBg).Border(1.2f, BtnBorder).Radius(6f).Clicked())
				{
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
				}
				if (ui.Button("ue_discard", "放弃修改").FontSize(13f).Pad(7f)
					.Bg(EgoColor.FromHex("#54222A")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFD6CC")).Radius(6f).Clicked())
				{
					bool startDuel = s.PendingStartDuelAfterExit;
					s.UnsavedExitConfirmOpen = false;
					s.PendingStartDuelAfterExit = false;
					cb.ConfirmExit(false, startDuel);
				}
				if (ui.Button("ue_save", "保存并离开").Bold().FontSize(13f).Pad(7f)
					.Bg(BtnActiveBg).Border(1.4f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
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
		if (s.InspectedCardCode <= 0)
		{
			s.MobileActionSheetOpen = false;
			return;
		}
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float w = MathF.Min(540f, vpW - 28f);
		float h = MathF.Min(430f, vpH - 40f);
		float x = (vpW - w) * 0.5f;
		float y = (vpH - h) * 0.5f;

		using (ui.Div("mas_bd").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(82).CapturePointer()) { }
		using (ui.Column("mas_box")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(w, h).Pad(14f).Gap(10f).ZIndex(84)
			.Bg(ModalBg).Border(2f, BorderCyan).Radius(12f).CapturePointer())
		{
			DeckEditorViews.RenderInspectorSummaryContent(ui, s, cb, w - 28f, h - 86f, compactSheet: true);

			using (ui.Row("mas_acts").Width(w - 28f).Justify(EgoJustify.SpaceBetween).Gap(8f))
			{
				using (ui.Row("mas_left").Gap(6f))
				{
					if (ui.Button("mas_add_m", "+ 主/额外").Bold().FontSize(13.5f).Pad(8f)
						.Bg(BtnActiveBg).Border(1.4f, BorderMint).Color(BorderMint).Radius(7f).Clicked())
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Main, -1);

					if (ui.Button("mas_add_s", "+ 副卡组").FontSize(13.5f).Pad(8f)
						.Bg(BtnBg).Border(1.2f, BorderGold).Color(BorderGold).Radius(7f).Clicked())
						cb.AddCard(s.InspectedCardCode, DeckZoneKind.Side, -1);

					bool isBk = cb.IsCardBookmarked(s.InspectedCardCode);
					if (ui.Button("mas_bk", isBk ? "★ 已收藏" : "☆ 收藏").FontSize(13f).Pad(7f)
						.Bg(isBk ? EgoColor.FromHex("#4B3C1A") : BtnBg).Border(1.2f, isBk ? BorderGold : BtnBorder).Color(isBk ? BorderGold : EgoColor.White).Radius(7f).Clicked())
						cb.ToggleBookmark(s.InspectedCardCode, null);

					if (ui.Button("mas_rel", "关联卡").FontSize(13f).Pad(7f)
						.Bg(BtnBg).Border(1.2f, BorderCyan).Color(BorderCyan).Radius(7f).Clicked())
					{
						s.MobileActionSheetOpen = false;
						cb.ShowRelatedCards(s.InspectedCardCode);
					}

					if (!s.MobileSheetFromCatalog && s.MobileSheetSourceIndex >= 0)
					{
						if (ui.Button("mas_rm", "- 移除").FontSize(13.5f).Pad(8f)
							.Bg(EgoColor.FromHex("#59222C")).Border(1.2f, BorderDanger).Color(EgoColor.FromHex("#FFD4C8")).Radius(7f).Clicked())
						{
							cb.RemoveCard(s.MobileSheetSourceZone, s.MobileSheetSourceIndex);
							s.MobileActionSheetOpen = false;
						}
					}
				}

				if (ui.Button("mas_cls", "关闭").FontSize(13.5f).Pad(8f).Bg(BtnBg).Border(1.2f, BtnBorder).Radius(7f).Clicked())
					s.MobileActionSheetOpen = false;
			}
		}
	}

	private static void RenderSectionLabel(EgoUi ui, string title) =>
		ui.Label($"sl_{title}", title).Bold().FontSize(14f).Color(BorderCyan);

	private static bool RenderChip(EgoUi ui, string id, string label, bool active, EgoColor accent) =>
		ui.Button(id, label).Bold().FontSize(13.5f).Pad(6f)
			.Bg(active ? EgoColor.FromRgba(accent.R, accent.G, accent.B, 86) : CardBg)
			.Border(active ? 1.6f : 1.1f, active ? accent : EgoColor.FromRgba(96, 126, 170, 195))
			.Color(active ? EgoColor.White : TextMuted)
			.Radius(6f)
			.Clicked();
}
