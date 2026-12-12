using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 100% Original EgoPro Worldview Full-Screen Roguelike Tower Stage — <b>星轨天穹折跃塔 · 全息星图导轨 (Astral Orbital Star-Chart Stage)</b>:
/// <list type="bullet">
///   <item>地图使用 <see cref="CyberTokens"/> 的当前配色，节点保留类型色。</item>
///   <item>Full-screen dedicated vertical climbing star-chart (Sector 01 Base Gate → Sector 08 Sync Relic Orbit → Sector 14 Tuning Dock → Sector 15 Multi-Ring Rotating Astral Throne);</item>
///   <item>Left 3-zone elevation quick-jump rail + holographic laser route plotter; Right chamfered <c>星轨信标雷达</c> dock with live seed node-count telemetry &amp; hover radar highlight;</item>
///   <item>Full-stage sub-views for Caravan Card Kiosk (<c>巡游牌商站</c>), Duel Disk Tuning Pod (<c>星轨调律舱</c>), Resonance Core Matrix (<c>共鸣核心匣</c>), Dimensional Rift (<c>次元异象区</c>), and Expedition Deck Grid.</item>
/// </list>
/// </summary>
internal static class ExplorationDungeonMapStageView
{
	private const float TopBarHeight = 58f;
	private const float VirtualChartHeight = 2160f;
	private const float BaseSectorY = 1990f; // Sector 01 (Floor 0)
	private const float ApexThroneY = 256f;  // Sector 15 (Floor 14)

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		DungeonRunSnapshot? ds = state.DungeonSnapshot;
		EgoEdges safe = ui.Input.SafeArea;
		float safeL = safe.Left;
		float safeR = safe.Right;
		float safeT = safe.Top;
		float safeB = safe.Bottom;
		float stageW = MathF.Max(360f, vpW - safeL - safeR);

