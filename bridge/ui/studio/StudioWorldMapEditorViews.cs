using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Content;
using EgoPro.Backend.World;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Decoupled EgoPro Studio「肉鸽格子大地图编辑器」视图（unified <see cref="CyberTokens"/> styling，无限正交格子，无 3×3 限制，无杂乱斜线）：
/// <list type="bullet">
///   <item><b>左栏</b>：开放都市列表 + 当前都市全部片区格子列表 + <c>保存世界地图</c>；</item>
///   <item><b>中栏</b>：三层可无限扩格的 <b>正交肉鸽格子画布</b>（① 都市格子图 / ② 片区格子图 / ③ 房间格子图），
///     点击任意空格位 <c>+ (x,y)</c> 即刻落位新格子并自动接通正交通道；支持「通道连线」「移动地块」「一键肉鸽生成」「+ 扩格」与「删除地块」；</item>
///   <item><b>右栏</b>：城市 / 片区 / 房间属性检视器（精确 <c>ui.GetLastRect</c> 原生 IME 输入、主题色盘、16:9 背景原画、功能开关与已连通正交边管理）。</item>
/// </list>
/// </summary>
public static class StudioWorldMapEditorViews
{
	private static readonly string[] s_accentSwatches =
		["#38E1FF", "#2DD4BF", "#FBBF24", "#E879F9", "#FB7185", "#4ADEB8", "#FB923C", "#60A5FA"];

	private static readonly (string Key, string Label)[] s_bgPresets =
	[
		("dist_starlight_city", "星辉主城"),
		("dist_home_shop", "旗舰卡店"),
		("dist_academy", "决斗学院"),
		("dist_commercial", "商业大道"),
		("dist_waterfront", "樱溪公园"),
		("dist_amphitheater", "星轨剧场"),
		("dist_observatory", "天文塔台"),
		("dist_workshop", "机械工坊"),
		("dist_harbor", "极光港湾"),
	];

	private static readonly (string Glyph, string Label)[] s_markerPresets =
	[
		("D", "决斗场"),
		("$", "卡店"),
		("B", "可就寝"),
		("T", "磁浮站"),
		("R", "休整区"),
		(".", "普通格"),
	];

	private readonly record struct GridTileItem(
		string Id,
		string Title,
		string Subline,
		string Badge,
		EgoColor Accent,
		int GridX,
		int GridY,
		IReadOnlyList<string> Links);

	public static void RenderWorldMapEditorModule(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		OpenWorldCatalog? catalog,
		float bodyW,
		float bodyH,
		in StudioShellViews.Callbacks cb)
	{
		StudioWorldMapEditorState wm = st.WorldMap;
		if (catalog is null)
		{
			using (ui.Column("wm_empty").Size(bodyW, bodyH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				ui.Label("wm_e_txt", ViewText.Get("ui.studio.studio_world_map_editor.world_map_editor_module.wm_e_txt")).FontSize(14f).Color(CyberTokens.TextMuted);
			return;
		}
		if (string.IsNullOrEmpty(wm.CityName) && catalog.GetCities().Count > 0)
			wm.SyncDraftsFromCatalog(catalog);

		const float pad = 10f;
		const float gap = 10f;
		float innerW = bodyW - pad * 2f;
		float innerH = bodyH - pad * 2f;
		float leftW = Math.Clamp(innerW * 0.185f, 232f, 270f);
		float rightW = Math.Clamp(innerW * 0.235f, 304f, 356f);
		float centerW = MathF.Max(380f, innerW - leftW - rightW - gap * 2f);

		using (ui.Row("wm_root").Size(bodyW, bodyH).Pad(pad).Gap(gap))
		{
			RenderLeftCityAndDistrictPane(ui, host, st, wm, catalog, leftW, innerH, in cb);
			RenderCenterRoguelikeGridCanvasPane(ui, st, wm, catalog, centerW, innerH);
			RenderRightInspectorPane(ui, st, wm, catalog, rightW, innerH);
		}
	}

	// =========================================================================
	// 1. Left Pane: Open-World Cities + Unlimited Districts List + Save .erc
	// =========================================================================

	private static void RenderLeftCityAndDistrictPane(
		EgoUi ui,
		EgoGuiCanvasHost host,
		StudioWorkbenchState st,
		StudioWorldMapEditorState wm,
		OpenWorldCatalog catalog,
		float w,
		float h,
		in StudioShellViews.Callbacks cb)
	{
		float iw = w - 20f;
		IReadOnlyList<EraCityDef> cities = catalog.GetCities();
		IReadOnlyList<EraDistrictDef> dists = catalog.GetDistrictsInCity(wm.SelectedCityId);

		using (ui.Column("wm_left").Size(w, h).Pad(10f).Gap(8f)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 165f)
			.Border(1f, CyberTokens.SilverBorderDim).Radius(9f))
		{
			using (ui.Row("wm_lhdr").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("wm_lt", ViewText.Format("ui.studio.studio_world_map_editor.left_city_and_district_pane.wm_lt", ("count", cities.Count))).FontSize(12.2f).Bold().Color(CyberTokens.LimeBright);
				if (CyberPrimitives.OvalPillButton(ui, "wm_add_city", ViewText.Get("ui.studio.studio_world_map_editor.left_city_and_district_pane.wm_add_city"), 78f, 24f, activeLime: false, fontSize: 10.4f))
					CreateNewCityAtNextFreeCell(st, wm, catalog);
			}

			using (ui.Column("wm_cities").Width(iw).Gap(5f))
			{
				for (int i = 0; i < cities.Count; i++)
				{
					EraCityDef c = cities[i];
					bool sel = string.Equals(c.CityId, wm.SelectedCityId, StringComparison.OrdinalIgnoreCase);
					EgoColor ac = CyberTokens.ReadableAccent(EgoColor.FromHex(c.AccentHex, CyberTokens.CyanBright));
					int dCnt = catalog.GetDistrictsInCity(c.CityId).Count;

					using (var row = ui.Column($"wm_c_{i}").Width(iw).Pad(6f, 9f).Gap(2f)
						.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
						.Border(sel ? 1.5f : 1f, sel ? ac : CyberTokens.SilverBorderDim)
						.Radius(7f).Interactive())
					{
						ui.Label($"wm_cn_{i}", sel ? $"★ {c.Name}" : c.Name).FontSize(11.6f).Bold().Color(sel ? ac : CyberTokens.TextPrimary).MaxLines(1);
						ui.Label($"wm_cs_{i}", ViewText.Format("ui.studio.studio_world_map_editor.left_city_and_district_pane", ("grid_x", c.GridX), ("grid_y", c.GridY), ("d_cnt", dCnt))).FontSize(9.6f).Color(CyberTokens.TextMuted).MaxLines(1);
						if (row.Clicked())
						{
							wm.SelectedCityId = c.CityId;
							wm.SelectedDistrictId = "";
							wm.SelectedRoomId = "";
							wm.LinkSourceNodeId = "";
							wm.InspectorTab = 0;
							wm.SyncDraftsFromCatalog(catalog);
						}
					}
				}
			}

			using (ui.Div("wm_ldiv").Width(iw).Height(1f).Bg(CyberTokens.CyanHairline)) { }

			using (ui.Row("wm_dhdr").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("wm_dt", ViewText.Format("ui.studio.studio_world_map_editor.left_city_and_district_pane.wm_dt", ("count", dists.Count))).FontSize(11.4f).Bold().Color(CyberTokens.TextPrimary);
				ui.Label("wm_dt_sub", ViewText.Get("ui.studio.studio_world_map_editor.left_city_and_district_pane.wm_dt_sub")).FontSize(9.2f).Color(CyberTokens.TextMuted);
			}

			float listH = MathF.Max(110f, h - 122f - cities.Count * 46f);
			EgoClampedScroll.Render(ui, host, "wm_dlist", wm.LeftListScroll, iw, listH, (u, cw) =>
			{
				using (u.Column("wm_dlist_in").Width(cw).Gap(4f))
				{
					for (int i = 0; i < dists.Count; i++)
					{
						EraDistrictDef d = dists[i];
						bool sel = string.Equals(d.DistrictId, wm.SelectedDistrictId, StringComparison.OrdinalIgnoreCase);
						int rCnt = catalog.GetRoomsInDistrict(d.DistrictId).Count;
						EgoColor dac = CyberTokens.ReadableAccent(EgoColor.FromHex(d.AccentHex, CyberTokens.CyanBright));

						using (var dr = u.Row($"wm_dr_{i}").Width(cw).Pad(5f, 8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
							.Border(sel ? 1.3f : 0.9f, sel ? dac : CyberTokens.SilverBorderDim)
							.Radius(6f).Interactive())
						{
							u.Label($"wm_dn_{i}", d.Name).FontSize(10.8f).Bold(sel).Color(sel ? dac : CyberTokens.TextPrimary).MaxLines(1);
							u.Label($"wm_dc_{i}", ViewText.Format("ui.studio.studio_world_map_editor.left_city_and_district_pane.wm_dlist", ("grid_x", d.GridX), ("grid_y", d.GridY), ("r_cnt", rCnt))).FontSize(9.0f).Color(CyberTokens.TextMuted);
							if (dr.Clicked())
							{
								wm.SelectedDistrictId = d.DistrictId;
								wm.SelectedRoomId = "";
								wm.LinkSourceNodeId = "";
								wm.GraphLayer = 1;
								wm.InspectorTab = 1;
								wm.SyncDraftsFromCatalog(catalog);
							}
						}
					}
				}
			});

			using (ui.Div("wm_lsp").Grow(1f)) { }

			string saveLabel = wm.IsDirty ? ViewText.Get("ui.studio.studio_world_map_editor.left_city_and_district_pane.save_label") : ViewText.Get("ui.studio.studio_world_map_editor.left_city_and_district_pane.save_label.2");
			if (CyberPrimitives.OvalPillButton(ui, "wm_save_erc", saveLabel, iw, 34f, activeLime: true, fontSize: 12.0f))
				cb.OnSaveWorldMapErc?.Invoke();
		}
	}

	// =========================================================================
	// 2. Center Pane: Expandable Orthogonal Roguelike Grid-Tile Canvas
	// =========================================================================

	private sealed class RoguelikeGridCorridorsDrawer : IEgoCustomDrawer
	{
		public readonly List<(float X, float Y, float W, float H, bool Selected, bool Horizontal)> Corridors = [];

		public void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect r, float opacity, int zIndex)
		{
			for (int i = 0; i < Corridors.Count; i++)
			{
				var c = Corridors[i];
				EgoColor col = c.Selected ? CyberTokens.LimeBright : CyberTokens.CyanBright;
				var core = new EgoRect(r.X + c.X, r.Y + c.Y, c.W, c.H);
				EgoRect glow = c.Horizontal
					? new EgoRect(core.X, core.Y - 3f, core.Width, core.Height + 6f)
					: new EgoRect(core.X - 3f, core.Y, core.Width + 6f, core.Height);

				drawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = glow,
					FillColor = col.WithAlpha((c.Selected ? 0.28f : 0.16f) * opacity),
					Radius = EgoCornerRadii.All(4f),
					ZIndex = zIndex,
				});
				drawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = core,
					FillColor = col.WithAlpha((c.Selected ? 0.94f : 0.68f) * opacity),
					Radius = EgoCornerRadii.All(2f),
					ZIndex = zIndex + 1,
				});

