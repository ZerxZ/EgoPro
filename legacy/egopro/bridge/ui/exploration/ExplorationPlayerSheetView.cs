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
	private static readonly (EraGender Gender, string Label)[] s_defaultGenders =
	[
		(EraGender.Male, "男性"),
		(EraGender.Female, "女性"),
	];

	private static readonly (EraGender Gender, string Label)[] s_extraGenders =
	[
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
		bool pickerOpen = state.PlayerPortraitPickerOpen;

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
		string closeLbl = compact ? ViewText.Get("ui.exploration.exploration_player_sheet_view.render.close_lbl") : ViewText.Get("ui.exploration.exploration_player_sheet_view.render.close_lbl.2");
		float closeW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, closeLbl, hasIcon: true, btnH, minW: 72f);
		rx -= closeW;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_close"), new EgoRect(rx, hdrY, closeW, btnH), closeLbl, CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, pickerOpen, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			return;
		}

		string charLbl = compact ? ViewText.Get("ui.exploration.exploration_player_sheet_view.render.char_lbl") : ViewText.Get("ui.exploration.exploration_player_sheet_view.render.char_lbl.2");
		float charW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, charLbl, hasIcon: true, btnH, minW: 112f);
		rx -= (charW + 8f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_to_chara"), new EgoRect(rx, hdrY, charW, btnH), charLbl, CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, pickerOpen, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
			return;
		}

		// Header Title
		string hdr = ViewText.Format("ui.exploration.exploration_player_sheet_view.render.hdr", ("player_name", snap.PlayerName), ("player_gender_label", snap.PlayerGenderLabel));
		float hdrFz = compact ? 13.8f : 15.8f;
		float hdrH = MathF.Max(hdrFz + 3f, ui.MeasureText(hdr.AsSpan(), hdrFz, bold: true).Y);
		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + pad, hdrY + (btnH - hdrH) * 0.5f, MathF.Max(140f, rx - modal.X - pad - 10f), hdrH + 2f), ui.TextArena.Alloc(hdr), hdrFz, goldCol.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 324);

		// Responsive 3-Column (or 2-Column on compact) RPG Character Sheet
		float contentY = hdrY + btnH + (compact ? 8f : 12f);
		float contentH = MathF.Max(140f, modal.Bottom - contentY - pad);
		float gap = compact ? 8f : 14f;
		bool showRight = modal.Width >= 820f;
		float leftW = compact ? MathF.Min(224f, modal.Width * 0.28f) : 272f;
		float rightW = showRight ? (compact ? MathF.Min(236f, modal.Width * 0.28f) : 300f) : 0f;
		float midW = MathF.Max(220f, modal.Width - pad * 2f - leftW - rightW - gap * (showRight ? 2f : 1f));

		var leftPane = new EgoRect(modal.X + pad, contentY, leftW, contentH);
		var midPane = new EgoRect(leftPane.Right + gap, contentY, midW, contentH);
		RenderLeftIdentityColumn(ui, state, snap, leftPane, compact, p, pickerOpen, in cb);
		RenderCenterVitalsAndTalentsColumn(ui, state, snap, midPane, compact, p, pickerOpen);

		if (showRight)
		{
			var rightPane = new EgoRect(midPane.Right + gap, contentY, rightW, contentH);
			RenderRightDeckAndBondsColumn(ui, state, snap, rightPane, compact, p, pickerOpen, in cb);
		}

		if (pickerOpen)
		{
			RenderPlayerPortraitPickerOverlay(ui, state, snap, vpW, vpH, in cb);
			return;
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
		bool inputBlocked,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pane, 14f,
			EgoOrbitalPalette.ObsidianBot, EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f), EgoOrbitalPalette.ChampagneGold,
			1.2f, 0f, opacity: p, zIndex: 323);

		float px = pane.X + (compact ? 10f : 14f);
		float pw = pane.Width - (compact ? 20f : 28f);
		float y = pane.Y + (compact ? 10f : 12f);

		EraGender currentGender = EraGenderRules.Parse(snap.PlayerGenderLabel, EraGender.Male);
		bool showExtraGenders = state.PlayerSheetShowMoreGenders || currentGender is EraGender.Futanari or EraGender.Genderless;

		// Standing Protagonist Portrait Frame (Built-in 12 / Mod / Custom) + [换立绘] trigger
		float botBtnH = compact ? 26f : 30f;
		float bY = pane.Bottom - botBtnH - (compact ? 8f : 12f);
		float reserveBelowPortrait = (compact ? 128f : 158f) + (showExtraGenders ? 30f : 0f);
		float portraitH = Math.Clamp(bY - y - reserveBelowPortrait, compact ? 132f : 178f, compact ? 196f : 268f);
		var portraitBox = new EgoRect(px, y, pw, portraitH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = portraitBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.86f * p),
			GradientEndColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.92f * p),
			GradientAngleDeg = 180f,
			BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.62f * p),
			BorderWidth = 1.2f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 324,
		});

		var (portraitTex, portraitAsp) = cb.ResolvePlayerPortrait is not null
			? cb.ResolvePlayerPortrait(snap.PlayerPortraitId, currentGender)
			: (0UL, 0.68f);

		if (portraitTex != 0UL)
		{
			var inner = new EgoRect(portraitBox.X + 4f, portraitBox.Y + 4f, portraitBox.Width - 8f, portraitBox.Height - 8f);
			DrawStandingPortraitContained(ui, inner, portraitTex, portraitAsp, p, zIndex: 325);
		}
		else
		{
			float ringSz = MathF.Min(76f, portraitH - 24f);
			var ringR = new EgoRect(portraitBox.Center.X - ringSz * 0.5f, portraitBox.Center.Y - ringSz * 0.5f, ringSz, ringSz);
			string mono = !string.IsNullOrWhiteSpace(snap.PlayerName) ? snap.PlayerName.Trim()[..1] : ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.mono");
			EgoOrbitalPrimitives.DrawRingGauge(
				ui, ringR,
				Math.Clamp(snap.Stamina / (float)Math.Max(1, snap.MaxStamina), 0.1f, 1f),
				EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
				mono, "MASTER", 4.5f, drawOuterTicks: false, primaryFontSize: 24f, opacity: p, zIndex: 325);
		}

		// Floating [换立绘] button inside bottom-right of portrait card
		float swapW = 78f;
		if (ExplorationEgoUiViews.DrawCompactPill(
			ui, state, EgoId.Hash("pl_swap_portrait"),
			new EgoRect(portraitBox.Right - swapW - 6f, portraitBox.Bottom - 30f, swapW, 24f),
			ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold),
			EgoOrbitalPalette.ChampagneGold, inputBlocked, zIndex: 327))
		{
			state.PlayerPortraitPickerFilter = currentGender == EraGender.Female ? "female" : "male";
			state.PlayerPortraitPickerScroll = 0f;
			state.PlayerPortraitPickerOpen = true;
		}

		y = portraitBox.Bottom + (compact ? 6f : 8f);

		// Name + Rank Row
		ui.DrawBuffer.AddText(new EgoRect(px, y, pw, 20f), ui.TextArena.Alloc(snap.PlayerName), compact ? 14.6f : 16.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		y += compact ? 20f : 23f;

		var rkR = new EgoRect(px + 6f, y, pw - 12f, 20f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = rkR, FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.16f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.70f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(rkR.X + 4f, rkR.Y + 2f, rkR.Width - 8f, 16f), ui.TextArena.Alloc($"★ {snap.DuelistRankTitle}"), 10.2f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p), bold: true, textAlign: EgoAlign.Center, zIndex: 325);
		y += compact ? 24f : 28f;

		// Default Male / Female Gender Switcher + Collapsible "更多 ▾" (Futanari / Genderless)
		ui.DrawBuffer.AddText(new EgoRect(px, y + 2f, pw - 68f, 15f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.true")), 10.0f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f).WithAlpha(p), bold: true, zIndex: 325);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_more_gen"), new EgoRect(px + pw - 64f, y - 1f, 64f, 20f), showExtraGenders ? ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.2") : ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.3"), 0UL, EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: 326))
			state.PlayerSheetShowMoreGenders = !state.PlayerSheetShowMoreGenders;
		y += 22f;

		float gW = (pw - 6f) * 0.5f;
		float gH = compact ? 24f : 26f;
		for (int i = 0; i < s_defaultGenders.Length; i++)
		{
			var (g, gLbl) = s_defaultGenders[i];
			bool active = string.Equals(snap.PlayerGenderLabel, gLbl, StringComparison.Ordinal);
			var gr = new EgoRect(px + i * (gW + 6f), y, gW, gH);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_gen").Combine(i), gr, active ? $"★ {gLbl}" : gLbl, 0UL, active ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: 326))
				cb.ChangePlayerGender(g);
		}
		y += gH + 5f;

		if (showExtraGenders)
		{
			for (int i = 0; i < s_extraGenders.Length; i++)
			{
				var (g, gLbl) = s_extraGenders[i];
				bool active = string.Equals(snap.PlayerGenderLabel, gLbl, StringComparison.Ordinal);
				var gr = new EgoRect(px + i * (gW + 6f), y, gW, gH);
				if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_gen_ex").Combine(i), gr, active ? $"★ {gLbl}" : gLbl, 0UL, active ? EgoOrbitalPalette.RoseOrbit : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: 326))
					cb.ChangePlayerGender(g);
			}
			y += gH + 5f;
		}
		y += 3f;

		// Location & Current Outfit Box
		float locAvailH = bY - y - 8f;
		if (locAvailH >= 48f)
		{
			var locBox = new EgoRect(px, y, pw, MathF.Min(94f, locAvailH));
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = locBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.90f * p), BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
			ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 6f, locBox.Width - 16f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_player_sheet_view.left_identity_column.true.2", ("current_city_name", snap.CurrentCityName), ("district_name", snap.DistrictName))), 10.2f, EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 24f, locBox.Width - 16f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_player_sheet_view.left_identity_column.false", ("room_name", snap.RoomName), ("day", snap.Day), ("clock_text", snap.ClockText))), 9.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
			if (locBox.Height >= 66f)
			{
				IReadOnlyList<string> outfits = snap.PlayerOutfitTags is { Count: > 0 } ? snap.PlayerOutfitTags : [ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.outfits"), ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.outfits.2"), ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.outfits.3")];
				string outfitLine = ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.outfit_line") + string.Join(" ", outfits.Take(3).Select(static o => $"[{o}]"));
				ui.DrawBuffer.AddText(new EgoRect(locBox.X + 8f, locBox.Y + 43f, locBox.Width - 16f, locBox.Height - 48f), ui.TextArena.Alloc(outfitLine), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 325);
			}
		}

		// Bottom Quick World Map + Save Buttons
		float bW = (pw - 6f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_map"), new EgoRect(px, bY, bW, botBtnH), ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.4"), CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			state.TransitOverlayOpen = true;
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_save"), new EgoRect(px + bW + 6f, bY, bW, botBtnH), ViewText.Get("ui.exploration.exploration_player_sheet_view.left_identity_column.5"), CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.SaveProgress();
		}
	}

	private static void DrawStandingPortraitContained(EgoUi ui, EgoRect box, ulong texId, float aspect, float opacity, int zIndex)
	{
		float safeAsp = Math.Clamp(aspect, 0.42f, 1.45f);
		float dh = box.Height;
		float dw = dh * safeAsp;
		if (dw > box.Width)
		{
			dw = box.Width;
			dh = dw / safeAsp;
		}
		var imgRect = new EgoRect(box.Center.X - dw * 0.5f, box.Center.Y - dh * 0.5f, dw, dh);
		ui.DrawBuffer.PushClip(box);
		ui.DrawBuffer.AddImage(imgRect, texId, EgoColor.White.WithAlpha(opacity), EgoCornerRadii.All(8f), zIndex);
		ui.DrawBuffer.PopClip();
	}

	private static void RenderPlayerPortraitPickerOverlay(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float vpW,
		float vpH,
		in ExplorationEgoUiViews.Callbacks cb)
	{
		const int zBase = 345;
		EgoRect safe = ui.Input.SafeViewportRect;
		bool compact = safe.Width < 860f || safe.Height < 500f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.76f),
			ZIndex = zBase,
		});

		float mw = MathF.Min(920f, safe.Width - 28f);
		float mh = MathF.Min(610f, safe.Height - 28f);
		var dlg = new EgoRect(safe.X + (safe.Width - mw) * 0.5f, safe.Y + (safe.Height - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dlg, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			1.5f, 0.22f, zIndex: zBase + 2);

		float pad = 16f;
		ui.DrawBuffer.AddText(
			new EgoRect(dlg.X + pad, dlg.Y + 14f, dlg.Width - pad * 2f - 84f, 24f),
			ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.true")),
			compact ? 13.6f : 15.2f,
			EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);

		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_pp_close"), new EgoRect(dlg.Right - pad - 72f, dlg.Y + 10f, 72f, 30f), ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.false"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
		{
			state.PlayerPortraitPickerOpen = false;
			return;
		}

		// Filter Tabs + Custom Import Button
		float fy = dlg.Y + 48f;
		float fx = dlg.X + pad;
		(string Key, string Title)[] filters =
		[
			("male", ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.filters")),
			("female", ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.filters.2")),
			("all", ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.filters.3")),
			("custom", ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.filters.4")),
		];
		for (int i = 0; i < filters.Length; i++)
		{
			var (fKey, fTitle) = filters[i];
			bool active = string.Equals(state.PlayerPortraitPickerFilter, fKey, StringComparison.OrdinalIgnoreCase);
			float fw = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, fTitle, hasIcon: false, 28f, minW: 76f);
			if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_pp_f").Combine(i), new EgoRect(fx, fy, fw, 28f), active ? $"★ {fTitle}" : fTitle, 0UL, active ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, false, zIndex: zBase + 5))
			{
				state.PlayerPortraitPickerFilter = fKey;
				state.PlayerPortraitPickerScroll = 0f;
			}
			fx += fw + 8f;
		}

		EraGender currentGender = EraGenderRules.Parse(snap.PlayerGenderLabel, EraGender.Male);
		string importGenderTag = currentGender == EraGender.Female ? "female" : "male";
		float impW = ExplorationEgoUiViews.MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.true.2"), hasIcon: true, 28f, minW: 130f);
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_pp_import"), new EgoRect(dlg.Right - pad - impW, fy, impW, 28f), ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.true.2"), CyberIcons.PackTextureId(CyberIcon.Plus, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, false, zIndex: zBase + 5))
			cb.ImportCustomPlayerPortrait?.Invoke(importGenderTag);

		// Scrollable Standing Portrait Grid
		IReadOnlyList<PlayerPortraitOption> portraits = cb.ListPlayerPortraits is not null
			? cb.ListPlayerPortraits(state.PlayerPortraitPickerFilter)
			: PlayerPortraitCatalog.BuiltInPortraits.Where(x => x.MatchesGenderFilter(state.PlayerPortraitPickerFilter)).ToList();

		var vp = new EgoRect(dlg.X + pad, fy + 38f, dlg.Width - pad * 2f, MathF.Max(140f, dlg.Bottom - fy - 38f - pad));
		int cols = compact ? 3 : 4;
		const float cellGap = 10f;
		const float cellH = 216f;
		float usableW = vp.Width - 10f;
		float cellW = MathF.Floor((usableW - cellGap * (cols - 1)) / cols);
		int rowCount = Math.Max(1, (portraits.Count + cols - 1) / cols);
		float totalH = rowCount * (cellH + cellGap) - cellGap;
		float maxScroll = MathF.Max(0f, totalH - vp.Height);
		if (ui.TryConsumeScrollWheel(vp, out EgoVec2 wheel))
			state.PlayerPortraitPickerScroll -= wheel.Y * 52f;
		state.PlayerPortraitPickerScroll = Math.Clamp(state.PlayerPortraitPickerScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(vp);
		if (portraits.Count == 0)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(vp.X + 20f, vp.Center.Y - 22f, vp.Width - 40f, 44f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.false.2")),
				11.8f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Wrap, maxLines: 3, zIndex: zBase + 5);
		}
		else
		{
			for (int i = 0; i < portraits.Count; i++)
			{
				PlayerPortraitOption opt = portraits[i];
				int r = i / cols;
				int c = i % cols;
				var cr = new EgoRect(vp.X + c * (cellW + cellGap), vp.Y + r * (cellH + cellGap) - state.PlayerPortraitPickerScroll, cellW, cellH);
				if (cr.Bottom < vp.Y - 12f || cr.Y > vp.Bottom + 12f)
					continue;

				bool isSelected = string.Equals(snap.PlayerPortraitId, opt.Id, StringComparison.OrdinalIgnoreCase);
				bool hov = vp.Contains(ui.Input.PointerPos) && cr.Contains(ui.Input.PointerPos);
				EgoColor ac = isSelected ? EgoOrbitalPalette.ChampagneGold : (hov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim);

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cr,
					FillColor = (isSelected ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill)).WithAlpha(0.95f),
					BorderColor = ac,
					BorderWidth = isSelected ? 1.8f : 1.0f,
					Radius = EgoCornerRadii.All(12f),
					ZIndex = zBase + 4,
				});

				var imgArea = new EgoRect(cr.X + 6f, cr.Y + 6f, cr.Width - 12f, cr.Height - 52f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = imgArea, FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.85f), Radius = EgoCornerRadii.All(8f), ZIndex = zBase + 4 });
				var (texId, asp) = cb.ResolvePlayerPortrait is not null
					? cb.ResolvePlayerPortrait(opt.Id, currentGender)
					: (0UL, 0.68f);
				if (texId != 0UL)
					DrawStandingPortraitContained(ui, imgArea, texId, asp, 1f, zIndex: zBase + 5);

				// Source tag top-left
				string srcBadge = opt.SourceKind switch { "custom" => ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.src_badge"), "mod" => "Mod", _ => ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.src_badge.2") };
				EgoColor srcCol = opt.SourceKind switch { "custom" => EgoOrbitalPalette.EmeraldGlow, "mod" => EgoOrbitalPalette.RoseOrbit, _ => EgoOrbitalPalette.SoftCyan };
				var sbR = new EgoRect(imgArea.X + 5f, imgArea.Y + 5f, 44f, 18f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = sbR, FillColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.86f), BorderColor = srcCol.WithAlpha(0.75f), BorderWidth = 0.9f, Radius = EgoCornerRadii.All(5f), ZIndex = zBase + 6 });
				ui.DrawBuffer.AddText(new EgoRect(sbR.X + 2f, sbR.Y + 2f, sbR.Width - 4f, 14f), ui.TextArena.Alloc(srcBadge), 9.4f, srcCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f), bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 7);

				if (isSelected)
				{
					var curR = new EgoRect(imgArea.Right - 48f, imgArea.Y + 5f, 43f, 18f);
					ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = curR, FillColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.92f), Radius = EgoCornerRadii.All(5f), ZIndex = zBase + 6 });
					ui.DrawBuffer.AddText(new EgoRect(curR.X + 2f, curR.Y + 2f, curR.Width - 4f, 14f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.player_portrait_picker_overlay.true.3")), 9.2f, EgoOrbitalPalette.CanvasVoid, bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 7);
				}

				ui.DrawBuffer.AddText(new EgoRect(cr.X + 8f, imgArea.Bottom + 5f, cr.Width - 16f, 17f), ui.TextArena.Alloc(opt.Label), 11.4f, (isSelected ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.TextBright), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);
				ui.DrawBuffer.AddText(new EgoRect(cr.X + 8f, imgArea.Bottom + 24f, cr.Width - 16f, 15f), ui.TextArena.Alloc(opt.Subtitle), 9.4f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 6);

				if (hov && ui.TryConsumePointerRelease())
					cb.SelectPlayerPortrait?.Invoke(opt.Id);
			}
		}
		ui.DrawBuffer.PopClip();

		if (maxScroll > 1f)
		{
			float trackH = vp.Height - 4f;
			float thumbH = Math.Clamp((vp.Height / totalH) * trackH, 26f, trackH);
			float thumbY = vp.Y + 2f + (trackH - thumbH) * (state.PlayerPortraitPickerScroll / maxScroll);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, vp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.32f), Radius = EgoCornerRadii.All(2f), ZIndex = zBase + 6 });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(vp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.75f), Radius = EgoCornerRadii.All(2f), ZIndex = zBase + 7 });
		}

		if (ui.TryConsumePointerRelease(!dlg.Contains(ui.Input.PointerPos)))
			state.PlayerPortraitPickerOpen = false;
	}

	private static void RenderCenterVitalsAndTalentsColumn(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect pane,
		bool compact,
		float p,
		bool inputBlocked)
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
		if (!inputBlocked && ui.TryConsumeScrollWheel(vp, out EgoVec2 wheel))
			s_midScroll -= wheel.Y * 44f;
		s_midScroll = Math.Clamp(s_midScroll, 0f, maxScroll);

		ui.DrawBuffer.PushClip(vp);
		float x = vp.X;
		float y = vp.Y - s_midScroll;

		EgoColor goldCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		EgoColor cyanCol = EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);
		EgoColor roseCol = EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);

		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.true")), 11.2f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column"), $"{snap.Stamina} / {snap.MaxStamina}", snap.Stamina / (float)Math.Max(1, snap.MaxStamina), EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan, p);
		y += 30f;
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.2"), $"{snap.Spirit} / {snap.MaxSpirit}", snap.Spirit / (float)Math.Max(1, snap.MaxSpirit), EgoOrbitalPalette.SoftCyan, EgoOrbitalPalette.RoseOrbit, p);
		y += 30f;
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.3"), $"{snap.Mood} / 100", snap.Mood / 100f, EgoOrbitalPalette.ChampagneGold, EgoOrbitalPalette.EmeraldGlow, p);
		y += 30f;
		float expRatio = snap.VisitedRoomCount / (float)Math.Max(1, snap.TotalRoomCount);
		DrawVitalBar(ui, new EgoRect(x, y, cw, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.4"), $"{snap.VisitedRoomCount}/{snap.TotalRoomCount} ({(int)MathF.Round(expRatio * 100f)}%)", expRatio, EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold, p);
		y += 36f;

		// 6 Career KPI Cards (2×3 Grid)
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.true.2")), 11.2f, cyanCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		int winRate = snap.DuelsPlayed > 0 ? (int)MathF.Round(snap.DuelsWon * 100f / snap.DuelsPlayed) : 0;
		int towerClears = state.DungeonSnapshot?.TotalClears ?? 0;
		int towerBest = state.DungeonSnapshot?.BestFloorReached ?? 0;
		int cityCount = snap.Cities?.Count ?? 3;

		(string Title, string Val, EgoColor Col)[] kpis =
		[
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis"), $"{snap.DpCoins} DP", EgoOrbitalPalette.ChampagneGold),
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.2"), ViewText.Format("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.3", ("reputation", snap.Reputation)), EgoOrbitalPalette.ElectricCyan),
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.4"), ViewText.Format("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.5", ("duels_won", snap.DuelsWon), ("duels_played", snap.DuelsPlayed), ("win_rate", winRate)), EgoOrbitalPalette.EmeraldGlow),
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.6"), ViewText.Format("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.7", ("tower_clears", towerClears), ("tower_best", towerBest)), EgoOrbitalPalette.RoseOrbit),
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.8"), $"{snap.UnlockedSpiritCount} / {snap.TotalSpiritCount}", EgoOrbitalPalette.ChampagneGold),
			(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.9"), ViewText.Format("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.kpis.10", ("city_count", cityCount), ("party_count", snap.PartyCount)), EgoOrbitalPalette.SoftCyan),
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
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 16f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.true.3")), 10.8f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 20f;
		IReadOnlyList<string> keyItems = snap.PlayerKeyItems is { Count: > 0 } ? snap.PlayerKeyItems : [ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.key_items"), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.key_items.2"), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.key_items.3")];
		y = DrawTagChipFlow(ui, keyItems, x, y, cw, EgoOrbitalPalette.ChampagneGold, p) + 10f;

		// eraOCG2 [素質 / 称号] Chips
		ui.DrawBuffer.AddText(new EgoRect(x, y, cw, 16f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.true.4")), 10.8f, roseCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 20f;
		IReadOnlyList<string> talents = snap.PlayerTalents is { Count: > 0 } ? snap.PlayerTalents : [ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.talents"), ViewText.Get("ui.exploration.exploration_player_sheet_view.center_vitals_and_talents_column.talents.2")];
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
		bool inputBlocked,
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
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.right_deck_and_bonds_column.true")), 11.0f, goldCol.WithAlpha(p), bold: true, zIndex: 325);
		y += 22f;

		var deckBox = new EgoRect(x, y, w, 90f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = deckBox, FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.92f * p), BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.55f * p), BorderWidth = 1f, Radius = EgoCornerRadii.All(10f), ZIndex = 324 });
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 10f, deckBox.Y + 8f, deckBox.Width - 20f, 20f), ui.TextArena.Alloc(snap.ActiveDeckName), 12.6f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);
		ui.DrawBuffer.AddText(new EgoRect(deckBox.X + 10f, deckBox.Y + 32f, deckBox.Width - 20f, 16f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_player_sheet_view.right_deck_and_bonds_column.false", ("value", $"{(snap.ShopIsOpen ? $"营业中({snap.ShopCustomerCount}客)" : "休业")}"), ("shop_staff_count", snap.ShopStaffCount))), 10.2f, EgoOrbitalPalette.TextMuted.WithAlpha(p), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 325);

		float btnW = (deckBox.Width - 26f) * 0.5f;
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_deck_btn"), new EgoRect(deckBox.X + 10f, deckBox.Bottom - 33f, btnW, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.right_deck_and_bonds_column"), CyberIcons.PackTextureId(CyberIcon.Layers, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.ExecuteCommand(300);
		}
		if (ExplorationEgoUiViews.DrawCompactPill(ui, state, EgoId.Hash("pl_shop_btn"), new EgoRect(deckBox.X + 16f + btnW, deckBox.Bottom - 33f, btnW, 26f), ViewText.Get("ui.exploration.exploration_player_sheet_view.right_deck_and_bonds_column.2"), CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked, zIndex: 326))
		{
			state.PlayerSheetOverlayOpen = false;
			cb.OpenCardShop();
		}

		y = deckBox.Bottom + 14f;
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 18f), ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_player_sheet_view.right_deck_and_bonds_column.true.2")), 11.0f, EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.5f).WithAlpha(p), bold: true, zIndex: 325);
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
			bool hov = !inputBlocked && br.Contains(input.PointerPos);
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
