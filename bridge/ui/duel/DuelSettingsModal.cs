using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 全屏双栏设置。左栏为分类与快捷操作，右栏使用 <see cref="EgoClampedScroll"/> 隔离滚动输入。
/// - 选卡组弹出与卡组编辑器「我的牌组」完全同源的 4–5 列 3D 卡盒 + 3 卡扇形封面可视化选择墙（<see cref="CyberDeckBoxCard"/> + <see cref="EgoVirtualGrid"/>）
/// - 其余选项弹出居中满高单选列表（<see cref="CyberPrimitives.RenderRadioSheetModal"/>）
/// </summary>
public static class DuelSettingsModal
{
	private static readonly string[] CategoryTabs = ["常规与画面", "决斗规则", "卡组与头像", "素材与系统", "关于与许可"];

	private static readonly CyberPrimitives.RadioOption[] GenderOptions =
	[
		new("male", "男性"),
		new("female", "女性"),
		new("futanari", "扶她"),
		new("genderless", "无性别"),
	];

	private static readonly CyberPrimitives.RadioOption[] DuelModeOptions =
	[
		new("single_1v1", "1v1 单局决斗", "标准 8000 LP · 经典单局对战"),
		new("match_bo3", "Match Bo3 (三局两胜换备)", "每局结束自动进入副卡组换备界面"),
		new("tag_2v2", "2v2 搭档双打", "共享 16000 LP 与场面 · 与 AI 搭档联手作战"),
	];

	private static readonly CyberPrimitives.RadioOption[] EngineOptions =
	[
		new("native", "OCGCore (原生 C++ · 推荐)", "完整兼容全部传统 OCG Lua 卡脚（含接触融合、规则特召、战伤自肃、手动选格与超量素材同步）"),
		new("ego_ocg", "EgoOCG [实验性] (纯 C# · 开发者测试)", "实验性功能（仅开发者模式可见；开发中，部分复杂 OCG Lua 规则、手动选格与超量素材事件仍在持续补全）"),
	];

	private static readonly CyberPrimitives.RadioOption[] TurnTimerOptions =
	[
		new("0", "无限 (默认)", "不限思考时间，适合练习展开与阅读卡文"),
		new("180", "180 秒", "快节奏竞技时限"),
		new("240", "240 秒", "标准线上对战时限"),
		new("300", "300 秒", "宽松思考时限"),
		new("480", "480 秒", "长盘构筑研究时限"),
	];

	private static readonly CyberPrimitives.RadioOption[] FpsOptions =
	[
		new("30", "30 FPS (低温省电)", "适合移动端或低功耗笔记本"),
		new("60", "60 FPS (流畅推荐)", "兼顾 3D 决斗盘流畅度与温控"),
		new("0", "不限帧率 (高刷)", "桌面端高刷新率显示器全速渲染"),
	];

	private static readonly CyberPrimitives.RadioOption[] FontScaleOptions =
	[
		new("1.00", "紧凑 100%", "高信息密度，适合大屏近距阅读"),
		new("0.00", "舒适推荐 (平台自适应)", "按分辨率自动匹配最佳字号"),
		new("1.42", "大号 142%", "高可读性大字模式"),
		new("1.58", "超大 158%", "掌机 / 移动端超清阅读模式"),
		new("1.80", "特大 180%", "客厅电视 / 远距高对比阅读模式"),
		new("2.00", "无障碍最大 200%", "符合 XAG 101 无障碍 200% 文本放大标准"),
	];

	private static readonly CyberPrimitives.RadioOption[] CutinOptions =
	[
		new("ace", "仅王牌怪兽 (推荐)", "召唤额外卡组 / 高攻王牌时播放名牌特写"),
		new("all", "全部怪兽召唤", "每次召唤均呈现完整过场演出"),
		new("off", "关闭特写 (极速模式)", "跳过召唤名牌特写，极速推进回合"),
	];

	public static bool IsDeckPickerKey(string? key) =>
		key is "deck_player" or "deck_partner" or "deck_bot1" or "deck_bot2";

	public static void Render(EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		s.SettingsDeckSearchRect = default;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		bool compact = vpW < 980f;
		float sideW = compact ? 210f : 264f;
		float padL = sa.Left;
		float padR = sa.Right;
		float padT = sa.Top;
		float padB = sa.Bottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		float usableH = MathF.Max(280f, vpH - padT - padB);
		// Center workspace shell on Ultrawide (2560x1080) so there is no 1390px empty void on the right!
		float shellW = MathF.Min(1480f, usableW);
		float shellLeft = padL + (usableW - shellW) * 0.5f;
		float contentW = MathF.Max(260f, shellW - sideW);
		bool hasPickerOpen = !string.IsNullOrEmpty(s.SettingsActivePicker);
		bool isDeckPicker = IsDeckPickerKey(s.SettingsActivePicker);

		// When the fullscreen visual deck picker is open, render ONLY it (zero background clutter or scroll bleed!)
		if (isDeckPicker)
		{
			RenderVisualDeckPickerOverlay(ui, host, s, in cb);
			return;
		}

		var cbLocal = cb;
		bool shortSidebar = usableH < 590f;

		using (ui.Row("settings_fullscreen")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(96)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "set_bg");

			// =================================================================
			// Left Steel Sidebar (scrollable body on 900x412 mobile landscape so bottom CTAs never clip off-screen!)
			// =================================================================
			using (ui.Column("set_sidebar")
				.Position(EgoPosition.Absolute).Inset(padT, shellLeft).Size(sideW, usableH)
				.Pad(shortSidebar ? 10f : 16f, shortSidebar ? 12f : 16f).Gap(shortSidebar ? 6f : 10f)
				.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
				.Border(1f, CyberTokens.CyanHairline))
			{
				using (CyberPrimitives.SectionRibbon(ui, "set_sb_hdr", shortSidebar ? 40f : 46f).Shrink(0f))
				{
					if (CyberPrimitives.CircleBackButton(ui, "set_back", shortSidebar ? 34f : 38f))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
					}
					ui.Label("set_sb_t", ViewText.Get("ui.duel.duel_settings_modal.render.set_sb_t")).Bold().FontSize(shortSidebar ? 16.5f : 19f).Color(EgoColor.White).MinWidth(0f).Ellipsis(1);
				}

				float tabW = sideW - (shortSidebar ? 28f : 32f);
				float tabH = shortSidebar ? 36f : 46f;

				using (ui.Scroll("set_sb_scroll").Grow(1f).Gap(shortSidebar ? 6f : 10f))
				{
					for (int i = 0; i < CategoryTabs.Length; i++)
					{
						if (CyberPrimitives.SidebarCategoryButton(ui, $"set_tab_{i}", CategoryTabs[i], tabW, tabH, active: s.SettingsActiveTab == i))
						{
							s.SettingsActiveTab = i;
							s.SettingsActivePicker = "";
							s.CreditsPanel.CloseOverlayIfOpen();
							s.SettingsRightScroll.ResetScroll();
						}
					}

					if (!shortSidebar)
						ui.Div("set_sb_grow").Grow(1f).Dispose();

					CyberPrimitives.CyanGlowDivider(ui, "set_sb_div", tabW);

					if (!s.SettingsIsWorldOverlayMode && !s.IsWorldDuel)
					{
						string startLbl = s.SettingsTagMode ? ViewText.Get("ui.duel.duel_settings_modal.render.start_lbl") : (s.SettingsMatchMode ? ViewText.Get("ui.duel.duel_settings_modal.render.start_lbl.2") : ViewText.Get("ui.duel.duel_settings_modal.render.start_lbl.3"));
						if (CyberPrimitives.ChamferSlashButton(ui, "set_apply_start", startLbl, tabW, shortSidebar ? 36f : 40f, primary: true, fontSize: 13.2f, icon: CyberIcon.Play))
						{
							if (s.SettingsIsLobbyMode)
							{
								s.SettingsActivePicker = "";
								s.SettingsOpen = false;
								string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : MainLobbyViews.PlayerDeck;
								string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : MainLobbyViews.BotDeck;
								cb.StartDuel(pid, bid, false);
							}
							else
							{
								s.RequestConfirm("restart_duel", ViewText.Get("ui.duel.duel_settings_modal.render.restart_duel"), ViewText.Get("ui.duel.duel_settings_modal.render.restart_duel.2"), ViewText.Get("ui.duel.duel_settings_modal.render.restart_duel.3"), danger: false);
							}
						}
					}

					if (!s.IsWorldDuel && CyberPrimitives.OvalPillButton(ui, "set_open_deck", ViewText.Get("ui.duel.duel_settings_modal.render.set_open_deck"), tabW, shortSidebar ? 32f : 36f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.Layers))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
						cb.EmitHudAction("open_deck_editor");
					}

					if (s.SettingsIsLobbyMode && !s.SettingsIsWorldOverlayMode && CyberPrimitives.OvalPillButton(ui, "set_open_chara", ViewText.Get("ui.duel.duel_settings_modal.render.set_open_chara"), tabW, 34f, borderOverride: CyberTokens.Mint, fontSize: 12.2f, icon: CyberIcon.Pencil))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
						cb.EmitHudAction("open_character_editor");
					}

