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
			? $"✦ 保存世界进度 · 角色存档 {characters.Count} 个（无限） · 手动 {usedManual} 个（无限） · 自动上限 10 份"
			: $"✦ 读取世界存档 · 角色存档 {characters.Count} 个（无限） · 手动 {usedManual} 个 · 自动 {usedAuto}/10";
		ui.DrawBuffer.AddText(
			new EgoRect(modal.X + pad, modal.Y + 14f, modal.Width - pad * 2f - 84f, 24f),
			ui.TextArena.Alloc(header), compact ? 13.4f : 15.2f,
			EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f).WithAlpha(p),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 364);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_close"), new EgoRect(modal.Right - pad - 72f, modal.Y + 10f, 72f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadOverlayOpen = false;
			return;
		}

		// Top Mode Strip + 10-Min Auto-Save Countdown + Quick Auto-Save
		float tabY = modal.Y + 46f;
		float tx = modal.X + pad;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_save"), new EgoRect(tx, tabY, 118f, 30f), isSaveMode ? "★ 保存存档" : "保存存档", CyberIcons.PackTextureId(CyberIcon.Save, isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextMuted), isSaveMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 0;
			state.SaveLoadAreaTab = 0;
			state.SaveLoadSlotScroll = 0f;
			if (!string.IsNullOrEmpty(activeCharId) && !string.Equals(viewedCharId, activeCharId, StringComparison.OrdinalIgnoreCase))
				cb.SelectSaveCharacter?.Invoke(activeCharId);
		}
		tx += 126f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_tab_load"), new EgoRect(tx, tabY, 118f, 30f), !isSaveMode ? "★ 读取存档" : "读取存档", CyberIcons.PackTextureId(CyberIcon.BookOpen, !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextMuted), !isSaveMode ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, confirmOpen, zIndex: 365))
		{
			state.SaveLoadModeTab = 1;
			state.SaveLoadSlotScroll = 0f;
		}
		tx += 128f;

		// Quick Auto-Save button on right + 10-minute periodic countdown badge
		float autoNowW = 142f;
		float autoNowX = modal.Right - pad - autoNowW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_auto_now"), new EgoRect(autoNowX, tabY, autoNowW, 30f), "立即自动存档", CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, confirmOpen, zIndex: 365))
			cb.QuickAutoSaveWorld();

		int remSecs = Math.Max(0, catalog?.SecondsUntilNextAutoSave ?? (int)WorldSaveSlotService.PeriodicAutoSaveIntervalSeconds);
		string cdText = $"⏱ 每10分钟自动存档 · 下次 {remSecs / 60:D2}:{remSecs % 60:D2}（上限10份）";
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
			ui.TextArena.Alloc($"① 角色存档 ({characters.Count} · 无限)"),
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
			string modeShort = ch.GameMode == EraWorldGameMode.Story ? "故事" : "自由";
			EgoColor modeCol = ch.GameMode == EraWorldGameMode.Story ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.ElectricCyan;
			var mbR = new EgoRect(cr.Right - 46f, cr.Y + 7f, 38f, 18f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = mbR, FillColor = modeCol.WithAlpha(0.16f * p), BorderColor = modeCol.WithAlpha(0.65f * p), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(5f), ZIndex = 365 });
			ui.DrawBuffer.AddText(new EgoRect(mbR.X + 2f, mbR.Y + 2f, mbR.Width - 4f, 14f), ui.TextArena.Alloc(modeShort), 9.4f, modeCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 366);

			ui.DrawBuffer.AddText(new EgoRect(infoX, cr.Y + 28f, infoW, 15f), ui.TextArena.Alloc($"[{ch.PlayerGenderLabel}] · 第{ch.Day}日 · {ch.DpCoins} DP"), 10.2f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

			float subW = canDelChar ? MathF.Max(60f, infoW - 56f) : infoW;
			ui.DrawBuffer.AddText(new EgoRect(infoX, cr.Y + 47f, subW, 15f), ui.TextArena.Alloc($"手动 {ch.ManualSaveCount} · 自动 {ch.AutoSaveCount}/10"), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

			bool clickedDelete = false;
			if (canDelChar)
			{
				var delBtn = new EgoRect(cr.Right - 56f, cr.Bottom - 28f, 48f, 22f);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_ch_del").Combine(i), delBtn, "删除", 0UL, EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
				{
					clickedDelete = true;
					state.PendingSaveConfirm = new PendingSaveSlotConfirm(
						SlotId: 0,
						IsDelete: true,
						SlotLabel: $"角色档案：{ch.PlayerName} [{ch.PlayerGenderLabel}]",
						DetailSummary: $"包含手动存档 {ch.ManualSaveCount} 个 · 自动存档 {ch.AutoSaveCount}/10 份 · {ch.LocationLabel}",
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
			? $"② 「{selectedChar.PlayerName}」的存档位置  ·  {selectedChar.GameModeLabel}  ·  {selectedChar.LocationLabel}"
			: "② 存档位置";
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
			string newLbl = $"新建手动存档位置（#{nextSlotId:D2} · 无限扩充）";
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
			string manLbl = manualArea ? $"★ 手动存档位置 ({usedManual} · 无限)" : $"手动存档位置 ({usedManual} · 无限)";
			string autoLbl = !manualArea ? $"★ 自动存档 ({usedAuto}/10 · 每10分钟)" : $"自动存档 ({usedAuto}/10 · 每10分钟)";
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
				? "该角色尚无手动存档，点击上方「＋ 新建手动存档位置」即可无限创建新存档。"
				: "该角色当前尚无手动存档，可切换至「自动存档」载入或回到游戏保存。";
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
				float delBtnW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "删除", hasIcon: true, 32f, minW: 74f);
				float priBtnW = isSaveMode
					? ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "覆盖保存", hasIcon: true, 32f, minW: 104f)
					: ExplorationEgoUiViews.MeasureCompactPillWidth(ui, "读取", hasIcon: true, 32f, minW: 84f);
				float rightActionW = slot.Exists ? (priBtnW + delBtnW + 18f) : 12f;
				float midW = MathF.Max(120f, cr.Right - midX - rightActionW - 10f);

				if (slot.Exists)
				{
					string line1 = isCurrentSlot
						? $"{slot.Label} (当前) · 第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel}"
						: $"{slot.Label} · 第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel}";
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 8f, midW, 18f), ui.TextArena.Alloc(line1), 11.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					string line2 = $"{slot.DpCoins} DP · 口碑 {slot.Reputation} · 卡灵 {slot.UnlockedSpiritCount}/{slot.TotalSpiritCount} · 迷宫 F{slot.TowerBestFloor}";
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 30f, midW, 16f), ui.TextArena.Alloc(line2), 10.6f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					string line3 = $"卡组：{slot.StarterDeckName} · {slot.SavedAtText}";
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 50f, midW, 15f), ui.TextArena.Alloc(line3), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 365);

					float btnY = cr.Center.Y - 16f;
					float delX = cr.Right - delBtnW - 10f;
					float priX = delX - priBtnW - 8f;
					string targetChar = string.IsNullOrEmpty(slot.CharacterId) ? viewedCharId : slot.CharacterId;
					string summary = $"{slot.PlayerName} · {slot.Label} · 第 {slot.Day} 日 ({slot.Weekday}) {slot.ClockText} · {slot.LocationLabel}";

					if (isSaveMode)
					{
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_ovw").Combine(slot.SlotId), new EgoRect(priX, btnY, priBtnW, 32f), "覆盖保存", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: false, slot.Label, summary, IsAutoSlot: false, CharacterId: targetChar);

						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_do_del_s").Combine(slot.SlotId), new EgoRect(delX, btnY, delBtnW, 32f), "删除", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: true, slot.Label, summary, IsAutoSlot: false, CharacterId: targetChar);
					}
					else
					{
						EgoId loadId = EgoId.Hash(slot.IsAutoSlot ? "sl_ld_a" : "sl_ld_m").Combine(slot.SlotId);
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, loadId, new EgoRect(priX, btnY, priBtnW, 32f), "读取", CyberIcons.PackTextureId(CyberIcon.Play, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, confirmOpen, zIndex: 366))
						{
							if (cb.LoadFromCharacterSlot is not null)
								cb.LoadFromCharacterSlot(targetChar, slot.SlotId, slot.IsAutoSlot);
							else
								cb.LoadFromWorldSlot(slot.SlotId);
						}

						EgoId delId = EgoId.Hash(slot.IsAutoSlot ? "sl_dl_a" : "sl_dl_m").Combine(slot.SlotId);
						if (ExplorationEgoUiViews.DrawCompactPill(ui, state, delId, new EgoRect(delX, btnY, delBtnW, 32f), "删除", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, confirmOpen, zIndex: 366))
							state.PendingSaveConfirm = new PendingSaveSlotConfirm(slot.SlotId, IsDelete: true, slot.Label, summary, IsAutoSlot: slot.IsAutoSlot, CharacterId: targetChar);
					}
				}
				else
				{
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 18f, midW, 18f), ui.TextArena.Alloc($"{slot.Label} · 尚无自动存档"), 11.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 365);
					ui.DrawBuffer.AddText(new EgoRect(midX, cr.Y + 40f, midW, 16f), ui.TextArena.Alloc("探索期间每 10 分钟自动轮转写入，最多保留 10 份自动档。"), 10.0f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, zIndex: 365);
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
			? "⚠ 确认永久删除角色存档？"
			: (confirm.IsDelete ? "⚠ 确认永久删除存档位置？" : "✦ 确认覆盖已有存档？");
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
			? "删除后无法撤销！该角色下所有手动存档、自动存档及故事模式独立卡盒都将被永久清除。"
			: (confirm.IsDelete
				? "删除后无法撤销，该存档位的世界进度、持有卡池与关系记录将被永久清除。"
				: "确认后将使用当前世界进度替换原存档记录，原存档位内容将被覆盖。");
		ui.DrawBuffer.AddText(
			new EgoRect(dlg.X + 22f, dlg.Y + 138f, dlg.Width - 44f, 36f),
			ui.TextArena.Alloc(warn), 11.4f, confirm.IsDelete ? EgoOrbitalPalette.AlertCrimson.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f) : EgoOrbitalPalette.TextMuted,
			bold: confirm.IsDelete, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: zBase + 4);

		// Bottom Action Row: Safe Cancel on left, Explicit Confirm on right
		float btnY = dlg.Bottom - 54f;
		float btnH = 40f;
		float cancelW = 136f;
		float confirmW = 156f;

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("sl_cfm_cancel"), new EgoRect(dlg.Right - cancelW - confirmW - 34f, btnY, cancelW, btnH), "取消 (Esc)", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.PendingSaveConfirm = null;
			return;
		}

		string confirmLbl = confirm.IsDeleteCharacter ? "永久删除角色" : (confirm.IsDelete ? "永久删除" : "确认覆盖");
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