				// Doorway airlock pip at midpoint
				drawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(core.Center.X - 3.5f, core.Center.Y - 3.5f, 7f, 7f),
					FillColor = CyberTokens.BgVoid,
					BorderColor = col.WithAlpha(0.95f * opacity),
					BorderWidth = 1.2f,
					Radius = EgoCornerRadii.All(2f),
					ZIndex = zIndex + 2,
				});
			}
		}
	}

	private static void RenderCenterRoguelikeGridCanvasPane(
		EgoUi ui,
		StudioWorkbenchState st,
		StudioWorldMapEditorState wm,
		OpenWorldCatalog catalog,
		float w,
		float h)
	{
		float iw = w - 20f;
		EraCityDef? activeCity = catalog.FindCity(wm.SelectedCityId);
		EraDistrictDef? activeDist = catalog.FindDistrict(wm.SelectedDistrictId);

		using (ui.Column("wm_center").Size(w, h).Pad(10f).Gap(8f)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 165f)
			.Border(1f, CyberTokens.SilverBorderDim).Radius(9f))
		{
			// Row 1: Layer Switcher Tabs + Roguelike Grid Tools
			using (ui.Row("wm_ctop").Width(iw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				using (ui.Row("wm_ltabs").Gap(5f).Align(EgoAlign.Center))
				{
					DrawLayerTab(ui, "wm_gl0", ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_gl0"), wm.GraphLayer == 0, () => { wm.GraphLayer = 0; wm.InspectorTab = 0; wm.LinkSourceNodeId = ""; });
					DrawLayerTab(ui, "wm_gl1", ViewText.Format("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_gl1", ("value", activeCity?.Name ?? "城市")), wm.GraphLayer == 1, () => { wm.GraphLayer = 1; wm.InspectorTab = 1; wm.LinkSourceNodeId = ""; });
					DrawLayerTab(ui, "wm_gl2", ViewText.Format("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_gl2", ("value", activeDist?.Name ?? "片区")), wm.GraphLayer == 2, () => { wm.GraphLayer = 2; wm.InspectorTab = 2; wm.LinkSourceNodeId = ""; });
				}

				using (ui.Row("wm_gacts").Gap(4f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.OvalPillButton(ui, "wm_btn_link", wm.EditTool == 1 ? ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_link") : ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_link.2"), 72f, 25f, activeLime: wm.EditTool == 1, fontSize: 10.0f))
					{
						wm.EditTool = wm.EditTool == 1 ? 0 : 1;
						wm.LinkSourceNodeId = "";
						st.ShowToast(wm.EditTool == 1 ? ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane") : ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.2"));
					}

					if (CyberPrimitives.OvalPillButton(ui, "wm_btn_move", wm.EditTool == 2 ? ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_move") : ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_move.2"), 72f, 25f, activeLime: wm.EditTool == 2, fontSize: 10.0f))
					{
						wm.EditTool = wm.EditTool == 2 ? 0 : 2;
						wm.LinkSourceNodeId = "";
						st.ShowToast(wm.EditTool == 2 ? ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.3") : ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.4"));
					}

					if (CyberPrimitives.OvalPillButton(ui, "wm_btn_rl", ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_rl"), 68f, 25f, activeLime: false, fontSize: 10.0f))
					{
						wm.RoguelikeSeedCounter += 17;
						if (catalog.GenerateProceduralRoguelikeGridForLayer(wm.GraphLayer, wm.SelectedCityId, wm.SelectedDistrictId, wm.RoguelikeSeedCounter))
						{
							wm.IsDirty = true;
							wm.SyncDraftsFromCatalog(catalog);
							st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.5", ("roguelike_seed_counter", wm.RoguelikeSeedCounter)));
						}
					}

					if (CyberPrimitives.OvalPillButton(ui, "wm_btn_exp", ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_exp"), 56f, 25f, activeLime: false, fontSize: 10.0f))
					{
						wm.GridExpandBonus = (wm.GridExpandBonus + 1) % 3;
						st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.6", ("value", wm.GridExpandBonus + 1)));
					}

					if (CyberPrimitives.OvalPillButton(ui, "wm_btn_del", ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.wm_btn_del"), 52f, 25f, activeLime: false, fontSize: 10.0f))
					{
						DeleteSelectedTile(st, wm, catalog);
					}
				}
			}

			// Row 2: Contextual Guide Strip
			string guideTxt = wm.EditTool switch
			{
				1 => string.IsNullOrEmpty(wm.LinkSourceNodeId)
					? ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.guide_txt")
					: ViewText.Format("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.guide_txt.2", ("link_source_node_id", wm.LinkSourceNodeId)),
				2 => ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.guide_txt.3"),
				_ => ViewText.Get("ui.studio.studio_world_map_editor.center_roguelike_grid_canvas_pane.guide_txt.4"),
			};
			ui.Label("wm_guide", guideTxt).Width(iw).FontSize(10.0f).Color(wm.EditTool != 0 ? CyberTokens.LimeBright : CyberTokens.TextMuted).MaxLines(1);

			// Row 3: Expandable Orthogonal Roguelike Grid Canvas (IEgoCustomDrawer corridors + Absolute EgoGui Tiles!)
			float canvasH = MathF.Max(260f, h - 78f);
			using (ui.Div("wm_canvas_box").Size(iw, canvasH).Bg(CyberTokens.BgVoid).Border(1.2f, CyberTokens.CyanHairline).Radius(10f).Overflow(EgoOverflow.Hidden))
			{
				RenderInteractiveRoguelikeGrid(ui, st, wm, catalog, iw, canvasH);
			}
		}
	}

	private static void RenderInteractiveRoguelikeGrid(
		EgoUi ui,
		StudioWorkbenchState st,
		StudioWorldMapEditorState wm,
		OpenWorldCatalog catalog,
		float canvasW,
		float canvasH)
	{
		var items = new List<GridTileItem>();
		string selectedId = "";
		if (wm.GraphLayer == 0)
		{
			selectedId = wm.SelectedCityId;
			foreach (EraCityDef c in catalog.GetCities())
			{
				int dCnt = catalog.GetDistrictsInCity(c.CityId).Count;
				items.Add(new GridTileItem(
					c.CityId, c.Name, ViewText.Format("ui.studio.studio_world_map_editor.interactive_roguelike_grid", ("grid_x", c.GridX), ("grid_y", c.GridY), ("d_cnt", dCnt), ("travel_minutes", c.TravelMinutes)), "",
					CyberTokens.ReadableAccent(EgoColor.FromHex(c.AccentHex, CyberTokens.CyanBright)),
					c.GridX, c.GridY, c.ResolvedLinks));
			}
		}
		else if (wm.GraphLayer == 1)
		{
			selectedId = wm.SelectedDistrictId;
			foreach (EraDistrictDef d in catalog.GetDistrictsInCity(wm.SelectedCityId))
			{
				int rCnt = catalog.GetRoomsInDistrict(d.DistrictId).Count;
				items.Add(new GridTileItem(
					d.DistrictId, d.Name, ViewText.Format("ui.studio.studio_world_map_editor.interactive_roguelike_grid.2", ("grid_x", d.GridX), ("grid_y", d.GridY), ("r_cnt", rCnt), ("count", d.ResolvedLinks.Count)), "",
					CyberTokens.ReadableAccent(EgoColor.FromHex(d.AccentHex, CyberTokens.CyanBright)),
					d.GridX, d.GridY, d.ResolvedLinks));
			}
		}
		else
		{
			selectedId = wm.SelectedRoomId;
			foreach (EraRoomDef r in catalog.GetRoomsInDistrict(wm.SelectedDistrictId))
			{
				EgoColor rc = r.CanSleep ? CyberTokens.Violet : (r.HasShop ? CyberTokens.Gold : (r.IsTransitHub ? CyberTokens.Mint : CyberTokens.CyanBright));
				string flags = $"{(r.CanSleep ? "就寝 " : "")}{(r.HasShop ? "卡店 " : "")}{(r.IsTransitHub ? "磁浮 " : "")}".Trim();
				items.Add(new GridTileItem(
					r.RoomId, r.Name, string.IsNullOrEmpty(flags) ? ViewText.Format("ui.studio.studio_world_map_editor.interactive_roguelike_grid.3", ("grid_x", r.GridX), ("grid_y", r.GridY), ("count", r.ResolvedLinks.Count)) : $"({r.GridX},{r.GridY}) · {flags}", $"[{r.MarkerGlyph}]",
					rc, r.GridX, r.GridY, r.ResolvedLinks));
			}
		}

		// Compute expandable grid bounds: always shows existing nodes + open frontier border (at least 5×4 for districts, 4×3 for cities/rooms!)
		int minGx = items.Count > 0 ? items.Min(static t => t.GridX) : 0;
		int maxGx = items.Count > 0 ? items.Max(static t => t.GridX) : 2;
		int minGy = items.Count > 0 ? items.Min(static t => t.GridY) : 0;
		int maxGy = items.Count > 0 ? items.Max(static t => t.GridY) : 2;

		int padBorder = wm.GridExpandBonus;
		int startGx = Math.Min(0, minGx) - padBorder;
		int startGy = Math.Min(0, minGy) - padBorder;
		int minCols = wm.GraphLayer == 1 ? 5 : 4;
		int minRows = wm.GraphLayer == 1 ? 4 : 3;
		int cols = Math.Max(minCols, (maxGx - startGx + 1) + 1 + padBorder);
		int rows = Math.Max(minRows, (maxGy - startGy + 1) + 1 + padBorder);
		// Keep grid cells crisp and legible
		cols = Math.Min(cols, 7);
		rows = Math.Min(rows, 5);

		const float padX = 16f;
		const float padY = 14f;
		float gapX = cols >= 6 ? 16f : 20f;
		float gapY = rows >= 5 ? 14f : 18f;
		float cellW = MathF.Max(78f, (canvasW - padX * 2f - gapX * (cols - 1)) / cols);
		float cellH = MathF.Max(54f, (canvasH - padY * 2f - gapY * (rows - 1)) / rows);
		cellW = MathF.Min(cellW, 166f);
		cellH = MathF.Min(cellH, 92f);

		float totalW = cols * cellW + (cols - 1) * gapX;
		float totalH = rows * cellH + (rows - 1) * gapY;
		float originX = (canvasW - totalW) * 0.5f;
		float originY = (canvasH - totalH) * 0.5f;

		var byCoord = new Dictionary<(int X, int Y), GridTileItem>(items.Count);
		var byId = new Dictionary<string, GridTileItem>(items.Count, StringComparer.OrdinalIgnoreCase);
		var localRects = new Dictionary<string, EgoRect>(items.Count, StringComparer.OrdinalIgnoreCase);

		for (int i = 0; i < items.Count; i++)
		{
			GridTileItem t = items[i];
			byId[t.Id] = t;
			byCoord[(t.GridX, t.GridY)] = t;
			int col = t.GridX - startGx;
			int row = t.GridY - startGy;
			if (col >= 0 && col < cols && row >= 0 && row < rows)
				localRects[t.Id] = new EgoRect(originX + col * (cellW + gapX), originY + row * (cellH + gapY), cellW, cellH);
		}

		// Pass 1: Draw Crisp 90° Orthogonal Doorway Corridors via native IEgoCustomDrawer (strictly behind tiles!)
		var drawerBox = ui.UseManagedState<RoguelikeGridCorridorsDrawer?>(null);
		drawerBox.Value ??= new RoguelikeGridCorridorsDrawer();
		var drawer = drawerBox.Value;
		drawer.Corridors.Clear();

		const float barThick = 4.2f;
		for (int i = 0; i < items.Count; i++)
		{
			GridTileItem a = items[i];
			if (!localRects.TryGetValue(a.Id, out EgoRect rA)) continue;
			for (int j = 0; j < a.Links.Count; j++)
			{
				string targetId = a.Links[j];
				if (string.Compare(a.Id, targetId, StringComparison.OrdinalIgnoreCase) >= 0) continue;
				if (!byId.TryGetValue(targetId, out GridTileItem b) || !localRects.TryGetValue(b.Id, out EgoRect rB)) continue;

				int dx = b.GridX - a.GridX;
				int dy = b.GridY - a.GridY;
				if (Math.Abs(dx) + Math.Abs(dy) != 1) continue; // Strict orthogonal corridors!

				bool touchesSel = string.Equals(a.Id, selectedId, StringComparison.OrdinalIgnoreCase) ||
								  string.Equals(b.Id, selectedId, StringComparison.OrdinalIgnoreCase);
				if (dx != 0)
				{
					float x0 = MathF.Min(rA.Right, rB.Right) - 1f;
					float x1 = MathF.Max(rA.X, rB.X) + 1f;
					drawer.Corridors.Add((x0, rA.Center.Y - barThick * 0.5f, MathF.Max(4f, x1 - x0), barThick, touchesSel, true));
				}
				else
				{
					float y0 = MathF.Min(rA.Bottom, rB.Bottom) - 1f;
					float y1 = MathF.Max(rA.Y, rB.Y) + 1f;
					drawer.Corridors.Add((rA.Center.X - barThick * 0.5f, y0, barThick, MathF.Max(4f, y1 - y0), touchesSel, false));
				}
			}
		}

		ui.CustomDraw("wm_ortho_corridors", drawer).Size(canvasW, canvasH);

		// Pass 2: Render Interactive Grid Cells (Occupied Tiles + Clickable Empty '+' Slots!)
		for (int ry = 0; ry < rows; ry++)
		{
			for (int rx = 0; rx < cols; rx++)
			{
				int gx = startGx + rx;
				int gy = startGy + ry;
				float left = originX + rx * (cellW + gapX);
				float top = originY + ry * (cellH + gapY);

				if (byCoord.TryGetValue((gx, gy), out GridTileItem tile))
				{
					bool isSel = string.Equals(tile.Id, selectedId, StringComparison.OrdinalIgnoreCase);
					bool isLinkSrc = wm.EditTool == 1 && string.Equals(tile.Id, wm.LinkSourceNodeId, StringComparison.OrdinalIgnoreCase);

					EgoColor brd = isLinkSrc ? CyberTokens.LimeBright : (isSel ? tile.Accent : tile.Accent.WithAlpha(0.55f));
					EgoColor fill = isSel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn;

					using (var card = ui.Column($"wm_gt_{wm.GraphLayer}_{rx}_{ry}")
						.Position(EgoPosition.Absolute).Inset(top, left).Size(cellW, cellH)
						.Pad(6f, 8f).Gap(3f).Justify(EgoJustify.SpaceBetween)
						.Bg(fill).Border(isSel || isLinkSrc ? 1.8f : 1.1f, brd).Radius(9f).Overflow(EgoOverflow.Hidden).Interactive())
					{
						using (ui.Row($"wm_gth_{rx}_{ry}").Width(cellW - 16f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(4f))
						{
							using (ui.Row($"wm_gthl_{rx}_{ry}").Gap(4f).Align(EgoAlign.Center))
							{
								using (ui.Div($"wm_gtd_{rx}_{ry}").Size(7f, 7f).Bg(isLinkSrc ? CyberTokens.LimeBright : tile.Accent).Radius(3.5f)) { }
								ui.Label($"wm_gtt_{rx}_{ry}", tile.Title).FontSize(10.6f).Bold().Color(isSel ? tile.Accent : CyberTokens.TextPrimary).MaxLines(1);
							}
							if (!string.IsNullOrEmpty(tile.Badge))
								ui.Label($"wm_gtb_{rx}_{ry}", tile.Badge).FontSize(8.4f).Color(CyberTokens.TextMuted).MaxLines(1);
						}

						ui.Label($"wm_gts_{rx}_{ry}", tile.Subline).Width(cellW - 16f).FontSize(8.9f).Color(CyberTokens.TextMuted).MaxLines(1);

						if (card.Clicked())
							HandleOccupiedTileClick(st, wm, catalog, tile);
					}
				}
				else
				{
					// Clickable Empty Roguelike Grid Slot ('+ (gx,gy)' to stamp new tile OR snap-move!)
					bool moveTarget = wm.EditTool == 2;
					using (var slot = ui.Column($"wm_ge_{wm.GraphLayer}_{rx}_{ry}")
						.Position(EgoPosition.Absolute).Inset(top, left).Size(cellW, cellH)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(2f)
						.Bg(moveTarget ? CyberTokens.LimeSelectedTint.WithAlpha(0.18f) : CyberTokens.BgModalBot.WithAlpha(0.32f))
						.Border(1f, moveTarget ? CyberTokens.LimeBright.WithAlpha(0.55f) : CyberTokens.SilverBorderDim.WithAlpha(0.28f))
						.Radius(9f).Interactive())
					{
						ui.Label($"wm_ge_p_{rx}_{ry}", moveTarget ? ViewText.Get("ui.studio.studio_world_map_editor.interactive_roguelike_grid.4") : ViewText.Get("ui.studio.studio_world_map_editor.interactive_roguelike_grid.5")).FontSize(9.8f).Bold(moveTarget).Color(moveTarget ? CyberTokens.LimeBright : CyberTokens.TextDim);
						ui.Label($"wm_ge_c_{rx}_{ry}", $"({gx},{gy})").FontSize(8.4f).Color(CyberTokens.TextDim.WithAlpha(0.75f));

						if (slot.Clicked())
							HandleEmptyCellClick(st, wm, catalog, gx, gy);
					}
				}
			}
		}
	}

	private static void HandleOccupiedTileClick(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, GridTileItem tile)
	{
		if (wm.EditTool == 1)
		{
			if (string.IsNullOrEmpty(wm.LinkSourceNodeId))
			{
				wm.LinkSourceNodeId = tile.Id;
				return;
			}
			if (string.Equals(wm.LinkSourceNodeId, tile.Id, StringComparison.OrdinalIgnoreCase))
			{
				wm.LinkSourceNodeId = "";
				return;
			}

			// Enforce crisp orthogonal corridors!
			(int sx, int sy) = GetTileGridPos(wm, catalog, wm.LinkSourceNodeId);
			if (Math.Abs(sx - tile.GridX) + Math.Abs(sy - tile.GridY) != 1)
			{
				st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.handle_occupied_tile_click"));
				wm.LinkSourceNodeId = tile.Id;
				return;
			}

			bool added = wm.GraphLayer switch
			{
				0 => catalog.ToggleCityLink(wm.LinkSourceNodeId, tile.Id),
				1 => catalog.ToggleDistrictLink(wm.LinkSourceNodeId, tile.Id),
				_ => catalog.ToggleRoomLink(wm.LinkSourceNodeId, tile.Id),
			};
			wm.IsDirty = true;
			st.ShowToast(added ? ViewText.Format("ui.studio.studio_world_map_editor.handle_occupied_tile_click.2", ("link_source_node_id", wm.LinkSourceNodeId), ("id", tile.Id)) : ViewText.Format("ui.studio.studio_world_map_editor.handle_occupied_tile_click.3", ("link_source_node_id", wm.LinkSourceNodeId), ("id", tile.Id)));
			wm.LinkSourceNodeId = "";
			return;
		}

		SelectTileOnLayer(wm, catalog, tile.Id);
	}

	private static void HandleEmptyCellClick(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, int gx, int gy)
	{
		if (wm.EditTool == 2)
		{
			bool moved = wm.GraphLayer switch
			{
				0 => !string.IsNullOrEmpty(wm.SelectedCityId) && catalog.MoveCityGrid(wm.SelectedCityId, gx, gy),
				1 => !string.IsNullOrEmpty(wm.SelectedDistrictId) && catalog.MoveDistrictGrid(wm.SelectedDistrictId, gx, gy),
				_ => !string.IsNullOrEmpty(wm.SelectedRoomId) && catalog.MoveRoomGrid(wm.SelectedRoomId, gx, gy),
			};
			if (moved)
			{
				wm.IsDirty = true;
				wm.SyncDraftsFromCatalog(catalog);
				st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.handle_empty_cell_click", ("gx", gx), ("gy", gy)));
			}
			return;
		}

		// Stamp brand-new City / District / Room directly into (gx, gy) and auto-connect orthogonal neighbors!
		if (wm.GraphLayer == 0)
			CreateNewCityAt(st, wm, catalog, gx, gy);
		else if (wm.GraphLayer == 1)
			CreateNewDistrictAt(st, wm, catalog, gx, gy);
		else
			CreateNewRoomAt(st, wm, catalog, gx, gy);
	}

	private static (int X, int Y) GetTileGridPos(StudioWorldMapEditorState wm, OpenWorldCatalog catalog, string id)
	{
		if (wm.GraphLayer == 0)
		{
			var c = catalog.FindCity(id);
			return c is not null ? (c.GridX, c.GridY) : (0, 0);
		}
		if (wm.GraphLayer == 1)
		{
			var d = catalog.FindDistrict(id);
			return d is not null ? (d.GridX, d.GridY) : (0, 0);
		}
		var r = catalog.FindRoom(id);
		return r is not null ? (r.GridX, r.GridY) : (0, 0);
	}

	private static void SelectTileOnLayer(StudioWorldMapEditorState wm, OpenWorldCatalog catalog, string nodeId)
	{
		if (wm.GraphLayer == 0) { wm.SelectedCityId = nodeId; wm.InspectorTab = 0; }
		else if (wm.GraphLayer == 1) { wm.SelectedDistrictId = nodeId; wm.InspectorTab = 1; }
		else { wm.SelectedRoomId = nodeId; wm.InspectorTab = 2; }
		wm.SyncDraftsFromCatalog(catalog);
	}

	// =========================================================================
	// 3. Right Pane: Structured Inspector (City / District / Room + Corridors)
	// =========================================================================

	private static void RenderRightInspectorPane(
		EgoUi ui,
		StudioWorkbenchState st,
		StudioWorldMapEditorState wm,
		OpenWorldCatalog catalog,
		float w,
		float h)
	{
		float iw = w - 20f;
		using (ui.Column("wm_right").Size(w, h).Pad(10f).Gap(8f)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 165f)
			.Border(1f, CyberTokens.SilverBorderDim).Radius(9f))
		{
			float tabW = (iw - 10f) / 3f;
			using (ui.Row("wm_itabs").Width(iw).Gap(5f))
			{
				DrawInspTab(ui, "wm_it0", ViewText.Get("ui.studio.studio_world_map_editor.right_inspector_pane.wm_it0"), wm.InspectorTab == 0, tabW, () => { wm.InspectorTab = 0; wm.GraphLayer = 0; });
				DrawInspTab(ui, "wm_it1", ViewText.Get("ui.studio.studio_world_map_editor.right_inspector_pane.wm_it1"), wm.InspectorTab == 1, tabW, () => { wm.InspectorTab = 1; wm.GraphLayer = 1; });
				DrawInspTab(ui, "wm_it2", ViewText.Get("ui.studio.studio_world_map_editor.right_inspector_pane.wm_it2"), wm.InspectorTab == 2, tabW, () => { wm.InspectorTab = 2; wm.GraphLayer = 2; });
			}

			using (ui.Div("wm_idiv").Width(iw).Height(1f).Bg(CyberTokens.CyanHairline)) { }

			if (wm.InspectorTab == 0) RenderCityInspector(ui, st, wm, catalog, iw);
			else if (wm.InspectorTab == 1) RenderDistrictInspector(ui, st, wm, catalog, iw);
			else RenderRoomInspector(ui, st, wm, catalog, iw);

			using (ui.Div("wm_sp").Grow(1f)) { }

			ui.Label("wm_hint", ViewText.Get("ui.studio.studio_world_map_editor.right_inspector_pane.wm_hint")).Width(iw).FontSize(9.8f).Color(CyberTokens.TextDim).MaxLines(2);
		}
	}

	private static void RenderCityInspector(EgoUi ui, StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, float iw)
	{
		EraCityDef? cur = catalog.FindCity(wm.SelectedCityId);
		ui.Label("wm_ci_id", ViewText.Format("ui.studio.studio_world_map_editor.city_inspector.wm_ci_id", ("selected_city_id", wm.SelectedCityId), ("city_grid_x", wm.CityGridX), ("city_grid_y", wm.CityGridY))).FontSize(10.2f).Color(CyberTokens.CyanBright).MaxLines(1);
		wm.CityNameRect = DrawNativeInputSlot(ui, "wm_ci_nm", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_nm"), iw);
		wm.CitySubtitleRect = DrawNativeInputSlot(ui, "wm_ci_sub", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_sub"), iw);
		wm.CityRegionRect = DrawNativeInputSlot(ui, "wm_ci_reg", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_reg"), iw);
		wm.CityDescRect = DrawNativeInputSlot(ui, "wm_ci_dsc", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_dsc"), iw, 38f);

		ui.Label("wm_ci_col_l", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_col_l")).FontSize(10.4f).Bold().Color(CyberTokens.TextMuted);
		DrawColorSwatches(ui, "wm_ci_sw", wm.CityAccent, iw, c => { wm.CityAccent = c; wm.IsDirty = true; });

		RenderInspectorLinksSection(ui, st, ViewText.Get("ui.studio.studio_world_map_editor.city_inspector"), cur?.ResolvedLinks ?? [], id => catalog.FindCity(id)?.Name ?? id,
			targetId => { catalog.ToggleCityLink(wm.SelectedCityId, targetId); wm.IsDirty = true; }, iw);

		if (CyberPrimitives.OvalPillButton(ui, "wm_ci_apply", ViewText.Get("ui.studio.studio_world_map_editor.city_inspector.wm_ci_apply"), iw, 32f, activeLime: true, fontSize: 11.4f))
		{
			catalog.UpsertCity(new EraCityDef(
				wm.SelectedCityId, wm.CityName, wm.CitySubtitle, wm.CityRegion, wm.CityAccent,
				cur?.IconKey ?? "compass", wm.CityTravelMinutes, wm.CityDesc, cur?.SortOrder ?? 0, "",
				cur?.ResolvedNodeX ?? 0.5f, cur?.ResolvedNodeY ?? 0.5f, cur?.ResolvedLinks ?? [], wm.CityGridX, wm.CityGridY));
			wm.IsDirty = true;
			st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.city_inspector.2", ("city_name", wm.CityName)));
		}
	}

	private static void RenderDistrictInspector(EgoUi ui, StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, float iw)
	{
		EraDistrictDef? cur = catalog.FindDistrict(wm.SelectedDistrictId);
		if (cur is null)
		{
			ui.Label("wm_di_none", ViewText.Get("ui.studio.studio_world_map_editor.district_inspector.wm_di_none")).Width(iw).FontSize(11.2f).Color(CyberTokens.TextMuted).MaxLines(2);
			return;
		}
		ui.Label("wm_di_id", ViewText.Format("ui.studio.studio_world_map_editor.district_inspector.wm_di_id", ("district_id", cur.DistrictId), ("grid_x", cur.GridX), ("grid_y", cur.GridY))).FontSize(10.2f).Color(CyberTokens.CyanBright).MaxLines(1);
		wm.DistNameRect = DrawNativeInputSlot(ui, "wm_di_nm", ViewText.Get("ui.studio.studio_world_map_editor.district_inspector.wm_di_nm"), iw);
		wm.DistSubtitleRect = DrawNativeInputSlot(ui, "wm_di_sub", ViewText.Get("ui.studio.studio_world_map_editor.district_inspector.wm_di_sub"), iw);

		ui.Label("wm_di_col_l", ViewText.Get("ui.studio.studio_world_map_editor.district_inspector.wm_di_col_l")).FontSize(10.4f).Bold().Color(CyberTokens.TextMuted);
		DrawColorSwatches(ui, "wm_di_sw", wm.DistAccent, iw, c => { wm.DistAccent = c; wm.IsDirty = true; });

		ui.Label("wm_di_bg_l", ViewText.Format("ui.studio.studio_world_map_editor.district_inspector.wm_di_bg_l", ("dist_bg_key", wm.DistBgKey))).FontSize(10.4f).Bold().Color(CyberTokens.TextMuted);
		float bw = (iw - 12f) / 3f;
		for (int row = 0; row < 3; row++)
		{
			using (ui.Row($"wm_bg_r_{row}").Width(iw).Gap(6f))
			{
				for (int col = 0; col < 3; col++)
				{
					int idx = row * 3 + col;
					var (bgKey, bgLbl) = s_bgPresets[idx];
					bool act = string.Equals(wm.DistBgKey, bgKey, StringComparison.OrdinalIgnoreCase);
					if (DrawMiniChip(ui, $"wm_bg_{idx}", bgLbl, act, bw)) { wm.DistBgKey = bgKey; wm.IsDirty = true; }
				}
			}
		}

		RenderInspectorLinksSection(ui, st, ViewText.Get("ui.studio.studio_world_map_editor.district_inspector"), cur.ResolvedLinks, id => catalog.FindDistrict(id)?.Name ?? id,
			targetId => { catalog.ToggleDistrictLink(cur.DistrictId, targetId); wm.IsDirty = true; }, iw);

		if (CyberPrimitives.OvalPillButton(ui, "wm_di_apply", ViewText.Get("ui.studio.studio_world_map_editor.district_inspector.wm_di_apply"), iw, 32f, activeLime: true, fontSize: 11.4f))
		{
			catalog.UpsertDistrict(new EraDistrictDef(
				cur.DistrictId, cur.CityId, wm.DistName, wm.DistSubtitle, wm.DistAccent,
				wm.DistBgKey, cur.GridX, cur.GridY, cur.EntryRoomId, cur.SortOrder, "",
				cur.ResolvedNodeX, cur.ResolvedNodeY, cur.ResolvedLinks));
			wm.IsDirty = true;
			st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.district_inspector.2", ("dist_name", wm.DistName)));
		}
	}

	private static void RenderRoomInspector(EgoUi ui, StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, float iw)
	{
		EraRoomDef? cur = catalog.FindRoom(wm.SelectedRoomId);
		if (cur is null)
		{
			ui.Label("wm_ri_none", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_none")).Width(iw).FontSize(11.2f).Color(CyberTokens.TextMuted).MaxLines(2);
			return;
		}

		ui.Label("wm_ri_id", ViewText.Format("ui.studio.studio_world_map_editor.room_inspector.wm_ri_id", ("room_id", cur.RoomId), ("grid_x", cur.GridX), ("grid_y", cur.GridY))).FontSize(10.2f).Color(CyberTokens.CyanBright).MaxLines(1);
		wm.RoomNameRect = DrawNativeInputSlot(ui, "wm_ri_nm", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_nm"), iw);
		wm.RoomDescRect = DrawNativeInputSlot(ui, "wm_ri_dsc", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_dsc"), iw, 46f);

		ui.Label("wm_ri_mk_l", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_mk_l")).FontSize(10.4f).Bold().Color(CyberTokens.TextMuted);
		float mw = (iw - 12f) / 3f;
		for (int row = 0; row < 2; row++)
		{
			using (ui.Row($"wm_mk_r_{row}").Width(iw).Gap(6f))
			{
				for (int col = 0; col < 3; col++)
				{
					int idx = row * 3 + col;
					var (g, lbl) = s_markerPresets[idx];
					bool act = string.Equals(wm.RoomMarker, g, StringComparison.OrdinalIgnoreCase);
					if (DrawMiniChip(ui, $"wm_mk_{idx}", $"[{g}] {lbl}", act, mw)) { wm.RoomMarker = g; wm.IsDirty = true; }
				}
			}
		}

		ui.Label("wm_ri_fl_l", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_fl_l")).FontSize(10.4f).Bold().Color(CyberTokens.TextMuted);
		float fw = (iw - 12f) / 3f;
		using (ui.Row("wm_fl_row").Width(iw).Gap(6f))
		{
			if (DrawMiniChip(ui, "wm_fl_slp", wm.RoomCanSleep ? ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_slp") : ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_slp.2"), wm.RoomCanSleep, fw)) { wm.RoomCanSleep = !wm.RoomCanSleep; wm.IsDirty = true; }
			if (DrawMiniChip(ui, "wm_fl_shp", wm.RoomHasShop ? ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_shp") : ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_shp.2"), wm.RoomHasShop, fw)) { wm.RoomHasShop = !wm.RoomHasShop; wm.IsDirty = true; }
			if (DrawMiniChip(ui, "wm_fl_trn", wm.RoomIsTransit ? ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_trn") : ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_fl_trn.2"), wm.RoomIsTransit, fw)) { wm.RoomIsTransit = !wm.RoomIsTransit; wm.IsDirty = true; }
		}

		RenderInspectorLinksSection(ui, st, ViewText.Get("ui.studio.studio_world_map_editor.room_inspector"), cur.ResolvedLinks, id => catalog.FindRoom(id)?.Name ?? id,
			targetId => { catalog.ToggleRoomLink(cur.RoomId, targetId); wm.IsDirty = true; }, iw);

		if (CyberPrimitives.OvalPillButton(ui, "wm_ri_apply", ViewText.Get("ui.studio.studio_world_map_editor.room_inspector.wm_ri_apply"), iw, 32f, activeLime: true, fontSize: 11.4f))
		{
			catalog.UpsertRoom(new EraRoomDef(
				cur.RoomId, cur.DistrictId, wm.RoomName, wm.RoomDesc, cur.GridX, cur.GridY,
				wm.RoomMarker, wm.RoomCanSleep, wm.RoomHasShop, wm.RoomIsTransit, "",
				cur.ResolvedNodeX, cur.ResolvedNodeY, cur.ResolvedLinks));
			wm.IsDirty = true;
			st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.room_inspector.2", ("room_name", wm.RoomName)));
		}
	}

	private static void RenderInspectorLinksSection(
		EgoUi ui,
		StudioWorkbenchState st,
		string title,
		IReadOnlyList<string> links,
		Func<string, string> labelOf,
		Action<string> onRemove,
		float iw)
	{
		ui.Label("wm_lk_h", $"{title} ({links.Count})").FontSize(10.2f).Bold().Color(CyberTokens.TextMuted);
		if (links.Count == 0)
		{
			ui.Label("wm_lk_e", ViewText.Get("ui.studio.studio_world_map_editor.inspector_links_section.wm_lk_e")).Width(iw).FontSize(9.6f).Color(CyberTokens.TextDim).MaxLines(1);
			return;
		}

		int shown = Math.Min(6, links.Count);
		float chipW = (iw - 6f) * 0.5f;
		for (int i = 0; i < shown; i += 2)
		{
			using (ui.Row($"wm_lkr_{i}").Width(iw).Gap(6f))
			{
				for (int c = 0; c < 2 && i + c < shown; c++)
				{
					string tid = links[i + c];
					if (DrawMiniChip(ui, $"wm_lk_{i + c}", $"═ {labelOf(tid)} ×", false, chipW))
					{
						onRemove(tid);
						st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.inspector_links_section", ("label_of", labelOf(tid))));
					}
				}
			}
		}
	}

	// =========================================================================
	// Grid Tile Creation & Deletion Helpers (Auto-connects Orthogonal Neighbors!)
	// =========================================================================

	private static void CreateNewCityAtNextFreeCell(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog)
	{
		var used = catalog.GetCities().Select(static c => (c.GridX, c.GridY)).ToHashSet();
		for (int gx = 0; gx <= 6; gx++)
		{
			for (int gy = 0; gy <= 4; gy++)
			{
				if (!used.Contains((gx, gy)))
				{
					CreateNewCityAt(st, wm, catalog, gx, gy);
					return;
				}
			}
		}
	}

	private static void CreateNewCityAt(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, int gx, int gy)
	{
		int n = catalog.GetCities().Count + 1;
		string newId = $"city_custom_{n}";
		catalog.UpsertCity(new EraCityDef(newId, ViewText.Format("ui.studio.studio_world_map_editor.create_new_city_at", ("n", n)), ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.2"), ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.3"), "#38E1FF", "compass", 30, ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.4"), n - 1, "", 0.5f, 0.5f, [], gx, gy));
		foreach (EraCityDef nb in catalog.GetCities().Where(c => c.CityId != newId && Math.Abs(c.GridX - gx) + Math.Abs(c.GridY - gy) == 1))
			catalog.ToggleCityLink(newId, nb.CityId);

		string dId = $"dist_{newId}_hub";
		string rId = $"room_{newId}_plaza";
		catalog.UpsertDistrict(new EraDistrictDef(dId, newId, ViewText.Format("ui.studio.studio_world_map_editor.create_new_city_at.5", ("n", n)), ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.6"), "#38BDF8", "dist_starlight_city", 1, 1, rId, 0, "", 0.5f, 0.5f, []));
		catalog.UpsertRoom(new EraRoomDef(rId, dId, ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.7"), ViewText.Get("ui.studio.studio_world_map_editor.create_new_city_at.8"), 1, 1, "T", false, true, true, "", 0.5f, 0.5f, []));

		wm.SelectedCityId = newId;
		wm.SelectedDistrictId = dId;
		wm.SelectedRoomId = rId;
		wm.IsDirty = true;
		wm.SyncDraftsFromCatalog(catalog);
		st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.create_new_city_at.9", ("gx", gx), ("gy", gy), ("n", n)));
	}

	private static void CreateNewDistrictAt(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, int gx, int gy)
	{
		var existing = catalog.GetDistrictsInCity(wm.SelectedCityId);
		int n = existing.Count + 1;
		string newId = $"dist_{wm.SelectedCityId}_g{gx}_{gy}_{n}";
		string rId = $"room_{newId}_entry";
		catalog.UpsertDistrict(new EraDistrictDef(newId, wm.SelectedCityId, ViewText.Format("ui.studio.studio_world_map_editor.create_new_district_at", ("n", n)), ViewText.Get("ui.studio.studio_world_map_editor.create_new_district_at.2"), s_accentSwatches[n % s_accentSwatches.Length], "dist_starlight_city", gx, gy, rId, n - 1, "", 0.5f, 0.5f, []));
		catalog.UpsertRoom(new EraRoomDef(rId, newId, ViewText.Format("ui.studio.studio_world_map_editor.create_new_district_at.3", ("n", n)), ViewText.Get("ui.studio.studio_world_map_editor.create_new_district_at.4"), 1, 1, "D", false, false, true, "", 0.5f, 0.5f, []));

		foreach (EraDistrictDef nb in existing.Where(d => Math.Abs(d.GridX - gx) + Math.Abs(d.GridY - gy) == 1))
			catalog.ToggleDistrictLink(newId, nb.DistrictId);

		wm.SelectedDistrictId = newId;
		wm.SelectedRoomId = rId;
		wm.InspectorTab = 1;
		wm.IsDirty = true;
		wm.SyncDraftsFromCatalog(catalog);
		st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.create_new_district_at.5", ("gx", gx), ("gy", gy), ("n", n)));
	}

	private static void CreateNewRoomAt(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog, int gx, int gy)
	{
		if (string.IsNullOrEmpty(wm.SelectedDistrictId)) return;
		var existing = catalog.GetRoomsInDistrict(wm.SelectedDistrictId);
		int n = existing.Count + 1;
		string newId = $"room_{wm.SelectedDistrictId}_g{gx}_{gy}_{n}";
		catalog.UpsertRoom(new EraRoomDef(newId, wm.SelectedDistrictId, ViewText.Format("ui.studio.studio_world_map_editor.create_new_room_at", ("n", n)), ViewText.Get("ui.studio.studio_world_map_editor.create_new_room_at.2"), gx, gy, ".", false, false, false, "", 0.5f, 0.5f, []));

		foreach (EraRoomDef nb in existing.Where(r => Math.Abs(r.GridX - gx) + Math.Abs(r.GridY - gy) == 1))
			catalog.ToggleRoomLink(newId, nb.RoomId);

		wm.SelectedRoomId = newId;
		wm.InspectorTab = 2;
		wm.IsDirty = true;
		wm.SyncDraftsFromCatalog(catalog);
		st.ShowToast(ViewText.Format("ui.studio.studio_world_map_editor.create_new_room_at.3", ("gx", gx), ("gy", gy), ("n", n)));
	}

	private static void DeleteSelectedTile(StudioWorkbenchState st, StudioWorldMapEditorState wm, OpenWorldCatalog catalog)
	{
		if (wm.GraphLayer == 0)
		{
			if (catalog.GetCities().Count <= 1) { st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile")); return; }
			if (catalog.DeleteCity(wm.SelectedCityId))
			{
				wm.IsDirty = true;
				wm.SelectedCityId = "";
				wm.SyncDraftsFromCatalog(catalog);
				st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile.2"));
			}
		}
		else if (wm.GraphLayer == 1)
		{
			if (catalog.GetDistrictsInCity(wm.SelectedCityId).Count <= 1) { st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile.3")); return; }
			if (catalog.DeleteDistrict(wm.SelectedDistrictId))
			{
				wm.IsDirty = true;
				wm.SelectedDistrictId = "";
				wm.SyncDraftsFromCatalog(catalog);
				st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile.4"));
			}
		}
		else
		{
			if (catalog.GetRoomsInDistrict(wm.SelectedDistrictId).Count <= 1) { st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile.5")); return; }
			if (catalog.DeleteRoom(wm.SelectedRoomId))
			{
				wm.IsDirty = true;
				wm.SelectedRoomId = "";
				wm.SyncDraftsFromCatalog(catalog);
				st.ShowToast(ViewText.Get("ui.studio.studio_world_map_editor.delete_selected_tile.6"));
			}
		}
	}

	// =========================================================================
	// Reusable Unified Theme Micro-Widgets
	// =========================================================================

	private static void DrawLayerTab(EgoUi ui, string id, string label, bool active, Action onClick)
	{
		using var t = ui.Row(id).Pad(5f, 9f).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(active ? 1.4f : 0.9f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(7f).Interactive();
		ui.Label(id + "_l", label).FontSize(10.3f).Bold(active).Color(active ? CyberTokens.LimeBright : CyberTokens.TextMuted).MaxLines(1);
		if (t.Clicked()) onClick();
	}

	private static void DrawInspTab(EgoUi ui, string id, string label, bool active, float w, Action onClick)
	{
		using var t = ui.Row(id).Width(w).Height(28f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(active ? 1.4f : 1f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(7f).Interactive();
		ui.Label(id + "_l", label).FontSize(10.8f).Bold(active).Color(active ? CyberTokens.LimeBright : CyberTokens.TextMuted);
		if (t.Clicked()) onClick();
	}

	private static EgoRect DrawNativeInputSlot(EgoUi ui, string id, string label, float w, float h = 28f)
	{
		ui.Label(id + "_lbl", label + "：").FontSize(10.2f).Bold().Color(CyberTokens.TextMuted);
		using var slot = ui.Div(id + "_slot").Size(w, h).Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(6f);
		return ui.GetLastRect(slot.Id);
	}

	private static void DrawColorSwatches(EgoUi ui, string id, string activeHex, float w, Action<string> onPick)
	{
		using (ui.Row(id).Width(w).Gap(6f))
		{
			float sz = MathF.Min(24f, (w - (s_accentSwatches.Length - 1) * 6f) / s_accentSwatches.Length);
			for (int i = 0; i < s_accentSwatches.Length; i++)
			{
				string hex = s_accentSwatches[i];
				bool act = string.Equals(activeHex, hex, StringComparison.OrdinalIgnoreCase);
				EgoColor col = EgoColor.FromHex(hex, CyberTokens.CyanBright);
				using var sw = ui.Div($"{id}_{i}").Size(sz, sz).Bg(col)
					.Border(act ? 2.2f : 1f, act ? CyberTokens.TextPrimary : CyberTokens.SilverBorderDim)
					.Radius(sz * 0.5f).Interactive();
				if (sw.Clicked()) onPick(hex);
			}
		}
	}

	private static bool DrawMiniChip(EgoUi ui, string id, string label, bool active, float w)
	{
		using var ch = ui.Row(id).Width(w).Height(24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(active ? 1.3f : 0.9f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(6f).Interactive();
		ui.Label(id + "_l", label).FontSize(9.6f).Bold(active).Color(active ? CyberTokens.LimeBright : CyberTokens.TextPrimary).MaxLines(1);
		return ch.Clicked();
	}
}
