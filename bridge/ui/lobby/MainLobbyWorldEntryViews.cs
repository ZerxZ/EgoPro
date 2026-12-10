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

	public static void RenderWorldEntry(EgoUi ui, MainLobbyState s, in MainLobbyViews.Callbacks cb)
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
		bool hasSave = cat is { HasAnySave: true, LatestSlot: not null };

		using (ui.Div("world_entry_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "we_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "we", "星辉物语 · 世界入口", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "we_hp1", $"角色存档 {chars.Count} 个（无限） · 自动上限 10 份", CyberTokens.CyanBright);
					RenderHeaderPill(ui, "we_hp2", $"{s.PlayerName} [{s.PlayerGenderLabel}]", CyberTokens.Gold);
				});

			float innerW = MathF.Min(1180f, vpW - padL - padR);
			float innerX = (vpW - innerW) * 0.5f;
			float bodyTop = padT + topBarH + 22f;
			float bodyH = MathF.Max(360f, vpH - bodyTop - padB - 34f);
			float gap = 22f;
			float colW = MathF.Floor((innerW - gap) * 0.5f);
			float cardH = MathF.Min(488f, bodyH);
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
							ui.Label("we_c_t", "继续游戏").Bold().FontSize(25f).Color(hasSave ? CyberTokens.Gold : CyberTokens.TextMuted);
						}
						RenderTagBadge(ui, "we_c_en", "[1] CONTINUE / LOAD", contAccent);
					}
					CyberPrimitives.CyanGlowDivider(ui, "we_c_div", cw);

					if (hasSave && cat?.LatestSlot is { } latest)
					{
						ui.Label("we_c_desc", "载入你最近一次星辉城进度，或浏览所有角色存档与各自独立的无限手动档 / 10 份自动档：")
							.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

						using (ui.Column("we_latest_box").Width(cw).Pad(14f).Gap(10f)
							.Bg(CyberTokens.BgBlackBtn).Border(1.3f, CyberTokens.Gold.WithAlpha(0.65f)).Chamfer(14f, 6f, 14f, 6f))
						{
							float lcw = cw - 28f;
							using (ui.Row("we_lb_top").Width(lcw).Gap(12f).Align(EgoAlign.Center))
							{
								RenderPortraitThumb(ui, "we_lb_pt", 58f, 82f, latest.PlayerPortraitId, EraGenderRules.Parse(latest.PlayerGenderLabel, EraGender.Male), CyberTokens.Gold, in cb);
								using (ui.Column("we_lb_inf").Grow(1f).MinWidth(0f).Gap(5f))
								{
									using (ui.Row("we_lb_r1").Width(lcw - 72f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
									{
										using (ui.Row("we_lb_tags").Gap(6f).Align(EgoAlign.Center))
										{
											RenderTagBadge(ui, "we_lb_sl", $"★ {latest.Label}", CyberTokens.Gold);
											RenderTagBadge(ui, "we_lb_md", latest.GameModeLabel, CyberTokens.CyanBright);
										}
										ui.Label("we_lb_ts", latest.SavedAtText).FontSize(11.0f).Color(CyberTokens.TextMuted);
									}
									ui.Label("we_lb_day", $"第 {latest.Day} 日 ({latest.Weekday}) {latest.ClockText}  ·  {latest.LocationLabel}")
										.Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary).Ellipsis(1);
									ui.Label("we_lb_dk", $"主战卡组：{latest.StarterDeckName}")
										.FontSize(11.6f).Color(CyberTokens.TextMuted).Ellipsis(1);
								}
							}

							float tileW = MathF.Floor((lcw - 16f) / 3f);
							using (ui.Row("we_lb_tiles").Width(lcw).Gap(8f))
							{
								RenderMiniMetricTile(ui, "we_m1", tileW, "主角身份", $"{latest.PlayerName} [{latest.PlayerGenderLabel}]", CyberTokens.CyanBright);
								RenderMiniMetricTile(ui, "we_m2", tileW, "资金与口碑", $"{latest.DpCoins} DP · ★{latest.Reputation}", CyberTokens.Gold);
								RenderMiniMetricTile(ui, "we_m3", tileW, "卡灵 / 迷宫", $"{latest.UnlockedSpiritCount}/{latest.TotalSpiritCount} 灵 · F{latest.TowerBestFloor}", CyberTokens.Mint);
							}
						}
					}
					else
					{
						using (ui.Column("we_c_empty").Width(cw).Pad(22f).Gap(10f).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(14f, 6f, 14f, 6f))
						{
							CyberIcons.Render(ui, "we_ce_ic", CyberIcon.Compass, 36f, CyberTokens.TextMuted);
							ui.Label("we_ce_t", "当前尚无已保存的角色存档").Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
							ui.Label("we_ce_b", "首次踏入星辉城，请点击右侧「开始新游戏」创建角色、挑选专属立绘并开启独立存档空间。")
								.Width(cw - 44f).FontSize(12.6f).Color(CyberTokens.TextMuted);
						}
					}
				}

				using (ui.Column("we_c_btns").Width(cw).Gap(10f))
				{
					if (hasSave)
					{
						if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "we_btn_quick_cont", "▶  立即继续最新进度", cw, 50f, 17f))
							cb.QuickContinueWorld();
					}
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_browse_saves", $"选择角色存档与存档位（共 {chars.Count} 个角色 · 无限）", cw, 44f, primary: false, fontSize: 13.8f, icon: CyberIcon.FolderOpen))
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
							ui.Label("we_n_t", "开始新游戏").Bold().FontSize(25f).Color(newAccent);
						}
						RenderTagBadge(ui, "we_n_en", "[0] NEW CHARACTER", newAccent);
					}
					CyberPrimitives.CyanGlowDivider(ui, "we_n_div", cw);

					ui.Label("we_n_desc", "创建全新独立角色档案（支持无限个角色，互不干扰）：")
						.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

					(string StepNum, string Title, string Detail, EgoColor Col)[] steps =
					[
						("01", "游玩模式", "故事模式（独立卡组盒 + 独立持有卡池）或 自由模式（全要素直通）", CyberTokens.LimeBright),
						("02", "角色与立绘", "自由命名、默认男/女选择、内置 12 套玩家立绘（支持 Mod 与本地自定义）", CyberTokens.CyanBright),
						("03", "初始卡组", "选择 100% 原创启程卡组并自动实体化至本角色独立卡盒", CyberTokens.Gold),
						("04", "无限角色存档", "角色存档无限 · 手动存档无限 · 自动存档最多 10 份（每 10 分钟一次）", CyberTokens.Mint),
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
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "we_btn_start_new_p", "✦  创建新角色踏入星辉城  ▸", cw, 50f, 17f))
						EnterNewGameWizard(s, in cb);
				}
				else
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_start_new", "创建新角色踏入星辉城 ▸", cw, 50f, primary: true, fontSize: 15.8f, icon: CyberIcon.Sparkles))
						EnterNewGameWizard(s, in cb);
				}
			}

			using (ui.Row("we_foot").Position(EgoPosition.Absolute).Inset(vpH - padB - 24f, innerX).Width(innerW).Justify(EgoJustify.Center))
			{
				ui.Label("we_foot_l", "提示：每位角色拥有独立存档文件夹（手动存档无限、自动存档每 10 分钟轮转最多 10 份），故事模式卡组与持有卡牌完全独立于主大厅。")
					.FontSize(11.6f).Color(CyberTokens.TextMuted);
			}
		}
	}

	internal static void EnterNewGameWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		cb.RefreshWorldSaves();
		s.NewGameStep = 0;
		s.NewGamePlayerName = string.IsNullOrWhiteSpace(s.PlayerName) ? EraGenderRules.DefaultPlayerName : s.PlayerName;
		if (s.NewGamePlayerGender is not (EraGender.Male or EraGender.Female))
			s.NewGamePlayerGender = EraGender.Male;
		s.NewGameShowMoreGenders = false;
		s.NewGamePortraitFilter = s.NewGamePlayerGender == EraGender.Female ? "female" : "male";
		if (string.IsNullOrWhiteSpace(s.NewGamePlayerPortraitId))
			s.NewGamePlayerPortraitId = PlayerPortraitCatalog.ResolveDefaultPortraitId(s.NewGamePlayerGender);
		s.NewGamePortraitScroll.ResetScroll();
		s.NewGameTargetSlot = 1;
		s.NavigateTo(LobbyScreen.WorldNewGame);
	}

	// =========================================================================
	// Screen B: Editorial 2-Column 4-Step New Character & Portrait Wizard
	// =========================================================================

	public static void RenderWorldNewGame(EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		s.NewGameNameInputRect = default;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float padL = 26f + s.SafeLeft;
		float padR = 26f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 18f + s.SafeBottom;
		const float topBarH = 58f;

		using (ui.Div("world_newgame_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ng_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "ng", "开始新游戏 · 角色创建与立绘设定", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "ng_hp_step", $"步骤 {s.NewGameStep + 1} / 4", CyberTokens.LimeBright);
					RenderHeaderPill(ui, "ng_hp_p", $"新角色：{s.NewGamePlayerName} [{s.NewGamePlayerGender.ToDisplayName()}]", CyberTokens.CyanBright);
				});

			float innerW = MathF.Min(1240f, vpW - padL - padR);
			float innerX = (vpW - innerW) * 0.5f;
			float stepBarY = padT + topBarH + 12f;

			string[] stepTitles = ["① 游玩模式", "② 角色与立绘", "③ 初始卡组", "④ 创建角色启程"];
			float stepW = MathF.Floor((innerW - 24f) / 4f);
			using (ui.Row("ng_steps").Position(EgoPosition.Absolute).Inset(stepBarY, innerX).Size(innerW, 40f).Gap(8f))
			{
				for (int i = 0; i < stepTitles.Length; i++)
				{
					bool active = s.NewGameStep == i;
					bool done = i < s.NewGameStep;
					EgoColor brd = active ? CyberTokens.LimeBright : (done ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim);
					EgoColor bg = active ? CyberTokens.LimeSelectedTint : (done ? CyberTokens.PanelGlass : CyberTokens.BgBlackBtn);
					using (var pill = ui.Row($"ng_st_{i}").Size(stepW, 38f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f)
						.Bg(bg).Border(active ? 1.8f : 1.0f, brd).Chamfer(10f, 4f, 10f, 4f)
						.Shadow(0f, 0f, active ? 14f : 0f, active ? CyberTokens.LimeGlow.WithAlpha(0.35f) : EgoColor.Transparent)
						.Interactive())
					{
						ui.Label($"ng_st_l_{i}", done ? $"✓ {stepTitles[i]}" : stepTitles[i]).Bold()
							.FontSize(13.2f).Color(active ? CyberTokens.LimeBright : (done ? CyberTokens.CyanBright : CyberTokens.TextMuted));
						if (pill.Clicked())
							s.NewGameStep = i;
					}
				}
			}

			float stepBottom = stepBarY + 48f;
			float footerH = 58f;
			float maxAvailH = MathF.Max(340f, vpH - stepBottom - footerH - padB - 12f);
			float bodyH = MathF.Min(580f, maxAvailH);
			float bodyY = stepBottom + MathF.Max(0f, (maxAvailH - bodyH) * 0.30f);
			float splitGap = 18f;
			float rightW = Math.Clamp(MathF.Floor(innerW * 0.34f), 320f, 400f);
			float leftW = innerW - rightW - splitGap;

			using (ui.Row("ng_split").Position(EgoPosition.Absolute).Inset(bodyY, innerX).Size(innerW, bodyH).Gap(splitGap))
			{
				using (ui.Column("ng_left")
					.Size(leftW, bodyH).Pad(20f).Gap(12f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
					.Border(1.4f, CyberTokens.CyanHairline).Chamfer(18f, 6f, 18f, 6f))
				{
					CyberPrimitives.TechCornerBrackets(ui, "ng_l_br", leftW, bodyH, CyberTokens.CyanBright);
					float contentW = leftW - 40f;
					float contentH = bodyH - 40f;

					switch (s.NewGameStep)
					{
						case 0:
							RenderNewGameStep0Mode(ui, s, contentW, contentH);
							break;
						case 1:
							RenderNewGameStep1ProfileAndPortrait(ui, host, s, contentW, contentH, in cb);
							break;
						case 2:
							RenderNewGameStep2StarterDeck(ui, s, contentW, contentH);
							break;
						default:
							RenderNewGameStep3ConfirmLaunch(ui, s, contentW, contentH, in cb);
							break;
					}
				}

				RenderNewGameLiveDossierCard(ui, s, rightW, bodyH, in cb);
			}

			float footY = vpH - padB - footerH + 6f;
			using (ui.Row("ng_footer")
				.Position(EgoPosition.Absolute).Inset(footY, innerX).Size(innerW, 48f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "ng_prev", s.NewGameStep == 0 ? "← 返回大厅" : "← 上一步", 160f, 44f, primary: false, fontSize: 14f))
				{
					if (s.NewGameStep == 0) s.NavigateBack();
					else s.NewGameStep--;
				}

				ui.Label("ng_foot_hint", s.NewGameStep switch
				{
					0 => "提示：故事模式下卡组编辑器与持有卡池完全独立，绝不与大厅自由卡组混用。",
					1 => "提示：支持内置 12 套男女立绘、Mod 扩展目录（mods/<id>/assets/portraits/player/）及本地自定义导入。",
					2 => "提示：故事模式将自动把初始卡组复制到本角色专属卡盒，并写入本角色持有卡池。",
					_ => "提示：每位新角色将创建独立的角色存档目录，支持无限个手动存档位 + 最多 10 份每 10 分钟自动存档。",
				}).FontSize(11.8f).Color(CyberTokens.TextMuted);

				if (s.NewGameStep < 3)
				{
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_next", "下一步  ▸", 188f, 46f, 16f))
						s.NewGameStep++;
				}
				else
				{
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_launch", "✦  创建角色正式启程  ▸", 268f, 48f, 16.5f))
						LaunchNewGameFromWizard(s, in cb);
				}
			}
		}
	}

	private static void LaunchNewGameFromWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		WorldStarterDeckPreset? preset = WorldSaveSlotService.StarterDeckPresets
			.FirstOrDefault(p => string.Equals(p.Id, s.NewGameStarterDeckId, StringComparison.OrdinalIgnoreCase));
		string deckDisplay = string.Equals(s.NewGameStarterDeckId, "custom", StringComparison.OrdinalIgnoreCase)
			? (curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : "当前主战卡组")
			: (preset?.Title ?? "Ego · 自我共鸣构筑");

		string portraitId = !string.IsNullOrWhiteSpace(s.NewGamePlayerPortraitId)
			? s.NewGamePlayerPortraitId
			: PlayerPortraitCatalog.ResolveDefaultPortraitId(s.NewGamePlayerGender);

		var opts = new WorldNewGameOptions(
			GameMode: s.NewGameMode,
			PlayerName: string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim(),
			PlayerGender: s.NewGamePlayerGender,
			StarterDeckId: s.NewGameStarterDeckId,
			StarterDeckDisplayName: deckDisplay,
			AutoGenericKojo: s.NewGameAutoGenericKojo,
			SafeStreamMode: s.NewGameSafeStreamMode,
			TargetSaveSlot: 1,
			PlayerPortraitId: portraitId,
			CreateNewCharacter: true);
		cb.StartNewWorldGame(opts);
	}

	private static void RenderNewGameLiveDossierCard(
		EgoUi ui, MainLobbyState s, float width, float height, in MainLobbyViews.Callbacks cb)
	{
		WorldStarterDeckPreset? preset = WorldSaveSlotService.StarterDeckPresets
			.FirstOrDefault(p => string.Equals(p.Id, s.NewGameStarterDeckId, StringComparison.OrdinalIgnoreCase));
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		string deckName = s.NewGameStarterDeckId == "custom"
			? (curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : "当前主战卡组")
			: (preset?.Title ?? "Ego · 自我共鸣构筑");
		int startDp = (s.NewGameMode == EraWorldGameMode.Free ? 1200 : 420) + (preset?.BonusStartDp ?? 0);
		int startRep = s.NewGameMode == EraWorldGameMode.Free ? 50 : 10;
		string cleanName = string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim();

		using (ui.Column("ng_dossier")
			.Size(width, height).Pad(16f).Gap(10f).Justify(EgoJustify.SpaceBetween)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgBlackBtn, 155f)
			.Border(1.5f, CyberTokens.Gold.WithAlpha(0.72f)).Chamfer(18f, 6f, 18f, 6f)
			.Shadow(0f, 0f, 18f, CyberTokens.Gold.WithAlpha(0.18f)))
		{
			CyberPrimitives.TechCornerBrackets(ui, "ng_dos_br", width, height, CyberTokens.Gold);
			float cw = width - 32f;

			using (ui.Column("ng_dos_top").Width(cw).Gap(8f))
			{
				using (ui.Row("ng_dos_h").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng_dos_ht", "✦ 旅者立绘与档案预览").Bold().FontSize(14.8f).Color(CyberTokens.Gold);
					RenderTagBadge(ui, "ng_dos_md", s.NewGameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
						s.NewGameMode == EraWorldGameMode.Free ? CyberTokens.CyanBright : CyberTokens.LimeBright);
				}
				CyberPrimitives.CyanGlowDivider(ui, "ng_dos_div", cw);

				// Tall Protagonist Standing Portrait Showcase!
				float stageH = Math.Clamp(height - 255f, 160f, 276f);
				using (ui.Row("ng_dos_stage").Size(cw, stageH).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgVoid).Border(1.2f, CyberTokens.CyanHairline).Chamfer(12f, 4f, 12f, 4f).Overflow(EgoOverflow.Hidden))
				{
					var (ptTex, ptAspect) = cb.ResolvePlayerPortrait is not null
						? cb.ResolvePlayerPortrait(s.NewGamePlayerPortraitId, s.NewGamePlayerGender)
						: (0UL, 0.68f);
					if (ptTex != 0UL)
					{
						float drawH = stageH - 8f;
						float drawW = MathF.Min(cw - 12f, drawH * Math.Clamp(ptAspect, 0.45f, 1.4f));
						drawH = drawW / Math.Clamp(ptAspect, 0.45f, 1.4f);
						ui.Image("ng_dos_pt_img", ptTex).Size(drawW, drawH);
					}
					else
					{
						using (ui.Column("ng_dos_pt_fb").Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f))
						{
							CyberIcons.Render(ui, "ng_dos_fb_ic", CyberIcon.UserRound, 40f, CyberTokens.Gold);
							ui.Label("ng_dos_fb_l", cleanName).Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
						}
					}
				}

				// Identity + Deck Line
				using (ui.Row("ng_dos_idrow").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng_dos_nm", cleanName).Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary).Ellipsis(1);
					RenderTagBadge(ui, "ng_dos_g", s.NewGamePlayerGender.ToDisplayName(), CyberTokens.CyanBright);
				}
				ui.Label("ng_dos_dk", $"初始卡组：{deckName}").Width(cw).FontSize(11.6f).Color(CyberTokens.LimeBright).Ellipsis(1);

				float halfW = MathF.Floor((cw - 8f) * 0.5f);
				using (ui.Row("ng_dos_m1").Width(cw).Gap(8f))
				{
					RenderMiniMetricTile(ui, "ng_dm1", halfW, "初始启动资金", $"💰 {startDp} DP", CyberTokens.Gold);
					RenderMiniMetricTile(ui, "ng_dm2", halfW, "卡店初始口碑", $"★ 口碑 {startRep}", CyberTokens.CyanBright);
				}
			}

			using (ui.Column("ng_dos_bot").Width(cw).Pad(9f, 12f).Gap(4f)
				.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Chamfer(10f, 4f, 10f, 4f))
			{
				using (ui.Row("ng_dos_p1").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp1_k", "卡组与卡池隔离").FontSize(11.2f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp1_v", s.NewGameMode == EraWorldGameMode.Story ? "★ 故事独立" : "自由共享").Bold().FontSize(11.2f)
						.Color(s.NewGameMode == EraWorldGameMode.Story ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				}
				using (ui.Row("ng_dos_p2").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp2_k", "角色/手动存档").FontSize(11.2f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp2_v", "无限角色 · 无限槽位").Bold().FontSize(11.2f).Color(CyberTokens.Mint);
				}
				using (ui.Row("ng_dos_p3").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp3_k", "定时自动存档").FontSize(11.2f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp3_v", "每 10 分钟 · 最多 10 份").Bold().FontSize(11.2f).Color(CyberTokens.Gold);
				}
			}
		}
	}

	private static void RenderNewGameStep0Mode(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		ui.Label("ng0_h", "选择星辉城游玩模式").Bold().FontSize(19f).Color(CyberTokens.Gold);
		ui.Label("ng0_s", "故事模式下拥有独立卡组盒与独立持有卡池（通过开包/赌约扩充）；自由模式直接开放全要素沙盒。")
			.Width(contentW).FontSize(12.4f).Color(CyberTokens.TextMuted);

		float cardH = MathF.Min(166f, MathF.Max(130f, (availH - 86f) * 0.5f));

		bool storySel = s.NewGameMode == EraWorldGameMode.Story;
		using (var c0 = ui.Column("ng0_story").Size(contentW, cardH).Pad(16f, 18f).Gap(8f)
			.Bg(storySel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(storySel ? 2.0f : 1.1f, storySel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_s_hdr").Width(contentW - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_s_t", storySel ? "★ [0] 故事模式 · 独立构筑与卡池成长" : "[0] 故事模式 · 独立构筑与卡池成长").Bold().FontSize(16.2f)
					.Color(storySel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_s_b", "推荐体验", CyberTokens.LimeBright);
			}
			ui.Label("ng0_s_d", "• 拥有完全独立的卡组编辑器与角色卡池（与大厅/自由模式完全隔离，不串档不污染）。\n• 从 420 DP 与 1 位引导卡灵起步（选原创预组再赠 +600 DP），靠经营卡店拆包与决斗逐步壮大牌组。")
				.Width(contentW - 36f).FontSize(12.2f).Color(CyberTokens.TextMuted);
			if (c0.Clicked()) s.NewGameMode = EraWorldGameMode.Story;
		}

		bool freeSel = s.NewGameMode == EraWorldGameMode.Free;
		using (var c1 = ui.Column("ng0_free").Size(contentW, cardH).Pad(16f, 18f).Gap(8f)
			.Bg(freeSel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(freeSel ? 2.0f : 1.1f, freeSel ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_f_hdr").Width(contentW - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_f_t", freeSel ? "★ [1] 自由模式 · 全要素直通沙盒" : "[1] 自由模式 · 全要素直通沙盒").Bold().FontSize(16.2f)
					.Color(freeSel ? CyberTokens.CyanBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_f_b", "沙盒畅玩", CyberTokens.CyanBright);
			}
			ui.Label("ng0_f_d", "• 开局直接唤醒全部 4 位卡灵、初始 1200 DP 与 50 店铺口碑（选原创预组最高 1800 DP）。\n• 卡组编辑器开放全卡库与 BYOD 外部牌组，适合立即体验全剧情、Mod 剧本与立绘换装。")
				.Width(contentW - 36f).FontSize(12.2f).Color(CyberTokens.TextMuted);
			if (c1.Clicked()) s.NewGameMode = EraWorldGameMode.Free;
		}
	}

	private static void RenderNewGameStep1ProfileAndPortrait(
		EgoUi ui, EgoGuiCanvasHost host, MainLobbyState s, float contentW, float availH, in MainLobbyViews.Callbacks cb)
	{
		// Top Row: Name + Default 2-Gender Picker (男性 / 女性, with optional expandable 更多性别 for 4-gender compatibility!)
		using (ui.Row("ng1_top").Width(contentW).Gap(10f).Align(EgoAlign.Stretch))
		{
			float nameColW = MathF.Floor(contentW * 0.46f);
			float genColW = contentW - nameColW - 10f;

			// Name Input Box
			using (ui.Column("ng1_sec_nm").Width(nameColW).Pad(10f, 12f).Gap(6f)
				.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(10f, 4f, 10f, 4f))
			{
				float sw = nameColW - 24f;
				using (ui.Row("ng1_nm_h").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_nm_lbl", "主角姓名").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
					using (ui.Row("ng1_nm_pre").Gap(4f))
					{
						string[] quickNames = ["玩家", "星辉旅人"];
						for (int i = 0; i < quickNames.Length; i++)
						{
							string qn = quickNames[i];
							using var qb = ui.Row($"ng1_qn_{i}").Pad(2f, 7f).Bg(CyberTokens.PanelGlass)
								.Border(1f, CyberTokens.SilverBorderDim).Radius(5f).Interactive();
							ui.Label($"ng1_qnl_{i}", qn).FontSize(10.4f).Color(CyberTokens.CyanBright);
							if (qb.Clicked()) s.NewGamePlayerName = qn;
						}
					}
				}
				var nameSlot = ui.Div("ng1_nm_slot").Width(sw).Height(34f);
				s.NewGameNameInputRect = ui.GetLastRect(nameSlot.Id);
				nameSlot.Dispose();
			}

			// Default Male / Female Gender Box (+ optional 更多性别 toggle for full 4-gender support)
			using (ui.Column("ng1_sec_g").Width(genColW).Pad(10f, 12f).Gap(6f)
				.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(10f, 4f, 10f, 4f))
			{
				float sw = genColW - 24f;
				using (ui.Row("ng1_g_hdr").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_g_lbl", "主角性别（默认男 / 女）").Bold().FontSize(12.6f).Color(CyberTokens.TextPrimary);
					using var moreBtn = ui.Row("ng1_g_more").Pad(2f, 7f).Bg(CyberTokens.PanelGlass)
						.Border(1f, s.NewGameShowMoreGenders ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(5f).Interactive();
					ui.Label("ng1_g_ml", s.NewGameShowMoreGenders ? "收起 ▴" : "更多性别 ▾").FontSize(10.2f).Color(CyberTokens.TextMuted);
					if (moreBtn.Clicked()) s.NewGameShowMoreGenders = !s.NewGameShowMoreGenders;
				}

				(EraGender Gender, string Label)[] visibleGenders = s.NewGameShowMoreGenders
					? [(EraGender.Male, "男性"), (EraGender.Female, "女性"), (EraGender.Futanari, "扶她"), (EraGender.Genderless, "无性别")]
					: [(EraGender.Male, "男性 · Male"), (EraGender.Female, "女性 · Female")];
				float gGap = 8f;
				float gw = MathF.Floor((sw - gGap * (visibleGenders.Length - 1)) / visibleGenders.Length);

				using (ui.Row("ng1_g_row").Width(sw).Gap(gGap))
				{
					for (int i = 0; i < visibleGenders.Length; i++)
					{
						var (g, lbl) = visibleGenders[i];
						bool sel = s.NewGamePlayerGender == g;
						using var gb = ui.Row($"ng1_g_{i}").Size(gw, 34f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
							.Border(sel ? 1.8f : 1.0f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
							.Chamfer(8f, 4f, 8f, 4f).Interactive();
						ui.Label($"ng1_gl_{i}", sel ? $"★ {lbl}" : lbl).Bold()
							.FontSize(s.NewGameShowMoreGenders ? 11.6f : 12.8f)
							.Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
						if (gb.Clicked())
						{
							s.NewGamePlayerGender = g;
							string targetFilter = g is EraGender.Female or EraGender.Futanari ? "female" : "male";
							s.NewGamePortraitFilter = targetFilter;
							// Auto-match built-in portrait when switching Male <-> Female if user hasn't picked a custom/mod portrait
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

		// Middle Section: Built-in 12 / Mod / Custom Player Portrait Gallery
		float botTogglesH = 44f;
		float galleryBoxH = MathF.Max(180f, availH - 88f - botTogglesH - 20f);
		using (ui.Column("ng1_pt_box").Size(contentW, galleryBoxH).Pad(10f, 12f).Gap(8f)
			.Bg(CyberTokens.BgBlackBtn).Border(1.2f, CyberTokens.CyanHairline).Chamfer(12f, 4f, 12f, 4f))
		{
			float gw = contentW - 24f;
			using (ui.Row("ng1_pt_hdr").Width(gw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				using (ui.Row("ng1_pt_tabs").Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("ng1_pt_t", "主角立绘").Bold().FontSize(12.8f).Color(CyberTokens.Gold);
					(string Key, string Lbl)[] filters =
					[
						("male", "男主角"),
						("female", "女主角"),
						("all", "全部内置"),
						("custom", "自定义 / Mod"),
					];
					for (int i = 0; i < filters.Length; i++)
					{
						var (fk, fl) = filters[i];
						bool act = string.Equals(s.NewGamePortraitFilter, fk, StringComparison.OrdinalIgnoreCase);
						using var fb = ui.Row($"ng1_pf_{i}").Pad(4f, 10f).Align(EgoAlign.Center)
							.Bg(act ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
							.Border(act ? 1.4f : 1f, act ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(6f).Interactive();
						ui.Label($"ng1_pfl_{i}", fl).Bold().FontSize(11.2f).Color(act ? CyberTokens.CyanBright : CyberTokens.TextMuted);
						if (fb.Clicked())
						{
							s.NewGamePortraitFilter = fk;
							s.NewGamePortraitScroll.ResetScroll();
						}
					}
				}

				if (CyberPrimitives.ChamferSlashButton(ui, "ng1_pt_imp", "导入自定义立绘", 142f, 28f, primary: false, fontSize: 11.4f, icon: CyberIcon.Plus))
				{
					string gTag = s.NewGamePlayerGender == EraGender.Female ? "female" : "male";
					cb.ImportCustomPlayerPortrait?.Invoke(gTag);
				}
			}

			IReadOnlyList<PlayerPortraitOption> portraits = cb.ListPlayerPortraits is not null
				? cb.ListPlayerPortraits(s.NewGamePortraitFilter)
				: PlayerPortraitCatalog.BuiltInPortraits.Where(p => p.MatchesGenderFilter(s.NewGamePortraitFilter)).ToList();

			float scrollH = MathF.Max(110f, galleryBoxH - 52f);
			var cbCopy = cb;
			EgoClampedScroll.Render(ui, host, "ng1_pt_scr", s.NewGamePortraitScroll, gw, scrollH, (u, cw) =>
			{
				if (portraits.Count == 0)
				{
					using (u.Column("ng1_pt_empty").Size(cw, scrollH - 12f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f))
					{
						CyberIcons.Render(u, "ng1_pe_ic", CyberIcon.Sparkles, 28f, CyberTokens.TextMuted);
						u.Label("ng1_pe_t", "当前分类暂无自定义或 Mod 立绘").Bold().FontSize(13f).Color(CyberTokens.TextPrimary);
						u.Label("ng1_pe_s", "点击右上角「导入自定义立绘」选择本地 PNG/JPG/WebP，或放入 mods/<id>/assets/portraits/player/ 自动识别。")
							.FontSize(11.2f).Color(CyberTokens.TextMuted);
					}
					return;
				}

				int cols = cw >= 620f ? 4 : 3;
				const float cardGap = 7f;
				float cardW = MathF.Floor((cw - cardGap * (cols - 1) - 4f) / cols);
				float idealTwoRowH = MathF.Floor((scrollH - cardGap - 4f) * 0.5f);
				float cardH = Math.Clamp(MathF.Min(cardW * 1.05f, idealTwoRowH), 114f, 152f);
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
								EgoColor brd = isSel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim;

								using var pCard = u.Column($"ng1_ptc_{idx}").Size(cardW, cardH).Pad(5f).Gap(4f).Align(EgoAlign.Center)
									.Bg(isSel ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
									.Border(isSel ? 2.0f : 1.0f, brd).Chamfer(10f, 4f, 10f, 4f).Interactive();

								float imgBoxW = cardW - 10f;
								float imgBoxH = cardH - 34f;
								using (u.Row($"ng1_pti_{idx}").Size(imgBoxW, imgBoxH).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(CyberTokens.BgVoid).Radius(6f).Overflow(EgoOverflow.Hidden))
								{
									var (texId, aspect) = cbCopy.ResolvePlayerPortrait is not null
										? cbCopy.ResolvePlayerPortrait(opt.Id, s.NewGamePlayerGender)
										: (0UL, 0.68f);
									if (texId != 0UL)
									{
										float safeAsp = Math.Clamp(aspect, 0.45f, 1.4f);
										float dw = imgBoxW;
										float dh = dw / safeAsp;
										if (dh > imgBoxH)
										{
											dh = imgBoxH;
											dw = dh * safeAsp;
										}
										u.Image($"ng1_ptim_{idx}", texId).Size(dw, dh);
									}
									else
									{
										CyberIcons.Render(u, $"ng1_ptfb_{idx}", CyberIcon.UserRound, 24f, CyberTokens.TextMuted);
									}
								}

								string badgePrefix = opt.SourceKind switch { "custom" => "[自] ", "mod" => "[Mod] ", _ => "" };
								u.Label($"ng1_ptl_{idx}", isSel ? $"★ {badgePrefix}{opt.Label}" : $"{badgePrefix}{opt.Label}")
									.Bold().FontSize(10.8f).Color(isSel ? CyberTokens.LimeBright : CyberTokens.TextPrimary).Ellipsis(1);

								if (pCard.Clicked())
									s.NewGamePlayerPortraitId = opt.Id;
							}
						}
					}
				}
			}, wheelStepPx: 46f, allowScroll: !s.HasAnyModalOverlay);
		}

		// Bottom Compact Preference Toggles
		float tw = MathF.Floor((contentW - 10f) * 0.5f);
		using (ui.Row("ng1_tog_row").Width(contentW).Gap(10f))
		{
			using (var t1 = ui.Row("ng1_kojo").Size(tw, botTogglesH).Pad(6f, 12f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(s.NewGameAutoGenericKojo ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
				.Border(1.2f, s.NewGameAutoGenericKojo ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
				.Chamfer(9f, 4f, 9f, 4f).Interactive())
			{
				ui.Label("ng1_kj_t", s.NewGameAutoGenericKojo ? "✓ 通用口上自动补全：开" : "○ 通用口上自动补全：关").Bold().FontSize(12.0f).Color(CyberTokens.CyanBright);
				if (t1.Clicked()) s.NewGameAutoGenericKojo = !s.NewGameAutoGenericKojo;
			}

			using (var t2 = ui.Row("ng1_safe").Size(tw, botTogglesH).Pad(6f, 12f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(s.NewGameSafeStreamMode ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
				.Border(1.2f, s.NewGameSafeStreamMode ? CyberTokens.Mint : CyberTokens.SilverBorderDim)
				.Chamfer(9f, 4f, 9f, 4f).Interactive())
			{
				ui.Label("ng1_sf_t", s.NewGameSafeStreamMode ? "✓ 安心模式（日常差分）：开" : "○ 安心模式：全服装差分").Bold().FontSize(12.0f).Color(CyberTokens.Mint);
				if (t2.Clicked()) s.NewGameSafeStreamMode = !s.NewGameSafeStreamMode;
			}
		}
	}

	private static void RenderNewGameStep2StarterDeck(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		ui.Label("ng2_h", "选择初始携带卡组").Bold().FontSize(19f).Color(CyberTokens.Gold);
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		string curDeckLabel = curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : "默认原创卡组";
		string modeNote = s.NewGameMode == EraWorldGameMode.Story
			? "故事模式将自动把所选初始卡组复制进该角色独立卡盒，并将所含卡片全部解锁入该角色的独立卡池。"
			: $"选用 100% 原创预组额外获赠 +600 DP；或直接沿用你当前主战卡组「{curDeckLabel}」。";
		ui.Label("ng2_s", modeNote).Width(contentW).FontSize(12.2f).Color(CyberTokens.TextMuted);

		IReadOnlyList<WorldStarterDeckPreset> presets = WorldSaveSlotService.StarterDeckPresets;
		float cardW = MathF.Floor((contentW - 12f) * 0.5f);
		float cardH = MathF.Min(150f, MathF.Max(118f, (availH - 86f) * 0.5f));

		for (int row = 0; row < 2; row++)
		{
			using (ui.Row($"ng2_r_{row}").Width(contentW).Gap(12f))
			{
				for (int col = 0; col < 2; col++)
				{
					int idx = row * 2 + col;
					if (idx >= presets.Count) break;
					WorldStarterDeckPreset p = presets[idx];
					bool sel = string.Equals(s.NewGameStarterDeckId, p.Id, StringComparison.OrdinalIgnoreCase);
					EgoColor ac = CyberTokens.ReadableAccent(EgoColor.FromHex(p.AccentHex, CyberTokens.CyanBright));

					using (var box = ui.Column($"ng2_c_{idx}").Size(cardW, cardH).Pad(14f).Gap(7f)
						.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
						.Border(sel ? 2.0f : 1.1f, sel ? ac : CyberTokens.SilverBorderDim)
						.Chamfer(12f, 4f, 12f, 4f).Interactive())
					{
						using (ui.Row($"ng2_ch_{idx}").Width(cardW - 28f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
						{
							string title = p.Id == "custom" ? "[999] 沿用当前主战卡组" : $"[{100 + idx}] {p.Title}";
							ui.Label($"ng2_ct_{idx}", sel ? $"★ {title}" : title).Bold().FontSize(12.4f).Color(sel ? ac : CyberTokens.TextPrimary);
							RenderTagBadge(ui, $"ng2_cb_{idx}", p.ShortTag, ac);
						}
						string desc = p.Id == "custom"
							? $"当前已选：「{curDeckLabel}」\n将该卡组卡表复制为本角色启程牌组（不另领新手补贴）。"
							: p.Description;
						ui.Label($"ng2_cd_{idx}", desc).Width(cardW - 28f).FontSize(11.4f).Color(CyberTokens.TextMuted);
						if (box.Clicked())
							s.NewGameStarterDeckId = p.Id;
					}
				}
			}
		}
	}

	private static void RenderNewGameStep3ConfirmLaunch(
		EgoUi ui, MainLobbyState s, float contentW, float availH, in MainLobbyViews.Callbacks cb)
	{
		_ = availH;
		int existingCharCount = s.WorldSaveCatalog?.Characters?.Count ?? 0;
		ui.Label("ng3_h", "创建独立角色存档并确认启程").Bold().FontSize(19f).Color(CyberTokens.LimeBright);
		ui.Label("ng3_s", $"本次开局将新建第 {existingCharCount + 1} 个独立角色存档目录（不会覆盖任何现有角色或存档），确认无误后点击右下角启程！")
			.Width(contentW).FontSize(12.4f).Color(CyberTokens.TextMuted);

		(string Icon, string Title, string Body, EgoColor Col)[] specs =
		[
			("★ 角色存档层（无限）", "独立角色档案文件夹",
				$"将在 saves/characters/ 下为「{s.NewGamePlayerName} [{s.NewGamePlayerGender.ToDisplayName()}]」建立专属目录，已有的 {existingCharCount} 个角色完整保留。",
				CyberTokens.LimeBright),
			("💾 手动存档位（无限）", "首发写入 #01，随时无限扩充",
				"进入世界后打开【存档】即可随时点击「+ 新建存档位置」保存新节点，数量不设上限，也可随时覆盖或删除任意旧档。",
				CyberTokens.CyanBright),
			("⏱ 自动存档（上限 10 份）", "每 10 分钟自动轮转备份",
				"游戏内每隔 10 分钟自动在当前角色目录下轮转保存（#AUTO + A01–A09，严格最多保留 10 份，避免磁盘膨胀）。",
				CyberTokens.Gold),
			("🃏 故事模式独立卡盒", s.NewGameMode == EraWorldGameMode.Story ? "卡组与持有卡池完全独立" : "自由模式全卡库沙盒",
				s.NewGameMode == EraWorldGameMode.Story
					? "故事模式下的卡组编辑器仅管理本角色专属卡组与本角色已持有卡牌，绝不与主大厅或其他角色卡组混用。"
					: "自由模式允许使用全部卡库与外部 BYOD 卡组自由构筑测试。",
				CyberTokens.Mint),
		];

		using (ui.Column("ng3_cards").Width(contentW).Gap(10f))
		{
			for (int i = 0; i < specs.Length; i++)
			{
				var sp = specs[i];
				using (ui.Column($"ng3_c_{i}").Width(contentW).Pad(12f, 16f).Gap(4f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.2f, sp.Col.WithAlpha(0.55f)).Chamfer(12f, 4f, 12f, 4f))
				{
					using (ui.Row($"ng3_ch_{i}").Width(contentW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						ui.Label($"ng3_ct_{i}", sp.Icon).Bold().FontSize(13.6f).Color(sp.Col);
						RenderTagBadge(ui, $"ng3_cb_{i}", sp.Title, sp.Col);
					}
					ui.Label($"ng3_cd_{i}", sp.Body).Width(contentW - 32f).FontSize(11.6f).Color(CyberTokens.TextMuted);
				}
			}
		}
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

			MainLobbyViews.RenderSubscreenHeader(ui, "wl", "继续游戏 · 角色存档与存档位置", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "wl_hp1", $"角色 {characters.Count} 个（无限） · 自动上限 10 份", CyberTokens.CyanBright);
					if (CyberPrimitives.ChamferSlashButton(ui, "wl_hdr_new", "新建角色", 112f, 34f, primary: true, fontSize: 12.2f, icon: CyberIcon.Plus))
						EnterNewGameWizard(s, in cbCopy);
				});

			float innerW = MathF.Min(1240f, vpW - padL - padR);
			float innerX = (vpW - innerW) * 0.5f;
			float bodyTop = padT + topBarH + 12f;
			float bodyH = MathF.Max(340f, vpH - bodyTop - padB);

			if (characters.Count == 0)
			{
				using (ui.Column("wl_empty_all").Position(EgoPosition.Absolute).Inset(bodyTop + 40f, innerX).Size(innerW, 240f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(12f)
					.Bg(CyberTokens.BgModalTop).Border(1.4f, CyberTokens.CyanHairline).Chamfer(18f, 6f, 18f, 6f))
				{
					CyberIcons.Render(ui, "wl_ea_ic", CyberIcon.Compass, 42f, CyberTokens.CyanBright);
					ui.Label("wl_ea_t", "当前尚无任何角色存档").Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
					ui.Label("wl_ea_s", "点击下方按钮创建你的第一位主角、挑选专属立绘并踏入星辉城。").FontSize(12.6f).Color(CyberTokens.TextMuted);
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "wl_ea_btn", "✦  创建新角色开始游戏  ▸", 260f, 46f, 15.5f))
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
						ui.Label("wl_ch_t", $"① 角色存档（{characters.Count} · 无限）").Bold().FontSize(14.5f).Color(CyberTokens.Gold);
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_ch_ref", "刷新", 60f, 26f, primary: false, fontSize: 11.2f))
							cb.RefreshWorldSaves();
					}

					float charScrollH = MathF.Max(180f, bodyH - 68f);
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
										u.Label($"wl_ch_sub1_{i}", $"[{ch.PlayerGenderLabel}] · 第 {ch.Day} 日 {ch.ClockText} · {ch.DpCoins} DP")
											.FontSize(11.0f).Color(CyberTokens.CyanBright).Ellipsis(1);
										u.Label($"wl_ch_sub2_{i}", $"手动 {ch.ManualSaveCount} 个 · 自动 {ch.AutoSaveCount}/10 · {ch.LastPlayedText}")
											.FontSize(10.4f).Color(CyberTokens.TextMuted).Ellipsis(1);
									}
								}

								if (isSel)
								{
									using (u.Row($"wl_ch_act_{i}").Width(rowW - 20f).Gap(8f).Align(EgoAlign.Center))
									{
										string cidCopy = ch.CharacterId;
										if (ch.LatestSlot is { Exists: true } &&
											CyberPrimitives.ChamferSlashButton(u, $"wl_ch_go_{i}", "▶ 立即继续此角色", rowW - 96f, 30f, primary: true, fontSize: 11.8f))
										{
											cbCopy.QuickContinueCharacter?.Invoke(cidCopy);
										}
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_ch_del_{i}", "删除", 64f, 30f, primary: false, fontSize: 11.4f))
										{
											s.PendingDeleteWorldCharacterId = cidCopy;
											s.PendingDeleteWorldCharacterName = $"{ch.PlayerName} [{ch.PlayerGenderLabel}]（手动 {ch.ManualSaveCount} · 自动 {ch.AutoSaveCount}）";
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
							? $"② 「{selectedChar.PlayerName}」的存档位置"
							: "② 存档位置";
						ui.Label("wl_sl_t", charTitle).Bold().FontSize(15.2f).Color(CyberTokens.CyanBright);
						if (selectedChar is not null)
							RenderHeaderPill(ui, "wl_sl_loc", $"{selectedChar.LocationLabel} · 卡组：{selectedChar.ActiveDeckName}", CyberTokens.Gold);
					}

					using (ui.Row("wl_sl_tabs").Width(rw).Gap(10f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_man", $"手动存档位置（{existingManual.Count} 个 · 无限）", 232f, 36f, primary: s.LoadSaveAreaTab == 0, fontSize: 12.6f))
						{
							s.LoadSaveAreaTab = 0;
							s.WorldSaveListScroll.ResetScroll();
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_auto", $"自动存档（{autoUsed}/10 · 每10分钟）", 236f, 36f, primary: s.LoadSaveAreaTab == 1, fontSize: 12.6f))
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
								u.Label("wl_sle_t", "该角色当前尚无手动存档位置").Bold().FontSize(14f).Color(CyberTokens.TextMuted);
								u.Label("wl_sle_s", "可切换至右侧「自动存档」载入，或在游戏内随时点击「+ 新建存档位置」无限保存。").FontSize(11.6f).Color(CyberTokens.TextMuted);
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

								using (u.Row($"wl_row_{m.IsAutoSlot}_{m.SlotId}").Size(rowW, 74f).Pad(8f, 12f).Gap(12f).Align(EgoAlign.Center)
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
											u.Label($"wl_em1_{m.IsAutoSlot}_{m.SlotId}", $"{m.Label}  ·  — 尚无自动备份 —").Bold().FontSize(13.2f).Color(CyberTokens.TextMuted);
											u.Label($"wl_em2_{m.IsAutoSlot}_{m.SlotId}", "进入世界后每 10 分钟自动轮转写入，最多保留 10 份。").FontSize(11.0f).Color(CyberTokens.TextMuted);
										}
										else
										{
											u.Label($"wl_m1_{m.IsAutoSlot}_{m.SlotId}", $"{m.Label}  ·  第 {m.Day} 日 ({m.Weekday}) {m.ClockText}  ·  {m.LocationLabel}")
												.Bold().FontSize(13.4f).Color(CyberTokens.TextPrimary).Ellipsis(1);
											u.Label($"wl_m2_{m.IsAutoSlot}_{m.SlotId}", $"💰 {m.DpCoins} DP  ·  ★ 口碑 {m.Reputation}  ·  卡灵 {m.UnlockedSpiritCount}/{m.TotalSpiritCount}  ·  迷宫 F{m.TowerBestFloor}")
												.FontSize(11.4f).Color(CyberTokens.CyanBright).Ellipsis(1);
											u.Label($"wl_m3_{m.IsAutoSlot}_{m.SlotId}", $"卡组：{m.StarterDeckName}  ·  {m.SavedAtText}{(string.IsNullOrEmpty(m.Note) ? "" : $"  ·  {m.Note}")}")
												.FontSize(10.6f).Color(CyberTokens.TextMuted).Ellipsis(1);
										}
									}

									if (m.Exists)
									{
										string charCopy = string.IsNullOrEmpty(m.CharacterId) ? viewedCharId : m.CharacterId;
										int slotCopy = m.SlotId;
										bool autoCopy = m.IsAutoSlot;
										string slotSummary = $"{m.PlayerName} · {m.Label} · 第 {m.Day} 日 ({m.Weekday}) {m.ClockText} · {m.LocationLabel}";
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_ld_{autoCopy}_{slotCopy}", "▶ 读取", 92f, 36f, primary: true, fontSize: 12.6f))
										{
											if (cbCopy.LoadWorldCharacterSlot is not null)
												cbCopy.LoadWorldCharacterSlot(charCopy, slotCopy, autoCopy);
											else
												cbCopy.LoadWorldSaveSlot(slotCopy);
										}
										if (CyberPrimitives.ChamferSlashButton(u, $"wl_del_{autoCopy}_{slotCopy}", "删除", 60f, 36f, primary: false, fontSize: 11.8f))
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
			ui.Label($"{id}_l", text).Bold().FontSize(12.2f).Color(accent);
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
