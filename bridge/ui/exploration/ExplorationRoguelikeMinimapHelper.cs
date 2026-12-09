using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Shared decoupled <b>Roguelike Orthogonal Square-Tile Room Minimap</b> renderer used by all 3 exploration modes:
/// <list type="bullet">
///   <item>Mode 1 (SLG / Gal): top-right collapsible HUD minimap;</item>
///   <item>Mode 2 (三栏书页 · Lilith's Throne style): bottom-left dark square-tile dungeon minimap;</item>
///   <item>Mode 3 (Era 经典): right sidebar room minimap.</item>
/// </list>
/// Unbounded integer grid <c>(GridX, GridY)</c> — auto-fits 3×3, 4×3, 5×3, 5×4+ room clusters with crisp
/// 90° horizontal/vertical doorway bridges and ZERO messy diagonal lines!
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
		hoveredFooterText = snap.RoomName;
		var rooms = snap.MinimapCells;
		var valid = new List<MinimapCellSnapshot>(rooms.Count);
		for (int i = 0; i < rooms.Count; i++)
		{
			if (rooms[i].Exists && !string.IsNullOrEmpty(rooms[i].RoomId))
				valid.Add(rooms[i]);
		}

		if (valid.Count == 0)
			return;

		// Dynamic unbounded bounding box (at least 3×3 so compact districts look centered & balanced)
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
		int rows = Math.Max(3, rawRows);
		// Center smaller clusters inside the minimum 3×3 window
		int offX = (cols - rawCols) / 2;
		int offY = (rows - rawRows) / 2;

		const float pad = 8f;
		float gap = compactSquareStyle ? 7f : 8f;
		float availW = MathF.Max(40f, gridArea.Width - pad * 2f);
		float availH = MathF.Max(40f, gridArea.Height - pad * 2f);

		float cellW, cellH;
		if (compactSquareStyle)
		{
			float side = MathF.Min((availW - gap * (cols - 1)) / cols, (availH - gap * (rows - 1)) / rows);
			side = Math.Clamp(side, 22f, 52f);
			cellW = side;
			cellH = side;
		}
		else
		{
			cellW = MathF.Max(26f, (availW - gap * (cols - 1)) / cols);
			cellH = MathF.Max(22f, (availH - gap * (rows - 1)) / rows);
		}

		float totalW = cols * cellW + (cols - 1) * gap;
		float totalH = rows * cellH + (rows - 1) * gap;
		float originX = gridArea.X + (gridArea.Width - totalW) * 0.5f;
		float originY = gridArea.Y + (gridArea.Height - totalH) * 0.5f;

		// Lookup occupied grid slots & pixel rects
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

		// Pass 0: Subtle blueprint empty-tile wells (clean Lilith's Throne / Isaac grid aesthetic!)
		EgoColor emptyWellFill = EgoOrbitalPalette.CanvasVoid.WithAlpha(compactSquareStyle ? 0.52f : 0.34f);
		EgoColor emptyWellBorder = EgoOrbitalPalette.BorderDim.WithAlpha(compactSquareStyle ? 0.18f : 0.14f);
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
					BorderWidth = 0.8f,
					Radius = EgoCornerRadii.All(compactSquareStyle ? 5f : 6f),
					ZIndex = 1,
				});
			}
		}

		// Pass 1: Crisp 90° Orthogonal Doorway Bridges ONLY (ZERO diagonal spaghetti!)
		float barThick = compactSquareStyle ? 4.0f : 3.6f;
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
					continue; // Strictly orthogonal doorway bars!

				bool hot = a.IsCurrent || string.Equals(targetId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
				EgoColor barCol = hot
					? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.92f)
					: EgoOrbitalPalette.ElectricCyan.WithAlpha(0.55f);

				EgoRect bridge;
				if (dx != 0)
				{
					float x0 = MathF.Min(rA.Right, rB.Right) - 1f;
					float x1 = MathF.Max(rA.X, rB.X) + 1f;
					bridge = new EgoRect(x0, rA.Center.Y - barThick * 0.5f, MathF.Max(2f, x1 - x0), barThick);
				}
				else
				{
					float y0 = MathF.Min(rA.Bottom, rB.Bottom) - 1f;
					float y1 = MathF.Max(rA.Y, rB.Y) + 1f;
					bridge = new EgoRect(rA.Center.X - barThick * 0.5f, y0, barThick, MathF.Max(2f, y1 - y0));
				}

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = bridge,
					FillColor = barCol,
					Radius = EgoCornerRadii.All(1.5f),
					ZIndex = 2,
				});
			}
		}

		// Pass 2: Clickable Roguelike Room Grid Tiles
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool showShortName = !compactSquareStyle && cellH >= 42f && cellW >= 88f;

		for (int i = 0; i < valid.Count; i++)
		{
			MinimapCellSnapshot cell = valid[i];
			EgoRect cr = rectById[cell.RoomId];
			EgoColor accent = EgoColor.FromHex(cell.AccentHex, EgoOrbitalPalette.ElectricCyan);
			bool clickable = !cell.IsCurrent && (cell.IsAdjacent || cell.IsVisited || cell.IsRevealed);
			bool hov = !inputBlocked && cr.Contains(input.PointerPos);
			if (hov)
			{
				hoveredFooterText = cell.IsRevealed
					? $"{cell.RoomName}{(cell.NpcCount > 0 ? $" · {cell.NpcCount}人" : "")}"
					: "未探明区域（点击探索）";
			}

			state.Motion.Step(
				EgoId.Hash(compactSquareStyle ? "lt_mm_tile" : "hud_mm_tile").Combine(cell.RoomId),
				hov && clickable, hov && clickable && input.PointerDown, hov && clickable && input.PointerPressed, 0.5f, 0.5f, i, dt);

			EgoColor bgCol = cell.IsCurrent
				? EgoOrbitalPalette.ObsidianSelected
				: (cell.IsRevealed
					? (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill)
					: EgoOrbitalPalette.ObsidianBot.WithAlpha(0.76f));
			EgoColor bdCol = cell.IsCurrent
				? EgoOrbitalPalette.ChampagneGold
				: (cell.HasIncident
					? (cell.IsUrgentIncident ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ChampagneGold)
					: (hov ? EgoOrbitalPalette.SoftCyan : (cell.IsAdjacent ? accent.WithAlpha(0.88f) : (cell.IsRevealed ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f)))));

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = bgCol,
				BorderColor = bdCol,
				BorderWidth = cell.IsCurrent || hov ? 1.8f : (cell.IsAdjacent ? 1.2f : 0.9f),
				Radius = EgoCornerRadii.All(compactSquareStyle ? 6f : 7f),
				ZIndex = 3,
			});

			// Inner subtle highlight bar on current room tile
			if (cell.IsCurrent)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(cr.X + 3f, cr.Y + 3f, cr.Width - 6f, cr.Height - 6f),
					FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.14f),
					Radius = EgoCornerRadii.All(4f),
					ZIndex = 3,
				});
			}

			string glyph = cell.IsCurrent ? "@" : (cell.IsRevealed ? ResolveRoguelikeGlyph(cell.MarkerGlyph) : "?");
			EgoColor glyphCol = cell.IsCurrent
				? EgoOrbitalPalette.ChampagneGold
				: (cell.IsRevealed ? accent : EgoOrbitalPalette.TextDim);

			if (showShortName)
			{
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 4f, cr.Y + 2f, 18f, 14f), ui.TextArena.Alloc(glyph), 9.6f, glyphCol, bold: true, monospace: true, zIndex: 4);
				string shortNm = cell.IsRevealed ? cell.RoomName : "未探明";
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 4f, cr.Bottom - 14f, cr.Width - 8f, 12f), ui.TextArena.Alloc(shortNm), 8.2f, cell.IsCurrent ? EgoOrbitalPalette.TextBright : (cell.IsRevealed ? EgoOrbitalPalette.TextBody : EgoOrbitalPalette.TextDim), bold: cell.IsCurrent, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 4);
			}
			else
			{
				float fontSz = Math.Clamp(cellH * 0.38f, 10.0f, 14.5f);
				ui.DrawBuffer.AddText(new EgoRect(cr.X, cr.Center.Y - fontSz * 0.62f, cr.Width, fontSz + 4f), ui.TextArena.Alloc(glyph), fontSz, glyphCol, bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 4);
			}

			// Emerald NPC presence indicator pip (top-right inside tile)
			if (cell.IsRevealed && cell.NpcCount > 0)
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

			// Incident exclamation indicator pip (bottom-right inside tile)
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

	private static string ResolveRoguelikeGlyph(string raw) => raw switch
	{
		"D" => "⚔",
		"$" => "$",
		"B" => "⌂",
		"T" => "T",
		"R" => "✦",
		"!" => "!",
		_ => "·",
	};
}
