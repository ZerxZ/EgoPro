using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 剧场右上角的可折叠街区小地图。
/// Uses crisp GPU-tinted Lucide vector icons, balanced near-square tiles, glowing current-room beacon,
/// emerald NPC count pips, and strict 90° orthogonal doorway corridors (ZERO ASCII `.`/`@` clutter!).
/// </summary>
internal static class ExplorationRoguelikeMinimapHelper
{
	public static void RenderDistrictRoomGrid(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect gridArea,
		bool inputBlocked,
		bool compactSquareStyle,
		in ExplorationEgoUiViews.Callbacks cb,
		out string hoveredFooterText)
	{
		string curRoomNpcs = FormatRoomNpcNames(snap, snap.RoomId, maxNames: 2);
		hoveredFooterText = string.IsNullOrEmpty(curRoomNpcs)
			? snap.RoomName
			: $"{snap.RoomName} · {curRoomNpcs}";
		var rooms = snap.MinimapCells;
		var valid = new List<MinimapCellSnapshot>(rooms.Count);
		for (int i = 0; i < rooms.Count; i++)
		{
			if (rooms[i].Exists && !string.IsNullOrEmpty(rooms[i].RoomId))
				valid.Add(rooms[i]);
		}

		if (valid.Count == 0)
			return;

		// Tight unbounded bounding box (avoid wasting vertical rows on wide horizontal districts!)
		int minGx = valid[0].GridX, maxGx = valid[0].GridX;
		int minGy = valid[0].GridY, maxGy = valid[0].GridY;
		for (int i = 1; i < valid.Count; i++)
		{
			if (valid[i].GridX < minGx) minGx = valid[i].GridX;
			if (valid[i].GridX > maxGx) maxGx = valid[i].GridX;
			if (valid[i].GridY < minGy) minGy = valid[i].GridY;
			if (valid[i].GridY > maxGy) maxGy = valid[i].GridY;
		}

		int rawCols = maxGx - minGx + 1;
		int rawRows = maxGy - minGy + 1;
		int cols = Math.Max(3, rawCols);
		int rows = Math.Max(2, rawRows);
		int offX = (cols - rawCols) / 2;
		int offY = (rows - rawRows) / 2;

		const float pad = 9f;
		float gap = compactSquareStyle ? 7f : 8f;
		float availW = MathF.Max(40f, gridArea.Width - pad * 2f);
		float availH = MathF.Max(36f, gridArea.Height - pad * 2f);

		float maxW = (availW - gap * (cols - 1)) / cols;
		float maxH = (availH - gap * (rows - 1)) / rows;
		float cellW, cellH;
		if (compactSquareStyle)
		{
			float side = Math.Clamp(MathF.Min(maxW, maxH), 22f, 52f);
			cellW = side;
			cellH = side;
		}
		else
		{
			// Keep tiles balanced & tactile (near-square to gentle 1.28:1 landscape, never flat squashed slivers!)
			float baseH = Math.Clamp(maxH, 24f, 44f);
			cellW = Math.Clamp(MathF.Min(maxW, baseH * 1.28f), 26f, 58f);
			cellH = Math.Clamp(MathF.Min(maxH, cellW * 0.96f), 24f, 44f);
		}

		float totalW = cols * cellW + (cols - 1) * gap;
		float totalH = rows * cellH + (rows - 1) * gap;
		float originX = gridArea.X + (gridArea.Width - totalW) * 0.5f;
		float originY = gridArea.Y + (gridArea.Height - totalH) * 0.5f;

		var byCoord = new Dictionary<(int X, int Y), MinimapCellSnapshot>(valid.Count);
		var rectById = new Dictionary<string, EgoRect>(valid.Count, StringComparer.OrdinalIgnoreCase);
		var coordById = new Dictionary<string, (int X, int Y)>(valid.Count, StringComparer.OrdinalIgnoreCase);

		for (int i = 0; i < valid.Count; i++)
		{
			MinimapCellSnapshot rm = valid[i];
			int cx = (rm.GridX - minGx) + offX;
			int cy = (rm.GridY - minGy) + offY;
			var r = new EgoRect(originX + cx * (cellW + gap), originY + cy * (cellH + gap), cellW, cellH);
			byCoord[(cx, cy)] = rm;
			rectById[rm.RoomId] = r;
			coordById[rm.RoomId] = (rm.GridX, rm.GridY);
		}

		// Pass 0: Ultra-subtle blueprint grid markers ONLY on sparse inner slots (no heavy black checkerboard void!)
		if (compactSquareStyle)
		{
			EgoColor emptyWellFill = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.42f);
			EgoColor emptyWellBorder = EgoOrbitalPalette.BorderDim.WithAlpha(0.14f);
			for (int gy = 0; gy < rows; gy++)
			{
				for (int gx = 0; gx < cols; gx++)
				{
					if (byCoord.ContainsKey((gx, gy)))
						continue;
					var er = new EgoRect(originX + gx * (cellW + gap), originY + gy * (cellH + gap), cellW, cellH);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = er,
						FillColor = emptyWellFill,
						BorderColor = emptyWellBorder,
						BorderWidth = 0.7f,
						Radius = EgoCornerRadii.All(5f),
						ZIndex = 1,
					});
				}
			}
		}

		// Pass 1: Crisp 90° Orthogonal Doorway Corridors (golden for reachable exits from current room)
		float barThick = 3.8f;
		for (int i = 0; i < valid.Count; i++)
		{
			MinimapCellSnapshot a = valid[i];
			if (a.ConnectedRoomIds is null || !rectById.TryGetValue(a.RoomId, out EgoRect rA))
				continue;

			for (int j = 0; j < a.ConnectedRoomIds.Count; j++)
			{
				string targetId = a.ConnectedRoomIds[j];
				if (string.Compare(a.RoomId, targetId, StringComparison.OrdinalIgnoreCase) >= 0)
					continue;
				if (!rectById.TryGetValue(targetId, out EgoRect rB) || !coordById.TryGetValue(targetId, out var cB))
					continue;

				int dx = cB.X - a.GridX;
				int dy = cB.Y - a.GridY;
				if (Math.Abs(dx) + Math.Abs(dy) != 1)
					continue;

				bool hot = a.IsCurrent || string.Equals(targetId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
				bool bothRevealed = a.IsRevealed && valid.Any(v => string.Equals(v.RoomId, targetId, StringComparison.OrdinalIgnoreCase) && v.IsRevealed);
				EgoColor barCol = hot
					? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.92f)
					: (bothRevealed ? EgoOrbitalPalette.ElectricCyan.WithAlpha(0.58f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.40f));

				EgoRect bridge;
				if (dx != 0)
				{
					float x0 = MathF.Min(rA.Right, rB.Right) - 1.5f;
					float x1 = MathF.Max(rA.X, rB.X) + 1.5f;
					bridge = new EgoRect(x0, rA.Center.Y - barThick * 0.5f, MathF.Max(2f, x1 - x0), barThick);
				}
				else
				{
					float y0 = MathF.Min(rA.Bottom, rB.Bottom) - 1.5f;
					float y1 = MathF.Max(rA.Y, rB.Y) + 1.5f;
					bridge = new EgoRect(rA.Center.X - barThick * 0.5f, y0, barThick, MathF.Max(2f, y1 - y0));
				}

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = bridge,
					FillColor = barCol,
					Radius = EgoCornerRadii.All(1.8f),
					ZIndex = 2,
				});
			}
		}

		// Pass 2: Tactile Clickable Room Nodes with Crisp Lucide Vector Icons
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		float iconSz = Math.Clamp(MathF.Min(cellW, cellH) * 0.46f, 11f, 16f);

		for (int i = 0; i < valid.Count; i++)
		{
			MinimapCellSnapshot cell = valid[i];
			EgoRect cr = rectById[cell.RoomId];
			EgoColor accent = EgoColor.FromHex(cell.AccentHex, EgoOrbitalPalette.ElectricCyan);
			bool clickable = !cell.IsCurrent && (cell.IsAdjacent || cell.IsVisited || cell.IsRevealed);
			bool hov = !inputBlocked && cr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
			if (hov)
			{
				string roomNpcNames = cell.IsRevealed && cell.NpcCount > 0
					? FormatRoomNpcNames(snap, cell.RoomId, maxNames: 3)
					: "";
				hoveredFooterText = cell.IsCurrent
					? (string.IsNullOrEmpty(roomNpcNames) ? ViewText.Format("ui.exploration.exploration_roguelike_minimap_helper.district_room_grid", ("room_name", cell.RoomName)) : ViewText.Format("ui.exploration.exploration_roguelike_minimap_helper.district_room_grid.2", ("room_name", cell.RoomName), ("room_npc_names", roomNpcNames)))
					: (cell.IsRevealed
						? (string.IsNullOrEmpty(roomNpcNames)
							? ViewText.Format("ui.exploration.exploration_roguelike_minimap_helper.district_room_grid.3", ("room_name", cell.RoomName))
							: ViewText.Format("ui.exploration.exploration_roguelike_minimap_helper.district_room_grid.4", ("room_name", cell.RoomName), ("room_npc_names", roomNpcNames)))
						: ViewText.Get("ui.exploration.exploration_roguelike_minimap_helper.district_room_grid.5"));
			}

			state.Motion.Step(
				EgoId.Hash(compactSquareStyle ? "lt_mm_tile" : "hud_mm_tile").Combine(cell.RoomId),
				hov && clickable, hov && clickable && input.PointerDown, hov && clickable && input.PointerPressed, 0.5f, 0.5f, i, dt);

			EgoColor bgCol = cell.IsCurrent
				? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.24f)
				: (cell.IsRevealed
					? (hov ? EgoOrbitalPalette.ObsidianSelected : (cell.IsAdjacent ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill))
					: (hov ? EgoOrbitalPalette.ObsidianPill : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.74f)));
			EgoColor bdCol = cell.IsCurrent
				? EgoOrbitalPalette.ChampagneGold
				: (cell.HasIncident
					? (cell.IsUrgentIncident ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ChampagneGold)
					: (hov ? EgoOrbitalPalette.SoftCyan : (cell.IsAdjacent ? EgoOrbitalPalette.ElectricCyan.WithAlpha(0.86f) : (cell.IsRevealed ? accent.WithAlpha(0.50f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f)))));

			// Subtle outer halo glow on Current Room
			if (cell.IsCurrent)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(cr.X - 2f, cr.Y - 2f, cr.Width + 4f, cr.Height + 4f),
					FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.14f),
					Radius = EgoCornerRadii.All(9f),
					ZIndex = 2,
				});
			}

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = bgCol,
				BorderColor = bdCol,
				BorderWidth = cell.IsCurrent || hov ? 1.8f : (cell.IsAdjacent ? 1.25f : 0.9f),
				Radius = EgoCornerRadii.All(7f),
				ZIndex = 3,
			});

			// Crisp Vector Iconography (Current Beacon / Room POI / Unexplored Question / Clean Node Dot)
			if (cell.IsCurrent)
			{
				EgoColor pinCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
				ui.DrawBuffer.AddImage(
					new EgoRect(cr.Center.X - iconSz * 0.5f, cr.Center.Y - iconSz * 0.5f, iconSz, iconSz),
					CyberIcons.PackTextureId(CyberIcon.Star, pinCol),
					EgoColor.White, default, 4);
			}
			else if (!cell.IsRevealed)
			{
				float qSz = iconSz * 0.90f;
				ui.DrawBuffer.AddImage(
					new EgoRect(cr.Center.X - qSz * 0.5f, cr.Center.Y - qSz * 0.5f, qSz, qSz),
					CyberIcons.PackTextureId(CyberIcon.CircleHelp, hov ? EgoOrbitalPalette.SoftCyan : EgoOrbitalPalette.TextDim),
					EgoColor.White, default, 4);
			}
			else if (TryResolvePoiIcon(cell.MarkerGlyph, out CyberIcon poiIcon))
			{
				EgoColor icCol = (hov ? EgoOrbitalPalette.TextBright : accent).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
				ui.DrawBuffer.AddImage(
					new EgoRect(cr.Center.X - iconSz * 0.5f, cr.Center.Y - iconSz * 0.5f, iconSz, iconSz),
					CyberIcons.PackTextureId(poiIcon, icCol),
					EgoColor.White, default, 4);
			}
			else
			{
				// Clean subtle node gem instead of raw monospace "."
				float dotSz = cell.IsAdjacent ? 6.5f : 5.0f;
				EgoColor dotCol = hov
					? EgoOrbitalPalette.TextBright
					: (cell.IsAdjacent ? EgoOrbitalPalette.ElectricCyan : accent.WithAlpha(0.70f));
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(cr.Center.X - dotSz * 0.5f, cr.Center.Y - dotSz * 0.5f, dotSz, dotSz),
					FillColor = dotCol,
					Radius = EgoCornerRadii.All(dotSz * 0.5f),
					ZIndex = 4,
				});
			}

			// Emerald NPC Presence Indicator (top-right inside tile — shows count pill when 2+ NPCs!)
			if (cell.IsRevealed && cell.NpcCount > 0)
			{
				if (cell.NpcCount >= 2 && cr.Width >= 32f)
				{
					var badgeR = new EgoRect(cr.Right - 14f, cr.Y + 2f, 12f, 11f);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = badgeR,
						FillColor = EgoOrbitalPalette.EmeraldGlow,
						Radius = EgoCornerRadii.All(5.5f),
						ZIndex = 5,
					});
					ui.DrawBuffer.AddText(
						new EgoRect(badgeR.X, badgeR.Y - 0.5f, badgeR.Width, badgeR.Height),
						ui.TextArena.Alloc(cell.NpcCount > 9 ? "9+" : cell.NpcCount.ToString()),
						7.8f, EgoOrbitalPalette.CanvasVoid, bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 6);
				}
				else
				{
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(cr.Right - 8f, cr.Y + 3f, 5.5f, 5.5f),
						FillColor = EgoOrbitalPalette.EmeraldGlow,
						Radius = EgoCornerRadii.All(3f),
						ZIndex = 5,
					});
				}
			}

			// Incident Indicator Pip (bottom-right inside tile)
			if (cell.HasIncident)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(cr.Right - 8f, cr.Bottom - 8f, 5.5f, 5.5f),
					FillColor = cell.IsUrgentIncident ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ChampagneGold,
					Radius = EgoCornerRadii.All(3f),
					ZIndex = 5,
				});
			}

			if (hov && clickable && ui.TryConsumePointerRelease())
				cb.MoveToRoom(cell.RoomId);
		}
	}

	private static string FormatRoomNpcNames(ExplorationUiSnapshot snap, string roomId, int maxNames)
	{
		if (string.IsNullOrEmpty(roomId))
			return "";
		IReadOnlyList<TargetNpcSnapshot> source = snap.AllRosterNpcs is { Count: > 0 } ? snap.AllRosterNpcs : snap.PresentNpcs;
		List<string>? names = null;
		int total = 0;
		for (int i = 0; i < source.Count; i++)
		{
			TargetNpcSnapshot npc = source[i];
			if (!npc.IsUnlocked || !string.Equals(npc.RoomId, roomId, StringComparison.OrdinalIgnoreCase))
				continue;
			total++;
			names ??= new List<string>(maxNames);
			if (names.Count < maxNames)
				names.Add(npc.ShortName);
		}
		if (total == 0 || names is null)
			return "";
		string joined = string.Join("、", names);
		return total > names.Count ? ViewText.Format("ui.exploration.exploration_roguelike_minimap_helper.room_npc_names", ("joined", joined), ("total", total)) : joined;
	}

	private static bool TryResolvePoiIcon(string raw, out CyberIcon icon)
	{
		switch (raw)
		{
			case "D": icon = CyberIcon.Swords; return true;
			case "$": icon = CyberIcon.Store; return true;
			case "B": icon = CyberIcon.Home; return true;
			case "T": icon = CyberIcon.Compass; return true;
			case "R": icon = CyberIcon.Sparkles; return true;
			case "!": icon = CyberIcon.Zap; return true;
			default: icon = CyberIcon.None; return false;
		}
	}
}
