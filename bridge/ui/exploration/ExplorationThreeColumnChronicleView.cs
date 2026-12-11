using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Decoupled Mode 2 Exploration UI: <b>Three-Column Chronicle Mode (参考三栏书页交互模式 · Lilith's Throne Style)</b>.
/// <list type="bullet">
///   <item><b>Left Column (~19%)</b>: District/Room header, Player vital bars (体力 / 气力 / 共鸣 + DP/口碑 + status icons),
///     bottom-left date/weekday ribbon + <b>Roguelike Square-Tile Orthogonal Minimap</b> + 5-icon utility dock;</item>
///   <item><b>Center Column (~62%)</b>: Centered scene header, immersive continuous novel-style color-coded narrative reader,
///     and bottom <b>5×3 Hotkey Action Matrix</b> (<c>1..5</c>, <c>SHIFT+1..5</c>, <c>CTRL+1..5</c>) with <c>&lt;</c>/<c>&gt;</c> category paging;</item>
///   <item><b>Right Column (~19%)</b>: Region safety header, <b>在场角色</b> clickable roster, <b>附近设施与词缀</b> interactive list,
///     and color-coded bottom-right <b>事件日志</b> feed.</item>
/// </list>
/// 100% theme-synchronized via live <see cref="EgoOrbitalPalette"/> tokens.
/// </summary>
internal static class ExplorationThreeColumnChronicleView
{
	private static readonly string[] s_weekdays = ["一", "二", "三", "四", "五", "六", "日"];

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		// Responsive 3-column -> 2-column -> 1-column degradation so narrow/mobile viewports (e.g. 900x412) NEVER overflow!
		const float colGap = 10f;
		bool showRightCol = area.Width >= 1060f;
		bool showLeftCol = area.Width >= 760f;

		if (showLeftCol && showRightCol)
		{
			float leftW = Math.Clamp(area.Width * 0.195f, 250f, 304f);
			float rightW = Math.Clamp(area.Width * 0.190f, 240f, 294f);
			float centerW = MathF.Max(420f, area.Width - leftW - rightW - colGap * 2f);

			var leftRect = new EgoRect(area.X, area.Y, leftW, area.Height);
			var centerRect = new EgoRect(leftRect.Right + colGap, area.Y, centerW, area.Height);
			var rightRect = new EgoRect(centerRect.Right + colGap, area.Y, rightW, area.Height);

			RenderLeftColumn(ui, state, snap, leftRect, inputBlocked, in cb);
			RenderCenterChronicleColumn(ui, state, snap, centerRect, inputBlocked, in cb);
			RenderRightRosterAndLogColumn(ui, state, snap, rightRect, inputBlocked, in cb);
		}
		else if (showLeftCol)
		{
			float leftW = Math.Clamp(area.Width * 0.26f, 210f, 260f);
			float centerW = MathF.Max(360f, area.Width - leftW - colGap);
			var leftRect = new EgoRect(area.X, area.Y, leftW, area.Height);
			var centerRect = new EgoRect(leftRect.Right + colGap, area.Y, centerW, area.Height);

			RenderLeftColumn(ui, state, snap, leftRect, inputBlocked, in cb);
			RenderCenterChronicleColumn(ui, state, snap, centerRect, inputBlocked, in cb);
		}
		else
		{
			RenderCenterChronicleColumn(ui, state, snap, area, inputBlocked, in cb);
		}
	}

	// =========================================================================
	// 1. LEFT COLUMN: Location Header + Player Vitals + Bottom-Left Roguelike Grid Minimap + Icon Bar
	// =========================================================================

	private static void RenderLeftColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect col,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor distCol = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);
		var input = ui.Input;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, col, 12f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, distCol, 1f, frostStrength: 0.10f);

		float x = col.X + 10f;
		float w = col.Width - 20f;
		float y = col.Y + 10f;

		// A. Top District & Room Banner (WCAG-safe readable district color on both Dark & Warm Ivory Light themes)
		EgoColor readableDistCol = distCol.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, minRatio: 4.5f);
		float dTitH = MathF.Max(18f, ui.MeasureText(snap.DistrictName.AsSpan(), 13.6f, bold: true).Y);
		float dSubH = MathF.Max(14f, ui.MeasureText(snap.RoomName.AsSpan(), 10.6f, bold: false).Y);
		float locBoxH = MathF.Max(50f, dTitH + dSubH + 14f);
		var locBox = new EgoRect(x, y, w, locBoxH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = locBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.70f),
			BorderColor = readableDistCol.WithAlpha(0.40f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(8f),
		});
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 6f, locBox.Y + 5f, locBox.Width - 12f, dTitH + 2f), ui.TextArena.Alloc(snap.DistrictName), 13.6f, readableDistCol, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 6f, locBox.Y + 7f + dTitH, locBox.Width - 12f, dSubH + 2f), ui.TextArena.Alloc(snap.RoomName), 10.6f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		y = locBox.Bottom + 8f;

		// B. Player Profile & Horizontal Vital Bars Card (HP/Stamina, Spirit, Resonance + Quick Badges)
		bool compactColH = col.Height < 460f;
		float vitalsH = compactColH ? MathF.Min(176f, col.Height - locBoxH - 72f) : 204f;
		var vitCard = new EgoRect(x, y, w, vitalsH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = vitCard,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.86f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.65f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(9f),
		});

		// Player Name Header (clickable -> opens Player Character Sheet!)
		var nameRow = new EgoRect(vitCard.X + 8f, vitCard.Y + 7f, vitCard.Width - 16f, 28f);
		bool nmHov = !inputBlocked && nameRow.Contains(input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = nameRow,
			FillColor = nmHov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.CanvasVoid.WithAlpha(0.65f),
			BorderColor = nmHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim.WithAlpha(0.45f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(7f),
		});
		int rankLv = Math.Max(1, 1 + snap.Reputation / 20);
		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
		EgoColor roseCol = EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
		ui.DrawBuffer.AddText(new EgoRect(nameRow.X + 8f, nameRow.Y + 5f, nameRow.Width - 16f, 18f), ui.TextArena.Alloc($"★ {snap.PlayerName} · Lv.{rankLv}"), 12.4f, goldCol, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		if (nmHov && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.PlayerSheetOverlayOpen = true;
		}

		// Currency & Key RPG Counters Row (DP + 口碑 + 胜场 + 同行)
		float ry = nameRow.Bottom + 6f;
		float halfW = (vitCard.Width - 20f) * 0.5f;
		ui.DrawBuffer.AddText(new EgoRect(vitCard.X + 10f, ry, halfW, 16f), ui.TextArena.Alloc($"✦ {snap.DpCoins} DP"), 11.2f, goldCol, bold: true, monospace: true);
		ui.DrawBuffer.AddText(new EgoRect(vitCard.X + 10f + halfW, ry, halfW, 16f), ui.TextArena.Alloc($"★ 口碑 {snap.Reputation}"), 11.0f, roseCol, bold: true, textAlign: EgoAlign.End, monospace: true);
		ry += 20f;

		string subStats = $"胜场 {snap.DuelsWon}  ·  卡灵 {snap.UnlockedSpiritCount}/{snap.TotalSpiritCount}  ·  同行 {snap.PartyCount}";
		ui.DrawBuffer.AddText(new EgoRect(vitCard.X + 10f, ry, vitCard.Width - 20f, 15f), ui.TextArena.Alloc(subStats), 9.6f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		ry += 20f;

		// 3 Iconic Horizontal Progress Bars (体力 Crimson, 气力 Violet, 共鸣 Cyan)
		DrawChronicleBar(ui, new EgoRect(vitCard.X + 10f, ry, vitCard.Width - 20f, 17f), "体力", $"{snap.Stamina}/{snap.MaxStamina}", state.StaminaRatio, EgoColor.FromRgba(225, 62, 108, 255));
		ry += 22f;
		DrawChronicleBar(ui, new EgoRect(vitCard.X + 10f, ry, vitCard.Width - 20f, 17f), "气力", $"{snap.Spirit}/{snap.MaxSpirit}", state.SpiritRatio, EgoColor.FromRgba(168, 92, 246, 255));
		ry += 22f;
		float resRatio = snap.FocusedTarget is not null ? Math.Clamp(snap.FocusedTarget.FavorabilityRatio, 0.05f, 1f) : Math.Clamp(snap.Reputation / 100f, 0.08f, 1f);
		string resVal = snap.FocusedTarget is not null ? $"{snap.FocusedTarget.FavorabilityPercent}%" : $"{snap.Reputation}";
		DrawChronicleBar(ui, new EgoRect(vitCard.X + 10f, ry, vitCard.Width - 20f, 17f), snap.FocusedTarget is not null ? "好感" : "声望", resVal, resRatio, EgoOrbitalPalette.ElectricCyan);
		ry += 24f;

		// 4 Square Status / Quick Icon Badges (Gender, Deck, SafeMode, Dossier)
		float badgeSz = 26f;
		float badgeGap = 7f;
		float bx = vitCard.X + 10f;
		if (DrawSquareIconButton(ui, new EgoRect(bx, ry, badgeSz, badgeSz), CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, inputBlocked))
		{
			state.CloseAllOverlays();
			state.PlayerSheetOverlayOpen = true;
		}
		bx += badgeSz + badgeGap;
		if (DrawSquareIconButton(ui, new EgoRect(bx, ry, badgeSz, badgeSz), CyberIcons.PackTextureId(CyberIcon.Layers, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, inputBlocked))
			cb.ExecuteCommand(300);
		bx += badgeSz + badgeGap;
		EgoColor safeCol = state.SafeStreamMode ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.RoseOrbit;
		if (DrawSquareIconButton(ui, new EgoRect(bx, ry, badgeSz, badgeSz), CyberIcons.PackTextureId(CyberIcon.Shield, safeCol), safeCol, state.SafeStreamMode, inputBlocked))
			cb.ToggleSafeStreamMode();
		bx += badgeSz + badgeGap;
		if (DrawSquareIconButton(ui, new EgoRect(bx, ry, badgeSz, badgeSz), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, false, inputBlocked))
			cb.OpenSpiritChamber();

		// Right-aligned gender tag chip
		ui.DrawBuffer.AddText(new EgoRect(bx + badgeSz + 6f, ry + 6f, MathF.Max(40f, vitCard.Right - (bx + badgeSz + 14f)), 15f), ui.TextArena.Alloc(snap.PlayerGenderLabel), 9.8f, EgoOrbitalPalette.TextMuted, bold: true, textAlign: EgoAlign.End);

		// C. Bottom-Left Dock: Labeled 5-Button Utility Bar + Stretched Roguelike Square-Tile Minimap (zero dead vertical void!)
		const float bottomIconsH = 44f;
		var iconBar = new EgoRect(x, col.Bottom - bottomIconsH - 8f, w, bottomIconsH);

		float mapAvailTop = vitCard.Bottom + 10f;
		float availForMap = iconBar.Y - 8f - mapAvailTop;
		if (availForMap >= 140f)
		{
			float mapSectionH = Math.Clamp(availForMap, 140f, 380f);
			var mapSection = new EgoRect(x, iconBar.Y - 8f - mapSectionH, w, mapSectionH);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = mapSection,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.84f),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
			});

			// Date & Weekday Ribbon (like Lilith's Throne bottom-left calendar strip!)
			float my = mapSection.Y + 6f;
			ui.DrawBuffer.AddText(new EgoRect(mapSection.X + 8f, my, mapSection.Width * 0.54f, 16f), ui.TextArena.Alloc($"第 {snap.Day} 日 · {snap.TimeSlotLabel}"), 10.6f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f), bold: true);
			ui.DrawBuffer.AddText(new EgoRect(mapSection.X + mapSection.Width * 0.54f, my, mapSection.Width * 0.46f - 8f, 16f), ui.TextArena.Alloc(snap.ClockText), 10.6f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.End, monospace: true);
			my += 18f;

			int activeDayIdx = Math.Clamp((snap.Day - 1) % 7, 0, 6);
			float wdW = (mapSection.Width - 16f) / 7f;
			for (int d = 0; d < 7; d++)
			{
				bool curDay = d == activeDayIdx;
				var wr = new EgoRect(mapSection.X + 8f + d * wdW, my, wdW, 16f);
				if (curDay)
				{
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(wr.Center.X - 9f, wr.Y, 18f, 15f),
						FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.22f),
						BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.85f),
						BorderWidth = 1f,
						Radius = EgoCornerRadii.All(7f),
					});
				}
				ui.DrawBuffer.AddText(wr, ui.TextArena.Alloc(s_weekdays[d]), 8.8f, curDay ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextDim, bold: curDay, textAlign: EgoAlign.Center);
			}
			my += 18f;

			// Roguelike Square-Tile Orthogonal Minimap (exact Lilith's Throne bottom-left grid feel!)
			var gridBox = new EgoRect(mapSection.X + 6f, my, mapSection.Width - 12f, MathF.Max(64f, mapSection.Bottom - my - 26f));
			ExplorationRoguelikeMinimapHelper.RenderDistrictRoomGrid(ui, state, snap, gridBox, inputBlocked, compactSquareStyle: true, in cb, out string hoverMapLabel);

			// Bottom strip inside minimap box: hovered room + dynamically sized [大地图] trigger (zero 1.58x clipping!)
			float mapBtnW = MathF.Min(mapSection.Width * 0.45f, ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "大地图", hasIcon: false, 22f, minW: 58f));
			ui.DrawBuffer.AddText(new EgoRect(mapSection.X + 8f, mapSection.Bottom - 22f, MathF.Max(40f, mapSection.Width - mapBtnW - 18f), 16f), ui.TextArena.Alloc($"◎ {hoverMapLabel}"), 9.6f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.5f), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_open_map"), new EgoRect(mapSection.Right - mapBtnW - 6f, mapSection.Bottom - 24f, mapBtnW, 21f), "大地图", 0UL, EgoOrbitalPalette.ElectricCyan, inputBlocked))
			{
				state.CloseAllOverlays();
				state.TransitOverlayOpen = true;
			}
		}

		// Bottom-Left 5-Button Labeled Utility Dock (大厅 / 人物 / 情报 / 卡店 / 存档)
		float ibW = (iconBar.Width - 20f) / 5f;
		float ix = iconBar.X;
		if (DrawLabeledIconButton(ui, new EgoRect(ix, iconBar.Y, ibW, bottomIconsH), CyberIcons.PackTextureId(CyberIcon.Home, EgoOrbitalPalette.TextBright), "大厅", EgoOrbitalPalette.BorderDim, false, inputBlocked))
			cb.ReturnToLobby();
		ix += ibW + 5f;
		if (DrawLabeledIconButton(ui, new EgoRect(ix, iconBar.Y, ibW, bottomIconsH), CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), "人物", EgoOrbitalPalette.ElectricCyan, state.PlayerSheetOverlayOpen, inputBlocked))
		{
			state.CloseAllOverlays();
			state.PlayerSheetOverlayOpen = true;
		}
		ix += ibW + 5f;
		if (DrawLabeledIconButton(ui, new EgoRect(ix, iconBar.Y, ibW, bottomIconsH), CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), "情报", EgoOrbitalPalette.RoseOrbit, state.CharInfoOverlayOpen, inputBlocked))
		{
			state.CloseAllOverlays();
			if (string.IsNullOrWhiteSpace(state.DossierSelectedNpcId) && snap.FocusedTarget is not null)
				state.DossierSelectedNpcId = snap.FocusedTarget.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}
		ix += ibW + 5f;
		if (DrawLabeledIconButton(ui, new EgoRect(ix, iconBar.Y, ibW, bottomIconsH), CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), "卡店", EgoOrbitalPalette.ChampagneGold, false, inputBlocked))
			cb.OpenCardShop();
		ix += ibW + 5f;
		if (DrawLabeledIconButton(ui, new EgoRect(ix, iconBar.Y, ibW, bottomIconsH), CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.EmeraldGlow), "存档", EgoOrbitalPalette.EmeraldGlow, false, inputBlocked))
			cb.SaveProgress();
	}

	// =========================================================================
	// 2. CENTER COLUMN: Scene Title + Continuous Colored Novel Flow + 5×3 Hotkey Matrix
	// =========================================================================

	private static void RenderCenterChronicleColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect col,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor distCol = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);

		bool compactCenter = col.Height < 460f;
		float titleH = compactCenter ? 32f : 38f;
		float actionDockH = compactCenter ? 132f : 182f;
		var titleRect = new EgoRect(col.X, col.Y, col.Width, titleH);
		var actionRect = new EgoRect(col.X, col.Bottom - actionDockH, col.Width, actionDockH);
		var readerRect = new EgoRect(col.X, titleRect.Bottom + 8f, col.Width, MathF.Max(110f, actionRect.Y - 8f - (titleRect.Bottom + 8f)));

		// A. Centered Scene Header Strip with unified [回顾] quick button (measured vertical centering -> 1.58x safe)
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, titleRect, 10f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			distCol.WithAlpha(0.42f), distCol, 1f, frostStrength: 0.10f);
		float logBtnH = MathF.Min(26f, titleRect.Height - 8f);
		float logBtnW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "回顾", hasIcon: true, logBtnH, minW: 66f);
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("lt_hdr_backlog"),
			new EgoRect(titleRect.Right - logBtnW - 8f, titleRect.Center.Y - logBtnH * 0.5f, logBtnW, logBtnH),
			"回顾", CyberIcons.PackTextureId(CyberIcon.ScrollText, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, inputBlocked))
		{
			state.CloseAllOverlays();
			state.VnDialogue.BacklogOpen = true;
		}
		string sceneHdr = $"{snap.CurrentCityName} · {snap.DistrictName} · {snap.RoomName}";
		float sceneHdrH = MathF.Max(18f, ui.MeasureText(sceneHdr.AsSpan(), 14.0f, bold: true).Y);
		float sideReserve = logBtnW + 18f;
		ui.DrawBuffer.AddText(new EgoRect(titleRect.X + sideReserve, titleRect.Center.Y - sceneHdrH * 0.5f, MathF.Max(120f, titleRect.Width - sideReserve * 2f), sceneHdrH + 2f), ui.TextArena.Alloc(sceneHdr), 14.0f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// B. Continuous Novel-Style Colored Text Reader (Scrollable!)
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, readerRect, 12f,
			EgoOrbitalPalette.CanvasVoid.WithAlpha(0.92f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.94f),
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, 1.0f, frostStrength: 0.08f);

		if (!inputBlocked && ui.TryConsumeScrollWheel(readerRect, out EgoVec2 scrollDelta))
		{
			state.LogTargetScrollOffset -= scrollDelta.Y * 44f;
			state.AutoPinLogBottom = state.LogTargetScrollOffset >= state.LogMaxScroll - 8f;
		}

		var vp = new EgoRect(readerRect.X + 18f, readerRect.Y + 12f, readerRect.Width - 36f, readerRect.Height - 24f);
		float contentW = MathF.Max(200f, vp.Width - 10f);

		int count = Math.Min(ExplorationEgoUiState.MaxCachedLogs, snap.NarrativeLogs.Count);
		int startOffset = snap.NarrativeLogs.Count - count;

		// Atmospheric opening room paragraph pinned at top of page flow
		string roomIntro = $"{snap.RoomDescription}";
		float introH = MathF.Max(22f, ui.MeasureText(roomIntro.AsSpan(), 13.6f, bold: false, maxWidth: contentW).Y + 12f);

		float totalH = introH + 14f;
		for (int i = 0; i < count; i++)
			totalH += MeasureNovelEntryHeight(ui, snap.NarrativeLogs[startOffset + i], contentW) + 10f;

		state.LogMaxScroll = MathF.Max(0f, totalH - vp.Height);
		if (state.AutoPinLogBottom)
			state.LogTargetScrollOffset = state.LogMaxScroll;
		state.LogTargetScrollOffset = Math.Clamp(state.LogTargetScrollOffset, 0f, state.LogMaxScroll);
		state.LogScrollOffset = Math.Clamp(state.LogScrollOffset, 0f, state.LogMaxScroll);

		ui.DrawBuffer.PushClip(vp);
		float y = vp.Y + 4f - state.LogScrollOffset;

		// Subtle opening room narration
		if (y + introH >= vp.Y - 12f && y <= vp.Bottom + 12f)
		{
			ui.DrawBuffer.AddText(new EgoRect(vp.X, y, contentW, introH), ui.TextArena.Alloc(roomIntro), 13.6f, EgoOrbitalPalette.TextMuted, bold: false, textOverflow: EgoTextOverflow.Wrap);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(vp.X, y + introH - 2f, contentW, 1f),
				FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.35f),
			});
		}
		y += introH + 10f;

		for (int i = 0; i < count; i++)
		{
			ExplorationLogEntrySnapshot e = snap.NarrativeLogs[startOffset + i];
			EgoColor accent = state.LogAccentColors[i];
			float eh = MeasureNovelEntryHeight(ui, e, contentW);
			if (y + eh >= vp.Y - 16f && y <= vp.Bottom + 16f)
				DrawNovelEntry(ui, state, e, accent, new EgoRect(vp.X, y, contentW, eh), i == count - 1, inputBlocked, in cb);
			y += eh + 10f;
		}
		ui.DrawBuffer.PopClip();

		// Slim scrollbar
		if (state.LogMaxScroll > 2f)
		{
			float trackH = vp.Height - 8f;
			float thumbH = Math.Clamp((vp.Height / MathF.Max(1f, totalH)) * trackH, 28f, trackH);
			float ratio = state.LogScrollOffset / state.LogMaxScroll;
			float thumbY = vp.Y + 4f + (trackH - thumbH) * ratio;
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(readerRect.Right - 8f, vp.Y + 4f, 4f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f) });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(readerRect.Right - 8f, thumbY, 4f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.65f), Radius = EgoCornerRadii.All(2f) });
		}

		// C. Bottom 5×3 Hotkey Action Matrix (1..5, SHIFT+1..5, CTRL+1..5) flanked by '<' and '>' Category Pagers!
		RenderHotkeyActionMatrix(ui, state, snap, actionRect, inputBlocked, in cb);
	}

	private static float MeasureNovelEntryHeight(EgoUi ui, ExplorationLogEntrySnapshot e, float contentW)
	{
		if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase))
			return 24f;

		bool isNpc = string.Equals(e.Kind, "npc_speech", StringComparison.OrdinalIgnoreCase) || string.Equals(e.Kind, "npc", StringComparison.OrdinalIgnoreCase);
		bool isPlayer = string.Equals(e.Kind, "player_speech", StringComparison.OrdinalIgnoreCase);
		if (isNpc || isPlayer)
		{
			string quote = $"「{e.Text}」";
			float textW = MathF.Max(140f, contentW - 78f);
			EgoVec2 qm = ui.MeasureText(quote.AsSpan(), 13.8f, bold: false, maxWidth: textW);
			return MathF.Max(64f, 26f + MathF.Max(20f, qm.Y) + 10f);
		}

		string line = FormatNovelParagraph(e);
		EgoVec2 m = ui.MeasureText(line.AsSpan(), 14.0f, bold: false, maxWidth: contentW - 6f);
		return MathF.Max(22f, m.Y + 6f);
	}

	private static void DrawNovelEntry(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationLogEntrySnapshot e,
		EgoColor accent,
		EgoRect r,
		bool isLatest,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		// Centered gold milestone / divider (like "百科全书收录了新条目" in Lilith's Throne!)
		if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase) || string.Equals(e.Kind, "system", StringComparison.OrdinalIgnoreCase))
		{
			string txt = string.IsNullOrWhiteSpace(e.Text) ? e.SpeakerName : e.Text;
			ui.DrawBuffer.AddText(r, ui.TextArena.Alloc(txt), 13.0f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap);
			return;
		}

		bool isNpc = string.Equals(e.Kind, "npc_speech", StringComparison.OrdinalIgnoreCase) || string.Equals(e.Kind, "npc", StringComparison.OrdinalIgnoreCase);
		bool isPlayer = string.Equals(e.Kind, "player_speech", StringComparison.OrdinalIgnoreCase);
		bool isThought = string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase);
		bool isIncident = string.Equals(e.Kind, "incident", StringComparison.OrdinalIgnoreCase);

		// Integrated Avatar + Colored Novel Dialogue Strip for NPC & Player Speech (WCAG AA contrast on both Dark & Light themes!)
		if (isNpc || isPlayer)
		{
			EgoColor cardSurface = isLatest ? EgoOrbitalPalette.ObsidianElevated : EgoOrbitalPalette.ObsidianPill;
			EgoColor rawSpkCol = isPlayer ? EgoOrbitalPalette.SoftCyan : accent;
			EgoColor spkCol = rawSpkCol.EnsureReadableOn(cardSurface, minRatio: 4.5f);
			string spkName = string.IsNullOrWhiteSpace(e.SpeakerName) ? (isPlayer ? EraGenderRules.DefaultPlayerName : "角色") : e.SpeakerName;
			string quote = $"「{e.Text}」";

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = r,
				FillColor = cardSurface.WithAlpha(0.76f),
				BorderColor = spkCol.WithAlpha(isLatest ? 0.56f : 0.30f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(10f),
			});

			const float avSz = 48f;
			if (isNpc)
			{
				var avR = new EgoRect(r.X + 8f, r.Y + 8f, avSz, avSz);
				ExplorationEgoUiViews.DrawDialogueAvatarPortrait(ui, state, avR, e.SpeakerId, spkName, isPlayer: false, spkCol, inputBlocked, in cb);

				float textX = avR.Right + 10f;
				float textW = MathF.Max(140f, r.Right - textX - 10f);
				float nmH = MathF.Max(17f, ui.MeasureText(spkName.AsSpan(), 12.2f, bold: true).Y);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 6f, MathF.Max(80f, textW - 68f), nmH + 2f), ui.TextArena.Alloc(spkName), 12.2f, spkCol, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
				if (!string.IsNullOrEmpty(e.Timestamp))
					ui.DrawBuffer.AddText(new EgoRect(r.Right - 72f, r.Y + 7f, 62f, 16f), ui.TextArena.Alloc(e.Timestamp), 9.6f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true);

				float qh = MathF.Max(20f, ui.MeasureText(quote.AsSpan(), 13.8f, bold: false, maxWidth: textW).Y);
				EgoColor quoteCol = EgoColor.Lerp(spkCol, EgoOrbitalPalette.TextBright, 0.55f).EnsureReadableOn(cardSurface, minRatio: 4.5f);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 8f + nmH, textW, qh + 4f), ui.TextArena.Alloc(quote), 13.8f, quoteCol, bold: false, textOverflow: EgoTextOverflow.Wrap);
			}
			else
			{
				var avR = new EgoRect(r.Right - 8f - avSz, r.Y + 8f, avSz, avSz);
				ExplorationEgoUiViews.DrawDialogueAvatarPortrait(ui, state, avR, "player", spkName, isPlayer: true, spkCol, inputBlocked, in cb);

				float textX = r.X + 12f;
				float textW = MathF.Max(140f, avR.X - 10f - textX);
				float nmH = MathF.Max(17f, ui.MeasureText(spkName.AsSpan(), 12.2f, bold: true).Y);
				if (!string.IsNullOrEmpty(e.Timestamp))
					ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 7f, 62f, 16f), ui.TextArena.Alloc(e.Timestamp), 9.6f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Start, monospace: true);
				ui.DrawBuffer.AddText(new EgoRect(textX + 66f, r.Y + 6f, MathF.Max(80f, textW - 66f), nmH + 2f), ui.TextArena.Alloc(spkName), 12.2f, spkCol, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				float qh = MathF.Max(20f, ui.MeasureText(quote.AsSpan(), 13.8f, bold: false, maxWidth: textW).Y);
				EgoColor quoteCol = EgoColor.Lerp(spkCol, EgoOrbitalPalette.TextBright, 0.52f).EnsureReadableOn(cardSurface, minRatio: 4.5f);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 8f + nmH, textW, qh + 4f), ui.TextArena.Alloc(quote), 13.8f, quoteCol, bold: false, textOverflow: EgoTextOverflow.Wrap);
			}
			return;
		}

		EgoColor col = isThought
			? EgoOrbitalPalette.RoseOrbit
			: (isIncident ? EgoOrbitalPalette.ChampagneGold : (isLatest ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody));

		string paragraph = FormatNovelParagraph(e);
		ui.DrawBuffer.AddText(r, ui.TextArena.Alloc(paragraph), 14.0f, col, bold: isIncident, textOverflow: EgoTextOverflow.Wrap);
	}

	private static string FormatNovelParagraph(ExplorationLogEntrySnapshot e)
	{
		if (string.Equals(e.Kind, "npc_speech", StringComparison.OrdinalIgnoreCase) || string.Equals(e.Kind, "npc", StringComparison.OrdinalIgnoreCase))
			return string.IsNullOrWhiteSpace(e.SpeakerName) ? $"“{e.Text}”" : $"{e.SpeakerName}：「{e.Text}」";
		if (string.Equals(e.Kind, "player_speech", StringComparison.OrdinalIgnoreCase))
			return $"{(string.IsNullOrWhiteSpace(e.SpeakerName) ? EraGenderRules.DefaultPlayerName : e.SpeakerName)}：「{e.Text}」";
		if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
			return $"（{e.Text}）";
		return e.Text;
	}

	private static void RenderHotkeyActionMatrix(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect dock,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dock, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim.WithAlpha(0.78f), EgoOrbitalPalette.ElectricCyan, 1.0f, frostStrength: 0.10f);

		IReadOnlyList<CommandCategorySnapshot> cats = snap.CommandCategories ?? [];
		int catCount = Math.Min(ExplorationEgoUiState.MaxCommandCategories, cats.Count);
		int activeCatIdx = catCount > 0 ? Math.Clamp(state.ActiveCommandCategoryIdx, 0, catCount - 1) : 0;
		IReadOnlyList<CommandButtonSnapshot> cmds = catCount > 0 ? cats[activeCatIdx].Commands : snap.Commands;

		// Top SLG-harmonized category tab strip inside action dock (measured vertical centering + touch slop)
		const float hdrH = 28f;
		float tx = dock.X + 8f;
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		if (catCount > 0)
		{
			float tabW = Math.Clamp((dock.Width - 16f - (catCount - 1) * 6f) / catCount, 76f, 152f);
			for (int ci = 0; ci < catCount; ci++)
			{
				bool sel = ci == activeCatIdx;
				EgoColor ac = state.CategoryTabAccents[ci];
				var tr = new EgoRect(tx, dock.Y + 5f, tabW, 24f);
				bool hov = !inputBlocked && tr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ref EgoOrbitalElemState tabSt = ref state.Motion.Step(
					EgoId.Hash("lt_cat_tab").Combine(ci),
					hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, ci, dt, forceSelectedSpin: sel);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, tr, 10f,
					sel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
					sel ? ac.WithAlpha(0.28f) : EgoOrbitalPalette.ObsidianBot,
					sel || hov ? ac : EgoOrbitalPalette.BorderDim,
					ac,
					borderWidth: sel ? 1.4f : 1.0f,
					frostStrength: 0f,
					hoverProgress: tabSt.HoverProgress,
					pressProgress: tabSt.PressProgress,
					rippleProgress: tabSt.RippleProgress);

				ulong catIcon = state.CategoryTabIconIds[ci];
				string catLbl = sel ? $"★ {cats[ci].Label}" : cats[ci].Label;
				float catH = MathF.Max(13f, ui.MeasureText(catLbl.AsSpan(), 10.6f, bold: sel).Y);
				float txInner = tr.X + 8f;
				bool showCatIcon = catIcon != 0UL && tr.Width >= 92f;
				if (showCatIcon)
				{
					ui.DrawBuffer.AddImage(new EgoRect(txInner, tr.Center.Y - 6.5f, 13f, 13f), catIcon, EgoColor.White, default, 0);
					txInner += 16f;
				}
				ui.DrawBuffer.AddText(
					new EgoRect(txInner, tr.Center.Y - catH * 0.5f, MathF.Max(20f, tr.Right - txInner - 6f), catH + 2f),
					ui.TextArena.Alloc(catLbl),
					10.6f,
					sel ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody,
					bold: sel,
					textAlign: showCatIcon ? EgoAlign.Start : EgoAlign.Center,
					textOverflow: EgoTextOverflow.Ellipsis,
					maxLines: 1);

				if (hov && ui.TryConsumePointerRelease())
					state.ActiveCommandCategoryIdx = ci;
				tx += tabW + 6f;
			}
		}

		// Left '<' and Right '>' Category Flip Buttons flanking the 5×3 Luminous SLG Hotkey Grid (crisp vector chevrons + touch slop!)
		const float arrowW = 26f;
		float gridY = dock.Y + hdrH + 6f;
		float gridH = MathF.Max(84f, dock.Bottom - gridY - 7f);

		var prevR = new EgoRect(dock.X + 6f, gridY, arrowW, gridH);
		var nextR = new EgoRect(dock.Right - 6f - arrowW, gridY, arrowW, gridH);
		bool prevHov = !inputBlocked && prevR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		bool nextHov = !inputBlocked && nextR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, prevR, 8f,
			prevHov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
			EgoOrbitalPalette.ObsidianBot,
			prevHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim.WithAlpha(0.75f),
			EgoOrbitalPalette.ElectricCyan,
			borderWidth: prevHov ? 1.3f : 1.0f,
			frostStrength: 0f);
		ui.DrawBuffer.AddImage(new EgoRect(prevR.Center.X - 8f, prevR.Center.Y - 8f, 16f, 16f), CyberIcons.PackTextureId(CyberIcon.ChevronLeft, prevHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBright), EgoColor.White, default, 0);
		if (prevHov && catCount > 0 && ui.TryConsumePointerRelease())
			state.ActiveCommandCategoryIdx = (activeCatIdx + catCount - 1) % catCount;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, nextR, 8f,
			nextHov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
			EgoOrbitalPalette.ObsidianBot,
			nextHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim.WithAlpha(0.75f),
			EgoOrbitalPalette.ElectricCyan,
			borderWidth: nextHov ? 1.3f : 1.0f,
			frostStrength: 0f);
		ui.DrawBuffer.AddImage(new EgoRect(nextR.Center.X - 8f, nextR.Center.Y - 8f, 16f, 16f), CyberIcons.PackTextureId(CyberIcon.ChevronRight, nextHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBright), EgoColor.White, default, 0);
		if (nextHov && catCount > 0 && ui.TryConsumePointerRelease())
			state.ActiveCommandCategoryIdx = (activeCatIdx + 1) % catCount;

		// 5 Columns × 3 Rows Spacious SLG-Styled Hotkey Action Matrix (1..5 / S1..S5 / C1..C5 -> 15 EraScript-backed actions!)
		float innerX = prevR.Right + 6f;
		float innerW = MathF.Max(200f, nextR.X - 6f - innerX);
		const int cols = 5;
		const int rows = 3;
		const float gapX = 6f;
		const float gapY = 6f;
		float cellW = (innerW - gapX * (cols - 1)) / cols;
		float cellH = (gridH - gapY * (rows - 1)) / rows;

		for (int slot = 0; slot < 15; slot++)
		{
			int r = slot / cols;
			int c = slot % cols;
			var cr = new EgoRect(innerX + c * (cellW + gapX), gridY + r * (cellH + gapY), cellW, cellH);

			string hotkeyBadge = r switch
			{
				0 => $"{c + 1}",
				1 => $"S{c + 1}",
				_ => $"C{c + 1}",
			};

			string label;
			string subLabel;
			bool enabled;
			bool isDuelPrimary = false;
			EgoColor accent;
			ulong iconId = 0UL;
			int execCode = -1;
			int specialOverlay = 0; // 1 = Transit, 2 = Dossier, 3 = PlayerSheet

			if (slot < cmds.Count)
			{
				CommandButtonSnapshot cmd = cmds[slot];
				label = cmd.Label;
				subLabel = cmd.SubLabel;
				enabled = cmd.Enabled;
				isDuelPrimary = cmd.IsDuelPrimary;
				accent = catCount > 0 ? state.CategoryCommandAccents[activeCatIdx, slot] : state.CommandAccents[slot];
				iconId = catCount > 0 ? state.CategoryCommandIconIds[activeCatIdx, slot] : state.CommandIconIds[slot];
				execCode = cmd.Code;
			}
			else if (slot == 12)
			{
				label = "肉鸽星图";
				subLabel = "区域星图";
				enabled = true;
				accent = EgoOrbitalPalette.ElectricCyan;
				iconId = CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.SoftCyan);
				specialOverlay = 1;
			}
			else if (slot == 13)
			{
				label = "角色情报";
				subLabel = "好感档案";
				enabled = true;
				accent = EgoOrbitalPalette.ChampagneGold;
				iconId = CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.WarmGold);
				specialOverlay = 2;
			}
			else if (slot == 14)
			{
				label = "决斗者人物";
				subLabel = "状态切换";
				enabled = true;
				accent = EgoOrbitalPalette.SoftCyan;
				iconId = CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.SoftCyan);
				specialOverlay = 3;
			}
			else
			{
				// Empty unallocated mod slot — subtle clean placeholder frame
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cr,
					FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.38f),
					BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.28f),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(14f),
				});
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 8f, cr.Center.Y - 7f, cr.Width - 16f, 14f), ui.TextArena.Alloc(hotkeyBadge), 9.4f, EgoOrbitalPalette.TextDim, bold: false, textAlign: EgoAlign.Center, monospace: true);
				continue;
			}

			// Exact unified luminous SLG Orbital Pill Button styling!
			EgoOrbitalResult res = EgoOrbitalPrimitives.DrawPillButton(
				ui,
				state.Motion,
				EgoId.Hash("lt_act_slg").Combine(activeCatIdx * 100 + slot),
				cr,
				hotkeyBadge,
				label,
				subLabel,
				iconId,
				accent,
				isDuelPrimary,
				enabled,
				staggerIndex: 0,
				inputBlocked: inputBlocked);

			if (res.Clicked)
			{
				if (execCode >= 0) cb.ExecuteCommand(execCode);
				else if (specialOverlay == 1) { state.CloseAllOverlays(); state.TransitOverlayOpen = true; }
				else if (specialOverlay == 2) { state.CloseAllOverlays(); state.DossierActiveTab = 0; state.CharInfoOverlayOpen = true; }
				else if (specialOverlay == 3) { state.CloseAllOverlays(); state.PlayerSheetOverlayOpen = true; }
			}
		}
	}

	// =========================================================================
	// 3. RIGHT COLUMN: Zone Safety + Present Characters + Nearby POIs + Event Log
	// =========================================================================

	private static void RenderRightRosterAndLogColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect col,
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		var input = ui.Input;
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, col, 12f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ChampagneGold, 1f, frostStrength: 0.10f);

		float x = col.X + 10f;
		float w = col.Width - 20f;
		float y = col.Y + 10f;

		// A. Top Region / Safety Header (like "陆地 / 安全" in Lilith's Throne!)
		bool hasAlert = snap.Incidents.Any(static i => string.Equals(i.Urgency, "urgent", StringComparison.OrdinalIgnoreCase));
		EgoColor safetyCol = hasAlert ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.EmeraldGlow;
		string safetyLabel = hasAlert ? "突发警报" : "安全街区";
		var zoneBox = new EgoRect(x, y, w, 50f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = zoneBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.70f),
			BorderColor = safetyCol.WithAlpha(0.35f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(8f),
		});
		ui.DrawBuffer.AddText(new EgoRect(zoneBox.X + 6f, zoneBox.Y + 6f, zoneBox.Width - 12f, 20f), ui.TextArena.Alloc(snap.CurrentCityName), 13.8f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		ui.DrawBuffer.AddText(new EgoRect(zoneBox.X + 6f, zoneBox.Y + 28f, zoneBox.Width - 12f, 16f), ui.TextArena.Alloc(safetyLabel), 10.8f, safetyCol, bold: true, textAlign: EgoAlign.Center);
		y = zoneBox.Bottom + 10f;

		// B. Section 1: 在场角色 (Scrollable list supporting 10 ~ 128+ characters simultaneously!)
		int npCount = snap.PresentNpcs.Count;
		string npcHdr = npCount > 0 ? $"在场角色（{npCount}人）" : "在场角色";
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 17f), ui.TextArena.Alloc(npcHdr), 11.6f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);
		y += 20f;

		if (npCount == 0)
		{
			ui.DrawBuffer.AddText(new EgoRect(x, y + 2f, w, 18f), ui.TextArena.Alloc("同室暂无其他角色……"), 10.6f, EgoOrbitalPalette.TextDim, bold: false, textAlign: EgoAlign.Center);
			y += 24f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_summon_sp"), new EgoRect(x + 24f, y, w - 48f, 24f), "召唤卡灵同行", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.OpenSpiritChamber();
			y += 30f;
		}
		else
		{
			const float rowStep = 34f;
			float totalNpcH = npCount * rowStep - 4f;
			float maxListH = MathF.Min(totalNpcH, Math.Clamp(col.Height * 0.34f, 136f, 206f));
			var listVp = new EgoRect(x, y, w, maxListH);
			float maxScroll = MathF.Max(0f, totalNpcH - maxListH);
			if (maxScroll > 1f && !inputBlocked && ui.TryConsumeScrollWheel(listVp, out EgoVec2 wheel))
				state.ChronicleNpcScroll -= wheel.Y * 40f;
			state.ChronicleNpcScroll = Math.Clamp(state.ChronicleNpcScroll, 0f, maxScroll);

			float rowW = maxScroll > 1f ? (w - 7f) : w;
			bool inVp = !inputBlocked && listVp.Contains(input.PointerPos);
			ui.DrawBuffer.PushClip(listVp);
			for (int i = 0; i < npCount; i++)
			{
				float ry = listVp.Y + i * rowStep - state.ChronicleNpcScroll;
				if (ry + 30f < listVp.Y - 2f || ry > listVp.Bottom + 2f)
					continue;
				TargetNpcSnapshot npc = snap.PresentNpcs[i];
				EgoColor rawNCol = i < ExplorationEgoUiState.MaxCachedNpcs
					? state.PresentNpcColors[i]
					: EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
				bool sel = npc.IsSelected && !snap.IsGroupInteractionMode;
				EgoColor rowSurface = sel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill;
				EgoColor nCol = rawNCol.EnsureReadableOn(rowSurface, minRatio: 4.5f);
				var nr = new EgoRect(x, ry, rowW, 30f);
				bool hov = inVp && nr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = nr,
					FillColor = sel ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.CanvasVoid.WithAlpha(0.52f)),
					BorderColor = sel ? nCol : (hov ? nCol.WithAlpha(0.65f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.40f)),
					BorderWidth = sel ? 1.4f : 0.9f,
					Radius = EgoCornerRadii.All(7f),
				});

				// Colored avatar emblem circle
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(nr.X + 7f, nr.Y + 5f, 20f, 20f),
					FillColor = nCol.WithAlpha(0.24f),
					BorderColor = nCol,
					BorderWidth = 1.2f,
					Radius = EgoCornerRadii.All(10f),
				});
				ui.DrawBuffer.AddText(new EgoRect(nr.X + 7f, nr.Y + 8f, 20f, 14f), ui.TextArena.Alloc(npc.Monogram), 9.4f, nCol, bold: true, textAlign: EgoAlign.Center);

				// Mini clickable [情报] badge on right of each NPC row + favorability %
				var infoR = new EgoRect(nr.Right - 40f, nr.Y + 5f, 34f, 20f);
				bool infoHov = inVp && infoR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = infoR,
					FillColor = infoHov ? EgoOrbitalPalette.RoseOrbit.WithAlpha(0.28f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.82f),
					BorderColor = infoHov ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
					BorderWidth = 0.85f,
					Radius = EgoCornerRadii.All(6f),
				});
				ui.DrawBuffer.AddText(new EgoRect(infoR.X, infoR.Y + 3f, infoR.Width, 14f), ui.TextArena.Alloc("情报"), 8.8f, infoHov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f), bold: true, textAlign: EgoAlign.Center);

				string tag = npc.IsLeadPartner ? $"{npc.ShortName} ★" : (npc.IsFollowing ? $"{npc.ShortName} ·同行" : npc.ShortName);
				ui.DrawBuffer.AddText(new EgoRect(nr.X + 32f, nr.Y + 6f, MathF.Max(60f, nr.Width - 110f), 17f), ui.TextArena.Alloc(tag), 11.4f, sel ? nCol : EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
				ui.DrawBuffer.AddText(new EgoRect(infoR.X - 36f, nr.Y + 7f, 32f, 15f), ui.TextArena.Alloc($"{npc.FavorabilityPercent}%"), 9.2f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(rowSurface, 4.2f), bold: true, textAlign: EgoAlign.End, monospace: true);

				if (infoHov && ui.TryConsumePointerRelease())
				{
					state.CloseAllOverlays();
					state.DossierSelectedNpcId = npc.Id;
					state.DossierActiveTab = 0;
					state.CharInfoOverlayOpen = true;
				}
				else if (hov && ui.TryConsumePointerRelease())
				{
					if (sel)
					{
						state.CloseAllOverlays();
						state.DossierSelectedNpcId = npc.Id;
						state.DossierActiveTab = 0;
						state.CharInfoOverlayOpen = true;
					}
					else
					{
						cb.SelectTarget(npc.Id);
					}
				}
			}
			ui.DrawBuffer.PopClip();

			if (maxScroll > 1f)
			{
				float trackH = listVp.Height - 4f;
				float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, totalNpcH)) * trackH, 20f, trackH);
				float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.ChronicleNpcScroll / maxScroll);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 3.5f, listVp.Y + 2f, 3f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.35f), Radius = EgoCornerRadii.All(1.5f) });
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 3.5f, thumbY, 3f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.76f), Radius = EgoCornerRadii.All(1.5f) });
			}
			y = listVp.Bottom + 4f;
		}

		// Divider
		y += 4f;
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(x, y, w, 1f), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f) });
		y += 8f;

		// C. Section 2: 附近设施与词缀 (Nearby Interactive POIs & Roguelike Modifiers)
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 17f), ui.TextArena.Alloc("附近设施与词缀"), 11.6f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);
		y += 20f;

		TransitDistrictSnapshot? curSec = snap.TransitDistricts.FirstOrDefault(static d => d.IsCurrent);
		if (curSec is not null && !string.IsNullOrWhiteSpace(curSec.BiomeTag))
		{
			EgoColor bCol = EgoColor.FromHex(curSec.BiomeAccentHex, EgoOrbitalPalette.SoftCyan).EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, minRatio: 4.5f);
			var br = new EgoRect(x, y, w, 24f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = br, FillColor = bCol.WithAlpha(0.14f), BorderColor = bCol.WithAlpha(0.45f), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(6f) });
			ui.DrawBuffer.AddText(new EgoRect(br.X + 8f, br.Y + 4f, br.Width - 16f, 15f), ui.TextArena.Alloc(curSec.BiomeTag), 9.8f, bCol, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			y += 28f;
		}

		bool anyFacility = false;
		if (snap.HasShopHere)
		{
			anyFacility = true;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_fac_shop"), new EgoRect(x, y, w, 24f), "$ 进入旗舰卡店营业", CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.OpenCardShop();
			y += 28f;
		}
		if (snap.CanSleepHere)
		{
			anyFacility = true;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_fac_sleep"), new EgoRect(x, y, w, 24f), "⌂ 就寝休息并推进次日", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, inputBlocked))
				cb.ExecuteCommand(205);
			y += 28f;
		}
		if (!anyFacility)
		{
			ui.DrawBuffer.AddText(new EgoRect(x, y + 2f, w, 16f), ui.TextArena.Alloc("当前房间暂无特殊设施……"), 10.2f, EgoOrbitalPalette.TextDim, bold: false, textAlign: EgoAlign.Center);
			y += 24f;
		}

		// D. Section 3: Bottom-Right 彩色事件日志 (starts directly below Nearby Facilities -> ZERO empty middle void!)
		const float footerBarH = 30f;
		var botBar = new EgoRect(x, col.Bottom - footerBarH - 8f, w, footerBarH);
		float evTop = y + 8f;
		var evBox = new EgoRect(x, evTop, w, MathF.Max(80f, botBar.Y - 8f - evTop));

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = evBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.78f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(8f),
		});
		ui.DrawBuffer.AddText(new EgoRect(evBox.X + 8f, evBox.Y + 6f, evBox.Width - 16f, 16f), ui.TextArena.Alloc("事件日志"), 11.4f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);

		float ey = evBox.Y + 26f;
		// Active Starlight Dispatches (clickable green/gold/crimson lines!)
		for (int i = 0; i < snap.Incidents.Count && ey + 19f <= evBox.Bottom - 6f; i++)
		{
			ExplorationIncidentSnapshot inc = snap.Incidents[i];
			EgoColor iCol = state.IncidentColors[i].EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			var er = new EgoRect(evBox.X + 8f, ey, evBox.Width - 16f, 18f);
			bool hov = !inputBlocked && er.Contains(input.PointerPos);
			ui.DrawBuffer.AddText(er, ui.TextArena.Alloc($"电报: {inc.Title}"), 10.2f, hov ? EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f) : iCol, bold: hov, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			if (hov && ui.TryConsumePointerRelease())
				state.OpenIncidentModal(inc);
			ey += 19f;
		}

		// Recent room/discovery entries with WCAG AA readable tints
		int logTail = snap.NarrativeLogs.Count;
		for (int k = logTail - 1; k >= Math.Max(0, logTail - 12) && ey + 18f <= evBox.Bottom - 6f; k--)
		{
			ExplorationLogEntrySnapshot entry = snap.NarrativeLogs[k];
			string prefix = entry.Kind switch
			{
				"divider" => "进入: ",
				"system" => "记录: ",
				"incident" => "事件: ",
				_ => "动态: ",
			};
			EgoColor rawCol = entry.Kind switch
			{
				"divider" => EgoOrbitalPalette.EmeraldGlow,
				"system" => EgoOrbitalPalette.SoftCyan,
				"incident" => EgoOrbitalPalette.ChampagneGold,
				_ => EgoOrbitalPalette.TextMuted,
			};
			EgoColor lCol = rawCol.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			string summary = string.IsNullOrWhiteSpace(entry.Text) ? entry.SpeakerName : entry.Text;
			ui.DrawBuffer.AddText(new EgoRect(evBox.X + 8f, ey, evBox.Width - 16f, 17f), ui.TextArena.Alloc(prefix + summary), 10.0f, lCol, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			ey += 18f;
		}

		// Bottom-Right Quick Utility Row (速报 / 天穹塔 / 情报)
		float qw = (botBar.Width - 10f) / 3f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_q_inc"), new EgoRect(botBar.X, botBar.Y, qw, footerBarH), "速报", 0UL, EgoOrbitalPalette.RoseOrbit, inputBlocked))
			cb.TriggerIncidentNow();
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_q_twr"), new EgoRect(botBar.X + qw + 5f, botBar.Y, qw, footerBarH), "天穹塔", 0UL, EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.OpenDungeonTower();
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("lt_q_dos"), new EgoRect(botBar.X + (qw + 5f) * 2f, botBar.Y, qw, footerBarH), "情报", 0UL, EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.CloseAllOverlays();
			if (string.IsNullOrWhiteSpace(state.DossierSelectedNpcId) && snap.FocusedTarget is not null)
				state.DossierSelectedNpcId = snap.FocusedTarget.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}
	}

	private static void DrawChronicleBar(EgoUi ui, EgoRect r, string label, string valueTxt, float ratio, EgoColor fillCol)
	{
		float clamped = Math.Clamp(ratio, 0f, 1f);
		bool isLight = EgoOrbitalPalette.CanvasVoid.RelativeLuminance() >= 0.35f;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = r,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.86f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.50f),
			BorderWidth = 0.8f,
			Radius = EgoCornerRadii.All(4f),
		});
		if (clamped > 0.01f)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X + 1f, r.Y + 1f, MathF.Max(4f, (r.Width - 2f) * clamped), r.Height - 2f),
				// On Warm Ivory Light theme use soft tinted fill so dark charcoal ink stays WCAG AA crisp across the entire bar!
				FillColor = fillCol.WithAlpha(isLight ? 0.30f : 0.78f),
				Radius = EgoCornerRadii.All(3f),
			});
		}
		float lblH = MathF.Max(12f, ui.MeasureText(label.AsSpan(), 9.4f, bold: true).Y);
		float valH = MathF.Max(12f, ui.MeasureText(valueTxt.AsSpan(), 9.4f, bold: true, monospace: true).Y);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 6f, r.Center.Y - lblH * 0.5f, r.Width * 0.45f, lblH + 1f), ui.TextArena.Alloc(label), 9.4f, EgoOrbitalPalette.TextBright, bold: true);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.40f, r.Center.Y - valH * 0.5f, r.Width * 0.60f - 6f, valH + 1f), ui.TextArena.Alloc(valueTxt), 9.4f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.End, monospace: true);
	}

	private static bool DrawSquareIconButton(EgoUi ui, EgoRect r, ulong iconTex, EgoColor accent, bool active, bool inputBlocked)
	{
		bool hov = !inputBlocked && r.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = r,
			FillColor = active ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.CanvasVoid.WithAlpha(0.75f)),
			BorderColor = active || hov ? accent : EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			BorderWidth = active || hov ? 1.3f : 0.9f,
			Radius = EgoCornerRadii.All(6f),
		});
		if (iconTex != 0UL)
		{
			float sz = MathF.Min(15f, MathF.Min(r.Width, r.Height) - 10f);
			ui.DrawBuffer.AddImage(new EgoRect(r.Center.X - sz * 0.5f, r.Center.Y - sz * 0.5f, sz, sz), iconTex, EgoColor.White, default, 0);
		}
		return hov && ui.TryConsumePointerRelease();
	}

	private static bool DrawLabeledIconButton(EgoUi ui, EgoRect r, ulong iconTex, string label, EgoColor accent, bool active, bool inputBlocked)
	{
		bool hov = !inputBlocked && r.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = r,
			FillColor = active ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.CanvasVoid.WithAlpha(0.75f)),
			BorderColor = active || hov ? accent : EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			BorderWidth = active || hov ? 1.3f : 0.9f,
			Radius = EgoCornerRadii.All(7f),
		});
		if (iconTex != 0UL)
		{
			const float sz = 14f;
			ui.DrawBuffer.AddImage(new EgoRect(r.Center.X - sz * 0.5f, r.Y + 6f, sz, sz), iconTex, EgoColor.White, default, 0);
		}
		EgoColor lblCol = active || hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted;
		ui.DrawBuffer.AddText(new EgoRect(r.X + 2f, r.Bottom - 16f, r.Width - 4f, 14f), ui.TextArena.Alloc(label), 9.2f, lblCol, bold: active || hov, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		return hov && ui.TryConsumePointerRelease();
	}
}
