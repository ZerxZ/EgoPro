using EgoGui.Core;
using EgoPro.Backend;
using EraScript.Semantics;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 赛博电竞风全屏「人物角色编辑器 (<c>.erc</c>)」主视图集：
/// 左栏归类角色名录 + 中栏 6 大归类编辑工作区（可一键切换双页档案卡预览）+ 右栏实时摘要与编译器诊断。
/// </summary>
public static class CharacterEditorViews
{
	public readonly record struct Callbacks(
		Action OnClose,
		Action<string> OnSelectCharacter,
		Action<string> OnCreateNew,
		Action OnDuplicateCurrent,
		Action OnRequestDeleteCurrent,
		Action OnConfirmDeleteCurrent,
		Action OnSaveCurrent,
		Action OnRunCheck,
		Action OnReloadWorkspace,
		Action OnPickExternalDirectory,
		Action OnExportTalentSchema,
		Action<string> OnPickImageFile, // "avatar" | "portrait"
		Action<string> OnClearImageFile,
		Func<int, CyberDeckBoxCard.CardVisual> ResolveCardArt,
		Func<int, NamedCard?> LookupCard);

	public static void RenderAll(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		in Callbacks cb)
	{
		s.ClearFrameInputRects();

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool compact = vpW < 1020f;
		bool showRightRail = vpW >= 1240f && !s.IsProfilePreviewMode;
		float padL = 16f + s.SafeLeft;
		float padR = 16f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 12f + s.SafeBottom;
		const float topBarH = 56f;

		using (ui.Div("ched_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(85)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ched_bg");

			// 1. Top Metallic Header Bar
			RenderTopBar(ui, s, vpW, padL, padR, padT, compact, in cb);

			// 2. Three-Column Workspace Body
			float bodyTop = padT + topBarH + 12f;
			float bodyH = MathF.Max(240f, vpH - bodyTop - padB);
			float usableW = MathF.Max(320f, vpW - padL - padR);
			float leftW = compact ? 236f : 284f;
			float rightW = showRightRail ? 256f : 0f;
			float gapTotal = showRightRail ? 28f : 14f;
			float centerW = MathF.Max(300f, usableW - leftW - rightW - gapTotal);

			using (ui.Row("ched_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(usableW, bodyH).Gap(14f).Align(EgoAlign.Stretch))
			{
				RenderLeftRosterColumn(ui, host, s, leftW, bodyH, in cb);
				RenderCenterWorkspace(ui, host, s, centerW, bodyH, in cb);
				if (showRightRail)
					RenderRightSummaryRail(ui, host, s, rightW, bodyH, in cb);
			}
		}

		// 3. Deck Picker Modal
		if (s.ShowDeckPickerModal)
			RenderDeckPickerModal(ui, host, s);

		// 4. Delete Confirmation Dialog
		if (s.ConfirmDeleteModalOpen)
		{
			CyberPrimitives.RenderConfirmDialog(
				ui,
				"ched_del_dlg",
				"确认删除角色档案",
				$"确定要删除角色「{s.Draft.Name}」({s.Draft.Key}.erc) 吗？此操作将移除对应的独立 .erc 配置文件。",
				"确认删除",
				"取消",
				out bool confirmed,
				out bool cancelled,
				isErrorAlert: true,
				zIndex: 120);
			if (confirmed)
			{
				s.ConfirmDeleteModalOpen = false;
				cb.OnConfirmDeleteCurrent();
			}
			else if (cancelled)
			{
				s.ConfirmDeleteModalOpen = false;
			}
		}
	}

	// =========================================================================
	// Top Bar
	// =========================================================================

	private static void RenderTopBar(
		EgoUi ui,
		CharacterEditorState s,
		float vpW,
		float padL,
		float padR,
		float padT,
		bool compact,
		in Callbacks cb)
	{
		using (ui.Column("ched_hdr_wrap").Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, 58f))
		{
			using (ui.Row("ched_hdr").Size(vpW, 56f).Pad(6f, padL)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				using (ui.Row("ched_hl").Gap(12f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CircleBackButton(ui, "ched_back", 38f))
						cb.OnClose();

					using (ui.Column("ched_htxt").Gap(1f))
					{
						string dirtyMark = s.IsDirty ? "  *" : "";
						ui.Label("ched_title", $"人物角色编辑器 (.erc){dirtyMark}").Bold().FontSize(compact ? 17f : 19.5f).Color(CyberTokens.TextPrimary);
						if (!compact && !string.IsNullOrWhiteSpace(s.WorkspacePathDisplay))
							ui.Label("ched_ws", $"工作区：{s.WorkspacePathDisplay}").FontSize(11.2f).Color(CyberTokens.CyanBright);
					}
				}

				using (ui.Row("ched_hr").Gap(8f).Align(EgoAlign.Center))
				{
					if (!compact && CyberPrimitives.ThemeQuickPill(ui, "ched_theme", 34f))
						EgoProThemes.CycleNext(showToast: true, persist: true);

					if (!compact)
					{
						if (CyberPrimitives.OvalPillButton(ui, "ched_dir", "外部目录", 104f, 34f, borderOverride: CyberTokens.CyanRule, fontSize: 12.2f, icon: CyberIcon.FolderOpen))
							cb.OnPickExternalDirectory();
						if (CyberPrimitives.OvalPillButton(ui, "ched_rel", "扫描", 78f, 34f, fontSize: 12.2f, icon: CyberIcon.RefreshCw))
							cb.OnReloadWorkspace();
					}

					if (CyberPrimitives.OvalPillButton(
						ui, "ched_prev_tog",
						s.IsProfilePreviewMode ? "编辑表单" : "档案卡预览",
						124f, 34f,
						activeLime: s.IsProfilePreviewMode,
						borderOverride: CyberTokens.Mint,
						fontSize: 12.5f,
						icon: s.IsProfilePreviewMode ? CyberIcon.Pencil : CyberIcon.UserRound))
					{
						s.IsProfilePreviewMode = !s.IsProfilePreviewMode;
						s.ProfilePreviewScroll.ResetScroll();
					}

					if (CyberPrimitives.OvalPillButton(ui, "ched_chk", "检查", 78f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12.5f, icon: CyberIcon.Check))
						cb.OnRunCheck();

					if (CyberPrimitives.ChamferSlashButton(ui, "ched_save", "保存 (.erc)", compact ? 132f : 154f, 38f, primary: true, fontSize: 13.5f, icon: CyberIcon.Save))
						cb.OnSaveCurrent();
				}
			}
			CyberPrimitives.CyanGlowDivider(ui, "ched_hdiv", vpW);
		}
	}

	// =========================================================================
	// Left Column: Categorized Character Roster
	// =========================================================================

	private static void RenderLeftRosterColumn(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		in Callbacks cb)
	{
		using (ui.Column("ched_roster").Size(width, height).Pad(12f).Gap(8f)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.2f, CyberTokens.CyanHairline).Chamfer(10f, 6f, 10f, 6f))
		{
			float innerW = width - 24f;

			// Category Filter Chips
			using (ui.Row("ched_rcats").Width(innerW).Wrap().Gap(5f).Shrink(0f))
			{
				if (CyberPrimitives.OvalPillButton(ui, "rcat_all", $"全部 ({s.Roster.Count})", 78f, 26f, activeLime: s.RosterCategoryFilter == "all", fontSize: 11.2f))
				{
					s.RosterCategoryFilter = "all";
					s.RosterScroll.ResetScroll();
				}
				foreach (var cat in ErcCharacterSchemaCatalog.CharacterCategories)
				{
					int cnt = s.Roster.Count(c => string.Equals(c.Category, cat.Key, StringComparison.OrdinalIgnoreCase));
					if (CyberPrimitives.OvalPillButton(
						ui, $"rcat_{cat.Key}", $"{cat.ShortBadge} {cnt}", 64f, 26f,
						activeLime: s.RosterCategoryFilter == cat.Key, fontSize: 11.2f))
					{
						s.RosterCategoryFilter = cat.Key;
						s.RosterScroll.ResetScroll();
					}
				}
			}

			// Search Slot
			using (ui.Row("ched_rs_row").Width(innerW).Height(32f).Shrink(0f).Gap(5f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("ched_rs_slot").Grow(1f).Height(32f)
					.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					s.RosterSearchRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}
				if (!string.IsNullOrEmpty(s.RosterSearch) &&
					CyberPrimitives.CompactIconButton(ui, "ched_rs_clr", CyberIcon.X, 28f, 30f, borderColor: CyberTokens.SilverBorder, iconColor: CyberTokens.TextMuted, iconSize: 14f))
				{
					s.RosterSearch = "";
					s.RosterScroll.ResetScroll();
				}
			}

			// Filtered & Categorized Character List
			string kw = (s.RosterSearch ?? "").Trim();
			var filtered = s.Roster.Where(c =>
				(s.RosterCategoryFilter == "all" || string.Equals(c.Category, s.RosterCategoryFilter, StringComparison.OrdinalIgnoreCase)) &&
				(kw.Length == 0 ||
				 c.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.Key.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.CallName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.Origin.Contains(kw, StringComparison.OrdinalIgnoreCase))).ToList();

			float listH = MathF.Max(100f, height - 168f);
			var cbLocal = cb;
			EgoClampedScroll.Render(
				ui, host, "ched_r_scr", s.RosterScroll, innerW, listH,
				(u, cw) =>
				{
					float rowW = MathF.Max(140f, cw - 6f);
					using (u.Column("ched_r_list").Width(cw).Gap(6f))
					{
						if (filtered.Count == 0)
						{
							u.Label("ched_r_empty", "当前筛选下暂无角色档案。\n点击下方「✦ 新建」立即创建第一个 .erc 角色！")
								.Width(rowW).FontSize(12f).Color(CyberTokens.TextMuted);
							return;
						}

						string lastCat = "";
						for (int i = 0; i < filtered.Count; i++)
						{
							var item = filtered[i];
							if (!string.Equals(lastCat, item.Category, StringComparison.OrdinalIgnoreCase))
							{
								lastCat = item.Category;
								var cm = ErcCharacterSchemaCatalog.GetCharacterCategory(lastCat);
								EgoColor cc = CharacterProfilePreviewView.ParseSafeHex(cm.AccentHex, CyberTokens.CyanBright);
								u.Label($"rgrp_{cm.Key}_{i}", $"▾ {cm.Label}").Bold().FontSize(11.8f).Color(cc);
							}

							bool selected = !s.IsNewUnsaved && string.Equals(s.OriginalKey, item.Key, StringComparison.Ordinal);
							using (u.Key(i))
							{
								using var row = u.Row($"ritem_{item.Key}").Width(rowW).Height(52f).Shrink(0f).Pad(6f, 8f).Gap(8f)
									.Align(EgoAlign.Center)
									.Bg(selected ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
									.Border(selected ? 1.8f : 1f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
									.Chamfer(8f, 4f, 8f, 4f)
									.Interactive();

								if (row.Result().Hovered && !selected)
								{
									ref EgoNodeStyle st = ref u.Arena.Get(row.NodeIndex).Style;
									st.Background = CyberTokens.BgSettingCardHover;
									st.BorderColor = CyberTokens.CyanBright;
								}

								// Mini Card/Crest Thumbnail
								ulong thumbTex = item.PrimaryCardCode > 0 ? cbLocal.ResolveCardArt(item.PrimaryCardCode).TexId : 0UL;
								using (u.Row($"rth_{item.Key}").Size(36f, 36f).Shrink(0f)
									.Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(CyberTokens.BgVoid).Border(1f, CyberTokens.CyanHairline).Radius(5f).Overflow(EgoOverflow.Hidden))
								{
									if (thumbTex != 0UL)
										u.Image($"rthi_{item.Key}", thumbTex).Size(34f, 34f);
									else
										CyberIcons.Render(u, $"rthg_{item.Key}", CyberIcon.UserRound, 18f, CyberTokens.CyanBright);
								}

								using (u.Column($"rtxt_{item.Key}").Grow(1f).Gap(2f).Overflow(EgoOverflow.Hidden))
								{
									u.Label($"rnm_{item.Key}", item.Name).Bold().FontSize(13.2f)
										.Color(selected ? CyberTokens.LimeBright : EgoColor.White);
									u.Label($"rky_{item.Key}", $"{item.Key} · #{item.Id}").FontSize(10.8f).Color(CyberTokens.TextMuted);
								}

								CharacterProfilePreviewView.RenderGenderPill(u, $"rgd_{item.Key}", item.Gender);

								if (row.Clicked())
									cbLocal.OnSelectCharacter(item.Key);
							}
						}
					}
				},
				wheelStepPx: 48f,
				allowScroll: !s.HasModalOpen);

			// Bottom Action Row: New / Duplicate / Delete
			float thirdW = (innerW - 12f) / 3f;
			using (ui.Row("ched_r_acts").Width(innerW).Height(36f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
			{
				string defaultCat = s.RosterCategoryFilter == "all" ? s.Draft.Category : s.RosterCategoryFilter;
				if (CyberPrimitives.ChamferSlashButton(ui, "ched_new", "新建", thirdW + 6f, 34f, primary: true, fontSize: 12.5f, icon: CyberIcon.Plus))
					cb.OnCreateNew(defaultCat);
				if (CyberPrimitives.OvalPillButton(ui, "ched_dup", "复制", thirdW - 3f, 34f, borderOverride: CyberTokens.CyanRule, fontSize: 12f, icon: CyberIcon.Copy))
					cb.OnDuplicateCurrent();
				if (CyberPrimitives.ChamferSlashButton(ui, "ched_del", "删除", thirdW - 3f, 34f, danger: true, fontSize: 12f, icon: CyberIcon.Trash2))
					cb.OnRequestDeleteCurrent();
			}
		}
	}

	// =========================================================================
	// Center Column: 6-Tab Categorized Form OR Dual-Page Profile Card Preview
	// =========================================================================

	private static void RenderCenterWorkspace(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		in Callbacks cb)
	{
		if (s.IsProfilePreviewMode)
		{
			var cbCopy = cb;
			var prevCb = new CharacterProfilePreviewView.PreviewCallbacks(
				ResolveCardArt: cbCopy.ResolveCardArt,
				LookupCard: cbCopy.LookupCard,
				OnExitPreview: () => s.IsProfilePreviewMode = false,
				OnStepCharacter: dir =>
				{
					if (s.Roster.Count == 0) return;
					int curIdx = s.Roster.FindIndex(r => string.Equals(r.Key, s.Draft.Key, StringComparison.Ordinal));
					int nextIdx = curIdx < 0 ? 0 : (curIdx + dir + s.Roster.Count) % s.Roster.Count;
					cbCopy.OnSelectCharacter(s.Roster[nextIdx].Key);
				});
			CharacterProfilePreviewView.Render(ui, host, s, width, height, in prevCb);
			return;
		}

		using (ui.Column("ched_center").Size(width, height).Gap(8f))
		{
			// 6-Category Tab Strip
			using (ui.Row("ched_ctabs").Width(width).Wrap().Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				float tabW = MathF.Max(102f, MathF.Floor((width - 30f) / CharacterEditorState.EditorTabs.Length));
				for (int i = 0; i < CharacterEditorState.EditorTabs.Length; i++)
				{
					var tab = CharacterEditorState.EditorTabs[i];
					if (CyberPrimitives.OvalPillButton(
						ui, $"ched_tab_{i}", tab.ShortLabel, tabW, 34f,
						activeLime: s.ActiveTabIdx == i, fontSize: 12.5f))
					{
						s.ActiveTabIdx = i;
						s.FormScroll.ResetScroll();
					}
				}
			}

			// Optional Status Toast Banner
			float toastH = 0f;
			if (!string.IsNullOrEmpty(s.StatusBanner))
			{
				toastH = 38f;
				EgoColor tc = s.StatusIsError ? CyberTokens.Danger : CyberTokens.LimeBright;
				using (ui.Row("ched_toast").Width(width).Height(32f).Pad(0f, 12f).Shrink(0f).Align(EgoAlign.Center)
					.Bg(s.StatusIsError ? CyberTokens.DangerBg : CyberTokens.LimeSelectedTint)
					.Border(1.2f, tc).Radius(5f))
				{
					ui.Label("ched_toast_t", s.StatusBanner).Bold().FontSize(12.4f).Color(tc);
				}
			}

			// Clamped Scrollable Category Content Well
			float wellH = MathF.Max(160f, height - 44f - toastH);
			using (ui.Column("ched_form_well").Size(width, wellH).Pad(12f, 14f)
				.Bg(EgoColor.FromRgba(7, 13, 24, 236))
				.Border(1.2f, CyberTokens.CyanHairline).Chamfer(10f, 10f, 10f, 10f))
			{
				var cbLocal = cb;
				EgoClampedScroll.Render(
					ui, host, "ched_form_scr", s.FormScroll, width - 28f, wellH - 24f,
					(u, cw) =>
					{
						float cardW = MathF.Max(220f, cw - 8f);
						using (u.Column("ched_form_col").Width(cw).Pad(2f, 4f).Gap(12f))
						{
							switch (s.ActiveTabIdx)
							{
								case 0: RenderTab0Identity(u, s, cardW); break;
								case 1: RenderTab1CardsAndDecks(u, s, cardW, in cbLocal); break;
								case 2: RenderTab2BaseAndTalents(u, s, cardW); break;
								case 3: RenderTab3Abilities(u, s, cardW); break;
								case 4: RenderTab4HistoryAndRelations(u, s, cardW); break;
								default: RenderTab5VisualsAndErcSource(u, host, s, cardW, in cbLocal); break;
							}
						}
					},
					wheelStepPx: 52f,
					allowScroll: !s.HasModalOpen && s.ActiveTabIdx != 5);
			}
		}
	}

	// =========================================================================
	// Tab 0: Identity, Category & Four-Gender System
	// =========================================================================

	private static void RenderTab0Identity(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;

		// 1. Character Category Classification Card
		using (ui.Column("t0_cat_card").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanRule).Radius(5f))
		{
			ui.Label("t0_ch", "角色大类归档 (CATEGORY)").Bold().FontSize(14.5f).Color(CyberTokens.CyanBright);
			ui.Label("t0_cs", $"保存时自动归档至子目录：characters/{c.Category}/{c.Key}.erc").FontSize(12f).Color(CyberTokens.TextMuted);

			using (ui.Row("t0_cpills").Width(w - 32f).Wrap().Gap(8f))
			{
				foreach (var cat in ErcCharacterSchemaCatalog.CharacterCategories)
				{
					bool sel = string.Equals(c.Category, cat.Key, StringComparison.OrdinalIgnoreCase);
					if (CyberPrimitives.OvalPillButton(ui, $"t0_c_{cat.Key}", $"{cat.Label} ({cat.ShortBadge})", 142f, 34f, activeLime: sel, fontSize: 12.5f))
					{
						c.Category = cat.Key;
						s.MarkEdited();
					}
				}
			}
		}

		// 2. Four-Gender Selector Card (Strict EgoPro Iron Rule!)
		using (ui.Column("t0_gen_card").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("t0_gh", "统一四性别设定 (EraGender)").Bold().FontSize(14.5f).Color(CyberTokens.LimeBright);
			ui.Label("t0_gs", "全系统严格支持男性 / 女性 / 扶她 / 无性别；所有怪兽默认无性别，绑定卡号后可自动同步覆写。")
				.Width(w - 32f).FontSize(12f).Color(CyberTokens.TextMuted);

			using (ui.Row("t0_gpills").Width(w - 32f).Wrap().Gap(8f))
			{
				foreach (EraGender g in EraGenderRules.AllGenders)
				{
					if (CyberPrimitives.OvalPillButton(ui, $"t0_g_{g.ToKey()}", g.ToDisplayName(), 118f, 34f, activeLime: c.Gender == g, fontSize: 13f))
					{
						c.Gender = g;
						s.MarkEdited();
					}
				}
			}
		}

		// 3. Core Identity Text Fields (Native CJK LineEdit Slots)
		using (ui.Column("t0_fields").Width(w).Shrink(0f).Pad(14f, 16f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("t0_fh", "基础身份与外观文本 (自动派生 chara.<key>.<field> 本地化词条)").Bold().FontSize(14.5f).Color(EgoColor.White);

			s.KeyInputRect = RenderInputSlotRow(ui, "t0_key", "英文标识 Key *", "半角 snake_case，禁止填 player / self", w - 32f);
			RenderStepperRow(ui, "t0_id", "兼容角色编号 (id)", c.Id, 1, 999999, [-10, -1, 1, 10], v => { c.Id = v; s.MarkEdited(); }, w - 32f);

			s.NameInputRect = RenderInputSlotRow(ui, "t0_name", "正式姓名 (name) *", "角色主显示名", w - 32f);
			s.CallNameInputRect = RenderInputSlotRow(ui, "t0_call", "日常称呼 (call_name)", "对话简称（留空则沿用正式姓名）", w - 32f);
			s.TitleInputRect = RenderInputSlotRow(ui, "t0_title", "称号头衔 (title)", "图鉴副标题或身份头衔", w - 32f);
			s.OriginInputRect = RenderInputSlotRow(ui, "t0_orig", "所属篇章/阵营 (origin)", "系列名、社团或地区归属", w - 32f);

			RenderStepperRow(ui, "t0_hgt", "身高 (height_cm)", (int)Math.Round(c.HeightCm), 0, 9999, [-10, -1, 1, 10],
				v => { c.HeightCm = v; s.MarkEdited(); }, w - 32f, suffix: v => v <= 0 ? "未设定" : $"{v} cm");

			s.ColorInputRect = RenderInputSlotRow(ui, "t0_col", "代表色 (color)", "#RRGGBB Hex 色值（EraCompiler ERA222 实时校验）", w - 32f);
			using (ui.Row("t0_swatches").Width(w - 32f).Wrap().Gap(8f).Align(EgoAlign.Center))
			{
				ui.Label("t0_sw_l", "快捷取色：").FontSize(12f).Color(CyberTokens.TextMuted);
				string[] presets = ["#6AE0FF", "#D0FA24", "#FF85B3", "#C084FC", "#F2CE74", "#6CF2C2", "#F06256"];
				foreach (string hex in presets)
				{
					EgoColor swCol = CharacterProfilePreviewView.ParseSafeHex(hex, CyberTokens.CyanBright);
					using var sw = ui.Row($"t0_sw_{hex}").Size(58f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(swCol).Border(1.4f, string.Equals(c.ColorHex, hex, StringComparison.OrdinalIgnoreCase) ? EgoColor.White : CyberTokens.BgVoid)
						.Radius(4f).Interactive();
					ui.Label($"t0_swt_{hex}", hex).Bold().FontSize(10f).Color(CyberTokens.LimeTextDark);
					if (sw.Clicked())
					{
						c.ColorHex = hex;
						s.MarkEdited();
					}
				}
			}

			s.BioInputRect = RenderInputSlotRow(ui, "t0_bio", "档案简介 (bio)", "角色背景与性格简述", w - 32f);
		}
	}

	// =========================================================================
	// Tab 1: OCG Card Binding & Duel Deck Selection
	// =========================================================================

	private static void RenderTab1CardsAndDecks(EgoUi ui, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;

		if (CyberPrimitives.SettingToggleCard(
			ui, "t1_sync_g",
			"同步角色性别至关联怪兽卡 (sync_monster_gender)",
			c.SyncMonsterGender,
			"开启",
			"关闭",
			$"开启后，绑定的卡号在决斗与检视器中自动覆写为「{c.Gender.ToDisplayName()}」；未绑定怪兽保持默认「无性别」",
			w))
		{
			c.SyncMonsterGender = !c.SyncMonsterGender;
			s.MarkEdited();
		}

		// Bound Cards Showcase
		using (ui.Column("t1_bound").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.Gold).Radius(5f))
		{
			ui.Label("t1_bh", $"已关联卡片 (card · 共 {c.CardCodes.Count} 张，首张为代表封面卡)").Bold().FontSize(14.5f).Color(CyberTokens.Gold);

			if (c.CardCodes.Count == 0)
			{
				ui.Label("t1_b_empty", "暂未绑定卡片。在下方搜索框输入卡名或卡密 ID，点击「+ 绑定」即可关联本体或异画/进化形态卡号。")
					.Width(w - 32f).FontSize(12.2f).Color(CyberTokens.TextMuted);
			}
			else
			{
				using (ui.Column("t1_blist").Width(w - 32f).Gap(6f))
				{
					for (int i = 0; i < c.CardCodes.Count; i++)
					{
						int code = c.CardCodes[i];
						NamedCard? nc = cb.LookupCard(code);
						ulong tex = cb.ResolveCardArt(code).TexId;
						using (ui.Key(i))
						using (ui.Row($"t1_bc_{code}").Width(w - 32f).Height(46f).Pad(4f, 10f).Gap(10f)
							.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1f, i == 0 ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim).Radius(5f))
						{
							using (ui.Row($"t1_bcl_{code}").Gap(10f).Align(EgoAlign.Center))
							{
								using (ui.Div($"t1_bca_{code}").Size(34f, 34f).Bg(CyberTokens.BgVoid).Radius(4f).Overflow(EgoOverflow.Hidden))
								{
									if (tex != 0UL) ui.Image($"t1_bci_{code}", tex).Size(34f, 34f);
								}
								string badge = i == 0 ? "★ 主代表卡  " : "";
								ui.Label($"t1_bcn_{code}", $"{badge}{nc?.Name ?? "未知/外置卡"}  (#{code})")
									.Bold().FontSize(13f).Color(i == 0 ? CyberTokens.LimeBright : EgoColor.White);
							}

							using (ui.Row($"t1_bcr_{code}").Gap(6f).Align(EgoAlign.Center))
							{
								if (i > 0 && CyberPrimitives.OvalPillButton(ui, $"t1_top_{code}", "设为主卡", 76f, 26f, borderOverride: CyberTokens.Lime, fontSize: 11f))
								{
									c.CardCodes.RemoveAt(i);
									c.CardCodes.Insert(0, code);
									s.MarkEdited();
									break;
								}
								if (CyberPrimitives.OvalPillButton(ui, $"t1_rm_{code}", "移除", 56f, 26f, borderOverride: CyberTokens.Danger, fontSize: 11f))
								{
									c.CardCodes.RemoveAt(i);
									s.MarkEdited();
									break;
								}
							}
						}
					}
				}
			}
		}

		// Live Card Catalog Picker
		using (ui.Column("t1_search_card").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(5f))
		{
			ui.Label("t1_sh", "从当前卡库检索并绑定卡片").Bold().FontSize(14.2f).Color(CyberTokens.CyanBright);
			s.CardSearchRect = RenderInputSlotRow(ui, "t1_cs", "搜索卡名 / 卡密 ID", "输入关键字即时过滤（留空展示前 24 张）", w - 32f);

			int showCnt = Math.Min(24, s.CardSearchHits.Count);
			using (ui.Grid("t1_hits_grid", EgoGridTemplate.RepeatFr(w >= 680f ? 2 : 1)).Width(w - 32f).Gap(6f))
			{
				for (int i = 0; i < showCnt; i++)
				{
					var hit = s.CardSearchHits[i];
					bool already = c.CardCodes.Contains(hit.Code);
					ulong tex = cb.ResolveCardArt(hit.Code).TexId;

					using (ui.Key(i))
					using (ui.Row($"t1_h_{hit.Code}").Height(42f).Pad(4f, 8f).Gap(8f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, already ? CyberTokens.Lime : CyberTokens.SilverBorderDim).Radius(5f))
					{
						using (ui.Row($"t1_hl_{hit.Code}").Gap(8f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
						{
							using (ui.Div($"t1_ha_{hit.Code}").Size(30f, 30f).Shrink(0f).Bg(CyberTokens.BgVoid).Radius(4f).Overflow(EgoOverflow.Hidden))
							{
								if (tex != 0UL) ui.Image($"t1_hai_{hit.Code}", tex).Size(30f, 30f);
							}
							ui.Label($"t1_hn_{hit.Code}", $"{hit.Card.Name} ({hit.Code})").FontSize(12.2f).Color(EgoColor.White);
						}

						if (CyberPrimitives.OvalPillButton(
							ui, $"t1_hb_{hit.Code}", already ? "✓ 已绑" : "+ 绑定", 66f, 26f,
							activeLime: already, fontSize: 11.2f))
						{
							if (already) c.CardCodes.Remove(hit.Code);
							else c.CardCodes.Add(hit.Code);
							s.MarkEdited();
						}
					}
				}
			}
		}

		// Primary & Extra Decks Binding
		using (ui.Column("t1_decks").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("t1_dkh", "出战卡组绑定 (deck / decks)").Bold().FontSize(14.5f).Color(CyberTokens.LimeBright);
			if (CyberPrimitives.SettingValueCard(
				ui, "t1_pdeck", "默认主战卡组 (deck)",
				string.IsNullOrWhiteSpace(c.PrimaryDeck) ? "自动按角色 Key 发现" : c.PrimaryDeck,
				"点击从当前已加载的玩家/AI 卡组列表中选择", w - 32f))
			{
				s.PickingExtraDeck = false;
				s.DeckModalScroll.ResetScroll();
				s.ShowDeckPickerModal = true;
			}

			using (ui.Row("t1_exd_hdr").Width(w - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("t1_exd_l", $"进阶/备用卡组列表 (decks · {c.ExtraDecks.Count} 套)").Bold().FontSize(13f).Color(CyberTokens.TextPrimary);
				if (CyberPrimitives.OvalPillButton(ui, "t1_add_exd", "+ 添加备用卡组", 124f, 28f, borderOverride: CyberTokens.CyanBright, fontSize: 11.5f))
				{
					s.PickingExtraDeck = true;
					s.DeckModalScroll.ResetScroll();
					s.ShowDeckPickerModal = true;
				}
			}

			if (c.ExtraDecks.Count > 0)
			{
				using (ui.Row("t1_exd_chips").Width(w - 32f).Wrap().Gap(6f))
				{
					for (int i = 0; i < c.ExtraDecks.Count; i++)
					{
						string dk = c.ExtraDecks[i];
						if (CyberPrimitives.OvalPillButton(ui, $"t1_exd_{i}", $"{dk}  ✕", 168f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.5f))
						{
							c.ExtraDecks.RemoveAt(i);
							s.MarkEdited();
							break;
						}
					}
				}
			}
		}
	}

	// =========================================================================
	// Tab 2: Base Pool, Favor & 5-Category Talents
	// =========================================================================

	private static void RenderTab2BaseAndTalents(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;

		// 1. Base Stats & Favor
		using (ui.Column("t2_base").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanRule).Radius(5f))
		{
			ui.Label("t2_bh", "基础数值池与初始好感度 (BASE & FAVOR)").Bold().FontSize(14.5f).Color(CyberTokens.CyanBright);

			foreach (var bm in ErcCharacterSchemaCatalog.BaseStats)
			{
				int cur = c.BaseStats.GetValueOrDefault(bm.Key, bm.DefaultValue);
				RenderStepperRow(ui, $"t2_bs_{bm.Key}", $"{bm.Name} ({bm.Key})", cur, 0, bm.MaxValue,
					[-500, -100, 100, 500],
					v => { c.BaseStats[bm.Key] = v; s.MarkEdited(); }, w - 32f);
			}

			var favGrade = ErcCharacterSchemaCatalog.EvaluateFavorGrade(c.InitialFavor);
			RenderStepperRow(ui, "t2_fav", "初始好感度 (favor)", c.InitialFavor, -9999, 999999,
				[-500, -100, 100, 500, 1000],
				v => { c.InitialFavor = v; s.MarkEdited(); }, w - 32f,
				suffix: v => $"{v}  [{favGrade.Rank}]");
		}

		// 2. Five Categorized Talents Matrix
		using (ui.Column("t2_tals").Width(w).Shrink(0f).Pad(14f, 16f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.Lime).Radius(5f))
		{
			ui.Label("t2_th", "特质归类编辑器 (TALENTS · 布尔 / 分级有序 / 枚举单选)").Bold().FontSize(14.5f).Color(CyberTokens.LimeBright);

			using (ui.Row("t2_tcats").Width(w - 32f).Wrap().Gap(8f))
			{
				foreach (var tc in ErcCharacterSchemaCatalog.TalentCategories)
				{
					if (CyberPrimitives.OvalPillButton(
						ui, $"t2_tc_{tc.Key}", tc.Label, 132f, 32f,
						activeLime: s.ActiveTalentCategory == tc.Key, fontSize: 12.2f))
					{
						s.ActiveTalentCategory = tc.Key;
					}
				}
			}

			var catMeta = ErcCharacterSchemaCatalog.TalentCategories.FirstOrDefault(x => x.Key == s.ActiveTalentCategory)
				?? ErcCharacterSchemaCatalog.TalentCategories[0];
			ui.Label("t2_tdesc", $"当前分类：{catMeta.Label} —— {catMeta.Description}（默认常态值在保存 .erc 时自动精简省略）")
				.Width(w - 32f).FontSize(12f).Color(CyberTokens.TextMuted);

			foreach (var tm in ErcCharacterSchemaCatalog.Talents.Where(t => t.CategoryKey == catMeta.Key))
			{
				RenderSingleTalentEditorRow(ui, s, c, tm, w - 32f);
			}
		}
	}

	private static void RenderSingleTalentEditorRow(
		EgoUi ui, CharacterEditorState s, ErcCharacterRecord c, ErcCharacterSchemaCatalog.TalentMeta tm, float w)
	{
		using (ui.Row($"tal_r_{tm.Key}").Width(w).Shrink(0f).Pad(10f, 12f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			using (ui.Column($"tal_l_{tm.Key}").Grow(1f).Gap(2f))
			{
				ui.Label($"tal_n_{tm.Key}", $"{tm.Name}  ({tm.Key})").Bold().FontSize(13.2f).Color(EgoColor.White);
				ui.Label($"tal_d_{tm.Key}", tm.Description).Width(MathF.Max(140f, w - 280f)).FontSize(11.5f).Color(CyberTokens.TextMuted);
			}

			if (tm.Kind == EraTalentKind.Bool)
			{
				bool on = c.BoolTalents.Contains(tm.Key);
				if (CyberPrimitives.OvalPillButton(ui, $"tal_b_{tm.Key}", on ? "已持有" : "未持有", 96f, 30f, activeLime: on, fontSize: 12f, icon: on ? CyberIcon.Check : CyberIcon.None))
				{
					if (on) c.BoolTalents.Remove(tm.Key);
					else c.BoolTalents.Add(tm.Key);
					s.MarkEdited();
				}
			}
			else if (tm.Kind == EraTalentKind.Graded)
			{
				int val = c.GradedTalents.GetValueOrDefault(tm.Key, tm.DefaultInt);
				bool isDef = val == tm.DefaultInt;
				string lbl = ErcCharacterSchemaCatalog.FormatTalentValueLabel(tm, val);

				using (ui.Row($"tal_g_{tm.Key}").Gap(6f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CompactIconButton(ui, $"tal_gm_{tm.Key}", CyberIcon.ChevronLeft, 28f, 28f, borderColor: CyberTokens.SilverBorder, iconSize: 15f, enabled: val > tm.Min))
					{
						SetGradedTalent(c, tm, val - 1);
						s.MarkEdited();
					}

					using (ui.Row($"tal_gv_{tm.Key}").Size(122f, 28f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(isDef ? CyberTokens.BgVoid : CyberTokens.LimeSelectedTint)
						.Border(1f, isDef ? CyberTokens.SilverBorderDim : CyberTokens.LimeBright).Radius(4f))
					{
						ui.Label($"tal_gvt_{tm.Key}", $"{lbl} ({val})").Bold().FontSize(11.8f)
							.Color(isDef ? CyberTokens.TextMuted : CyberTokens.LimeBright);
					}

					if (CyberPrimitives.CompactIconButton(ui, $"tal_gp_{tm.Key}", CyberIcon.ChevronRight, 28f, 28f, borderColor: CyberTokens.SilverBorder, iconSize: 15f, enabled: val < tm.Max))
					{
						SetGradedTalent(c, tm, val + 1);
						s.MarkEdited();
					}
				}
			}
			else if (tm.Kind == EraTalentKind.Enum && tm.EnumValues is { Count: > 0 })
			{
				string cur = c.EnumTalents.GetValueOrDefault(tm.Key, tm.DefaultEnum);
				using (ui.Row($"tal_e_{tm.Key}").Wrap().Gap(5f).Align(EgoAlign.Center))
				{
					foreach (string opt in tm.EnumValues)
					{
						string lbl = ErcCharacterSchemaCatalog.FormatTalentEnumLabel(tm, opt);
						if (CyberPrimitives.OvalPillButton(ui, $"tal_eo_{tm.Key}_{opt}", lbl, 82f, 27f, activeLime: cur == opt, fontSize: 11.2f))
						{
							if (opt == tm.DefaultEnum) c.EnumTalents.Remove(tm.Key);
							else c.EnumTalents[tm.Key] = opt;
							s.MarkEdited();
						}
					}
				}
			}
		}
	}

	private static void SetGradedTalent(ErcCharacterRecord c, ErcCharacterSchemaCatalog.TalentMeta tm, int next)
	{
		int clamped = Math.Clamp(next, tm.Min, tm.Max);
		if (clamped == tm.DefaultInt)
			c.GradedTalents.Remove(tm.Key);
		else
			c.GradedTalents[tm.Key] = clamped;
	}

	// =========================================================================
	// Tab 3: Categorized 0–9 Abilities (F ~ Ex Grades)
	// =========================================================================

	private static void RenderTab3Abilities(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;

		foreach (var grp in ErcCharacterSchemaCatalog.AbilityGroups)
		{
			EgoColor gCol = CharacterProfilePreviewView.ParseSafeHex(grp.AccentHex, CyberTokens.CyanBright);
			using (ui.Column($"t3_grp_{grp.Key}").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, EgoColor.FromRgba(gCol.R, gCol.G, gCol.B, 155)).Radius(5f))
			{
				ui.Label($"t3_gh_{grp.Key}", $"【{grp.Label}】").Bold().FontSize(14.5f).Color(gCol);
				ui.Label($"t3_gd_{grp.Key}", grp.Description).FontSize(12f).Color(CyberTokens.TextMuted);

				foreach (var ab in ErcCharacterSchemaCatalog.Abilities.Where(a => a.GroupKey == grp.Key))
				{
					int lv = Math.Clamp(c.Abilities.GetValueOrDefault(ab.Key, 0), 0, 9);
					var badge = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
					EgoColor bCol = CharacterProfilePreviewView.ParseSafeHex(badge.ColorHex, CyberTokens.TextMuted);

					using (ui.Row($"t3_ab_{ab.Key}").Width(w - 32f).Height(42f).Pad(4f, 10f).Gap(10f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, lv > 0 ? bCol : CyberTokens.SilverBorderDim).Radius(5f))
					{
						using (ui.Column($"t3_abl_{ab.Key}").Grow(1f).Gap(1f))
						{
							ui.Label($"t3_abn_{ab.Key}", $"{ab.Name} ({ab.Key})").Bold().FontSize(13f).Color(EgoColor.White);
							ui.Label($"t3_abd_{ab.Key}", ab.Description).FontSize(11f).Color(CyberTokens.TextMuted);
						}

						using (ui.Row($"t3_abr_{ab.Key}").Gap(4f).Align(EgoAlign.Center))
						{
							if (CyberPrimitives.CompactIconButton(ui, $"t3_m_{ab.Key}", CyberIcon.Minus, 26f, 26f, borderColor: CyberTokens.SilverBorder, iconSize: 14f, enabled: lv > 0))
							{
								SetAbilityLevel(c, ab.Key, lv - 1);
								s.MarkEdited();
							}

							for (int seg = 1; seg <= 9; seg++)
							{
								bool lit = seg <= lv;
								using var segBtn = ui.Div($"t3_sg_{ab.Key}_{seg}").Size(14f, 20f)
									.Bg(lit ? bCol : EgoColor.FromRgba(20, 28, 42, 220))
									.Border(1f, lit ? EgoColor.White : CyberTokens.SilverBorderDim).Radius(2f)
									.Interactive();
								if (segBtn.Clicked())
								{
									SetAbilityLevel(c, ab.Key, lv == seg ? 0 : seg);
									s.MarkEdited();
								}
							}

							if (CyberPrimitives.CompactIconButton(ui, $"t3_p_{ab.Key}", CyberIcon.Plus, 26f, 26f, borderColor: CyberTokens.SilverBorder, iconSize: 14f, enabled: lv < 9))
							{
								SetAbilityLevel(c, ab.Key, lv + 1);
								s.MarkEdited();
							}

							using (ui.Row($"t3_bdg_{ab.Key}").Size(54f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(bCol.R, bCol.G, bCol.B, 34)).Border(1.1f, bCol).Radius(4f))
							{
								ui.Label($"t3_bdt_{ab.Key}", $"{badge.Rank} ({lv})").Bold().FontSize(11.5f).Color(bCol);
							}
						}
					}
				}
			}
		}
	}

	private static void SetAbilityLevel(ErcCharacterRecord c, string key, int level)
	{
		int cl = Math.Clamp(level, 0, 9);
		if (cl == 0) c.Abilities.Remove(key);
		else c.Abilities[key] = cl;
	}

	// =========================================================================
	// Tab 4: Experience, Marks, Relations & Tags
	// =========================================================================

	private static void RenderTab4HistoryAndRelations(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;

		// 1. Marks (0..3)
		using (ui.Column("t4_marks").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.Gold).Radius(5f))
		{
			ui.Label("t4_mh", "刻印阶位 (MARK · 0–3 阶)").Bold().FontSize(14.5f).Color(CyberTokens.Gold);
			foreach (var mk in ErcCharacterSchemaCatalog.Marks)
			{
				int cur = Math.Clamp(c.Marks.GetValueOrDefault(mk.Key, 0), 0, 3);
				using (ui.Row($"t4_mk_{mk.Key}").Width(w - 32f).Height(38f).Pad(4f, 10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					ui.Label($"t4_mkn_{mk.Key}", $"{mk.Name} ({mk.Key})").Bold().FontSize(13f).Color(EgoColor.White);
					using (ui.Row($"t4_mkr_{mk.Key}").Gap(6f).Align(EgoAlign.Center))
					{
						for (int lv = 0; lv <= 3; lv++)
						{
							string lbl = lv == 0 ? "无(0)" : new string('★', lv);
							if (CyberPrimitives.OvalPillButton(ui, $"t4_mkv_{mk.Key}_{lv}", lbl, 64f, 26f, activeLime: cur == lv, fontSize: 11.5f))
							{
								if (lv == 0) c.Marks.Remove(mk.Key);
								else c.Marks[mk.Key] = lv;
								s.MarkEdited();
							}
						}
					}
				}
			}
		}

		// 2. Experience Counters
		using (ui.Column("t4_exps").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(5f))
		{
			ui.Label("t4_eh", "初始经验计数 (EXP)").Bold().FontSize(14.5f).Color(CyberTokens.CyanBright);
			foreach (var ex in ErcCharacterSchemaCatalog.Experiences)
			{
				int cur = (int)Math.Clamp(c.Experiences.GetValueOrDefault(ex.Key, 0L), 0L, 999999L);
				RenderStepperRow(ui, $"t4_ex_{ex.Key}", $"{ex.Name} ({ex.Key})", cur, 0, ex.MaxValue,
					[-50, -10, -1, 1, 10, 50],
					v =>
					{
						if (v <= 0) c.Experiences.Remove(ex.Key);
						else c.Experiences[ex.Key] = v;
						s.MarkEdited();
					}, w - 32f);
			}
		}

		// 3. Relations (% Affinity)
		using (ui.Column("t4_rels").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.Mint).Radius(5f))
		{
			ui.Label("t4_rh", "角色间相性百分比 (RELATIONS · 默认 100%，>100 为高契合)").Bold().FontSize(14.5f).Color(CyberTokens.Mint);

			// Quick pick from existing workspace characters
			var otherChars = s.Roster.Where(r => !string.Equals(r.Key, c.Key, StringComparison.Ordinal)).Take(8).ToList();
			if (otherChars.Count > 0)
			{
				using (ui.Row("t4_rq_picks").Width(w - 32f).Wrap().Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("t4_rql", "点选工作区角色：").FontSize(12f).Color(CyberTokens.TextMuted);
					foreach (var oc in otherChars)
					{
						if (CyberPrimitives.OvalPillButton(ui, $"t4_rqp_{oc.Key}", $"{oc.Name} ({oc.Key})", 138f, 26f, fontSize: 11.2f))
						{
							c.Relations[oc.Key] = 140;
							s.MarkEdited();
						}
					}
				}
			}

			s.NewRelationKeyRect = RenderInputSlotRow(ui, "t4_nr_k", "目标角色 Key", "输入要配置相性的其他角色 Key", w - 32f);
			using (ui.Row("t4_nr_add").Width(w - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				RenderStepperRow(ui, "t4_nr_p", "预设百分比", s.NewRelationPercent, 10, 500, [-20, -10, 10, 20],
					v => s.NewRelationPercent = v, MathF.Max(220f, w - 180f), suffix: v => $"{v}%");

				if (CyberPrimitives.ChamferSlashButton(ui, "t4_nr_btn", "+ 添加相性", 122f, 32f, primary: true, fontSize: 12.2f) &&
					!string.IsNullOrWhiteSpace(s.NewRelationTargetKey))
				{
					c.Relations[s.NewRelationTargetKey.Trim()] = s.NewRelationPercent;
					s.NewRelationTargetKey = "";
					s.MarkEdited();
				}
			}

			foreach (var (rk, rv) in c.Relations.ToList())
			{
				using (ui.Row($"t4_ri_{rk}").Width(w - 32f).Height(34f).Pad(0f, 10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
				{
					ui.Label($"t4_ril_{rk}", $"目标：{rk}   →   相性 {rv}%").Bold().FontSize(12.5f).Color(CyberTokens.LimeBright);
					if (CyberPrimitives.OvalPillButton(ui, $"t4_rirm_{rk}", "移除", 60f, 24f, borderOverride: CyberTokens.Danger, fontSize: 11f))
					{
						c.Relations.Remove(rk);
						s.MarkEdited();
					}
				}
			}
		}

		// 4. Filter Tags
		using (ui.Column("t4_tags").Width(w).Shrink(0f).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("t4_tgh", "事件与检索标签 (TAGS)").Bold().FontSize(14.5f).Color(CyberTokens.Violet);
			using (ui.Row("t4_tg_add").Width(w - 32f).Gap(8f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("t4_tg_slot").Grow(1f).Height(32f)
					.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					s.NewTagRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}
				if (CyberPrimitives.OvalPillButton(ui, "t4_tg_btn", "+ 添加标签", 106f, 32f, borderOverride: CyberTokens.Violet, fontSize: 12f) &&
					!string.IsNullOrWhiteSpace(s.NewTagText))
				{
					string t = s.NewTagText.Trim();
					if (!c.Tags.Contains(t)) c.Tags.Add(t);
					s.NewTagText = "";
					s.MarkEdited();
				}
			}

			if (c.Tags.Count > 0)
			{
				using (ui.Row("t4_tg_list").Width(w - 32f).Wrap().Gap(6f))
				{
					for (int i = 0; i < c.Tags.Count; i++)
					{
						string tg = c.Tags[i];
						if (CyberPrimitives.OvalPillButton(ui, $"t4_tgi_{i}", $"#{tg}  ✕", 118f, 26f, borderOverride: CyberTokens.Violet, fontSize: 11.5f))
						{
							c.Tags.RemoveAt(i);
							s.MarkEdited();
							break;
						}
					}
				}
			}
		}
	}

	// =========================================================================
	// Tab 5: Visual Assets, Daily Schedule & Live .erc Code + Compiler Diagnostics
	// =========================================================================

	private static void RenderTab5VisualsAndErcSource(
		EgoUi ui, EgoGuiCanvasHost host, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;

		// 1. Portrait / Avatar Pickers & Expressions Whitelist
		using (ui.Column("t5_vis").Width(w).Shrink(0f).Pad(12f, 14f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(5f))
		{
			ui.Label("t5_vh", "头像、立绘与表情白名单 (ERA206 expressions)").Bold().FontSize(14.2f).Color(CyberTokens.CyanBright);

			using (ui.Row("t5_imgs").Width(w - 28f).Wrap().Gap(10f).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.OvalPillButton(ui, "t5_pk_av", string.IsNullOrEmpty(c.AvatarPath) ? "选择头像图片..." : "更换头像图片", 142f, 30f, borderOverride: CyberTokens.CyanBright, fontSize: 12f))
					cb.OnPickImageFile("avatar");
				if (!string.IsNullOrEmpty(c.AvatarPath) && CyberPrimitives.OvalPillButton(ui, "t5_cl_av", "清除头像", 86f, 30f, borderOverride: CyberTokens.Danger, fontSize: 11.5f))
					cb.OnClearImageFile("avatar");

				if (CyberPrimitives.OvalPillButton(ui, "t5_pk_pt", string.IsNullOrEmpty(c.PortraitPath) ? "选择全身立绘..." : "更换全身立绘", 142f, 30f, borderOverride: CyberTokens.Mint, fontSize: 12f))
					cb.OnPickImageFile("portrait");
				if (!string.IsNullOrEmpty(c.PortraitPath) && CyberPrimitives.OvalPillButton(ui, "t5_cl_pt", "清除立绘", 86f, 30f, borderOverride: CyberTokens.Danger, fontSize: 11.5f))
					cb.OnClearImageFile("portrait");
			}

			using (ui.Row("t5_exprs").Width(w - 28f).Wrap().Gap(6f))
			{
				foreach (string expr in ErcCharacterSchemaCatalog.StandardExpressions)
				{
					bool has = c.Expressions.Contains(expr);
					if (CyberPrimitives.OvalPillButton(ui, $"t5_ex_{expr}", expr, 88f, 26f, activeLime: has, fontSize: 11.4f))
					{
						if (has) c.Expressions.Remove(expr);
						else c.Expressions.Add(expr);
						s.MarkEdited();
					}
				}
			}

			// Compact 4-Slot Schedule Row
			using (ui.Grid("t5_sched", EgoGridTemplate.RepeatFr(w >= 680f ? 2 : 1)).Width(w - 28f).Gap(6f))
			{
				foreach (var (sk, slbl, _) in ErcCharacterSchemaCatalog.ScheduleSlots)
				{
					s.ScheduleInputRects[sk] = RenderInputSlotRow(ui, $"t5_sc_{sk}", slbl, "地点 Key", (w >= 680f ? (w - 40f) * 0.5f : w - 28f));
				}
			}
		}

		// 2. EraCompiler Diagnostics & Live .erc Code Viewer
		int errCnt = s.Diagnostics.Count(static d => d.IsError);
		EgoColor diagCol = errCnt == 0 ? CyberTokens.LimeBright : CyberTokens.Danger;

		using (ui.Column("t5_erc_box").Width(w).Shrink(0f).Pad(12f, 14f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.4f, diagCol).Radius(5f))
		{
			using (ui.Row("t5_ehdr").Width(w - 28f).Wrap().Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				string diagSummary = errCnt == 0
					? $"✓ EraCompiler 静态编译校验通过（0 错误 · {s.Diagnostics.Count} 提示）"
					: $"✖ 发现 {errCnt} 处静态校验错误（请修正后再保存）";
				ui.Label("t5_esum", diagSummary).Bold().FontSize(13.5f).Color(diagCol);

				using (ui.Row("t5_ebtns").Gap(8f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.OvalPillButton(ui, "t5_exp_schema", "导出 chara_talents.erc", 168f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.5f))
						cb.OnExportTalentSchema();

					if (CyberPrimitives.OvalPillButton(ui, "t5_cp_erc", "复制 .erc 源码", 118f, 28f, borderOverride: CyberTokens.Lime, fontSize: 11.5f))
					{
						if (!Engine.IsEditorHint())
							DisplayServer.ClipboardSet(s.LiveErcSource);
						s.ShowToast("✓ 已复制当前角色的完整 .erc 源码到剪贴板");
					}
				}
			}

			if (s.Diagnostics.Count > 0)
			{
				foreach (var d in s.Diagnostics.Take(5))
				{
					EgoColor dc = d.IsError ? CyberTokens.Danger : CyberTokens.Gold;
					ui.Label($"t5_dg_{d.Code}_{d.Line}", $"[{d.Code}] 第 {d.Line} 行：{d.Message}")
						.Width(w - 28f).FontSize(12f).Color(dc);
				}
			}

			using (ui.Column("t5_code_well").Width(w - 28f).Height(250f).Pad(8f, 10f)
				.Bg(EgoColor.FromRgba(4, 8, 15, 248)).Border(1f, CyberTokens.CyanHairline).Radius(4f))
			{
				EgoClampedScroll.Render(
					ui, host, "t5_erc_scr", s.ErcSourceScroll, w - 48f, 234f,
					(u, cw) =>
					{
						u.Label("t5_erc_txt", s.LiveErcSource).Width(MathF.Max(160f, cw - 8f)).FontSize(12.4f).Color(CyberTokens.TextPrimary);
					},
					wheelStepPx: 48f,
					acceptUnconsumedGlobalWheel: true,
					allowScroll: !s.HasModalOpen);
			}
		}
	}

	// =========================================================================
	// Right Summary & Compiler Status Rail
	// =========================================================================

	private static void RenderRightSummaryRail(
		EgoUi ui, EgoGuiCanvasHost host, CharacterEditorState s, float width, float height, in Callbacks cb)
	{
		var c = s.Draft;
		var cat = ErcCharacterSchemaCatalog.GetCharacterCategory(c.Category);
		EgoColor acc = CharacterProfilePreviewView.ParseSafeHex(c.ColorHex, CyberTokens.CyanBright);
		int errCnt = s.Diagnostics.Count(static d => d.IsError);

		using (ui.Column("ched_rail").Size(width, height).Pad(12f).Gap(8f)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.2f, CyberTokens.CyanHairline).Chamfer(6f, 10f, 6f, 10f))
		{
			float innerW = width - 24f;
			ulong artTex = s.CustomPortraitTexId != 0UL
				? s.CustomPortraitTexId
				: (s.CustomAvatarTexId != 0UL ? s.CustomAvatarTexId : (c.PrimaryCardCode > 0 ? cb.ResolveCardArt(c.PrimaryCardCode).TexId : 0UL));

			using (ui.Column("rail_card").Width(innerW).Pad(10f).Gap(6f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgBlackBtn).Border(1.3f, acc).Chamfer(10f, 10f, 10f, 10f))
			{
				using (ui.Row("rail_art").Size(116f, 116f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgVoid).Border(1f, CyberTokens.CyanHairline).Radius(8f).Overflow(EgoOverflow.Hidden))
				{
					if (artTex != 0UL) ui.Image("rail_img", artTex).Size(112f, 112f);
					else ui.Label("rail_gl", "◈").Bold().FontSize(34f).Color(acc);
				}

				ui.Label("rail_nm", string.IsNullOrWhiteSpace(c.Name) ? c.Key : c.Name).Bold().FontSize(15.5f).Color(EgoColor.White);
				using (ui.Row("rail_bdgs").Gap(6f).Align(EgoAlign.Center))
				{
					CharacterProfilePreviewView.RenderGenderPill(ui, "rail_gd", c.Gender);
					ui.Label("rail_cat", $"[{cat.ShortBadge}]").Bold().FontSize(11.8f).Color(acc);
				}
				ui.Label("rail_key", $"{c.Key}.erc").FontSize(11.5f).Color(CyberTokens.TextMuted);
			}

			// Compiler Validation Badge
			using (ui.Row("rail_diag").Width(innerW).Height(34f).Pad(0f, 10f).Align(EgoAlign.Center)
				.Bg(errCnt == 0 ? CyberTokens.LimeSelectedTint : CyberTokens.DangerBg)
				.Border(1.1f, errCnt == 0 ? CyberTokens.LimeBright : CyberTokens.Danger).Radius(5f))
			{
				ui.Label("rail_dt", errCnt == 0 ? "✓ .erc 编译校验 0 错误" : $"✖ 存在 {errCnt} 个语法/类型错误")
					.Bold().FontSize(12f).Color(errCnt == 0 ? CyberTokens.LimeBright : CyberTokens.Danger);
			}

			// Quick Stats Scroll
			float statsH = MathF.Max(80f, height - 306f);
			EgoClampedScroll.Render(ui, host, "rail_scr", s.RightRailScroll, innerW, statsH, (u, cw) =>
			{
				using (u.Column("rail_sc_c").Width(cw).Gap(6f))
				{
					int activeTalentCnt = c.BoolTalents.Count + c.GradedTalents.Count + c.EnumTalents.Count;
					int activeAblCnt = c.Abilities.Count(static kv => kv.Value > 0);
					u.Label("rs_1", $"关联卡片：{c.CardCodes.Count} 张").FontSize(12f).Color(CyberTokens.Gold);
					u.Label("rs_2", $"已设特质：{activeTalentCnt} 项").FontSize(12f).Color(CyberTokens.CyanBright);
					u.Label("rs_3", $"非零能力：{activeAblCnt} 项").FontSize(12f).Color(CyberTokens.LimeBright);
					u.Label("rs_4", $"相性关系：{c.Relations.Count} 条").FontSize(12f).Color(CyberTokens.Mint);
					u.Label("rs_5", $"表情差分：{c.Expressions.Count} 个").FontSize(12f).Color(CyberTokens.TextMuted);
				}
			});

			if (CyberPrimitives.ChamferSlashButton(ui, "rail_open_prev", "◈ 查看双页档案卡", innerW, 38f, primary: true, fontSize: 13f))
			{
				s.IsProfilePreviewMode = true;
				s.ProfilePreviewScroll.ResetScroll();
			}
		}
	}

	// =========================================================================
	// Reusable Input Slot, Stepper & Deck Modal Helpers
	// =========================================================================

	private static EgoRect RenderInputSlotRow(EgoUi ui, string id, string label, string hint, float width)
	{
		EgoRect captured = default;
		float labelW = Math.Clamp(width * 0.30f, 130f, 200f);
		using (ui.Row(id).Width(width).Height(36f).Shrink(0f).Gap(10f).Align(EgoAlign.Center))
		{
			ui.Label($"{id}_l", label).Bold().Width(labelW).FontSize(12.6f).Color(CyberTokens.TextPrimary);
			using (var slot = ui.Div($"{id}_slot").Grow(1f).Height(32f)
				.Bg(CyberTokens.BgInputDark).Border(1.2f, CyberTokens.SilverBorderDim).Radius(5f))
			{
				captured = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
			}
		}
		return captured;
	}

	private static void RenderStepperRow(
		EgoUi ui,
		string id,
		string label,
		int value,
		int min,
		int max,
		int[] deltas,
		Action<int> onChanged,
		float width,
		Func<int, string>? suffix = null)
	{
		using (ui.Row(id).Width(width).Height(34f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			ui.Label($"{id}_l", label).Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);

			using (ui.Row($"{id}_r").Gap(5f).Align(EgoAlign.Center))
			{
				for (int i = 0; i < deltas.Length; i++)
				{
					int d = deltas[i];
					if (d > 0 && i == deltas.Length / 2)
					{
						string txt = suffix is not null ? suffix(value) : value.ToString();
						using (ui.Row($"{id}_val").Size(96f, 28f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgVoid).Border(1f, CyberTokens.CyanHairline).Radius(4f))
						{
							ui.Label($"{id}_vt", txt).Bold().FontSize(12.2f).Color(CyberTokens.CyanBright);
						}
					}

					string btnTxt = d > 0 ? $"+{d}" : d.ToString();
					if (ui.Button($"{id}_d_{i}", btnTxt).Height(26f).Pad(5f).Bold().FontSize(11.2f)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Color(EgoColor.White).Radius(4f).Clicked())
					{
						onChanged(Math.Clamp(value + d, min, max));
					}
				}
			}
		}
	}

	private static void RenderDeckPickerModal(EgoUi ui, EgoGuiCanvasHost host, CharacterEditorState s)
	{
		var opts = new List<CyberPrimitives.RadioOption>
		{
			new("", "自动按角色 Key 发现（不显式覆写）"),
		};
		foreach (var dk in s.AvailableDecks)
			opts.Add(new CyberPrimitives.RadioOption(dk.Id, CyberDeckBoxCard.CleanDeckLabel(dk.Name), dk.Id));

		string cur = s.PickingExtraDeck ? "" : s.Draft.PrimaryDeck;
		CyberPrimitives.RenderRadioSheetModal(
			ui, "ched_dk_modal",
			s.PickingExtraDeck ? "添加备用/进阶卡组" : "选择默认主战卡组",
			opts, cur,
			out string? picked, out bool cancelled,
			zIndex: 118, host: host, scrollState: s.DeckModalScroll);

		if (cancelled)
		{
			s.ShowDeckPickerModal = false;
			return;
		}
		if (picked is not null)
		{
			if (s.PickingExtraDeck)
			{
				if (!string.IsNullOrWhiteSpace(picked) && !s.Draft.ExtraDecks.Contains(picked))
					s.Draft.ExtraDecks.Add(picked);
			}
			else
			{
				s.Draft.PrimaryDeck = picked;
			}
			s.MarkEdited();
			s.ShowDeckPickerModal = false;
		}
	}
}
