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
		public Action? InviteAllCompanions { get; init; }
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
		public required Action<string, int> SetNpcFavoriteSlot { get; init; }
		public required Action<string, string, string> SetNpcSpeechProfile { get; init; }
		public required Action<string> ToggleShopStaff { get; init; }
		public required Action DungeonStartRun { get; init; }
		public required Action<string> DungeonEnterNode { get; init; }
		public required Action DungeonRestHeal { get; init; }
		public required Action<int> DungeonRestPurgeCard { get; init; }
		public required Action<string> DungeonPickRelic { get; init; }
		public required Action<string> DungeonMysteryChoice { get; init; }
		public required Action DungeonAbandonRun { get; init; }
		public Action<int>? DungeonMerchantBuyCard { get; init; }
		public Action<string>? DungeonMerchantBuyRelic { get; init; }
		public Action<int>? DungeonMerchantPurgeCard { get; init; }
		public Action? DungeonMerchantLeave { get; init; }
		public Action? OpenGameSettings { get; init; }
		public required Action OpenCardShop { get; init; }
		public required Action SaveProgress { get; init; }
		public required Action<int> SaveToWorldSlot { get; init; }
		public required Action QuickAutoSaveWorld { get; init; }
		public required Action<int> LoadFromWorldSlot { get; init; }
		public required Action<int> DeleteWorldSlot { get; init; }
		public Action? CreateNewManualSaveSlot { get; init; }
		public Action<string>? SelectSaveCharacter { get; init; }
		public Action<string, int, bool>? LoadFromCharacterSlot { get; init; }
		public Action<string, int, bool>? DeleteFromCharacterSlot { get; init; }
		public Action<string>? DeleteCharacterProfile { get; init; }
		public Func<string?, EraGender, (ulong TextureId, float Aspect)>? ResolvePlayerPortrait { get; init; }
		public Func<string?, IReadOnlyList<PlayerPortraitOption>>? ListPlayerPortraits { get; init; }
		public Action<string>? SelectPlayerPortrait { get; init; }
		public Action<string>? ImportCustomPlayerPortrait { get; init; }
		public required Action ReturnToLobby { get; init; }
		public Action<bool>? SetOnboardingDismissed { get; init; }
		public Func<int, int, int, ulong>? ResolveCardArtTextureId { get; init; }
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
		EgoEdges safe = ui.Input.SafeArea;
		float w = MathF.Max(320f, vp.X);
		float h = MathF.Max(320f, vp.Y);
		float safeX = safe.Left;
		float safeY = safe.Top;
		float safeW = MathF.Max(300f, w - safe.Horizontal);
		float safeH = MathF.Max(300f, h - safe.Vertical);

		// Dedicated Full-Screen Roguelike Dungeon Map Stage: completely replaces the RPG 3-column stage (NOT a floating modal!)
		if (state.DungeonOverlayOpen && state.DungeonOverlayProgress >= 0.98f)
		{
			ExplorationDungeonMapStageView.Render(ui, state, snap, w, h, in cb);
			return;
		}

		bool modalBlocksBase = state.HasModalOpen;
		bool stageBlocked = modalBlocksBase || state.SystemMenuOpen;

		// 0. Full-Bleed 16:9 / 21:9 Starlight City Scenery Backdrop + Atmospheric Readability Scrims
		RenderUnifiedBackdrop(ui, state, snap, w, h, in cb);

		// Ultrawide ergonomic HUD shell: background stays 100% full-bleed while HUD centers comfortably on 21:9 / 32:9 monitors!
		float hudMaxW = MathF.Min(safeW, MathF.Max(1600f, safeH * 1.66f));
		float hudX = safeX + (safeW - hudMaxW) * 0.5f;

		bool compactViewport = safeH < 520f || hudMaxW < 1040f;
		float pad = compactViewport ? 6f : 10f;
		const float colGap = 12f;
		float topH = compactViewport ? 42f : 46f;

		// 1. Clean Single-Row Responsive Top Header Bar (respects Android/notch SafeArea + Ultrawide HUD shell!)
		var topRect = new EgoRect(hudX + pad, safeY + pad, hudMaxW - pad * 2f, topH);
		RenderTopHeaderBar(ui, state, snap, topRect, modalBlocksBase, in cb);

		// 2. Three Interaction Modes (1-Click Top-Bar Switcher):
		//    - Mode 1 (GalSlg): Spacious SLG/Galgame 16:9 scenery + standing portraits + grounded dialogue + sleek 1-row expandable dock
		//    - Mode 2 (ThreeColumnChronicle): Lilith's Throne 3-column dark novel reader + 5×3 hotkey grid + bottom-left roguelike minimap
		//    - Mode 3 (EraClassic): eraOCG2 2-column classic text terminal + [100]..[400] Era command matrix
		float bodyGap = compactViewport ? 5f : 8f;
		float bodyY = topRect.Bottom + bodyGap;
		float bodyH = MathF.Max(220f, (safeY + safeH) - bodyY - pad);

		if (state.InteractionMode == ExplorationInteractionMode.GalSlg)
		{
			var stageArea = new EgoRect(hudX + pad, bodyY, hudMaxW - pad * 2f, bodyH);
			RenderGalgamePortraitStage(ui, state, snap, stageArea, stageBlocked, in cb);
		}
		else if (state.InteractionMode == ExplorationInteractionMode.ThreeColumnChronicle)
		{
			var stageArea = new EgoRect(hudX + pad, bodyY, hudMaxW - pad * 2f, bodyH);
			ExplorationThreeColumnChronicleView.Render(ui, state, snap, stageArea, stageBlocked, in cb);
		}
		else
		{
			float rightW = Math.Clamp(hudMaxW * 0.275f, 280f, 412f);
			float leftW = MathF.Max(300f, hudMaxW - pad * 2f - rightW - colGap);

			var leftArea = new EgoRect(hudX + pad, bodyY, leftW, bodyH);
			var rightArea = new EgoRect(leftArea.Right + colGap, bodyY, rightW, bodyH);

			RenderEraLeftStage(ui, state, snap, leftArea, stageBlocked, in cb);
			RenderEraRightSidebar(ui, state, snap, rightArea, stageBlocked, in cb);
		}

		// 2.4 Non-blocking 3-Step First-Run Onboarding Banner (auto-dismissed once completed or skipped)
		if (!state.OnboardingDismissed && !stageBlocked && !state.VnTheaterActive && !compactViewport)
		{
			ExplorationEgoUiModals.RenderOnboardingBanner(ui, state, topRect, in cb);
		}

		// 2.5 Floating Top-Bar System / Compact Menu Popover (rendered above stage, dismissed on outside click or Esc)
		if (state.SystemMenuOpen && !modalBlocksBase)
		{
			RenderTopSystemMenuPopover(ui, state, snap, topRect, hudX + hudMaxW - pad, safeY + safeH - pad, in cb);
		}

		// 3. Interactive Decoupled Modal Overlays (wrapped in PushOpacityScope so child pills fade cleanly with ZERO ghost bleed;
		//    suppresses fading-out overlays immediately if another modal or VN Theater took focus!)
		bool anyNewFocus = state.HasModalOpen || state.VnTheaterActive;
		if (state.TransitOverlayProgress > 0.01f && (state.TransitOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.TransitOverlayProgress))
				ExplorationOverworldMapView.Render(ui, state, snap, w, h, in cb);
		}
		if (state.CharInfoOverlayProgress > 0.01f && (state.CharInfoOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.CharInfoOverlayProgress))
				ExplorationCharacterDossierView.Render(ui, state, snap, w, h, in cb);
		}
		if (state.PlayerSheetOverlayProgress > 0.01f && (state.PlayerSheetOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.PlayerSheetOverlayProgress))
				ExplorationPlayerSheetView.Render(ui, state, snap, w, h, in cb);
		}
		if (state.DungeonOverlayProgress > 0.01f && (state.DungeonOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.DungeonOverlayProgress))
				ExplorationDungeonMapStageView.Render(ui, state, snap, w, h, in cb);
		}
		if (state.SaveLoadOverlayProgress > 0.01f && (state.SaveLoadOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.SaveLoadOverlayProgress))
				ExplorationEgoUiModals.RenderWorldSaveLoadModal(ui, state, w, h, in cb);
		}
		if (state.ShortcutHelpOverlayProgress > 0.01f && (state.ShortcutHelpOverlayOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.ShortcutHelpOverlayProgress))
				ExplorationEgoUiModals.RenderShortcutHelpModal(ui, state, w, h, in cb);
		}
		if (state.WagerModalProgress > 0.01f && state.PendingWagerLaunch is not null)
		{
			using (ui.DrawBuffer.PushOpacityScope(state.WagerModalProgress))
				ExplorationEgoUiModals.RenderWagerLaunchModal(ui, state, w, h, in cb);
		}
		if (state.IncidentModalProgress > 0.01f && state.ActiveIncidentModal is not null)
		{
			using (ui.DrawBuffer.PushOpacityScope(state.IncidentModalProgress))
				RenderIncidentDetailModal(ui, state, snap, w, h, in cb);
		}
		if (state.RadialMenuProgress > 0.01f && (state.RadialMenuOpen || !anyNewFocus))
		{
			using (ui.DrawBuffer.PushOpacityScope(state.RadialMenuProgress))
				RenderRadialMenuOverlay(ui, state, w, h, in cb);
		}

		// 5. First-Class EgoGui VN / Galgame Fullscreen Overlays (NVL Novel Mode & Backlog History)
		var fullVp = new EgoRect(0f, 0f, w, h);
		if (state.IsNvlOverlayOpen)
		{
			var vnActions = new EgoDialogueBalloonActions
			{
				OnToggleStoryTheater = cb.ToggleVnTheater,
				StoryTheaterLabel = state.VnTheaterActive ? "退出剧场" : "VN剧场",
				StoryTheaterActive = state.VnTheaterActive,
				ResolveSpeakerAvatar = cb.ResolveSpeakerAvatarTextureId,
			};
			EgoDialogueBalloon.Render(ui, state.VnDialogue, default, fullVp, inputBlocked: state.VnDialogue.BacklogOpen, actions: vnActions, baseZIndex: 280);
		}
		if (state.VnDialogue.BacklogOpen)
		{
			EgoDialogueBacklogView.Render(
				ui,
				state.VnDialogue,
				fullVp,
				baseZIndex: 360,
				resolveSpeakerAvatar: cb.ResolveSpeakerAvatarTextureId,
				onInspectSpeaker: (spkKey, spkName) =>
				{
					if (string.Equals(spkKey, "player", StringComparison.OrdinalIgnoreCase) || spkName.Contains("玩家", StringComparison.Ordinal))
					{
						state.CloseAllOverlays();
						state.PlayerSheetOverlayOpen = true;
					}
					else if (!string.IsNullOrWhiteSpace(spkKey))
					{
						state.CloseAllOverlays();
						state.DossierSelectedNpcId = spkKey;
						state.DossierActiveTab = 0;
						state.DossierDetailScroll = 0f;
						state.CharInfoOverlayOpen = true;
					}
				});
		}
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

			// Top atmospheric readability gradient behind top header bar (on Light theme use delicate warm-umber depth vignette instead of milky white fog!)
			bool isLightTheme = EgoOrbitalPalette.CanvasVoid.RelativeLuminance() >= 0.35f;
			EgoColor scrimBase = isLightTheme
				? EgoColor.FromRgba(32, 26, 20, 255)
				: EgoOrbitalPalette.CanvasVoid;
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(0f, 0f, w, 108f),
				FillColor = scrimBase.WithAlpha(isLightTheme ? 0.26f : 0.84f),
				GradientEndColor = scrimBase.WithAlpha(0f),
				GradientAngleDeg = 90f,
			});

			// Bottom cinematic readability gradient behind dialogue box + categorized dock
			float botScrimH = MathF.Min(h * 0.50f, 340f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(0f, h - botScrimH, w, botScrimH),
				FillColor = scrimBase.WithAlpha(0f),
				GradientEndColor = scrimBase.WithAlpha(isLightTheme ? 0.34f : 0.92f),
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
	// 1. Responsive Single-Row Top Header Bar + System Popover (Zero Overlap Across 900x412..2560x1080 & 1.58x!)
	// =========================================================================

	internal static float MeasureCompactPillWidth(EgoUi ui, string label, bool hasIcon, float btnH, float minW = 64f)
	{
		float pillFz = btnH >= 34f ? 12.6f : (btnH >= 30f ? 12.0f : (btnH <= 24f ? 10.4f : 11.4f));
		float textW = string.IsNullOrEmpty(label) ? 0f : ui.MeasureText(label.AsSpan(), pillFz, bold: true).X;
		float iconW = hasIcon ? MathF.Min(16f, btnH * 0.48f) + 5f : 0f;
		return MathF.Max(minW, MathF.Ceiling(textW + iconW + 22f));
	}

	private static void RenderTopHeaderBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect bar,
		bool inputBlocked,
		in Callbacks cb)
	{
		bool compactBar = bar.Width < 1140f;
		float radius = bar.Height <= 46f ? 12f : 14f;
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, bar, radius,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1f, frostStrength: 0.12f);

		float rx = bar.Right - 8f;
		float btnH = MathF.Min(38f, bar.Height - 10f);
		float btnY = bar.Y + (bar.Height - btnH) * 0.5f;
		float gap = compactBar ? 5f : 6f;
		bool navBlocked = inputBlocked || state.SystemMenuOpen;

		// Rightmost: Unified System / Compact Menu trigger (folds 安心/画质/主题/大厅 on desktop, + 人物/卡店/迷宫塔/存档 on compact)
		string sysLabel = compactBar ? "菜单" : "系统";
		CyberIcon sysIcon = compactBar ? CyberIcon.Menu : CyberIcon.Settings;
		float sysW = MeasureCompactPillWidth(ui, sysLabel, hasIcon: true, btnH, minW: 72f);
		rx -= sysW;
		var sysRect = new EgoRect(rx, btnY, sysW, btnH);
		state.SystemMenuTriggerRect = sysRect;
		EgoColor sysAccent = state.SystemMenuOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim;
		if (DrawCompactPill(ui, state, EgoId.Hash("tb_sys"), sysRect, sysLabel, CyberIcons.PackTextureId(sysIcon, state.SystemMenuOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBright), sysAccent, inputBlocked))
		{
			state.SystemMenuOpen = !state.SystemMenuOpen;
		}

		if (!compactBar)
		{
			float saveW = MeasureCompactPillWidth(ui, "存档", hasIcon: true, btnH, minW: 72f);
			rx -= (saveW + gap);
			if (DrawCompactPill(ui, state, EgoId.Hash("tb_save"), new EgoRect(rx, btnY, saveW, btnH), "存档", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, navBlocked))
				cb.SaveProgress();
		}

		// 3-Mode Inline Segmented Switcher: [剧场] | [书卷] | [经典] (dynamically measured for 1.58x font safety)
		float modeFz = btnH >= 34f ? 12.2f : 11.2f;
		float maxModeTxtW = MathF.Max(
			ui.MeasureText("剧场".AsSpan(), modeFz, bold: true).X,
			MathF.Max(ui.MeasureText("书卷".AsSpan(), modeFz, bold: true).X, ui.MeasureText("经典".AsSpan(), modeFz, bold: true).X));
		float segW = MathF.Max(compactBar ? 148f : 164f, MathF.Ceiling((maxModeTxtW + (compactBar ? 14f : 18f)) * 3f + 8f));
		rx -= (segW + gap);
		RenderThreeModeSwitcher(ui, state, new EgoRect(rx, btnY, segW, btnH), navBlocked, in cb);

		if (!compactBar)
		{
			string shopLbl = snap.ShopIsOpen && snap.ShopCustomerCount > 0 ? $"店({snap.ShopCustomerCount})" : "卡店";
			float shopW = MeasureCompactPillWidth(ui, shopLbl, hasIcon: true, btnH, minW: 68f);
			rx -= (shopW + gap);
			if (DrawCompactPill(ui, state, EgoId.Hash("tb_shop"), new EgoRect(rx, btnY, shopW, btnH), shopLbl, CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, navBlocked))
				cb.OpenCardShop();

			float dossierW = MeasureCompactPillWidth(ui, "图鉴", hasIcon: true, btnH, minW: 68f);
			rx -= (dossierW + gap);
			if (DrawCompactPill(ui, state, EgoId.Hash("tb_dossier"), new EgoRect(rx, btnY, dossierW, btnH), "图鉴", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, navBlocked))
			{
				state.CloseAllOverlays();
				state.DossierActiveTab = 0;
				state.DossierDetailScroll = 0f;
				state.CharInfoOverlayOpen = true;
			}

			float playerW = MeasureCompactPillWidth(ui, "人物", hasIcon: true, btnH, minW: 68f);
			rx -= (playerW + gap);
			if (DrawCompactPill(ui, state, EgoId.Hash("tb_player"), new EgoRect(rx, btnY, playerW, btnH), "人物", CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, navBlocked))
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
			}
		}

		// Left side: Weather Halo + Full Unclipped Date/Time + Clickable Location Breadcrumb + Unified Vitals Pill
		float lx = bar.X + 8f;
		float maxLeftRight = rx - 10f;

		float haloSz = compactBar ? 24f : 28f;
		EgoOrbitalPrimitives.DrawIconWithOrbitalHalo(
			ui, new EgoVec2(lx + haloSz * 0.5f, bar.Center.Y), haloSz, state.WeatherIconId, EgoOrbitalPalette.ChampagneGold, 0.56f);
		lx += haloSz + 6f;

		// Unified Vitals Pill shown cleanly whenever horizontal width permits across ALL 3 UIs!
		float vitFz = compactBar ? 10.8f : 11.6f;
		string stLabel = $"体 {state.StaminaText}";
		EgoVec2 stM = ui.MeasureText(stLabel.AsSpan(), vitFz, bold: true, monospace: true);
		EgoVec2 dpM = ui.MeasureText(state.DpText.AsSpan(), vitFz, bold: true, monospace: true);
		float vitalsInnerW = MathF.Ceiling(stM.X + dpM.X + 30f);
		bool showVitals = (maxLeftRight - lx) >= vitalsInnerW + (state.GalStagePortraitMode ? 170f : 250f);
		float vitalsReserve = showVitals ? (vitalsInnerW + 8f) : 0f;

		float buffW = !string.IsNullOrEmpty(state.ResonanceBuffText)
			? MathF.Max(112f, MathF.Ceiling(ui.MeasureText(state.ResonanceBuffText.AsSpan(), 10.2f, bold: true, monospace: true).X + 18f))
			: 0f;
		float buffReserve = buffW > 0f && (maxLeftRight - lx - vitalsReserve) > buffW + 200f ? (buffW + 8f) : 0f;

		float textZoneW = MathF.Max(120f, maxLeftRight - lx - vitalsReserve - buffReserve);
		string dateStr = compactBar ? $"{state.DayText} {state.ClockText}" : state.FullDateClockText;
		float dtFz = compactBar ? 11.6f : 12.2f;
		EgoVec2 dtM = ui.MeasureText(dateStr.AsSpan(), dtFz, bold: true);
		float dtW = MathF.Min(dtM.X + 12f, textZoneW * (compactBar ? 0.50f : 0.58f));
		float dtH = MathF.Max(dtFz + 4f, dtM.Y);
		ui.DrawBuffer.AddText(new EgoRect(lx, bar.Center.Y - dtH * 0.5f, dtW, dtH + 2f), ui.TextArena.Alloc(dateStr), dtFz, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		lx += dtW + 6f;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(lx, bar.Y + 10f, 1.2f, bar.Height - 20f),
			FillColor = EgoOrbitalPalette.BorderDim,
		});
		lx += 8f;

		float locAvail = MathF.Max(60f, maxLeftRight - lx - vitalsReserve - buffReserve);
		string shortLoc = $"{snap.DistrictName} · {snap.RoomName}";
		float locFz = compactBar ? 11.8f : 12.6f;
		string locStr = (!compactBar && ui.MeasureText(state.LocationCoordText.AsSpan(), locFz, bold: true).X <= locAvail)
			? state.LocationCoordText
			: shortLoc;
		float locH = MathF.Max(locFz + 4f, ui.MeasureText(locStr.AsSpan(), locFz, bold: true).Y);
		var locHitR = new EgoRect(lx, bar.Y + 4f, locAvail, bar.Height - 8f);
		bool locHov = !navBlocked && locHitR.Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddText(new EgoRect(lx, bar.Center.Y - locH * 0.5f, locAvail, locH + 2f), ui.TextArena.Alloc(locStr), locFz, locHov ? EgoOrbitalPalette.ElectricCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f) : EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		if (locHov && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.TransitOverlayOpen = true;
		}

		if (showVitals)
		{
			float vx = maxLeftRight - vitalsReserve - buffReserve + 4f;
			var vitR = new EgoRect(vx, btnY, vitalsInnerW, btnH);
			bool vitHov = !navBlocked && vitR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, vitR, vitR.Height * 0.45f,
				vitHov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill, EgoOrbitalPalette.ObsidianBot,
				vitHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, EgoOrbitalPalette.ElectricCyan, vitHov ? 1.3f : 1f, 0f);

			EgoColor stCol = (state.StaminaRatio > 0.35f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson).EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			EgoColor dpCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f);
			float stH = MathF.Max(vitFz + 2f, stM.Y);
			float dpH = MathF.Max(vitFz + 2f, dpM.Y);
			ui.DrawBuffer.AddText(new EgoRect(vitR.X + 11f, vitR.Center.Y - stH * 0.5f, stM.X + 6f, stH + 2f), ui.TextArena.Alloc(stLabel), vitFz, stCol, bold: true, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, monospace: true);
			ui.DrawBuffer.AddText(new EgoRect(vitR.Right - dpM.X - 13f, vitR.Center.Y - dpH * 0.5f, dpM.X + 4f, dpH + 2f), ui.TextArena.Alloc(state.DpText), vitFz, dpCol, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, monospace: true);

			if (vitHov && ui.TryConsumePointerRelease())
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
			}
		}

		if (buffReserve > 0f)
		{
			var buffR = new EgoRect(maxLeftRight - buffW, bar.Y + (bar.Height - 28f) * 0.5f, buffW, 28f);
			EgoOrbitalPrimitives.DrawRoundedPanel(
				ui, buffR, 14f,
				EgoColor.FromRgba(34, 18, 44, 214), EgoColor.FromRgba(20, 14, 34, 224),
				EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.RoseOrbit, 1f, 0f);
			float bfH = MathF.Max(14f, ui.MeasureText(state.ResonanceBuffText.AsSpan(), 10.2f, bold: true, monospace: true).Y);
			ui.DrawBuffer.AddText(new EgoRect(buffR.X + 6f, buffR.Center.Y - bfH * 0.5f, buffR.Width - 12f, bfH + 2f), ui.TextArena.Alloc(state.ResonanceBuffText), 10.2f, EgoOrbitalPalette.RoseOrbit, bold: true, textAlign: EgoAlign.Center, monospace: true);
		}
	}

	private static void RenderTopSystemMenuPopover(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect topBar,
		float maxRight,
		float maxBottom,
		in Callbacks cb)
	{
		bool compactBar = topBar.Width < 1140f;
		const int z = 260;

		float rowH = ui.Input.IsTouchMode ? 40f : 36f;
		float rowGap = 6f;
		const float pad = 10f;

		// Count rows dynamically: Compact includes 人物/情报/回顾/卡店/天穹塔/存档 + system rows; Desktop includes 天穹塔 + 回顾 + 速报 + System rows
		int navRows = compactBar ? 6 : 3;
		int sysRows = (state.GalStagePortraitMode ? 1 : 0) + 6; // 游戏设置 + 安心模式 + 画质 + 减弱动效 + 主题切换 + 快捷键指南 + 返回大厅
		float sepH = 10f;
		float popW = MathF.Min(compactBar ? 256f : 244f, topBar.Width - 16f);
		float popH = pad * 2f + (navRows + sysRows) * rowH + Math.Max(0, navRows + sysRows - 1) * rowGap + sepH;
		// Tighten row height automatically on short viewports (e.g. 900x412) so every menu row stays 100% inside screen!
		float maxAvailH = MathF.Max(220f, maxBottom - topBar.Bottom - 8f);
		if (popH > maxAvailH && (navRows + sysRows) > 0)
		{
			rowGap = 4f;
			rowH = MathF.Max(26f, MathF.Floor((maxAvailH - pad * 2f - sepH - Math.Max(0, navRows + sysRows - 1) * rowGap) / (navRows + sysRows)));
			popH = pad * 2f + (navRows + sysRows) * rowH + Math.Max(0, navRows + sysRows - 1) * rowGap + sepH;
		}
		float popX = MathF.Max(topBar.X, maxRight - popW);
		float popY = MathF.Min(topBar.Bottom + 6f, maxBottom - popH);
		var popRect = new EgoRect(popX, popY, popW, popH);

		// Dismiss cleanly when clicking outside both popover and trigger pill
		if (ui.TryConsumePointerRelease(
			!popRect.Contains(ui.Input.PointerPos) &&
			!state.SystemMenuTriggerRect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos)))
		{
			state.SystemMenuOpen = false;
			return;
		}

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, popRect, 14f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.97f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.98f),
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.72f),
			EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1.25f, frostStrength: 0.16f, zIndex: z);

		float ry = popRect.Y + pad;
		float rw = popRect.Width - pad * 2f;

		if (compactBar)
		{
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "玩家人物界面", state.MasterHeaderText, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "人物情报图鉴", $"{(snap.AllRosterNpcs?.Count ?? snap.PresentNpcs.Count)} 位角色", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, z + 2))
			{
				state.CloseAllOverlays();
				if (string.IsNullOrWhiteSpace(state.DossierSelectedNpcId) && snap.FocusedTarget is not null)
					state.DossierSelectedNpcId = snap.FocusedTarget.Id;
				state.DossierActiveTab = 0;
				state.CharInfoOverlayOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "剧情对话回顾", $"{state.VnDialogue.Backlog.Count} 条记录", CyberIcons.PackTextureId(CyberIcon.ScrollText, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.VnDialogue.BacklogOpen = true;
				return;
			}
			ry += rowH + rowGap;

			string shopSub = snap.ShopIsOpen && snap.ShopCustomerCount > 0 ? $"{snap.ShopCustomerCount} 位顾客" : "卡包与交易";
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "星辉卡店", shopSub, CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenCardShop();
				return;
			}
			ry += rowH + rowGap;

			bool towerActiveC = state.DungeonSnapshot is { HasActiveRun: true };
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), towerActiveC ? "天穹远征中" : "星轨天穹塔", towerActiveC ? "继续跃迁" : "15层全息星图", CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenDungeonTower();
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "保存 / 读取存档", "100 槽位", CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.SaveProgress();
				return;
			}
			ry += rowH + rowGap;
		}
		else
		{
			bool towerActive = state.DungeonSnapshot is { HasActiveRun: true };
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), towerActive ? "天穹远征中" : "星轨天穹塔", towerActive ? "继续跃迁" : "15层全息星图", CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenDungeonTower();
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "剧情对话回顾", $"{state.VnDialogue.Backlog.Count} 条记录", CyberIcons.PackTextureId(CyberIcon.ScrollText, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.VnDialogue.BacklogOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "推送街区速报", snap.StorytellerShortLabel, CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.TriggerIncidentNow();
				return;
			}
			ry += rowH + rowGap;
		}

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(popRect.X + pad + 4f, ry + 2f, rw - 8f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.65f),
			ZIndex = z + 1,
		});
		ry += sepH;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "游戏设置", "音频 · 字号 · 外部卡库", CyberIcons.PackTextureId(CyberIcon.Settings, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
		{
			state.SystemMenuOpen = false;
			cb.OpenGameSettings?.Invoke();
			return;
		}
		ry += rowH + rowGap;

		if (state.GalStagePortraitMode)
		{
			EgoColor safeCol = state.SafeStreamMode ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.RoseOrbit;
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "直播安心模式", state.SafeStreamMode ? "已开启" : "全服装", CyberIcons.PackTextureId(CyberIcon.Shield, safeCol), safeCol, z + 2))
			{
				cb.ToggleSafeStreamMode();
			}
			ry += rowH + rowGap;
		}

		EgoColor fxCol = state.LowEffectsMode ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.ChampagneGold;
		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "画面特效档位", state.LowEffectsMode ? "低配省电" : "高画质", CyberIcons.PackTextureId(CyberIcon.Zap, fxCol), fxCol, z + 2))
		{
			cb.ToggleLowEffects();
		}
		ry += rowH + rowGap;

		bool rmOn = EgoProThemes.GlobalReducedMotion;
		EgoColor rmCol = rmOn ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted;
		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "减弱动态效果", rmOn ? "已开启" : "默认动效", CyberIcons.PackTextureId(CyberIcon.Eye, rmCol), rmCol, z + 2))
		{
			EgoProThemes.SetReducedMotion(!rmOn, showToast: true, persist: true);
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "切换界面主题", EgoProThemes.Current.Name, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
		{
			EgoProThemes.CycleNext(showToast: true, persist: true);
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "快捷键与引导", "F1 / ?", CyberIcons.PackTextureId(CyberIcon.Info, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
		{
			state.SystemMenuOpen = false;
			state.CloseAllOverlays();
			state.ShortcutHelpOverlayOpen = true;
			return;
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), "返回主大厅", "Esc / 主菜单", CyberIcons.PackTextureId(CyberIcon.Home, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, z + 2))
		{
			state.SystemMenuOpen = false;
			cb.ReturnToLobby();
		}
	}

	private static bool DrawSystemMenuRow(
		EgoUi ui,
		EgoRect r,
		string title,
		string statusBadge,
		ulong iconTexId,
		EgoColor accent,
		int z)
	{
		bool hov = r.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = r,
			FillColor = hov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.86f),
			BorderColor = hov ? accent : EgoOrbitalPalette.BorderDim.WithAlpha(0.50f),
			BorderWidth = hov ? 1.25f : 0.9f,
			Radius = EgoCornerRadii.All(10f),
			ZIndex = z,
		});

		float lx = r.X + 10f;
		if (iconTexId != 0UL)
		{
			const float isz = 15f;
			ui.DrawBuffer.AddImage(new EgoRect(lx, r.Center.Y - isz * 0.5f, isz, isz), iconTexId, EgoColor.White, default, z + 1);
			lx += 21f;
		}

		float badgeW = !string.IsNullOrEmpty(statusBadge)
			? MathF.Min(r.Width * 0.44f, ui.MeasureText(statusBadge.AsSpan(), 10.6f, bold: true).X + 8f)
			: 0f;
		float titleW = MathF.Max(40f, r.Right - lx - badgeW - 12f);
		float titleH = MathF.Max(16f, ui.MeasureText(title.AsSpan(), 12.2f, bold: true).Y);
		ui.DrawBuffer.AddText(new EgoRect(lx, r.Center.Y - titleH * 0.5f, titleW, titleH + 2f), ui.TextArena.Alloc(title), 12.2f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);

		if (badgeW > 0f)
		{
			float badgeH = MathF.Max(14f, ui.MeasureText(statusBadge.AsSpan(), 10.6f, bold: true).Y);
			EgoColor readableAccent = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, minRatio: 4.0f);
			ui.DrawBuffer.AddText(new EgoRect(r.Right - badgeW - 8f, r.Center.Y - badgeH * 0.5f, badgeW, badgeH + 2f), ui.TextArena.Alloc(statusBadge), 10.6f, readableAccent, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
		}

		return hov && ui.TryConsumePointerRelease();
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
		float modeFz = box.Height >= 34f ? 12.2f : 11.2f;
		var input = ui.Input;
		for (int i = 0; i < 3; i++)
		{
			var (mode, lbl, accent) = modes[i];
			bool active = state.InteractionMode == mode;
			var sr = new EgoRect(box.X + 3f + i * segW, box.Y + 3f, segW, box.Height - 6f);
			bool hov = !inputBlocked && sr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);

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

			EgoColor activeCol = accent.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			float modeH = MathF.Max(modeFz + 2f, ui.MeasureText(lbl.AsSpan(), modeFz, bold: active || hov).Y);
			ui.DrawBuffer.AddText(
				new EgoRect(sr.X, sr.Center.Y - modeH * 0.5f, sr.Width, modeH + 2f),
				ui.TextArena.Alloc(lbl),
				modeFz,
				active ? activeCol : (hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted),
				bold: active || hov,
				textAlign: EgoAlign.Center,
				textOverflow: EgoTextOverflow.NoWrap,
				maxLines: 1);

			if (hov && !active && ui.TryConsumePointerRelease())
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
		float cmdH = 208f;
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

		// Fixed rightmost [全员互动] + [卡灵] + [情报] buttons (dynamically measured)
		bool grp = snap.IsGroupInteractionMode;
		EgoColor grpCol = grp ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.ChampagneGold;
		string grpLbl = grp ? "全员·开" : "全员互动";
		float grpW = MeasureCompactPillWidth(ui, grpLbl, hasIcon: true, 28f, minW: 88f);
		float rxBtn = rightEdge - grpW;
		if (DrawCompactPill(ui, state, EgoId.Hash("era_grp"), new EgoRect(rxBtn, rowY, grpW, 28f), grpLbl, CyberIcons.PackTextureId(CyberIcon.Users, grpCol), grpCol, inputBlocked))
			cb.ToggleGroupMode();

		float spW = MeasureCompactPillWidth(ui, "卡灵", hasIcon: true, 28f, minW: 68f);
		rxBtn -= (spW + 6f);
		if (DrawCompactPill(ui, state, EgoId.Hash("era_sp"), new EgoRect(rxBtn, rowY, spW, 28f), "卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
			cb.OpenSpiritChamber();

		float dosW = MeasureCompactPillWidth(ui, "情报", hasIcon: true, 28f, minW: 68f);
		rxBtn -= (dosW + 6f);
		if (DrawCompactPill(ui, state, EgoId.Hash("era_dos"), new EgoRect(rxBtn, rowY, dosW, 28f), "情报", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, inputBlocked))
		{
			state.CloseAllOverlays();
			if (snap.FocusedTarget is not null)
				state.DossierSelectedNpcId = snap.FocusedTarget.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}
		float maxNpcX = rxBtn - 8f;

		int npCount = snap.PresentNpcs.Count;
		if (npCount == 0)
		{
			var noneSlice = ui.TextArena.Alloc("当前地点暂无其他决斗者 · 可点击右侧街区地图漫步或使用下方指令");
			ui.DrawBuffer.AddText(new EgoRect(cx, rowY + 6f, MathF.Max(100f, maxNpcX - cx), 17f), noneSlice, 11.2f, EgoOrbitalPalette.TextDim, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			return;
		}

		// Horizontally scrollable chip strip so 10 ~ 128+ characters in the same room are all reachable in Classic mode too!
		float stripAvail = MathF.Max(80f, maxNpcX - cx);
		float totalW = 0f;
		for (int i = 0; i < npCount; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			string lbl = npc.IsLeadPartner ? $"★ {npc.ShortName}·搭档" : (npc.IsFollowing ? $"{npc.ShortName}·同行" : npc.ShortName);
			float w = Math.Clamp(MathF.Ceiling(ui.MeasureText(lbl.AsSpan(), 11.4f, bold: selected).X + 34f), 86f, 200f);
			totalW += w + 6f;
		}
		if (totalW > 6f) totalW -= 6f;

		bool needsScroll = totalW > stripAvail + 1f;
		float arrowW = needsScroll ? 22f : 0f;
		var stripVp = new EgoRect(cx + (needsScroll ? arrowW + 3f : 0f), rowY, MathF.Max(40f, stripAvail - (needsScroll ? (arrowW + 3f) * 2f : 0f)), 28f);
		float maxScroll = MathF.Max(0f, totalW - stripVp.Width);
		if (needsScroll && !inputBlocked && ui.TryConsumeScrollWheel(stripVp, out EgoVec2 wheel))
			state.ClassicNpcStripScroll += MathF.Abs(wheel.X) > 0.01f ? -wheel.X * 44f : -wheel.Y * 44f;
		state.ClassicNpcStripScroll = Math.Clamp(state.ClassicNpcStripScroll, 0f, maxScroll);

		if (needsScroll)
		{
			if (DrawCompactPill(ui, state, EgoId.Hash("era_npc_prev"), new EgoRect(cx, rowY + 2f, arrowW, 24f), "", CyberIcons.PackTextureId(CyberIcon.ChevronLeft, state.ClassicNpcStripScroll > 1f ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextDim), EgoOrbitalPalette.BorderDim, inputBlocked))
				state.ClassicNpcStripScroll = MathF.Max(0f, state.ClassicNpcStripScroll - stripVp.Width * 0.65f);
			if (DrawCompactPill(ui, state, EgoId.Hash("era_npc_next"), new EgoRect(stripVp.Right + 3f, rowY + 2f, arrowW, 24f), "", CyberIcons.PackTextureId(CyberIcon.ChevronRight, state.ClassicNpcStripScroll < maxScroll - 1f ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextDim), EgoOrbitalPalette.BorderDim, inputBlocked))
				state.ClassicNpcStripScroll = MathF.Min(maxScroll, state.ClassicNpcStripScroll + stripVp.Width * 0.65f);
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool inVp = !inputBlocked && stripVp.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		ui.DrawBuffer.PushClip(stripVp);
		float drawX = stripVp.X - state.ClassicNpcStripScroll;
		for (int i = 0; i < npCount; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			string label = npc.IsLeadPartner
				? $"★ {npc.ShortName}·搭档"
				: (npc.IsFollowing ? $"{npc.ShortName}·同行" : npc.ShortName);
			EgoVec2 nmM = ui.MeasureText(label.AsSpan(), 11.4f, bold: selected);
			float chipW = Math.Clamp(MathF.Ceiling(nmM.X + 34f), 86f, 200f);

			if (drawX + chipW >= stripVp.X - 2f && drawX <= stripVp.Right + 2f)
			{
				EgoColor col = i < ExplorationEgoUiState.MaxCachedNpcs
					? state.PresentNpcColors[i]
					: EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
				var chipR = new EgoRect(drawX, rowY, chipW, 28f);
				bool hov = inVp && chipR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("tgt_tab").Combine(npc.Id), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: selected);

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

				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(chipR.X + 8f, chipR.Center.Y - 4f, 8f, 8f),
					FillColor = selected ? EgoOrbitalPalette.ElectricCyan : col,
					Radius = EgoCornerRadii.All(4f),
				});

				float nmH = MathF.Max(14f, nmM.Y);
				ui.DrawBuffer.AddText(new EgoRect(chipR.X + 20f, chipR.Center.Y - nmH * 0.5f, chipR.Width - 26f, nmH + 2f), ui.TextArena.Alloc(label), 11.4f, selected ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: selected, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				if (hov && ui.TryConsumePointerRelease())
					cb.SelectTarget(npc.Id);
			}

			drawX += chipW + 6f;
		}
		ui.DrawBuffer.PopClip();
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
			state.LogTargetScrollOffset -= scrollDelta.Y * 44f;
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

		// 2) Inner Thought Strip (eraOCG2 delicate ✦ 心声 card, Light & Dark theme-safe)
		if (string.Equals(e.Kind, "thought", StringComparison.OrdinalIgnoreCase))
		{
			EgoColor thoughtBg = EgoOrbitalPalette.ObsidianTop.RelativeLuminance() >= 0.35f
				? EgoOrbitalPalette.RoseOrbit.WithAlpha(0.10f)
				: EgoColor.FromRgba(34, 22, 46, 132);
			EgoColor thoughtText = EgoOrbitalPalette.RoseOrbit.EnsureReadableOn(
				EgoOrbitalPalette.ObsidianTop.RelativeLuminance() >= 0.35f ? EgoOrbitalPalette.ObsidianTop : thoughtBg,
				minRatio: 4.5f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(r.X + 8f, r.Y, r.Width - 16f, r.Height),
				FillColor = thoughtBg,
				BorderColor = EgoOrbitalPalette.RoseOrbit.WithAlpha(0.36f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(8f),
			});
			var tSlice = ui.TextArena.Alloc(e.Text);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 20f, r.Y + 6f, contentW - 22f, r.Height - 10f), tSlice, 12.6f, thoughtText, bold: false, textOverflow: EgoTextOverflow.Wrap);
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
				: (isIncident ? EgoOrbitalPalette.ObsidianPill.WithAlpha(0.90f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.78f));
			EgoColor readableAccent = cardAccent.EnsureReadableOn(bgTop, 4.5f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = r,
				FillColor = bgTop,
				BorderColor = isLatest || isIncident ? cardAccent.WithAlpha(0.58f) : cardAccent.WithAlpha(0.28f),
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
				ui.DrawBuffer.AddText(new EgoRect(textX, r.Y + 7f, MathF.Max(80f, textW - 82f), 18f), ui.TextArena.Alloc(spk), 12.6f, readableAccent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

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

				ui.DrawBuffer.AddText(new EgoRect(textX + 76f, r.Y + 7f, MathF.Max(80f, textW - 76f), 18f), ui.TextArena.Alloc(spk), 12.6f, readableAccent, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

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

			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 6f, contentW - 110f, 18f), ui.TextArena.Alloc(spk), 12.4f, readableAccent, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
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

		if (hov && ui.TryConsumePointerRelease())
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
		bool compactSingleRow = dock.Height < 168f;
		IReadOnlyList<CommandCategorySnapshot> cats = snap.CommandCategories ?? [];
		int catCount = Math.Min(ExplorationEgoUiState.MaxCommandCategories, cats.Count);
		float tabRowH = compactSingleRow ? 30f : 36f;
		float gridTop = dock.Y;

		IReadOnlyList<CommandButtonSnapshot> activeList = snap.Commands;
		int activeCatIdx = 0;

		if (catCount > 0)
		{
			activeCatIdx = Math.Clamp(state.ActiveCommandCategoryIdx, 0, catCount - 1);
			activeList = cats[activeCatIdx].Commands;
		}

		int totalCount = Math.Min(ExplorationEgoUiState.MaxCommandsPerCategory, activeList.Count);
		int cols = dock.Width >= (compactSingleRow ? 680f : 780f) ? 5 : 3;
		int totalPages = compactSingleRow ? Math.Max(1, (totalCount + cols - 1) / cols) : 1;
		state.CompactCommandPage = compactSingleRow ? Math.Clamp(state.CompactCommandPage, 0, totalPages - 1) : 0;

		// Support smooth wheel flipping across pages in compact 1-row dock mode
		if (compactSingleRow && totalPages > 1 && !inputBlocked && ui.TryConsumeScrollWheel(dock, out EgoVec2 wheelDelta))
		{
			int dir = state.ConsumeDiscreteWheelPageStep(wheelDelta.Y);
			if (dir != 0)
				state.CompactCommandPage = (state.CompactCommandPage + dir + totalPages) % totalPages;
		}

		if (catCount > 0)
		{
			float tabFz = compactSingleRow ? 11.4f : 12.6f;
			float tabGap = compactSingleRow ? 5f : 8f;

			// Reserve right-side space for either compact pager [‹ 1/3 ›] OR desktop count badge [15 项分类行动]
			string countBadgeText = $"{totalCount} 项分类行动";
			float countBadgeW = MathF.Max(110f, MathF.Ceiling(ui.MeasureText(countBadgeText.AsSpan(), 11.2f, bold: false).X + 20f));
			float pagerClusterW = compactSingleRow && totalPages > 1 ? 118f : 0f;
			float rightReserve = compactSingleRow
				? (pagerClusterW > 0f ? pagerClusterW + 8f : 0f)
				: (dock.Width - countBadgeW - 16f >= catCount * 116f ? countBadgeW + 10f : 0f);

			float availTabsW = MathF.Max(220f, dock.Width - rightReserve);
			float maxSingleTabW = compactSingleRow ? 132f : 186f;
			float minSingleTabW = compactSingleRow ? 78f : 112f;
			float naturalTabW = 0f;
			for (int ci = 0; ci < catCount; ci++)
			{
				string sampleLbl = ci == activeCatIdx ? $"★ {cats[ci].Label}" : cats[ci].Label;
				float wNeed = ui.MeasureText(sampleLbl.AsSpan(), tabFz, bold: true).X + (compactSingleRow ? 22f : 42f);
				if (wNeed > naturalTabW) naturalTabW = wNeed;
			}
			float fitTabW = (availTabsW - tabGap * (catCount - 1)) / catCount;
			float tabW = Math.Clamp(MathF.Min(fitTabW, MathF.Max(naturalTabW, minSingleTabW)), 68f, MathF.Min(fitTabW, maxSingleTabW));

			float tx = dock.X;
			var input = ui.Input;
			float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
			for (int ci = 0; ci < catCount; ci++)
			{
				CommandCategorySnapshot cat = cats[ci];
				bool sel = ci == activeCatIdx;
				EgoColor accent = state.CategoryTabAccents[ci];
				var tr = new EgoRect(tx, dock.Y, tabW, tabRowH);
				bool hov = !inputBlocked && tr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(
					EgoId.Hash("cmd_cat_tab").Combine(ci),
					hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, ci, dt, forceSelectedSpin: sel);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, tr, compactSingleRow ? 10f : 12f,
					sel ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill,
					sel ? accent.WithAlpha(0.28f) : EgoOrbitalPalette.ObsidianBot,
					sel || hov ? accent : EgoOrbitalPalette.BorderDim,
					accent,
					borderWidth: sel ? 1.6f : 1.0f,
					frostStrength: 0f,
					hoverProgress: st.HoverProgress,
					pressProgress: st.PressProgress,
					rippleProgress: st.RippleProgress);

				ulong ic = state.CategoryTabIconIds[ci];
				float lx = tr.X + (compactSingleRow ? 7f : 11f);
				bool drawIcon = ic != 0UL && (!compactSingleRow || tr.Width >= 106f);
				if (drawIcon)
				{
					ui.DrawBuffer.AddImage(new EgoRect(lx, tr.Center.Y - 7.5f, 15f, 15f), ic, EgoColor.White, default, 0);
					lx += 20f;
				}
				string tabLabel = sel ? $"★ {cat.Label}" : cat.Label;
				float tabTextH = MathF.Max(tabFz + 2f, ui.MeasureText(tabLabel.AsSpan(), tabFz, bold: sel || hov).Y);
				ui.DrawBuffer.AddText(new EgoRect(lx, tr.Center.Y - tabTextH * 0.5f, MathF.Max(18f, tr.Right - lx - 6f), tabTextH + 2f), ui.TextArena.Alloc(tabLabel), tabFz, sel ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody, bold: sel || hov, textAlign: drawIcon ? EgoAlign.Start : EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				if (hov && ui.TryConsumePointerRelease())
				{
					if (state.ActiveCommandCategoryIdx != ci)
					{
						state.ActiveCommandCategoryIdx = ci;
						state.CompactCommandPage = 0;
					}
				}

				tx += tabW + tabGap;
			}

			if (compactSingleRow && totalPages > 1)
			{
				// Compact 1-row pager controls [◀] [1/3] [▶] using crisp vector chevrons so all 15 actions remain reachable with zero clipping!
				float px = dock.Right - pagerClusterW;
				if (DrawCompactPill(ui, state, EgoId.Hash("cmd_pg_prev"), new EgoRect(px, dock.Y + 1f, 34f, tabRowH - 2f), "", CyberIcons.PackTextureId(CyberIcon.ChevronLeft, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
					state.CompactCommandPage = (state.CompactCommandPage + totalPages - 1) % totalPages;

				var pgBadge = new EgoRect(px + 38f, dock.Y + 2f, 42f, tabRowH - 4f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = pgBadge,
					FillColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.86f),
					BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.60f),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(10f),
				});
				string pgTxt = $"{state.CompactCommandPage + 1}/{totalPages}";
				float pgH = MathF.Max(14f, ui.MeasureText(pgTxt.AsSpan(), 10.8f, bold: true, monospace: true).Y);
				ui.DrawBuffer.AddText(new EgoRect(pgBadge.X, pgBadge.Center.Y - pgH * 0.5f, pgBadge.Width, pgH + 2f), ui.TextArena.Alloc(pgTxt), 10.8f, EgoOrbitalPalette.ChampagneGold, bold: true, textAlign: EgoAlign.Center, monospace: true);

				if (DrawCompactPill(ui, state, EgoId.Hash("cmd_pg_next"), new EgoRect(px + 84f, dock.Y + 1f, 34f, tabRowH - 2f), "", CyberIcons.PackTextureId(CyberIcon.ChevronRight, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
					state.CompactCommandPage = (state.CompactCommandPage + 1) % totalPages;
			}
			else if (!compactSingleRow && dock.Right - tx - 4f >= countBadgeW)
			{
				var badgeR = new EgoRect(dock.Right - countBadgeW, dock.Y + 4f, countBadgeW, 28f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = badgeR,
					FillColor = EgoOrbitalPalette.ObsidianTop.WithAlpha(0.84f),
					BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
					BorderWidth = 0.9f,
					Radius = EgoCornerRadii.All(14f),
				});
				float cntH = MathF.Max(14f, ui.MeasureText(countBadgeText.AsSpan(), 11.2f, bold: false).Y);
				ui.DrawBuffer.AddText(new EgoRect(badgeR.X + 6f, badgeR.Center.Y - cntH * 0.5f, badgeR.Width - 12f, cntH + 2f), ui.TextArena.Alloc(countBadgeText), 11.2f, EgoOrbitalPalette.TextBody, bold: false, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1);
			}

			gridTop = dock.Y + tabRowH + (compactSingleRow ? 5f : 7f);
		}

		// 2. Crisp Theme-Synchronized Glass Backdrop Container for the Action Matrix
		float gridH = MathF.Max(compactSingleRow ? 50f : 104f, dock.Bottom - gridTop);
		var gridBgR = new EgoRect(dock.X - 6f, gridTop - 4f, dock.Width + 12f, gridH + 8f);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, gridBgR, 14f,
			EgoOrbitalPalette.ObsidianTop, EgoOrbitalPalette.ObsidianBot,
			EgoOrbitalPalette.BorderDim.WithAlpha(0.75f), EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1.0f, frostStrength: 0.10f);

		// 3. Action Matrix: 1-row × 5-col paged strip on compact viewports OR full 3-row × 5-col grid on desktop!
		int startIdx = compactSingleRow ? state.CompactCommandPage * cols : 0;
		int visibleCount = compactSingleRow
			? Math.Min(cols, Math.Max(0, totalCount - startIdx))
			: totalCount;
		int rows = compactSingleRow ? 1 : Math.Max(3, (totalCount + cols - 1) / cols);
		const float gapX = 7f;
		const float gapY = 6f;
		float btnW = (dock.Width - gapX * (cols - 1)) / cols;
		float btnH = (gridH - gapY * (rows - 1)) / rows;

		for (int vi = 0; vi < visibleCount; vi++)
		{
			int i = startIdx + vi;
			CommandButtonSnapshot cmd = activeList[i];
			int r = vi / cols;
			int c = vi % cols;
			var btnR = new EgoRect(dock.X + c * (btnW + gapX), gridTop + r * (btnH + gapY), btnW, btnH);

			ulong iconId = catCount > 0 ? state.CategoryCommandIconIds[activeCatIdx, i] : state.CommandIconIds[i];
			EgoColor accent = catCount > 0 ? state.CategoryCommandAccents[activeCatIdx, i] : state.CommandAccents[i];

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
		const float targetH = 196f;
		float mapH = Math.Clamp(area.Height * 0.27f, 166f, 198f);
		float dispH = MathF.Max(104f, area.Height - masterH - targetH - mapH - gap * 3f);

		var masterRect = new EgoRect(area.X, area.Y, area.Width, masterH);
		var targetRect = new EgoRect(area.X, masterRect.Bottom + gap, area.Width, targetH);
		var mapRect = new EgoRect(area.X, targetRect.Bottom + gap, area.Width, mapH);
		var dispRect = new EgoRect(area.X, mapRect.Bottom + gap, area.Width, dispH);

		RenderMasterStatusCard(ui, state, snap, masterRect, inputBlocked);
		RenderTargetProfileCard(ui, state, snap, targetRect, inputBlocked, in cb);
		RenderEra3x3TileMapCard(ui, state, snap, mapRect, inputBlocked, in cb);
		RenderStarlightDispatchesCard(ui, state, snap, dispRect, inputBlocked, in cb);
	}

	private static void RenderMasterStatusCard(EgoUi ui, ExplorationEgoUiState state, ExplorationUiSnapshot snap, EgoRect r, bool inputBlocked)
	{
		bool hov = !inputBlocked && r.Contains(ui.Input.PointerPos);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			hov ? EgoOrbitalPalette.ObsidianElevated : EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			hov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim,
			EgoOrbitalPalette.ElectricCyan, hov ? 1.3f : 1f, frostStrength: 0.10f);

		// Row 1: Player Identity + DP + Reputation + Clickable Hint (STRICTLY ZERO DUEL LP!)
		EgoColor dpCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
		EgoColor repCol = EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
		var mSlice = ui.TextArena.Alloc(state.MasterHeaderText);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 12f, r.Y + 8f, MathF.Max(90f, r.Width - 182f), 18f), mSlice, 12.6f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var dpSlice = ui.TextArena.Alloc(state.DpText);
		ui.DrawBuffer.AddText(new EgoRect(r.Right - 168f, r.Y + 8f, 92f, 18f), dpSlice, 12.6f, dpCol, bold: true, textAlign: EgoAlign.End, monospace: true);

		var repSlice = ui.TextArena.Alloc(state.RepText);
		ui.DrawBuffer.AddText(new EgoRect(r.Right - 72f, r.Y + 9f, 60f, 17f), repSlice, 10.6f, repCol, bold: false, textAlign: EgoAlign.End);

		// Row 2: Classic eraOCG2 Dual Vital Bars (体力 + 气力)
		float halfW = (r.Width - 36f) * 0.5f;
		float barY = r.Y + 34f;
		EgoColor stamCol = state.StaminaRatio > 0.35f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson;
		DrawEraStatBar(ui, new EgoRect(r.X + 12f, barY, halfW, 30f), "体力", state.StaminaText, state.StaminaRatio, stamCol, EgoOrbitalPalette.ElectricCyan);
		DrawEraStatBar(ui, new EgoRect(r.X + 24f + halfW, barY, halfW, 30f), "气力", state.SpiritText, state.SpiritRatio, EgoOrbitalPalette.SoftCyan, EgoColor.FromHex("#A78BFA"));

		if (hov && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.PlayerSheetOverlayOpen = true;
		}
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
		EgoColor readableAccent = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop,
			EgoOrbitalPalette.ObsidianBot,
			accent.WithAlpha(0.45f), accent, 1.1f, frostStrength: 0.12f);

		if (ft is null)
		{
			// Clean Location Info Card when room has no NPCs (ZERO weird empty portrait placeholder!)
			var hdr = ui.TextArena.Alloc($"地点情报 · {snap.DistrictName}");
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 12f, r.Width - 28f, 18f), hdr, 12.2f, EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f), bold: true);

			var nm = ui.TextArena.Alloc(snap.RoomName);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 34f, r.Width - 28f, 22f), nm, 15.6f, EgoOrbitalPalette.TextBright, bold: true);

			var ds = ui.TextArena.Alloc(snap.RoomDescription);
			ui.DrawBuffer.AddText(new EgoRect(r.X + 14f, r.Y + 62f, r.Width - 28f, 70f), ds, 11.4f, EgoOrbitalPalette.TextBody, bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 4);

			// Quick solo Era actions right inside card
			float btnW = (r.Width - 36f) * 0.5f;
			if (DrawCompactPill(ui, state, EgoId.Hash("solo_exp"), new EgoRect(r.X + 14f, r.Bottom - 38f, btnW, 28f), "搜寻探索", CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.ExecuteCommand(201);
			if (DrawCompactPill(ui, state, EgoId.Hash("solo_rst"), new EgoRect(r.Right - 14f - btnW, r.Bottom - 38f, btnW, 28f), "休整调牌", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked))
				cb.ExecuteCommand(202);
			return;
		}

		// Left Compact Portrait Slot (clickable -> opens full eraOCG2 Character Dossier!)
		ulong portraitTex = cb.ResolvePortraitTextureId(ft);
		bool hasSquarePortrait = portraitTex != 0UL;
		ulong cardTex = hasSquarePortrait ? portraitTex : cb.ResolveSignatureCardTextureId(ft);
		float portW = hasSquarePortrait ? 94f : 84f;
		float portH = hasSquarePortrait ? 94f : 120f;
		var portR = new EgoRect(r.X + 12f, r.Y + 12f, portW, portH);
		bool portHov = !inputBlocked && portR.Contains(ui.Input.PointerPos);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(portR.X - 2f, portR.Y - 2f, portR.Width + 4f, portR.Height + 4f),
			FillColor = EgoColor.FromRgba(8, 12, 24, 240),
			BorderColor = portHov ? EgoOrbitalPalette.ChampagneGold : accent.WithAlpha(0.85f),
			BorderWidth = portHov ? 1.8f : 1.4f,
			Radius = EgoCornerRadii.All(7f),
		});

		if (cardTex != 0UL)
		{
			ui.DrawBuffer.AddImage(portR, cardTex, EgoColor.White, EgoCornerRadii.All(5f), 0);
		}
		else
		{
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
			ui.DrawBuffer.AddText(new EgoRect(portR.X, portR.Center.Y - 18f, portR.Width, 34f), ms, 26f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);
		}

		// Companion status ribbon at bottom of portrait frame
		if (ft.IsFollowing)
		{
			EgoColor pCol = ft.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
			var rib = new EgoRect(portR.X, portR.Bottom - 19f, portR.Width, 19f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rib,
				FillColor = EgoColor.FromRgba(8, 14, 28, 224),
				Radius = new EgoCornerRadii(0f, 0f, 5f, 5f),
			});
			var rt = ui.TextArena.Alloc(ft.IsLeadPartner ? "★ 主搭档" : "同行中");
			ui.DrawBuffer.AddText(new EgoRect(rib.X, rib.Y + 2f, rib.Width, 14f), rt, 9.4f, pCol, bold: true, textAlign: EgoAlign.Center);
		}

		if (portHov && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.DossierSelectedNpcId = ft.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}

		// Right-side Structured eraOCG2 Target Stats
		float ix = portR.Right + 11f;
		float iw = MathF.Max(120f, r.Right - ix - 12f);

		var nameSlice = ui.TextArena.Alloc(ft.Name);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 10f, iw, 20f), nameSlice, 13.8f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		var metaSlice = ui.TextArena.Alloc(state.FocusedMetaText);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 30f, iw, 16f), metaSlice, 10.4f, readableAccent, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// eraOCG2 Classic Horizontal Favorability Bar & Mood Bar
		DrawEraStatBar(ui, new EgoRect(ix, r.Y + 49f, iw, 26f), "好感", state.FocusedFavorDetailText, ft.FavorabilityRatio, EgoOrbitalPalette.RoseOrbit, EgoOrbitalPalette.ChampagneGold);
		DrawEraStatBar(ui, new EgoRect(ix, r.Y + 79f, iw, 26f), "心情", state.FocusedMoodText, state.FocusedMoodRatio, EgoOrbitalPalette.EmeraldGlow, EgoOrbitalPalette.ElectricCyan);

		var deckSlice = ui.TextArena.Alloc(state.FocusedDeckText);
		ui.DrawBuffer.AddText(new EgoRect(ix, r.Y + 108f, iw, 16f), deckSlice, 10.4f, EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// Compact eraOCG2 4-Cell PARA Parameter Matrix Strip (决斗 / 信赖 / 默契 / 共鸣)
		float paraY = MathF.Max(portR.Bottom + 6f, r.Y + 130f);
		float paraW = (r.Width - 24f - 15f) / 4f;
		IReadOnlyList<NpcAbilityRatingSnapshot> abilities = ft.Abilities ?? [];
		int paraCount = Math.Min(4, abilities.Count);
		for (int pi = 0; pi < paraCount; pi++)
		{
			NpcAbilityRatingSnapshot ab = abilities[pi];
			var pr = new EgoRect(r.X + 12f + pi * (paraW + 5f), paraY, paraW, 24f);
			EgoColor gCol = EgoColor.FromHex(ab.RankColorHex, ab.RankLetter switch
			{
				"Ex" or "S" => EgoOrbitalPalette.ChampagneGold,
				"A" or "B" => EgoOrbitalPalette.RoseOrbit,
				"C" or "D" => EgoOrbitalPalette.ElectricCyan,
				_ => EgoOrbitalPalette.TextMuted,
			});
			EgoColor gText = gCol.EnsureReadableOn(EgoOrbitalPalette.CanvasVoid, 4.2f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = pr,
				FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.72f),
				BorderColor = gCol.WithAlpha(0.38f),
				BorderWidth = 0.8f,
				Radius = EgoCornerRadii.All(6f),
			});
			string shortAb = ab.Label.Length > 2 ? ab.Label[..2] : ab.Label;
			ui.DrawBuffer.AddText(new EgoRect(pr.X + 4f, pr.Y + 4f, pr.Width - 24f, 16f), ui.TextArena.Alloc(shortAb), 9.4f, EgoOrbitalPalette.TextMuted, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
			ui.DrawBuffer.AddText(new EgoRect(pr.Right - 22f, pr.Y + 4f, 18f, 16f), ui.TextArena.Alloc(ab.RankLetter), 10.2f, gText, bold: true, textAlign: EgoAlign.End, monospace: true);
		}

		// Bottom unified quick-action strip: [情报] + [邀请同行/暂别] (+ [主搭档])
		float actY = r.Bottom - 30f;
		float totalActW = r.Width - 24f;
		bool showLead = ft.IsFollowing && !ft.IsLeadPartner;
		float dosW = showLead ? 68f : 76f;
		if (DrawCompactPill(ui, state, EgoId.Hash("tgt_dossier"), new EgoRect(r.X + 12f, actY, dosW, 24f), "情报", CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, inputBlocked))
		{
			state.CloseAllOverlays();
			state.DossierSelectedNpcId = ft.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}

		float remW = totalActW - dosW - 6f;
		float compW = showLead ? (remW - 6f) * 0.5f : remW;
		if (DrawCompactPill(ui, state, EgoId.Hash("tgt_comp"), new EgoRect(r.X + 12f + dosW + 6f, actY, compW, 24f), ft.IsFollowing ? "暂别同行" : "邀请同行", CyberIcons.PackTextureId(CyberIcon.UserRound, ft.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow), ft.IsFollowing ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.EmeraldGlow, inputBlocked))
			cb.ToggleCompanion(ft.Id);

		if (showLead)
		{
			if (DrawCompactPill(ui, state, EgoId.Hash("tgt_lead"), new EgoRect(r.X + 12f + dosW + 12f + compW, actY, compW, 24f), "主搭档", CyberIcons.PackTextureId(CyberIcon.Star, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.SetLeadCompanion(ft.Id);
		}
	}

	private static void RenderEra3x3TileMapCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect r,
		bool inputBlocked,
		in Callbacks cb,
		bool showCollapseToggle = false)
	{
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 14f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(showCollapseToggle ? 0.86f : 1f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(showCollapseToggle ? 0.90f : 1f),
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.42f), EgoOrbitalPalette.ElectricCyan, 1.1f, frostStrength: 0.14f);

		// Header: District Accent Dot + Name + Compact [大区图] + Optional Integrated [▴] Collapse Toggle
		float hdrBtnH = showCollapseToggle ? 24f : 28f;
		float hdrBtnY = r.Y + 7f;
		float rx = r.Right - 8f;

		if (showCollapseToggle)
		{
			float colBtnW = hdrBtnH;
			rx -= colBtnW;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_map_col"), new EgoRect(rx, hdrBtnY, colBtnW, hdrBtnH), "", CyberIcons.PackTextureId(CyberIcon.ChevronUp, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.BorderDim, inputBlocked))
				state.MiniRadarCollapsed = true;
			rx -= 5f;
		}

		float transitBtnW = MathF.Min(r.Width * 0.42f, MeasureCompactPillWidth(ui, "大区图", hasIcon: true, hdrBtnH, minW: showCollapseToggle ? 70f : 82f));
		rx -= transitBtnW;
		if (DrawCompactPill(ui, state, EgoId.Hash("map_transit"), new EgoRect(rx, hdrBtnY, transitBtnW, hdrBtnH), "大区图", CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
		{
			state.CloseAllOverlays();
			state.TransitOverlayOpen = true;
		}

		// District accent pip + crisp title
		EgoColor distCol = EgoColor.FromHex(snap.DistrictAccentHex, EgoOrbitalPalette.ElectricCyan);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(r.X + 10f, hdrBtnY + hdrBtnH * 0.5f - 3.5f, 7f, 7f),
			FillColor = distCol,
			Radius = EgoCornerRadii.All(3.5f),
		});

		float hdrFz = showCollapseToggle ? 12.0f : 12.6f;
		float hdrH = MathF.Max(15f, ui.MeasureText(snap.DistrictName.AsSpan(), hdrFz, bold: true).Y);
		var hdrSlice = ui.TextArena.Alloc(snap.DistrictName);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 21f, hdrBtnY + (hdrBtnH - hdrH) * 0.5f, MathF.Max(46f, rx - r.X - 27f), hdrH + 2f),
			hdrSlice, hdrFz, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		// Unbounded Roguelike Orthogonal Tactical Room Minimap (generous 28px footer reserve -> ZERO edge crowding!)
		float gx = r.X + 8f;
		float gy = hdrBtnY + hdrBtnH + 6f;
		float gw = r.Width - 16f;
		float footerH = 26f;
		float gh = MathF.Max(68f, r.Bottom - gy - footerH - 4f);
		var graphBox = new EgoRect(gx, gy, gw, gh);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = graphBox,
			FillColor = EgoOrbitalPalette.CanvasVoid.WithAlpha(0.72f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.38f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(10f),
		});

		ExplorationRoguelikeMinimapHelper.RenderDistrictRoomGrid(
			ui, state, snap, graphBox, inputBlocked, compactSquareStyle: false, in cb, out string hoverFooter);

		// Clean Bottom Footer Strip with proper breathing room above rounded frame
		float fy = graphBox.Bottom + 4f;
		int roomCount = snap.MinimapCells.Count(static c => c.Exists);
		string countBadge = $"{roomCount}格";
		float countW = MathF.Max(34f, ui.MeasureText(countBadge.AsSpan(), 9.4f, bold: true, monospace: true).X + 12f);
		var countR = new EgoRect(r.Right - countW - 9f, fy + 2f, countW, 18f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = countR,
			FillColor = EgoOrbitalPalette.ObsidianPill.WithAlpha(0.85f),
			BorderColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.45f),
			BorderWidth = 0.8f,
			Radius = EgoCornerRadii.All(9f),
		});
		ui.DrawBuffer.AddText(new EgoRect(countR.X, countR.Y + 2f, countR.Width, 14f), ui.TextArena.Alloc(countBadge), 9.4f, EgoOrbitalPalette.TextMuted, bold: true, textAlign: EgoAlign.Center, monospace: true);

		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 10f, fy + 3f, MathF.Max(60f, countR.X - r.X - 16f), 16f),
			ui.TextArena.Alloc(hoverFooter), 10.2f,
			EgoOrbitalPalette.SoftCyan.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, 4.2f),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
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
			ui.DrawBuffer.AddText(new EgoRect(cr.X + 15f, cr.Y + 21f, cr.Width - 22f, 14f), sSlice, 9.6f, iCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f), bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && ui.TryConsumePointerRelease())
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

		// 0. Dedicated Clean Cinematic Visual Novel Theater Mode (when EraScript .erk VN Theater is active!)
		//    Hides exploration minimap / room plaque / lip bar / 15-button SLG deck so standing portrait,
		//    branching @CHOICE cards, and grounded bottom Galgame dialogue box compose cleanly with ZERO clutter!
		if (state.VnTheaterActive && !state.ShowBacklogHistory)
		{
			float vnBoxW = MathF.Min(1340f, area.Width - 48f);
			const float vnBoxH = 156f;
			var vnDialogRect = new EgoRect(area.X + (area.Width - vnBoxW) * 0.5f, area.Bottom - vnBoxH - 10f, vnBoxW, vnBoxH);

			if (state.VnDialogue.UiHidden)
			{
				var fullTheater = new EgoRect(area.X + 12f, area.Y + 4f, area.Width - 24f, area.Height - 24f);
				RenderGalgameTheaterPortraits(ui, state, snap, fullTheater, inputBlocked: true, in cb, showBondCardOverride: false);
				EgoDialogueBalloon.Render(ui, state.VnDialogue, vnDialogRect, new EgoRect(0f, 0f, ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y), inputBlocked: inputBlocked, baseZIndex: 10);
				return;
			}

			var vnStageRect = new EgoRect(area.X + 24f, area.Y + 6f, area.Width - 48f, MathF.Max(220f, vnDialogRect.Y - area.Y - 18f));
			bool hasActiveChoices = !state.IsNvlOverlayOpen && !state.VnDialogue.IsTyping && state.VnDialogue.CurrentLine is { Responses.Count: > 0 };

			if (hasActiveChoices && vnStageRect.Width >= 900f)
			{
				// Clean two-column VN composition: standing portrait clearly visible on LEFT, bold @CHOICE stack cleanly on RIGHT!
				float portraitColW = Math.Clamp(vnStageRect.Width * 0.34f, 300f, 440f);
				var portraitCol = new EgoRect(vnStageRect.X + 16f, vnStageRect.Y, portraitColW, vnStageRect.Height);
				var choiceCol = new EgoRect(portraitCol.Right + 24f, vnStageRect.Y, MathF.Max(460f, vnStageRect.Right - portraitCol.Right - 40f), vnStageRect.Height);
				RenderGalgameTheaterPortraits(ui, state, snap, portraitCol, inputBlocked: true, in cb, showBondCardOverride: false, singleFocusOnly: true);
				EgoDialogueResponsesMenu.Render(ui, state.VnDialogue, choiceCol, inputBlocked, baseZIndex: 180, showBackdropPlate: true);
			}
			else
			{
				RenderGalgameTheaterPortraits(ui, state, snap, vnStageRect, inputBlocked: true, in cb, showBondCardOverride: false, singleFocusOnly: true);
				if (hasActiveChoices)
					EgoDialogueResponsesMenu.Render(ui, state.VnDialogue, vnStageRect, inputBlocked, baseZIndex: 180, showBackdropPlate: true);
			}

			if (!state.IsNvlOverlayOpen)
				RenderGalgameDialogueBox(ui, state, snap, vnDialogRect, inputBlocked, in cb);
			return;
		}

		// 1. Modern Full-Canvas Gal × SLG Stage ($game-ui-ux):
		//    • Idle default: ONLY a single sleek 46px floating bottom capsule bar -> 82%+ viewport belongs to tall standing portraits!
		//    • On-demand dialogue: smoothly slides up ONLY after interactions (or clicking [对话]) & folds cleanly on click/Esc!
		//    • On-demand full categorized command drawer: opens upward when clicking [▴ 全部行动]!
		bool compactStage = area.Height < 520f;
		bool drawerOpen = state.ActionDockExpanded;
		bool rosterOpen = state.RoomRosterDrawerOpen && snap.PresentNpcs.Count > 0;
		bool dialogueVisible = state.GalDialogueProgress > 0.02f && !state.ShowBacklogHistory && !state.IsNvlOverlayOpen;
		bool stageBlocked = inputBlocked || drawerOpen || rosterOpen;

		float consoleW = MathF.Min(1280f, area.Width - (compactStage ? 10f : 28f));
		float consoleX = area.X + (area.Width - consoleW) * 0.5f;
		float slimDockH = compactStage ? 38f : 46f;
		float slimDockBottomPad = compactStage ? 4f : 8f;
		var slimDockRect = new EgoRect(consoleX, area.Bottom - slimDockH - slimDockBottomPad, consoleW, slimDockH);

		float dialogH = compactStage
			? (state.ShowBacklogHistory ? Math.Clamp(area.Height * 0.44f, 140f, 196f) : 96f)
			: (state.ShowBacklogHistory ? Math.Clamp(area.Height * 0.42f, 220f, 300f) : 116f);
		float dialogGap = compactStage ? 6f : 10f;
		float dialogSlideOffset = state.ShowBacklogHistory ? 0f : (1f - Math.Clamp(state.GalDialogueProgress, 0f, 1f)) * 22f;
		var dialogRect = new EgoRect(consoleX, slimDockRect.Y - dialogGap - dialogH + dialogSlideOffset, consoleW, dialogH);

		// Classic Galgame Hide-UI CG Viewing Mode (keeps full scenery + standing portraits unobstructed!)
		if (state.VnDialogue.UiHidden)
		{
			var fullTheater = new EgoRect(area.X + 12f, area.Y + 4f, area.Width - 24f, area.Height - 24f);
			RenderGalgameTheaterPortraits(ui, state, snap, fullTheater, inputBlocked: true, in cb, singleFocusOnly: false);
			EgoDialogueBalloon.Render(ui, state.VnDialogue, dialogRect, new EgoRect(0f, 0f, ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y), inputBlocked: inputBlocked, baseZIndex: 10);
			return;
		}

		// 2. Quiet Top-Right Collapsible Minimap & Single-Line Event Ribbon
		float stageTop = area.Y + (compactStage ? 2f : 6f);
		float sideW = compactStage ? 104f : Math.Clamp(area.Width * 0.180f, 242f, 278f);
		float sideX = area.Right - sideW;
		float sideY = stageTop;
		float maxSideBottom = (dialogueVisible ? dialogRect.Y : slimDockRect.Y) - (compactStage ? 6f : 10f);
		float nextSideY = sideY;
		float collapsedPillW = 0f;

		if (compactStage)
		{
			float mapBtnW = MeasureCompactPillWidth(ui, "地图", hasIcon: true, 28f, minW: 76f);
			collapsedPillW = mapBtnW;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_map_tog"), new EgoRect(area.Right - mapBtnW, sideY, mapBtnW, 28f), "地图", CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, stageBlocked))
			{
				state.CloseAllOverlays();
				state.TransitOverlayOpen = true;
			}
			nextSideY = sideY + 34f;
		}
		else if (state.MiniRadarCollapsed || (maxSideBottom - sideY < 156f))
		{
			// Ultra-sleek 30px single-row collapsed map capsule tucked tightly top-right
			int roomCount = snap.MinimapCells.Count(static c => c.Exists);
			string expLbl = $"{snap.RoomName} ({roomCount}格)";
			float transW = MeasureCompactPillWidth(ui, "大区图", hasIcon: true, 28f, minW: 72f);
			float expW = MathF.Min(210f, MeasureCompactPillWidth(ui, expLbl, hasIcon: true, 28f, minW: 112f));
			collapsedPillW = transW + 6f + expW;

			if (DrawCompactPill(ui, state, EgoId.Hash("gal_map_trans_c"), new EgoRect(area.Right - transW, sideY, transW, 28f), "大区图", CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, stageBlocked))
			{
				state.CloseAllOverlays();
				state.TransitOverlayOpen = true;
			}
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_map_exp"), new EgoRect(area.Right - collapsedPillW, sideY, expW, 28f), expLbl, CyberIcons.PackTextureId(CyberIcon.ChevronDown, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, stageBlocked))
			{
				state.MiniRadarCollapsed = false;
			}
			nextSideY = sideY + 34f;
		}
		else
		{
			float mapH = MathF.Min(176f, maxSideBottom - sideY);
			var miniMapR = new EgoRect(sideX, sideY, sideW, mapH);
			RenderEra3x3TileMapCard(ui, state, snap, miniMapR, stageBlocked, in cb, showCollapseToggle: true);
			nextSideY = miniMapR.Bottom + 6f;
		}

		// Sleek Single-Line Incident Alert Chips under minimap (only when incidents exist & space permits!)
		int incCount = compactStage ? 0 : Math.Min(2, snap.Incidents.Count);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		for (int i = 0; i < incCount; i++)
		{
			if (nextSideY + 32f > maxSideBottom)
				break;
			ExplorationIncidentSnapshot inc = snap.Incidents[i];
			EgoColor iCol = state.IncidentColors[i];
			float incW = state.MiniRadarCollapsed ? MathF.Max(sideW, MathF.Min(260f, collapsedPillW)) : sideW;
			var cr = new EgoRect(area.Right - incW, nextSideY, incW, 32f);
			bool hov = !stageBlocked && cr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
			state.Motion.Step(EgoId.Hash("gal_inc").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.88f),
				BorderColor = hov ? iCol : iCol.WithAlpha(0.50f),
				BorderWidth = 1.0f,
				Radius = EgoCornerRadii.All(9f),
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(cr.X + 5f, cr.Y + 6f, 3f, cr.Height - 12f),
				FillColor = iCol,
				Radius = EgoCornerRadii.All(1.5f),
			});
			ui.DrawBuffer.AddImage(
				new EgoRect(cr.X + 12f, cr.Center.Y - 6f, 12f, 12f),
				CyberIcons.PackTextureId(CyberIcon.Zap, iCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f)),
				EgoColor.White, default, 0);
			ui.DrawBuffer.AddText(
				new EgoRect(cr.X + 27f, cr.Center.Y - 7.5f, cr.Width - 34f, 16f),
				ui.TextArena.Alloc(inc.Title), 10.8f, EgoOrbitalPalette.TextBright, bold: true,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			if (hov && ui.TryConsumePointerRelease())
				state.OpenIncidentModal(inc);
			nextSideY += 36f;
		}

		// 3. Expansive Full-Height Standing Portrait Theater (reclaims ~190px vertical canvas — ZERO resize jitter when dialogue slides up!)
		float stageBottom = slimDockRect.Y - (compactStage ? 6f : 12f);
		float theaterH = MathF.Max(0f, stageBottom - stageTop);
		var theaterRect = new EgoRect(area.X + 16f, stageTop, MathF.Max(260f, area.Width - 32f), theaterH);
		float minimapGuardX = (!compactStage && !state.MiniRadarCollapsed) ? (sideX - 14f) : (area.Right - 16f);
		float minimapGuardBottomY = (!compactStage && !state.MiniRadarCollapsed) ? (nextSideY + 6f) : stageTop;
		float popoverBottomLimit = dialogueVisible ? (dialogRect.Y - 8f) : stageBottom;
		bool pointerInDialog = (dialogueVisible || state.ShowBacklogHistory) && dialogRect.Contains(ui.Input.PointerPos);

		if (!state.ShowBacklogHistory && theaterH >= 52f)
		{
			RenderGalgameTheaterPortraits(
				ui, state, snap, theaterRect, stageBlocked || pointerInDialog, in cb,
				minimapGuardX: minimapGuardX,
				minimapGuardBottomY: minimapGuardBottomY,
				popoverBottomLimit: popoverBottomLimit);
		}

		// 4. On-Demand Floating Dialogue Box or Scrollable Backlog Terminal (completely hidden when idle!)
		if (state.ShowBacklogHistory)
		{
			RenderEraStoryTerminal(ui, state, snap, dialogRect, stageBlocked, in cb);
		}
		else if (dialogueVisible)
		{
			RenderGalgameDialogueBox(ui, state, snap, dialogRect, stageBlocked, in cb);

			// Clean top-right [收起] pill (clicking finished dialogue box also folds cleanly via AdvanceRequested!)
			float foldW = MeasureCompactPillWidth(ui, "收起", hasIcon: true, 24f, minW: 58f);
			var foldR = new EgoRect(dialogRect.Right - foldW - 10f, dialogRect.Y - 28f, foldW, 24f);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_dlg_fold"), foldR, "收起", CyberIcons.PackTextureId(CyberIcon.ChevronDown, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, stageBlocked, zIndex: 24))
				state.GalDialogueVisible = false;
		}

		// Floating Galgame / Dialogue Manager Branching Choices over the Portrait Theater
		if (!state.ShowBacklogHistory && !state.IsNvlOverlayOpen && !drawerOpen && !rosterOpen)
			EgoDialogueResponsesMenu.Render(ui, state.VnDialogue, theaterRect, stageBlocked, baseZIndex: 180);

		// 5. Single Ultra-Sleek Floating Bottom Capsule Bar (Same-Room Characters + World Actions + Dialogue/Log)
		RenderGalSlimBottomDock(ui, state, snap, slimDockRect, area, inputBlocked || rosterOpen, in cb);

		// 6. On-Demand Full Categorized Action Drawer (pops cleanly upward when clicking [全部])
		if (drawerOpen)
		{
			var drawerAnchor = new EgoRect(consoleX, slimDockRect.Y - 8f - 84f, consoleW, 84f);
			RenderGalgameActionDock(ui, state, snap, drawerAnchor, area, inputBlocked || rosterOpen, in cb);
		}

		// 7. Expandable Same-Room Roster Popover (handles 10 ~ 128+ characters in one room cleanly!)
		if (rosterOpen)
			RenderRoomRosterDrawer(ui, state, snap, slimDockRect, area, inputBlocked, in cb);
	}

	private static void RenderGalSlimBottomDock(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect dock,
		EgoRect stageArea,
		bool inputBlocked,
		in Callbacks cb)
	{
		bool compact = stageArea.Height < 520f || dock.Width < 920f;
		const int z = 14;

		// Sleek Frosted Floating Capsule Surface
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dock, dock.Height * 0.5f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.88f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.94f),
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.36f),
			EgoOrbitalPalette.ChampagneGold,
			borderWidth: 1.05f, frostStrength: 0.16f, zIndex: z);

		float padX = compact ? 8f : 12f;
		float pillH = compact ? 28f : 32f;
		float pillY = dock.Center.Y - pillH * 0.5f;
		const float gap = 6f;

		// ── RIGHT WING: [对话] · [剧场] · [日志] · [👁] ──
		float rx = dock.Right - padX;

		float hideW = pillH;
		rx -= hideW;
		if (DrawCompactPill(ui, state, EgoId.Hash("gsd_hide"), new EgoRect(rx, pillY, hideW, pillH), "", CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
		{
			state.ActionDockExpanded = false;
			state.RoomRosterDrawerOpen = false;
			state.PortraitActionMenuNpcId = "";
			state.VnDialogue.UiHidden = true;
		}
		rx -= gap;

		string logLbl = state.ShowBacklogHistory ? "关日志" : "日志";
		float logW = MeasureCompactPillWidth(ui, logLbl, hasIcon: true, pillH, minW: compact ? 58f : 68f);
		rx -= logW;
		if (DrawCompactPill(ui, state, EgoId.Hash("gsd_log"), new EgoRect(rx, pillY, logW, pillH), logLbl, CyberIcons.PackTextureId(CyberIcon.BookOpen, state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBody), state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
		{
			state.ShowBacklogHistory = !state.ShowBacklogHistory;
			if (state.ShowBacklogHistory)
				state.PortraitActionMenuNpcId = "";
		}
		rx -= gap;

		if (!compact)
		{
			float vnW = MeasureCompactPillWidth(ui, "剧场", hasIcon: true, pillH, minW: 66f);
			rx -= vnW;
			if (DrawCompactPill(ui, state, EgoId.Hash("gsd_vn"), new EgoRect(rx, pillY, vnW, pillH), "剧场", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold.WithAlpha(0.70f), inputBlocked, zIndex: z + 2))
			{
				state.PortraitActionMenuNpcId = "";
				cb.ToggleVnTheater();
			}
			rx -= gap;
		}

		bool dlgActive = state.GalDialogueVisible && !state.ShowBacklogHistory;
		string dlgLbl = dlgActive ? "收起对话" : "对话";
		float dlgW = MeasureCompactPillWidth(ui, dlgLbl, hasIcon: true, pillH, minW: compact ? 58f : 68f);
		rx -= dlgW;
		if (DrawCompactPill(ui, state, EgoId.Hash("gsd_dlg"), new EgoRect(rx, pillY, dlgW, pillH), dlgLbl, CyberIcons.PackTextureId(CyberIcon.ScrollText, dlgActive ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.SoftCyan), dlgActive ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
		{
			state.ShowBacklogHistory = false;
			state.GalDialogueVisible = !state.GalDialogueVisible;
		}
		rx -= (gap + 4f);

		// Subtle vertical divider before right wing
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(rx, dock.Y + 10f, 1f, dock.Height - 20f), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.42f), ZIndex = z + 1 });
		rx -= (gap + 4f);

		// ── LEFT WING: [同室 N] + Compact Same-Room Avatar Switcher Chips ──
		float lx = dock.X + padX;
		int totalNpcs = snap.PresentNpcs.Count;
		if (totalNpcs > 0)
		{
			string rosterLbl = snap.PartyCount > 0 ? $"同室 {totalNpcs} · 队 {snap.PartyCount}" : $"同室 {totalNpcs}";
			CyberIcon rosterIc = state.RoomRosterDrawerOpen ? CyberIcon.ChevronDown : CyberIcon.Users;
			float rosterW = MeasureCompactPillWidth(ui, rosterLbl, hasIcon: true, pillH, minW: 78f);
			if (DrawCompactPill(ui, state, EgoId.Hash("gsd_roster"), new EgoRect(lx, pillY, rosterW, pillH), rosterLbl, CyberIcons.PackTextureId(rosterIc, state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.SoftCyan), state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
			{
				state.ActionDockExpanded = false;
				state.PortraitActionMenuNpcId = "";
				state.RoomRosterDrawerOpen = !state.RoomRosterDrawerOpen;
				state.RoomRosterDrawerScroll = 0f;
			}
			lx += rosterW + gap;

			// Show up to 3 compact avatar chips when width allows (click focuses NPC & opens their Gal/SLG popover!)
			float maxNpcBudget = MathF.Min(compact ? 110f : 310f, (rx - lx) * 0.40f);
			float usedNpcW = 0f;
			float avSz = MathF.Max(18f, pillH - 8f);
			int maxChips = compact ? 2 : 4;
			for (int i = 0; i < Math.Min(totalNpcs, maxChips); i++)
			{
				TargetNpcSnapshot npc = snap.PresentNpcs[i];
				bool isSel = npc.IsSelected;
				float chipW = MathF.Min(108f, MeasureAvatarChipWidth(ui, npc.ShortName, 11.0f, avSz, denseCrowd: false, selected: isSel));
				if (usedNpcW + chipW > maxNpcBudget)
					break;

				var cr = new EgoRect(lx, pillY, chipW, pillH);
				EgoColor ac = i < state.PresentNpcColors.Length ? state.PresentNpcColors[i] : EgoOrbitalPalette.ElectricCyan;
				bool hov = !inputBlocked && cr.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cr,
					FillColor = (isSel ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill)).WithAlpha(0.92f),
					BorderColor = isSel || hov ? ac : ac.WithAlpha(0.38f),
					BorderWidth = isSel ? 1.35f : 0.9f,
					Radius = EgoCornerRadii.All(pillH * 0.5f),
					ZIndex = z + 1,
				});

				ulong avTex = cb.ResolveAvatarTextureId(npc.Id);
				var avR = new EgoRect(cr.X + 4f, cr.Center.Y - avSz * 0.5f, avSz, avSz);
				if (avTex != 0UL)
					ui.DrawBuffer.AddImage(avR, avTex, EgoColor.White, EgoCornerRadii.All(avSz * 0.5f), z + 2);
				else
					ui.DrawBuffer.AddText(avR, ui.TextArena.Alloc(npc.Monogram), 10.5f, ac, bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

				ui.DrawBuffer.AddText(
					new EgoRect(avR.Right + 5f, cr.Center.Y - 7f, MathF.Max(22f, cr.Right - avR.Right - 10f), 15f),
					ui.TextArena.Alloc(npc.ShortName), 11.0f, isSel ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody,
					bold: isSel, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

				if (hov && ui.TryConsumePointerRelease())
				{
					state.ActionDockExpanded = false;
					state.RoomRosterDrawerOpen = false;
					if (!isSel)
					{
						cb.SelectTarget(npc.Id);
						state.PortraitActionMenuNpcId = npc.Id;
					}
					else
					{
						state.PortraitActionMenuNpcId = string.Equals(state.PortraitActionMenuNpcId, npc.Id, StringComparison.Ordinal) ? "" : npc.Id;
					}
				}

				lx += chipW + 5f;
				usedNpcW += chipW + 5f;
			}

			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(lx + 2f, dock.Y + 10f, 1f, dock.Height - 20f), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.42f), ZIndex = z + 1 });
			lx += 10f;
		}

		// ── CENTER WING: Non-Redundant World Quick-Actions + [▴ 全部行动] Drawer Trigger ──
		// (Character-specific interactions live right on the clicked standing portrait popover!)
		string allLbl = state.ActionDockExpanded ? "收起菜单" : "全部行动";
		CyberIcon allIc = state.ActionDockExpanded ? CyberIcon.ChevronDown : CyberIcon.LayoutGrid;
		float allW = MeasureCompactPillWidth(ui, allLbl, hasIcon: true, pillH, minW: compact ? 74f : 86f);
		float centerAvailW = MathF.Max(0f, rx - lx);

		(int Code, string Label, CyberIcon Icon, EgoColor Accent)[] worldQuick =
		[
			(201, "探索", CyberIcon.Search, EgoOrbitalPalette.ElectricCyan),
			(202, "休整", CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow),
			(300, "卡组", CyberIcon.Layers, EgoOrbitalPalette.SoftCyan),
			(500, "迷宫塔", CyberIcon.Swords, EgoOrbitalPalette.RoseOrbit),
			(450, "卡灵", CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold),
			(204, "就寝", CyberIcon.Home, EgoOrbitalPalette.RoseOrbit),
		];

		// Measure how many world quick pills fit comfortably alongside [全部行动], then center the whole strip!
		int fitCount = 0;
		float quickTotalW = allW;
		Span<float> quickWidths = stackalloc float[worldQuick.Length];
		for (int i = 0; i < worldQuick.Length; i++)
		{
			float qw = MeasureCompactPillWidth(ui, worldQuick[i].Label, hasIcon: true, pillH, minW: 64f);
			quickWidths[i] = qw;
			if (quickTotalW + qw + gap <= centerAvailW)
			{
				quickTotalW += qw + gap;
				fitCount++;
			}
			else
			{
				break;
			}
		}

		float cx = lx + MathF.Max(0f, (centerAvailW - quickTotalW) * 0.5f);
		for (int i = 0; i < fitCount; i++)
		{
			var (code, label, icon, accent) = worldQuick[i];
			float qw = quickWidths[i];
			if (DrawCompactPill(ui, state, EgoId.Hash("gsd_q").Combine(code), new EgoRect(cx, pillY, qw, pillH), label, CyberIcons.PackTextureId(icon, accent), accent.WithAlpha(0.62f), inputBlocked, zIndex: z + 2))
			{
				state.ActionDockExpanded = false;
				state.PortraitActionMenuNpcId = "";
				cb.ExecuteCommand(code);
			}
			cx += qw + gap;
		}

		if (centerAvailW >= allW)
		{
			EgoColor allAcc = state.ActionDockExpanded ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan;
			if (DrawCompactPill(ui, state, EgoId.Hash("gsd_all"), new EgoRect(cx, pillY, allW, pillH), allLbl, CyberIcons.PackTextureId(allIc, allAcc), allAcc, inputBlocked, zIndex: z + 2))
			{
				state.RoomRosterDrawerOpen = false;
				state.PortraitActionMenuNpcId = "";
				state.ActionDockExpanded = !state.ActionDockExpanded;
			}
		}
	}

	private static void RenderGalgameTheaterPortraits(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect theater,
		bool inputBlocked,
		in Callbacks cb,
		bool? showBondCardOverride = null,
		bool singleFocusOnly = false,
		float minimapGuardX = float.MaxValue,
		float minimapGuardBottomY = 0f,
		float popoverBottomLimit = float.MaxValue)
	{
		_ = showBondCardOverride;
		TargetNpcSnapshot? ft = snap.FocusedTarget;
		int total = snap.PresentNpcs.Count;
		if (ft is null || total == 0)
		{
			if (state.VnTheaterActive)
				return;
			const float bw = 124f;
			float py = theater.Bottom - 36f;
			float startX = theater.Center.X - (bw * 3f + 20f) * 0.5f;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_exp"), new EgoRect(startX, py, bw, 32f), "搜寻探索", CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.ExecuteCommand(201);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_rst"), new EgoRect(startX + bw + 10f, py, bw, 32f), "休整调牌", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked))
				cb.ExecuteCommand(202);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_sp"), new EgoRect(startX + (bw + 10f) * 2f, py, bw, 32f), "召唤卡灵", CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
				cb.ExecuteCommand(451);
			return;
		}

		PortraitVisualInfo focusInfo = cb.ResolvePortraitInfo(ft);

		// Compact Mobile-Landscape Horizontal Character Strip when vertical stage height is tight (< 156px)
		if (theater.Height < 156f && !singleFocusOnly)
		{
			RenderCompactHorizontalFocusCard(ui, state, ft, in focusInfo, theater, inputBlocked, in cb);
			return;
		}

		bool showInlineQuickRow = !singleFocusOnly && !state.VnTheaterActive && !state.VnDialogue.UiHidden;
		// Expansive full-height standing portrait framing (grows cleanly up to 596px tall now that idle dialogue/dock are tucked away!)
		float maxCardH = singleFocusOnly ? 560f : MathF.Min(596f, theater.Height - 10f);
		float focusH = focusInfo.IsTallStanding
			? MathF.Max(180f, maxCardH)
			: MathF.Min(MathF.Max(180f, theater.Height - 16f), singleFocusOnly ? 440f : 430f);
		float clampedAspect = focusInfo.IsTallStanding
			? Math.Clamp(focusInfo.Aspect, 0.54f, 0.74f)
			: 0.90f;
		float minCardW = showInlineQuickRow ? 236f : 164f;
		float focusW = MathF.Max(MathF.Round(focusH * clampedAspect), minCardW);
		float focusBottomY = theater.Bottom;

		// True visual center of the viewport (only shifts slightly left on very narrow screens to stay clear of top-right minimap)
		float focusX = theater.Center.X - focusW * 0.5f;
		if (focusX + focusW > minimapGuardX)
			focusX = MathF.Max(theater.X + 8f, minimapGuardX - focusW);

		var focusCard = new EgoRect(focusX, MathF.Max(theater.Y, focusBottomY - focusH), focusW, focusH);

		// Determine if Gal/SLG character interaction popover is currently visible for the focused character
		bool popoverVisible = showInlineQuickRow &&
			!string.IsNullOrEmpty(state.PortraitActionMenuNpcId) &&
			string.Equals(state.PortraitActionMenuNpcId, ft.Id, StringComparison.Ordinal) &&
			state.PortraitActionMenuProgress > 0.02f;

		// Compute popover geometry upfront (respecting dialogue box bottom limit if dialogue is also open!)
		EgoRect popoverRect = default;
		bool popoverOnRight = true;
		if (popoverVisible)
		{
			var popBounds = new EgoRect(theater.X, theater.Y, theater.Width, MathF.Max(220f, MathF.Min(theater.Bottom, popoverBottomLimit) - theater.Y));
			popoverRect = ComputeGalPortraitPopoverRect(focusCard, popBounds, in focusInfo, minimapGuardX, minimapGuardBottomY, out popoverOnRight);
		}
		bool pointerInPopover = popoverVisible && popoverRect.Contains(ui.Input.PointerPos);
		bool wingBlocked = inputBlocked || pointerInPopover;

		// Resolve cyclic neighbors around the focused character so 10 ~ 100+ person rooms rotate smoothly!
		int focusIdx = 0;
		for (int i = 0; i < total; i++)
		{
			if (string.Equals(snap.PresentNpcs[i].Id, ft.Id, StringComparison.Ordinal))
			{
				focusIdx = i;
				break;
			}
		}

		TargetNpcSnapshot? nearLeft = (!singleFocusOnly && total >= 2) ? snap.PresentNpcs[(focusIdx - 1 + total) % total] : null;
		TargetNpcSnapshot? nearRight = (!singleFocusOnly && total >= 3) ? snap.PresentNpcs[(focusIdx + 1) % total] : null;
		TargetNpcSnapshot? farLeft = (!singleFocusOnly && total >= 4) ? snap.PresentNpcs[(focusIdx - 2 + total) % total] : null;
		TargetNpcSnapshot? farRight = (!singleFocusOnly && total >= 5) ? snap.PresentNpcs[(focusIdx + 2) % total] : null;

		float nearH = MathF.Floor(focusH * 0.74f);
		float farH = MathF.Floor(focusH * 0.58f);
		float nearRightLimit = (focusBottomY - nearH >= minimapGuardBottomY) ? theater.Right : MathF.Min(theater.Right, minimapGuardX);
		float farRightLimit = (focusBottomY - farH >= minimapGuardBottomY) ? theater.Right : MathF.Min(theater.Right, minimapGuardX);
		const float wingGap = 34f; // Dedicated clean corridor for ‹ / › arrows so they NEVER slice across portraits!

		EgoRect nearLeftRect = default;
		EgoRect nearRightRect = default;
		if (nearLeft is not null)
		{
			PortraitVisualInfo info = cb.ResolvePortraitInfo(nearLeft);
			float w = MathF.Max(126f, MathF.Round(nearH * (info.IsTallStanding ? Math.Clamp(info.Aspect, 0.54f, 0.74f) : 0.90f)));
			if (focusCard.X - w - wingGap >= theater.X)
				nearLeftRect = new EgoRect(focusCard.X - w - wingGap, focusBottomY - nearH, w, nearH);
		}
		if (nearRight is not null)
		{
			PortraitVisualInfo info = cb.ResolvePortraitInfo(nearRight);
			float w = MathF.Max(126f, MathF.Round(nearH * (info.IsTallStanding ? Math.Clamp(info.Aspect, 0.54f, 0.74f) : 0.90f)));
			if (focusCard.Right + wingGap + w <= nearRightLimit)
				nearRightRect = new EgoRect(focusCard.Right + wingGap, focusBottomY - nearH, w, nearH);
		}

		// Painter's Order Pass 1: Recessed Far Wings (visible on 4+ / 5+ bustling rooms for lively depth without clutter!)
		if (farLeft is not null && !nearLeftRect.IsEmpty)
		{
			PortraitVisualInfo flInfo = cb.ResolvePortraitInfo(farLeft);
			float flW = MathF.Max(104f, MathF.Round(farH * (flInfo.IsTallStanding ? Math.Clamp(flInfo.Aspect, 0.54f, 0.74f) : 0.90f)));
			float flX = nearLeftRect.X - flW + 16f;
			if (flX >= theater.X + 4f)
			{
				var flR = new EgoRect(flX, focusBottomY - farH, flW, farH);
				DrawGalgamePortraitCard(ui, state, farLeft, in flInfo, flR, isFocused: false, showQuickRow: false, baseAlpha: 0.62f, wingBlocked, in cb);
			}
		}
		if (farRight is not null && !nearRightRect.IsEmpty)
		{
			PortraitVisualInfo frInfo = cb.ResolvePortraitInfo(farRight);
			float frW = MathF.Max(104f, MathF.Round(farH * (frInfo.IsTallStanding ? Math.Clamp(frInfo.Aspect, 0.54f, 0.74f) : 0.90f)));
			float frX = nearRightRect.Right - 16f;
			if (frX + frW <= farRightLimit - 4f)
			{
				var frR = new EgoRect(frX, focusBottomY - farH, frW, farH);
				DrawGalgamePortraitCard(ui, state, farRight, in frInfo, frR, isFocused: false, showQuickRow: false, baseAlpha: 0.62f, wingBlocked, in cb);
			}
		}

		// Painter's Order Pass 2: Near Left & Near Right Clickable Wings
		if (nearLeft is not null && !nearLeftRect.IsEmpty)
		{
			PortraitVisualInfo lwInfo = cb.ResolvePortraitInfo(nearLeft);
			DrawGalgamePortraitCard(ui, state, nearLeft, in lwInfo, nearLeftRect, isFocused: false, showQuickRow: false, baseAlpha: 0.85f, wingBlocked, in cb);
		}
		if (nearRight is not null && !nearRightRect.IsEmpty)
		{
			PortraitVisualInfo rwInfo = cb.ResolvePortraitInfo(nearRight);
			DrawGalgamePortraitCard(ui, state, nearRight, in rwInfo, nearRightRect, isFocused: false, showQuickRow: false, baseAlpha: 0.85f, wingBlocked, in cb);
		}

		// Painter's Order Pass 3: Center Focused Frameless Standing Portrait (clean artwork, click pops Gal/SLG menu!)
		DrawGalgamePortraitCard(ui, state, ft, in focusInfo, focusCard, isFocused: true, showQuickRow: showInlineQuickRow, baseAlpha: state.FocusTransitionAlpha, wingBlocked, in cb);

		// Clean Stage Carousel Arrows (‹ / ›) tucked neatly in the 34px outer corridor (ZERO overlap on portrait artwork!)
		if (showInlineQuickRow && total >= 2)
		{
			const float arrowSz = 26f;
			float arrowY = focusCard.Y + focusCard.Height * 0.46f - arrowSz * 0.5f;
			var prevR = new EgoRect(focusCard.X - arrowSz - 4f, arrowY, arrowSz, arrowSz);
			var nextR = new EgoRect(focusCard.Right + 4f, arrowY, arrowSz, arrowSz);

			if (!pointerInPopover || !prevR.Contains(ui.Input.PointerPos))
			{
				if (DrawStageCarouselArrow(ui, prevR, CyberIcon.ChevronLeft, wingBlocked))
				{
					string nextId = snap.PresentNpcs[(focusIdx - 1 + total) % total].Id;
					cb.SelectTarget(nextId);
					if (!string.IsNullOrEmpty(state.PortraitActionMenuNpcId))
						state.PortraitActionMenuNpcId = nextId;
				}
			}
			if (!pointerInPopover || !nextR.Contains(ui.Input.PointerPos))
			{
				if (DrawStageCarouselArrow(ui, nextR, CyberIcon.ChevronRight, wingBlocked))
				{
					string nextId = snap.PresentNpcs[(focusIdx + 1) % total].Id;
					cb.SelectTarget(nextId);
					if (!string.IsNullOrEmpty(state.PortraitActionMenuNpcId))
						state.PortraitActionMenuNpcId = nextId;
				}
			}

			if (total >= 4)
			{
				string idxTxt = $"{focusIdx + 1} / {total}";
				float pillW = MathF.Max(52f, ui.MeasureText(idxTxt.AsSpan(), 9.8f, bold: true, monospace: true).X + 18f);
				var idxR = new EgoRect(focusCard.Center.X - pillW * 0.5f, MathF.Max(theater.Y + 2f, focusCard.Y - 12f), pillW, 20f);
				bool idxHov = !wingBlocked && idxR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = idxR,
					FillColor = idxHov ? EgoOrbitalPalette.ObsidianSelected : EgoColor.FromRgba(8, 14, 28, 224),
					BorderColor = (idxHov ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan).WithAlpha(0.76f),
					BorderWidth = 1f,
					Radius = EgoCornerRadii.All(10f),
					ZIndex = 4,
				});
				ui.DrawBuffer.AddText(new EgoRect(idxR.X, idxR.Y + 3f, idxR.Width, 14f), ui.TextArena.Alloc(idxTxt), 9.8f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: 5);
				if (idxHov && ui.TryConsumePointerRelease())
				{
					state.ActionDockExpanded = false;
					state.PortraitActionMenuNpcId = "";
					state.RoomRosterDrawerOpen = !state.RoomRosterDrawerOpen;
				}
			}
		}

		// Painter's Order Pass 4: Floating Gal/SLG Character Interaction Popover anchored beside the clicked portrait!
		if (popoverVisible)
			RenderGalPortraitActionPopover(ui, state, ft, in focusInfo, focusCard, popoverRect, popoverOnRight, inputBlocked, in cb);
	}

	private static bool DrawStageCarouselArrow(EgoUi ui, EgoRect rect, CyberIcon icon, bool inputBlocked)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov ? EgoOrbitalPalette.ObsidianSelected : EgoColor.FromRgba(10, 16, 30, 198),
			BorderColor = hov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim.WithAlpha(0.75f),
			BorderWidth = hov ? 1.3f : 1f,
			Radius = EgoCornerRadii.All(rect.Width * 0.5f),
			ZIndex = 4,
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.Center.X - 7f, rect.Center.Y - 7f, 14f, 14f),
			CyberIcons.PackTextureId(icon, hov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBright),
			EgoColor.White, default, 5);
		return hov && ui.TryConsumePointerRelease();
	}

	private static void RenderCompactHorizontalFocusCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot ft,
		in PortraitVisualInfo info,
		EgoRect theater,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor accent = EgoColor.FromHex(ft.AccentHex, EgoOrbitalPalette.ElectricCyan);
		float cardH = Math.Clamp(theater.Height - 4f, 64f, 92f);
		float cardW = MathF.Min(500f, theater.Width - 12f);
		var card = new EgoRect(theater.X + (theater.Width - cardW) * 0.5f, theater.Center.Y - cardH * 0.5f, cardW, cardH);

		bool cardHov = !inputBlocked && card.Contains(ui.Input.PointerPos);
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, card, 13f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.88f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.92f),
			cardHov ? accent : accent.WithAlpha(0.55f),
			accent, borderWidth: 1.2f, frostStrength: 0.12f);

		float avSz = cardH - 12f;
		var avR = new EgoRect(card.X + 7f, card.Y + 6f, avSz, avSz);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = avR,
			FillColor = EgoColor.FromRgba(10, 16, 30, 236),
			BorderColor = accent.WithAlpha(0.65f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(9f),
		});
		if (info.TextureId != 0UL)
			DrawAspectFittedPortrait(ui, new EgoRect(avR.X + 1.5f, avR.Y + 1.5f, avR.Width - 3f, avR.Height - 3f), info.TextureId, info.Aspect, EgoColor.White, radius: 8f);
		else
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 14f, avR.Width, 28f), ui.TextArena.Alloc(ft.Monogram), 24f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);

		string compLbl = ft.IsFollowing ? "暂别" : "同行";
		float compW = MeasureCompactPillWidth(ui, compLbl, hasIcon: true, 30f, minW: 72f);
		var compR = new EgoRect(card.Right - compW - 10f, card.Center.Y - 15f, compW, 30f);
		bool compClicked = DrawCompactPill(ui, state, EgoId.Hash("gb_comp_m"), compR, compLbl, CyberIcons.PackTextureId(CyberIcon.UserRound, ft.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow), ft.IsFollowing ? EgoOrbitalPalette.BorderDim : EgoOrbitalPalette.EmeraldGlow, inputBlocked);
		if (compClicked)
			cb.ToggleCompanion(ft.Id);

		float tx = avR.Right + 10f;
		float tw = MathF.Max(90f, compR.X - tx - 10f);
		float nameH = MathF.Max(16f, ui.MeasureText(ft.Name.AsSpan(), 13.0f, bold: true).Y);
		ui.DrawBuffer.AddText(new EgoRect(tx, card.Y + 8f, tw, nameH + 2f), ui.TextArena.Alloc(ft.Name), 13.0f, EgoOrbitalPalette.TextBright, bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		EgoColor readableSub = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianBot, minRatio: 4.5f);
		string metaStr = $"{ft.Title} · 好感 {ft.FavorabilityPercent}% ({ft.FavorRank})";
		float metaH = MathF.Max(14f, ui.MeasureText(metaStr.AsSpan(), 10.4f, bold: false).Y);
		ui.DrawBuffer.AddText(new EgoRect(tx, card.Y + 10f + nameH, tw, metaH + 2f), ui.TextArena.Alloc(metaStr), 10.4f, readableSub, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		if (cardH >= 74f)
		{
			string deckMood = $"{state.FocusedDeckText} · 心情 {state.FocusedMoodText}";
			float dmH = MathF.Max(13f, ui.MeasureText(deckMood.AsSpan(), 9.8f, bold: false).Y);
			ui.DrawBuffer.AddText(new EgoRect(tx, MathF.Min(card.Bottom - dmH - 5f, card.Y + 12f + nameH + metaH), tw, dmH + 2f), ui.TextArena.Alloc(deckMood), 9.8f, EgoOrbitalPalette.TextMuted, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		}

		if (cardHov && !compClicked && !compR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.DossierSelectedNpcId = ft.Id;
			state.DossierActiveTab = 0;
			state.CharInfoOverlayOpen = true;
		}
	}

	private static void DrawGalgamePortraitCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		in PortraitVisualInfo info,
		EgoRect card,
		bool isFocused,
		bool showQuickRow,
		float baseAlpha,
		bool inputBlocked,
		in Callbacks cb)
	{
		EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool menuActiveForNpc = isFocused &&
			!string.IsNullOrEmpty(state.PortraitActionMenuNpcId) &&
			string.Equals(state.PortraitActionMenuNpcId, npc.Id, StringComparison.Ordinal);
		bool hov = !inputBlocked && card.Contains(input.PointerPos);
		ref EgoOrbitalElemState st = ref state.Motion.Step(
			EgoId.Hash("gal_port").Combine(npc.Id),
			hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, 0, dt, forceSelectedSpin: isFocused || menuActiveForNpc);

		float alpha = isFocused ? baseAlpha : (hov ? MathF.Min(0.98f, baseAlpha + 0.14f) : baseAlpha);

		// Frameless Edge-to-Edge Standing Portrait Base (clean unobstructed character art!)
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = card,
			FillColor = EgoColor.FromRgba(8, 13, 24, 232).WithAlpha(alpha),
			Radius = EgoCornerRadii.All(14f),
		});

		var artR = new EgoRect(card.X + 1.5f, card.Y + 1.5f, card.Width - 3f, card.Height - 3f);
		ulong portraitTex = info.TextureId;
		if (portraitTex != 0UL)
		{
			EgoColor imgTint = isFocused
				? EgoColor.White.WithAlpha(alpha)
				: EgoColor.FromFloats(0.84f, 0.88f, 0.96f, alpha);
			DrawAspectFittedPortrait(ui, artR, portraitTex, info.Aspect, imgTint, radius: 13f);
		}
		else
		{
			ui.DrawBuffer.AddText(new EgoRect(artR.X, artR.Center.Y - 26f, artR.Width, 44f), ui.TextArena.Alloc(npc.Monogram), isFocused ? 46f : 32f, EgoOrbitalPalette.TextBright.WithAlpha(alpha), bold: true, textAlign: EgoAlign.Center);
		}

		// Soft Bottom Atmospheric Vignette Gradient (clean nameplate + bond badge ONLY — ZERO buttons glued over art!)
		float gradH = (isFocused && showQuickRow) ? MathF.Min(card.Height * 0.28f, 76f) : MathF.Min(card.Height * 0.30f, 58f);
		var gradR = new EgoRect(artR.X, artR.Bottom - gradH, artR.Width, gradH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = gradR,
			FillColor = EgoColor.FromRgba(6, 10, 20, 0),
			GradientEndColor = EgoColor.FromRgba(6, 10, 20, 236).WithAlpha(alpha),
			GradientAngleDeg = 90f,
			Radius = new EgoCornerRadii(0f, 0f, 13f, 13f),
		});

		// Crisp Rim Highlight (gold/cyan glow when Gal/SLG interaction popover is open for this character)
		EgoColor rimCol = menuActiveForNpc
			? EgoOrbitalPalette.ChampagneGold
			: (isFocused || hov ? accent.WithAlpha(0.86f) : accent.WithAlpha(0.36f));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = card,
			FillColor = EgoColor.Transparent,
			BorderColor = rimCol.WithAlpha(alpha),
			BorderWidth = menuActiveForNpc ? 2.1f : (isFocused ? 1.6f : (hov ? 1.3f : 1.0f)),
			Radius = EgoCornerRadii.All(14f),
		});

		// Top-Right Companion Status Ribbon (only when following)
		if (npc.IsFollowing && card.Width >= 116f)
		{
			EgoColor pCol = npc.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
			EgoColor badgeBgDark = EgoColor.FromRgba(8, 14, 28, 212);
			EgoColor pTextCol = pCol.EnsureReadableOn(badgeBgDark, minRatio: 4.5f);
			string compLabel = npc.IsLeadPartner ? "主搭档" : "同行中";
			float tagW = MathF.Max(npc.IsLeadPartner ? 58f : 48f, ui.MeasureText(compLabel.AsSpan(), 9.4f, bold: true).X + (npc.IsLeadPartner ? 22f : 14f));
			var tagR = new EgoRect(artR.Right - tagW - 7f, artR.Y + 7f, tagW, 21f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tagR,
				FillColor = badgeBgDark,
				BorderColor = pTextCol.WithAlpha(0.84f),
				BorderWidth = 1f,
				Radius = EgoCornerRadii.All(10.5f),
			});
			float tx = tagR.X + 6f;
			if (npc.IsLeadPartner)
			{
				ui.DrawBuffer.AddImage(new EgoRect(tx, tagR.Center.Y - 5f, 10f, 10f), CyberIcons.PackTextureId(CyberIcon.Star, pTextCol), EgoColor.White, default, 0);
				tx += 12f;
			}
			ui.DrawBuffer.AddText(new EgoRect(tx, tagR.Y + 3.5f, tagR.Right - tx - 5f, 14f), ui.TextArena.Alloc(compLabel), 9.4f, pTextCol, bold: true, textAlign: EgoAlign.Center);
		}

		// Clean Bottom Floating Nameplate + Bond Badge (click portrait to pop Gal/SLG interaction options!)
		if (isFocused && showQuickRow)
		{
			float rowY = card.Bottom - 30f;
			string rankLetter = ExtractFavorRankLetter(npc.FavorRank);
			string bondTxt = $"{rankLetter} {npc.FavorabilityPercent}%";
			float bondW = MathF.Max(58f, ui.MeasureText(bondTxt.AsSpan(), 9.8f, bold: true, monospace: true).X + 24f);
			var bondR = new EgoRect(card.Right - bondW - 10f, rowY, bondW, 20f);
			DrawGalPortraitBondBadge(ui, bondR, rankLetter, bondTxt, alpha);

			ui.DrawBuffer.AddText(
				new EgoRect(card.X + 11f, rowY + 1f, MathF.Max(64f, bondR.X - card.X - 16f), 20f),
				ui.TextArena.Alloc(npc.ShortName), 13.8f, EgoColor.White.WithAlpha(alpha),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

			// Subtle Gal/SLG interactive cue when hovering the focused portrait (never clutters idle art!)
			if (hov && !menuActiveForNpc)
			{
				const string cueTxt = "点击展开互动 ▸";
				float cueW = MathF.Max(96f, ui.MeasureText(cueTxt.AsSpan(), 9.8f, bold: true).X + 20f);
				var cueR = new EgoRect(card.Center.X - cueW * 0.5f, rowY - 26f, cueW, 21f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = cueR,
					FillColor = EgoColor.FromRgba(8, 14, 28, 224),
					BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.84f),
					BorderWidth = 1f,
					Radius = EgoCornerRadii.All(10.5f),
					ZIndex = 2,
				});
				ui.DrawBuffer.AddText(new EgoRect(cueR.X + 4f, cueR.Y + 3.5f, cueR.Width - 8f, 14f), ui.TextArena.Alloc(cueTxt), 9.8f, EgoOrbitalPalette.SoftCyan, bold: true, textAlign: EgoAlign.Center, zIndex: 3);
			}
		}
		else
		{
			string dispName = isFocused ? npc.Name : npc.ShortName;
			float nameFont = isFocused ? 13.0f : (card.Width < 118f ? 10.4f : 11.4f);
			float measuredNameH = MathF.Max(nameFont + 2f, ui.MeasureText(dispName.AsSpan(), nameFont, bold: true).Y);
			float nameY = card.Bottom - measuredNameH - 9f;

			ui.DrawBuffer.AddText(
				new EgoRect(card.X + 7f, nameY, card.Width - 14f, measuredNameH + 2f),
				ui.TextArena.Alloc(dispName), nameFont, EgoColor.White.WithAlpha(alpha),
				bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);
		}

		// Authentic Gal / SLG Click-Portrait Behavior:
		// • Click unfocused wing portrait -> focus character AND immediately pop open their SLG interaction menu!
		// • Click focused center portrait -> toggle their floating Gal/SLG interaction menu open / closed!
		if (hov && ui.TryConsumePointerRelease())
		{
			state.ActionDockExpanded = false;
			state.RoomRosterDrawerOpen = false;
			if (!isFocused)
			{
				cb.SelectTarget(npc.Id);
				state.PortraitActionMenuNpcId = npc.Id;
			}
			else if (showQuickRow)
			{
				state.PortraitActionMenuNpcId = menuActiveForNpc ? "" : npc.Id;
			}
		}
	}

	private static EgoRect ComputeGalPortraitPopoverRect(
		EgoRect focusCard,
		EgoRect theater,
		in PortraitVisualInfo focusInfo,
		float minimapGuardX,
		float minimapGuardBottomY,
		out bool placedOnRight)
	{
		float popW = 268f;
		bool hasOutfits = focusInfo.AvailableOutfitCount > 1;
		// Header (56) + 5 primary/split rows + optional outfit row + dossier row + padding
		float popH = 66f + (hasOutfits ? 7 : 6) * 38f + 12f;
		popH = MathF.Min(popH, MathF.Max(220f, theater.Height - 8f));

		const float gap = 14f;
		float rightX = focusCard.Right + gap;
		float leftX = focusCard.X - gap - popW;

		// Prefer anchoring to the right of the portrait if clear of right edge & minimap; else cleanly flip left
		float rightLimit = theater.Right - 4f;
		bool fitsRight = (rightX + popW <= rightLimit);
		if (fitsRight && rightX + popW > minimapGuardX && focusCard.Y < minimapGuardBottomY)
		{
			// Check if placing vertically below the minimap still fits comfortably above the dialogue lip
			float belowMiniTop = MathF.Max(theater.Y + 4f, minimapGuardBottomY + 4f);
			if (belowMiniTop + popH > theater.Bottom - 2f && leftX >= theater.X + 4f)
				fitsRight = false;
		}

		placedOnRight = fitsRight || leftX < theater.X + 4f;
		float x = placedOnRight
			? Math.Clamp(rightX, theater.X + 4f, MathF.Max(theater.X + 4f, rightLimit - popW))
			: Math.Clamp(leftX, theater.X + 4f, MathF.Max(theater.X + 4f, rightLimit - popW));

		float idealY = focusCard.Center.Y - popH * 0.5f;
		if (placedOnRight && x + popW > minimapGuardX)
			idealY = MathF.Max(idealY, minimapGuardBottomY + 4f);
		float y = Math.Clamp(idealY, theater.Y + 4f, MathF.Max(theater.Y + 4f, theater.Bottom - popH - 2f));

		return new EgoRect(x, y, popW, popH);
	}

	private static void RenderGalPortraitActionPopover(
		EgoUi ui,
		ExplorationEgoUiState state,
		TargetNpcSnapshot npc,
		in PortraitVisualInfo focusInfo,
		EgoRect focusCard,
		EgoRect baseRect,
		bool placedOnRight,
		bool inputBlocked,
		in Callbacks cb)
	{
		float p = Math.Clamp(state.PortraitActionMenuProgress, 0f, 1f);
		float slide = (1f - p) * (placedOnRight ? -10f : 10f);
		var pop = new EgoRect(baseRect.X + slide, baseRect.Y, baseRect.Width, baseRect.Height);
		const int z = 46;

		EgoColor accent = EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
		EgoColor readableAcc = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.5f);

		// Frosted Gal/SLG Floating Interaction Card
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, pop, 15f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.95f * p),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.97f * p),
			accent.WithAlpha(0.82f * p), EgoOrbitalPalette.ChampagneGold,
			borderWidth: 1.45f, frostStrength: 0.18f, opacity: p, zIndex: z);

		// Small directional anchor bar on the portrait-facing edge
		float notchX = placedOnRight ? (pop.X + 2f) : (pop.Right - 5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(notchX, pop.Y + 18f, 3f, 28f),
			FillColor = accent.WithAlpha(p),
			Radius = EgoCornerRadii.All(1.5f),
			ZIndex = z + 1,
		});

		float pad = 12f;
		float x = pop.X + pad;
		float w = pop.Width - pad * 2f;
		float y = pop.Y + 10f;

		// Header: Character Name + Title + Close [×]
		var closeR = new EgoRect(pop.Right - 30f, y, 22f, 22f);
		bool closeHov = !inputBlocked && closeR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = closeR,
			FillColor = (closeHov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.90f * p),
			BorderColor = (closeHov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim).WithAlpha(0.65f * p),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(11f),
			ZIndex = z + 2,
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(closeR.Center.X - 6f, closeR.Center.Y - 6f, 12f, 12f),
			CyberIcons.PackTextureId(CyberIcon.X, (closeHov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted).WithAlpha(p)),
			EgoColor.White, default, z + 3);
		if (closeHov && ui.TryConsumePointerRelease())
		{
			state.PortraitActionMenuNpcId = "";
			return;
		}

		ui.DrawBuffer.AddText(new EgoRect(x, y, w - 28f, 19f), ui.TextArena.Alloc(npc.Name), 13.4f, EgoOrbitalPalette.TextBright.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		y += 20f;
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 15f), ui.TextArena.Alloc($"{npc.FavorRank} · 好感 {npc.FavorabilityPercent}% · 心情 {npc.Mood}%"), 10.2f, readableAcc.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		y += 18f;

		// Thin Bond Progress Hairline
		var barBg = new EgoRect(x, y, w, 4.5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = barBg, FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p), Radius = EgoCornerRadii.All(2.2f), ZIndex = z + 1 });
		float fillW = Math.Clamp(npc.FavorabilityPercent / 100f, 0.04f, 1f) * w;
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(x, y, fillW, 4.5f), FillColor = EgoOrbitalPalette.RoseOrbit.WithAlpha(p), GradientEndColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(p), GradientAngleDeg = 0f, Radius = EgoCornerRadii.All(2.2f), ZIndex = z + 2 });
		y += 12f;

		const float rowH = 33f;
		const float rowGap = 5f;
		bool blocked = inputBlocked || p < 0.35f;

		// 1. 日常畅谈 (100)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), "日常畅谈", "对话 · 增进好感", CyberIcon.ScrollText, EgoOrbitalPalette.ElectricCyan, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(100);
			return;
		}
		y += rowH + rowGap;

		// 2. 1v1 决斗切磋 (101)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), "1v1 决斗切磋", "单挑对决", CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(101);
			return;
		}
		y += rowH + rowGap;

		// 3. 2v2 双打共斗 (102)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), "2v2 双打共斗", "搭档联手", CyberIcon.Shield, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(102);
			return;
		}
		y += rowH + rowGap;

		// 4. Split Gal Social Row: [赠送卡包 104] | [咖啡闲聊 105]
		float halfW = (w - 6f) * 0.5f;
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, halfW, rowH), "赠送卡包", "", CyberIcon.Gift, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(104);
			return;
		}
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x + halfW + 6f, y, halfW, rowH), "咖啡闲聊", "", CyberIcon.Heart, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(105);
			return;
		}
		y += rowH + rowGap;

		// 5. Companion Management Row: [邀请同行] or [★ 设主搭档 | 暂别]
		if (npc.IsFollowing && !npc.IsLeadPartner)
		{
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, halfW, rowH), "设主搭档", "", CyberIcon.Star, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
			{
				cb.SetLeadCompanion(npc.Id);
				return;
			}
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x + halfW + 6f, y, halfW, rowH), "暂别同行", "", CyberIcon.UserRound, EgoOrbitalPalette.TextMuted, p, blocked, z + 2))
			{
				cb.ToggleCompanion(npc.Id);
				return;
			}
		}
		else
		{
			string compLbl = npc.IsFollowing ? "暂别同行" : "邀请同行";
			string compSub = npc.IsFollowing ? (npc.IsLeadPartner ? "当前主搭档" : "队伍中") : "结伴探索";
			EgoColor compCol = npc.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow;
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), compLbl, compSub, CyberIcon.UserRound, compCol, p, blocked, z + 2))
			{
				cb.ToggleCompanion(npc.Id);
				return;
			}
		}
		y += rowH + rowGap;

		// 6. Optional Outfit Switcher Row (live preview right next to the portrait without closing!)
		if (focusInfo.AvailableOutfitCount > 1 && y + rowH <= pop.Bottom - rowH - 8f)
		{
			string outLbl = $"切换服装 · {focusInfo.OutfitLabel}";
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), outLbl, $"{focusInfo.AvailableOutfitCount}套差分", CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan, p, blocked, z + 2))
			{
				cb.CycleNpcOutfit(npc.Id);
				return;
			}
			y += rowH + rowGap;
		}

		// 7. Character Dossier Row
		if (y + rowH <= pop.Bottom - 4f)
		{
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), "查看人物情报档案", "能力 · 羁绊", CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
			{
				state.PortraitActionMenuNpcId = "";
				state.CloseAllOverlays();
				state.DossierSelectedNpcId = npc.Id;
				state.DossierActiveTab = 0;
				state.DossierDetailScroll = 0f;
				state.CharInfoOverlayOpen = true;
				return;
			}
		}

		// Outside click dismissal (only dismiss if clicking outside both popover and focused portrait; wing clicks already handled)
		if (!blocked && !pop.Contains(ui.Input.PointerPos) && !focusCard.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
			state.PortraitActionMenuNpcId = "";
	}

	private static bool DrawGalPopoverOptionRow(
		EgoUi ui,
		EgoRect rect,
		string label,
		string rightHint,
		CyberIcon icon,
		EgoColor accent,
		float alpha,
		bool inputBlocked,
		int zIndex)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		EgoColor bg = (hov ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.92f * alpha);
		EgoColor brd = (hov ? accent : accent.WithAlpha(0.38f)).WithAlpha(alpha);
		EgoColor icCol = accent.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f).WithAlpha(alpha);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = bg,
			BorderColor = brd,
			BorderWidth = hov ? 1.35f : 0.95f,
			Radius = EgoCornerRadii.All(9f),
			ZIndex = zIndex,
		});

		// Subtle left accent bar on hover
		if (hov)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(rect.X + 3f, rect.Y + 6f, 2.5f, rect.Height - 12f),
				FillColor = accent.WithAlpha(alpha),
				Radius = EgoCornerRadii.All(1.25f),
				ZIndex = zIndex + 1,
			});
		}

		ui.DrawBuffer.AddImage(
			new EgoRect(rect.X + 10f, rect.Center.Y - 7f, 14f, 14f),
			CyberIcons.PackTextureId(icon, icCol),
			EgoColor.White, default, zIndex + 1);

		float hintW = 0f;
		if (!string.IsNullOrEmpty(rightHint))
		{
			hintW = MathF.Min(rect.Width * 0.44f, ui.MeasureText(rightHint.AsSpan(), 9.4f, bold: false).X + 6f);
			ui.DrawBuffer.AddText(
				new EgoRect(rect.Right - hintW - 8f, rect.Center.Y - 6.5f, hintW, 14f),
				ui.TextArena.Alloc(rightHint), 9.4f, EgoOrbitalPalette.TextMuted.WithAlpha(alpha),
				bold: false, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zIndex + 1);
		}

		float lblX = rect.X + 30f;
		float lblW = MathF.Max(40f, rect.Right - lblX - (hintW > 0f ? hintW + 12f : 8f));
		ui.DrawBuffer.AddText(
			new EgoRect(lblX, rect.Center.Y - 7.5f, lblW, 16f),
			ui.TextArena.Alloc(label), 11.4f, (hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody).WithAlpha(alpha),
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zIndex + 1);

		return hov && ui.TryConsumePointerRelease();
	}

	private static void DrawAspectFittedPortrait(
		EgoUi ui,
		EgoRect box,
		ulong texId,
		float aspect,
		EgoColor tint,
		float radius,
		int zIndex = 0)
	{
		if (box.Width <= 2f || box.Height <= 2f || texId == 0UL)
			return;
		float safeAspect = aspect > 0.1f ? Math.Clamp(aspect, 0.35f, 2.5f) : (box.Width / MathF.Max(1f, box.Height));
		float boxAspect = box.Width / box.Height;
		float drawW, drawH, drawX, drawY;
		if (safeAspect > boxAspect)
		{
			drawH = box.Height;
			drawW = drawH * safeAspect;
			drawX = box.Center.X - drawW * 0.5f;
			drawY = box.Y;
		}
		else
		{
			drawW = box.Width;
			drawH = drawW / safeAspect;
			drawX = box.X;
			drawY = box.Y;
		}
		ui.DrawBuffer.PushClip(box);
		ui.DrawBuffer.AddImage(new EgoRect(drawX, drawY, drawW, drawH), texId, tint, EgoCornerRadii.All(radius), zIndex);
		ui.DrawBuffer.PopClip();
	}

	private static void DrawGalPortraitBondBadge(EgoUi ui, EgoRect rect, string rankLetter, string text, float alpha)
	{
		EgoColor col = rankLetter switch
		{
			"EX" or "S" => EgoOrbitalPalette.ChampagneGold,
			"A" => EgoOrbitalPalette.RoseOrbit,
			"B" => EgoOrbitalPalette.ElectricCyan,
			"C" => EgoOrbitalPalette.EmeraldGlow,
			_ => EgoOrbitalPalette.TextMuted,
		};
		EgoColor pillBg = EgoColor.FromRgba(8, 14, 28, 218);
		EgoColor fg = col.EnsureReadableOn(pillBg, 4.5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = pillBg.WithAlpha(alpha),
			BorderColor = col.WithAlpha(0.80f * alpha),
			BorderWidth = 1.1f,
			Radius = EgoCornerRadii.All(rect.Height * 0.5f),
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.X + 6f, rect.Center.Y - 5f, 10f, 10f),
			CyberIcons.PackTextureId(CyberIcon.Heart, fg.WithAlpha(alpha)),
			EgoColor.White, default, 0);
		ui.DrawBuffer.AddText(
			new EgoRect(rect.X + 18f, rect.Y + 3f, rect.Width - 22f, 14f),
			ui.TextArena.Alloc(text), 9.6f, fg.WithAlpha(alpha),
			bold: true, textAlign: EgoAlign.Center, monospace: true);
	}

	private static bool DrawMiniPortraitPill(
		EgoUi ui,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor iconCol,
		EgoColor borderAccent,
		bool inputBlocked)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov ? borderAccent.WithAlpha(0.20f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f),
			BorderColor = hov ? borderAccent : borderAccent.WithAlpha(0.45f),
			BorderWidth = hov ? 1.1f : 0.85f,
			Radius = EgoCornerRadii.All(rect.Height * 0.5f),
		});

		float textW = ui.MeasureText(label.AsSpan(), 10.0f, bold: true).X;
		bool showIcon = rect.Width >= textW + 24f;
		float groupW = (showIcon ? 14f : 0f) + textW;
		float sx = rect.Center.X - groupW * 0.5f;
		if (showIcon)
		{
			EgoColor icFg = iconCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.0f);
			ui.DrawBuffer.AddImage(new EgoRect(sx, rect.Center.Y - 5.5f, 11f, 11f), CyberIcons.PackTextureId(icon, icFg), EgoColor.White, default, 0);
			sx += 14f;
		}
		ui.DrawBuffer.AddText(
			new EgoRect(sx, rect.Center.Y - 6.5f, MathF.Max(18f, rect.Right - sx - 4f), 14f),
			ui.TextArena.Alloc(label), 10.0f, hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody,
			bold: true, textAlign: showIcon ? EgoAlign.Start : EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		return hov && ui.TryConsumePointerRelease();
	}

	private static string ExtractFavorRankLetter(string favorRank)
	{
		if (string.IsNullOrWhiteSpace(favorRank)) return "E";
		ReadOnlySpan<char> trimmed = favorRank.AsSpan().Trim();
		int end = 0;
		while (end < trimmed.Length && char.IsLetter(trimmed[end]))
			end++;
		return end > 0 ? trimmed[..end].ToString().ToUpperInvariant() : "E";
	}

	private static void RenderGalgameDialogueLip(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect lip,
		bool inputBlocked,
		in Callbacks cb)
	{
		// Right Utility Strip: ONLY [终端日志] + [隐藏]
		const float gap = 6f;
		float rx = lip.Right;

		float hideW = MeasureCompactPillWidth(ui, "隐藏", hasIcon: true, lip.Height, minW: 62f);
		rx -= hideW;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_hide"), new EgoRect(rx, lip.Y, hideW, lip.Height), "隐藏", CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.BorderDim, inputBlocked))
		{
			state.ActionDockExpanded = false;
			state.RoomRosterDrawerOpen = false;
			state.VnDialogue.UiHidden = true;
		}

		string logLbl = state.ShowBacklogHistory ? "返回立绘" : "终端日志";
		float logW = MeasureCompactPillWidth(ui, logLbl, hasIcon: true, lip.Height, minW: 84f);
		rx -= (logW + gap);
		EgoColor logCol = state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_log"), new EgoRect(rx, lip.Y, logW, lip.Height), logLbl, CyberIcons.PackTextureId(CyberIcon.ScrollText, state.ShowBacklogHistory ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBody), logCol, inputBlocked))
			state.ShowBacklogHistory = !state.ShowBacklogHistory;

		int totalNpcs = snap.PresentNpcs.Count;
		if (totalNpcs == 0)
			return;

		// Left Anchor 1: Expandable Same-Room Roster Trigger Pill ([同室 14人 · 队5 ▴])
		string rosterLbl = snap.PartyCount > 0 ? $"同室 {totalNpcs} · 队 {snap.PartyCount}" : $"同室 {totalNpcs}人";
		CyberIcon rosterIc = state.RoomRosterDrawerOpen ? CyberIcon.ChevronDown : CyberIcon.Users;
		float rosterW = MeasureCompactPillWidth(ui, rosterLbl, hasIcon: true, lip.Height, minW: 88f);
		float lx = lip.X;
		EgoColor rosterAcc = state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.SoftCyan;
		if (DrawCompactPill(ui, state, EgoId.Hash("gl_roster_tog"), new EgoRect(lx, lip.Y, rosterW, lip.Height), rosterLbl, CyberIcons.PackTextureId(rosterIc, rosterAcc), state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked))
		{
			state.ActionDockExpanded = false;
			state.RoomRosterDrawerOpen = !state.RoomRosterDrawerOpen;
			state.RoomRosterDrawerScroll = 0f;
		}
		lx += rosterW + gap;

		// Right-of-strip Anchor: [全员] Group Mode Toggle (when >= 2 characters present)
		bool grp = snap.IsGroupInteractionMode;
		string grpLbl = grp ? "全员·开" : "全员";
		float grpW = totalNpcs >= 2 ? MeasureCompactPillWidth(ui, grpLbl, hasIcon: true, lip.Height, minW: 66f) : 0f;
		float stripRight = rx - 10f - (grpW > 0f ? (grpW + gap) : 0f);
		if (grpW > 0f)
		{
			EgoColor gCol = grp ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.ChampagneGold;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_grp"), new EgoRect(stripRight + gap, lip.Y, grpW, lip.Height), grpLbl, CyberIcons.PackTextureId(CyberIcon.Users, gCol), gCol, inputBlocked))
				cb.ToggleGroupMode();
		}

		// Center Horizontally-Scrollable ALL-NPC Avatar-Chip Strip (scales smoothly from 1 to 128+ NPCs!)
		float stripAvailW = stripRight - lx;
		if (stripAvailW < 76f)
			return;

		float npcFz = 11.2f;
		float avSz = MathF.Max(18f, lip.Height - 8f);
		const float chipGap = 5f;
		bool denseCrowd = totalNpcs >= 8;

		// Measure total horizontal width & track focused NPC offset
		float totalStripW = 0f;
		float selectedStartX = -1f, selectedEndX = -1f;
		for (int i = 0; i < totalNpcs; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			float cw = MeasureAvatarChipWidth(ui, npc.ShortName, npcFz, avSz, denseCrowd, selected);
			if (selected)
			{
				selectedStartX = totalStripW;
				selectedEndX = totalStripW + cw;
			}
			totalStripW += cw + chipGap;
		}
		if (totalStripW > chipGap) totalStripW -= chipGap;

		bool needsScroll = totalStripW > stripAvailW + 1f;
		float arrowW = needsScroll ? 22f : 0f;
		float vpX = lx + (needsScroll ? arrowW + 3f : 0f);
		float vpW = MathF.Max(40f, stripAvailW - (needsScroll ? (arrowW + 3f) * 2f : 0f));
		var stripVp = new EgoRect(vpX, lip.Y, vpW, lip.Height);
		float maxScroll = MathF.Max(0f, totalStripW - vpW);

		// Support smooth horizontal wheel scrolling over the character strip
		if (needsScroll && !inputBlocked && ui.TryConsumeScrollWheel(stripVp, out EgoVec2 wheelDelta))
		{
			float step = MathF.Abs(wheelDelta.X) > 0.01f ? -wheelDelta.X * 44f : -wheelDelta.Y * 44f;
			state.GalNpcStripScroll += step;
		}
		state.GalNpcStripScroll = Math.Clamp(state.GalNpcStripScroll, 0f, maxScroll);

		if (needsScroll)
		{
			if (DrawCompactPill(ui, state, EgoId.Hash("gl_strip_prev"), new EgoRect(lx, lip.Y + 2f, arrowW, lip.Height - 4f), "", CyberIcons.PackTextureId(CyberIcon.ChevronLeft, state.GalNpcStripScroll > 1f ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextDim), EgoOrbitalPalette.BorderDim, inputBlocked))
				state.GalNpcStripScroll = MathF.Max(0f, state.GalNpcStripScroll - vpW * 0.65f);
			if (DrawCompactPill(ui, state, EgoId.Hash("gl_strip_next"), new EgoRect(stripVp.Right + 3f, lip.Y + 2f, arrowW, lip.Height - 4f), "", CyberIcons.PackTextureId(CyberIcon.ChevronRight, state.GalNpcStripScroll < maxScroll - 1f ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextDim), EgoOrbitalPalette.BorderDim, inputBlocked))
				state.GalNpcStripScroll = MathF.Min(maxScroll, state.GalNpcStripScroll + vpW * 0.65f);
		}
		else if (selectedStartX >= 0f && selectedEndX > 0f)
		{
			state.GalNpcStripScroll = 0f;
		}

		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool inVp = !inputBlocked && stripVp.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		ui.DrawBuffer.PushClip(stripVp);
		float cx = stripVp.X - state.GalNpcStripScroll;
		for (int i = 0; i < totalNpcs; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			bool selected = !snap.IsGroupInteractionMode && npc.IsSelected;
			float cw = MeasureAvatarChipWidth(ui, npc.ShortName, npcFz, avSz, denseCrowd, selected);
			if (cx + cw >= stripVp.X - 2f && cx <= stripVp.Right + 2f)
			{
				EgoColor col = i < ExplorationEgoUiState.MaxCachedNpcs
					? state.PresentNpcColors[i]
					: EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
				var cr = new EgoRect(cx, stripVp.Y, cw, stripVp.Height);
				bool hov = inVp && cr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
				ref EgoOrbitalElemState st = ref state.Motion.Step(EgoId.Hash("gal_npc_pill").Combine(npc.Id), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt, forceSelectedSpin: selected);

				EgoOrbitalPrimitives.DrawRoundedPanel(
					ui, cr, cr.Height * 0.5f,
					selected ? EgoOrbitalPalette.ObsidianSelected : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.84f),
					selected ? col.WithAlpha(0.24f) : EgoOrbitalPalette.ObsidianBot.WithAlpha(0.86f),
					selected ? EgoOrbitalPalette.ElectricCyan : (npc.IsFollowing ? EgoOrbitalPalette.EmeraldGlow.WithAlpha(0.55f) : col.WithAlpha(0.40f)),
					col, selected ? 1.45f : 0.95f, 0f, st.HoverProgress, st.PressProgress, st.RippleProgress);

				// Mini Circular Face Avatar Thumbnail (or Monogram Dot Fallback)
				var avR = new EgoRect(cr.X + 4f, cr.Center.Y - avSz * 0.5f, avSz, avSz);
				ulong faceTex = cb.ResolvePortraitTextureId(npc);
				if (faceTex != 0UL)
				{
					DrawAspectFittedPortrait(ui, avR, faceTex, 1f, EgoColor.White, radius: avSz * 0.5f);
				}
				else
				{
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = avR,
						FillColor = col.WithAlpha(0.26f),
						BorderColor = col.WithAlpha(0.80f),
						BorderWidth = 1f,
						Radius = EgoCornerRadii.All(avSz * 0.5f),
					});
					ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Y + 2f, avR.Width, avR.Height - 4f), ui.TextArena.Alloc(npc.Monogram), 9.2f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);
				}

				// Tiny Lead/Following Status Micro-Dot on avatar bottom-right
				if (npc.IsFollowing)
				{
					EgoColor dotCol = npc.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(avR.Right - 5.5f, avR.Bottom - 5.5f, 6f, 6f),
						FillColor = dotCol,
						BorderColor = EgoOrbitalPalette.CanvasVoid,
						BorderWidth = 0.9f,
						Radius = EgoCornerRadii.All(3f),
					});
				}

				float nmH = MathF.Max(npcFz + 2f, ui.MeasureText(npc.ShortName.AsSpan(), npcFz, bold: selected).Y);
				ui.DrawBuffer.AddText(
					new EgoRect(avR.Right + 5f, cr.Center.Y - nmH * 0.5f, MathF.Max(20f, cr.Right - avR.Right - 11f), nmH + 2f),
					ui.TextArena.Alloc(npc.ShortName), npcFz,
					selected ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBody,
					bold: selected || hov, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

				if (hov && ui.TryConsumePointerRelease())
					cb.SelectTarget(npc.Id);
			}
			cx += cw + chipGap;
		}
		ui.DrawBuffer.PopClip();
	}

	private static float MeasureAvatarChipWidth(EgoUi ui, string shortName, float fz, float avSz, bool denseCrowd, bool selected)
	{
		float maxW = denseCrowd ? (selected ? 128f : 108f) : 160f;
		float txtW = ui.MeasureText(shortName.AsSpan(), fz, bold: selected).X;
		return Math.Clamp(MathF.Ceiling(avSz + 18f + txtW), 66f, maxW);
	}

	/// <summary>
	/// Expandable Same-Room Roster Popover supporting 10 ~ 128+ characters simultaneously:
	/// multi-column scrollable grid with 1-click Focus, Follow/Unfollow (unlimited party!), Set Lead,
	/// plus batch [全室同行] and [全员解散] controls.
	/// </summary>
	private static void RenderRoomRosterDrawer(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect lipRect,
		EgoRect stageArea,
		bool inputBlocked,
		in Callbacks cb)
	{
		const int z = 72;
		int total = snap.PresentNpcs.Count;
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, 0f, vpW, vpH),
			FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.42f),
			ZIndex = z - 2,
		});

		float drawerW = MathF.Min(920f, lipRect.Width);
		int cols = drawerW >= 740f ? 3 : (drawerW >= 460f ? 2 : 1);
		const float rowH = 54f;
		const float gapX = 8f;
		const float gapY = 7f;
		const float hdrH = 42f;
		const float pad = 12f;
		int rows = Math.Max(1, (total + cols - 1) / cols);
		float contentH = rows * rowH + Math.Max(0, rows - 1) * gapY;
		float maxDrawerH = MathF.Min(390f, MathF.Max(160f, lipRect.Y - stageArea.Y - 12f));
		float drawerH = Math.Clamp(hdrH + pad * 2f + contentH + 6f, 132f, maxDrawerH);
		var drawer = new EgoRect(lipRect.X, MathF.Max(stageArea.Y + 6f, lipRect.Y - drawerH - 6f), drawerW, drawerH);

		if (!inputBlocked && ui.TryConsumePointerRelease(!drawer.Contains(ui.Input.PointerPos)))
		{
			state.RoomRosterDrawerOpen = false;
			return;
		}

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, drawer, 15f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(0.96f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(0.98f),
			EgoOrbitalPalette.ElectricCyan.WithAlpha(0.72f),
			EgoOrbitalPalette.ElectricCyan,
			borderWidth: 1.25f, frostStrength: 0.16f, zIndex: z);

		// Header Row: Room Roster Count + Batch [全室同行] + [全员解散] + [关闭]
		float hy = drawer.Y + 8f;
		float rx = drawer.Right - pad;
		const float hBtnH = 26f;

		if (DrawCompactPill(ui, state, EgoId.Hash("rr_close"), new EgoRect(rx - 28f, hy, 28f, hBtnH), "", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
		{
			state.RoomRosterDrawerOpen = false;
			return;
		}
		rx -= 34f;

		if (snap.PartyCount > 0)
		{
			string disLbl = $"全员解散 ({snap.PartyCount})";
			float disW = MeasureCompactPillWidth(ui, disLbl, hasIcon: true, hBtnH, minW: 88f);
			rx -= disW;
			if (DrawCompactPill(ui, state, EgoId.Hash("rr_disband"), new EgoRect(rx, hy, disW, hBtnH), disLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, inputBlocked, zIndex: z + 2))
				cb.DismissAllCompanions();
			rx -= 6f;
		}

		int notFollowingCount = snap.PresentNpcs.Count(static n => !n.IsFollowing);
		if (notFollowingCount > 0 && cb.InviteAllCompanions is not null)
		{
			string invLbl = $"全室同行 (+{notFollowingCount})";
			float invW = MeasureCompactPillWidth(ui, invLbl, hasIcon: true, hBtnH, minW: 96f);
			rx -= invW;
			if (DrawCompactPill(ui, state, EgoId.Hash("rr_inv_all"), new EgoRect(rx, hy, invW, hBtnH), invLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked, zIndex: z + 2))
				cb.InviteAllCompanions();
			rx -= 6f;
		}

		string title = $"同室角色 · {snap.RoomName}（共 {total} 人 · 无限同行）";
		ui.DrawBuffer.AddText(
			new EgoRect(drawer.X + pad, hy + 4f, MathF.Max(120f, rx - drawer.X - pad - 8f), 19f),
			ui.TextArena.Alloc(title), 12.6f, EgoOrbitalPalette.TextBright,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(drawer.X + pad, drawer.Y + hdrH, drawer.Width - pad * 2f, 1f),
			FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.55f),
			ZIndex = z + 1,
		});

		// Scrollable Multi-Column Character Grid
		var listVp = new EgoRect(drawer.X + pad, drawer.Y + hdrH + 7f, drawer.Width - pad * 2f, MathF.Max(60f, drawer.Bottom - (drawer.Y + hdrH + 7f) - pad));
		float maxScroll = MathF.Max(0f, contentH - listVp.Height);
		if (!inputBlocked && ui.TryConsumeScrollWheel(listVp, out EgoVec2 wheel))
			state.RoomRosterDrawerScroll -= wheel.Y * 48f;
		state.RoomRosterDrawerScroll = Math.Clamp(state.RoomRosterDrawerScroll, 0f, maxScroll);

		float cellW = (listVp.Width - (maxScroll > 1f ? 9f : 0f) - gapX * (cols - 1)) / cols;
		var input = ui.Input;
		bool inVp = !inputBlocked && listVp.Contains(input.PointerPos);

		ui.DrawBuffer.PushClip(listVp);
		for (int i = 0; i < total; i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			int r = i / cols;
			int c = i % cols;
			float cy = listVp.Y + r * (rowH + gapY) - state.RoomRosterDrawerScroll;
			var cardR = new EgoRect(listVp.X + c * (cellW + gapX), cy, cellW, rowH);
			if (cardR.Bottom < listVp.Y - 4f || cardR.Y > listVp.Bottom + 4f)
				continue;

			EgoColor col = i < ExplorationEgoUiState.MaxCachedNpcs
				? state.PresentNpcColors[i]
				: EgoColor.FromHex(npc.AccentHex, EgoOrbitalPalette.ElectricCyan);
			bool isSel = !snap.IsGroupInteractionMode && npc.IsSelected;
			bool hov = inVp && cardR.Contains(input.PointerPos);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cardR,
				FillColor = isSel ? EgoOrbitalPalette.ObsidianSelected : (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.88f)),
				BorderColor = isSel || hov ? col : (npc.IsFollowing ? EgoOrbitalPalette.EmeraldGlow.WithAlpha(0.45f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.48f)),
				BorderWidth = isSel ? 1.4f : 0.95f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = z + 2,
			});

			// Face Avatar Thumbnail
			const float avSz = 38f;
			var avR = new EgoRect(cardR.X + 7f, cardR.Center.Y - avSz * 0.5f, avSz, avSz);
			ulong faceTex = cb.ResolvePortraitTextureId(npc);
			if (faceTex != 0UL)
			{
				DrawAspectFittedPortrait(ui, avR, faceTex, 1f, EgoColor.White, radius: 8f, zIndex: z + 3);
			}
			else
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = avR,
					FillColor = col.WithAlpha(0.22f),
					BorderColor = col.WithAlpha(0.75f),
					BorderWidth = 1f,
					Radius = EgoCornerRadii.All(8f),
					ZIndex = z + 3,
				});
				ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 9f, avR.Width, 18f), ui.TextArena.Alloc(npc.Monogram), 13f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center, zIndex: z + 4);
			}

			// Inline Right Actions: [同行/暂别] + optional [★ 主搭档]
			bool subClicked = false;
			float actRx = cardR.Right - 7f;
			const float actH = 22f;
			float actY = cardR.Center.Y - actH * 0.5f;

			string fLbl = npc.IsFollowing ? "暂别" : "同行";
			EgoColor fCol = npc.IsFollowing ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.EmeraldGlow;
			var fBtnR = new EgoRect(actRx - 44f, actY, 44f, actH);
			if (DrawCompactPill(ui, state, EgoId.Hash("rr_f").Combine(npc.Id), fBtnR, fLbl, 0UL, npc.IsFollowing ? EgoOrbitalPalette.BorderDim : fCol, !inVp, zIndex: z + 4))
			{
				subClicked = true;
				cb.ToggleCompanion(npc.Id);
			}
			actRx = fBtnR.X - 4f;

			if (npc.IsFollowing && !npc.IsLeadPartner)
			{
				var lBtnR = new EgoRect(actRx - 24f, actY, 24f, actH);
				if (DrawCompactPill(ui, state, EgoId.Hash("rr_l").Combine(npc.Id), lBtnR, "", CyberIcons.PackTextureId(CyberIcon.Star, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, !inVp, zIndex: z + 4))
				{
					subClicked = true;
					cb.SetLeadCompanion(npc.Id);
				}
				actRx = lBtnR.X - 4f;
			}

			// Name + Status Subline
			float tx = avR.Right + 8f;
			float tw = MathF.Max(52f, actRx - tx - 4f);
			ui.DrawBuffer.AddText(
				new EgoRect(tx, cardR.Y + 8f, tw, 17f),
				ui.TextArena.Alloc(npc.ShortName), 12.0f,
				isSel ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBright.WithAlpha(0.94f),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);

			string rankLetter = ExtractFavorRankLetter(npc.FavorRank);
			string statusSub = npc.IsLeadPartner
				? $"★ 主搭档 · {rankLetter} {npc.FavorabilityPercent}%"
				: (npc.IsFollowing
					? $"同行中 · {rankLetter} {npc.FavorabilityPercent}%"
					: (npc.IsCardSpirit ? $"卡灵 · {rankLetter} {npc.FavorabilityPercent}%" : $"{rankLetter} · 好感 {npc.FavorabilityPercent}%"));
			EgoColor subCol = npc.IsLeadPartner
				? EgoOrbitalPalette.ChampagneGold
				: (npc.IsFollowing ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted);
			ui.DrawBuffer.AddText(
				new EgoRect(tx, cardR.Y + 28f, tw, 15f),
				ui.TextArena.Alloc(statusSub), 9.8f,
				subCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.0f),
				bold: npc.IsFollowing, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 3);

			if (hov && !subClicked && ui.TryConsumePointerRelease())
			{
				cb.SelectTarget(npc.Id);
				state.RoomRosterDrawerOpen = false;
			}
		}
		ui.DrawBuffer.PopClip();

		// Slim scrollbar when room exceeds visible grid capacity
		if (maxScroll > 1f)
		{
			float trackH = listVp.Height - 4f;
			float thumbH = Math.Clamp((listVp.Height / MathF.Max(1f, contentH)) * trackH, 24f, trackH);
			float thumbY = listVp.Y + 2f + (trackH - thumbH) * (state.RoomRosterDrawerScroll / maxScroll);
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, listVp.Y + 2f, 3.5f, trackH), FillColor = EgoOrbitalPalette.BorderDim.WithAlpha(0.35f), Radius = EgoCornerRadii.All(2f), ZIndex = z + 4 });
			ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(listVp.Right - 4f, thumbY, 3.5f, thumbH), FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.80f), Radius = EgoCornerRadii.All(2f), ZIndex = z + 5 });
		}
	}

	/// <summary>
	/// Sleek progressive-disclosure Action Dock for <see cref="ExplorationInteractionMode.GalSlg"/>:
	/// defaults to a calm, breathable 1-row × 5-card modern action strip with paging &amp; 1-click upward drawer expansion.
	/// </summary>
	private static void RenderGalgameActionDock(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect baseDock,
		EgoRect stageArea,
		bool inputBlocked,
		in Callbacks cb)
	{
		IReadOnlyList<CommandCategorySnapshot> cats = snap.CommandCategories ?? [];
		int catCount = Math.Min(ExplorationEgoUiState.MaxCommandCategories, cats.Count);
		int activeCatIdx = catCount > 0 ? Math.Clamp(state.ActiveCommandCategoryIdx, 0, catCount - 1) : 0;
		IReadOnlyList<CommandButtonSnapshot> activeList = catCount > 0 ? cats[activeCatIdx].Commands : snap.Commands;
		int totalCount = Math.Min(ExplorationEgoUiState.MaxCommandsPerCategory, activeList.Count);

		bool compactStage = stageArea.Height < 520f;
		int cols = baseDock.Width >= 700f ? 5 : 3;
		int totalPages = Math.Max(1, (totalCount + cols - 1) / cols);
		state.CompactCommandPage = Math.Clamp(state.CompactCommandPage, 0, totalPages - 1);

		bool expanded = state.ActionDockExpanded;
		int rows = expanded ? Math.Clamp((totalCount + cols - 1) / cols, 1, 3) : 1;
		float tabH = 28f;
		float cardH = expanded ? 50f : 50f;
		const float gapX = 8f;
		const float gapY = 6f;
		float gridH = rows * cardH + Math.Max(0, rows - 1) * gapY;
		float drawerH = tabH + 6f + gridH + 12f;

		var dockRect = expanded
			? new EgoRect(baseDock.X, MathF.Max(stageArea.Y + 40f, baseDock.Bottom - drawerH), baseDock.Width, drawerH)
			: baseDock;
		int z = expanded ? 60 : 8;

		// Subtle backdrop scrim + outside-click dismissal when expanded drawer is open
		if (expanded)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(0f, 0f, ui.Input.ViewportSize.X, ui.Input.ViewportSize.Y),
				FillColor = EgoOrbitalPalette.BackdropScrim.WithAlpha(0.36f),
				ZIndex = z - 2,
			});
			if (!inputBlocked && ui.TryConsumePointerRelease(!dockRect.Contains(ui.Input.PointerPos)))
			{
				state.ActionDockExpanded = false;
				return;
			}
		}

		// Mouse-wheel page cycling over the collapsed single-row strip (1 notch = 1 page even with smooth scroll damping)
		if (!expanded && totalPages > 1 && !inputBlocked && ui.TryConsumeScrollWheel(dockRect, out EgoVec2 wheelDelta))
		{
			int dir = state.ConsumeDiscreteWheelPageStep(wheelDelta.Y);
			if (dir != 0)
				state.CompactCommandPage = (state.CompactCommandPage + dir + totalPages) % totalPages;
		}

		// Unified Sleek Dock Container (replaces separate noisy tab row + heavy bordered 3-row box)
		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, dockRect, 14f,
			EgoOrbitalPalette.ObsidianTop.WithAlpha(expanded ? 0.96f : 0.88f),
			EgoOrbitalPalette.ObsidianBot.WithAlpha(expanded ? 0.98f : 0.93f),
			expanded ? EgoOrbitalPalette.ElectricCyan.WithAlpha(0.62f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.65f),
			EgoOrbitalPalette.ElectricCyan,
			borderWidth: expanded ? 1.25f : 1.0f,
			frostStrength: 0.12f,
			zIndex: z);

		float padX = 10f;
		float headerY = dockRect.Y + 5f;
		float rx = dockRect.Right - padX;

		// Right Header Controls: [展开全部 ▴ / 收起 ▾] + Compact [‹ 1/3 ›] Pager (only when >1 page)
		if (!compactStage && totalPages > 1)
		{
			string expLbl = expanded ? "收起" : $"全部 ({totalCount})";
			CyberIcon expIc = expanded ? CyberIcon.ChevronDown : CyberIcon.ChevronUp;
			float expW = MeasureCompactPillWidth(ui, expLbl, hasIcon: true, tabH - 2f, minW: 72f);
			rx -= expW;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_dock_exp"), new EgoRect(rx, headerY + 1f, expW, tabH - 2f), expLbl, CyberIcons.PackTextureId(expIc, expanded ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.SoftCyan), expanded ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
			{
				state.ActionDockExpanded = !state.ActionDockExpanded;
			}
			rx -= 6f;
		}

		if (!expanded && totalPages > 1)
		{
			const float chevW = 26f;
			rx -= chevW;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_pg_next"), new EgoRect(rx, headerY + 1f, chevW, tabH - 2f), "", CyberIcons.PackTextureId(CyberIcon.ChevronRight, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
				state.CompactCommandPage = (state.CompactCommandPage + 1) % totalPages;

			string pgTxt = $"{state.CompactCommandPage + 1}/{totalPages}";
			const float pgW = 34f;
			rx -= (pgW + 2f);
			ui.DrawBuffer.AddText(new EgoRect(rx, headerY + 5f, pgW, 18f), ui.TextArena.Alloc(pgTxt), 10.6f, EgoOrbitalPalette.TextMuted, bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: z + 2);

			rx -= (chevW + 2f);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_pg_prev"), new EgoRect(rx, headerY + 1f, chevW, tabH - 2f), "", CyberIcons.PackTextureId(CyberIcon.ChevronLeft, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z + 2))
				state.CompactCommandPage = (state.CompactCommandPage + totalPages - 1) % totalPages;
			rx -= 8f;
		}

		// Left Header: Clean Lightweight Category Tabs (underline indicator, zero noisy "★" prefix!)
		if (catCount > 0)
		{
			float tx = dockRect.X + padX;
			float availW = MathF.Max(180f, rx - tx);
			const float tabGap = 6f;
			float tabFz = compactStage ? 11.2f : 12.0f;
			float maxSingleW = MathF.Min(142f, (availW - tabGap * (catCount - 1)) / catCount);
			var input = ui.Input;
			for (int ci = 0; ci < catCount; ci++)
			{
				CommandCategorySnapshot cat = cats[ci];
				bool sel = ci == activeCatIdx;
				EgoColor acc = state.CategoryTabAccents[ci];
				EgoColor readableAcc = acc.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
				ulong ic = state.CategoryTabIconIds[ci];
				bool showIc = ic != 0UL && maxSingleW >= 86f;
				float natW = ui.MeasureText(cat.Label.AsSpan(), tabFz, bold: true).X + (showIc ? 34f : 20f);
				float tw = MathF.Min(maxSingleW, MathF.Max(62f, natW));
				var tr = new EgoRect(tx, headerY, tw, tabH);
				bool hov = !inputBlocked && tr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);

				if (sel || hov)
				{
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = tr,
						FillColor = sel ? acc.WithAlpha(0.16f) : EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.55f),
						BorderColor = sel ? acc.WithAlpha(0.55f) : EgoColor.Transparent,
						BorderWidth = sel ? 1f : 0f,
						Radius = EgoCornerRadii.All(8f),
						ZIndex = z + 1,
					});
				}
				if (sel)
				{
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = new EgoRect(tr.X + 10f, tr.Bottom - 2.2f, tr.Width - 20f, 2.2f),
						FillColor = acc,
						Radius = EgoCornerRadii.All(1.1f),
						ZIndex = z + 2,
					});
				}

				float clx = tr.X + 8f;
				if (showIc)
				{
					ui.DrawBuffer.AddImage(new EgoRect(clx, tr.Center.Y - 6.5f, 13f, 13f), ic, EgoColor.White.WithAlpha(sel ? 1f : 0.72f), default, z + 2);
					clx += 17f;
				}
				float tH = MathF.Max(tabFz + 2f, ui.MeasureText(cat.Label.AsSpan(), tabFz, bold: sel).Y);
				ui.DrawBuffer.AddText(
					new EgoRect(clx, tr.Center.Y - tH * 0.5f, MathF.Max(18f, tr.Right - clx - 6f), tH + 2f),
					ui.TextArena.Alloc(cat.Label), tabFz,
					sel ? readableAcc : (hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextMuted),
					bold: sel || hov, textAlign: showIc ? EgoAlign.Start : EgoAlign.Center,
					textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

				if (hov && ui.TryConsumePointerRelease())
				{
					if (state.ActiveCommandCategoryIdx != ci)
					{
						state.ActiveCommandCategoryIdx = ci;
						state.CompactCommandPage = 0;
					}
				}
				tx += tw + tabGap;
			}
		}

		// Clean Modern Flat-Glass Action Cards (ZERO heavy double-circled 100..605 terminal clutter!)
		float gridY = headerY + tabH + 5f;
		float availGridH = MathF.Max(42f, dockRect.Bottom - gridY - 6f);
		float actualCardH = (availGridH - gapY * (rows - 1)) / rows;
		float innerW = dockRect.Width - padX * 2f;
		float btnW = (innerW - gapX * (cols - 1)) / cols;

		int startIdx = expanded ? 0 : state.CompactCommandPage * cols;
		int visibleCount = expanded ? totalCount : Math.Min(cols, Math.Max(0, totalCount - startIdx));

		for (int vi = 0; vi < visibleCount; vi++)
		{
			int i = startIdx + vi;
			CommandButtonSnapshot cmd = activeList[i];
			int r = vi / cols;
			int c = vi % cols;
			var btnR = new EgoRect(dockRect.X + padX + c * (btnW + gapX), gridY + r * (actualCardH + gapY), btnW, actualCardH);

			ulong iconId = catCount > 0 ? state.CategoryCommandIconIds[activeCatIdx, i] : state.CommandIconIds[i];
			EgoColor accent = catCount > 0 ? state.CategoryCommandAccents[activeCatIdx, i] : state.CommandAccents[i];

			if (DrawGalgameActionCard(ui, state, EgoId.Hash("gal_cmd").Combine(activeCatIdx * 1000 + cmd.Code), btnR, cmd, iconId, accent, inputBlocked, z + 2))
			{
				state.ActionDockExpanded = false;
				cb.ExecuteCommand(cmd.Code);
			}
		}
	}

	private static bool DrawGalgameActionCard(
		EgoUi ui,
		ExplorationEgoUiState state,
		EgoId id,
		EgoRect rect,
		CommandButtonSnapshot cmd,
		ulong iconId,
		EgoColor accent,
		bool inputBlocked,
		int zIndex)
	{
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		bool canClick = cmd.Enabled && !inputBlocked;
		bool hov = canClick && rect.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		ref EgoOrbitalElemState st = ref state.Motion.Step(id, hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, 0, dt);

		float scale = st.ComputeScale();
		float sw = rect.Width * scale;
		float sh = rect.Height * scale;
		var r = new EgoRect(rect.Center.X - sw * 0.5f, rect.Center.Y - sh * 0.5f, sw, sh);

		float dimAlpha = cmd.Enabled ? 1f : 0.48f;
		EgoColor cardAccent = cmd.IsDuelPrimary ? EgoOrbitalPalette.ChampagneGold : accent;
		EgoColor bgTop = hov
			? EgoOrbitalPalette.ObsidianSelected
			: (cmd.IsDuelPrimary ? cardAccent.WithAlpha(0.14f) : EgoOrbitalPalette.ObsidianPill.WithAlpha(0.86f));
		EgoColor bgBot = hov
			? cardAccent.WithAlpha(0.20f)
			: EgoOrbitalPalette.ObsidianBot.WithAlpha(0.90f);
		EgoColor borderCol = hov
			? cardAccent
			: (cmd.IsDuelPrimary ? cardAccent.WithAlpha(0.68f) : EgoOrbitalPalette.BorderDim.WithAlpha(0.56f));

		EgoOrbitalPrimitives.DrawRoundedPanel(
			ui, r, 10f,
			bgTop.WithAlpha(bgTop.Af * dimAlpha),
			bgBot.WithAlpha(bgBot.Af * dimAlpha),
			borderCol.WithAlpha(borderCol.Af * dimAlpha),
			cardAccent,
			borderWidth: hov ? 1.35f : (cmd.IsDuelPrimary ? 1.15f : 0.9f),
			frostStrength: 0f,
			hoverProgress: st.HoverProgress,
			pressProgress: st.PressProgress,
			rippleProgress: st.RippleProgress,
			zIndex: zIndex);

		// Clean Thin Left Accent Stripe (quiet visual category cue, zero noisy circled number!)
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(r.X + 4f, r.Y + 9f, 3f, MathF.Max(12f, r.Height - 18f)),
			FillColor = cardAccent.WithAlpha((hov || cmd.IsDuelPrimary ? 0.95f : 0.65f) * dimAlpha),
			Radius = EgoCornerRadii.All(1.5f),
			ZIndex = zIndex + 1,
		});

		// Soft Rounded-Square Vector SVG Icon Pad
		float padSz = MathF.Min(30f, r.Height - 14f);
		var padR = new EgoRect(r.X + 12f, r.Center.Y - padSz * 0.5f, padSz, padSz);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = padR,
			FillColor = cardAccent.WithAlpha((hov ? 0.22f : 0.12f) * dimAlpha),
			BorderColor = cardAccent.WithAlpha(0.32f * dimAlpha),
			BorderWidth = 0.8f,
			Radius = EgoCornerRadii.All(8f),
			ZIndex = zIndex + 1,
		});
		if (iconId != 0UL)
		{
			float isz = MathF.Round(padSz * 0.56f);
			ui.DrawBuffer.AddImage(
				new EgoRect(padR.Center.X - isz * 0.5f, padR.Center.Y - isz * 0.5f, isz, isz),
				iconId, EgoColor.White.WithAlpha(dimAlpha), default, zIndex + 2);
		}

		// Crisp Two-Line Typography (Bold Title + Concise Muted Subtitle)
		float tx = padR.Right + 9f;
		float tw = MathF.Max(48f, r.Right - tx - 8f);
		bool hasSub = !string.IsNullOrEmpty(cmd.SubLabel) && r.Height >= 40f;
		float titFz = r.Height >= 46f ? 12.8f : 11.8f;
		float subFz = 10.0f;
		float titH = MathF.Max(titFz + 2f, ui.MeasureText(cmd.Label.AsSpan(), titFz, bold: true).Y);
		float subH = hasSub ? MathF.Max(subFz + 2f, ui.MeasureText(cmd.SubLabel.AsSpan(), subFz, bold: false).Y) : 0f;
		float totalTextH = hasSub ? (titH + 1f + subH) : titH;
		float ty = r.Center.Y - totalTextH * 0.5f;

		EgoColor titleCol = (cmd.IsDuelPrimary && !hov
			? EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.5f)
			: EgoOrbitalPalette.TextBright).WithAlpha(dimAlpha);
		ui.DrawBuffer.AddText(
			new EgoRect(tx, ty, tw, titH + 2f),
			ui.TextArena.Alloc(cmd.Label), titFz, titleCol,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zIndex + 2);

		if (hasSub)
		{
			ui.DrawBuffer.AddText(
				new EgoRect(tx, ty + titH + 1f, tw, subH + 2f),
				ui.TextArena.Alloc(cmd.SubLabel), subFz,
				EgoOrbitalPalette.TextMuted.WithAlpha(dimAlpha),
				bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zIndex + 2);
		}

		return hov && ui.TryConsumePointerRelease();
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
			CompactToolbarOnly = !state.VnTheaterActive,
			ResolveSpeakerAvatar = cb.ResolveSpeakerAvatarTextureId,
		};

		EgoDialogueBalloon.Render(
			ui,
			state.VnDialogue,
			box,
			vpBounds,
			inputBlocked: inputBlocked,
			actions: actions,
			baseZIndex: 20);
	}

	// =========================================================================
	// 3. Shared Compact UI Helpers (Stat Bars, Pills, Toast)
	// =========================================================================

	private static void DrawEraStatBar(EgoUi ui, EgoRect r, string label, string valueText, float ratio01, EgoColor startCol, EgoColor endCol)
	{
		var lSlice = ui.TextArena.Alloc(label);
		ui.DrawBuffer.AddText(new EgoRect(r.X, r.Y, 34f, 15f), lSlice, 10.4f, EgoOrbitalPalette.TextMuted, bold: true);

		var vSlice = ui.TextArena.Alloc(valueText);
		EgoColor valCol = startCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianTop, 4.2f);
		ui.DrawBuffer.AddText(new EgoRect(r.X + 34f, r.Y, MathF.Max(40f, r.Width - 34f), 15f), vSlice, 10.4f, valCol, bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, monospace: true);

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
		bool hov = !inputBlocked && rect.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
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

		float pillFz = drawR.Height >= 34f ? 12.6f : (drawR.Height >= 30f ? 12.0f : (drawR.Height <= 24f ? 10.4f : 11.4f));
		bool pillBold = hov || drawR.Height >= 32f;
		bool hasIcon = iconTexId != 0UL;
		bool hasLabel = !string.IsNullOrEmpty(label);
		float isz = hasIcon ? MathF.Min(16f, drawR.Height * 0.48f) : 0f;
		float iconGap = (hasIcon && hasLabel) ? 5f : 0f;
		float textMaxW = MathF.Max(14f, drawR.Width - 16f - isz - iconGap);
		EgoVec2 measuredText = hasLabel ? ui.MeasureText(label.AsSpan(), pillFz, bold: pillBold) : default;
		float measuredTextW = hasLabel ? MathF.Min(textMaxW, measuredText.X) : 0f;
		float measuredTextH = hasLabel ? MathF.Max(pillFz + 2f, measuredText.Y) : 0f;
		float groupW = isz + iconGap + measuredTextW;
		float startX = MathF.Max(drawR.X + 8f, drawR.Center.X - groupW * 0.5f);

		if (hasIcon)
		{
			ui.DrawBuffer.AddImage(new EgoRect(startX, drawR.Center.Y - isz * 0.5f, isz, isz), iconTexId, EgoColor.White, default, zIndex);
		}

		if (hasLabel)
		{
			float tx = startX + isz + iconGap;
			float availTextW = MathF.Max(14f, drawR.Right - tx - 7f);
			var lbl = ui.TextArena.Alloc(label);
			ui.DrawBuffer.AddText(
				new EgoRect(tx, drawR.Center.Y - measuredTextH * 0.5f, availTextW, measuredTextH + 2f),
				lbl,
				pillFz,
				hov ? EgoOrbitalPalette.TextBright : EgoOrbitalPalette.TextBright.WithAlpha(0.92f),
				bold: pillBold,
				textAlign: hasIcon ? EgoAlign.Start : EgoAlign.Center,
				textOverflow: EgoTextOverflow.Ellipsis,
				maxLines: 1,
				zIndex: zIndex);
		}

		return hov && ui.TryConsumePointerRelease();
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
		if (DrawCompactPill(ui, state, EgoId.Hash("inc_act_1v1"), new EgoRect(bx, by, 108f, 34f), inc.ActionLabel, CyberIcons.PackTextureId(CyberIcon.Swords, accent), accent, false, zIndex: 346))
		{
			state.ActiveIncidentModal = null;
			cb.ExecuteIncidentAction(inc, false);
		}

		if (inc.RequiresDuel && snap.LeadCompanion is not null)
		{
			bx -= 122f;
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_act_2v2"), new EgoRect(bx, by, 114f, 34f), "2v2 联手迎战", CyberIcons.PackTextureId(CyberIcon.Shield, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 346))
			{
				state.ActiveIncidentModal = null;
				cb.ExecuteIncidentAction(inc, true);
			}
		}

		if (!inc.IsInCurrentRoom && !string.IsNullOrEmpty(inc.RoomId))
		{
			bx -= 104f;
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_goto"), new EgoRect(bx, by, 96f, 34f), "前往该处", CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 346))
			{
				state.ActiveIncidentModal = null;
				cb.MoveToRoom(inc.RoomId);
			}
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_dismiss"), new EgoRect(modal.X + 20f, by, 72f, 34f), "忽略", CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false, zIndex: 346))
		{
			state.ActiveIncidentModal = null;
			cb.DismissIncident(inc.IncidentId);
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_later"), new EgoRect(modal.X + 98f, by, 68f, 34f), "稍后", CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false, zIndex: 346))
			state.ActiveIncidentModal = null;

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.ActiveIncidentModal = null;
	}
}
