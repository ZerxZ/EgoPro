using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Modular pure-<see cref="EgoGui"/> modal overlays for EgoPro's Exploration stage:
/// <list type="bullet">
///   <item><b>Starlight Branching Dungeon Duel Tower</b> (Feature C — 10-floor × 3-column DAG + Rest/Treasure/Mystery);</item>
///   <item><b>Card Spirit Summoning &amp; Shop Staff Tab</b> (Feature D — summon/dismiss spirits, batch favorites, assign staff).</item>
/// </list>
/// </summary>
internal static class ExplorationEgoUiModals
{
	// =========================================================================
	// 2. Roguelike Branching Dungeon Duel Tower Overlay (Feature C)
	// =========================================================================

	public static void RenderDungeonTowerOverlay(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.DungeonOverlayProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.78f * p),
			ZIndex = 330,
		});

		float mw = MathF.Min(980f, vpW - 44f);
		float mh = MathF.Min(610f, vpH - 48f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.22f, opacity: p, zIndex: 332);

		DungeonRunSnapshot? ds = state.DungeonSnapshot;
		var titleSlice = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_tower_overlay.title_slice"));
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 16f, modal.Width - 120f, 24f), titleSlice, 16.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 334);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_close"), new EgoRect(modal.Right - 90f, modal.Y + 12f, 70f, 30f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_tower_overlay.false"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false))
		{
			state.DungeonOverlayOpen = false;
			return;
		}

		float contentY = modal.Y + 52f;
		float contentH = modal.Height - 66f;
		float leftW = MathF.Round((modal.Width - 48f) * 0.56f);
		float rightW = (modal.Width - 48f) - leftW - 14f;
		var mapPane = new EgoRect(modal.X + 20f, contentY, leftW, contentH);
		var infoPane = new EgoRect(mapPane.Right + 14f, contentY, rightW, contentH);

		// Left Pane: 10-Floor × 3-Column Branching DAG Map
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, mapPane, 16f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1f, 0f, opacity: p, zIndex: 333);

		if (ds is null || ds.Nodes.Count == 0)
		{
			var emptyT = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_tower_overlay.empty_t"));
			ui.DrawBuffer.AddText(new EgoRect(mapPane.X + 20f, mapPane.Center.Y - 34f, mapPane.Width - 40f, 24f), emptyT, 16.0f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 335);
			var emptySub = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_tower_overlay.empty_sub"));
			ui.DrawBuffer.AddText(new EgoRect(mapPane.X + 28f, mapPane.Center.Y - 2f, mapPane.Width - 56f, 44f), emptySub, 12.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 335);
		}
		else
		{
			RenderDungeonDagGraph(ui, state, ds, mapPane, p, in cb);
		}

		// Right Pane: Tower Run Status + Inline Sub-Event (Rest / Treasure / Mystery)
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, infoPane, 16f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.45f), EgoOrbitalPalette.ChampagneGold,
			1.1f, 0f, opacity: p, zIndex: 333);

		RenderDungeonRightInfoPane(ui, state, ds, infoPane, p, in cb);

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.DungeonOverlayOpen = false;
	}

	private static void RenderDungeonDagGraph(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot ds,
		EgoRect pane,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

		float topPad = 26f;
		float botPad = 34f;
		float graphH = MathF.Max(180f, pane.Height - topPad - botPad);
		int totalF = Math.Max(2, ds.TotalFloors);
		float stepY = graphH / (totalF - 1);

		EgoVec2 NodePos(int floor, int col)
		{
			float ny = pane.Bottom - botPad - floor * stepY;
			float colFrac = col switch { 0 => 0.24f, 2 => 0.76f, _ => 0.50f };
			float nx = pane.X + 38f + (pane.Width - 56f) * colFrac;
			return new EgoVec2(nx, ny);
		}

		// Floor labels on left margin (F1 bottom -> F10 Boss top)
		for (int f = 0; f < totalF; f++)
		{
			float ly = pane.Bottom - botPad - f * stepY - 7f;
			var fl = ui.TextArena.Alloc(f == totalF - 1 ? "BOSS" : $"F{f + 1}");
			ui.DrawBuffer.AddText(new EgoRect(pane.X + 6f, ly, 36f, 14f), fl, 9.6f, (f == totalF - 1 ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: f == totalF - 1, monospace: true, zIndex: 334);
		}

		// Build fast lookup for edge drawing
		var byId = new Dictionary<string, DungeonNodeSnapshot>(ds.Nodes.Count, StringComparer.Ordinal);
		for (int i = 0; i < ds.Nodes.Count; i++)
			byId[ds.Nodes[i].NodeId] = ds.Nodes[i];

		// 1. Connecting DAG Edges
		for (int i = 0; i < ds.Nodes.Count; i++)
		{
			DungeonNodeSnapshot a = ds.Nodes[i];
			EgoVec2 pA = NodePos(a.Floor, a.Column);
			for (int k = 0; k < a.NextNodeIds.Count; k++)
			{
				if (!byId.TryGetValue(a.NextNodeIds[k], out DungeonNodeSnapshot? b))
					continue;
				EgoVec2 pB = NodePos(b.Floor, b.Column);
				bool hot = (a.Cleared && b.IsReachable) || (a.Cleared && b.Cleared);
				EgoColor edgeCol = hot ? EgoOrbitalPalette.ChampagneGold.WithAlpha(0.72f * p) : EgoOrbitalPalette.TextDim.WithAlpha(0.28f * p);
				ui.DrawBuffer.AddLine(pA, pB, hot ? 2.2f : 1.2f, edgeCol, 334);
			}
		}

		// 2. Clickable Orbital Nodes
		for (int i = 0; i < ds.Nodes.Count; i++)
		{
			DungeonNodeSnapshot n = ds.Nodes[i];
			EgoVec2 center = NodePos(n.Floor, n.Column);
			EgoColor col = EgoColor.FromHex(n.AccentHex, EgoOrbitalPalette.ElectricCyan);
			float rad = n.Kind == DungeonNodeKind.BossDuel ? 21f : (n.IsReachable || n.IsCurrent ? 18f : 15f);
			var sq = new EgoRect(center.X - rad, center.Y - rad, rad * 2f, rad * 2f);
			bool hov = n.IsReachable && sq.Contains(input.PointerPos);
			ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("dg_nd").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: n.IsReachable);

			EgoColor fill = n.Cleared
				? EgoOrbitalPalette.EmeraldGlow.WithAlpha(0.28f)
				: (n.IsReachable ? col.WithAlpha(0.32f) : EgoOrbitalPalette.ObsidianPill);

			ui.DrawBuffer.AddOrbitalRing(
				bounds: sq,
				mode: EgoOrbitalRingMode.SolidCircle,
				fillColor: fill.WithAlpha(p),
				trackColor: EgoColor.Transparent,
				glowColor: col.WithAlpha(p),
				outerRadiusRatio: 0.45f,
				thicknessPx: 1.5f,
				hoverGlow: st.HoverProgress,
				rippleProgress: st.RippleProgress,
				zIndex: 335);

			ui.DrawBuffer.AddOrbitalRing(
				bounds: sq,
				mode: n.IsReachable ? EgoOrbitalRingMode.OrbitalDashed : EgoOrbitalRingMode.HollowRing,
				fillColor: (n.Cleared ? EgoOrbitalPalette.EmeraldGlow : (n.IsReachable ? col : col.WithAlpha(0.45f))).WithAlpha(p),
				trackColor: EgoColor.Transparent,
				glowColor: EgoOrbitalPalette.ChampagneGold.WithAlpha(p),
				outerRadiusRatio: 0.48f,
				thicknessPx: n.IsReachable || n.IsCurrent ? 2.2f : 1.2f,
				segmentCount: 12f,
				dashRatio: 0.60f,
				rotationAngleRad: st.RingAngle,
				hoverGlow: st.HoverProgress,
				zIndex: 336);

			string glyph = n.Cleared ? "✓" : n.KindGlyph;
			var gSlice = ui.TextArena.Alloc(glyph);
			ui.DrawBuffer.AddText(new EgoRect(sq.X, sq.Center.Y - 8f, sq.Width, 16f), gSlice, n.Kind == DungeonNodeKind.BossDuel ? 13.5f : 11.5f, (n.Cleared ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 337);

			if (hov && input.PointerReleased)
				cb.DungeonEnterNode(n.NodeId);
		}

		// Bottom Legend Strip
		var leg = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_dag_graph.leg"));
		ui.DrawBuffer.AddText(new EgoRect(pane.X + 10f, pane.Bottom - 20f, pane.Width - 20f, 15f), leg, 9.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 336);
	}

	private static void RenderDungeonRightInfoPane(
		EgoUi ui,
		ExplorationEgoUiState state,
		DungeonRunSnapshot? ds,
		EgoRect pane,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float x = pane.X + 14f;
		float w = pane.Width - 28f;
		float y = pane.Y + 14f;

		int clears = ds?.TotalClears ?? 0;
		int bestF = ds?.BestFloorReached ?? 0;
		int runs = ds?.TotalRunsStarted ?? 0;
		var careerS = ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.career_s", ("clears", clears), ("best_f", bestF), ("runs", runs)));
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), careerS, 10.6f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 335);
		y += 22f;

		if (ds is null || (!ds.HasActiveRun && !ds.IsCompleted && !ds.IsFailed))
		{
			var descS = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.desc_s"));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 128f), descS, 11.6f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 6, zIndex: 335);

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_start_new"), new EgoRect(x, pane.Bottom - 50f, w, 38f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.false"), CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
				cb.DungeonStartRun();
			return;
		}

		// Active / Completed / Failed Run Telemetry (explicitly Tower Run LP inside the Tower modal!)
		float lpRatio = ds.MaxLp > 0 ? Math.Clamp(ds.CurrentLp / (float)ds.MaxLp, 0f, 1f) : 0f;
		EgoColor lpCol = lpRatio > 0.45f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
		var lpLbl = ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.lp_lbl", ("current_lp", ds.CurrentLp), ("max_lp", ds.MaxLp), ("current_floor", ds.CurrentFloor), ("total_floors", ds.TotalFloors), ("start_hand", ds.StartHand)));
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), lpLbl, 11.2f, lpCol.WithAlpha(p), bold: true, monospace: true, zIndex: 335);
		y += 20f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(x, y, w, 7f),
			FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p),
			Radius = EgoCornerRadii.All(3.5f),
			ZIndex = 335,
		});
		if (lpRatio > 0.01f)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(x, y, w * lpRatio, 7f),
				FillColor = lpCol.WithAlpha(p),
				Radius = EgoCornerRadii.All(3.5f),
				ZIndex = 336,
			});
		}
		y += 14f;

		var deckMeta = ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.deck_meta", ("source_deck_name", ds.SourceDeckName), ("main_deck_count", ds.MainDeckCount), ("extra_deck_count", ds.ExtraDeckCount), ("earned_dp", ds.EarnedDp)));
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), deckMeta, 10.6f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 335);
		y += 22f;

		// Owned Relics Strip
		if (ds.OwnedRelics.Count > 0)
		{
			string relTxt = ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.rel_txt") + string.Join(" · ", ds.OwnedRelics.Select(static r => $"{r.Name}({r.ShortTag})"));
			var relS = ui.TextArena.Alloc(relTxt);
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 30f), relS, 10.4f, EgoOrbitalPalette.ElectricCyan.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 335);
			y += 34f;
		}

		// Inline Sub-Event Panels (Rest Site / Treasure Relic Pick / Mystery Event)
		if (ds.HasActiveRun && string.Equals(ds.PendingEventKind, "rest", StringComparison.Ordinal))
		{
			var rh = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.rh"));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), rh, 12.2f, EgoOrbitalPalette.EmeraldGlow.WithAlpha(p), bold: true, zIndex: 335);
			y += 24f;

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_rest_heal"), new EgoRect(x, y, w, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.false.2"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, false))
				cb.DungeonRestHeal();
			y += 40f;

			var purgeH = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.purge_h"));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), purgeH, 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 335);
			y += 20f;

			int maxShow = Math.Min(6, ds.PurgeableDeckCards.Count);
			for (int i = 0; i < maxShow; i++)
			{
				if (y + 28f > pane.Bottom - 54f) break;
				DungeonDeckCardSummary card = ds.PurgeableDeckCards[i];
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_purge").Combine(card.CardCode), new EgoRect(x, y, w, 26f), ViewText.Format("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.false.3", ("card_name", card.CardName), ("quantity", card.Quantity)), CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, false))
					cb.DungeonRestPurgeCard(card.CardCode);
				y += 30f;
			}
		}
		else if (ds.HasActiveRun && string.Equals(ds.PendingEventKind, "treasure", StringComparison.Ordinal))
		{
			var th = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.th"));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), th, 12.4f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 335);
			y += 26f;

			for (int i = 0; i < ds.PendingRelicChoices.Count; i++)
			{
				DungeonRelicDef r = ds.PendingRelicChoices[i];
				EgoColor rc = EgoColor.FromHex(r.AccentHex, EgoOrbitalPalette.ChampagneGold);
				var box = new EgoRect(x, y, w, 66f);
				bool hov = box.Contains(ui.Input.PointerPos);
				EgoOrbitalPrimitives.DrawRoundedPanel(ui, box, 12f, EgoOrbitalPalette.ObsidianPill, EgoOrbitalPalette.ObsidianTop, hov ? rc : rc.WithAlpha(0.50f), rc, hov ? 1.5f : 1.0f, 0f, opacity: p, zIndex: 335);

				var rn = ui.TextArena.Alloc($"✦ {r.Name}  [{r.ShortTag}]");
				ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 8f, box.Width - 24f, 18f), rn, 12.4f, rc.WithAlpha(p), bold: true, zIndex: 336);
				var rd = ui.TextArena.Alloc(r.Description);
				ui.DrawBuffer.AddText(new EgoRect(box.X + 12f, box.Y + 30f, box.Width - 24f, 30f), rd, 10.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 336);

				if (hov && ui.Input.PointerReleased)
					cb.DungeonPickRelic(r.Id);
				y += 74f;
			}
		}
		else if (ds.HasActiveRun && string.Equals(ds.PendingEventKind, "mystery", StringComparison.Ordinal) && ds.PendingMystery is { } mys)
		{
			var mhS = ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.mh_s", ("title", mys.Title)));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 20f), mhS, 13.0f, EgoColor.FromHex("#C4B5FD").WithAlpha(p), bold: true, zIndex: 335);
			y += 24f;

			var mbS = ui.TextArena.Alloc(mys.Body);
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 58f), mbS, 11.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 3, zIndex: 335);
			y += 66f;

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_mys_a"), new EgoRect(x, y, w, 34f), mys.OptionALabel, CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
				cb.DungeonMysteryChoice("option_a");
			y += 42f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_mys_b"), new EgoRect(x, y, w, 34f), mys.OptionBLabel, CyberIcons.PackTextureId(CyberIcon.Shield, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, false))
				cb.DungeonMysteryChoice("option_b");
		}
		else
		{
			// Run Status & Recent Log
			string banner = ds.IsCompleted
				? ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.banner")
				: (ds.IsFailed
					? ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.banner.2")
					: ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.banner.3"));
			var bnS = ui.TextArena.Alloc(banner);
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 38f), bnS, 11.4f, (ds.IsCompleted ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 335);
			y += 44f;

			var logHdr = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.log_hdr"));
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), logHdr, 10.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 335);
			y += 20f;

			int logCnt = Math.Min(7, ds.RunLog.Count);
			for (int i = 0; i < logCnt; i++)
			{
				if (y + 22f > pane.Bottom - 54f) break;
				var ls = ui.TextArena.Alloc(ds.RunLog[i]);
				ui.DrawBuffer.AddText(new EgoRect(x, y, w, 20f), ls, 10.4f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 335);
				y += 22f;
			}
		}

		// Bottom Action Bar
		float botY = pane.Bottom - 44f;
		if (!ds.HasActiveRun)
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_restart"), new EgoRect(x, botY, w, 34f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.false.4"), CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
				cb.DungeonStartRun();
		}
		else
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_abandon"), new EgoRect(x, botY, 128f, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.dungeon_right_info_pane.false.5"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, false))
				cb.DungeonAbandonRun();
		}
	}

	// =========================================================================
	// 3. Card Spirit Summoning [450] & Shop Staff Management Tab (Feature D)
	// =========================================================================

	public static void RenderSpiritChamberDossierTab(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect modal,
		float startY,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float x = modal.X + 24f;
		float w = modal.Width - 48f;
		float y = startY;

		var hdr = ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.hdr", ("unlocked_spirit_count", snap.UnlockedSpiritCount), ("total_spirit_count", snap.TotalSpiritCount), ("shop_staff_count", snap.ShopStaffCount)));
		ui.DrawBuffer.AddText(new EgoRect(x, y + 4f, w - 166f, 18f), hdr, 12.2f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 324);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_batch"), new EgoRect(modal.Right - 178f, y - 2f, 154f, 28f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false))
			cb.BatchSummonFavorites();
		y += 34f;

		IReadOnlyList<TargetNpcSnapshot> spirits = snap.SpiritRoster ?? [];
		const float rowH = 54f;
		for (int i = 0; i < spirits.Count; i++)
		{
			if (y + rowH > modal.Bottom - 16f)
				break;

			TargetNpcSnapshot sp = spirits[i];
			EgoColor col = EgoColor.FromHex(sp.AccentHex, EgoOrbitalPalette.ElectricCyan);
			var rr = new EgoRect(x, y, w, rowH);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, rr, 14f,
				sp.IsUnlocked ? EgoOrbitalPalette.ObsidianPill : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.75f),
				EgoOrbitalPalette.ObsidianTop,
				sp.IsUnlocked ? col.WithAlpha(0.55f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.35f),
				col, 1f, 0f, opacity: p, zIndex: 323);

			var nm = ui.TextArena.Alloc(sp.IsUnlocked ? sp.Name : ViewText.Format("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.nm", ("name", sp.Name)));
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + 8f, 240f, 18f), nm, 12.6f, (sp.IsUnlocked ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

			string subText = sp.IsUnlocked
				? (!string.IsNullOrEmpty(sp.RoomName) ? ViewText.Format("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.sub_text", ("room_name", sp.RoomName), ("value", $"{(sp.AssignedToShop ? " · 🏪 驻店中" : "")}")) : ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.sub_text.2"))
				: ViewText.Format("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.sub_text.3", ("status_text", sp.StatusText));
			var stS = ui.TextArena.Alloc(subText);
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + 29f, 280f, 15f), stS, 10.2f, (sp.IsUnlocked ? col : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

			if (sp.IsUnlocked)
			{
				bool inCurRoom = string.Equals(sp.RoomId, snap.RoomId, StringComparison.Ordinal);
				float bx = rr.Right - 10f;

				// [驻店 / 调离]
				bx -= 84f;
				EgoColor stCol = sp.AssignedToShop ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_staff").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 84f, 26f), sp.AssignedToShop ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.2") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.3"), CyberIcons.PackTextureId(CyberIcon.Crown, stCol), stCol, false))
					cb.ToggleShopStaff(sp.Id);

				// [召唤到房间 / 收回卡片]
				bx -= 92f;
				if (inCurRoom)
				{
					if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_dismiss").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 86f, 26f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.4"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.BorderDim, false))
						cb.DismissSpirit(sp.Id);
				}
				else
				{
					if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_summon").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 86f, 26f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.5"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false))
					{
						cb.SummonSpirit(sp.Id);
						state.CharInfoOverlayOpen = false;
					}
				}

				// [★ 收藏]
				bx -= 66f;
				EgoColor fCol = sp.IsFavorite ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_fav").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 60f, 26f), sp.IsFavorite ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.6") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.false.7"), 0UL, fCol, false))
					cb.ToggleFavoriteNpc(sp.Id);
			}

			y += rowH + 7f;
		}

		// Also allow assigning city NPCs as Card Shop Staff right below if space remains!
		IReadOnlyList<TargetNpcSnapshot> allUnlocked = snap.AllRosterNpcs ?? [];
		if (y + 30f < modal.Bottom - 16f && allUnlocked.Count > 0)
		{
			var sh = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.spirit_chamber_dossier_tab.sh"));
			ui.DrawBuffer.AddText(new EgoRect(x, y + 2f, w, 16f), sh, 10.6f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 324);
			y += 22f;

			float chipX = x;
			int shown = 0;
			for (int i = 0; i < allUnlocked.Count && shown < 6; i++)
			{
				TargetNpcSnapshot npc = allUnlocked[i];
				if (npc.IsCardSpirit) continue;
				const float cw = 112f;
				if (chipX + cw > modal.Right - 22f)
				{
					chipX = x;
					y += 32f;
					if (y + 26f > modal.Bottom - 12f) break;
				}
				EgoColor sc = npc.AssignedToShop ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("st_city").Combine(npc.Id), new EgoRect(chipX, y, cw, 26f), npc.AssignedToShop ? $"🏪 {npc.ShortName}" : $"+ {npc.ShortName}", 0UL, sc, false))
					cb.ToggleShopStaff(npc.Id);
				chipX += cw + 8f;
				shown++;
			}
		}
	}

	// =========================================================================
	// 4. Two-Tier Unlimited Character -> Save Slots Modal
	//    • Tier 1 (Left):  Unlimited Character Profiles (saves/characters/<id>)
	//    • Tier 2 (Right): Unlimited Manual Save Slots (+ 新建存档位置) & Max-10 Auto-Saves (每 10 分钟)
	// =========================================================================

	public static void RenderWorldSaveLoadModal(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.SaveLoadOverlayProgress;
		EgoRect safe = ui.Input.SafeViewportRect;
		bool compact = safe.Width < 900f || safe.Height < 520f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.78f * p),
			ZIndex = 360,
		});

		float mw = MathF.Min(1080f, safe.Width - (compact ? 14f : 32f));
		float mh = MathF.Min(670f, safe.Height - (compact ? 14f : 30f));
		var modal = new EgoRect(safe.X + (safe.Width - mw) * 0.5f, safe.Y + (safe.Height - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, compact ? 14f : 20f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.22f, opacity: p, zIndex: 362);

		WorldSaveSlotCatalog? catalog = state.WorldSaveCatalog;
		IReadOnlyList<WorldCharacterProfileSummary> characters = catalog?.Characters ?? [];
		IReadOnlyList<WorldSaveSlotMeta> existingManual = catalog?.ExistingManualSlots ?? [];
		IReadOnlyList<WorldSaveSlotMeta> autoSlots = catalog?.AutoSlots ?? [];
		int usedManual = existingManual.Count;
		int usedAuto = autoSlots.Count(static s => s.Exists);
		bool isSaveMode = state.SaveLoadModeTab == 0;
		bool showingManual = isSaveMode || state.SaveLoadAreaTab == 0;
		bool confirmOpen = state.PendingSaveConfirm is not null;

		string activeCharId = catalog?.ActiveCharacterId ?? "";
		string viewedCharId = !string.IsNullOrWhiteSpace(state.SaveLoadSelectedCharacterId) &&
			characters.Any(c => string.Equals(c.CharacterId, state.SaveLoadSelectedCharacterId, StringComparison.OrdinalIgnoreCase))
			? state.SaveLoadSelectedCharacterId
			: (catalog?.ViewedCharacterId ?? activeCharId);
		WorldCharacterProfileSummary? selectedChar = characters.FirstOrDefault(c =>
			string.Equals(c.CharacterId, viewedCharId, StringComparison.OrdinalIgnoreCase))
			?? characters.FirstOrDefault();
		if (selectedChar is not null && string.IsNullOrWhiteSpace(viewedCharId))
			viewedCharId = selectedChar.CharacterId;

		float pad = compact ? 12f : 18f;
		string header = isSaveMode
			? ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.header", ("count", characters.Count), ("used_manual", usedManual))
			: ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.header.2", ("count", characters.Count), ("used_manual", usedManual), ("used_auto", usedAuto));
		ui.DrawBuffer.AddText(
			new EgoRect(modal.X + pad, modal.Y + 14f, modal.Width - pad * 2f - 84f, 24f),
			ui.TextArena.Alloc(header), compact ? 13.4f : 15.2f,
			EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_close"), new EgoRect(modal.Right - pad - 72f, modal.Y + 10f, 72f, 30f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadOverlayOpen = false;
			return;
		}

		// Top Mode Strip + 10-Min Auto-Save Countdown + Quick Auto-Save
		float tabY = modal.Y + 46f;
		float tx = modal.X + pad;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_save"), new EgoRect(tx, tabY, 118f, 30f), isSaveMode ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.2") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.3"), CyberIcons.PackTextureId(CyberIcon.Save, isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted), isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 0;
			state.SaveLoadAreaTab = 0;
			state.SaveLoadSlotScroll = 0f;
			if (!string.IsNullOrEmpty(activeCharId) && !string.Equals(viewedCharId, activeCharId, StringComparison.OrdinalIgnoreCase))
				cb.SelectSaveCharacter?.Invoke(activeCharId);
		}
		tx += 126f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_load"), new EgoRect(tx, tabY, 118f, 30f), !isSaveMode ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.4") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.5"), CyberIcons.PackTextureId(CyberIcon.BookOpen, !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextMuted), !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 1;
			state.SaveLoadSlotScroll = 0f;
		}
		tx += 128f;

		// Quick Auto-Save button on right + 10-minute periodic countdown badge
		float autoNowW = 142f;
		float autoNowX = modal.Right - pad - autoNowW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_auto_now"), new EgoRect(autoNowX, tabY, autoNowW, 30f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.6"), CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, confirmOpen, zIndex: 365))
			cb.QuickAutoSaveWorld();

		int remSecs = Math.Max(0, catalog?.SecondsUntilNextAutoSave ?? (int)WorldSaveSlotService.PeriodicAutoSaveIntervalSeconds);
		string cdText = ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.cd_text", ("value", $"{remSecs / 60:D2}"), ("value2", $"{remSecs % 60:D2}"));
		float cdAvailW = autoNowX - tx - 10f;
		if (cdAvailW >= 150f)
		{
			var cdRect = new EgoRect(tx, tabY + 1f, cdAvailW, 28f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cdRect,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.60f * p),
				BorderColor = EgoOrbitalPalette.SoftCyan.WithAlpha(0.42f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = 363,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(cdRect.X + 10f, cdRect.Y + 6f, cdRect.Width - 20f, 16f),
				ui.TextArena.Alloc(cdText), 10.6f,
				EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f).WithAlpha(p),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, monospace: true, zIndex: 365);
		}

		// Two-Tier Body Split: Left = Tier 1 Unlimited Character Profiles, Right = Tier 2 Save Slots
		float bodyY = tabY + 38f;
		float bodyH = MathF.Max(200f, modal.Bottom - bodyY - pad);
		float colGap = compact ? 10f : 14f;
		float charColW = Math.Clamp(modal.Width * 0.29f, 224f, 304f);
		var charPanel = new EgoRect(modal.X + pad, bodyY, charColW, bodyH);
		var slotPanel = new EgoRect(charPanel.Right + colGap, bodyY, MathF.Max(260f, modal.Right - pad - charPanel.Right - colGap), bodyH);

		// ── TIER 1: LEFT UNLIMITED CHARACTER ARCHIVES RAIL ──
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, charPanel, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f), EgoOrbitalPalette.ChampagneGold,
			1.1f, 0f, opacity: p, zIndex: 363);

		ui.DrawBuffer.AddText(
			new EgoRect(charPanel.X + 12f, charPanel.Y + 10f, charPanel.Width - 24f, 18f),
			ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true", ("count", characters.Count))),
			12.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f).WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

		var charVp = new EgoRect(charPanel.X + 8f, charPanel.Y + 34f, charPanel.Width - 16f, MathF.Max(80f, charPanel.Height - 44f));
		const float charCardH = 78f;
		const float charCardGap = 8f;
		float charTotalH = characters.Count > 0 ? characters.Count * (charCardH + charCardGap) - charCardGap : 80f;
		float charMaxScroll = MathF.Max(0f, charTotalH - charVp.Height);
		if (!confirmOpen && ui.TryConsumeScrollWheel(charVp, out EgoVec2 charWheel))
			state.SaveLoadCharScroll -= charWheel.Y * 44f;
		state.SaveLoadCharScroll = Math.Clamp(state.SaveLoadCharScroll, 0f, charMaxScroll);

		ui.DrawBuffer.PushClip(charVp);
		float cy = charVp.Y - state.SaveLoadCharScroll;
		float cw = charVp.Width - (charMaxScroll > 1f ? 7f : 0f);
		for (int i = 0; i < characters.Count; i++)
		{
			WorldCharacterProfileSummary ch = characters[i];
			var cr = new EgoRect(charVp.X, cy, cw, charCardH);
			cy += charCardH + charCardGap;
			if (cr.Bottom < charVp.Y - 12f || cr.Y > charVp.Bottom + 12f)
				continue;

			bool isViewed = string.Equals(ch.CharacterId, viewedCharId, StringComparison.OrdinalIgnoreCase);
			bool isCurrentChar = ch.IsActiveCharacter || string.Equals(ch.CharacterId, activeCharId, StringComparison.OrdinalIgnoreCase);
			bool canDelChar = !isSaveMode && characters.Count > 1 && isViewed;
			bool hov = !confirmOpen && charVp.Contains(ui.Input.PointerPos) && cr.Contains(ui.Input.PointerPos);
			EgoColor ac = isViewed ? EgoOrbitalPalette.ElectricCyan : (isCurrentChar ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = (isViewed ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill)).WithAlpha(0.94f * p),
				BorderColor = isViewed || hov ? ac.WithAlpha(p) : ac.WithAlpha(0.45f * p),
				BorderWidth = isViewed ? 1.5f : 1.0f,
				Radius = EgoCornerRadii.All(11f),
				ZIndex = 364,
			});

			// Standing Portrait Thumbnail
			var ptR = new EgoRect(cr.X + 7f, cr.Y + 8f, 44f, cr.Height - 16f);
			DrawPlayerPortraitThumb(ui, ptR, ch.PlayerPortraitId, ch.PlayerGender, ac, p, zIndex: 365, in cb);

			float infoX = ptR.Right + 8f;
			float infoW = cr.Right - infoX - 8f;
			string nameLine = isCurrentChar ? $"★ {ch.PlayerName}" : ch.PlayerName;
			ui.DrawBuffer.AddText(new EgoRect(infoX, cr.Y + 8f, MathF.Max(60f, infoW - 44f), 17f), ui.TextArena.Alloc(nameLine), 12.2f, (isViewed ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

			// Short Mode Badge
			string modeShort = ch.GameMode == EraWorldGameMode.Story ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.mode_short") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.mode_short.2");
			EgoColor modeCol = ch.GameMode == EraWorldGameMode.Story ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.ElectricCyan;
			var mbR = new EgoRect(cr.Right - 46f, cr.Y + 7f, 38f, 18f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = mbR, FillColor = modeCol.WithAlpha(0.16f * p), BorderColor = modeCol.WithAlpha(0.65f * p), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(5f), ZIndex = 365 });
			ui.DrawBuffer.AddText(new EgoRect(mbR.X + 2f, mbR.Y + 2f, mbR.Width - 4f, 14f), ui.TextArena.Alloc(modeShort), 9.4f, modeCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 366);

			ui.DrawBuffer.AddText(new EgoRect(infoX, cr.Y + 28f, infoW, 15f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.false", ("player_gender_label", ch.PlayerGenderLabel), ("day", ch.Day), ("dp_coins", ch.DpCoins))), 10.2f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

			float subW = canDelChar ? MathF.Max(60f, infoW - 56f) : infoW;
			ui.DrawBuffer.AddText(new EgoRect(infoX, cr.Y + 47f, subW, 15f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.false.2", ("manual_save_count", ch.ManualSaveCount), ("auto_save_count", ch.AutoSaveCount))), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

			bool clickedDelete = false;
			if (canDelChar)
			{
				var delBtn = new EgoRect(cr.Right - 56f, cr.Bottom - 28f, 48f, 22f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_ch_del").Combine(i), delBtn, ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.7"), 0UL, EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
				{
					clickedDelete = true;
					state.PendingSaveConfirm = new PendingSaveSlotConfirm(
						SlotId: 0,
						IsDelete: true,
						SlotLabel: ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.8", ("player_name", ch.PlayerName), ("player_gender_label", ch.PlayerGenderLabel)),
						DetailSummary: ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.9", ("manual_save_count", ch.ManualSaveCount), ("auto_save_count", ch.AutoSaveCount), ("location_label", ch.LocationLabel)),
						IsAutoSlot: false,
						CharacterId: ch.CharacterId,
						IsDeleteCharacter: true);
				}
			}

			if (!clickedDelete && hov && ui.TryConsumePointerRelease())
			{
				if (isSaveMode && !isCurrentChar)
					state.SaveLoadModeTab = 1;
				cb.SelectSaveCharacter?.Invoke(ch.CharacterId);
			}
		}
		ui.DrawBuffer.PopClip();

		if (charMaxScroll > 1f)
			DrawModalScrollbar(ui, charVp, charTotalH, state.SaveLoadCharScroll, charMaxScroll, EgoOrbitalPalette.ChampagneGold, 366);

		// ── TIER 2: RIGHT SAVE SLOTS PANEL (UNLIMITED MANUAL + MAX-10 AUTO) ──
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, slotPanel, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.50f), EgoOrbitalPalette.ElectricCyan,
			1.1f, 0f, opacity: p, zIndex: 363);

		float sx = slotPanel.X + 14f;
		float sw = slotPanel.Width - 28f;
		float sy = slotPanel.Y + 10f;

		string rightTitle = selectedChar is not null
			? ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.right_title", ("player_name", selectedChar.PlayerName), ("game_mode_label", selectedChar.GameModeLabel), ("location_label", selectedChar.LocationLabel))
			: ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.right_title.2");
		ui.DrawBuffer.AddText(
			new EgoRect(sx, sy, sw, 18f),
			ui.TextArena.Alloc(rightTitle), 12.2f,
			EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);
		sy += 24f;

		if (isSaveMode)
		{
			// Prominent "新建手动存档位置 (#N) · 无限" button!
			int nextSlotId = Math.Max(1, catalog?.NextManualSlotId ?? (existingManual.Count + 1));
			string newLbl = ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.new_lbl", ("next_slot_id", $"{nextSlotId:D2}"));
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_new_manual"), new EgoRect(sx, sy, sw, 38f), newLbl, CyberIcons.PackTextureId(CyberIcon.Plus, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, confirmOpen, zIndex: 365))
			{
				if (cb.CreateNewManualSaveSlot is not null)
					cb.CreateNewManualSaveSlot();
				else
					cb.SaveToWorldSlot(nextSlotId);
			}
			sy += 46f;
		}
		else
		{
			bool manualArea = state.SaveLoadAreaTab == 0;
			string manLbl = manualArea ? ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.man_lbl", ("used_manual", usedManual)) : ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.man_lbl.2", ("used_manual", usedManual));
			string autoLbl = !manualArea ? ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.auto_lbl", ("used_auto", usedAuto)) : ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.auto_lbl.2", ("used_auto", usedAuto));
			float tabBtnW = MathF.Min(232f, (sw - 8f) * 0.5f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_area_man"), new EgoRect(sx, sy, tabBtnW, 30f), manLbl, 0UL, manualArea ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
			{
				state.SaveLoadAreaTab = 0;
				state.SaveLoadSlotScroll = 0f;
			}
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_area_auto"), new EgoRect(sx + tabBtnW + 8f, sy, tabBtnW, 30f), autoLbl, 0UL, !manualArea ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
			{
				state.SaveLoadAreaTab = 1;
				state.SaveLoadSlotScroll = 0f;
			}
			sy += 38f;
		}

		// Scrollable Save Slot List
		IReadOnlyList<WorldSaveSlotMeta> displaySlots = showingManual ? existingManual : autoSlots;
		var slotVp = new EgoRect(sx, sy, sw, MathF.Max(90f, slotPanel.Bottom - sy - 10f));
		const float rowH = 74f;
		const float rowGap = 8f;
		float slotTotalH = displaySlots.Count > 0 ? displaySlots.Count * (rowH + rowGap) - rowGap : 96f;
		float slotMaxScroll = MathF.Max(0f, slotTotalH - slotVp.Height);
		if (!confirmOpen && ui.TryConsumeScrollWheel(slotVp, out EgoVec2 slotWheel))
			state.SaveLoadSlotScroll -= slotWheel.Y * 48f;
		state.SaveLoadSlotScroll = Math.Clamp(state.SaveLoadSlotScroll, 0f, slotMaxScroll);

		ui.DrawBuffer.PushClip(slotVp);
		if (displaySlots.Count == 0)
		{
			string emptyMsg = isSaveMode
				? ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.empty_msg")
				: ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.empty_msg.2");
			ui.DrawBuffer.AddText(
				new EgoRect(slotVp.X + 16f, slotVp.Center.Y - 18f, slotVp.Width - 32f, 36f),
				ui.TextArena.Alloc(emptyMsg), 11.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p),
				bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 365);
		}
		else
		{
			float ry = slotVp.Y - state.SaveLoadSlotScroll;
			float rw = slotVp.Width - (slotMaxScroll > 1f ? 7f : 0f);
			int activeSlotId = catalog?.ActiveSlotId ?? 0;

			for (int i = 0; i < displaySlots.Count; i++)
			{
				WorldSaveSlotMeta slot = displaySlots[i];
				var cr = new EgoRect(slotVp.X, ry, rw, rowH);
				ry += rowH + rowGap;
				if (cr.Bottom < slotVp.Y - 12f || cr.Y > slotVp.Bottom + 12f)
					continue;

				bool isCurrentSlot = !slot.IsAutoSlot && activeSlotId > 0 && slot.SlotId == activeSlotId &&
					string.Equals(viewedCharId, activeCharId, StringComparison.OrdinalIgnoreCase);
				EgoColor accent = slot.IsAutoSlot
					? (slot.SlotId == WorldSaveSlotService.LatestAutoSlotId ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.SoftCyan)
					: (isCurrentSlot ? EgoOrbitalPalette.ChampagneGold : (slot.Exists ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim));

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, cr, 12f,
					slot.Exists ? EgoOrbitalPalette.ObsidianPill : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.72f),
					EgoOrbitalPalette.ObsidianTop,
					accent.WithAlpha(slot.Exists ? 0.60f : 0.30f),
					accent, isCurrentSlot ? 1.5f : 1.0f, 0f, opacity: p, zIndex: 364);

				// Left Slot Code Pill (#01 / AUTO / A01..A09)
				var codeBox = new EgoRect(cr.X + 10f, cr.Y + 13f, 56f, 48f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = codeBox,
					FillColor = (slot.Exists ? EgoOrbitalPalette.CanvasVoid : EgoOrbitalPalette.ObsidianBot).WithAlpha(0.85f * p),
					BorderColor = accent.WithAlpha(slot.Exists ? 0.72f * p : 0.32f * p),
					BorderWidth = 1.1f,
					Radius = EgoCornerRadii.All(9f),
					ZIndex = 365,
				});
				string codeTxt = slot.IsAutoSlot
					? (slot.SlotId == WorldSaveSlotService.LatestAutoSlotId ? "AUTO" : $"A{slot.SlotId - WorldSaveSlotService.AutoSlotBase + 1:D2}")
					: $"#{slot.SlotId:D2}";
				ui.DrawBuffer.AddText(new EgoRect(codeBox.X + 2f, codeBox.Y + 15f, codeBox.Width - 4f, 18f), ui.TextArena.Alloc(codeTxt), 13.0f, (slot.Exists ? accent : EgoOrbitalPalette.TextMuted).EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 366);

				float midX = codeBox.Right + 10f;
				float delBtnW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.7"), hasIcon: true, 32f, minW: 74f);
				float priBtnW = isSaveMode
					? ExplorationEgoUiViews.MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true.2"), hasIcon: true, 32f, minW: 104f)
					: ExplorationEgoUiViews.MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true.3"), hasIcon: true, 32f, minW: 84f);
				float rightActionW = slot.Exists ? (priBtnW + delBtnW + 18f) : 12f;
				float midW = MathF.Max(120f, cr.Right - midX - rightActionW - 10f);

				if (slot.Exists)
				{
					string line1 = isCurrentSlot
						? ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.line1", ("label", slot.Label), ("day", slot.Day), ("weekday", slot.Weekday), ("clock_text", slot.ClockText), ("location_label", slot.LocationLabel))
						: ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.line1.2", ("label", slot.Label), ("day", slot.Day), ("weekday", slot.Weekday), ("clock_text", slot.ClockText), ("location_label", slot.LocationLabel));
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 8f, midW, 18f), ui.TextArena.Alloc(line1), 11.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					string line2 = ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.line2", ("dp_coins", slot.DpCoins), ("reputation", slot.Reputation), ("unlocked_spirit_count", slot.UnlockedSpiritCount), ("total_spirit_count", slot.TotalSpiritCount), ("tower_best_floor", slot.TowerBestFloor));
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 30f, midW, 16f), ui.TextArena.Alloc(line2), 10.6f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					string line3 = ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.line3", ("starter_deck_name", slot.StarterDeckName), ("saved_at_text", slot.SavedAtText));
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 50f, midW, 15f), ui.TextArena.Alloc(line3), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					float btnY = cr.Center.Y - 16f;
					float delX = cr.Right - delBtnW - 10f;
					float priX = delX - priBtnW - 8f;
					string targetChar = string.IsNullOrEmpty(slot.CharacterId) ? viewedCharId : slot.CharacterId;
					string summary = ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.summary", ("player_name", slot.PlayerName), ("label", slot.Label), ("day", slot.Day), ("weekday", slot.Weekday), ("clock_text", slot.ClockText), ("location_label", slot.LocationLabel));

					if (isSaveMode)
					{
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_ovw").Combine(slot.SlotId), new EgoRect(priX, btnY, priBtnW, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true.2"), CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: false, slot.Label, summary, IsAutoSlot: false, CharacterId: targetChar);

						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_del_s").Combine(slot.SlotId), new EgoRect(delX, btnY, delBtnW, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.7"), CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: true, slot.Label, summary, IsAutoSlot: false, CharacterId: targetChar);
					}
					else
					{
						EgoId loadId = EgoId.Hash(slot.IsAutoSlot ? "sl_ld_a" : "sl_ld_m").Combine(slot.SlotId);
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, loadId, new EgoRect(priX, btnY, priBtnW, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true.3"), CyberIcons.PackTextureId(CyberIcon.Play, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 366))
						{
							if (cb.LoadFromCharacterSlot is not null)
								cb.LoadFromCharacterSlot(targetChar, slot.SlotId, slot.IsAutoSlot);
							else
								cb.LoadFromWorldSlot(slot.SlotId);
						}

						EgoId delId = EgoId.Hash(slot.IsAutoSlot ? "sl_dl_a" : "sl_dl_m").Combine(slot.SlotId);
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, delId, new EgoRect(delX, btnY, delBtnW, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.7"), CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: true, slot.Label, summary, IsAutoSlot: slot.IsAutoSlot, CharacterId: targetChar);
					}
				}
				else
				{
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 18f, midW, 18f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.true.4", ("label", slot.Label))), 11.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 365);
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 40f, midW, 16f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.world_save_load_modal.false.3")), 10.0f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, zIndex: 365);
				}
			}
		}
		ui.DrawBuffer.PopClip();

		if (slotMaxScroll > 1f)
			DrawModalScrollbar(ui, slotVp, slotTotalH, state.SaveLoadSlotScroll, slotMaxScroll, EgoOrbitalPalette.ElectricCyan, 366);

		if (confirmOpen)
		{
			RenderSaveSlotConfirmOverlay(ui, state, vpW, vpH, in cb);
			return;
		}

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.SaveLoadOverlayOpen = false;
	}

	private static void DrawPlayerPortraitThumb(
		EgoUi ui,
		EgoRect rect,
		string? portraitId,
		EraGender fallbackGender,
		EgoColor borderCol,
		float p,
		int zIndex,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.90f * p),
			BorderColor = borderCol.WithAlpha(0.65f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(7f),
			ZIndex = zIndex,
		});

		var (texId, aspect) = cb.ResolvePlayerPortrait is not null
			? cb.ResolvePlayerPortrait(portraitId, fallbackGender)
			: (0UL, 0.68f);

		if (texId != 0UL)
		{
			var inner = new EgoRect(rect.X + 1.5f, rect.Y + 1.5f, rect.Width - 3f, rect.Height - 3f);
			float safeAsp = Math.Clamp(aspect, 0.45f, 1.4f);
			float dw = inner.Width;
			float dh = dw / safeAsp;
			if (dh < inner.Height)
			{
				dh = inner.Height;
				dw = dh * safeAsp;
			}
			// Top-aligned cover so the protagonist's head/cap stays nicely framed
			var imgRect = new EgoRect(inner.Center.X - dw * 0.5f, inner.Y, dw, dh);
			ui.DrawBuffer.PushClip(inner);
			ui.DrawBuffer.AddImage(imgRect, texId, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(6f), zIndex + 1);
			ui.DrawBuffer.PopClip();
		}
		else
		{
			float icSz = MathF.Min(20f, MathF.Min(rect.Width, rect.Height) * 0.55f);
			ui.DrawBuffer.AddImage(
				new EgoRect(rect.Center.X - icSz * 0.5f, rect.Center.Y - icSz * 0.5f, icSz, icSz),
				CyberIcons.PackTextureId(CyberIcon.UserRound, borderCol.WithAlpha(p)),
				EgoColor.White, EgoCornerRadii.Zero, zIndex + 1);
		}
	}

	private static void DrawModalScrollbar(EgoUi ui, EgoRect vp, float totalH, float scrollY, float maxScroll, EgoColor accent, int zIndex)
	{
		float trackH = MathF.Max(20f, vp.Height - 4f);
		float thumbH = Math.Clamp((vp.Height / MathF.Max(1f, totalH)) * trackH, 24f, trackH);
		float thumbY = vp.Y + 2f + (trackH - thumbH) * (scrollY / MathF.Max(1f, maxScroll));
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, vp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.30f), Radius = EgoCornerRadii.All(2f), ZIndex = zIndex });
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = accent.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = zIndex + 1 });
	}

	private static void RenderSaveSlotConfirmOverlay(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		PendingSaveSlotConfirm? confirm = state.PendingSaveConfirm;
		if (confirm is null)
			return;

		const int zBase = 380;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.72f),
			ZIndex = zBase,
		});

		float dw = MathF.Min(490f, vpW - 40f);
		float dh = 242f;
		var dlg = new EgoRect((vpW - dw) * 0.5f, (vpH - dh) * 0.5f, dw, dh);
		EgoColor accent = confirm.IsDelete ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ChampagneGold;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dlg, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			accent, accent, 1.6f, 0.22f, zIndex: zBase + 2);

		string title = confirm.IsDeleteCharacter
			? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.title")
			: (confirm.IsDelete ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.title.2") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.title.3"));
		ui.DrawBuffer.AddText(
			new EgoRect(dlg.X + 22f, dlg.Y + 18f, dlg.Width - 44f, 24f),
			ui.TextArena.Alloc(title), 16.0f, accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f), bold: true, zIndex: zBase + 4);

		// Target Slot Summary Card
		var infoBox = new EgoRect(dlg.X + 22f, dlg.Y + 54f, dlg.Width - 44f, 74f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = infoBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f),
			BorderColor = accent.WithAlpha(0.42f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = zBase + 3,
		});
		ui.DrawBuffer.AddText(
			new EgoRect(infoBox.X + 14f, infoBox.Y + 10f, infoBox.Width - 28f, 20f),
			ui.TextArena.Alloc(confirm.SlotLabel), 13.0f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);
		ui.DrawBuffer.AddText(
			new EgoRect(infoBox.X + 14f, infoBox.Y + 36f, infoBox.Width - 28f, 28f),
			ui.TextArena.Alloc(confirm.DetailSummary), 11.4f, EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		string warn = confirm.IsDeleteCharacter
			? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.warn")
			: (confirm.IsDelete
				? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.warn.2")
				: ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.warn.3"));
		ui.DrawBuffer.AddText(
			new EgoRect(dlg.X + 22f, dlg.Y + 138f, dlg.Width - 44f, 36f),
			ui.TextArena.Alloc(warn), 11.4f, confirm.IsDelete ? EgoOrbitalPalette.AlertCrimson.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f) : EgoOrbitalPalette.TextMuted,
			bold: confirm.IsDelete, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: zBase + 4);

		// Bottom Action Row: Safe Cancel on left, Explicit Confirm on right
		float btnY = dlg.Bottom - 54f;
		float btnH = 40f;
		float cancelW = 136f;
		float confirmW = 156f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_cfm_cancel"), new EgoRect(dlg.Right - cancelW - confirmW - 34f, btnY, cancelW, btnH), ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.false"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.PendingSaveConfirm = null;
			return;
		}

		string confirmLbl = confirm.IsDeleteCharacter ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.confirm_lbl") : (confirm.IsDelete ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.confirm_lbl.2") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.save_slot_confirm_overlay.confirm_lbl.3"));
		CyberIcon confirmIcon = confirm.IsDelete ? CyberIcon.Trash2 : CyberIcon.Save;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_cfm_ok"), new EgoRect(dlg.Right - confirmW - 22f, btnY, confirmW, btnH), confirmLbl, CyberIcons.PackTextureId(confirmIcon, accent), accent, false, zIndex: zBase + 5))
		{
			int targetSlotId = confirm.SlotId;
			bool doDelete = confirm.IsDelete;
			bool doDeleteChar = confirm.IsDeleteCharacter;
			bool isAuto = confirm.IsAutoSlot;
			string targetCharId = confirm.CharacterId;
			state.PendingSaveConfirm = null;

			if (doDeleteChar)
				cb.DeleteCharacterProfile?.Invoke(targetCharId);
			else if (doDelete)
			{
				if (cb.DeleteFromCharacterSlot is not null)
					cb.DeleteFromCharacterSlot(targetCharId, targetSlotId, isAuto);
				else
					cb.DeleteWorldSlot(targetSlotId);
			}
			else
			{
				cb.SaveToWorldSlot(targetSlotId);
			}
			return;
		}

		if (ui.TryConsumePointerRelease(!dlg.Contains(ui.Input.PointerPos)))
			state.PendingSaveConfirm = null;
	}

	// =========================================================================
	// 5. F1 / ? Keyboard Shortcuts Cheat-Sheet Modal + 3-Step First-Run Onboarding (F14)
	// =========================================================================

	public static void RenderShortcutHelpModal(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.ShortcutHelpOverlayProgress;
		if (p <= 0.01f)
			return;

		const int zBase = 370;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.70f * p),
			ZIndex = zBase,
		});

		float mw = MathF.Min(820f, vpW - 36f);
		float mh = MathF.Min(520f, vpH - 36f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
		{
			state.ShortcutHelpOverlayOpen = false;
			return;
		}

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.20f, opacity: p, zIndex: zBase + 2);

		float pad = 22f;
		ui.DrawBuffer.AddText(
			new EgoRect(modal.X + pad, modal.Y + 16f, modal.Width - 130f, 24f),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.true")),
			16.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("hlp_close"), new EgoRect(modal.Right - 92f, modal.Y + 12f, 70f, 30f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.false"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.ShortcutHelpOverlayOpen = false;
			return;
		}

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(modal.X + pad, modal.Y + 50f, modal.Width - pad * 2f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			ZIndex = zBase + 3,
		});

		float colGap = 18f;
		bool twoCol = modal.Width >= 620f;
		float colW = twoCol ? (modal.Width - pad * 2f - colGap) * 0.5f : (modal.Width - pad * 2f);
		float leftX = modal.X + pad;
		float rightX = twoCol ? (leftX + colW + colGap) : leftX;
		float topY = modal.Y + 62f;

		ReadOnlySpan<(string Key, string Desc)> exploreKeys =
		[
			("W A S D / ↑↓←→", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys")),
			("M", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.2")),
			("K", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.3")),
			("I / C", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.4")),
			("T", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.5")),
			("G / P", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.6")),
			("A", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.7")),
			(ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.8"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.explore_keys.9")),
		];

		ReadOnlySpan<(string Key, string Desc)> modeAndUxKeys =
		[

			("Q / E", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys")),
			("1–9", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.2")),
			("Space / Enter", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.3")),
			("H", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.4")),
			(ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.5"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.6")),
			(ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.7"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.8")),
			("F1 / ?", ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.mode_and_ux_keys.9")),
		];

		DrawShortcutGroup(ui, leftX, topY, colW, ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal"), EgoOrbitalPalette.ElectricCyan, exploreKeys, p, zBase + 4);
		if (twoCol)
			DrawShortcutGroup(ui, rightX, topY, colW, ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.2"), EgoOrbitalPalette.ChampagneGold, modeAndUxKeys, p, zBase + 4);

		// Bottom Footer Bar: Replay 3-Step Onboarding CTA + Tip
		float footY = modal.Bottom - 50f;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(modal.X + pad, footY - 8f, modal.Width - pad * 2f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f * p),
			ZIndex = zBase + 3,
		});

		ui.DrawBuffer.AddText(
			new EgoRect(modal.X + pad, footY + 8f, MathF.Max(140f, modal.Width - pad * 2f - 210f), 20f),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.false.2")),
			11.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		string tourLbl = ViewText.Get("ui.exploration.exploration_ego_ui_modals.shortcut_help_modal.tour_lbl");
		float tourW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, tourLbl, hasIcon: true, 34f, minW: 156f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("hlp_replay_tour"), new EgoRect(modal.Right - pad - tourW, footY + 2f, tourW, 34f), tourLbl, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: zBase + 5))
		{
			state.OnboardingStep = 0;
			state.OnboardingDismissed = false;
			cb.SetOnboardingDismissed?.Invoke(false);
			state.ShortcutHelpOverlayOpen = false;
		}
	}

	private static void DrawShortcutGroup(
		EgoUi ui,
		float x,
		float y,
		float w,
		string title,
		EgoColor accent,
		ReadOnlySpan<(string Key, string Desc)> items,
		float p,
		int z)
	{
		EgoColor readableAcc = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 20f), ui.TextArena.Alloc(title), 13.0f, readableAcc.WithAlpha(p), bold: true, zIndex: z);
		y += 26f;

		const float rowH = 38f;
		const float gap = 6f;
		for (int i = 0; i < items.Length; i++)
		{
			var (key, desc) = items[i];
			var rr = new EgoRect(x, y, w, rowH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rr,
				FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f * p),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.42f * p),
				BorderWidth = 0.9f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = z,
			});

			float keyW = MathF.Min(w * 0.42f, MathF.Max(78f, ui.MeasureText(key.AsSpan(), 10.6f, bold: true, monospace: true).X + 18f));
			var kr = new EgoRect(rr.X + 8f, rr.Center.Y - 12f, keyW, 24f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = kr,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.78f * p),
				BorderColor = readableAcc.WithAlpha(0.58f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(6f),
				ZIndex = z + 1,
			});
			float kh = MathF.Max(13f, ui.MeasureText(key.AsSpan(), 10.6f, bold: true, monospace: true).Y);
			ui.DrawBuffer.AddText(new EgoRect(kr.X + 4f, kr.Center.Y - kh * 0.5f, kr.Width - 8f, kh + 1f), ui.TextArena.Alloc(key), 10.6f, readableAcc.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: z + 2);

			float dx = kr.Right + 10f;
			float dw = MathF.Max(60f, rr.Right - dx - 8f);
			float dh = MathF.Max(14f, ui.MeasureText(desc.AsSpan(), 11.4f, bold: false).Y);
			ui.DrawBuffer.AddText(new EgoRect(dx, rr.Center.Y - dh * 0.5f, dw, dh + 2f), ui.TextArena.Alloc(desc), 11.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);

			y += rowH + gap;
		}
	}

	/// <summary>
	/// Non-blocking 3-step first-run light onboarding banner anchored cleanly under the top header bar.
	/// </summary>
	public static void RenderOnboardingBanner(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoRect anchorBar,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		if (state.OnboardingDismissed)
			return;

		int step = Math.Clamp(state.OnboardingStep, 0, 2);
		(string Title, string Body) = step switch
		{
			0 => (ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.2")),
			1 => (ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.3"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.4")),
			_ => (ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.5"), ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.6")),
		};

		float bw = MathF.Min(780f, anchorBar.Width - 24f);
		string nextLbl = step < 2 ? ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.next_lbl") : ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.next_lbl.2");
		float nextW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, nextLbl, false, 32f, 88f);
		float skipW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.false"), false, 32f, 60f);
		float estTw = MathF.Max(160f, bw - 34f - nextW - skipW - 20f);
		float titH = MathF.Max(17f, ui.MeasureText(Title.AsSpan(), 12.4f, bold: true).Y);
		float bodyH = MathF.Max(16f, ui.MeasureText(Body.AsSpan(), 11.0f, bold: false, maxWidth: estTw).Y);
		float bh = Math.Clamp(titH + bodyH + 24f, 62f, 92f);
		var card = new EgoRect(anchorBar.Center.X - bw * 0.5f, anchorBar.Bottom + 6f, bw, bh);
		const int z = 240;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, card, 14f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.95f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.97f),
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.82f),
			EgoOrbitalPalette.ChampagneGold,
			borderWidth: 1.35f, frostStrength: 0.16f, zIndex: z);

		// Left accent stripe
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(card.X + 10f, card.Y + 11f, 4f, card.Height - 22f),
			FillColor = EgoOrbitalPalette.ChampagneGold,
			Radius = EgoCornerRadii.All(2f),
			ZIndex = z + 1,
		});

		float btnY = card.Center.Y - 16f;
		float nextX = card.Right - 12f - nextW;
		float skipX = nextX - 8f - skipW;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("onb_next"), new EgoRect(nextX, btnY, nextW, 32f), nextLbl, 0UL, EgoOrbitalPalette.ElectricCyan, false, zIndex: z + 2))
		{
			if (step < 2)
			{
				state.OnboardingStep = step + 1;
			}
			else
			{
				state.OnboardingDismissed = true;
				cb.SetOnboardingDismissed?.Invoke(true);
			}
		}

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("onb_skip"), new EgoRect(skipX, btnY, skipW, 32f), ViewText.Get("ui.exploration.exploration_ego_ui_modals.onboarding_banner.false"), 0UL, EgoOrbitalPalette.BorderDim, false, zIndex: z + 2))
		{
			state.OnboardingDismissed = true;
			cb.SetOnboardingDismissed?.Invoke(true);
		}

		float tx = card.X + 22f;
		float tw = MathF.Max(140f, skipX - tx - 12f);
		ui.DrawBuffer.AddText(new EgoRect(tx, card.Y + 9f, tw, titH + 2f), ui.TextArena.Alloc(Title), 12.4f, EgoOrbitalPalette.ChampagneGold, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		ui.DrawBuffer.AddText(new EgoRect(tx, card.Y + 11f + titH + 2f, tw, MathF.Max(18f, card.Bottom - (card.Y + 11f + titH + 8f))), ui.TextArena.Alloc(Body), 11.0f, EgoOrbitalPalette.TextBright, bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: z + 2);
	}
}