					string returnLabel = (s.SettingsIsWorldOverlayMode || s.IsWorldDuel)
						? ViewText.Get("ui.duel.duel_settings_modal.render.return_label")
						: (s.SettingsIsLobbyMode ? ViewText.Get("ui.duel.duel_settings_modal.render.return_label.2") : ViewText.Get("ui.duel.duel_settings_modal.render.return_label.3"));
					if (CyberPrimitives.OvalPillButton(ui, "set_open_lobby", returnLabel, tabW, shortSidebar ? 32f : 34f, borderOverride: CyberTokens.CyanRule, fontSize: 12.5f, icon: (s.SettingsIsLobbyMode || s.IsWorldDuel) ? CyberIcon.ArrowLeft : CyberIcon.Home))
					{
						if (s.SettingsIsLobbyMode)
						{
							s.SettingsActivePicker = "";
							s.SettingsOpen = false;
						}
						else if (s.DuelResultRecorded)
						{
							s.SettingsActivePicker = "";
							s.SettingsOpen = false;
							cb.EmitHudAction("open_main_lobby");
						}
						else if (s.IsWorldDuel && s.IsWorldStakesDuel)
						{
							string wTitle = string.IsNullOrWhiteSpace(s.WorldWagerLabel) ? ViewText.Get("ui.duel.duel_settings_modal.render.w_title") : s.WorldWagerLabel;
							string wRisk = string.IsNullOrWhiteSpace(s.WorldForfeitRiskNote) ? ViewText.Get("ui.duel.duel_settings_modal.render.w_risk") : s.WorldForfeitRiskNote;
							s.RequestConfirm("open_main_lobby", ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby"), ViewText.Format("ui.duel.duel_settings_modal.render.open_main_lobby.2", ("w_title", wTitle), ("w_risk", wRisk)), ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.3"), danger: true);
						}
						else if (s.IsWorldDuel)
						{
							s.RequestConfirm("open_main_lobby", ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.4"), ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.5"), ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.6"), danger: false);
						}
						else
						{
							s.RequestConfirm("open_main_lobby", ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.7"), ViewText.Get("ui.duel.duel_settings_modal.render.open_main_lobby.8"), ViewText.Get("ui.duel.duel_settings_modal.render.return_label.3"), danger: true);
						}
					}

