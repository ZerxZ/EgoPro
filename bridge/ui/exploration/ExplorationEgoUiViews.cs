using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Pure <see cref="EgoGui"/> low-level 16:9 renderer for EgoPro's Exploration &amp; Daily Life stage
/// modeled faithfully on <b>eraOCG2</b> (text-first continuous narrative &amp; numbered command workflow)
/// harmonized with <see cref="MainLobbyEgoUiHost"/>'s deep royal-indigo visual system:
/// <para>
/// • <b>Zero awkward placeholder mannequins</b>: the left 72% is dedicated to the spacious scrollable
///   eraOCG2 story &amp; dialogue log, framed above by the active room &amp; same-room target bar and below by
///   the <c>[100]</c>–<c>[400]</c> Era numbered command dock.<br/>
/// • <b>Right 28% eraOCG2 Status Column</b>: compact MASTER vital bars (体力/气力/DP/口碑, strictly zero Duel LP),
///   TARGET profile panel with compact card-art portrait slot (custom <c>avatars/</c> PNG or signature ace card),
///   clickable 3×3 fog-of-war tile map, and Starlight city dispatches.<br/>
/// • <b>120Hz Zero-GC</b>: zero per-frame string/array/closure allocations; respects <c>LowEffectsMode</c>.
/// </para>
/// </summary>
public static class ExplorationEgoUiViews
{
	private const float HalfPi = MathF.PI * 0.5f;

	public readonly record struct PortraitVisualInfo(
		ulong TextureId,
		float Aspect,
		string OutfitTag,
		string OutfitLabel,
		int AvailableOutfitCount,
		bool IsTallStanding);

	public readonly struct Callbacks
	{
		public required Action<string> SelectTarget { get; init; }
		public required Action ToggleGroupMode { get; init; }
		public required Action<string> MoveToRoom { get; init; }
		public required Action<int, int> StepCompass { get; init; }
		public required Action<string> TravelToDistrict { get; init; }
		public required Action<string> TravelToCity { get; init; }
		public required Action<EraGender> ChangePlayerGender { get; init; }
		public required Action RerollOverworld { get; init; }
		public required Action<int> ExecuteCommand { get; init; }
		public required Action<string> ToggleCompanion { get; init; }
		public required Action<string> SetLeadCompanion { get; init; }
		public required Action DismissAllCompanions { get; init; }
		public required Action CycleStoryteller { get; init; }
		public required Action TriggerIncidentNow { get; init; }
		public required Action<ExplorationIncidentSnapshot, bool> ExecuteIncidentAction { get; init; }
		public required Action<string> DismissIncident { get; init; }
		public required Action ToggleLowEffects { get; init; }
		public required Action TogglePresentationMode { get; init; }
		public required Action<ExplorationInteractionMode> SetInteractionMode { get; init; }
		public required Action ToggleVnTheater { get; init; }
		public required Action ToggleSafeStreamMode { get; init; }
		public required Action<string> CycleNpcOutfit { get; init; }
		public required Action OpenDungeonTower { get; init; }
		public required Action OpenSpiritChamber { get; init; }
		public required Action<string> ConfirmWagerLaunch { get; init; }
		public required Action<string> SummonSpirit { get; init; }
		public required Action<string> DismissSpirit { get; init; }
		public required Action BatchSummonFavorites { get; init; }
		public required Action<string> ToggleFavoriteNpc { get; init; }
		public required Action<string> ToggleShopStaff { get; init; }
		public required Action DungeonStartRun { get; init; }
		public required Action<string> DungeonEnterNode { get; init; }
		public required Action DungeonRestHeal { get; init; }
		public required Action<int> DungeonRestPurgeCard { get; init; }
		public required Action<string> DungeonPickRelic { get; init; }
		public required Action<string> DungeonMysteryChoice { get; init; }
		public required Action DungeonAbandonRun { get; init; }
		public required Action OpenCardShop { get; init; }
		public required Action SaveProgress { get; init; }
		public required Action<int> SaveToWorldSlot { get; init; }
		public required Action QuickAutoSaveWorld { get; init; }
		public required Action<int> LoadFromWorldSlot { get; init; }
		public required Action<int> DeleteWorldSlot { get; init; }
		public required Action ReturnToLobby { get; init; }
		public required Func<string, ulong> ResolveAvatarTextureId { get; init; }
		public required Func<string, string, ulong> ResolveSpeakerAvatarTextureId { get; init; }
		public required Func<TargetNpcSnapshot, ulong> ResolvePortraitTextureId { get; init; }
		public required Func<TargetNpcSnapshot, PortraitVisualInfo> ResolvePortraitInfo { get; init; }
		public required Func<string, ulong> ResolveRoomBannerTextureId { get; init; }
		public required Func<string, string, (ulong TextureId, float Aspect)> ResolveSceneBackgroundTextureId { get; init; }
		public required Func<TargetNpcSnapshot, ulong> ResolveSignatureCardTextureId { get; init; }
	}

	public static void RenderAll(EgoUi ui, ExplorationEgoUiState state, in Callbacks cb)
	{
		ExplorationUiSnapshot? snap = state.Snapshot;
		if (snap is null)
			return;

		EgoVec2 vp = ui.Input.ViewportSize;
		float w = MathF.Max(760f, vp.X);
		float h = MathF.Max(480f, vp.Y);
		bool modalBlocksBase = state.HasModalOpen;

		// 0. Full-Bleed 16:9 Starlight City Scenery Backdrop + Atmospheric Readability Scrims
		RenderUnifiedBackdrop(ui, state, snap, w, h, in cb);

		const float pad = 12f;
		const float colGap = 12f;
		const float topH = 48f;

		// 1. Clean Single-Row Top Header Bar (ZERO truncated labels!)
		var topRect = new EgoRect(pad, pad, w - pad * 2f, topH);
		RenderTopHeaderBar(ui, state, snap, topRect, modalBlocksBase, in cb);

		// 2. Three Interaction Modes (1-Click Top-Bar Switcher):
		//    - Mode 1 (GalSlg): Traditional SLG/Galgame 16:9 scenery + standing portraits + VN dialogue + 12-button dock
		//    - Mode 2 (ThreeColumnChronicle): Lilith's Throne 3-column dark novel reader + 5×3 hotkey grid + bottom-left roguelike minimap
		//    - Mode 3 (EraClassic): eraOCG2 2-column classic text terminal + [100]..[400] Era command matrix
		float bodyY = topRect.Bottom + 10f;
		float bodyH = MathF.Max(300f, h - bodyY - pad);

		if (state.InteractionMode == ExplorationInteractionMode.GalSlg)
		{
			var stageArea = new EgoRect(pad, bodyY, w - pad * 2f, bodyH);
			RenderGalgamePortraitStage(ui, state, snap, stageArea, modalBlocksBase, in cb);
		}
		else if (state.InteractionMode == ExplorationInteractionMode.ThreeColumnChronicle)
		{
			var stageArea = new EgoRect(pad, bodyY, w - pad * 2f, bodyH);
			ExplorationThreeColumnChronicleView.Render(ui, state, snap, stageArea, modalBlocksBase, in cb);
		}
		else
		{
			float rightW = Math.Clamp(w * 0.275f, 344f, 412f);
			float leftW = MathF.Max(420f, w - pad * 2f - rightW - colGap);

			var leftArea = new EgoRect(pad, bodyY, leftW, bodyH);
			var rightArea = new EgoRect(leftArea.Right + colGap, bodyY, rightW, bodyH);

			RenderEraLeftStage(ui, state, snap, leftArea, modalBlocksBase, in cb);
			RenderEraRightSidebar(ui, state, snap, rightArea, modalBlocksBase, in cb);
		}

		// 3. Floating Toast Notification Pill
		if (state.ToastAlpha > 0.01f && !string.IsNullOrEmpty(state.ToastText))
			RenderToastBanner(ui, state, w, topRect.Bottom + 10f);

		// 4. Interactive Decoupled Modal Overlays (Multi-City Overworld Map, eraOCG2 Character Dossier, Player Sheet, Dungeon Tower, Save/Load, Wager, Incident, Radial Wheel)
		if (state.TransitOverlayProgress > 0.01f)
			ExplorationOverworldMapView.Render(ui, state, snap, w, h, in cb);
		if (state.CharInfoOverlayProgress > 0.01f)
			ExplorationCharacterDossierView.Render(ui, state, snap, w, h, in cb);
		if (state.PlayerSheetOverlayProgress > 0.01f)
			ExplorationPlayerSheetView.Render(ui, state, snap, w, h, in cb);
		if (state.DungeonOverlayProgress > 0.01f)
			ExplorationEgoUiModals.RenderDungeonTowerOverlay(ui, state, w, h, in cb);
		if (state.SaveLoadOverlayProgress > 0.01f)
			ExplorationEgoUiModals.RenderWorldSaveLoadModal(ui, state, w, h, in cb);
		if (state.WagerModalProgress > 0.01f && state.PendingWagerLaunch is not null)
			ExplorationEgoUiModals.RenderWagerLaunchModal(ui, state, w, h, in cb);
		if (state.IncidentModalProgress > 0.01f && state.ActiveIncidentModal is not null)
			RenderIncidentDetailModal(ui, state, snap, w, h, in cb);
		if (state.RadialMenuProgress > 0.01f)
			RenderRadialMenuOverlay(ui, state, w, h, in cb);

		// 5. First-Class EgoGui VN / Galgame Fullscreen Overlays (NVL Novel Mode & Backlog History)
		var fullVp = new EgoRect(0f, 0f, w, h);
		if (state.IsNvlOverlayOpen)
		{
			var vnActions = new EgoDialogueBalloonActions
			{
				OnToggleStoryTheater = cb.ToggleVnTheater,
				StoryTheaterLabel = state.VnTheaterActive ? "退出剧场" : "VN剧场",
				StoryTheaterActive = state.VnTheaterActive,
			};
			EgoDialogueBalloon.Render(ui, state.VnDialogue, default, fullVp, inputBlocked: state.VnDialogue.BacklogOpen, actions: vnActions, baseZIndex: 280);
		}
		if (state.VnDialogue.BacklogOpen)
			EgoDialogueBacklogView.Render(ui, state.VnDialogue, fullVp, baseZIndex: 360);
	}

	// =========================================================================
	// 0. Full-Bleed 16:9 Scene Background Artwork + Time-of-Day Atmospheric Scrim
	// =========================================================================

	private static void RenderUnifiedBackdrop(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		float w,
		float h,
		in Callbacks cb)
	{
		EgoColor districtTint = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);
		EgoColor topBg = EgoOrbitalPalette.CanvasVoid;
		EgoColor botBg = EgoOrbitalPalette.ObsidianBot;

