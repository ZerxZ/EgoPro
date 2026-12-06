using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EraScript.Semantics;
using Godot;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 现代化「人物数据库工作台 (<c>.erc</c>)」视图集：
/// 融合 RPG Maker MV/MZ 数据库的直观分类导航 + 斑马纹编号名录 + 棋盘格图像槽 + 参数曲线卡片，
/// 与 WebGAL Terre 现代卡片式可视化工作台 + 2D HSV 调色盘 + 富文本实时预览 + 一键切换「图形/档案卡/源码」视图。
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

	private static readonly string[] WorkspaceModeLabels = ["图形编辑器", "档案卡预览", ".erc 源码"];

	public static void RenderEmbeddedWorkspace(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		in Callbacks cb)
	{
		bool compact = width < 960f;
		bool showVerticalRail = !compact && s.WorkspaceMode == 0;
		const float subBarH = 40f;
		float bodyH = MathF.Max(200f, height - subBarH - 8f);
		float railW = showVerticalRail ? 106f : 0f;
		float rosterW = compact ? 204f : 226f;
		float gapSum = (showVerticalRail ? 8f : 0f) + 8f;
		float mainW = MathF.Max(280f, width - railW - rosterW - gapSum);

		using (ui.Column("ched_emb_root").Size(width, height).Gap(8f))
		{
			// Compact Character Sub-Toolbar: Mode Switcher + Check + Save
			using (ui.Row("ched_emb_bar").Size(width, subBarH).Pad(3f, 10f).Gap(8f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgSteelDeep).Border(1f, CyberTokens.CyanHairline).Radius(6f))
			{
				int mode = s.WorkspaceMode;
				if (EgoSegmentedControl.Render(ui, "ched_emb_mode", WorkspaceModeLabels, ref mode, height: 30f, accentOverride: CyberTokens.CyanBright))
				{
					s.WorkspaceMode = mode;
					s.FormScroll.ResetScroll();
					s.ProfilePreviewScroll.ResetScroll();
					s.ErcSourceScroll.ResetScroll();
				}

				using (ui.Row("ched_emb_acts").Gap(6f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.OvalPillButton(ui, "ched_e_dir", "角色目录", 82f, 28f, fontSize: 11.4f, icon: CyberIcon.FolderOpen))
						cb.OnPickExternalDirectory();
					if (CyberPrimitives.OvalPillButton(ui, "ched_e_chk", "校验 .erc", 82f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.4f, icon: CyberIcon.Check))
						cb.OnRunCheck();
					if (CyberPrimitives.ChamferSlashButton(ui, "ched_e_sv", "保存角色", 98f, 30f, primary: true, fontSize: 11.8f, icon: CyberIcon.Save))
						cb.OnSaveCurrent();
				}
			}

			using (ui.Row("ched_emb_body").Size(width, bodyH).Gap(8f).Align(EgoAlign.Stretch))
			{
				if (showVerticalRail)
					RenderVerticalCategoryRail(ui, s, railW, bodyH);

				RenderNumberedEntityRoster(ui, host, s, rosterW, bodyH, in cb);
				RenderMainWorkspace(ui, host, s, mainW, bodyH, compact, showVerticalRail, in cb);
			}
		}
	}

	public static void RenderAll(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		in Callbacks cb)
	{
		s.ClearFrameInputRects();

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool compact = vpW < 1040f;
		bool showVerticalRail = !compact && s.WorkspaceMode == 0;
		float padL = 12f + s.SafeLeft;
		float padR = 12f + s.SafeRight;
		float padT = 6f + s.SafeTop;
		float padB = 8f + s.SafeBottom;
		const float topBarH = 54f;
		const float statusBarH = 28f;

		using (ui.Div("ched_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(85)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ched_bg");

			// 1. Top Studio Header & WebGAL Mode Switcher
			RenderTopStudioBar(ui, s, vpW, padL, padR, padT, compact, in cb);

			// 2. Main Studio Body (RPG Maker Left Category Rail + Numbered Entity List + 2-Col Visual Workspace)
			float bodyTop = padT + topBarH + 8f;
			float bodyH = MathF.Max(240f, vpH - bodyTop - statusBarH - padB - 6f);
			float usableW = MathF.Max(320f, vpW - padL - padR);
			float railW = showVerticalRail ? 112f : 0f;
			float rosterW = compact ? 216f : 238f;
			float gapSum = (showVerticalRail ? 10f : 0f) + 10f;
			float mainW = MathF.Max(300f, usableW - railW - rosterW - gapSum);

			using (ui.Row("ched_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(usableW, bodyH).Gap(10f).Align(EgoAlign.Stretch))
			{
				if (showVerticalRail)
					RenderVerticalCategoryRail(ui, s, railW, bodyH);

				RenderNumberedEntityRoster(ui, host, s, rosterW, bodyH, in cb);
				RenderMainWorkspace(ui, host, s, mainW, bodyH, compact, showVerticalRail, in cb);
			}

			// 3. Bottom WebGAL-Style Studio Status Bar
			RenderBottomStatusBar(ui, s, vpW, padL, padR, vpH - statusBarH - padB, statusBarH);
		}

		// 4. Deck Picker Modal
		if (s.ShowDeckPickerModal)
			RenderDeckPickerModal(ui, host, s);

		// 5. Delete Confirmation Dialog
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
	// 1. Top Studio Ribbon & Mode Switcher (WebGAL Terre Style)
	// =========================================================================

	private static void RenderTopStudioBar(
		EgoUi ui,
		CharacterEditorState s,
		float vpW,
		float padL,
		float padR,
		float padT,
		bool compact,
		in Callbacks cb)
	{
		using (ui.Column("ched_hdr_wrap").Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, 56f))
		{
			using (ui.Row("ched_hdr").Size(vpW, 54f).Pad(4f, padL)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				// Left: Back + Studio Title + Dirty Badge
				using (ui.Row("ched_hl").Gap(10f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CircleBackButton(ui, "ched_back", 36f))
						cb.OnClose();

					using (ui.Column("ched_htxt").Gap(1f))
					{
						using (ui.Row("ched_htrow").Gap(8f).Align(EgoAlign.Center))
						{
							ui.Label("ched_title", "人物数据库工作台").Bold().FontSize(compact ? 16f : 18.5f).Color(CyberTokens.TextPrimary);
							if (s.IsDirty)
							{
								using (ui.Row("ched_dirty").Height(20f).Pad(0f, 7f).Align(EgoAlign.Center)
									.Bg(CyberTokens.Gold.WithAlpha(0.18f)).Border(1f, CyberTokens.Gold).Radius(999f))
								{
									ui.Label("ched_dt", "● 未保存").Bold().FontSize(10.5f).Color(CyberTokens.Gold);
								}
							}
						}
						if (!compact && !string.IsNullOrWhiteSpace(s.WorkspacePathDisplay))
							ui.Label("ched_ws", $"工作区：{s.WorkspacePathDisplay}  ·  当前：{s.Draft.Key}.erc").FontSize(11f).Color(CyberTokens.CyanBright);
					}
				}

				// Center/Right: Mode Segmented Control + Quick Studio Actions
				using (ui.Row("ched_hr").Gap(8f).Align(EgoAlign.Center))
				{
					int mode = s.WorkspaceMode;
					if (EgoSegmentedControl.Render(ui, "ched_mode_seg", WorkspaceModeLabels, ref mode, height: 34f, accentOverride: CyberTokens.CyanBright))
					{
						s.WorkspaceMode = mode;
						s.FormScroll.ResetScroll();
						s.ProfilePreviewScroll.ResetScroll();
						s.ErcSourceScroll.ResetScroll();
					}

					if (!compact)
					{
						if (CyberPrimitives.ThemeQuickPill(ui, "ched_theme", 34f))
							EgoProThemes.CycleNext(showToast: true, persist: true);
						if (CyberPrimitives.OvalPillButton(ui, "ched_dir", "外部目录", 94f, 34f, borderOverride: CyberTokens.CyanRule, fontSize: 12f, icon: CyberIcon.FolderOpen))
							cb.OnPickExternalDirectory();
						if (CyberPrimitives.OvalPillButton(ui, "ched_rel", "扫描", 70f, 34f, fontSize: 12f, icon: CyberIcon.RefreshCw))
							cb.OnReloadWorkspace();
					}

					if (CyberPrimitives.OvalPillButton(ui, "ched_chk", "校验", 72f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12.2f, icon: CyberIcon.Check))
						cb.OnRunCheck();

					if (CyberPrimitives.ChamferSlashButton(ui, "ched_save", "保存 (.erc)", compact ? 116f : 138f, 36f, primary: true, fontSize: 13f, icon: CyberIcon.Save))
						cb.OnSaveCurrent();
				}
			}
			CyberPrimitives.CyanGlowDivider(ui, "ched_hdiv", vpW);
		}
	}

	// =========================================================================
	// 2. Far-Left Vertical Category Rail (RPG Maker MV/MZ Signature Rail)
	// =========================================================================

	private static void RenderVerticalCategoryRail(EgoUi ui, CharacterEditorState s, float width, float height)
	{
		using (ui.Column("ched_vrail").Size(width, height).Pad(8f, 6f).Gap(5f)
			.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
		{
			ui.Label("vrail_hdr", "数据库分类").Bold().FontSize(11.2f).Color(CyberTokens.TextMuted);
			using (ui.Div("vrail_sep").Width(width - 14f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

			for (int i = 0; i < CharacterEditorState.EditorTabs.Length; i++)
			{
				var tab = CharacterEditorState.EditorTabs[i];
				bool active = s.ActiveTabIdx == i;

				using var btn = ui.Row($"vtab_{i}")
					.Width(width - 14f).Height(38f).Pad(0f, 8f).Gap(7f).Align(EgoAlign.Center)
					.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
					.HoverBg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCardHover)
					.Border(active ? 1.5f : 1f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
					.Radius(5f).Interactive();

				if (active)
				{
					using (ui.Div($"vtab_bar_{i}").Size(3f, 20f).Bg(CyberTokens.LimeBright).Radius(2f)) { }
				}

				CyberIcons.Render(ui, $"vtab_ic_{i}", tab.Icon, 14f, active ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				ui.Label($"vtab_lb_{i}", tab.ShortLabel).Bold(active).FontSize(12.2f)
					.Color(active ? CyberTokens.LimeBright : CyberTokens.TextPrimary).NoWrap();

				if (btn.Clicked() && s.ActiveTabIdx != i)
				{
					s.ActiveTabIdx = i;
					s.FormScroll.ResetScroll();
				}
			}

			using (ui.Div("vrail_sp").Grow(1f)) { }

			// Live active character color swatch chip at bottom of rail
			EgoColor charCol = CharacterProfilePreviewView.ParseSafeHex(s.Draft.ColorHex, CyberTokens.CyanBright);
			using (ui.Column("vrail_foot").Width(width - 14f).Pad(8f, 6f).Gap(4f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgBlackBtn).Border(1f, charCol.WithAlpha(0.75f)).Radius(5f))
			{
				using (ui.Div("vrail_sw").Size(width - 28f, 8f).Bg(charCol).Radius(3f)) { }
				ui.Label("vrail_fn", string.IsNullOrWhiteSpace(s.Draft.Name) ? s.Draft.Key : s.Draft.Name)
					.Bold().FontSize(11.4f).Color(CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
				ui.Label("vrail_fid", $"ID {s.Draft.Id:0000}").FontSize(10.2f).Color(charCol);
			}
		}
	}

	// =========================================================================
	// 3. Second Column: RPG Maker Numbered Zebra-Striped Entity Roster
	// =========================================================================

	private static void RenderNumberedEntityRoster(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		in Callbacks cb)
	{
		using (ui.Column("ched_roster").Size(width, height).Pad(8f).Gap(7f)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
		{
			float innerW = width - 16f;

			// RPG Maker Signature Accent Header Banner
			using (ui.Row("ched_r_banner").Width(innerW).Height(32f).Pad(0f, 10f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.CyanRule.WithAlpha(0.24f)).Border(1.1f, CyberTokens.CyanRule).Radius(5f))
			{
				ui.Label("ched_rb_t", "角色名录").Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);
				ui.Label("ched_rb_c", $"{s.Roster.Count} 名").Bold().FontSize(11.8f).Color(CyberTokens.TextPrimary);
			}

			// Category Filter Pills
			using (ui.Row("ched_rcats").Width(innerW).Wrap().Gap(4f).Shrink(0f))
			{
				if (CyberPrimitives.OvalPillButton(ui, "rcat_all", "全部", 46f, 24f, activeLime: s.RosterCategoryFilter == "all", fontSize: 10.8f))
				{
					s.RosterCategoryFilter = "all";
					s.RosterScroll.ResetScroll();
				}
				foreach (var cat in ErcCharacterSchemaCatalog.CharacterCategories)
				{
					if (CyberPrimitives.OvalPillButton(
						ui, $"rcat_{cat.Key}", cat.ShortBadge, 46f, 24f,
						activeLime: s.RosterCategoryFilter == cat.Key, fontSize: 10.6f))
					{
						s.RosterCategoryFilter = cat.Key;
						s.RosterScroll.ResetScroll();
					}
				}
			}

			// Search Slot
			using (ui.Row("ched_rs_row").Width(innerW).Height(30f).Shrink(0f).Gap(4f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("ched_rs_slot").Grow(1f).Height(30f)
					.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					s.RosterSearchRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}
				if (!string.IsNullOrEmpty(s.RosterSearch) &&
					CyberPrimitives.CompactIconButton(ui, "ched_rs_clr", CyberIcon.X, 26f, 28f, borderColor: CyberTokens.SilverBorder, iconColor: CyberTokens.TextMuted, iconSize: 13f))
				{
					s.RosterSearch = "";
					s.RosterScroll.ResetScroll();
				}
			}

			// Filtered Numbered Zebra-Striped List (RPG Maker "0001 Name" cadence!)
			string kw = (s.RosterSearch ?? "").Trim();
			var filtered = s.Roster.Where(c =>
				(s.RosterCategoryFilter == "all" || string.Equals(c.Category, s.RosterCategoryFilter, StringComparison.OrdinalIgnoreCase)) &&
				(kw.Length == 0 ||
				 c.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.Key.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.Id.ToString().Contains(kw, StringComparison.OrdinalIgnoreCase) ||
				 c.CallName.Contains(kw, StringComparison.OrdinalIgnoreCase))).ToList();

			float listH = MathF.Max(100f, height - 180f);
			var cbLocal = cb;
			EgoClampedScroll.Render(
				ui, host, "ched_r_scr", s.RosterScroll, innerW, listH,
				(u, cw) =>
				{
					float rowW = MathF.Max(120f, cw - 4f);
					using (u.Column("ched_r_list").Width(cw).Gap(2f))
					{
						if (filtered.Count == 0)
						{
							u.Label("ched_r_empty", "暂无匹配角色。\n点击下方「+ 新建」创建角色档案。")
								.Width(rowW).FontSize(11.8f).Color(CyberTokens.TextMuted);
							return;
						}

						for (int i = 0; i < filtered.Count; i++)
						{
							var item = filtered[i];
							bool selected = !s.IsNewUnsaved && string.Equals(s.OriginalKey, item.Key, StringComparison.Ordinal);
							EgoColor zebraBg = (i & 1) == 0
								? CyberTokens.BgBlackBtn
								: CyberTokens.BgSubmenuRow;
							EgoColor itemCol = CharacterProfilePreviewView.ParseSafeHex(item.ColorHex, CyberTokens.CyanBright);

							using (u.Key(i))
							{
								using var row = u.Row($"ritem_{item.Key}").Width(rowW).Height(38f).Shrink(0f).Pad(3f, 7f).Gap(6f)
									.Align(EgoAlign.Center)
									.Bg(selected ? CyberTokens.LimeSelectedTint : zebraBg)
									.HoverBg(selected ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCardHover)
									.Border(selected ? 1.5f : 0.8f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim.WithAlpha(0.35f))
									.Radius(4f).Interactive();

								// Mini Color Bar + Numbered ID (0001)
								using (u.Div($"rcol_{item.Key}").Size(3.5f, 22f).Bg(itemCol).Radius(2f)) { }
								u.Label($"rid_{item.Key}", $"{item.Id:0000}").Width(34f).FontSize(11f).Bold()
									.Color(selected ? CyberTokens.LimeBright : CyberTokens.TextMuted).NoWrap();

								// Mini Card/Avatar Thumb
								ulong thumbTex = item.PrimaryCardCode > 0 ? cbLocal.ResolveCardArt(item.PrimaryCardCode).TexId : 0UL;
								if (thumbTex != 0UL)
								{
									using (u.Div($"rth_{item.Key}").Size(24f, 24f).Shrink(0f).Bg(CyberTokens.BgVoid).Radius(3f).Overflow(EgoOverflow.Hidden))
										u.Image($"rthi_{item.Key}", thumbTex).Size(24f, 24f);
								}

								u.Label($"rnm_{item.Key}", item.Name).Grow(1f).Bold(selected).FontSize(12.2f)
									.Color(selected ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);

								CharacterProfilePreviewView.RenderGenderPill(u, $"rgd_{item.Key}", item.Gender);

								if (row.Clicked())
									cbLocal.OnSelectCharacter(item.Key);
							}
						}
					}
				},
				wheelStepPx: 44f,
				allowScroll: !s.HasModalOpen);

			// Bottom RPG Maker-style Entity Management Actions
			float thirdW = (innerW - 8f) / 3f;
			using (ui.Row("ched_r_acts").Width(innerW).Height(32f).Shrink(0f).Gap(4f).Align(EgoAlign.Center))
			{
				string defaultCat = s.RosterCategoryFilter == "all" ? s.Draft.Category : s.RosterCategoryFilter;
				if (CyberPrimitives.ChamferSlashButton(ui, "ched_new", "新建", thirdW + 4f, 30f, primary: true, fontSize: 11.8f, icon: CyberIcon.Plus))
					cb.OnCreateNew(defaultCat);
				if (CyberPrimitives.OvalPillButton(ui, "ched_dup", "复制", thirdW - 2f, 30f, borderOverride: CyberTokens.CyanRule, fontSize: 11.5f))
					cb.OnDuplicateCurrent();
				if (CyberPrimitives.ChamferSlashButton(ui, "ched_del", "删除", thirdW - 2f, 30f, danger: true, fontSize: 11.5f))
					cb.OnRequestDeleteCurrent();
			}
		}
	}

	// =========================================================================
	// 4. Main Studio Workspace (Visual Studio | Profile Card | .erc Source)
	// =========================================================================

	private static void RenderMainWorkspace(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		bool compact,
		bool verticalRailShown,
		in Callbacks cb)
	{
		if (s.WorkspaceMode == 1)
		{
			var cbCopy = cb;
			var prevCb = new CharacterProfilePreviewView.PreviewCallbacks(
				ResolveCardArt: cbCopy.ResolveCardArt,
				LookupCard: cbCopy.LookupCard,
				OnExitPreview: () => s.WorkspaceMode = 0,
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

		if (s.WorkspaceMode == 2)
		{
			RenderDedicatedErcSourceWorkspace(ui, host, s, width, height, in cb);
			return;
		}

		using (ui.Column("ched_center").Size(width, height).Gap(7f))
		{
			float topChromeH = 0f;

			// Compact horizontal tab strip ONLY when far-left vertical rail is hidden
			if (!verticalRailShown)
			{
				topChromeH += 38f;
				using (ui.Row("ched_ctabs").Width(width).Wrap().Gap(5f).Shrink(0f).Align(EgoAlign.Center))
				{
					for (int i = 0; i < CharacterEditorState.EditorTabs.Length; i++)
					{
						var tab = CharacterEditorState.EditorTabs[i];
						if (CyberPrimitives.OvalPillButton(ui, $"ched_htab_{i}", tab.ShortLabel, 86f, 30f, activeLime: s.ActiveTabIdx == i, fontSize: 11.8f))
						{
							s.ActiveTabIdx = i;
							s.FormScroll.ResetScroll();
						}
					}
				}
			}

			// Section Title Banner + Toast
			var curTab = CharacterEditorState.EditorTabs[Math.Clamp(s.ActiveTabIdx, 0, CharacterEditorState.EditorTabs.Length - 1)];
			topChromeH += 36f;
			using (ui.Row("ched_sec_hdr").Width(width).Height(32f).Pad(0f, 12f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgSettingCard).Border(1f, CyberTokens.CyanHairline).Radius(6f))
			{
				using (ui.Row("ched_sh_l").Gap(8f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "ched_sh_ic", curTab.Icon, 15f, CyberTokens.CyanBright);
					ui.Label("ched_sh_t", curTab.ShortLabel).Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);
					ui.Label("ched_sh_s", curTab.FullTitle).FontSize(11.6f).Color(CyberTokens.TextMuted).Ellipsis().MaxLines(1);
				}

				if (!string.IsNullOrEmpty(s.StatusBanner))
				{
					EgoColor tc = s.StatusIsError ? CyberTokens.Danger : CyberTokens.LimeBright;
					ui.Label("ched_toast_inline", s.StatusBanner).Bold().FontSize(11.8f).Color(tc).Ellipsis().MaxLines(1);
				}
			}

			// Scrollable RPG Maker 2-Column Property Well
			float wellH = MathF.Max(160f, height - topChromeH - 8f);
			using (ui.Column("ched_form_well").Size(width, wellH).Pad(10f, 12f)
				.Bg(CyberTokens.BgVoid.WithAlpha(0.82f))
				.Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				var cbLocal = cb;
				EgoClampedScroll.Render(
					ui, host, "ched_form_scr", s.FormScroll, width - 24f, wellH - 20f,
					(u, cw) =>
					{
						float cardW = MathF.Max(240f, cw - 6f);
						using (u.Column("ched_form_col").Width(cw).Pad(2f, 3f).Gap(12f))
						{
							switch (s.ActiveTabIdx)
							{
								case 0: RenderTab0StudioIdentity(u, s, cardW, in cbLocal); break;
								case 1: RenderTab1StatCurves(u, s, cardW); break;
								case 2: RenderTab2TalentsMatrix(u, s, cardW); break;
								case 3: RenderTab3AbilitiesAndRadar(u, s, cardW); break;
								case 4: RenderTab4CardsAndDecks(u, s, cardW, in cbLocal); break;
								case 5: RenderTab5RelationsAndHistory(u, s, cardW); break;
								default: RenderTab6VisualsAndSchedule(u, s, cardW, in cbLocal); break;
							}
						}
					},
					wheelStepPx: 52f,
					allowScroll: !s.HasModalOpen);
			}
		}
	}

	// =========================================================================
	// Tab 0: RPG Maker "角色" Layout + 2D HSV Color Picker + Checkerboard Visuals + RichText Bio
	// =========================================================================

	private static void RenderTab0StudioIdentity(EgoUi ui, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;
		bool twoCol = w >= 720f;
		float rightW = twoCol ? Math.Clamp(w * 0.37f, 268f, 330f) : w;
		float leftW = twoCol ? MathF.Max(340f, w - rightW - 12f) : w;

		if (twoCol)
		{
			using (ui.Row("t0_split").Width(w).Gap(12f).Align(EgoAlign.Start))
			{
				using (ui.Column("t0_left").Width(leftW).Gap(12f))
				{
					RenderTab0BasicFieldsCard(ui, s, leftW);
					RenderTab0VisualSlotsCard(ui, s, leftW, in cb);
					RenderTab0RichBioCard(ui, s, leftW);
				}

				using (ui.Column("t0_right").Width(rightW).Gap(12f))
				{
					RenderTab0ColorPickerCard(ui, s, rightW);
					RenderTab0TraitsSummaryTable(ui, s, rightW);
				}
			}
		}
		else
		{
			RenderTab0BasicFieldsCard(ui, s, w);
			RenderTab0VisualSlotsCard(ui, s, w, in cb);
			RenderTab0ColorPickerCard(ui, s, w);
			RenderTab0RichBioCard(ui, s, w);
			RenderTab0TraitsSummaryTable(ui, s, w);
		}
	}

	private static void RenderTab0BasicFieldsCard(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;

		using (EgoPropertyCard.Begin(ui, "t0_basic", "基本设置 (IDENTITY & GENDER)", w, CyberTokens.CyanBright, $"归档路径：characters/{c.Category}/{c.Key}.erc"))
		{
			// Category + Four-Gender compact top row
			using (ui.Row("t0_cat_row").Width(innerW).Wrap().Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("t0_cl", "大类：").Bold().FontSize(12f).Color(CyberTokens.TextMuted);
				foreach (var cat in ErcCharacterSchemaCatalog.CharacterCategories)
				{
					bool sel = string.Equals(c.Category, cat.Key, StringComparison.OrdinalIgnoreCase);
					if (CyberPrimitives.OvalPillButton(ui, $"t0_c_{cat.Key}", cat.Label, 108f, 28f, activeLime: sel, fontSize: 11.6f))
					{
						c.Category = cat.Key;
						s.MarkEdited();
					}
				}
			}

			using (ui.Row("t0_gen_row").Width(innerW).Wrap().Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("t0_gl", "性别：").Bold().FontSize(12f).Color(CyberTokens.LimeBright);
				foreach (EraGender g in EraGenderRules.AllGenders)
				{
					if (CyberPrimitives.OvalPillButton(ui, $"t0_g_{g.ToKey()}", g.ToDisplayName(), 84f, 28f, activeLime: c.Gender == g, fontSize: 12f))
					{
						c.Gender = g;
						s.MarkEdited();
					}
				}
			}

			// 2-Column RPG Maker Basic Input Grid
			float halfW = (innerW - 10f) * 0.5f;
			using (ui.Row("t0_r1").Width(innerW).Gap(10f))
			{
				s.NameInputRect = RenderCompactInputField(ui, "t0_name", "正式名称 (name) *", halfW);
				s.CallNameInputRect = RenderCompactInputField(ui, "t0_call", "日常称呼 (call_name)", halfW);
			}
			using (ui.Row("t0_r2").Width(innerW).Gap(10f))
			{
				s.KeyInputRect = RenderCompactInputField(ui, "t0_key", "英文标识 (Key) *", halfW);
				s.TitleInputRect = RenderCompactInputField(ui, "t0_title", "称号头衔 (title)", halfW);
			}
			using (ui.Row("t0_r3").Width(innerW).Gap(10f).Align(EgoAlign.End))
			{
				s.OriginInputRect = RenderCompactInputField(ui, "t0_orig", "所属篇章/阵营 (origin)", halfW);

				float stepHalf = (halfW - 8f) * 0.5f;
				using (ui.Row("t0_nums").Width(halfW).Gap(8f))
				{
					int idVal = c.Id;
					if (EgoNumericStepper.Render(ui, "t0_id_st", "角色编号 (ID)", ref idVal, 1, 999999, 1, 10, stepHalf, accentOverride: CyberTokens.CyanBright))
					{
						c.Id = idVal;
						s.MarkEdited();
					}
					int hgtVal = (int)Math.Round(c.HeightCm);
					if (EgoNumericStepper.Render(ui, "t0_hg_st", "身高 (拖拽调值)", ref hgtVal, 0, 9999, 1, 10, stepHalf, suffix: "cm", accentOverride: CyberTokens.LimeBright))
					{
						c.HeightCm = hgtVal;
						s.MarkEdited();
					}
				}
			}
		}
	}

	private static void RenderTab0VisualSlotsCard(EgoUi ui, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		EgoColor charCol = CharacterProfilePreviewView.ParseSafeHex(c.ColorHex, CyberTokens.CyanBright);
		ulong cardTex = c.PrimaryCardCode > 0 ? cb.ResolveCardArt(c.PrimaryCardCode).TexId : 0UL;
		float slotSize = Math.Clamp((innerW - 24f) / 3f, 96f, 134f);

		using (EgoPropertyCard.Begin(ui, "t0_imgs", "图像与动态演出 (棋盘格透明预览)", w, CyberTokens.Mint, "点击槽位立即更换本地头像 / 立绘"))
		{
			using (ui.Row("t0_slots").Width(innerW).Gap(12f).Align(EgoAlign.Start))
			{
				// Slot 1: Face / Avatar
				if (EgoAssetPreviewSlot.Render(
					ui, "t0_av_slot", "脸图 / 头像",
					s.CustomAvatarTexId != 0UL ? s.CustomAvatarTexId : cardTex,
					slotSize, slotSize,
					emptyGlyph: "☺",
					badgeText: string.IsNullOrEmpty(c.AvatarPath) ? (cardTex != 0UL ? "主卡默认" : "未设定") : "自定义",
					accentOverride: CyberTokens.CyanBright))
				{
					cb.OnPickImageFile("avatar");
				}

				// Slot 2: Full Portrait (auto-switches by ActivePreviewExpression!)
				ulong activeExprTex = s.ResolveActivePortraitTextureId();
				bool hasExactExprImg = c.ExpressionPortraits.ContainsKey(s.ActivePreviewExpression);
				if (EgoAssetPreviewSlot.Render(
					ui, "t0_pt_slot", $"差分立绘 ({s.ActivePreviewExpression})",
					activeExprTex,
					slotSize, slotSize,
					emptyGlyph: "◈",
					badgeText: hasExactExprImg ? $"表情图:{s.ActivePreviewExpression}" : (string.IsNullOrEmpty(c.PortraitPath) ? "点击选图" : "默认立绘"),
					accentOverride: hasExactExprImg ? CyberTokens.LimeBright : CyberTokens.Mint))
				{
					cb.OnPickImageFile($"expr:{s.ActivePreviewExpression}");
				}

				// Slot 3: Live Spine Preview (from PrimaryCardCode if BYOD Spine pack contains it!)
				bool hasSpine = s.SpinePreviewInstance is not null;
				if (EgoAssetPreviewSlot.Render(
					ui, "t0_sp_slot", "Spine 动态立绘",
					0UL,
					slotSize, slotSize,
					emptyGlyph: "✦",
					badgeText: hasSpine ? $"LIVE · {s.SpinePreviewInstance!.Asset.RuntimeVersion}" : "关联主卡自动预览",
					accentOverride: hasSpine ? CyberTokens.LimeBright : charCol,
					customContentDrawer: hasSpine ? s.SpinePreviewDrawer : null))
				{
					s.ActiveTabIdx = 4; // Jump to Card Binding tab to bind a card with Spine!
				}
			}

			// Quick Expression Switcher + Per-Expression Image Bind
			var exprList = c.Expressions.Count > 0 ? c.Expressions : ErcCharacterSchemaCatalog.StandardExpressions.Take(6).ToList();
			using (ui.Row("t0_expr_sw").Width(innerW).Wrap().Gap(4f).Align(EgoAlign.Center))
			{
				ui.Label("t0_exl", "预览表情:").Bold().FontSize(11f).Color(CyberTokens.TextMuted);
				foreach (string ex in exprList)
				{
					bool isAct = string.Equals(s.ActivePreviewExpression, ex, StringComparison.OrdinalIgnoreCase);
					bool hasImg = c.ExpressionPortraits.ContainsKey(ex);
					string chipLbl = hasImg ? $"● {ex}" : ex;
					if (CyberPrimitives.OvalPillButton(ui, $"t0_ex_{ex}", chipLbl, 78f, 24f, activeLime: isAct,
						borderOverride: hasImg && !isAct ? CyberTokens.Mint : null, fontSize: 10.6f))
					{
						s.ActivePreviewExpression = ex;
					}
				}
			}

			using (ui.Row("t0_img_btns").Width(innerW).Wrap().Gap(6f))
			{
				if (CyberPrimitives.OvalPillButton(ui, "t0_b_av", "更换头像...", 98f, 26f, borderOverride: CyberTokens.CyanBright, fontSize: 11.2f))
					cb.OnPickImageFile("avatar");
				if (!string.IsNullOrEmpty(c.AvatarPath) && CyberPrimitives.OvalPillButton(ui, "t0_c_av", "清除头像", 78f, 26f, borderOverride: CyberTokens.Danger, fontSize: 11f))
					cb.OnClearImageFile("avatar");
				if (CyberPrimitives.OvalPillButton(ui, "t0_b_pt", "默认立绘...", 98f, 26f, borderOverride: CyberTokens.Mint, fontSize: 11.2f))
					cb.OnPickImageFile("portrait");
				if (CyberPrimitives.OvalPillButton(ui, "t0_b_expt", $"绑定「{s.ActivePreviewExpression}」表情图", 156f, 26f, activeLime: true, fontSize: 11.2f))
					cb.OnPickImageFile($"expr:{s.ActivePreviewExpression}");
				if (c.ExpressionPortraits.ContainsKey(s.ActivePreviewExpression) &&
					CyberPrimitives.OvalPillButton(ui, "t0_c_expt", "清除此表情图", 96f, 26f, borderOverride: CyberTokens.Danger, fontSize: 11f))
					cb.OnClearImageFile($"expr:{s.ActivePreviewExpression}");
			}
		}
	}

	private static void RenderTab0RichBioCard(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		EgoColor accent = CharacterProfilePreviewView.ParseSafeHex(c.ColorHex, CyberTokens.CyanBright);

		using (EgoPropertyCard.Begin(ui, "t0_bio_card", "档案简介 · 富文本编辑器 (RICH TEXT)", w, CyberTokens.Gold, "支持 **加粗**、[color=gold]、[tag=cyan]、[mark]、`code`、> 引用"))
		{
			string bioText = c.Bio ?? "";
			if (EgoRichText.RenderToolbar(ui, "t0_rt_tb", ref bioText, ref s.ShowBioRichPreview, innerW, accent))
			{
				c.Bio = bioText;
				s.MarkEdited();
			}

			s.BioInputRect = RenderCompactInputField(ui, "t0_bio_in", "富文本源码输入（支持中文 IME 与 BBCode/Markdown 语法）", innerW, height: 34f);

			if (s.ShowBioRichPreview)
			{
				using (ui.Column("t0_rt_prev").Width(innerW).Pad(10f, 12f).Gap(4f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.1f, accent.WithAlpha(0.55f)).Radius(6f))
				{
					ui.Label("t0_rt_ph", "实时富文本渲染预览").Bold().FontSize(11f).Color(CyberTokens.TextMuted);
					string sample = string.IsNullOrWhiteSpace(c.Bio)
						? $"**{c.Name}** [tag=cyan]{ErcCharacterSchemaCatalog.GetCharacterCategory(c.Category).ShortBadge}[/tag] — 点击上方工具栏插入 [color=gold]彩色文本[/color] 或 [mark]重点标注[/mark]"
						: c.Bio;
					EgoRichText.Render(ui, "t0_rt_out", sample, innerW - 24f, out _, baseFontSize: 12.6f, defaultColor: CyberTokens.TextPrimary);
				}
			}
		}
	}

	private static void RenderTab0ColorPickerCard(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		EgoColor current = CharacterProfilePreviewView.ParseSafeHex(c.ColorHex, CyberTokens.CyanBright);

		using (EgoPropertyCard.Begin(ui, "t0_col_card", "代表色 · 2D HSV 调色盘", w, current, "拖拽色盘/彩虹条实时同步 Hex"))
		{
			if (EgoColorWidgets.StudioPicker(ui, "t0_studio_picker", ref current, width: innerW, svHeight: 138f, showAlpha: false))
			{
				c.ColorHex = EgoColorWidgets.ToHexString(current, includeAlpha: false);
				s.MarkEdited();
			}

			s.ColorInputRect = RenderCompactInputField(ui, "t0_col_hex", "Hex 色值 (#RRGGBB · ERA222 实时校验)", innerW, height: 30f);

			// Live Dialogue Nameplate Tint Preview (mirrors RPG Maker Image 13 Window Color!)
			using (ui.Row("t0_col_prev").Width(innerW).Height(38f).Pad(0f, 10f).Gap(8f).Align(EgoAlign.Center)
				.Bg(current.WithAlpha(0.16f)).Border(1.4f, current).Radius(6f))
			{
				using (ui.Div("t0_cp_bar").Size(4f, 20f).Bg(current).Radius(2f)) { }
				ui.Label("t0_cp_nm", $"{(string.IsNullOrWhiteSpace(c.CallName) ? c.Name : c.CallName)}：")
					.Bold().FontSize(12.6f).Color(current).NoWrap();
				ui.Label("t0_cp_say", "「对话名牌与主题高亮预览」").FontSize(12f).Color(CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
			}
		}
	}

	private static void RenderTab0TraitsSummaryTable(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		var rows = BuildSummaryTraitRows(c);

		using (EgoPropertyCard.Begin(ui, "t0_traits_tbl", "当前生效特性汇总 (TRAITS)", w, CyberTokens.LimeBright, "点击条目直达对应分页"))
		{
			int clicked = EgoKeyValueTable.Render(ui, "t0_kv", "类型", "已配置内容", rows.ToArray(), innerW, maxBodyHeight: 214f, minVisibleRows: 6);
			if (clicked >= 0 && clicked < rows.Count)
			{
				string cat = rows[clicked].Category;
				if (cat.Contains("卡牌") || cat.Contains("卡组")) s.ActiveTabIdx = 4;
				else if (cat.Contains("特质")) s.ActiveTabIdx = 2;
				else if (cat.Contains("能力")) s.ActiveTabIdx = 3;
				else if (cat.Contains("相性") || cat.Contains("刻印")) s.ActiveTabIdx = 5;
			}
		}
	}

	// =========================================================================
	// Tab 1: RPG Maker Style 4x2 Parameter Curves + Base Stats Pool
	// =========================================================================

	private static void RenderTab1StatCurves(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;

		using (EgoPropertyCard.Begin(ui, "t1_curves", "参数成长曲线矩阵 (PARAMETER CURVES)", w, CyberTokens.CyanBright, "仿 RPG Maker 职业曲线视图 · 点击切换成长倾向"))
		{
			// Growth Curve Preset Selector
			using (ui.Row("t1_exp_row").Width(innerW).Wrap().Gap(6f).Align(EgoAlign.Center))
			{
				ui.Label("t1_exp_l", "成长曲率：").Bold().FontSize(12f).Color(CyberTokens.TextMuted);
				(string Label, float Exp)[] presets = [("早熟 (0.65)", 0.65f), ("均衡线性 (1.0)", 1.0f), ("大器晚成 (1.55)", 1.55f), ("终局爆发 (2.1)", 2.1f)];
				for (int p = 0; p < presets.Length; p++)
				{
					bool sel = MathF.Abs(s.CurveExponent - presets[p].Exp) < 0.05f;
					if (CyberPrimitives.OvalPillButton(ui, $"t1_ex_{p}", presets[p].Label, 118f, 26f, activeLime: sel, fontSize: 11.4f))
						s.CurveExponent = presets[p].Exp;
				}
			}

			// 4-Column Curve Cards Grid (RPG Maker Image 2 signature!)
			int cols = w >= 780f ? 4 : (w >= 500f ? 2 : 1);
			float cardW = MathF.Max(136f, MathF.Floor((innerW - (cols - 1) * 10f) / cols));
			EgoColor[] palette =
			[
				EgoColor.FromHex("#F97316"), EgoColor.FromHex("#3B82F6"), EgoColor.FromHex("#EC4899"), EgoColor.FromHex("#10B981"),
				EgoColor.FromHex("#C084FC"), EgoColor.FromHex("#06B6D4"), EgoColor.FromHex("#F59E0B"), EgoColor.FromHex("#A3E635"),
			];

			Span<float> samples = stackalloc float[12];
			int idx = 0;

			using (ui.Grid("t1_cgrid", EgoGridTemplate.RepeatFr(cols)).Width(innerW).Gap(10f))
			{
				foreach (var bm in ErcCharacterSchemaCatalog.BaseStats)
				{
					int cur = c.BaseStats.GetValueOrDefault(bm.Key, bm.DefaultValue);
					float norm = Math.Clamp((float)cur / MathF.Max(1f, bm.MaxValue), 0.08f, 1f);
					EgoCurveChart.FillGrowthSamples(samples, norm, s.CurveExponent);
					EgoColor col = palette[idx % palette.Length];
					if (EgoCurveChart.RenderCard(ui, $"t1_cc_{bm.Key}", bm.Name, cur.ToString(), samples, col, cardW, 98f, selected: s.SelectedCurveStatIdx == idx))
						s.SelectedCurveStatIdx = idx;
					idx++;
				}

				// Favor Curve Card
				var favGrade = ErcCharacterSchemaCatalog.EvaluateFavorGrade(c.InitialFavor);
				float favNorm = Math.Clamp((c.InitialFavor + 500f) / 10500f, 0.10f, 1f);
				EgoCurveChart.FillGrowthSamples(samples, favNorm, s.CurveExponent);
				if (EgoCurveChart.RenderCard(ui, "t1_cc_favor", "好感成长", $"{c.InitialFavor} [{favGrade.Rank}]", samples, palette[idx % palette.Length], cardW, 98f, selected: s.SelectedCurveStatIdx == idx))
					s.SelectedCurveStatIdx = idx;
				idx++;

				// Abilities Mean Curve Card
				float ablAvg = ErcCharacterSchemaCatalog.Abilities.Count > 0
					? (float)c.Abilities.Values.Sum() / (ErcCharacterSchemaCatalog.Abilities.Count * 9f)
					: 0.1f;
				EgoCurveChart.FillGrowthSamples(samples, Math.Clamp(ablAvg * 2.5f + 0.15f, 0.12f, 1f), s.CurveExponent);
				EgoCurveChart.RenderCard(ui, "t1_cc_abl", "能力潜力", $"{c.Abilities.Count} 项", samples, palette[idx % palette.Length], cardW, 98f);
			}
		}

		// Precise Numeric Steppers for Base Stats & Favor
		using (EgoPropertyCard.Begin(ui, "t1_steppers", "基础数值池与初始好感度精调 (支持左右拖拽调值)", w, CyberTokens.LimeBright))
		{
			foreach (var bm in ErcCharacterSchemaCatalog.BaseStats)
			{
				int cur = c.BaseStats.GetValueOrDefault(bm.Key, bm.DefaultValue);
				RenderStepperRow(ui, $"t2_bs_{bm.Key}", $"{bm.Name} ({bm.Key})", cur, 0, bm.MaxValue,
					[-500, -100, 100, 500],
					v => { c.BaseStats[bm.Key] = v; s.MarkEdited(); }, innerW);
			}

			var favGrade = ErcCharacterSchemaCatalog.EvaluateFavorGrade(c.InitialFavor);
			RenderStepperRow(ui, "t2_fav", "初始好感度 (favor)", c.InitialFavor, -9999, 999999,
				[-500, -100, 100, 500, 1000],
				v => { c.InitialFavor = v; s.MarkEdited(); }, innerW,
				suffix: v => $"{v}  [{favGrade.Rank}]");
		}
	}

	// =========================================================================
	// Tab 2: 5-Category Talents + Live Active Traits Table
	// =========================================================================

	private static void RenderTab2TalentsMatrix(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;

		using (EgoPropertyCard.Begin(ui, "t2_tals", "特质归类矩阵 (TALENTS · 布尔 / 分级 / 枚举)", w, CyberTokens.LimeBright, "默认常态值在保存 .erc 时自动省略"))
		{
			using (ui.Row("t2_tcats").Width(innerW).Wrap().Gap(7f))
			{
				foreach (var tc in ErcCharacterSchemaCatalog.TalentCategories)
				{
					if (CyberPrimitives.OvalPillButton(
						ui, $"t2_tc_{tc.Key}", tc.Label, 126f, 30f,
						activeLime: s.ActiveTalentCategory == tc.Key, fontSize: 12f))
					{
						s.ActiveTalentCategory = tc.Key;
					}
				}
			}

			var catMeta = ErcCharacterSchemaCatalog.TalentCategories.FirstOrDefault(x => x.Key == s.ActiveTalentCategory)
				?? ErcCharacterSchemaCatalog.TalentCategories[0];
			ui.Label("t2_tdesc", $"{catMeta.Label} — {catMeta.Description}")
				.Width(innerW).FontSize(11.8f).Color(CyberTokens.TextMuted);

			foreach (var tm in ErcCharacterSchemaCatalog.Talents.Where(t => t.CategoryKey == catMeta.Key))
			{
				RenderSingleTalentEditorRow(ui, s, c, tm, innerW);
			}
		}
	}

	private static void RenderSingleTalentEditorRow(
		EgoUi ui, CharacterEditorState s, ErcCharacterRecord c, ErcCharacterSchemaCatalog.TalentMeta tm, float w)
	{
		using (ui.Row($"tal_r_{tm.Key}").Width(w).Shrink(0f).Pad(8f, 12f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			using (ui.Column($"tal_l_{tm.Key}").Grow(1f).Gap(2f))
			{
				ui.Label($"tal_n_{tm.Key}", $"{tm.Name}  ({tm.Key})").Bold().FontSize(12.8f).Color(CyberTokens.TextPrimary);
				ui.Label($"tal_d_{tm.Key}", tm.Description).Width(MathF.Max(140f, w - 280f)).FontSize(11.2f).Color(CyberTokens.TextMuted);
			}

			if (tm.Kind == EraTalentKind.Bool)
			{
				bool on = c.BoolTalents.Contains(tm.Key);
				if (CyberPrimitives.OvalPillButton(ui, $"tal_b_{tm.Key}", on ? "已持有" : "未持有", 92f, 28f, activeLime: on, fontSize: 11.8f, icon: on ? CyberIcon.Check : CyberIcon.None))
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

				using (ui.Row($"tal_g_{tm.Key}").Gap(5f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CompactIconButton(ui, $"tal_gm_{tm.Key}", CyberIcon.ChevronLeft, 26f, 26f, borderColor: CyberTokens.SilverBorder, iconSize: 14f, enabled: val > tm.Min))
					{
						SetGradedTalent(c, tm, val - 1);
						s.MarkEdited();
					}

					using (ui.Row($"tal_gv_{tm.Key}").Size(118f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(isDef ? CyberTokens.BgVoid : CyberTokens.LimeSelectedTint)
						.Border(1f, isDef ? CyberTokens.SilverBorderDim : CyberTokens.LimeBright).Radius(4f))
					{
						ui.Label($"tal_gvt_{tm.Key}", $"{lbl} ({val})").Bold().FontSize(11.4f)
							.Color(isDef ? CyberTokens.TextMuted : CyberTokens.LimeBright);
					}

					if (CyberPrimitives.CompactIconButton(ui, $"tal_gp_{tm.Key}", CyberIcon.ChevronRight, 26f, 26f, borderColor: CyberTokens.SilverBorder, iconSize: 14f, enabled: val < tm.Max))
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
						if (CyberPrimitives.OvalPillButton(ui, $"tal_eo_{tm.Key}_{opt}", lbl, 78f, 26f, activeLime: cur == opt, fontSize: 11f))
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
		if (clamped == tm.DefaultInt) c.GradedTalents.Remove(tm.Key);
		else c.GradedTalents[tm.Key] = clamped;
	}

	// =========================================================================
	// Tab 3: Abilities (0..9) + Live Multi-Axis Radar Chart
	// =========================================================================

	private static void RenderTab3AbilitiesAndRadar(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		EgoColor charCol = CharacterProfilePreviewView.ParseSafeHex(c.ColorHex, CyberTokens.CyanBright);

		// Top Radar Overview Card
		var axes = new List<EgoRadarChart.AxisItem>();
		foreach (var grp in ErcCharacterSchemaCatalog.AbilityGroups)
		{
			var grpAb = ErcCharacterSchemaCatalog.Abilities.Where(a => a.GroupKey == grp.Key).ToList();
			float avg = grpAb.Count > 0 ? (float)grpAb.Average(a => Math.Clamp(c.Abilities.GetValueOrDefault(a.Key, 0), 0, 9)) / 9f : 0f;
			axes.Add(new EgoRadarChart.AxisItem(grp.Label.Length > 4 ? grp.Label[..4] : grp.Label, Math.Clamp(avg, 0.08f, 1f)));
		}
		// Pad to at least 5 axes with individual top abilities if fewer than 3 groups
		if (axes.Count < 5)
		{
			foreach (var ab in ErcCharacterSchemaCatalog.Abilities.Take(6 - axes.Count))
				axes.Add(new EgoRadarChart.AxisItem(ab.Name, Math.Clamp(c.Abilities.GetValueOrDefault(ab.Key, 0) / 9f, 0.08f, 1f)));
		}

		using (EgoPropertyCard.Begin(ui, "t3_radar_card", "能力维度雷达总览 (ABILITY RADAR)", w, charCol))
		{
			using (ui.Row("t3_rad_row").Width(innerW).Gap(16f).Align(EgoAlign.Center))
			{
				EgoRadarChart.Render(ui, "t3_radar", axes.ToArray(), charCol, size: 196f);

				using (ui.Column("t3_rad_meta").Grow(1f).Gap(6f))
				{
					int activeCnt = c.Abilities.Count(kv => kv.Value > 0);
					int totalPts = c.Abilities.Values.Sum();
					ui.Label("t3_rm1", $"非零能力项：{activeCnt} / {ErcCharacterSchemaCatalog.Abilities.Count}").Bold().FontSize(13.5f).Color(CyberTokens.TextPrimary);
					ui.Label("t3_rm2", $"能力总评级点：{totalPts} pt").Bold().FontSize(13f).Color(charCol);
					ui.Label("t3_rm3", "点击下方 1~9 分段格或 −/+ 按钮实时调整能力等级，雷达图同步响应。").FontSize(11.8f).Color(CyberTokens.TextMuted);
				}
			}
		}

		foreach (var grp in ErcCharacterSchemaCatalog.AbilityGroups)
		{
			EgoColor gCol = CharacterProfilePreviewView.ParseSafeHex(grp.AccentHex, CyberTokens.CyanBright);
			using (EgoPropertyCard.Begin(ui, $"t3_grp_{grp.Key}", $"【{grp.Label}】", w, gCol, grp.Description, gap: 7f))
			{
				foreach (var ab in ErcCharacterSchemaCatalog.Abilities.Where(a => a.GroupKey == grp.Key))
				{
					int lv = Math.Clamp(c.Abilities.GetValueOrDefault(ab.Key, 0), 0, 9);
					var badge = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
					EgoColor bCol = CharacterProfilePreviewView.ParseSafeHex(badge.ColorHex, CyberTokens.TextMuted);

					using (ui.Row($"t3_ab_{ab.Key}").Width(innerW).Height(40f).Pad(4f, 10f).Gap(10f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, lv > 0 ? bCol : CyberTokens.SilverBorderDim).Radius(5f))
					{
						using (ui.Column($"t3_abl_{ab.Key}").Grow(1f).Gap(1f))
						{
							ui.Label($"t3_abn_{ab.Key}", $"{ab.Name} ({ab.Key})").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
							ui.Label($"t3_abd_{ab.Key}", ab.Description).FontSize(10.8f).Color(CyberTokens.TextMuted);
						}

						using (ui.Row($"t3_abr_{ab.Key}").Gap(4f).Align(EgoAlign.Center))
						{
							if (CyberPrimitives.CompactIconButton(ui, $"t3_m_{ab.Key}", CyberIcon.Minus, 24f, 24f, borderColor: CyberTokens.SilverBorder, iconSize: 13f, enabled: lv > 0))
							{
								SetAbilityLevel(c, ab.Key, lv - 1);
								s.MarkEdited();
							}

							for (int seg = 1; seg <= 9; seg++)
							{
								bool lit = seg <= lv;
								using var segBtn = ui.Div($"t3_sg_{ab.Key}_{seg}").Size(14f, 19f)
									.Bg(lit ? bCol : EgoColor.FromRgba(20, 28, 42, 220))
									.Border(1f, lit ? EgoColor.White : CyberTokens.SilverBorderDim).Radius(2f)
									.Interactive();
								if (segBtn.Clicked())
								{
									SetAbilityLevel(c, ab.Key, lv == seg ? 0 : seg);
									s.MarkEdited();
								}
							}

							if (CyberPrimitives.CompactIconButton(ui, $"t3_p_{ab.Key}", CyberIcon.Plus, 24f, 24f, borderColor: CyberTokens.SilverBorder, iconSize: 13f, enabled: lv < 9))
							{
								SetAbilityLevel(c, ab.Key, lv + 1);
								s.MarkEdited();
							}

							using (ui.Row($"t3_bdg_{ab.Key}").Size(52f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(bCol.WithAlpha(0.16f)).Border(1.1f, bCol).Radius(4f))
							{
								ui.Label($"t3_bdt_{ab.Key}", $"{badge.Rank} ({lv})").Bold().FontSize(11.2f).Color(bCol);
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
	// Tab 4: OCG Cards & Duel Decks
	// =========================================================================

	private static void RenderTab4CardsAndDecks(EgoUi ui, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;
		float innerW = w - 28f;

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

		using (EgoPropertyCard.Begin(ui, "t1_bound", $"已关联卡片 (共 {c.CardCodes.Count} 张 · 首张为主代表卡)", w, CyberTokens.Gold))
		{
			if (c.CardCodes.Count == 0)
			{
				ui.Label("t1_b_empty", "暂未绑定卡片。在下方检索并点击「+ 绑定」即可关联本体或异画卡号。")
					.Width(innerW).FontSize(12f).Color(CyberTokens.TextMuted);
			}
			else
			{
				using (ui.Column("t1_blist").Width(innerW).Gap(6f))
				{
					for (int i = 0; i < c.CardCodes.Count; i++)
					{
						int code = c.CardCodes[i];
						NamedCard? nc = cb.LookupCard(code);
						ulong tex = cb.ResolveCardArt(code).TexId;
						using (ui.Key(i))
						using (ui.Row($"t1_bc_{code}").Width(innerW).Height(44f).Pad(4f, 10f).Gap(10f)
							.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1f, i == 0 ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim).Radius(5f))
						{
							using (ui.Row($"t1_bcl_{code}").Gap(10f).Align(EgoAlign.Center))
							{
								using (ui.Div($"t1_bca_{code}").Size(32f, 32f).Bg(CyberTokens.BgVoid).Radius(4f).Overflow(EgoOverflow.Hidden))
								{
									if (tex != 0UL) ui.Image($"t1_bci_{code}", tex).Size(32f, 32f);
								}
								string badge = i == 0 ? "★ 主代表卡  " : "";
								ui.Label($"t1_bcn_{code}", $"{badge}{nc?.Name ?? "未知/外置卡"}  (#{code})")
									.Bold().FontSize(12.6f).Color(i == 0 ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
							}

							using (ui.Row($"t1_bcr_{code}").Gap(6f).Align(EgoAlign.Center))
							{
								if (i > 0 && CyberPrimitives.OvalPillButton(ui, $"t1_top_{code}", "设为主卡", 74f, 25f, borderOverride: CyberTokens.Lime, fontSize: 11f))
								{
									c.CardCodes.RemoveAt(i);
									c.CardCodes.Insert(0, code);
									s.MarkEdited();
									break;
								}
								if (CyberPrimitives.OvalPillButton(ui, $"t1_rm_{code}", "移除", 54f, 25f, borderOverride: CyberTokens.Danger, fontSize: 11f))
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

		using (EgoPropertyCard.Begin(ui, "t1_search_card", "卡库检索与一键绑定", w, CyberTokens.CyanBright))
		{
			s.CardSearchRect = RenderCompactInputField(ui, "t1_cs", "搜索卡名关键词或卡密 ID", innerW);

			int showCnt = Math.Min(24, s.CardSearchHits.Count);
			using (ui.Grid("t1_hits_grid", EgoGridTemplate.RepeatFr(w >= 660f ? 2 : 1)).Width(innerW).Gap(6f))
			{
				for (int i = 0; i < showCnt; i++)
				{
					var hit = s.CardSearchHits[i];
					bool already = c.CardCodes.Contains(hit.Code);
					ulong tex = cb.ResolveCardArt(hit.Code).TexId;

					using (ui.Key(i))
					using (ui.Row($"t1_h_{hit.Code}").Height(40f).Pad(4f, 8f).Gap(8f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, already ? CyberTokens.Lime : CyberTokens.SilverBorderDim).Radius(5f))
					{
						using (ui.Row($"t1_hl_{hit.Code}").Gap(8f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
						{
							using (ui.Div($"t1_ha_{hit.Code}").Size(28f, 28f).Shrink(0f).Bg(CyberTokens.BgVoid).Radius(4f).Overflow(EgoOverflow.Hidden))
							{
								if (tex != 0UL) ui.Image($"t1_hai_{hit.Code}", tex).Size(28f, 28f);
							}
							ui.Label($"t1_hn_{hit.Code}", $"{hit.Card.Name} ({hit.Code})").FontSize(12f).Color(CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
						}

						if (CyberPrimitives.OvalPillButton(ui, $"t1_hb_{hit.Code}", already ? "✓ 已绑" : "+ 绑定", 64f, 25f, activeLime: already, fontSize: 11f))
						{
							if (already) c.CardCodes.Remove(hit.Code);
							else c.CardCodes.Add(hit.Code);
							s.MarkEdited();
						}
					}
				}
			}
		}

		using (EgoPropertyCard.Begin(ui, "t1_decks", "出战卡组配置 (deck / decks)", w, CyberTokens.LimeBright))
		{
			if (CyberPrimitives.SettingValueCard(
				ui, "t1_pdeck", "默认主战卡组 (deck)",
				string.IsNullOrWhiteSpace(c.PrimaryDeck) ? "自动按角色 Key 发现" : c.PrimaryDeck,
				"点击从当前已加载的玩家/AI 卡组列表中选择", innerW))
			{
				s.PickingExtraDeck = false;
				s.DeckModalScroll.ResetScroll();
				s.ShowDeckPickerModal = true;
			}

			using (ui.Row("t1_exd_hdr").Width(innerW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("t1_exd_l", $"备用/进阶卡组 ({c.ExtraDecks.Count} 套)").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
				if (CyberPrimitives.OvalPillButton(ui, "t1_add_exd", "+ 添加备用卡组", 118f, 26f, borderOverride: CyberTokens.CyanBright, fontSize: 11.4f))
				{
					s.PickingExtraDeck = true;
					s.DeckModalScroll.ResetScroll();
					s.ShowDeckPickerModal = true;
				}
			}

			if (c.ExtraDecks.Count > 0)
			{
				using (ui.Row("t1_exd_chips").Width(innerW).Wrap().Gap(6f))
				{
					for (int i = 0; i < c.ExtraDecks.Count; i++)
					{
						string dk = c.ExtraDecks[i];
						if (CyberPrimitives.OvalPillButton(ui, $"t1_exd_{i}", $"{dk}  ✕", 160f, 26f, borderOverride: CyberTokens.Gold, fontSize: 11.2f))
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
	// Tab 5: Marks, Experience Counters, Relations Table & Tags
	// =========================================================================

	private static void RenderTab5RelationsAndHistory(EgoUi ui, CharacterEditorState s, float w)
	{
		var c = s.Draft;
		float innerW = w - 28f;

		using (EgoPropertyCard.Begin(ui, "t4_marks", "刻印阶位 (MARK · 0–3 阶)", w, CyberTokens.Gold))
		{
			foreach (var mk in ErcCharacterSchemaCatalog.Marks)
			{
				int cur = Math.Clamp(c.Marks.GetValueOrDefault(mk.Key, 0), 0, 3);
				using (ui.Row($"t4_mk_{mk.Key}").Width(innerW).Height(36f).Pad(4f, 10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					ui.Label($"t4_mkn_{mk.Key}", $"{mk.Name} ({mk.Key})").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
					using (ui.Row($"t4_mkr_{mk.Key}").Gap(5f).Align(EgoAlign.Center))
					{
						for (int lv = 0; lv <= 3; lv++)
						{
							string lbl = lv == 0 ? "无(0)" : new string('★', lv);
							if (CyberPrimitives.OvalPillButton(ui, $"t4_mkv_{mk.Key}_{lv}", lbl, 62f, 25f, activeLime: cur == lv, fontSize: 11.2f))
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

		using (EgoPropertyCard.Begin(ui, "t4_exps", "初始经验计数 (EXP)", w, CyberTokens.CyanBright))
		{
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
					}, innerW);
			}
		}

		using (EgoPropertyCard.Begin(ui, "t4_rels", "角色间相性百分比 (RELATIONS · 默认 100%)", w, CyberTokens.Mint))
		{
			var otherChars = s.Roster.Where(r => !string.Equals(r.Key, c.Key, StringComparison.Ordinal)).Take(8).ToList();
			if (otherChars.Count > 0)
			{
				using (ui.Row("t4_rq_picks").Width(innerW).Wrap().Gap(5f).Align(EgoAlign.Center))
				{
					ui.Label("t4_rql", "快捷添加：").FontSize(11.6f).Color(CyberTokens.TextMuted);
					foreach (var oc in otherChars)
					{
						if (CyberPrimitives.OvalPillButton(ui, $"t4_rqp_{oc.Key}", $"{oc.Name}", 104f, 24f, fontSize: 11f))
						{
							c.Relations[oc.Key] = 140;
							s.MarkEdited();
						}
					}
				}
			}

			using (ui.Row("t4_nr_row").Width(innerW).Gap(8f).Align(EgoAlign.End))
			{
				s.NewRelationKeyRect = RenderCompactInputField(ui, "t4_nr_k", "目标角色 Key", MathF.Max(140f, innerW - 260f));
				int relPct = s.NewRelationPercent;
				if (EgoNumericStepper.Render(ui, "t4_nr_p", "相性值", ref relPct, 10, 500, 10, 50, 130f, suffix: "%", accentOverride: CyberTokens.Mint))
					s.NewRelationPercent = relPct;
				if (CyberPrimitives.ChamferSlashButton(ui, "t4_nr_btn", "+ 添加", 104f, 30f, primary: true, fontSize: 12f) &&
					!string.IsNullOrWhiteSpace(s.NewRelationTargetKey))
				{
					c.Relations[s.NewRelationTargetKey.Trim()] = s.NewRelationPercent;
					s.NewRelationTargetKey = "";
					s.MarkEdited();
				}
			}

			foreach (var (rk, rv) in c.Relations.ToList())
			{
				using (ui.Row($"t4_ri_{rk}").Width(innerW).Height(32f).Pad(0f, 10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
				{
					ui.Label($"t4_ril_{rk}", $"目标：{rk}   →   相性 {rv}%").Bold().FontSize(12.2f).Color(CyberTokens.LimeBright);
					if (CyberPrimitives.OvalPillButton(ui, $"t4_rirm_{rk}", "移除", 56f, 23f, borderOverride: CyberTokens.Danger, fontSize: 10.8f))
					{
						c.Relations.Remove(rk);
						s.MarkEdited();
					}
				}
			}
		}

		using (EgoPropertyCard.Begin(ui, "t4_tags", "事件与检索标签 (TAGS)", w, CyberTokens.Violet))
		{
			using (ui.Row("t4_tg_add").Width(innerW).Gap(8f).Align(EgoAlign.Center))
			{
				using (var slot = ui.Div("t4_tg_slot").Grow(1f).Height(30f)
					.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					s.NewTagRect = ui.GetLastRect(ui.Arena.Get(slot.NodeIndex).Id);
				}
				if (CyberPrimitives.OvalPillButton(ui, "t4_tg_btn", "+ 添加标签", 100f, 30f, borderOverride: CyberTokens.Violet, fontSize: 11.6f) &&
					!string.IsNullOrWhiteSpace(s.NewTagText))
				{
					string tg = s.NewTagText.Trim();
					if (!c.Tags.Contains(tg)) c.Tags.Add(tg);
					s.NewTagText = "";
					s.MarkEdited();
				}
			}

			if (c.Tags.Count > 0)
			{
				using (ui.Row("t4_tg_list").Width(innerW).Wrap().Gap(6f))
				{
					for (int i = 0; i < c.Tags.Count; i++)
					{
						string tg = c.Tags[i];
						if (CyberPrimitives.OvalPillButton(ui, $"t4_tgi_{i}", $"#{tg}  ✕", 112f, 25f, borderOverride: CyberTokens.Violet, fontSize: 11.2f))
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
	// Tab 6: Large Checkerboard Visual Stage + Expressions + Daily Schedule
	// =========================================================================

	private static void RenderTab6VisualsAndSchedule(EgoUi ui, CharacterEditorState s, float w, in Callbacks cb)
	{
		var c = s.Draft;
		float innerW = w - 28f;
		ulong cardTex = c.PrimaryCardCode > 0 ? cb.ResolveCardArt(c.PrimaryCardCode).TexId : 0UL;
		bool hasSpine = s.SpinePreviewInstance is not null;

		using (EgoPropertyCard.Begin(ui, "t6_stage", "角色美术资源与动态 Spine 预览台", w, CyberTokens.CyanBright))
		{
			float boxW = Math.Clamp((innerW - 24f) / 3f, 120f, 220f);
			ulong activeExprTex = s.ResolveActivePortraitTextureId();
			using (ui.Row("t6_boxes").Width(innerW).Gap(12f).Align(EgoAlign.Start))
			{
				if (EgoAssetPreviewSlot.Render(ui, "t6_av", "头像 (Avatar)", s.CustomAvatarTexId != 0UL ? s.CustomAvatarTexId : cardTex, boxW, boxW, "☺", string.IsNullOrEmpty(c.AvatarPath) ? "点击选择" : "自定义头像", CyberTokens.CyanBright))
					cb.OnPickImageFile("avatar");
				if (EgoAssetPreviewSlot.Render(ui, "t6_pt", $"当前表情 ({s.ActivePreviewExpression})", activeExprTex, boxW, boxW, "◈", c.ExpressionPortraits.ContainsKey(s.ActivePreviewExpression) ? $"已绑定:{s.ActivePreviewExpression}" : (string.IsNullOrEmpty(c.PortraitPath) ? "点击选择" : "默认立绘"), CyberTokens.Mint))
					cb.OnPickImageFile($"expr:{s.ActivePreviewExpression}");
				EgoAssetPreviewSlot.Render(ui, "t6_sp", "Spine 动态立绘", 0UL, boxW, boxW, "✦", hasSpine ? $"LIVE · {s.SpinePreviewInstance!.CurrentAnimation}" : "无 Spine 关联", hasSpine ? CyberTokens.LimeBright : CyberTokens.Gold, hasSpine ? s.SpinePreviewDrawer : null);
			}
		}

		using (EgoPropertyCard.Begin(ui, "t6_expr", "表情差分白名单与独立表情图片绑定 (expr_portraits)", w, CyberTokens.LimeBright,
			"先勾选启用的表情，再为每个表情单独绑定立绘（自动存为相对路径；剧情播放与档案卡按表情自动切图）"))
		{
			using (ui.Row("t6_ex_row").Width(innerW).Wrap().Gap(6f))
			{
				foreach (string expr in ErcCharacterSchemaCatalog.StandardExpressions)
				{
					bool has = c.Expressions.Contains(expr);
					if (CyberPrimitives.OvalPillButton(ui, $"t5_ex_{expr}", expr, 88f, 27f, activeLime: has, fontSize: 11.4f))
					{
						if (has) c.Expressions.Remove(expr);
						else c.Expressions.Add(expr);
						s.MarkEdited();
					}
				}
			}

			// Visual Per-Expression Portrait Slot Cards
			var activeExprs = c.Expressions.Count > 0
				? c.Expressions
				: ErcCharacterSchemaCatalog.StandardExpressions.Take(6).ToList();

			int gridCols = innerW >= 620f ? 4 : (innerW >= 420f ? 3 : 2);
			float slotCardW = MathF.Max(118f, (innerW - (gridCols - 1) * 8f) / gridCols);
			using (ui.Grid("t6_ep_grid", EgoGridTemplate.RepeatFr(gridCols)).Width(innerW).Gap(8f))
			{
				foreach (string expr in activeExprs)
				{
					bool isActivePrev = string.Equals(s.ActivePreviewExpression, expr, StringComparison.OrdinalIgnoreCase);
					bool hasBound = c.ExpressionPortraits.TryGetValue(expr, out string? relPath) && !string.IsNullOrWhiteSpace(relPath);
					ulong exTex = s.ExpressionPortraitTexIds.GetValueOrDefault(expr, 0UL);

					using (ui.Key(expr))
					using (var card = ui.Column("__epc").Width(slotCardW).Pad(8f).Gap(5f).Align(EgoAlign.Center)
						.Bg(isActivePrev ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
						.Border(isActivePrev ? 1.5f : 1f, isActivePrev ? CyberTokens.LimeBright : (hasBound ? CyberTokens.Mint : CyberTokens.SilverBorderDim))
						.Radius(6f).Interactive())
					{
						float thumbW = slotCardW - 18f;
						float thumbH = MathF.Min(92f, thumbW * 0.85f);
						if (EgoAssetPreviewSlot.Render(
							ui, "__epth", expr, exTex != 0UL ? exTex : s.CustomPortraitTexId,
							thumbW, thumbH,
							emptyGlyph: "☺",
							badgeText: hasBound ? "专属图" : "继承默认",
							accentOverride: hasBound ? CyberTokens.LimeBright : CyberTokens.CyanHairline))
						{
							s.ActivePreviewExpression = expr;
						}

						string pathLbl = hasBound ? relPath! : "未单独绑定图片";
						ui.Label("__epp", pathLbl).Width(thumbW).FontSize(10f)
							.Color(hasBound ? CyberTokens.Mint : CyberTokens.TextMuted).Ellipsis().MaxLines(1);

						using (ui.Row("__epb").Width(thumbW).Gap(4f).Justify(EgoJustify.SpaceBetween))
						{
							if (CyberPrimitives.OvalPillButton(ui, "__ep_pk", "选图", hasBound ? thumbW * 0.56f : thumbW, 24f,
								borderOverride: CyberTokens.CyanBright, fontSize: 10.6f))
							{
								s.ActivePreviewExpression = expr;
								cb.OnPickImageFile($"expr:{expr}");
							}
							if (hasBound && CyberPrimitives.OvalPillButton(ui, "__ep_cl", "清除", thumbW * 0.38f, 24f,
								borderOverride: CyberTokens.Danger, fontSize: 10.4f))
							{
								cb.OnClearImageFile($"expr:{expr}");
							}
						}

						if (card.Clicked())
							s.ActivePreviewExpression = expr;
					}
				}
			}
		}

		using (EgoPropertyCard.Begin(ui, "t6_sched", "每日作息日程 (SCHEDULE)", w, CyberTokens.Gold))
		{
			using (ui.Grid("t5_sched", EgoGridTemplate.RepeatFr(w >= 640f ? 2 : 1)).Width(innerW).Gap(8f))
			{
				float cellW = w >= 640f ? (innerW - 8f) * 0.5f : innerW;
				foreach (var (sk, slbl, _) in ErcCharacterSchemaCatalog.ScheduleSlots)
					s.ScheduleInputRects[sk] = RenderCompactInputField(ui, $"t5_sc_{sk}", slbl, cellW);
			}
		}
	}

	// =========================================================================
	// Dedicated Workspace Mode 2: Syntax-Highlighted .erc Source & Diagnostics
	// =========================================================================

	private static void RenderDedicatedErcSourceWorkspace(
		EgoUi ui, EgoGuiCanvasHost host, CharacterEditorState s, float width, float height, in Callbacks cb)
	{
		int errCnt = s.Diagnostics.Count(static d => d.IsError);
		EgoColor diagCol = errCnt == 0 ? CyberTokens.LimeBright : CyberTokens.Danger;
		bool split = width >= 780f;
		float diagW = split ? 280f : width;
		float codeW = split ? MathF.Max(360f, width - diagW - 10f) : width;

		using (ui.Row("erc_ws_row").Size(width, height).Gap(10f))
		{
			// Left: Full-height Syntax-Highlighted .erc Code Viewer
			using (ui.Column("erc_code_panel").Size(codeW, height).Pad(12f).Gap(8f)
				.Bg(EgoColor.FromRgba(6, 10, 18, 248)).Border(1.2f, CyberTokens.CyanRule).Radius(7f))
			{
				using (ui.Row("erc_chdr").Width(codeW - 24f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("erc_cttl", $"实时生成源码 · {s.Draft.Key}.erc").Bold().FontSize(14f).Color(CyberTokens.CyanBright);
					using (ui.Row("erc_cbtns").Gap(6f))
					{
						if (CyberPrimitives.OvalPillButton(ui, "t5_exp_schema", "导出 chara_talents.erc", 156f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.2f))
							cb.OnExportTalentSchema();
						if (CyberPrimitives.OvalPillButton(ui, "t5_cp_erc", "复制源码", 84f, 28f, borderOverride: CyberTokens.Lime, fontSize: 11.2f))
						{
							if (!Engine.IsEditorHint())
								DisplayServer.ClipboardSet(s.LiveErcSource);
							s.ShowToast("✓ 已复制完整 .erc 源码到剪贴板");
						}
					}
				}

				using (ui.Div("erc_csep").Width(codeW - 24f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

				float scrH = MathF.Max(160f, height - 66f);
				EgoClampedScroll.Render(
					ui, host, "t5_erc_scr", s.ErcSourceScroll, codeW - 24f, scrH,
					(u, cw) => EgoCodeViewer.RenderLines(u, "erc_hl_lines", s.LiveErcSource, MathF.Max(200f, cw - 8f)),
					wheelStepPx: 52f,
					acceptUnconsumedGlobalWheel: true,
					allowScroll: !s.HasModalOpen);
			}

			// Right: Live EraCompiler Diagnostics Rail
			if (split)
			{
				using (ui.Column("erc_diag_panel").Size(diagW, height).Pad(12f).Gap(8f)
					.Bg(CyberTokens.BgSettingCard).Border(1.3f, diagCol).Radius(7f))
				{
					ui.Label("erc_dhdr", "EraCompiler 静态校验").Bold().FontSize(14f).Color(diagCol);
					using (ui.Row("erc_dbadge").Width(diagW - 24f).Height(34f).Pad(0f, 10f).Align(EgoAlign.Center)
						.Bg(errCnt == 0 ? CyberTokens.LimeSelectedTint : CyberTokens.DangerBg)
						.Border(1f, diagCol).Radius(5f))
					{
						ui.Label("erc_dbt", errCnt == 0 ? $"✓ 通过 · 0 错误 / {s.Diagnostics.Count} 提示" : $"✖ 发现 {errCnt} 处语法/类型错误")
							.Bold().FontSize(12f).Color(diagCol);
					}

					if (s.Diagnostics.Count == 0)
					{
						ui.Label("erc_dok", "当前角色定义完全符合 .erc 规范与 ERA206/ERA222 约束，可直接保存。").Width(diagW - 24f).FontSize(12f).Color(CyberTokens.TextMuted);
					}
					else
					{
						foreach (var d in s.Diagnostics.Take(12))
						{
							EgoColor dc = d.IsError ? CyberTokens.Danger : CyberTokens.Gold;
							using (ui.Column($"erc_d_{d.Code}_{d.Line}").Width(diagW - 24f).Pad(6f, 8f).Gap(2f)
								.Bg(CyberTokens.BgBlackBtn).Border(1f, dc.WithAlpha(0.75f)).Radius(4f))
							{
								ui.Label($"erc_dh_{d.Code}_{d.Line}", $"[{d.Code}] 第 {d.Line} 行").Bold().FontSize(11.4f).Color(dc);
								ui.Label($"erc_dm_{d.Code}_{d.Line}", d.Message).Width(diagW - 40f).FontSize(11.4f).Color(CyberTokens.TextPrimary);
							}
						}
					}
				}
			}
		}
	}

	// =========================================================================
	// 5. Bottom Studio Status Bar (WebGAL Terre Style)
	// =========================================================================

	private static void RenderBottomStatusBar(
		EgoUi ui, CharacterEditorState s, float vpW, float padL, float padR, float topY, float height)
	{
		int errCnt = s.Diagnostics.Count(static d => d.IsError);
		EgoColor diagCol = errCnt == 0 ? CyberTokens.LimeBright : CyberTokens.Danger;
		int lineCnt = string.IsNullOrEmpty(s.LiveErcSource) ? 0 : s.LiveErcSource.Count(c => c == '\n') + 1;
		int activeTraits = s.Draft.BoolTalents.Count + s.Draft.GradedTalents.Count + s.Draft.EnumTalents.Count;

		using (ui.Row("ched_sbar")
			.Position(EgoPosition.Absolute).Inset(topY, 0f).Size(vpW, height)
			.Pad(0f, padL).Gap(14f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgHeaderBar).Border(1f, CyberTokens.CyanHairline))
		{
			using (ui.Row("ched_sbl").Gap(12f).Align(EgoAlign.Center))
			{
				using var diagChip = ui.Row("ched_sb_diag").Height(20f).Pad(0f, 8f).Align(EgoAlign.Center)
					.Bg(diagCol.WithAlpha(0.16f)).Border(1f, diagCol).Radius(3f).Interactive();
				ui.Label("ched_sb_dt", errCnt == 0 ? "✓ EraCompiler 0 错误" : $"✖ {errCnt} 处错误").Bold().FontSize(10.8f).Color(diagCol);
				if (diagChip.Clicked())
					s.WorkspaceMode = 2;

				ui.Label("ched_sb_st", $"角色数 {s.Roster.Count}  ·  关联卡 {s.Draft.CardCodes.Count}  ·  特质 {activeTraits}  ·  .erc {lineCnt} 行")
					.FontSize(11f).Color(CyberTokens.TextMuted);
			}

			ui.Label("ched_sbr", "Ctrl+S 保存  ·  F5 静态校验  ·  Esc 返回").FontSize(10.8f).Color(CyberTokens.TextMuted);
		}
	}

	// =========================================================================
	// Helpers
	// =========================================================================

	private static List<EgoKeyValueTable.RowItem> BuildSummaryTraitRows(ErcCharacterRecord c)
	{
		var rows = new List<EgoKeyValueTable.RowItem>();
		rows.Add(new("角色大类", $"{ErcCharacterSchemaCatalog.GetCharacterCategory(c.Category).Label} ({c.Category})", CyberTokens.CyanBright));
		rows.Add(new("性别体系", $"{c.Gender.ToDisplayName()} · {(c.SyncMonsterGender ? "同步至怪兽卡" : "仅角色本体")}", CyberTokens.LimeBright));
		rows.Add(new("关联卡片", c.CardCodes.Count > 0 ? $"共 {c.CardCodes.Count} 张 (主卡 #{c.PrimaryCardCode})" : "未绑定", CyberTokens.Gold));
		rows.Add(new("主战卡组", string.IsNullOrWhiteSpace(c.PrimaryDeck) ? "自动按 Key 发现" : c.PrimaryDeck, CyberTokens.Mint));

		foreach (string bt in c.BoolTalents.Take(3))
		{
			var tm = ErcCharacterSchemaCatalog.Talents.FirstOrDefault(t => t.Key == bt);
			rows.Add(new("持有特质", tm is not null ? tm.Name : bt, CyberTokens.LimeBright));
		}
		foreach (var (gk, gv) in c.GradedTalents.Take(3))
		{
			var tm = ErcCharacterSchemaCatalog.Talents.FirstOrDefault(t => t.Key == gk);
			rows.Add(new("分级特质", tm is not null ? $"{tm.Name}: {ErcCharacterSchemaCatalog.FormatTalentValueLabel(tm, gv)}" : $"{gk}={gv}", CyberTokens.CyanBright));
		}
		foreach (var (ak, av) in c.Abilities.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Take(3))
		{
			var ab = ErcCharacterSchemaCatalog.Abilities.FirstOrDefault(a => a.Key == ak);
			var grade = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(av);
			rows.Add(new("核心能力", $"{ab?.Name ?? ak} · {grade.Rank} ({av})", CyberTokens.Gold));
		}
		if (c.Relations.Count > 0)
			rows.Add(new("角色相性", $"已配置 {c.Relations.Count} 条关系", CyberTokens.Mint));

		return rows;
	}

	private static EgoRect RenderCompactInputField(EgoUi ui, string id, string label, float width, float height = 30f)
	{
		EgoRect captured = default;
		using (ui.Column(id).Width(width).Gap(3f).Shrink(0f))
		{
			ui.Label($"{id}_l", label).Bold().FontSize(11.4f).Color(CyberTokens.TextMuted).NoWrap();
			using (var slot = ui.Div($"{id}_slot").Width(width).Height(height)
				.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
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
			ui.Label($"{id}_l", label).Bold().FontSize(12.2f).Color(CyberTokens.TextPrimary);

			using (ui.Row($"{id}_r").Gap(4f).Align(EgoAlign.Center))
			{
				for (int i = 0; i < deltas.Length; i++)
				{
					int d = deltas[i];
					if (d > 0 && i == deltas.Length / 2)
					{
						string txt = suffix is not null ? suffix(value) : value.ToString();
						using (ui.Row($"{id}_val").Size(96f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgVoid).Border(1f, CyberTokens.CyanHairline).Radius(4f))
						{
							ui.Label($"{id}_vt", txt).Bold().FontSize(12f).Color(CyberTokens.CyanBright);
						}
					}

					string btnTxt = d > 0 ? $"+{d}" : d.ToString();
					if (ui.Button($"{id}_d_{i}", btnTxt).Height(25f).Pad(5f).Bold().FontSize(11f)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Color(CyberTokens.TextPrimary).Radius(4f).Clicked())
					{
						onChanged(Math.Clamp(value + d, min, max));
					}
				}
			}
		}
	}

	internal static void RenderDeckPickerModal(EgoUi ui, EgoGuiCanvasHost host, CharacterEditorState s)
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
