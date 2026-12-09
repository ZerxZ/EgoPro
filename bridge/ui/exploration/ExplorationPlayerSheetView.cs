using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Unified Player Character Sheet (<c>玩家人物档案 · eraOCG2 MASTER PRINT_STATE</c>).
/// Displays the independent Player profile (never hardcoded to an NPC), live 4-gender switcher,
/// Stamina/Spirit/Mood/Exploration bars, eraOCG2 Key Items (<c>所持有的宝物</c>) &amp; Outfit tags (<c>当前服装</c>),
/// Career KPIs, <c>[素質 / 称号]</c>, active Main Deck, and Top Character Bonds with click-to-jump into Character Dossier.
/// </summary>
internal static class ExplorationPlayerSheetView
{
	private static readonly (EraGender Gender, string Label)[] s_genders =
	[
		(EraGender.Male, "男性"),
		(EraGender.Female, "女性"),
		(EraGender.Futanari, "扶她"),
		(EraGender.Genderless, "无性别"),
	];

	private static float s_midScroll;

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.PlayerSheetOverlayProgress;
		EgoRect safe = ui.Input.SafeViewportRect;
		bool compact = safe.Height < 520f || safe.Width < 960f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.76f * p),
			ZIndex = 320,
		});

		float mw = MathF.Min(1120f, safe.Width - (compact ? 14f : 36f));
		float mh = MathF.Min(680f, safe.Height - (compact ? 12f : 32f));
		var modal = new EgoRect(safe.X + (safe.Width - mw) * 0.5f, safe.Y + (safe.Height - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, compact ? 14f : 20f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.22f, opacity: p, zIndex: 322);

		float pad = compact ? 12f : 18f;
		float hdrY = modal.Y + (compact ? 8f : 12f);
		float btnH = compact ? 28f : 32f;

		// Top-Right Action Buttons (measured widths + pointer consumption so switching never bounces!)
		float rx = modal.Right - pad;
		string closeLbl = compact ? "关闭" : "关闭 [Esc]";
		float closeW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, closeLbl, hasIcon: true, btnH, minW: 72f);
		rx -= closeW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_close"), new EgoRect(rx, hdrY, closeW, btnH), closeLbl, CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			return;
		}

		string charLbl = compact ? "人物情报" : "人物情报图鉴 [I]";
		float charW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, charLbl, hasIcon: true, btnH, minW: 112f);
		rx -= (charW + 8f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_to_chara"), new EgoRect(rx, hdrY, charW, btnH), charLbl, CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
			return;
		}

		// Header Title
		string hdr = $"✦ 玩家人物档案 (MASTER · [-1]) · {snap.PlayerName} [{snap.PlayerGenderLabel}]";
		float hdrFz = compact ? 13.8f : 15.8f;
		float hdrH = MathF.Max(hdrFz + 3f, ui.MeasureText(hdr.AsSpan(), hdrFz, bold: true).Y);
		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + pad, hdrY + (btnH - hdrH) * 0.5f, MathF.Max(140f, rx - modal.X - pad - 10f), hdrH + 2f), ui.TextArena.Alloc(hdr), hdrFz, goldCol.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		// Responsive 3-Column (or 2-Column on compact) RPG Character Sheet
		float contentY = hdrY + btnH + (compact ? 8f : 12f);
		float contentH = MathF.Max(140f, modal.Bottom - contentY - pad);
		float gap = compact ? 8f : 14f;
		bool showRight = modal.Width >= 820f;
		float leftW = compact ? MathF.Min(212f, modal.Width * 0.27f) : 264f;
		float rightW = showRight ? (compact ? MathF.Min(236f, modal.Width * 0.28f) : 306f) : 0f;
		float midW = MathF.Max(220f, modal.Width - pad * 2f - leftW - rightW - gap * (showRight ? 2f : 1f));

		var leftPane = new EgoRect(modal.X + pad, contentY, leftW, contentH);
		var midPane = new EgoRect(leftPane.Right + gap, contentY, midW, contentH);
		RenderLeftIdentityColumn(ui, state, snap, leftPane, compact, p, in cb);
		RenderCenterVitalsAndTalentsColumn(ui, state, snap, midPane, compact, p);

		if (showRight)
		{
			var rightPane = new EgoRect(midPane.Right + gap, contentY, rightW, contentH);
			RenderRightDeckAndBondsColumn(ui, state, snap, rightPane, compact, p, in cb);
		}

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.PlayerSheetOverlayOpen = false;
	}

	private static void RenderLeftIdentityColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f), EgoOrbitalPalette.ChampagneGold,
			1.2f, 0f, opacity: p, zIndex: 323);

		float px = pane.X + (compact ? 10f : 14f);
		float pw = pane.Width - (compact ? 20f : 28f);
		float y = pane.Y + (compact ? 10f : 16f);

		// Orbital Emblem Avatar
		float ringSz = compact ? 64f : 96f;
		var ringR = new EgoRect(pane.Center.X - ringSz * 0.5f, y, ringSz, ringSz);
		string mono = !string.IsNullOrWhiteSpace(snap.PlayerName) ? snap.PlayerName.Trim()[..1] : "玩";
		EgoOrbitalPrimitives.DrawRingGauge(
			ui, ringR,
			Math.Clamp(snap.Stamina / (float)Math.Max(1, snap.MaxStamina), 0.1f, 1f),
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			mono, "MASTER", compact ? 4f : 5.2f, drawOuterTicks: !compact, primaryFontSize: compact ? 22f : 32f, opacity: p, zIndex: 325);
		y = ringR.Bottom + (compact ? 6f : 10f);

		ui.DrawBuffer.AddText(new EgoRect(px, y, pw, 22f), ui.TextArena.Alloc(snap.PlayerName), compact ? 15.0f : 17.5f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		y += compact ? 22f : 26f;

		// Duelist Rank Title Pill
		var rkR = new EgoRect(px + 8f, y, pw - 16f, 22f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = rkR, FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.18f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.75f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(11f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(rkR.X + 4f, rkR.Y + 3f, rkR.Width - 8f, 16f), ui.TextArena.Alloc($"★ {snap.DuelistRankTitle}"), 10.6f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		y += compact ? 28f : 34f;

		// Live 4-Gender System Switcher (AGENTS.md 3.5: Male / Female / Futanari / Genderless)
		ui.DrawBuffer.AddText(new EgoRect(px, y, pw, 15f), ui.TextArena.Alloc("主角性别（四性别体系）"), 10.0f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p), bold: true, zIndex: 325);
		y += 19f;

		float gW = (pw - 6f) * 0.5f;
		float gH = compact ? 24f : 26f;
		for (int i = 0; i < s_genders.Length; i++)
		{
			var (g, gLbl) = s_genders[i];
			int col = i % 2;
			int row = i / 2;
			bool active = string.Equals(snap.PlayerGenderLabel, gLbl, StringComparison.Ordinal);
			var gr = new EgoRect(px + col * (gW + 6f), y + row * (gH + 5f), gW, gH);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_gen").Combine(i), gr, active ? $"★ {gLbl}" : gLbl, 0UL, active ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, false, zIndex: 326))
				cb.ChangePlayerGender(g);
		}
		y += (gH + 5f) * 2f + 8f;

		// Location & Current Outfit Box
		float botBtnH = compact ? 26f : 30f;
		float bY = pane.Bottom - botBtnH - (compact ? 8f : 12f);
		float locAvailH = bY - y - 8f;
		if (locAvailH >= 54f)
		{
			var locBox = new EgoRect(px, y, pw, MathF.Min(116f, locAvailH));
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = locBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.90f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 6f, locBox.Width - 16f, 16f), ui.TextArena.Alloc($"所在：{snap.CurrentCityName} · {snap.DistrictName}"), 10.4f, EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 25f, locBox.Width - 16f, 16f), ui.TextArena.Alloc($"房间：{snap.RoomName} · 第{snap.Day}日 {snap.ClockText}"), 9.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			if (locBox.Height >= 76f)
			{
				IReadOnlyList<string> outfits = snap.PlayerOutfitTags is { Count: > 0 } ? snap.PlayerOutfitTags : ["都市休闲夹克", "决斗者衬衫", "卡盒腰包"];
				string outfitLine = "服装：" + string.Join(" ", outfits.Take(3).Select(static o => $"[{o}]"));
				ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 46f, locBox.Width - 16f, locBox.Height - 52f), ui.TextArena.Alloc(outfitLine), 9.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 325);
			}
		}

		// Bottom Quick World Map + Save Buttons
		float bW = (pw - 6f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_map"), new EgoRect(px, bY, bW, botBtnH), "大地图", CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.TransitOverlayOpen = true;
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_save"), new EgoRect(px + bW + 6f, bY, bW, botBtnH), "存档", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.SaveProgress();
		}
	}

	private static void RenderCenterVitalsAndTalentsColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		bool compact,
		float p)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1.1f, 0f, opacity: p, zIndex: 323);

		var vp = new EgoRect(pane.X + 12f, pane.Y + 10f, pane.Width - 24f, pane.Height - 20f);
		float cw = vp.Width - 8f;

		// Total scrollable content height (ensures 900x412 & 1.58x NEVER clip!)
		const float estimatedTotalH = 540f;
		float maxScroll = MathF.Max(0f, estimatedTotalH - vp.Height);
		if (ui.TryConsumeScrollWheel(vp, out EgoVec2 wheel))
			s_midScroll -= wheel.Y * 44f;
		s_midScroll = Math.Clamp(s_midScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(vp);
		float x = vp.X;
		float y = vp.Y - s_midScroll;

		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		EgoColor cyanCol = EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		EgoColor roseCol = EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);

		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 18f), ui.TextArena.Alloc("□ 主角状态与基础参数 (BASE & VITAL) □"), 11.2f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), "体力 (STA)", $"{snap.Stamina} / {snap.MaxStamina}", snap.Stamina / (float)Math.Max(1, snap.MaxStamina), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		y += 30f;
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), "气力 (ENE)", $"{snap.Spirit} / {snap.MaxSpirit}", snap.Spirit / (float)Math.Max(1, snap.MaxSpirit), EgoOrbitalPalette.SoftCyan, EgoOrbitalPalette.RoseOrbit, p);
		y += 30f;
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), "心境 (MOOD)", $"{snap.Mood} / 100", snap.Mood / 100f, EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.EmeraldGlow, p);
		y += 30f;
		float expRatio = snap.VisitedRoomCount / (float)Math.Max(1, snap.TotalRoomCount);
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), "开放世界探索度", $"{snap.VisitedRoomCount}/{snap.TotalRoomCount} ({(int)MathF.Round(expRatio * 100f)}%)", expRatio, EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold, p);
		y += 36f;

		// 6 Career KPI Cards (2×3 Grid)
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 18f), ui.TextArena.Alloc("□ 生涯实绩与经济档案 (CAREER STATS) □"), 11.2f, cyanCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		int winRate = snap.DuelsPlayed > 0 ? (int)MathF.Round(snap.DuelsWon * 100f / snap.DuelsPlayed) : 0;
		int towerClears = state.DungeonSnapshot?.TotalClears ?? 0;
		int towerBest = state.DungeonSnapshot?.BestFloorReached ?? 0;
		int cityCount = snap.Cities?.Count ?? 3;

		(string Title, string Val, EgoColor Col)[] kpis =
		[
			("持有资金", $"{snap.DpCoins} DP", EgoOrbitalPalette.ChampagneGold),
			("街区口碑", $"{snap.Reputation} 声望", EgoOrbitalPalette.ElectricCyan),
			("决斗战绩", $"{snap.DuelsWon}胜/{snap.DuelsPlayed}场 ({winRate}%)", EgoOrbitalPalette.EmeraldGlow),
			("迷宫高塔", $"登顶{towerClears} · 最高F{towerBest}", EgoOrbitalPalette.RoseOrbit),
			("已唤醒卡灵", $"{snap.UnlockedSpiritCount} / {snap.TotalSpiritCount}", EgoOrbitalPalette.ChampagneGold),
			("开放世界", $"{cityCount} 都市 · 同行{snap.PartyCount}人", EgoOrbitalPalette.SoftCyan),
		];

		const float kGap = 7f;
		float kW = (cw - kGap) * 0.5f;
		const float kH = 44f;
		for (int i = 0; i < kpis.Length; i++)
		{
			int c = i % 2;
			int r = i / 2;
			var kr = new EgoRect(x + c * (kW + kGap), y + r * (kH + 6f), kW, kH);
			EgoColor vCol = kpis[i].Col.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = kr, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p), BorderColor = kpis[i].Col.WithAlpha(0.45f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(9f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(kr.X + 10f, kr.Y + 5f, kr.Width - 20f, 14f), ui.TextArena.Alloc(kpis[i].Title), 9.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(kr.X + 10f, kr.Y + 21f, kr.Width - 20f, 18f), ui.TextArena.Alloc(kpis[i].Val), 11.8f, vCol.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, monospace: true, zIndex: 325);
		}
		y += 3 * (kH + 6f) + 10f;

		// eraOCG2 所持有的宝物 / 关键道具 (Shot 0!)
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 16f), ui.TextArena.Alloc("□ 所持有的关键道具 (KEY ITEMS) □"), 10.8f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 20f;
		IReadOnlyList<string> keyItems = snap.PlayerKeyItems is { Count: > 0 } ? snap.PlayerKeyItems : ["星辉决斗盘（原创）", "星轨个人终端", "卡店特许经营证"];
		y = DrawTagChipFlow(ui, keyItems, x, y, cw, EgoOrbitalPalette.ChampagneGold, p) + 10f;

		// eraOCG2 [素質 / 称号] Chips
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 16f), ui.TextArena.Alloc("□ 主角素質与称号 ([MASTER TALENTS]) □"), 10.8f, roseCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 20f;
		IReadOnlyList<string> talents = snap.PlayerTalents is { Count: > 0 } ? snap.PlayerTalents : ["原初决斗者", "卡店经营者"];
		DrawTagChipFlow(ui, talents, x, y, cw, EgoOrbitalPalette.ElectricCyan, p);

		ui.DrawBuffer.PopClip();

		if (maxScroll > 1f)
		{
			float trackH = vp.Height - 4f;
			float thumbH = Math.Clamp((vp.Height / estimatedTotalH) * trackH, 26f, trackH);
			float thumbY = vp.Y + 2f + (trackH - thumbH) * (s_midScroll / maxScroll);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, vp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = 326 });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.72f), Radius = EgoCornerRadii.All(2f), ZIndex = 327 });
		}
	}

	private static float DrawTagChipFlow(EgoUi ui, IReadOnlyList<string> tags, float x, float y, float w, EgoColor accent, float p)
	{
		float tx = x;
		EgoColor readable = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f);
		for (int i = 0; i < tags.Count; i++)
		{
			string tag = $"[{tags[i]}]";
			float tw = Math.Clamp(ui.MeasureText(tag.AsSpan(), 10.0f, bold: true).X + 16f, 58f, MathF.Min(184f, w));
			if (tx > x && tx + tw > x + w)
			{
				tx = x;
				y += 26f;
			}
			var cr = new EgoRect(tx, y, tw, 22f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = cr, FillColor = accent.WithAlpha(0.14f * p), BorderColor = accent.WithAlpha(0.55f * p), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(6f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 4f, cr.Y + 3f, cr.Width - 8f, 16f), ui.TextArena.Alloc(tag), 10.0f, readable.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			tx += tw + 6f;
		}
		return y + 24f;
	}

	private static void RenderRightDeckAndBondsColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		bool compact,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.RoseOrbit,
			1.1f, 0f, opacity: p, zIndex: 323);

		float x = pane.X + 12f;
		float w = pane.Width - 24f;
		float y = pane.Y + 12f;

		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f);
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("□ 当前主战卡组 (ACTIVE DECK) □"), 11.0f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		var deckBox = new EgoRect(x, y, w, 90f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = deckBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 10f, deckBox.Y + 8f, deckBox.Width - 20f, 20f), ui.TextArena.Alloc(snap.ActiveDeckName), 12.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 10f, deckBox.Y + 32f, deckBox.Width - 20f, 16f), ui.TextArena.Alloc($"卡店：{(snap.ShopIsOpen ? $"营业中({snap.ShopCustomerCount}客)" : "休业")} · 驻店 {snap.ShopStaffCount} 人"), 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		float btnW = (deckBox.Width - 26f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_deck_btn"), new EgoRect(deckBox.X + 10f, deckBox.Bottom - 33f, btnW, 26f), "构筑卡组", CyberIcons.PackTextureId(CyberIcon.Layers, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.ExecuteCommand(300);
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_shop_btn"), new EgoRect(deckBox.X + 16f + btnW, deckBox.Bottom - 33f, btnW, 26f), "进入卡店", CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.OpenCardShop();
		}

		y = deckBox.Bottom + 14f;
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("□ 核心羁绊榜（点击直达情报）□"), 11.0f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		IReadOnlyList<TargetNpcSnapshot> topBonds = (snap.AllRosterNpcs ?? snap.PresentNpcs)
			.OrderByDescending(static n => n.Favorability)
			.Take(6)
			.ToList();

		var input = ui.Input;
		float rowH = compact ? 42f : 48f;
		for (int i = 0; i < topBonds.Count; i++)
		{
			if (y + rowH > pane.Bottom - 8f) break;
			TargetNpcSnapshot npc = topBonds[i];
			EgoColor ac = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
			EgoColor readableAc = ac.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			var br = new EgoRect(x, y, w, rowH);
			bool hov = br.Contains(input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = br, FillColor = (hov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.92f * p), BorderColor = hov ? ac.WithAlpha(p) : ac.WithAlpha(0.42f * p), BorderWidth = hov ? 1.4f : 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });

			string favMark = npc.FavoriteSlot > 0 ? $"★{npc.FavoriteSlot} " : "";
			ui.DrawBuffer.AddText(new EgoRect(br.X + 10f, br.Y + 5f, br.Width - 72f, 16f), ui.TextArena.Alloc($"{favMark}{npc.Name}"), 11.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(br.Right - 60f, br.Y + 6f, 50f, 15f), ui.TextArena.Alloc($"{npc.FavorabilityPercent}%"), 10.4f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(br.X + 10f, br.Bottom - 19f, br.Width - 20f, 15f), ui.TextArena.Alloc($"{npc.FavorRank} · {npc.CityName}"), 9.6f, readableAc.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

			if (hov && ui.TryConsumePointerRelease())
			{
				state.DossierSelectedNpcId = npc.Id;
				state.DossierActiveTab = 0;
				state.DossierDetailScroll = 0f;
				state.PlayerSheetOverlayOpen = false;
				state.CharInfoOverlayOpen = true;
				return;
			}
			y += rowH + 6f;
		}
	}

	private static void DrawVitalBar(EgoUi ui, EgoRect r, string label, string value, float ratio, EgoColor cStart, EgoColor cEnd, float p)
	{
		EgoColor readableVal = cStart.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, r.Width * 0.50f, 15f), ui.TextArena.Alloc(label), 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.45f, r.Y, r.Width * 0.55f, 15f), ui.TextArena.Alloc(value), 10.4f, readableVal.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

		var track = new EgoRect(r.X, r.Y + 17f, r.Width, 7f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = track, FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p), Radius = EgoCornerRadii.All(3.5f), ZIndex = 324 });
		float fw = Math.Clamp(ratio, 0f, 1f) * r.Width;
		if (fw >= 3f)
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(track.X, track.Y, fw, track.Height), FillColor = cStart.WithAlpha(p), GradientEndColor = cEnd.WithAlpha(p), GradientAngleDeg = 0f, Radius = EgoCornerRadii.All(3.5f), ZIndex = 325 });
	}
}