		// Base gradient fallback
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, w, h),
			FillColor = topBg,
			GradientEndColor = botBg,
			GradientAngleDeg = 135f,
		});

		// Full-bleed 16:9 anime scenery artwork (BYOD override OR 100% original Starlight City art!)
		var (bgTex, bgAspect) = cb.ResolveSceneBackgroundTextureId(snap.DistrictId, snap.RoomId);
		if (bgTex != 0UL)
		{
			float safeAspect = bgAspect > 0.2f ? bgAspect : (16f / 9f);
			float vpAspect = h > 1f ? (w / h) : (16f / 9f);
			float drawW, drawH;
			if (vpAspect >= safeAspect)
			{
				drawW = w;
				drawH = w / safeAspect;
			}
			else
			{
				drawH = h;
				drawW = h * safeAspect;
			}
			var bgRect = new EgoRect((w - drawW) * 0.5f, (h - drawH) * 0.5f, drawW, drawH);

			// Subtle time-of-day atmospheric color grading (bright crisp day, warm dusk, serene moonlit night)
			bool isDusk = string.Equals(snap.TimeSlotLabel, "黄昏", StringComparison.Ordinal)
				|| string.Equals(snap.TimeSlotLabel, "傍晚", StringComparison.Ordinal);
			float bright = state.GalStagePortraitMode ? 1.0f : 0.42f;
			EgoColor imgTint = snap.IsNight
				? EgoColor.FromFloats(0.58f * bright, 0.68f * bright, 0.92f * bright, 1f)
				: (isDusk
					? EgoColor.FromFloats(1.0f * bright, 0.88f * bright, 0.78f * bright, 1f)
					: EgoColor.FromFloats(0.96f * bright, 0.98f * bright, 1.0f * bright, 1f));

			ui.DrawBuffer.PushClip(new EgoRect(0f, 0f, w, h));
			ui.DrawBuffer.AddImage(bgRect, bgTex, imgTint, default, 0);
			ui.DrawBuffer.PopClip();

			// Top atmospheric readability gradient behind top header bar (theme-synchronized!)
			EgoColor scrimBase = EgoOrbitalPalette.CanvasVoid;
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(0f, 0f, w, 108f),
				FillColor = scrimBase.WithAlpha(0.84f),
				GradientEndColor = scrimBase.WithAlpha(0f),
				GradientAngleDeg = 90f,
			});

			// Bottom cinematic readability gradient behind dialogue box + 12-action categorized dock
			float botScrimH = MathF.Min(h * 0.50f, 340f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(0f, h - botScrimH, w, botScrimH),
				FillColor = scrimBase.WithAlpha(0f),
				GradientEndColor = scrimBase.WithAlpha(0.92f),
				GradientAngleDeg = 90f,
			});
		}
		else
		{
			// Subtle ambient orbital ring watermark when no background image is available
			float ringD = MathF.Min(w, h) * 0.82f;
			ui.DrawBuffer.AddOrbitalRing(
				bounds: new EgoRect(w * 0.36f - ringD * 0.5f, h * 0.50f - ringD * 0.5f, ringD, ringD),
				mode: EgoOrbitalRingMode.OrbitalDashed,
				fillColor: districtTint.WithAlpha(0.06f),
				trackColor: EgoColor.Transparent,
				glowColor: EgoOrbitalPalette.ChampagneGold.WithAlpha(0.05f),
				outerRadiusRatio: 0.48f,
				thicknessPx: 1.2f,
				segmentCount: 48f,
				dashRatio: 0.34f,
				rotationAngleRad: state.AmbientOrbitAngle * 0.16f,
				sweepSpeed: 0.10f,
				sweepIntensity: 0.12f);
		}
	}

	// =========================================================================
	// 1. Clean Single-Row Top Header Bar (Guaranteed ZERO Truncated Labels!)
	// =========================================================================

	private static void RenderTopHeaderBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect bar,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, bar, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1f, frostStrength: 0.12f);

		// Right-side utility pills with exact generous widths so NO icon+CJK label ever clips into "..."!
		float rx = bar.Right - 8f;
		const float btnYOffset = 8f;
		const float btnH = 32f;
		const float gap = 5f;

		rx -= 62f;
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_lobby"), new EgoRect(rx, bar.Y + btnYOffset, 62f, btnH), "大厅", CyberIcons.PackTextureId(CyberIcon.Home, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, inputBlocked))
			cb.ReturnToLobby();

		rx -= (62f + gap);
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_save"), new EgoRect(rx, bar.Y + btnYOffset, 62f, btnH), "存档", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
			cb.SaveProgress();

		rx -= (72f + gap);
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_fx"), new EgoRect(rx, bar.Y + btnYOffset, 72f, btnH), state.LowEffectsMode ? "低配" : "高画质", CyberIcons.PackTextureId(CyberIcon.Zap, state.LowEffectsMode ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.ChampagneGold), state.LowEffectsMode ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.ToggleLowEffects();

		if (state.GalStagePortraitMode)
		{
			rx -= (76f + gap);
			EgoColor safeCol = state.SafeStreamMode ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.RoseOrbit;
			if (DrawCompactPill(ui, state, EgoId.Hash("tb_safe"), new EgoRect(rx, bar.Y + btnYOffset, 76f, btnH), state.SafeStreamMode ? "安心开" : "全服装", CyberIcons.PackTextureId(CyberIcon.Shield, safeCol), safeCol, inputBlocked))
				cb.ToggleSafeStreamMode();
		}

		// 3-Mode Inline Segmented Switcher: [SLG] | [三栏] | [Era]
		const float segW = 148f;
		rx -= (segW + gap);
		RenderThreeModeSwitcher(ui, state, new EgoRect(rx, bar.Y + btnYOffset, segW, btnH), inputBlocked, in cb);

		rx -= (74f + gap);
		bool towerActive = state.DungeonSnapshot is { HasActiveRun: true };
		EgoColor twCol = towerActive ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.SoftCyan;
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_tower"), new EgoRect(rx, bar.Y + btnYOffset, 74f, btnH), towerActive ? "迷宫中" : "迷宫塔", CyberIcons.PackTextureId(CyberIcon.Swords, twCol), twCol, inputBlocked))
			cb.OpenDungeonTower();

		rx -= (76f + gap);
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_shop"), new EgoRect(rx, bar.Y + btnYOffset, 76f, btnH), snap.ShopIsOpen && snap.ShopCustomerCount > 0 ? $"店({snap.ShopCustomerCount})" : "卡店", CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.OpenCardShop();

		rx -= (66f + gap);
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_player"), new EgoRect(rx, bar.Y + btnYOffset, 66f, btnH), "人物", CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.CloseAllOverlays();
			state.PlayerSheetOverlayOpen = true;
		}

		// Left side: Weather Halo + Compact Unclipped Date/Time + Location + Vitals Pill
		float lx = bar.X + 10f;
		float maxLeftRight = rx - 10f;

		EgoOrbitalPrimitives.DrawIconWithOrbitalHalo(
			ui, new EgoVec2(lx + 14f, bar.Center.Y), 28f, state.WeatherIconId, EgoOrbitalPalette.ChampagneGold, 0.56f);
		lx += 34f;

		var dtSlice = ui.TextArena.Alloc(state.FullDateClockText);
		float measuredDtW = ui.MeasureText(state.FullDateClockText.AsSpan(), 12.2f, bold: true).X + 8f;
		float dtW = MathF.Min(measuredDtW, MathF.Max(150f, (maxLeftRight - lx) * 0.42f));
		ui.DrawBuffer.AddText(new EgoRect(lx, bar.Y + 14f, dtW, 20f), dtSlice, 12.2f, EgoOrbitalPalette.ChampagneGold, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		lx += dtW + 6f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(lx, bar.Y + 12f, 1.2f, bar.Height - 24f),
			FillColor = EgoOrbitalPalette.BorderDim,
		});
		lx += 9f;

		float vitalsReserve = state.GalStagePortraitMode && (maxLeftRight - lx) > 310f ? 196f : 0f;
		float buffReserve = !string.IsNullOrEmpty(state.ResonanceBuffText) && (maxLeftRight - lx - vitalsReserve) > 250f ? 124f : 0f;

		float locAvail = MathF.Max(100f, maxLeftRight - lx - vitalsReserve - buffReserve);
		var locSlice = ui.TextArena.Alloc(state.LocationCoordText);
		ui.DrawBuffer.AddText(new EgoRect(lx, bar.Y + 14f, locAvail, 20f), locSlice, 13.0f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		if (vitalsReserve > 0f)
		{
			float vx = maxLeftRight - vitalsReserve - buffReserve + 4f;
			var vitR = new EgoRect(vx, bar.Y + 8f, vitalsReserve - 8f, 32f);
			bool vitHov = !inputBlocked && vitR.Contains(ui.Input.PointerPos);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, vitR, 14f,
				vitHov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill, EgoOrbitalPalette.ObsidianBot,
				vitHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, vitHov ? 1.3f : 1f, 0f);

			EgoColor stCol = state.StaminaRatio > 0.35f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
			var stS = ui.TextArena.Alloc($"体 {state.StaminaText}");
			ui.DrawBuffer.AddText(new EgoRect(vitR.X + 10f, vitR.Y + 8f, 92f, 16f), stS, 11.0f, stCol, bold: true, monospace: true);

			var dpS = ui.TextArena.Alloc(state.DpText);
			ui.DrawBuffer.AddText(new EgoRect(vitR.Right - 90f, vitR.Y + 8f, 80f, 16f), dpS, 11.2f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.End, monospace: true);

			if (vitHov && ui.Input.PointerReleased)
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
			}
		}

		if (buffReserve > 0f)
		{
			var buffR = new EgoRect(maxLeftRight - 120f, bar.Y + 10f, 120f, 28f);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, buffR, 14f,
				EgoColor.FromRgba(34, 18, 44, 214), EgoColor.FromRgba(20, 14, 34, 224),
				EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.RoseOrbit, 1f, 0f);
			var bfSlice = ui.TextArena.Alloc(state.ResonanceBuffText);
			ui.DrawBuffer.AddText(new EgoRect(buffR.X + 6f, buffR.Y + 6f, buffR.Width - 12f, 16f), bfSlice, 10.2f, EgoOrbitalPalette.RoseOrbit, bold: true, textAlign: EgoAlign.Center, monospace: true);
		}
	}

	private static void RenderThreeModeSwitcher(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoRect box,
		bool inputBlocked,
		in Callbacks cb)
	{
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = box,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.78f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.75f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
		});

		ReadOnlySpan<(ExplorationInteractionMode Mode, string Label, EgoColor Accent)> modes =
		[
			(ExplorationInteractionMode.GalSlg, "剧场", EgoOrbitalPalette.ElectricCyan),
			(ExplorationInteractionMode.ThreeColumnChronicle, "书卷", EgoOrbitalPalette.RoseOrbit),
			(ExplorationInteractionMode.EraClassic, "经典", EgoOrbitalPalette.ChampagneGold),
		];

		float segW = (box.Width - 6f) / 3f;
		var input = ui.Input;
		for (int i = 0; i < 3; i++)
		{
			var (mode, lbl, accent) = modes[i];
			bool active = state.InteractionMode == mode;
			var sr = new EgoRect(box.X + 3f + i * segW, box.Y + 3f, segW, box.Height - 6f);
			bool hov = !inputBlocked && sr.Contains(input.PointerPos);

			if (active || hov)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = sr,
					FillColor = active ? accent.WithAlpha(0.24f) : EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.75f),
					BorderColor = active ? accent : EgoOrbitalPalette.BorderDim,
					BorderWidth = active ? 1.2f : 0.8f,
					Radius = EgoCornerRadii.All(7f),
				});
			}

			ui.DrawBuffer.AddText(
				new EgoRect(sr.X, sr.Y + 5f, sr.Width, 16f),
				ui.TextArena.Alloc(lbl),
				10.6f,
				active ? accent : (hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted),
				bold: active,
				textAlign: EgoAlign.Center);

			if (hov && input.PointerReleased && !active)
				cb.SetInteractionMode(mode);
		}
	}

	// =========================================================================
	// 2A. LEFT MAIN STAGE (72% Width): Pure eraOCG2 Room Bar + Story Terminal + [100]..[400] Commands
	// =========================================================================

	private static void RenderEraLeftStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool inputBlocked,
		in Callbacks cb)
	{
		const float presenceH = 74f;
		float cmdH = 178f;
		float logH = MathF.Max(150f, area.Height - presenceH - cmdH - 18f);

		var presenceRect = new EgoRect(area.X, area.Y, area.Width, presenceH);
		var logRect = new EgoRect(area.X, presenceRect.Bottom + 9f, area.Width, logH);
		var cmdRect = new EgoRect(area.X, logRect.Bottom + 9f, area.Width, cmdH);

		RenderRoomAndTargetStrip(ui, state, snap, presenceRect, inputBlocked, in cb);
		RenderEraStoryTerminal(ui, state, snap, logRect, inputBlocked, in cb);
		RenderEraCommandMatrix(ui, state, snap, cmdRect, inputBlocked, in cb);
	}

	private static void RenderRoomAndTargetStrip(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect box,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor dCol = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, box, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			dCol.WithAlpha(0.45f), dCol, 1f, frostStrength: 0.10f);

		// Top sub-row: Room Name + Atmospheric Room Description
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(box.X + 12f, box.Y + 9f, 3.5f, 17f),
			FillColor = dCol,
			Radius = EgoCornerRadii.All(2f),
		});

		var rnSlice = ui.TextArena.Alloc(snap.RoomName);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 22f, box.Y + 8f, 168f, 20f), rnSlice, 13.6f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var rdSlice = ui.TextArena.Alloc(snap.RoomDescription);
		ui.DrawBuffer.AddText(new EgoRect(box.X + 194f, box.Y + 10f, MathF.Max(120f, box.Width - 208f), 17f), rdSlice, 11.4f, EgoOrbitalPalette.TextMuted, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// Subtle horizontal rule
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(box.X + 12f, box.Y + 34f, box.Width - 24f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f),
		});

		// Bottom sub-row: eraOCG2 同室角色 (TARGET Switcher) + [全员互动] + [档案]
		float rowY = box.Y + 40f;
		var lblSlice = ui.TextArena.Alloc("同室角色");
		ui.DrawBuffer.AddText(new EgoRect(box.X + 14f, rowY + 6f, 58f, 16f), lblSlice, 11.2f, EgoOrbitalPalette.TextMuted, bold: true);

		float cx = box.X + 76f;
		float rightEdge = box.Right - 10f;

		// Fixed rightmost [全员互动] + [卡灵] buttons
		bool grp = snap.IsGroupInteractionMode;
		EgoColor grpCol = grp ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.ChampagneGold;
		float grpW = 90f;
		if (DrawCompactPill(ui, state, EgoId.Hash("era_grp"), new EgoRect(rightEdge - grpW, rowY, grpW, 28f), grp ? "全员 · 开" : "全员互动", CyberIcons.PackTextureId(CyberIcon.Users, grpCol), grpCol, inputBlocked))
			cb.ToggleGroupMode();
		float spW = 70f;
		if (DrawCompactPill(ui, state, EgoId.Hash("era_sp"), new EgoRect(rightEdge - grpW - spW - 6f, rowY, spW, 28f), "卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.OpenSpiritChamber();
		float maxNpcX = rightEdge - grpW - spW - 14f;

		int npCount = Math.Min(6, snap.PresentNpcs.Count);
		if (npCount == 0)
		{
			var noneSlice = ui.TextArena.Alloc("当前地点暂无其他决斗者 · 可点击右侧街区地图漫步或使用下方指令");
			ui.DrawBuffer.AddText(new EgoRect(cx, rowY + 6f, MathF.Max(100f, maxNpcX - cx), 17f), noneSlice, 11.2f, EgoOrbitalPalette.TextDim, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			return;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		for (int i = 0; i < npCount; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			EgoColor col = state.PresentNpcColors[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			float chipW = npc.IsFollowing ? 124f : 104f;
			if (cx + chipW > maxNpcX)
				break;

			var chipR = new EgoRect(cx, rowY, chipW, 28f);
			bool hov = !inputBlocked && chipR.Contains(input.PointerPos);
			ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("tgt_tab").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: selected);

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, chipR, 14f,
				selected ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
				selected ? col.WithAlpha(0.26f) : EgoOrbitalPalette.ObsidianBot,
				selected ? EgoOrbitalPalette.ElectricCyan : col.WithAlpha(0.42f),
				selected ? EgoOrbitalPalette.ElectricCyan : col,
				borderWidth: selected ? 1.4f : 1.0f,
				frostStrength: 0f,
				hoverProgress: st.HoverProgress,
				pressProgress: st.PressProgress,
				rippleProgress: st.RippleProgress);

			// Colored favorability dot
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(chipR.X + 8f, chipR.Center.Y - 4f, 8f, 8f),
				FillColor = selected ? EgoOrbitalPalette.ElectricCyan : col,
				Radius = EgoCornerRadii.All(4f),
			});

			string label = npc.IsLeadPartner
				? $"★ {npc.ShortName}·搭档"
				: (npc.IsFollowing ? $"{npc.ShortName}·同行" : state.PresentNpcBadgeLabels[i]);
			var nmSlice = ui.TextArena.Alloc(label);
			ui.DrawBuffer.AddText(new EgoRect(chipR.X + 20f, chipR.Y + 6f, chipR.Width - 26f, 16f), nmSlice, 11.4f, selected ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: selected, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && input.PointerReleased)
				cb.SelectTarget(npc.Id);

			cx += chipW + 7f;
		}
	}

	private static void RenderEraStoryTerminal(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect panel,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, panel, 16f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1.1f, frostStrength: 0.14f);

		if (!inputBlocked && ui.TryConsumeScrollWheel(panel, out EgoVec2 scrollDelta))
		{
			state.LogTargetScrollOffset -= scrollDelta.Y * 52f;
			state.AutoPinLogBottom = state.LogTargetScrollOffset >= state.LogMaxScroll - 8f;
		}

		var vpRect = new EgoRect(panel.X + 16f, panel.Y + 12f, panel.Width - 34f, panel.Height - 24f);
		int count = Math.Min(ExplorationEgoUiState.MaxCachedLogs, snap.NarrativeLogs.Count);
		int startOffset = snap.NarrativeLogs.Count - count;
		if (count == 0)
		{
			var emptySlice = ui.TextArena.Alloc("星辉城的空气清新明朗。点击下方 [100]~[600] 指令开始今日的互动与决斗。");
			ui.DrawBuffer.AddText(new EgoRect(vpRect.X + 12f, vpRect.Y + 14f, vpRect.Width - 24f, 24f), emptySlice, 13.8f, EgoOrbitalPalette.TextBody, bold: false);
			return;
		}

		float contentW = MathF.Max(180f, vpRect.Width - 28f);

		// Pass 1: Measure exact height of every eraOCG2 entry (strictly separated lines -> ZERO text overlap!)
		float totalH = 8f;
		for (int i = 0; i < count; i++)
		{
			ExplorationLogEntrySnapshot e = snap.NarrativeLogs[startOffset + i];
			totalH += MeasureEraLogEntryHeight(ui, e, contentW) + 8f;
		}

		state.LogMaxScroll = MathF.Max(0f, totalH - vpRect.Height);
		if (state.AutoPinLogBottom)
			state.LogTargetScrollOffset = state.LogMaxScroll;
		state.LogTargetScrollOffset = Math.Clamp(state.LogTargetScrollOffset, 0f, state.LogMaxScroll);
		state.LogScrollOffset = Math.Clamp(state.LogScrollOffset, 0f, state.LogMaxScroll);

		// Pass 2: Draw clipped eraOCG2 entries (with inline Character & Player Avatars beside dialogue!)
		ui.DrawBuffer.PushClip(vpRect);
		float y = vpRect.Y + 6f - state.LogScrollOffset;
		for (int i = 0; i < count; i++)
		{
			ExplorationLogEntrySnapshot e = snap.NarrativeLogs[startOffset + i];
			EgoColor accent = state.LogAccentColors[i];
			bool isLatest = i == count - 1;
			float entryH = MeasureEraLogEntryHeight(ui, e, contentW);

			if (y + entryH >= vpRect.Y - 16f && y <= vpRect.Bottom + 16f)
			{
				DrawEraLogEntry(ui, state, e, i, accent, new EgoRect(vpRect.X, y, vpRect.Width - 6f, entryH), contentW, isLatest, inputBlocked, in cb);
			}

			y += entryH + 8f;
		}
		ui.DrawBuffer.PopClip();

		// Slim glowing scrollbar on right inner edge
		if (state.LogMaxScroll > 2f)
		{
			float trackH = vpRect.Height - 8f;
			float thumbH = Math.Clamp((vpRect.Height / MathF.Max(1f, totalH)) * trackH, 28f, trackH);
			float ratio = state.LogScrollOffset / state.LogMaxScroll;
			float thumbY = vpRect.Y + 4f + (trackH - thumbH) * ratio;

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(panel.Right - 9f, vpRect.Y + 4f, 4f, trackH),
				FillColor = EgoColor.FromRgba(30, 46, 78, 95),
				Radius = EgoCornerRadii.All(2f),
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(panel.Right - 9f, thumbY, 4f, thumbH),
				FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.62f),
				Radius = EgoCornerRadii.All(2f),
			});
		}
	}

	private static float MeasureEraLogEntryHeight(EgoUi ui, ExplorationLogEntrySnapshot e, float contentW)
	{
		if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase))
			return 26f;

		if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
		{
			EgoVec2 m = ui.MeasureText(e.Text.AsSpan(), 12.6f, bold: false, maxWidth: contentW - 22f);
			return MathF.Max(26f, m.Y + 12f);
		}

		bool isNpc = string.Equals(e.Kind, "npc_speech", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(e.Kind, "npc", StringComparison.OrdinalIgnoreCase);
		bool isPlayer = string.Equals(e.Kind, "player_speech", StringComparison.OrdinalIgnoreCase);
		bool isIncident = string.Equals(e.Kind, "incident", StringComparison.OrdinalIgnoreCase);

		if (isNpc || isPlayer)
		{
			float bodyAvailW = MathF.Max(140f, contentW - 86f);
			EgoVec2 m = ui.MeasureText(e.Text.AsSpan(), 13.8f, bold: false, maxWidth: bodyAvailW);
			return MathF.Max(68f, 28f + MathF.Max(22f, m.Y) + 12f);
		}

		if (isIncident)
		{
			EgoVec2 m = ui.MeasureText(e.Text.AsSpan(), 13.8f, bold: false, maxWidth: contentW - 18f);
			return 24f + MathF.Max(22f, m.Y) + 14f;
		}

		// Clean eraOCG2 narration line
		EgoVec2 nm = ui.MeasureText(e.Text.AsSpan(), 13.2f, bold: false, maxWidth: contentW - 10f);
		return MathF.Max(22f, nm.Y + 8f);
	}

	private static void DrawEraLogEntry(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationLogEntrySnapshot e,
		int cacheIdx,
		EgoColor accent,
		EgoRect r,
		float contentW,
		bool isLatest,
		bool inputBlocked,
		in Callbacks cb)
	{
		// 1) Location / Time Section Divider (strictly own row -> ZERO text collisions!)
		if (string.Equals(e.Kind, "divider", StringComparison.OrdinalIgnoreCase))
		{
			float midY = r.Center.Y;
			string hdr = state.LogHeaderTexts[cacheIdx];
			float txtW = MathF.Min(r.Width - 60f, ui.MeasureText(hdr.AsSpan(), 11.0f, bold: false).X + 20f);
			float lineW = MathF.Max(12f, (r.Width - txtW) * 0.5f - 8f);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X + 4f, midY, lineW, 1f),
				FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.Right - 4f - lineW, midY, lineW, 1f),
				FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			});
			var hSlice = ui.TextArena.Alloc(hdr);
			ui.DrawBuffer.AddText(new EgoRect(r.Center.X - txtW * 0.5f, r.Y + 5f, txtW, 16f), hSlice, 11.0f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center, monospace: true);
			return;
		}

		// 2) Inner Thought Strip (eraOCG2 delicate ✦ 心声 card)
		if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X + 8f, r.Y, r.Width - 16f, r.Height),
				FillColor = EgoColor.FromRgba(34, 22, 46, 132),
				BorderColor = EgoOrbitalPalette.RoseOrbit.WithAlpha(0.32f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(8f),
			});
			var tSlice = ui.TextArena.Alloc(e.Text);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 20f, r.Y + 6f, contentW - 22f, r.Height - 10f), tSlice, 12.6f, EgoOrbitalPalette.RoseOrbit, bold: false, textOverflow: EgoTextOverflow.Wrap);
			return;
		}

		// 3) Structured Dialogue / Incident Block (with Integrated Character / Player Avatars!)
		bool isNpc = string.Equals(e.Kind, "npc_speech", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(e.Kind, "npc", StringComparison.OrdinalIgnoreCase);
		bool isPlayer = string.Equals(e.Kind, "player_speech", StringComparison.OrdinalIgnoreCase);
		bool isIncident = string.Equals(e.Kind, "incident", StringComparison.OrdinalIgnoreCase);

		if (isNpc || isPlayer || isIncident)
		{
			EgoColor cardAccent = isPlayer ? EgoOrbitalPalette.SoftCyan : accent;
			EgoColor bgTop = isLatest
				? EgoOrbitalPalette.ObsidianElevated
				: (isIncident ? EgoOrbitalPalette.ObsidianSelected.WithAlpha(0.84f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.78f));
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = r,
				FillColor = bgTop,
				BorderColor = isLatest ? cardAccent.WithAlpha(0.56f) : cardAccent.WithAlpha(0.28f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(10f),
			});

			string spk = !string.IsNullOrWhiteSpace(e.SpeakerName)
				? e.SpeakerName
				: state.LogHeaderTexts[cacheIdx];

			if (isNpc)
			{
				// Left speaker accent rule + 52×52 Character Face Portrait + Dialogue Body
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(r.X + 2f, r.Y + 8f, 3.5f, r.Height - 16f),
					FillColor = cardAccent,
					Radius = EgoCornerRadii.All(2f),
				});

				const float avSz = 52f;
				var avR = new EgoRect(r.X + 11f, r.Y + 8f, avSz, avSz);
				DrawDialogueAvatarPortrait(ui, state, avR, e.SpeakerId, spk, isPlayer: false, cardAccent, inputBlocked, in cb);

				float textX = avR.Right + 11f;
				float textW = MathF.Max(140f, r.Right - textX - 14f);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 7f, MathF.Max(80f, textW - 82f), 18f), ui.TextArena.Alloc(spk), 12.6f, cardAccent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				if (!string.IsNullOrEmpty(e.Timestamp))
					ui.DrawBuffer.AddText(new EgoRect(r.Right - 88f, r.Y + 8f, 74f, 16f), ui.TextArena.Alloc(e.Timestamp), 10.2f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true);

				float bodyH = MathF.Max(20f, ui.MeasureText(e.Text.AsSpan(), 13.8f, bold: false, maxWidth: textW).Y);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 28f, textW, bodyH + 4f), ui.TextArena.Alloc(e.Text), 13.8f, isLatest ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap);
				return;
			}

			if (isPlayer)
			{
				// Mirrored Right-Side Player Avatar Card (eraOCG2 stationery conversation symmetry!)
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(r.Right - 5.5f, r.Y + 8f, 3.5f, r.Height - 16f),
					FillColor = cardAccent,
					Radius = EgoCornerRadii.All(2f),
				});

				const float avSz = 52f;
				var avR = new EgoRect(r.Right - 11f - avSz, r.Y + 8f, avSz, avSz);
				DrawDialogueAvatarPortrait(ui, state, avR, "player", spk, isPlayer: true, cardAccent, inputBlocked, in cb);

				float textX = r.X + 14f;
				float textW = MathF.Max(140f, avR.X - 11f - textX);
				if (!string.IsNullOrEmpty(e.Timestamp))
					ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 8f, 74f, 16f), ui.TextArena.Alloc(e.Timestamp), 10.2f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Start, monospace: true);

				ui.DrawBuffer.AddText(new EgoRect(textX + 76f, r.Y + 7f, MathF.Max(80f, textW - 76f), 18f), ui.TextArena.Alloc(spk), 12.6f, cardAccent, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				float bodyH = MathF.Max(20f, ui.MeasureText(e.Text.AsSpan(), 13.8f, bold: false, maxWidth: textW).Y);
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 28f, textW, bodyH + 4f), ui.TextArena.Alloc(e.Text), 13.8f, isLatest ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap);
				return;
			}

			// Incident Dispatch block
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X + 2f, r.Y + 8f, 3.5f, r.Height - 16f),
				FillColor = accent,
				Radius = EgoCornerRadii.All(2f),
			});

			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 6f, contentW - 110f, 18f), ui.TextArena.Alloc(spk), 12.4f, accent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			if (!string.IsNullOrEmpty(e.Timestamp))
				ui.DrawBuffer.AddText(new EgoRect(r.Right - 88f, r.Y + 7f, 76f, 16f), ui.TextArena.Alloc(e.Timestamp), 10.4f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.End, monospace: true);

			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 26f, contentW - 18f, r.Height - 32f), ui.TextArena.Alloc(e.Text), 13.8f, isLatest ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap);
			return;
		}

		// 4) Pure eraOCG2 Narration Paragraph
		var nSlice = ui.TextArena.Alloc(e.Text);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 8f, r.Y + 3f, contentW - 10f, r.Height - 4f), nSlice, 13.2f, isLatest ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap);
	}

	/// <summary>
	/// Renders a clickable rounded-square Character / Player Avatar portrait frame beside dialogue entries
	/// (shared cleanly between Mode 2 书卷 and Mode 3 经典). Clicking opens the speaker's dossier or player sheet!
	/// </summary>
	internal static void DrawDialogueAvatarPortrait(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoRect avR,
		string speakerId,
		string speakerName,
		bool isPlayer,
		EgoColor accent,
		bool inputBlocked,
		in Callbacks cb)
	{
		bool hov = !inputBlocked && avR.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = avR,
			FillColor = EgoColor.FromRgba(10, 16, 30, 238),
			BorderColor = hov ? EgoOrbitalPalette.ChampagneGold : accent.WithAlpha(0.76f),
			BorderWidth = hov ? 1.8f : 1.3f,
			Radius = EgoCornerRadii.All(9f),
		});

		ulong texId = cb.ResolveSpeakerAvatarTextureId(isPlayer ? "player" : speakerId, speakerName);
		if (texId != 0UL)
		{
			var inner = new EgoRect(avR.X + 2f, avR.Y + 2f, avR.Width - 4f, avR.Height - 4f);
			ui.DrawBuffer.AddImage(inner, texId, EgoColor.White, EgoCornerRadii.All(7f), 0);
		}
		else if (isPlayer)
		{
			ulong icon = CyberIcons.PackTextureId(CyberIcon.UserRound, accent);
			EgoOrbitalPrimitives.DrawIconWithOrbitalHalo(ui, avR.Center, avR.Width * 0.72f, icon, accent, 0.56f);
		}
		else
		{
			string glyph = string.IsNullOrWhiteSpace(speakerName) ? "?" : speakerName.Trim()[..1];
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 11f, avR.Width, 22f), ui.TextArena.Alloc(glyph), 18.0f, accent, bold: true, textAlign: EgoAlign.Center);
		}

		if (hov && ui.Input.PointerReleased)
		{
			if (isPlayer)
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
			}
			else if (!string.IsNullOrWhiteSpace(speakerId))
			{
				state.CloseAllOverlays();
				state.DossierSelectedNpcId = speakerId;
				state.DossierActiveTab = 0;
				state.CharInfoOverlayOpen = true;
			}
		}
	}

	private static void RenderEraCommandMatrix(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect dock,
		bool inputBlocked,
		in Callbacks cb)
	{
		// 1. Top Category Tab Strip (5 Categorized Action Tabs: 常用行动 / 日常互动 / 决斗竞技 / 探索移动 / 卡店与卡灵)
		IReadOnlyList<CommandCategorySnapshot> cats = snap.CommandCategories ?? [];
		int catCount = Math.Min(ExplorationEgoUiState.MaxCommandCategories, cats.Count);
		const float tabRowH = 28f;
		float gridTop = dock.Y;

		IReadOnlyList<CommandButtonSnapshot> activeList = snap.Commands;
		int activeCatIdx = 0;

		if (catCount > 0)
		{
			activeCatIdx = Math.Clamp(state.ActiveCommandCategoryIdx, 0, catCount - 1);
			activeList = cats[activeCatIdx].Commands;
			float tx = dock.X;
			const float tabGap = 6f;
			float tabW = Math.Clamp((dock.Width - tabGap * (catCount - 1)) / catCount, 92f, 146f);

			var input = ui.Input;
			float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
			for (int ci = 0; ci < catCount; ci++)
			{
				CommandCategorySnapshot cat = cats[ci];
				bool sel = ci == activeCatIdx;
				EgoColor accent = state.CategoryTabAccents[ci];
				var tr = new EgoRect(tx, dock.Y, tabW, tabRowH);
				bool hov = !inputBlocked && tr.Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(
					EgoId.Hash("cmd_cat_tab").Combine(ci),
					hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, ci, dt, forceSelectedSpin: sel);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, tr, 10f,
					sel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
					sel ? accent.WithAlpha(0.28f) : EgoOrbitalPalette.ObsidianBot,
					sel || hov ? accent : EgoOrbitalPalette.BorderDim,
					accent,
					borderWidth: sel ? 1.5f : 1.0f,
					frostStrength: 0f,
					hoverProgress: st.HoverProgress,
					pressProgress: st.PressProgress,
					rippleProgress: st.RippleProgress);

				ulong ic = state.CategoryTabIconIds[ci];
				float lx = tr.X + 9f;
				if (ic != 0UL)
				{
					ui.DrawBuffer.AddImage(new EgoRect(lx, tr.Center.Y - 6.5f, 13f, 13f), ic, EgoColor.White, default, 0);
					lx += 17f;
				}
				var tl = ui.TextArena.Alloc(sel ? $"★ {cat.Label}" : cat.Label);
				ui.DrawBuffer.AddText(new EgoRect(lx, tr.Y + 6f, tr.Right - lx - 6f, 16f), tl, 11.2f, sel ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: sel, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				if (hov && input.PointerReleased)
					state.ActiveCommandCategoryIdx = ci;

				tx += tabW + tabGap;
			}

			// Compact right-aligned pill indicator showing EraScript-registered action count per tab
			float remW = dock.Right - tx - 4f;
			if (remW >= 96f)
			{
				int tabCmdCount = Math.Min(ExplorationEgoUiState.MaxCommandsPerCategory, activeList.Count);
				const float pillW = 94f;
				var badgeR = new EgoRect(dock.Right - pillW, dock.Y + 3f, pillW, 22f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = badgeR,
					FillColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.84f),
					BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(11f),
				});
				var cntSlice = ui.TextArena.Alloc($"{tabCmdCount} 项分类行动");
				ui.DrawBuffer.AddText(new EgoRect(badgeR.X + 4f, badgeR.Y + 4f, badgeR.Width - 8f, 15f), cntSlice, 10.0f, EgoOrbitalPalette.TextBody, bold: false, textAlign: EgoAlign.Center);
			}

			gridTop = dock.Y + tabRowH + 6f;
		}

		// 2. Crisp Theme-Synchronized Glass Backdrop Container for the 3-Row Action Matrix
		var gridBgR = new EgoRect(dock.X - 6f, gridTop - 4f, dock.Width + 12f, MathF.Max(110f, dock.Bottom - gridTop + 8f));
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, gridBgR, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim.WithAlpha(0.75f), EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1.0f, frostStrength: 0.10f);

		// 3. Spacious 3-Row × 5-Column SLG Action Matrix (15 bigger, crystal-clear EraScript-backed buttons!)
		int count = Math.Min(ExplorationEgoUiState.MaxCommandsPerCategory, activeList.Count);
		int cols = dock.Width >= 780f ? 5 : 3;
		int rows = Math.Max(3, (count + cols - 1) / cols);
		const float gapX = 7f;
		const float gapY = 6f;
		float gridH = MathF.Max(104f, dock.Bottom - gridTop);
		float btnW = (dock.Width - gapX * (cols - 1)) / cols;
		float btnH = (gridH - gapY * (rows - 1)) / rows;

		for (int i = 0; i < count; i++)
		{
			CommandButtonSnapshot cmd = activeList[i];
			int r = i / cols;
			int c = i % cols;
			var btnR = new EgoRect(dock.X + c * (btnW + gapX), gridTop + r * (btnH + gapY), btnW, btnH);

			ulong iconId = catCount > 0 ? state.CategoryCommandIconIds[activeCatIdx, i] : state.CommandIconIds[i];
			EgoColor accent = catCount > 0 ? state.CategoryCommandAccents[activeCatIdx, i] : state.CommandAccents[i];

			// Use staggerIndex: 0 so ALL 12 buttons render at full crisp visibility immediately on tab switch / room change!
			EgoOrbitalResult res = EgoOrbitalPrimitives.DrawPillButton(
				ui, state.Motion, EgoId.Hash("era_cmd").Combine(activeCatIdx * 1000 + cmd.Code),
				btnR,
				cmd.CodeText, cmd.Label, cmd.SubLabel,
				iconId,
				accent,
				cmd.IsDuelPrimary,
				cmd.Enabled,
				staggerIndex: 0,
				inputBlocked: inputBlocked);

			if (res.Clicked)
				cb.ExecuteCommand(cmd.Code);
		}
	}

	// =========================================================================
	// 2B. RIGHT SIDEBAR (28% Width): MASTER + TARGET (with Card Portrait) + 3×3 Tile Map + Dispatches
	// =========================================================================

	private static void RenderEraRightSidebar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool inputBlocked,
		in Callbacks cb)
	{
		const float gap = 9f;
		const float masterH = 74f;
		const float targetH = 166f;
		float mapH = Math.Clamp(area.Height * 0.30f, 178f, 214f);
		float dispH = MathF.Max(110f, area.Height - masterH - targetH - mapH - gap * 3f);

		var masterRect = new EgoRect(area.X, area.Y, area.Width, masterH);
		var targetRect = new EgoRect(area.X, masterRect.Bottom + gap, area.Width, targetH);
		var mapRect = new EgoRect(area.X, targetRect.Bottom + gap, area.Width, mapH);
		var dispRect = new EgoRect(area.X, mapRect.Bottom + gap, area.Width, dispH);

		RenderMasterStatusCard(ui, state, snap, masterRect);
		RenderTargetProfileCard(ui, state, snap, targetRect, inputBlocked, in cb);
		RenderEra3x3TileMapCard(ui, state, snap, mapRect, inputBlocked, in cb);
		RenderStarlightDispatchesCard(ui, state, snap, dispRect, inputBlocked, in cb);
	}

	private static void RenderMasterStatusCard(EgoUi ui, ExplorationEgoUiState state, ExplorationUiSnapshot snap, EgoRect r)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, 1f, frostStrength: 0.10f);

		// Row 1: Player Identity + DP + Reputation + Party Count (STRICTLY ZERO DUEL LP!)
		var mSlice = ui.TextArena.Alloc(state.MasterHeaderText);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, r.Y + 8f, 140f, 18f), mSlice, 12.6f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var dpSlice = ui.TextArena.Alloc(state.DpText);
		ui.DrawBuffer.AddText(new EgoRect(r.Right - 168f, r.Y + 8f, 92f, 18f), dpSlice, 12.8f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.End, monospace: true);

		var repSlice = ui.TextArena.Alloc(state.RepText);
		ui.DrawBuffer.AddText(new EgoRect(r.Right - 72f, r.Y + 9f, 60f, 17f), repSlice, 10.8f, EgoOrbitalPalette.SoftCyan, bold: false, textAlign: EgoAlign.End);

		// Row 2: Classic eraOCG2 Dual Vital Bars (体力 + 气力)
		float halfW = (r.Width - 36f) * 0.5f;
		float barY = r.Y + 34f;
		EgoColor stamCol = state.StaminaRatio > 0.35f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
		DrawEraStatBar(ui, new EgoRect(r.X + 12f, barY, halfW, 30f), "体力", state.StaminaText, state.StaminaRatio, stamCol, EgoOrbitalPalette.ElectricCyan);
		DrawEraStatBar(ui, new EgoRect(r.X + 24f + halfW, barY, halfW, 30f), "气力", state.SpiritText, state.SpiritRatio, EgoOrbitalPalette.SoftCyan, EgoColor.FromHex("#A78BFA"));
	}

	private static void RenderTargetProfileCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect r,
		bool inputBlocked,
		in Callbacks cb)
	{
		TargetNpcSnapshot? ft = snap.FocusedTarget;
		EgoColor accent = ft is not null
			? EgoColor.FromHex(ft.AccentHex, EgoOrbitalPalette.ElectricCyan)
			: EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			accent.WithAlpha(0.45f), accent, 1.1f, frostStrength: 0.12f);

		if (ft is null)
		{
			// Clean Location Info Card when room has no NPCs (ZERO weird empty portrait placeholder!)
			var hdr = ui.TextArena.Alloc($"地点情报 · {snap.DistrictName}");
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 12f, r.Width - 28f, 18f), hdr, 12.2f, EgoOrbitalPalette.SoftCyan, bold: true);

			var nm = ui.TextArena.Alloc(snap.RoomName);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 34f, r.Width - 28f, 22f), nm, 15.6f, EgoOrbitalPalette.TextBright, bold: true);

			var ds = ui.TextArena.Alloc(snap.RoomDescription);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 62f, r.Width - 28f, 52f), ds, 11.4f, EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 3);

			// Quick solo Era actions right inside card
			float btnW = (r.Width - 36f) * 0.5f;
			if (DrawCompactPill(ui, state, EgoId.Hash("solo_exp"), new EgoRect(r.X + 14f, r.Bottom - 38f, btnW, 28f), "搜寻探索", CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.ExecuteCommand(201);
			if (DrawCompactPill(ui, state, EgoId.Hash("solo_rst"), new EgoRect(r.Right - 14f - btnW, r.Bottom - 38f, btnW, 28f), "休整调牌", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked))
				cb.ExecuteCommand(202);
			return;
		}

		// Left Compact Portrait Slot: uses BYOD eraOCG2 1:1 CHARA/*_FACE portrait first, else signature Ace Card art!
		ulong portraitTex = cb.ResolvePortraitTextureId(ft);
		bool hasSquarePortrait = portraitTex != 0UL;
		ulong cardTex = hasSquarePortrait ? portraitTex : cb.ResolveSignatureCardTextureId(ft);
		float portW = hasSquarePortrait ? 104f : 88f;
		float portH = hasSquarePortrait ? 104f : 128f;
		var portR = new EgoRect(r.X + 12f, r.Y + (hasSquarePortrait ? 24f : 14f), portW, portH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(portR.X - 2f, portR.Y - 2f, portR.Width + 4f, portR.Height + 4f),
			FillColor = EgoColor.FromRgba(8, 12, 24, 240),
			BorderColor = accent.WithAlpha(0.85f),
			BorderWidth = 1.4f,
			Radius = EgoCornerRadii.All(7f),
		});

		if (cardTex != 0UL)
		{
			ui.DrawBuffer.AddImage(portR, cardTex, EgoColor.White, EgoCornerRadii.All(5f), 0);
		}
		else
		{
			// Graceful framed card-emblem fallback while card art streams in (compact, crisp, never a giant floating circle)
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = portR,
				FillColor = EgoColor.FromRgba(16, 26, 52, 232),
				GradientEndColor = accent.WithAlpha(0.28f),
				GradientAngleDeg = 145f,
				Radius = EgoCornerRadii.All(5f),
			});
			var ms = ui.TextArena.Alloc(ft.Monogram);
			ui.DrawBuffer.AddText(new EgoRect(portR.X, portR.Center.Y - 20f, portR.Width, 36f), ms, 28f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);
		}

		// Companion status ribbon at bottom of portrait frame
		if (ft.IsFollowing)
		{
			EgoColor pCol = ft.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
			var rib = new EgoRect(portR.X, portR.Bottom - 20f, portR.Width, 20f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rib,
				FillColor = EgoColor.FromRgba(8, 14, 28, 224),
				Radius = new EgoCornerRadii(0f, 0f, 5f, 5f),
			});
			var rt = ui.TextArena.Alloc(ft.IsLeadPartner ? "★ 主搭档" : "同行中");
			ui.DrawBuffer.AddText(new EgoRect(rib.X, rib.Y + 3f, rib.Width, 14f), rt, 9.8f, pCol, bold: true, textAlign: EgoAlign.Center);
		}

		// Right-side Structured eraOCG2 Target Stats
		float ix = portR.Right + 12f;
		float iw = MathF.Max(120f, r.Right - ix - 12f);

		var nameSlice = ui.TextArena.Alloc(ft.Name);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 12f, iw, 20f), nameSlice, 14.0f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var metaSlice = ui.TextArena.Alloc(state.FocusedMetaText);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 33f, iw, 16f), metaSlice, 10.6f, accent, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// eraOCG2 Classic Horizontal Favorability Bar & Mood Bar
		DrawEraStatBar(ui, new EgoRect(ix, r.Y + 54f, iw, 28f), "好感", state.FocusedFavorDetailText, ft.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.ChampagneGold);
		DrawEraStatBar(ui, new EgoRect(ix, r.Y + 86f, iw, 26f), "心情", state.FocusedMoodText, state.FocusedMoodRatio, EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan);

		var deckSlice = ui.TextArena.Alloc(state.FocusedDeckText);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 116f, iw, 16f), deckSlice, 10.8f, EgoOrbitalPalette.ChampagneGold, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// Compact bottom quick-action strip (Invite/Leave + Set Lead Partner)
		float actY = r.Bottom - 29f;
		float actW = ft.IsFollowing && !ft.IsLeadPartner ? (iw - 6f) * 0.5f : iw;
		if (DrawCompactPill(ui, state, EgoId.Hash("tgt_comp"), new EgoRect(ix, actY, actW, 22f), ft.IsFollowing ? "暂别同行" : "邀请同行", CyberIcons.PackTextureId(CyberIcon.UserRound, ft.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow), ft.IsFollowing ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.EmeraldGlow, inputBlocked))
			cb.ToggleCompanion(ft.Id);

		if (ft.IsFollowing && !ft.IsLeadPartner)
		{
			if (DrawCompactPill(ui, state, EgoId.Hash("tgt_lead"), new EgoRect(ix + actW + 6f, actY, actW, 22f), "设主搭档", CyberIcons.PackTextureId(CyberIcon.Star, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.SetLeadCompanion(ft.Id);
		}
	}

	private static void RenderEra3x3TileMapCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect r,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, 1f, frostStrength: 0.10f);

		// Header: District Name + [大区图] button
		var hdrSlice = ui.TextArena.Alloc(snap.DistrictName);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, r.Y + 9f, r.Width - 102f, 18f), hdrSlice, 12.2f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		if (DrawCompactPill(ui, state, EgoId.Hash("map_transit"), new EgoRect(r.Right - 82f, r.Y + 6f, 72f, 24f), "大区图", CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.CloseAllOverlays();
			state.TransitOverlayOpen = true;
		}

		// Unbounded Roguelike Orthogonal Square-Tile Room Minimap (ZERO 3×3 cap · ZERO diagonal clutter!)
		float gx = r.X + 10f;
		float gy = r.Y + 34f;
		float gw = r.Width - 20f;
		float gh = r.Height - 58f;
		var graphBox = new EgoRect(gx, gy, gw, gh);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = graphBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.80f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
		});

		ExplorationRoguelikeMinimapHelper.RenderDistrictRoomGrid(
			ui, state, snap, graphBox, inputBlocked, compactSquareStyle: false, in cb, out string hoverFooter);

		// Crisp bottom status footer showing hovered/current room tile name
		int roomCount = snap.MinimapCells.Count(static c => c.Exists);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, r.Bottom - 20f, r.Width - 24f, 15f), ui.TextArena.Alloc($"◎ {hoverFooter}（{roomCount}格）"), 9.8f, EgoOrbitalPalette.SoftCyan, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
	}

	private static void RenderStarlightDispatchesCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect r,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ChampagneGold, 1f, frostStrength: 0.10f);

		var hdr = ui.TextArena.Alloc("星辉电报");
		ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, r.Y + 9f, 72f, 18f), hdr, 12.2f, EgoOrbitalPalette.ChampagneGold, bold: true);

		// Storyteller Switch Pill (full unclipped name!) + Trigger Incident button
		if (DrawCompactPill(ui, state, EgoId.Hash("disp_push"), new EgoRect(r.Right - 52f, r.Y + 6f, 42f, 24f), "速报", 0UL, EgoOrbitalPalette.RoseOrbit, inputBlocked))
			cb.TriggerIncidentNow();

		if (DrawCompactPill(ui, state, EgoId.Hash("disp_st"), new EgoRect(r.Right - 166f, r.Y + 6f, 108f, 24f), snap.StorytellerShortLabel, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
			cb.CycleStoryteller();

		int incCount = Math.Min(ExplorationEgoUiState.MaxCachedIncidents, snap.Incidents.Count);
		float y = r.Y + 36f;
		if (incCount == 0)
		{
			var none = ui.TextArena.Alloc("当前街区风平浪静，暂无紧急电报。");
			ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, y + 6f, r.Width - 24f, 20f), none, 11.2f, EgoOrbitalPalette.TextDim, bold: false);
			return;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		const float rowH = 38f;
		for (int i = 0; i < incCount; i++)
		{
			if (y + rowH > r.Bottom - 6f)
				break;
			ExplorationIncidentSnapshot inc = snap.Incidents[i];
			EgoColor iCol = state.IncidentColors[i];
			var cr = new EgoRect(r.X + 10f, y, r.Width - 20f, rowH);
			bool hov = !inputBlocked && cr.Contains(input.PointerPos);
			ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("disp_item").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill,
				BorderColor = hov ? iCol : iCol.WithAlpha(0.42f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(cr.X + 6f, cr.Y + 8f, 3.5f, cr.Height - 16f),
				FillColor = iCol,
				Radius = EgoCornerRadii.All(2f),
			});

			var tSlice = ui.TextArena.Alloc(inc.Title);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 15f, cr.Y + 4f, cr.Width - 22f, 16f), tSlice, 11.4f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			var sSlice = ui.TextArena.Alloc(state.IncidentSubTexts[i]);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 15f, cr.Y + 21f, cr.Width - 22f, 14f), sSlice, 9.6f, iCol.WithAlpha(0.92f), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && input.PointerReleased)
				state.OpenIncidentModal(inc);

			y += rowH + 5f;
		}
	}

	// =========================================================================
	// 2C. SLG / GALGAME STANDING PORTRAIT STAGE (Runtime BYOD eraOCG2 Portraits + Room Banners)
	// =========================================================================

	private static void RenderGalgamePortraitStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor dCol = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);

		// 1. Bottom Unified Galgame Console: [NPC Switcher Lip] + [EgoDialogueBalloon VN Box] + [5+ Tabs + 15 Action Buttons (3×5)]
		float consoleW = MathF.Min(1260f, area.Width - 12f);
		float consoleX = area.X + (area.Width - consoleW) * 0.5f;
		float cmdH = 178f;
		float dialogH = state.ShowBacklogHistory
			? Math.Clamp(area.Height * 0.36f, 180f, 250f)
			: 104f;
		const float lipH = 30f;

		var cmdRect = new EgoRect(consoleX, area.Bottom - cmdH, consoleW, cmdH);
		var dialogRect = new EgoRect(consoleX, cmdRect.Y - 7f - dialogH, consoleW, dialogH);
		var lipRect = new EgoRect(consoleX, dialogRect.Y - 6f - lipH, consoleW, lipH);

		// Classic Galgame Hide-UI CG Viewing Mode (keeps full scenery + standing portraits unobstructed!)
		if (state.VnDialogue.UiHidden)
		{
			var fullTheater = new EgoRect(area.X + 12f, area.Y + 4f, area.Width - 24f, area.Height - 24f);
			RenderGalgameTheaterPortraits(ui, state, snap, fullTheater, inputBlocked: true, in cb);
			EgoDialogueBalloon.Render(ui, state.VnDialogue, dialogRect, new EgoRect(0f, 0f, ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y), inputBlocked: inputBlocked, baseZIndex: 10);
			return;
		}

		// 2. Refined Translucent Location Atmosphere Plaque docked cleanly at upper-left (zero cramped cropped strip, leaves 16:9 scenery open!)
		float stageTop = area.Y + 4f;
		{
			float plW = MathF.Min(346f, area.Width * 0.34f);
			const float plH = 66f;
			var plaqueR = new EgoRect(area.X + 4f, area.Y + 4f, plW, plH);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, plaqueR, 12f,
				EgoOrbitalPalette.ObsidianTop.WithAlpha(0.84f), EgoOrbitalPalette.ObsidianBot.WithAlpha(0.88f),
				dCol.WithAlpha(0.55f), dCol, 1.1f, frostStrength: 0.14f);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(plaqueR.X + 10f, plaqueR.Y + 11f, 3.5f, plaqueR.Height - 22f),
				FillColor = dCol,
				Radius = EgoCornerRadii.All(2f),
			});

			var pTit = ui.TextArena.Alloc($"{snap.DistrictName} · {snap.RoomName}");
			ui.DrawBuffer.AddText(new EgoRect(plaqueR.X + 20f, plaqueR.Y + 8f, plaqueR.Width - 30f, 18f), pTit, 13.0f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			var pSub = ui.TextArena.Alloc(snap.RoomDescription);
			ui.DrawBuffer.AddText(new EgoRect(plaqueR.X + 20f, plaqueR.Y + 28f, plaqueR.Width - 30f, 32f), pSub, 10.6f, EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2);
		}

		// 3. Top-Right Collapsible SLG Minimap & Dispatches Dock (strictly docked top-right, zero overlap!)
		float sideW = Math.Clamp(area.Width * 0.225f, 248f, 286f);
		float sideX = area.Right - sideW;
		float sideY = area.Y + 4f;
		float maxSideBottom = lipRect.Y - 10f;

		if (DrawCompactPill(
			ui, state, EgoId.Hash("gal_map_tog"),
			new EgoRect(sideX + sideW - 96f, sideY, 96f, 26f),
			state.MiniRadarCollapsed ? "展开地图" : "收起地图",
			CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.SoftCyan),
			EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.MiniRadarCollapsed = !state.MiniRadarCollapsed;
		}

		float nextSideY = sideY + 32f;
		if (!state.MiniRadarCollapsed && maxSideBottom - nextSideY >= 158f)
		{
			float mapH = MathF.Min(184f, maxSideBottom - nextSideY);
			var miniMapR = new EgoRect(sideX, nextSideY, sideW, mapH);
			RenderEra3x3TileMapCard(ui, state, snap, miniMapR, inputBlocked, in cb);
			nextSideY = miniMapR.Bottom + 8f;
		}

		// Compact clickable Incident Dispatch chips under minimap (only while space fits cleanly above dialogue!)
		int incCount = Math.Min(2, snap.Incidents.Count);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		for (int i = 0; i < incCount; i++)
		{
			if (nextSideY + 38f > maxSideBottom)
				break;
			ExplorationIncidentSnapshot inc = snap.Incidents[i];
			EgoColor iCol = state.IncidentColors[i];
			var cr = new EgoRect(sideX, nextSideY, sideW, 38f);
			bool hov = !inputBlocked && cr.Contains(input.PointerPos);
			state.Motion.Step(EgoId.Hash("gal_inc").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill,
				BorderColor = hov ? iCol : iCol.WithAlpha(0.55f),
				BorderWidth = 1.1f,
				Radius = EgoCornerRadii.All(10f),
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(cr.X + 6f, cr.Y + 7f, 3.5f, cr.Height - 14f),
				FillColor = iCol,
				Radius = EgoCornerRadii.All(2f),
			});
			var itS = ui.TextArena.Alloc(inc.Title);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 15f, cr.Y + 4f, cr.Width - 22f, 16f), itS, 11.2f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			var isS = ui.TextArena.Alloc(state.IncidentSubTexts[i]);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 15f, cr.Y + 21f, cr.Width - 22f, 14f), isS, 9.4f, iCol, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && input.PointerReleased)
				state.OpenIncidentModal(inc);
			nextSideY += 43f;
		}

		// 4. Center Theater Standing Portraits (strictly bounded ABOVE lipRect.Y - 12f -> ZERO overlap!)
		float theaterRight = state.MiniRadarCollapsed ? (area.Right - 16f) : (sideX - 16f);
		float stageBottom = lipRect.Y - 12f;
		var theaterRect = new EgoRect(area.X + 12f, stageTop, MathF.Max(320f, theaterRight - (area.X + 12f)), MathF.Max(130f, stageBottom - stageTop));

		if (!state.ShowBacklogHistory)
			RenderGalgameTheaterPortraits(ui, state, snap, theaterRect, inputBlocked, in cb);

		// 5. Render Bottom Lip + First-Class EgoGui VN Dialogue Balloon / Backlog + 3×5 SLG Command Dock
		RenderGalgameDialogueLip(ui, state, snap, lipRect, inputBlocked, in cb);
		if (state.ShowBacklogHistory)
			RenderEraStoryTerminal(ui, state, snap, dialogRect, inputBlocked, in cb);
		else if (!state.IsNvlOverlayOpen)
			RenderGalgameDialogueBox(ui, state, snap, dialogRect, inputBlocked, in cb);

		// Floating Galgame / Dialogue Manager Branching Choices over the Portrait Theater!
		if (!state.ShowBacklogHistory && !state.IsNvlOverlayOpen)
			EgoDialogueResponsesMenu.Render(ui, state.VnDialogue, theaterRect, inputBlocked, baseZIndex: 180);

		RenderEraCommandMatrix(ui, state, snap, cmdRect, inputBlocked, in cb);
	}

	private static void RenderGalgameTheaterPortraits(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect theater,
		bool inputBlocked,
		in Callbacks cb)
	{
		TargetNpcSnapshot? ft = snap.FocusedTarget;
		if (ft is null || snap.PresentNpcs.Count == 0)
		{
			// Leave the panoramic 16:9 anime background completely open & unobstructed!
			// Subtle floating quick-action hint pills tucked neatly just above the dialogue lip.
			const float bw = 114f;
			float py = theater.Bottom - 34f;
			float startX = theater.X + 6f;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_exp"), new EgoRect(startX, py, bw, 28f), "搜寻探索", CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.ExecuteCommand(201);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_rst"), new EgoRect(startX + bw + 8f, py, bw, 28f), "休整调牌", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked))
				cb.ExecuteCommand(202);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_sp"), new EgoRect(startX + (bw + 8f) * 2f, py, 120f, 28f), "召唤卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.ExecuteCommand(451);
			return;
		}

		// Compute strictly bounded aspect-adaptive standing portrait card geometry (supports both 2:3 UFUFU standing & 1:1 CHARA faces!)
		PortraitVisualInfo focusInfo = cb.ResolvePortraitInfo(ft);
		const float nameplateH = 44f;
		float focusArtH = focusInfo.IsTallStanding
			? Math.Clamp(theater.Height - nameplateH - 12f, 168f, 344f)
			: Math.Clamp(theater.Height - nameplateH - 18f, 136f, 286f);
		float clampedAspect = focusInfo.IsTallStanding
			? Math.Clamp(focusInfo.Aspect, 0.56f, 0.82f)
			: 1.0f;
		float focusArtW = MathF.Round(focusArtH * clampedAspect);
		float focusW = focusArtW + 12f;
		float focusH = focusArtH + nameplateH + 8f;
		float focusBottomY = theater.Bottom;
		float focusX = theater.Center.X - focusW * 0.5f;
		// Shift slightly left if we also show the floating Bond Ring card to the right
		bool showBondCard = theater.Width >= focusW + 220f;
		if (showBondCard)
			focusX = MathF.Max(theater.X + 12f, theater.Center.X - focusW * 0.5f - 48f);

		var focusCard = new EgoRect(focusX, focusBottomY - focusH, focusW, focusH);

		// Collect up to 2 non-focused same-room NPCs as recessed clickable side wings
		TargetNpcSnapshot? leftWing = null;
		TargetNpcSnapshot? rightWing = null;
		for (int i = 0; i < snap.PresentNpcs.Count; i++)
		{
			TargetNpcSnapshot n = snap.PresentNpcs[i];
			if (string.Equals(n.Id, ft.Id, StringComparison.Ordinal))
				continue;
			if (leftWing is null) leftWing = n;
			else if (rightWing is null) { rightWing = n; break; }
		}

		// Left recessed wing
		if (leftWing is not null)
		{
			PortraitVisualInfo lwInfo = cb.ResolvePortraitInfo(leftWing);
			float lwH = MathF.Floor(focusArtH * 0.72f);
			float lwAspect = lwInfo.IsTallStanding ? Math.Clamp(lwInfo.Aspect, 0.56f, 0.82f) : 1.0f;
			float lwW = MathF.Round(lwH * lwAspect);
			float cardW = lwW + 10f;
			float cardH = lwH + 36f;
			if (focusCard.X - cardW - 14f >= theater.X)
			{
				var lr = new EgoRect(focusCard.X - cardW - 16f, focusBottomY - cardH, cardW, cardH);
				DrawGalgamePortraitCard(ui, state, leftWing, in lwInfo, lr, lwW, lwH, isFocused: false, inputBlocked, in cb);
			}
		}

		// Right recessed wing (placed only when Bond card isn't occupying that space, or further right if wide enough)
		if (rightWing is not null)
		{
			PortraitVisualInfo rwInfo = cb.ResolvePortraitInfo(rightWing);
			float rwH = MathF.Floor(focusArtH * 0.72f);
			float rwAspect = rwInfo.IsTallStanding ? Math.Clamp(rwInfo.Aspect, 0.56f, 0.82f) : 1.0f;
			float rwW = MathF.Round(rwH * rwAspect);
			float cardW = rwW + 10f;
			float cardH = rwH + 36f;
			float rightWingX = showBondCard ? (focusCard.Right + 230f) : (focusCard.Right + 16f);
			if (rightWingX + cardW <= theater.Right)
			{
				var rr = new EgoRect(rightWingX, focusBottomY - cardH, cardW, cardH);
				DrawGalgamePortraitCard(ui, state, rightWing, in rwInfo, rr, rwW, rwH, isFocused: false, inputBlocked, in cb);
			}
		}

		// Focused Center Portrait Card (multi-tier: tall UFUFU standing -> CHARA 1:1 -> Signature Ace Card)
		DrawGalgamePortraitCard(ui, state, ft, in focusInfo, focusCard, focusArtW, focusArtH, isFocused: true, inputBlocked, in cb);

		// Integrated Floating Bond Ring Card cleanly to the right of focused portrait
		if (showBondCard)
		{
			float bondW = 208f;
			float bondH = MathF.Min(focusInfo.AvailableOutfitCount > 0 ? 186f : 154f, focusH - 10f);
			var bondR = new EgoRect(focusCard.Right + 14f, focusCard.Y + MathF.Max(6f, (focusH - bondH) * 0.36f), bondW, bondH);
			RenderGalgameBondCard(ui, state, ft, in focusInfo, bondR, inputBlocked, in cb);
		}
	}

	private static void DrawGalgamePortraitCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		in PortraitVisualInfo info,
		EgoRect card,
		float artW,
		float artH,
		bool isFocused,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool hov = !inputBlocked && card.Contains(input.PointerPos);
		ref EgoOrbitalElemState st = ref state.Motion.Step(
			EgoId.Hash("gal_port").Combine(npc.Id),
			hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, 0, dt, forceSelectedSpin: isFocused);

		float alpha = isFocused ? state.FocusTransitionAlpha : (hov ? 0.96f : 0.80f);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, card, 14f,
			isFocused ? EgoOrbitalPalette.ObsidianTop : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f),
			isFocused ? EgoOrbitalPalette.ObsidianBot : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.86f),
			isFocused || hov ? accent : accent.WithAlpha(0.42f),
			accent,
			borderWidth: isFocused ? 1.8f : 1.1f,
			frostStrength: isFocused ? 0.14f : 0f,
			hoverProgress: st.HoverProgress,
			opacity: alpha);

		// Inner Aspect-Preserving Portrait Artwork Frame (2:3 standing or 1:1 square)
		float padX = (card.Width - artW) * 0.5f;
		var artR = new EgoRect(card.X + padX, card.Y + 5f, artW, artH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = artR,
			FillColor = EgoColor.FromRgba(7, 12, 24, 240),
			BorderColor = accent.WithAlpha(isFocused ? 0.62f : 0.30f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
		});

		ulong portraitTex = info.TextureId;
		if (portraitTex != 0UL)
		{
			EgoColor imgTint = isFocused
				? EgoColor.White.WithAlpha(alpha)
				: EgoColor.FromFloats(0.84f, 0.88f, 0.96f, alpha);
			ui.DrawBuffer.AddImage(artR, portraitTex, imgTint, EgoCornerRadii.All(9f), 0);
		}
		else
		{
			var ms = ui.TextArena.Alloc(npc.Monogram);
			ui.DrawBuffer.AddText(new EgoRect(artR.X, artR.Center.Y - 22f, artR.Width, 40f), ms, isFocused ? 40f : 30f, EgoOrbitalPalette.TextBright.WithAlpha(alpha), bold: true, textAlign: EgoAlign.Center);
		}

		// Top-Left Outfit Badge on focused standing portrait (clickable hint when multiple outfits exist!)
		if (isFocused && info.AvailableOutfitCount > 0 && !string.IsNullOrEmpty(info.OutfitLabel))
		{
			var oTagR = new EgoRect(artR.X + 5f, artR.Y + 5f, 44f, 19f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = oTagR,
				FillColor = EgoColor.FromRgba(8, 14, 28, 220),
				BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.76f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
			});
			var otS = ui.TextArena.Alloc(info.OutfitLabel);
			ui.DrawBuffer.AddText(new EgoRect(oTagR.X + 2f, oTagR.Y + 3f, oTagR.Width - 4f, 14f), otS, 9.2f, EgoOrbitalPalette.SoftCyan, bold: true, textAlign: EgoAlign.Center);
		}

		// Top-Right Companion Ribbon inside art frame (never overflows card!)
		if (npc.IsFollowing)
		{
			EgoColor pCol = npc.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
			float tagW = npc.IsLeadPartner ? 60f : 50f;
			var tagR = new EgoRect(artR.Right - tagW - 5f, artR.Y + 5f, tagW, 19f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tagR,
				FillColor = EgoColor.FromRgba(8, 14, 28, 224),
				BorderColor = pCol.WithAlpha(0.88f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(9f),
			});
			var ptS = ui.TextArena.Alloc(npc.IsLeadPartner ? "★ 主搭档" : "同行中");
			ui.DrawBuffer.AddText(new EgoRect(tagR.X + 2f, tagR.Y + 3f, tagR.Width - 4f, 14f), ptS, 9.4f, pCol, bold: true, textAlign: EgoAlign.Center);
		}

		// Clean Integrated Bottom Nameplate strictly INSIDE card bottom
		float nameY = artR.Bottom + (isFocused ? 5f : 4f);
		var nmS = ui.TextArena.Alloc(isFocused ? npc.Name : npc.ShortName);
		ui.DrawBuffer.AddText(new EgoRect(card.X + 8f, nameY, card.Width - 16f, 18f), nmS, isFocused ? 13.0f : 11.4f, EgoOrbitalPalette.TextBright.WithAlpha(alpha), bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		string subTxt = isFocused ? npc.Title : $"好感 {npc.FavorabilityPercent}%";
		var subS = ui.TextArena.Alloc(subTxt);
		ui.DrawBuffer.AddText(new EgoRect(card.X + 8f, nameY + (isFocused ? 19f : 16f), card.Width - 16f, 15f), subS, 10.0f, accent.WithAlpha(alpha), bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		if (hov && input.PointerReleased)
		{
			if (!isFocused)
				cb.SelectTarget(npc.Id);
			else
				state.CharInfoOverlayOpen = true;
		}
	}

	private static void RenderGalgameBondCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot ft,
		in PortraitVisualInfo portraitInfo,
		EgoRect r,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor accent = EgoColor.FromHex(ft.AccentHex, EgoOrbitalPalette.ElectricCyan);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			accent.WithAlpha(0.48f), accent, 1.1f, frostStrength: 0.10f);

		// Left Orbital Favorability Ring
		const float ringSz = 56f;
		var ringR = new EgoRect(r.X + 10f, r.Y + 14f, ringSz, ringSz);
		ui.DrawBuffer.AddOrbitalRing(
			bounds: ringR,
			mode: EgoOrbitalRingMode.ProgressArc,
			fillColor: EgoOrbitalPalette.RoseOrbit,
			trackColor: EgoOrbitalPalette.TrackRing,
			glowColor: EgoOrbitalPalette.ChampagneGold,
			outerRadiusRatio: 0.46f,
			thicknessPx: 4.5f,
			startAngleRad: -HalfPi,
			fillRatio: Math.Clamp(ft.FavorabilityRatio, 0.04f, 1f),
			sweepSpeed: 0.55f,
			sweepIntensity: 0.40f);

		var pctS = ui.TextArena.Alloc(state.FocusedFavorPercentText);
		ui.DrawBuffer.AddText(new EgoRect(ringR.X, ringR.Center.Y - 11f, ringR.Width, 15f), pctS, 12.2f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center, monospace: true);
		var flS = ui.TextArena.Alloc("好感");
		ui.DrawBuffer.AddText(new EgoRect(ringR.X, ringR.Center.Y + 4f, ringR.Width, 12f), flS, 9.0f, EgoOrbitalPalette.TextMuted, bold: false, textAlign: EgoAlign.Center);

		// Right Stats: Rank + Deck + Mood
		float tx = ringR.Right + 8f;
		float tw = MathF.Max(70f, r.Right - tx - 10f);
		var rkS = ui.TextArena.Alloc(ft.FavorRank);
		ui.DrawBuffer.AddText(new EgoRect(tx, r.Y + 14f, tw, 17f), rkS, 12.2f, EgoOrbitalPalette.ChampagneGold, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var dkS = ui.TextArena.Alloc(state.FocusedDeckText);
		ui.DrawBuffer.AddText(new EgoRect(tx, r.Y + 34f, tw, 15f), dkS, 10.2f, EgoOrbitalPalette.SoftCyan, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var mdS = ui.TextArena.Alloc($"心情 {state.FocusedMoodText}");
		ui.DrawBuffer.AddText(new EgoRect(tx, r.Y + 52f, tw, 15f), mdS, 10.2f, EgoOrbitalPalette.EmeraldGlow, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// Optional Outfit Cycle Row (only when standing outfits are available)
		bool hasOutfits = portraitInfo.AvailableOutfitCount > 0;
		if (hasOutfits)
		{
			float outfitY = r.Bottom - 62f;
			string outfitTxt = portraitInfo.AvailableOutfitCount > 1
				? $"换装 · {portraitInfo.OutfitLabel} ({portraitInfo.AvailableOutfitCount}套)"
				: $"立绘 · {portraitInfo.OutfitLabel}";
			if (DrawCompactPill(ui, state, EgoId.Hash("gb_outfit"), new EgoRect(r.X + 10f, outfitY, r.Width - 20f, 24f), outfitTxt, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.CycleNpcOutfit(ft.Id);
		}

		// Bottom Quick Companion Controls
		float btnY = r.Bottom - 32f;
		float bw = ft.IsFollowing && !ft.IsLeadPartner ? (r.Width - 26f) * 0.5f : (r.Width - 20f);
		if (DrawCompactPill(ui, state, EgoId.Hash("gb_comp"), new EgoRect(r.X + 10f, btnY, bw, 24f), ft.IsFollowing ? "暂别同行" : "邀请同行", CyberIcons.PackTextureId(CyberIcon.UserRound, ft.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow), ft.IsFollowing ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.EmeraldGlow, inputBlocked))
			cb.ToggleCompanion(ft.Id);

		if (ft.IsFollowing && !ft.IsLeadPartner)
		{
			if (DrawCompactPill(ui, state, EgoId.Hash("gb_lead"), new EgoRect(r.X + 16f + bw, btnY, bw, 24f), "设主搭档", CyberIcons.PackTextureId(CyberIcon.Star, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.SetLeadCompanion(ft.Id);
		}
	}

	private static void RenderGalgameDialogueLip(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect lip,
		bool inputBlocked,
		in Callbacks cb)
	{
		// Right-side utility pills: [档案] + [卡灵] + [历史日志] + [速报]
		float rx = lip.Right;
		rx -= 64f;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_dossier"), new EgoRect(rx, lip.Y, 64f, lip.Height), "档案", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}

		rx -= 70f;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_spirit"), new EgoRect(rx, lip.Y, 64f, lip.Height), "卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.OpenSpiritChamber();

		rx -= 94f;
		EgoColor logCol = state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_log"), new EgoRect(rx, lip.Y, 88f, lip.Height), state.ShowBacklogHistory ? "返回立绘" : "历史日志", CyberIcons.PackTextureId(CyberIcon.ScrollText, state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBody), logCol, inputBlocked))
			state.ShowBacklogHistory = !state.ShowBacklogHistory;

		rx -= 70f;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_push"), new EgoRect(rx, lip.Y, 64f, lip.Height), "速报", CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.TriggerIncidentNow();

		// Left-side Same-Room NPC Switcher Pills + [全员互动]
		float lx = lip.X;
		float maxLeftX = rx - 10f;
		int npCount = Math.Min(5, snap.PresentNpcs.Count);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		for (int i = 0; i < npCount; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			EgoColor col = state.PresentNpcColors[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			float cw = 98f;
			if (lx + cw > maxLeftX - 96f)
				break;

			var cr = new EgoRect(lx, lip.Y, cw, lip.Height);
			bool hov = !inputBlocked && cr.Contains(input.PointerPos);
			ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("gal_npc_pill").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: selected);

			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, cr, 15f,
				selected ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
				selected ? col.WithAlpha(0.28f) : EgoOrbitalPalette.ObsidianBot,
				selected ? EgoOrbitalPalette.ElectricCyan : col.WithAlpha(0.45f),
				col, selected ? 1.5f : 1.0f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(cr.X + 8f, cr.Center.Y - 4f, 8f, 8f),
				FillColor = selected ? EgoOrbitalPalette.ElectricCyan : col,
				Radius = EgoCornerRadii.All(4f),
			});

			var ns = ui.TextArena.Alloc(state.PresentNpcBadgeLabels[i]);
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 20f, cr.Y + 7f, cr.Width - 26f, 16f), ns, 11.4f, selected ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: selected, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && input.PointerReleased)
				cb.SelectTarget(npc.Id);
			lx += cw + 6f;
		}

		if (lx + 92f <= maxLeftX)
		{
			bool grp = snap.IsGroupInteractionMode;
			EgoColor gCol = grp ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.ChampagneGold;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_grp"), new EgoRect(lx, lip.Y, 92f, lip.Height), grp ? "全员·开" : "全员互动", CyberIcons.PackTextureId(CyberIcon.Users, gCol), gCol, inputBlocked))
				cb.ToggleGroupMode();
		}
	}

	private static void RenderGalgameDialogueBox(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect box,
		bool inputBlocked,
		in Callbacks cb)
	{
		if (state.VnDialogue.CurrentLine is null)
			state.SyncLatestNarrativeToVn(snap, forceInstant: true);

		var vpBounds = new EgoRect(0f, 0f, ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y);
		var actions = new EgoDialogueBalloonActions
		{
			OnToggleStoryTheater = cb.ToggleVnTheater,
			StoryTheaterLabel = state.VnTheaterActive ? "退出剧场" : "VN剧场",
			StoryTheaterActive = state.VnTheaterActive,
		};

		EgoDialogueBalloon.Render(
			ui,
			state.VnDialogue,
			box,
			vpBounds,
			inputBlocked: inputBlocked,
			actions: actions,
			baseZIndex: 10);
	}

	// =========================================================================
	// 3. Shared Compact UI Helpers (Stat Bars, Pills, Toast)
	// =========================================================================

	private static void DrawEraStatBar(EgoUi ui, EgoRect r, string label, string valueText, float ratio01, EgoColor startCol, EgoColor endCol)
	{
		var lSlice = ui.TextArena.Alloc(label);
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, 34f, 15f), lSlice, 10.4f, EgoOrbitalPalette.TextMuted, bold: true);

		var vSlice = ui.TextArena.Alloc(valueText);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 34f, r.Y, MathF.Max(40f, r.Width - 34f), 15f), vSlice, 10.4f, startCol, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, monospace: true);

		float trackY = r.Y + 18f;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(r.X, trackY, r.Width, 6f),
			FillColor = EgoOrbitalPalette.TrackRing,
			Radius = EgoCornerRadii.All(3f),
		});
		float fillW = Math.Clamp(ratio01, 0f, 1f) * r.Width;
		if (fillW >= 2f)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X, trackY, fillW, 6f),
				FillColor = startCol,
				GradientEndColor = endCol,
				GradientAngleDeg = 0f,
				Radius = EgoCornerRadii.All(3f),
			});
		}
	}

	internal static bool DrawCompactPill(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoId id,
		EgoRect rect,
		string label,
		ulong iconTexId,
		EgoColor accent,
		bool inputBlocked,
		int zIndex = 0)
	{
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool hov = !inputBlocked && rect.Contains(input.PointerPos);
		float rx = rect.Width > 1f ? Math.Clamp((input.PointerPos.X - rect.X) / rect.Width, 0f, 1f) : 0.5f;
		float ry = rect.Height > 1f ? Math.Clamp((input.PointerPos.Y - rect.Y) / rect.Height, 0f, 1f) : 0.5f;

		ref EgoOrbitalElemState st = ref state.Motion.Step(id, hov, hov && input.PointerDown, hov && input.PointerPressed, rx, ry, 0, dt);

		float scale = st.ComputeScale();
		float sw = rect.Width * scale;
		float sh = rect.Height * scale;
		var drawR = new EgoRect(rect.Center.X - sw * 0.5f, rect.Center.Y - sh * 0.5f, sw, sh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, drawR, drawR.Height * 0.5f,
			EgoOrbitalPalette.ObsidianPill,
			EgoOrbitalPalette.ObsidianPillAlt,
			hov ? accent : accent.WithAlpha(0.45f), accent,
			borderWidth: hov ? 1.3f : 1.0f,
			frostStrength: 0f,
			hoverProgress: st.HoverProgress,
			pressProgress: st.PressProgress,
			rippleProgress: st.RippleProgress,
			rippleOriginX: st.RippleOriginX,
			rippleOriginY: st.RippleOriginY,
			zIndex: zIndex);

		float tx = drawR.X + 7f;
		if (iconTexId != 0UL)
		{
			float isz = MathF.Min(13f, drawR.Height * 0.46f);
			ui.DrawBuffer.AddImage(new EgoRect(tx, drawR.Center.Y - isz * 0.5f, isz, isz), iconTexId, EgoColor.White, default, zIndex);
			tx += isz + 4f;
		}

		var lbl = ui.TextArena.Alloc(label);
		ui.DrawBuffer.AddText(
			new EgoRect(tx, drawR.Center.Y - 7.5f, MathF.Max(16f, drawR.Right - tx - 6f), 16f),
			lbl,
			drawR.Height <= 24f ? 10.2f : 11.2f,
			hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody,
			bold: hov,
			textAlign: EgoAlign.Center,
			textOverflow: EgoTextOverflow.Ellipsis,
			maxLines: 1,
			zIndex: zIndex);

		return hov && input.PointerReleased;
	}

	private static void RenderToastBanner(EgoUi ui, ExplorationEgoUiState state, float vpW, float y)
	{
		float alpha = state.ToastAlpha;
		float tw = Math.Clamp(ui.MeasureText(state.ToastText.AsSpan(), 12.2f, bold: true).X + 48f, 220f, vpW - 60f);
		var r = new EgoRect((vpW - tw) * 0.5f, y, tw, 36f);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 18f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.ElectricCyan, EgoOrbitalPalette.ChampagneGold,
			borderWidth: 1.2f, frostStrength: 0f, opacity: alpha, zIndex: 250);

		var slice = ui.TextArena.Alloc(state.ToastText);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 16f, r.Y + 9f, r.Width - 32f, 18f),
			slice, 12.2f, EgoOrbitalPalette.TextBright.WithAlpha(alpha),
			bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 251);
	}

	// =========================================================================
	// 4. Interactive Modal Overlays (Radial Menu, Transit Graph, Character Dossier, Dispatch Modal)
	// =========================================================================

	private static void RenderRadialMenuOverlay(EgoUi ui, ExplorationEgoUiState state, float vpW, float vpH, in Callbacks cb)
	{
		float p = state.RadialMenuProgress;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoColor.FromFloats(0.02f, 0.04f, 0.10f, 0.52f * p),
			ZIndex = 380,
		});

		const float outerR = 148f;
		float cx = Math.Clamp(state.RadialCenter.X > 1f ? state.RadialCenter.X : vpW * 0.5f, outerR + 28f, vpW - outerR - 28f);
		float cy = Math.Clamp(state.RadialCenter.Y > 1f ? state.RadialCenter.Y : vpH * 0.5f, outerR + 28f, vpH - outerR - 28f);

		int result = EgoOrbitalPrimitives.DrawRadialMenu(
			ui, state.Motion, new EgoVec2(cx, cy), outerR, p,
			state.RadialItems.AsSpan(0, state.RadialItemCount),
			CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright),
			zIndex: 400);

		if (result == -2)
		{
			state.RadialMenuOpen = false;
		}
		else if (result >= 0)
		{
			state.RadialMenuOpen = false;
			cb.ExecuteCommand(result);
		}
	}

	private static void RenderIncidentDetailModal(EgoUi ui, ExplorationEgoUiState state, ExplorationUiSnapshot snap, float vpW, float vpH, in Callbacks cb)
	{
		ExplorationIncidentSnapshot inc = state.ActiveIncidentModal!;
		float p = state.IncidentModalProgress;
		EgoColor accent = EgoColor.FromHex(inc.AccentHex, EgoOrbitalPalette.ChampagneGold);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoColor.FromFloats(0.02f, 0.04f, 0.10f, 0.68f * p),
			ZIndex = 340,
		});

		float mw = MathF.Min(560f, vpW - 48f);
		float mh = 320f;
		var modal = new EgoRect((vpW - mw) * 0.5f, (vpH - mh) * 0.5f, mw, mh);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, modal, 22f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			accent, accent, 1.4f, 0.20f, opacity: p, zIndex: 342);

		var tSlice = ui.TextArena.Alloc(inc.Title);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 18f, modal.Width - 44f, 26f), tSlice, 17.5f, accent.WithAlpha(p), bold: true, zIndex: 344);

		var lSlice = ui.TextArena.Alloc(state.ActiveIncidentLocationText);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 48f, modal.Width - 44f, 18f), lSlice, 11.5f, EgoOrbitalPalette.SoftCyan.WithAlpha(p), bold: false, zIndex: 344);

		var bSlice = ui.TextArena.Alloc(inc.Body);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Y + 76f, modal.Width - 44f, 136f), bSlice, 12.8f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: false, zIndex: 344, textOverflow: EgoTextOverflow.Wrap);

		var rwSlice = ui.TextArena.Alloc(state.ActiveIncidentRewardText);
		ui.DrawBuffer.AddText(new EgoRect(modal.X + 22f, modal.Bottom - 84f, modal.Width - 44f, 20f), rwSlice, 12.0f, EgoOrbitalPalette.WarmGold.WithAlpha(p), bold: true, zIndex: 344);

		float by = modal.Bottom - 48f;
		float bx = modal.Right - 20f;

		bx -= 108f;
		if (DrawCompactPill(ui, state, EgoId.Hash("inc_act_1v1"), new EgoRect(bx, by, 108f, 34f), inc.ActionLabel, CyberIcons.PackTextureId(CyberIcon.Swords, accent), accent, false))
		{
			state.ActiveIncidentModal = null;
			cb.ExecuteIncidentAction(inc, false);
		}

		if (inc.RequiresDuel && snap.LeadCompanion is not null)
		{
			bx -= 122f;
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_act_2v2"), new EgoRect(bx, by, 114f, 34f), "2v2 联手迎战", CyberIcons.PackTextureId(CyberIcon.Shield, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false))
			{
				state.ActiveIncidentModal = null;
				cb.ExecuteIncidentAction(inc, true);
			}
		}

		if (!inc.IsInCurrentRoom && !string.IsNullOrEmpty(inc.RoomId))
		{
			bx -= 104f;
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_goto"), new EgoRect(bx, by, 96f, 34f), "前往该处", CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false))
			{
				state.ActiveIncidentModal = null;
				cb.MoveToRoom(inc.RoomId);
			}
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_dismiss"), new EgoRect(modal.X + 20f, by, 72f, 34f), "忽略", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false))
		{
			state.ActiveIncidentModal = null;
			cb.DismissIncident(inc.IncidentId);
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_later"), new EgoRect(modal.X + 98f, by, 68f, 34f), "稍后", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false))
			state.ActiveIncidentModal = null;
	}
}
