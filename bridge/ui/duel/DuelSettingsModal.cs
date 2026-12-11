using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Master Duel 风格全屏双栏「游戏设置」组件：
/// - 左侧深钢蓝分类导航栏（圆形酸柠绿返回钮 + 4 大分类选项卡 + 底部快捷开局/卡组/投降区）
/// - 右侧赛博黑曜石滚动设置卡片区（<see cref="EgoClampedScroll"/> 严格阻断弹窗下滚轮穿透 + 荧光绿音量滑块卡 + 缩进子项）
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
				using (ui.Row("set_sb_hdr").Height(shortSidebar ? 38f : 46f).Shrink(0f).Gap(10f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.CircleBackButton(ui, "set_back", shortSidebar ? 34f : 38f))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
					}
					ui.Label("set_sb_t", "游戏设置").Bold().FontSize(shortSidebar ? 16.5f : 19f).Color(CyberTokens.TextPrimary);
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
						string startLbl = s.SettingsTagMode ? "应用并开 2v2" : (s.SettingsMatchMode ? "应用并开 Bo3" : "应用并开局");
						if (CyberPrimitives.ChamferSlashButton(ui, "set_apply_start", startLbl, tabW, shortSidebar ? 36f : 40f, primary: true, fontSize: 13.2f, icon: CyberIcon.Play))
						{
							if (s.SettingsIsLobbyMode)
							{
								s.SettingsActivePicker = "";
								s.SettingsOpen = false;
								string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
								string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
								cb.StartDuel(pid, bid, false);
							}
							else
							{
								s.RequestConfirm("restart_duel", "应用配置并重新开局？", "将使用新配置重新开始一局决斗，当前对局进度将被重置。", "重新开局", danger: false);
							}
						}
					}

					if (!s.IsWorldDuel && CyberPrimitives.OvalPillButton(ui, "set_open_deck", "卡组编辑器", tabW, shortSidebar ? 32f : 36f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.Layers))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
						cb.EmitHudAction("open_deck_editor");
					}

					if (s.SettingsIsLobbyMode && !s.SettingsIsWorldOverlayMode && CyberPrimitives.OvalPillButton(ui, "set_open_chara", "游戏与 Mod 工作台", tabW, 34f, borderOverride: CyberTokens.Mint, fontSize: 12.2f, icon: CyberIcon.Pencil))
					{
						s.SettingsActivePicker = "";
						s.CreditsPanel.CloseOverlayIfOpen();
						s.SettingsOpen = false;
						cb.EmitHudAction("open_character_editor");
					}

					string returnLabel = (s.SettingsIsWorldOverlayMode || s.IsWorldDuel)
						? "返回星辉城"
						: (s.SettingsIsLobbyMode ? "返回主大厅" : "返回主界面");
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
							string wTitle = string.IsNullOrWhiteSpace(s.WorldWagerLabel) ? "故事对局" : s.WorldWagerLabel;
							string wRisk = string.IsNullOrWhiteSpace(s.WorldForfeitRiskNote) ? "将按战败结算" : s.WorldForfeitRiskNote;
							s.RequestConfirm("open_main_lobby", "确认认输并撤回星辉城？", $"当前【{wTitle}】尚未结束，中途离开将直接按【认输战败】结算（{wRisk}）。", "认输并返回", danger: true);
						}
						else if (s.IsWorldDuel)
						{
							s.RequestConfirm("open_main_lobby", "确认中止本次友好切磋？", "本局为无赌注友好切磋，中途返回将直接取消对局，不扣除任何赌注 DP 或体力。", "取消切磋并返回", danger: false);
						}
						else
						{
							s.RequestConfirm("open_main_lobby", "确认离开当前决斗？", "当前对局尚未结束，返回主界面将中止本次决斗进度。", "返回主界面", danger: true);
						}
					}

					if (s.SettingsIsLobbyMode && !s.SettingsIsWorldOverlayMode)
					{
						if (CyberPrimitives.OvalPillButton(ui, "set_spec", "AI 观战演示", tabW, 34f, fontSize: 12.5f, icon: CyberIcon.Eye))
						{
							s.SettingsActivePicker = "";
							s.SettingsOpen = false;
							string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
							string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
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
								if (CyberPrimitives.OvalPillButton(ui, "set_spec", "AI 观战", halfW, 34f, fontSize: 12.2f, icon: CyberIcon.Eye))
								{
									s.RequestConfirm("spectate_duel", "切换为 AI 观战？", "将结束当前对局并开启一局 AI 观战演示。", "开启观战", danger: false);
								}
								if (CyberPrimitives.ChamferSlashButton(ui, "set_surr", "投降", halfW, 34f, danger: true, fontSize: 12.2f, icon: CyberIcon.Flag))
								{
									s.RequestConfirm("surrender", "确认投降？", "投降将立即结束当前决斗并判负。确定要认输吗？", "确认投降", danger: true);
								}
							}
							else if (!s.DuelResultRecorded)
							{
								string surrMsg = s.IsWorldStakesDuel && !string.IsNullOrWhiteSpace(s.WorldForfeitRiskNote)
									? $"投降将立即结束当前对局并判负（{s.WorldForfeitRiskNote}）。确定要认输吗？"
									: "投降将立即结束当前切磋对局并判负。确定要认输吗？";
								if (CyberPrimitives.ChamferSlashButton(ui, "set_surr", "认输投降", tabW, 34f, danger: true, fontSize: 12.2f, icon: CyberIcon.Flag))
								{
									s.RequestConfirm("surrender", "确认投降？", surrMsg, "确认投降", danger: true);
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
		// HeroUI-style Visual Theme Appearance Studio (6 built-in Dark & Light themes, instant live preview!)
		if (CyberPrimitives.ThemePresetGrid(ui, "set_theme_grid", w, out string? pickedTheme) && !string.IsNullOrEmpty(pickedTheme))
		{
			EgoProThemes.SetActive(pickedTheme, showToast: true);
			cb.EmitHudAction($"set_ui_theme:{pickedTheme}");
		}

		CyberPrimitives.CyanGlowDivider(ui, "set_theme_div", w);

		if (CyberPrimitives.SettingSliderCard(ui, "sl_bgm", "背景音乐", ref s.BgmVolume01, w))
			cb.EmitHudAction($"set_bgm_volume:{s.BgmVolume01:0.00}");

		if (CyberPrimitives.SettingSliderCard(ui, "sl_sfx", "音效", ref s.SfxVolume01, w))
			cb.EmitHudAction($"set_sfx_volume:{s.SfxVolume01:0.00}");

		if (CyberPrimitives.SettingSliderCard(ui, "sl_voice", "剧情与口上语音", ref s.VoiceVolume01, w))
			cb.EmitHudAction($"set_voice_volume:{s.VoiceVolume01:0.00}");

		string fpsLabel = s.TargetMaxFps switch
		{
			30 => "30 FPS (低温省电)",
			60 => "60 FPS (推荐)",
			_ => "不限 (高刷)",
		};
		if (CyberPrimitives.SettingValueCard(ui, "opt_fps", "帧率与功耗", fpsLabel, "调整画面最大帧率以平衡流畅度与发热", w))
			OpenRadioPicker(s, "fps");

		string fontLabel = s.UiFontScale <= 0.05f
			? "舒适 (推荐)"
			: $"{(int)MathF.Round(s.UiFontScale * 100f)}%";
		if (CyberPrimitives.SettingValueCard(ui, "opt_font", "界面字体大小", fontLabel, "实时缩放全局卡片详情、弹窗与按钮文字尺寸", w))
			OpenRadioPicker(s, "font");

		if (CyberPrimitives.SettingToggleCard(ui, "opt_rm", "减弱动态效果", s.ReducedMotion, "开启", "关闭", "关闭震屏、闪白与剧烈弹跳，并在空闲画面启用零重绘省电", w))
		{
			s.ReducedMotion = !s.ReducedMotion;
			EgoProThemes.SetReducedMotion(s.ReducedMotion, showToast: true, persist: true);
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_view", "决斗盘视角模式", s.Is2DView, "2D 俯视", "3D 决斗盘", "一键切换 3D 立体决斗场与经典 2D 平面决斗盘", w))
			cb.EmitHudAction("toggle_view_2d");

		if (CyberPrimitives.SettingValueCard(ui, "opt_lang", "显示语言", FormatLocaleDisplay(s.ActiveLocale), "切换界面与外置本地化语言包（支持热重载）", w))
			OpenRadioPicker(s, "locale");

		if (CyberPrimitives.SettingValueCard(ui, "opt_reload", "项目脚本与本地化热重载", "F5 立即重载", "重新扫描外部 scripts/ · data/ · localization/ · mods/ 目录", w))
			cb.EmitHudAction("hot_reload_project");
	}

	private static void RenderDuelRulesTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		string modeVal = s.SettingsTagMode ? "2v2 搭档双打" : (s.SettingsMatchMode ? "Match Bo3 (换备)" : "1v1 单局");
		string modeDesc = s.SettingsTagMode
			? "你与 AI 搭档共享 16000 LP 与场面，轮流执子对抗敌方双人组"
			: (s.SettingsMatchMode
				? "三局两胜制：每局结束后自动进入换副卡组界面并展示对手亮卡情报"
				: "标准 8000 LP 经典单局对战");
		if (CyberPrimitives.SettingValueCard(ui, "opt_dmode", "决斗模式", modeVal, modeDesc, w))
			OpenRadioPicker(s, "duel_mode");

		if (s.DeveloperMode)
		{
			bool isEgo = string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
			if (CyberPrimitives.SettingValueCard(ui, "opt_engine", "OCG 规则核心 [实验性]",
				isEgo ? "EgoOCG [实验性] (纯 C#)" : "OCGCore (原生 C++ · 推荐)",
				isEgo
					? "实验性功能（开发者模式）：纯 C# 托管规则引擎开发中，如遇复杂 Lua 规则异常请切回原生 OCGCore"
					: "开发者模式已解锁：默认使用原生 OCGCore，可按需切换实验性纯 C# EgoOCG 进行测试", w))
				OpenRadioPicker(s, "engine");
		}

		string timerVal = s.TurnTimerSeconds <= 0 ? "无限 (默认)" : $"{s.TurnTimerSeconds} 秒";
		if (CyberPrimitives.SettingValueCard(ui, "opt_timer", "回合思考计时器", timerVal, "开启后将在棋盘左侧显示倒计时圆环", w))
			OpenRadioPicker(s, "timer");

		string cutinVal = s.SummonCutinMode switch
		{
			"all" => "全部召唤",
			"off" => "关闭 (极速)",
			_ => "仅王牌 (推荐)",
		};
		if (CyberPrimitives.SettingValueCard(ui, "opt_cutin", "召唤名牌特写", cutinVal, "控制怪兽登场时是否播放横向斜切名牌特写", w))
			OpenRadioPicker(s, "cutin");

		if (CyberPrimitives.SettingToggleCard(ui, "opt_place", "卡片配置位置", s.AutoPlaceZone, "自动居中", "手动", "控制怪兽或魔陷上场时是手动点选格位还是由系统居中自动落位", w))
		{
			s.AutoPlaceZone = !s.AutoPlaceZone;
			cb.EmitHudAction(s.AutoPlaceZone ? "set_auto_place_zone:1" : "set_auto_place_zone:0");
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_smart", "智能免点确认", s.SmartAutoSelect, "有", "否", "当候选目标唯一或无需多选时自动快速确认，减少重复弹窗", w, indentPx: 30f))
		{
			s.SmartAutoSelect = !s.SmartAutoSelect;
			cb.EmitHudAction(s.SmartAutoSelect ? "set_smart_auto_select:1" : "set_smart_auto_select:0");
		}

		if (CyberPrimitives.SettingToggleCard(ui, "opt_hold", "公开翻牌停留确认", s.ConfirmHoldPause, "有", "否", "对手检索或公开手牌时暂停演进，待阅读完毕后点击或按右键继续", w))
		{
			s.ConfirmHoldPause = !s.ConfirmHoldPause;
			cb.EmitHudAction(s.ConfirmHoldPause ? "set_confirm_hold_pause:1" : "set_confirm_hold_pause:0");
		}
	}

	private static void RenderDecksAndAvatarsTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		if (CyberPrimitives.SettingValueCard(ui, "opt_gender", $"{s.SelfName}性别设定", s.PlayerGenderLabel,
			"统一四性别体系（男性 / 女性 / 扶她 / 无性别）；所有怪兽卡默认无性别，可由外部 EraScript 覆写", w))
			OpenRadioPicker(s, "gender");

		// Visual Deck Box Pickers (click opens full Deck-Hub style 3D Deck Box Grid!)
		DuelHudState.DeckItem? pDeck = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx] : null;
		if (CyberPrimitives.SettingValueCard(ui, "opt_pdeck", "我方出战卡组",
			pDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(pDeck.Name) : "星光默认卡组",
			FormatDeckCardDesc(pDeck, s.PlayerDecks.Count), w))
			OpenVisualDeckPicker(s, "deck_player");

		if (s.SettingsTagMode)
		{
			DuelHudState.DeckItem? ptDeck = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPartnerDeckIdx] : pDeck;
			if (CyberPrimitives.SettingValueCard(ui, "opt_ptdeck", "2v2 AI 搭档卡组",
				ptDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(ptDeck.Name) : "星光默认卡组",
				FormatDeckCardDesc(ptDeck, s.PlayerDecks.Count, "2v2 搭档双打队友卡组 · "), w, indentPx: 30f))
				OpenVisualDeckPicker(s, "deck_partner");
		}

		DuelHudState.DeckItem? bDeck = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx] : null;
		if (CyberPrimitives.SettingValueCard(ui, "opt_bdeck", s.SettingsTagMode ? "对手 1 卡组" : "对手 AI 卡组",
			bDeck is not null ? CyberDeckBoxCard.CleanDeckLabel(bDeck.Name) : "试作型卡组",
			FormatDeckCardDesc(bDeck, s.BotDecks.Count), w))
			OpenVisualDeckPicker(s, "deck_bot1");

		if (s.SettingsTagMode)
		{
			DuelHudState.DeckItem? b2Deck = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedOpp2DeckIdx] : bDeck;
			if (CyberPrimitives.SettingValueCard(ui, "opt_b2deck", "对手 2 卡组",
				b2Deck is not null ? CyberDeckBoxCard.CleanDeckLabel(b2Deck.Name) : "试作型卡组",
				FormatDeckCardDesc(b2Deck, s.BotDecks.Count, "2v2 搭档双打敌方搭档 · "), w, indentPx: 30f))
				OpenVisualDeckPicker(s, "deck_bot2");
		}

		// Duelist Avatars Grid Card
		using (ui.Column("set_av_card").Width(w).Shrink(0f).Pad(14f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(3f))
		{
			ui.Label("sav_h", "决斗者头像自定义").Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary);
			ui.Label("sav_s", "支持导入本地 PNG / JPG / WEBP 图片（自动居中裁切并持久化保存）").FontSize(12.5f).Color(CyberTokens.TextMuted);

			using (ui.Grid("sav_grid", EgoGridTemplate.RepeatFr(4)).Width(w - 36f).Gap(10f))
			{
				RenderAvatarCard(ui, "player", "我方 · 决斗者", s.PlayerAvatarTexId, !string.IsNullOrWhiteSpace(s.PlayerAvatarPath), CyberTokens.CyanBright, in cb);
				RenderAvatarCard(ui, "partner", "2v2 搭档", s.PartnerAvatarTexId, !string.IsNullOrWhiteSpace(s.PartnerAvatarPath), CyberTokens.Mint, in cb);
				RenderAvatarCard(ui, "opp1", "对手 1", s.Opp1AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp1AvatarPath), CyberTokens.CrimsonStripe, in cb);
				RenderAvatarCard(ui, "opp2", "2v2 对手 2", s.Opp2AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp2AvatarPath), CyberTokens.Violet, in cb);
			}
		}
	}

	private static string FormatDeckCardDesc(DuelHudState.DeckItem? d, int totalCount, string prefix = "")
	{
		string cnt = d is not null && (d.MainCount + d.ExtraCount + d.SideCount) > 0
			? $"主{d.MainCount} · 额{d.ExtraCount} · 副{d.SideCount}  |  "
			: "";
		return $"{prefix}{cnt}点击打开 3D 卡盒可视化墙，从全部 {totalCount} 套卡组中挑选";
	}

	private static void RenderAssetsAndSystemTab(EgoUi ui, DuelHudState s, float w, in DuelHudViews.Callbacks cb)
	{
		float innerW = MathF.Max(200f, w - 36f);
		EgoColor extBorder = s.HasExternalData ? CyberTokens.Lime : CyberTokens.CyanRule;
		using (ui.Column("set_ext_card").Width(w).Shrink(0f).Pad(14f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.4f, extBorder).Radius(3f))
		{
			string badge = s.HasExternalData
				? $"BYOD 多来源外部素材已挂载 · {s.ExternalClientKind}"
				: "BYOD 多来源外部素材（MDPro3 / YGOPro / YGOMobile / DIY 目录 / .ypk / .cdb）· 当前内置原创";
			ui.Label("sext_h", badge).Bold().FontSize(15.5f).Color(s.HasExternalData ? CyberTokens.LimeBright : CyberTokens.Gold);
			ui.Label("sext_m", s.MountStatus).Width(innerW).FontSize(13f).Color(CyberTokens.TextPrimary);
			ui.Label("sext_tip", "支持同时添加多个客户端/素材文件夹与独立 .ypk/.zip/.cdb 来源；列表靠前的来源在卡图/皮肤/音效冲突时优先覆盖（只读挂载，绝不改动原目录）。")
				.Width(innerW).FontSize(12f).Color(CyberTokens.TextMuted);

			if (s.IsAndroidPlatform)
			{
				using (ui.Row("sext_ap_r").Width(innerW).Gap(6f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, "sext_ap_ic", s.AndroidHasStoragePermission ? CyberIcon.Check : CyberIcon.TriangleAlert, 15f,
						s.AndroidHasStoragePermission ? CyberTokens.Mint : CyberTokens.Gold);
					string permTxt = s.AndroidHasStoragePermission
						? "Android「所有文件访问权限」已授予"
						: "Android「所有文件访问权限」未授予（点击下方按钮授权）";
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
					ui.Label("sext_src_hdr", $"已挂载 / 已配置外部来源（共 {s.ExternalSources.Count} 项 · 靠前优先覆盖）")
						.Bold().FontSize(12.5f).Color(CyberTokens.CyanBright);

					for (int i = 0; i < s.ExternalSources.Count; i++)
					{
						DuelHudState.ExternalSourceUiItem src = s.ExternalSources[i];
						bool isAutoEntry = src.Id is "auto_detected" or "portable_expansions" or "portable_external_data";
						string kindTag = src.Kind switch
						{
							"archive" => "[扩展包]",
							"database" => "[卡库]",
							_ => "[目录]",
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
									string stateTag = !src.Enabled ? " [已停用]" : (src.Available ? "" : " [不可用]");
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
										if (CyberPrimitives.OvalPillButton(ui, $"sext_tog_{i}", src.Enabled ? "停用" : "启用", 54f, 26f,
											borderOverride: src.Enabled ? CyberTokens.Mint : CyberTokens.Gold, fontSize: 11.5f))
											cb.EmitHudAction("toggle_external_source:" + src.Id);
										if (i > 0 && CyberPrimitives.OvalPillButton(ui, $"sext_up_{i}", "↑", 30f, 26f, fontSize: 12f))
											cb.EmitHudAction("move_external_source_up:" + src.Id);
										if (i < s.ExternalSources.Count - 1 && CyberPrimitives.OvalPillButton(ui, $"sext_dn_{i}", "↓", 30f, 26f, fontSize: 12f))
											cb.EmitHudAction("move_external_source_down:" + src.Id);
										if (CyberPrimitives.OvalPillButton(ui, $"sext_rm_{i}", "移除", 50f, 26f,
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
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_pick_dir", "+ 添加来源文件夹...", 194f, 38f, primary: true, fontSize: 13.2f, icon: CyberIcon.FolderOpen))
					cb.EmitHudAction("pick_external_data_folder");
				if (CyberPrimitives.OvalPillButton(ui, "btn_pick_src_file", "+ 外链 .ypk/.zip/.cdb...", 186f, 36f, borderOverride: CyberTokens.CyanRule, fontSize: 12.8f))
					cb.EmitHudAction("pick_external_source_file");
				if (CyberPrimitives.OvalPillButton(ui, "btn_pick_ypk", "导入 .ypk 到本地...", 156f, 36f, borderOverride: CyberTokens.Mint, fontSize: 12.8f))
					cb.EmitHudAction("pick_external_archive");
				if (!s.IsAndroidPlatform && CyberPrimitives.OvalPillButton(ui, "btn_open_byod", "打开 BYOD 目录与指南", 174f, 36f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.FolderOpen))
					cb.EmitHudAction("open_external_data_dir");
				if (CyberPrimitives.OvalPillButton(ui, "btn_scan_ygo", s.IsAndroidPlatform ? "一键读取 YGOMobile" : "自动扫描本机客户端", 172f, 36f, borderOverride: CyberTokens.Lime, fontSize: 12.8f, icon: CyberIcon.Sparkles))
					cb.EmitHudAction("scan_mobile_ygomobile");
				if (CyberPrimitives.OvalPillButton(ui, "btn_rescan", "重新扫描", 104f, 36f, fontSize: 12.8f, icon: CyberIcon.RefreshCw))
					cb.EmitHudAction("reload_external_data");
				if ((s.HasExternalData || s.ExternalSources.Count > 0) &&
					CyberPrimitives.ChamferSlashButton(ui, "btn_clear_ext", "清空来源 · 恢复内置", 168f, 36f, danger: true, fontSize: 12.8f, icon: CyberIcon.Trash2))
					s.RequestConfirm("clear_external_data", "确认清空所有外部来源？", "将移除全部已挂载的外部数据目录并恢复默认内置原创卡库（不删除本地磁盘文件）。", "确认清空", danger: true);
			}
		}

		// Developer Mode Gate Card (controls experimental features like EgoOCG)
		if (CyberPrimitives.SettingToggleCard(
			ui,
			"opt_dev_mode",
			"开发者模式",
			s.DeveloperMode,
			"已开启",
			"已关闭",
			s.DeveloperMode
				? "已开启开发者模式：已解锁实验性功能（可在「决斗规则」或模式台切换 EgoOCG [实验性] 规则核心）"
				: "开启后将解锁实验性功能与开发调试选项（默认关闭，普通游玩无需开启）",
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
			ui.Label("snc_h", "关于 · 原作标注、许可与合规说明").Bold().FontSize(15f).Color(CyberTokens.Gold);
			ui.Label("snc_e", "外部 EraScript 剧本状态：" + (s.HasExternalEraScript ? "已挂载外部项目" : "纯净启动器模式（无内置剧情）"))
				.Width(innerW).FontSize(13f).Color(CyberTokens.CyanBright);
			ui.Label("snc_b", s.LauncherNotice).Width(innerW).FontSize(12.5f).Color(CyberTokens.TextMuted);

			if (CyberPrimitives.ChamferSlashButton(
				ui, "snc_to_cred", "打开「关于与许可」完整声明与致谢",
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
				if (CyberPrimitives.OvalPillButton(ui, $"av_pk_{slot}", "更换", 54f, 24f, borderOverride: accent, fontSize: 11f))
					cb.EmitHudAction("pick_avatar:" + slot);
				if (hasCustom && CyberPrimitives.OvalPillButton(ui, $"av_cl_{slot}", "默认", 50f, 24f, borderOverride: CyberTokens.Danger, fontSize: 11f))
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
			"deck_player" => "选择我方出战卡组",
			"deck_partner" => "选择 2v2 AI 搭档卡组",
			"deck_bot2" => "选择对手 2 卡组",
			_ => s.SettingsTagMode ? "选择对手 1 卡组" : "选择对手 AI 卡组",
		};
		string currentDeckName = (currentIdx >= 0 && currentIdx < sourceList.Count)
			? CyberDeckBoxCard.CleanDeckLabel(sourceList[currentIdx].Name)
			: "未选择";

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
							ui.Label("sdh_cur_l", $"当前：{currentDeckName}").Bold().FontSize(14f).Color(CyberTokens.LimeBright);
							using (ui.Row("sdh_cnt_r").Gap(5f).Align(EgoAlign.Center))
							{
								CyberIcons.Render(ui, "sdh_cnt_ic", CyberIcon.Layers, 15f, CyberTokens.CyanBright);
								ui.Label("sdh_cnt", $"{sourceList.Count} 套").Bold().FontSize(15f).Color(CyberTokens.CyanBright);
							}
						}
						if (CyberPrimitives.OvalPillButton(ui, "sdh_to_ed", "卡组编辑器", 118f, 34f, borderOverride: CyberTokens.Gold, fontSize: 12.8f, icon: CyberIcon.Layers))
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
							? [("all", "全部卡组"), ("local", "★ 本地/决斗者"), ("ai", "AI 预组"), ("builtin", "内置原创")]
							: [("all", "全部对手"), ("ai", "AI 预组"), ("builtin", "内置原创")];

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
						ui.Label("sdh_em_t", "未找到匹配的卡组").Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
						ui.Label("sdh_em_s", "尝试清空搜索词或切换来源筛选标签").FontSize(13f).Color(CyberTokens.TextMuted);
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
								topLeftTag: isSel ? "◆ 当前出战" : null))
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
				title = "帧率与功耗";
				currentKey = s.TargetMaxFps.ToString();
				opts = FpsOptions;
				break;
			case "font":
				title = "界面字体大小";
				currentKey = s.UiFontScale <= 0.05f ? "0.00" : $"{s.UiFontScale:0.00}";
				opts = FontScaleOptions;
				break;
			case "locale":
				title = "请选择语言";
				currentKey = s.ActiveLocale;
				opts = s.AvailableLocales.Select(l => new CyberPrimitives.RadioOption(l, FormatLocaleDisplay(l), l)).ToList();
				break;
			case "duel_mode":
				title = "决斗模式";
				currentKey = s.SettingsTagMode ? "tag_2v2" : (s.SettingsMatchMode ? "match_bo3" : "single_1v1");
				opts = DuelModeOptions;
				break;
			case "engine":
				if (!s.DeveloperMode)
				{
					s.SettingsActivePicker = "";
					return;
				}
				title = "OCG 规则核心 [实验性]";
				currentKey = string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase) ? "ego_ocg" : "native";
				opts = EngineOptions;
				break;
			case "timer":
				title = "回合思考计时器";
				currentKey = s.TurnTimerSeconds.ToString();
				opts = TurnTimerOptions;
				break;
			case "cutin":
				title = "召唤名牌特写";
				currentKey = s.SummonCutinMode;
				opts = CutinOptions;
				break;
			case "gender":
				title = "决斗者四性别设定";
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
				s.PlayerGenderLabel = GenderOptions.FirstOrDefault(g => g.Key == picked).Label ?? "无性别";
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