					if (s.SettingsIsLobbyMode && !s.SettingsIsWorldOverlayMode)
					{
						if (CyberPrimitives.OvalPillButton(ui, "set_spec", ViewText.Get("ui.duel.duel_settings_modal.render.set_spec"), tabW, 34f, fontSize: 12.5f, icon: CyberIcon.Eye))
						{
							s.SettingsActivePicker = "";
							s.SettingsOpen = false;
							string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : MainLobbyViews.PlayerDeck;
							string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : MainLobbyViews.BotDeck;
							cb.StartDuel(pid, bid, true);
						}
					}
					else if (!s.SettingsIsLobbyMode)
					{
						using (ui.Row("set_sb_bot2").Width(tabW).Gap(6f).Shrink(0f))
						{
							if (!s.IsWorldDuel)
							{
								float halfW = (tabW - 6f) * 0.5f;
								if (CyberPrimitives.OvalPillButton(ui, "set_spec", ViewText.Get("ui.duel.duel_settings_modal.render.set_spec.2"), halfW, 34f, fontSize: 12.2f, icon: CyberIcon.Eye))
								{
									s.RequestConfirm("spectate_duel", ViewText.Get("ui.duel.duel_settings_modal.render.spectate_duel"), ViewText.Get("ui.duel.duel_settings_modal.render.spectate_duel.2"), ViewText.Get("ui.duel.duel_settings_modal.render.spectate_duel.3"), danger: false);
								}
								if (CyberPrimitives.ChamferSlashButton(ui, "set_surr", ViewText.Get("ui.duel.duel_settings_modal.render.set_surr"), halfW, 34f, danger: true, fontSize: 12.2f, icon: CyberIcon.Flag))
								{
									s.RequestConfirm("surrender", ViewText.Get("ui.duel.duel_settings_modal.render.surrender"), ViewText.Get("ui.duel.duel_settings_modal.render.surrender.2"), ViewText.Get("ui.duel.duel_settings_modal.render.surrender.3"), danger: true);
								}
							}
							else if (!s.DuelResultRecorded)
							{
								string surrMsg = s.IsWorldStakesDuel && !string.IsNullOrWhiteSpace(s.WorldForfeitRiskNote)
									? ViewText.Format("ui.duel.duel_settings_modal.render.surr_msg", ("world_forfeit_risk_note", s.WorldForfeitRiskNote))
									: ViewText.Get("ui.duel.duel_settings_modal.render.surr_msg.2");
								if (CyberPrimitives.ChamferSlashButton(ui, "set_surr", ViewText.Get("ui.duel.duel_settings_modal.render.set_surr.2"), tabW, 34f, danger: true, fontSize: 12.2f, icon: CyberIcon.Flag))
								{
									s.RequestConfirm("surrender", ViewText.Get("ui.duel.duel_settings_modal.render.surrender"), surrMsg, ViewText.Get("ui.duel.duel_settings_modal.render.surrender.3"), danger: true);
								}
							}
						}
					}
				}
			}

			// =================================================================
			// Right Scrollable Settings Cards Area (EgoClampedScroll: strictly locked while any picker overlay is open!)
			// =================================================================
			float cardPadH = compact ? 16f : 32f;
			float innerVpW = MathF.Max(220f, contentW - 12f);
			float innerVpH = MathF.Max(200f, usableH - 12f);

			using (ui.Column("set_right_host")
				.Position(EgoPosition.Absolute).Inset(padT + 6f, shellLeft + sideW + 6f).Size(innerVpW, innerVpH))
			{
				EgoClampedScroll.Render(
					ui,
					host,
					"set_right_scroll",
					s.SettingsRightScroll,
					innerVpW,
					innerVpH,
					(u, cw) =>
					{
						float cardW = MathF.Min(900f, MathF.Max(220f, cw - cardPadH * 2f));
						using (u.Column("set_right_inner").Width(cw).Pad(18f, cardPadH).Gap(12f))
						{
							switch (s.SettingsActiveTab)
							{
								case 0:
									RenderGeneralAndAudioTab(u, s, cardW, in cbLocal);
									break;
								case 1:
									RenderDuelRulesTab(u, s, cardW, in cbLocal);
									break;
								case 2:
									RenderDecksAndAvatarsTab(u, s, cardW, in cbLocal);
									break;
								case 3:
									RenderAssetsAndSystemTab(u, s, cardW, in cbLocal);
									break;
								default:
									CyberCreditsPanel.RenderContent(
										u, "set_cred", s.CreditsPanel, cardW,
										showInlineSectionTabs: true,
										onResetParentScroll: () => s.SettingsRightScroll.ResetScroll());
									break;
							}
						}
					},
					wheelStepPx: 54f,
					allowScroll: !hasPickerOpen && !s.CreditsPanel.HasModalOpen);
			}
		}

		// Centered Full-Height Radio Option Sheet (zero scroll bleed-through into background!)
		if (hasPickerOpen)
			RenderActiveRadioPicker(ui, host, s, in cb);
		else if (s.CreditsPanel.HasModalOpen)
			CyberCreditsPanel.RenderLicenseDetailModal(ui, host, s.CreditsPanel, "set_lic_dlg", zIndex: 100);

		if (s.HasPendingConfirm)
			DuelHudViews.RenderPendingConfirmDialog(ui, s, in cb);
	}

	private static void OpenRadioPicker(DuelHudState s, string pickerKey)
	{
		s.SettingsActivePicker = pickerKey;
		s.SettingsRadioScroll.ResetScroll();
	}

	private static void OpenVisualDeckPicker(DuelHudState s, string pickerKey)
	{
		s.SettingsActivePicker = pickerKey;
		s.SettingsDeckFilter = "all";
		s.SettingsDeckSearch = "";
		s.SettingsDeckGridScroll.ResetScroll();
	}

	private static void RenderGeneralAndAudioTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		// EraScript 配色与已加载的 Mod 共用实时预览。
		if (CyberPrimitives.ThemePresetGrid(ui, "set_theme_grid", w, out string? pickedTheme) && !string.IsNullOrEmpty(pickedTheme))
		{
			// 当前配色和勾选状态在网格内即时更新，连续试色时不叠加遮挡卡片的提示。
			EgoProThemes.SetActive(pickedTheme);
			cb.EmitHudAction($"set_ui_theme:{pickedTheme}");
		}

		CyberPrimitives.CyanGlowDivider(ui, "set_theme_div", w);

		if (CyberPrimitives.SettingSliderCard(ui, "sl_bgm", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.sl_bgm"), ref s.BgmVolume01, w))
			cb.EmitHudAction($"set_bgm_volume:{s.BgmVolume01:0.00}");

		if (CyberPrimitives.SettingSliderCard(ui, "sl_sfx", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.sl_sfx"), ref s.SfxVolume01, w))
			cb.EmitHudAction($"set_sfx_volume:{s.SfxVolume01:0.00}");

		if (CyberPrimitives.SettingSliderCard(ui, "sl_voice", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.sl_voice"), ref s.VoiceVolume01, w))
			cb.EmitHudAction($"set_voice_volume:{s.VoiceVolume01:0.00}");

		string fpsLabel = s.TargetMaxFps switch
		{
			30 => ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.fps_label"),
			60 => ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.fps_label.2"),
			_ => ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.fps_label.3"),
		};
		if (CyberPrimitives.SettingValueCard(ui, "opt_fps", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_fps"), fpsLabel, ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_fps.2"), w))
			OpenRadioPicker(s, "fps");

		string fontLabel = s.UiFontScale <= 0.05f
			? ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.font_label")
			: $"{(int)MathF.Round(s.UiFontScale * 100f)}%";
		if (CyberPrimitives.SettingValueCard(ui, "opt_font", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_font"), fontLabel, ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_font.2"), w))
			OpenRadioPicker(s, "font");

		if (CyberPrimitives.SettingToggleCard(ui, "opt_rm", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_rm"), s.ReducedMotion, ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_rm.2"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_rm.3"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_rm.4"), w))
		{
			s.ReducedMotion = !s.ReducedMotion;
			EgoProThemes.SetReducedMotion(s.ReducedMotion, showToast: true, persist: true);
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_view", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_view"), s.Is2DView, ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_view.2"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_view.3"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_view.4"), w))
			cb.EmitHudAction("toggle_view_2d");

		if (CyberPrimitives.SettingValueCard(ui, "opt_lang", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_lang"), FormatLocaleDisplay(s.ActiveLocale), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_lang.2"), w))
			OpenRadioPicker(s, "locale");

		if (CyberPrimitives.SettingValueCard(ui, "opt_reload", ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_reload"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_reload.2"), ViewText.Get("ui.duel.duel_settings_modal.general_and_audio_tab.opt_reload.3"), w))
			cb.EmitHudAction("hot_reload_project");
	}

	private static void RenderDuelRulesTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		string modeVal = s.SettingsTagMode ? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_val") : (s.SettingsMatchMode ? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_val.2") : ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_val.3"));
		string modeDesc = s.SettingsTagMode
			? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_desc")
			: (s.SettingsMatchMode
				? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_desc.2")
				: ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.mode_desc.3"));
		if (CyberPrimitives.SettingValueCard(ui, "opt_dmode", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_dmode"), modeVal, modeDesc, w))
			OpenRadioPicker(s, "duel_mode");

		if (s.DeveloperMode)
		{
			bool isEgo = string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
			if (CyberPrimitives.SettingValueCard(ui, "opt_engine", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_engine"),
				isEgo ? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_engine.2") : ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_engine.3"),
				isEgo
					? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_engine.4")
					: ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_engine.5"), w))
				OpenRadioPicker(s, "engine");
		}

		string timerVal = s.TurnTimerSeconds <= 0 ? ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.timer_val") : ViewText.Format("ui.duel.duel_settings_modal.duel_rules_tab.timer_val.2", ("turn_timer_seconds", s.TurnTimerSeconds));
		if (CyberPrimitives.SettingValueCard(ui, "opt_timer", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_timer"), timerVal, ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_timer.2"), w))
			OpenRadioPicker(s, "timer");

		string cutinVal = s.SummonCutinMode switch
		{
			"all" => ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.cutin_val"),
			"off" => ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.cutin_val.2"),
			_ => ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.cutin_val.3"),
		};
		if (CyberPrimitives.SettingValueCard(ui, "opt_cutin", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_cutin"), cutinVal, ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_cutin.2"), w))
			OpenRadioPicker(s, "cutin");

		if (CyberPrimitives.SettingToggleCard(ui, "opt_place", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_place"), s.AutoPlaceZone, ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_place.2"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_place.3"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_place.4"), w))
		{
			s.AutoPlaceZone = !s.AutoPlaceZone;
			cb.EmitHudAction(s.AutoPlaceZone ? "set_auto_place_zone:1" : "set_auto_place_zone:0");
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_smart", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart"), s.SmartAutoSelect, ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart.2"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart.3"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart.4"), w, indentPx: 30f))
		{
			s.SmartAutoSelect = !s.SmartAutoSelect;
			cb.EmitHudAction(s.SmartAutoSelect ? "set_smart_auto_select:1" : "set_smart_auto_select:0");
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_hold", ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_hold"), s.ConfirmHoldPause, ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart.2"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_smart.3"), ViewText.Get("ui.duel.duel_settings_modal.duel_rules_tab.opt_hold.2"), w))
		{
			s.ConfirmHoldPause = !s.ConfirmHoldPause;
			cb.EmitHudAction(s.ConfirmHoldPause ? "set_confirm_hold_pause:1" : "set_confirm_hold_pause:0");
		}
	}

	private static void RenderDecksAndAvatarsTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		if (CyberPrimitives.SettingValueCard(ui, "opt_gender", ViewText.Format("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_gender", ("self_name", s.SelfName)), s.PlayerGenderLabel,
			ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_gender.2"), w))
			OpenRadioPicker(s, "gender");

		// Visual Deck Box Pickers (click opens full Deck-Hub style 3D Deck Box Grid!)
		DuelHudState.DeckItem? pDeck = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx] : null;
		if (CyberPrimitives.SettingValueCard(ui, "opt_pdeck", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_pdeck"),
			pDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(pDeck.Name) : ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_pdeck.2"),
			FormatDeckCardDesc(pDeck, s.PlayerDecks.Count), w))
			OpenVisualDeckPicker(s, "deck_player");

		if (s.SettingsTagMode)
		{
			DuelHudState.DeckItem? ptDeck = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPartnerDeckIdx] : pDeck;
			if (CyberPrimitives.SettingValueCard(ui, "opt_ptdeck", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_ptdeck"),
				ptDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(ptDeck.Name) : ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_pdeck.2"),
				FormatDeckCardDesc(ptDeck, s.PlayerDecks.Count, ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_ptdeck.2")), w, indentPx: 30f))
				OpenVisualDeckPicker(s, "deck_partner");
		}

		DuelHudState.DeckItem? bDeck = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx] : null;
		if (CyberPrimitives.SettingValueCard(ui, "opt_bdeck", s.SettingsTagMode ? ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_bdeck") : ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_bdeck.2"),
			bDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(bDeck.Name) : ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_bdeck.3"),
			FormatDeckCardDesc(bDeck, s.BotDecks.Count), w))
			OpenVisualDeckPicker(s, "deck_bot1");

		if (s.SettingsTagMode)
		{
			DuelHudState.DeckItem? b2Deck = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedOpp2DeckIdx] : bDeck;
			if (CyberPrimitives.SettingValueCard(ui, "opt_b2deck", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_b2deck"),
				b2Deck is not null ? CyberDeckBoxCard.CleanDeckLabel(b2Deck.Name) : ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_bdeck.3"),
				FormatDeckCardDesc(b2Deck, s.BotDecks.Count, ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opt_b2deck.2")), w, indentPx: 30f))
				OpenVisualDeckPicker(s, "deck_bot2");
		}

		// Duelist Avatars Grid Card
		using (ui.Column("set_av_card").Width(w).Shrink(0f).Pad(14f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(3f))
		{
			ui.Label("sav_h", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.sav_h")).Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary);
			ui.Label("sav_s", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.sav_s")).FontSize(12.5f).Color(CyberTokens.TextMuted);

			using (ui.Grid("sav_grid", EgoGridTemplate.RepeatFr(4)).Width(w - 36f).Gap(10f))
			{
				RenderAvatarCard(ui, "player", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.player"), s.PlayerAvatarTexId, !string.IsNullOrWhiteSpace(s.PlayerAvatarPath), CyberTokens.CyanBright, in cb);
				RenderAvatarCard(ui, "partner", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.partner"), s.PartnerAvatarTexId, !string.IsNullOrWhiteSpace(s.PartnerAvatarPath), CyberTokens.Mint, in cb);
				RenderAvatarCard(ui, "opp1", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opp1"), s.Opp1AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp1AvatarPath), CyberTokens.CrimsonStripe, in cb);
				RenderAvatarCard(ui, "opp2", ViewText.Get("ui.duel.duel_settings_modal.decks_and_avatars_tab.opp2"), s.Opp2AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp2AvatarPath), CyberTokens.Violet, in cb);
			}
		}
	}

	private static string FormatDeckCardDesc(DuelHudState.DeckItem? d, int totalCount, string prefix = "")
	{
		string cnt = d is not null && (d.MainCount + d.ExtraCount + d.SideCount) > 0
			? ViewText.Format("ui.duel.duel_settings_modal.deck_card_desc.cnt", ("main_count", d.MainCount), ("extra_count", d.ExtraCount), ("side_count", d.SideCount))
			: "";
		return ViewText.Format("ui.duel.duel_settings_modal.deck_card_desc", ("prefix", prefix), ("cnt", cnt), ("total_count", totalCount));
	}

	private static void RenderAssetsAndSystemTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		float innerW = MathF.Max(200f, w - 36f);
		EgoColor extBorder = s.HasExternalData ? CyberTokens.Lime : CyberTokens.CyanRule;
		using (ui.Column("set_ext_card").Width(w).Shrink(0f).Pad(14f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.4f, extBorder).Radius(3f))
		{
			string badge = s.HasExternalData
				? ViewText.Format("ui.duel.duel_settings_modal.assets_and_system_tab.badge", ("external_client_kind", s.ExternalClientKind))
				: ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.badge.2");
			ui.Label("sext_h", badge).Bold().FontSize(15.5f).Color(s.HasExternalData ? CyberTokens.LimeBright : CyberTokens.Gold);
			ui.Label("sext_m", s.MountStatus).Width(innerW).FontSize(13f).Color(CyberTokens.TextPrimary);
			ui.Label("sext_tip", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.sext_tip"))
				.Width(innerW).FontSize(12f).Color(CyberTokens.TextMuted);

			if (s.IsAndroidPlatform)
			{
				using (ui.Row("sext_ap_r").Width(innerW).Gap(6f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "sext_ap_ic", s.AndroidHasStoragePermission ? CyberIcon.Check : CyberIcon.TriangleAlert, 15f,
						s.AndroidHasStoragePermission ? CyberTokens.Mint : CyberTokens.Gold);
					string permTxt = s.AndroidHasStoragePermission
						? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.perm_txt")
						: ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.perm_txt.2");
					ui.Label("sext_ap", permTxt).Bold().Width(innerW - 24f).FontSize(13f)
						.Color(s.AndroidHasStoragePermission ? CyberTokens.Mint : CyberTokens.Gold);
				}
			}

			if (!string.IsNullOrWhiteSpace(s.ExternalMountStats))
				ui.Label("sext_st", s.ExternalMountStats).Width(innerW).FontSize(12.5f).Color(CyberTokens.CyanBright);
			if (!string.IsNullOrWhiteSpace(s.ExternalMountFeedback))
				ui.Label("sext_fb", s.ExternalMountFeedback).Width(innerW).FontSize(12.5f).Color(CyberTokens.Gold);

			// Multi-Source BYOD Stack List
			if (s.ExternalSources.Count > 0)
			{
				using (ui.Column("sext_src_list").Width(innerW).Gap(6f))
				{
					ui.Label("sext_src_hdr", ViewText.Format("ui.duel.duel_settings_modal.assets_and_system_tab.sext_src_hdr", ("count", s.ExternalSources.Count)))
						.Bold().FontSize(12.5f).Color(CyberTokens.CyanBright);

					for (int i = 0; i < s.ExternalSources.Count; i++)
					{
						DuelHudState.ExternalSourceUiItem src = s.ExternalSources[i];
						bool isAutoEntry = src.Id is "auto_detected" or "portable_expansions" or "portable_external_data";
						string kindTag = src.Kind switch
						{
							"archive" => ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.kind_tag"),
							"database" => ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.kind_tag.2"),
							_ => ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.kind_tag.3"),
						};
						EgoColor rowBorder = !src.Enabled
							? CyberTokens.SilverBorderDim
							: (src.Available ? CyberTokens.CyanRule : CyberTokens.Danger);
						EgoColor titleCol = !src.Enabled
							? CyberTokens.TextMuted
							: (src.Available ? CyberTokens.TextPrimary : CyberTokens.Danger);

						using (ui.Column($"sext_s_{i}").Width(innerW).Pad(8f, 10f).Gap(4f)
							.Bg(CyberTokens.BgBlackBtn).Border(1.1f, rowBorder).Radius(4f))
						{
							using (ui.Row($"sext_sr_{i}").Width(innerW - 20f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(8f))
							{
								using (ui.Column($"sext_si_{i}").Grow(1f).Gap(2f))
								{
									string stateTag = !src.Enabled ? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.state_tag") : (src.Available ? "" : ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.state_tag.2"));
									ui.Label($"sext_st_{i}", $"#{i + 1} {kindTag} {src.Label} · {src.DetectedKind}{stateTag}")
										.Bold().FontSize(12.8f).Color(titleCol);
									ui.Label($"sext_sp_{i}", src.Path).FontSize(11.5f).Color(CyberTokens.TextMuted);
									if (!string.IsNullOrWhiteSpace(src.StatusNote))
										ui.Label($"sext_sn_{i}", src.StatusNote).FontSize(11.5f).Color(src.Available && src.Enabled ? CyberTokens.Mint : CyberTokens.Gold);
								}

								if (!isAutoEntry)
								{
									using (ui.Row($"sext_sa_{i}").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
									{
										if (CyberPrimitives.OvalPillButton(ui, $"sext_tog_{i}", src.Enabled ? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab") : ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.2"), 54f, 26f,
											borderOverride: src.Enabled ? CyberTokens.Mint : CyberTokens.Gold, fontSize: 11.5f))
											cb.EmitHudAction("toggle_external_source:" + src.Id);
										if (i > 0 && CyberPrimitives.OvalPillButton(ui, $"sext_up_{i}", "↑", 30f, 26f, fontSize: 12f))
											cb.EmitHudAction("move_external_source_up:" + src.Id);
										if (i < s.ExternalSources.Count - 1 && CyberPrimitives.OvalPillButton(ui, $"sext_dn_{i}", "↓", 30f, 26f, fontSize: 12f))
											cb.EmitHudAction("move_external_source_down:" + src.Id);
										if (CyberPrimitives.OvalPillButton(ui, $"sext_rm_{i}", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.3"), 50f, 26f,
											borderOverride: CyberTokens.Danger, fontSize: 11.5f))
											cb.EmitHudAction("remove_external_source:" + src.Id);
									}
								}
							}
						}
					}
				}
			}

			using (ui.Row("sext_btns").Wrap().Gap(10f).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_pick_dir", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_pick_dir"), 194f, 38f, primary: true, fontSize: 13.2f, icon: CyberIcon.FolderOpen))
					cb.EmitHudAction("pick_external_data_folder");
				if (CyberPrimitives.OvalPillButton(ui, "btn_pick_src_file", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_pick_src_file"), 186f, 36f, borderOverride: CyberTokens.CyanRule, fontSize: 12.8f))
					cb.EmitHudAction("pick_external_source_file");
				if (CyberPrimitives.OvalPillButton(ui, "btn_pick_ypk", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_pick_ypk"), 156f, 36f, borderOverride: CyberTokens.Mint, fontSize: 12.8f))
					cb.EmitHudAction("pick_external_archive");
				if (!s.IsAndroidPlatform && CyberPrimitives.OvalPillButton(ui, "btn_open_byod", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_open_byod"), 174f, 36f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.FolderOpen))
					cb.EmitHudAction("open_external_data_dir");
				if (CyberPrimitives.OvalPillButton(ui, "btn_scan_ygo", s.IsAndroidPlatform ? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_scan_ygo") : ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_scan_ygo.2"), 172f, 36f, borderOverride: CyberTokens.Lime, fontSize: 12.8f, icon: CyberIcon.Sparkles))
					cb.EmitHudAction("scan_mobile_ygomobile");
				if (CyberPrimitives.OvalPillButton(ui, "btn_rescan", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_rescan"), 104f, 36f, fontSize: 12.8f, icon: CyberIcon.RefreshCw))
					cb.EmitHudAction("reload_external_data");
				if ((s.HasExternalData || s.ExternalSources.Count > 0) &&
					CyberPrimitives.ChamferSlashButton(ui, "btn_clear_ext", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.btn_clear_ext"), 168f, 36f, danger: true, fontSize: 12.8f, icon: CyberIcon.Trash2))
					s.RequestConfirm("clear_external_data", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.clear_external_data"), ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.clear_external_data.2"), ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.clear_external_data.3"), danger: true);
			}
		}

		// Developer Mode Gate Card (controls experimental features like EgoOCG)
		if (CyberPrimitives.SettingToggleCard(
			ui,
			"opt_dev_mode",
			ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.opt_dev_mode"),
			s.DeveloperMode,
			ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.opt_dev_mode.2"),
			ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.opt_dev_mode.3"),
			s.DeveloperMode
				? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.opt_dev_mode.4")
				: ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.opt_dev_mode.5"),
			w))
		{
			s.DeveloperMode = !s.DeveloperMode;
			if (!s.DeveloperMode)
			{
				s.SettingsOcgEngine = "native";
				if (s.SettingsActivePicker == "engine")
					s.SettingsActivePicker = "";
			}
			cb.EmitHudAction(s.DeveloperMode ? "set_developer_mode:1" : "set_developer_mode:0");
		}

		using (ui.Column("set_notice_card").Width(w).Shrink(0f).Pad(14f, 18f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(3f))
		{
			ui.Label("snc_h", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.snc_h")).Bold().FontSize(15f).Color(CyberTokens.Gold);
			ui.Label("snc_e", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.snc_e") + (s.HasExternalEraScript ? ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.snc_e.2") : ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.snc_e.3")))
				.Width(innerW).FontSize(13f).Color(CyberTokens.CyanBright);
			ui.Label("snc_b", s.LauncherNotice).Width(innerW).FontSize(12.5f).Color(CyberTokens.TextMuted);

			if (CyberPrimitives.ChamferSlashButton(
				ui, "snc_to_cred", ViewText.Get("ui.duel.duel_settings_modal.assets_and_system_tab.snc_to_cred"),
				MathF.Min(346f, innerW), 36f, primary: true, fontSize: 13f, icon: CyberIcon.Scale))
			{
				s.SettingsActiveTab = 4;
				s.CreditsPanel.ActiveSectionIdx = 0;
				s.SettingsRightScroll.ResetScroll();
			}
		}
	}

	private static void RenderAvatarCard(
		EgoUi ui, string slot, string label, ulong texId, bool hasCustom, EgoColor accent, in DuelHudViews.Callbacks cb)
	{
		using (ui.Column($"sav_c_{slot}").Pad(8f).Gap(6f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1.3f, accent).Chamfer(8f, 8f, 8f, 8f))
		{
			using (ui.Div($"sav_p_{slot}").Size(52f, 52f).Pad(2f).Shrink(0f)
				.Bg(CyberTokens.BgVoid).Border(1.6f, accent).Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
			{
				if (texId != 0UL)
					ui.Image($"sav_i_{slot}", texId).Size(48f, 48f);
			}
			ui.Label($"sav_l_{slot}", label).Bold().FontSize(12f).Color(CyberTokens.TextPrimary);
			using (ui.Row($"sav_b_{slot}").Gap(6f).Justify(EgoJustify.Center))
			{
				if (CyberPrimitives.OvalPillButton(ui, $"av_pk_{slot}", ViewText.Get("ui.duel.duel_settings_modal.avatar_card"), 54f, 24f, borderOverride: accent, fontSize: 11f))
					cb.EmitHudAction("pick_avatar:" + slot);
				if (hasCustom && CyberPrimitives.OvalPillButton(ui, $"av_cl_{slot}", ViewText.Get("ui.duel.duel_settings_modal.avatar_card.2"), 50f, 24f, borderOverride: CyberTokens.Danger, fontSize: 11f))
					cb.EmitHudAction("clear_avatar:" + slot);
			}
		}
	}

	// =========================================================================
	// Fullscreen Visual Deck Box Grid Picker (Identical to Deck Hub 「我的牌组」!)
	// =========================================================================

	private static void RenderVisualDeckPickerOverlay(
		EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		string picker = s.SettingsActivePicker;
		bool isPlayerList = picker is "deck_player" or "deck_partner";
		List<DuelHudState.DeckItem> sourceList = isPlayerList ? s.PlayerDecks : s.BotDecks;
		int currentIdx = picker switch
		{
			"deck_player" => s.SelectedPlayerDeckIdx,
			"deck_partner" => s.SelectedPartnerDeckIdx,
			"deck_bot2" => s.SelectedOpp2DeckIdx,
			_ => s.SelectedBotDeckIdx,
		};
		string title = picker switch
		{
			"deck_player" => ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.title"),
			"deck_partner" => ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.title.2"),
			"deck_bot2" => ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.title.3"),
			_ => s.SettingsTagMode ? ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.title.4") : ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.title.5"),
		};
		string currentDeckName = (currentIdx >= 0 && currentIdx < sourceList.Count)
			? CyberDeckBoxCard.CleanDeckLabel(sourceList[currentIdx].Name)
			: ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.current_deck_name");

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool isCompact = vpW < 960f || EgoGuiCanvasHost.IsMobilePlatform;
		float padL = 18f + s.SafeLeft;
		float padR = 18f + s.SafeRight;
		float padT = 8f + s.SafeTop;
		float padB = 12f + s.SafeBottom;
		float usableW = MathF.Max(320f, vpW - padL - padR);
		const float topBarH = 56f;

		using (ui.Column("set_deck_hub")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(99)
			.Bg(CyberTokens.BgCyberTop).Grad(ui, CyberTokens.BgCyberBot, 135f)
			.CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "sdh_bg");

			// 1. Top Metallic Header Bar (Circle Lime Back + Seat Title + Current Deck Badge)
			using (ui.Column("sdh_hdr_wrap")
				.Position(EgoPosition.Absolute).Inset(padT, 0f).Size(vpW, topBarH + 2f))
			{
				using (ui.Row("sdh_hdr")
					.Size(vpW, topBarH).Pad(6f, padL)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgHeaderBar))
				{
					using (ui.Row("sdh_hdr_l").Gap(14f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.CircleBackButton(ui, "sdh_back", 38f))
							s.SettingsActivePicker = "";
						ui.Label("sdh_title", title).Bold().FontSize(isCompact ? 18f : 20.5f).Color(CyberTokens.TextPrimary);
					}

					using (ui.Row("sdh_hdr_r").Gap(12f).Align(EgoAlign.Center))
					{
						if (!isCompact)
						{
							ui.Label("sdh_cur_l", ViewText.Format("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_cur_l", ("current_deck_name", currentDeckName))).Bold().FontSize(14f).Color(CyberTokens.LimeBright);
							using (ui.Row("sdh_cnt_r").Gap(5f).Align(EgoAlign.Center))
							{
								CyberIcons.Render(ui, "sdh_cnt_ic", CyberIcon.Layers, 15f, CyberTokens.CyanBright);
								ui.Label("sdh_cnt", ViewText.Format("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_cnt", ("count", sourceList.Count))).Bold().FontSize(15f).Color(CyberTokens.CyanBright);
							}
						}
						if (CyberPrimitives.OvalPillButton(ui, "sdh_to_ed", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_to_ed"), 118f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.Layers))
						{
							s.SettingsActivePicker = "";
							s.SettingsOpen = false;
							cb.EmitHudAction("open_deck_editor");
						}
					}
				}
				CyberPrimitives.CyanGlowDivider(ui, "sdh_div", vpW);
			}

			// 2. Search Input + Source Filter Pills + 4-5 Column Virtualized 3D Deck Box Grid
			float contentTop = padT + topBarH + 14f;
			float bodyH = MathF.Max(200f, vpH - contentTop - padB);

			using (ui.Column("sdh_body")
				.Position(EgoPosition.Absolute).Inset(contentTop, padL)
				.Size(usableW, bodyH).Gap(12f))
			{
				// Search + Filter Row
				using (ui.Row("sdh_flt_row").Width(usableW).Height(38f).Shrink(0f).Gap(10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					float searchW = isCompact ? MathF.Min(210f, usableW * 0.46f) : Math.Clamp(usableW * 0.28f, 240f, 360f);
					using (ui.Row("sdh_s_wrap").Size(searchW, 34f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
					{
						using (var sSlot = ui.Div("sdh_s_slot").Grow(1f).Height(34f)
							.Bg(CyberTokens.BgInputDark)
							.Border(1.2f, CyberTokens.SilverBorderDim).Radius(6f))
						{
							s.SettingsDeckSearchRect = ui.GetLastRect(ui.Arena.Get(sSlot.NodeIndex).Id);
						}
						if (!string.IsNullOrEmpty(s.SettingsDeckSearch))
						{
							if (CyberPrimitives.CompactIconButton(ui, "sdh_s_clr", CyberIcon.X, 30f, 32f, borderColor: CyberTokens.SilverBorder, iconColor: CyberTokens.TextMuted, iconSize: 14f, radius: 5f))
							{
								s.SettingsDeckSearch = "";
								s.SettingsDeckGridScroll.ResetScroll();
							}
						}
					}

					using (ui.Row("sdh_src_pills").Grow(1f).Height(34f).Gap(6f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
					{
						(string Id, string Lbl)[] filterTabs = isPlayerList
							? [("all", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs")), ("local", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.2")), ("ai", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.3")), ("builtin", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.4"))]
							: [("all", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.5")), ("ai", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.3")), ("builtin", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.filter_tabs.4"))];

						foreach ((string fid, string flbl) in filterTabs)
						{
							bool active = s.SettingsDeckFilter == fid;
							if (CyberPrimitives.OvalPillButton(ui, $"sdhf_{fid}", flbl, isCompact ? 80f : 104f, 30f, activeLime: active, fontSize: 12.5f))
							{
								s.SettingsDeckFilter = fid;
								s.SettingsDeckGridScroll.ResetScroll();
							}
						}
					}
				}

				// Filter decks preserving original index for exact selection
				var filtered = new List<(int OrigIdx, DuelHudState.DeckItem Deck)>(sourceList.Count);
				string q = (s.SettingsDeckSearch ?? "").Trim();
				for (int i = 0; i < sourceList.Count; i++)
				{
					DuelHudState.DeckItem d = sourceList[i];
					if (!MatchesSourceFilter(d.SourceKind, s.SettingsDeckFilter))
						continue;
					if (!string.IsNullOrEmpty(q) &&
						!d.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
						!d.Id.Contains(q, StringComparison.OrdinalIgnoreCase))
						continue;
					filtered.Add((i, d));
				}

				float gridH = MathF.Max(180f, bodyH - 50f);
				if (filtered.Count == 0)
				{
					using (ui.Column("sdh_empty").Size(usableW, gridH).Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(8f))
					{
						ui.Label("sdh_em_t", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_em_t")).Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
						ui.Label("sdh_em_s", ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_em_s")).FontSize(13f).Color(CyberTokens.TextMuted);
					}
				}
				else
				{
					int cols = usableW >= 1160f ? 5 : (usableW >= 880f ? 4 : (usableW >= 600f ? 3 : 2));
					float colGap = isCompact ? 12f : 18f;
					float rowGap = isCompact ? 12f : 18f;
					float cellW = MathF.Floor((usableW - 14f - colGap * (cols - 1)) / cols);
					float cellH = Math.Clamp(MathF.Floor(cellW * 0.94f), 168f, 232f);

					DeckCosmeticsCatalog? cosmetics = cb.GetDeckCosmetics?.Invoke();
					Func<int, CyberDeckBoxCard.CardVisual> resolveCard = cb.ResolveDeckCoverArt ?? (static _ => default);
					int pickedOrigIdx = -1;

					EgoVirtualGrid.Render(
						ui, host, "sdh_deck_vg", s.SettingsDeckGridScroll,
						totalItemCount: filtered.Count,
						columnCount: cols,
						cellHeight: cellH,
						rowGap: rowGap,
						colGap: colGap,
						viewportWidth: usableW,
						viewportHeight: gridH,
						renderCell: (u, idx, cw, ch) =>
						{
							if ((uint)idx >= (uint)filtered.Count)
								return;
							(int origIdx, DuelHudState.DeckItem d) = filtered[idx];
							bool isSel = origIdx == currentIdx;
							if (CyberDeckBoxCard.RenderTile(
								u, "sdh_tile", d.Id, d.Name, d.SourceKind,
								d.MainCount, d.ExtraCount, d.SideCount,
								d.PickupCodes ?? [],
								cosmetics, resolveCard, cw, ch,
								isSelected: isSel,
								topLeftTag: isSel ? ViewText.Get("ui.duel.duel_settings_modal.visual_deck_picker_overlay.sdh_tile") : null))
							{
								pickedOrigIdx = origIdx;
							}
						});

					if (pickedOrigIdx >= 0)
					{
						switch (picker)
						{
							case "deck_player":
								s.SelectedPlayerDeckIdx = pickedOrigIdx;
								break;
							case "deck_partner":
								s.SelectedPartnerDeckIdx = pickedOrigIdx;
								break;
							case "deck_bot1":
								s.SelectedBotDeckIdx = pickedOrigIdx;
								break;
							case "deck_bot2":
								s.SelectedOpp2DeckIdx = pickedOrigIdx;
								break;
						}
						s.SettingsActivePicker = "";
					}
				}
			}
		}

		host.ScrollConsumedThisFrame = true;
	}

	private static bool MatchesSourceFilter(string sourceKind, string filter)
	{
		if (filter == "all") return true;
		string src = (sourceKind ?? "").Trim().ToLowerInvariant();
		return filter switch
		{
			"local" => src is "local" or "external_user",
			"ai" => src == "external_ai",
			"builtin" => src == "builtin",
			_ => true,
		};
	}

	// =========================================================================
	// Non-Deck Radio Sheet Pickers (Strict Clamped Scroll, Zero Bleed-Through)
	// =========================================================================

	private static void RenderActiveRadioPicker(EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		string title;
		string currentKey;
		IReadOnlyList<CyberPrimitives.RadioOption> opts;

		switch (s.SettingsActivePicker)
		{
			case "fps":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker");
				currentKey = s.TargetMaxFps.ToString();
				opts = FpsOptions;
				break;
			case "font":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.2");
				currentKey = s.UiFontScale <= 0.05f ? "0.00" : $"{s.UiFontScale:0.00}";
				opts = FontScaleOptions;
				break;
			case "locale":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.3");
				currentKey = s.ActiveLocale;
				opts = s.AvailableLocales.Select(l => new CyberPrimitives.RadioOption(l, FormatLocaleDisplay(l), l)).ToList();
				break;
			case "duel_mode":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.4");
				currentKey = s.SettingsTagMode ? "tag_2v2" : (s.SettingsMatchMode ? "match_bo3" : "single_1v1");
				opts = DuelModeOptions;
				break;
			case "engine":
				if (!s.DeveloperMode)
				{
					s.SettingsActivePicker = "";
					return;
				}
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.5");
				currentKey = string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase) ? "ego_ocg" : "native";
				opts = EngineOptions;
				break;
			case "timer":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.6");
				currentKey = s.TurnTimerSeconds.ToString();
				opts = TurnTimerOptions;
				break;
			case "cutin":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.7");
				currentKey = s.SummonCutinMode;
				opts = CutinOptions;
				break;
			case "gender":
				title = ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.8");
				currentKey = s.PlayerGender;
				opts = GenderOptions;
				break;
			default:
				s.SettingsActivePicker = "";
				return;
		}

		CyberPrimitives.RenderRadioSheetModal(
			ui, $"set_radio_{s.SettingsActivePicker}", title, opts, currentKey,
			out string? picked, out bool cancelled, zIndex: 99,
			host: host, scrollState: s.SettingsRadioScroll);

		if (cancelled)
		{
			s.SettingsActivePicker = "";
			return;
		}

		if (picked is null)
			return;

		switch (s.SettingsActivePicker)
		{
			case "fps":
				if (int.TryParse(picked, out int fps))
				{
					s.TargetMaxFps = fps;
					cb.EmitHudAction($"set_max_fps:{fps}");
				}
				break;
			case "font":
				if (float.TryParse(picked, System.Globalization.CultureInfo.InvariantCulture, out float fv))
				{
					s.UiFontScale = fv;
					host.set_ui_font_scale(fv);
					cb.EmitHudAction($"set_ui_font_scale:{fv:0.00}");
				}
				break;
			case "locale":
				s.ActiveLocale = picked;
				cb.EmitHudAction("set_locale:" + picked);
				break;
			case "duel_mode":
				s.SettingsTagMode = picked == "tag_2v2";
				s.SettingsMatchMode = picked == "match_bo3";
				cb.EmitHudAction("set_duel_mode:" + picked);
				break;
			case "engine":
				s.SettingsOcgEngine = picked;
				cb.EmitHudAction("set_ocg_engine:" + picked);
				break;
			case "timer":
				if (int.TryParse(picked, out int sec))
				{
					s.TurnTimerSeconds = sec;
					if (sec <= 0) s.RemainingTimeSeconds = -1;
					cb.EmitHudAction($"set_turn_timer:{sec}");
				}
				break;
			case "cutin":
				s.SummonCutinMode = picked;
				cb.EmitHudAction("set_summon_cutin_mode:" + picked);
				break;
			case "gender":
				s.PlayerGender = picked;
				s.PlayerGenderLabel = GenderOptions.FirstOrDefault(g => g.Key == picked).Label ?? ViewText.Get("ui.duel.duel_settings_modal.active_radio_picker.9");
				cb.EmitHudAction("set_player_gender:" + picked);
				break;
		}

		s.SettingsActivePicker = "";
	}

	private static string FormatLocaleDisplay(string code) => code.ToLowerInvariant() switch
	{
		"zh-cn" or "zh_cn" => "简体中文",
		"zh-tw" or "zh_tw" => "繁體中文",
		"en-us" or "en_us" or "en" => "English",
		"ja-jp" or "ja_jp" or "ja" => "日本語",
		"ko-kr" or "ko_kr" or "ko" => "한국어",
		_ => code,
	};
}
