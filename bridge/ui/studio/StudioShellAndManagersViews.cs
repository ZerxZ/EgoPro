using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Spine;
using EgoPro.Backend.Studio;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 一体化「EgoPro 游戏与 Mod 创作工作台 &amp; 清单管理器」顶层壳层与三大管理视图：
/// <list type="bullet">
///   <item>全局顶部导航栏 + 底部状态栏；</item>
///   <item><b>清单管理（Manifest Manager）</b>：按分类管理启动清单、一键保存当前快照、导入/导出与一键应用并启动；</item>
///   <item><b>Mod 工坊（Mod Workshop）</b>：新建/编辑 <c>mod.json</c>、启停与上下调整加载优先级（直通 <c>mod_load_order.json</c>）及单 Mod 直编；</item>
///   <item><b>工程与发布（Project Settings &amp; Deploy）</b>：编辑 <c>egopro.project.json</c> 并一键调用 <see cref="GameDeployService"/> 打包绿色包。</item>
/// </list>
/// </summary>
public static class StudioShellViews
{
	public readonly record struct Callbacks(
		CharacterEditorViews.Callbacks CharaCallbacks,
		Action OnCloseStudio,
		Action OnSaveActiveModule,
		Action OnHotReloadWorkspace,
		Action<StudioLaunchManifest, bool> OnApplyManifest, // (manifest, alsoLaunchGame)
		Action OnSaveCurrentManifestDraft,
		Action OnCreateSnapshotManifest,
		Action<string> OnDeleteManifest,
		Action OnExportSelectedManifest,
		Action OnImportManifestFile,
		Action<string, string, string> OnCreateNewExternalProject,
		Action OnPickProjectFolderForManifest,
		Action OnSaveModDraftAndOrder,
		Action<string, string, string, string> OnCreateNewMod,
		Action<string> OnDeleteMod,
		Action<string> OnSwitchEditScope, // "core" or mod folder name
		Action OnSaveCurrentScript,
		Action<string, string> OnCreateNewScript,
		Action OnSaveProjectSettings,
		Action OnDeployGreenPackage,
		Action OnPickDeployOutputDir,
		Action<string> OnSelectSpineBrowserKey,
		Func<IReadOnlyList<SpineAssetDescriptor>> GetSpineCatalog,
		Func<string, string, ulong> ResolveSpeakerPortrait,
		Action OnRebuildFlowcharts,
		Action<string> OnPlaytestStoryLive,
		Action<string> OnPlaytestInDuelLive,
		Func<EgoPro.Backend.World.OpenWorldCatalog?> GetOpenWorldCatalog,
		Action OnSaveWorldMapErc,
		Action? OnImportModZip = null,
		Func<string>? GetModsRootPath = null);

