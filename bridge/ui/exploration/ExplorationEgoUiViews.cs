using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>探索舞台。立绘互动、对话和事件 CG 共享同一份探索快照。</summary>
public static class ExplorationEgoUiViews
{
	private const float HalfPi = MathF.PI * 0.5f;

	public readonly record struct PortraitVisualInfo(
		ulong TextureId,
		float Aspect,
		string OutfitTag,
		string OutfitLabel,
		int AvailableOutfitCount,
		bool IsTallStanding,
		bool HasTransparency = false);

	public readonly struct Callbacks
	{
		public required Action<string> SelectTarget { get; init; }
		public required Action ToggleGroupMode { get; init; }
		public required Action<int> BrowseCast { get; init; }
		public required Action ChatWithCast { get; init; }
		public required Action<string> MoveToRoom { get; init; }
		public Action<string, string>? MoveToRoomAndFocus { get; init; }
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

		public required Action ToggleVnTheater { get; init; }
		public required Action ToggleSafeStreamMode { get; init; }
		public required Action<string> CycleNpcOutfit { get; init; }
		public required Action OpenDungeonTower { get; init; }
		public required Action OpenSpiritChamber { get; init; }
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
		public Action? OpenCgGallery { get; init; }
		public Action? OpenStoryMissions { get; init; }
		public Action? OpenStorySolo { get; init; }
		public Action? OpenAlterSphereGrid { get; init; }
		public Func<ExplorationAlterSphereView.Callbacks>? GetAlterSphereCallbacks { get; init; }
		public Action? DismissActiveEventCg { get; init; }
		public Action<string>? ShowEventCgOnStage { get; init; }
		public Action<string>? ToggleCgFavorite { get; init; }
		public Action? UnlockAllCgs { get; init; }
		public Func<string, bool, (ulong TextureId, float Aspect)>? ResolveCgTexture { get; init; }
		public Action<string>? PlaySfx { get; init; }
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
		bool drawerBlocksHeader = state.ActionDockExpanded || state.RoomRosterDrawerOpen;
		bool stageBlocked = modalBlocksBase || state.SystemMenuOpen;
		// 只有真正的台词、分支事件和 CG 覆盖探索。移动、选人和系统提示留在日志里。
		bool hasActiveEventCg = !string.IsNullOrEmpty(snap.ActiveCgId) && !string.IsNullOrEmpty(snap.ActiveCgImagePath);
		bool showDialogue = state.DialogueActive || hasActiveEventCg;
		RenderUnifiedBackdrop(ui, state, snap, w, h, in cb, airyLobbyScrim: true, suppressScrims: showDialogue, hasActiveEventCg: hasActiveEventCg);

		// Ultrawide ergonomic HUD shell: background stays 100% full-bleed while HUD centers comfortably on 21:9 / 32:9 monitors!
		float hudMaxW = MathF.Min(safeW, MathF.Max(1600f, safeH * 1.66f));
		float hudX = safeX + (safeW - hudMaxW) * 0.5f;

		bool compactViewport = safeH < 520f || hudMaxW < 1040f;
		float pad = compactViewport ? 6f : 10f;
		float topH = state.LargeText ? 66f : compactViewport ? 42f : 46f;

		var topRect = new EgoRect(hudX + pad, safeY + pad, hudMaxW - pad * 2f, topH);
		if (!showDialogue)
			RenderBlueArchiveTopHeader(ui, state, snap, topRect, modalBlocksBase || drawerBlocksHeader, in cb);

		float bodyGap = compactViewport ? 5f : 8f;
		float bodyY = showDialogue ? (safeY + pad) : (topRect.Bottom + bodyGap);
		float bodyH = MathF.Max(220f, (safeY + safeH) - bodyY - pad);

		var stageArea = new EgoRect(hudX + pad, bodyY, hudMaxW - pad * 2f, bodyH);
		if (showDialogue)
			RenderDialogueOverlay(ui, state, snap, stageArea, stageBlocked, in cb);
		else
			RenderGalgamePortraitStage(ui, state, snap, stageArea, stageBlocked, in cb);

		// 2.4 Non-blocking 3-Step First-Run Onboarding Banner (auto-dismissed once completed or skipped)
		if (!state.OnboardingDismissed && !drawerBlocksHeader && !stageBlocked && !showDialogue && !compactViewport)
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
		if (state.CgGalleryOverlayProgress > 0.01f && (state.CgGalleryOverlayOpen || !anyNewFocus))
		{
			Callbacks cbLocal = cb;
			var cgCb = new CyberCgGalleryView.Callbacks
			{
				OnClose = () => state.CgGalleryOverlayOpen = false,
				OnToggleFavorite = id => cbLocal.ToggleCgFavorite?.Invoke(id),
				OnUnlockAll = () => cbLocal.UnlockAllCgs?.Invoke(),
				OnShowOnStage = id => cbLocal.ShowEventCgOnStage?.Invoke(id),
				OnPlaySfx = sfx => cbLocal.PlaySfx?.Invoke(sfx),
				ResolveCgTexture = (path, fullRes) => cbLocal.ResolveCgTexture?.Invoke(path, fullRes) ?? (0UL, 16f / 9f),
			};
			using (ui.DrawBuffer.PushOpacityScope(state.CgGalleryOverlayProgress))
				CyberCgGalleryView.Render(ui, state.CgGalleryState, state.CgGallerySnapshot, in cgCb, baseZIndex: 345);
		}
		if (state.AlterSphereOverlayProgress > 0.01f && (state.AlterSphereOverlayOpen || !anyNewFocus) && cb.GetAlterSphereCallbacks is not null)
		{
			ExplorationAlterSphereView.Callbacks asCb = cb.GetAlterSphereCallbacks();
			using (ui.DrawBuffer.PushOpacityScope(state.AlterSphereOverlayProgress))
				ExplorationAlterSphereView.Render(ui, state, snap, w, h, in asCb);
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
					if (string.Equals(spkKey, "player", StringComparison.OrdinalIgnoreCase) || spkName.Contains("决斗者", StringComparison.Ordinal) || spkName.Contains("玩家", StringComparison.Ordinal))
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
		in Callbacks cb,
		bool airyLobbyScrim = false,
		bool suppressScrims = false,
		bool hasActiveEventCg = false)
	{
		float zoom = state.VnTheaterActive ? state.VnZoom : 1f;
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

		// Active Event CG Layer: replaces scenery backdrop with full-bleed high-res CG artwork!
		if (hasActiveEventCg && cb.ResolveCgTexture is not null)
		{
			var (cgTex, cgAspect) = cb.ResolveCgTexture(snap.ActiveCgImagePath, true);
			if (cgTex != 0UL)
			{
				var vpRect = new EgoRect(0f, 0f, w, h);
				var cameraRect = new EgoRect(w * (1f - zoom) * 0.5f, h * (1f - zoom) * 0.5f, w * zoom, h * zoom);
				float vpAspect = h > 1f ? (w / h) : (16f / 9f);
				float safeCgAspect = cgAspect > 0.1f ? cgAspect : (16f / 9f);
				float aspectDelta = MathF.Abs(vpAspect - safeCgAspect);

				ui.DrawBuffer.PushClip(vpRect);
				if (aspectDelta > 0.35f)
				{
					// Ultrawide or portrait viewport: dimmed edge fill + crisp uncropped centered CG
					EgoRect coverR = CyberCgGalleryView.ComputeAspectRect(cameraRect, safeCgAspect, cover: true);
					ui.DrawBuffer.AddImage(coverR, cgTex, EgoColor.FromFloats(0.24f, 0.26f, 0.34f, 1f), default, 0);
					EgoRect containR = CyberCgGalleryView.ComputeAspectRect(cameraRect, safeCgAspect, cover: false);
					ui.DrawBuffer.AddImage(containR, cgTex, EgoColor.White, default, 1);
				}
				else
				{
					EgoRect coverR = CyberCgGalleryView.ComputeAspectRect(cameraRect, safeCgAspect, cover: true);
					ui.DrawBuffer.AddImage(coverR, cgTex, EgoColor.White, default, 0);
				}
				ui.DrawBuffer.PopClip();
				return;
			}
		}

		// Full-bleed 16:9 anime scenery artwork (BYOD override OR 100% original Starlight City art!)
		bool useStage = state.VnTheaterActive && state.VnBackground.Length > 0;
		var (bgTex, bgAspect) = useStage
			? cb.ResolveSceneBackgroundTextureId(state.VnBackgroundDistrict, state.VnBackground)
			: cb.ResolveSceneBackgroundTextureId(snap.DistrictId, snap.RoomId);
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
			drawW *= zoom;
			drawH *= zoom;
			var bgRect = new EgoRect((w - drawW) * 0.5f, (h - drawH) * 0.5f, drawW, drawH);

			// Subtle time-of-day atmospheric color grading (bright crisp day, warm dusk, serene moonlit night)
			bool isDusk = string.Equals(snap.TimeSlotLabel, "黄昏", StringComparison.Ordinal)
				|| string.Equals(snap.TimeSlotLabel, "傍晚", StringComparison.Ordinal);
			float bright = airyLobbyScrim || suppressScrims ? 1.0f : 0.42f;
			EgoColor imgTint = snap.IsNight
				? EgoColor.FromFloats(0.58f * bright, 0.68f * bright, 0.92f * bright, 1f)
				: (isDusk
					? EgoColor.FromFloats(1.0f * bright, 0.88f * bright, 0.78f * bright, 1f)
					: EgoColor.FromFloats(0.96f * bright, 0.98f * bright, 1.0f * bright, 1f));

			ui.DrawBuffer.PushClip(new EgoRect(0f, 0f, w, h));
			ui.DrawBuffer.AddImage(bgRect, bgTex, imgTint, default, 0);
			ui.DrawBuffer.PopClip();

			// Top & bottom atmospheric readability gradients (suppressed in Pure Story / CG mode so sunlit dome shines cleanly edge-to-edge!)
			if (!suppressScrims)
			{
				bool isLightTheme = EgoOrbitalPalette.CanvasVoid.RelativeLuminance() >= 0.35f;
				EgoColor scrimBase = isLightTheme
					? EgoColor.FromRgba(32, 26, 20, 255)
					: EgoOrbitalPalette.CanvasVoid;
				float topAlpha = airyLobbyScrim
					? (isLightTheme ? 0.14f : 0.34f)
					: (isLightTheme ? 0.26f : 0.84f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(0f, 0f, w, airyLobbyScrim ? 88f : 108f),
					FillColor = scrimBase.WithAlpha(topAlpha),
					GradientEndColor = scrimBase.WithAlpha(0f),
					GradientAngleDeg = 90f,
				});

				// Bottom readability gradient (subtle in airy Blue Archive Lobby so full scenery shines; rich in Chronicle/Classic!)
				float botScrimH = airyLobbyScrim ? MathF.Min(h * 0.24f, 160f) : MathF.Min(h * 0.50f, 340f);
				float botAlpha = airyLobbyScrim
					? (isLightTheme ? 0.14f : 0.36f)
					: (isLightTheme ? 0.34f : 0.92f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(0f, h - botScrimH, w, botScrimH),
					FillColor = scrimBase.WithAlpha(0f),
					GradientEndColor = scrimBase.WithAlpha(botAlpha),
					GradientAngleDeg = 90f,
				});
			}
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


