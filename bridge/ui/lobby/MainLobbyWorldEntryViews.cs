using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 全面升级版 <c>eraOCG2</c> 风格世界入口、4 步启程向导与多槽位存读档浏览器（100% 实时主题感知、零坐标硬编码、零版权资产）：
/// <list type="bullet">
///   <item><see cref="RenderWorldEntry"/>：星辉物语世界入口 — 醒目左右双主卡拆分「继续游戏 (CONTINUE / LOAD)」与「开始新游戏 (NEW GAME)」；</item>
///   <item><see cref="RenderWorldNewGame"/>：左右双栏编辑室级 4 步开局向导（左侧分步配置 + 右侧实时主角档案与初始卡组可视化展台，<c>ui.GetLastRect</c> 零偏移绑定原生输入框）；</item>
///   <item><see cref="RenderWorldLoadGame"/>：一般保存区域 (01–10) 与 自动保存区域 (#99 + A01–A05) 双区多槽位存档浏览器。</item>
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
					int usedManual = cat?.ManualSlots.Count(static x => x.Exists) ?? 0;
					int usedAuto = cat?.AutoSlots.Count(static x => x.Exists) ?? 0;
					RenderHeaderPill(ui, "we_hp1", $"存档 {usedManual}/{WorldSaveSlotService.ManualSlotCount} · 自动 {usedAuto}/{WorldSaveSlotService.AutoRollingSlotCount + 1}", CyberTokens.CyanBright);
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
					// Top Category Strip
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
						ui.Label("we_c_desc", "载入你最近一次星辉城进度，无缝恢复探索位置、好感羁绊、旗舰卡店与星轨迷宫塔状态：")
							.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

						// Rich Telemetry Card for Latest Save
						using (ui.Column("we_latest_box").Width(cw).Pad(16f).Gap(10f)
							.Bg(CyberTokens.BgBlackBtn).Border(1.3f, CyberTokens.Gold.WithAlpha(0.65f)).Chamfer(14f, 6f, 14f, 6f))
						{
							float lcw = cw - 32f;
							using (ui.Row("we_lb_r1").Width(lcw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
							{
								using (ui.Row("we_lb_tags").Gap(8f).Align(EgoAlign.Center))
								{
									RenderTagBadge(ui, "we_lb_sl", $"★ {latest.Label}", CyberTokens.Gold);
									RenderTagBadge(ui, "we_lb_md", latest.GameModeLabel, CyberTokens.CyanBright);
								}
								ui.Label("we_lb_ts", latest.SavedAtText).FontSize(11.4f).Color(CyberTokens.TextMuted);
							}

							ui.Label("we_lb_day", $"第 {latest.Day} 日 ({latest.Weekday}) {latest.ClockText}  ·  {latest.LocationLabel}")
								.Bold().Width(lcw).FontSize(15.5f).Color(CyberTokens.TextPrimary);

							// 3-Column Metric Tiles
							float tileW = MathF.Floor((lcw - 16f) / 3f);
							using (ui.Row("we_lb_tiles").Width(lcw).Gap(8f))
							{
								RenderMiniMetricTile(ui, "we_m1", tileW, "主角身份", $"{latest.PlayerName} [{latest.PlayerGenderLabel}]", CyberTokens.CyanBright);
								RenderMiniMetricTile(ui, "we_m2", tileW, "资金与口碑", $"{latest.DpCoins} DP · ★{latest.Reputation}", CyberTokens.Gold);
								RenderMiniMetricTile(ui, "we_m3", tileW, "卡灵 / 迷宫", $"{latest.UnlockedSpiritCount}/{latest.TotalSpiritCount} 灵 · F{latest.TowerBestFloor}", CyberTokens.Mint);
							}

							ui.Label("we_lb_dk", $"主战卡组：{latest.StarterDeckName}{(string.IsNullOrEmpty(latest.Note) ? "" : $"  ·  {latest.Note}")}")
								.Width(lcw).FontSize(11.8f).Color(CyberTokens.TextMuted);
						}
					}
					else
					{
						using (ui.Column("we_c_empty").Width(cw).Pad(22f).Gap(10f).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(14f, 6f, 14f, 6f))
						{
							CyberIcons.Render(ui, "we_ce_ic", CyberIcon.Compass, 36f, CyberTokens.TextMuted);
							ui.Label("we_ce_t", "当前尚无已保存的世界存档").Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
							ui.Label("we_ce_b", "首次踏入星辉城，请点击右侧「开始新游戏」完成 4 步启程向导，系统将自动写入独立槽位与 #99 自动存档。")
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
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_browse_saves", "读取存档位（手动 10 槽 / 自动 6 槽）", cw, 44f, primary: false, fontSize: 13.8f, icon: CyberIcon.FolderOpen))
					{
						cb.RefreshWorldSaves();
						s.LoadSaveAreaTab = 0;
						s.WorldSaveListScroll.ResetScroll();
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
						RenderTagBadge(ui, "we_n_en", "[0] NEW GAME", newAccent);
					}
					CyberPrimitives.CyanGlowDivider(ui, "we_n_div", cw);

					ui.Label("we_n_desc", "参照 eraOCG 经典开局流程，分步定制属于你的星辉城全新周目（写入独立槽位，不影响其它存档进度）：")
						.Width(cw).FontSize(12.6f).Color(CyberTokens.TextMuted);

					(string StepNum, string Title, string Detail, EgoColor Col)[] steps =
					[
						("01", "游玩模式", "故事模式（循序解锁卡灵）或 自由模式（全卡灵+高额启动资金）", CyberTokens.LimeBright),
						("02", "主角档案", "自定义主角姓名、四性别体系（男/女/扶她/无性别）与口上/安心模式", CyberTokens.CyanBright),
						("03", "初始卡组", "3 套原创 Ego/星光预组（赠 +600 DP）或沿用当前 BYOD 主战卡组", CyberTokens.Gold),
						("04", "九宫启程", "GoRogue 生成专属 3×3 九宫格大地图拓扑并写入选定独立存槽", CyberTokens.Mint),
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
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "we_btn_start_new_p", "✦  开始全新星辉物语  ▸", cw, 50f, 17f))
						EnterNewGameWizard(s, in cb);
				}
				else
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "we_btn_start_new", "开始全新星辉物语 ▸", cw, 50f, primary: true, fontSize: 15.8f, icon: CyberIcon.Sparkles))
						EnterNewGameWizard(s, in cb);
				}
			}

			// Bottom Status Strip
			using (ui.Row("we_foot").Position(EgoPosition.Absolute).Inset(vpH - padB - 24f, innerX).Width(innerW).Justify(EgoJustify.Center))
			{
				ui.Label("we_foot_l", "提示：进入世界后随时可点击顶栏【存档】保存至任意手动槽位，就寝次日与返回大厅也会自动轮转备份至自动保存区。")
					.FontSize(11.6f).Color(CyberTokens.TextMuted);
			}
		}
	}

	internal static void EnterNewGameWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		cb.RefreshWorldSaves();
		s.NewGameStep = 0;
		s.NewGamePlayerName = string.IsNullOrWhiteSpace(s.PlayerName) ? EraGenderRules.DefaultPlayerName : s.PlayerName;
		s.NewGameTargetSlot = PickRecommendedEmptySlot(s.WorldSaveCatalog);
		s.NewGameSlotPageIndex = Math.Clamp((s.NewGameTargetSlot - 1) / WorldSaveSlotService.SlotsPerPage, 0, WorldSaveSlotService.ManualPageCount - 1);
		s.NavigateTo(LobbyScreen.WorldNewGame);
	}

	// =========================================================================
	// Screen B: Editorial 2-Column 4-Step New Game Wizard (Zero Empty Void!)
	// =========================================================================

	public static void RenderWorldNewGame(EgoUi ui, MainLobbyState s, in MainLobbyViews.Callbacks cb)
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

			MainLobbyViews.RenderSubscreenHeader(ui, "ng", "开始新游戏 · 星辉城启程向导", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "ng_hp_step", $"步骤 {s.NewGameStep + 1} / 4", CyberTokens.LimeBright);
					RenderHeaderPill(ui, "ng_hp_p", $"当前档案：{s.PlayerName} [{s.PlayerGenderLabel}]", CyberTokens.CyanBright);
				});

			float innerW = MathF.Min(1220f, vpW - padL - padR);
			float innerX = (vpW - innerW) * 0.5f;
			float stepBarY = padT + topBarH + 14f;

			// 4-Step Interactive Progress Rail
			string[] stepTitles = ["① 选择游玩模式", "② 主角档案设定", "③ 挑选初始卡组", "④ 存槽确认启程"];
			float stepW = MathF.Floor((innerW - 24f) / 4f);
			using (ui.Row("ng_steps").Position(EgoPosition.Absolute).Inset(stepBarY, innerX).Size(innerW, 42f).Gap(8f))
			{
				for (int i = 0; i < stepTitles.Length; i++)
				{
					bool active = s.NewGameStep == i;
					bool done = i < s.NewGameStep;
					EgoColor brd = active ? CyberTokens.LimeBright : (done ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim);
					EgoColor bg = active ? CyberTokens.LimeSelectedTint : (done ? CyberTokens.PanelGlass : CyberTokens.BgBlackBtn);
					using (var pill = ui.Row($"ng_st_{i}").Size(stepW, 40f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f)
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

			// Main 2-Column Editorial Stage (compact vertically centered so ZERO awkward bottom void!)
			float stepBottom = stepBarY + 50f;
			float footerH = 60f;
			float maxAvailH = MathF.Max(310f, vpH - stepBottom - footerH - padB - 14f);
			float bodyH = MathF.Min(532f, maxAvailH);
			float bodyY = stepBottom + MathF.Max(0f, (maxAvailH - bodyH) * 0.36f);
			float splitGap = 18f;
			float rightW = Math.Clamp(MathF.Floor(innerW * 0.355f), 320f, 410f);
			float leftW = innerW - rightW - splitGap;

			using (ui.Row("ng_split").Position(EgoPosition.Absolute).Inset(bodyY, innerX).Size(innerW, bodyH).Gap(splitGap))
			{
				// LEFT COLUMN: Step Interactive Panel
				using (ui.Column("ng_left")
					.Size(leftW, bodyH).Pad(22f).Gap(14f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
					.Border(1.4f, CyberTokens.CyanHairline).Chamfer(18f, 6f, 18f, 6f))
				{
					CyberPrimitives.TechCornerBrackets(ui, "ng_l_br", leftW, bodyH, CyberTokens.CyanBright);
					float contentW = leftW - 44f;
					float contentH = bodyH - 44f;

					switch (s.NewGameStep)
					{
						case 0:
							RenderNewGameStep0Mode(ui, s, contentW, contentH);
							break;
						case 1:
							RenderNewGameStep1Profile(ui, s, contentW, contentH);
							break;
						case 2:
							RenderNewGameStep2StarterDeck(ui, s, contentW, contentH);
							break;
						default:
							RenderNewGameStep3SlotPicker(ui, s, contentW, contentH);
							break;
					}
				}

				// RIGHT COLUMN: Always-Visible Live Protagonist & Journey Showcase Dossier!
				RenderNewGameLiveDossierCard(ui, s, rightW, bodyH, in cb);
			}

			// Footer Navigation Bar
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
					0 => "提示：两种模式均完整支持卡店经营、卡灵召唤、赌约决斗与星轨迷宫塔。",
					1 => "提示：主角名称与四性别随时代表你本人，全部怪兽卡片默认无性别。",
					2 => "提示：进入世界后随时可按 [300] 切入卡组编辑器自由更换任意牌组。",
					_ => "提示：点击右侧亮起按钮即刻生成 GoRogue 九宫格大地图并踏入星辉城！",
				}).FontSize(12f).Color(CyberTokens.TextMuted);

				if (s.NewGameStep < 3)
				{
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_next", "下一步  ▸", 188f, 46f, 16f))
						s.NewGameStep++;
				}
				else
				{
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_launch", "✦  正式启程踏入星辉城  ▸", 268f, 48f, 16.5f))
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

		var opts = new WorldNewGameOptions(
			GameMode: s.NewGameMode,
			PlayerName: string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim(),
			PlayerGender: s.NewGamePlayerGender,
			StarterDeckId: s.NewGameStarterDeckId,
			StarterDeckDisplayName: deckDisplay,
			AutoGenericKojo: s.NewGameAutoGenericKojo,
			SafeStreamMode: s.NewGameSafeStreamMode,
			TargetSaveSlot: s.NewGameTargetSlot);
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

		// Resolve showcase card art for visual richness (custom deck pickup or original Starlight ace)
		int artCode = s.NewGameStarterDeckId switch
		{
			"custom" => (curDeck?.PickupCodes is { Length: > 0 } pc && pc[0] > 0) ? pc[0] : 90000001,
			"builtin:starlight_aria" => 90000002,
			"builtin:vanguard_leon" => 90000003,
			_ => 90000001,
		};
		ulong artTex = cb.ResolveCardArt(artCode).TexId;

		using (ui.Column("ng_dossier")
			.Size(width, height).Pad(18f).Gap(12f).Justify(EgoJustify.SpaceBetween)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgBlackBtn, 155f)
			.Border(1.5f, CyberTokens.Gold.WithAlpha(0.72f)).Chamfer(18f, 6f, 18f, 6f)
			.Shadow(0f, 0f, 18f, CyberTokens.Gold.WithAlpha(0.18f)))
		{
			CyberPrimitives.TechCornerBrackets(ui, "ng_dos_br", width, height, CyberTokens.Gold);
			float cw = width - 36f;

			using (ui.Column("ng_dos_top").Width(cw).Gap(10f))
			{
				// Header
				using (ui.Row("ng_dos_h").Width(cw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng_dos_ht", "✦ 旅者启程档案").Bold().FontSize(15.5f).Color(CyberTokens.Gold);
					RenderTagBadge(ui, "ng_dos_md", s.NewGameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式",
						s.NewGameMode == EraWorldGameMode.Free ? CyberTokens.CyanBright : CyberTokens.LimeBright);
				}
				CyberPrimitives.CyanGlowDivider(ui, "ng_dos_div", cw);

				// Visual Protagonist + Ace Card Emblem Header
				using (ui.Row("ng_dos_hero").Width(cw).Pad(12f).Gap(12f).Align(EgoAlign.Center)
					.Bg(CyberTokens.PanelGlass).Border(1.1f, CyberTokens.CyanHairline).Chamfer(12f, 4f, 12f, 4f))
				{
					// Card Art Thumbnail or Monogram Crest
					const float aw = 60f;
					const float ah = 86f;
					using (ui.Div("ng_dos_artf").Size(aw + 4f, ah + 4f).Pad(2f).Shrink(0f)
						.Bg(CyberTokens.BgVoid).Border(1.3f, CyberTokens.Gold).Radius(6f))
					{
						if (artTex != 0UL)
						{
							ui.Image("ng_dos_arti", artTex).Size(aw, ah);
						}
						else
						{
							using (ui.Column("ng_dos_artm").Size(aw, ah).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.LimeSelectedTint, 135f))
							{
								CyberIcons.Render(ui, "ng_dos_artic", CyberIcon.Sparkles, 24f, CyberTokens.Gold);
								ui.Label("ng_dos_artl", "EGO").Bold().FontSize(11f).Color(CyberTokens.Gold);
							}
						}
					}

					using (ui.Column("ng_dos_id").Grow(1f).Gap(5f))
					{
						ui.Label("ng_dos_nm", cleanName).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
						using (ui.Row("ng_dos_gt").Gap(6f).Align(EgoAlign.Center))
						{
							RenderTagBadge(ui, "ng_dos_g", s.NewGamePlayerGender.ToDisplayName(), CyberTokens.CyanBright);
							RenderTagBadge(ui, "ng_dos_sl", $"槽位 {s.NewGameTargetSlot:D2}", CyberTokens.Mint);
						}
						ui.Label("ng_dos_dk", $"主战：{deckName}").Width(cw - 104f).FontSize(11.6f).Color(CyberTokens.LimeBright);
					}
				}

				// 2x2 Key Starting Metrics Grid
				float halfW = MathF.Floor((cw - 8f) * 0.5f);
				using (ui.Row("ng_dos_m1").Width(cw).Gap(8f))
				{
					RenderMiniMetricTile(ui, "ng_dm1", halfW, "初始启动资金", $"💰 {startDp} DP", CyberTokens.Gold);
					RenderMiniMetricTile(ui, "ng_dm2", halfW, "卡店初始口碑", $"★ 口碑 {startRep}", CyberTokens.CyanBright);
				}
				using (ui.Row("ng_dos_m2").Width(cw).Gap(8f))
				{
					RenderMiniMetricTile(ui, "ng_dm3", halfW, "初始唤醒卡灵",
						s.NewGameMode == EraWorldGameMode.Free ? "4 / 4 全部解锁" : "1 / 4 引导卡灵",
						s.NewGameMode == EraWorldGameMode.Free ? CyberTokens.LimeBright : CyberTokens.Mint);
					RenderMiniMetricTile(ui, "ng_dm4", halfW, "开放世界拓扑", "多城自由节点图", CyberTokens.Violet);
				}

				// Starlight City Feature Preview Strip (fills right dossier cleanly with meaningful gameplay highlights!)
				using (ui.Column("ng_dos_feat").Width(cw).Pad(10f, 12f).Gap(4f)
					.Bg(CyberTokens.PanelGlass).Border(1f, CyberTokens.CyanHairline).Chamfer(10f, 4f, 10f, 4f))
				{
					ui.Label("ng_df_h", "✦ 多城开放世界已就绪").Bold().FontSize(11.6f).Color(CyberTokens.CyanBright);
					ui.Label("ng_df_b", "• 3 大都市 28+ 自由节点图 + 5 分类 60 项日常/决斗行动\n• 1v1/2v2 赌约决斗 · 旗舰卡店经营 · 10 层分支迷宫塔")
						.Width(cw - 24f).FontSize(11.0f).Color(CyberTokens.TextMuted);
				}
			}

			// Bottom Preference Pills
			using (ui.Column("ng_dos_bot").Width(cw).Pad(10f, 12f).Gap(5f)
				.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Chamfer(10f, 4f, 10f, 4f))
			{
				using (ui.Row("ng_dos_p1").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp1_k", "通用口上补全").FontSize(11.4f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp1_v", s.NewGameAutoGenericKojo ? "✓ 开启" : "○ 关闭").Bold().FontSize(11.4f)
						.Color(s.NewGameAutoGenericKojo ? CyberTokens.CyanBright : CyberTokens.TextMuted);
				}
				using (ui.Row("ng_dos_p2").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp2_k", "安心模式（日常差分）").FontSize(11.4f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp2_v", s.NewGameSafeStreamMode ? "✓ 开启" : "○ 全服装").Bold().FontSize(11.4f)
						.Color(s.NewGameSafeStreamMode ? CyberTokens.Mint : CyberTokens.Gold);
				}
				using (ui.Row("ng_dos_p3").Width(cw - 24f).Justify(EgoJustify.SpaceBetween))
				{
					ui.Label("ng_dp3_k", "自动同步备份").FontSize(11.4f).Color(CyberTokens.TextMuted);
					ui.Label("ng_dp3_v", "手动槽 + #99 自动档").Bold().FontSize(11.4f).Color(CyberTokens.Gold);
				}
			}
		}
	}

	private static void RenderNewGameStep0Mode(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		ui.Label("ng0_h", "选择星辉城游玩模式").Bold().FontSize(19f).Color(CyberTokens.Gold);
		ui.Label("ng0_s", "参考 eraOCG2 开局模式分流：按剧情成长节奏循序探索，或全解锁自由沙盒畅玩。")
			.Width(contentW).FontSize(12.6f).Color(CyberTokens.TextMuted);

		float cardH = MathF.Min(156f, MathF.Max(124f, (availH - 86f) * 0.5f));

		bool storySel = s.NewGameMode == EraWorldGameMode.Story;
		using (var c0 = ui.Column("ng0_story").Size(contentW, cardH).Pad(16f, 18f).Gap(8f)
			.Bg(storySel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
			.Border(storySel ? 2.0f : 1.1f, storySel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_s_hdr").Width(contentW - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_s_t", storySel ? "★ [0] 故事模式 · 循序渐进" : "[0] 故事模式 · 循序渐进").Bold().FontSize(16.5f)
					.Color(storySel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_s_b", "推荐体验", CyberTokens.LimeBright);
			}
			ui.Label("ng0_s_d", "• 从 420 DP 与 1 位引导卡灵起步（选原创预组再赠 +600 DP），逐步探索 GoRogue 九宫格大地图。\n• 通过卡店拆包灵魂共鸣、赌约胜利与迷宫塔精锐挑战陆续唤醒全部卡灵与街区剧情。")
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
				ui.Label("ng0_f_t", freeSel ? "★ [1] 自由模式 · 全要素直通" : "[1] 自由模式 · 全要素直通").Bold().FontSize(16.5f)
					.Color(freeSel ? CyberTokens.CyanBright : CyberTokens.TextPrimary);
				RenderTagBadge(ui, "ng0_f_b", "沙盒畅玩", CyberTokens.CyanBright);
			}
			ui.Label("ng0_f_d", "• 开局直接唤醒全部 4 位卡灵、初始 1200 DP 与 50 店铺口碑（选原创预组最高 1800 DP）。\n• 无需等待解锁即可立即体验一键召唤卡灵、派驻店员、外置 Mod 剧本与立绘换装。")
				.Width(contentW - 36f).FontSize(12.2f).Color(CyberTokens.TextMuted);
			if (c1.Clicked()) s.NewGameMode = EraWorldGameMode.Free;
		}
	}

	private static void RenderNewGameStep1Profile(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		ui.Label("ng1_h", "主角档案与通用口上偏好").Bold().FontSize(19f).Color(CyberTokens.CyanBright);
		ui.Label("ng1_s", "玩家永远是独立的「主角」身份，支持自由命名与严格四性别体系（全部怪兽卡片默认无性别）。")
			.Width(contentW).FontSize(12.4f).Color(CyberTokens.TextMuted);

		// Section 1: Player Name Input (EXACT ui.GetLastRect binding — ZERO overlap, ZERO double-border!)
		using (ui.Column("ng1_sec_nm").Width(contentW).Pad(14f, 16f).Gap(8f)
			.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(12f, 4f, 12f, 4f))
		{
			float sw = contentW - 32f;
			using (ui.Row("ng1_nm_h").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng1_nm_lbl", "主角姓名（留空默认「玩家」）").Bold().FontSize(13.2f).Color(CyberTokens.TextPrimary);
				using (ui.Row("ng1_nm_pre").Gap(6f))
				{
					string[] quickNames = ["玩家", "星辉旅人", "苍穹牌手"];
					for (int i = 0; i < quickNames.Length; i++)
					{
						string qn = quickNames[i];
						using var qb = ui.Row($"ng1_qn_{i}").Pad(3f, 9f).Bg(CyberTokens.PanelGlass)
							.Border(1f, CyberTokens.SilverBorderDim).Radius(5f).Interactive();
						ui.Label($"ng1_qnl_{i}", qn).FontSize(11f).Color(CyberTokens.CyanBright);
						if (qb.Clicked()) s.NewGamePlayerName = qn;
					}
				}
			}

			// Native LineEdit Anchor Slot — uses ui.GetLastRect so Godot LineEdit snaps pixel-perfectly!
			var nameSlot = ui.Div("ng1_nm_slot").Width(MathF.Min(420f, sw)).Height(38f);
			s.NewGameNameInputRect = ui.GetLastRect(nameSlot.Id);
			nameSlot.Dispose();
		}

		// Section 2: Strict 4-Gender Selector
		using (ui.Column("ng1_sec_g").Width(contentW).Pad(14f, 16f).Gap(9f)
			.Bg(CyberTokens.BgBlackBtn).Border(1.1f, CyberTokens.SilverBorderDim).Chamfer(12f, 4f, 12f, 4f))
		{
			float sw = contentW - 32f;
			ui.Label("ng1_g_lbl", "主角性别（统一四性别体系）").Bold().FontSize(13.2f).Color(CyberTokens.TextPrimary);
			(EraGender Gender, string Label, string Sub)[] genders =
			[
				(EraGender.Male, "男性", "Male"),
				(EraGender.Female, "女性", "Female"),
				(EraGender.Futanari, "扶她", "Futanari"),
				(EraGender.Genderless, "无性别", "Genderless"),
			];
			float gw = MathF.Floor((sw - 30f) / 4f);
			using (ui.Row("ng1_g_row").Width(sw).Gap(10f))
			{
				for (int i = 0; i < genders.Length; i++)
				{
					bool sel = s.NewGamePlayerGender == genders[i].Gender;
					using (var gb = ui.Column($"ng1_g_{i}").Size(gw, 52f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(1f)
						.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
						.Border(sel ? 1.8f : 1.0f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
						.Chamfer(10f, 4f, 10f, 4f).Interactive())
					{
						ui.Label($"ng1_gl_{i}", sel ? $"★ {genders[i].Label}" : genders[i].Label).Bold()
							.FontSize(13.8f).Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
						ui.Label($"ng1_gs_{i}", genders[i].Sub).FontSize(10.2f).Color(CyberTokens.TextMuted);
						if (gb.Clicked()) s.NewGamePlayerGender = genders[i].Gender;
					}
				}
			}
		}

		// Section 3: eraOCG2 Kojo & Safe Stream Mode Toggles
		float tw = MathF.Floor((contentW - 12f) * 0.5f);
		float togH = MathF.Min(92f, MathF.Max(78f, availH - 270f));
		using (ui.Row("ng1_tog_row").Width(contentW).Gap(12f))
		{
			using (var t1 = ui.Column("ng1_kojo").Size(tw, togH).Pad(12f, 14f).Gap(5f)
				.Bg(s.NewGameAutoGenericKojo ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
				.Border(1.4f, s.NewGameAutoGenericKojo ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
				.Chamfer(12f, 4f, 12f, 4f).Interactive())
			{
				ui.Label("ng1_kj_t", s.NewGameAutoGenericKojo ? "✓ 通用口上自动补全：开启" : "○ 通用口上自动补全：关闭").Bold().FontSize(13.2f).Color(CyberTokens.CyanBright);
				ui.Label("ng1_kj_d", "为未绑定外置 .erk 剧本的角色自动启用三层性格口上模板。").Width(tw - 28f).FontSize(11.4f).Color(CyberTokens.TextMuted);
				if (t1.Clicked()) s.NewGameAutoGenericKojo = !s.NewGameAutoGenericKojo;
			}

			using (var t2 = ui.Column("ng1_safe").Size(tw, togH).Pad(12f, 14f).Gap(5f)
				.Bg(s.NewGameSafeStreamMode ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
				.Border(1.4f, s.NewGameSafeStreamMode ? CyberTokens.Mint : CyberTokens.SilverBorderDim)
				.Chamfer(12f, 4f, 12f, 4f).Interactive())
			{
				ui.Label("ng1_sf_t", s.NewGameSafeStreamMode ? "✓ 安心模式（主播友好）：开启" : "○ 安心模式：全服装差分").Bold().FontSize(13.2f).Color(CyberTokens.Mint);
				ui.Label("ng1_sf_d", "开启时立绘仅展示日常安全差分；进入世界后可随时一键切换。").Width(tw - 28f).FontSize(11.4f).Color(CyberTokens.TextMuted);
				if (t2.Clicked()) s.NewGameSafeStreamMode = !s.NewGameSafeStreamMode;
			}
		}
	}

	private static void RenderNewGameStep2StarterDeck(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		ui.Label("ng2_h", "选择初始携带卡组").Bold().FontSize(19f).Color(CyberTokens.Gold);
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		string curDeckLabel = curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : "默认原创卡组";
		ui.Label("ng2_s", $"选用 100% 原创预组额外获赠 +600 DP 启动资金；也可直接沿用你当前选定的主战卡组「{curDeckLabel}」。")
			.Width(contentW).FontSize(12.2f).Color(CyberTokens.TextMuted);

		IReadOnlyList<WorldStarterDeckPreset> presets = WorldSaveSlotService.StarterDeckPresets;
		float cardW = MathF.Floor((contentW - 12f) * 0.5f);
		float cardH = MathF.Min(138f, MathF.Max(112f, (availH - 86f) * 0.5f));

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
							? $"当前已选：「{curDeckLabel}」\n保留你在大厅/卡组编辑器中选定的本地或 BYOD 主战卡组（不另领新手补贴）。"
							: p.Description;
						ui.Label($"ng2_cd_{idx}", desc).Width(cardW - 28f).FontSize(11.4f).Color(CyberTokens.TextMuted);
						if (box.Clicked())
							s.NewGameStarterDeckId = p.Id;
					}
				}
			}
		}
	}

	private static void RenderNewGameStep3SlotPicker(EgoUi ui, MainLobbyState s, float contentW, float availH)
	{
		int pageCount = WorldSaveSlotService.ManualPageCount;
		int slotsPerPage = WorldSaveSlotService.SlotsPerPage;
		s.NewGameSlotPageIndex = Math.Clamp(s.NewGameSlotPageIndex, 0, pageCount - 1);
		int pageStartSlot = s.NewGameSlotPageIndex * slotsPerPage + 1;
		int pageEndSlot = pageStartSlot + slotsPerPage - 1;

		ui.Label("ng3_h", $"选择首发手动存档槽位（01–{WorldSaveSlotService.ManualSlotCount} · 第 {s.NewGameSlotPageIndex + 1}/{pageCount} 页）").Bold().FontSize(18.5f).Color(CyberTokens.LimeBright);
		ui.Label("ng3_s", $"新周目将写入选中的独立手动槽位（本页 {pageStartSlot:D2}–{pageEndSlot:D2}），并同步更新自动存档，确认无误后点击右下角正式启程。")
			.Width(contentW).FontSize(11.8f).Color(CyberTokens.TextMuted);

		IReadOnlyList<WorldSaveSlotMeta> slots = s.WorldSaveCatalog?.ManualSlots ?? [];

		// 10-Page Selector Strip (P1..P10)
		using (ui.Row("ng3_pager").Width(contentW).Gap(5f).Align(EgoAlign.Center))
		{
			if (CyberPrimitives.ChamferSlashButton(ui, "ng3_pg_prev", "‹", 32f, 26f, primary: false, fontSize: 12.6f))
				s.NewGameSlotPageIndex = (s.NewGameSlotPageIndex + pageCount - 1) % pageCount;

			float pgW = Math.Clamp((contentW - 76f - (pageCount - 1) * 5f) / pageCount, 40f, 64f);
			for (int pg = 0; pg < pageCount; pg++)
			{
				bool isCur = pg == s.NewGameSlotPageIndex;
				bool hasSaved = false;
				for (int k = pg * slotsPerPage; k < Math.Min(slots.Count, (pg + 1) * slotsPerPage); k++)
					if (slots[k].Exists) { hasSaved = true; break; }
				string pLbl = hasSaved ? $"P{pg + 1}•" : $"P{pg + 1}";
				if (CyberPrimitives.ChamferSlashButton(ui, $"ng3_pg_{pg}", pLbl, pgW, 26f, primary: isCur, fontSize: 11.0f))
					s.NewGameSlotPageIndex = pg;
			}

			if (CyberPrimitives.ChamferSlashButton(ui, "ng3_pg_next", "›", 32f, 26f, primary: false, fontSize: 12.6f))
				s.NewGameSlotPageIndex = (s.NewGameSlotPageIndex + 1) % pageCount;
		}

		float sw = MathF.Floor((contentW - 10f) * 0.5f);
		float sh = MathF.Min(54f, MathF.Max(42f, (availH - 144f) / 5f));

		for (int row = 0; row < 5; row++)
		{
			using (ui.Row($"ng3_sr_{row}").Width(contentW).Gap(10f))
			{
				for (int col = 0; col < 2; col++)
				{
					int slotNum = pageStartSlot + row * 2 + col;
					WorldSaveSlotMeta? meta = slotNum <= slots.Count ? slots[slotNum - 1] : null;
					bool sel = s.NewGameTargetSlot == slotNum;
					bool occ = meta is { Exists: true };
					EgoColor brd = sel ? CyberTokens.LimeBright : (occ ? CyberTokens.Gold.WithAlpha(0.55f) : CyberTokens.SilverBorderDim);

					using (var sc = ui.Column($"ng3_sc_{slotNum}").Size(sw, sh).Pad(6f, 12f).Gap(2f).Justify(EgoJustify.Center)
						.Bg(sel ? CyberTokens.LimeSelectedTint : CyberTokens.BgBlackBtn)
						.Border(sel ? 1.8f : 1.0f, brd).Chamfer(9f, 4f, 9f, 4f).Interactive())
					{
						using (ui.Row($"ng3_scr_{slotNum}").Width(sw - 24f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
						{
							ui.Label($"ng3_sn_{slotNum}", sel ? $"★ 槽位 {slotNum:D2}" : $"槽位 {slotNum:D2}").Bold().FontSize(12.2f)
								.Color(sel ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
							ui.Label($"ng3_st_{slotNum}", occ ? "已有存档(覆盖)" : "空槽位").Bold().FontSize(10.2f)
								.Color(occ ? CyberTokens.Gold : CyberTokens.Mint);
						}
						string info = occ ? $"第{meta!.Day}日 · {meta.PlayerName} · {meta.DpCoins} DP" : "— 可直接写入全新周目 —";
						ui.Label($"ng3_si_{slotNum}", info).FontSize(10.4f).Color(CyberTokens.TextMuted);
						if (sc.Clicked()) s.NewGameTargetSlot = slotNum;
					}
				}
			}
		}
	}

	// =========================================================================
	// Screen C: Multi-Slot Save Browser (读取存档 / 继续游戏)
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

		using (ui.Div("world_load_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "wl_bg");

			MainLobbyViews.RenderSubscreenHeader(ui, "wl", "继续游戏 · 读取世界存档", vpW, padL, padT,
				onBack: () => s.NavigateBack(),
				rightExtra: () =>
				{
					RenderHeaderPill(ui, "wl_hp1", "eraOCG2 双区存读档", CyberTokens.CyanBright);
					RenderHeaderPill(ui, "wl_hp2", $"{s.PlayerName} [{s.PlayerGenderLabel}]", CyberTokens.Gold);
				});

			float innerW = MathF.Min(1160f, vpW - padL - padR);
			float innerX = (vpW - innerW) * 0.5f;
			WorldSaveSlotCatalog? cat = s.WorldSaveCatalog;
			bool hasSave = cat is { HasAnySave: true, LatestSlot: not null };

			// Top Quick-Continue Latest Save / Empty-State New Game Banner
			float bannerY = padT + topBarH + 12f;
			const float bannerH = 66f;
			using (ui.Row("wl_quick_banner")
				.Position(EgoPosition.Absolute).Inset(bannerY, innerX).Size(innerW, bannerH)
				.Pad(10f, 16f).Gap(14f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgBlackBtn, 135f)
				.Border(1.4f, hasSave ? CyberTokens.Gold.WithAlpha(0.75f) : CyberTokens.CyanBright.WithAlpha(0.65f))
				.Chamfer(14f, 6f, 14f, 6f))
			{
				if (hasSave && cat?.LatestSlot is { } latest)
				{
					CyberIcons.Render(ui, "wl_qb_ic", CyberIcon.Play, 22f, CyberTokens.Gold);
					using (ui.Column("wl_qb_txt").Grow(1f).MinWidth(0f).Gap(2f))
					{
						ui.Label("wl_qb_t", $"最新存档：{latest.Label} · 第 {latest.Day} 日 ({latest.Weekday}) {latest.ClockText} · {latest.LocationLabel}")
							.Bold().FontSize(14.0f).Color(CyberTokens.TextPrimary).Ellipsis(1);
						ui.Label("wl_qb_s", $"主角：{latest.PlayerName} [{latest.PlayerGenderLabel}] · 💰 {latest.DpCoins} DP · ★ 口碑 {latest.Reputation} · 卡灵 {latest.UnlockedSpiritCount}/{latest.TotalSpiritCount} · {latest.SavedAtText}")
							.FontSize(11.6f).Color(CyberTokens.CyanBright).Ellipsis(1);
					}
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "wl_qb_go", "▶  立即继续最新进度", 214f, 42f, 14.5f))
						cb.QuickContinueWorld();
				}
				else
				{
					CyberIcons.Render(ui, "wl_qb_ic", CyberIcon.Sparkles, 22f, CyberTokens.CyanBright);
					using (ui.Column("wl_qb_txt").Grow(1f).MinWidth(0f).Gap(2f))
					{
						ui.Label("wl_qb_t", "当前尚无已保存的世界存档").Bold().FontSize(14.2f).Color(CyberTokens.TextPrimary);
						ui.Label("wl_qb_s", "点击右侧「开始全新星辉物语」完成 4 步启程向导，系统将自动创建独立存档位与自动备份。")
							.FontSize(11.6f).Color(CyberTokens.TextMuted).Ellipsis(1);
					}
					if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "wl_qb_new", "✦  开始全新星辉物语  ▸", 224f, 42f, 14.5f))
						EnterNewGameWizard(s, in cb);
				}
			}

			float tabY = bannerY + bannerH + 10f;

			using (ui.Row("wl_tabs").Position(EgoPosition.Absolute).Inset(tabY, innerX).Size(innerW, 40f).Gap(12f).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_man", "[101] 一般保存区域 (01–100 · 10页)", 296f, 38f, primary: s.LoadSaveAreaTab == 0, fontSize: 13.2f))
				{
					s.LoadSaveAreaTab = 0;
					s.WorldSaveListScroll.ResetScroll();
				}
				if (CyberPrimitives.ChamferSlashButton(ui, "wl_tab_auto", "[102] 自动保存区域 (#AUTO + A01–A09)", 306f, 38f, primary: s.LoadSaveAreaTab == 1, fontSize: 13.2f))
				{
					s.LoadSaveAreaTab = 1;
					s.WorldSaveListScroll.ResetScroll();
				}
				ui.Div("wl_sp").Grow(1f).Dispose();
				if (CyberPrimitives.ChamferSlashButton(ui, "wl_new_short", "开始新游戏", 122f, 38f, primary: false, fontSize: 12.6f, icon: CyberIcon.Sparkles))
					EnterNewGameWizard(s, in cb);
				if (CyberPrimitives.ChamferSlashButton(ui, "wl_refresh", "刷新列表", 112f, 38f, primary: false, fontSize: 12.8f, icon: CyberIcon.RefreshCw))
					cb.RefreshWorldSaves();
			}

			int pageCount = WorldSaveSlotService.ManualPageCount;
			int slotsPerPage = WorldSaveSlotService.SlotsPerPage;
			s.LoadSavePageIndex = Math.Clamp(s.LoadSavePageIndex, 0, pageCount - 1);

			float listY = tabY + 50f;
			if (s.LoadSaveAreaTab == 0)
			{
				IReadOnlyList<WorldSaveSlotMeta> allManual = cat?.ManualSlots ?? [];
				using (ui.Row("wl_pager").Position(EgoPosition.Absolute).Inset(listY, innerX).Size(innerW, 34f).Gap(6f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "wl_pg_prev", "‹ 上页", 76f, 30f, primary: false, fontSize: 11.8f))
					{
						s.LoadSavePageIndex = (s.LoadSavePageIndex + pageCount - 1) % pageCount;
						s.WorldSaveListScroll.ResetScroll();
					}

					float pgW = Math.Clamp((innerW - 290f - (pageCount - 1) * 6f) / pageCount, 48f, 76f);
					for (int pg = 0; pg < pageCount; pg++)
					{
						bool isCur = pg == s.LoadSavePageIndex;
						int cnt = 0;
						for (int k = pg * slotsPerPage; k < Math.Min(allManual.Count, (pg + 1) * slotsPerPage); k++)
							if (allManual[k].Exists) cnt++;
						string lbl = cnt > 0 ? $"P{pg + 1}({cnt})" : $"P{pg + 1}";
						if (CyberPrimitives.ChamferSlashButton(ui, $"wl_pg_{pg}", lbl, pgW, 30f, primary: isCur, fontSize: 11.4f))
						{
							s.LoadSavePageIndex = pg;
							s.WorldSaveListScroll.ResetScroll();
						}
					}

					if (CyberPrimitives.ChamferSlashButton(ui, "wl_pg_next", "下页 ›", 76f, 30f, primary: false, fontSize: 11.8f))
					{
						s.LoadSavePageIndex = (s.LoadSavePageIndex + 1) % pageCount;
						s.WorldSaveListScroll.ResetScroll();
					}

					ui.Div("wl_pg_sp").Grow(1f).Dispose();
					int rs = s.LoadSavePageIndex * slotsPerPage + 1;
					int re = rs + slotsPerPage - 1;
					RenderHeaderPill(ui, "wl_pg_rng", $"第 {s.LoadSavePageIndex + 1}/{pageCount} 页 ({rs:D2}–{re:D2})", CyberTokens.CyanBright);
				}
				listY += 42f;
			}

			float listH = MathF.Max(240f, vpH - listY - padB);
			IReadOnlyList<WorldSaveSlotMeta> sourceList = s.LoadSaveAreaTab == 1
				? (cat?.AutoSlots ?? [])
				: (cat?.ManualSlots ?? []);
			int pageOffset = s.LoadSaveAreaTab == 0 ? s.LoadSavePageIndex * slotsPerPage : 0;
			int pageSliceLen = s.LoadSaveAreaTab == 0
				? Math.Min(slotsPerPage, Math.Max(0, sourceList.Count - pageOffset))
				: sourceList.Count;
			IReadOnlyList<WorldSaveSlotMeta> list = pageOffset == 0 && pageSliceLen == sourceList.Count
				? sourceList
				: sourceList.Skip(pageOffset).Take(pageSliceLen).ToList();

			using (ui.Column("wl_list_shell")
				.Position(EgoPosition.Absolute).Inset(listY, innerX).Size(innerW, listH)
				.Pad(16f).Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 145f)
				.Border(1.3f, CyberTokens.CyanHairline).Chamfer(16f, 6f, 16f, 6f))
			{
				float scrollW = innerW - 32f;
				float scrollH = listH - 32f;
				var cbCopy = cb;
				EgoClampedScroll.Render(ui, host, "wl_scroll", s.WorldSaveListScroll, scrollW, scrollH, (u, cw) =>
				{
					float rowW = cw - 4f;
					using (u.Column("wl_rows").Width(rowW).Gap(9f))
					{
						for (int i = 0; i < list.Count; i++)
						{
							WorldSaveSlotMeta m = list[i];
							EgoColor brd = m.Exists
								? (m.SlotId == WorldSaveSlotService.LatestAutoSlotId ? CyberTokens.Gold : CyberTokens.CyanBright.WithAlpha(0.75f))
								: CyberTokens.SilverBorderDim.WithAlpha(0.55f);

							using (u.Row($"wl_row_{m.SlotId}").Size(rowW, 78f).Pad(10f, 14f).Gap(14f).Align(EgoAlign.Center)
								.Bg(m.Exists ? CyberTokens.BgBlackBtn : CyberTokens.BgSubmenuRow.WithAlpha(0.55f))
								.Border(m.Exists ? 1.4f : 0.9f, brd).Chamfer(12f, 4f, 12f, 4f))
							{
								using (u.Row($"wl_id_{m.SlotId}").Size(66f, 52f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(m.Exists ? CyberTokens.PanelGlass : CyberTokens.BgBlackBtn)
									.Border(1.3f, brd).Chamfer(8f, 4f, 8f, 4f))
								{
									string codeTxt = m.SlotId == WorldSaveSlotService.LatestAutoSlotId
										? "AUTO"
										: (m.IsAutoSlot ? $"A{m.SlotId - WorldSaveSlotService.AutoSlotBase + 1:D2}" : $"{m.SlotId:D2}");
									u.Label($"wl_idt_{m.SlotId}", codeTxt).Bold().FontSize(16.5f).Color(m.Exists ? brd : CyberTokens.TextMuted);
								}

								using (u.Column($"wl_mid_{m.SlotId}").Grow(1f).Gap(3f))
								{
									if (!m.Exists)
									{
										u.Label($"wl_em1_{m.SlotId}", $"{m.Label}  ·  — 空存档位 —").Bold().FontSize(13.8f).Color(CyberTokens.TextMuted);
										u.Label($"wl_em2_{m.SlotId}", "可在「开始新游戏」或探索界面顶栏【存档】写入完整进度。").FontSize(11.4f).Color(CyberTokens.TextMuted);
									}
									else
									{
										u.Label($"wl_m1_{m.SlotId}", $"{m.Label}  ·  第 {m.Day} 日 ({m.Weekday}) {m.ClockText}  ·  {m.LocationLabel}  [{m.GameModeLabel}]")
											.Bold().FontSize(14.0f).Color(CyberTokens.TextPrimary);
										u.Label($"wl_m2_{m.SlotId}", $"主角：{m.PlayerName} [{m.PlayerGenderLabel}]  ·  💰 {m.DpCoins} DP  ·  ★ 口碑 {m.Reputation}  ·  卡灵 {m.UnlockedSpiritCount}/{m.TotalSpiritCount}  ·  迷宫 F{m.TowerBestFloor}")
											.FontSize(11.8f).Color(CyberTokens.CyanBright);
										u.Label($"wl_m3_{m.SlotId}", $"卡组：{m.StarterDeckName}  ·  保存：{m.SavedAtText}{(string.IsNullOrEmpty(m.Note) ? "" : $"  ·  {m.Note}")}")
											.FontSize(11.0f).Color(CyberTokens.TextMuted);
									}
								}

								if (m.Exists)
								{
									int slotCopy = m.SlotId;
									string slotSummary = $"{m.Label} · 第 {m.Day} 日 ({m.Weekday}) {m.ClockText} · {m.LocationLabel} ({m.DpCoins} DP)";
									if (CyberPrimitives.ChamferSlashButton(u, $"wl_ld_{slotCopy}", "▶ 读取继续", 122f, 40f, primary: true, fontSize: 13.2f))
										cbCopy.LoadWorldSaveSlot(slotCopy);
									if (CyberPrimitives.ChamferSlashButton(u, $"wl_del_{slotCopy}", "删除", 66f, 40f, primary: false, fontSize: 12.2f))
									{
										s.PendingDeleteWorldSaveSlotId = slotCopy;
										s.PendingDeleteWorldSaveSummary = slotSummary;
									}
								}
							}
						}
					}
				}, wheelStepPx: 54f, allowScroll: !s.HasAnyModalOverlay);
			}
		}
	}

	// =========================================================================
	// Reusable Visual Primitives
	// =========================================================================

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
		using (ui.Row(id).Pad(3f, 7f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(accent.WithAlpha(0.14f)).Border(1f, accent.WithAlpha(0.75f)).Radius(5f))
		{
			ui.Label($"{id}_l", text).Bold().FontSize(10.2f).Color(accent);
		}
	}

	private static void RenderMiniMetricTile(EgoUi ui, string id, float width, string label, string value, EgoColor valueCol)
	{
		using (ui.Column(id).Size(width, 52f).Pad(7f, 10f).Gap(2f).Justify(EgoJustify.Center)
			.Bg(CyberTokens.PanelGlass).Border(1f, valueCol.WithAlpha(0.35f)).Radius(8f))
		{
			ui.Label($"{id}_k", label).FontSize(10.4f).Color(CyberTokens.TextMuted);
			ui.Label($"{id}_v", value).Bold().FontSize(12.4f).Color(valueCol);
		}
	}

	private static int PickRecommendedEmptySlot(WorldSaveSlotCatalog? cat)
	{
		if (cat is null)
			return 1;
		for (int i = 0; i < cat.ManualSlots.Count; i++)
		{
			if (!cat.ManualSlots[i].Exists)
				return cat.ManualSlots[i].SlotId;
		}
		return 1;
	}
}
