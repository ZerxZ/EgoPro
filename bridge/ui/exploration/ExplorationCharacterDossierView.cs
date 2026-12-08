using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Decoupled eraOCG2-Inspired Character Detail &amp; World Roster Dossier Screen (角色情报界面 / PRINT_STATE).
/// Features:
/// <list type="bullet">
///   <item>Left Roster Sidebar with 4 quick filters (<c>全部</c> / <c>同室</c> / <c>同行</c> / <c>卡灵</c>);</item>
///   <item>Right 3-Page eraOCG2 Character Detail Sheet (<c>① 基础情报与素質</c> / <c>② 卡组与羁绊履历</c> / <c>③ 卡灵召唤与驻店</c>);</item>
///   <item>Seamless top toggle to jump straight into the Player Character Sheet (<c>玩家人物界面</c>).</item>
/// </list>
/// </summary>
internal static class ExplorationCharacterDossierView
{
	private static readonly (string Label, int MinFav)[] s_favorLadder =
	[
		("E · 萍水相逢", 0),
		("D · 初识牌手", 40),
		("C · 熟络常客", 120),
		("B · 默契牌友", 240),
		("A · 挚友羁绊", 400),
		("S · 灵魂共鸣", 600),
	];

	public static void Render(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		float p = state.CharInfoOverlayProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.76f * p),
			ZIndex = 320,
		});

		float mw = MathF.Min(1040f, vpW - 40f);
		float mh = MathF.Min(650f, vpH - 40f);
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.ElectricCyan,
			1.4f, 0.20f, opacity: p, zIndex: 322);

		// Top Header Bar
		var titleSlice = ui.TextArena.Alloc("✦ 角色情报图鉴 · eraOCG 角色档案与卡灵名册");
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 14f, modal.Width - 360f, 24f), titleSlice, 15.6f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		// Cross-jump to Player Character Sheet (玩家人物界面)
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_to_player"), new EgoRect(modal.Right - 224f, modal.Y + 10f, 126f, 30f), "玩家人物界面", CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
		{
			state.CharInfoOverlayOpen = false;
			state.PlayerSheetOverlayOpen = true;
			return;
		}

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_close"), new EgoRect(modal.Right - 90f, modal.Y + 10f, 70f, 30f), "关闭", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: 326))
		{
			state.CharInfoOverlayOpen = false;
			return;
		}

		// Top 3-Page Tabs: [① 角色详情 (PRINT_STATE)] | [② 牌组与羁绊阶梯] | [③ 卡灵召唤与店员 (450)]
		float tabY = modal.Y + 48f;
		float tx = modal.X + 22f;
		DrawPageTab(ui, state, EgoId.Hash("ci_pg0"), new EgoRect(tx, tabY, 178f, 30f), "① 基础情报与素質", CyberIcon.BookOpen, state.DossierActiveTab == 0, EgoOrbitalPalette.ElectricCyan, () => state.DossierActiveTab = 0);
		tx += 186f;
		DrawPageTab(ui, state, EgoId.Hash("ci_pg1"), new EgoRect(tx, tabY, 178f, 30f), "② 卡组与羁绊履历", CyberIcon.Layers, state.DossierActiveTab == 2, EgoOrbitalPalette.RoseOrbit, () => state.DossierActiveTab = 2);
		tx += 186f;
		DrawPageTab(ui, state, EgoId.Hash("ci_pg2"), new EgoRect(tx, tabY, 194f, 30f), $"③ 卡灵与店员 ({snap.UnlockedSpiritCount}/{snap.TotalSpiritCount})", CyberIcon.Sparkles, state.DossierActiveTab == 1, EgoOrbitalPalette.ChampagneGold, () => state.DossierActiveTab = 1);

		if (snap.PartyCount > 0 && state.DossierActiveTab != 1)
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_disband_top"), new EgoRect(modal.Right - 134f, tabY, 112f, 30f), $"解散同行 ({snap.PartyCount})", CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, false, zIndex: 326))
				cb.DismissAllCompanions();
		}

		float contentY = tabY + 38f;
		if (state.DossierActiveTab == 1)
		{
			ExplorationEgoUiModals.RenderSpiritChamberDossierTab(ui, state, snap, modal, contentY, p, in cb);
			if (ui.Input.PointerReleased && !modal.Contains(ui.Input.PointerPos))
				state.CharInfoOverlayOpen = false;
			return;
		}

		// Two-Column Master-Detail Layout: Left Roster List (270px) + Right eraOCG2 Character Detail Sheet
		float contentH = modal.Bottom - contentY - 16f;
		const float rosterW = 276f;
		const float colGap = 14f;
		var rosterPane = new EgoRect(modal.X + 20f, contentY, rosterW, contentH);
		var detailPane = new EgoRect(rosterPane.Right + colGap, contentY, modal.Width - 40f - rosterW - colGap, contentH);

		// Combine unlocked roster + spirits for browsing
		List<TargetNpcSnapshot> fullRoster = BuildFilteredRoster(snap, state.DossierRosterFilter);
		TargetNpcSnapshot? selected = ResolveSelectedCharacter(fullRoster, snap, state);

		RenderLeftRosterPane(ui, state, fullRoster, selected, rosterPane, p);
		RenderRightDetailPane(ui, state, snap, selected, detailPane, p, in cb);

		if (ui.Input.PointerReleased && !modal.Contains(ui.Input.PointerPos))
			state.CharInfoOverlayOpen = false;
	}

	private static void DrawPageTab(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoId id,
		EgoRect rect,
		string label,
		CyberIcon icon,
		bool active,
		EgoColor accent,
		Action onClick)
	{
		EgoColor col = active ? accent : EgoOrbitalPalette.BorderDim;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, id, rect, active ? $"★ {label}" : label, CyberIcons.PackTextureId(icon, active ? accent : EgoOrbitalPalette.TextMuted), col, false, zIndex: 326))
			onClick();
	}

	private static List<TargetNpcSnapshot> BuildFilteredRoster(ExplorationUiSnapshot snap, int filter)
	{
		IReadOnlyList<TargetNpcSnapshot> baseList = snap.AllRosterNpcs is { Count: > 0 }
			? snap.AllRosterNpcs
			: snap.PresentNpcs;

		return filter switch
		{
			1 => snap.PresentNpcs.ToList(),
			2 => snap.PartyCompanions.ToList(),
			3 => (snap.SpiritRoster ?? []).ToList(),
			_ => baseList.ToList(),
		};
	}

	private static TargetNpcSnapshot? ResolveSelectedCharacter(List<TargetNpcSnapshot> list, ExplorationUiSnapshot snap, ExplorationEgoUiState state)
	{
		if (!string.IsNullOrEmpty(state.DossierSelectedNpcId))
		{
			TargetNpcSnapshot? match = list.FirstOrDefault(n => string.Equals(n.Id, state.DossierSelectedNpcId, StringComparison.OrdinalIgnoreCase));
			if (match is not null)
				return match;
		}
		if (snap.FocusedTarget is not null && list.Any(n => string.Equals(n.Id, snap.FocusedTarget.Id, StringComparison.OrdinalIgnoreCase)))
		{
			state.DossierSelectedNpcId = snap.FocusedTarget.Id;
			return list.First(n => string.Equals(n.Id, snap.FocusedTarget.Id, StringComparison.OrdinalIgnoreCase));
		}
		if (list.Count > 0)
		{
			state.DossierSelectedNpcId = list[0].Id;
			return list[0];
		}
		return snap.FocusedTarget;
	}

	private static void RenderLeftRosterPane(
		EgoUi ui,
		ExplorationEgoUiState state,
		List<TargetNpcSnapshot> roster,
		TargetNpcSnapshot? selected,
		EgoRect pane,
		float p)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 16f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			1.0f, 0f, opacity: p, zIndex: 323);

		// 4 Filter Chips: 全部 / 同室 / 同行 / 卡灵
		string[] filters = ["全部", "同室", "同行", "卡灵"];
		float fx = pane.X + 10f;
		float fy = pane.Y + 10f;
		float fw = (pane.Width - 20f - 12f) / 4f;
		for (int i = 0; i < filters.Length; i++)
		{
			bool act = state.DossierRosterFilter == i;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_flt").Combine(i), new EgoRect(fx, fy, fw, 24f), filters[i], 0UL, act ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, false, zIndex: 326))
				state.DossierRosterFilter = i;
			fx += fw + 4f;
		}

		// Roster Scrollable Rows
		var listVp = new EgoRect(pane.X + 8f, fy + 32f, pane.Width - 16f, pane.Height - 48f);
		if (ui.TryConsumeScrollWheel(listVp, out EgoVec2 delta))
			state.DossierRosterScroll = Math.Clamp(state.DossierRosterScroll - delta.Y * 40f, 0f, MathF.Max(0f, roster.Count * 58f - listVp.Height));

		if (roster.Count == 0)
		{
			var empty = ui.TextArena.Alloc("该分类下暂无角色");
			ui.DrawBuffer.AddText(new EgoRect(listVp.X + 8f, listVp.Y + 24f, listVp.Width - 16f, 20f), empty, 11.4f, EgoOrbitalPalette.TextDim.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, zIndex: 325);
			return;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		ui.DrawBuffer.PushClip(listVp);
		float y = listVp.Y - state.DossierRosterScroll;
		const float rowH = 52f;
		for (int i = 0; i < roster.Count; i++)
		{
			TargetNpcSnapshot npc = roster[i];
			var rr = new EgoRect(listVp.X + 2f, y, listVp.Width - 4f, rowH);
			if (rr.Bottom >= listVp.Y - 4f && rr.Y <= listVp.Bottom + 4f)
			{
				bool isSel = selected is not null && string.Equals(selected.Id, npc.Id, StringComparison.OrdinalIgnoreCase);
				EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
				bool hov = listVp.Contains(input.PointerPos) && rr.Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("ci_row").Combine(npc.Id), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: isSel);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, rr, 11f,
					isSel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
					isSel ? accent.WithAlpha(0.22f) : EgoOrbitalPalette.ObsidianBot,
					isSel || hov ? accent : EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
					accent, isSel ? 1.5f : 1.0f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress, opacity: p, zIndex: 324);

				// Compact Favorability Ring + Monogram
				EgoOrbitalPrimitives.DrawRingGauge(ui, new EgoRect(rr.X + 7f, rr.Y + 7f, 38f, 38f), npc.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, accent, npc.Monogram, "", 3f, drawOuterTicks: false, primaryFontSize: 12.2f, opacity: p, zIndex: 325);

				string badge = npc.IsFollowing ? $"★ {npc.ShortName}" : (npc.IsCardSpirit ? $"✦ {npc.ShortName}" : npc.ShortName);
				var nm = ui.TextArena.Alloc(badge);
				ui.DrawBuffer.AddText(new EgoRect(rr.X + 52f, rr.Y + 6f, rr.Width - 102f, 17f), nm, 12.0f, (isSel ? accent : EgoOrbitalPalette.TextBright).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

				var fv = ui.TextArena.Alloc($"{npc.FavorabilityPercent}%");
				ui.DrawBuffer.AddText(new EgoRect(rr.Right - 48f, rr.Y + 7f, 40f, 15f), fv, 10.2f, EgoOrbitalPalette.RoseOrbit.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

				string locSub = $"{npc.CityName} · {(string.IsNullOrEmpty(npc.RoomName) ? "卡片中" : npc.RoomName)}";
				var lc = ui.TextArena.Alloc(locSub);
				ui.DrawBuffer.AddText(new EgoRect(rr.X + 52f, rr.Y + 27f, rr.Width - 60f, 15f), lc, 9.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

				if (hov && input.PointerReleased)
					state.DossierSelectedNpcId = npc.Id;
			}
			y += rowH + 6f;
		}
		ui.DrawBuffer.PopClip();
	}

	private static void RenderRightDetailPane(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		TargetNpcSnapshot? npc,
		EgoRect pane,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoColor accent = npc is not null ? EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan) : EgoOrbitalPalette.ElectricCyan;
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 16f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			accent.WithAlpha(0.55f), accent, 1.2f, 0f, opacity: p, zIndex: 323);

		if (npc is null)
		{
			var empty = ui.TextArena.Alloc("请在左侧名册选择任意角色查看详细情报。");
			ui.DrawBuffer.AddText(new EgoRect(pane.X + 20f, pane.Center.Y - 12f, pane.Width - 40f, 24f), empty, 13.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textAlign: EgoAlign.Center, zIndex: 325);
			return;
		}

		// Left Portrait Column inside Detail Sheet (classic eraOCG2 PRINT_STATE portrait + metadata!)
		const float portColW = 198f;
		var portBox = new EgoRect(pane.X + 16f, pane.Y + 16f, portColW, 272f);
		ExplorationEgoUiViews.PortraitVisualInfo pInfo = cb.ResolvePortraitInfo(npc);
		ulong cardTex = pInfo.TextureId != 0UL ? pInfo.TextureId : cb.ResolveSignatureCardTextureId(npc);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = portBox,
			FillColor = EgoOrbitalPalette.CanvasVoid,
			BorderColor = accent.WithAlpha(0.75f * p),
			BorderWidth = 1.5f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});
		if (cardTex != 0UL)
		{
			ui.DrawBuffer.AddImage(new EgoRect(portBox.X + 3f, portBox.Y + 3f, portBox.Width - 6f, portBox.Height - 6f), cardTex, EgoColor.White.WithAlpha(p), EgoCornerRadii.All(9f), 325);
		}
		else
		{
			var monoS = ui.TextArena.Alloc(npc.Monogram);
			ui.DrawBuffer.AddText(new EgoRect(portBox.X, portBox.Center.Y - 28f, portBox.Width, 56f), monoS, 46f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		}

		// Below Portrait: Outfit + Location + Quick Buttons
		float py = portBox.Bottom + 10f;
		var outLbl = ui.TextArena.Alloc($"服装：{npc.OutfitLabel}  [{npc.GenderLabel}]");
		ui.DrawBuffer.AddText(new EgoRect(portBox.X, py, portColW, 16f), outLbl, 10.6f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		py += 20f;

		var locLbl = ui.TextArena.Alloc($"位置：{npc.CityName} · {npc.DistrictName}");
		ui.DrawBuffer.AddText(new EgoRect(portBox.X, py, portColW, 16f), locLbl, 10.2f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		py += 18f;

		var rmLbl = ui.TextArena.Alloc($"房间：{(string.IsNullOrEmpty(npc.RoomName) ? "卡片中静候" : npc.RoomName)}");
		ui.DrawBuffer.AddText(new EgoRect(portBox.X, py, portColW, 16f), rmLbl, 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		py += 26f;

		// Quick Action Stack under Portrait
		bool inSameRoom = string.Equals(npc.RoomId, snap.RoomId, StringComparison.OrdinalIgnoreCase);
		if (inSameRoom)
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_act_focus"), new EgoRect(portBox.X, py, portColW, 28f), "聚焦为互动对象", CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 326))
			{
				cb.SelectTarget(npc.Id);
				state.CharInfoOverlayOpen = false;
			}
			py += 34f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_act_comp"), new EgoRect(portBox.X, py, portColW, 28f), npc.IsFollowing ? "暂别同行队伍" : "邀请同行 (2v2)", CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, false, zIndex: 326))
				cb.ToggleCompanion(npc.Id);
			py += 34f;
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_act_outfit"), new EgoRect(portBox.X, py, portColW, 28f), "切换差分服装", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
				cb.CycleNpcOutfit(npc.Id);
		}
		else if (!string.IsNullOrEmpty(npc.RoomId))
		{
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_act_goto"), new EgoRect(portBox.X, py, portColW, 30f), "前往该角色所在处", CyberIcons.PackTextureId(CyberIcon.Compass, accent), accent, false, zIndex: 326))
			{
				state.CharInfoOverlayOpen = false;
				cb.MoveToRoom(npc.RoomId);
			}
			py += 36f;
			if (npc.IsCardSpirit && npc.IsUnlocked)
			{
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("ci_act_sum"), new EgoRect(portBox.X, py, portColW, 28f), "✦ 召唤至当前房间", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 326))
				{
					cb.SummonSpirit(npc.Id);
					state.CharInfoOverlayOpen = false;
				}
			}
		}

		// Right Information Body (eraOCG2 PRINT_STATE Structured Data!)
		float rx = portBox.Right + 18f;
		float rw = pane.Right - rx - 18f;
		float ry = pane.Y + 16f;

		// Name + Title + Role Tags
		var nameS = ui.TextArena.Alloc(npc.Name);
		ui.DrawBuffer.AddText(new EgoRect(rx, ry, rw - 110f, 24f), nameS, 18.0f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		var rankPill = new EgoRect(pane.Right - 122f, ry + 1f, 104f, 22f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rankPill,
			FillColor = accent.WithAlpha(0.18f * p),
			BorderColor = accent.WithAlpha(0.75f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = 324,
		});
		var rkS = ui.TextArena.Alloc(npc.FavorRank);
		ui.DrawBuffer.AddText(new EgoRect(rankPill.X + 4f, rankPill.Y + 4f, rankPill.Width - 8f, 14f), rkS, 9.8f, accent.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		ry += 28f;

		var titS = ui.TextArena.Alloc($"{npc.Title}  ·  性格：{npc.Personality}");
		ui.DrawBuffer.AddText(new EgoRect(rx, ry, rw, 17f), titS, 11.4f, accent.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ry += 24f;

		if (state.DossierActiveTab == 2)
		{
			RenderDetailDeckAndBondPage(ui, state, npc, rx, ry, rw, pane.Bottom - ry - 14f, accent, p, in cb);
			return;
		}

		// Page 1: eraOCG2 Vitals + Bio + [素質 / TALENTS] + Current Status
		DrawDossierProgressBar(ui, new EgoRect(rx, ry, rw, 28f), "好感度 (FAVOR)", $"{npc.Favorability} / 600  ({npc.FavorabilityPercent}%)", npc.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.ChampagneGold, p);
		ry += 34f;
		DrawDossierProgressBar(ui, new EgoRect(rx, ry, rw, 28f), "当前心情 (MOOD)", $"{npc.Mood} / 100", Math.Clamp(npc.Mood / 100f, 0f, 1f), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		ry += 38f;

		// Bio Card (人物简介)
		var bioBox = new EgoRect(rx, ry, rw, 78f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = bioBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.65f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 324,
		});
		var bioHdr = ui.TextArena.Alloc("■ 角色档案简介 (PROFILE)");
		ui.DrawBuffer.AddText(new EgoRect(bioBox.X + 12f, bioBox.Y + 7f, bioBox.Width - 24f, 15f), bioHdr, 10.4f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 325);
		var bioBody = ui.TextArena.Alloc(string.IsNullOrWhiteSpace(npc.Bio) ? "外置 EraScript 角色档案。" : npc.Bio);
		ui.DrawBuffer.AddText(new EgoRect(bioBox.X + 12f, bioBox.Y + 26f, bioBox.Width - 24f, 46f), bioBody, 11.4f, EgoOrbitalPalette.TextBody.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 3, zIndex: 325);
		ry = bioBox.Bottom + 14f;

		// eraOCG2 [素質 / TALENTS] Tag Section
		var talHdr = ui.TextArena.Alloc("■ 持有素質与特性 ([TALENT])");
		ui.DrawBuffer.AddText(new EgoRect(rx, ry, rw, 16f), talHdr, 10.8f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: true, zIndex: 325);
		ry += 22f;

		IReadOnlyList<string> talents = npc.Talents is { Count: > 0 } ? npc.Talents : ["星辉决斗者", npc.GenderLabel];
		float chipX = rx;
		for (int i = 0; i < talents.Count; i++)
		{
			string tag = $"[{talents[i]}]";
			float tw = Math.Clamp(ui.MeasureText(tag.AsSpan(), 10.8f, bold: true).X + 20f, 66f, 170f);
			if (chipX + tw > rx + rw)
			{
				chipX = rx;
				ry += 30f;
			}
			var cr = new EgoRect(chipX, ry, tw, 24f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = accent.WithAlpha(0.14f * p),
				BorderColor = accent.WithAlpha(0.55f * p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(7f),
				ZIndex = 324,
			});
			var ts = ui.TextArena.Alloc(tag);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 4f, cr.Y + 4f, cr.Width - 8f, 16f), ts, 10.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
			chipX += tw + 8f;
		}
		ry += 38f;

		// Bottom Summary Telemetry Strip (Deck + Duels + Staff + Script Source)
		var metaBox = new EgoRect(rx, ry, rw, MathF.Max(82f, pane.Bottom - ry - 16f));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = metaBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.88f * p),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 324,
		});

		string line1 = $"使用卡组：{npc.PreferredDeckName}  ·  累计交手：{npc.DuelsFought} 场";
		string line2 = $"驻店状态：{(npc.AssignedToShop ? "旗舰卡店值班中" : "街区自由活动")}  ·  当前心境：{npc.StatusText}";
		string line3 = string.IsNullOrWhiteSpace(npc.KojoScript)
			? "口上脚本：三层性格通用口上（可在 data/characters/cast.erc 或 Mod 中绑定专属 .erk）"
			: $"专属口上：{npc.KojoScript}（EraScript 热重载驱动）";

		ui.DrawBuffer.AddText(new EgoRect(metaBox.X + 12f, metaBox.Y + 10f, metaBox.Width - 24f, 18f), ui.TextArena.Alloc(line1), 11.2f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(metaBox.X + 12f, metaBox.Y + 34f, metaBox.Width - 24f, 18f), ui.TextArena.Alloc(line2), 10.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(metaBox.X + 12f, metaBox.Y + 58f, metaBox.Width - 24f, 34f), ui.TextArena.Alloc(line3), 10.0f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 325);
	}

	private static void RenderDetailDeckAndBondPage(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		float x,
		float y,
		float w,
		float h,
		EgoColor accent,
		float p,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		// Deck & Duel Career Box
		var deckBox = new EgoRect(x, y, w, 92f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = deckBox,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p),
			BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.50f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = 324,
		});
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 14f, deckBox.Y + 10f, deckBox.Width - 28f, 16f), ui.TextArena.Alloc("■ 决斗风格与主战卡组 (DECK & RECORD)"), 10.8f, EgoOrbitalPalette.ChampagneGold.WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 14f, deckBox.Y + 32f, deckBox.Width - 28f, 20f), ui.TextArena.Alloc($"主战卡组：{npc.PreferredDeckName}  ({npc.PreferredDeckId})"), 12.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 14f, deckBox.Y + 58f, deckBox.Width - 28f, 18f), ui.TextArena.Alloc($"决斗记录：累计交手 {npc.DuelsFought} 场 · {(npc.LinkedCardCode > 0 ? $"绑定王牌卡号 #{npc.LinkedCardCode}" : "街区独立牌手")}"), 11.0f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: false, zIndex: 325);

		float ly = deckBox.Bottom + 16f;
		ui.DrawBuffer.AddText(new EgoRect(x, ly, w, 18f), ui.TextArena.Alloc("■ 羁绊阶段解锁阶梯 (BOND PROGRESSION)"), 11.2f, EgoOrbitalPalette.RoseOrbit.WithAlpha(p), bold: true, zIndex: 325);
		ly += 24f;

		for (int i = 0; i < s_favorLadder.Length; i++)
		{
			var (lbl, minFav) = s_favorLadder[i];
			bool reached = npc.Favorability >= minFav;
			var row = new EgoRect(x, ly, w, 30f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = row,
				FillColor = (reached ? accent.WithAlpha(0.16f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.65f)).WithAlpha(p),
				BorderColor = (reached ? accent.WithAlpha(0.65f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.35f)).WithAlpha(p),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(8f),
				ZIndex = 324,
			});
			ui.DrawBuffer.AddText(new EgoRect(row.X + 12f, row.Y + 6f, row.Width - 120f, 17f), ui.TextArena.Alloc(reached ? $"✓ {lbl}" : $"○ {lbl}"), 11.4f, (reached ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: reached, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(row.Right - 104f, row.Y + 7f, 92f, 15f), ui.TextArena.Alloc($"需好感 {minFav}"), 10.2f, (reached ? accent : EgoOrbitalPalette.TextDim).WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);
			ly += 36f;
		}
	}

	private static void DrawDossierProgressBar(EgoUi ui, EgoRect r, string label, string value, float ratio, EgoColor cStart, EgoColor cEnd, float p)
	{
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, r.Width * 0.55f, 15f), ui.TextArena.Alloc(label), 10.6f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: true, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(r.X + r.Width * 0.50f, r.Y, r.Width * 0.50f, 15f), ui.TextArena.Alloc(value), 10.8f, cStart.WithAlpha(p), bold: true, textAlign: EgoAlign.End, monospace: true, zIndex: 325);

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
