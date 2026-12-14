using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Two-Tier Unlimited Character-Save Browser &amp; 4-Step Protagonist/Portrait New-Game Wizard:
/// <list type="bullet">
///   <item><see cref="RenderWorldEntry"/>：星辉物语入口 — 「继续游戏」与「开始新游戏」双主卡；</item>
///   <item><see cref="RenderWorldNewGame"/>：4 步角色创建向导（默认男/女双性别 + 内置 12 张 / Mod / 自定义玩家立绘选择器 + 故事模式独立卡组说明）；</item>
///   <item><see cref="RenderWorldLoadGame"/>：两层无限存档浏览器（左栏：无限角色存档列表；右栏：该角色下无限手动存档位 &amp; 最多 10 份每 10 分钟自动存档）。</item>
/// </list>
/// </summary>
public static class MainLobbyWorldEntryViews
{
	// =========================================================================
	// Screen A: World Entry Gate (开始新游戏 vs 继续游戏)
	// =========================================================================

	public static void RenderWorldEntry(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 26f + s.SafeLeft;
		float padR = 26f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 20f + s.SafeBottom;
		const float topBarH = 58f;

		WorldSaveSlotCatalog? cat = s.WorldSaveCatalog;
		IReadOnlyList<WorldCharacterProfileSummary> chars = cat?.Characters ?? [];
		bool hasSave = cat is { HasAnySave: true, CurrentSlot: not null };

		using (ui.Div("world_entry_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "we_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "we", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry"), vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "we_hp1", ViewText.Format("ui.lobby.main_lobby_world_entry.world_entry.we_hp1", ("count", chars.Count)), CyberTokens.CyanBright);
					RenderHeaderPill(ui, "we_hp2", cat?.CurrentSlot is { } role ? $"{role.PlayerName} [{role.PlayerGenderLabel}]" : ViewText.Get("lobby.profile.empty"), CyberTokens.Gold);
				});

			float innerW = MathF.Min(1180f, vpW - padL - padR);
			float innerX = padL + (vpW - padL - padR - innerW) * 0.5f;
			float bodyTop = padT + topBarH + 22f;
			float bodyH = MathF.Max(360f, vpH - bodyTop - padB - 34f);
			float gap = 22f;
			float colW = MathF.Floor((innerW - gap) * 0.5f);
			float cardH = MathF.Min(488f, bodyH);
			bool condensed = host.UiFontScale > 1.5f && cardH < 480f;
			float cardY = bodyTop + MathF.Max(0f, (bodyH - cardH) * 0.42f);

			// ── LEFT HERO CARD: CONTINUE / LOAD GAME (继续游戏) ──
			EgoColor contAccent = hasSave ? CyberTokens.Gold : CyberTokens.SilverBorder;
			using (ui.Column("we_continue_card")
				.Position(EgoPosition.Absolute).Inset(cardY, innerX).Size(colW, cardH)
				.Pad(24f).Gap(14f).Justify(EgoJustify.SpaceBetween)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
				.Border(hasSave ? 2.0f : 1.2f, contAccent)
				.Chamfer(22f, 8f, 22f, 8f)
				.Shadow(0f, 0f, hasSave ? 28f : 10f, hasSave ? CyberTokens.Gold.WithAlpha(0.28f) : EgoColor.Transparent))
			{
				CyberPrimitives.TechCornerBrackets(ui, "we_c_br", colW, cardH, contAccent);
				float cw = colW - 48f;

				using (ui.Column("we_c_top").Width(cw).Gap(10f))
				{
					using (ui.Row("we_c_hdr").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						using (ui.Row("we_c_tl").Gap(10f).Align(EgoAlign.Center))
						{
							using (ui.Div("we_c_bar").Size(4.5f, 28f).Bg(contAccent).Radius(2f)) { }
							CyberIcons.Render(ui, "we_c_ic", CyberIcon.Play, 22f, contAccent);
							ui.Label("we_c_t", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_c_t")).Bold().FontSize(25f).Color(hasSave ? CyberTokens.Gold : CyberTokens.TextMuted);
						}
						RenderTagBadge(ui, "we_c_en", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_c_en"), contAccent);
					}
					CyberPrimitives.CyanGlowDivider(ui, "we_c_div", cw);

					if (hasSave && cat?.CurrentSlot is { } latest)
					{
						if (!condensed)
							ui.Label("we_c_desc", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_c_desc"))
							.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

						using (ui.Column("we_latest_box").Width(cw).Pad(14f).Gap(10f)
							.Bg(CyberTokens.BgBlackBtn).Border(1.3f, CyberTokens.Gold.WithAlpha(0.65f)).Chamfer(14f, 6f, 14f, 6f))
						{
							float lcw = cw - 28f;
							using (ui.Row("we_lb_top").Width(lcw).Gap(12f).Align(EgoAlign.Center))
							{
								RenderPortraitThumb(ui, "we_lb_pt", 58f, 82f, latest.PlayerPortraitId, latest.PlayerGender, CyberTokens.Gold, in cb);
								using (ui.Column("we_lb_inf").Grow(1f).MinWidth(0f).Gap(5f))
								{
									using (ui.Row("we_lb_r1").Width(lcw - 72f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
									{
										using (ui.Row("we_lb_tags").Gap(6f).Align(EgoAlign.Center))
										{
											RenderTagBadge(ui, "we_lb_sl", $"★ {latest.Label}", CyberTokens.Gold);
											if (!condensed) RenderTagBadge(ui, "we_lb_md", latest.GameModeLabel, CyberTokens.CyanBright);
										}
										ui.Label("we_lb_ts", latest.SavedAtText).Ellipsis(1).FontSize(11.0f).Color(CyberTokens.TextMuted);
									}
									ui.Label("we_lb_day", ViewText.Format("ui.lobby.main_lobby_world_entry.world_entry.we_lb_day", ("day", latest.Day), ("weekday", latest.Weekday), ("clock_text", latest.ClockText), ("location_label", latest.LocationLabel)))
										.Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary).Ellipsis(1);
									ui.Label("we_lb_dk", condensed ? latest.PlayerName : ViewText.Format("ui.lobby.main_lobby_world_entry.world_entry.we_lb_dk", ("starter_deck_name", latest.StarterDeckName)))
										.FontSize(11.6f).Color(CyberTokens.TextMuted).Ellipsis(1);
								}
							}

							float tileW = MathF.Floor((lcw - 16f) / 3f);
							if (!condensed)
							using (ui.Row("we_lb_tiles").Width(lcw).Gap(8f))
							{
								RenderMiniMetricTile(ui, "we_m1", tileW, ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_m1"), $"{latest.PlayerName} [{latest.PlayerGenderLabel}]", CyberTokens.CyanBright);
								RenderMiniMetricTile(ui, "we_m2", tileW, ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_m2"), $"{latest.DpCoins} DP · ★{latest.Reputation}", CyberTokens.Gold);
								RenderMiniMetricTile(ui, "we_m3", tileW, ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_m3"), ViewText.Format("ui.lobby.main_lobby_world_entry.world_entry.we_m3.2", ("unlocked_spirit_count", latest.UnlockedSpiritCount), ("total_spirit_count", latest.TotalSpiritCount), ("tower_best_floor", latest.TowerBestFloor)), CyberTokens.Mint);
							}
						}
					}
					else
					{
						using (ui.Column("we_c_empty").Width(cw).Pad(22f).Gap(10f).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(14f, 6f, 14f, 6f))
						{
							CyberIcons.Render(ui, "we_ce_ic", CyberIcon.Compass, 36f, CyberTokens.TextMuted);
							ui.Label("we_ce_t", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_ce_t")).Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
							ui.Label("we_ce_b", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_ce_b"))
								.Width(cw - 44f).FontSize(12.6f).Color(CyberTokens.TextMuted);
						}
					}
				}

				using (ui.Column("we_c_btns").Width(cw).Gap(10f))
				{
					if (hasSave)
					{
						if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "we_btn_quick_cont", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_btn_quick_cont"), cw, 50f, 17f))
							cb.QuickContinueWorld();
					}
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_browse_saves", ViewText.Format("ui.lobby.main_lobby_world_entry.world_entry.we_btn_browse_saves", ("count", chars.Count)), cw, 44f, primary: false, fontSize: 13.8f, icon: CyberIcon.FolderOpen))
					{
						cb.RefreshWorldSaves();
						s.LoadSaveAreaTab = 0;
						s.WorldSaveListScroll.ResetScroll();
						s.CharacterListScroll.ResetScroll();
						s.NavigateTo(LobbyScreen.WorldLoadGame);
					}
				}
			}

			// ── RIGHT HERO CARD: NEW GAME (开始新游戏) ──
			EgoColor newAccent = !hasSave ? CyberTokens.LimeBright : CyberTokens.CyanBright;
			using (ui.Column("we_newgame_card")
				.Position(EgoPosition.Absolute).Inset(cardY, innerX + colW + gap).Size(colW, cardH)
				.Pad(24f).Gap(14f).Justify(EgoJustify.SpaceBetween)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
				.Border(!hasSave ? 2.0f : 1.4f, newAccent)
				.Chamfer(22f, 8f, 22f, 8f)
				.Shadow(0f, 0f, !hasSave ? 28f : 16f, newAccent.WithAlpha(0.28f)))
			{
				CyberPrimitives.TechCornerBrackets(ui, "we_n_br", colW, cardH, newAccent);
				float cw = colW - 48f;

				using (ui.Column("we_n_top").Width(cw).Gap(10f))
				{
					using (ui.Row("we_n_hdr").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						using (ui.Row("we_n_tl").Gap(10f).Align(EgoAlign.Center))
						{
							using (ui.Div("we_n_bar").Size(4.5f, 28f).Bg(newAccent).Radius(2f)) { }
							CyberIcons.Render(ui, "we_n_ic", CyberIcon.Sparkles, 22f, newAccent);
							ui.Label("we_n_t", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_n_t")).Bold().FontSize(25f).Color(newAccent);
						}
						RenderTagBadge(ui, "we_n_en", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_n_en"), newAccent);
					}
					CyberPrimitives.CyanGlowDivider(ui, "we_n_div", cw);

					if (!condensed)
						ui.Label("we_n_desc", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_n_desc"))
						.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

					(string StepNum, string Title, string Detail, EgoColor Col)[] steps =
					[
						("01", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps"), ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps.2"), CyberTokens.LimeBright),
						("02", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps.3"), ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps.4"), CyberTokens.CyanBright),
						("03", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps.5"), ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.steps.6"), CyberTokens.Gold),

					];
					using (ui.Column("we_n_steps").Width(cw).Gap(8f))
					{
						for (int i = 0; i < steps.Length; i++)
						{
							var st = steps[i];
							using (ui.Row($"we_ns_{i}").Width(cw).Pad(9f, 12f).Gap(10f).Align(EgoAlign.Center)
								.Bg(CyberTokens.BgBlackBtn).Border(1.0f, st.Col.WithAlpha(0.42f)).Chamfer(10f, 4f, 10f, 4f))
							{
								using (ui.Row($"we_nsb_{i}").Size(30f, 26f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(st.Col.WithAlpha(0.18f)).Border(1f, st.Col).Radius(5f))
								{
									ui.Label($"we_nsn_{i}", st.StepNum).Bold().FontSize(11.5f).Color(st.Col);
								}
								using (ui.Column($"we_nsc_{i}").Grow(1f).Gap(1f))
								{
									ui.Label($"we_nst_{i}", st.Title).Bold().FontSize(12.8f).Color(CyberTokens.TextPrimary);
									ui.Label($"we_nsd_{i}", st.Detail).Width(cw - 70f).FontSize(11.2f).Color(CyberTokens.TextMuted);
								}
							}
						}
					}
				}

				if (!hasSave)
				{
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "we_btn_start_new_p", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_btn_start_new_p"), cw, 50f, 17f))
						EnterNewGameWizard(s, in cb);
				}
				else
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_start_new", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_btn_start_new"), cw, 50f, primary: true, fontSize: 15.8f, icon: CyberIcon.Sparkles))
						EnterNewGameWizard(s, in cb);
				}
			}

			using (ui.Row("we_foot").Position(EgoPosition.Absolute).Inset(vpH - padB - 24f, innerX).Width(innerW).Justify(EgoJustify.Center))
			{
				ui.Label("we_foot_l", ViewText.Get("ui.lobby.main_lobby_world_entry.world_entry.we_foot_l"))
					.FontSize(11.6f).Color(CyberTokens.TextMuted);
			}
		}
	}

	internal static void EnterNewGameWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		cb.RefreshWorldSaves();
		s.NewGameStep = 0;
		s.NewGamePlayerName = string.IsNullOrWhiteSpace(s.PlayerName) ? EraGenderRules.DefaultPlayerName : s.PlayerName;
		s.NewGameShowMoreGenders = s.NewGamePlayerGender is EraGender.Futanari or EraGender.Genderless;
		s.NewGamePortraitFilter = PortraitFilter(s.NewGamePlayerGender);
		if (!MainLobbyViews.StarterDecks.Any(deck => deck.Id.Equals(s.NewGameStarterDeckId, StringComparison.OrdinalIgnoreCase)))
			s.NewGameStarterDeckId = MainLobbyViews.PlayerDeck;
		if (string.IsNullOrWhiteSpace(s.NewGamePlayerPortraitId))
			s.NewGamePlayerPortraitId = PlayerPortraitCatalog.ResolveDefaultPortraitId(s.NewGamePlayerGender);
		s.NewGamePortraitScroll.ResetScroll();
		s.NewGameStarterDeckScroll.ResetScroll();
		s.NewGameTargetSlot = 1;
		s.NavigateTo(LobbyScreen.WorldNewGame);
	}

	private static string PortraitFilter(EraGender gender) => gender switch
	{
		EraGender.Female or EraGender.Futanari => "female",
		EraGender.Genderless => "all",
		_ => "male",
	};

	// =========================================================================
	// Screen B: Galgame-Style Interactive Character Registration Stage
	// Hosted live by Tushan Three Sisters (涂山清芷 -> 涂山若桃 -> 涂山绯樱)
	// =========================================================================

	public static void RenderWorldNewGame(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		s.NewGameNameInputRect = default;
		s.NewGameStep = Math.Clamp(s.NewGameStep, 0, 2);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 20f + s.SafeLeft;
		float padR = 20f + s.SafeRight;
		float padT = 10f + s.SafeTop;
		float padB = 12f + s.SafeBottom;
		bool portrait = vpH > vpW * 1.15f;
		bool large = host.UiFontScale > 1.5f;
		bool compact = vpH - padT - padB < 650f || vpW - padL - padR < 1080f || large;

		var guide = MainLobbyViews.Entry($"guide_{s.NewGameStep}");
		string hostSpriteKey = guide?.Art ?? "";
		string speakerName = guide?.Label ?? ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.speaker_name");
		string speakerRole = guide?.Detail ?? "";
		EgoColor speakerAccent = MainLobbyViews.Sky;

		bool story = s.NewGameMode == EraWorldGameMode.Story;
		string lineKey = s.NewGameStep switch
		{
			0 => story ? "mode_story" : "mode_free",
			1 => "profile",
			_ => story ? "sign_story" : "sign_free",
		};
		string galDialogueLine = MainLobbyViews.Entry(lineKey)?.Label ?? ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.gal_dialogue_line");

		using (ui.Div("world_newgame_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberBot)
			.CapturePointer())
		{
			// 0. Full-Bleed 16:9 Starlight Registration Hall Backdrop (clean scenery across all 3 beats — zero double-character ghosting!)
			var (bgTex, bgAsp) = cb.ResolveStaticArt is not null ? cb.ResolveStaticArt("bg:registration") : (0UL, 16f / 9f);

			if (bgTex != 0UL)
			{
				float safeAsp = bgAsp > 0.2f ? bgAsp : (16f / 9f);
				float vpAsp = vpH > 1f ? vpW / vpH : (16f / 9f);
				float dw = vpAsp >= safeAsp ? vpW : vpH * safeAsp;
				float dh = vpAsp >= safeAsp ? vpW / safeAsp : vpH;
				using (ui.Div("ng_gal_bg_wrap")
					.Position(EgoPosition.Absolute)
					.Inset((vpH - dh) * 0.5f, (vpW - dw) * 0.5f)
					.Size(dw, dh))
				{
					ui.Image("ng_gal_bg", bgTex)
						.Size(dw, dh)
						.Tint(EgoColor.White);
				}
			}
			else
			{
				CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ng_bg");
			}

			// Soft top & atmospheric scrim so standing sprites & frosted panels pop crisply
			using (ui.Div("ng_gal_atm")
				.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(vpW, vpH)
				.Bg(MainLobbyViews.Navy.WithAlpha(0.04f)).Grad(ui, MainLobbyViews.Navy.WithAlpha(0.32f), 135f)) { }

			// 1. Standing Full-Height Transparent Tushan Sister Sprite on Left Stage!
			float dlgH = (compact ? 118f : 154f) + padB;
			float topBarH = compact ? 40f : 46f;
			float panelTop = padT + topBarH + (compact ? 8f : 14f);
			if (portrait)
				panelTop = MathF.Max(panelTop, (vpH - dlgH) * 0.56f);
			float stageLeftW = portrait ? vpW - padL - padR : Math.Clamp(vpW * (compact ? 0.30f : 0.33f), 220f, 440f);
			var (npcTex, npcAsp) = cb.ResolveStaticArt is not null ? cb.ResolveStaticArt(hostSpriteKey) : (0UL, 0.684f);
			if (npcTex != 0UL)
			{
				float safeNpcAsp = npcAsp > 0.2f ? Math.Clamp(npcAsp, 0.50f, 0.90f) : 0.684f;
				float spriteH = portrait ? panelTop - padT : MathF.Min(vpH - topBarH - 8f, compact ? 540f : 760f);
				float spriteW = MathF.Round(spriteH * safeNpcAsp);
				float maxSw = stageLeftW + 70f;
				if (spriteW > maxSw)
				{
					spriteW = maxSw;
					spriteH = MathF.Round(spriteW / safeNpcAsp);
				}
				float sx = portrait ? padL + (stageLeftW - spriteW) * 0.5f : MathF.Max(padL - 28f, padL + (stageLeftW - spriteW) * 0.42f);
				float sy = portrait ? panelTop - spriteH + topBarH : MathF.Max(topBarH + padT - 4f, vpH - spriteH + (compact ? 24f : 36f));
				using (ui.Div("ng_gal_host_wrap")
					.Position(EgoPosition.Absolute)
					.Inset(sy, sx)
					.Size(spriteW, spriteH)
					.ZIndex(4))
				{
					ui.Image("ng_gal_host_sprite", npcTex).Size(spriteW, spriteH);
				}
			}

			// 2. Top Airy Galgame Header Bar (Back + Scene Label + 3 Interactive Beat Pills)
			using (ui.Row("ng_gal_topbar")
				.Position(EgoPosition.Absolute).Inset(padT, padL).Size(vpW - padL - padR, topBarH)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).ZIndex(22))
			{
				using (ui.Row("ng_gal_tl").Gap(10f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "ng_gal_back", ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_gal_back"), 88f, topBarH, primary: false, fontSize: 12.6f))
						s.NavigateBack();

					using (ui.Row("ng_gal_badge").Pad(6f, 14f).Gap(8f).Align(EgoAlign.Center)
						.Bg(MainLobbyViews.Navy).Border(1.1f, speakerAccent.WithAlpha(0.65f)).Chamfer(10f, 4f, 10f, 4f))
					{
						CyberIcons.Render(ui, "ng_gal_bic", CyberIcon.Sparkles, 14f, speakerAccent);
						ui.Label("ng_gal_bt", compact ? ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_gal_bt") : ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_gal_bt.2")).Bold().FontSize(12.8f).Color(EgoColor.White);
					}
				}

				string[] beatLabels = [ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.beat_labels"), ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.beat_labels.2"), ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.beat_labels.3")];
				using (ui.Row("ng_gal_beats").Gap(8f).Align(EgoAlign.Center))
				{
					for (int i = 0; i < beatLabels.Length; i++)
					{
						bool active = s.NewGameStep == i;
						bool done = i < s.NewGameStep;
						EgoColor bCol = active ? CyberTokens.TextOnAccent : (done ? CyberTokens.Accent : CyberTokens.TextMuted);
						using var pill = ui.Row($"ng_gb_{i}").Pad(6f, 13f).Align(EgoAlign.Center)
							.Bg(active ? CyberTokens.Accent : MainLobbyViews.Glass)
							.Border(active ? 1.6f : 1.0f, active ? bCol : bCol.WithAlpha(0.45f))
							.Chamfer(10f, 0f, 10f, 0f)
							.Interactive();
						ui.Label($"ng_gbl_{i}", done ? $"✓ {beatLabels[i]}" : beatLabels[i]).Bold()
							.FontSize(compact ? 11.4f : 12.2f).Color(bCol);
						if (pill.Clicked())
							s.NewGameStep = i;
					}
				}
			}

			// 3. Right Interactive Gal Choice / Registration Card Zone (Cleanly Clear of Left Portrait & Bottom Dialogue!)
			float panelX = portrait ? padL : padL + stageLeftW + (compact ? 10f : 22f);
			float panelW = MathF.Max(420f, vpW - panelX - padR - 4f);
			float panelMaxH = MathF.Max(260f, vpH - dlgH - panelTop - (compact ? 14f : 24f));

			using (ui.Column("ng_gal_panel")
				.Position(EgoPosition.Absolute).Inset(panelTop, panelX).Size(panelW, panelMaxH)
				.Pad(compact ? 12f : 18f).Gap(compact ? 8f : 12f)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
				.Border(1.4f, speakerAccent.WithAlpha(0.62f))
				.Radius(10f)
				.Shadow(0f, 10f, 28f, MainLobbyViews.Shade)
				.ZIndex(14))
			{
				float contentW = panelW - (compact ? 24f : 36f);
				float contentH = panelMaxH - (compact ? 24f : 36f);

				switch (s.NewGameStep)
				{
					case 0:
						RenderGalStep0ModeChoices(ui, s, contentW, contentH, compact);
						break;
					case 1:
						RenderGalStep1ProfileAndPortrait(ui, host, s, contentW, contentH, compact, in cb);
						break;
					default:
						RenderGalStep2ContractConfirm(ui, host, s, contentW, contentH, compact, in cb);
						break;
				}
			}

			// 4. Bottom Classic Borderless Galgame Dialogue Scrim & Box (Matches Exploration Blue Archive / Gal Style!)
			float fadeTopH = compact ? 42f : 56f;
			float scrimTopY = vpH - dlgH;
			using (ui.Div("ng_gal_fade")
				.Position(EgoPosition.Absolute).Inset(scrimTopY - fadeTopH, 0f).Size(vpW, fadeTopH)
				.Bg(MainLobbyViews.Navy.WithAlpha(0f)).Grad(ui, MainLobbyViews.Navy.WithAlpha(0.8f), 90f)
				.ZIndex(20)) { }
			using (ui.Div("ng_gal_scrim")
				.Position(EgoPosition.Absolute).Inset(scrimTopY, 0f).Size(vpW, dlgH + 2f)
				.Bg(MainLobbyViews.Navy.WithAlpha(0.8f)).Grad(ui, MainLobbyViews.Navy, 90f)
				.ZIndex(20)) { }

			float colW = MathF.Min(1160f, vpW - padL - padR - 24f);
			float colX = padL + (vpW - padL - padR - colW) * 0.5f;
			using (ui.Column("ng_gal_dlg_col")
				.Position(EgoPosition.Absolute).Inset(scrimTopY + (compact ? 8f : 14f), colX).Size(colW, dlgH - padB - (compact ? 8f : 14f))
				.Gap(compact ? 6f : 9f).Justify(EgoJustify.SpaceBetween).ZIndex(24))
			{
				using (ui.Column("ng_gal_dlg_top").Width(colW).Gap(compact ? 5f : 7f))
				{
					using (ui.Row("ng_gal_spk_row").Width(colW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						using (ui.Row("ng_gal_spk_l").Gap(12f).Align(EgoAlign.End))
						{
							ui.Label("ng_gal_spk_nm", speakerName).Bold().FontSize(compact ? 18.5f : 22.5f).Color(EgoColor.White);
							ui.Label("ng_gal_spk_rl", speakerRole).Bold().FontSize(compact ? 12.0f : 14.0f).Color(speakerAccent);
						}

						// Inline Gal Navigation Actions right in the dialogue header bar for instant effortless flow!
						using (ui.Row("ng_gal_nav_r").Gap(10f).Align(EgoAlign.Center))
						{
							if (s.NewGameStep > 0)
							{
								if (CyberPrimitives.ChamferSlashButton(ui, "ng_prev", ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_prev"), 112f, 42f, primary: false, fontSize: 12.6f))
									s.NewGameStep--;
							}
							if (s.NewGameStep < 2)
							{
								if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_next", compact ? ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_next") : ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_next.2"), compact ? 132f : 156f, 44f, compact ? 13.5f : 14.5f))
									s.NewGameStep++;
							}
							else
							{
								if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_launch", ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_launch"), compact ? 198f : 236f, 44f, compact ? 13.8f : 15.0f))
									LaunchNewGameFromWizard(s, in cb);
							}
						}
					}

					// Signature 1px Gal Hairline Divider
					using (ui.Div("ng_gal_rule").Size(colW, 1.2f).Bg(EgoColor.FromRgba(255, 255, 255, 86))) { }

					ui.Label("ng_gal_body", galDialogueLine).Width(colW - 12f)
						.FontSize(compact ? 13.4f : 15.8f).Color(EgoColor.FromHex("#F4F8FF"));
				}

				if (!compact)
				{
					ui.Label("ng_gal_foot", ViewText.Get("ui.lobby.main_lobby_world_entry.world_new_game.ng_gal_foot"))
						.FontSize(11.2f).Color(EgoColor.FromHex("#B8CCE6"));
				}
			}
		}
	}

	private static void RenderGalStep0ModeChoices(EgoUi ui, MainLobbyState s, float contentW, float contentH, bool compact)
	{
		ui.Label("ng0_h", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_h")).Bold().FontSize(compact ? 16.5f : 19.0f).Color(CyberTokens.TextPrimary);
		ui.Label("ng0_s", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_s"))
			.Width(contentW).FontSize(12.0f).Color(CyberTokens.TextMuted);

		float previewBandH = compact ? 42f : 56f;
		float cardH = MathF.Min(144f, MathF.Max(82f, (contentH - previewBandH - (compact ? 88f : 116f)) * 0.5f));

		bool storySel = s.NewGameMode == EraWorldGameMode.Story;
		using (var c0 = ui.Column("ng0_story").Size(contentW, cardH).Pad(compact ? 12f : 15f).Gap(6f)
			.Bg(storySel ? CyberTokens.LimeSelectedTint : CyberTokens.BgInputDark)
			.Border(storySel ? 2.0f : 1.1f, storySel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_s_hdr").Width(contentW - (compact ? 24f : 30f)).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_s_t", storySel ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_s_t") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_s_t.2")).Bold().FontSize(compact ? 14.5f : 16.0f)
					.Color(storySel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_s_b", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_s_b"), CyberTokens.LimeBright);
			}
			ui.Label("ng0_s_d", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_s_d"))
				.Width(contentW - (compact ? 24f : 30f)).FontSize(11.8f).Color(CyberTokens.TextMuted);
			if (c0.Clicked()) s.NewGameMode = EraWorldGameMode.Story;
		}

		bool freeSel = s.NewGameMode == EraWorldGameMode.Free;
		using (var c1 = ui.Column("ng0_free").Size(contentW, cardH).Pad(compact ? 12f : 15f).Gap(6f)
			.Bg(freeSel ? CyberTokens.LimeSelectedTint : CyberTokens.BgInputDark)
			.Border(freeSel ? 2.0f : 1.1f, freeSel ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_f_hdr").Width(contentW - (compact ? 24f : 30f)).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_f_t", freeSel ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_f_t") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_f_t.2")).Bold().FontSize(compact ? 14.5f : 16.0f)
					.Color(freeSel ? CyberTokens.CyanBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_f_b", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_f_b"), CyberTokens.CyanBright);
			}
			ui.Label("ng0_f_d", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_f_d"))
				.Width(contentW - (compact ? 24f : 30f)).FontSize(11.8f).Color(CyberTokens.TextMuted);
			if (c1.Clicked()) s.NewGameMode = EraWorldGameMode.Free;
		}

		if (freeSel)
		{
			using (ui.Row("ng0_free_bar").Size(contentW, previewBandH).Pad(8f, 12f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgTabInactive).Border(1f, CyberTokens.CyanHairline).Radius(7f))
				ui.Label("ng0_free_info", ViewText.Get("world.intro.free_route")).Bold().FontSize(11.8f).Color(CyberTokens.CyanBright);
			return;
		}

		// Preview strip of the 3 Multi-Form Original Archetypes waiting in the Opening Crisis!
		using (ui.Row("ng0_triad_bar").Size(contentW, previewBandH).Pad(8f, 12f).Gap(10f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
			.Bg(CyberTokens.BgTabInactive).Border(1.0f, CyberTokens.Gold.WithAlpha(0.45f)).Radius(7f))
		{
			ui.Label("ng0_tr_lbl", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_tr_lbl")).Bold().FontSize(11.8f).Color(CyberTokens.Gold);
			using (ui.Row("ng0_tr_tags").Gap(8f).Align(EgoAlign.Center))
			{
				RenderTagBadge(ui, "ng0_tr1", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_tr1"), CyberTokens.Accent);
				RenderTagBadge(ui, "ng0_tr2", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_tr2"), CyberTokens.Violet);
				RenderTagBadge(ui, "ng0_tr3", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step0_mode_choices.ng0_tr3"), CyberTokens.Gold);
			}
		}
	}

	private static void RenderGalStep1ProfileAndPortrait(
		EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, float contentW, float contentH, bool compact, in MainLobbyViews.Callbacks cb)
	{
		// Top Row: Name + Default 2-Gender Picker (+ expandable 4-gender support)
		using (ui.Row("ng1_top").Width(contentW).Gap(10f).Align(EgoAlign.Stretch))
		{
			float nameColW = MathF.Floor(contentW * 0.46f);
			float genColW = contentW - nameColW - 10f;

			using (ui.Column("ng1_sec_nm").Width(nameColW).Pad(8f, 10f).Gap(5f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.CyanHairline).Radius(7f))
			{
				float sw = nameColW - 20f;
				using (ui.Row("ng1_nm_h").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_nm_lbl", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_nm_lbl")).Bold().FontSize(12.2f).Color(CyberTokens.TextPrimary);
					if (sw >= (host.UiFontScale > 1.5f ? 268f : 196f))
					using (ui.Row("ng1_nm_pre").Gap(4f))
					{
						string[] quickNames = [ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.quick_names"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.quick_names.2")];
						for (int i = 0; i < quickNames.Length; i++)
						{
							string qn = quickNames[i];
							using var qb = ui.Row($"ng1_qn_{i}").Pad(2f, 7f).Bg(CyberTokens.BgTabInactive)
								.Border(1f, CyberTokens.CyanHairline).Radius(5f).Interactive();
							ui.Label($"ng1_qnl_{i}", qn).FontSize(10.2f).Color(CyberTokens.CyanBright);
							if (qb.Clicked()) s.NewGamePlayerName = qn;
						}
					}
				}
				var nameSlot = ui.Div("ng1_nm_slot").Width(sw).Height(host.UiFontScale > 1.5f ? 48f : 40f);
				s.NewGameNameInputRect = ui.GetLastRect(nameSlot.Id);
				nameSlot.Dispose();
			}

			using (ui.Column("ng1_sec_g").Width(genColW).Pad(8f, 10f).Gap(5f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.CyanHairline).Radius(7f))
			{
				float sw = genColW - 20f;
				using (ui.Row("ng1_g_hdr").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_g_lbl", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_g_lbl")).Bold().FontSize(12.2f).Color(CyberTokens.TextPrimary);
					using var moreBtn = ui.Row("ng1_g_more").Pad(2f, 7f).Bg(CyberTokens.BgTabInactive)
						.Border(1f, s.NewGameShowMoreGenders ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(5f).Interactive();
					ui.Label("ng1_g_ml", s.NewGameShowMoreGenders ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_g_ml") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_g_ml.2")).FontSize(10.0f).Color(CyberTokens.TextMuted);
					if (moreBtn.Clicked()) s.NewGameShowMoreGenders = !s.NewGameShowMoreGenders;
				}

				(EraGender Gender, string Label)[] visibleGenders = s.NewGameShowMoreGenders
					? [(EraGender.Male, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders")), (EraGender.Female, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders.2")), (EraGender.Futanari, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders.3")), (EraGender.Genderless, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders.4"))]
					: [(EraGender.Male, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders")), (EraGender.Female, ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.visible_genders.2"))];
				float gGap = 6f;
				float gw = MathF.Floor((sw - gGap * (visibleGenders.Length - 1)) / visibleGenders.Length);

				using (ui.Row("ng1_g_row").Width(sw).Gap(gGap))
				{
					for (int i = 0; i < visibleGenders.Length; i++)
					{
						var (g, lbl) = visibleGenders[i];
						bool sel = s.NewGamePlayerGender == g;
						using var gb = ui.Row($"ng1_g_{i}").Size(gw, host.UiFontScale > 1.5f ? 48f : 40f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgInputDark)
							.Border(sel ? 1.8f : 1.0f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
							.Chamfer(8f, 4f, 8f, 4f).Interactive();
						ui.Label($"ng1_gl_{i}", lbl).Bold()
							.FontSize(s.NewGameShowMoreGenders ? 11.2f : 12.2f)
							.Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
						if (gb.Clicked())
						{
							s.NewGamePlayerGender = g;
							string targetFilter = PortraitFilter(g);
							s.NewGamePortraitFilter = targetFilter;
							s.NewGamePortraitScroll.ResetScroll();
							if (s.NewGamePlayerPortraitId.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase))
							{
								bool isCurrentlyMale = s.NewGamePlayerPortraitId.Contains("male_", StringComparison.OrdinalIgnoreCase) && !s.NewGamePlayerPortraitId.Contains("female_", StringComparison.OrdinalIgnoreCase);
								if ((targetFilter == "female" && isCurrentlyMale) || (targetFilter == "male" && !isCurrentlyMale))
									s.NewGamePlayerPortraitId = PlayerPortraitCatalog.ResolveDefaultPortraitId(g);
							}
						}
					}
				}
			}
		}

		// Middle Row: Live Protagonist Standing Preview (Left) + Built-in 12 / Mod / Custom Portrait Picker (Right)
		float botTogglesH = 40f;
		float midH = MathF.Max(148f, contentH - (host.UiFontScale > 1.5f ? 108f : 88f) - botTogglesH - (compact ? 16f : 24f));
		float previewColW = compact ? 112f : 142f;
		float galleryColW = MathF.Max(220f, contentW - previewColW - 10f);

		using (ui.Row("ng1_mid").Size(contentW, midH).Gap(10f))
		{
			// Protagonist Live Portrait Showcase
			using (ui.Column("ng1_prev_box").Size(previewColW, midH).Pad(6f).Gap(4f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(CyberTokens.BgTabInactive).Border(1.3f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("ng1_prev_t", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_prev_t")).Bold().FontSize(10.6f).Color(CyberTokens.Gold);
				float pImgW = previewColW - 14f;
				float pImgH = MathF.Max(56f, midH - (host.UiFontScale > 1.5f ? 80f : 56f));
				using (ui.Row("ng1_prev_imgbox").Size(pImgW, pImgH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
				{
					var (ptTex, ptAsp) = cb.ResolvePlayerPortrait is not null
						? cb.ResolvePlayerPortrait(s.NewGamePlayerPortraitId, s.NewGamePlayerGender)
						: (0UL, 0.68f);
					if (ptTex != 0UL)
					{
						float safeA = Math.Clamp(ptAsp, 0.45f, 1.35f);
						float dh = pImgH;
						float dw = dh * safeA;
						if (dw > pImgW) { dw = pImgW; dh = dw / safeA; }
						ui.Image("ng1_prev_im", ptTex).Size(dw, dh);
					}
					else
					{
						CyberIcons.Render(ui, "ng1_prev_fb", CyberIcon.UserRound, 34f, CyberTokens.Gold);
					}
				}
				string cleanNm = string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim();
				ui.Label("ng1_prev_nm", $"{cleanNm} · {s.NewGamePlayerGender.ToDisplayName()}").Bold().FontSize(10.4f).Color(CyberTokens.TextPrimary).Ellipsis(1);
			}

			// Portrait Picker Gallery
			using (ui.Column("ng1_pt_box").Size(galleryColW, midH).Pad(8f, 10f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				float gw = galleryColW - 20f;
				using (ui.Row("ng1_pt_hdr").Width(gw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(4f))
				{
					using (ui.Row("ng1_pt_tabs").Gap(5f).Align(EgoAlign.Center))
					{
						(string Key, string Lbl)[] filters = [("male", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.filters")), ("female", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.filters.2")), ("all", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.filters.3")), ("custom", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.filters.4"))];
						for (int i = 0; i < filters.Length; i++)
						{
							var (fk, fl) = filters[i];
							bool act = string.Equals(s.NewGamePortraitFilter, fk, StringComparison.OrdinalIgnoreCase);
							using var fb = ui.Row($"ng1_pf_{i}").Pad(3f, 9f).Align(EgoAlign.Center)
								.Bg(act ? CyberTokens.LimeSelectedTint : CyberTokens.BgInputDark)
								.Border(act ? 1.4f : 1f, act ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(6f).Interactive();
							ui.Label($"ng1_pfl_{i}", fl).Bold().FontSize(10.8f).Color(act ? CyberTokens.CyanBright : CyberTokens.TextMuted);
							if (fb.Clicked())
							{
								s.NewGamePortraitFilter = fk;
								s.NewGamePortraitScroll.ResetScroll();
							}
						}
					}

					if (CyberPrimitives.ChamferSlashButton(ui, "ng1_pt_imp", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_pt_imp"), 118f, 36f, primary: false, fontSize: 10.8f, icon: CyberIcon.Plus))
					{
						string gTag = PortraitFilter(s.NewGamePlayerGender);
						cb.ImportCustomPlayerPortrait?.Invoke(gTag);
					}
				}

				IReadOnlyList<PlayerPortraitOption> portraits = cb.ListPlayerPortraits is not null
					? cb.ListPlayerPortraits(s.NewGamePortraitFilter)
					: PlayerPortraitCatalog.BuiltInPortraits.Where(p => p.MatchesGenderFilter(s.NewGamePortraitFilter)).ToList();

				float scrollH = MathF.Max(72f, midH - 58f);
				var cbCopy = cb;
				EgoClampedScroll.Render(ui, host, "ng1_pt_scr", s.NewGamePortraitScroll, gw, scrollH, (u, cw) =>
				{
					if (portraits.Count == 0)
					{
						using (u.Column("ng1_pt_empty").Size(cw, scrollH - 8f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(4f))
						{
							u.Label("ng1_pe_t", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_pe_t")).Bold().FontSize(12.2f).Color(CyberTokens.TextPrimary);
							u.Label("ng1_pe_s", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_pe_s"))
								.FontSize(10.6f).Color(CyberTokens.TextMuted);
						}
						return;
					}

					int cols = cw >= 480f ? 4 : 3;
					const float cardGap = 6f;
					float cardW = MathF.Floor((cw - cardGap * (cols - 1) - 4f) / cols);
					float cardH = MathF.Min(scrollH - 4f, Math.Clamp(MathF.Floor(cardW * 1.12f), 96f, 134f));
					int rows = (portraits.Count + cols - 1) / cols;

					using (u.Column("ng1_pt_grid").Width(cw - 4f).Gap(cardGap))
					{
						for (int r = 0; r < rows; r++)
						{
							using (u.Row($"ng1_ptr_{r}").Width(cw - 4f).Gap(cardGap))
							{
								for (int c = 0; c < cols; c++)
								{
									int idx = r * cols + c;
									if (idx >= portraits.Count) break;
									PlayerPortraitOption opt = portraits[idx];
									bool isSel = string.Equals(s.NewGamePlayerPortraitId, opt.Id, StringComparison.OrdinalIgnoreCase);

									using var pCard = u.Column($"ng1_ptc_{idx}").Size(cardW, cardH).Pad(4f).Gap(3f).Align(EgoAlign.Center)
										.Bg(isSel ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCard)
										.Border(isSel ? 1.8f : 1.0f, isSel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
										.Chamfer(8f, 4f, 8f, 4f).Interactive();

									float imgBoxW = cardW - 8f;
									float imgBoxH = cardH - (host.UiFontScale > 1.5f ? 42f : 32f);
									using (u.Row($"ng1_pti_{idx}").Size(imgBoxW, imgBoxH).Justify(EgoJustify.Center).Align(EgoAlign.Center)
										.Bg(CyberTokens.BgTabInactive).Radius(5f).Overflow(EgoOverflow.Hidden))
									{
										var (texId, aspect) = cbCopy.ResolvePlayerPortrait is not null
											? cbCopy.ResolvePlayerPortrait(opt.Id, s.NewGamePlayerGender)
											: (0UL, 0.68f);
										if (texId != 0UL)
										{
											float safeAsp = Math.Clamp(aspect, 0.45f, 1.4f);
											float dw = imgBoxW;
											float dh = dw / safeAsp;
											if (dh > imgBoxH) { dh = imgBoxH; dw = dh * safeAsp; }
											u.Image($"ng1_ptim_{idx}", texId).Size(dw, dh);
										}
									}

									string badgePrefix = opt.SourceKind switch { "custom" => ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_pt_scr"), "mod" => "[Mod] ", _ => "" };
									u.Label($"ng1_ptl_{idx}", isSel ? $"★ {badgePrefix}{opt.Label}" : $"{badgePrefix}{opt.Label}")
										.Bold().FontSize(10.0f).Color(isSel ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis(1);

									if (pCard.Clicked())
										s.NewGamePlayerPortraitId = opt.Id;
								}
							}
						}
					}
				}, wheelStepPx: 44f, allowScroll: !s.HasAnyModalOverlay);
			}
		}

		// Bottom Preference Toggle Chips
		float tw = MathF.Floor((contentW - 10f) * 0.5f);
		using (ui.Row("ng1_tog_row").Width(contentW).Gap(10f))
		{
			using (var t1 = ui.Row("ng1_kojo").Size(tw, botTogglesH).Pad(5f, 10f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(s.NewGameAutoGenericKojo ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCard)
				.Border(1.1f, s.NewGameAutoGenericKojo ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
				.Chamfer(8f, 4f, 8f, 4f).Interactive())
			{
				ui.Label("ng1_kj_t", s.NewGameAutoGenericKojo ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_kj_t") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_kj_t.2")).Bold().FontSize(11.4f).Color(CyberTokens.CyanBright);
				if (t1.Clicked()) s.NewGameAutoGenericKojo = !s.NewGameAutoGenericKojo;
			}

			using (var t2 = ui.Row("ng1_safe").Size(tw, botTogglesH).Pad(5f, 10f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(s.NewGameSafeStreamMode ? CyberTokens.LimeSelectedTint : CyberTokens.BgSettingCard)
				.Border(1.1f, s.NewGameSafeStreamMode ? CyberTokens.Mint : CyberTokens.SilverBorderDim)
				.Chamfer(8f, 4f, 8f, 4f).Interactive())
			{
				ui.Label("ng1_sf_t", s.NewGameSafeStreamMode ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_sf_t") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step1_profile_and_portrait.ng1_sf_t.2")).Bold().FontSize(11.4f).Color(CyberTokens.Mint);
				if (t2.Clicked()) s.NewGameSafeStreamMode = !s.NewGameSafeStreamMode;
			}
		}
	}

	private static void RenderGalStep2ContractConfirm(
		EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, float contentW, float contentH, bool compact, in MainLobbyViews.Callbacks cb)
	{
		int existingCharCount = s.WorldSaveCatalog?.Characters?.Count ?? 0;
		string cleanName = string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim();

		using (ui.Row("ng2_hdr").Width(contentW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			ui.Label("ng2_h", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_h")).Bold().FontSize(compact ? 16.0f : 18.5f).Color(CyberTokens.Gold);
			RenderTagBadge(ui, "ng2_char_no", ViewText.Format("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_char_no", ("value", existingCharCount + 1)), CyberTokens.LimeBright);
		}

		// Compact Protagonist Contract Summary Card
		using (ui.Row("ng2_id_card").Width(contentW).Pad(10f, 12f).Gap(12f).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSettingCard).Border(1.3f, CyberTokens.CyanHairline).Radius(7f))
		{
			RenderPortraitThumb(ui, "ng2_pt", 54f, 76f, s.NewGamePlayerPortraitId, s.NewGamePlayerGender, CyberTokens.Gold, in cb);
			using (ui.Column("ng2_id_inf").Grow(1f).MinWidth(0f).Gap(4f))
			{
				using (ui.Row("ng2_id_r1").Width(contentW - 92f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng2_id_nm", $"{cleanName}  [{s.NewGamePlayerGender.ToDisplayName()}]").MaxWidth(contentW - 292f).Ellipsis(1).Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary);
					RenderTagBadge(ui, "ng2_id_md", s.NewGameMode == EraWorldGameMode.Story ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_id_md") : ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_id_md.2"),
						s.NewGameMode == EraWorldGameMode.Story ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				}
				bool story = s.NewGameMode == EraWorldGameMode.Story;
				string summary = story ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_id_s1")
					: ViewText.Format("world.intro.free_deck", ("deck", ResolveStarterDeck(s).Display));
				ui.Label("ng2_id_s1", summary).Width(contentW - 92f).FontSize(11.2f).Color(CyberTokens.TextMuted).Ellipsis(1);
				ui.Label("ng2_id_s2", story ? ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_id_s2")
					: ViewText.Get("world.intro.free_guidance"))
					.Width(contentW - 92f).FontSize(10.8f).Color(CyberTokens.TextMuted);
			}
		}

		// Story Mode: NO redundant pre-deck selection — cleanly preview the Opening Crisis 3-Archetype Selection!
		// Free Mode: Optional compact preset deck selector for instant sandbox play!
		if (s.NewGameMode == EraWorldGameMode.Story)
		{
			(string Title, string Tag, string Desc, EgoColor Col)[] crisisDecks =
			[
				(ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.2"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.3"), CyberTokens.Accent),
				(ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.4"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.5"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.6"), CyberTokens.Violet),
				(ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.7"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.8"), ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.crisis_decks.9"), CyberTokens.Gold),
			];

			using (ui.Column("ng2_crisis_box").Width(contentW).Pad(10f, 12f).Gap(7f)
				.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.CyanHairline).Radius(7f))
			{
				ui.Label("ng2_cr_h", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_cr_h")).Bold().FontSize(12.2f).Color(CyberTokens.CyanBright);
				float cw = MathF.Floor((contentW - 40f) / 3f);
				using (ui.Row("ng2_cr_row").Width(contentW - 24f).Gap(8f))
				{
					for (int i = 0; i < crisisDecks.Length; i++)
					{
						var d = crisisDecks[i];
						using (ui.Column($"ng2_crd_{i}").Width(cw).Pad(8f, 10f).Gap(4f)
							.Bg(CyberTokens.BgInputDark).Border(1.1f, d.Col.WithAlpha(0.65f)).Radius(7f))
						{
							ui.Label($"ng2_crt_{i}", d.Title).Bold().FontSize(11.8f).Color(d.Col).Ellipsis(1);
							ui.Label($"ng2_crg_{i}", d.Tag).FontSize(10.0f).Color(CyberTokens.TextPrimary).Ellipsis(1);
							if (!compact)
								ui.Label($"ng2_crb_{i}", d.Desc).Width(cw - 20f).FontSize(10.2f).Color(CyberTokens.TextMuted);
						}
					}
				}
			}
		}
		else
		{
			ui.Label("ng2_free_h", ViewText.Get("ui.lobby.main_lobby_world_entry.gal_step2_contract_confirm.ng2_free_h"))
				.Bold().FontSize(11.8f).Color(CyberTokens.CyanBright);
			IReadOnlyList<WorldStarterDeckPreset> presets = MainLobbyViews.StarterDecks;
			float scrollH = MathF.Max(92f, contentH - (host.UiFontScale > 1.5f ? 230f : 196f));
			EgoClampedScroll.Render(ui, host, "ng2_deck_scroll", s.NewGameStarterDeckScroll, contentW, scrollH, (u, cw) =>
			{
				float innerW = cw - 4f;
				float cardW = MathF.Floor((innerW - 8f) * 0.5f);
				int rowCount = (presets.Count + 1) / 2;
				using (u.Column("ng2_grid").Width(innerW).Gap(6f))
				{
					for (int row = 0; row < rowCount; row++)
					{
						using (u.Row($"ng2_r_{row}").Width(innerW).Gap(8f))
						{
							for (int col = 0; col < 2; col++)
							{
								int idx = row * 2 + col;
								if (idx >= presets.Count) break;
								WorldStarterDeckPreset p = presets[idx];
								bool sel = string.Equals(s.NewGameStarterDeckId, p.Id, StringComparison.OrdinalIgnoreCase);
								EgoColor ac = CyberTokens.ReadableAccent(EgoColor.FromHex(p.AccentHex, CyberTokens.CyanBright));
								using var box = u.Column($"ng2_c_{idx}").Size(cardW, 64f).Pad(8f, 10f).Gap(3f)
									.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgInputDark)
									.Border(sel ? 1.8f : 1.0f, sel ? ac : CyberTokens.SilverBorderDim)
									.Radius(7f).Interactive();
								u.Label($"ng2_ct_{idx}", sel ? $"★ {p.Title}" : p.Title).Bold().FontSize(11.6f).Color(sel ? ac : CyberTokens.TextPrimary).Ellipsis(1);
								u.Label($"ng2_cd_{idx}", p.ShortTag).FontSize(10.0f).Color(CyberTokens.TextMuted).Ellipsis(1);
								if (box.Clicked()) s.NewGameStarterDeckId = p.Id;
							}
						}
					}
				}
			}, wheelStepPx: 44f, allowScroll: !s.HasAnyModalOverlay);
		}

	}

	private static (string Id, string Display) ResolveStarterDeck(MainLobbyState s)
	{
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		string effectiveDeckId = s.NewGameMode == EraWorldGameMode.Story
			? MainLobbyViews.StoryDeck
			: string.IsNullOrWhiteSpace(s.NewGameStarterDeckId) ? MainLobbyViews.PlayerDeck : s.NewGameStarterDeckId;
		WorldStarterDeckPreset? preset = MainLobbyViews.StarterDecks
			.FirstOrDefault(p => string.Equals(p.Id, effectiveDeckId, StringComparison.OrdinalIgnoreCase));
		string deckDisplay = string.Equals(effectiveDeckId, "custom", StringComparison.OrdinalIgnoreCase)
			? (curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : ViewText.Get("ui.lobby.main_lobby_world_entry.launch_new_game_from_wizard.deck_display"))
			: (preset?.Title ?? ViewText.Get("ui.lobby.main_lobby_world_entry.launch_new_game_from_wizard.deck_display.2"));
		return (effectiveDeckId, deckDisplay);
	}

	private static void LaunchNewGameFromWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		var (effectiveDeckId, deckDisplay) = ResolveStarterDeck(s);
		string portraitId = !string.IsNullOrWhiteSpace(s.NewGamePlayerPortraitId)
			? s.NewGamePlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(s.NewGamePlayerGender);

		var opts = new WorldNewGameOptions(
			GameMode: s.NewGameMode,
			PlayerName: string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim(),
			PlayerGender: s.NewGamePlayerGender,
			StarterDeckId: effectiveDeckId,
			StarterDeckDisplayName: deckDisplay,
			AutoGenericKojo: s.NewGameAutoGenericKojo,
			SafeStreamMode: s.NewGameSafeStreamMode,
			TargetSaveSlot: 1,
			PlayerPortraitId: portraitId,
			CreateNewCharacter: true);
		cb.StartNewWorldGame(opts);
	}

	// =========================================================================
	// Screen C: Two-Tier Unlimited Character -> Save Slots Browser (继续游戏)
	// =========================================================================

	public static void RenderWorldLoadGame(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 26f + s.SafeLeft;
		float padR = 26f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 18f + s.SafeBottom;
		const float topBarH = 58f;

		WorldSaveSlotCatalog? cat = s.WorldSaveCatalog;
		IReadOnlyList<WorldCharacterProfileSummary> characters = cat?.Characters ?? [];
		string viewedCharId = !string.IsNullOrWhiteSpace(s.SelectedSaveCharacterId) &&
			characters.Any(c => string.Equals(c.CharacterId, s.SelectedSaveCharacterId, StringComparison.OrdinalIgnoreCase))
			? s.SelectedSaveCharacterId
			: (cat?.ViewedCharacterId ?? characters.FirstOrDefault()?.CharacterId ?? "");
		WorldCharacterProfileSummary? selectedChar = characters.FirstOrDefault(c =>
			string.Equals(c.CharacterId, viewedCharId, StringComparison.OrdinalIgnoreCase));

		var cbCopy = cb;
		using (ui.Div("world_load_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "wl_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "wl", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game"), vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "wl_hp1", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_hp1", ("count", characters.Count)), CyberTokens.CyanBright);
					if (CyberPrimitives.ChamferSlashButton(ui, "wl_hdr_new", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_hdr_new"), 112f, 34f, primary: true, fontSize: 12.2f, icon: CyberIcon.Plus))
						EnterNewGameWizard(s, in cbCopy);
				});

			float innerW = MathF.Min(1240f, vpW - padL - padR);
			float innerX = padL + (vpW - padL - padR - innerW) * 0.5f;
			float bodyTop = padT + topBarH + 12f;
			float bodyH = MathF.Max(340f, vpH - bodyTop - padB);

			if (characters.Count == 0)
			{
				using (ui.Column("wl_empty_all").Position(EgoPosition.Absolute).Inset(bodyTop + 40f, innerX).Size(innerW, 240f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(12f)
					.Bg(CyberTokens.BgModalTop).Border(1.4f, CyberTokens.CyanHairline).Chamfer(18f, 6f, 18f, 6f))
				{
					CyberIcons.Render(ui, "wl_ea_ic", CyberIcon.Compass, 42f, CyberTokens.CyanBright);
					ui.Label("wl_ea_t", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_ea_t")).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
					ui.Label("wl_ea_s", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_ea_s")).FontSize(12.6f).Color(CyberTokens.TextMuted);
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "wl_ea_btn", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_ea_btn"), 260f, 46f, 15.5f))
						EnterNewGameWizard(s, in cb);
				}
				return;
			}

			float splitGap = 16f;
			float leftW = Math.Clamp(MathF.Floor(innerW * 0.34f), 300f, 390f);
			float rightW = innerW - leftW - splitGap;

			using (ui.Row("wl_split").Position(EgoPosition.Absolute).Inset(bodyTop, innerX).Size(innerW, bodyH).Gap(splitGap))
			{
				// ── TIER 1 (LEFT COLUMN): UNLIMITED CHARACTER PROFILES ──
				using (ui.Column("wl_char_col").Size(leftW, bodyH).Pad(14f).Gap(10f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
					.Border(1.4f, CyberTokens.Gold.WithAlpha(0.60f)).Chamfer(16f, 6f, 16f, 6f))
				{
					float cw = leftW - 28f;
					using (ui.Row("wl_ch_hdr").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						ui.Label("wl_ch_t", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_ch_t", ("count", characters.Count))).Bold().FontSize(14.5f).Color(CyberTokens.Gold);
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_ch_ref", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_ch_ref"), 74f, 36f, primary: false, fontSize: 11.2f))
							cb.RefreshWorldSaves();
					}

					float charScrollH = MathF.Max(180f, bodyH - 76f);
					EgoClampedScroll.Render(ui, host, "wl_char_scr", s.CharacterListScroll, cw, charScrollH, (u, scw) =>
					{
						float rowW = scw - 4f;
						using (u.Column("wl_ch_rows").Width(rowW).Gap(8f))
						{
							for (int i = 0; i < characters.Count; i++)
							{
								WorldCharacterProfileSummary ch = characters[i];
								bool isSel = string.Equals(ch.CharacterId, viewedCharId, StringComparison.OrdinalIgnoreCase);
								EgoColor brd = isSel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim;

								using var row = u.Column($"wl_ch_{i}").Width(rowW).Pad(10f).Gap(6f)
									.Bg(isSel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
									.Border(isSel ? 1.8f : 1.0f, brd).Chamfer(12f, 4f, 12f, 4f).Interactive();

								using (u.Row($"wl_ch_r1_{i}").Width(rowW - 20f).Gap(10f).Align(EgoAlign.Center))
								{
									RenderPortraitThumb(u, $"wl_ch_pt_{i}", 46f, 64f, ch.PlayerPortraitId, ch.PlayerGender, isSel ? CyberTokens.LimeBright : CyberTokens.CyanBright, in cbCopy);
									using (u.Column($"wl_ch_inf_{i}").Grow(1f).MinWidth(0f).Gap(2f))
									{
										using (u.Row($"wl_ch_nmr_{i}").Width(rowW - 76f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
										{
											u.Label($"wl_ch_nm_{i}", isSel ? $"★ {ch.PlayerName}" : ch.PlayerName).Bold().FontSize(13.8f)
												.Color(isSel ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis(1);
											RenderTagBadge(u, $"wl_ch_md_{i}", ch.GameModeLabel, ch.GameMode == EraWorldGameMode.Story ? CyberTokens.LimeBright : CyberTokens.CyanBright);
										}
										u.Label($"wl_ch_sub1_{i}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_char_scr", ("player_gender_label", ch.PlayerGenderLabel), ("day", ch.Day), ("clock_text", ch.ClockText), ("dp_coins", ch.DpCoins)))
											.FontSize(11.0f).Color(CyberTokens.CyanBright).Ellipsis(1);
										u.Label($"wl_ch_sub2_{i}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_char_scr.2", ("manual_save_count", ch.ManualSaveCount), ("auto_save_count", ch.AutoSaveCount), ("last_played_text", ch.LastPlayedText)))
											.FontSize(10.4f).Color(CyberTokens.TextMuted).Ellipsis(1);
									}
								}

								if (isSel)
								{
									using (u.Row($"wl_ch_act_{i}").Width(rowW - 20f).Gap(8f).Align(EgoAlign.Center))
									{
										string cidCopy = ch.CharacterId;
										if (ch.LatestSlot is { Exists: true } &&
											CyberPrimitives.ChamferSlashButton(u, $"wl_ch_go_{i}", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.true"), rowW - 96f, 42f, primary: true, fontSize: 11.8f))
										{
											cbCopy.QuickContinueCharacter?.Invoke(cidCopy);
										}
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_ch_del_{i}", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.false"), 64f, 42f, primary: false, fontSize: 11.4f))
										{
											s.PendingDeleteWorldCharacterId = cidCopy;
											s.PendingDeleteWorldCharacterName = ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_char_scr.3", ("player_name", ch.PlayerName), ("player_gender_label", ch.PlayerGenderLabel), ("manual_save_count", ch.ManualSaveCount), ("auto_save_count", ch.AutoSaveCount));
										}
									}
								}

								if (row.Clicked() && !isSel)
								{
									s.SelectedSaveCharacterId = ch.CharacterId;
									s.WorldSaveListScroll.ResetScroll();
									cbCopy.RefreshWorldSavesForCharacter?.Invoke(ch.CharacterId);
								}
							}
						}
					}, wheelStepPx: 46f, allowScroll: !s.HasAnyModalOverlay);
				}

				// ── TIER 2 (RIGHT COLUMN): SELECTED CHARACTER'S UNLIMITED MANUAL SAVES & MAX-10 AUTO SAVES ──
				using (ui.Column("wl_slot_col").Size(rightW, bodyH).Pad(14f).Gap(10f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
					.Border(1.4f, CyberTokens.CyanHairline).Chamfer(16f, 6f, 16f, 6f))
				{
					float rw = rightW - 28f;
					IReadOnlyList<WorldSaveSlotMeta> existingManual = cat?.ExistingManualSlots ?? [];
					IReadOnlyList<WorldSaveSlotMeta> autoSlots = cat?.AutoSlots ?? [];
					int autoUsed = autoSlots.Count(static a => a.Exists);

					using (ui.Row("wl_sl_hdr").Width(rw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						string charTitle = selectedChar is not null
							? ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.char_title", ("player_name", selectedChar.PlayerName))
							: ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.char_title.2");
						ui.Label("wl_sl_t", charTitle).MaxWidth(rw * 0.52f).Ellipsis(1).Bold().FontSize(15.2f).Color(CyberTokens.CyanBright);
						if (selectedChar is not null)
							RenderHeaderPill(ui, "wl_sl_loc", selectedChar.LocationLabel, CyberTokens.Gold);
					}

					using (ui.Row("wl_sl_tabs").Width(rw).Gap(10f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_man", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_tab_man", ("count", existingManual.Count)), (rw - 10f) / 2f, 42f, primary: s.LoadSaveAreaTab == 0, fontSize: 12.6f))
						{
							s.LoadSaveAreaTab = 0;
							s.WorldSaveListScroll.ResetScroll();
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_auto", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_tab_auto", ("auto_used", autoUsed)), (rw - 10f) / 2f, 42f, primary: s.LoadSaveAreaTab == 1, fontSize: 12.6f))
						{
							s.LoadSaveAreaTab = 1;
							s.WorldSaveListScroll.ResetScroll();
						}
					}

					IReadOnlyList<WorldSaveSlotMeta> displayList = s.LoadSaveAreaTab == 1
						? autoSlots
						: existingManual;

					float slotScrollH = MathF.Max(180f, bodyH - 114f);
					EgoClampedScroll.Render(ui, host, "wl_scroll", s.WorldSaveListScroll, rw, slotScrollH, (u, scw) =>
					{
						float rowW = scw - 4f;
						if (displayList.Count == 0)
						{
							using (u.Column("wl_sl_empty").Size(rowW, 140f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f))
							{
								u.Label("wl_sle_t", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_sle_t")).Bold().FontSize(14f).Color(CyberTokens.TextMuted);
								u.Label("wl_sle_s", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_sle_s")).FontSize(11.6f).Color(CyberTokens.TextMuted);
							}
							return;
						}

						using (u.Column("wl_rows").Width(rowW).Gap(8f))
						{
							for (int i = 0; i < displayList.Count; i++)
							{
								WorldSaveSlotMeta m = displayList[i];
								EgoColor brd = m.Exists
									? (m.SlotId == WorldSaveSlotService.LatestAutoSlotId ? CyberTokens.Gold : CyberTokens.CyanBright.WithAlpha(0.75f))
									: CyberTokens.SilverBorderDim.WithAlpha(0.50f);

								using (u.Row($"wl_row_{m.IsAutoSlot}_{m.SlotId}").Width(rowW).MinHeight(82f).Shrink(0f).Pad(8f, 12f).Gap(12f).Align(EgoAlign.Center)
									.Bg(m.Exists ? CyberTokens.BgBlackBtn : CyberTokens.BgSubmenuRow.WithAlpha(0.50f))
									.Border(m.Exists ? 1.4f : 0.9f, brd).Chamfer(11f, 4f, 11f, 4f))
								{
									using (u.Row($"wl_id_{m.IsAutoSlot}_{m.SlotId}").Size(62f, 48f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
										.Bg(m.Exists ? CyberTokens.PanelGlass : CyberTokens.BgBlackBtn)
										.Border(1.2f, brd).Chamfer(8f, 4f, 8f, 4f))
									{
										string codeTxt = m.IsAutoSlot
											? (m.SlotId == WorldSaveSlotService.LatestAutoSlotId ? "AUTO" : $"A{m.SlotId - WorldSaveSlotService.AutoSlotBase + 1:D2}")
											: $"#{m.SlotId:D2}";
										u.Label($"wl_idt_{m.IsAutoSlot}_{m.SlotId}", codeTxt).Bold().FontSize(15.2f).Color(m.Exists ? brd : CyberTokens.TextMuted);
									}

									using (u.Column($"wl_mid_{m.IsAutoSlot}_{m.SlotId}").Grow(1f).MinWidth(0f).Gap(2f))
									{
										if (!m.Exists)
										{
											u.Label($"wl_em1_{m.IsAutoSlot}_{m.SlotId}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll", ("label", m.Label))).Bold().FontSize(13.2f).Color(CyberTokens.TextMuted);
											u.Label($"wl_em2_{m.IsAutoSlot}_{m.SlotId}", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll.2")).FontSize(11.0f).Color(CyberTokens.TextMuted);
										}
										else
										{
											u.Label($"wl_m1_{m.IsAutoSlot}_{m.SlotId}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll.3", ("day", m.Day), ("clock_text", m.ClockText), ("location_label", m.LocationLabel)))
												.Bold().FontSize(13.4f).Color(CyberTokens.TextPrimary).Ellipsis(1);
											u.Label($"wl_m2_{m.IsAutoSlot}_{m.SlotId}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll.4", ("dp_coins", m.DpCoins), ("reputation", m.Reputation), ("unlocked_spirit_count", m.UnlockedSpiritCount), ("total_spirit_count", m.TotalSpiritCount), ("tower_best_floor", m.TowerBestFloor)))
												.FontSize(11.4f).Color(CyberTokens.CyanBright).Ellipsis(1);
											u.Label($"wl_m3_{m.IsAutoSlot}_{m.SlotId}", ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll.5", ("starter_deck_name", m.StarterDeckName), ("saved_at_text", m.SavedAtText), ("value", $"{(string.IsNullOrEmpty(m.Note) ? "" : $"  ·  {m.Note}")}")))
												.FontSize(10.6f).Color(CyberTokens.TextMuted).Ellipsis(1);
										}
									}

									if (m.Exists)
									{
										string charCopy = string.IsNullOrEmpty(m.CharacterId) ? viewedCharId : m.CharacterId;
										int slotCopy = m.SlotId;
										bool autoCopy = m.IsAutoSlot;
										string slotSummary = ViewText.Format("ui.lobby.main_lobby_world_entry.world_load_game.wl_scroll.6", ("player_name", m.PlayerName), ("label", m.Label), ("day", m.Day), ("weekday", m.Weekday), ("clock_text", m.ClockText), ("location_label", m.LocationLabel));
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_ld_{autoCopy}_{slotCopy}", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.true.2"), 92f, 36f, primary: true, fontSize: 12.6f))
										{
											if (cbCopy.LoadWorldCharacterSlot is not null)
												cbCopy.LoadWorldCharacterSlot(charCopy, slotCopy, autoCopy);
											else
												cbCopy.LoadWorldSaveSlot(slotCopy);
										}
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_del_{autoCopy}_{slotCopy}", ViewText.Get("ui.lobby.main_lobby_world_entry.world_load_game.false"), 60f, 36f, primary: false, fontSize: 11.8f))
										{
											s.PendingDeleteWorldSaveCharacterId = charCopy;
											s.PendingDeleteWorldSaveSlotId = slotCopy;
											s.PendingDeleteWorldSaveIsAuto = autoCopy;
											s.PendingDeleteWorldSaveSummary = slotSummary;
										}
									}
								}
							}
						}
					}, wheelStepPx: 48f, allowScroll: !s.HasAnyModalOverlay);
				}
			}
		}
	}

	// =========================================================================
	// Reusable Visual Primitives
	// =========================================================================

	private static void RenderPortraitThumb(
		EgoUi ui, string id, float w, float h, string? portraitId, EraGender gender, EgoColor borderCol, in MainLobbyViews.Callbacks cb)
	{
		using (ui.Row(id).Size(w, h).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgVoid).Border(1.2f, borderCol.WithAlpha(0.75f)).Radius(8f).Overflow(EgoOverflow.Hidden))
		{
			var (texId, aspect) = cb.ResolvePlayerPortrait is not null
				? cb.ResolvePlayerPortrait(portraitId, gender)
				: (0UL, 0.68f);
			if (texId != 0UL)
			{
				float safeAsp = Math.Clamp(aspect, 0.45f, 1.4f);
				float dw = w;
				float dh = dw / safeAsp;
				if (dh < h)
				{
					dh = h;
					dw = dh * safeAsp;
				}
				ui.Image($"{id}_im", texId).Size(dw, dh);
			}
			else
			{
				CyberIcons.Render(ui, $"{id}_fb", CyberIcon.UserRound, 20f, borderCol);
			}
		}
	}

	private static void RenderHeaderPill(EgoUi ui, string id, string text, EgoColor accent)
	{
		using (ui.Row(id).Pad(5f, 12f).Align(EgoAlign.Center)
			.Bg(CyberTokens.PanelGlass).Border(1.1f, accent.WithAlpha(0.65f)).Radius(6f))
		{
			ui.Label($"{id}_l", text).MaxWidth(220f).Ellipsis(1).Bold().FontSize(12.2f).Color(accent);
		}
	}

	private static void RenderTagBadge(EgoUi ui, string id, string text, EgoColor accent)
	{
		using (ui.Row(id).Pad(3f, 8f).Align(EgoAlign.Center)
			.Bg(accent.WithAlpha(0.14f)).Border(1f, accent.WithAlpha(0.65f)).Radius(5f))
		{
			ui.Label($"{id}_l", text).Bold().FontSize(10.5f).Color(accent);
		}
	}

	private static void RenderMiniMetricTile(EgoUi ui, string id, float width, string label, string value, EgoColor accent)
	{
		using (ui.Column(id).Width(width).Pad(7f, 10f).Gap(2f)
			.Bg(CyberTokens.PanelGlass).Border(1f, accent.WithAlpha(0.40f)).Chamfer(8f, 3f, 8f, 3f))
		{
			ui.Label($"{id}_l", label).FontSize(10.0f).Color(CyberTokens.TextMuted);
			ui.Label($"{id}_v", value).Bold().FontSize(12.0f).Color(accent).Ellipsis(1);
		}
	}
}