		// 1. Full-Screen Starlight City Astral Observatory Backdrop (100% theme-driven via CyberTokens)
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = CyberTokens.BgCyberTop,
			GradientEndColor = CyberTokens.BgCyberBot,
			GradientAngleDeg = 135f,
			ZIndex = 310,
		});
		DrawAstralBackdropAtmosphere(ui, vpW, vpH);

		float topBarBottom = safeT + TopBarHeight;
		var bodyRect = new EgoRect(0f, topBarBottom, vpW, MathF.Max(220f, vpH - topBarBottom));

		bool hasPendingEvent = ds is { HasActiveRun: true } && !string.IsNullOrEmpty(ds.PendingEventKind);
		bool showSubEventStage = hasPendingEvent && !state.DungeonMapViewOverride && !state.DungeonDeckViewerOpen;
		if (!hasPendingEvent)
			state.DungeonMapViewOverride = false;

		// 2. Main Full-Screen Stage Body
		if (state.DungeonDeckViewerOpen && ds is not null)
		{
			RenderExpeditionDeckViewerStage(ui, state, ds, bodyRect, safeL, safeR, safeB, in cb);
		}
		else if (showSubEventStage && ds is not null)
		{
			RenderPendingEventStage(ui, state, ds, bodyRect, safeL, safeR, safeB, in cb);
		}
		else
		{
			RenderAstralStarChartStage(ui, state, worldSnap, ds, bodyRect, safeL, safeR, safeB, stageW, in cb);
		}

		// 3. Persistent Top Duel-Disk Expedition Telemetry Bar
		RenderTopDuelDiskBar(ui, state, worldSnap, ds, vpW, safeL, safeR, safeT, hasPendingEvent);
	}

	private static void DrawAstralBackdropAtmosphere(EgoUi ui, float vpW, float vpH)
	{
		EgoProThemePalette th = CyberTokens.Theme;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(vpW * 0.18f, 0f, vpW * 0.52f, vpH),
			FillColor = th.Ribbon1Start,
			GradientEndColor = th.Ribbon1End,
			GradientAngleDeg = 145f,
			Chamfer = new EgoCornerRadii(vpW * 0.14f, 0f, vpW * 0.14f, 0f),
			ZIndex = 311,
		});

		// Subtle giant background astrolabe ring in peripheral space
		float bigR = MathF.Min(vpW, vpH) * 0.44f;
		EgoColor ringTint = CyberTokens.CyanRule.WithAlpha(CyberTokens.IsLight ? 0.14f : 0.10f);
		ui.DrawBuffer.AddOrbitalRing(
			new EgoRect(vpW * 0.5f - bigR, vpH * 0.54f - bigR, bigR * 2f, bigR * 2f),
			EgoOrbitalRingMode.OrbitalDashed,
			ringTint, EgoColor.Transparent, EgoColor.Transparent,
			0.49f, 1.5f, segmentCount: 36f, dashRatio: 0.50f, zIndex: 311);
	}

	// =========================================================================
	// 1. Top Starlight Duel-Disk Telemetry Bar
	// =========================================================================

	private static void RenderTopDuelDiskBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		DungeonRunSnapshot? ds,
		float vpW,
		float safeL,
		float safeR,
		float safeT,
		bool hasPendingEvent)
	{
		var barRect = new EgoRect(0f, 0f, vpW, safeT + TopBarHeight);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = barRect,
			FillColor = CyberTokens.BgHeaderBar,
			GradientEndColor = CyberTokens.BgModalBot,
			GradientAngleDeg = 90f,
			Shadow = new EgoShadow(0f, 4f, 16f, 0f, EgoColor.FromRgba(0, 0, 0, (byte)(CyberTokens.IsLight ? 40 : 160))),
			ZIndex = 340,
		});
		ui.DrawBuffer.AddLine(new EgoVec2(0f, barRect.Bottom - 1f), new EgoVec2(vpW, barRect.Bottom - 1f), 1.5f, CyberTokens.CyanRule.WithAlpha(0.65f), zIndex: 341);

		float cy = safeT + TopBarHeight * 0.5f;
		float x = safeL + 18f;

		// A. Duelist & Active Deck Crest
		EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.Accent);
		EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);

		var emblem = new EgoRect(x, cy - 19f, 38f, 38f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = emblem,
			FillColor = accent.WithAlpha(0.16f),
			BorderColor = accent,
			BorderWidth = 1.6f,
			Chamfer = new EgoCornerRadii(9f, 3f, 9f, 3f),
			ZIndex = 342,
		});
		ui.DrawBuffer.AddImage(new EgoRect(emblem.X + 9f, emblem.Y + 9f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.Compass, accent), EgoColor.White, zIndex: 343);
		x += 48f;

		if (vpW >= 1100f)
		{
			string pName = string.IsNullOrWhiteSpace(worldSnap.PlayerName) ? EraGenderRules.DefaultPlayerName : worldSnap.PlayerName;
			string dName = ds is { HasActiveRun: true } ? ds.SourceDeckName : worldSnap.ActiveDeckName;
			ui.DrawBuffer.AddText(new EgoRect(x, cy - 17f, 128f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.true", ("p_name", pName))), 13.0f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 343);
			ui.DrawBuffer.AddText(new EgoRect(x, cy + 2f, 128f, 15f), ui.TextArena.Alloc(dName), 10.6f, CyberTokens.TextMuted, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 343);
			x += 138f;
		}

		// B. Duel Disk LP Shield Meter
		int curLp = ds?.CurrentLp ?? 0;
		int maxLp = Math.Max(1, ds?.MaxLp ?? 1);
		float lpRatio = Math.Clamp(curLp / (float)maxLp, 0f, 1f);
		EgoColor lpCol = lpRatio > 0.45f
			? CyberTokens.ReadableAccent(EgoColor.FromHex("#10B981"))
			: (lpRatio > 0.22f ? gold : CyberTokens.ReadableAccent(CyberTokens.Danger));

		var lpBox = new EgoRect(x, cy - 19f, 154f, 38f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = lpBox,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = lpCol.WithAlpha(0.50f),
			BorderWidth = 1.1f,
			Chamfer = new EgoCornerRadii(8f, 3f, 8f, 3f),
			ZIndex = 342,
		});
		ui.DrawBuffer.AddImage(new EgoRect(lpBox.X + 9f, cy - 9f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Shield, lpCol), EgoColor.White, zIndex: 343);
		ui.DrawBuffer.AddText(new EgoRect(lpBox.X + 32f, lpBox.Y + 4f, 114f, 17f), ui.TextArena.Alloc($"LP {curLp}/{maxLp}"), 12.6f, lpCol, bold: true, monospace: true, maxLines: 1, zIndex: 343);
		var lpTrack = new EgoRect(lpBox.X + 32f, lpBox.Y + 25f, 110f, 5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = lpTrack, FillColor = CyberTokens.RecessedTrackBg, Radius = EgoCornerRadii.All(2.5f), ZIndex = 343 });
		if (lpRatio > 0.005f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(lpTrack.X, lpTrack.Y, lpTrack.Width * lpRatio, lpTrack.Height), FillColor = lpCol, Radius = EgoCornerRadii.All(2.5f), ZIndex = 344 });
		x = lpBox.Right + 10f;

		// C. Starlight DP Credits Module
		int coins = ds?.WalletCoins ?? worldSnap.DpCoins;
		int runDp = ds?.EarnedDp ?? 0;
		var dpBox = new EgoRect(x, cy - 19f, 134f, 38f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = dpBox,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = gold.WithAlpha(0.50f),
			BorderWidth = 1.1f,
			Chamfer = new EgoCornerRadii(8f, 3f, 8f, 3f),
			ZIndex = 342,
		});
		ui.DrawBuffer.AddImage(new EgoRect(dpBox.X + 9f, cy - 9f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Coins, gold), EgoColor.White, zIndex: 343);
		ui.DrawBuffer.AddText(new EgoRect(dpBox.X + 32f, dpBox.Y + 4f, 96f, 17f), ui.TextArena.Alloc($"{coins} DP"), 12.8f, gold, bold: true, monospace: true, maxLines: 1, zIndex: 343);
		ui.DrawBuffer.AddText(new EgoRect(dpBox.X + 32f, dpBox.Y + 21f, 96f, 14f), ui.TextArena.Alloc(runDp > 0 ? ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar", ("run_dp", runDp)) : ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.2")), 10.0f, CyberTokens.TextMuted, maxLines: 1, zIndex: 343);
		x = dpBox.Right + 10f;

		// D. Resonance Core Matrix (Installed Relics as Chamfered Cyber Chips!)
		IReadOnlyList<DungeonRelicDef> relics = ds?.OwnedRelics ?? [];
		int slotCount = Math.Max(4, Math.Min(7, relics.Count));
		float matrixW = 14f + slotCount * 33f;
		var matrixRect = new EgoRect(x, cy - 19f, matrixW, 38f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = matrixRect,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = CyberTokens.SilverBorderDim,
			BorderWidth = 1.1f,
			Chamfer = new EgoCornerRadii(8f, 3f, 8f, 3f),
			ZIndex = 342,
		});

		state.DungeonHoveredRelicId = "";
		DungeonRelicDef? hoveredRelic = null;
		float hoveredRelicX = matrixRect.X;

		for (int i = 0; i < slotCount; i++)
		{
			var chipR = new EgoRect(matrixRect.X + 7f + i * 33f, cy - 13f, 26f, 26f);
			if (i < relics.Count)
			{
				DungeonRelicDef rel = relics[i];
				EgoColor rc = CyberTokens.ReadableAccent(EgoColor.FromHex(rel.AccentHex));
				bool rHov = chipR.Contains(ui.Input.PointerPos);
				if (rHov)
				{
					state.DungeonHoveredRelicId = rel.Id;
					hoveredRelic = rel;
					hoveredRelicX = chipR.X;
				}
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = chipR,
					FillColor = rc.WithAlpha(rHov ? 0.28f : 0.16f),
					BorderColor = rc,
					BorderWidth = rHov ? 1.8f : 1.3f,
					Chamfer = new EgoCornerRadii(6f, 2f, 6f, 2f),
					ZIndex = 343,
				});
				CyberIcon rIcon = CyberIcons.ResolveByKey(rel.IconKey, CyberIcon.Gem);
				ui.DrawBuffer.AddImage(new EgoRect(chipR.X + 5f, chipR.Y + 5f, 16f, 16f), CyberIcons.PackTextureId(rIcon, rc), EgoColor.White, zIndex: 344);
			}
			else
			{
				// Empty holographic core socket
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = chipR,
					FillColor = CyberTokens.RecessedTrackBg,
					BorderColor = CyberTokens.SilverBorderDim.WithAlpha(0.55f),
					BorderWidth = 1.0f,
					Chamfer = new EgoCornerRadii(6f, 2f, 6f, 2f),
					ZIndex = 343,
				});
				ui.DrawBuffer.AddOrbitalRing(new EgoRect(chipR.X + 9f, chipR.Y + 9f, 8f, 8f), EgoOrbitalRingMode.HollowRing, CyberTokens.TextDim.WithAlpha(0.45f), EgoColor.Transparent, EgoColor.Transparent, 0.48f, 1.2f, zIndex: 344);
			}
		}
		x = matrixRect.Right + 12f;

		// E. Sector Elevation & Start Hand Telemetry
		if (x + 150f < vpW - safeR - 310f)
		{
			int curF = ds is { HasActiveRun: true } ? ds.CurrentFloor : 0;
			int totF = ds?.TotalFloors ?? RoguelikeDungeonService.TotalFloors;
			var secPill = new EgoRect(x, cy - 16f, 152f, 32f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = secPill,
				FillColor = cyan.WithAlpha(0.12f),
				BorderColor = cyan.WithAlpha(0.55f),
				BorderWidth = 1.1f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = 342,
			});
			ui.DrawBuffer.AddImage(new EgoRect(secPill.X + 9f, cy - 8f, 16f, 16f), CyberIcons.PackTextureId(CyberIcon.Zap, cyan), EgoColor.White, zIndex: 343);
			int startHand = ds is { HasActiveRun: true } ? ds.StartHand : 5;
			ui.DrawBuffer.AddText(new EgoRect(secPill.X + 29f, cy - 9f, 116f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.true.2", ("cur_f", $"{curF:00}"), ("tot_f", $"{totF:00}"), ("start_hand", startHand))), 12.0f, cyan, bold: true, monospace: true, zIndex: 343);
		}

		// ── RIGHT CLUSTER: Sync Timer + Star-Chart Toggle + Expedition Deck + Return to City ──
		float rx = vpW - safeR - 16f;

		var backRect = new EgoRect(rx - 114f, cy - 18f, 114f, 36f);
		if (DrawTechPillButton(ui, backRect, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.false"), CyberIcon.ArrowLeft, CyberTokens.SilverBorder, filled: false, zIndex: 343))
		{
			state.DungeonOverlayOpen = false;
			return;
		}
		rx = backRect.X - 10f;

		int deckTotal = ds is { HasActiveRun: true } ? (ds.MainDeckCount + ds.ExtraDeckCount) : 0;
		var deckBtn = new EgoRect(rx - 96f, cy - 18f, 96f, 36f);
		if (DrawTechPillButton(ui, deckBtn, ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.3", ("deck_total", deckTotal)), CyberIcon.Layers, state.DungeonDeckViewerOpen ? accent : cyan, filled: state.DungeonDeckViewerOpen, enabled: ds is { HasActiveRun: true }, zIndex: 343))
		{
			state.DungeonDeckViewerOpen = !state.DungeonDeckViewerOpen;
		}
		rx = deckBtn.X - 8f;

		bool mapActive = !state.DungeonDeckViewerOpen && (!hasPendingEvent || state.DungeonMapViewOverride);
		var mapBtn = new EgoRect(rx - 78f, cy - 18f, 78f, 36f);
		if (DrawTechPillButton(ui, mapBtn, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.top_duel_disk_bar.4"), CyberIcon.Compass, mapActive ? accent : CyberTokens.SilverBorder, filled: mapActive, zIndex: 343))
		{
			state.DungeonDeckViewerOpen = false;
			if (hasPendingEvent)
				state.DungeonMapViewOverride = !state.DungeonMapViewOverride;
			else
				state.DungeonAutoFocusPending = true;
		}
		rx = mapBtn.X - 12f;

		if (rx > x + 92f)
		{
			int secs = ds is { HasActiveRun: true } ? ds.ElapsedSeconds : 0;
			string clk = $"{secs / 60:00}:{secs % 60:00}";
			ui.DrawBuffer.AddImage(new EgoRect(rx - 78f, cy - 9f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Clock, CyberTokens.TextMuted), EgoColor.White, zIndex: 343);
			ui.DrawBuffer.AddText(new EgoRect(rx - 56f, cy - 10f, 54f, 20f), ui.TextArena.Alloc(clk), 14.0f, CyberTokens.TextPrimary, bold: true, monospace: true, zIndex: 343);
		}

		// Installed Resonance Core Tooltip
		if (hoveredRelic is not null)
		{
			float tipW = 280f;
			float tipX = Math.Clamp(hoveredRelicX - 40f, safeL + 12f, vpW - safeR - tipW - 12f);
			var tipRect = new EgoRect(tipX, barRect.Bottom + 8f, tipW, 70f);
			EgoColor rc = CyberTokens.ReadableAccent(EgoColor.FromHex(hoveredRelic.AccentHex));
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tipRect,
				FillColor = CyberTokens.BgModalTop.WithAlpha(0.97f),
				BorderColor = rc,
				BorderWidth = 1.5f,
				Chamfer = new EgoCornerRadii(10f, 4f, 10f, 4f),
				Shadow = new EgoShadow(0f, 8f, 20f, 0f, EgoColor.FromRgba(0, 0, 0, 160)),
				ZIndex = 365,
			});
			ui.DrawBuffer.AddText(new EgoRect(tipRect.X + 12f, tipRect.Y + 8f, tipRect.Width - 24f, 18f), ui.TextArena.Alloc($"{hoveredRelic.Name}  [{hoveredRelic.ShortTag}]"), 12.6f, rc, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 366);
			ui.DrawBuffer.AddText(new EgoRect(tipRect.X + 12f, tipRect.Y + 30f, tipRect.Width - 24f, 32f), ui.TextArena.Alloc(hoveredRelic.Description), 11.2f, CyberTokens.TextMuted, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 366);
		}
	}

	// =========================================================================
	// 2. Center Astral Orbital Star-Chart Conduit + Left Altitude Rail + Right Radar Dock
	// =========================================================================

	private static void RenderAstralStarChartStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		DungeonRunSnapshot? ds,
		EgoRect bodyRect,
		float safeL,
		float safeR,
		float safeB,
		float stageW,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		bool wideStage = stageW >= 1120f;
		bool medStage = stageW >= 880f;

		float leftRailW = wideStage ? 186f : 0f;
		float rightDockW = medStage ? (wideStage ? 248f : 210f) : 0f;

		float availCenterW = stageW - leftRailW - rightDockW - 56f;
		float chartW = Math.Clamp(availCenterW, 460f, 820f);
		float totalClusterW = (leftRailW > 0f ? leftRailW + 18f : 0f) + chartW + (rightDockW > 0f ? rightDockW + 18f : 0f);
		float clusterX = safeL + MathF.Max(14f, (stageW - totalClusterW) * 0.5f);

		float chartX = clusterX + (leftRailW > 0f ? leftRailW + 18f : 0f);
		var chartViewport = new EgoRect(chartX, bodyRect.Y, chartW, bodyRect.Height);

		float maxScroll = MathF.Max(0f, VirtualChartHeight - bodyRect.Height);
		int activeTotalFloors = ds is { Nodes.Count: > 0 } ? Math.Max(2, ds.TotalFloors) : RoguelikeDungeonService.TotalFloors;

		// Auto-focus onto active floor when opened or when advancing floors
		int activeFloorIdx = ds is { HasActiveRun: true } ? Math.Max(0, ds.CurrentFloor) : 0;
		if (state.DungeonAutoFocusPending || state.DungeonLastFocusedFloor != activeFloorIdx)
		{
			state.DungeonLastFocusedFloor = activeFloorIdx;
			state.DungeonAutoFocusPending = false;
			if (activeFloorIdx <= 0)
			{
				state.DungeonMapScrollY = maxScroll;
			}
			else
			{
				float targetLocalY = ComputeSectorVirtualY(activeFloorIdx, activeTotalFloors);
				state.DungeonMapScrollY = Math.Clamp(targetLocalY - bodyRect.Height * 0.64f, 0f, maxScroll);
			}
		}
		state.DungeonMapScrollY = Math.Clamp(state.DungeonMapScrollY, 0f, maxScroll);

		if (chartViewport.Contains(ui.Input.PointerPos) && MathF.Abs(ui.Input.ScrollDelta.Y) > 0.001f)
		{
			state.DungeonMapScrollY = Math.Clamp(state.DungeonMapScrollY - ui.Input.ScrollDelta.Y * 44f, 0f, maxScroll);
		}

		// Center Vertically Scrolling Holographic Star-Chart Conduit
		ui.DrawBuffer.PushClip(bodyRect);
		{
			float originY = bodyRect.Y - state.DungeonMapScrollY;
			DrawAstralConduitMonolith(ui, chartX, originY, chartW, VirtualChartHeight, activeTotalFloors, zIndex: 314);

			if (ds is { HasActiveRun: true, Nodes.Count: > 0 })
			{
				RenderStarRailTrajectoriesAndBeacons(ui, state, ds, chartX, originY, chartW, bodyRect, in cb);
				RenderHolographicLaserPlotter(ui, state, chartViewport, chartX, originY, chartW, maxScroll);
			}
			else
			{
				RenderPreRunAstralLaunchGate(ui, state, worldSnap, ds, chartViewport, in cb);
			}
		}
		ui.DrawBuffer.PopClip();

		// Left Dock: 3-Zone Altitude Quick-Jump Rail + Holographic Route Plotter Controls
		if (leftRailW > 0f)
		{
			var leftDock = new EgoRect(clusterX, bodyRect.Y + 18f, leftRailW, MathF.Min(520f, bodyRect.Height - safeB - 34f));
			RenderLeftAltitudeAndPlotterDock(ui, state, ds, leftDock, maxScroll);
		}
		else
		{
			// Compact bottom-left plotter pills on narrower screens
			RenderCompactPlotterBar(ui, state, new EgoRect(safeL + 16f, bodyRect.Bottom - safeB - 48f, 140f, 38f));
		}

		// Right Dock: Chamfered "星轨信标雷达 & 远征态势" Panel
		if (rightDockW > 0f)
		{
			var rightDock = new EgoRect(chartViewport.Right + 18f, bodyRect.Y + 18f, rightDockW, MathF.Min(570f, bodyRect.Height - safeB - 34f));
			RenderRightBeaconRadarDock(ui, state, worldSnap, ds, rightDock, in cb);
		}

		// Floating Return-to-Event Banner if peeking at Star-Chart mid-event
		if (state.DungeonMapViewOverride && ds is { HasActiveRun: true } && !string.IsNullOrEmpty(ds.PendingEventKind))
		{
			string retLabel = ds.PendingEventKind switch
			{
				"merchant" => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_star_chart_stage.ret_label"),
				"rest" => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_star_chart_stage.ret_label.2"),
				"treasure" => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_star_chart_stage.ret_label.3"),
				_ => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_star_chart_stage.ret_label.4"),
			};
			var retBtn = new EgoRect(chartX + (chartW - 220f) * 0.5f, bodyRect.Y + 14f, 220f, 38f);
			if (DrawTechPillButton(ui, retBtn, retLabel, CyberIcon.ArrowLeft, CyberTokens.ReadableAccent(CyberTokens.Gold), filled: true, zIndex: 350))
			{
				state.DungeonMapViewOverride = false;
			}
		}
	}

	private static float ComputeSectorVirtualY(int floorIndex, int totalFloors)
	{
		int maxIdx = Math.Max(1, totalFloors - 1);
		float t = Math.Clamp(floorIndex / (float)maxIdx, 0f, 1f);
		return BaseSectorY - t * (BaseSectorY - ApexThroneY);
	}

	/// <summary>
	/// Draws EgoPro's original <b>星轨天穹全息星图导轨</b> (chamfered obsidian/ivory glass column, twin vertical Star-Rail guide tracks,
	/// glowing sector latitude grid lines <c>SEC-01..SEC-15</c>, and rotating concentric astrolabe rings at Base, Mid-Vault, and Apex).
	/// </summary>
	private static void DrawAstralConduitMonolith(
		EgoUi ui,
		float chartX,
		float originY,
		float chartW,
		float totalH,
		int totalFloors,
		int zIndex)
	{
		const float topPad = 46f;
		float botPad = totalH - 54f;
		var monolith = new EgoRect(chartX, originY + topPad, chartW, botPad - topPad);

		EgoColor surfaceTop = CyberTokens.IsLight
			? EgoColor.FromHex("#F4F6FB").WithAlpha(0.96f)
			: CyberTokens.BgModalTop.WithAlpha(0.92f);
		EgoColor surfaceBot = CyberTokens.IsLight
			? EgoColor.FromHex("#E9EEF6").WithAlpha(0.96f)
			: CyberTokens.BgModalBot.WithAlpha(0.95f);
		EgoColor railAccent = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		EgoColor goldAccent = CyberTokens.ReadableAccent(CyberTokens.Gold);

		// Main Chamfered Star-Chart Column
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = monolith,
			FillColor = surfaceTop,
			GradientEndColor = surfaceBot,
			GradientAngleDeg = 90f,
			BorderColor = CyberTokens.CyanRule.WithAlpha(0.65f),
			BorderWidth = 1.6f,
			Chamfer = new EgoCornerRadii(26f, 26f, 26f, 26f),
			Shadow = new EgoShadow(0f, 10f, 32f, 0f, EgoColor.FromRgba(0, 0, 0, (byte)(CyberTokens.IsLight ? 38 : 175))),
			ZIndex = zIndex,
		});

		// Twin Vertical Star-Rail Guide Tracks on Left & Right Inner Margins
		float leftTrackX = chartX + 18f;
		float rightTrackX = chartX + chartW - 18f;
		EgoColor trackLine = railAccent.WithAlpha(0.24f);
		ui.DrawBuffer.AddLine(new EgoVec2(leftTrackX, monolith.Y + 34f), new EgoVec2(leftTrackX, monolith.Bottom - 34f), 1.6f, trackLine, zIndex: zIndex + 1);
		ui.DrawBuffer.AddLine(new EgoVec2(rightTrackX, monolith.Y + 34f), new EgoVec2(rightTrackX, monolith.Bottom - 34f), 1.6f, trackLine, zIndex: zIndex + 1);

		// Top Apex Arch Header & Bottom Departure Gate Footer inside the Star-Chart
		var apexBanner = new EgoRect(chartX + (chartW - 280f) * 0.5f, monolith.Y + 14f, 280f, 26f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = apexBanner,
			FillColor = goldAccent.WithAlpha(0.14f),
			BorderColor = goldAccent.WithAlpha(0.55f),
			BorderWidth = 1.1f,
			Chamfer = new EgoCornerRadii(8f, 8f, 8f, 8f),
			ZIndex = zIndex + 1,
		});
		ui.DrawBuffer.AddText(apexBanner, ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_conduit_monolith.true")), 10.8f, goldAccent, bold: true, monospace: true, textAlign: EgoAlign.Center, zIndex: zIndex + 2);

		var baseBanner = new EgoRect(chartX + (chartW - 280f) * 0.5f, monolith.Bottom - 38f, 280f, 24f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = baseBanner,
			FillColor = railAccent.WithAlpha(0.12f),
			BorderColor = railAccent.WithAlpha(0.45f),
			BorderWidth = 1.0f,
			Chamfer = new EgoCornerRadii(8f, 8f, 8f, 8f),
			ZIndex = zIndex + 1,
		});
		ui.DrawBuffer.AddText(baseBanner, ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.astral_conduit_monolith.true.2")), 10.4f, railAccent, bold: true, monospace: true, textAlign: EgoAlign.Center, zIndex: zIndex + 2);

		// Background Concentric Astrolabe Watermark Rings at Apex (F15), Sync Vault (F08), and Base (F01)
		float timeRad = (float)Godot.Time.GetTicksMsec() * 0.00035f;
		float apexCenterY = originY + ComputeSectorVirtualY(totalFloors - 1, totalFloors);
		ui.DrawBuffer.AddOrbitalRing(
			new EgoRect(chartX + chartW * 0.5f - 150f, apexCenterY - 150f, 300f, 300f),
			EgoOrbitalRingMode.SegmentedTicks,
			goldAccent.WithAlpha(0.16f), EgoColor.Transparent, EgoColor.Transparent,
			0.48f, 2.0f, segmentCount: 32f, rotationAngleRad: timeRad, zIndex: zIndex + 1);

		int midVaultFloor = Math.Min(totalFloors - 2, RoguelikeDungeonService.TreasureFloorIndex);
		float midVaultY = originY + ComputeSectorVirtualY(midVaultFloor, totalFloors);
		ui.DrawBuffer.AddOrbitalRing(
			new EgoRect(chartX + chartW * 0.5f - 120f, midVaultY - 120f, 240f, 240f),
			EgoOrbitalRingMode.OrbitalDashed,
			goldAccent.WithAlpha(0.11f), EgoColor.Transparent, EgoColor.Transparent,
			0.48f, 1.5f, segmentCount: 20f, dashRatio: 0.5f, rotationAngleRad: -timeRad * 0.7f, zIndex: zIndex + 1);

		// Horizontal Sector Latitude Grid Lines & Elevation Markers (SEC-01 .. SEC-15)
		EgoColor gridLine = CyberTokens.SilverBorderDim.WithAlpha(CyberTokens.IsLight ? 0.35f : 0.22f);
		for (int f = 0; f < totalFloors; f++)
		{
			float fy = originY + ComputeSectorVirtualY(f, totalFloors);
			bool isMilestone = f == 0 || f == RoguelikeDungeonService.TreasureFloorIndex || f == totalFloors - 2 || f == totalFloors - 1;
			EgoColor rowCol = isMilestone ? goldAccent.WithAlpha(0.32f) : gridLine;

			ui.DrawBuffer.AddLine(new EgoVec2(leftTrackX + 6f, fy), new EgoVec2(rightTrackX - 6f, fy), isMilestone ? 1.3f : 0.9f, rowCol, zIndex: zIndex + 1);

			// Left rail tick & Sector code
			ui.DrawBuffer.AddLine(new EgoVec2(leftTrackX - 4f, fy), new EgoVec2(leftTrackX + 5f, fy), 2.0f, isMilestone ? goldAccent : railAccent.WithAlpha(0.55f), zIndex: zIndex + 2);
			ui.DrawBuffer.AddText(
				new EgoRect(leftTrackX + 8f, fy - 15f, 52f, 14f),
				ui.TextArena.Alloc($"SEC-{f + 1:00}"),
				9.2f,
				isMilestone ? goldAccent : CyberTokens.TextDim,
				bold: isMilestone,
				monospace: true,
				zIndex: zIndex + 2);
		}
	}

	// =========================================================================
	// 3. Quantum Star-Rail Trajectories & 7 Original Worldview Node Beacons
	// =========================================================================

	private static void RenderStarRailTrajectoriesAndBeacons(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		float chartX,
		float originY,
		float chartW,
		EgoRect clipViewport,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		int totalFloors = Math.Max(2, ds.TotalFloors);
		float floorStepApprox = (BaseSectorY - ApexThroneY) / Math.Max(1, totalFloors - 1);

		var posMap = new Dictionary<string, EgoVec2>(ds.Nodes.Count, StringComparer.Ordinal);
		var nodeMap = new Dictionary<string, DungeonNodeSnapshot>(ds.Nodes.Count, StringComparer.Ordinal);
		foreach (DungeonNodeSnapshot n in ds.Nodes)
		{
			float nx = chartX + 56f + n.NormalizedX * (chartW - 112f);
			float baseFy = ComputeSectorVirtualY(n.Floor, totalFloors);
			float ny = originY + baseFy + n.JitterY * floorStepApprox;
			posMap[n.NodeId] = new EgoVec2(nx, ny);
			nodeMap[n.NodeId] = n;
		}

		EgoColor activeBeamCol = CyberTokens.ReadableAccent(CyberTokens.Accent);
		EgoColor clearedBeamCol = CyberTokens.ReadableAccent(CyberTokens.Gold);
		EgoColor futureBeamCol = CyberTokens.IsLight
			? EgoColor.FromHex("#64748B").WithAlpha(0.45f)
			: EgoColor.FromHex("#64748B").WithAlpha(0.42f);

		// A. Star-Rail Quantum Phase Trajectories
		foreach (DungeonNodeSnapshot n in ds.Nodes)
		{
			if (!posMap.TryGetValue(n.NodeId, out EgoVec2 p1))
				continue;

			foreach (string nextId in n.NextNodeIds)
			{
				if (!posMap.TryGetValue(nextId, out EgoVec2 p2) || !nodeMap.TryGetValue(nextId, out DungeonNodeSnapshot? dst))
					continue;

				float minY = MathF.Min(p1.Y, p2.Y);
				float maxY = MathF.Max(p1.Y, p2.Y);
				if (maxY < clipViewport.Y - 40f || minY > clipViewport.Bottom + 40f)
					continue;

				bool isTaken = n.Cleared && (dst.Cleared || dst.IsCurrent);
				bool isNextHop = n.IsCurrent && dst.IsReachable;

				EgoColor beamCol = isTaken ? clearedBeamCol : (isNextHop ? activeBeamCol : futureBeamCol);
				float thickness = isTaken ? 3.0f : (isNextHop ? 2.8f : 1.7f);
				float trimStart = n.Kind == DungeonNodeKind.BossDuel ? 78f : 26f;
				float trimEnd = dst.Kind == DungeonNodeKind.BossDuel ? 82f : 26f;

				DrawStarRailLink(ui, p1, p2, trimStart, trimEnd, thickness, beamCol, solid: isTaken || isNextHop, energized: isNextHop, zIndex: 316);
			}
		}

		// B. 7 Original Worldview Node Beacons
		float timeSec = (float)Godot.Time.GetTicksMsec() * 0.001f;
		float pulse = 0.5f + 0.5f * MathF.Sin(timeSec * 4.8f);
		state.DungeonHoveredNodeId = "";
		DungeonNodeSnapshot? hoveredNode = null;
		EgoVec2 hoveredPos = default;

		foreach (DungeonNodeSnapshot n in ds.Nodes)
		{
			if (!posMap.TryGetValue(n.NodeId, out EgoVec2 center))
				continue;

			bool isBoss = n.Kind == DungeonNodeKind.BossDuel;
			float hitRadius = isBoss ? 78f : 25f;
			if (center.Y + hitRadius < clipViewport.Y - 24f || center.Y - hitRadius > clipViewport.Bottom + 24f)
				continue;

			var hitRect = new EgoRect(center.X - hitRadius, center.Y - hitRadius, hitRadius * 2f, hitRadius * 2f);
			bool pointerAllowed = state.DungeonAnnotationTool == 0 && clipViewport.Contains(ui.Input.PointerPos);
			bool hovered = pointerAllowed && hitRect.Contains(ui.Input.PointerPos);
			if (hovered)
			{
				state.DungeonHoveredNodeId = n.NodeId;
				hoveredNode = n;
				hoveredPos = center;
			}

			EgoColor roleCol = ResolveBeaconAccent(n.Kind);
			bool legendMatch = state.DungeonHighlightKind == (int)n.Kind;
			if (legendMatch)
			{
				float hlR = hitRadius + 9f;
				ui.DrawBuffer.AddOrbitalRing(
					new EgoRect(center.X - hlR, center.Y - hlR, hlR * 2f, hlR * 2f),
					EgoOrbitalRingMode.HollowRing,
					roleCol, EgoColor.Transparent, roleCol,
					0.48f, 2.8f, zIndex: 317);
			}

			// Reachable Target Lock-On Orbital Ring
			if (n.IsReachable && !state.DungeonMapViewOverride)
			{
				float lockR = hitRadius + 5f + pulse * 4f;
				ui.DrawBuffer.AddOrbitalRing(
					new EgoRect(center.X - lockR, center.Y - lockR, lockR * 2f, lockR * 2f),
					EgoOrbitalRingMode.SegmentedTicks,
					activeBeamCol, EgoColor.Transparent, activeBeamCol,
					0.48f, 2.4f, segmentCount: 8f, rotationAngleRad: timeSec * 1.1f, zIndex: 317);
			}

			bool bypassed = !n.Cleared && !n.IsCurrent && !n.IsReachable && ds.CurrentFloor > n.Floor;
			float scale = hovered && n.IsReachable ? 1.14f : (n.IsReachable ? (1.03f + pulse * 0.04f) : 1.0f);
			DrawStarlightBeaconVector(ui, n.Kind, center, scale, active: n.IsReachable || n.IsCurrent || hovered, dimmed: bypassed, timeSec: timeSec, zIndex: 318);

			// Cleared / Current Status Ring
			if (n.Cleared)
			{
				var chk = new EgoRect(center.X + hitRadius * 0.42f, center.Y - hitRadius * 0.88f, 18f, 18f);
				ui.DrawBuffer.AddOrbitalRing(chk, EgoOrbitalRingMode.SolidCircle, clearedBeamCol, EgoColor.Transparent, EgoColor.Transparent, 0.48f, 2f, zIndex: 322);
				ui.DrawBuffer.AddImage(new EgoRect(chk.X + 3f, chk.Y + 3f, 12f, 12f), CyberIcons.PackTextureId(CyberIcon.Check, EgoColor.FromHex("#0F172A")), EgoColor.White, zIndex: 323);
			}
			else if (n.IsCurrent)
			{
				float cr = hitRadius + 6f;
				ui.DrawBuffer.AddOrbitalRing(
					new EgoRect(center.X - cr, center.Y - cr, cr * 2f, cr * 2f),
					EgoOrbitalRingMode.HollowRing,
					clearedBeamCol, EgoColor.Transparent, clearedBeamCol,
					0.48f, 2.6f, zIndex: 322);
			}

			if (hovered && n.IsReachable && !state.DungeonMapViewOverride && !state.DungeonIsPanningMap && ui.TryConsumePointerRelease(true))
			{
				cb.DungeonEnterNode(n.NodeId);
			}
		}

		if (hoveredNode is not null)
		{
			RenderBeaconTelemetryTooltip(ui, hoveredNode, hoveredPos, chartX, chartW, clipViewport);
		}
	}

	private static void DrawStarRailLink(
		EgoUi ui,
		EgoVec2 from,
		EgoVec2 to,
		float trimStart,
		float trimEnd,
		float thickness,
		EgoColor color,
		bool solid,
		bool energized,
		int zIndex)
	{
		float dx = to.X - from.X;
		float dy = to.Y - from.Y;
		float dist = MathF.Sqrt(dx * dx + dy * dy);
		if (dist <= trimStart + trimEnd + 6f)
			return;

		float ux = dx / dist;
		float uy = dy / dist;
		var a = new EgoVec2(from.X + ux * trimStart, from.Y + uy * trimStart);
		var b = new EgoVec2(to.X - ux * trimEnd, to.Y - uy * trimEnd);

		if (energized)
		{
			// Soft outer energy glow behind active next-hop vector
			ui.DrawBuffer.AddLine(a, b, thickness + 4.0f, color.WithAlpha(0.18f), zIndex: zIndex - 1);
		}

		if (solid)
		{
			ui.DrawBuffer.AddLine(a, b, thickness, color, zIndex: zIndex);
			// Midpoint directional relay node
			var mid = new EgoVec2((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
			ui.DrawBuffer.AddOrbitalRing(new EgoRect(mid.X - 3.5f, mid.Y - 3.5f, 7f, 7f), EgoOrbitalRingMode.SolidCircle, color, EgoColor.Transparent, EgoColor.Transparent, 0.48f, 1f, zIndex: zIndex + 1);
			return;
		}

		const int steps = 8;
		for (int i = 0; i < steps; i++)
		{
			if ((i & 1) == 1) continue;
			float t0 = i / (float)steps;
			float t1 = MathF.Min(1f, (i + 0.58f) / steps);
			var s0 = new EgoVec2(a.X + (b.X - a.X) * t0, a.Y + (b.Y - a.Y) * t0);
			var s1 = new EgoVec2(a.X + (b.X - a.X) * t1, a.Y + (b.Y - a.Y) * t1);
			ui.DrawBuffer.AddLine(s0, s1, thickness, color, zIndex: zIndex);
		}
	}

	public static EgoColor ResolveBeaconAccent(DungeonNodeKind kind)
	{
		EgoColor raw = kind switch
		{
			DungeonNodeKind.NormalDuel => EgoColor.FromHex("#38BDF8"),   // Electric Cyan Duel Arena
			DungeonNodeKind.EliteDuel => EgoColor.FromHex("#F43F5E"),    // Rose-Crimson Ace Vanguard
			DungeonNodeKind.RestSite => EgoColor.FromHex("#10B981"),     // Mint-Emerald Duel Disk Tuning Pod
			DungeonNodeKind.Treasure => EgoColor.FromHex("#F59E0B"),     // Champagne Gold Resonance Vault
			DungeonNodeKind.Merchant => EgoColor.FromHex("#84CC16"),     // Cyber Lime Caravan Card Kiosk
			DungeonNodeKind.MysteryEvent => EgoColor.FromHex("#C084FC"), // Astral Violet Dimensional Rift
			DungeonNodeKind.BossDuel => EgoColor.FromHex("#FBBF24"),     // Solar Gold Astral Throne
			_ => EgoColor.FromHex("#94A3B8"),
		};
		return CyberTokens.ReadableAccent(raw);
	}

	/// <summary>
	/// Draws EgoPro's 7 100% original Starlight-Worldview geometric node beacons:
	/// Diamond Duel Prism, Winged Crimson Vanguard, Orbital Tuning Pod, Octagonal Relic Cube,
	/// Caravan Card Kiosk, Quantum Rift Astrolabe, and the Sector 15 Multi-Ring Astral Throne!
	/// </summary>
	public static void DrawStarlightBeaconVector(
		EgoUi ui,
		DungeonNodeKind kind,
		EgoVec2 center,
		float scale,
		bool active,
		bool dimmed,
		float timeSec,
		int zIndex)
	{
		float alpha = dimmed ? 0.36f : 1.0f;
		EgoColor col = ResolveBeaconAccent(kind).WithAlpha(alpha);
		EgoColor coreBg = (CyberTokens.IsLight ? EgoColor.FromHex("#FFFFFF") : EgoColor.FromHex("#0D1520")).WithAlpha(alpha);
		EgoColor iconTint = active ? col : col.WithAlpha(0.88f * alpha);

		if (kind == DungeonNodeKind.BossDuel)
		{
			// Monumental Multi-Ring Rotating Astral Throne Core (Sector 15 Apex!)
			float r = 74f * scale;
			EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright).WithAlpha(alpha);
			var outer = new EgoRect(center.X - r, center.Y - r, r * 2f, r * 2f);
			var mid = new EgoRect(center.X - r * 0.76f, center.Y - r * 0.76f, r * 1.52f, r * 1.52f);
			var inner = new EgoRect(center.X - r * 0.50f, center.Y - r * 0.50f, r * 1.00f, r * 1.00f);

			ui.DrawBuffer.AddOrbitalRing(outer, EgoOrbitalRingMode.SegmentedTicks, col, EgoColor.Transparent, col, 0.48f, 3.6f * scale, segmentCount: 24f, rotationAngleRad: timeSec * 0.45f, zIndex: zIndex);
			ui.DrawBuffer.AddOrbitalRing(mid, EgoOrbitalRingMode.OrbitalDashed, cyan, EgoColor.Transparent, cyan, 0.48f, 2.8f * scale, segmentCount: 12f, dashRatio: 0.62f, rotationAngleRad: -timeSec * 0.65f, zIndex: zIndex + 1);

			// Central Chamfered Diamond Monolith
			DrawDiamondPolygon(ui, center, r * 0.54f, coreBg, col, 2.4f * scale, zIndex + 2);
			ui.DrawBuffer.AddOrbitalRing(inner, EgoOrbitalRingMode.HollowRing, col.WithAlpha(0.65f), EgoColor.Transparent, EgoColor.Transparent, 0.44f, 1.6f * scale, zIndex: zIndex + 3);
			ui.DrawBuffer.AddImage(new EgoRect(center.X - 22f * scale, center.Y - 22f * scale, 44f * scale, 44f * scale), CyberIcons.PackTextureId(CyberIcon.Crown, col), EgoColor.White, zIndex: zIndex + 4);
			return;
		}

		float rad = 19.5f * scale;
		switch (kind)
		{
			case DungeonNodeKind.NormalDuel: // 实战决斗 — Tilted Diamond Duel-Card Arena
			{
				DrawDiamondPolygon(ui, center, rad * 1.08f, coreBg, col, active ? 2.4f : 1.6f, zIndex);
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 10f * scale, center.Y - 10f * scale, 20f * scale, 20f * scale), CyberIcons.PackTextureId(CyberIcon.Swords, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}

			case DungeonNodeKind.EliteDuel: // 王牌强敌 — Winged Crimson Hexagon + Segmented Danger Corona
			{
				var ring = new EgoRect(center.X - rad * 1.18f, center.Y - rad * 1.18f, rad * 2.36f, rad * 2.36f);
				ui.DrawBuffer.AddOrbitalRing(ring, EgoOrbitalRingMode.SegmentedTicks, col.WithAlpha(0.75f * alpha), EgoColor.Transparent, EgoColor.Transparent, 0.48f, 2.0f * scale, segmentCount: 6f, zIndex: zIndex);
				var hex = new EgoRect(center.X - rad * 0.88f, center.Y - rad * 0.88f, rad * 1.76f, rad * 1.76f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = hex,
					FillColor = active ? col.WithAlpha(0.20f) : coreBg,
					BorderColor = col,
					BorderWidth = active ? 2.2f : 1.6f,
					Chamfer = EgoCornerRadii.All(7f * scale),
					ZIndex = zIndex + 1,
				});
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 10.5f * scale, center.Y - 10.5f * scale, 21f * scale, 21f * scale), CyberIcons.PackTextureId(CyberIcon.Flame, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}

			case DungeonNodeKind.RestSite: // 星轨调律舱 — Emerald Orbital Sanctuary Ring
			{
				var outer = new EgoRect(center.X - rad, center.Y - rad, rad * 2f, rad * 2f);
				ui.DrawBuffer.AddOrbitalRing(outer, EgoOrbitalRingMode.SolidCircle, coreBg, EgoColor.Transparent, col, 0.48f, 2f, zIndex: zIndex);
				ui.DrawBuffer.AddOrbitalRing(outer, EgoOrbitalRingMode.OrbitalDashed, col, EgoColor.Transparent, EgoColor.Transparent, 0.48f, 2.2f * scale, segmentCount: 6f, dashRatio: 0.68f, zIndex: zIndex + 1);
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 9.5f * scale, center.Y - 9.5f * scale, 19f * scale, 19f * scale), CyberIcons.PackTextureId(CyberIcon.RefreshCw, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}

			case DungeonNodeKind.Treasure: // 共鸣核心匣 — Golden Octagonal Relic Vault Cube
			{
				var cube = new EgoRect(center.X - rad * 0.94f, center.Y - rad * 0.86f, rad * 1.88f, rad * 1.72f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cube,
					FillColor = active ? col.WithAlpha(0.22f) : coreBg,
					BorderColor = col,
					BorderWidth = active ? 2.2f : 1.6f,
					Chamfer = EgoCornerRadii.All(6f * scale),
					ZIndex = zIndex + 1,
				});
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 10f * scale, center.Y - 10f * scale, 20f * scale, 20f * scale), CyberIcons.PackTextureId(CyberIcon.Gem, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}

			case DungeonNodeKind.Merchant: // 巡游牌商站 — Chamfered Card-Kiosk Terminal
			{
				var kiosk = new EgoRect(center.X - rad * 0.95f, center.Y - rad * 0.88f, rad * 1.90f, rad * 1.76f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = kiosk,
					FillColor = active ? col.WithAlpha(0.20f) : coreBg,
					BorderColor = col,
					BorderWidth = active ? 2.2f : 1.6f,
					Chamfer = new EgoCornerRadii(8f * scale, 2f, 8f * scale, 2f),
					ZIndex = zIndex + 1,
				});
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 10f * scale, center.Y - 10f * scale, 20f * scale, 20f * scale), CyberIcons.PackTextureId(CyberIcon.Store, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}

			case DungeonNodeKind.MysteryEvent: // 次元异象区 — Violet Quantum Rift Astrolabe
			default:
			{
				var ring = new EgoRect(center.X - rad, center.Y - rad, rad * 2f, rad * 2f);
				ui.DrawBuffer.AddOrbitalRing(ring, EgoOrbitalRingMode.SolidCircle, coreBg, EgoColor.Transparent, EgoColor.Transparent, 0.48f, 1f, zIndex: zIndex);
				ui.DrawBuffer.AddOrbitalRing(ring, EgoOrbitalRingMode.HollowRing, col, EgoColor.Transparent, EgoColor.Transparent, 0.48f, active ? 2.2f : 1.6f, zIndex: zIndex + 1);
				ui.DrawBuffer.AddImage(new EgoRect(center.X - 10f * scale, center.Y - 10f * scale, 20f * scale, 20f * scale), CyberIcons.PackTextureId(CyberIcon.Sparkles, iconTint), EgoColor.White, zIndex: zIndex + 2);
				break;
			}
		}
	}

	private static void DrawDiamondPolygon(EgoUi ui, EgoVec2 c, float r, EgoColor fill, EgoColor border, float borderW, int zIndex)
	{
		var top = new EgoVec2(c.X, c.Y - r);
		var right = new EgoVec2(c.X + r, c.Y);
		var bot = new EgoVec2(c.X, c.Y + r);
		var left = new EgoVec2(c.X - r, c.Y);

		Span<EgoDrawVertex> v =
		[
			new EgoDrawVertex(top.X, top.Y, 0.5f, 0f, fill),
			new EgoDrawVertex(right.X, right.Y, 1f, 0.5f, fill),
			new EgoDrawVertex(bot.X, bot.Y, 0.5f, 1f, fill),
			new EgoDrawVertex(left.X, left.Y, 0f, 0.5f, fill),
		];
		ReadOnlySpan<uint> idx = [0, 1, 2, 0, 2, 3];
		ui.DrawBuffer.AddColoredMesh(v, idx, new EgoRect(c.X - r, c.Y - r, r * 2f, r * 2f), zIndex);

		ui.DrawBuffer.AddLine(top, right, borderW, border, zIndex + 1);
		ui.DrawBuffer.AddLine(right, bot, borderW, border, zIndex + 1);
		ui.DrawBuffer.AddLine(bot, left, borderW, border, zIndex + 1);
		ui.DrawBuffer.AddLine(left, top, borderW, border, zIndex + 1);
	}

	private static void RenderBeaconTelemetryTooltip(
		EgoUi ui,
		DungeonNodeSnapshot node,
		EgoVec2 center,
		float chartX,
		float chartW,
		EgoRect clipViewport)
	{
		const float cardW = 258f;
		const float cardH = 76f;
		float cx = Math.Clamp(center.X - cardW * 0.5f, chartX + 16f, chartX + chartW - cardW - 16f);
		float cy = center.Y - (node.Kind == DungeonNodeKind.BossDuel ? 164f : 102f);
		if (cy < clipViewport.Y + 12f)
			cy = center.Y + (node.Kind == DungeonNodeKind.BossDuel ? 90f : 36f);

		EgoColor col = ResolveBeaconAccent(node.Kind);
		var box = new EgoRect(cx, cy, cardW, cardH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = CyberTokens.BgModalTop.WithAlpha(0.97f),
			BorderColor = col,
			BorderWidth = 1.5f,
			Chamfer = new EgoCornerRadii(10f, 4f, 10f, 4f),
			Shadow = new EgoShadow(0f, 8f, 20f, 0f, EgoColor.FromRgba(0, 0, 0, 165)),
			ZIndex = 348,
		});

		string stateLabel = node.Cleared ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.state_label") : (node.IsCurrent ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.state_label.2") : (node.IsReachable ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.state_label.3") : $"SEC-{node.Floor + 1:00}"));
		ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 8f, box.Width - 24f, 18f), ui.TextArena.Alloc($"F{node.Floor + 1:00} · {node.Title}  [{stateLabel}]"), 12.2f, col, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 349);

		string detail = !string.IsNullOrWhiteSpace(node.OpponentName)
			? ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail", ("opponent_name", node.OpponentName))
			: node.Kind switch
			{
				DungeonNodeKind.Merchant => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail.2"),
				DungeonNodeKind.RestSite => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail.3"),
				DungeonNodeKind.Treasure => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail.4"),
				DungeonNodeKind.MysteryEvent => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail.5"),
				_ => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.beacon_telemetry_tooltip.detail.6"),
			};
		ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 30f, box.Width - 24f, 36f), ui.TextArena.Alloc(detail), 11.2f, CyberTokens.TextMuted, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 349);
	}

	// =========================================================================
	// 4. Left Dock: 3-Zone Altitude Quick-Jump & Holographic Route Plotter
	// =========================================================================

	private static void RenderLeftAltitudeAndPlotterDock(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot? ds,
		EgoRect dock,
		float maxScroll)
	{
		DrawChamferPanel(ui, dock, CyberTokens.CyanRule.WithAlpha(0.45f), zIndex: 326);

		EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.Accent);
		ui.DrawBuffer.AddImage(new EgoRect(dock.X + 14f, dock.Y + 14f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Compass, cyan), EgoColor.White, zIndex: 328);
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 38f, dock.Y + 13f, dock.Width - 50f, 20f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.true")), 13.6f, CyberTokens.TextPrimary, bold: true, zIndex: 328);

		float y = dock.Y + 44f;
		float btnW = dock.Width - 28f;

		// 3 Elevation Sector Jump Buttons + Snap to Current
		float scrollRatio = maxScroll > 1f ? state.DungeonMapScrollY / maxScroll : 1f;
		if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, btnW, 34f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock"), CyberIcon.Crown, CyberTokens.ReadableAccent(CyberTokens.Gold), filled: scrollRatio < 0.25f, zIndex: 328))
		{
			state.DungeonAutoFocusPending = false;
			state.DungeonMapScrollY = 0f;
		}
		y += 42f;

		if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, btnW, 34f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.2"), CyberIcon.Gem, cyan, filled: scrollRatio is >= 0.25f and <= 0.72f, zIndex: 328))
		{
			state.DungeonAutoFocusPending = false;
			state.DungeonMapScrollY = maxScroll * 0.48f;
		}
		y += 42f;

		if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, btnW, 34f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.3"), CyberIcon.Flag, accent, filled: scrollRatio > 0.72f, zIndex: 328))
		{
			state.DungeonAutoFocusPending = false;
			state.DungeonMapScrollY = maxScroll;
		}
		y += 42f;

		if (ds is { HasActiveRun: true })
		{
			if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, btnW, 34f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.false"), CyberIcon.Zap, accent, filled: false, zIndex: 328))
			{
				state.DungeonAutoFocusPending = true;
			}
			y += 46f;
		}

		// Divider
		ui.DrawBuffer.AddLine(new EgoVec2(dock.X + 14f, y), new EgoVec2(dock.Right - 14f, y), 1f, CyberTokens.SilverBorderDim, zIndex: 327);
		y += 14f;

		// Holographic Tactical Route Plotter Section
		ui.DrawBuffer.AddImage(new EgoRect(dock.X + 14f, y + 2f, 16f, 16f), CyberIcons.PackTextureId(CyberIcon.Pencil, accent), EgoColor.White, zIndex: 328);
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 36f, y, btnW - 24f, 20f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.true.2")), 13.2f, CyberTokens.TextPrimary, bold: true, zIndex: 328);
		y += 26f;
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 14f, y, btnW, 32f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.4")), 10.6f, CyberTokens.TextMuted, maxLines: 2, zIndex: 328);
		y += 38f;

		if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, btnW, 34f), state.DungeonAnnotationTool == 1 ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.5") : ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.6"), CyberIcon.Pencil, accent, filled: state.DungeonAnnotationTool == 1, zIndex: 328))
			state.DungeonAnnotationTool = state.DungeonAnnotationTool == 1 ? 0 : 1;
		y += 40f;

		float halfW = (btnW - 8f) * 0.5f;
		if (DrawTechPillButton(ui, new EgoRect(dock.X + 14f, y, halfW, 32f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.7"), CyberIcon.Eraser, cyan, filled: state.DungeonAnnotationTool == 2, zIndex: 328))
			state.DungeonAnnotationTool = state.DungeonAnnotationTool == 2 ? 0 : 2;

		if (DrawTechPillButton(ui, new EgoRect(dock.X + 22f + halfW, y, halfW, 32f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.left_altitude_and_plotter_dock.false.2"), CyberIcon.Trash2, CyberTokens.TextMuted, filled: false, zIndex: 328))
		{
			state.DungeonMapStrokes.Clear();
			state.DungeonAnnotationTool = 0;
		}
	}

	private static void RenderCompactPlotterBar(EgoUi ui, ExplorationEgoUiState state, EgoRect rect)
	{
		EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.Accent);
		if (DrawTechPillButton(ui, new EgoRect(rect.X, rect.Y, 42f, 34f), "", CyberIcon.Pencil, accent, filled: state.DungeonAnnotationTool == 1, zIndex: 335))
			state.DungeonAnnotationTool = state.DungeonAnnotationTool == 1 ? 0 : 1;
		if (DrawTechPillButton(ui, new EgoRect(rect.X + 48f, rect.Y, 42f, 34f), "", CyberIcon.Eraser, CyberTokens.SilverBorder, filled: state.DungeonAnnotationTool == 2, zIndex: 335))
			state.DungeonAnnotationTool = state.DungeonAnnotationTool == 2 ? 0 : 2;
		if (DrawTechPillButton(ui, new EgoRect(rect.X + 96f, rect.Y, 42f, 34f), "", CyberIcon.Trash2, CyberTokens.SilverBorder, filled: false, zIndex: 335))
		{
			state.DungeonMapStrokes.Clear();
			state.DungeonAnnotationTool = 0;
		}
	}

	// =========================================================================
	// 5. Right Dock: Chamfered "星轨信标雷达 & 远征态势" Panel
	// =========================================================================

	private static void RenderRightBeaconRadarDock(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		DungeonRunSnapshot? ds,
		EgoRect dock,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		DrawChamferPanel(ui, dock, CyberTokens.CyanRule.WithAlpha(0.45f), zIndex: 326);

		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		ui.DrawBuffer.AddImage(new EgoRect(dock.X + 14f, dock.Y + 14f, 18f, 18f), CyberIcons.PackTextureId(CyberIcon.Sparkles, gold), EgoColor.White, zIndex: 328);
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 38f, dock.Y + 13f, dock.Width - 52f, 20f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.true")), 14.0f, CyberTokens.TextPrimary, bold: true, zIndex: 328);
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 14f, dock.Y + 34f, dock.Width - 28f, 15f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock")), 10.2f, CyberTokens.TextMuted, zIndex: 328);

		ReadOnlySpan<(DungeonNodeKind Kind, string Title)> rows =
		[
			(DungeonNodeKind.NormalDuel, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows")),
			(DungeonNodeKind.EliteDuel, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.2")),
			(DungeonNodeKind.Merchant, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.3")),
			(DungeonNodeKind.Treasure, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.4")),
			(DungeonNodeKind.RestSite, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.5")),
			(DungeonNodeKind.MysteryEvent, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.6")),
			(DungeonNodeKind.BossDuel, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.rows.7")),
		];

		int hoveredKind = -1;
		float ry = dock.Y + 56f;
		const float rowH = 36f;
		float timeSec = (float)Godot.Time.GetTicksMsec() * 0.001f;

		for (int i = 0; i < rows.Length; i++)
		{
			(DungeonNodeKind kind, string title) = rows[i];
			var rowR = new EgoRect(dock.X + 12f, ry + i * rowH, dock.Width - 24f, rowH - 3f);
			bool hov = rowR.Contains(ui.Input.PointerPos);
			if (hov) hoveredKind = (int)kind;

			EgoColor rc = ResolveBeaconAccent(kind);
			if (hov)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = rowR,
					FillColor = rc.WithAlpha(0.16f),
					BorderColor = rc.WithAlpha(0.60f),
					BorderWidth = 1.1f,
					Radius = EgoCornerRadii.All(8f),
					ZIndex = 327,
				});
			}

			var iconCenter = new EgoVec2(rowR.X + 18f, rowR.Y + rowR.Height * 0.5f);
			float iconScale = kind == DungeonNodeKind.BossDuel ? 0.18f : 0.62f;
			DrawStarlightBeaconVector(ui, kind, iconCenter, iconScale, active: hov, dimmed: false, timeSec: timeSec, zIndex: 328);

			ui.DrawBuffer.AddText(new EgoRect(rowR.X + 40f, rowR.Y + 7f, rowR.Width - 88f, 20f), ui.TextArena.Alloc(title), 12.6f, hov ? rc : CyberTokens.TextPrimary, bold: hov, maxLines: 1, zIndex: 329);

			// Live count of this node type on the active star-chart
			int count = ds is { HasActiveRun: true } ? ds.Nodes.Count(n => n.Kind == kind) : 0;
			if (count > 0)
			{
				var cntPill = new EgoRect(rowR.Right - 42f, rowR.Y + 7f, 36f, 19f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = cntPill, FillColor = CyberTokens.RecessedTrackBg, Radius = EgoCornerRadii.All(5f), ZIndex = 328 });
				ui.DrawBuffer.AddText(cntPill, ui.TextArena.Alloc($"×{count}"), 10.2f, rc, bold: true, monospace: true, textAlign: EgoAlign.Center, zIndex: 329);
			}
		}
		state.DungeonHighlightKind = hoveredKind;

		float infoY = ry + rows.Length * rowH + 8f;
		ui.DrawBuffer.AddLine(new EgoVec2(dock.X + 14f, infoY), new EgoVec2(dock.Right - 14f, infoY), 1f, CyberTokens.SilverBorderDim, zIndex: 327);
		infoY += 12f;

		// Telemetry Box: Seed, Record & Recent Status
		string seedStr = ds is { HasActiveRun: true, SeedCode.Length: > 0 } ? ds.SeedCode : "STANDBY";
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 14f, infoY, dock.Width - 28f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.true.2", ("seed_str", seedStr))), 11.0f, CyberTokens.ReadableAccent(CyberTokens.CyanBright), bold: true, monospace: true, zIndex: 328);
		infoY += 20f;
		ui.DrawBuffer.AddText(new EgoRect(dock.X + 14f, infoY, dock.Width - 28f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.2", ("value", $"{ds?.BestFloorReached ?? 0:00}"), ("value2", ds?.TotalClears ?? 0))), 11.0f, CyberTokens.TextMuted, zIndex: 328);
		infoY += 22f;

		string latestLog = ds is { RunLog.Count: > 0 } ? ds.RunLog[0] : (ds?.LastStatusMessage ?? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.latest_log"));
		var logBox = new EgoRect(dock.X + 14f, infoY, dock.Width - 28f, MathF.Max(46f, dock.Bottom - infoY - (ds is { HasActiveRun: true } ? 56f : 16f)));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = logBox,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = CyberTokens.SilverBorderDim,
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(8f),
			ZIndex = 327,
		});
		ui.DrawBuffer.AddText(new EgoRect(logBox.X + 10f, logBox.Y + 8f, logBox.Width - 20f, logBox.Height - 16f), ui.TextArena.Alloc(latestLog), 10.8f, CyberTokens.TextMuted, maxLines: 4, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 328);

		if (ds is { HasActiveRun: true })
		{
			var abandonBtn = new EgoRect(dock.X + 14f, dock.Bottom - 44f, dock.Width - 28f, 32f);
			if (DrawTechPillButton(ui, abandonBtn, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.right_beacon_radar_dock.false"), CyberIcon.Flag, CyberTokens.ReadableAccent(CyberTokens.Danger), filled: false, zIndex: 329))
			{
				state.DungeonMapStrokes.Clear();
				cb.DungeonAbandonRun();
			}
		}
	}

	// =========================================================================
	// 6. Holographic Laser Route Plotter & Drag-to-Scroll Input
	// =========================================================================

	private static void RenderHolographicLaserPlotter(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoRect chartViewport,
		float chartX,
		float originY,
		float chartW,
		float maxScroll)
	{
		EgoColor laserGlow = CyberTokens.ReadableAccent(CyberTokens.Accent).WithAlpha(0.28f);
		EgoColor laserCore = CyberTokens.ReadableAccent(CyberTokens.Accent).WithAlpha(0.92f);

		for (int s = 0; s < state.DungeonMapStrokes.Count; s++)
		{
			List<EgoVec2> stroke = state.DungeonMapStrokes[s];
			for (int i = 0; i < stroke.Count - 1; i++)
			{
				var p0 = new EgoVec2(chartX + stroke[i].X * chartW, originY + stroke[i].Y);
				var p1 = new EgoVec2(chartX + stroke[i + 1].X * chartW, originY + stroke[i + 1].Y);
				ui.DrawBuffer.AddLine(p0, p1, 6.0f, laserGlow, zIndex: 316);
				ui.DrawBuffer.AddLine(p0, p1, 2.4f, laserCore, zIndex: 317);
			}
		}

		bool inside = chartViewport.Contains(ui.Input.PointerPos);
		if (state.DungeonAnnotationTool == 1)
		{
			if (inside && ui.Input.PointerPressed)
			{
				state.DungeonIsDrawingStroke = true;
				float nx = Math.Clamp((ui.Input.PointerPos.X - chartX) / MathF.Max(1f, chartW), 0.04f, 0.96f);
				float ly = ui.Input.PointerPos.Y - originY;
				state.DungeonMapStrokes.Add([new EgoVec2(nx, ly)]);
			}
			else if (state.DungeonIsDrawingStroke && ui.Input.PointerDown && inside && state.DungeonMapStrokes.Count > 0)
			{
				List<EgoVec2> cur = state.DungeonMapStrokes[^1];
				float nx = Math.Clamp((ui.Input.PointerPos.X - chartX) / MathF.Max(1f, chartW), 0.04f, 0.96f);
				float ly = ui.Input.PointerPos.Y - originY;
				EgoVec2 last = cur[^1];
				float dx = (nx - last.X) * chartW;
				float dy = ly - last.Y;
				if (dx * dx + dy * dy >= 36f)
					cur.Add(new EgoVec2(nx, ly));
			}
			if (!ui.Input.PointerDown)
				state.DungeonIsDrawingStroke = false;
		}
		else if (state.DungeonAnnotationTool == 2)
		{
			if (inside && ui.Input.PointerDown && state.DungeonMapStrokes.Count > 0)
			{
				float px = ui.Input.PointerPos.X;
				float py = ui.Input.PointerPos.Y;
				for (int s = state.DungeonMapStrokes.Count - 1; s >= 0; s--)
				{
					List<EgoVec2> st = state.DungeonMapStrokes[s];
					bool hit = false;
					for (int i = 0; i < st.Count; i++)
					{
						float sx = chartX + st[i].X * chartW;
						float sy = originY + st[i].Y;
						if ((sx - px) * (sx - px) + (sy - py) * (sy - py) <= 625f)
						{
							hit = true;
							break;
						}
					}
					if (hit)
						state.DungeonMapStrokes.RemoveAt(s);
				}
			}
		}
		else
		{
			if (inside && ui.Input.PointerPressed)
			{
				state.DungeonPanStartPointerY = ui.Input.PointerPos.Y;
				state.DungeonPanStartScrollY = state.DungeonMapScrollY;
				state.DungeonIsPanningMap = false;
			}
			else if (ui.Input.PointerDown && (inside || state.DungeonIsPanningMap))
			{
				float dy = ui.Input.PointerPos.Y - state.DungeonPanStartPointerY;
				if (MathF.Abs(dy) > 7f)
					state.DungeonIsPanningMap = true;
				if (state.DungeonIsPanningMap)
					state.DungeonMapScrollY = Math.Clamp(state.DungeonPanStartScrollY - dy, 0f, maxScroll);
			}
			else if (!ui.Input.PointerDown && !ui.Input.PointerReleased)
			{
				state.DungeonIsPanningMap = false;
			}
		}
	}

	// =========================================================================
	// 7. Pre-Run Astral Launch Gate
	// =========================================================================

	private static void RenderPreRunAstralLaunchGate(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot worldSnap,
		DungeonRunSnapshot? ds,
		EgoRect chartViewport,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float cardW = MathF.Min(510f, chartViewport.Width - 64f);
		const float cardH = 336f;
		var gate = new EgoRect(
			chartViewport.X + (chartViewport.Width - cardW) * 0.5f,
			chartViewport.Y + MathF.Max(40f, (chartViewport.Height - cardH) * 0.44f),
			cardW,
			cardH);

		EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.Accent);
		EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		DrawChamferPanel(ui, gate, accent, zIndex: 322);

		string title = ds switch
		{
			{ IsCompleted: true } => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.title"),
			{ IsFailed: true } => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.title.2"),
			_ => ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.title.3"),
		};
		ui.DrawBuffer.AddText(new EgoRect(gate.X + 24f, gate.Y + 28f, gate.Width - 48f, 30f), ui.TextArena.Alloc(title), 21f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, zIndex: 323);

		string summary = ds is { LastStatusMessage.Length: > 0 }
			? ds.LastStatusMessage
			: ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.summary");
		ui.DrawBuffer.AddText(new EgoRect(gate.X + 28f, gate.Y + 70f, gate.Width - 56f, 68f), ui.TextArena.Alloc(summary), 12.6f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 3, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 323);

		var statStrip = new EgoRect(gate.X + 28f, gate.Y + 150f, gate.Width - 56f, 60f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = statStrip,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = CyberTokens.SilverBorderDim,
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 323,
		});
		ui.DrawBuffer.AddText(new EgoRect(statStrip.X + 12f, statStrip.Y + 9f, statStrip.Width - 24f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.true", ("active_deck_name", worldSnap.ActiveDeckName))), 12.8f, cyan, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 324);
		ui.DrawBuffer.AddText(new EgoRect(statStrip.X + 12f, statStrip.Y + 32f, statStrip.Width - 24f, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate", ("value", ds?.TotalRunsStarted ?? 0), ("value2", $"{ds?.BestFloorReached ?? 0:00}"), ("value3", ds?.TotalClears ?? 0))), 11.4f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 1, zIndex: 324);

		var startBtn = new EgoRect(gate.X + (gate.Width - 270f) * 0.5f, gate.Bottom - 78f, 270f, 48f);
		if (DrawTechPillButton(ui, startBtn, ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.pre_run_astral_launch_gate.true.2"), CyberIcon.Zap, accent, filled: true, zIndex: 325))
		{
			state.DungeonMapStrokes.Clear();
			state.DungeonAutoFocusPending = true;
			cb.DungeonStartRun();
		}
	}

	// =========================================================================
	// 8. Theme-Unified Full-Stage Sub-Views (Caravan Kiosk / Tuning Pod / Relic Matrix / Rift / Deck)
	// =========================================================================

	private static void RenderPendingEventStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect bodyRect,
		float safeL,
		float safeR,
		float safeB,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float innerW = MathF.Min(1180f, bodyRect.Width - safeL - safeR - 40f);
		var stage = new EgoRect(
			safeL + (bodyRect.Width - safeL - safeR - innerW) * 0.5f,
			bodyRect.Y + 18f,
			innerW,
			MathF.Max(320f, bodyRect.Height - safeB - 36f));

		switch (ds.PendingEventKind)
		{
			case "merchant":
				RenderCaravanMerchantStage(ui, state, ds, stage, in cb);
				break;
			case "rest":
				RenderDuelDiskTuningStage(ui, state, ds, stage, in cb);
				break;
			case "treasure":
				RenderResonanceCoreVaultStage(ui, ds, stage, in cb);
				break;
			case "mystery":
				RenderDimensionalRiftStage(ui, ds, stage, in cb);
				break;
		}
	}

	private static void RenderCaravanMerchantStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect stage,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		EgoColor accent = CyberTokens.ReadableAccent(CyberTokens.Accent);
		DrawChamferPanel(ui, stage, gold.WithAlpha(0.65f), zIndex: 315);

		ui.DrawBuffer.AddImage(new EgoRect(stage.X + 24f, stage.Y + 18f, 26f, 26f), CyberIcons.PackTextureId(CyberIcon.Store, gold), EgoColor.White, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 16f, stage.Width - 340f, 24f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.true", ("current_floor", $"{ds.CurrentFloor:00}"))), 19f, CyberTokens.TextPrimary, bold: true, maxLines: 1, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 42f, stage.Width - 340f, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage")), 12.2f, CyberTokens.TextMuted, maxLines: 1, zIndex: 317);

		if (DrawTechPillButton(ui, new EgoRect(stage.Right - 284f, stage.Y + 18f, 122f, 36f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.false"), CyberIcon.Compass, CyberTokens.SilverBorder, filled: false, zIndex: 318))
			state.DungeonMapViewOverride = true;

		if (DrawTechPillButton(ui, new EgoRect(stage.Right - 150f, stage.Y + 18f, 128f, 36f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.true.2"), CyberIcon.ChevronRight, accent, filled: true, zIndex: 318))
		{
			state.DungeonMerchantPurgeOpen = false;
			cb.DungeonMerchantLeave?.Invoke();
		}

		if (state.DungeonMerchantPurgeOpen)
		{
			Action<int>? merchantPurge = cb.DungeonMerchantPurgeCard;
			RenderPurgeCardGridSection(
				ui, state, ds,
				new EgoRect(stage.X + 24f, stage.Y + 76f, stage.Width - 48f, stage.Height - 96f),
				ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.2", ("merchant_purge_cost", ds.MerchantPurgeCost)),
				onCancel: () => state.DungeonMerchantPurgeOpen = false,
				onPickCard: code =>
				{
					state.DungeonMerchantPurgeOpen = false;
					merchantPurge?.Invoke(code);
				});
			return;
		}

		IReadOnlyList<DungeonMerchantCardOffer> cardOffers = ds.PendingMerchantCards ?? [];
		float cardsY = stage.Y + 78f;
		float cardsH = MathF.Min(272f, stage.Height * 0.52f);
		float cardSlotW = (stage.Width - 48f - 36f) / 4f;

		for (int i = 0; i < cardOffers.Count && i < 4; i++)
		{
			DungeonMerchantCardOffer offer = cardOffers[i];
			var slotR = new EgoRect(stage.X + 24f + i * (cardSlotW + 12f), cardsY, cardSlotW, cardsH);
			EgoColor rim = offer.Sold ? CyberTokens.SilverBorderDim : (offer.IsOnSale ? gold : CyberTokens.CyanRule);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = slotR,
				FillColor = CyberTokens.BgSettingCard,
				BorderColor = rim,
				BorderWidth = offer.IsOnSale && !offer.Sold ? 1.8f : 1.1f,
				Radius = EgoCornerRadii.All(12f),
				ZIndex = 316,
			});

			float artH = MathF.Min(cardsH - 82f, (cardSlotW - 36f) / CyberProceduralCardRenderer.StandardAspect);
			float artW = artH * CyberProceduralCardRenderer.StandardAspect;
			var cardRect = new EgoRect(slotR.X + (slotR.Width - artW) * 0.5f, slotR.Y + 12f, artW, artH);
			ulong artTex = cb.ResolveCardArtTextureId?.Invoke(offer.CardCode, offer.CardType, offer.Attribute) ?? 0UL;
			DrawProceduralCardFrameDirect(ui, cardRect, offer.CardName, offer.CardType, offer.Attribute, offer.Attack, offer.Defense, artTex, zIndex: 318);

			if (offer.IsOnSale && !offer.Sold)
			{
				var saleTag = new EgoRect(slotR.Right - 68f, slotR.Y + 8f, 60f, 20f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = saleTag, FillColor = CyberTokens.ReadableAccent(CyberTokens.Danger), Radius = EgoCornerRadii.All(5f), ZIndex = 322 });
				ui.DrawBuffer.AddText(saleTag, ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.true.3")), 10.0f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: 323);
			}

			ui.DrawBuffer.AddText(new EgoRect(slotR.X + 8f, cardRect.Bottom + 6f, slotR.Width - 16f, 18f), ui.TextArena.Alloc(offer.CardName), 12.0f, offer.Sold ? CyberTokens.TextDim : CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 319);

			var buyBtn = new EgoRect(slotR.X + 14f, slotR.Bottom - 38f, slotR.Width - 28f, 30f);
			bool canAfford = !offer.Sold && ds.WalletCoins >= offer.PriceDp;
			if (DrawTechPillButton(ui, buyBtn, offer.Sold ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.3") : ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.4", ("price_dp", offer.PriceDp)), CyberIcon.Coins, gold, filled: canAfford, enabled: canAfford, zIndex: 320))
			{
				cb.DungeonMerchantBuyCard?.Invoke(offer.OfferIndex);
			}
		}

		float botY = cardsY + cardsH + 16f;
		float botH = MathF.Max(118f, stage.Bottom - botY - 20f);
		float botColW = (stage.Width - 48f - 24f) / 3f;
		IReadOnlyList<DungeonMerchantRelicOffer> relOffers = ds.PendingMerchantRelics ?? [];

		for (int i = 0; i < 2; i++)
		{
			var box = new EgoRect(stage.X + 24f + i * (botColW + 12f), botY, botColW, botH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = box, FillColor = CyberTokens.BgSettingCard, BorderColor = CyberTokens.SilverBorderDim, BorderWidth = 1.1f, Radius = EgoCornerRadii.All(12f), ZIndex = 316 });

			if (i < relOffers.Count)
			{
				DungeonMerchantRelicOffer ro = relOffers[i];
				EgoColor rc = CyberTokens.ReadableAccent(EgoColor.FromHex(ro.Relic.AccentHex));
				CyberIcon rIcon = CyberIcons.ResolveByKey(ro.Relic.IconKey, CyberIcon.Gem);
				var medal = new EgoRect(box.X + 16f, box.Y + 16f, 42f, 42f);
				ui.DrawBuffer.AddOrbitalRing(medal, EgoOrbitalRingMode.SolidCircle, rc.WithAlpha(0.18f), EgoColor.Transparent, rc, 0.48f, 1.6f, zIndex: 317);
				ui.DrawBuffer.AddImage(new EgoRect(medal.X + 10f, medal.Y + 10f, 22f, 22f), CyberIcons.PackTextureId(rIcon, rc), EgoColor.White, zIndex: 318);

				ui.DrawBuffer.AddText(new EgoRect(medal.Right + 12f, box.Y + 14f, box.Right - medal.Right - 24f, 20f), ui.TextArena.Alloc($"{ro.Relic.Name} [{ro.Relic.ShortTag}]"), 13.4f, rc, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 318);
				ui.DrawBuffer.AddText(new EgoRect(medal.Right + 12f, box.Y + 36f, box.Right - medal.Right - 24f, 34f), ui.TextArena.Alloc(ro.Relic.Description), 11.2f, CyberTokens.TextMuted, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 318);

				bool afford = !ro.Sold && ds.WalletCoins >= ro.PriceDp;
				if (DrawTechPillButton(ui, new EgoRect(box.X + 16f, box.Bottom - 38f, box.Width - 32f, 28f), ro.Sold ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.5") : ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.6", ("price_dp", ro.PriceDp)), CyberIcon.Gem, rc, filled: afford, enabled: afford, zIndex: 320))
					cb.DungeonMerchantBuyRelic?.Invoke(ro.RelicId);
			}
			else
			{
				ui.DrawBuffer.AddText(box, ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.7")), 12.2f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, zIndex: 318);
			}
		}

		var purgeBox = new EgoRect(stage.X + 24f + 2 * (botColW + 12f), botY, botColW, botH);
		EgoColor pCol = CyberTokens.ReadableAccent(EgoColor.FromHex("#EC4899"));
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = purgeBox, FillColor = CyberTokens.BgSettingCard, BorderColor = pCol.WithAlpha(0.55f), BorderWidth = 1.2f, Radius = EgoCornerRadii.All(12f), ZIndex = 316 });
		ui.DrawBuffer.AddImage(new EgoRect(purgeBox.X + 18f, purgeBox.Y + 18f, 28f, 28f), CyberIcons.PackTextureId(CyberIcon.Settings, pCol), EgoColor.White, zIndex: 318);
		ui.DrawBuffer.AddText(new EgoRect(purgeBox.X + 56f, purgeBox.Y + 14f, purgeBox.Width - 70f, 20f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.true.4")), 13.8f, pCol, bold: true, zIndex: 318);
		ui.DrawBuffer.AddText(new EgoRect(purgeBox.X + 56f, purgeBox.Y + 36f, purgeBox.Width - 70f, 34f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.8", ("main_deck_count", ds.MainDeckCount))), 11.2f, CyberTokens.TextMuted, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 318);

		bool canPurge = !ds.MerchantPurgeUsed && ds.WalletCoins >= ds.MerchantPurgeCost && ds.MainDeckCount > RoguelikeDungeonService.MinRunMainDeckSize;
		if (DrawTechPillButton(ui, new EgoRect(purgeBox.X + 16f, purgeBox.Bottom - 38f, purgeBox.Width - 32f, 28f), ds.MerchantPurgeUsed ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.9") : ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.caravan_merchant_stage.10", ("merchant_purge_cost", ds.MerchantPurgeCost)), CyberIcon.Trash2, pCol, filled: canPurge, enabled: canPurge, zIndex: 320))
		{
			state.DungeonPurgeGridScrollY = 0f;
			state.DungeonMerchantPurgeOpen = true;
		}
	}

	private static void RenderDuelDiskTuningStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect stage,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor mint = CyberTokens.ReadableAccent(EgoColor.FromHex("#10B981"));
		EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		DrawChamferPanel(ui, stage, mint.WithAlpha(0.65f), zIndex: 315);

		ui.DrawBuffer.AddImage(new EgoRect(stage.X + 24f, stage.Y + 18f, 26f, 26f), CyberIcons.PackTextureId(CyberIcon.RefreshCw, mint), EgoColor.White, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 16f, stage.Width - 240f, 24f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.true", ("current_floor", $"{ds.CurrentFloor:00}"))), 19f, CyberTokens.TextPrimary, bold: true, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 42f, stage.Width - 240f, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage")), 12.2f, CyberTokens.TextMuted, zIndex: 317);

		if (DrawTechPillButton(ui, new EgoRect(stage.Right - 154f, stage.Y + 18f, 130f, 36f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.false"), CyberIcon.Compass, CyberTokens.SilverBorder, filled: false, zIndex: 318))
			state.DungeonMapViewOverride = true;

		if (state.DungeonCampfirePurgeOpen)
		{
			Action<int> restPurge = cb.DungeonRestPurgeCard;
			RenderPurgeCardGridSection(
				ui, state, ds,
				new EgoRect(stage.X + 24f, stage.Y + 76f, stage.Width - 48f, stage.Height - 96f),
				ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.2"),
				onCancel: () => state.DungeonCampfirePurgeOpen = false,
				onPickCard: code =>
				{
					state.DungeonCampfirePurgeOpen = false;
					restPurge(code);
				});
			return;
		}

		float cardW = MathF.Min(388f, (stage.Width - 96f) * 0.5f);
		const float cardH = 258f;
		float cy = stage.Y + MathF.Max(92f, (stage.Height - cardH) * 0.52f);
		float startX = stage.X + (stage.Width - (cardW * 2f + 32f)) * 0.5f;
		int healVal = ds.RestHealAmount;

		DrawTuningProtocolCard(
			ui, new EgoRect(startX, cy, cardW, cardH),
			CyberIcon.Shield, mint,
			ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.true.2"),
			ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.true.3", ("heal_val", healVal), ("current_lp", ds.CurrentLp), ("max_lp", ds.MaxLp)),
			ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.true.4"),
			enabled: true,
			onClick: cb.DungeonRestHeal);

		bool canPurge = ds.MainDeckCount > RoguelikeDungeonService.MinRunMainDeckSize;
		DrawTuningProtocolCard(
			ui, new EgoRect(startX + cardW + 32f, cy, cardW, cardH),
			CyberIcon.Layers, cyan,
			ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.3"),
			ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.4", ("main_deck_count", ds.MainDeckCount)),
			canPurge ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.5") : ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.duel_disk_tuning_stage.6", ("min_run_main_deck_size", RoguelikeDungeonService.MinRunMainDeckSize)),
			enabled: canPurge,
			onClick: () =>
			{
				state.DungeonPurgeGridScrollY = 0f;
				state.DungeonCampfirePurgeOpen = true;
			});
	}

	private static void DrawTuningProtocolCard(
		EgoUi ui,
		EgoRect box,
		CyberIcon icon,
		EgoColor accent,
		string title,
		string desc,
		string cta,
		bool enabled,
		Action onClick)
	{
		bool hov = enabled && box.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = hov ? CyberTokens.BgSettingCardHover : CyberTokens.BgSettingCard,
			BorderColor = hov ? accent : accent.WithAlpha(0.55f),
			BorderWidth = hov ? 2.0f : 1.3f,
			Chamfer = new EgoCornerRadii(16f, 6f, 16f, 6f),
			ZIndex = 317,
		});

		var crest = new EgoRect(box.X + (box.Width - 58f) * 0.5f, box.Y + 24f, 58f, 58f);
		ui.DrawBuffer.AddOrbitalRing(crest, EgoOrbitalRingMode.SolidCircle, accent.WithAlpha(0.16f), EgoColor.Transparent, accent, 0.48f, 2f, zIndex: 318);
		ui.DrawBuffer.AddImage(new EgoRect(crest.X + 15f, crest.Y + 15f, 28f, 28f), CyberIcons.PackTextureId(icon, accent), EgoColor.White, zIndex: 319);

		ui.DrawBuffer.AddText(new EgoRect(box.X + 20f, box.Y + 96f, box.Width - 40f, 24f), ui.TextArena.Alloc(title), 17.5f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, zIndex: 319);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 24f, box.Y + 126f, box.Width - 48f, 54f), ui.TextArena.Alloc(desc), 12.2f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 3, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 319);

		if (DrawTechPillButton(ui, new EgoRect(box.X + 28f, box.Bottom - 54f, box.Width - 56f, 38f), cta, icon, accent, filled: enabled, enabled: enabled, zIndex: 320))
			onClick();
	}

	private static void RenderResonanceCoreVaultStage(
		EgoUi ui,
		DungeonRunSnapshot ds,
		EgoRect stage,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);
		DrawChamferPanel(ui, stage, gold.WithAlpha(0.65f), zIndex: 315);

		ui.DrawBuffer.AddImage(new EgoRect(stage.X + 24f, stage.Y + 18f, 26f, 26f), CyberIcons.PackTextureId(CyberIcon.Gem, gold), EgoColor.White, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 16f, stage.Width - 100f, 24f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.resonance_core_vault_stage.true", ("current_floor", $"{ds.CurrentFloor:00}"))), 19f, CyberTokens.TextPrimary, bold: true, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(stage.X + 58f, stage.Y + 42f, stage.Width - 100f, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.resonance_core_vault_stage")), 12.2f, CyberTokens.TextMuted, zIndex: 317);

		IReadOnlyList<DungeonRelicDef> choices = ds.PendingRelicChoices;
		int count = Math.Max(1, choices.Count);
		float cardW = MathF.Min(324f, (stage.Width - 80f - (count - 1) * 20f) / count);
		const float cardH = 274f;
		float totalW = count * cardW + (count - 1) * 20f;
		float sx = stage.X + (stage.Width - totalW) * 0.5f;
		float cy = stage.Y + MathF.Max(88f, (stage.Height - cardH) * 0.50f);

		for (int i = 0; i < choices.Count; i++)
		{
			DungeonRelicDef rel = choices[i];
			EgoColor rc = CyberTokens.ReadableAccent(EgoColor.FromHex(rel.AccentHex));
			CyberIcon icon = CyberIcons.ResolveByKey(rel.IconKey, CyberIcon.Gem);
			var box = new EgoRect(sx + i * (cardW + 20f), cy, cardW, cardH);
			bool hov = box.Contains(ui.Input.PointerPos);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = box,
				FillColor = hov ? CyberTokens.BgSettingCardHover : CyberTokens.BgSettingCard,
				BorderColor = hov ? rc : rc.WithAlpha(0.60f),
				BorderWidth = hov ? 2.1f : 1.3f,
				Chamfer = new EgoCornerRadii(16f, 6f, 16f, 6f),
				ZIndex = 317,
			});

			var medal = new EgoRect(box.X + (box.Width - 66f) * 0.5f, box.Y + 24f, 66f, 66f);
			ui.DrawBuffer.AddOrbitalRing(medal, EgoOrbitalRingMode.SolidCircle, rc.WithAlpha(0.18f), EgoColor.Transparent, rc, 0.48f, 2f, zIndex: 318);
			ui.DrawBuffer.AddImage(new EgoRect(medal.X + 17f, medal.Y + 17f, 32f, 32f), CyberIcons.PackTextureId(icon, rc), EgoColor.White, zIndex: 319);

			ui.DrawBuffer.AddText(new EgoRect(box.X + 16f, box.Y + 102f, box.Width - 32f, 24f), ui.TextArena.Alloc(rel.Name), 17.0f, CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, zIndex: 319);
			ui.DrawBuffer.AddText(new EgoRect(box.X + 16f, box.Y + 128f, box.Width - 32f, 18f), ui.TextArena.Alloc(rel.ShortTag), 12.0f, rc, bold: true, textAlign: EgoAlign.Center, zIndex: 319);
			ui.DrawBuffer.AddText(new EgoRect(box.X + 20f, box.Y + 152f, box.Width - 40f, 52f), ui.TextArena.Alloc(rel.Description), 12.0f, CyberTokens.TextMuted, textAlign: EgoAlign.Center, maxLines: 3, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 319);

			if (DrawTechPillButton(ui, new EgoRect(box.X + 24f, box.Bottom - 52f, box.Width - 48f, 36f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.resonance_core_vault_stage.true.2"), icon, rc, filled: true, zIndex: 321))
				cb.DungeonPickRelic(rel.Id);
		}
	}

	private static void RenderDimensionalRiftStage(
		EgoUi ui,
		DungeonRunSnapshot ds,
		EgoRect stage,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		DungeonMysteryDef? mys = ds.PendingMystery;
		if (mys is null) return;

		EgoColor violet = CyberTokens.ReadableAccent(CyberTokens.Violet);
		DrawChamferPanel(ui, stage, violet.WithAlpha(0.65f), zIndex: 315);

		float contentW = MathF.Min(780f, stage.Width - 64f);
		float cx = stage.X + (stage.Width - contentW) * 0.5f;
		float y = stage.Y + 32f;

		ui.DrawBuffer.AddImage(new EgoRect(cx, y, 26f, 26f), CyberIcons.PackTextureId(CyberIcon.Sparkles, violet), EgoColor.White, zIndex: 317);
		ui.DrawBuffer.AddText(new EgoRect(cx + 36f, y, contentW - 36f, 28f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.dimensional_rift_stage.true", ("title", mys.Title))), 20f, CyberTokens.TextPrimary, bold: true, zIndex: 317);
		y += 44f;

		var storyBox = new EgoRect(cx, y, contentW, 96f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = storyBox,
			FillColor = CyberTokens.BgInputDark,
			BorderColor = violet.WithAlpha(0.45f),
			BorderWidth = 1.2f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 316,
		});
		ui.DrawBuffer.AddText(new EgoRect(storyBox.X + 20f, storyBox.Y + 16f, storyBox.Width - 40f, 64f), ui.TextArena.Alloc(mys.Body), 13.4f, CyberTokens.TextPrimary, maxLines: 3, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 317);
		y = storyBox.Bottom + 24f;

		Action<string> chooseMystery = cb.DungeonMysteryChoice;
		DrawRiftChoiceRow(ui, new EgoRect(cx, y, contentW, 52f), mys.OptionALabel, CyberTokens.ReadableAccent(CyberTokens.Gold), () => chooseMystery("option_a"));
		y += 64f;
		DrawRiftChoiceRow(ui, new EgoRect(cx, y, contentW, 52f), mys.OptionBLabel, CyberTokens.ReadableAccent(CyberTokens.CyanBright), () => chooseMystery("option_b"));
		if (!string.IsNullOrWhiteSpace(mys.OptionCLabel))
		{
			y += 64f;
			DrawRiftChoiceRow(ui, new EgoRect(cx, y, contentW, 52f), mys.OptionCLabel, CyberTokens.ReadableAccent(EgoColor.FromHex("#10B981")), () => chooseMystery("option_c"));
		}
	}

	private static void DrawRiftChoiceRow(EgoUi ui, EgoRect rect, string label, EgoColor accent, Action onClick)
	{
		bool hov = rect.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov ? accent.WithAlpha(0.18f) : CyberTokens.BgSettingCard,
			BorderColor = hov ? accent : accent.WithAlpha(0.55f),
			BorderWidth = hov ? 1.9f : 1.2f,
			Chamfer = new EgoCornerRadii(10f, 4f, 10f, 4f),
			ZIndex = 318,
		});
		ui.DrawBuffer.AddImage(new EgoRect(rect.X + 16f, rect.Y + 16f, 20f, 20f), CyberIcons.PackTextureId(CyberIcon.ChevronRight, accent), EgoColor.White, zIndex: 319);
		ui.DrawBuffer.AddText(new EgoRect(rect.X + 44f, rect.Y + 14f, rect.Width - 60f, 24f), ui.TextArena.Alloc(label), 13.8f, CyberTokens.TextPrimary, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 319);
		if (hov && ui.TryConsumePointerRelease(true))
			onClick();
	}

	// =========================================================================
	// 9. Expedition Deck Grid & Card Purge Grid
	// =========================================================================

	private static void RenderExpeditionDeckViewerStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect bodyRect,
		float safeL,
		float safeR,
		float safeB,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float innerW = MathF.Min(1220f, bodyRect.Width - safeL - safeR - 36f);
		var box = new EgoRect(
			safeL + (bodyRect.Width - safeL - safeR - innerW) * 0.5f,
			bodyRect.Y + 16f,
			innerW,
			MathF.Max(300f, bodyRect.Height - safeB - 32f));

		EgoColor cyan = CyberTokens.ReadableAccent(CyberTokens.CyanBright);
		DrawChamferPanel(ui, box, cyan.WithAlpha(0.65f), zIndex: 315);

		string hdr = ViewText.Format("ui.exploration.exploration_dungeon_map_stage_view.expedition_deck_viewer_stage.hdr", ("source_deck_name", ds.SourceDeckName), ("main_deck_count", ds.MainDeckCount), ("extra_deck_count", ds.ExtraDeckCount));
		ui.DrawBuffer.AddText(new EgoRect(box.X + 24f, box.Y + 16f, box.Width - 200f, 26f), ui.TextArena.Alloc(hdr), 18.0f, CyberTokens.TextPrimary, bold: true, zIndex: 317);

		if (DrawTechPillButton(ui, new EgoRect(box.Right - 152f, box.Y + 14f, 130f, 34f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.expedition_deck_viewer_stage.true"), CyberIcon.Compass, CyberTokens.ReadableAccent(CyberTokens.Accent), filled: true, zIndex: 318))
		{
			state.DungeonDeckViewerOpen = false;
			return;
		}

		IReadOnlyList<DungeonDeckCardSummary> cards = ds.AllRunDeckCards is { Count: > 0 } ? ds.AllRunDeckCards : ds.PurgeableDeckCards;
		RenderCardSummaryScrollGrid(ui, cards, new EgoRect(box.X + 20f, box.Y + 58f, box.Width - 40f, box.Height - 74f), ref state.DungeonDeckViewerScrollY, cb.ResolveCardArtTextureId, onPickCard: null);
	}

	private static void RenderPurgeCardGridSection(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect area,
		string promptTitle,
		Action onCancel,
		Action<int> onPickCard)
	{
		ui.DrawBuffer.AddText(new EgoRect(area.X, area.Y, area.Width - 140f, 24f), ui.TextArena.Alloc(promptTitle), 14.2f, CyberTokens.ReadableAccent(CyberTokens.Gold), bold: true, zIndex: 318);
		if (DrawTechPillButton(ui, new EgoRect(area.Right - 118f, area.Y - 4f, 118f, 32f), ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.purge_card_grid_section.false"), CyberIcon.ArrowLeft, CyberTokens.SilverBorder, filled: false, zIndex: 319))
		{
			onCancel();
			return;
		}

		var gridArea = new EgoRect(area.X, area.Y + 34f, area.Width, MathF.Max(160f, area.Height - 38f));
		RenderCardSummaryScrollGrid(ui, ds.PurgeableDeckCards, gridArea, ref state.DungeonPurgeGridScrollY, null, onPickCard);
	}

	private static void RenderCardSummaryScrollGrid(
		EgoUi ui,
		IReadOnlyList<DungeonDeckCardSummary> cards,
		EgoRect area,
		ref float scrollY,
		Func<int, int, int, ulong>? artResolver,
		Action<int>? onPickCard)
	{
		bool selectable = onPickCard is not null;
		int cols = Math.Clamp((int)(area.Width / 146f), 3, 7);
		float gap = 12f;
		float cellW = (area.Width - (cols - 1) * gap) / cols;
		const float cellH = 194f;
		int rows = (cards.Count + cols - 1) / cols;
		float maxScroll = MathF.Max(0f, rows * (cellH + gap) - area.Height);
		if (area.Contains(ui.Input.PointerPos) && MathF.Abs(ui.Input.ScrollDelta.Y) > 0.001f)
			scrollY = Math.Clamp(scrollY - ui.Input.ScrollDelta.Y * 46f, 0f, maxScroll);
		scrollY = Math.Clamp(scrollY, 0f, maxScroll);

		EgoColor danger = CyberTokens.ReadableAccent(CyberTokens.Danger);
		EgoColor gold = CyberTokens.ReadableAccent(CyberTokens.Gold);

		ui.DrawBuffer.PushClip(area);
		for (int i = 0; i < cards.Count; i++)
		{
			DungeonDeckCardSummary c = cards[i];
			int r = i / cols;
			int col = i % cols;
			var cell = new EgoRect(area.X + col * (cellW + gap), area.Y + r * (cellH + gap) - scrollY, cellW, cellH);
			if (cell.Bottom < area.Y || cell.Y > area.Bottom)
				continue;

			bool hov = selectable && area.Contains(ui.Input.PointerPos) && cell.Contains(ui.Input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cell,
				FillColor = hov ? danger.WithAlpha(0.14f) : CyberTokens.BgSettingCard,
				BorderColor = hov ? danger : (c.IsExtra ? CyberTokens.ReadableAccent(CyberTokens.Violet).WithAlpha(0.55f) : CyberTokens.SilverBorderDim),
				BorderWidth = hov ? 2.0f : 1.1f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = 318,
			});

			float artH = 138f;
			float artW = artH * CyberProceduralCardRenderer.StandardAspect;
			var cardRect = new EgoRect(cell.X + (cell.Width - artW) * 0.5f, cell.Y + 10f, artW, artH);
			ulong artTex = artResolver?.Invoke(c.CardCode, c.CardType, c.Attribute) ?? 0UL;
			DrawProceduralCardFrameDirect(ui, cardRect, c.CardName, c.CardType, c.Attribute, c.Attack, c.Defense, artTex, zIndex: 319);

			var qtyBadge = new EgoRect(cell.Right - 34f, cell.Y + 8f, 26f, 20f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = qtyBadge, FillColor = CyberTokens.BgHeaderBar.WithAlpha(0.94f), BorderColor = gold, BorderWidth = 1f, Radius = EgoCornerRadii.All(5f), ZIndex = 322 });
			ui.DrawBuffer.AddText(qtyBadge, ui.TextArena.Alloc($"×{c.Quantity}"), 10.6f, gold, bold: true, textAlign: EgoAlign.Center, zIndex: 323);

			string btmTxt = hov ? ViewText.Get("ui.exploration.exploration_dungeon_map_stage_view.card_summary_scroll_grid.btm_txt") : c.CardName;
			ui.DrawBuffer.AddText(new EgoRect(cell.X + 6f, cardRect.Bottom + 8f, cell.Width - 12f, 28f), ui.TextArena.Alloc(btmTxt), 11.2f, hov ? danger : CyberTokens.TextPrimary, bold: true, textAlign: EgoAlign.Center, maxLines: 2, textOverflow: EgoTextOverflow.Ellipsis, zIndex: 320);

			if (hov && ui.TryConsumePointerRelease(true))
				onPickCard!(c.CardCode);
		}
		ui.DrawBuffer.PopClip();
	}

	private static void DrawProceduralCardFrameDirect(
		EgoUi ui,
		EgoRect rect,
		string name,
		int cardType,
		int attribute,
		int atk,
		int def,
		ulong artTex,
		int zIndex)
	{
		CyberProceduralCardRenderer.CardFramePalette pal = CyberProceduralCardRenderer.ResolveFramePalette(cardType);
		(string attrGlyph, EgoColor attrBg, EgoColor attrRim) = CyberTokens.ResolveAttributeVisual(cardType, attribute);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = pal.BodyTop,
			GradientEndColor = pal.BodyBot,
			GradientAngleDeg = 90f,
			BorderColor = pal.TrimBright,
			BorderWidth = 1.5f,
			Radius = EgoCornerRadii.All(5f),
			ZIndex = zIndex,
		});

		var nameBar = new EgoRect(rect.X + 4f, rect.Y + 4f, rect.Width - 8f, 15f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = nameBar, FillColor = pal.NameplateBg, Radius = EgoCornerRadii.All(3f), ZIndex = zIndex + 1 });
		ui.DrawBuffer.AddText(new EgoRect(nameBar.X + 3f, nameBar.Y + 1f, nameBar.Width - 16f, 13f), ui.TextArena.Alloc(name), 8.2f, pal.NameplateText, bold: true, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: zIndex + 2);

		var attrOrb = new EgoRect(nameBar.Right - 13f, nameBar.Y + 1.5f, 11f, 11f);
		ui.DrawBuffer.AddOrbitalRing(attrOrb, EgoOrbitalRingMode.SolidCircle, attrBg, EgoColor.Transparent, attrRim, 0.48f, 1f, zIndex: zIndex + 2);
		ui.DrawBuffer.AddText(attrOrb, ui.TextArena.Alloc(attrGlyph), 6.8f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: zIndex + 3);

		var artRect = new EgoRect(rect.X + 7f, nameBar.Bottom + 4f, rect.Width - 14f, rect.Width - 14f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = artRect, FillColor = EgoColor.FromHex("#121A26"), BorderColor = pal.AccentRule, BorderWidth = 1f, Radius = EgoCornerRadii.All(3f), ZIndex = zIndex + 1 });
		if (artTex != 0UL)
		{
			ui.DrawBuffer.AddImage(artRect, artTex, EgoColor.White, EgoCornerRadii.All(2f), zIndex: zIndex + 2);
		}
		else
		{
			ui.DrawBuffer.AddOrbitalRing(
				new EgoRect(artRect.X + artRect.Width * 0.22f, artRect.Y + artRect.Height * 0.22f, artRect.Width * 0.56f, artRect.Height * 0.56f),
				EgoOrbitalRingMode.OrbitalDashed,
				pal.AccentRule.WithAlpha(0.75f), EgoColor.Transparent, EgoColor.Transparent, 0.46f, 1.8f, zIndex: zIndex + 2);
		}

		var descRect = new EgoRect(rect.X + 4f, artRect.Bottom + 4f, rect.Width - 8f, MathF.Max(16f, rect.Bottom - artRect.Bottom - 8f));
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = descRect, FillColor = EgoColor.FromRgba(244, 239, 228, 226), Radius = EgoCornerRadii.All(3f), ZIndex = zIndex + 1 });
		if ((cardType & 0x1) != 0)
		{
			ui.DrawBuffer.AddText(new EgoRect(descRect.X + 3f, descRect.Bottom - 12f, descRect.Width - 6f, 11f), ui.TextArena.Alloc($"ATK {atk}"), 7.2f, EgoColor.FromHex("#1E293B"), bold: true, monospace: true, textAlign: EgoAlign.End, maxLines: 1, zIndex: zIndex + 2);
		}
	}

	// =========================================================================
	// 10. Chamfered Starlight Panel & Tech Pill Helpers
	// =========================================================================

	private static void DrawChamferPanel(EgoUi ui, EgoRect rect, EgoColor border, int zIndex)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = CyberTokens.BgModalTop.WithAlpha(0.94f),
			GradientEndColor = CyberTokens.BgModalBot.WithAlpha(0.96f),
			GradientAngleDeg = 135f,
			BorderColor = border,
			BorderWidth = 1.4f,
			Chamfer = new EgoCornerRadii(18f, 6f, 18f, 6f),
			Shadow = new EgoShadow(0f, 8f, 24f, 0f, EgoColor.FromRgba(0, 0, 0, (byte)(CyberTokens.IsLight ? 30 : 155))),
			ZIndex = zIndex,
		});
	}

	private static bool DrawTechPillButton(
		EgoUi ui,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor accent,
		bool filled,
		bool enabled = true,
		int zIndex = 330)
	{
		bool hov = enabled && rect.Contains(ui.Input.PointerPos);
		EgoColor fill = !enabled
			? CyberTokens.RecessedTrackBg
			: filled
				? (hov ? accent : accent.WithAlpha(0.88f))
				: (hov ? accent.WithAlpha(0.18f) : CyberTokens.BgBlackBtn);
		float lum = (0.299f * accent.R + 0.587f * accent.G + 0.114f * accent.B) / 255f;
		EgoColor fg = !enabled
			? CyberTokens.TextDim
			: filled
				? (lum > 0.60f ? EgoColor.FromHex("#0F172A") : EgoColor.White)
				: CyberTokens.TextPrimary;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = fill,
			BorderColor = enabled ? accent : CyberTokens.SilverBorderDim,
			BorderWidth = filled ? 1.6f : 1.1f,
			Chamfer = new EgoCornerRadii(9f, 3f, 9f, 3f),
			ZIndex = zIndex,
		});

		if (string.IsNullOrEmpty(label))
		{
			ui.DrawBuffer.AddImage(new EgoRect(rect.X + (rect.Width - 18f) * 0.5f, rect.Y + (rect.Height - 18f) * 0.5f, 18f, 18f), CyberIcons.PackTextureId(icon, filled ? fg : accent), EgoColor.White, zIndex: zIndex + 1);
		}
		else
		{
			ui.DrawBuffer.AddImage(new EgoRect(rect.X + 10f, rect.Y + (rect.Height - 16f) * 0.5f, 16f, 16f), CyberIcons.PackTextureId(icon, filled ? fg : (enabled ? accent : CyberTokens.TextDim)), EgoColor.White, zIndex: zIndex + 1);
			ui.DrawBuffer.AddText(new EgoRect(rect.X + 28f, rect.Y + (rect.Height - 18f) * 0.5f, rect.Width - 34f, 18f), ui.TextArena.Alloc(label), 12.0f, fg, bold: true, textAlign: EgoAlign.Center, maxLines: 1, textOverflow: EgoTextOverflow.Ellipsis, zIndex: zIndex + 1);
		}

		return hov && ui.TryConsumePointerRelease(true);
	}
}