	/// <summary>
	/// Blue Archive-inspired airy segmented slanted top header for the portrait stage:
	/// bold angled dark-navy left status plate + open sunlit sky gap in center + frosted slanted resource &amp; system ribbons on right.
	/// </summary>
	private static void RenderBlueArchiveTopHeader(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect bar,
		bool inputBlocked,
		in Callbacks cb)
	{
		bool compactBar = bar.Width < (state.LargeText ? 1300f : 920f) || ui.MeasureText("人物".AsSpan(), 12f, bold: true).X * 6f + 620f > bar.Width;
		bool isLight = MainLobbyViews.Glass.RelativeLuminance() >= 0.35f;
		bool navBlocked = inputBlocked || state.SystemMenuOpen;

		EgoColor glassTop = MainLobbyViews.Glass;
		EgoColor glassBot = MainLobbyViews.Glass.WithAlpha(0.90f);
		EgoColor glassBorder = MainLobbyViews.Ocean.WithAlpha(0.34f);
		EgoColor glassText = MainLobbyViews.Ink;
		EgoColor glassDivider = MainLobbyViews.Ink.WithAlpha(0.18f);

		float stripH = MathF.Min(state.LargeText ? 50f : 40f, bar.Height - 4f);
		float stripY = bar.Y + (bar.Height - stripH) * 0.5f;
		float rx = bar.Right;

		// 1. Top-Right Utility & save and system controls
		float btnH = stripH - 6f;
		float btnY = stripY + 3f;
		string sysLabel = compactBar ? ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_top_header.sys_label") : ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_top_header.sys_label.2");
		CyberIcon sysIcon = compactBar ? CyberIcon.Menu : CyberIcon.Settings;
		float sysW = MeasureCompactPillWidth(ui, sysLabel, hasIcon: true, btnH, minW: 66f);
		float saveW = compactBar ? 0f : MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_top_header.true"), hasIcon: true, btnH, minW: 64f);
		float cgW = compactBar ? 0f : MeasureCompactPillWidth(ui, "CG", hasIcon: true, btnH, minW: 56f);
		string missions = ViewText.Get("story.nav.missions");
		string solo = ViewText.Get("story.nav.challenges");
		float tasksW = MeasureCompactPillWidth(ui, missions, true, btnH, minW: 64f);
		float soloW = MeasureCompactPillWidth(ui, solo, true, btnH, minW: 64f);
		float utilInnerW = sysW + (compactBar ? 0f : cgW + saveW + 20f);
		bool showChapters = utilInnerW + tasksW + soloW + 44f + (compactBar ? 230f : 340f) <= bar.Width;
		if (showChapters) utilInnerW += tasksW + soloW + 20f;
		float utilRibbonW = utilInnerW + 24f;
		var utilRibbon = new EgoRect(rx - utilRibbonW, stripY, utilRibbonW, stripH);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = utilRibbon,
			FillColor = glassTop,
			GradientEndColor = glassBot,
			GradientAngleDeg = 90f,
			BorderColor = glassBorder,
			BorderWidth = 1.0f,
			Chamfer = new EgoCornerRadii(12f, 0f, 0f, 0f),
			Radius = new EgoCornerRadii(0f, 8f, 8f, 4f),
			Shadow = new EgoShadow(0f, 3f, 10f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)44 : (byte)110)),
			ZIndex = 10,
		});

		float ux = utilRibbon.Right - 8f - sysW;
		var sysRect = new EgoRect(ux, btnY, sysW, btnH);
		state.SystemMenuTriggerRect = sysRect;
		if (DrawBaHeaderRibbonItem(ui, sysRect, sysLabel, sysIcon, state.SystemMenuOpen ? EgoOrbitalPalette.ElectricCyan : glassText, state.SystemMenuOpen, isLight, inputBlocked, 11))
			state.SystemMenuOpen = !state.SystemMenuOpen;

		if (!compactBar)
		{
			ux -= 5f;
			DrawBaHeaderSlash(ui, ux, stripY + 9f, stripH - 18f, glassDivider, 11);
			ux -= (5f + saveW);
			if (DrawBaHeaderRibbonItem(ui, new EgoRect(ux, btnY, saveW, btnH), ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_top_header.true"), CyberIcon.Save, EgoOrbitalPalette.ElectricCyan, false, isLight, navBlocked, 11))
				cb.SaveProgress();
		}
		if (!compactBar)
		{
			ux -= 5f;
			DrawBaHeaderSlash(ui, ux, stripY + 9f, stripH - 18f, glassDivider, 11);
			ux -= (5f + cgW);
			if (DrawBaHeaderRibbonItem(ui, new EgoRect(ux, btnY, cgW, btnH), "CG", CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold, state.CgGalleryOverlayOpen, isLight, navBlocked, 11))
				cb.OpenCgGallery?.Invoke();
		}

		if (showChapters)
		{
			ux -= 5f;
			DrawBaHeaderSlash(ui, ux, stripY + 9f, stripH - 18f, glassDivider, 11);
			ux -= 5f + soloW;
			if (DrawBaHeaderRibbonItem(ui, new EgoRect(ux, btnY, soloW, btnH), solo, CyberIcon.BookOpen, glassText, false, isLight, navBlocked, 11))
				cb.OpenStorySolo?.Invoke();
			ux -= 5f;
			DrawBaHeaderSlash(ui, ux, stripY + 9f, stripH - 18f, glassDivider, 11);
			ux -= 5f + tasksW;
			if (DrawBaHeaderRibbonItem(ui, new EgoRect(ux, btnY, tasksW, btnH), missions, CyberIcon.Award, glassText, false, isLight, navBlocked, 11))
				cb.OpenStoryMissions?.Invoke();
		}

		rx = utilRibbon.X - 8f;

		// 2. Top-Right Resource Ribbon (Stamina + DP Coins — exact Blue Archive AP / Credits frosted strip!)
		float vitFz = compactBar ? 11.4f : 12.4f;
		string stNum = state.StaminaText;
		string dpNum = state.DpText;
		float stW = ui.MeasureText(stNum.AsSpan(), vitFz, bold: true, monospace: true).X + 24f;
		float dpW = ui.MeasureText(dpNum.AsSpan(), vitFz, bold: true, monospace: true).X + 24f;
		float resW = stW + dpW + 32f;
		bool showResRibbon = (rx - bar.X) >= resW + (compactBar ? 220f : 340f);
		if (showResRibbon)
		{
			var resR = new EgoRect(rx - resW, stripY, resW, stripH);
			bool resHov = !navBlocked && resR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = resR,
				FillColor = resHov ? glassBot : glassTop,
				GradientEndColor = glassBot,
				GradientAngleDeg = 90f,
				BorderColor = resHov ? EgoOrbitalPalette.ElectricCyan : glassBorder,
				BorderWidth = resHov ? 1.25f : 1.0f,
				Chamfer = new EgoCornerRadii(12f, 0f, 0f, 0f),
				Radius = new EgoCornerRadii(0f, 8f, 8f, 4f),
				Shadow = new EgoShadow(0f, 3f, 10f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)44 : (byte)110)),
				ZIndex = 10,
			});

			EgoColor stCol = (state.StaminaRatio > 0.35f ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.AlertCrimson).EnsureReadableOn(glassTop, 4.2f);
			EgoColor dpCol = EgoOrbitalPalette.ChampagneGold.EnsureReadableOn(glassTop, 4.2f);

			float vitH = ui.MeasureText(stNum.AsSpan(), vitFz, bold: true, monospace: true).Y;
			float sx = resR.X + 16f;
			ui.DrawBuffer.AddImage(new EgoRect(sx, resR.Center.Y - 7f, 14f, 14f), CyberIcons.PackTextureId(CyberIcon.Zap, stCol), EgoColor.White, default, 11);
			ui.DrawBuffer.AddText(new EgoRect(sx + 18f, resR.Center.Y - vitH * 0.5f, stW - 14f, vitH), ui.TextArena.Alloc(stNum), vitFz, glassText, bold: true, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, monospace: true, zIndex: 11);

			float midDivX = sx + stW + 2f;
			DrawBaHeaderSlash(ui, midDivX, stripY + 9f, stripH - 18f, glassDivider, 11);

			float dx = midDivX + 10f;
			ui.DrawBuffer.AddImage(new EgoRect(dx, resR.Center.Y - 7f, 14f, 14f), CyberIcons.PackTextureId(CyberIcon.Coins, dpCol), EgoColor.White, default, 11);
			ui.DrawBuffer.AddText(new EgoRect(dx + 18f, resR.Center.Y - vitH * 0.5f, dpW - 14f, vitH), ui.TextArena.Alloc(dpNum), vitFz, glassText, bold: true, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, monospace: true, zIndex: 11);

			if (resHov && ui.TryConsumePointerRelease())
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
			}
			rx = resR.X - 12f;
		}

		// 3. Top-Left Bold Angled Dark-Navy Status Plate (exact Blue Archive "Lv. Sensei" angled top-left anchor!)
		float maxPlateW = MathF.Max(1f, MathF.Min(bar.Width * (compactBar ? 0.54f : 0.44f), rx - bar.X - 12f));
		string dateStr = compactBar ? $"{state.DayText} {state.ClockText}" : state.FullDateClockText;
		string locStr = $"{snap.CurrentCityName} · {snap.DistrictName} · {snap.RoomName}";
		float dateW = ui.MeasureText(dateStr.AsSpan(), 10.6f, bold: true).X;
		float locW = ui.MeasureText(locStr.AsSpan(), 12.6f, bold: true).X;
		float plateW = Math.Clamp(MathF.Max(dateW, locW) + 64f, MathF.Min(224f, maxPlateW), maxPlateW);
		var plateR = new EgoRect(bar.X, bar.Y, plateW, bar.Height);
		bool plateHov = !navBlocked && plateR.Contains(ui.Input.PointerPos);

		EgoColor plateTop = MainLobbyViews.Navy;
		EgoColor plateBot = EgoColor.Lerp(MainLobbyViews.Navy, MainLobbyViews.Ocean, 0.24f);
		EgoColor plateCyan = MainLobbyViews.Sky;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = plateR,
			FillColor = plateTop,
			GradientEndColor = plateBot,
			GradientAngleDeg = 105f,
			BorderColor = plateHov ? plateCyan : plateCyan.WithAlpha(0.45f),
			BorderWidth = plateHov ? 1.3f : 1.0f,
			Chamfer = new EgoCornerRadii(0f, 0f, 18f, 0f),
			Radius = new EgoCornerRadii(8f, 4f, 0f, 8f),
			Shadow = new EgoShadow(0f, 4f, 12f, 0f, EgoColor.FromRgba(4, 10, 24, 126)),
			ZIndex = 10,
		});
		// Signature Left Cyan Vertical Stripe + Bottom Stamina Micro-Gauge
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(plateR.X + 4f, plateR.Y + 7f, 3.5f, plateR.Height - 14f),
			FillColor = plateCyan,
			Radius = EgoCornerRadii.All(1.75f),
			ZIndex = 11,
		});
		float gaugeW = MathF.Max(24f, (plateR.Width - 28f) * Math.Clamp(state.StaminaRatio, 0.08f, 1f));
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(plateR.X + 12f, plateR.Bottom - 3f, plateR.Width - 28f, 2.2f),
			FillColor = EgoColor.FromRgba(255, 255, 255, 36),
			ZIndex = 11,
		});
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(plateR.X + 12f, plateR.Bottom - 3f, gaugeW, 2.2f),
			FillColor = plateCyan,
			ZIndex = 12,
		});

		float haloSz = compactBar ? 24f : 28f;
		EgoOrbitalPrimitives.DrawIconWithOrbitalHalo(
			ui, new EgoVec2(plateR.X + 14f + haloSz * 0.5f, plateR.Center.Y), haloSz, state.WeatherIconId, EgoOrbitalPalette.ChampagneGold, 0.56f, zIndex: 11);

		float tx = plateR.X + 18f + haloSz;
		float tw = MathF.Max(80f, plateR.Right - tx - 20f);
		ui.DrawBuffer.AddText(
			new EgoRect(tx, plateR.Y + (state.LargeText ? 0f : 3f), tw, state.LargeText ? 29f : 18f),
			ui.TextArena.Alloc(dateStr), 10.6f, MainLobbyViews.Highlight,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 11);
		ui.DrawBuffer.AddText(
			new EgoRect(tx, plateR.Y + (state.LargeText ? 28f : 20f), tw, state.LargeText ? 36f : 22f),
			ui.TextArena.Alloc(locStr), 12.6f, plateHov ? plateCyan : EgoColor.White,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 11);

		if (plateHov && ui.TryConsumePointerRelease())
		{
			state.CloseAllOverlays();
			state.TransitOverlayOpen = true;
		}
	}

	private static void DrawBaHeaderSlash(EgoUi ui, float x, float y, float h, EgoColor color, int zIndex)
	{
		ui.DrawBuffer.AddLine(new EgoVec2(x + 2.5f, y), new EgoVec2(x - 2.5f, y + h), 1.15f, color, zIndex);
	}

	private static bool DrawBaHeaderRibbonItem(
		EgoUi ui,
		EgoRect rect,
		string label,
		CyberIcon icon,
		EgoColor accent,
		bool active,
		bool isLight,
		bool inputBlocked,
		int zIndex)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		if (active || hov)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = rect,
				FillColor = active
					? accent.WithAlpha(isLight ? 0.20f : 0.24f)
					: (isLight ? EgoColor.FromRgba(26, 46, 76, 18) : EgoColor.FromRgba(255, 255, 255, 22)),
				Radius = EgoCornerRadii.All(7f),
				ZIndex = zIndex,
			});
		}

		EgoColor fg = active
			? accent
			: (isLight ? MainLobbyViews.Ink : EgoOrbitalPalette.TextBright);
		EgoColor icCol = active || hov
			? accent.EnsureReadableOn(isLight ? EgoColor.White : EgoOrbitalPalette.ObsidianTop, 3.8f)
			: fg.WithAlpha(0.88f);

		float icSz = 14f;
		var textSize = ui.MeasureText(label.AsSpan(), 11.6f, bold: true);
		float textW = textSize.X;
		float contentW = icSz + 5f + textW;
		float cx = rect.Center.X - contentW * 0.5f;
		ui.DrawBuffer.AddImage(new EgoRect(cx, rect.Center.Y - icSz * 0.5f, icSz, icSz), CyberIcons.PackTextureId(icon, icCol), EgoColor.White, default, zIndex + 1);
		ui.DrawBuffer.AddText(
			new EgoRect(cx + icSz + 5f, rect.Center.Y - textSize.Y * 0.5f, textW + 6f, textSize.Y),
			ui.TextArena.Alloc(label), 11.6f, fg, bold: true, textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, zIndex: zIndex + 1);

		return hov && ui.TryConsumePointerRelease();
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

		// Count rows dynamically: Compact includes 人物/情报/CG/回顾/卡店/天穹塔/存档 + system rows; Desktop includes CG + 天穹塔 + 回顾 + 速报 + System rows
		int navRows = compactBar ? 8 : 4;
		int sysRows = 7; // 游戏设置 + 安心模式 + 画质 + 减弱动效 + 主题切换 + 快捷键指南 + 返回大厅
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
			float half = (rw - 4f) * 0.5f;
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, half, rowH), ViewText.Get("story.nav.missions"), "J",
				CyberIcons.PackTextureId(CyberIcon.Award, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
				cb.OpenStoryMissions?.Invoke();
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad + half + 4f, ry, half, rowH), ViewText.Get("story.nav.challenges"), "U",
				CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
				cb.OpenStorySolo?.Invoke();
			ry += rowH + rowGap;
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover"), state.MasterHeaderText, CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.PlayerSheetOverlayOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.2"), ViewText.Format("ui.exploration.exploration_ego_ui.top_system_menu_popover.3", ("value", $"{(snap.AllRosterNpcs?.Count ?? snap.PresentNpcs.Count)}")), CyberIcons.PackTextureId(CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit), EgoOrbitalPalette.RoseOrbit, z + 2))
			{
				state.CloseAllOverlays();
				if (string.IsNullOrWhiteSpace(state.DossierSelectedNpcId) && snap.FocusedTarget is not null)
					state.DossierSelectedNpcId = snap.FocusedTarget.Id;
				state.DossierActiveTab = 0;
				state.CharInfoOverlayOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.4"), ViewText.Format("ui.exploration.exploration_ego_ui.top_system_menu_popover.5", ("count", state.VnDialogue.Backlog.Count)), CyberIcons.PackTextureId(CyberIcon.ScrollText, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.VnDialogue.BacklogOpen = true;
				return;
			}
			ry += rowH + rowGap;

			string cgSubC = snap.TotalCgCount > 0 ? $"{snap.UnlockedCgCount}/{snap.TotalCgCount}" : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.cg_sub_c");
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.6"), cgSubC, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenCgGallery?.Invoke();
				return;
			}
			ry += rowH + rowGap;

			string shopSub = snap.ShopIsOpen && snap.ShopCustomerCount > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui.top_system_menu_popover.shop_sub", ("shop_customer_count", snap.ShopCustomerCount)) : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.shop_sub.2");
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.7"), shopSub, CyberIcons.PackTextureId(CyberIcon.Crown, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenCardShop();
				return;
			}
			ry += rowH + rowGap;

			bool towerActiveC = state.DungeonSnapshot is { HasActiveRun: true };
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), towerActiveC ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.8") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.9"), towerActiveC ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.10") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.11"), CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenDungeonTower();
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.12"), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.13"), CyberIcons.PackTextureId(CyberIcon.Save, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.SaveProgress();
				return;
			}
			ry += rowH + rowGap;
		}
		else
		{
			string cgSubD = snap.TotalCgCount > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui.top_system_menu_popover.cg_sub_d", ("unlocked_cg_count", snap.UnlockedCgCount), ("total_cg_count", snap.TotalCgCount)) : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.cg_sub_c");
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.6"), cgSubD, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenCgGallery?.Invoke();
				return;
			}
			ry += rowH + rowGap;

			bool towerActive = state.DungeonSnapshot is { HasActiveRun: true };
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), towerActive ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.8") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.9"), towerActive ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.10") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.11"), CyberIcons.PackTextureId(CyberIcon.Swords, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.SystemMenuOpen = false;
				cb.OpenDungeonTower();
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.4"), ViewText.Format("ui.exploration.exploration_ego_ui.top_system_menu_popover.5", ("count", state.VnDialogue.Backlog.Count)), CyberIcons.PackTextureId(CyberIcon.ScrollText, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, z + 2))
			{
				state.CloseAllOverlays();
				state.VnDialogue.BacklogOpen = true;
				return;
			}
			ry += rowH + rowGap;

			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.14"), snap.StorytellerShortLabel, CyberIcons.PackTextureId(CyberIcon.Zap, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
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

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.15"), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.16"), CyberIcons.PackTextureId(CyberIcon.Settings, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
		{
			state.SystemMenuOpen = false;
			cb.OpenGameSettings?.Invoke();
			return;
		}
		ry += rowH + rowGap;

		{
			EgoColor safeCol = state.SafeStreamMode ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.RoseOrbit;
			if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.17"), state.SafeStreamMode ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.18") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.19"), CyberIcons.PackTextureId(CyberIcon.Shield, safeCol), safeCol, z + 2))
			{
				cb.ToggleSafeStreamMode();
			}
			ry += rowH + rowGap;
		}

		EgoColor fxCol = state.LowEffectsMode ? EgoOrbitalPalette.TextMuted : EgoOrbitalPalette.ChampagneGold;
		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.20"), state.LowEffectsMode ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.21") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.22"), CyberIcons.PackTextureId(CyberIcon.Zap, fxCol), fxCol, z + 2))
		{
			cb.ToggleLowEffects();
		}
		ry += rowH + rowGap;

		bool rmOn = EgoProThemes.GlobalReducedMotion;
		EgoColor rmCol = rmOn ? EgoOrbitalPalette.EmeraldGlow : EgoOrbitalPalette.TextMuted;
		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.23"), rmOn ? ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.18") : ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.24"), CyberIcons.PackTextureId(CyberIcon.Eye, rmCol), rmCol, z + 2))
		{
			EgoProThemes.SetReducedMotion(!rmOn, showToast: true, persist: true);
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.25"), EgoProThemes.Current.Name, CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, z + 2))
		{
			EgoProThemes.CycleNext(showToast: true, persist: true);
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.26"), "F1 / ?", CyberIcons.PackTextureId(CyberIcon.Info, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, z + 2))
		{
			state.SystemMenuOpen = false;
			state.CloseAllOverlays();
			state.ShortcutHelpOverlayOpen = true;
			return;
		}
		ry += rowH + rowGap;

		if (DrawSystemMenuRow(ui, new EgoRect(popRect.X + pad, ry, rw, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.27"), ViewText.Get("ui.exploration.exploration_ego_ui.top_system_menu_popover.28"), CyberIcons.PackTextureId(CyberIcon.Home, EgoOrbitalPalette.TextBright), EgoOrbitalPalette.BorderDim, z + 2))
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
			var emptySlice = ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui.era_story_terminal.empty_slice"));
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
	///. Clicking opens the speaker's dossier or player sheet!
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
			FillColor = CyberTokens.BgInputDark,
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

		float transitBtnW = MathF.Min(r.Width * 0.42f, MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui.era3x3_tile_map_card.true"), hasIcon: true, hdrBtnH, minW: showCollapseToggle ? 70f : 82f));
		rx -= transitBtnW;
		if (DrawCompactPill(ui, state, EgoId.Hash("map_transit"), new EgoRect(rx, hdrBtnY, transitBtnW, hdrBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.era3x3_tile_map_card.true"), CyberIcons.PackTextureId(CyberIcon.Map, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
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
		string countBadge = ViewText.Format("ui.exploration.exploration_ego_ui.era3x3_tile_map_card.count_badge", ("room_count", roomCount));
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
		bool compactStage = area.Height < 520f;
		bool isLight = MainLobbyViews.Glass.RelativeLuminance() >= 0.35f;
		// 角色同台区域固定居中。系统入口在顶部，人物和地图随探索放在底部。
		bool drawerOpen = state.ActionDockExpanded;
		bool rosterOpen = state.RoomRosterDrawerOpen && snap.PresentNpcs.Count > 0;
		bool stageBlocked = inputBlocked || drawerOpen || rosterOpen || state.CastDragging;

		float stageTop = area.Y + (compactStage ? 2f : 4f);
		float dockH = (compactStage ? 56f : 66f) + (state.LargeText ? 10f : 0f);
		float heroW = (compactStage ? 152f : 194f) + (state.LargeText ? 36f : 0f);
		float heroH = dockH;
		float clockStripH = 0f;
		float bottomReserve = state.SideRailCollapsed ? 10f : (dockH + 8f);
		float sideY = stageTop;

		// Iconic Blue Archive top-right square Pure-View / Hide-UI button (⤢)
		float cgBtnW = 44f;
		float cgBtnH = 40f;
		var cgBtnR = new EgoRect(area.Right - cgBtnW, sideY, cgBtnW, cgBtnH);
		if (DrawBaSquareUtilityIcon(ui, cgBtnR, CyberIcon.Eye, isLight, stageBlocked, 18))
		{
			state.ActionDockExpanded = false;
			state.RoomRosterDrawerOpen = false;
			state.PortraitActionMenuNpcId = "";
			state.VnDialogue.UiHidden = true;
			return;
		}

		// 通知与同室名单共用顶行。它们只裁减头像数量，不参与立绘布局。
		float alertRight = cgBtnR.X - 10f;
		float alertSpace = MathF.Max(0, alertRight - area.X - (state.LargeText ? 440f : 280f));
		int incCount = Math.Min(snap.Incidents.Count, alertSpace >= 510f ? 2 : alertSpace >= 96f ? 1 : 0);
		float incW = incCount == 0 ? 0f : MathF.Min(250f, alertSpace / incCount - 8f);
		var input = ui.Input;
		float dt = input.DeltaTime > 0f ? input.DeltaTime : (1f / 120f);
		for (int i = 0; i < incCount; i++)
		{
			ExplorationIncidentSnapshot inc = snap.Incidents[i];
			EgoColor iCol = state.IncidentColors[i];
			var cr = new EgoRect(alertRight - incW, sideY, incW, cgBtnH);
			bool hov = !stageBlocked && cr.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
			state.Motion.Step(EgoId.Hash("gal_inc").Combine(i), hov, hov && input.PointerDown, hov && input.PointerPressed, 0.5f, 0.5f, i, dt);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = (hov ? EgoOrbitalPalette.ObsidianPillAlt : EgoOrbitalPalette.ObsidianPill).WithAlpha(0.86f),
				BorderColor = hov ? iCol : iCol.WithAlpha(0.54f),
				BorderWidth = 1.0f,
				Chamfer = new EgoCornerRadii(10f, 0f, 0f, 0f),
				Radius = new EgoCornerRadii(0f, 7f, 7f, 4f),
				ZIndex = 16,
			});
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = new EgoRect(cr.Right - 4f, cr.Y + 5f, 3f, cr.Height - 10f),
				FillColor = iCol,
				Radius = EgoCornerRadii.All(1.5f),
				ZIndex = 17,
			});
			ui.DrawBuffer.AddImage(
				new EgoRect(cr.X + 12f, cr.Center.Y - 6f, 12f, 12f),
				CyberIcons.PackTextureId(CyberIcon.Zap, iCol.EnsureReadableOn(EgoOrbitalPalette.ObsidianPill, 4.2f)),
				EgoColor.White, default, 17);
			ui.DrawBuffer.AddText(
				new EgoRect(cr.X + 28f, cr.Y, cr.Width - 38f, cr.Height),
				ui.TextArena.Alloc(inc.Title), 10.8f, EgoOrbitalPalette.TextBright, bold: true,
				textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 17);

			if (hov && ui.TryConsumePointerRelease())
				state.OpenIncidentModal(inc);
			alertRight = cr.X - 8f;
		}

		// 2B. Top-Left Same-Room Character Avatar Chips + Blue Archive Floating Icon Cluster!
		float minimapGuardX = cgBtnR.X - 14f;
		float minimapGuardBottomY = stageTop + cgBtnH + 6f;
		float topRosterH = 40f;
		float topRosterMaxW = MathF.Max(140f, alertRight - area.X - 4f);
		var topRosterRect = new EgoRect(area.X, stageTop, topRosterMaxW, topRosterH);
		RenderGalTopLeftRosterBar(ui, state, snap, topRosterRect, stageBlocked, in cb);

		// 左侧只保留日志和图鉴。
		float floatIconsTop = (snap.PresentNpcs.Count > 0 ? topRosterRect.Bottom + 10f : stageTop + 4f);
		RenderBlueArchiveLeftFloatingIcons(ui, state, area.X, floatIconsTop, compactStage, isLight, stageBlocked);

		// 2C. Full-Height Unobstructed Standing Portrait Theater (grounded behind translucent bottom dock!)
		float theaterTop = stageTop + (snap.PresentNpcs.Count > 0 ? topRosterH + 8f : 6f);
		float theaterBottom = area.Bottom - 2f;
		float theaterH = MathF.Max(0f, theaterBottom - theaterTop);
		float portraitSideMargin = compactStage ? 36f : 48f;
		var theaterRect = new EgoRect(area.X + portraitSideMargin, theaterTop, MathF.Max(220f, area.Width - portraitSideMargin * 2f), theaterH);
		float popoverBottomLimit = area.Bottom - MathF.Max(dockH, heroH + clockStripH) - 10f;
		var bottomUiGuard = new EgoRect(area.X, area.Bottom - dockH - 4f, area.Width, dockH + 8f);
		bool pointerInBottomUi = bottomUiGuard.Contains(input.PointerPos) ||
			new EgoRect(area.Right - heroW - 4f, area.Bottom - heroH - clockStripH - 12f, heroW + 8f, heroH + clockStripH + 16f).Contains(input.PointerPos);

		if (state.CastRoom != snap.RoomId)
		{
			state.CastRoom = snap.RoomId;
			state.DragCards = 0;
			state.CastDragging = false;
			state.CastOffset = 0;
		}
		// 只浏览同室角色不会改动互动名单。明确选人后按选择顺序展示。
		bool showCast = snap.IsGroupInteractionMode || (!state.SoloPortrait && snap.PresentNpcs.Count > 1 && state.PortraitActionMenuNpcId.Length == 0);
		if (!state.ShowBacklogHistory && theaterH >= 52f && showCast)
		{
			var pool = snap.IsGroupInteractionMode ? InteractionCast(snap) : snap.PresentNpcs.ToList();
			int selectedCount = pool.Count;
			if (snap.IsGroupInteractionMode)
				pool.AddRange(snap.PresentNpcs.Where(n => snap.InteractionMemberIds?.Contains(n.Id) != true));
			int total = pool.Count;
			if (total == 0) return;
			state.CastOffset %= total;
			var cast = new List<TargetNpcSnapshot>(3);
			int count = Math.Min(3, total);
			int steps = (int)MathF.Floor(state.DragCards);
			int first = (state.CastOffset + steps % total + total) % total;
			for (int i = 0; i < count; i++) cast.Add(pool[(first + i) % total]);
			state.VisibleCast = cast.Select(n => n.Id).ToArray();
			bool tallStage = theaterH > area.Width * 1.3f;
			float inset = tallStage ? 0f : compactStage ? 72f : 106f;
			float left = theaterRect.X + inset;
			float right = theaterRect.Right - inset;
			float top = tallStage ? MathF.Max(floatIconsTop + 96f, minimapGuardBottomY + 12f) : theaterTop;
			float usableH = MathF.Max(140f, theaterBottom - top - dockH - 74f);
			float groupH = tallStage ? MathF.Min(usableH, 1520f) : usableH;
			var groupArea = new EgoRect(left, top + (usableH - groupH) * 0.5f, MathF.Max(180f, right - left), groupH);
			state.SwipeBounds = groupArea;
			state.SwipeStride = groupArea.Width * (tallStage ? 0.5f : count == 2 ? 0.38f : 0.325f);
			if (state.CastDragging) ui.DrawBuffer.PushClip(groupArea);
			RenderVnStageCastPortraits(ui, state, cast, groupArea, false, in cb, tapToChat: !stageBlocked, browsing: true,
				incoming: state.CastDragging ? pool[(first + count) % total] : null);
			if (state.CastDragging) ui.DrawBuffer.PopClip();
			if (total > cast.Count)
			{
				float arrowY = groupArea.Center.Y - 30f;
				if (DrawStageCarouselArrow(ui, new EgoRect(area.X + 2f, arrowY, 48f, 60f), CyberIcon.ChevronLeft, stageBlocked)) cb.BrowseCast(-1);
				if (DrawStageCarouselArrow(ui, new EgoRect(area.Right - 50f, arrowY, 48f, 60f), CyberIcon.ChevronRight, stageBlocked)) cb.BrowseCast(1);
			}
			float y = groupArea.Bottom + 8f;
			float buttonW = MathF.Min((area.Width - 16f) / 3f, state.LargeText ? 204f : 150f);
			float x = Math.Clamp(groupArea.Center.X - buttonW * 1.5f - 8f, area.X, MathF.Max(area.X, area.Right - buttonW * 3f - 16f));
			if (DrawCompactPill(ui, state, EgoId.Hash("group_chat"), new EgoRect(x, y, buttonW, 48f),
				ViewText.Format("ui.exploration.exploration_ego_ui.galgame_portrait_stage", ("value", $"{(snap.IsGroupInteractionMode ? selectedCount : cast.Count)}")), CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.ElectricCyan, stageBlocked, 22))
				cb.ChatWithCast();
			if (DrawCompactPill(ui, state, EgoId.Hash("group_manage"), new EgoRect(x + buttonW + 8f, y, buttonW, 48f),
				ViewText.Get("ui.exploration.exploration_ego_ui.galgame_portrait_stage.2"), CyberIcons.PackTextureId(CyberIcon.Settings, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, stageBlocked, 22))
				cb.ToggleGroupMode();
			if (DrawCompactPill(ui, state, EgoId.Hash("solo_view"), new EgoRect(x + 2f * (buttonW + 8f), y, buttonW, 48f),
				ViewText.Get("ui.exploration.exploration_ego_ui.galgame_portrait_stage.3"), CyberIcons.PackTextureId(CyberIcon.UserRound, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, stageBlocked, 22))
			{
				state.SoloPortrait = true;
				cb.SelectTarget(cast[0].Id);
			}
		}
		else if (!state.ShowBacklogHistory && theaterH >= 52f)
		{
			state.VisibleCast = [];
			state.SwipeBounds = new EgoRect(theaterRect.X, theaterRect.Y, theaterRect.Width, MathF.Max(0, theaterRect.Height - dockH - 12f));
			state.SwipeStride = Math.Clamp(theaterRect.Width * 0.34f, 160f, 420f);
			if (state.SoloPortrait && snap.PresentNpcs.Count > 1 &&
				DrawCompactPill(ui, state, EgoId.Hash("cast_view"), new EgoRect(area.X + 4f, popoverBottomLimit - 56f, 144f, 48f),
				ViewText.Get("ui.exploration.exploration_ego_ui.galgame_portrait_stage.4"), CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, stageBlocked, 22))
			{
				state.SoloPortrait = false;
				state.PortraitActionMenuNpcId = "";
			}
			RenderGalgameTheaterPortraits(
				ui, state, snap, theaterRect, stageBlocked || pointerInBottomUi, in cb,
				minimapGuardX: minimapGuardX,
				minimapGuardBottomY: minimapGuardBottomY,
				popoverBottomLimit: popoverBottomLimit,
				bottomUiClearance: bottomReserve,
				useEdgeArrows: true,
				edgeArrowBounds: area);
		}

		// 2D. Bottom Edge: Blue Archive Razor-Slim Frosted Horizontal Dock + Bottom-Right Slanted Hero CTA ([行动总览])
		if (state.ShowBacklogHistory)
		{
			float logW = MathF.Min(1120f, area.Width - 32f);
			float logH = compactStage ? Math.Clamp(area.Height * 0.62f, 180f, 260f) : Math.Clamp(area.Height * 0.56f, 280f, 440f);
			var logR = new EgoRect(area.Center.X - logW * 0.5f, area.Bottom - dockH - logH - 12f, logW, logH);
			RenderEraStoryTerminal(ui, state, snap, logR, stageBlocked, in cb);
		}

		RenderBlueArchiveBottomDockAndHeroCta(ui, state, snap, area, dockH, heroW, heroH, clockStripH, compactStage, isLight, stageBlocked, in cb);

		// 2F. Expandable Same-Room Roster Popover (drops downward cleanly from Top-Left Roster Bar!)
		if (rosterOpen)
			RenderRoomRosterDrawer(ui, state, snap, topRosterRect, area, inputBlocked, in cb);
	}

	private static void RenderGalTopLeftRosterBar(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect bar,
		bool inputBlocked,
		in Callbacks cb)
	{
		int totalNpcs = snap.PresentNpcs.Count;
		if (totalNpcs == 0)
			return;

		const int z = 14;
		float lx = bar.X;
		const float gap = 6f;

		string rosterLbl = snap.PartyCount > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui.gal_top_left_roster_bar.roster_lbl", ("total_npcs", totalNpcs), ("party_count", snap.PartyCount)) : ViewText.Format("ui.exploration.exploration_ego_ui.gal_top_left_roster_bar.roster_lbl.2", ("total_npcs", totalNpcs));
		CyberIcon rosterIc = state.RoomRosterDrawerOpen ? CyberIcon.ChevronUp : CyberIcon.Users;
		float rosterW = MeasureCompactPillWidth(ui, rosterLbl, hasIcon: true, bar.Height, minW: 84f);
		if (DrawCompactPill(ui, state, EgoId.Hash("gtl_roster"), new EgoRect(lx, bar.Y, rosterW, bar.Height), rosterLbl, CyberIcons.PackTextureId(rosterIc, state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.SoftCyan), state.RoomRosterDrawerOpen ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.BorderDim, inputBlocked, zIndex: z))
		{
			state.ActionDockExpanded = false;
			state.PortraitActionMenuNpcId = "";
			state.RoomRosterDrawerOpen = !state.RoomRosterDrawerOpen;
			state.RoomRosterDrawerScroll = 0f;
		}
		lx += rosterW + gap;

		if (totalNpcs >= 2 || snap.IsGroupInteractionMode)
		{
			string groupLabel = snap.IsGroupInteractionMode ? ViewText.Format("ui.exploration.exploration_ego_ui.gal_top_left_roster_bar.group_label", ("value", snap.InteractionMemberIds?.Count)) : ViewText.Get("ui.exploration.exploration_ego_ui.gal_top_left_roster_bar.group_label.2");
			float groupW = MeasureCompactPillWidth(ui, groupLabel, true, bar.Height, minW: 106f);
			var color = snap.IsGroupInteractionMode ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.ElectricCyan;
			if (DrawCompactPill(ui, state, EgoId.Hash("gtl_group"), new EgoRect(lx, bar.Y, groupW, bar.Height),
				groupLabel, CyberIcons.PackTextureId(CyberIcon.Users, color), color, inputBlocked, zIndex: z))
				cb.ToggleGroupMode();
			lx += groupW + gap;
		}

		float avSz = MathF.Max(18f, bar.Height - 8f);
		int maxChips = bar.Width >= 560f ? 5 : 3;
		int first = 0;
		for (int k = 0; k < totalNpcs; k++)
			if (snap.PresentNpcs[k].IsSelected) { first = Math.Max(0, k - 1); break; }
		for (int i = first; i < Math.Min(totalNpcs, first + maxChips); i++)
		{
			TargetNpcSnapshot npc = snap.PresentNpcs[i];
			bool isSel = snap.IsGroupInteractionMode ? snap.InteractionMemberIds?.Contains(npc.Id) == true : npc.IsSelected;
			float chipW = MathF.Min(112f, MeasureAvatarChipWidth(ui, npc.ShortName, 11.0f, avSz, denseCrowd: false, selected: isSel));
			if (lx + chipW > bar.Right)
				break;

			var cr = new EgoRect(lx, bar.Y, chipW, bar.Height);
			EgoColor ac = i < state.PresentNpcColors.Length ? state.PresentNpcColors[i] : EgoOrbitalPalette.ElectricCyan;
			bool hov = !inputBlocked && cr.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cr,
				FillColor = isSel ? MainLobbyViews.Ocean : (hov ? MainLobbyViews.HoverIce : MainLobbyViews.Glass),
				BorderColor = isSel || hov ? ac : ac.WithAlpha(0.42f),
				BorderWidth = isSel ? 1.4f : 0.95f,
				Radius = EgoCornerRadii.All(bar.Height * 0.5f),
				ZIndex = z,
			});

			ulong avTex = cb.ResolveAvatarTextureId(npc.Id);
			var avR = new EgoRect(cr.X + 4f, cr.Center.Y - avSz * 0.5f, avSz, avSz);
			if (avTex != 0UL)
				ui.DrawBuffer.AddImage(avR, avTex, EgoColor.White, EgoCornerRadii.All(avSz * 0.5f), z + 1);
			else
				ui.DrawBuffer.AddText(avR, ui.TextArena.Alloc(npc.Monogram), 10.5f, ac.EnsureReadableOn(isSel ? MainLobbyViews.Ocean : MainLobbyViews.Glass, 4.5f), bold: true, textAlign: EgoAlign.Center, zIndex: z + 1);

			float nameH = ui.MeasureText(npc.ShortName.AsSpan(), 11f, bold: isSel).Y;
			ui.DrawBuffer.AddText(
				new EgoRect(avR.Right + 5f, cr.Center.Y - nameH * 0.5f, MathF.Max(22f, cr.Right - avR.Right - 10f), nameH),
				ui.TextArena.Alloc(npc.ShortName), 11.0f, isSel ? CyberTokens.TextOnAccent : MainLobbyViews.Ink,
				bold: isSel, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);

			if (hov && ui.TryConsumePointerRelease())
			{
				state.ActionDockExpanded = false;
				state.RoomRosterDrawerOpen = false;
				if (!isSel || snap.IsGroupInteractionMode)
				{
					state.PortraitActionMenuNpcId = "";
					cb.SelectTarget(npc.Id);
				}
				else
				{
					state.PortraitActionMenuNpcId = string.Equals(state.PortraitActionMenuNpcId, npc.Id, StringComparison.Ordinal) ? "" : npc.Id;
				}
			}
			lx += chipW + 5f;
		}
	}

	private static void RenderDialogueOverlay(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool inputBlocked,
		in Callbacks cb)
	{
		bool compactStage = area.Height < 520f;
		bool hasActiveEventCg = !string.IsNullOrEmpty(snap.ActiveCgId) && !string.IsNullOrEmpty(snap.ActiveCgImagePath);

		// 0. Pure CG Viewing Mode (Hide-UI button / key): 100% unobstructed scenery / Event CG!
		if (state.VnDialogue.UiHidden)
		{
			if (!hasActiveEventCg)
			{
				var fullTheater = new EgoRect(area.X + 8f, area.Y + 4f, area.Width - 16f, area.Height - 4f);
				var cast = state.VnTheaterActive ? ResolveVnStageCast(state, snap)
					: snap.IsGroupInteractionMode ? InteractionCast(snap) : null;
				if (cast is { Count: > 0 })
					RenderVnStageCastPortraits(ui, state, cast, fullTheater, false, in cb);
				else RenderGalgameTheaterPortraits(
					ui, state, snap, fullTheater, inputBlocked: true, in cb,
					showBondCardOverride: false, singleFocusOnly: false,
					hideBottomNameplates: true);
			}

			// Subtle restore pill in top-right corner + click anywhere to restore
			float restW = MeasureCompactPillWidth(ui, ViewText.Get("ui.exploration.exploration_ego_ui.dialogue_overlay.true"), hasIcon: true, 30f, minW: 88f);
			var restR = new EgoRect(area.Right - restW, area.Y + 4f, restW, 30f);
			bool restClicked = DrawCompactPill(ui, state, EgoId.Hash("gal_cg_restore"), restR, ViewText.Get("ui.exploration.exploration_ego_ui.dialogue_overlay.true"), CyberIcons.PackTextureId(CyberIcon.Eye, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked, zIndex: 40);
			if (restClicked || (!inputBlocked && ui.TryConsumePointerRelease()))
				state.VnDialogue.UiHidden = false;
			return;
		}

		// 对话和剧情只占用一个临时层，结束后保留地图、角色与行动分页。
		if (state.DialogueActive)
		{
			RenderBlueArchiveStoryStage(ui, state, snap, area, compactStage, inputBlocked, in cb, hasActiveEventCg: hasActiveEventCg);
			return;
		}

		// 1.5 Dedicated Full-Screen Event CG Showcase (when projected from CG Gallery or after closing dialogue while CG stays active)
		if (hasActiveEventCg)
		{
			float topBtnH = 42f;
			string badgeLbl = string.IsNullOrWhiteSpace(snap.ActiveCgTitle) ? ViewText.Get("ui.exploration.exploration_ego_ui.dialogue_overlay.badge_lbl") : $"✦ CG · {snap.ActiveCgTitle}";
			float badgeW = MathF.Min(area.Width * 0.56f, MathF.Max(140f, ui.MeasureText(badgeLbl.AsSpan(), 12.6f, bold: true).X + 28f));
			var badgeR = new EgoRect(area.X, area.Y + 2f, badgeW, topBtnH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = badgeR,
				FillColor = EgoColor.FromRgba(8, 14, 28, 206),
				BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.70f),
				BorderWidth = 1.1f,
				Radius = EgoCornerRadii.All(10f),
				ZIndex = 48,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(badgeR.X + 12f, badgeR.Y + (topBtnH - 18f) * 0.5f, badgeR.Width - 24f, 20f),
				ui.TextArena.Alloc(badgeLbl), 12.6f, EgoOrbitalPalette.ChampagneGold,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 49);

			float rx = area.Right;
			float closeW = MathF.Max(82f, MathF.Ceiling(ui.MeasureText("收起 CG".AsSpan(), 13.0f, bold: true).X + 28f));
			rx -= closeW;
			if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, closeW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.dialogue_overlay.true.2"), activeGold: true, inputBlocked, 50))
			{
				cb.DismissActiveEventCg?.Invoke();
				return;
			}
			float hideW = MathF.Max(68f, MathF.Ceiling(ui.MeasureText("纯净 H".AsSpan(), 13.0f, bold: true).X + 26f));
			rx -= (hideW + 8f);
			if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, hideW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.dialogue_overlay.false"), activeGold: false, inputBlocked, 50))
			{
				state.VnDialogue.UiHidden = true;
				return;
			}

			if (!string.IsNullOrWhiteSpace(snap.ActiveCgCaption))
			{
				float capW = MathF.Min(760f, area.Width - 32f);
				var capR = new EgoRect(area.Center.X - capW * 0.5f, area.Bottom - 54f, capW, 44f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = capR,
					FillColor = EgoColor.FromRgba(6, 11, 22, 204),
					BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.45f),
					BorderWidth = 1f,
					Radius = EgoCornerRadii.All(12f),
					ZIndex = 48,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(capR.X + 16f, capR.Y + 12f, capR.Width - 32f, 22f),
					ui.TextArena.Alloc(snap.ActiveCgCaption), 13.4f, EgoColor.FromHex("#F4FAFF"),
					bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 49);
			}
			return;
		}
	}

	private static void RenderBlueArchiveStoryStage(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		bool compactStage,
		bool inputBlocked,
		in Callbacks cb,
		bool hasActiveEventCg = false)
	{
		if (state.VnDialogue.CurrentLine is null)
			state.SyncLatestNarrativeToVn(snap, forceInstant: true);

		bool hasActiveChoices = !state.IsNvlOverlayOpen && !state.VnDialogue.IsTyping && state.VnDialogue.CurrentLine is { Responses.Count: > 0 };
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float textLine = ui.MeasureText("正文".AsSpan(), compactStage ? 16f : 20f).Y;
		float nameLine = ui.MeasureText("角色".AsSpan(), compactStage ? 20f : 25f, bold: true).Y;
		float desiredH = MathF.Max(compactStage ? 158f : 204f, nameLine + textLine * 3.6f + (compactStage ? 38f : 56f));
		float scrimH = ui.Input.SafeArea.Bottom + MathF.Min(area.Height * 0.49f, desiredH);

		// 1. Standing Portrait Stage (automatically suppressed when a Full-Screen Event CG is playing!):
		if (!hasActiveEventCg)
		{
			// When VN Theater is active, render ONLY the scene's participating cast (e.g. Tushan 3 Sisters) in stable Galgame positions —
			// NEVER unrelated bystanders standing in the current room!
			List<TargetNpcSnapshot>? vnCast = state.VnTheaterActive ? ResolveVnStageCast(state, snap)
				: snap.IsGroupInteractionMode ? InteractionCast(snap)
				: snap.FocusedTarget is { } focus ? [focus] : null;
			bool useVnCastStage = vnCast is { Count: > 0 };

			bool focusIsTransparent = false;
			if (useVnCastStage)
			{
				for (int ci = 0; ci < vnCast!.Count; ci++)
				{
					if (cb.ResolvePortraitInfo(vnCast[ci]).HasTransparency)
					{
						focusIsTransparent = true;
						break;
					}
				}
			}
			else if (snap.FocusedTarget is { } sft)
			{
				focusIsTransparent = cb.ResolvePortraitInfo(sft).HasTransparency;
			}
			float opaqueStageBottom = MathF.Max(area.Y + 190f, vpH - scrimH - 12f);
			var stageRect = focusIsTransparent
				? new EgoRect(8f, area.Y + 6f, MathF.Max(320f, vpW - 16f), MathF.Max(240f, vpH - (area.Y + 6f)))
				: new EgoRect(area.X + 24f, area.Y + 40f, area.Width - 48f, MathF.Max(180f, opaqueStageBottom - (area.Y + 40f)));

			if (useVnCastStage)
				RenderVnStageCastPortraits(ui, state, vnCast!, stageRect, singleSpeakerOnly: false, in cb);
			else
				RenderGalgameTheaterPortraits(ui, state, snap, stageRect, inputBlocked: true, in cb,
					showBondCardOverride: false, singleFocusOnly: false,
					dimNonFocused: true, hideBottomNameplates: true);
		}

		// 选项固定在对白与工具栏之间。出现选择时保留同台角色和镜头位置。
		if (hasActiveChoices && !state.VnDialogue.BacklogOpen)
		{
			float choiceW = MathF.Min(850f, area.Width - 28f);
			float top = area.Y + 58f;
			var bounds = new EgoRect(area.Center.X - choiceW / 2f, top, choiceW, MathF.Max(96f, vpH - scrimH - top - 20f));
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(0f, 0f, vpW, vpH),
				FillColor = MainLobbyViews.Navy.WithAlpha(0.16f), ZIndex = 26
			});
			EgoDialogueResponsesMenu.Render(ui, state.VnDialogue, bounds, inputBlocked || state.SuppressChoiceInput, baseZIndex: 48, alignBottom: true);
		}

		// 2. Top-Left Minimalist Frosted Backlog / Log Icon Button (+ Active Event CG Title Badge!)
		bool topCtrlClicked = false;
		float topBtnH = 42f;
		var logBtnR = new EgoRect(area.X, area.Y + 2f, 82f, topBtnH);
		if (DrawBaStorySlantedPill(ui, logBtnR, ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.false"), false, inputBlocked, 60))
		{
			state.VnDialogue.BacklogOpen = true;
			topCtrlClicked = true;
		}
		if (hasActiveEventCg && area.Width >= 780f && !string.IsNullOrWhiteSpace(snap.ActiveCgTitle))
		{
			string cgLbl = $"✦ CG · {snap.ActiveCgTitle}";
			float cgBadgeW = MathF.Min(MathF.Max(0, area.Width - 660f), MathF.Min(area.Width * 0.38f, MathF.Max(120f, ui.MeasureText(cgLbl.AsSpan(), 12.0f, bold: true).X + 24f)));
			var cgBadgeR = new EgoRect(logBtnR.Right + 8f, area.Y + 2f, cgBadgeW, topBtnH);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = cgBadgeR,
				FillColor = EgoColor.FromRgba(8, 14, 28, 206),
				BorderColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(0.72f),
				BorderWidth = 1.0f,
				Radius = EgoCornerRadii.All(9f),
				ZIndex = 60,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(cgBadgeR.X + 10f, cgBadgeR.Y + (topBtnH - 16f) * 0.5f, cgBadgeR.Width - 20f, 18f),
				ui.TextArena.Alloc(cgLbl), 12.0f, EgoOrbitalPalette.ChampagneGold,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 61);
		}

		// 3. Top-Right Slanted Blue Archive VN Pills ([收起CG] + [自动] + [跳过/隐藏] + [返回/退出])
		float rx = area.Right;
		const float pillGap = 8f;

		string exitLbl = ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.exit_lbl");
		float exitW = MathF.Max(68f, MathF.Ceiling(ui.MeasureText(exitLbl.AsSpan(), 13.0f, bold: true).X + 28f));
		rx -= exitW;
		if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, exitW, topBtnH), exitLbl, activeGold: false, inputBlocked, 60))
		{
			if (hasActiveEventCg)
				cb.DismissActiveEventCg?.Invoke();
			if (state.VnTheaterActive)
				cb.ToggleVnTheater();
			else
			{
				state.ClearPendingGalKojoBeats();
				state.GalDialogueVisible = false;
			}
			topCtrlClicked = true;
		}

		if (hasActiveEventCg)
		{
			float closeCgW = MathF.Max(78f, MathF.Ceiling(ui.MeasureText("收起CG".AsSpan(), 13.0f, bold: true).X + 26f));
			rx -= (closeCgW + pillGap);
			if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, closeCgW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.true"), activeGold: true, inputBlocked, 60))
			{
				cb.DismissActiveEventCg?.Invoke();
				topCtrlClicked = true;
			}
		}

		if (state.VnTheaterActive)
		{
			float hideW = MathF.Max(64f, MathF.Ceiling(ui.MeasureText(ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.false.2").AsSpan(), 13.0f, bold: true).X + 26f));
			rx -= (hideW + pillGap);
			if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, hideW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.false.2"), activeGold: false, inputBlocked, 60))
			{
				state.VnDialogue.UiHidden = true;
				topCtrlClicked = true;
			}

			float skipW = MathF.Max(66f, MathF.Ceiling(ui.MeasureText(ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage").AsSpan(), 13.0f, bold: true).X + 26f));
			rx -= (skipW + pillGap);
			if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, skipW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage"), activeGold: state.VnDialogue.SkipMode, inputBlocked, 60))
			{
				state.VnDialogue.SkipMode = !state.VnDialogue.SkipMode;
				if (state.VnDialogue.SkipMode) state.VnDialogue.AutoMode = false;
				topCtrlClicked = true;
			}
		}


		float autoW = MathF.Max(70f, MathF.Ceiling(ui.MeasureText(ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.2").AsSpan(), 13.0f, bold: true).X + 28f));
		rx -= (autoW + pillGap);
		if (DrawBaStorySlantedPill(ui, new EgoRect(rx, area.Y + 2f, autoW, topBtnH), ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_story_stage.2"), activeGold: state.VnDialogue.AutoMode, inputBlocked, 60))
		{
			state.VnDialogue.AutoMode = !state.VnDialogue.AutoMode;
			if (state.VnDialogue.AutoMode) state.VnDialogue.SkipMode = false;
			topCtrlClicked = true;
		}

		if (state.VnTheaterActive)
		{
			string slots = ViewText.Get("vn.save_slots");
			float slotsW = MathF.Max(80f, ui.MeasureText(slots.AsSpan(), 13f, bold: true).X + 28f);
			bool wrap = rx - slotsW - pillGap < logBtnR.Right + pillGap;
			float saveY = wrap ? logBtnR.Bottom + 6f : logBtnR.Y;
			float saveX = wrap ? logBtnR.X : rx - slotsW - pillGap;
			if (DrawBaStorySlantedPill(ui, new EgoRect(saveX, saveY, slotsW, topBtnH), slots, false, inputBlocked, 60))
			{
				cb.SaveProgress();
				topCtrlClicked = true;
			}
			if (!wrap && saveX - 88f > logBtnR.Right && !hasActiveEventCg &&
				DrawBaStorySlantedPill(ui, new EgoRect(saveX - 84f, saveY, 76f, topBtnH), ViewText.Get("vn.quick_save"), false, inputBlocked, 60))
			{
				cb.QuickAutoSaveWorld();
				topCtrlClicked = true;
			}
		}

		// 4. Borderless Blue Archive Cinematic Bottom Gradient Dialogue (exact Ref Images 4 & 5!)
		if (!state.IsNvlOverlayOpen)
		{
			RenderBlueArchiveStoryDialogue(ui, state, snap, area, vpW, vpH, scrimH, compactStage, inputBlocked || topCtrlClicked, hasActiveChoices);
		}
	}

	private static List<TargetNpcSnapshot> InteractionCast(ExplorationUiSnapshot snap)
	{
		var members = new List<TargetNpcSnapshot>();
		foreach (string id in snap.InteractionMemberIds ?? [])
			if (snap.PresentNpcs.FirstOrDefault(n => n.Id == id) is { } npc)
				members.Add(npc);
		return members;
	}

	private static List<TargetNpcSnapshot>? ResolveVnStageCast(ExplorationEgoUiState state, ExplorationUiSnapshot snap)
	{
		if (state.VnStageCastIds.Count == 0)
			return null;

		IReadOnlyList<TargetNpcSnapshot> roster = snap.AllRosterNpcs is { Count: > 0 }
			? snap.AllRosterNpcs
			: snap.PresentNpcs;
		var cast = new List<TargetNpcSnapshot>(state.VnStageCastIds.Count);
		for (int i = 0; i < state.VnStageCastIds.Count; i++)
		{
			string wantedId = state.VnStageCastIds[i];
			TargetNpcSnapshot? match = null;
			for (int r = 0; r < roster.Count; r++)
			{
				if (string.Equals(roster[r].Id, wantedId, StringComparison.OrdinalIgnoreCase))
				{
					match = roster[r];
					break;
				}
			}
			if (match is not null)
				cast.Add(match);
		}
		return cast.Count > 0 ? cast : null;
	}

	/// <summary>
	/// Dedicated Galgame VN Stage Renderer: displays ONLY the participating cast of the active VN event
	/// in stable left/center/right positions so characters NEVER teleport and unrelated room crowds NEVER photobomb!
	/// </summary>
	private static void RenderVnStageCastPortraits(
		EgoUi ui,
		ExplorationEgoUiState state,
		List<TargetNpcSnapshot> cast,
		EgoRect stageRect,
		bool singleSpeakerOnly,
		in Callbacks cb,
		bool tapToChat = false, bool browsing = false, TargetNpcSnapshot? incoming = null)
	{
		if (cast.Count == 0)
			return;

		string curSpeaker = state.DialogueActive ? state.VnDialogue.CurrentLine?.SpeakerKey ?? "" : "";
		bool isNpcSpeaking = !string.IsNullOrWhiteSpace(curSpeaker) &&
			!string.Equals(curSpeaker, "player", StringComparison.OrdinalIgnoreCase) &&
			!string.Equals(curSpeaker, "narrator", StringComparison.OrdinalIgnoreCase) &&
			!string.Equals(curSpeaker, "system", StringComparison.OrdinalIgnoreCase);

		if (singleSpeakerOnly)
		{
			string preferredId = isNpcSpeaking ? curSpeaker : state.VnLastSpeakerNpcId;
			TargetNpcSnapshot chosen = cast.FirstOrDefault(n => string.Equals(n.Id, preferredId, StringComparison.OrdinalIgnoreCase))
				?? cast[cast.Count / 2];
			PortraitVisualInfo info = cb.ResolvePortraitInfo(chosen);
			float asp = info.Aspect > 0.2f ? Math.Clamp(info.Aspect, 0.50f, 0.96f) : 0.684f;
			float h = MathF.Max(220f, MathF.Min(760f, stageRect.Height - 4f));
			float w = MathF.Round(h * asp);
			if (w > stageRect.Width * 0.94f)
			{
				w = MathF.Round(stageRect.Width * 0.94f);
				h = MathF.Round(w / asp);
			}
			var r = new EgoRect(stageRect.Center.X - w * 0.5f, MathF.Max(stageRect.Y, stageRect.Bottom - h), w, h);
			DrawGalgamePortraitCard(ui, state, chosen, in info, r, isFocused: true, showQuickRow: false, baseAlpha: 1f, inputBlocked: true, in cb, bottomUiClearance: 0f, dimNonFocused: false, hideBottomNameplates: true, layerZ: 3);
			return;
		}

		// Stable horizontal anchor fractions for 1 / 2 / 3 / 4 participating VN cast members
		ReadOnlySpan<float> anchors = cast.Count switch
		{
			1 => [0.50f],
			2 => [0.31f, 0.69f],
			3 => [0.175f, 0.50f, 0.825f],
			_ => [0.125f, 0.375f, 0.625f, 0.875f],
		};

		int count = Math.Min(cast.Count, anchors.Length);
		int speaker = isNpcSpeaking ? cast.FindIndex(n => n.Id == curSpeaker) : -1;
		int start = speaker >= count ? Math.Min(speaker, cast.Count - count) : 0;
		// 竖屏分两行，三人时上方单人居中。绘制与触摸判定使用同一个矩形。
		bool twoRows = count > 1 && stageRect.Height > stageRect.Width * 1.12f;
		int firstRow = count / 2;
		float rowH = twoRows ? stageRect.Height * 0.5f : stageRect.Height;
		float baseH = Math.Clamp(rowH - (twoRows ? 24f : 4f), 120f, 760f);
		float maxSlotW = twoRows ? MathF.Min(530f, stageRect.Width * (count == 2 ? 0.8f : 0.47f)) : count switch
		{
			1 => MathF.Min(540f, stageRect.Width * 0.50f),
			2 => MathF.Min(browsing ? 460f : 532f, stageRect.Width * 0.365f),
			3 => MathF.Min(browsing ? 420f : 496f, stageRect.Width * 0.31f),
			_ => MathF.Min(350f, stageRect.Width * 0.236f),
		};

		// 连续滚动时额外绘制一位即将进入画面的同室角色。整格交接时两侧坐标相同。
		float fraction = incoming is null ? 0f : state.DragCards - MathF.Floor(state.DragCards);
		for (int pass = 0; pass < 2; pass++)
		{
			for (int i = 0; i < count + (fraction > 0f ? 1 : 0); i++)
			{
				TargetNpcSnapshot npc = i < count ? cast[start + i] : incoming!;
				bool isActiveSpeaker = isNpcSpeaking && string.Equals(npc.Id, curSpeaker, StringComparison.OrdinalIgnoreCase);
				if ((pass == 0 && isActiveSpeaker) || (pass == 1 && !isActiveSpeaker))
					continue;

				PortraitVisualInfo info = cb.ResolvePortraitInfo(npc);
				float asp = info.Aspect > 0.2f ? Math.Clamp(info.Aspect, 0.50f, 0.96f) : 0.684f;
				float scale = isActiveSpeaker ? 1.02f : (isNpcSpeaking ? 0.98f : 0.99f);
				float h = MathF.Round(baseH * scale);
				float w = MathF.Round(h * asp);
				if (w > maxSlotW * scale)
				{
					w = MathF.Round(maxSlotW * scale);
					h = MathF.Round(w / asp);
				}

				bool lowerRow = twoRows && i >= firstRow;
				float anchor = i < count ? anchors[i] : anchors[count - 1] + anchors[1] - anchors[0];
				if (twoRows)
				{
					int rowCount = lowerRow ? count - firstRow : firstRow;
					int col = lowerRow ? i - firstRow : i;
					anchor = (col + 0.5f) / rowCount;
				}
				float cx = stageRect.X + stageRect.Width * anchor;
				float x = cx - w * 0.5f;
				float y = twoRows ? stageRect.Y + (lowerRow ? rowH : 0f) + (rowH - h) * 0.5f
					: MathF.Max(stageRect.Y, stageRect.Bottom - h);
				if (fraction > 0f)
				{
					if (!twoRows)
						x -= fraction * state.SwipeStride;
					else
					{
						int prev = Math.Max(0, i - 1);
						float lastX = i == 0 ? stageRect.X - w : stageRect.X + stageRect.Width *
							((prev < firstRow ? prev + 0.5f : prev - firstRow + 0.5f) / (prev < firstRow ? firstRow : count - firstRow)) - w * 0.5f;
						float lastY = stageRect.Y + (prev < firstRow ? 0 : rowH) + (rowH - h) * 0.5f;
						x += (lastX - x) * fraction;
						y += (lastY - y) * fraction;
					}
				}
				var rect = new EgoRect(x, y, w, h);

				// When narrator or player speaks, keep all cast softly lit & attentive; when an NPC speaks, dim others subtly
				bool shouldDim = isNpcSpeaking && !isActiveSpeaker;
				float alpha = isActiveSpeaker ? 1.0f : (isNpcSpeaking ? 0.93f : 0.97f);
				DrawGalgamePortraitCard(
					ui, state, npc, in info, rect,
					isFocused: isActiveSpeaker || !isNpcSpeaking,
					showQuickRow: false,
					baseAlpha: alpha,
					inputBlocked: true,
					in cb,
					bottomUiClearance: 0f,
					dimNonFocused: shouldDim,
					hideBottomNameplates: true,
					layerZ: isActiveSpeaker ? 4 : 1);
				if (browsing)
				{
					if (info.AvailableOutfitCount > 1 && !state.CastDragging)
					{
						float pillWidth = MathF.Min(rect.Width - 16f, state.LargeText ? 138f : 106f);
						if (DrawCompactPill(ui, state, EgoId.Hash($"outfit_{npc.Id}"), new EgoRect(rect.Right - pillWidth - 8f, rect.Bottom - 64f - ui.MeasureText(npc.ShortName.AsSpan(), 14f, bold: true).Y, pillWidth, 46f),
							ViewText.Get("ui.exploration.exploration_ego_ui.vn_stage_cast_portraits"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan), EgoOrbitalPalette.SoftCyan, !tapToChat, 16))
							cb.CycleNpcOutfit(npc.Id);
					}
					float bandH = MathF.Max(30f, ui.MeasureText(npc.ShortName.AsSpan(), 14f, bold: true).Y + 10f);
					var band = new EgoRect(rect.X + 4f, rect.Bottom - bandH - 4f, rect.Width - 8f, bandH);
					ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = band, FillColor = MainLobbyViews.Navy.WithAlpha(0.94f), ZIndex = 8 });
					bool chosen = state.Snapshot is { IsGroupInteractionMode: true } current && current.InteractionMemberIds?.Contains(npc.Id) == true;
					ui.DrawBuffer.AddText(band, ui.TextArena.Alloc(chosen ? "✓  " + npc.ShortName : npc.ShortName), 14f, chosen ? MainLobbyViews.Sky : EgoColor.White, bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 9);
				}
				if (tapToChat && rect.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
				{
					if (browsing && state.Snapshot is { IsGroupInteractionMode: true } active && active.InteractionMemberIds?.Contains(npc.Id) != true)
						cb.ToggleGroupMode();
					else if (browsing && state.Snapshot?.IsGroupInteractionMode != true)
					{
						cb.SelectTarget(npc.Id);
						state.PortraitActionMenuNpcId = npc.Id;
					}
					else cb.ExecuteCommand(100);
				}
			}
		}
	}

	private static void RenderBlueArchiveStoryDialogue(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		float vpW,
		float vpH,
		float scrimH,
		bool compactStage,
		bool inputBlocked,
		bool hasActiveChoices)
	{
		EgoDialogueLine? line = state.VnDialogue.CurrentLine;
		if (line is null)
			return;

		const int z = 30;
		float fadeTopH = compactStage ? 64f : 96f;
		float scrimTopY = MathF.Round(vpH - scrimH);

		// Seamless 2-stage non-overlapping borderless vertical gradient (0 -> 168 above name, 168 -> 238 behind text: >9:1 contrast & ZERO seam!)
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, scrimTopY - fadeTopH, vpW, fadeTopH),
			FillColor = MainLobbyViews.Navy.WithAlpha(0f),
			GradientEndColor = MainLobbyViews.Navy.WithAlpha(0.74f),
			GradientAngleDeg = 90f,
			ZIndex = z,
		});
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(0f, scrimTopY, vpW, vpH - scrimTopY + 1f),
			FillColor = MainLobbyViews.Navy.WithAlpha(0.74f),
			GradientEndColor = MainLobbyViews.Navy,
			GradientAngleDeg = 90f,
			ZIndex = z,
		});

		// Centered Editorial Reading Column (exact ~80% width, generous breathing margins left & right!)
		float colW = MathF.Min(1160f, area.Width * (compactStage ? 0.90f : 0.80f));
		float colX = area.Center.X - colW * 0.5f;
		float nameY = scrimTopY + (compactStage ? 10f : 18f);

		// Resolve Speaker Name + Sky-Blue Affiliation/Role Subtitle (e.g. "星辉导师 · 艾莉亚" -> "艾莉亚" + "星辉导师")
		string rawSpk = line.Character ?? "";
		string displayName = rawSpk;
		string affiliation = line.CharacterTitle ?? "";
		if (string.IsNullOrWhiteSpace(affiliation))
		{
			int dotIdx = rawSpk.IndexOf('·');
			if (dotIdx > 0 && dotIdx < rawSpk.Length - 1)
			{
				string leftPart = rawSpk[..dotIdx].Trim();
				string rightPart = rawSpk[(dotIdx + 1)..].Trim();
				// If left looks like district/role and right is character name (e.g. "星辉导师 · 艾莉亚"), put name first!
				displayName = rightPart;
				affiliation = leftPart;
			}
			else if (snap.FocusedTarget is { } ft &&
					 (string.Equals(ft.ShortName, rawSpk, StringComparison.Ordinal) || string.Equals(ft.Name, rawSpk, StringComparison.Ordinal)))
			{
				displayName = ft.ShortName;
				affiliation = string.IsNullOrWhiteSpace(ft.Title) ? snap.DistrictName : ft.Title;
			}
		}

		float nameFz = compactStage ? 20f : 25f;
		float affFz = compactStage ? 12.2f : 15.0f;
		float bodyFz = compactStage ? 16f : 20f;

		float nameH = MathF.Max(nameFz + 4f, ui.MeasureText((string.IsNullOrEmpty(displayName) ? "旁白" : displayName).AsSpan(), nameFz, bold: true).Y);
		if (!string.IsNullOrWhiteSpace(displayName))
		{
			float nameW = MathF.Min(colW * 0.55f, ui.MeasureText(displayName.AsSpan(), nameFz, bold: true).X + 8f);
			// Crisp soft drop shadow under white speaker name
			ui.DrawBuffer.AddText(
				new EgoRect(colX + 1.5f, nameY + 1.5f, nameW, nameH + 4f),
				ui.TextArena.Alloc(displayName), nameFz, EgoColor.FromRgba(0, 0, 0, 150),
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
			ui.DrawBuffer.AddText(
				new EgoRect(colX, nameY, nameW, nameH + 4f),
				ui.TextArena.Alloc(displayName), nameFz, EgoColor.White,
				bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

			if (!string.IsNullOrWhiteSpace(affiliation))
			{
				float affH = MathF.Max(affFz + 2f, ui.MeasureText(affiliation.AsSpan(), affFz, bold: true).Y);
				float affX = colX + nameW + 10f;
				float affY = nameY + nameH - affH - 1f;
				EgoColor skyCyan = MainLobbyViews.Sky;
				ui.DrawBuffer.AddText(
					new EgoRect(affX + 1f, affY + 1f, MathF.Max(40f, colX + colW - affX), affH + 4f),
					ui.TextArena.Alloc(affiliation), affFz, EgoColor.FromRgba(0, 0, 0, 140),
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
				ui.DrawBuffer.AddText(
					new EgoRect(affX, affY, MathF.Max(40f, colX + colW - affX), affH + 4f),
					ui.TextArena.Alloc(affiliation), affFz, skyCyan,
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
			}
		}

		// Razor-thin 1px horizontal divider spanning the reading column (exact Ref Images 4 & 5 signature!)
		float ruleY = nameY + nameH + (compactStage ? 6f : 10f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(colX, ruleY, colW, 1.0f),
			FillColor = MainLobbyViews.Sky.WithAlpha(0.68f),
			ZIndex = z + 2,
		});

		// Crisp Typewriter Body Text directly beneath the hairline divider
		string plain = line.PlainText ?? "";
		int visCount = Math.Clamp(state.VnDialogue.VisibleCharacters, 0, plain.Length);
		string shownBody = visCount < plain.Length ? plain[..visCount] : plain;
		bool hasThought = !string.IsNullOrWhiteSpace(line.ThoughtText) && !state.VnDialogue.IsTyping;

		float bodyY = ruleY + (compactStage ? 9f : 14f);
		float bodyMaxH = MathF.Max(36f, vpH - ui.Input.SafeArea.Bottom - bodyY - (compactStage ? 12f : 18f));
		float thoughtReserve = hasThought ? MathF.Max(24f, ui.MeasureText("心声".AsSpan(), bodyFz - 2.5f).Y + 6f) : 0f;
		float mainBodyH = MathF.Max(26f, bodyMaxH - thoughtReserve);
		byte maxLines = (byte)Math.Clamp((int)MathF.Floor(mainBodyH / MathF.Max(bodyFz, ui.MeasureText("正文".AsSpan(), bodyFz).Y)), 1, 7);

		var bodyRect = new EgoRect(colX, bodyY, colW - 24f, mainBodyH);
		ui.DrawBuffer.PushClip(new EgoRect(colX - 2f, bodyY - 2f, colW + 4f, bodyMaxH + 4f));
		ui.DrawBuffer.AddText(
			new EgoRect(bodyRect.X + 1f, bodyRect.Y + 1f, bodyRect.Width, bodyRect.Height),
			ui.TextArena.Alloc(shownBody), bodyFz, EgoColor.FromRgba(0, 0, 0, 140),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: maxLines, zIndex: z + 1);
		ui.DrawBuffer.AddText(
			bodyRect,
			ui.TextArena.Alloc(shownBody), bodyFz, EgoColor.FromHex("#F6FAFF"),
			bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: maxLines, zIndex: z + 2);

		if (hasThought)
		{
			float thY = MathF.Min(vpH - 28f, bodyY + mainBodyH + 4f);
			ui.DrawBuffer.AddText(
				new EgoRect(colX, thY, colW - 28f, thoughtReserve - 4f),
				ui.TextArena.Alloc($"（{line.ThoughtText}）"), bodyFz - 2.5f, EgoColor.FromHex("#A5D8FF"),
				bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		}
		ui.DrawBuffer.PopClip();

		// Blinking Sky-Cyan Down-Triangle Indicator (▼) at bottom-right (exact Ref Images 4 & 5!)
		if (!state.VnDialogue.IsTyping && !hasActiveChoices)
		{
			float pulse = 0.55f + 0.45f * MathF.Sin(state.AmbientOrbitAngle * 5.2f);
			float bob = MathF.Sin(state.AmbientOrbitAngle * 5.2f) * 2.5f;
			float triX = colX + colW - 14f;
			float triY = vpH - ui.Input.SafeArea.Bottom - (compactStage ? 18f : 26f) + bob;
			ui.DrawBuffer.AddText(
				new EgoRect(triX - 6f, triY - 8f, 20f, 18f),
				ui.TextArena.Alloc("▼"), 13.0f, MainLobbyViews.Sky.WithAlpha(pulse),
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
		}

		// Tap anywhere on the dialogue reading zone (or open stage when no choices pending) to advance / close
		if (!inputBlocked && !hasActiveChoices)
		{
			var hitBand = new EgoRect(0f, 60f + ui.Input.SafeArea.Top, vpW, vpH - 60f - ui.Input.SafeArea.Top);
			if (hitBand.Contains(ui.Input.PointerPos) && ui.TryConsumePointerRelease())
				state.VnDialogue.HandlePrimaryAdvance();
		}
	}

	private static bool DrawBaStorySlantedPill(
		EgoUi ui,
		EgoRect rect,
		string label,
		bool activeGold,
		bool inputBlocked,
		int zIndex)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		EgoColor bgTop = activeGold
			? MainLobbyViews.Highlight
			: (hov ? MainLobbyViews.HoverIce : EgoProThemes.Current.BgSubmenuRow);
		EgoColor bgBot = activeGold
			? EgoColor.Lerp(MainLobbyViews.Highlight, CyberTokens.Gold, 0.2f)
			: (hov ? MainLobbyViews.HoverIce : EgoProThemes.Current.BgModalTop);
		EgoColor brd = activeGold
			? EgoColor.FromHex("#FFF29C")
			: (hov ? MainLobbyViews.Sky : EgoProThemes.Current.SilverBorderDim);
		EgoColor fg = activeGold ? MainLobbyViews.Navy : MainLobbyViews.Ink;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = bgTop,
			GradientEndColor = bgBot,
			GradientAngleDeg = 90f,
			BorderColor = brd,
			BorderWidth = hov || activeGold ? 1.3f : 1.0f,
			Chamfer = new EgoCornerRadii(10f, 0f, 10f, 0f),
			Radius = new EgoCornerRadii(0f, 5f, 0f, 5f),
			Shadow = new EgoShadow(0f, 3f, 8f, 0f, EgoColor.FromRgba(8, 16, 32, 86)),
			ZIndex = zIndex,
		});

		float fz = rect.Height >= 34f ? 13.0f : 11.6f;
		float txtH = MathF.Max(fz + 2f, ui.MeasureText(label.AsSpan(), fz, bold: true).Y);
		ui.DrawBuffer.AddText(
			new EgoRect(rect.X + 4f, rect.Center.Y - txtH * 0.5f, rect.Width - 8f, txtH + 2f),
			ui.TextArena.Alloc(label), fz, fg, bold: true, textAlign: EgoAlign.Center,
			textOverflow: EgoTextOverflow.NoWrap, maxLines: 1, zIndex: zIndex + 1);

		return hov && ui.TryConsumePointerRelease();
	}


	private static bool DrawBaSquareUtilityIcon(
		EgoUi ui,
		EgoRect rect,
		CyberIcon icon,
		bool isLight,
		bool inputBlocked,
		int zIndex)
	{
		bool hov = !inputBlocked && rect.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);
		EgoColor bgTop = isLight
			? (hov ? EgoColor.FromRgba(255, 255, 255, 248) : EgoColor.FromRgba(246, 250, 255, 224))
			: (hov ? EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.94f) : EgoOrbitalPalette.ObsidianTop.WithAlpha(0.82f));
		EgoColor brd = hov
			? EgoOrbitalPalette.ElectricCyan
			: (isLight ? EgoColor.FromRgba(18, 138, 250, 90) : EgoOrbitalPalette.ElectricCyan.WithAlpha(0.40f));
		EgoColor icCol = isLight
			? (hov ? CyberTokens.CyanBright : MainLobbyViews.Ink)
			: (hov ? EgoOrbitalPalette.ElectricCyan : EgoOrbitalPalette.TextBright);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = bgTop,
			BorderColor = brd,
			BorderWidth = hov ? 1.3f : 1.0f,
			Chamfer = new EgoCornerRadii(8f, 0f, 8f, 0f),
			Radius = new EgoCornerRadii(0f, 6f, 0f, 6f),
			Shadow = new EgoShadow(0f, 3f, 8f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)48 : (byte)108)),
			ZIndex = zIndex,
		});

		float icSz = MathF.Min(16f, rect.Height * 0.52f);
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.Center.X - icSz * 0.5f, rect.Center.Y - icSz * 0.5f, icSz, icSz),
			CyberIcons.PackTextureId(icon, icCol), EgoColor.White, default, zIndex + 1);

		return hov && ui.TryConsumePointerRelease();
	}

	// -------------------------------------------------------------------------
	// Blue Archive Lobby Upper-Left 2×2 Airy Floating Icon Cluster (Ref Image 3:
	// Notice / MomoTalk / Tasks — NO heavy enclosing dark box, pure airy icons!)
	// -------------------------------------------------------------------------

	private static void RenderBlueArchiveLeftFloatingIcons(
		EgoUi ui,
		ExplorationEgoUiState state,
		float startX,
		float startY,
		bool compact,
		bool isLight,
		bool inputBlocked)
	{
		const int z = 16;
		float tileSz = compact ? 34f : 42f;
		float cellW = compact ? 44f : 52f;
		float cellH = (compact ? 48f : 60f) + (state.LargeText ? 18f : 0f);
		float gapX = compact ? 6f : 10f;
		float gapY = compact ? 6f : 10f;

		(string Key, string Label, CyberIcon Icon, EgoColor Accent)[] items =
		[
			("log", ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_left_floating_icons.items"), CyberIcon.BookOpen, EgoOrbitalPalette.SoftCyan),
			("dos", ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_left_floating_icons.items.2"), CyberIcon.Users, EgoOrbitalPalette.RoseOrbit),
		];

		for (int i = 0; i < items.Length; i++)
		{
			var item = items[i];
			int col = i % 2;
			int row = i / 2;
			float cx = startX + col * (cellW + gapX);
			float cy = startY + row * (cellH + gapY);
			var hitR = new EgoRect(cx, cy, cellW, cellH);
			var iconR = new EgoRect(cx + (cellW - tileSz) * 0.5f, cy, tileSz, tileSz);
			bool active = (item.Key == "log" && state.ShowBacklogHistory);
			bool hov = !inputBlocked && hitR.ExpandForTouch(ui.Input.IsTouchMode).Contains(ui.Input.PointerPos);

			EgoColor bgTop = active
				? item.Accent.WithAlpha(0.28f)
				: (isLight
					? (hov ? EgoColor.FromRgba(255, 255, 255, 248) : EgoColor.FromRgba(250, 253, 255, 218))
					: (hov ? EgoOrbitalPalette.ObsidianPillAlt.WithAlpha(0.92f) : EgoOrbitalPalette.ObsidianTop.WithAlpha(0.76f)));
			EgoColor brd = active || hov
				? item.Accent
				: (isLight ? EgoColor.FromRgba(18, 138, 250, 74) : item.Accent.WithAlpha(0.42f));
			EgoColor icCol = item.Accent.EnsureReadableOn(isLight ? EgoColor.White : EgoOrbitalPalette.ObsidianTop, 3.8f);

			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = iconR,
				FillColor = bgTop,
				BorderColor = brd,
				BorderWidth = active || hov ? 1.4f : 1.0f,
				Radius = EgoCornerRadii.All(12f),
				Shadow = new EgoShadow(0f, 3f, 9f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)44 : (byte)112)),
				ZIndex = z,
			});

			float icSz = compact ? 16f : 20f;
			ui.DrawBuffer.AddImage(
				new EgoRect(iconR.Center.X - icSz * 0.5f, iconR.Center.Y - icSz * 0.5f, icSz, icSz),
				CyberIcons.PackTextureId(item.Icon, icCol), EgoColor.White, default, z + 1);


			// Crisp shadowed floating label right below the icon tile (readable over bright daylight OR dark hallways!)
			float lblFz = compact ? 10.0f : 11.2f;
			var lblR = new EgoRect(cx - 2f, iconR.Bottom + 2f, cellW + 4f, cellH - tileSz);
			ui.DrawBuffer.AddText(
				new EgoRect(lblR.X + 1f, lblR.Y + 1f, lblR.Width, lblR.Height),
				ui.TextArena.Alloc(item.Label), lblFz, EgoColor.FromRgba(6, 12, 24, 210),
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 1);
			ui.DrawBuffer.AddText(
				lblR, ui.TextArena.Alloc(item.Label), lblFz,
				active || hov ? EgoOrbitalPalette.ElectricCyan : EgoColor.White,
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 2);

			if (hov && ui.TryConsumePointerRelease())
			{
				state.ActionDockExpanded = false;
				state.RoomRosterDrawerOpen = false;
				state.PortraitActionMenuNpcId = "";
				switch (item.Key)
				{
					case "log":
						state.ShowBacklogHistory = !state.ShowBacklogHistory;
						break;
					case "dos":
						state.CloseAllOverlays();
						state.DossierActiveTab = 0;
						state.DossierDetailScroll = 0f;
						state.CharInfoOverlayOpen = true;
						break;
				}
			}
		}
	}

	// -------------------------------------------------------------------------
	// Blue Archive Bottom Edge: Razor-Slim Frosted Horizontal Shortcut Dock (Ref Image 3 & ba_cafe.png)
	// + Bottom-Right Iconic Slanted Primary CTA ([行动总览] + geometric clock footer Δ × + ○)
	// -------------------------------------------------------------------------

	private static void RenderBlueArchiveBottomDockAndHeroCta(
		EgoUi ui,
		ExplorationEgoUiState state,
		ExplorationUiSnapshot snap,
		EgoRect area,
		float dockH,
		float heroW,
		float heroH,
		float clockStripH,
		bool compact,
		bool isLight,
		bool inputBlocked,
		in Callbacks cb)
	{
		const int z = 24;
		var input = ui.Input;

		EgoColor glassTop = MainLobbyViews.Glass;
		EgoColor glassBot = MainLobbyViews.Glass.WithAlpha(0.92f);
		EgoColor glassBorder = MainLobbyViews.Ocean.WithAlpha(0.35f);
		EgoColor fgPrimary = MainLobbyViews.Ink;
		EgoColor fgMuted = fgPrimary.WithAlpha(0.85f);
		EgoColor dividerCol = fgPrimary.WithAlpha(0.17f);

		// 1. Bottom-Right Iconic Slanted Hero CTA ([行动总览 / ACTIONS]) + Micro-Clock Footer (Δ × + ○  08:30)
		float heroBottom = area.Bottom - clockStripH;
		var heroR = new EgoRect(area.Right - heroW, heroBottom - heroH, heroW, heroH);
		bool heroHov = !inputBlocked && heroR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		bool heroActive = state.ActionDockExpanded;

		// Optional glowing amber event badge perched right atop the Hero CTA (exact BA "总力战开放!" flair!)
		if (!compact && (snap.Incidents.Count > 0 || state.DungeonSnapshot is { HasActiveRun: true }))
		{
			string badgeTxt = snap.Incidents.Count > 0 ? ViewText.Format("ui.exploration.exploration_ego_ui.blue_archive_bottom_dock_and_hero_cta.badge_txt", ("count", snap.Incidents.Count)) : ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_bottom_dock_and_hero_cta.badge_txt.2");
			float bw = MathF.Min(heroW - 10f, MathF.Max(88f, ui.MeasureText(badgeTxt.AsSpan(), 10.0f, bold: true).X + 18f));
			var badgeR = new EgoRect(heroR.Right - bw - 4f, heroR.Y - 19f, bw, 18f);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = badgeR,
				FillColor = MainLobbyViews.Highlight,
				Chamfer = new EgoCornerRadii(6f, 0f, 6f, 0f),
				Radius = new EgoCornerRadii(0f, 3f, 0f, 3f),
				ZIndex = z + 2,
			});
			ui.DrawBuffer.AddText(
				new EgoRect(badgeR.X + 4f, badgeR.Y + 2f, badgeR.Width - 8f, 14f),
				ui.TextArena.Alloc(badgeTxt), 10.0f, EgoColor.FromHex("#182844"),
				bold: true, textAlign: EgoAlign.Center, zIndex: z + 3);
		}

		EgoColor heroTop = heroHov || heroActive ? CyberTokens.AccentHover : MainLobbyViews.Ocean;
		EgoColor heroBot = CyberTokens.AccentDark;

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = heroR,
			FillColor = heroTop,
			GradientEndColor = heroBot,
			GradientAngleDeg = 120f,
			BorderColor = MainLobbyViews.Sky.WithAlpha(heroHov || heroActive ? 1f : 0.75f),
			BorderWidth = heroHov || heroActive ? 1.6f : 1.15f,
			Chamfer = new EgoCornerRadii(18f, 0f, 0f, 0f),
			Radius = new EgoCornerRadii(0f, 10f, 8f, 6f),
			Shadow = new EgoShadow(0f, 5f, 14f, 0f, EgoColor.FromRgba(6, 20, 48, 136)),
			ZIndex = z,
		});

		// Subtle geometric diagonal highlight stripe inside Hero CTA
		ui.DrawBuffer.AddLine(
			new EgoVec2(heroR.X + 20f, heroR.Y + 3f),
			new EgoVec2(heroR.X + 4f, heroR.Y + 19f),
			2.0f, EgoColor.FromRgba(255, 255, 255, 110), z + 1);

		float hIcSz = compact ? 18f : 22f;
		ui.DrawBuffer.AddImage(
			new EgoRect(heroR.X + 18f, heroR.Center.Y - hIcSz * 0.5f, hIcSz, hIcSz),
			CyberIcons.PackTextureId(heroActive ? CyberIcon.ChevronDown : CyberIcon.LayoutGrid, CyberTokens.TextOnAccent),
			EgoColor.White, default, z + 1);

		string heroTitle = heroActive ? ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_bottom_dock_and_hero_cta.hero_title") : MainLobbyViews.Entry("stage_actions")?.Label ?? ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_bottom_dock_and_hero_cta.hero_title.2");
		float titleSize = compact ? 14f : 16.5f;
		float titleH = ui.MeasureText(heroTitle.AsSpan(), titleSize, bold: true).Y;
		float htX = heroR.X + 18f + hIcSz + 10f;
		float htW = MathF.Max(60f, heroR.Right - htX - 10f);
		ui.DrawBuffer.AddText(
			new EgoRect(htX, state.LargeText ? heroR.Center.Y - titleH * 0.5f : heroR.Y + (compact ? 6f : 10f), htW, titleH),
			ui.TextArena.Alloc(heroTitle), titleSize, CyberTokens.TextOnAccent,
			bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);
		if (!state.LargeText)
			ui.DrawBuffer.AddText(
				new EgoRect(htX, heroR.Y + (compact ? 29f : 37f), htW, 16f),
				ui.TextArena.Alloc($"ACTIONS   /   {snap.Commands.Count}"), 9.6f, CyberTokens.TextOnAccent.WithAlpha(0.92f),
				bold: true, monospace: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 1);

		if (heroHov && ui.TryConsumePointerRelease())
		{
			state.RoomRosterDrawerOpen = false;
			state.PortraitActionMenuNpcId = "";
			state.ActionDockExpanded = !state.ActionDockExpanded;
		}

		// 2. Bottom-Left..Center Razor-Slim Translucent Horizontal Shortcut Dock (collapsible via < flap like ba_cafe.png!)
		float dockY = area.Bottom - dockH;
		if (state.SideRailCollapsed)
		{
			float tabW = compact ? 72f : 92f;
			var tabR = new EgoRect(area.X, area.Bottom - 36f, tabW, 36f);
			bool tabHov = !inputBlocked && tabR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = tabR,
				FillColor = tabHov ? glassBot : glassTop,
				BorderColor = tabHov ? EgoOrbitalPalette.ElectricCyan : glassBorder,
				BorderWidth = 1.05f,
				Chamfer = new EgoCornerRadii(0f, 12f, 0f, 0f),
				Radius = new EgoCornerRadii(8f, 0f, 8f, 8f),
				Shadow = new EgoShadow(0f, 3f, 8f, 0f, EgoColor.FromRgba(6, 14, 30, 88)),
				ZIndex = z,
			});
			ui.DrawBuffer.AddImage(
				new EgoRect(tabR.X + 10f, tabR.Center.Y - 6.5f, 13f, 13f),
				CyberIcons.PackTextureId(CyberIcon.ChevronRight, EgoOrbitalPalette.ElectricCyan),
				EgoColor.White, default, z + 1);
			ui.DrawBuffer.AddText(
				new EgoRect(tabR.X + 26f, tabR.Center.Y - 7f, tabR.Width - 32f, 15f),
				ui.TextArena.Alloc(ViewText.Get("ui.exploration.exploration_ego_ui.blue_archive_bottom_dock_and_hero_cta.true")), 11.2f, fgPrimary, bold: true, zIndex: z + 1);
			if (tabHov && ui.TryConsumePointerRelease())
				state.SideRailCollapsed = false;
			return;
		}

		var dockItems = state.DockItems(snap);
		float maxDockW = heroR.X - area.X - 12f;
		int dockCount = Math.Min(dockItems.Count, (int)((maxDockW - 48f) / 58f));
		if (dockCount <= 0) return;
		float foldW = compact ? 24f : 28f;
		float idealItemW = compact ? 64f : 86f;
		float dockW = MathF.Min(maxDockW, dockCount * idealItemW + foldW + 18f);
		var dockR = new EgoRect(area.X, dockY, dockW, dockH);

		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = dockR,
			FillColor = glassTop,
			GradientEndColor = glassBot,
			GradientAngleDeg = 90f,
			BorderColor = glassBorder,
			BorderWidth = 1.0f,
			Chamfer = new EgoCornerRadii(0f, 16f, 0f, 0f),
			Radius = new EgoCornerRadii(10f, 0f, 8f, 10f),
			Shadow = new EgoShadow(0f, 4f, 12f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)46 : (byte)114)),
			ZIndex = z,
		});

		float itemsTotalW = dockR.Width - foldW - 14f;
		float itemW = itemsTotalW / dockCount;
		float ix = dockR.X + 6f;

		for (int i = 0; i < dockCount; i++)
		{
			var it = dockItems[i];
			var ir = new EgoRect(ix, dockR.Y + 2f, itemW, dockR.Height - 4f);
			bool hov = it.Enabled && !inputBlocked && ir.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);

			if (hov)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(ir.X + 2f, ir.Y + 2f, ir.Width - 4f, ir.Height - 4f),
					FillColor = it.Accent.WithAlpha(isLight ? 0.14f : 0.18f),
					Radius = EgoCornerRadii.All(8f),
					ZIndex = z + 1,
				});
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(ir.X + 12f, ir.Bottom - 2.5f, ir.Width - 24f, 2.5f),
					FillColor = it.Accent,
					Radius = EgoCornerRadii.All(1.25f),
					ZIndex = z + 2,
				});
			}

			EgoColor icCol = hov
				? it.Accent.EnsureReadableOn(isLight ? EgoColor.White : EgoOrbitalPalette.ObsidianTop, 3.8f)
				: (isLight ? MainLobbyViews.Ink : EgoOrbitalPalette.TextBright.WithAlpha(0.92f));
			float icSz = compact ? 16f : 20f;
			float icY = ir.Y + (compact ? 6f : 8f);
			ui.DrawBuffer.AddImage(
				new EgoRect(ir.Center.X - icSz * 0.5f, icY, icSz, icSz),
				CyberIcons.PackTextureId(it.Icon, icCol), EgoColor.White, default, z + 2);

			if (it.CmdCode == 203 && snap.ShopIsOpen && snap.ShopCustomerCount > 0)
			{
				string bTxt = snap.ShopCustomerCount > 9 ? "9+" : snap.ShopCustomerCount.ToString();
				var br = new EgoRect(ir.Center.X + 6f, icY - 3f, 16f, 14f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = br,
					FillColor = CyberTokens.CrimsonStripe,
					Radius = EgoCornerRadii.All(7f),
					ZIndex = z + 3,
				});
				ui.DrawBuffer.AddText(new EgoRect(br.X, br.Y + 1f, br.Width, 12f), ui.TextArena.Alloc(bTxt), 8.6f, EgoColor.White, bold: true, textAlign: EgoAlign.Center, zIndex: z + 4);
			}

			float lblFz = compact ? 9.8f : 11.2f;
			float labelH = MathF.Ceiling(ui.MeasureText(it.Label.AsSpan(), lblFz, bold: true).Y);
			ui.DrawBuffer.AddText(
				new EgoRect(ir.X + 2f, ir.Bottom - labelH - 3f, ir.Width - 4f, labelH + 2f),
				ui.TextArena.Alloc(it.Label), lblFz,
				!it.Enabled ? fgPrimary.WithAlpha(0.55f) : hov ? it.Accent.EnsureReadableOn(isLight ? EgoColor.White : EgoOrbitalPalette.ObsidianTop, 4.0f) : fgPrimary,
				bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);

			if (i < dockCount - 1)
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(ir.Right, dockR.Y + 12f, 1f, dockR.Height - 24f),
					FillColor = dividerCol,
					ZIndex = z + 1,
				});
			}

			if (hov && ui.TryConsumePointerRelease())
			{
				state.ActionDockExpanded = false;
				state.RoomRosterDrawerOpen = false;
				state.PortraitActionMenuNpcId = "";
				if (it.Panel == "transit") cb.OpenAlterSphereGrid?.Invoke();
				else if (it.Panel == "player_sheet")
				{
					state.CloseAllOverlays();
					state.PlayerSheetOverlayOpen = true;
				}
				else cb.ExecuteCommand(it.CmdCode);
			}

			ix += itemW;
		}

		// Built-in right-edge collapse chevron (<) inside the dock (exact ba_cafe.png fold toggle!)
		var foldR = new EgoRect(dockR.Right - foldW - 4f, dockR.Y + 6f, foldW, dockR.Height - 12f);
		bool foldHov = !inputBlocked && foldR.ExpandForTouch(input.IsTouchMode).Contains(input.PointerPos);
		if (foldHov)
		{
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = foldR,
				FillColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.16f),
				Radius = EgoCornerRadii.All(7f),
				ZIndex = z + 1,
			});
		}
		ui.DrawBuffer.AddImage(
			new EgoRect(foldR.Center.X - 6f, foldR.Center.Y - 6f, 12f, 12f),
			CyberIcons.PackTextureId(CyberIcon.ChevronLeft, foldHov ? EgoOrbitalPalette.ElectricCyan : fgMuted),
			EgoColor.White, default, z + 2);
		if (foldHov && ui.TryConsumePointerRelease())
			state.SideRailCollapsed = true;
	}

	// -------------------------------------------------------------------------
	// Blue Archive "お仕事" Right-Aligned Categorized Action Hub (Ref Image 1:
	// keeps focused character clearly visible on the left while browsing all commands!)
	// -------------------------------------------------------------------------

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
		float popoverBottomLimit = float.MaxValue,
		float bottomUiClearance = 0f,
		bool useEdgeArrows = false,
		EgoRect edgeArrowBounds = default,
		bool dimNonFocused = false,
		bool hideBottomNameplates = false)
	{
		_ = showBondCardOverride;
		TargetNpcSnapshot? ft = snap.FocusedTarget;
		int total = snap.PresentNpcs.Count;
		if (ft is null || total == 0)
		{
			// When the Blue Archive bottom dock is visible (bottomUiClearance > 14f), 探索/休整/卡灵 already live in the dock!
			if (state.VnTheaterActive || state.GalDialogueProgress > 0.02f || state.VnDialogue.UiHidden || bottomUiClearance > 14f)
				return;
			const float bw = 124f;
			float py = theater.Bottom - 36f - bottomUiClearance;
			float startX = theater.Center.X - (bw * 3f + 20f) * 0.5f;
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_exp"), new EgoRect(startX, py, bw, 32f), ViewText.Get("ui.exploration.exploration_ego_ui.galgame_theater_portraits"), CyberIcons.PackTextureId(CyberIcon.Search, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, inputBlocked))
				cb.ExecuteCommand(201);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_rst"), new EgoRect(startX + bw + 10f, py, bw, 32f), ViewText.Get("ui.exploration.exploration_ego_ui.galgame_theater_portraits.2"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked))
				cb.ExecuteCommand(202);
			if (DrawCompactPill(ui, state, EgoId.Hash("gal_solo_sp"), new EgoRect(startX + (bw + 10f) * 2f, py, bw, 32f), ViewText.Get("ui.exploration.exploration_ego_ui.galgame_theater_portraits.3"), CyberIcons.PackTextureId(CyberIcon.Sparkles, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, inputBlocked))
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

		bool showInlineQuickRow = !singleFocusOnly && !state.VnTheaterActive && !state.VnDialogue.UiHidden && !hideBottomNameplates;
		bool isTransparent = focusInfo.HasTransparency;
		float nativeAspect = focusInfo.Aspect > 0.2f ? Math.Clamp(focusInfo.Aspect, 0.45f, 1.35f) : (focusInfo.IsTallStanding ? 0.684f : 0.90f);

		float focusW;
		float focusH;
		float focusBottomY;
		if (isTransparent)
		{
			// True Galgame transparent cutout sprite: full-height grounded directly on the room floor with ZERO clipping!
			float maxH = dimNonFocused
				? MathF.Min(820f, theater.Height - 2f)
				: (singleFocusOnly ? MathF.Min(700f, theater.Height - 4f) : MathF.Min(750f, theater.Height + 6f));
			focusH = MathF.Max(220f, maxH);
			focusW = MathF.Round(focusH * nativeAspect);
			float maxW = MathF.Min(theater.Width * 0.52f, 560f);
			if (focusW > maxW)
			{
				focusW = MathF.Round(maxW);
				focusH = MathF.Round(focusW / nativeAspect);
			}
			focusBottomY = theater.Bottom;
		}
		else
		{
			// Opaque full-scene illustration (e.g. BYOD eraOCG2 UFUFU scene):
			// Refined Blue Archive Memorial Showcase floating cleanly ABOVE the bottom dock with EXACT native aspect ratio (ZERO hat/head clipping & ZERO dock collision!)
			float dockLift = bottomUiClearance > 0f ? (bottomUiClearance + 14f) : 6f;
			focusBottomY = MathF.Max(theater.Y + 190f, theater.Bottom - dockLift);
			float availH = MathF.Max(180f, focusBottomY - theater.Y - 6f);
			float captionBandH = (!hideBottomNameplates && showInlineQuickRow) ? 38f : 0f;
			float matPad = 12f; // 6px frosted glass outer mat on each side
			float maxArtH = MathF.Min(hideBottomNameplates ? 560f : 540f, MathF.Max(140f, availH - captionBandH - matPad));
			float maxArtW = MathF.Min(410f, theater.Width * 0.44f - matPad);

			float artH = maxArtH;
			float artW = MathF.Round(artH * nativeAspect);
			if (artW > maxArtW)
			{
				artW = MathF.Round(maxArtW);
				artH = MathF.Round(artW / nativeAspect);
			}
			artW = MathF.Max(artW, showInlineQuickRow ? 236f : 170f);
			focusW = artW + matPad;
			focusH = artH + matPad + captionBandH;
		}

		// 事件只占用通知栏，增删事件不得改变立绘中心和点击范围。
		float focusX = theater.Center.X - focusW * 0.5f;
		if (state.SoloPortrait && state.CastDragging)
			focusX -= Math.Clamp(state.DragCards, -1f, 1f) * state.SwipeStride;

		float focusY = isTransparent
			? MathF.Max(theater.Y, focusBottomY - focusH)
			: MathF.Max(theater.Y + 4f, theater.Y + ((focusBottomY - theater.Y) - focusH) * 0.52f);
		var focusCard = new EgoRect(focusX, focusY, focusW, focusH);

		// Determine if Gal/SLG character interaction popover is currently visible for the focused character
		bool popoverVisible = showInlineQuickRow &&
			!string.IsNullOrEmpty(state.PortraitActionMenuNpcId) &&
			string.Equals(state.PortraitActionMenuNpcId, ft.Id, StringComparison.Ordinal) &&
			state.PortraitActionMenuProgress > 0.02f;

		// Compute popover geometry upfront (respecting bottom dock / hero CTA clearance!)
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

		// Show ALL present characters on stage around the focused center character (up to 5 simultaneously:
		// center focus + near-left + near-right + far-left + far-right — works for BOTH transparent cutouts AND framed cards!).
		// 单人探索时只显示焦点立绘，避免旁人遮住切换箭头或快捷入口。
		bool renderWings = !singleFocusOnly && total >= 2 && dimNonFocused;
		TargetNpcSnapshot? nearLeft = null;
		TargetNpcSnapshot? nearRight = null;
		TargetNpcSnapshot? farLeft = null;
		TargetNpcSnapshot? farRight = null;

		if (renderWings)
		{
			var others = new List<TargetNpcSnapshot>(total - 1);
			for (int step = 1; step < total; step++)
				others.Add(snap.PresentNpcs[(focusIdx + step) % total]);

			int tc = others.Count;
			if (tc == 1)
			{
				nearLeft = others[0];
			}
			else if (tc >= 2)
			{
				// Symmetric cyclic framing: previous present character on left, next on right
				nearLeft = others[tc - 1];
				nearRight = others[0];
				if (tc >= 4)
				{
					farLeft = others[tc - 2];
					farRight = others[1];
				}
				else if (tc == 3)
				{
					farLeft = others[1];
				}
			}
		}

		// Compute balanced wing geometry supporting mixed transparent cutout sprites & framed portrait cards cleanly:
		float framedWingBaseH = isTransparent
			? MathF.Min(430f, MathF.Max(220f, theater.Height - (bottomUiClearance > 0f ? bottomUiClearance + 30f : 24f)))
			: focusH;
		float framedWingBottomY = isTransparent
			? MathF.Max(theater.Y + 190f, theater.Bottom - (bottomUiClearance > 0f ? bottomUiClearance + 14f : 6f))
			: focusBottomY;
		float transparentWingBaseH = isTransparent
			? focusH
			: MathF.Min(700f, MathF.Max(260f, theater.Height - 4f));

		(float W, float H, float BottomY) ComputeWingDims(in PortraitVisualInfo wInfo, bool isFar)
		{
			float asp = wInfo.Aspect > 0.2f ? Math.Clamp(wInfo.Aspect, 0.50f, 0.96f) : 0.684f;
			if (wInfo.HasTransparency)
			{
				float sc = isFar
					? (dimNonFocused ? 0.82f : (isTransparent ? 0.72f : 0.74f))
					: (dimNonFocused ? 0.94f : (isTransparent ? 0.86f : 0.88f));
				float h = MathF.Max(180f, MathF.Floor(transparentWingBaseH * sc));
				float w = Math.Clamp(MathF.Round(h * asp), 130f, MathF.Min(340f, theater.Width * 0.30f));
				h = MathF.Round(w / asp);
				return (w, h, theater.Bottom);
			}
			else
			{
				float sc = isFar ? 0.60f : (dimNonFocused ? 0.82f : 0.76f);
				float h = MathF.Max(140f, MathF.Floor(framedWingBaseH * sc));
				float w = Math.Clamp(MathF.Round(h * asp), 108f, MathF.Min(250f, theater.Width * 0.24f));
				h = MathF.Round(w / asp);
				return (w, h, framedWingBottomY);
			}
		}

		// Gently nudge ensemble clear of left 2x2 icons & expanded Top-Right Minimap
		float leftSafeBound = dimNonFocused ? theater.X : MathF.Max(theater.X, 118f);
		float rightSafeBound = (!dimNonFocused && focusBottomY - framedWingBaseH * 0.76f < minimapGuardBottomY)
			? MathF.Min(theater.Right, minimapGuardX + 36f)
			: theater.Right;

		PortraitVisualInfo nearLeftInfo = default;
		PortraitVisualInfo nearRightInfo = default;
		(float W, float H, float BottomY) nlDim = default;
		(float W, float H, float BottomY) nrDim = default;
		if (nearLeft is not null)
		{
			nearLeftInfo = cb.ResolvePortraitInfo(nearLeft);
			nlDim = ComputeWingDims(in nearLeftInfo, isFar: false);
		}
		if (nearRight is not null)
		{
			nearRightInfo = cb.ResolvePortraitInfo(nearRight);
			nrDim = ComputeWingDims(in nearRightInfo, isFar: false);
		}

		float ResolveWingOverlap(in PortraitVisualInfo wInfo, float wWidth)
		{
			if (isTransparent && wInfo.HasTransparency)
				return dimNonFocused ? MathF.Round(focusW * 0.16f) : MathF.Round(focusW * 0.24f);
			if (wInfo.HasTransparency)
				return MathF.Round(wWidth * 0.12f); // transparent character stands neatly beside framed center card
			return isTransparent ? MathF.Round(focusW * 0.06f) : -14f; // framed cards keep a crisp 14px breathing gap
		}

		float nlOverlap = nearLeft is not null ? ResolveWingOverlap(in nearLeftInfo, nlDim.W) : 0f;
		float nrOverlap = nearRight is not null ? ResolveWingOverlap(in nearRightInfo, nrDim.W) : 0f;

		if (nearLeft is not null && nearRight is not null && !dimNonFocused)
		{
			float desiredRightEdge = focusCard.Right - nrOverlap + nrDim.W;
			if (desiredRightEdge > rightSafeBound)
			{
				float shiftLeft = desiredRightEdge - rightSafeBound;
				float maxShift = MathF.Max(0f, (focusCard.X + nlOverlap - nlDim.W) - leftSafeBound);
				float appliedShift = MathF.Min(shiftLeft, maxShift);
				if (appliedShift > 1f)
				{
					focusCard = new EgoRect(focusCard.X - appliedShift, focusCard.Y, focusCard.Width, focusCard.Height);
					if (popoverVisible)
					{
						var popBounds = new EgoRect(theater.X, theater.Y, theater.Width, MathF.Max(220f, MathF.Min(theater.Bottom, popoverBottomLimit) - theater.Y));
						popoverRect = ComputeGalPortraitPopoverRect(focusCard, popBounds, in focusInfo, minimapGuardX, minimapGuardBottomY, out popoverOnRight);
						pointerInPopover = popoverRect.Contains(ui.Input.PointerPos);
						wingBlocked = inputBlocked || pointerInPopover;
					}
				}
			}
		}

		EgoRect nearLeftRect = default;
		EgoRect nearRightRect = default;
		if (nearLeft is not null)
		{
			float lx = focusCard.X + nlOverlap - nlDim.W;
			if (lx + nlDim.W * 0.45f >= theater.X)
			{
				lx = MathF.Max(theater.X - 10f, lx);
				nearLeftRect = new EgoRect(lx, MathF.Max(theater.Y + 4f, nlDim.BottomY - nlDim.H), nlDim.W, nlDim.H);
			}
		}
		if (nearRight is not null)
		{
			float rx = focusCard.Right - nrOverlap;
			if (rx + nrDim.W * 0.55f <= theater.Right + 10f)
			{
				rx = MathF.Min(theater.Right - nrDim.W + 10f, rx);
				nearRightRect = new EgoRect(rx, MathF.Max(theater.Y + 4f, nrDim.BottomY - nrDim.H), nrDim.W, nrDim.H);
			}
		}

		// Foreground center portrait ALWAYS wins click/hover hit-testing over overlapping background wings!
		bool pointerInFocusCard = !wingBlocked && focusCard.Contains(ui.Input.PointerPos);
		bool bgWingBlocked = wingBlocked || pointerInFocusCard;

		// Painter's Order Pass 1: Recessed Far Wings (visible on 4+ / 5+ bustling rooms!)
		if (farLeft is not null && !nearLeftRect.IsEmpty)
		{
			PortraitVisualInfo flInfo = cb.ResolvePortraitInfo(farLeft);
			var flDim = ComputeWingDims(in flInfo, isFar: true);
			float flOverlap = flInfo.HasTransparency ? MathF.Round(flDim.W * 0.28f) : MathF.Round(flDim.W * 0.14f);
			float flX = nearLeftRect.X - flDim.W + flOverlap;
			if (flX + flDim.W * 0.5f >= theater.X - 12f)
			{
				var flR = new EgoRect(MathF.Max(theater.X - 18f, flX), MathF.Max(theater.Y + 6f, flDim.BottomY - flDim.H), flDim.W, flDim.H);
				DrawGalgamePortraitCard(ui, state, farLeft, in flInfo, flR, isFocused: false, showQuickRow: false, baseAlpha: 0.72f, bgWingBlocked, in cb, bottomUiClearance, dimNonFocused, hideBottomNameplates, layerZ: 0);
			}
		}
		if (farRight is not null && !nearRightRect.IsEmpty)
		{
			PortraitVisualInfo frInfo = cb.ResolvePortraitInfo(farRight);
			var frDim = ComputeWingDims(in frInfo, isFar: true);
			float frOverlap = frInfo.HasTransparency ? MathF.Round(frDim.W * 0.28f) : MathF.Round(frDim.W * 0.14f);
			float frX = nearRightRect.Right - frOverlap;
			if (frX + frDim.W * 0.5f <= rightSafeBound + 28f)
			{
				var frR = new EgoRect(MathF.Min(theater.Right - frDim.W + 18f, frX), MathF.Max(theater.Y + 6f, frDim.BottomY - frDim.H), frDim.W, frDim.H);
				DrawGalgamePortraitCard(ui, state, farRight, in frInfo, frR, isFocused: false, showQuickRow: false, baseAlpha: 0.72f, bgWingBlocked, in cb, bottomUiClearance, dimNonFocused, hideBottomNameplates, layerZ: 0);
			}
		}

		// Painter's Order Pass 2: Near Left & Near Right Clickable Wings
		if (nearLeft is not null && !nearLeftRect.IsEmpty)
		{
			DrawGalgamePortraitCard(ui, state, nearLeft, in nearLeftInfo, nearLeftRect, isFocused: false, showQuickRow: false, baseAlpha: dimNonFocused ? 0.94f : 0.92f, bgWingBlocked, in cb, bottomUiClearance, dimNonFocused, hideBottomNameplates, layerZ: 1);
		}
		if (nearRight is not null && !nearRightRect.IsEmpty)
		{
			DrawGalgamePortraitCard(ui, state, nearRight, in nearRightInfo, nearRightRect, isFocused: false, showQuickRow: false, baseAlpha: dimNonFocused ? 0.94f : 0.92f, bgWingBlocked, in cb, bottomUiClearance, dimNonFocused, hideBottomNameplates, layerZ: 1);
		}

		// Painter's Order Pass 3: Center Focused Standing Portrait (clean artwork, click pops Gal/SLG menu!)
		DrawGalgamePortraitCard(ui, state, ft, in focusInfo, focusCard, isFocused: true, showQuickRow: showInlineQuickRow, baseAlpha: state.FocusTransitionAlpha, wingBlocked, in cb, bottomUiClearance, dimNonFocused: false, hideBottomNameplates, layerZ: 3);

		// Clean Stage Carousel Arrows (‹ / ›): Blue Archive far-edge arrows when useEdgeArrows is true, else corridor arrows!
		if (showInlineQuickRow && total >= 2)
		{
			EgoRect prevR;
			EgoRect nextR;
			if (useEdgeArrows && !edgeArrowBounds.IsEmpty)
			{
				float edgeW = ui.Input.IsTouchMode ? 46f : 34f;
				const float edgeH = 44f;
				float edgeY = edgeArrowBounds.Center.Y - edgeH * 0.5f;
				prevR = new EgoRect(edgeArrowBounds.X + 2f, edgeY, edgeW, edgeH);
				nextR = new EgoRect(edgeArrowBounds.Right - edgeW - 2f, edgeY, edgeW, edgeH);
			}
			else
			{
				const float arrowSz = 26f;
				float arrowY = focusCard.Y + focusCard.Height * 0.46f - arrowSz * 0.5f;
				prevR = new EgoRect(focusCard.X - arrowSz - 4f, arrowY, arrowSz, arrowSz);
				nextR = new EgoRect(focusCard.Right + 4f, arrowY, arrowSz, arrowSz);
			}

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
					FillColor = idxHov ? EgoOrbitalPalette.ObsidianSelected : MainLobbyViews.Glass,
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
		bool isLight = MainLobbyViews.Glass.RelativeLuminance() >= 0.35f;
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = rect,
			FillColor = hov
				? (isLight ? EgoColor.FromRgba(255, 255, 255, 245) : EgoOrbitalPalette.ObsidianSelected.WithAlpha(0.92f))
				: (isLight ? EgoColor.FromRgba(248, 252, 255, 200) : EgoColor.FromRgba(10, 18, 34, 168)),
			BorderColor = hov ? EgoOrbitalPalette.ElectricCyan : (isLight ? EgoColor.FromRgba(18, 138, 250, 82) : EgoOrbitalPalette.BorderDim.WithAlpha(0.65f)),
			BorderWidth = hov ? 1.3f : 1.0f,
			Radius = EgoCornerRadii.All(MathF.Min(10f, rect.Width * 0.5f)),
			Shadow = new EgoShadow(0f, 3f, 8f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)44 : (byte)96)),
			ZIndex = 14,
		});
		EgoColor icCol = hov
			? EgoOrbitalPalette.ElectricCyan
			: (isLight ? MainLobbyViews.Ink : EgoColor.White);
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.Center.X - 8f, rect.Center.Y - 8f, 16f, 16f),
			CyberIcons.PackTextureId(icon, icCol),
			EgoColor.White, default, 15);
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
			FillColor = CyberTokens.BgInputDark,
			BorderColor = accent.WithAlpha(0.65f),
			BorderWidth = 1f,
			Radius = EgoCornerRadii.All(9f),
		});
		if (info.TextureId != 0UL)
			DrawAspectFittedPortrait(ui, new EgoRect(avR.X + 1.5f, avR.Y + 1.5f, avR.Width - 3f, avR.Height - 3f), info.TextureId, info.Aspect, EgoColor.White, radius: 8f);
		else
			ui.DrawBuffer.AddText(new EgoRect(avR.X, avR.Center.Y - 14f, avR.Width, 28f), ui.TextArena.Alloc(ft.Monogram), 24f, EgoOrbitalPalette.TextBright, bold: true, textAlign: EgoAlign.Center);

		string compLbl = ft.IsFollowing ? ViewText.Get("ui.exploration.exploration_ego_ui.compact_horizontal_focus_card.comp_lbl") : ViewText.Get("ui.exploration.exploration_ego_ui.compact_horizontal_focus_card.comp_lbl.2");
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
		string metaStr = ViewText.Format("ui.exploration.exploration_ego_ui.compact_horizontal_focus_card.meta_str", ("title", ft.Title), ("favorability_percent", ft.FavorabilityPercent), ("favor_rank", ft.FavorRank));
		float metaH = MathF.Max(14f, ui.MeasureText(metaStr.AsSpan(), 10.4f, bold: false).Y);
		ui.DrawBuffer.AddText(new EgoRect(tx, card.Y + 10f + nameH, tw, metaH + 2f), ui.TextArena.Alloc(metaStr), 10.4f, readableSub, bold: false, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1);

		if (cardH >= 74f)
		{
			string deckMood = ViewText.Format("ui.exploration.exploration_ego_ui.compact_horizontal_focus_card.deck_mood", ("focused_deck_text", state.FocusedDeckText), ("focused_mood_text", state.FocusedMoodText));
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
		in Callbacks cb,
		float bottomUiClearance = 0f,
		bool dimNonFocused = false,
		bool hideBottomNameplates = false,
		int layerZ = 0)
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
		ulong portraitTex = info.TextureId;
		int zBase = isFocused ? Math.Max(3, layerZ) : Math.Max(0, layerZ);

		// =====================================================================
		// MODE A: True Transparent Cutout Galgame Standing Sprite (HasTransparency == true)
		// ZERO background slab, ZERO rectangular card border — character stands directly in the room!
		// =====================================================================
		if (info.HasTransparency && portraitTex != 0UL)
		{
			EgoColor imgTint = isFocused
				? EgoColor.White.WithAlpha(alpha)
				: (dimNonFocused
					? EgoColor.FromFloats(0.58f, 0.62f, 0.72f, alpha)
					: (hov
						? EgoColor.FromFloats(0.98f, 0.99f, 1.00f, alpha)
						: EgoColor.FromFloats(0.84f, 0.88f, 0.96f, alpha)));
			ui.DrawBuffer.AddImage(card, portraitTex, imgTint, default, zBase);

			if (!hideBottomNameplates && isFocused && showQuickRow)
			{
				bool isLight = MainLobbyViews.Glass.RelativeLuminance() >= 0.35f;
				string rankLetter = ExtractFavorRankLetter(npc.FavorRank);
				string bondTxt = $"{rankLetter} {npc.FavorabilityPercent}%";
				float nameW = ui.MeasureText(npc.ShortName.AsSpan(), 14.0f, bold: true).X;
				float bondW = MathF.Max(56f, ui.MeasureText(bondTxt.AsSpan(), 9.8f, bold: true, monospace: true).X + 24f);
				float pillW = MathF.Min(card.Width, nameW + bondW + 38f);
				float pillY = card.Bottom - bottomUiClearance - 38f;
				var pillR = new EgoRect(card.Center.X - pillW * 0.5f, pillY, pillW, 32f);
				EgoColor pillBg = isLight
					? EgoColor.FromRgba(250, 253, 255, 232).WithAlpha(alpha)
					: EgoColor.FromRgba(10, 18, 34, 218).WithAlpha(alpha);
				EgoColor pillBrd = menuActiveForNpc
					? EgoOrbitalPalette.ChampagneGold
					: (isLight ? MainLobbyViews.Ocean.WithAlpha(0.76f) : accent.WithAlpha(0.84f));
				EgoColor pillFg = (isLight ? MainLobbyViews.Ink : EgoColor.White).WithAlpha(alpha);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = pillR,
					FillColor = pillBg,
					BorderColor = pillBrd.WithAlpha(alpha),
					BorderWidth = menuActiveForNpc ? 1.6f : 1.15f,
					Chamfer = new EgoCornerRadii(10f, 0f, 10f, 0f),
					Radius = new EgoCornerRadii(0f, 8f, 0f, 8f),
					Shadow = new EgoShadow(0f, 4f, 12f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)52 : (byte)124)),
					ZIndex = zBase + 3,
				});
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(pillR.X + 10f, pillR.Y + 7f, 3f, pillR.Height - 14f),
					FillColor = (isLight ? MainLobbyViews.Ocean : accent).WithAlpha(alpha),
					Radius = EgoCornerRadii.All(1.5f),
					ZIndex = zBase + 4,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(pillR.X + 18f, pillR.Center.Y - 9f, nameW + 6f, 19f),
					ui.TextArena.Alloc(npc.ShortName), 14.0f, pillFg,
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 4);
				DrawGalPortraitBondBadge(ui, new EgoRect(pillR.Right - bondW - 8f, pillR.Center.Y - 10f, bondW, 20f), rankLetter, bondTxt, alpha, zIndex: zBase + 4);
			}
			else if (!hideBottomNameplates && !isFocused && !dimNonFocused && (hov || layerZ >= 1))
			{
				float tipAlpha = hov ? 0.96f : 0.78f;
				float nw = MathF.Max(70f, ui.MeasureText(npc.ShortName.AsSpan(), 11.4f, bold: true).X + 20f);
				var tipR = new EgoRect(card.Center.X - nw * 0.5f, card.Bottom - bottomUiClearance - 32f, nw, 24f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = tipR,
					FillColor = EgoColor.FromRgba(10, 18, 34, (byte)(212 * tipAlpha)),
					BorderColor = (hov ? EgoOrbitalPalette.ChampagneGold : accent).WithAlpha(0.76f * tipAlpha),
					BorderWidth = hov ? 1.2f : 0.9f,
					Radius = EgoCornerRadii.All(12f),
					ZIndex = zBase + 1,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(tipR.X + 4f, tipR.Center.Y - 7.5f, tipR.Width - 8f, 15f),
					ui.TextArena.Alloc(npc.ShortName), 11.4f, EgoColor.White.WithAlpha(tipAlpha),
					bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 2);
			}
		}
		else
		{
			// =================================================================
			// MODE B: Refined Blue Archive Memorial / Editorial Portrait Frame
			// Used for opaque full-scene illustrations (e.g. BYOD eraOCG2 scenes) so
			// art is NEVER hat-cropped and floats cleanly in both center and flanking slots!
			// =================================================================
			bool isLight = MainLobbyViews.Glass.RelativeLuminance() >= 0.35f;
			bool hasCaptionBand = !hideBottomNameplates && isFocused && showQuickRow;
			float captionH = hasCaptionBand ? 38f : 0f;
			const float mat = 6f;

			EgoColor matTop = isLight
				? MainLobbyViews.Glass.WithAlpha(alpha)
				: EgoColor.FromRgba(16, 26, 48, 224).WithAlpha(alpha);
			EgoColor matBot = isLight
				? CyberTokens.BgModalBot.WithAlpha(alpha)
				: EgoColor.FromRgba(11, 18, 36, 236).WithAlpha(alpha);
			EgoColor rimCol = menuActiveForNpc
				? EgoOrbitalPalette.ChampagneGold
				: (isFocused || hov
					? (isLight ? MainLobbyViews.Ocean.WithAlpha(0.75f) : accent.WithAlpha(0.78f))
					: accent.WithAlpha(0.42f));

			// Sleek Frosted Glass Outer Mat with soft drop shadow & Blue Archive bottom-right chamfer
			ui.DrawBuffer.AddRect(new EgoDrawCmd
			{
				Kind = EgoDrawCmdKind.SdfRect,
				Rect = card,
				FillColor = matTop,
				GradientEndColor = matBot,
				GradientAngleDeg = 135f,
				BorderColor = rimCol.WithAlpha(alpha),
				BorderWidth = menuActiveForNpc ? 2.0f : (hov ? 1.5f : 1.15f),
				Chamfer = new EgoCornerRadii(0f, 0f, 16f, 0f),
				Radius = new EgoCornerRadii(14f, 14f, 0f, 14f),
				Shadow = new EgoShadow(0f, 10f, 26f, 0f, EgoColor.FromRgba(6, 14, 30, isLight ? (byte)64 : (byte)138)),
				ZIndex = zBase,
			});

			var artR = new EgoRect(card.X + mat, card.Y + mat, card.Width - mat * 2f, MathF.Max(60f, card.Height - mat * 2f - captionH));
			if (portraitTex != 0UL)
			{
				EgoColor imgTint = isFocused
					? EgoColor.White.WithAlpha(alpha)
					: (dimNonFocused
						? EgoColor.FromFloats(0.56f, 0.60f, 0.70f, alpha)
						: EgoColor.FromFloats(0.84f, 0.88f, 0.96f, alpha));
				DrawAspectFittedPortrait(ui, artR, portraitTex, info.Aspect, imgTint, radius: 10f, zIndex: zBase);
			}
			else
			{
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = artR,
					FillColor = CyberTokens.BgSteelDeep.WithAlpha(alpha),
					Radius = EgoCornerRadii.All(10f),
					ZIndex = zBase,
				});
				ui.DrawBuffer.AddText(new EgoRect(artR.X, artR.Center.Y - 26f, artR.Width, 44f), ui.TextArena.Alloc(npc.Monogram), isFocused ? 46f : 32f, EgoOrbitalPalette.TextBright.WithAlpha(alpha), bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 1);
			}

			// Top-Right Companion Status Ribbon (only when following & in Lobby mode)
			if (!hideBottomNameplates && npc.IsFollowing && artR.Width >= 116f)
			{
				EgoColor pCol = npc.IsLeadPartner ? EgoOrbitalPalette.ChampagneGold : EgoOrbitalPalette.EmeraldGlow;
				EgoColor badgeBgDark = MainLobbyViews.Navy;
				EgoColor pTextCol = pCol.EnsureReadableOn(badgeBgDark, minRatio: 4.5f);
				string compLabel = npc.IsLeadPartner ? ViewText.Get("ui.exploration.exploration_ego_ui.galgame_portrait_card.comp_label") : ViewText.Get("ui.exploration.exploration_ego_ui.galgame_portrait_card.comp_label.2");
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
					ZIndex = zBase + 1,
				});
				float tx = tagR.X + 6f;
				if (npc.IsLeadPartner)
				{
					ui.DrawBuffer.AddImage(new EgoRect(tx, tagR.Center.Y - 5f, 10f, 10f), CyberIcons.PackTextureId(CyberIcon.Star, pTextCol), EgoColor.White, default, zBase + 2);
					tx += 12f;
				}
				ui.DrawBuffer.AddText(new EgoRect(tx, tagR.Y + 3.5f, tagR.Right - tx - 5f, 14f), ui.TextArena.Alloc(compLabel), 9.4f, pTextCol, bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 2);
			}

			// Integrated Clean Bottom Caption Bar inside the frosted mat (Name + Role + Bond Badge!)
			if (hasCaptionBand)
			{
				float capY = artR.Bottom + 5f;
				float capH = MathF.Max(28f, card.Bottom - capY - 4f);
				string rankLetter = ExtractFavorRankLetter(npc.FavorRank);
				string bondTxt = $"{rankLetter} {npc.FavorabilityPercent}%";
				float bondW = MathF.Max(58f, ui.MeasureText(bondTxt.AsSpan(), 9.8f, bold: true, monospace: true).X + 24f);
				var bondR = new EgoRect(card.Right - bondW - 14f, capY + (capH - 20f) * 0.5f, bondW, 20f);
				DrawGalPortraitBondBadge(ui, bondR, rankLetter, bondTxt, alpha, zIndex: zBase + 1);

				// Left cyan vertical accent tick + Character Name + Subtle Role Subtitle
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = new EgoRect(card.X + 10f, capY + 6f, 3f, capH - 12f),
					FillColor = accent.WithAlpha(alpha),
					Radius = EgoCornerRadii.All(1.5f),
					ZIndex = zBase + 1,
				});

				EgoColor capNameCol = (isLight ? MainLobbyViews.Ink : EgoColor.White).WithAlpha(alpha);
				EgoColor capSubCol = CyberTokens.CyanBright.WithAlpha(alpha);
				float nmX = card.X + 18f;
				float nmMaxW = MathF.Max(60f, bondR.X - nmX - 8f);
				float nmW = MathF.Min(nmMaxW, ui.MeasureText(npc.ShortName.AsSpan(), 14.2f, bold: true).X + 6f);
				ui.DrawBuffer.AddText(
					new EgoRect(nmX, capY + (capH - 19f) * 0.5f, nmW, 20f),
					ui.TextArena.Alloc(npc.ShortName), 14.2f, capNameCol,
					bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 1);

				float subX = nmX + nmW + 4f;
				float subAvailW = bondR.X - subX - 6f;
				if (subAvailW >= 42f && !string.IsNullOrWhiteSpace(npc.Title))
				{
					ui.DrawBuffer.AddText(
						new EgoRect(subX, capY + (capH - 14f) * 0.5f + 1f, subAvailW, 16f),
						ui.TextArena.Alloc(npc.Title), 10.6f, capSubCol,
						bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 1);
				}

				if (hov && !menuActiveForNpc)
				{
					const string cueTxt = "点击展开互动 ▸";
					float cueW = MathF.Max(96f, ui.MeasureText(cueTxt.AsSpan(), 9.8f, bold: true).X + 20f);
					var cueR = new EgoRect(artR.Center.X - cueW * 0.5f, artR.Bottom - 28f, cueW, 21f);
					ui.DrawBuffer.AddRect(new EgoDrawCmd
					{
						Kind = EgoDrawCmdKind.SdfRect,
						Rect = cueR,
						FillColor = MainLobbyViews.Glass,
						BorderColor = EgoOrbitalPalette.ElectricCyan.WithAlpha(0.84f),
						BorderWidth = 1f,
						Radius = EgoCornerRadii.All(10.5f),
						ZIndex = zBase + 2,
					});
					ui.DrawBuffer.AddText(new EgoRect(cueR.X + 4f, cueR.Y + 3.5f, cueR.Width - 8f, 14f), ui.TextArena.Alloc(cueTxt), 9.8f, EgoOrbitalPalette.SoftCyan, bold: true, textAlign: EgoAlign.Center, zIndex: zBase + 3);
				}
			}
			else if (!hideBottomNameplates && !isFocused && !dimNonFocused)
			{
				// Compact bottom nameplate on flanking framed portrait cards so players immediately see who else is in the room!
				float nw = MathF.Min(artR.Width - 10f, MathF.Max(64f, ui.MeasureText(npc.ShortName.AsSpan(), 11.0f, bold: true).X + 18f));
				var tipR = new EgoRect(artR.Center.X - nw * 0.5f, artR.Bottom - 28f, nw, 22f);
				ui.DrawBuffer.AddRect(new EgoDrawCmd
				{
					Kind = EgoDrawCmdKind.SdfRect,
					Rect = tipR,
					FillColor = MainLobbyViews.Navy.WithAlpha(hov ? 0.96f : 0.86f),
					BorderColor = (hov ? EgoOrbitalPalette.ChampagneGold : accent).WithAlpha(0.80f),
					BorderWidth = hov ? 1.2f : 0.9f,
					Radius = EgoCornerRadii.All(11f),
					ZIndex = zBase + 1,
				});
				ui.DrawBuffer.AddText(
					new EgoRect(tipR.X + 4f, tipR.Center.Y - 7f, tipR.Width - 8f, 14f),
					ui.TextArena.Alloc(npc.ShortName), 11.0f, EgoColor.White.WithAlpha(alpha),
					bold: true, textAlign: EgoAlign.Center, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: zBase + 2);
			}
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
		float popW = MathF.Min(theater.Width - 8f, 304f);
		bool hasOutfits = focusInfo.AvailableOutfitCount > 1;
		// Header (56) + 5 primary/split rows + optional outfit row + dossier row + padding
		float popH = 66f + (hasOutfits ? 7 : 6) * 47f + 12f;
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
		ui.DrawBuffer.AddText(new EgoRect(x, y, w, 15f), ui.TextArena.Alloc(ViewText.Format("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.true", ("favor_rank", npc.FavorRank), ("favorability_percent", npc.FavorabilityPercent), ("mood", npc.Mood))), 10.2f, readableAcc.WithAlpha(p), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: z + 2);
		y += 18f;

		// Thin Bond Progress Hairline
		var barBg = new EgoRect(x, y, w, 4.5f);
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = barBg, FillColor = EgoOrbitalPalette.TrackRing.WithAlpha(p), Radius = EgoCornerRadii.All(2.2f), ZIndex = z + 1 });
		float fillW = Math.Clamp(npc.FavorabilityPercent / 100f, 0.04f, 1f) * w;
		ui.DrawBuffer.AddRect(new EgoDrawCmd { Kind = EgoDrawCmdKind.SdfRect, Rect = new EgoRect(x, y, fillW, 4.5f), FillColor = EgoOrbitalPalette.RoseOrbit.WithAlpha(p), GradientEndColor = EgoOrbitalPalette.ChampagneGold.WithAlpha(p), GradientAngleDeg = 0f, Radius = EgoCornerRadii.All(2.2f), ZIndex = z + 2 });
		y += 12f;

		const float rowGap = 5f;
		float rowH = MathF.Max(22f, MathF.Floor((pop.Bottom - y - 6f) / (focusInfo.AvailableOutfitCount > 1 ? 7f : 6f)) - rowGap);
		bool blocked = inputBlocked;

		// 1. 日常畅谈 (100)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover"), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.2"), CyberIcon.ScrollText, EgoOrbitalPalette.ElectricCyan, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(100);
			return;
		}
		y += rowH + rowGap;

		// 2. 1v1 决斗切磋 (101)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.3"), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.4"), CyberIcon.Swords, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(101);
			return;
		}
		y += rowH + rowGap;

		// 3. 2v2 双打共斗 (102)
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.5"), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.6"), CyberIcon.Shield, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(102);
			return;
		}
		y += rowH + rowGap;

		// 4. Split Gal Social Row: [赠送卡包 104] | [咖啡闲聊 105]
		float halfW = (w - 6f) * 0.5f;
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, halfW, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.7"), "", CyberIcon.Gift, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(104);
			return;
		}
		if (DrawGalPopoverOptionRow(ui, new EgoRect(x + halfW + 6f, y, halfW, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.8"), "", CyberIcon.Heart, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
		{
			state.PortraitActionMenuNpcId = "";
			cb.ExecuteCommand(105);
			return;
		}
		y += rowH + rowGap;

		// 5. Companion Management Row: [邀请同行] or [★ 设主搭档 | 暂别]
		if (npc.IsFollowing && !npc.IsLeadPartner)
		{
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, halfW, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.9"), "", CyberIcon.Star, EgoOrbitalPalette.ChampagneGold, p, blocked, z + 2))
			{
				cb.SetLeadCompanion(npc.Id);
				return;
			}
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x + halfW + 6f, y, halfW, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.10"), "", CyberIcon.UserRound, EgoOrbitalPalette.TextMuted, p, blocked, z + 2))
			{
				cb.ToggleCompanion(npc.Id);
				return;
			}
		}
		else
		{
			string compLbl = npc.IsFollowing ? ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.10") : ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.comp_lbl");
			string compSub = npc.IsFollowing ? (npc.IsLeadPartner ? ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.comp_sub") : ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.comp_sub.2")) : ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.comp_sub.3");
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
			string outLbl = ViewText.Format("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.out_lbl", ("outfit_label", focusInfo.OutfitLabel));
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), outLbl, ViewText.Format("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.11", ("available_outfit_count", focusInfo.AvailableOutfitCount)), CyberIcon.Sparkles, EgoOrbitalPalette.SoftCyan, p, blocked, z + 2))
			{
				cb.CycleNpcOutfit(npc.Id);
				return;
			}
			y += rowH + rowGap;
		}

		// 7. Character Dossier Row
		if (y + rowH <= pop.Bottom - 4f)
		{
			if (DrawGalPopoverOptionRow(ui, new EgoRect(x, y, w, rowH), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.12"), ViewText.Get("ui.exploration.exploration_ego_ui.gal_portrait_action_popover.13"), CyberIcon.BookOpen, EgoOrbitalPalette.RoseOrbit, p, blocked, z + 2))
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

	private static void DrawGalPortraitBondBadge(EgoUi ui, EgoRect rect, string rankLetter, string text, float alpha, int zIndex = 0)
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
			ZIndex = zIndex,
		});
		ui.DrawBuffer.AddImage(
			new EgoRect(rect.X + 6f, rect.Center.Y - 5f, 10f, 10f),
			CyberIcons.PackTextureId(CyberIcon.Heart, fg.WithAlpha(alpha)),
			EgoColor.White, default, zIndex + 1);
		ui.DrawBuffer.AddText(
			new EgoRect(rect.X + 18f, rect.Y + 3f, rect.Width - 22f, 14f),
			ui.TextArena.Alloc(text), 9.6f, fg.WithAlpha(alpha),
			bold: true, textAlign: EgoAlign.Center, monospace: true, zIndex: zIndex + 1);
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


	// =========================================================================
	// 3. Shared Compact UI Helpers (Stat Bars, Pills, Toast)
	// =========================================================================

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

		bool openDownward = lipRect.Y < stageArea.Center.Y;
		float drawerW = MathF.Min(880f, MathF.Max(300f, stageArea.Right - lipRect.X - 16f));
		int cols = drawerW >= 740f ? 3 : (drawerW >= 460f ? 2 : 1);
		const float rowH = 54f;
		const float gapX = 8f;
		const float gapY = 7f;
		const float hdrH = 42f;
		const float pad = 12f;
		int rows = Math.Max(1, (total + cols - 1) / cols);
		float contentH = rows * rowH + Math.Max(0, rows - 1) * gapY;
		float availDrawerH = openDownward
			? MathF.Max(160f, stageArea.Bottom - lipRect.Bottom - 16f)
			: MathF.Max(160f, lipRect.Y - stageArea.Y - 12f);
		float maxDrawerH = MathF.Min(410f, availDrawerH);
		float drawerH = Math.Clamp(hdrH + pad * 2f + contentH + 6f, 132f, maxDrawerH);
		float drawerY = openDownward
			? MathF.Min(stageArea.Bottom - drawerH - 8f, lipRect.Bottom + 6f)
			: MathF.Max(stageArea.Y + 6f, lipRect.Y - drawerH - 6f);
		var drawer = new EgoRect(lipRect.X, drawerY, drawerW, drawerH);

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
			string disLbl = ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.dis_lbl", ("party_count", snap.PartyCount));
			float disW = MeasureCompactPillWidth(ui, disLbl, hasIcon: true, hBtnH, minW: 88f);
			rx -= disW;
			if (DrawCompactPill(ui, state, EgoId.Hash("rr_disband"), new EgoRect(rx, hy, disW, hBtnH), disLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.AlertCrimson), EgoOrbitalPalette.AlertCrimson, inputBlocked, zIndex: z + 2))
				cb.DismissAllCompanions();
			rx -= 6f;
		}

		int notFollowingCount = snap.PresentNpcs.Count(static n => !n.IsFollowing);
		if (notFollowingCount > 0 && cb.InviteAllCompanions is not null)
		{
			string invLbl = ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.inv_lbl", ("not_following_count", notFollowingCount));
			float invW = MeasureCompactPillWidth(ui, invLbl, hasIcon: true, hBtnH, minW: 96f);
			rx -= invW;
			if (DrawCompactPill(ui, state, EgoId.Hash("rr_inv_all"), new EgoRect(rx, hy, invW, hBtnH), invLbl, CyberIcons.PackTextureId(CyberIcon.Users, EgoOrbitalPalette.EmeraldGlow), EgoOrbitalPalette.EmeraldGlow, inputBlocked, zIndex: z + 2))
				cb.InviteAllCompanions();
			rx -= 6f;
		}

		string title = ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.title", ("room_name", snap.RoomName), ("total", total));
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

			string fLbl = npc.IsFollowing ? ViewText.Get("ui.exploration.exploration_ego_ui.room_roster_drawer.f_lbl") : ViewText.Get("ui.exploration.exploration_ego_ui.room_roster_drawer.f_lbl.2");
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
				? ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.status_sub", ("rank_letter", rankLetter), ("favorability_percent", npc.FavorabilityPercent))
				: (npc.IsFollowing
					? ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.status_sub.2", ("rank_letter", rankLetter), ("favorability_percent", npc.FavorabilityPercent))
					: (npc.IsCardSpirit ? ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.status_sub.3", ("rank_letter", rankLetter), ("favorability_percent", npc.FavorabilityPercent)) : ViewText.Format("ui.exploration.exploration_ego_ui.room_roster_drawer.status_sub.4", ("rank_letter", rankLetter), ("favorability_percent", npc.FavorabilityPercent))));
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
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_act_2v2"), new EgoRect(bx, by, 114f, 34f), ViewText.Get("ui.exploration.exploration_ego_ui.incident_detail_modal.false"), CyberIcons.PackTextureId(CyberIcon.Shield, EgoOrbitalPalette.ChampagneGold), EgoOrbitalPalette.ChampagneGold, false, zIndex: 346))
			{
				state.ActiveIncidentModal = null;
				cb.ExecuteIncidentAction(inc, true);
			}
		}

		if (!inc.IsInCurrentRoom && !string.IsNullOrEmpty(inc.RoomId))
		{
			bx -= 104f;
			if (DrawCompactPill(ui, state, EgoId.Hash("inc_goto"), new EgoRect(bx, by, 96f, 34f), ViewText.Get("ui.exploration.exploration_ego_ui.incident_detail_modal.false.2"), CyberIcons.PackTextureId(CyberIcon.Compass, EgoOrbitalPalette.ElectricCyan), EgoOrbitalPalette.ElectricCyan, false, zIndex: 346))
			{
				state.ActiveIncidentModal = null;
				cb.MoveToRoom(inc.RoomId);
			}
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_dismiss"), new EgoRect(modal.X + 20f, by, 72f, 34f), ViewText.Get("ui.exploration.exploration_ego_ui.incident_detail_modal.false.3"), CyberIcons.PackTextureId(CyberIcon.Trash2, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false, zIndex: 346))
		{
			state.ActiveIncidentModal = null;
			cb.DismissIncident(inc.IncidentId);
		}

		if (DrawCompactPill(ui, state, EgoId.Hash("inc_later"), new EgoRect(modal.X + 98f, by, 68f, 34f), ViewText.Get("ui.exploration.exploration_ego_ui.incident_detail_modal.false.4"), CyberIcons.PackTextureId(CyberIcon.X, EgoOrbitalPalette.TextMuted), EgoOrbitalPalette.TextMuted, false, zIndex: 346))
			state.ActiveIncidentModal = null;

		if (ui.TryConsumePointerRelease(!modal.Contains(ui.Input.PointerPos)))
			state.ActiveIncidentModal = null;
	}
}
