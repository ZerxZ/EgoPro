using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Decoupled Multi-City Open-World <b>Roguelike Orthogonal Grid-Tile Map</b> View (ZERO 3×3 cap · ZERO diagonal clutter!):
/// <list type="bullet">
///   <item><b>City Roguelike Sector Grid (default)</b>: renders an organic unbounded grid of square/rectangular room-block tiles
///     (e.g. 5×4, 5×3, 4×4, or any Mod-expanded size) connected strictly via luminous 90° horizontal/vertical doorway corridors,
///     complete with Fog-of-War discovery states, Roguelike role icons, daily sector modifiers, live hover BFS shortest-path
///     corridor illumination, and one-click <c>刷新肉鸽地图</c> procedural cluster regeneration;</item>
///   <item><b>World City Atlas Grid (世界航线图)</b>: clean orthogonal city grid with glowing inter-city star-rail corridors.</item>
/// </list>
/// Fully theme-unified via live <see cref="EgoOrbitalPalette"/> tokens.
/// </summary>
internal static class ExplorationOverworldMapView
{
	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.TransitOverlayProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.82f * p),
			ZIndex = 300,
		});

		float mw = MathF.Min(1160f, vpW - 28f);
		float mh = MathF.Min(710f, vpH - 28f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 20f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.18f, opacity: p, zIndex: 302);

		IReadOnlyList<OpenWorldCitySnapshot> cities = snap.Cities ?? [];
		string viewCityId = string.IsNullOrWhiteSpace(state.ViewedOverworldCityId)
			? snap.CurrentCityId
			: state.ViewedOverworldCityId;
		OpenWorldCitySnapshot? activeCity = cities.FirstOrDefault(c => string.Equals(c.CityId, viewCityId, StringComparison.OrdinalIgnoreCase))
			?? cities.FirstOrDefault();
		if (activeCity is not null)
			viewCityId = activeCity.CityId;

		bool viewingCurrentCity = string.Equals(viewCityId, snap.CurrentCityId, StringComparison.OrdinalIgnoreCase);
		string cityDisplay = activeCity?.Name ?? snap.CurrentCityName;
		string regionDisplay = activeCity?.RegionTag ?? snap.CurrentCityRegion;

		IReadOnlyList<TransitDistrictSnapshot> allDists = snap.AllCityTransitDistricts is { Count: > 0 }
			? snap.AllCityTransitDistricts
			: snap.TransitDistricts;
		var cityDistricts = allDists
			.Where(d => string.Equals(d.CityId, viewCityId, StringComparison.OrdinalIgnoreCase))
			.ToList();
		if (cityDistricts.Count == 0)
			cityDistricts = snap.TransitDistricts.ToList();

		// Header Row
		string hdrTxt = state.OverworldWorldAtlasMode
			? $"开放世界都市正交星图 · {cities.Count} 座都市（支持 Studio / Mod 无限扩格）"
			: $"肉鸽风格星区大地图 · {cityDisplay}（{regionDisplay} · {cityDistricts.Count} 格子区块 · 种子 #{snap.OverworldSeed}）";
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 14f, modal.Width - 614f, 24f), ui.TextArena.Alloc(hdrTxt), 14.8f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 304);

		// Jump straight into EgoAlterSphere Free-Edit Void Grid!
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("tr_open_altersphere"),
			new EgoRect(modal.Right - 596f, modal.Y + 10f, 102f, 30f),
			"星域改图",
			CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow),
			EgoOrbitalPalette.EmeraldGlow, false, zIndex: 308))
		{
			cb.OpenAlterSphereGrid?.Invoke();
			return;
		}

		// Jump straight into the Full-Screen 15-Sector Astral Star-Chart Stage!
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("tr_open_dungeon"),
			new EgoRect(modal.Right - 486f, modal.Y + 10f, 126f, 30f),
			"15层天穹星图",
			CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.ChampagneGold),
			EgoOrbitalPalette.ChampagneGold, false, zIndex: 308))
		{
			state.CloseAllOverlays();
			state.DungeonOverlayOpen = true;
			return;
		}

		// Toggle World City Atlas vs City Roguelike Sector Grid
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("tr_atlas_tog"),
			new EgoRect(modal.Right - 352f, modal.Y + 10f, 126f, 30f),
			state.OverworldWorldAtlasMode ? "返回星区格子" : "世界航线图",
			CyberIcons.PackTextureId(CyberIcon.Compass, state.OverworldWorldAtlasMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan),
			state.OverworldWorldAtlasMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan,
			false, zIndex: 308))
		{
			state.OverworldWorldAtlasMode = !state.OverworldWorldAtlasMode;
		}

		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("tr_reroll"),
			new EgoRect(modal.Right - 218f, modal.Y + 10f, 120f, 30f),
			"刷新肉鸽地图",
			CyberIcons.PackTextureId(CyberIcon.RefreshCw, EgoOrbitalPalette.SoftCyan),
			EgoOrbitalPalette.ElectricCyan, false, zIndex: 308))
		{
			cb.RerollOverworld();
		}

		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("tr_close"),
			new EgoRect(modal.Right - 90f, modal.Y + 10f, 70f, 30f),
			"关闭",
			CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright),
			EgoOrbitalPalette.BorderDim, false, zIndex: 308))
		{
			state.TransitOverlayOpen = false;
			return;
		}

		// Row 2: City Switcher Bar + Cross-City Travel CTA
		float cityBarY = modal.Y + 46f;
		const float cityBarH = 42f;
		RenderCitySwitcherBar(ui, state, cities, viewCityId, activeCity, viewingCurrentCity, modal, cityBarY, cityBarH, p, in cb);

		// Main Roguelike Grid Canvas + Character Quick-Locator Strip + Bottom Telemetry & Legend Footer
		float canvasY = cityBarY + cityBarH + 10f;
		const float locatorH = 38f;
		const float footerH = 46f;
		var canvas = new EgoRect(modal.X + 20f, canvasY, modal.Width - 40f, MathF.Max(220f, modal.Bottom - canvasY - locatorH - footerH - 26f));
		var locatorBar = new EgoRect(modal.X + 20f, canvas.Bottom + 7f, modal.Width - 40f, locatorH);
		var footer = new EgoRect(modal.X + 20f, locatorBar.Bottom + 7f, modal.Width - 40f, footerH);

		// Canvas Deep Dungeon Blueprint Frame
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = canvas,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.90f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(14f),
			ZIndex = 303,
		});

		string footerTitle;
		string footerDesc;
		EgoColor footerAccent = EgoOrbitalPalette.ElectricCyan;

		if (state.OverworldWorldAtlasMode)
			RenderWorldCityRoguelikeGrid(ui, state, cities, canvas, p, out footerTitle, out footerDesc, out footerAccent);
		else
			RenderCityRoguelikeSectorGrid(ui, state, snap, activeCity, cityDistricts, viewingCurrentCity, canvas, p, in cb, out footerTitle, out footerDesc, out footerAccent);

		// Quick Character Locator Strip (1-click travel + instant focus for any base/Mod character!)
		if (RenderCharacterLocatorBar(ui, state, snap, viewCityId, state.OverworldWorldAtlasMode, locatorBar, p, in cb, out TargetNpcSnapshot? hoveredNpc))
			return;
		if (hoveredNpc is not null)
		{
			footerAccent = EgoColor.FromHex(hoveredNpc.AccentHex, EgoOrbitalPalette.EmeraldGlow);
			bool inCurRoom = string.Equals(hoveredNpc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
			footerTitle = $"✦ {hoveredNpc.Name}（{hoveredNpc.Title}） · 当前位于【{hoveredNpc.CityName} · {hoveredNpc.DistrictName} · {hoveredNpc.RoomName}】";
			footerDesc = inCurRoom
				? "该角色已在当前房间 — 点击立即切换舞台焦点与之互动（交谈期间不会擅自离开）"
				: "点击立即直达该角色所在房间并自动聚焦（抵达期间角色已锁定留驻，不会跑掉）";
		}

		// Bottom Telemetry & Roguelike Icon Legend Footer
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = footer,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.94f * p),
			BorderColor = footerAccent.WithAlpha(0.48f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 304,
		});
		ui.DrawBuffer.AddText(new EgoRect(footer.X + 14f, footer.Y + 6f, footer.Width - 28f, 17f), ui.TextArena.Alloc(footerTitle), 11.4f, footerAccent.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 305);
		ui.DrawBuffer.AddText(new EgoRect(footer.X + 14f, footer.Y + 24f, footer.Width - 28f, 15f), ui.TextArena.Alloc(footerDesc), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 305);

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.TransitOverlayOpen = false;
	}

	private static void RenderCitySwitcherBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		IReadOnlyList<OpenWorldCitySnapshot> cities,
		string viewCityId,
		OpenWorldCitySnapshot? activeCity,
		bool viewingCurrentCity,
		EgoRect modal,
		float cityBarY,
		float cityBarH,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float cx = modal.X + 20f;
		float maxCityRight = viewingCurrentCity ? (modal.Right - 20f) : (modal.Right - 206f);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

		int cityCount = cities.Count;
		if (cityCount > 0)
		{
			float availW = MathF.Max(220f, maxCityRight - cx);
			const float cGap = 8f;
			float tabW = Math.Clamp((availW - cGap * Math.Max(0, cityCount - 1)) / Math.Max(1, cityCount), 144f, 250f);

			for (int ci = 0; ci < cityCount; ci++)
			{
				OpenWorldCitySnapshot city = cities[ci];
				if (cx + tabW > maxCityRight + 2f)
					break;
				bool selected = !state.OverworldWorldAtlasMode && string.Equals(city.CityId, viewCityId, StringComparison.OrdinalIgnoreCase);
				EgoColor cAccent = EgoColor.FromHex(city.AccentHex, EgoOrbitalPalette.ElectricCyan);
				var tr = new EgoRect(cx, cityBarY, tabW, cityBarH);
				bool hov = tr.Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(
					EgoId.Hash("ow_city_tab").Combine(ci),
					hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, ci, dt, forceSelectedSpin: selected);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, tr, 10f,
					selected ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
					selected ? cAccent.WithAlpha(0.24f) : EgoOrbitalPalette.ObsidianBot,
					selected || hov ? cAccent : EgoOrbitalPalette.BorderDim,
					cAccent, selected ? 1.6f : 1.0f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 305);

				string cityTitle = city.IsCurrent ? $"@ {city.Name}" : city.Name;
				ui.DrawBuffer.AddText(new EgoRect(tr.X + 11f, tr.Y + 4f, tr.Width - 22f, 17f), ui.TextArena.Alloc(cityTitle), 12.0f, (selected ? cAccent : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);

				string metaTxt = city.IsCurrent
					? $"{city.RegionTag} · {city.DistrictCount}区块 · {city.NpcCount}人"
					: $"{city.RegionTag} · 航程{city.TravelMinutes}分 · {city.DistrictCount}区块";
				ui.DrawBuffer.AddText(new EgoRect(tr.X + 11f, tr.Y + 23f, tr.Width - 22f, 14f), ui.TextArena.Alloc(metaTxt), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);

				if (hov && input.PointerReleased)
				{
					state.ViewedOverworldCityId = city.CityId;
					state.OverworldWorldAtlasMode = false;
				}
				cx += tabW + cGap;
			}
		}

		if (!viewingCurrentCity && activeCity is not null)
		{
			EgoColor flyCol = EgoColor.FromHex(activeCity.AccentHex, EgoOrbitalPalette.ChampagneGold);
			if (ExplorationEgoUiViews.DrawCompactPill(
				ui, state, EgoId.Hash("ow_fly_city"),
				new EgoRect(modal.Right - 194f, cityBarY + 4f, 174f, 34f),
				$"启程前往 (+{activeCity.TravelMinutes}分)",
				CyberIcons.PackTextureId(CyberIcon.Compass, flyCol),
				flyCol, false, zIndex: 308))
			{
				state.TransitOverlayOpen = false;
				cb.TravelToCity(activeCity.CityId);
			}
		}
	}

	private static void RenderCityRoguelikeSectorGrid(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		OpenWorldCitySnapshot? activeCity,
		List<TransitDistrictSnapshot> districts,
		bool viewingCurrentCity,
		EgoRect canvas,
		float p,
		in ExplorationEgoUiViews.Callbacks cb,
		out string footerTitle,
		out string footerDesc,
		out EgoColor footerAccent)
	{
		if (districts.Count == 0)
		{
			footerTitle = "暂无星区数据";
			footerDesc = "请在 Studio 地图编辑器中放置星区格子。";
			footerAccent = EgoOrbitalPalette.ElectricCyan;
			return;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

		// Compute dynamic unbounded grid bounds [minGx..maxGx] × [minGy..maxGy] (zero 3×3 cap!)
		int minGx = districts[0].GridX, maxGx = districts[0].GridX;
		int minGy = districts[0].GridY, maxGy = districts[0].GridY;
		for (int i = 1; i < districts.Count; i++)
		{
			if (districts[i].GridX < minGx) minGx = districts[i].GridX;
			if (districts[i].GridX > maxGx) maxGx = districts[i].GridX;
			if (districts[i].GridY < minGy) minGy = districts[i].GridY;
			if (districts[i].GridY > maxGy) maxGy = districts[i].GridY;
		}

		int cols = Math.Max(3, maxGx - minGx + 1);
		int rows = Math.Max(3, maxGy - minGy + 1);

		const float padX = 24f;
		const float padY = 20f;
		float gapX = cols >= 5 ? 24f : 28f;
		float gapY = rows >= 4 ? 20f : 26f;

		float maxTileW = (canvas.Width - padX * 2f - gapX * (cols - 1)) / cols;
		float maxTileH = (canvas.Height - padY * 2f - gapY * (rows - 1)) / rows;
		float tileW = Math.Clamp(maxTileW, 118f, 224f);
		float tileH = Math.Clamp(maxTileH, 76f, 118f);

		float totalW = cols * tileW + (cols - 1) * gapX;
		float totalH = rows * tileH + (rows - 1) * gapY;
		float originX = canvas.X + (canvas.Width - totalW) * 0.5f;
		float originY = canvas.Y + (canvas.Height - totalH) * 0.5f;

		var byId = new Dictionary<string, TransitDistrictSnapshot>(districts.Count, StringComparer.OrdinalIgnoreCase);
		var rects = new Dictionary<string, EgoRect>(districts.Count, StringComparer.OrdinalIgnoreCase);
		var occupied = new HashSet<(int X, int Y)>();
		TransitDistrictSnapshot? hoveredNode = null;
		string currentId = districts.FirstOrDefault(static d => d.IsCurrent)?.DistrictId ?? districts[0].DistrictId;

		for (int i = 0; i < districts.Count; i++)
		{
			TransitDistrictSnapshot d = districts[i];
			int cx = d.GridX - minGx;
			int cy = d.GridY - minGy;
			occupied.Add((cx, cy));
			var r = new EgoRect(originX + cx * (tileW + gapX), originY + cy * (tileH + gapY), tileW, tileH);
			byId[d.DistrictId] = d;
			rects[d.DistrictId] = r;
			if (r.Contains(input.PointerPos))
				hoveredNode = d;
		}

		// Live BFS shortest-path illumination from current '@' tile to hovered tile!
		var pathNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var pathEdges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (viewingCurrentCity && hoveredNode is not null && !hoveredNode.IsCurrent)
			ComputeShortestPathHighlight(currentId, hoveredNode.DistrictId, byId, pathNodes, pathEdges);

		// Pass 0: Architectural Roguelike Empty Blueprint Wells (makes organic dungeon silhouette pop!)
		EgoColor emptyFill = EgoOrbitalPalette.ObsidianBot.WithAlpha(0.24f * p);
		EgoColor emptyBrd = EgoOrbitalPalette.BorderDim.WithAlpha(0.16f * p);
		for (int gy = 0; gy < rows; gy++)
		{
			for (int gx = 0; gx < cols; gx++)
			{
				if (occupied.Contains((gx, gy)))
					continue;
				var er = new EgoRect(originX + gx * (tileW + gapX), originY + gy * (tileH + gapY), tileW, tileH);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = er,
					FillColor = emptyFill,
					BorderColor = emptyBrd,
					BorderWidth = 0.8f,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = 303,
				});
			}
		}

		// Pass 1: Thick Glowing 90° Orthogonal Doorway Corridors ONLY (ZERO diagonal lines!)
		for (int i = 0; i < districts.Count; i++)
		{
			TransitDistrictSnapshot a = districts[i];
			EgoRect rA = rects[a.DistrictId];
			for (int j = 0; j < a.ConnectedDistrictIds.Count; j++)
			{
				string targetId = a.ConnectedDistrictIds[j];
				if (string.Compare(a.DistrictId, targetId, StringComparison.OrdinalIgnoreCase) >= 0)
					continue;
				if (!byId.TryGetValue(targetId, out TransitDistrictSnapshot? b))
					continue;

				int dx = b.GridX - a.GridX;
				int dy = b.GridY - a.GridY;
				if (Math.Abs(dx) + Math.Abs(dy) != 1)
					continue; // Strict orthogonal corridors only!

				EgoRect rB = rects[b.DistrictId];
				string edgeKey = MakeUndirectedKey(a.DistrictId, b.DistrictId);
				bool onHoverPath = pathEdges.Contains(edgeKey);
				bool touchesCurrent = a.IsCurrent || b.IsCurrent;
				bool bothRevealed = a.IsDiscovered && b.IsDiscovered;

				EgoColor corrCol = onHoverPath
					? EgoOrbitalPalette.ChampagneGold
					: (touchesCurrent
						? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.85f)
						: (bothRevealed ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim));

				float glowThick = onHoverPath ? 14f : (touchesCurrent ? 11f : 9f);
				float coreThick = onHoverPath ? 5.2f : (touchesCurrent ? 4.0f : 3.0f);
				DrawOrthogonalCorridorBridge(ui, rA, rB, dx != 0, corrCol, glowThick, coreThick, (onHoverPath ? 0.96f : (touchesCurrent ? 0.84f : (bothRevealed ? 0.62f : 0.34f))) * p, zIndex: 304);
			}
		}

		// Pass 2: Crisp Roguelike Grid-Room Tile Cards
		for (int i = 0; i < districts.Count; i++)
		{
			TransitDistrictSnapshot d = districts[i];
			EgoRect cr = rects[d.DistrictId];
			EgoColor accent = EgoColor.FromHex(d.AccentHex, EgoOrbitalPalette.ElectricCyan);
			EgoColor biomeCol = EgoColor.FromHex(d.BiomeAccentHex, EgoOrbitalPalette.SoftCyan);
			bool hov = hoveredNode is not null && string.Equals(hoveredNode.DistrictId, d.DistrictId, StringComparison.OrdinalIgnoreCase);
			bool onPath = pathNodes.Contains(d.DistrictId);

			ref EgoOrbitalElemState st = ref state.Motion.Step(
				EgoId.Hash("rl_sec_tile").Combine(d.DistrictId),
				hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: d.IsCurrent);

			EgoColor brd = d.IsCurrent
				? EgoOrbitalPalette.ChampagneGold
				: (onPath || hov
					? EgoOrbitalPalette.ChampagneGold
					: (d.IsConnected ? accent : (d.IsDiscovered ? accent.WithAlpha(0.54f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.60f))));

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, cr, 12f,
				d.IsCurrent ? EgoOrbitalPalette.ObsidianSelected : (d.IsDiscovered ? EgoOrbitalPalette.ObsidianPill : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.82f)),
				EgoOrbitalPalette.ObsidianBot,
				brd, accent,
				borderWidth: d.IsCurrent || hov || onPath ? 2.0f : 1.15f,
				frostStrength: 0f,
				hoverProgress: st.HoverProgress,
				pressProgress: st.PressProgress,
				rippleProgress: st.RippleProgress,
				opacity: p,
				zIndex: 305);

			// Subtle 16:9 scene art tint inside explored roguelike rooms
			string bgKey = string.IsNullOrWhiteSpace(d.BackgroundKey) ? d.DistrictId : d.BackgroundKey;
			var (secBgTex, _) = cb.ResolveSceneBackgroundTextureId(bgKey, d.EntryRoomId);
			if (secBgTex != 0UL && d.IsDiscovered)
			{
				var imgR = new EgoRect(cr.X + 2f, cr.Y + 2f, cr.Width - 4f, cr.Height - 4f);
				ui.DrawBuffer.AddImage(imgR, secBgTex, EgoColor.White.WithAlpha((d.IsCurrent || hov ? 0.36f : 0.22f) * p), EgoCornerRadii.All(10f), 305);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = imgR,
					FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.56f),
					GradientEndColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.88f),
					GradientAngleDeg = 90f,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = 306,
				});
			}

			// Tactical roguelike corner brackets on Current '@' tile or hovered destination!
			if (d.IsCurrent || hov)
				DrawTacticalCornerBrackets(ui, cr, EgoOrbitalPalette.ChampagneGold.WithAlpha(0.95f * p), zIndex: 309);

			// Top Row: Roguelike Room Role Emblem + District Name + Incident Badge
			string roleGlyph = d.IsCurrent ? "@" : (d.IsDiscovered ? ResolveDistrictRoleGlyph(d.DistrictId, d.Name) : "?");
			EgoColor emblemCol = d.IsCurrent ? EgoOrbitalPalette.ChampagneGold : (d.IsDiscovered ? accent : EgoOrbitalPalette.TextDim);

			var orbR = new EgoRect(cr.X + 8f, cr.Y + 8f, 20f, 20f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = orbR,
				FillColor = emblemCol.WithAlpha(0.22f * p),
				BorderColor = emblemCol.WithAlpha(0.92f * p),
				BorderWidth = 1.2f,
				Radius = EgoCornerRadii.All(6f),
				ZIndex = 307,
			});
			ui.DrawBuffer.AddText(new EgoRect(orbR.X, orbR.Y + 2f, orbR.Width, 16f), ui.TextArena.Alloc(roleGlyph), 10.6f, emblemCol.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 308);

			float titleRightPad = d.IncidentCount > 0 ? 36f : 10f;
			ui.DrawBuffer.AddText(
				new EgoRect(cr.X + 33f, cr.Y + 9f, MathF.Max(40f, cr.Width - 33f - titleRightPad), 18f),
				ui.TextArena.Alloc(d.Name), 11.8f,
				(d.IsCurrent ? EgoOrbitalPalette.ChampagneGold : (d.IsDiscovered ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted)).WithAlpha(p),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 307);

			if (d.IncidentCount > 0)
			{
				var incR = new EgoRect(cr.Right - 30f, cr.Y + 8f, 22f, 18f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = incR,
					FillColor = EgoOrbitalPalette.AlertCrimson.WithAlpha(0.24f * p),
					BorderColor = EgoOrbitalPalette.AlertCrimson.WithAlpha(0.92f * p),
					BorderWidth = 1f,
					Radius = EgoCornerRadii.All(6f),
					ZIndex = 307,
				});
				ui.DrawBuffer.AddText(new EgoRect(incR.X, incR.Y + 2f, incR.Width, 14f), ui.TextArena.Alloc($"!{d.IncidentCount}"), 9.0f, EgoOrbitalPalette.AlertCrimson.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 308);
			}

			// Middle Row: Daily Roguelike Modifier Chip (or Frontier Unknown Strip)
			if (cr.Height >= 76f)
			{
				var bioR = new EgoRect(cr.X + 8f, cr.Y + 33f, cr.Width - 16f, 19f);
				EgoColor tagCol = d.IsDiscovered ? biomeCol : EgoOrbitalPalette.TextMuted;
				string tagTxt = d.IsDiscovered ? d.BiomeTag : "？ 未探明星区 · 点击推进探索";
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = bioR,
					FillColor = tagCol.WithAlpha(0.14f * p),
					BorderColor = tagCol.WithAlpha(0.42f * p),
					BorderWidth = 0.8f,
					Radius = EgoCornerRadii.All(5f),
					ZIndex = 307,
				});
				ui.DrawBuffer.AddText(new EgoRect(bioR.X + 6f, bioR.Y + 2.5f, bioR.Width - 12f, 14f), ui.TextArena.Alloc(tagTxt), 8.9f, tagCol.WithAlpha(p), bold: d.IsDiscovered, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 308);
			}

			// Bottom Row: Concrete NPC Names (when present!) or Exploration Progress (left) + Hop/Time Pill (right)
			List<TargetNpcSnapshot> distNpcs = CollectDistrictNpcs(snap, d);
			string leftMeta;
			EgoColor leftMetaCol;
			if (distNpcs.Count > 0)
			{
				string namesJoined = string.Join("·", distNpcs.Take(2).Select(static n => n.ShortName));
				leftMeta = distNpcs.Count > 2 ? $"✦ {namesJoined} +{distNpcs.Count - 2}" : $"✦ {namesJoined}";
				leftMetaCol = EgoOrbitalPalette.EmeraldGlow.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f);
			}
			else
			{
				leftMeta = d.IsDiscovered
					? $"0人 · {d.VisitedRooms}/{d.TotalRooms}格"
					: $"共 {d.TotalRooms} 格";
				leftMetaCol = EgoOrbitalPalette.TextMuted;
			}
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 9f, cr.Bottom - 20f, MathF.Max(36f, cr.Width - 78f), 14f), ui.TextArena.Alloc(leftMeta), 9.1f, leftMetaCol.WithAlpha(p), bold: distNpcs.Count > 0, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 307);

			string hopTxt = d.IsCurrent
				? "@ 当前"
				: (!viewingCurrentCity
					? $"跨城·{d.TransitMinutes}分"
					: (d.AStarHops <= 1 ? $"直达·{d.TransitMinutes}分" : $"{d.AStarHops}格·{d.TransitMinutes}分"));
			EgoColor hopCol = d.IsCurrent ? EgoOrbitalPalette.ChampagneGold : (onPath ? EgoOrbitalPalette.ChampagneGold : (d.AStarHops <= 1 && viewingCurrentCity ? EgoOrbitalPalette.EmeraldGlow : accent));
			var hopR = new EgoRect(cr.Right - 66f, cr.Bottom - 22f, 58f, 16f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = hopR,
				FillColor = hopCol.WithAlpha(0.16f * p),
				BorderColor = hopCol.WithAlpha(0.62f * p),
				BorderWidth = 0.9f,
				Radius = EgoCornerRadii.All(6f),
				ZIndex = 307,
			});
			ui.DrawBuffer.AddText(new EgoRect(hopR.X + 2f, hopR.Y + 2f, hopR.Width - 4f, 12f), ui.TextArena.Alloc(hopTxt), 8.5f, hopCol.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 308);

			if (hov && input.PointerReleased && !d.IsCurrent)
			{
				state.TransitOverlayOpen = false;
				cb.TravelToDistrict(d.DistrictId);
				footerTitle = d.Name;
				footerDesc = d.Subtitle;
				footerAccent = accent;
				return;
			}
		}

		// Populate Bottom Telemetry + Roguelike Legend
		if (hoveredNode is not null)
		{
			footerAccent = EgoColor.FromHex(hoveredNode.AccentHex, EgoOrbitalPalette.ElectricCyan);
			string pathHint = hoveredNode.IsCurrent
				? "当前所在星区"
				: (viewingCurrentCity ? $"金色通道已标出最短路线（{hoveredNode.AStarHops} 格 · {hoveredNode.TransitMinutes} 分）" : $"跨城直达（{hoveredNode.TransitMinutes} 分）");
			footerTitle = $"✦ {hoveredNode.Name}（{hoveredNode.GridX},{hoveredNode.GridY}） · {hoveredNode.BiomeTag} · {pathHint}";
			List<TargetNpcSnapshot> hovNpcs = CollectDistrictNpcs(snap, hoveredNode);
			if (hovNpcs.Count > 0)
			{
				string npcList = string.Join("、", hovNpcs.Take(5).Select(static n => $"{n.ShortName}({n.RoomName})"));
				string more = hovNpcs.Count > 5 ? $" 等共{hovNpcs.Count}人" : "";
				footerDesc = $"在场角色：{npcList}{more}  —  点击下方寻人栏可直达具体角色房间";
			}
			else
			{
				footerDesc = $"{hoveredNode.Subtitle}  —  点击格子即刻沿正交通道前往（探索进度 {hoveredNode.VisitedRooms}/{hoveredNode.TotalRooms} 格）";
			}
		}
		else
		{
			footerAccent = activeCity is not null ? EgoColor.FromHex(activeCity.AccentHex, EgoOrbitalPalette.ChampagneGold) : EgoOrbitalPalette.ChampagneGold;
			footerTitle = $"✦ {activeCity?.Name ?? snap.CurrentCityName} · {cols}×{rows} 肉鸽正交格子地图（共 {districts.Count} 区块 · 悬停高亮金色最短路径）";
			footerDesc = "提示：直接点击下方【寻人直达】角色标签即可一键前往并聚焦对应角色（包含全部已启用 Mod 角色）";
		}
	}

	private static List<TargetNpcSnapshot> CollectDistrictNpcs(ExplorationUiSnapshot snap, TransitDistrictSnapshot d)
	{
		IReadOnlyList<TargetNpcSnapshot> source = snap.AllRosterNpcs is { Count: > 0 } ? snap.AllRosterNpcs : snap.PresentNpcs;
		var list = new List<TargetNpcSnapshot>();
		for (int i = 0; i < source.Count; i++)
		{
			TargetNpcSnapshot npc = source[i];
			if (!npc.IsUnlocked || string.IsNullOrEmpty(npc.RoomId))
				continue;
			bool match = !string.IsNullOrEmpty(npc.DistrictId)
				? string.Equals(npc.DistrictId, d.DistrictId, StringComparison.OrdinalIgnoreCase)
				: (string.Equals(npc.CityId, d.CityId, StringComparison.OrdinalIgnoreCase) &&
				   string.Equals(npc.DistrictName, d.Name, StringComparison.OrdinalIgnoreCase));
			if (match)
				list.Add(npc);
		}
		return list;
	}

	/// <summary>
	/// Horizontal scrollable <b>Character Quick-Locator Strip</b> inside the Overworld Map:
	/// displays every unlocked on-map character (base + Mod) with their current room and lets the player
	/// click once to travel straight to that character's room and focus them immediately.
	/// </summary>
	private static bool RenderCharacterLocatorBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		string viewCityId,
		bool showAllCities,
		EgoRect bar,
		float p,
		in ExplorationEgoUiViews.Callbacks cb,
		out TargetNpcSnapshot? hoveredNpc)
	{
		hoveredNpc = null;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = bar,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.88f * p),
			BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.38f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 304,
		});

		IReadOnlyList<TargetNpcSnapshot> source = snap.AllRosterNpcs is { Count: > 0 } ? snap.AllRosterNpcs : snap.PresentNpcs;
		var targets = new List<TargetNpcSnapshot>(source.Count);
		for (int i = 0; i < source.Count; i++)
		{
			TargetNpcSnapshot n = source[i];
			if (!n.IsUnlocked || string.IsNullOrEmpty(n.RoomId))
				continue;
			if (!showAllCities && !string.IsNullOrEmpty(viewCityId) &&
				!string.Equals(n.CityId, viewCityId, StringComparison.OrdinalIgnoreCase))
				continue;
			targets.Add(n);
		}
		// Fallback to all cities if viewed city has 0 active NPCs
		bool showingFallbackAll = false;
		if (targets.Count == 0 && !showAllCities)
		{
			showingFallbackAll = true;
			for (int i = 0; i < source.Count; i++)
			{
				TargetNpcSnapshot n = source[i];
				if (n.IsUnlocked && !string.IsNullOrEmpty(n.RoomId))
					targets.Add(n);
			}
		}

		// Left label pill
		string prefix = showAllCities || showingFallbackAll
			? $"寻人直达 ({targets.Count})"
			: $"本城角色 ({targets.Count})";
		float prefixW = MathF.Max(88f, ui.MeasureText(prefix.AsSpan(), 10.6f, bold: true).X + 24f);
		ui.DrawBuffer.AddImage(
			new EgoRect(bar.X + 10f, bar.Center.Y - 6f, 12f, 12f),
			CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.EmeraldGlow.WithAlpha(p)),
			EgoColor.White, default, 306);
		ui.DrawBuffer.AddText(
			new EgoRect(bar.X + 26f, bar.Y + 11f, prefixW - 26f, 16f),
			ui.TextArena.Alloc(prefix), 10.6f, EgoOrbitalPalette.EmeraldGlow.WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);

		if (targets.Count == 0)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(bar.X + prefixW + 8f, bar.Y + 11f, bar.Width - prefixW - 20f, 16f),
				ui.TextArena.Alloc("当前暂无可定位的在场角色"), 10.2f, EgoOrbitalPalette.TextDim.WithAlpha(p),
				bold: false, zIndex: 306);
			return false;
		}

		const float arrowW = 24f;
		const float chipH = 26f;
		const float chipGap = 6f;
		float chipY = bar.Y + (bar.Height - chipH) * 0.5f;

		// Measure total chip strip width first
		var chipWidths = new float[targets.Count];
		var chipLabels = new string[targets.Count];
		float totalW = 0f;
		for (int i = 0; i < targets.Count; i++)
		{
			TargetNpcSnapshot npc = targets[i];
			string locShort = string.IsNullOrEmpty(npc.RoomName) ? npc.DistrictName : npc.RoomName;
			string lbl = $"{npc.ShortName} · {locShort}";
			chipLabels[i] = lbl;
			float w = Math.Clamp(ui.MeasureText(lbl.AsSpan(), 10.0f, bold: true).X + 26f, 94f, 210f);
			chipWidths[i] = w;
			totalW += w + (i > 0 ? chipGap : 0f);
		}

		float stripX = bar.X + prefixW + 6f;
		float rawAvailW = bar.Right - 10f - stripX;
		bool needsScroll = totalW > rawAvailW + 1f;
		var leftArrowR = needsScroll ? new EgoRect(stripX, chipY, arrowW, chipH) : default;
		var rightArrowR = needsScroll ? new EgoRect(bar.Right - 8f - arrowW, chipY, arrowW, chipH) : default;
		float vpX = needsScroll ? leftArrowR.Right + 4f : stripX;
		float vpW = MathF.Max(60f, (needsScroll ? rightArrowR.X - 4f : bar.Right - 10f) - vpX);
		var stripVp = new EgoRect(vpX, bar.Y + 2f, vpW, bar.Height - 4f);

		float maxScroll = MathF.Max(0f, totalW - vpW);
		if (needsScroll)
		{
			if (ui.TryConsumeScrollWheel(bar, out EgoVec2 delta))
				state.OverworldLocatorScroll -= (delta.Y + delta.X) * 72f;

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ow_loc_l"), leftArrowR, "<", 0UL, EgoOrbitalPalette.ElectricCyan, false, zIndex: 308))
				state.OverworldLocatorScroll -= 220f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ow_loc_r"), rightArrowR, ">", 0UL, EgoOrbitalPalette.ElectricCyan, false, zIndex: 308))
				state.OverworldLocatorScroll += 220f;
		}
		state.OverworldLocatorScroll = Math.Clamp(state.OverworldLocatorScroll, 0f, maxScroll);

		var input = ui.Input;
		bool inVp = stripVp.Contains(input.PointerPos);
		ui.DrawBuffer.PushClip(stripVp);
		float cx = stripVp.X - state.OverworldLocatorScroll;
		for (int i = 0; i < targets.Count; i++)
		{
			TargetNpcSnapshot npc = targets[i];
			float cw = chipWidths[i];
			var cr = new EgoRect(cx, chipY, cw, chipH);
			if (cr.Right >= stripVp.X - 4f && cr.X <= stripVp.Right + 4f)
			{
				bool inCurRoom = string.Equals(npc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
				bool isSel = string.Equals(npc.Id, snap.SelectedTargetId, StringComparison.OrdinalIgnoreCase);
				bool hov = inVp && cr.Contains(input.PointerPos);
				if (hov)
					hoveredNpc = npc;

				EgoColor acc = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
				EgoColor fill = hov
					? EgoOrbitalPalette.ObsidianSelected
					: (inCurRoom ? EgoOrbitalPalette.EmeraldGlow.WithAlpha(0.14f) : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.88f));
				EgoColor brd = hov
					? EgoOrbitalPalette.ChampagneGold
					: (isSel ? EgoOrbitalPalette.ChampagneGold : (inCurRoom ? EgoOrbitalPalette.EmeraldGlow.WithAlpha(0.75f) : acc.WithAlpha(0.55f)));

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cr,
					FillColor = fill.WithAlpha(p),
					BorderColor = brd.WithAlpha(p),
					BorderWidth = hov || isSel ? 1.4f : 0.95f,
					Radius = EgoCornerRadii.All(13f),
					ZIndex = 306,
				});
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(cr.X + 8f, cr.Center.Y - 3.5f, 7f, 7f),
					FillColor = (inCurRoom ? EgoOrbitalPalette.EmeraldGlow : acc).WithAlpha(p),
					Radius = EgoCornerRadii.All(3.5f),
					ZIndex = 307,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(cr.X + 19f, cr.Y + 5f, cw - 25f, 16f),
					ui.TextArena.Alloc(chipLabels[i]), 10.0f,
					(hov ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextBright).WithAlpha(p),
					bold: hov || inCurRoom, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 307);

				if (hov && ui.TryConsumePointerRelease())
				{
					state.TransitOverlayOpen = false;
					if (cb.MoveToRoomAndFocus is not null)
						cb.MoveToRoomAndFocus(npc.RoomId, npc.Id);
					else
						cb.MoveToRoom(npc.RoomId);
					ui.DrawBuffer.PopClip();
					return true;
				}
			}
			cx += cw + chipGap;
		}
		ui.DrawBuffer.PopClip();
		return false;
	}

	private static void RenderWorldCityRoguelikeGrid(
		EgoUi ui,
		ExplorationEgoUiState state,
		IReadOnlyList<OpenWorldCitySnapshot> cities,
		EgoRect canvas,
		float p,
		out string footerTitle,
		out string footerDesc,
		out EgoColor footerAccent)
	{
		if (cities.Count == 0)
		{
			footerTitle = "暂无都市";
			footerDesc = "";
			footerAccent = EgoOrbitalPalette.ElectricCyan;
			return;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

		int minGx = cities.Min(static c => c.GridX);
		int maxGx = cities.Max(static c => c.GridX);
		int minGy = cities.Min(static c => c.GridY);
		int maxGy = cities.Max(static c => c.GridY);
		int rawCols = maxGx - minGx + 1;
		int rawRows = maxGy - minGy + 1;
		int cols = Math.Max(2, rawCols);
		int rows = Math.Max(2, rawRows);

		const float gapX = 40f;
		const float gapY = 34f;
		float tileW = Math.Clamp((canvas.Width - 64f - gapX * (cols - 1)) / cols, 190f, 276f);
		float tileH = Math.Clamp((canvas.Height - 56f - gapY * (rows - 1)) / rows, 96f, 134f);

		float totalW = cols * tileW + (cols - 1) * gapX;
		float totalH = rows * tileH + (rows - 1) * gapY;
		float originX = canvas.X + (canvas.Width - totalW) * 0.5f;
		float originY = canvas.Y + (canvas.Height - totalH) * 0.5f;

		var byId = new Dictionary<string, OpenWorldCitySnapshot>(cities.Count, StringComparer.OrdinalIgnoreCase);
		var rects = new Dictionary<string, EgoRect>(cities.Count, StringComparer.OrdinalIgnoreCase);
		var occupied = new HashSet<(int X, int Y)>();
		OpenWorldCitySnapshot? hoveredCity = null;

		for (int i = 0; i < cities.Count; i++)
		{
			OpenWorldCitySnapshot c = cities[i];
			int cx = c.GridX - minGx;
			int cy = c.GridY - minGy;
			occupied.Add((cx, cy));
			var r = new EgoRect(originX + cx * (tileW + gapX), originY + cy * (tileH + gapY), tileW, tileH);
			byId[c.CityId] = c;
			rects[c.CityId] = r;
			if (r.Contains(input.PointerPos))
				hoveredCity = c;
		}

		// Pass 0: Empty blueprint city wells
		for (int gy = 0; gy < rows; gy++)
		{
			for (int gx = 0; gx < cols; gx++)
			{
				if (occupied.Contains((gx, gy))) continue;
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(originX + gx * (tileW + gapX), originY + gy * (tileH + gapY), tileW, tileH),
					FillColor = EgoOrbitalPalette.ObsidianBot.WithAlpha(0.22f * p),
					BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.16f * p),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(14f),
					ZIndex = 303,
				});
			}
		}

		// Pass 1: Glowing 90° Orthogonal Inter-City Star-Rail Corridors ONLY
		for (int i = 0; i < cities.Count; i++)
		{
			OpenWorldCitySnapshot a = cities[i];
			EgoRect rA = rects[a.CityId];
			foreach (string targetId in a.ConnectedCityIds ?? [])
			{
				if (string.Compare(a.CityId, targetId, StringComparison.OrdinalIgnoreCase) >= 0) continue;
				if (!byId.TryGetValue(targetId, out OpenWorldCitySnapshot? b)) continue;
				int dx = b.GridX - a.GridX;
				int dy = b.GridY - a.GridY;
				if (Math.Abs(dx) + Math.Abs(dy) != 1) continue;

				bool hot = a.IsCurrent || b.IsCurrent || (hoveredCity is not null && (hoveredCity.CityId == a.CityId || hoveredCity.CityId == b.CityId));
				DrawOrthogonalCorridorBridge(ui, rA, rects[b.CityId], dx != 0, hot ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan, hot ? 16f : 12f, hot ? 5.5f : 3.8f, (hot ? 0.94f : 0.65f) * p, zIndex: 304);
			}
		}

		// Pass 2: City Sector Tiles
		for (int i = 0; i < cities.Count; i++)
		{
			OpenWorldCitySnapshot c = cities[i];
			EgoRect cr = rects[c.CityId];
			EgoColor ac = EgoColor.FromHex(c.AccentHex, EgoOrbitalPalette.ElectricCyan);
			bool hov = hoveredCity is not null && hoveredCity.CityId == c.CityId;
			ref EgoOrbitalElemState st = ref state.Motion.Step(
				EgoId.Hash("ow_atlas_tile").Combine(c.CityId),
				hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: c.IsCurrent);

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, cr, 14f,
				c.IsCurrent ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
				ac.WithAlpha(c.IsCurrent ? 0.24f : 0.10f),
				c.IsCurrent ? EgoOrbitalPalette.ChampagneGold : (hov ? ac : ac.WithAlpha(0.62f)),
				ac, c.IsCurrent || hov ? 2.0f : 1.2f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 305);

			if (c.IsCurrent || hov)
				DrawTacticalCornerBrackets(ui, cr, EgoOrbitalPalette.ChampagneGold.WithAlpha(0.95f * p), zIndex: 308);

			ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Y + 12f, cr.Width - 28f, 20f), ui.TextArena.Alloc(c.IsCurrent ? $"@ {c.Name}" : $"★ {c.Name}"), 14.4f, (c.IsCurrent ? EgoOrbitalPalette.ChampagneGold : ac).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Y + 36f, cr.Width - 28f, 16f), ui.TextArena.Alloc($"{c.RegionTag} · {c.DistrictCount} 格子区块 · {c.NpcCount} 位角色"), 10.2f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Y + 56f, cr.Width - 28f, 15f), ui.TextArena.Alloc(c.Subtitle), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);

			string cta = c.IsCurrent ? "当前所在都市 · 点击展开肉鸽格子地图" : $"点击查看星区地图 · 航程 +{c.TravelMinutes} 分";
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 14f, cr.Bottom - 24f, cr.Width - 28f, 15f), ui.TextArena.Alloc(cta), 9.8f, (c.IsCurrent ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.SoftCyan).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 306);

			if (hov && input.PointerReleased)
			{
				state.ViewedOverworldCityId = c.CityId;
				state.OverworldWorldAtlasMode = false;
			}
		}

		if (hoveredCity is not null)
		{
			footerAccent = EgoColor.FromHex(hoveredCity.AccentHex, EgoOrbitalPalette.ElectricCyan);
			footerTitle = $"✦ {hoveredCity.Name}（格位 {hoveredCity.GridX},{hoveredCity.GridY} · {hoveredCity.RegionTag}） · {hoveredCity.Subtitle}";
			footerDesc = hoveredCity.Description;
		}
		else
		{
			footerAccent = EgoOrbitalPalette.ChampagneGold;
			footerTitle = $"✦ 世界都市正交星图 · 共 {cities.Count} 座开放都市（支持 Studio / Mod 无限扩格新增都市）";
			footerDesc = "点击任意都市格子即可展开其肉鸽风格星区大地图，或点击顶部「启程前往」搭乘跨城星轨航线。";
		}
	}

	private static void DrawOrthogonalCorridorBridge(
		EgoUi ui,
		EgoRect rA,
		EgoRect rB,
		bool horizontal,
		EgoColor col,
		float glowThick,
		float coreThick,
		float alpha,
		int zIndex)
	{
		EgoRect outerR, innerR, doorPip;
		if (horizontal)
		{
			float x0 = MathF.Min(rA.Right, rB.Right) - 2f;
			float x1 = MathF.Max(rA.X, rB.X) + 2f;
			float w = MathF.Max(4f, x1 - x0);
			float cy = rA.Center.Y;
			outerR = new EgoRect(x0, cy - glowThick * 0.5f, w, glowThick);
			innerR = new EgoRect(x0, cy - coreThick * 0.5f, w, coreThick);
			doorPip = new EgoRect((x0 + x1) * 0.5f - 4f, cy - 4f, 8f, 8f);
		}
		else
		{
			float y0 = MathF.Min(rA.Bottom, rB.Bottom) - 2f;
			float y1 = MathF.Max(rA.Y, rB.Y) + 2f;
			float h = MathF.Max(4f, y1 - y0);
			float cx = rA.Center.X;
			outerR = new EgoRect(cx - glowThick * 0.5f, y0, glowThick, h);
			innerR = new EgoRect(cx - coreThick * 0.5f, y0, coreThick, h);
			doorPip = new EgoRect(cx - 4f, (y0 + y1) * 0.5f - 4f, 8f, 8f);
		}

		// Outer corridor bloom
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = outerR,
			FillColor = col.WithAlpha(0.20f * alpha),
			Radius = EgoCornerRadii.All(4f),
			ZIndex = zIndex,
		});
		// Crisp corridor core
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = innerR,
			FillColor = col.WithAlpha(alpha),
			Radius = EgoCornerRadii.All(2f),
			ZIndex = zIndex,
		});
		// Roguelike doorway airlock pip at bridge center
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = doorPip,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = col.WithAlpha(alpha),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(2.5f),
			ZIndex = zIndex,
		});
	}

	private static void DrawTacticalCornerBrackets(EgoUi ui, EgoRect r, EgoColor col, int zIndex)
	{
		const float arm = 10f;
		const float t = 2.2f;
		float o = 3f;
		// Top-left
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X - o, r.Y - o, arm, t), FillColor = col, ZIndex = zIndex });
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X - o, r.Y - o, t, arm), FillColor = col, ZIndex = zIndex });
		// Top-right
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.Right + o - arm, r.Y - o, arm, t), FillColor = col, ZIndex = zIndex });
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.Right + o - t, r.Y - o, t, arm), FillColor = col, ZIndex = zIndex });
		// Bottom-left
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X - o, r.Bottom + o - t, arm, t), FillColor = col, ZIndex = zIndex });
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.X - o, r.Bottom + o - arm, t, arm), FillColor = col, ZIndex = zIndex });
		// Bottom-right
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.Right + o - arm, r.Bottom + o - t, arm, t), FillColor = col, ZIndex = zIndex });
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(r.Right + o - t, r.Bottom + o - arm, t, arm), FillColor = col, ZIndex = zIndex });
	}

	private static void ComputeShortestPathHighlight(
		string startId,
		string goalId,
		Dictionary<string, TransitDistrictSnapshot> byId,
		HashSet<string> pathNodes,
		HashSet<string> pathEdges)
	{
		if (string.Equals(startId, goalId, StringComparison.OrdinalIgnoreCase))
			return;

		var prev = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var queue = new Queue<string>();
		var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { startId };
		queue.Enqueue(startId);

		bool found = false;
		while (queue.Count > 0)
		{
			string cur = queue.Dequeue();
			if (!byId.TryGetValue(cur, out TransitDistrictSnapshot? node) || node is null) continue;
			foreach (string next in node.ConnectedDistrictIds)
			{
				if (!byId.ContainsKey(next) || !visited.Add(next)) continue;
				prev[next] = cur;
				if (string.Equals(next, goalId, StringComparison.OrdinalIgnoreCase))
				{
					found = true;
					queue.Clear();
					break;
				}
				queue.Enqueue(next);
			}
		}

		if (!found) return;
		string step = goalId;
		while (true)
		{
			pathNodes.Add(step);
			if (!prev.TryGetValue(step, out string? parent)) break;
			pathEdges.Add(MakeUndirectedKey(step, parent));
			step = parent;
			if (string.Equals(step, startId, StringComparison.OrdinalIgnoreCase))
			{
				pathNodes.Add(startId);
				break;
			}
		}
	}

	private static string MakeUndirectedKey(string a, string b) =>
		string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0 ? $"{a}|{b}" : $"{b}|{a}";

	private static string ResolveDistrictRoleGlyph(string districtId, string name)
	{
		if (districtId.Contains("home", StringComparison.OrdinalIgnoreCase) || districtId.Contains("inn", StringComparison.OrdinalIgnoreCase) || districtId.Contains("dorm", StringComparison.OrdinalIgnoreCase))
			return "⌂";
		if (districtId.Contains("arena", StringComparison.OrdinalIgnoreCase) || districtId.Contains("amphitheater", StringComparison.OrdinalIgnoreCase) || districtId.Contains("colosseum", StringComparison.OrdinalIgnoreCase) || districtId.Contains("academy", StringComparison.OrdinalIgnoreCase))
			return "⚔";
		if (districtId.Contains("commercial", StringComparison.OrdinalIgnoreCase) || districtId.Contains("market", StringComparison.OrdinalIgnoreCase) || districtId.Contains("exchange", StringComparison.OrdinalIgnoreCase))
			return "$";
		if (districtId.Contains("workshop", StringComparison.OrdinalIgnoreCase) || districtId.Contains("shipyard", StringComparison.OrdinalIgnoreCase) || districtId.Contains("foundry", StringComparison.OrdinalIgnoreCase))
			return "⚙";
		if (districtId.Contains("spire", StringComparison.OrdinalIgnoreCase) || districtId.Contains("dock", StringComparison.OrdinalIgnoreCase) || districtId.Contains("pier", StringComparison.OrdinalIgnoreCase) || districtId.Contains("harbor", StringComparison.OrdinalIgnoreCase))
			return "◈";
		if (districtId.Contains("observatory", StringComparison.OrdinalIgnoreCase) || districtId.Contains("sanctum", StringComparison.OrdinalIgnoreCase) || districtId.Contains("library", StringComparison.OrdinalIgnoreCase))
			return "✦";
		return name.Contains("公园") || name.Contains("庭院") || name.Contains("回廊") ? "❀" : "★";
	}
}