	public static void RenderAll(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		in Callbacks cb)
	{
		st.ClearStudioInputRects();

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 10f + st.Characters.SafeLeft;
		float padR = 10f + st.Characters.SafeRight;
		bool compact = vpW - padL - padR < 1190f;
		float padT = 4f + st.Characters.SafeTop;
		float padB = 6f + st.Characters.SafeBottom;
		const float topBarH = 54f;
		const float statusBarH = 28f;

		using (ui.Div("studio_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(85)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "st_bg");

			// 1. Global Top Navigation Ribbon
			RenderGlobalTopBar(ui, st, vpW, padL, padR, padT, compact, in cb);

			// 2. Active Studio Module Body
			float bodyTop = padT + topBarH + 6f;
			float bodyH = MathF.Max(240f, vpH - bodyTop - statusBarH - padB - 6f);
			float bodyW = MathF.Max(320f, vpW - padL - padR);

			using (ui.Div("studio_body")
				.Position(EgoPosition.Absolute).Inset(bodyTop, padL)
				.Size(bodyW, bodyH))
			{
				switch (st.ActiveModule)
				{
					case StudioTopModule.ManifestManager:
						RenderManifestManagerModule(ui, host, st, bodyW, bodyH, compact, in cb);
						break;
					case StudioTopModule.ScriptEditor:
						StudioScriptMapAssetViews.RenderScriptEditorModule(ui, host, st, bodyW, bodyH, compact, in cb);
						break;
					case StudioTopModule.AssetsAndCharacters:
						StudioScriptMapAssetViews.RenderAssetsAndCharactersModule(ui, host, st, bodyW, bodyH, compact, in cb);
						break;
					case StudioTopModule.NarrativeMap:
						StudioScriptMapAssetViews.RenderNarrativeMapModule(ui, host, st, bodyW, bodyH, in cb);
						break;
					case StudioTopModule.WorldMapEditor:
						StudioWorldMapEditorViews.RenderWorldMapEditorModule(ui, host, st, cb.GetOpenWorldCatalog(), bodyW, bodyH, in cb);
						break;
					case StudioTopModule.ModWorkshop:
						RenderModWorkshopModule(ui, host, st, bodyW, bodyH, compact, in cb);
						break;
					default:
						RenderProjectSettingsModule(ui, host, st, bodyW, bodyH, in cb);
						break;
				}
			}

			// 3. Global Bottom Studio Status Bar
			RenderGlobalStatusBar(ui, st, vpW, padL, padR, vpH - statusBarH - padB, statusBarH);
		}

		// 4. Modals (Deck Picker, Character Delete, New Mod, New Script, New Project, Mod Delete)
		RenderStudioModals(ui, host, st, in cb);
	}

	// =========================================================================
	// 1. Global Top Ribbon
	// =========================================================================

	private static void RenderGlobalTopBar(
		EgoUi ui,
		StudioWorkbenchState st,
		float vpW,
		float padL,
		float padR,
		float padT,
		bool compact,
		in Callbacks cb)
	{
		bool anyDirty = st.Characters.IsDirty || st.ManifestDraftDirty || st.ModDraftDirty || st.ModOrderDirty ||
			st.ProjectDraftDirty || st.WorldMap.IsDirty || (st.CurrentScript?.IsDirty ?? false);

		using (ui.Column("st_hdr_wrap").Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, 56f))
		{
			using (ui.Row("st_hdr").Size(vpW, 54f).Pad(4f, padR, 4f, padL).Gap(8f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				// Left: Back + Active Project / Scope Switcher Badge (bounded width so center nav never crowds!)
				float leftMaxW = compact ? (vpW - padL - padR < 920f ? 44f : 152f) : Math.Clamp(vpW * 0.19f, 190f, 260f);
				using ((leftMaxW > 44f ? CyberPrimitives.SectionRibbon(ui, "st_hl", 46f) : ui.Row("st_hl").Align(EgoAlign.Center))
					.MaxWidth(leftMaxW).Shrink(0f).Overflow(EgoOverflow.Hidden))
				{
					if (CyberPrimitives.CircleBackButton(ui, "st_back", 34f))
						cb.OnCloseStudio();

					if (compact && leftMaxW > 44f)
						ui.Label("st_short_title", "工作台").Bold().FontSize(16f).Color(EgoColor.White).NoWrap();
					if (!compact)
					using (ui.Column("st_ht").Grow(1f).MinWidth(0f).Gap(1f).Overflow(EgoOverflow.Hidden))
					{
						using (ui.Row("st_htr").Gap(5f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
						{
							string projName = string.IsNullOrWhiteSpace(st.ProjectDraft.Title) ? "EgoPro Studio" : st.ProjectDraft.Title;
							ui.Label("st_pname", projName).Bold().FontSize(compact ? 13.2f : 14.5f).Color(EgoColor.White)
								.Grow(1f).MinWidth(0f).Ellipsis().MaxLines(1);
							if (anyDirty)
							{
								using (ui.Row("st_dirty").Height(18f).Pad(0f, 6f).Shrink(0f).Align(EgoAlign.Center)
									.Bg(CyberTokens.Gold.WithAlpha(0.18f)).Border(1f, CyberTokens.Gold).Radius(999f))
								{
									ui.Label("st_dt", "● 未保存").Bold().FontSize(9.8f).Color(MainLobbyViews.Highlight).NoWrap();
								}
							}
						}
						string scopeLabel = st.ActiveEditingScope == "core"
							? $"主工程 ({st.ActiveProjectDisplayPath})"
							: $"Mod · mods/{st.ActiveEditingScope}";
						ui.Label("st_scope", scopeLabel).FontSize(10.2f).Ellipsis().MaxLines(1)
							.Color(MainLobbyViews.Sky);
					}
				}

				// Center: Studio module navigation
				using (ui.Row("st_nav").Gap(3f).Shrink(0f).Align(EgoAlign.Center)
					.Pad(3f).Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.CyanHairline).Radius(8f))
				{
					for (int i = 0; i < StudioWorkbenchState.TopModules.Length; i++)
					{
						var m = StudioWorkbenchState.TopModules[i];
						bool active = st.ActiveModule == m.Module;
						using var tabBtn = ui.Row($"st_m_{i}")
							.Height(40f).Pad(0f, compact ? 6f : 10f).Gap(4f).Shrink(0f).Align(EgoAlign.Center)
							.Bg(active ? CyberTokens.Accent : EgoColor.Transparent)
							.HoverBg(active ? CyberTokens.AccentBright : CyberTokens.BgSettingCardHover)
							.Border(active ? 1.2f : 0f, active ? CyberTokens.CyanBright : EgoColor.Transparent)
							.Radius(6f).Interactive();

						bool tight = compact && vpW - padL - padR < 880f;
						string tabTitle = compact ? m.Module switch
						{
							StudioTopModule.ManifestManager => "清单",
							StudioTopModule.AssetsAndCharacters => "角色",
							StudioTopModule.WorldMapEditor => "地图",
							StudioTopModule.ModWorkshop => "工坊",
							StudioTopModule.ProjectSettings => "发布",
							_ => m.Label,
						} : m.Label;
						if (!tight) CyberIcons.Render(ui, $"st_mi_{i}", m.Icon, 13f, active ? CyberTokens.TextOnAccent : CyberTokens.TextMuted);
						ui.Label($"st_ml_{i}", tabTitle).Bold(active).FontSize(compact ? 11.2f : 12f)
							.Color(active ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary).NoWrap();

						if (tabBtn.Clicked() && st.ActiveModule != m.Module)
						{
							st.ActiveModule = m.Module;
							if (m.Module == StudioTopModule.NarrativeMap)
								cb.OnRebuildFlowcharts();
						}
					}
				}

				// Right: Theme + Hot Reload + Save + One-Click Launch (generous widths so zero clipping!)
				using (ui.Row("st_hr").Gap(5f).Shrink(0f).Align(EgoAlign.Center))
				{
					if (!compact && vpW >= 1220f && CyberPrimitives.ThemeQuickPill(ui, "st_theme", 32f))
						EgoProThemes.CycleNext(showToast: true, persist: true);

					if (CyberPrimitives.OvalPillButton(ui, "st_rel", compact ? "热载" : "热重载", compact ? 74f : 86f, 40f, fontSize: 11.6f, icon: CyberIcon.RefreshCw))
						cb.OnHotReloadWorkspace();

					if (CyberPrimitives.OvalPillButton(ui, "st_save", "保存", 74f, 40f, borderOverride: CyberTokens.Gold, fontSize: 11.8f, icon: CyberIcon.Save))
						cb.OnSaveActiveModule();

					if (CyberPrimitives.ChamferSlashButton(ui, "st_play", compact ? "启动" : "启动游玩", compact ? 80f : 122f, 40f, primary: true, fontSize: 12.2f, icon: CyberIcon.Play))
					{
						var activeMf = st.ManifestStore.Manifests.FirstOrDefault(m => m.Id == st.SelectedManifestId)
							?? st.ManifestStore.Manifests.FirstOrDefault()
							?? st.ManifestDraft;
						cb.OnApplyManifest(activeMf, true);
					}
				}
			}
			CyberPrimitives.CyanGlowDivider(ui, "st_hdiv", vpW);
		}
	}

	// =========================================================================
	// 2. Module 0: Categorized Launch Manifest Manager (清单分类启动与保存)
	// =========================================================================

	private static void RenderManifestManagerModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		bool compact,
		in Callbacks cb)
	{
		float catRailW = compact ? 118f : 156f;
		float listW = compact ? 270f : 350f;
		float detailW = MathF.Max(280f, width - catRailW - listW - 20f);
		var cbLocal = cb;

		using (ui.Row("mf_root").Size(width, height).Gap(10f).Align(EgoAlign.Stretch))
		{
			// Col 1: Category Filter Rail
			using (ui.Column("mf_cat_rail").Size(catRailW, height).Pad(10f, 8f).Gap(6f)
				.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("mf_cr_t", "清单分类").Bold().FontSize(12.8f).Color(CyberTokens.CyanBright);
				using (ui.Div("mf_cr_sep").Width(catRailW - 18f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

				RenderCategoryRailBtn(ui, "mf_cat_all", "全部清单", st.ManifestStore.Manifests.Count,
					st.ManifestCategoryFilter == "all", CyberTokens.CyanBright, catRailW - 18f,
					() => { st.ManifestCategoryFilter = "all"; st.ManifestListScroll.ResetScroll(); });

				foreach (var cat in StudioCategories.ManifestCategories)
				{
					int cnt = st.ManifestStore.Manifests.Count(m => string.Equals(m.Category, cat.Key, StringComparison.OrdinalIgnoreCase));
					EgoColor cCol = CharacterProfilePreviewView.ParseSafeHex(cat.AccentHex, CyberTokens.CyanBright);
					RenderCategoryRailBtn(ui, $"mf_cat_{cat.Key}", cat.ShortLabel, cnt,
						st.ManifestCategoryFilter == cat.Key, cCol, catRailW - 18f,
						() => { st.ManifestCategoryFilter = cat.Key; st.ManifestListScroll.ResetScroll(); });
				}

				using (ui.Div("mf_cr_sp").Grow(1f)) { }
				using (ui.Div("mf_cr_sep2").Width(catRailW - 18f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

				if (CyberPrimitives.OvalPillButton(ui, "mf_new_proj", "+ 新建工程", catRailW - 18f, 32f, borderOverride: CyberTokens.LimeBright, fontSize: 11.6f))
					st.ShowNewProjectModal = true;
				if (CyberPrimitives.OvalPillButton(ui, "mf_imp", "导入清单...", catRailW - 18f, 30f, borderOverride: CyberTokens.CyanRule, fontSize: 11.4f))
					cb.OnImportManifestFile();
				if (CyberPrimitives.OvalPillButton(ui, "mf_exp", "导出选中清单", catRailW - 18f, 30f, fontSize: 11.4f))
					cb.OnExportSelectedManifest();
			}

			// Col 2: Categorized Manifest Cards List
			using (ui.Column("mf_list_col").Size(listW, height).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				float innerW = listW - 20f;
				using (ui.Row("mf_lhdr").Width(innerW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("mf_lt", "启动清单库").Bold().FontSize(13.8f).Color(CyberTokens.TextPrimary);
					if (CyberPrimitives.OvalPillButton(ui, "mf_snap", "+ 保存当前为清单", 148f, 28f, activeLime: true, fontSize: 11.2f))
						cb.OnCreateSnapshotManifest();
				}

				var filtered = st.ManifestStore.Manifests
					.Where(m => st.ManifestCategoryFilter == "all" || string.Equals(m.Category, st.ManifestCategoryFilter, StringComparison.OrdinalIgnoreCase))
					.OrderByDescending(static m => m.Pinned)
					.ThenByDescending(static m => m.UpdatedUtc, StringComparer.Ordinal)
					.ToList();

				float scrH = MathF.Max(120f, height - 56f);
				EgoClampedScroll.Render(ui, host, "mf_list_scr", st.ManifestListScroll, innerW, scrH, (u, cw) =>
				{
					using (u.Column("mf_cards").Width(cw).Gap(8f))
					{
						if (filtered.Count == 0)
						{
							ui.Label("mf_emp", "该分类暂无清单。点击上方「+ 保存当前为清单」即可快速归档当前工程与 Mod 组合。")
								.FontSize(12f).Color(CyberTokens.TextMuted);
							return;
						}

						for (int i = 0; i < filtered.Count; i++)
						{
							var mf = filtered[i];
							bool selected = mf.Id == st.SelectedManifestId;
							bool isActive = mf.Id == st.ManifestStore.ActiveManifestId;
							var catMeta = StudioCategories.GetManifestCategory(mf.Category);
							EgoColor accent = CharacterProfilePreviewView.ParseSafeHex(mf.AccentHex, CyberTokens.CyanBright);
							float cardInnerW = MathF.Max(160f, cw - 28f);

							using (u.Key(mf.Id))
							using (var card = u.Column("__mfc").Width(cw - 4f).Pad(10f, 12f).Gap(6f)
								.Bg(selected ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCard)
								.HoverBg(selected ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCardHover)
								.Border(selected ? 1.6f : 1.1f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
								.Radius(6f).Overflow(EgoOverflow.Hidden).Interactive())
							{
								using (u.Row("__top").Width(cardInnerW).Height(22f).Shrink(0f).Gap(6f)
									.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									using (u.Row("__tl").Grow(1f).MinWidth(0f).Gap(6f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
									{
										using (u.Div("__dot").Size(8f, 8f).Shrink(0f).Bg(accent).Radius(4f)) { }
										u.Label("__nm", (mf.Pinned ? "★ " : "") + mf.Name).Bold().FontSize(13f)
											.Grow(1f).MinWidth(0f)
											.Color(selected ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
									}
									using (u.Row("__bdg").Height(20f).Pad(0f, 7f).Shrink(0f).Align(EgoAlign.Center)
										.Bg(accent.WithAlpha(0.18f)).Border(1f, accent).Radius(999f))
									{
										u.Label("__bt", isActive ? "当前生效" : catMeta.ShortLabel).Bold().FontSize(10f).Color(accent).NoWrap();
									}
								}

								if (!string.IsNullOrWhiteSpace(mf.Description))
								{
									u.Label("__ds", mf.Description).Width(cardInnerW).Height(18f).Shrink(0f)
										.FontSize(11.2f).Color(CyberTokens.TextMuted).Ellipsis().MaxLines(1);
								}

								using (u.Row("__ft").Width(cardInnerW).Height(26f).Shrink(0f).Gap(6f)
									.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									string relRoot = string.IsNullOrWhiteSpace(mf.ProjectRoot) ? "." : mf.ProjectRoot;
									u.Label("__mt", $"{relRoot} · Mod {mf.EnabledModFolders.Count} · {mf.DefaultLocale}")
										.Grow(1f).MinWidth(0f).FontSize(10.6f).Color(CyberTokens.CyanBright).Ellipsis().MaxLines(1);
									if (CyberPrimitives.OvalPillButton(u, "__go", "▶ 启动", 72f, 24f, activeLime: true, fontSize: 10.6f))
									{
										st.SelectManifest(mf);
										cbLocal.OnApplyManifest(mf, true);
									}
								}

								if (card.Clicked())
									st.SelectManifest(mf);
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}

			// Col 3: Manifest Detail Inspector & Quick Mod Inclusion Matrix
			using (ui.Column("mf_detail_col").Size(detailW, height).Pad(12f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
			{
				float innerW = detailW - 24f;
				EgoClampedScroll.Render(ui, host, "mf_det_scr", st.ManifestDetailScroll, innerW, height - 24f, (u, cw) =>
				{
					var mf = st.ManifestDraft;
					float cardW = MathF.Max(220f, cw - 6f);

					using (u.Column("mf_det_in").Width(cardW).Gap(10f))
					{
						using (EgoPropertyCard.Begin(u, "mf_base", "清单配置与一键启动", cardW, CyberTokens.CyanBright,
							subtitle: string.IsNullOrEmpty(mf.Id) ? "新建或选中左侧清单" : $"ID: {mf.Id}"))
						{
							float iw = cardW - 28f;
							st.MfNameRect = RenderStudioInputSlot(u, "mf_in_nm", "清单名称", mf.Name, iw);
							st.MfDescRect = RenderStudioInputSlot(u, "mf_in_ds", "清单说明（用途 / 剧情线 / Mod 组合说明）", mf.Description, iw);

							using (u.Row("mf_r_root").Width(iw).Gap(8f).Align(EgoAlign.End))
							{
								st.MfRootRect = RenderStudioInputSlot(u, "mf_in_rt", "关联游戏工程目录（推荐相对路径：. 或 ../MyGame）", mf.ProjectRoot, iw - 106f);
								if (CyberPrimitives.OvalPillButton(u, "mf_pick_dir", "浏览目录", 98f, 32f, borderOverride: CyberTokens.CyanRule, fontSize: 11.8f))
									cbLocal.OnPickProjectFolderForManifest();
							}

							st.MfEntryRect = RenderStudioInputSlot(u, "mf_in_en", "入口口上 / 剧本相对路径（例如 scripts/duel_events.erk）", mf.EntryScript, iw);

							// Category Picker Chips
							u.Label("mf_cat_lbl", "清单归属分类").Bold().FontSize(11.6f).Color(CyberTokens.TextMuted);
							using (u.Row("mf_cat_chips").Width(iw).Wrap().Gap(6f))
							{
								foreach (var cat in StudioCategories.ManifestCategories)
								{
									bool act = string.Equals(mf.Category, cat.Key, StringComparison.OrdinalIgnoreCase);
									if (CyberPrimitives.OvalPillButton(u, $"mf_sc_{cat.Key}", cat.Label, 118f, 28f, activeLime: act, fontSize: 11.4f))
									{
										mf.Category = cat.Key;
										mf.AccentHex = cat.AccentHex;
										st.ManifestDraftDirty = true;
									}
								}
							}

							// Pin + Save + Apply + Launch Action Row (generous widths -> zero clipping!)
							using (u.Row("mf_acts").Width(iw).Wrap().Gap(8f).Align(EgoAlign.Center))
							{
								if (CyberPrimitives.OvalPillButton(u, "mf_pin", mf.Pinned ? "★ 已置顶" : "☆ 置顶清单", 104f, 34f, activeLime: mf.Pinned, fontSize: 11.8f))
								{
									mf.Pinned = !mf.Pinned;
									st.ManifestDraftDirty = true;
								}
								if (CyberPrimitives.OvalPillButton(u, "mf_save_btn", "保存清单", 104f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12f, icon: CyberIcon.Save))
									cbLocal.OnSaveCurrentManifestDraft();
								if (CyberPrimitives.OvalPillButton(u, "mf_apply_btn", "应用到工作区", 128f, 34f, borderOverride: CyberTokens.CyanBright, fontSize: 12f, icon: CyberIcon.Check))
									cbLocal.OnApplyManifest(mf, false);
								if (CyberPrimitives.ChamferSlashButton(u, "mf_launch_btn", "按此清单启动游玩", 188f, 36f, primary: true, fontSize: 12.6f, icon: CyberIcon.Play))
									cbLocal.OnApplyManifest(mf, true);
								if (st.ManifestStore.Manifests.Count > 1 && !string.IsNullOrEmpty(mf.Id) &&
									CyberPrimitives.OvalPillButton(u, "mf_del_btn", "删除", 68f, 34f, borderOverride: CyberTokens.Danger, fontSize: 11.8f))
									cbLocal.OnDeleteManifest(mf.Id);
							}
						}

						// Included Mods Matrix (toggle which Mods belong to this launch manifest!)
						using (EgoPropertyCard.Begin(u, "mf_mods_card", "此清单启用的 Mod 列表", cardW, CyberTokens.LimeBright,
							subtitle: $"点击勾选要随此清单加载的模组（当前已选 {mf.EnabledModFolders.Count} 个）"))
						{
							float iw = cardW - 28f;
							if (st.Mods.Count == 0)
							{
								u.Label("mf_nomods", "当前工程 mods/ 下暂无模组。可前往「Mod 工坊」一键创建开放目录模组。")
									.FontSize(12f).Color(CyberTokens.TextMuted);
							}
							else
							{
								for (int i = 0; i < st.Mods.Count; i++)
								{
									var mod = st.Mods[i];
									bool isEnabled = mf.EnabledModFolders.Contains(mod.FolderName, StringComparer.OrdinalIgnoreCase);
									var mc = StudioCategories.GetModCategory(mod.Kind);
									EgoColor mCol = CharacterProfilePreviewView.ParseSafeHex(mc.AccentHex, CyberTokens.CyanBright);

									using (u.Key(mod.FolderName))
									using (var row = u.Row("__mmr").Width(iw).Height(34f).Pad(0f, 10f).Gap(8f).Align(EgoAlign.Center)
										.Bg(isEnabled ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
										.Border(1f, isEnabled ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
										.Radius(5f).Interactive())
									{
										u.Label("__chk", isEnabled ? "☑" : "☐").Bold().FontSize(14f).Color(isEnabled ? CyberTokens.LimeBright : CyberTokens.TextMuted);
										u.Label("__mn", mod.Name).Bold().FontSize(12.2f).Color(CyberTokens.TextPrimary).Grow(1f).Ellipsis().MaxLines(1);
										u.Label("__mk", mc.ShortLabel).FontSize(10.8f).Color(mCol);
										u.Label("__mv", $"v{mod.Version}").FontSize(10.6f).Color(CyberTokens.TextMuted);

										if (row.Clicked())
										{
											if (isEnabled)
											{
												mf.EnabledModFolders.RemoveAll(x => x.Equals(mod.FolderName, StringComparison.OrdinalIgnoreCase));
												if (!mf.DisabledModFolders.Contains(mod.FolderName, StringComparer.OrdinalIgnoreCase))
													mf.DisabledModFolders.Add(mod.FolderName);
											}
											else
											{
												mf.DisabledModFolders.RemoveAll(x => x.Equals(mod.FolderName, StringComparison.OrdinalIgnoreCase));
												mf.EnabledModFolders.Add(mod.FolderName);
											}
											st.ManifestDraftDirty = true;
										}
									}
								}
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}
		}
	}

	// =========================================================================
	// 3. Module 4: Mod Workshop & Load-Order Manager (Mod 编辑器 + 加载顺序)
	// =========================================================================

	private static void RenderModWorkshopModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		bool compact,
		in Callbacks cb)
	{
		float listW = compact ? 310f : 380f;
		float detailW = MathF.Max(280f, width - listW - 12f);
		var cbLocal = cb;

		using (ui.Row("mod_root").Size(width, height).Gap(12f).Align(EgoAlign.Stretch))
		{
			// Left: Mod Load-Order & Category List
			using (ui.Column("mod_lcol").Size(listW, height).Pad(10f).Gap(8f)
				.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				float iw = listW - 20f;
				using (ui.Row("mod_lh").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					int enCnt = st.Mods.Count(static m => m.Enabled);
					ui.Label("mod_lt", $"Mod 工坊 ({enCnt}/{st.Mods.Count})").Bold().FontSize(13.4f).Color(CyberTokens.CyanBright);
					using (ui.Row("mod_lh_btns").Gap(5f).Align(EgoAlign.Center))
					{
						if (cb.OnImportModZip is not null &&
							CyberPrimitives.OvalPillButton(ui, "mod_imp_zip", "导入 .zip", 74f, 28f, borderOverride: CyberTokens.CyanBright, fontSize: 11.0f))
							cb.OnImportModZip();
						if (CyberPrimitives.OvalPillButton(ui, "mod_add", "+ 新建", 64f, 28f, activeLime: true, fontSize: 11.0f))
							st.ShowNewModModal = true;
					}
				}

				string modsDirHint = cb.GetModsRootPath?.Invoke() ?? "mods/";
				using (ui.Row("mod_dir_bar").Width(iw).Pad(4f, 7f).Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
				{
					ui.Label("mod_dir_lbl", $"目录：{modsDirHint}").FontSize(10.0f).Color(CyberTokens.TextMuted).Ellipsis().MaxLines(1);
				}

				// Category Filter Pills
				using (ui.Row("mod_cats").Width(iw).Wrap().Gap(4f))
				{
					if (CyberPrimitives.OvalPillButton(ui, "mc_all", "全部", 44f, 24f, activeLime: st.ModCategoryFilter == "all", fontSize: 10.6f))
						st.ModCategoryFilter = "all";
					foreach (var cat in StudioCategories.ModCategories)
					{
						if (CyberPrimitives.OvalPillButton(ui, $"mc_{cat.Key}", cat.ShortLabel, 46f, 24f, activeLime: st.ModCategoryFilter == cat.Key, fontSize: 10.6f))
							st.ModCategoryFilter = cat.Key;
					}
				}

				// Scope Quick Reset to Core
				using (ui.Row("mod_sc_row").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Pad(5f, 8f).Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.CyanHairline).Radius(5f))
				{
					ui.Label("mod_sc_l", st.ActiveEditingScope == "core" ? "当前编辑：主工程 Core" : $"当前直编：{st.ActiveEditingScope}")
						.FontSize(11.2f).Color(CyberTokens.LimeBright);
					if (st.ActiveEditingScope != "core" &&
						CyberPrimitives.OvalPillButton(ui, "mod_back_core", "切回主工程", 82f, 24f, fontSize: 10.6f))
						cb.OnSwitchEditScope("core");
				}

				float scrH = MathF.Max(120f, height - 202f);
				EgoClampedScroll.Render(ui, host, "mod_scr", st.ModListScroll, iw, scrH, (u, cw) =>
				{
					using (u.Column("mod_rows").Width(cw).Gap(6f))
					{
						if (st.Mods.Count == 0)
						{
							u.Label("mod_emp", "mods/ 目录尚无模组。点击右上「+ 新建 Mod」一键生成标准 5 目录开放模组骨架。")
								.FontSize(12f).Color(CyberTokens.TextMuted);
							return;
						}

						for (int i = 0; i < st.Mods.Count; i++)
						{
							var m = st.Mods[i];
							if (st.ModCategoryFilter != "all" && !string.Equals(m.Kind, st.ModCategoryFilter, StringComparison.OrdinalIgnoreCase))
								continue;

							bool sel = i == st.SelectedModIdx;
							var catMeta = StudioCategories.GetModCategory(m.Kind);
							EgoColor cCol = CharacterProfilePreviewView.ParseSafeHex(catMeta.AccentHex, CyberTokens.CyanBright);
							int idxCopy = i;

							using (u.Key(m.FolderName))
							using (var row = u.Row("__mr").Width(cw - 4f).Height(54f).Pad(6f, 8f).Gap(7f).Align(EgoAlign.Center)
								.Bg(sel ? CyberTokens.LimeSelectedTint : ((i & 1) == 0 ? CyberTokens.BgSettingCard : CyberTokens.BgSubmenuRow))
								.HoverBg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCardHover)
								.Border(sel ? 1.5f : 1f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
								.Radius(6f).Interactive())
							{
								// Load order index badge
								u.Label("__ord", $"#{i + 1:00}").Bold().Width(26f).FontSize(11.4f).Color(m.Enabled ? CyberTokens.CyanBright : CyberTokens.TextMuted);

								// Enable/Disable Checkbox button
								using (var chk = u.Row("__en").Size(24f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(m.Enabled ? CyberTokens.LimeBright.WithAlpha(0.22f) : CyberTokens.BgBlackBtn)
									.Border(1f, m.Enabled ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim).Radius(4f).Interactive())
								{
									u.Label("__et", m.Enabled ? "✓" : "").Bold().FontSize(12f).Color(CyberTokens.LimeBright);
									if (chk.Clicked())
									{
										m.Enabled = !m.Enabled;
										if (idxCopy == st.SelectedModIdx) st.ModDraft.Enabled = m.Enabled;
										st.ModOrderDirty = true;
									}
								}

								using (u.Column("__mi").Grow(1f).Gap(1f).Overflow(EgoOverflow.Hidden))
								{
									u.Label("__mn", m.Name).Bold().FontSize(12.5f)
										.Color(m.Enabled ? CyberTokens.TextPrimary : CyberTokens.TextMuted).Ellipsis().MaxLines(1);
									u.Label("__ms", $"{catMeta.ShortLabel} · v{m.Version} · 剧本 {m.ScriptFileCount} · 角色 {m.CharacterFileCount}")
										.FontSize(10.4f).Color(cCol).Ellipsis().MaxLines(1);
								}

								// Up / Down priority buttons
								using (u.Column("__mv").Gap(2f))
								{
									if (idxCopy > 0 && SmallGlyphBtn(u, "__up", "▲", 20f, 18f))
									{
										(st.Mods[idxCopy - 1], st.Mods[idxCopy]) = (st.Mods[idxCopy], st.Mods[idxCopy - 1]);
										if (st.SelectedModIdx == idxCopy) st.SelectedModIdx = idxCopy - 1;
										else if (st.SelectedModIdx == idxCopy - 1) st.SelectedModIdx = idxCopy;
										st.ModOrderDirty = true;
									}
									if (idxCopy < st.Mods.Count - 1 && SmallGlyphBtn(u, "__dn", "▼", 20f, 18f))
									{
										(st.Mods[idxCopy + 1], st.Mods[idxCopy]) = (st.Mods[idxCopy], st.Mods[idxCopy + 1]);
										if (st.SelectedModIdx == idxCopy) st.SelectedModIdx = idxCopy + 1;
										else if (st.SelectedModIdx == idxCopy + 1) st.SelectedModIdx = idxCopy;
										st.ModOrderDirty = true;
									}
								}

								if (row.Clicked())
									st.SelectModIndex(idxCopy);
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);

				if (CyberPrimitives.ChamferSlashButton(ui, "mod_save_order",
					st.ModOrderDirty ? "保存加载序并热载 *" : "保存加载序并热载", iw, 34f, primary: true, fontSize: 12.2f, icon: CyberIcon.Save))
					cb.OnSaveModDraftAndOrder();
			}

			// Right: Selected Mod Manifest Editor (mod.json)
			using (ui.Column("mod_rcol").Size(detailW, height).Pad(12f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
			{
				float iw = detailW - 24f;
				EgoClampedScroll.Render(ui, host, "mod_dscr", st.ModDetailScroll, iw, height - 24f, (u, cw) =>
				{
					float cardW = MathF.Max(220f, cw - 6f);
					if (st.CurrentMod is null)
					{
						u.Label("mod_nosel", "在左侧选中一个模组以编辑 mod.json 清单、查看文件统计或进入其内部脚本/角色编辑器。")
							.FontSize(13f).Color(CyberTokens.TextMuted);
						return;
					}

					var md = st.ModDraft;
					using (u.Column("mod_din").Width(cardW).Gap(10f))
					{
						using (EgoPropertyCard.Begin(u, "mod_meta", $"Mod 清单编辑器 · {md.FolderName}/mod.json", cardW, CyberTokens.CyanBright,
							subtitle: $"总计 {StudioScriptAndAssetService.FormatBytes(md.TotalBytes)} · 剧本 {md.ScriptFileCount} · 角色 {md.CharacterFileCount} · 资产 {md.AssetFileCount}"))
						{
							float inW = cardW - 28f;
							float halfW = (inW - 10f) * 0.5f;

							using (u.Row("md_r1").Width(inW).Gap(10f))
							{
								st.ModNameRect = RenderStudioInputSlot(u, "md_nm", "模组名称 (name)", md.Name, halfW);
								st.ModVersionRect = RenderStudioInputSlot(u, "md_ver", "版本号 (version)", md.Version, halfW);
							}
							using (u.Row("md_r2").Width(inW).Gap(10f).Align(EgoAlign.End))
							{
								st.ModAuthorRect = RenderStudioInputSlot(u, "md_au", "作者 (author)", md.Author, halfW);
								int lo = md.LoadOrder;
								if (EgoNumericStepper.Render(u, "md_lo", "默认优先级 (load_order)", ref lo, 1, 9999, 10, 50, halfW, accentOverride: CyberTokens.CyanBright))
								{
									md.LoadOrder = lo;
									st.ModDraftDirty = true;
								}
							}

							st.ModDescRect = RenderStudioInputSlot(u, "md_ds", "模组简介 (description)", md.Description, inW);

							u.Label("md_kl", "模组分类 (kind)").Bold().FontSize(11.6f).Color(CyberTokens.TextMuted);
							using (u.Row("md_ks").Width(inW).Wrap().Gap(6f))
							{
								foreach (var cat in StudioCategories.ModCategories)
								{
									bool act = string.Equals(md.Kind, cat.Key, StringComparison.OrdinalIgnoreCase);
									if (CyberPrimitives.OvalPillButton(u, $"mdk_{cat.Key}", cat.Label, 104f, 28f, activeLime: act, fontSize: 11.4f))
									{
										md.Kind = cat.Key;
										st.ModDraftDirty = true;
									}
								}
							}

							using (u.Row("md_acts").Width(inW).Wrap().Gap(8f).Align(EgoAlign.Center))
							{
								if (CyberPrimitives.ChamferSlashButton(u, "md_save", "保存 mod.json", 146f, 34f, primary: true, fontSize: 12.2f, icon: CyberIcon.Save))
									cbLocal.OnSaveModDraftAndOrder();

								if (CyberPrimitives.OvalPillButton(u, "md_ed_sc", "编辑此 Mod 剧本", 148f, 34f, borderOverride: CyberTokens.CyanBright, fontSize: 12f, icon: CyberIcon.ScrollText))
								{
									cbLocal.OnSwitchEditScope(md.FolderName);
									st.ActiveModule = StudioTopModule.ScriptEditor;
								}
								if (CyberPrimitives.OvalPillButton(u, "md_ed_ch", "编辑此 Mod 角色", 148f, 34f, borderOverride: CyberTokens.LimeBright, fontSize: 12f, icon: CyberIcon.Users))
								{
									cbLocal.OnSwitchEditScope(md.FolderName);
									st.ActiveModule = StudioTopModule.AssetsAndCharacters;
									st.AssetsSubTab = 0;
								}
								if (CyberPrimitives.OvalPillButton(u, "md_del", "删除模组", 92f, 34f, borderOverride: CyberTokens.Danger, fontSize: 11.8f))
									st.ConfirmDeleteModModal = true;
							}
						}

						// Directory Structure Inspector Table
						var dirRows = new EgoKeyValueTable.RowItem[]
						{
							new("scripts/", $"EraScript 剧本与口上 (.erk / .ers) — 共 {md.ScriptFileCount} 份", CyberTokens.CyanBright),
							new("data/characters/", $"角色与设定档案 (.erc / .json) — 共 {md.CharacterFileCount} 份", CyberTokens.LimeBright),
							new("assets/spine/", "自定义角色/怪兽 Spine 动态立绘目录（免 .pck 热加载）", CyberTokens.Violet),
							new("localization/", "多语种 ParaTranz JSON / .po / .csv / .zip 语言包覆盖", CyberTokens.Gold),
							new("package/", "可选 Godot .pck 资产包（按 mod_load_order 顺序挂载）", CyberTokens.Mint),
						};
						using (EgoPropertyCard.Begin(u, "mod_dirs", "标准 5 目录结构规范", cardW, CyberTokens.Mint, subtitle: $"mods/{md.FolderName}"))
						{
							EgoKeyValueTable.Render(u, "mod_dir_tbl", "子目录", "用途与当前统计", dirRows, cardW - 28f, maxBodyHeight: 190f, minVisibleRows: 5);
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}
		}
	}

	// =========================================================================
	// 4. Module 5: Project Settings & Green Package Deploy (LetsGal Screenshot #8)
	// =========================================================================

	private static void RenderProjectSettingsModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		float width,
		float height,
		in Callbacks cb)
	{
		float railW = 186f;
		float bodyW = MathF.Max(280f, width - railW - 12f);
		var cbLocal = cb;

		using (ui.Row("ps_root").Size(width, height).Gap(12f).Align(EgoAlign.Stretch))
		{
			using (ui.Column("ps_rail").Size(railW, height).Pad(10f, 8f).Gap(6f)
				.Bg(CyberTokens.BgSteelDeep).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("ps_rt", "项目设置与发布").Bold().FontSize(13f).Color(CyberTokens.CyanBright);
				using (ui.Div("ps_sep").Width(railW - 18f).Height(1f).Bg(CyberTokens.CyanHairline)) { }

				RenderCategoryRailBtn(ui, "ps_t0", "基础信息清单", 0, st.ProjectSubTab == 0, CyberTokens.CyanBright, railW - 18f, () => st.ProjectSubTab = 0);
				RenderCategoryRailBtn(ui, "ps_t1", "目录与热重载", 0, st.ProjectSubTab == 1, CyberTokens.LimeBright, railW - 18f, () => st.ProjectSubTab = 1);
				RenderCategoryRailBtn(ui, "ps_t2", "打包发布游戏", 0, st.ProjectSubTab == 2, CyberTokens.Gold, railW - 18f, () => st.ProjectSubTab = 2);
			}

			using (ui.Column("ps_body").Size(bodyW, height).Pad(14f).Gap(10f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(7f))
			{
				float iw = bodyW - 28f;
				EgoClampedScroll.Render(ui, host, "ps_scr", st.ProjectSettingsScroll, iw, height - 28f, (u, cw) =>
				{
					float cardW = MathF.Min(820f, cw - 6f);
					var p = st.ProjectDraft;

					using (u.Column("ps_in").Width(cardW).Gap(12f))
					{
						if (st.ProjectSubTab == 0)
						{
							using (EgoPropertyCard.Begin(u, "ps_c0", "项目基础信息 (egopro.project.json)", cardW, CyberTokens.CyanBright,
								subtitle: $"相对路径：{st.ActiveProjectDisplayPath}/egopro.project.json"))
							{
								float inW = cardW - 28f;
								float halfW = (inW - 10f) * 0.5f;
								using (u.Row("ps_r1").Width(inW).Gap(10f))
								{
									st.ProjTitleRect = RenderStudioInputSlot(u, "ps_ttl", "游戏标题 (title)", p.Title, halfW);
									st.ProjIdRect = RenderStudioInputSlot(u, "ps_id", "工程标识 (project_id)", p.ProjectId, halfW);
								}
								using (u.Row("ps_r2").Width(inW).Gap(10f))
								{
									st.ProjVersionRect = RenderStudioInputSlot(u, "ps_ver", "版本号 (version)", p.Version, halfW);
									st.ProjAuthorRect = RenderStudioInputSlot(u, "ps_au", "作者署名 (author)", p.Author, halfW);
								}
								st.ProjDescRect = RenderStudioInputSlot(u, "ps_ds", "项目简介 (description)", p.Description, inW);
								st.ProjEntryRect = RenderStudioInputSlot(u, "ps_en", "入口口上相对路径 (entry_kojo)", p.EntryKojo, inW);

								using (u.Row("ps_loc_row").Width(inW).Gap(8f).Align(EgoAlign.Center))
								{
									u.Label("ps_loc_l", "默认语种：").Bold().FontSize(12f).Color(CyberTokens.TextMuted);
									foreach (string loc in new[] { "zh-CN", "en-US", "ja-JP" })
									{
										if (CyberPrimitives.OvalPillButton(u, $"ps_lc_{loc}", loc, 78f, 28f, activeLime: p.DefaultLocale == loc, fontSize: 11.4f))
										{
											p.DefaultLocale = loc;
											st.ProjectDraftDirty = true;
										}
									}
								}

								if (CyberPrimitives.ChamferSlashButton(u, "ps_save0", "保存 egopro.project.json", 224f, 36f, primary: true, fontSize: 12.6f, icon: CyberIcon.Save))
									cbLocal.OnSaveProjectSettings();
							}
						}
						else if (st.ProjectSubTab == 1)
						{
							using (EgoPropertyCard.Begin(u, "ps_c1", "外置 5 目录规范与热重载策略", cardW, CyberTokens.LimeBright))
							{
								float inW = cardW - 28f;
								if (CyberPrimitives.SettingToggleCard(u, "ps_hr_tog", "监听外部脚本与数据实时热重载", p.HotReloadEnabled, "开启", "关闭",
									"修改 scripts/ · data/ · localization/ · mods/ 文件后自动重新编译并刷新，无需重启客户端", inW))
								{
									p.HotReloadEnabled = !p.HotReloadEnabled;
									st.ProjectDraftDirty = true;
								}

								var rows = new EgoKeyValueTable.RowItem[]
								{
									new("scripts_dir", p.ScriptsDir, CyberTokens.CyanBright),
									new("data_dir", p.DataDir, CyberTokens.LimeBright),
									new("localization_dir", p.LocalizationDir, CyberTokens.Gold),
									new("package_dir", p.PackageDir, CyberTokens.Violet),
									new("mods_dir", p.ModsDir, CyberTokens.Mint),
									new("合规声明", "零 Konami 版权资产 · 四性别体系 (男/女/扶她/无性别) · 默认怪兽无性别", CyberTokens.Gold),
								};
								EgoKeyValueTable.Render(u, "ps_dir_tbl", "配置字段", "当前值 / 规范", rows, inW, maxBodyHeight: 200f, minVisibleRows: 6);

								if (CyberPrimitives.ChamferSlashButton(u, "ps_save1", "保存工程配置", 156f, 34f, primary: true, fontSize: 12.5f, icon: CyberIcon.Save))
									cbLocal.OnSaveProjectSettings();
							}
						}
						else
						{
							using (EgoPropertyCard.Begin(u, "ps_c2", "一键导出绿色游戏包 (Emuera / RPG Maker 模式)", cardW, CyberTokens.Gold,
								subtitle: "明文外置脚本与 Mod + 自动过滤第三方版权卡库与临时文件"))
							{
								float inW = cardW - 28f;
								using (u.Row("ps_dep_r1").Width(inW).Gap(8f).Align(EgoAlign.End))
								{
									st.DeployOutDirRect = RenderStudioInputSlot(u, "ps_dep_out", "导出目标目录（支持相对路径，如 ../EgoPro_Release）", st.DeployOutDir, inW - 106f);
									if (CyberPrimitives.OvalPillButton(u, "ps_dep_pick", "选择目录", 98f, 32f, borderOverride: CyberTokens.CyanRule, fontSize: 11.8f))
										cbLocal.OnPickDeployOutputDir();
								}
								st.DeployExeNameRect = RenderStudioInputSlot(u, "ps_dep_exe", "可执行文件名（不含 .exe）", st.DeployExeName, MathF.Min(320f, inW));

								if (CyberPrimitives.SettingToggleCard(u, "ps_dep_mods", "随包导出 mods/ 目录", st.DeployIncludeMods, "包含", "排除",
									"以明文目录形式导出当前启用的外部模组（零 .pck，玩家解压即可继续扩写 Mod）", inW))
									st.DeployIncludeMods = !st.DeployIncludeMods;

								if (CyberPrimitives.ChamferSlashButton(u, "ps_dep_go", "📦 立即打包发布绿色游戏包", 252f, 38f, primary: true, fontSize: 12.8f))
									cbLocal.OnDeployGreenPackage();

								if (!string.IsNullOrWhiteSpace(st.LastDeploySummary))
								{
									using (u.Column("ps_dep_res").Width(inW).Pad(10f, 12f)
										.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.LimeBright).Radius(5f))
									{
										u.Label("ps_dep_rt", st.LastDeploySummary).FontSize(12f).Color(CyberTokens.LimeBright);
									}
								}
							}
						}
					}
				}, allowScroll: !st.HasAnyStudioModalOpen);
			}
		}
	}

	// =========================================================================
	// 5. Global Bottom Status Bar & Shared Modals / Helpers
	// =========================================================================

	private static void RenderGlobalStatusBar(
		EgoUi ui,
		StudioWorkbenchState st,
		float vpW,
		float padL,
		float padR,
		float topY,
		float height)
	{
		int enabledMods = st.Mods.Count(static m => m.Enabled);
		int errs = st.Characters.Diagnostics.Count(static d => d.IsError);
		EgoColor diagCol = errs > 0 ? CyberTokens.Danger : CyberTokens.LimeBright;

		using (ui.Row("st_status").Position(EgoPosition.Absolute).Inset(topY, 0f).Size(vpW, height)
			.Pad(0f, padL).Gap(12f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSteelDeep).Border(1f, CyberTokens.CyanHairline))
		{
			using (ui.Row("st_stl").Grow(1f).MinWidth(0f).Gap(10f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
			{
				string toast = !string.IsNullOrWhiteSpace(st.Characters.StatusBanner)
					? st.Characters.StatusBanner
					: $"工作区：{st.ActiveProjectDisplayPath}";
				ui.Label("st_st_msg", toast).Grow(1f).MinWidth(0f).FontSize(11f)
					.Color(st.Characters.StatusIsError ? CyberTokens.Danger : CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
			}

			using (ui.Row("st_str").Shrink(0f).Gap(12f).Align(EgoAlign.Center))
			{
				ui.Label("st_st_c", $"清单 {st.ManifestStore.Manifests.Count} · 剧本 {st.Scripts.Count} · 角色 {st.Characters.Roster.Count} · Mod {enabledMods}/{st.Mods.Count}")
					.FontSize(10.8f).Color(CyberTokens.CyanBright).NoWrap();
				ui.Label("st_st_d", errs > 0 ? $"角色草稿 · {errs} 处错误" : "角色校验通过").Bold().FontSize(10.8f).Color(diagCol).NoWrap();
				using (var cmdBtn = ui.Row("st_st_cmd").Height(20f).Pad(0f, 6f).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).HoverBg(CyberTokens.BgSettingCardHover)
					.Border(1f, CyberTokens.CyanHairline).Radius(4f)
					.Transition(0.12f).ActiveScale(0.96f).Interactive())
				{
					ui.Label("st_st_cmdt", "⌘ Ctrl+K 命令面板").FontSize(10.2f).Color(CyberTokens.CyanBright).NoWrap();
					if (cmdBtn.Clicked())
					{
						st.ShowCommandPalette = true;
						st.CommandPaletteQuery = "";
					}
				}
				ui.Label("st_st_hk", "Ctrl+S 保存 · F5 热载 · Esc 返回").FontSize(10.5f).Color(CyberTokens.TextMuted).NoWrap();
			}
		}
	}

	private static void RenderStudioModals(EgoUi ui, EgoGuiCanvasHost host, StudioWorkbenchState st, in Callbacks cb)
	{
		var cbLocal = cb;

		if (st.Characters.ShowDeckPickerModal)
			CharacterEditorViews.RenderDeckPickerModal(ui, host, st.Characters);

		if (st.Characters.ConfirmDeleteModalOpen)
		{
			CyberPrimitives.RenderConfirmDialog(
				ui, "st_del_ch", "确认删除角色档案",
				$"确定要删除角色「{st.Characters.Draft.Name}」({st.Characters.Draft.Key}.erc) 吗？",
				"确认删除", "取消", out bool ok, out bool cancel, isErrorAlert: true, zIndex: 120);
			if (ok) { st.Characters.ConfirmDeleteModalOpen = false; cbLocal.CharaCallbacks.OnConfirmDeleteCurrent(); }
			else if (cancel) st.Characters.ConfirmDeleteModalOpen = false;
		}

		if (st.ConfirmDeleteModModal && st.CurrentMod is { } delMod)
		{
			CyberPrimitives.RenderConfirmDialog(
				ui, "st_del_mod", "确认删除外部模组",
				$"确定要永久删除模组目录 mods/{delMod.FolderName}（「{delMod.Name}」）吗？",
				"确认删除", "取消", out bool ok, out bool cancel, isErrorAlert: true, zIndex: 120);
			if (ok) { st.ConfirmDeleteModModal = false; cbLocal.OnDeleteMod(delMod.FolderName); }
			else if (cancel) st.ConfirmDeleteModModal = false;
		}

		if (st.ShowNewModModal)
		{
			RenderSimpleFormModal(ui, "st_new_mod_dlg", "新建开放目录 Mod 骨架", 460f, 340f, () =>
			{
				st.NewModIdRect = RenderStudioInputSlot(ui, "nm_id", "模组目录标识 (英文/下划线，如 starlight_story)", st.NewModId, 420f);
				st.NewModNameRect = RenderStudioInputSlot(ui, "nm_nm", "模组显示名", st.NewModName, 420f);
				st.NewModAuthorRect = RenderStudioInputSlot(ui, "nm_au", "作者署名", st.NewModAuthor, 420f);
				using (ui.Row("nm_ks").Width(420f).Wrap().Gap(5f))
				{
					foreach (var cat in StudioCategories.ModCategories)
					{
						if (CyberPrimitives.OvalPillButton(ui, $"nmk_{cat.Key}", cat.ShortLabel, 64f, 26f, activeLime: st.NewModKind == cat.Key, fontSize: 11f))
							st.NewModKind = cat.Key;
					}
				}
			},
			"创建模组", () =>
			{
				st.ShowNewModModal = false;
				cbLocal.OnCreateNewMod(st.NewModId, st.NewModName, st.NewModAuthor, st.NewModKind);
			},
			() => st.ShowNewModModal = false);
		}

		if (st.ShowNewScriptModal)
		{
			RenderSimpleFormModal(ui, "st_new_sc_dlg", "新建可视化剧本章节 (.erk)", 440f, 250f, () =>
			{
				st.NewScriptStemRect = RenderStudioInputSlot(ui, "ns_st", "文件名标识 (不含 .erk，如 chapter_02)", st.NewScriptStem, 400f);
				st.NewScriptTitleRect = RenderStudioInputSlot(ui, "ns_tt", "章节标题", st.NewScriptTitle, 400f);
			},
			"创建剧本", () =>
			{
				st.ShowNewScriptModal = false;
				cbLocal.OnCreateNewScript(st.NewScriptStem, st.NewScriptTitle);
			},
			() => st.ShowNewScriptModal = false);
		}

		if (st.ShowNewProjectModal)
		{
			RenderSimpleFormModal(ui, "st_new_proj_dlg", "新建独立外部游戏工程", 480f, 310f, () =>
			{
				st.NewProjTitleRect = RenderStudioInputSlot(ui, "np_tt", "游戏工程标题", st.NewProjTitle, 440f);
				st.NewProjAuthorRect = RenderStudioInputSlot(ui, "np_au", "作者名", st.NewProjAuthor, 440f);
				st.NewProjDirRect = RenderStudioInputSlot(ui, "np_dr", "目标文件夹绝对路径（留空将创建在当前工作区旁）", st.NewProjDir, 440f);
			},
			"创建并切换", () =>
			{
				st.ShowNewProjectModal = false;
				cbLocal.OnCreateNewExternalProject(st.NewProjDir, st.NewProjTitle, st.NewProjAuthor);
			},
			() => st.ShowNewProjectModal = false);
		}
	}

	private static void RenderSimpleFormModal(
		EgoUi ui, string id, string title, float w, float h,
		Action renderFields, string confirmText, Action onConfirm, Action onCancel)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		using (ui.Div($"{id}_bg").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(118)
			.Bg(CyberTokens.BackdropDim).CapturePointer())
		{
			using (ui.Column(id).Position(EgoPosition.Absolute)
				.Inset((vpH - h) * 0.5f, (vpW - w) * 0.5f).Size(w, h).Pad(16f, 20f).Gap(10f)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
				.Border(1.5f, CyberTokens.CyanBright).Chamfer(12f, 12f, 12f, 12f))
			{
				ui.Label($"{id}_t", title).Bold().FontSize(16f).Color(CyberTokens.CyanBright);
				CyberPrimitives.CyanGlowDivider(ui, $"{id}_d", w - 40f);

				renderFields();

				using (ui.Div($"{id}_sp").Grow(1f)) { }
				using (ui.Row($"{id}_ft").Width(w - 40f).Justify(EgoJustify.End).Gap(10f))
				{
					if (CyberPrimitives.OvalPillButton(ui, $"{id}_no", "取消", 84f, 34f, fontSize: 12.2f))
						onCancel();
					if (CyberPrimitives.ChamferSlashButton(ui, $"{id}_ok", confirmText, 124f, 34f, primary: true, fontSize: 12.5f))
						onConfirm();
				}
			}
		}
	}

	internal static EgoRect RenderStudioInputSlot(EgoUi ui, string id, string label, string previewValue, float width)
	{
		EgoRect rect = default;
		using (ui.Column(id).Width(width).Gap(3f))
		{
			ui.Label($"{id}_l", label).Bold().FontSize(11.4f).Color(CyberTokens.TextMuted);
			using var box = ui.Row($"{id}_b").Size(width, 32f).Pad(0f, 9f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgInputDark).Border(1.1f, CyberTokens.CyanHairline).Radius(4f);
			ui.Label($"{id}_v", string.IsNullOrEmpty(previewValue) ? "点击输入..." : previewValue)
				.FontSize(12.2f).Color(string.IsNullOrEmpty(previewValue) ? CyberTokens.TextDim : CyberTokens.TextPrimary)
				.Ellipsis().MaxLines(1);
			rect = ui.GetLastRect(box.Id);
		}
		return rect;
	}

	internal static void RenderCategoryRailBtn(
		EgoUi ui, string id, string label, int count, bool active, EgoColor accent, float width, Action onClick)
	{
		using var btn = ui.Row(id).Width(width).Height(34f).Pad(0f, 10f).Gap(6f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(active ? accent.WithAlpha(0.18f) : CyberTokens.BgBlackBtn)
			.HoverBg(active ? accent.WithAlpha(0.24f) : CyberTokens.BgSettingCardHover)
			.Border(active ? 1.4f : 1f, active ? accent : CyberTokens.SilverBorderDim)
			.Radius(5f).Interactive();

		ui.Label($"{id}_l", label).Bold(active).FontSize(12f).Color(active ? accent : CyberTokens.TextPrimary).NoWrap();
		if (count > 0)
			ui.Label($"{id}_c", count.ToString()).FontSize(10.8f).Color(active ? accent : CyberTokens.TextMuted).NoWrap();

		if (btn.Clicked())
			onClick();
	}

	internal static bool SmallGlyphBtn(EgoUi ui, string id, string glyph, float w, float h)
	{
		using var b = ui.Row(id).Size(w, h).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(3f).Interactive();
		ui.Label($"{id}_g", glyph).FontSize(9.5f).Color(CyberTokens.TextPrimary);
		return b.Clicked();
	}
}
