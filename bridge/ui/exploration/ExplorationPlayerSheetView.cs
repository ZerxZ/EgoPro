using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Decoupled Player Character Sheet (玩家人物界面 · eraOCG2 MASTER PRINT_STATE).
/// Displays the independent Player profile (never hardcoded to an NPC), interactive 4-gender switcher,
/// Stamina/Spirit/Mood/Exploration bars, Duelist Rank &amp; Career KPIs, eraOCG2 <c>[素質 / 称号]</c> chips,
/// active Main Deck summary, and Top-4 Character Bonds with instant click-to-jump into Character Detail.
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

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.PlayerSheetOverlayProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.76f * p),
			ZIndex = 320,
		});

		float mw = MathF.Min(1020f, vpW - 40f);
		float mh = MathF.Min(636f, vpH - 40f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.4f, 0.22f, opacity: p, zIndex: 322);

		// Header Bar
		string hdr = $"✦ 玩家人物档案 (MASTER) · {snap.PlayerName} [{snap.PlayerGenderLabel}]";
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 14f, modal.Width - 360f, 24f), ui.TextArena.Alloc(hdr), 15.8f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_to_chara"), new EgoRect(modal.Right - 224f, modal.Y + 10f, 126f, 30f), "角色情报图鉴", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
			return;
		}

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_close"), new EgoRect(modal.Right - 90f, modal.Y + 10f, 70f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			return;
		}

		// 3-Column RPG Character Sheet Layout: Left Identity Card | Center Vitals & Talents | Right Deck & Top Bonds
		float contentY = modal.Y + 54f;
		float contentH = modal.Bottom - contentY - 18f;
		const float gap = 14f;
		float leftW = 264f;
		float rightW = 304f;
		float midW = modal.Width - 40f - leftW - rightW - gap * 2f;

		var leftPane = new EgoRect(modal.X + 20f, contentY, leftW, contentH);
		var midPane = new EgoRect(leftPane.Right + gap, contentY, midW, contentH);
		var rightPane = new EgoRect(midPane.Right + gap, contentY, rightW, contentH);

		RenderLeftIdentityColumn(ui, state, snap, leftPane, p, in cb);
		RenderCenterVitalsAndTalentsColumn(ui, state, snap, midPane, p);
		RenderRightDeckAndBondsColumn(ui, state, snap, rightPane, p, in cb);

		if (ui.Input.PointerReleased && !modal.Contains(ui.Input.PointerPos))
			state.PlayerSheetOverlayOpen = false;
	}

	private static void RenderLeftIdentityColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 16f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f), EgoOrbitalPalette.ChampagneGold,
			1.2f, 0f, opacity: p, zIndex: 323);

		// Pulsing Orbital Emblem Avatar
		float ringSz = 104f;
		var ringR = new EgoRect(pane.Center.X - ringSz * 0.5f, pane.Y + 18f, ringSz, ringSz);
		string mono = !string.IsNullOrWhiteSpace(snap.PlayerName) ? snap.PlayerName.Trim()[..1] : "玩";
		EgoOrbitalPrimitives.DrawRingGauge(
			ui, ringR,
			Math.Clamp(snap.Stamina / (float)Math.Max(1, snap.MaxStamina), 0.1f, 1f),
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			mono, "MASTER", 5.5f, drawOuterTicks: true, primaryFontSize: 34f, opacity: p, zIndex: 325);

		float y = ringR.Bottom + 12f;
		ui.DrawBuffer.AddText(new EgoRect(pane.X + 12f, y, pane.Width - 24f, 24f), ui.TextArena.Alloc(snap.PlayerName), 17.5f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		y += 26f;

		// Duelist Rank Title Pill
		var rkR = new EgoRect(pane.X + 26f, y, pane.Width - 52f, 24f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rkR,
			FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.18f * p),
			BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.75f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});
		ui.DrawBuffer.AddText(new EgoRect(rkR.X + 6f, rkR.Y + 4f, rkR.Width - 12f, 16f), ui.TextArena.Alloc($"★ {snap.DuelistRankTitle}"), 11.0f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		y += 36f;

		// Live 4-Gender System Switcher (AGENTS.md 3.5: strictly Male / Female / Futanari / Genderless)
		ui.DrawBuffer.AddText(new EgoRect(pane.X + 14f, y, pane.Width - 28f, 16f), ui.TextArena.Alloc("主角性别（四性别体系 · 随时切换）"), 10.4f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		float gW = (pane.Width - 34f) * 0.5f;
		for (int i = 0; i < s_genders.Length; i++)
		{
			var (g, gLbl) = s_genders[i];
			int col = i % 2;
			int row = i / 2;
			bool active = string.Equals(snap.PlayerGenderLabel, gLbl, StringComparison.Ordinal);
			var gr = new EgoRect(pane.X + 14f + col * (gW + 6f), y + row * 32f, gW, 26f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_gen").Combine(i), gr, active ? $"★ {gLbl}" : gLbl, 0UL, active ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, false, zIndex: 326))
				cb.ChangePlayerGender(g);
		}
		y += 72f;

		// Current Open-World Location & Time Box
		var locBox = new EgoRect(pane.X + 14f, y, pane.Width - 28f, 96f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = locBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 324,
		});
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 10f, locBox.Y + 8f, locBox.Width - 20f, 16f), ui.TextArena.Alloc($"所在都市：{snap.CurrentCityName}"), 11.2f, EgoOrbitalPalette.ElectricCyan.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 10f, locBox.Y + 29f, locBox.Width - 20f, 16f), ui.TextArena.Alloc($"片区：{snap.DistrictName}"), 10.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 10f, locBox.Y + 49f, locBox.Width - 20f, 16f), ui.TextArena.Alloc($"房间：{snap.RoomName}"), 10.4f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(locBox.X + 10f, locBox.Y + 70f, locBox.Width - 20f, 16f), ui.TextArena.Alloc($"第 {snap.Day} 日 ({snap.Weekday}) {snap.ClockText} · {snap.WeatherLabel}"), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		// Bottom Quick World Map + Save Buttons
		float bY = pane.Bottom - 40f;
		float bW = (pane.Width - 34f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_map"), new EgoRect(pane.X + 14f, bY, bW, 28f), "大地图", CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.TransitOverlayOpen = true;
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_save"), new EgoRect(pane.X + 20f + bW, bY, bW, 28f), "世界存档", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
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
		float p)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 16f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1.1f, 0f, opacity: p, zIndex: 323);

		float x = pane.X + 16f;
		float w = pane.Width - 32f;
		float y = pane.Y + 14f;

		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("■ 主角状态与基础参数 (BASE & VITAL)"), 11.4f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 325);
		y += 24f;

		DrawVitalBar(ui, new EgoRect(x, y, w, 28f), "体力 (STA)", $"{snap.Stamina} / {snap.MaxStamina}", snap.Stamina / (float)Math.Max(1, snap.MaxStamina), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		y += 34f;
		DrawVitalBar(ui, new EgoRect(x, y, w, 28f), "气力 (ENE)", $"{snap.Spirit} / {snap.MaxSpirit}", snap.Spirit / (float)Math.Max(1, snap.MaxSpirit), EgoOrbitalPalette.SoftCyan, EgoOrbitalPalette.RoseOrbit, p);
		y += 34f;
		DrawVitalBar(ui, new EgoRect(x, y, w, 28f), "心境 (MOOD)", $"{snap.Mood} / 100", snap.Mood / 100f, EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.EmeraldGlow, p);
		y += 34f;
		float expRatio = snap.VisitedRoomCount / (float)Math.Max(1, snap.TotalRoomCount);
		DrawVitalBar(ui, new EgoRect(x, y, w, 28f), "开放世界探索度", $"{snap.VisitedRoomCount} / {snap.TotalRoomCount} 地点 ({(int)MathF.Round(expRatio * 100f)}%)", expRatio, EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold, p);
		y += 42f;

		// 6 Career KPI Cards (2×3 Grid)
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("■ 生涯实绩与经济档案 (CAREER STATS)"), 11.4f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 325);
		y += 24f;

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

		const float kGap = 8f;
		float kW = (w - kGap) * 0.5f;
		const float kH = 48f;
		for (int i = 0; i < kpis.Length; i++)
		{
			int c = i % 2;
			int r = i / 2;
			var kr = new EgoRect(x + c * (kW + kGap), y + r * (kH + 7f), kW, kH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = kr,
				FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
				BorderColor = kpis[i].Col.WithAlpha(0.45f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = 324,
			});
			ui.DrawBuffer.AddText(new EgoRect(kr.X + 10f, kr.Y + 6f, kr.Width - 20f, 14f), ui.TextArena.Alloc(kpis[i].Title), 9.8f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(kr.X + 10f, kr.Y + 23f, kr.Width - 20f, 18f), ui.TextArena.Alloc(kpis[i].Val), 12.2f, kpis[i].Col.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, monospace: true, zIndex: 325);
		}
		y += 3 * (kH + 7f) + 12f;

		// eraOCG2 [素質 / 称号] Chips
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 16f), ui.TextArena.Alloc("■ 主角素質与称号 ([MASTER TALENTS])"), 11.0f, EgoOrbitalPalette.RoseOrbit.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		IReadOnlyList<string> talents = snap.PlayerTalents is { Count: > 0 } ? snap.PlayerTalents : ["原初决斗者", "卡店经营者"];
		float tx = x;
		for (int i = 0; i < talents.Count; i++)
		{
			if (y + 24f > pane.Bottom - 8f) break;
			string tag = $"[{talents[i]}]";
			float tw = Math.Clamp(ui.MeasureText(tag.AsSpan(), 10.4f, bold: true).X + 18f, 64f, 164f);
			if (tx + tw > x + w)
			{
				tx = x;
				y += 28f;
				if (y + 24f > pane.Bottom - 8f) break;
			}
			var cr = new EgoRect(tx, y, tw, 23f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.14f * p),
				BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.55f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(7f),
				ZIndex = 324,
			});
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 4f, cr.Y + 4f, cr.Width - 8f, 15f), ui.TextArena.Alloc(tag), 10.2f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
			tx += tw + 7f;
		}
	}

	private static void RenderRightDeckAndBondsColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 16f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.RoseOrbit,
			1.1f, 0f, opacity: p, zIndex: 323);

		float x = pane.X + 14f;
		float w = pane.Width - 28f;
		float y = pane.Y + 14f;

		// Active Main Deck Box
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("■ 当前主战卡组 (ACTIVE DECK)"), 11.2f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		var deckBox = new EgoRect(x, y, w, 92f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = deckBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 324,
		});
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 12f, deckBox.Y + 10f, deckBox.Width - 24f, 20f), ui.TextArena.Alloc(snap.ActiveDeckName), 13.0f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 12f, deckBox.Y + 34f, deckBox.Width - 24f, 16f), ui.TextArena.Alloc($"卡店状态：{(snap.ShopIsOpen ? $"营业中（{snap.ShopCustomerCount}客）" : "整备休业")} · 驻店 {snap.ShopStaffCount} 人"), 10.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		float btnW = (deckBox.Width - 30f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_deck_btn"), new EgoRect(deckBox.X + 12f, deckBox.Bottom - 34f, btnW, 26f), "构筑卡组", CyberIcons.PackTextureId(CyberIcon.Layers, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.ExecuteCommand(300);
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_shop_btn"), new EgoRect(deckBox.X + 18f + btnW, deckBox.Bottom - 34f, btnW, 26f), "进入卡店", CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.OpenCardShop();
		}

		y = deckBox.Bottom + 16f;

		// Top Character Bonds (Click any character to jump straight to their eraOCG2 Detail Sheet!)
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc("■ 核心羁绊榜（点击查看角色情报）"), 11.2f, EgoOrbitalPalette.RoseOrbit.WithAlpha(p), bold: true, zIndex: 325);
		y += 24f;

		IReadOnlyList<TargetNpcSnapshot> topBonds = (snap.AllRosterNpcs ?? snap.PresentNpcs)
			.OrderByDescending(static n => n.Favorability)
			.Take(5)
			.ToList();

		var input = ui.Input;
		for (int i = 0; i < topBonds.Count; i++)
		{
			if (y + 52f > pane.Bottom - 10f) break;
			TargetNpcSnapshot npc = topBonds[i];
			EgoColor ac = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
			var br = new EgoRect(x, y, w, 48f);
			bool hov = br.Contains(input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = br,
				FillColor = (hov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.92f * p),
				BorderColor = (hov ? ac : ac.WithAlpha(0.42f)).WithAlpha(p),
				BorderWidth = hov ? 1.4f : 1f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = 324,
			});

			ui.DrawBuffer.AddText(new EgoRect(br.X + 10f, br.Y + 6f, br.Width - 78f, 16f), ui.TextArena.Alloc(npc.Name), 11.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(br.Right - 66f, br.Y + 7f, 56f, 15f), ui.TextArena.Alloc($"{npc.FavorabilityPercent}%"), 10.6f, EgoOrbitalPalette.RoseOrbit.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

			ui.DrawBuffer.AddText(new EgoRect(br.X + 10f, br.Y + 25f, br.Width - 20f, 15f), ui.TextArena.Alloc($"{npc.FavorRank} · {npc.CityName}"), 9.8f, ac.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

			if (hov && input.PointerReleased)
			{
				state.DossierSelectedNpcId = npc.Id;
				state.DossierActiveTab = 0;
				state.PlayerSheetOverlayOpen = false;
				state.CharInfoOverlayOpen = true;
			}
			y += 54f;
		}
	}

	private static void DrawVitalBar(EgoUi ui, EgoRect r, string label, string value, float ratio, EgoColor cStart, EgoColor cEnd, float p)
	{
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, r.Width * 0.50f, 15f), ui.TextArena.Alloc(label), 10.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.45f, r.Y, r.Width * 0.55f, 15f), ui.TextArena.Alloc(value), 10.6f, cStart.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

		var track = new EgoRect(r.X, r.Y + 18f, r.Width, 8f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = track,
			FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p),
			Radius = EgoCornerRadii.All(4f),
			ZIndex = 324,
		});
		float fw = Math.Clamp(ratio, 0f, 1f) * r.Width;
		if (fw >= 3f)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(track.X, track.Y, fw, track.Height),
				FillColor = cStart.WithAlpha(p),
				GradientEndColor = cEnd.WithAlpha(p),
				GradientAngleDeg = 0f,
				Radius = EgoCornerRadii.All(4f),
				ZIndex = 325,
			});
		}
	}
}
