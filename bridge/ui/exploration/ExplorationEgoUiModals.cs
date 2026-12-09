using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Modular pure-<see cref="EgoGui"/> modal overlays for EgoPro's Exploration stage:
/// <list type="bullet">
///   <item><b>Pre-Duel Wager Selector</b> (Feature B — 5 wager tiers with clear reward/risk breakdown);</item>
///   <item><b>Starlight Branching Dungeon Duel Tower</b> (Feature C — 10-floor × 3-column DAG + Rest/Treasure/Mystery);</item>
///   <item><b>Card Spirit Summoning &amp; Shop Staff Tab</b> (Feature D — summon/dismiss spirits, batch favorites, assign staff).</item>
/// </list>
/// </summary>
internal static class ExplorationEgoUiModals
{
	// =========================================================================
	// 1. Pre-Duel Wager Selector Modal (Feature B)
	// =========================================================================

	public static void RenderWagerLaunchModal(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		PendingExplorationDuelLaunch? launch = state.PendingWagerLaunch;
		if (launch is null)
			return;

		float p = state.WagerModalProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.74f * p),
			ZIndex = 350,
		});

		IReadOnlyList<DuelWagerDefinition> wagers = EraDuelBridgeService.WagerCatalog;
		float rowH = vpH < 560f ? 44f : 50f;
		float rowGap = vpH < 560f ? 5f : 6f;
		float mw = MathF.Min(640f, vpW - 48f);
		float mh = MathF.Min(78f + wagers.Count * (rowH + rowGap) + 56f, vpH - 36f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.ElectricCyan,
			1.4f, 0.20f, opacity: p, zIndex: 352);

		bool isTag = string.Equals(launch.ModeKey, "tag_2v2", StringComparison.OrdinalIgnoreCase);
		string header = isTag
			? $"2v2 搭档双打 · 联手 {launch.PartnerName} VS {launch.OpponentName}"
			: $"1v1 决斗筹备 · 挑战「{launch.OpponentName}」";
		var hSlice = ui.TextArena.Alloc(header);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 18f, modal.Width - 110f, 24f), hSlice, 16.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 354);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("wg_close"), new EgoRect(modal.Right - 88f, modal.Y + 14f, 68f, 28f), "取消", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false))
		{
			state.PendingWagerLaunch = null;
			return;
		}

		var subSlice = ui.TextArena.Alloc("选择本场对局赌约（可随时保持「切磋对局」零风险开打，或加注博取高额 DP / 罕贵闪卡 / 卡灵唤醒）：");
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 48f, modal.Width - 44f, 18f), subSlice, 11.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 354);

		float y = modal.Y + 74f;
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);

		for (int i = 0; i < wagers.Count; i++)
		{
			DuelWagerDefinition w = wagers[i];
			bool selected = string.Equals(state.SelectedWagerKind, w.Key, StringComparison.OrdinalIgnoreCase);
			EgoColor col = EgoColor.FromHex(w.AccentHex, EgoOrbitalPalette.ElectricCyan);
			var rr = new EgoRect(modal.X + 22f, y, modal.Width - 44f, rowH);
			bool hov = rr.Contains(input.PointerPos);
			ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("wg_opt").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: selected);

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, rr, 14f,
				selected ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
				selected ? col.WithAlpha(0.24f) : EgoOrbitalPalette.ObsidianTop,
				selected || hov ? col : col.WithAlpha(0.36f),
				col, selected ? 1.7f : 1.0f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 353);

			var nmSlice = ui.TextArena.Alloc(selected ? $"★ {w.Label}" : w.Label);
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + 6f, 168f, 18f), nmSlice, 13.0f, (selected ? col : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, zIndex: 354);

			var bdSlice = ui.TextArena.Alloc(w.ShortBadge);
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + rowH - 20f, 140f, 15f), bdSlice, 10.2f, col.WithAlpha(0.88f * p), bold: true, zIndex: 354);

			var rwSlice = ui.TextArena.Alloc($"胜：{w.RewardSummary}");
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 186f, rr.Y + 6f, rr.Width - 202f, 18f), rwSlice, 11.4f, EgoOrbitalPalette.EmeraldGlow.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 354);

			var rkSlice = ui.TextArena.Alloc($"负：{w.RiskSummary}");
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 186f, rr.Y + rowH - 20f, rr.Width - 202f, 16f), rkSlice, 10.8f, (w.Kind == DuelWagerKind.Friendly ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.AlertCrimson).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 354);

			if (hov && input.PointerReleased)
				state.SelectedWagerKind = w.Key;

			y += rowH + rowGap;
		}

		// Bottom Confirm CTA
		DuelWagerDefinition activeW = EraDuelBridgeService.GetWagerDefinition(state.SelectedWagerKind);
		float btnY = modal.Bottom - 50f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("wg_go"), new EgoRect(modal.Right - 206f, btnY, 184f, 36f), $"⚔ 展开决斗 ({activeW.ShortBadge})", CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
			cb.ConfirmWagerLaunch(state.SelectedWagerKind);

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.PendingWagerLaunch = null;
	}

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
		var titleSlice = ui.TextArena.Alloc("✦ 星轨分支迷宫塔 · 10 层 Roguelike 远征（LP 与遗物跨战继承）");
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 16f, modal.Width - 120f, 24f), titleSlice, 16.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 334);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_close"), new EgoRect(modal.Right - 90f, modal.Y + 12f, 70f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false))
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
			var emptyT = ui.TextArena.Alloc("尚未开启迷宫远征");
			ui.DrawBuffer.AddText(new EgoRect(mapPane.X + 20f, mapPane.Center.Y - 34f, mapPane.Width - 40f, 24f), emptyT, 16.0f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 335);
			var emptySub = ui.TextArena.Alloc("点击右侧「开启迷宫塔远征」，携带当前主卡组克隆体踏上 10 层星轨分支高塔！");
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
		var leg = ui.TextArena.Alloc("⚔普通战   ★精锐(遗物)   ⛺休整(回血/删卡)   🎁密匣   ?奇遇   👑塔主   · 点击发光节点推进");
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
		var careerS = ui.TextArena.Alloc($"生涯战绩：登顶 {clears} 次 · 最高第 {bestF} 层 · 总远征 {runs} 次");
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), careerS, 10.6f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 335);
		y += 22f;

		if (ds is null || (!ds.HasActiveRun && !ds.IsCompleted && !ds.IsFailed))
		{
			var descS = ui.TextArena.Alloc("携当前所选卡组的克隆体挑战 10 层星轨高塔：\n• 基本分 (LP) 跨战斗继承，休整营地可回血或精简移除卡组单卡；\n• 击败精锐或开启密匣可拾取星轨遗物（+LP / 起手+1 / 增援王牌）；\n• 登顶击败塔主获丰厚 DP、口碑与 SER 传说闪卡，并触发卡灵共鸣！");
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 128f), descS, 11.6f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 6, zIndex: 335);

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_start_new"), new EgoRect(x, pane.Bottom - 50f, w, 38f), "✦ 开启星轨迷宫塔远征", CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
				cb.DungeonStartRun();
			return;
		}

		// Active / Completed / Failed Run Telemetry (explicitly Tower Run LP inside the Tower modal!)
		float lpRatio = ds.MaxLp > 0 ? Math.Clamp(ds.CurrentLp / (float)ds.MaxLp, 0f, 1f) : 0f;
		EgoColor lpCol = lpRatio > 0.45f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
		var lpLbl = ui.TextArena.Alloc($"远征 LP：{ds.CurrentLp} / {ds.MaxLp}   ·   第 {ds.CurrentFloor}/{ds.TotalFloors} 层   ·   起手 {ds.StartHand} 张");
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

		var deckMeta = ui.TextArena.Alloc($"卡组：{ds.SourceDeckName}（主 {ds.MainDeckCount} / 额外 {ds.ExtraDeckCount}） · 赏金 +{ds.EarnedDp} DP");
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), deckMeta, 10.6f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 335);
		y += 22f;

		// Owned Relics Strip
		if (ds.OwnedRelics.Count > 0)
		{
			string relTxt = "持有遗物：" + string.Join(" · ", ds.OwnedRelics.Select(static r => $"{r.Name}({r.ShortTag})"));
			var relS = ui.TextArena.Alloc(relTxt);
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 30f), relS, 10.4f, EgoOrbitalPalette.ElectricCyan.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 335);
			y += 34f;
		}

		// Inline Sub-Event Panels (Rest Site / Treasure Relic Pick / Mystery Event)
		if (ds.HasActiveRun && string.Equals(ds.PendingEventKind, "rest", StringComparison.Ordinal))
		{
			var rh = ui.TextArena.Alloc("⛺ 星轨休整营地：恢复 LP 或移除 1 张主卡组卡片");
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), rh, 12.2f, EgoOrbitalPalette.EmeraldGlow.WithAlpha(p), bold: true, zIndex: 335);
			y += 24f;

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_rest_heal"), new EgoRect(x, y, w, 32f), "💚 扎营休整：回复 +2200 LP", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, false))
				cb.DungeonRestHeal();
			y += 40f;

			var purgeH = ui.TextArena.Alloc("✂ 或点击下方任意卡片从本次远征卡组精简移除 1 张：");
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), purgeH, 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 335);
			y += 20f;

			int maxShow = Math.Min(6, ds.PurgeableDeckCards.Count);
			for (int i = 0; i < maxShow; i++)
			{
				if (y + 28f > pane.Bottom - 54f) break;
				DungeonDeckCardSummary card = ds.PurgeableDeckCards[i];
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_purge").Combine(card.CardCode), new EgoRect(x, y, w, 26f), $"移除「{card.CardName}」(当前 ×{card.Quantity})", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, false))
					cb.DungeonRestPurgeCard(card.CardCode);
				y += 30f;
			}
		}
		else if (ds.HasActiveRun && string.Equals(ds.PendingEventKind, "treasure", StringComparison.Ordinal))
		{
			var th = ui.TextArena.Alloc("🎁 星辉遗物密匣：请选择 1 件星轨遗物加入远征！");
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
			var mhS = ui.TextArena.Alloc($"❓ 奇遇 · {mys.Title}");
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
				? "🏆 远征登顶凯旋！可随时开启新一轮更高效率的爬塔挑战。"
				: (ds.IsFailed
					? "✖ 本次远征已结束。可点击下方按钮重新构筑整装再出发！"
					: "✦ 请点击左侧发光的下一层可达节点，进入决斗、休整或遗物密匣！");
			var bnS = ui.TextArena.Alloc(banner);
			ui.DrawBuffer.AddText(new EgoRect(x, y, w, 38f), bnS, 11.4f, (ds.IsCompleted ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 335);
			y += 44f;

			var logHdr = ui.TextArena.Alloc("远征日志");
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
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_restart"), new EgoRect(x, botY, w, 34f), "✦ 开启新一轮迷宫远征", CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
				cb.DungeonStartRun();
		}
		else
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("dg_abandon"), new EgoRect(x, botY, 128f, 32f), "撤离本次远征", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, false))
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

		var hdr = ui.TextArena.Alloc($"卡灵召唤名册（已唤醒 {snap.UnlockedSpiritCount}/{snap.TotalSpiritCount}） · 驻店店员 {snap.ShopStaffCount} 人");
		ui.DrawBuffer.AddText(new EgoRect(x, y + 4f, w - 166f, 18f), hdr, 12.2f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 324);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_batch"), new EgoRect(modal.Right - 178f, y - 2f, 154f, 28f), "✦ 一键召唤收藏卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false))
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

			var nm = ui.TextArena.Alloc(sp.IsUnlocked ? sp.Name : $"🔒 {sp.Name}（未唤醒）");
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + 8f, 240f, 18f), nm, 12.6f, (sp.IsUnlocked ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

			string subText = sp.IsUnlocked
				? (!string.IsNullOrEmpty(sp.RoomName) ? $"当前位置：{sp.RoomName}{(sp.AssignedToShop ? " · 🏪 驻店中" : "")}" : "当前在卡片中静候召唤")
				: $"唤醒方式：{sp.StatusText}";
			var stS = ui.TextArena.Alloc(subText);
			ui.DrawBuffer.AddText(new EgoRect(rr.X + 14f, rr.Y + 29f, 280f, 15f), stS, 10.2f, (sp.IsUnlocked ? col : EgoOrbitalPalette.TextMuted).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

			if (sp.IsUnlocked)
			{
				bool inCurRoom = string.Equals(sp.RoomId, snap.RoomId, StringComparison.Ordinal);
				float bx = rr.Right - 10f;

				// [驻店 / 调离]
				bx -= 84f;
				EgoColor stCol = sp.AssignedToShop ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_staff").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 84f, 26f), sp.AssignedToShop ? "🏪 撤回店员" : "🏪 派驻卡店", CyberIcons.PackTextureId(CyberIcon.Crown, stCol), stCol, false))
					cb.ToggleShopStaff(sp.Id);

				// [召唤到房间 / 收回卡片]
				bx -= 92f;
				if (inCurRoom)
				{
					if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_dismiss").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 86f, 26f), "↩ 收回卡中", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.BorderDim, false))
						cb.DismissSpirit(sp.Id);
				}
				else
				{
					if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_summon").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 86f, 26f), "✦ 召唤现身", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false))
					{
						cb.SummonSpirit(sp.Id);
						state.CharInfoOverlayOpen = false;
					}
				}

				// [★ 收藏]
				bx -= 66f;
				EgoColor fCol = sp.IsFavorite ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted;
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sp_fav").Combine(i), new EgoRect(bx, rr.Center.Y - 13f, 60f, 26f), sp.IsFavorite ? "★已藏" : "☆收藏", 0UL, fCol, false))
					cb.ToggleFavoriteNpc(sp.Id);
			}

			y += rowH + 7f;
		}

		// Also allow assigning city NPCs as Card Shop Staff right below if space remains!
		IReadOnlyList<TargetNpcSnapshot> allUnlocked = snap.AllRosterNpcs ?? [];
		if (y + 30f < modal.Bottom - 16f && allUnlocked.Count > 0)
		{
			var sh = ui.TextArena.Alloc("街区伙伴卡店派遣（派遣后自动驻守旗舰卡店、提升客流与出价，次日自动创收 DP）：");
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
	// 4. World Multi-Slot Save/Load Modal (eraOCG2 TITLE_SAVEGAME / LOADGAME)
	// =========================================================================

	public static void RenderWorldSaveLoadModal(
		EgoUi ui,
		ExplorationEgoUiState state,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.SaveLoadOverlayProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.78f * p),
			ZIndex = 360,
		});

		float mw = MathF.Min(940f, vpW - 44f);
		float mh = MathF.Min(644f, vpH - 42f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.22f, opacity: p, zIndex: 362);

		WorldSaveSlotCatalog? catalog = state.WorldSaveCatalog;
		int usedManual = catalog?.ManualSlots.Count(static s => s.Exists) ?? 0;
		int usedAuto = catalog?.AutoSlots.Count(static s => s.Exists) ?? 0;
		bool isSaveMode = state.SaveLoadModeTab == 0;
		bool showingManual = isSaveMode || state.SaveLoadAreaTab == 0;
		bool confirmOpen = state.PendingSaveConfirm is not null;

		string header = isSaveMode
			? $"✦ 保存世界进度（10 页 × 10 槽位 · 已存 {usedManual}/{WorldSaveSlotService.ManualSlotCount} 手动档）"
			: $"✦ 读取世界存档（手动 {usedManual}/{WorldSaveSlotService.ManualSlotCount} · 自动 {usedAuto}/{WorldSaveSlotService.AutoRollingSlotCount + 1}）";
		var hSlice = ui.TextArena.Alloc(header);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 16f, modal.Width - 120f, 24f), hSlice, 15.6f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_close"), new EgoRect(modal.Right - 90f, modal.Y + 12f, 70f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadOverlayOpen = false;
			return;
		}

		// Mode + Area Tab Strip
		float tabY = modal.Y + 50f;
		float tx = modal.X + 22f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_save"), new EgoRect(tx, tabY, 126f, 30f), isSaveMode ? "★ 保存存档" : "保存存档", CyberIcons.PackTextureId(CyberIcon.Save, isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted), isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 0;
			state.SaveLoadAreaTab = 0;
		}
		tx += 134f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_load"), new EgoRect(tx, tabY, 126f, 30f), !isSaveMode ? "★ 读取存档" : "读取存档", CyberIcons.PackTextureId(CyberIcon.BookOpen, !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextMuted), !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 1;
		}
		tx += 144f;

		if (!isSaveMode)
		{
			bool manualArea = state.SaveLoadAreaTab == 0;
			string manLbl = manualArea ? "★ 一般区域 (10页)" : "一般区域 (10页)";
			string autoLbl = !manualArea ? "★ 自动保存 (10槽)" : "自动保存 (10槽)";
			float manW = MathF.Max(156f, ui.MeasureText(manLbl.AsSpan(), 12.0f, bold: true).X + 24f);
			float autoW = MathF.Max(156f, ui.MeasureText(autoLbl.AsSpan(), 12.0f, bold: true).X + 24f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_area_man"), new EgoRect(tx, tabY, manW, 30f), manLbl, 0UL, manualArea ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
				state.SaveLoadAreaTab = 0;
			tx += manW + 8f;

			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_area_auto"), new EgoRect(tx, tabY, autoW, 30f), autoLbl, 0UL, !manualArea ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
				state.SaveLoadAreaTab = 1;
		}
		else
		{
			var hint = ui.TextArena.Alloc("支持 10 页共 100 个独立手动槽位 (01–100)；滚轮或点击下方页码快速翻页。");
			ui.DrawBuffer.AddText(new EgoRect(tx, tabY + 7f, modal.Right - tx - 178f, 18f), hint, 10.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);
		}

		// Quick Auto-Save trigger button on right
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_auto_now"), new EgoRect(modal.Right - 170f, tabY, 148f, 30f), "快速自动存档", CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, confirmOpen, zIndex: 365))
			cb.QuickAutoSaveWorld();

		// Multi-Page Selector Ribbon (10 Pages: P1 01-10 .. P10 91-100, with occupied indicator dots + wheel paging!)
		int pageCount = WorldSaveSlotService.ManualPageCount;
		int slotsPerPage = WorldSaveSlotService.SlotsPerPage;
		state.SaveLoadPageIndex = Math.Clamp(state.SaveLoadPageIndex, 0, pageCount - 1);

		float pagerY = tabY + 38f;
		float pagerH = 38f;
		float gridY = pagerY + pagerH + 8f;

		if (showingManual)
		{
			// Support mouse wheel over the modal to flip pages effortlessly
			if (!confirmOpen && ui.TryConsumeScrollWheel(modal, out EgoVec2 wheelDelta) && MathF.Abs(wheelDelta.Y) > 0.1f)
			{
				int dir = wheelDelta.Y < 0f ? 1 : -1;
				state.SaveLoadPageIndex = (state.SaveLoadPageIndex + dir + pageCount) % pageCount;
			}

			var pagerBg = new EgoRect(modal.X + 22f, pagerY, modal.Width - 44f, pagerH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = pagerBg,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.68f * p),
				BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = 363,
			});

			int rangeStart = state.SaveLoadPageIndex * slotsPerPage + 1;
			int rangeEnd = rangeStart + slotsPerPage - 1;
			string rangeTxt = $"第 {state.SaveLoadPageIndex + 1}/{pageCount} 页 ({rangeStart:D2}–{rangeEnd:D2})";
			bool compactPager = pagerBg.Width < 760f || ui.Input.IsTouchMode;

			if (compactPager)
			{
				// Spacious Touch / Compact Pager: [‹ 上一页]  第 X/10 页 (01–10)  [下一页 ›]
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_pg_prev"), new EgoRect(pagerBg.X + 6f, pagerBg.Y + 4f, 108f, 30f), "‹ 上一页", 0UL, EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 365))
					state.SaveLoadPageIndex = (state.SaveLoadPageIndex + pageCount - 1) % pageCount;

				float rTxtH = MathF.Max(15f, ui.MeasureText(rangeTxt.AsSpan(), 12.0f, bold: true, monospace: true).Y);
				ui.DrawBuffer.AddText(new EgoRect(pagerBg.X + 120f, pagerBg.Center.Y - rTxtH * 0.5f, MathF.Max(80f, pagerBg.Width - 240f), rTxtH + 2f), ui.TextArena.Alloc(rangeTxt), 12.0f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 365);

				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_pg_next"), new EgoRect(pagerBg.Right - 114f, pagerBg.Y + 4f, 108f, 30f), "下一页 ›", 0UL, EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 365))
					state.SaveLoadPageIndex = (state.SaveLoadPageIndex + 1) % pageCount;
			}
			else
			{
				float px = pagerBg.X + 6f;
				float prevW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "‹ 上页", hasIcon: false, 30f, minW: 66f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_pg_prev"), new EgoRect(px, pagerBg.Y + 4f, prevW, 30f), "‹ 上页", 0UL, EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 365))
					state.SaveLoadPageIndex = (state.SaveLoadPageIndex + pageCount - 1) % pageCount;
				px += prevW + 6f;

				// 10 Numbered Page Buttons [P1]..[P10] (upgraded to 30px height + touch slop!)
				const float pgBtnGap = 5f;
				float nextW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "下页 ›", hasIcon: false, 30f, minW: 66f);
				float rangeReserve = MathF.Max(148f, ui.MeasureText(rangeTxt.AsSpan(), 10.6f, bold: true, monospace: true).X + 16f);
				float pageBtnZoneW = MathF.Max(340f, pagerBg.Width - (px - pagerBg.X) - nextW - rangeReserve - 16f);
				float pgBtnW = Math.Clamp((pageBtnZoneW - pgBtnGap * (pageCount - 1)) / pageCount, 34f, 54f);

				for (int pg = 0; pg < pageCount; pg++)
				{
					bool isCurPg = pg == state.SaveLoadPageIndex;
					bool pageHasSave = false;
					if (catalog is not null)
					{
						int startIdx = pg * slotsPerPage;
						int endIdx = Math.Min(catalog.ManualSlots.Count, startIdx + slotsPerPage);
						for (int k = startIdx; k < endIdx; k++)
						{
							if (catalog.ManualSlots[k].Exists) { pageHasSave = true; break; }
						}
					}

					var pr = new EgoRect(px, pagerBg.Y + 4f, pgBtnW, 30f);
					bool hov = !confirmOpen && pr.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
					EgoColor pCol = isCurPg ? EgoOrbitalPalette.ChampagneGold : (pageHasSave ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = pr,
						FillColor = (isCurPg ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill)).WithAlpha(p),
						BorderColor = isCurPg || hov ? pCol.WithAlpha(p) : pCol.WithAlpha((pageHasSave ? 0.60f : 0.35f) * p),
						BorderWidth = isCurPg ? 1.5f : 1.0f,
						Radius = EgoCornerRadii.All(8f),
						ZIndex = 364,
					});

					string pTxt = $"P{pg + 1}";
					float pTxtH = MathF.Max(13f, ui.MeasureText(pTxt.AsSpan(), 11.0f, bold: isCurPg || pageHasSave, monospace: true).Y);
					ui.DrawBuffer.AddText(new EgoRect(pr.X + 2f, pr.Center.Y - pTxtH * 0.5f, pr.Width - 4f, pTxtH + 2f), ui.TextArena.Alloc(pTxt), 11.0f, (isCurPg ? EgoOrbitalPalette.ChampagneGold : (pageHasSave ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted)).WithAlpha(p), bold: isCurPg || pageHasSave, textAlign: EgoAlign.Center, monospace: true, zIndex: 365);

					// Subtle glowing cyan dot on pages containing saved worlds
					if (pageHasSave)
					{
						ui.DrawBuffer.AddRect(new EgoDrawCmd
						{
							Kind = EgoDrawCmdKind.SdfRect,
							Rect = new EgoRect(pr.Right - 8f, pr.Y + 4f, 4.5f, 4.5f),
							FillColor = (isCurPg ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan).WithAlpha(p),
							Radius = EgoCornerRadii.All(2.5f),
							ZIndex = 366,
						});
					}

					if (hov && ui.Input.PointerReleased)
						state.SaveLoadPageIndex = pg;
					px += pgBtnW + pgBtnGap;
				}

				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_pg_next"), new EgoRect(px + 2f, pagerBg.Y + 4f, nextW, 30f), "下页 ›", 0UL, EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 365))
					state.SaveLoadPageIndex = (state.SaveLoadPageIndex + 1) % pageCount;

				float rTxtH = MathF.Max(14f, ui.MeasureText(rangeTxt.AsSpan(), 10.6f, bold: true, monospace: true).Y);
				ui.DrawBuffer.AddText(new EgoRect(pagerBg.Right - rangeReserve - 6f, pagerBg.Center.Y - rTxtH * 0.5f, rangeReserve, rTxtH + 2f), ui.TextArena.Alloc(rangeTxt), 10.6f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 365);
			}
		}
		else
		{
			var autoBanner = new EgoRect(modal.X + 22f, pagerY, modal.Width - 44f, pagerH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = autoBanner,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.68f * p),
				BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.45f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = 363,
			});
			const string autoHint = "自动保存区域：包含最新自动存档 (#AUTO) 及 9 个循环轮转自动档 (A01–A09)，就寝/切区/返回大厅自动更新。";
			float aH = MathF.Max(15f, ui.MeasureText(autoHint.AsSpan(), 10.8f, bold: false).Y);
			ui.DrawBuffer.AddText(new EgoRect(autoBanner.X + 14f, autoBanner.Center.Y - aH * 0.5f, autoBanner.Width - 28f, aH + 2f), ui.TextArena.Alloc(autoHint), 10.8f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);
		}

		// Slot Grid (2 Columns × 5 Rows = 10 Spacious Cards per Page!)
		IReadOnlyList<WorldSaveSlotMeta> allSlots = catalog is null
			? []
			: (showingManual ? catalog.ManualSlots : catalog.AutoSlots);
		int sliceOffset = showingManual ? state.SaveLoadPageIndex * slotsPerPage : 0;
		int sliceCount = showingManual ? Math.Min(slotsPerPage, Math.Max(0, allSlots.Count - sliceOffset)) : Math.Min(10, allSlots.Count);

		float gridW = modal.Width - 44f;
		const float colGap = 12f;
		const float rowGap = 10f;
		float cardW = (gridW - colGap) * 0.5f;
		float cardH = MathF.Min(88f, (modal.Bottom - gridY - 16f - rowGap * 4f) / 5f);
		int activeSlotId = catalog?.ActiveSlotId ?? 0;

		for (int i = 0; i < sliceCount; i++)
		{
			WorldSaveSlotMeta slot = allSlots[sliceOffset + i];
			int col = i % 2;
			int row = i / 2;
			float cx = modal.X + 22f + col * (cardW + colGap);
			float cy = gridY + row * (cardH + rowGap);
			if (cy + cardH > modal.Bottom - 10f)
				break;

			var cr = new EgoRect(cx, cy, cardW, cardH);
			bool isCurrentSlot = activeSlotId > 0 && slot.SlotId == activeSlotId;
			EgoColor accent = slot.IsAutoSlot
				? (slot.SlotId == WorldSaveSlotService.LatestAutoSlotId ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.SoftCyan)
				: (isCurrentSlot ? EgoOrbitalPalette.ChampagneGold : (slot.Exists ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim));

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, cr, 14f,
				slot.Exists ? EgoOrbitalPalette.ObsidianPill : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.75f),
				EgoOrbitalPalette.ObsidianTop,
				accent.WithAlpha(slot.Exists ? 0.58f : 0.32f),
				accent, isCurrentSlot ? 1.5f : 1.0f, 0f, opacity: p, zIndex: 363);

			// Top line: Slot Label + Mode Tag + SavedAt
			string badge = isCurrentSlot
				? $"{slot.Label} · 当前档位"
				: (slot.Exists ? $"{slot.Label} · {slot.GameModeLabel}" : $"{slot.Label} · 空槽位");
			var bSlice = ui.TextArena.Alloc(badge);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 12f, cr.Y + 8f, cr.Width - 138f, 17f), bSlice, 11.4f, accent.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);

			if (slot.Exists)
			{
				var tSlice = ui.TextArena.Alloc(slot.SavedAtText);
				ui.DrawBuffer.AddText(new EgoRect(cr.Right - 132f, cr.Y + 9f, 120f, 15f), tSlice, 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.End, monospace: true, zIndex: 364);

				string locTxt = $"第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel}";
				var lSlice = ui.TextArena.Alloc(locTxt);
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 12f, cr.Y + 29f, cr.Width - 122f, 17f), lSlice, 11.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);

				string statTxt = $"{slot.PlayerName} [{slot.PlayerGenderLabel}] · {slot.DpCoins} DP · 口碑 {slot.Reputation} · 卡灵 {slot.UnlockedSpiritCount}";
				var sSlice = ui.TextArena.Alloc(statTxt);
				float bottomReserveW = isSaveMode ? 132f : 194f;
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 12f, cr.Y + 51f, MathF.Max(120f, cr.Width - bottomReserveW), 16f), sSlice, 10.2f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);
			}
			else
			{
				var emptySlice = ui.TextArena.Alloc(isSaveMode ? "点击右侧「保存至此」写入完整世界档案" : "暂无存档记录");
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 12f, cr.Y + 36f, cr.Width - 124f, 18f), emptySlice, 11.0f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);
			}

			// Right Action Buttons (H5 Error Prevention: full clear "删除" label + 12px safety gap from "读取" + explicit confirmation!)
			float btnY = cr.Bottom - 38f;
			if (isSaveMode)
			{
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_save").Combine(slot.SlotId), new EgoRect(cr.Right - 118f, btnY, 106f, 32f), slot.Exists ? "覆盖保存" : "保存至此", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, confirmOpen, zIndex: 365))
				{
					if (slot.Exists)
					{
						string summary = $"第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel} · {slot.DpCoins} DP";
						state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: false, slot.Label, summary);
					}
					else
					{
						cb.SaveToWorldSlot(slot.SlotId);
					}
				}
			}
			else if (slot.Exists)
			{
				// Centered full-label [🗑 删除] (76×32) separated by 12px from primary [▶ 读取] (82×32)
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_del").Combine(slot.SlotId), new EgoRect(cr.Right - 86f, btnY, 76f, 32f), "删除", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 365))
				{
					string summary = $"第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel} · {slot.DpCoins} DP";
					state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: true, slot.Label, summary);
				}

				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_load").Combine(slot.SlotId), new EgoRect(cr.Right - 180f, btnY, 82f, 32f), "读取", CyberIcons.PackTextureId(CyberIcon.Play, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 365))
					cb.LoadFromWorldSlot(slot.SlotId);
			}
		}

		if (confirmOpen)
		{
			RenderSaveSlotConfirmOverlay(ui, state, vpW, vpH, in cb);
			return;
		}

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.SaveLoadOverlayOpen = false;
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

		float dw = MathF.Min(480f, vpW - 40f);
		float dh = 236f;
		var dlg = new EgoRect((vpW - dw) * 0.5f, (vpH - dh) * 0.5f, dw, dh);
		EgoColor accent = confirm.IsDelete ? EgoOrbitalPalette.AlertCrimson : EgoOrbitalPalette.ChampagneGold;

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dlg, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			accent, accent, 1.6f, 0.22f, zIndex: zBase + 2);

		string title = confirm.IsDelete ? "⚠ 确认永久删除存档？" : "✦ 确认覆盖已有存档？";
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

		string warn = confirm.IsDelete
			? "删除后无法撤销，该槽位的世界进度、卡灵与关系记录将被永久清除。"
			: "确认后将使用当前世界进度替换原存档记录，原槽位内容将被覆盖。";
		ui.DrawBuffer.AddText(
			new EgoRect(dlg.X + 22f, dlg.Y + 138f, dlg.Width - 44f, 34f),
			ui.TextArena.Alloc(warn), 11.4f, confirm.IsDelete ? EgoOrbitalPalette.AlertCrimson.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f) : EgoOrbitalPalette.TextMuted,
			bold: confirm.IsDelete, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: zBase + 4);

		// Bottom Action Row: Safe Cancel on left, Explicit Confirm on right (generous 40px height!)
		float btnY = dlg.Bottom - 54f;
		float btnH = 40f;
		float cancelW = 136f;
		float confirmW = 148f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_cfm_cancel"), new EgoRect(dlg.Right - cancelW - confirmW - 34f, btnY, cancelW, btnH), "取消 (Esc)", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.PendingSaveConfirm = null;
			return;
		}

		string confirmLbl = confirm.IsDelete ? "永久删除" : "确认覆盖";
		CyberIcon confirmIcon = confirm.IsDelete ? CyberIcon.Trash2 : CyberIcon.Save;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_cfm_ok"), new EgoRect(dlg.Right - confirmW - 22f, btnY, confirmW, btnH), confirmLbl, CyberIcons.PackTextureId(confirmIcon, accent), accent, false, zIndex: zBase + 5))
		{
			int targetSlotId = confirm.SlotId;
			bool doDelete = confirm.IsDelete;
			state.PendingSaveConfirm = null;
			if (doDelete)
				cb.DeleteWorldSlot(targetSlotId);
			else
				cb.SaveToWorldSlot(targetSlotId);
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
			ui.TextArena.Alloc("✦ 快捷键总览与操作指南  [F1 / ?]"),
			16.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("hlp_close"), new EgoRect(modal.Right - 92f, modal.Y + 12f, 70f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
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
			("W A S D / ↑↓←→", "在当前街区房间网格中自由移动"),
			("M", "打开 / 关闭 肉鸽大区星图与跨城航线"),
			("K", "进入星辉卡店（拆包进货 / 上架 / 接待牌客）"),
			("I / C", "打开角色情报档案 / 卡灵召唤与驻店管理"),
			("T", "开启或继续 10 层星轨迷宫爬塔远征"),
			("G", "切换全员互动模式 / 单人焦点互动"),
			("1 – 8", "直接触发对应编号 Era 行动指令"),
			("鼠标右键", "呼出星环快捷指令轮盘"),
		];

		ReadOnlySpan<(string Key, string Desc)> modeAndUxKeys =
		[
			("F2", "一键循环切换 剧场 / 书卷 / 经典 模式"),
			("Q / E", "书卷模式翻页行动分类标签"),
			("1–5 / Shift / Ctrl", "书卷模式 5×3 热键矩阵直达 15 项行动"),
			("Space / Enter", "推进 VN 剧场对话或快进打字机"),
			("H", "剧场模式隐藏界面，纯净观赏立绘与原画"),
			("Tab / 方向键", "2D 空间焦点环键盘 / 手柄无障碍导航"),
			("Esc / 返回键", "逐层关闭当前浮层、菜单或确认弹窗"),
			("F1 / ?", "随时呼出本快捷键与操作总览"),
		];

		DrawShortcutGroup(ui, leftX, topY, colW, "探索、卡店与迷宫", EgoOrbitalPalette.ElectricCyan, exploreKeys, p, zBase + 4);
		if (twoCol)
			DrawShortcutGroup(ui, rightX, topY, colW, "剧场、书卷与无障碍", EgoOrbitalPalette.ChampagneGold, modeAndUxKeys, p, zBase + 4);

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
			ui.TextArena.Alloc("提示：右上角「系统」菜单支持随时热切换 6 套明暗主题与减弱动态效果。"),
			11.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		string tourLbl = "重播 3 步新手引导";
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
			0 => ("欢迎来到星辉城 · 1/3：探索与互动", "点在场角色或底部行动格聊天、同行与决斗；顶栏随时切换「剧场 / 书卷 / 经典」。"),
			1 => ("2/3：星辉卡店与卡组构筑", "按 [K] 或点顶栏「卡店」拆包上架、接待牌客；点「卡组构筑」随时调整出战卡组。"),
			_ => ("3/3：快捷键、主题与无障碍", "随时按 [F1] 查看全部快捷键；点右上角「系统」一键切换 6 套明暗主题与减弱动效。"),
		};

		float bw = MathF.Min(780f, anchorBar.Width - 24f);
		string nextLbl = step < 2 ? "下一步 ›" : "完成引导";
		float nextW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, nextLbl, false, 32f, 88f);
		float skipW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "跳过", false, 32f, 60f);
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

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("onb_skip"), new EgoRect(skipX, btnY, skipW, 32f), "跳过", 0UL, EgoOrbitalPalette.BorderDim, false, zIndex: z + 2))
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
