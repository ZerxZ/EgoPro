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
						("01", "涂山清芷 · 契约模式", "Gal 对话引导选择「故事模式（独立卡盒与卡池）」或「自由模式（全要素直通）」", CyberTokens.LimeBright),
						("02", "涂山若桃 · 旅者建档", "自由命名、默认男/女（支持四性别）、内置 12 套玩家立绘与 Mod/自定义导入", CyberTokens.CyanBright),
						("03", "涂山绯樱 · 初遇与危机选卡", "签署 2 亿 DP 遗产契约（经营可选），进入初遇 CG 并在危机中三选一多变形态原创本家", CyberTokens.Gold),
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
		s.NewGameStarterDeckScroll.ResetScroll();
		s.NewGameTargetSlot = 1;
		s.NavigateTo(LobbyScreen.WorldNewGame);
	}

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
		bool compact = vpH < 640f || vpW < 1040f;

		string hostSpriteKey = s.NewGameStep switch
		{
			0 => "npc:tushan_qingzhi",
			1 => "npc:tushan_ruotao",
			_ => "npc:tushan_feiying",
		};
		string speakerName = s.NewGameStep switch
		{
			0 => "涂山清芷",
			1 => "涂山若桃",
			_ => "涂山绯樱",
		};
		string speakerRole = s.NewGameStep switch
		{
			0 => "契约掌柜 · 账房核销官",
			1 => "公寓掌柜 · 资金与情报总管",
			_ => "催收裁决 · 实战试炼官",
		};
		EgoColor speakerAccent = s.NewGameStep switch
		{
			0 => EgoColor.FromHex("#34D399"),
			1 => EgoColor.FromHex("#FBBF24"),
			_ => EgoColor.FromHex("#FB7185"),
		};

		string cleanName = string.IsNullOrWhiteSpace(s.NewGamePlayerName) ? EraGenderRules.DefaultPlayerName : s.NewGamePlayerName.Trim();
		string galDialogueLine = s.NewGameStep switch
		{
			0 when s.NewGameMode == EraWorldGameMode.Story =>
				"“核对一下建档意向。选择「故事模式」的话，你的卡盒与持有卡池将完全独立于大厅，靠开包、赏金与委托一步步变强——而且店面经营完全可选，按你喜欢的方式推进 2 亿 DP 债务就好。”",
			0 =>
				"“想直接走「自由模式」沙盒？没问题，账房这边会直接为你开放全部卡灵、全卡库构筑与 1200 DP 初始周转金，随时畅玩全剧情与 Mod 剧本。”",
			1 =>
				$"“轮到我登记旅者档案啦～目前记下的是「{cleanName}（{s.NewGamePlayerGender.ToDisplayName()}）」！右侧还能挑你喜欢的内置立绘、Mod 立绘或者导入本地图片，涂山公寓 204 室的门禁卡马上就印你的头像哦！”",
			_ when s.NewGameMode == EraWorldGameMode.Story =>
				$"“哼，红帽新人「{cleanName}」，看你这副穷酸样倒还挺有胆色！签下这份契约踏入星辉城后，别忘了立刻接住开局危机——你手里的「空白契约卡」会在现场三选一具现一套完整的多变形态原创本家卡组！”",
			_ =>
				$"“自由模式契约准备完毕，「{cleanName}」！想现在先挑一套预设卡组，还是进去后再在开局危机里三选一适配都可以——签完字咱们星辉大厅见！”",
		};

		using (ui.Div("world_newgame_root")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(72)
			.Bg(EgoColor.FromHex("#0A1224"))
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
						.Tint(EgoColor.FromFloats(0.74f, 0.78f, 0.86f, 1f));
				}
			}
			else
			{
				CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "ng_bg");
			}

			// Soft top & atmospheric scrim so standing sprites & frosted panels pop crisply
			using (ui.Div("ng_gal_atm")
				.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(vpW, vpH)
				.Bg(EgoColor.FromRgba(8, 14, 28, 86)).Grad(ui, EgoColor.FromRgba(6, 10, 22, 142), 135f)) { }

			// 1. Standing Full-Height Transparent Tushan Sister Sprite on Left Stage!
			float dlgH = compact ? 142f : 170f;
			float topBarH = compact ? 40f : 46f;
			float stageLeftW = Math.Clamp(vpW * (compact ? 0.30f : 0.33f), 220f, 440f);
			var (npcTex, npcAsp) = cb.ResolveStaticArt is not null ? cb.ResolveStaticArt(hostSpriteKey) : (0UL, 0.684f);
			if (npcTex != 0UL)
			{
				float safeNpcAsp = npcAsp > 0.2f ? Math.Clamp(npcAsp, 0.50f, 0.90f) : 0.684f;
				float spriteH = MathF.Min(vpH - topBarH - 8f, compact ? 540f : 760f);
				float spriteW = MathF.Round(spriteH * safeNpcAsp);
				float maxSw = stageLeftW + 70f;
				if (spriteW > maxSw)
				{
					spriteW = maxSw;
					spriteH = MathF.Round(spriteW / safeNpcAsp);
				}
				float sx = MathF.Max(padL - 28f, padL + (stageLeftW - spriteW) * 0.42f);
				float sy = MathF.Max(topBarH + padT - 4f, vpH - spriteH + (compact ? 24f : 36f));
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
					if (CyberPrimitives.ChamferSlashButton(ui, "ng_gal_back", "← 返回", 88f, topBarH - 8f, primary: false, fontSize: 12.6f))
						s.NavigateBack();

					using (ui.Row("ng_gal_badge").Pad(6f, 14f).Gap(8f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(10, 18, 34, 214)).Border(1.1f, speakerAccent.WithAlpha(0.65f)).Chamfer(10f, 4f, 10f, 4f))
					{
						CyberIcons.Render(ui, "ng_gal_bic", CyberIcon.Sparkles, 14f, speakerAccent);
						ui.Label("ng_gal_bt", "自我异界箱庭 · 涂山契约建档").Bold().FontSize(12.8f).Color(EgoColor.White);
					}
				}

				string[] beatLabels = ["① 契约模式", "② 旅者建档", "③ 签署启程"];
				using (ui.Row("ng_gal_beats").Gap(8f).Align(EgoAlign.Center))
				{
					for (int i = 0; i < beatLabels.Length; i++)
					{
						bool active = s.NewGameStep == i;
						bool done = i < s.NewGameStep;
						EgoColor bCol = active ? speakerAccent : (done ? CyberTokens.CyanBright : EgoColor.FromRgba(200, 214, 236, 150));
						using var pill = ui.Row($"ng_gb_{i}").Pad(6f, 13f).Align(EgoAlign.Center)
							.Bg(active ? EgoColor.FromRgba(14, 28, 52, 238) : EgoColor.FromRgba(10, 18, 34, 196))
							.Border(active ? 1.6f : 1.0f, active ? bCol : bCol.WithAlpha(0.45f))
							.Chamfer(10f, 0f, 10f, 0f)
							.Interactive();
						ui.Label($"ng_gbl_{i}", done ? $"✓ {beatLabels[i]}" : beatLabels[i]).Bold()
							.FontSize(compact ? 11.4f : 12.2f).Color(active ? bCol : (done ? CyberTokens.CyanBright : EgoColor.FromHex("#DCE8FA")));
						if (pill.Clicked())
							s.NewGameStep = i;
					}
				}
			}

			// 3. Right Interactive Gal Choice / Registration Card Zone (Cleanly Clear of Left Portrait & Bottom Dialogue!)
			float panelX = padL + stageLeftW + (compact ? 10f : 22f);
			float panelW = MathF.Max(420f, vpW - panelX - padR - 4f);
			float panelTop = padT + topBarH + (compact ? 8f : 14f);
			float panelMaxH = MathF.Max(260f, vpH - dlgH - panelTop - (compact ? 14f : 24f));

			using (ui.Column("ng_gal_panel")
				.Position(EgoPosition.Absolute).Inset(panelTop, panelX).Size(panelW, panelMaxH)
				.Pad(compact ? 12f : 18f).Gap(compact ? 8f : 12f)
				.Bg(EgoColor.FromRgba(10, 18, 34, 216)).Grad(ui, EgoColor.FromRgba(8, 14, 28, 228), 145f)
				.Border(1.4f, speakerAccent.WithAlpha(0.62f))
				.Chamfer(18f, 6f, 18f, 6f)
				.Shadow(0f, 10f, 28f, EgoColor.FromRgba(2, 6, 16, 138))
				.ZIndex(14))
			{
				CyberPrimitives.TechCornerBrackets(ui, "ng_gp_br", panelW, panelMaxH, speakerAccent);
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
				.Bg(EgoColor.FromRgba(6, 10, 22, 0)).Grad(ui, EgoColor.FromRgba(6, 10, 22, 192), 90f)
				.ZIndex(20)) { }
			using (ui.Div("ng_gal_scrim")
				.Position(EgoPosition.Absolute).Inset(scrimTopY, 0f).Size(vpW, dlgH + 2f)
				.Bg(EgoColor.FromRgba(6, 10, 22, 192)).Grad(ui, EgoColor.FromRgba(4, 8, 18, 246), 90f)
				.ZIndex(20)) { }

			float colW = MathF.Min(1160f, vpW - padL - padR - 24f);
			float colX = (vpW - colW) * 0.5f;
			using (ui.Column("ng_gal_dlg_col")
				.Position(EgoPosition.Absolute).Inset(scrimTopY + (compact ? 8f : 14f), colX).Size(colW, dlgH - (compact ? 14f : 22f))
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
								if (CyberPrimitives.ChamferSlashButton(ui, "ng_prev", "← 上一步", 104f, compact ? 32f : 36f, primary: false, fontSize: 12.6f))
									s.NewGameStep--;
							}
							if (s.NewGameStep < 2)
							{
								if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_next", "继续建档  ▸", compact ? 132f : 156f, compact ? 34f : 38f, compact ? 13.5f : 14.5f))
									s.NewGameStep++;
							}
							else
							{
								if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng_launch", "✦ 签下契约正式启程 ▸", compact ? 198f : 236f, compact ? 36f : 40f, compact ? 13.8f : 15.0f))
									LaunchNewGameFromWizard(s, in cb);
							}
						}
					}

					// Signature 1px Gal Hairline Divider
					using (ui.Div("ng_gal_rule").Size(colW, 1.2f).Bg(EgoColor.FromRgba(255, 255, 255, 86))) { }

					ui.Label("ng_gal_body", galDialogueLine).Width(colW - 12f)
						.FontSize(compact ? 13.4f : 15.8f).Color(EgoColor.FromHex("#F4F8FF"));
				}

				using (ui.Row("ng_gal_foot").Width(colW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng_gal_f1", $"新角色：{cleanName} [{s.NewGamePlayerGender.ToDisplayName()}]  ·  {(s.NewGameMode == EraWorldGameMode.Story ? "故事模式（独立卡盒/卡池 · 经营可选）" : "自由模式（全要素直通）")}")
						.FontSize(11.2f).Color(EgoColor.FromHex("#94B2D8")).Ellipsis(1);
					ui.Label("ng_gal_f2", "无限角色存档 · 无限手动槽 · 自动存档每 10 分钟（最多 10 份）")
						.FontSize(10.8f).Color(EgoColor.FromHex("#7D99BE"));
				}
			}
		}
	}

	private static void RenderGalStep0ModeChoices(EgoUi ui, MainLobbyState s, float contentW, float contentH, bool compact)
	{
		ui.Label("ng0_h", "请选择你的箱庭契约模式").Bold().FontSize(compact ? 16.5f : 19.0f).Color(EgoColor.FromHex("#FDE68A"));
		ui.Label("ng0_s", "开局将由涂山三姐妹以 Gal 剧场引导建档并触发「初遇 CG」与「危机选卡」，卡店经营完全可选。")
			.Width(contentW).FontSize(12.0f).Color(EgoColor.FromHex("#B8CCE6"));

		float previewBandH = compact ? 48f : 56f;
		float cardH = MathF.Min(144f, MathF.Max(102f, (contentH - previewBandH - 76f) * 0.5f));

		bool storySel = s.NewGameMode == EraWorldGameMode.Story;
		using (var c0 = ui.Column("ng0_story").Size(contentW, cardH).Pad(compact ? 12f : 15f).Gap(6f)
			.Bg(storySel ? EgoColor.FromRgba(26, 72, 62, 212) : EgoColor.FromRgba(16, 26, 46, 206))
			.Border(storySel ? 2.0f : 1.1f, storySel ? CyberTokens.LimeBright : EgoColor.FromRgba(148, 180, 224, 96))
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_s_hdr").Width(contentW - (compact ? 24f : 30f)).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_s_t", storySel ? "★ 【故事模式】独立卡盒 · 沉浸式还债成长" : "【故事模式】独立卡盒 · 沉浸式还债成长").Bold().FontSize(compact ? 14.5f : 16.0f)
					.Color(storySel ? CyberTokens.LimeBright : EgoColor.White);
				RenderTagBadge(ui, "ng0_s_b", "推荐体验", CyberTokens.LimeBright);
			}
			ui.Label("ng0_s_d", "• 拥有完全独立的卡组编辑器与角色持有卡池，绝不与大厅自由卡组串档。\n• 进入世界后立即开启涂山三姐妹初遇 CG 与开局危机，三选一适配原创多变形态本家卡组！")
				.Width(contentW - (compact ? 24f : 30f)).FontSize(11.8f).Color(EgoColor.FromHex("#D6E4F7"));
			if (c0.Clicked()) s.NewGameMode = EraWorldGameMode.Story;
		}

		bool freeSel = s.NewGameMode == EraWorldGameMode.Free;
		using (var c1 = ui.Column("ng0_free").Size(contentW, cardH).Pad(compact ? 12f : 15f).Gap(6f)
			.Bg(freeSel ? EgoColor.FromRgba(18, 60, 88, 212) : EgoColor.FromRgba(16, 26, 46, 206))
			.Border(freeSel ? 2.0f : 1.1f, freeSel ? CyberTokens.CyanBright : EgoColor.FromRgba(148, 180, 224, 96))
			.Chamfer(14f, 6f, 14f, 6f).Interactive())
		{
			using (ui.Row("ng0_f_hdr").Width(contentW - (compact ? 24f : 30f)).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("ng0_f_t", freeSel ? "★ 【自由模式】全卡库沙盒 · 全要素直通" : "【自由模式】全卡库沙盒 · 全要素直通").Bold().FontSize(compact ? 14.5f : 16.0f)
					.Color(freeSel ? CyberTokens.CyanBright : EgoColor.White);
				RenderTagBadge(ui, "ng0_f_b", "沙盒畅玩", CyberTokens.CyanBright);
			}
			ui.Label("ng0_f_d", "• 开局直接唤醒全部卡灵、初始 1200+ DP 与 50 店铺口碑，卡组编辑器开放全卡库与 BYOD 外部牌组。\n• 适合立即体验全城剧情、自由星域拼图、Mod 角色互动与全套立绘换装。")
				.Width(contentW - (compact ? 24f : 30f)).FontSize(11.8f).Color(EgoColor.FromHex("#D6E4F7"));
			if (c1.Clicked()) s.NewGameMode = EraWorldGameMode.Free;
		}

		// Preview strip of the 3 Multi-Form Original Archetypes waiting in the Opening Crisis!
		using (ui.Row("ng0_triad_bar").Size(contentW, previewBandH).Pad(8f, 12f).Gap(10f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
			.Bg(EgoColor.FromRgba(8, 16, 30, 198)).Border(1.0f, CyberTokens.Gold.WithAlpha(0.45f)).Chamfer(10f, 4f, 10f, 4f))
		{
			ui.Label("ng0_tr_lbl", "✦ 开局危机三选一原创本家").Bold().FontSize(11.8f).Color(CyberTokens.Gold);
			using (ui.Row("ng0_tr_tags").Gap(8f).Align(EgoAlign.Center))
			{
				RenderTagBadge(ui, "ng0_tr1", "特摄机甲 · 星钢机神", EgoColor.FromHex("#38BDF8"));
				RenderTagBadge(ui, "ng0_tr2", "魔法少女 · 星咏契约", EgoColor.FromHex("#F472B6"));
				RenderTagBadge(ui, "ng0_tr3", "时空龙族 · 宙隙时龙", EgoColor.FromHex("#F59E0B"));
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
				.Bg(EgoColor.FromRgba(14, 24, 44, 212)).Border(1.1f, CyberTokens.CyanHairline).Chamfer(10f, 4f, 10f, 4f))
			{
				float sw = nameColW - 20f;
				using (ui.Row("ng1_nm_h").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_nm_lbl", "决斗者代号").Bold().FontSize(12.2f).Color(EgoColor.White);
					using (ui.Row("ng1_nm_pre").Gap(4f))
					{
						string[] quickNames = ["决斗者", "红帽旅人"];
						for (int i = 0; i < quickNames.Length; i++)
						{
							string qn = quickNames[i];
							using var qb = ui.Row($"ng1_qn_{i}").Pad(2f, 7f).Bg(EgoColor.FromRgba(24, 40, 70, 210))
								.Border(1f, CyberTokens.CyanHairline).Radius(5f).Interactive();
							ui.Label($"ng1_qnl_{i}", qn).FontSize(10.2f).Color(CyberTokens.CyanBright);
							if (qb.Clicked()) s.NewGamePlayerName = qn;
						}
					}
				}
				var nameSlot = ui.Div("ng1_nm_slot").Width(sw).Height(32f);
				s.NewGameNameInputRect = ui.GetLastRect(nameSlot.Id);
				nameSlot.Dispose();
			}

			using (ui.Column("ng1_sec_g").Width(genColW).Pad(8f, 10f).Gap(5f)
				.Bg(EgoColor.FromRgba(14, 24, 44, 212)).Border(1.1f, CyberTokens.CyanHairline).Chamfer(10f, 4f, 10f, 4f))
			{
				float sw = genColW - 20f;
				using (ui.Row("ng1_g_hdr").Width(sw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng1_g_lbl", "主角性别（默认男 / 女）").Bold().FontSize(12.2f).Color(EgoColor.White);
					using var moreBtn = ui.Row("ng1_g_more").Pad(2f, 7f).Bg(EgoColor.FromRgba(24, 40, 70, 210))
						.Border(1f, s.NewGameShowMoreGenders ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(5f).Interactive();
					ui.Label("ng1_g_ml", s.NewGameShowMoreGenders ? "收起 ▴" : "四性别 ▾").FontSize(10.0f).Color(EgoColor.FromHex("#B8CCE6"));
					if (moreBtn.Clicked()) s.NewGameShowMoreGenders = !s.NewGameShowMoreGenders;
				}

				(EraGender Gender, string Label)[] visibleGenders = s.NewGameShowMoreGenders
					? [(EraGender.Male, "男性"), (EraGender.Female, "女性"), (EraGender.Futanari, "扶她"), (EraGender.Genderless, "无性别")]
					: [(EraGender.Male, "男性 · Male"), (EraGender.Female, "女性 · Female")];
				float gGap = 6f;
				float gw = MathF.Floor((sw - gGap * (visibleGenders.Length - 1)) / visibleGenders.Length);

				using (ui.Row("ng1_g_row").Width(sw).Gap(gGap))
				{
					for (int i = 0; i < visibleGenders.Length; i++)
					{
						var (g, lbl) = visibleGenders[i];
						bool sel = s.NewGamePlayerGender == g;
						using var gb = ui.Row($"ng1_g_{i}").Size(gw, 32f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(sel ? EgoColor.FromRgba(26, 76, 66, 226) : EgoColor.FromRgba(20, 32, 56, 210))
							.Border(sel ? 1.8f : 1.0f, sel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
							.Chamfer(8f, 4f, 8f, 4f).Interactive();
						ui.Label($"ng1_gl_{i}", sel ? $"★ {lbl}" : lbl).Bold()
							.FontSize(s.NewGameShowMoreGenders ? 11.2f : 12.2f)
							.Color(sel ? CyberTokens.LimeBright : EgoColor.White);
						if (gb.Clicked())
						{
							s.NewGamePlayerGender = g;
							string targetFilter = g is EraGender.Female or EraGender.Futanari ? "female" : "male";
							s.NewGamePortraitFilter = targetFilter;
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
		float botTogglesH = compact ? 34f : 38f;
		float midH = MathF.Max(148f, contentH - 76f - botTogglesH - (compact ? 16f : 24f));
		float previewColW = compact ? 112f : 142f;
		float galleryColW = MathF.Max(220f, contentW - previewColW - 10f);

		using (ui.Row("ng1_mid").Size(contentW, midH).Gap(10f))
		{
			// Protagonist Live Portrait Showcase
			using (ui.Column("ng1_prev_box").Size(previewColW, midH).Pad(6f).Gap(4f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(EgoColor.FromRgba(8, 14, 28, 224)).Border(1.3f, CyberTokens.Gold.WithAlpha(0.70f)).Chamfer(12f, 4f, 12f, 4f))
			{
				ui.Label("ng1_prev_t", "✦ 主角立绘预览").Bold().FontSize(10.6f).Color(CyberTokens.Gold);
				float pImgW = previewColW - 14f;
				float pImgH = MathF.Max(80f, midH - 44f);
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
				ui.Label("ng1_prev_nm", $"{cleanNm} · {s.NewGamePlayerGender.ToDisplayName()}").Bold().FontSize(10.4f).Color(EgoColor.White).Ellipsis(1);
			}

			// Portrait Picker Gallery
			using (ui.Column("ng1_pt_box").Size(galleryColW, midH).Pad(8f, 10f).Gap(6f)
				.Bg(EgoColor.FromRgba(14, 24, 44, 212)).Border(1.2f, CyberTokens.CyanHairline).Chamfer(12f, 4f, 12f, 4f))
			{
				float gw = galleryColW - 20f;
				using (ui.Row("ng1_pt_hdr").Width(gw).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(4f))
				{
					using (ui.Row("ng1_pt_tabs").Gap(5f).Align(EgoAlign.Center))
					{
						(string Key, string Lbl)[] filters = [("male", "男"), ("female", "女"), ("all", "全部"), ("custom", "自定义/Mod")];
						for (int i = 0; i < filters.Length; i++)
						{
							var (fk, fl) = filters[i];
							bool act = string.Equals(s.NewGamePortraitFilter, fk, StringComparison.OrdinalIgnoreCase);
							using var fb = ui.Row($"ng1_pf_{i}").Pad(3f, 9f).Align(EgoAlign.Center)
								.Bg(act ? EgoColor.FromRgba(26, 76, 66, 226) : EgoColor.FromRgba(20, 32, 56, 210))
								.Border(act ? 1.4f : 1f, act ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim).Radius(6f).Interactive();
							ui.Label($"ng1_pfl_{i}", fl).Bold().FontSize(10.8f).Color(act ? CyberTokens.CyanBright : EgoColor.FromHex("#C5D6EE"));
							if (fb.Clicked())
							{
								s.NewGamePortraitFilter = fk;
								s.NewGamePortraitScroll.ResetScroll();
							}
						}
					}

					if (CyberPrimitives.ChamferSlashButton(ui, "ng1_pt_imp", "导入立绘", 96f, 26f, primary: false, fontSize: 10.8f, icon: CyberIcon.Plus))
					{
						string gTag = s.NewGamePlayerGender == EraGender.Female ? "female" : "male";
						cb.ImportCustomPlayerPortrait?.Invoke(gTag);
					}
				}

				IReadOnlyList<PlayerPortraitOption> portraits = cb.ListPlayerPortraits is not null
					? cb.ListPlayerPortraits(s.NewGamePortraitFilter)
					: PlayerPortraitCatalog.BuiltInPortraits.Where(p => p.MatchesGenderFilter(s.NewGamePortraitFilter)).ToList();

				float scrollH = MathF.Max(92f, midH - 46f);
				var cbCopy = cb;
				EgoClampedScroll.Render(ui, host, "ng1_pt_scr", s.NewGamePortraitScroll, gw, scrollH, (u, cw) =>
				{
					if (portraits.Count == 0)
					{
						using (u.Column("ng1_pt_empty").Size(cw, scrollH - 8f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(4f))
						{
							u.Label("ng1_pe_t", "当前分类暂无自定义或 Mod 立绘").Bold().FontSize(12.2f).Color(EgoColor.White);
							u.Label("ng1_pe_s", "点击右上角「导入立绘」或放入 mods/<id>/assets/portraits/player/ 自动识别。")
								.FontSize(10.6f).Color(EgoColor.FromHex("#9AB4D6"));
						}
						return;
					}

					int cols = cw >= 480f ? 4 : 3;
					const float cardGap = 6f;
					float cardW = MathF.Floor((cw - cardGap * (cols - 1) - 4f) / cols);
					float cardH = Math.Clamp(MathF.Floor(cardW * 1.12f), 96f, 134f);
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
										.Bg(isSel ? EgoColor.FromRgba(26, 76, 66, 220) : EgoColor.FromRgba(18, 28, 50, 206))
										.Border(isSel ? 1.8f : 1.0f, isSel ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
										.Chamfer(8f, 4f, 8f, 4f).Interactive();

									float imgBoxW = cardW - 8f;
									float imgBoxH = cardH - 28f;
									using (u.Row($"ng1_pti_{idx}").Size(imgBoxW, imgBoxH).Justify(EgoJustify.Center).Align(EgoAlign.Center)
										.Bg(EgoColor.FromRgba(8, 12, 24, 210)).Radius(5f).Overflow(EgoOverflow.Hidden))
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

									string badgePrefix = opt.SourceKind switch { "custom" => "[自] ", "mod" => "[Mod] ", _ => "" };
									u.Label($"ng1_ptl_{idx}", isSel ? $"★ {badgePrefix}{opt.Label}" : $"{badgePrefix}{opt.Label}")
										.Bold().FontSize(10.0f).Color(isSel ? CyberTokens.LimeBright : EgoColor.White).Ellipsis(1);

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
				.Bg(s.NewGameAutoGenericKojo ? EgoColor.FromRgba(20, 62, 80, 210) : EgoColor.FromRgba(14, 24, 44, 200))
				.Border(1.1f, s.NewGameAutoGenericKojo ? CyberTokens.CyanBright : CyberTokens.SilverBorderDim)
				.Chamfer(8f, 4f, 8f, 4f).Interactive())
			{
				ui.Label("ng1_kj_t", s.NewGameAutoGenericKojo ? "✓ 通用口上自动补全：开" : "○ 通用口上自动补全：关").Bold().FontSize(11.4f).Color(CyberTokens.CyanBright);
				if (t1.Clicked()) s.NewGameAutoGenericKojo = !s.NewGameAutoGenericKojo;
			}

			using (var t2 = ui.Row("ng1_safe").Size(tw, botTogglesH).Pad(5f, 10f).Align(EgoAlign.Center).Justify(EgoJustify.SpaceBetween)
				.Bg(s.NewGameSafeStreamMode ? EgoColor.FromRgba(20, 66, 56, 210) : EgoColor.FromRgba(14, 24, 44, 200))
				.Border(1.1f, s.NewGameSafeStreamMode ? CyberTokens.Mint : CyberTokens.SilverBorderDim)
				.Chamfer(8f, 4f, 8f, 4f).Interactive())
			{
				ui.Label("ng1_sf_t", s.NewGameSafeStreamMode ? "✓ 安心模式（日常/换装差分）：开" : "○ 安心模式：全外部服装").Bold().FontSize(11.4f).Color(CyberTokens.Mint);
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
			ui.Label("ng2_h", "✦ 涂山遗产与特异点注册契约").Bold().FontSize(compact ? 16.0f : 18.5f).Color(CyberTokens.Gold);
			RenderTagBadge(ui, "ng2_char_no", $"新建第 {existingCharCount + 1} 个独立角色存档", CyberTokens.LimeBright);
		}

		// Compact Protagonist Contract Summary Card
		using (ui.Row("ng2_id_card").Width(contentW).Pad(10f, 12f).Gap(12f).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(14, 24, 44, 224)).Border(1.3f, CyberTokens.Gold.WithAlpha(0.68f)).Chamfer(12f, 4f, 12f, 4f))
		{
			RenderPortraitThumb(ui, "ng2_pt", 54f, 76f, s.NewGamePlayerPortraitId, s.NewGamePlayerGender, CyberTokens.Gold, in cb);
			using (ui.Column("ng2_id_inf").Grow(1f).MinWidth(0f).Gap(4f))
			{
				using (ui.Row("ng2_id_r1").Width(contentW - 92f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("ng2_id_nm", $"{cleanName}  [{s.NewGamePlayerGender.ToDisplayName()}]").Bold().FontSize(15.5f).Color(EgoColor.White);
					RenderTagBadge(ui, "ng2_id_md", s.NewGameMode == EraWorldGameMode.Story ? "故事模式 · 独立卡盒" : "自由模式 · 全卡库",
						s.NewGameMode == EraWorldGameMode.Story ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				}
				ui.Label("ng2_id_s1", "承接资产：星辉街角遗产卡店 + 涂山公寓 204 室 ｜ 初始债务：200,000,000 DP（经营可选 · 月度催债可滚息/三姐妹抵息）")
					.Width(contentW - 92f).FontSize(11.2f).Color(EgoColor.FromHex("#D6E4F7"));
				ui.Label("ng2_id_s2", "存档结构：无限角色目录 → 无限手动存档位 + 自动存档每 10 分钟轮转（最多 10 份，绝不覆盖旧角色）")
					.Width(contentW - 92f).FontSize(10.8f).Color(EgoColor.FromHex("#9AB4D6"));
			}
		}

		// Story Mode: NO redundant pre-deck selection — cleanly preview the Opening Crisis 3-Archetype Selection!
		// Free Mode: Optional compact preset deck selector for instant sandbox play!
		if (s.NewGameMode == EraWorldGameMode.Story)
		{
			(string Title, string Tag, string Desc, EgoColor Col)[] crisisDecks =
			[
				("星钢机神 · 特摄多变形态", "突击/重炮/疾风 + 合体巨神", "武装形态自由切换、场地/手牌/卡组调动素体 Ego 觉醒，含黑钢过载同源王牌。", EgoColor.FromHex("#38BDF8")),
				("星咏契约 · 魔法少女本家", "晨光/绯月/苍穹 + 魔力连锁", "灵动三形态契约切换与抽滤连锁变招，附带高危蚀月异变同源清场终端。", EgoColor.FromHex("#F472B6")),
				("宙隙时龙 · 时空龙族本家", "过去/现世/未来 + 法则干涉", "三相位时序跃迁与高爆发龙族突破，内含敌我同源零时悖论黑暗龙王。", EgoColor.FromHex("#F59E0B")),
			];

			using (ui.Column("ng2_crisis_box").Width(contentW).Pad(10f, 12f).Gap(7f)
				.Bg(EgoColor.FromRgba(10, 18, 34, 214)).Border(1.2f, CyberTokens.CyanHairline).Chamfer(12f, 4f, 12f, 4f))
			{
				ui.Label("ng2_cr_h", "✦ 初始卡组将在「开局初遇 CG → 危机事件」中由空白契约卡现场三选一适配：").Bold().FontSize(12.2f).Color(CyberTokens.CyanBright);
				float cw = MathF.Floor((contentW - 40f) / 3f);
				using (ui.Row("ng2_cr_row").Width(contentW - 24f).Gap(8f))
				{
					for (int i = 0; i < crisisDecks.Length; i++)
					{
						var d = crisisDecks[i];
						using (ui.Column($"ng2_crd_{i}").Width(cw).Pad(8f, 10f).Gap(4f)
							.Bg(EgoColor.FromRgba(16, 26, 48, 216)).Border(1.1f, d.Col.WithAlpha(0.65f)).Chamfer(9f, 4f, 9f, 4f))
						{
							ui.Label($"ng2_crt_{i}", d.Title).Bold().FontSize(11.8f).Color(d.Col).Ellipsis(1);
							ui.Label($"ng2_crg_{i}", d.Tag).FontSize(10.0f).Color(EgoColor.White).Ellipsis(1);
							if (!compact)
								ui.Label($"ng2_crb_{i}", d.Desc).Width(cw - 20f).FontSize(10.2f).Color(EgoColor.FromHex("#B5CAE6"));
						}
					}
				}
			}
		}
		else
		{
			ui.Label("ng2_free_h", "自由模式可选初始预设卡组（进入世界后仍可随时在危机事件或编辑器切换）：")
				.Bold().FontSize(11.8f).Color(CyberTokens.CyanBright);
			IReadOnlyList<WorldStarterDeckPreset> presets = WorldSaveSlotService.StarterDeckPresets;
			float scrollH = MathF.Max(92f, contentH - 220f);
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
									.Bg(sel ? EgoColor.FromRgba(24, 72, 62, 220) : EgoColor.FromRgba(16, 26, 48, 210))
									.Border(sel ? 1.8f : 1.0f, sel ? ac : CyberTokens.SilverBorderDim)
									.Chamfer(9f, 4f, 9f, 4f).Interactive();
								u.Label($"ng2_ct_{idx}", sel ? $"★ {p.Title}" : p.Title).Bold().FontSize(11.6f).Color(sel ? ac : EgoColor.White).Ellipsis(1);
								u.Label($"ng2_cd_{idx}", p.ShortTag).FontSize(10.0f).Color(EgoColor.FromHex("#B5CAE6")).Ellipsis(1);
								if (box.Clicked()) s.NewGameStarterDeckId = p.Id;
							}
						}
					}
				}
			}, wheelStepPx: 44f, allowScroll: !s.HasAnyModalOverlay);
		}

		// Big Gal Hero Choice Button inside the contract panel!
		if (CyberLobbyWidgets.LimeHeroCtaButton(ui, "ng2_gal_sign_cta", "✦  签下涂山契约，正式踏入自我异界箱庭  ▸", contentW, compact ? 42f : 48f, compact ? 14.5f : 16.0f))
			LaunchNewGameFromWizard(s, in cb);
	}

	private static void LaunchNewGameFromWizard(MainLobbyState s, in MainLobbyViews.Callbacks cb)
	{
		DuelHudState.DeckItem? curDeck = MainLobbyViews.GetSelectedPlayerDeck(s);
		string effectiveDeckId = s.NewGameMode == EraWorldGameMode.Story
			? "builtin:astral_mecha"
			: s.NewGameStarterDeckId;
		WorldStarterDeckPreset? preset = WorldSaveSlotService.StarterDeckPresets
			.FirstOrDefault(p => string.Equals(p.Id, effectiveDeckId, StringComparison.OrdinalIgnoreCase));
		string deckDisplay = string.Equals(effectiveDeckId, "custom", StringComparison.OrdinalIgnoreCase)
			? (curDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(curDeck.Name) : "当前主战卡组")
			: (preset?.Title ?? "星钢机神 · 特摄多变形态");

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
