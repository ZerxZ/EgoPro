using EgoGui.Core;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro / EgoAlterSphere 可复用「关于、版权归属、参考项目与开源许可证」赛博电竞风组件（<see cref="OpenSourceCreditsCatalog"/> 视图层）：
/// 同时复用于主界面独立全屏「关于与许可」子页面（<see cref="MainLobbyViews"/>）与游戏设置第 5 分类页（<see cref="DuelSettingsModal"/>）。
/// 支持分类筛选、复制声明/链接/全文、安全打开上游主页，以及内置独立 <see cref="EgoClampedScroll"/> 的许可证全文检视弹窗（零滚轮穿透）。
/// </summary>
public static class CyberCreditsPanel
{
	public static readonly (string Key, string Label)[] SectionTabs =
	[
		("all", "全部总览"),
		("about", "关于与版权"),
		("gratitude", "特别致谢"),
		("references", $"参考与致敬 ({OpenSourceCreditsCatalog.ReferenceProjects.Count})"),
		("licenses", $"开源许可证 ({OpenSourceCreditsCatalog.Licenses.Count})"),
	];

	public sealed class State
	{
		public int ActiveSectionIdx; // 0=全部总览, 1=关于与版权, 2=特别致谢, 3=参考与致敬, 4=开源许可证
		public string ReferenceGroupFilter = "all";
		public string LicenseCategoryFilter = "all";
		public string SelectedLicenseId = "";
		public string ToastFeedback = "";
		public readonly EgoClampedScrollState LicenseModalScroll = new();

		public bool HasModalOpen => !string.IsNullOrEmpty(SelectedLicenseId);

		public bool CloseOverlayIfOpen()
		{
			if (string.IsNullOrEmpty(SelectedLicenseId))
				return false;
			SelectedLicenseId = "";
			ToastFeedback = "";
			return true;
		}
	}

	/// <summary>
	/// 渲染主体卡片流（调用方负责外层 <see cref="EgoClampedScroll"/> 容器，避免嵌套滚动冲突）。
	/// </summary>
	public static void RenderContent(
		EgoUi ui,
		string idPrefix,
		State state,
		float width,
		bool showInlineSectionTabs,
		Action? onResetParentScroll = null)
	{
		float innerW = MathF.Max(220f, width);

		// 1. Radiant About & Gratitude Hero Banner
		RenderHeroSummaryBanner(ui, $"{idPrefix}_hero", innerW);

		// 2. Optional Inline Section Switcher Pills (used inside DuelSettingsModal right pane)
		if (showInlineSectionTabs)
		{
			using (ui.Row($"{idPrefix}_sec_tabs").Width(innerW).Wrap().Gap(8f).Shrink(0f).Align(EgoAlign.Center))
			{
				for (int i = 0; i < SectionTabs.Length; i++)
				{
					float btnW = i >= 3 ? 156f : 118f;
					if (CyberPrimitives.OvalPillButton(
						ui, $"{idPrefix}_st_{i}", SectionTabs[i].Label, btnW, 34f,
						activeLime: state.ActiveSectionIdx == i, fontSize: 12.8f))
					{
						state.ActiveSectionIdx = i;
						state.ToastFeedback = "";
						onResetParentScroll?.Invoke();
					}
				}
			}
		}

		if (!string.IsNullOrEmpty(state.ToastFeedback) && !state.HasModalOpen)
		{
			using (ui.Row($"{idPrefix}_toast").Width(innerW).Pad(8f, 14f).Gap(7f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(CyberTokens.LimeSelectedTint).Border(1.2f, CyberTokens.LimeBright).Radius(5f))
			{
				CyberIcons.Render(ui, $"{idPrefix}_toast_i", CyberIcon.Check, 15f, CyberTokens.LimeBright);
				ui.Label($"{idPrefix}_toast_t", state.ToastFeedback).Bold().FontSize(12.8f).Color(CyberTokens.LimeBright);
			}
		}

		bool showAbout = state.ActiveSectionIdx is 0 or 1;
		bool showGratitude = state.ActiveSectionIdx is 0 or 2;
		bool showReferences = state.ActiveSectionIdx is 0 or 3;
		bool showLicenses = state.ActiveSectionIdx is 0 or 4;

		// 3. About / Original Work Attribution & EDOPro License Declaration
		if (showAbout)
			RenderAboutAttributionSection(ui, $"{idPrefix}_about", state, innerW);

		// 4. Heartfelt Gratitude Cards + Non-Commercial / BYOD Pledge
		if (showGratitude)
			RenderGratitudeSection(ui, $"{idPrefix}_grat", innerW);

		// 5. Categorized Reference & Inspiration Projects
		if (showReferences)
			RenderReferenceProjectsSection(ui, $"{idPrefix}_refs", state, innerW, onResetParentScroll);

		// 6. Open-Source Software & Inspectable Full Licenses
		if (showLicenses)
			RenderLicensesSection(ui, $"{idPrefix}_lics", state, innerW, onResetParentScroll);
	}

	private static void RenderHeroSummaryBanner(EgoUi ui, string id, float width)
	{
		var g = OpenSourceCreditsCatalog.Gratitude;
		bool compact = width < 640f;

		using (ui.Column(id).Width(width).Shrink(0f).Pad(18f, 20f).Gap(10f)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 120f)
			.Border(1.6f, CyberTokens.CyanBright)
			.Chamfer(14f, 6f, 14f, 6f)
			.Shadow(0f, 0f, 22f, EgoColor.FromRgba(36, 174, 255, 78)))
		{
			using (ui.Row($"{id}_top").Width(width - 40f).Gap(14f).Align(EgoAlign.Center))
			{
				using (ui.Row($"{id}_orb").Size(52f, 52f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.LimeSelectedTint)
					.Border(2f, CyberTokens.LimeBright).Chamfer(13f, 13f, 13f, 13f)
					.Shadow(0f, 0f, 14f, CyberTokens.LimeGlow))
				{
					CyberIcons.Render(ui, $"{id}_og", CyberIcon.Scale, 26f, CyberTokens.LimeBright);
				}

				using (ui.Column($"{id}_titles").Grow(1f).Gap(4f))
				{
					ui.Label($"{id}_t", g.Title).Bold().Width(width - 110f).FontSize(compact ? 17.5f : 20f).Color(CyberTokens.TextPrimary);
					ui.Label($"{id}_sub", g.Subtitle).Width(width - 110f).FontSize(12.8f).Color(CyberTokens.CyanBright);
				}
			}

			CyberPrimitives.CyanGlowDivider(ui, $"{id}_div", width - 40f);

			using (ui.Row($"{id}_stats").Width(width - 40f).Wrap().Gap(10f).Align(EgoAlign.Center))
			{
				RenderStatPill(ui, $"{id}_sp0", CyberIcon.Scale, "EDOPro License", CyberTokens.LimeBright);
				RenderStatPill(ui, $"{id}_sp1", CyberIcon.Star, $"{OpenSourceCreditsCatalog.ReferenceProjects.Count} 个参考与致敬项目", CyberTokens.CyanBright);
				RenderStatPill(ui, $"{id}_sp2", CyberIcon.BookOpen, $"{OpenSourceCreditsCatalog.Licenses.Count} 项开源组件许可", CyberTokens.Mint);
				RenderStatPill(ui, $"{id}_sp3", CyberIcon.Shield, "非官方学习向 · 零官方版权素材", CyberTokens.Gold);
			}
		}
	}

	private static void RenderAboutAttributionSection(EgoUi ui, string id, State state, float width)
	{
		var about = OpenSourceCreditsCatalog.About;
		EgoColor[] accents = [CyberTokens.Gold, CyberTokens.CyanBright, CyberTokens.LimeBright, CyberTokens.Mint];
		float innerW = MathF.Max(160f, width - 36f);

		RenderSectionHeading(ui, $"{id}_hdr", about.Title, about.Subtitle, width, CyberTokens.Gold, CyberIcon.Info);

		using (ui.Column($"{id}_sum").Width(width).Shrink(0f).Pad(14f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.4f, CyberTokens.Gold)
			.Chamfer(10f, 4f, 10f, 4f))
		{
			ui.Label($"{id}_sum_t", about.Summary).Width(innerW).FontSize(13.2f).Color(CyberTokens.TextPrimary);

			using (ui.Row($"{id}_sum_act").Width(innerW).Wrap().Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label($"{id}_sum_note", "本声明可随时复制用于仓库与打包附注；代码与框架遵循 EDOPro License。")
					.FontSize(11.8f).Color(CyberTokens.TextMuted);
				if (CyberPrimitives.OvalPillButton(ui, $"{id}_cp_about", "复制完整关于声明", 136f, 28f, borderOverride: CyberTokens.Gold, fontSize: 11.8f))
				{
					CopyToClipboardSafe(about.PlainTextNotice);
					state.ToastFeedback = "已复制「关于 / 原作标注与许可声明」文本";
				}
			}
		}

		for (int i = 0; i < about.Items.Count; i++)
		{
			var item = about.Items[i];
			EgoColor acc = accents[i % accents.Length];
			float textW = MathF.Max(160f, width - 52f);

			using (ui.Row($"{id}_it_{i}").Width(width).Shrink(0f).Pad(13f, 16f).Gap(12f)
				.Bg(CyberTokens.BgSettingCard)
				.Border(1.2f, EgoColor.FromRgba(acc.R, acc.G, acc.B, 150))
				.Chamfer(8f, 4f, 8f, 4f))
			{
				using (ui.Div($"{id}_bar_{i}").Width(4f).Shrink(0f).Bg(acc)) { }

				using (ui.Column($"{id}_col_{i}").Grow(1f).Gap(5f))
				{
					using (ui.Row($"{id}_top_{i}").Wrap().Gap(10f).Align(EgoAlign.Center))
					{
						using (ui.Row($"{id}_bdg_{i}").Height(22f).Pad(0f, 8f).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(acc.R, acc.G, acc.B, 34))
							.Border(1f, acc).Radius(4f))
						{
							ui.Label($"{id}_bt_{i}", item.Badge).Bold().FontSize(11f).Color(acc);
						}
						ui.Label($"{id}_hd_{i}", item.Heading).Bold().FontSize(14.8f).Color(CyberTokens.TextPrimary);
					}

					ui.Label($"{id}_bd_{i}", item.Body).Width(textW).FontSize(13.1f).Color(CyberTokens.TextPrimary);
				}
			}
		}
	}

	private static void RenderStatPill(EgoUi ui, string id, CyberIcon icon, string text, EgoColor accent)
	{
		using (ui.Row(id).Height(28f).Pad(0f, 12f).Gap(6f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(CyberTokens.PanelGlass)
			.Border(1.1f, EgoColor.FromRgba(accent.R, accent.G, accent.B, 175))
			.Radius(14f))
		{
			CyberIcons.Render(ui, $"{id}_i", icon, 14f, accent);
			ui.Label($"{id}_t", text).Bold().FontSize(11.8f).Color(accent);
		}
	}

	private static void RenderGratitudeSection(EgoUi ui, string id, float width)
	{
		var g = OpenSourceCreditsCatalog.Gratitude;
		EgoColor[] accents = [CyberTokens.LimeBright, CyberTokens.CyanBright, CyberTokens.Violet];

		RenderSectionHeading(ui, $"{id}_hdr", "特别致谢词 · 铭记每一份努力", "向十余年来深耕规则引擎、AI 决策、客户端交互、文字模拟与多语种本地化的全体贡献者致敬", width, CyberTokens.LimeBright, CyberIcon.Heart);

		for (int i = 0; i < g.Paragraphs.Count; i++)
		{
			var p = g.Paragraphs[i];
			EgoColor acc = accents[i % accents.Length];
			float textW = MathF.Max(160f, width - 52f);

			using (ui.Row($"{id}_card_{i}").Width(width).Shrink(0f).Pad(14f, 16f).Gap(12f)
				.Bg(CyberTokens.BgSettingCard)
				.Border(1.2f, EgoColor.FromRgba(acc.R, acc.G, acc.B, 140))
				.Chamfer(8f, 4f, 8f, 4f))
			{
				using (ui.Div($"{id}_bar_{i}").Width(4f).Shrink(0f).Bg(acc)
					.Shadow(0f, 0f, 8f, EgoColor.FromRgba(acc.R, acc.G, acc.B, 120)))
				{ }

				using (ui.Column($"{id}_col_{i}").Grow(1f).Gap(5f))
				{
					using (ui.Row($"{id}_top_{i}").Gap(10f).Align(EgoAlign.Center))
					{
						using (ui.Row($"{id}_bdg_{i}").Height(22f).Pad(0f, 8f).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(acc.R, acc.G, acc.B, 34))
							.Border(1f, acc).Radius(4f))
						{
							ui.Label($"{id}_bt_{i}", p.Badge).Bold().FontSize(11f).Color(acc);
						}
						ui.Label($"{id}_hd_{i}", p.Heading).Bold().FontSize(15f).Color(CyberTokens.TextPrimary);
					}

					ui.Label($"{id}_bd_{i}", p.Body).Width(textW).FontSize(13.2f).Color(CyberTokens.TextPrimary);
				}
			}
		}

		// Compliance & Non-Commercial Pledge Card (theme-adaptive!)
		using (ui.Column($"{id}_pledge").Width(width).Shrink(0f).Pad(14f, 18f).Gap(6f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.4f, CyberTokens.Gold)
			.Chamfer(8f, 8f, 8f, 8f))
		{
			using (ui.Row($"{id}_ptr").Gap(8f).Align(EgoAlign.Center))
			{
				CyberIcons.Render(ui, $"{id}_pi", CyberIcon.Scale, 18f, CyberTokens.Gold);
				ui.Label($"{id}_pt", g.ComplianceTitle).Bold().FontSize(14.8f).Color(CyberTokens.Gold);
			}
			ui.Label($"{id}_pb", g.ComplianceBody).Width(MathF.Max(160f, width - 36f)).FontSize(12.6f).Color(CyberTokens.TextMuted);
		}
	}

	private static void RenderReferenceProjectsSection(
		EgoUi ui, string id, State state, float width, Action? onResetParentScroll)
	{
		RenderSectionHeading(
			ui, $"{id}_hdr",
			"参考与致敬项目名录",
			"EgoPro 在规则兼容、牌桌交互、AI 对局、双核叙事与自研 UI 引擎上的架构灵感来源",
			width, CyberTokens.CyanBright, CyberIcon.Star);

		// Group Filter Pills
		using (ui.Row($"{id}_flt").Width(width).Wrap().Gap(8f).Shrink(0f).Align(EgoAlign.Center))
		{
			for (int i = 0; i < OpenSourceCreditsCatalog.ReferenceGroups.Count; i++)
			{
				var f = OpenSourceCreditsCatalog.ReferenceGroups[i];
				bool active = state.ReferenceGroupFilter == f.Key;
				if (CyberPrimitives.OvalPillButton(
					ui, $"{id}_f_{f.Key}", f.Label, f.Key == "all" ? 124f : 168f, 32f,
					activeLime: active, fontSize: 12.2f))
				{
					state.ReferenceGroupFilter = f.Key;
					onResetParentScroll?.Invoke();
				}
			}
		}

		float bodyW = MathF.Max(160f, width - 36f);
		for (int i = 0; i < OpenSourceCreditsCatalog.ReferenceProjects.Count; i++)
		{
			var r = OpenSourceCreditsCatalog.ReferenceProjects[i];
			if (state.ReferenceGroupFilter != "all" && r.GroupKey != state.ReferenceGroupFilter)
				continue;

			EgoColor groupAcc = r.GroupKey switch
			{
				"ocg" => CyberTokens.CyanBright,
				"era" => CyberTokens.Violet,
				_ => CyberTokens.Mint,
			};

			using (ui.Key(i))
			using (ui.Column($"ref_c_{r.Id}").Width(width).Shrink(0f).Pad(14f, 18f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard)
				.Border(1.2f, EgoColor.FromRgba(groupAcc.R, groupAcc.G, groupAcc.B, 145))
				.Chamfer(10f, 4f, 10f, 4f))
			{
				using (ui.Row($"ref_top_{r.Id}").Width(bodyW).Wrap().Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					using (ui.Row($"ref_tl_{r.Id}").Wrap().Gap(8f).Align(EgoAlign.Center))
					{
						ui.Label($"ref_nm_{r.Id}", r.Name).Bold().FontSize(15.8f).Color(CyberTokens.TextPrimary);
						using (ui.Row($"ref_tag_{r.Id}").Height(22f).Pad(0f, 8f).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(groupAcc.R, groupAcc.G, groupAcc.B, 34))
							.Border(1f, groupAcc).Radius(4f))
						{
							ui.Label($"ref_tt_{r.Id}", r.RoleTag).Bold().FontSize(11f).Color(groupAcc);
						}
					}

					using (ui.Row($"ref_tr_{r.Id}").Gap(6f).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.OvalPillButton(ui, $"ref_cp_{r.Id}", "复制地址", 78f, 26f, borderOverride: CyberTokens.SilverBorderDim, fontSize: 11.2f))
						{
							CopyToClipboardSafe(r.UpstreamUrl);
							state.ToastFeedback = $"已复制 {r.Name} 地址：{r.UpstreamUrl}";
						}
						if (CyberPrimitives.OvalPillButton(ui, $"ref_op_{r.Id}", "主页 ↗", 68f, 26f, borderOverride: groupAcc, fontSize: 11.2f))
							OpenUrlSafe(r.UpstreamUrl);
					}
				}

				ui.Label($"ref_au_{r.Id}", $"致谢开发者 / 社区：{r.AuthorsOrCommunity}")
					.Bold().Width(bodyW).FontSize(12.5f).Color(CyberTokens.LimeBright);
				ui.Label($"ref_bd_{r.Id}", r.TributeAndInspiration)
					.Width(bodyW).FontSize(13.2f).Color(CyberTokens.TextPrimary);
				ui.Label($"ref_url_{r.Id}", $"来源参考：{r.UpstreamUrl}")
					.Width(bodyW).FontSize(11.5f).Color(CyberTokens.TextDim);
			}
		}
	}

	private static void RenderLicensesSection(
		EgoUi ui, string id, State state, float width, Action? onResetParentScroll)
	{
		RenderSectionHeading(
			ui, $"{id}_hdr",
			"开源软件许可证完整清单",
			"点击任意组件卡片或「查阅许可证全文」，即可在游戏内检视标准版权声明与完整许可证条款",
			width, CyberTokens.Mint, CyberIcon.BookOpen);

		// License Category Filter Pills
		using (ui.Row($"{id}_flt").Width(width).Wrap().Gap(8f).Shrink(0f).Align(EgoAlign.Center))
		{
			for (int i = 0; i < OpenSourceCreditsCatalog.LicenseCategories.Count; i++)
			{
				var f = OpenSourceCreditsCatalog.LicenseCategories[i];
				bool active = state.LicenseCategoryFilter == f.Key;
				if (CyberPrimitives.OvalPillButton(
					ui, $"{id}_lf_{f.Key}", f.Label, f.Key == "all" ? 116f : 158f, 32f,
					activeLime: active, fontSize: 12.2f))
				{
					state.LicenseCategoryFilter = f.Key;
					onResetParentScroll?.Invoke();
				}
			}
		}

		float bodyW = MathF.Max(160f, width - 36f);
		for (int i = 0; i < OpenSourceCreditsCatalog.Licenses.Count; i++)
		{
			var lic = OpenSourceCreditsCatalog.Licenses[i];
			if (state.LicenseCategoryFilter != "all" && lic.CategoryKey != state.LicenseCategoryFilter)
				continue;

			EgoColor spdxCol = ResolveSpdxBadgeColor(lic.SpdxIdentifier, lic.IsBundledRuntime);

			using (ui.Key(i))
			{
				using var card = ui.Column($"lic_c_{lic.Id}").Width(width).Shrink(0f).Pad(14f, 18f).Gap(5f)
					.Bg(CyberTokens.BgSettingCard)
					.Border(1.2f, CyberTokens.SilverBorderDim)
					.Chamfer(8f, 8f, 8f, 8f)
					.Interactive();

				bool hov = card.Result().Hovered;
				if (hov)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
					st.Background = CyberTokens.BgSettingCardHover;
					st.BorderColor = CyberTokens.LimeBright;
					st.BorderWidth = 1.6f;
				}

				using (ui.Row($"lic_t_{lic.Id}").Width(bodyW).Wrap().Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					using (ui.Row($"lic_tl_{lic.Id}").Wrap().Gap(8f).Align(EgoAlign.Center))
					{
						ui.Label($"lic_nm_{lic.Id}", lic.Name).Bold().FontSize(15.5f).Color(hov ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
						ui.Label($"lic_ver_{lic.Id}", lic.VersionOrScope).FontSize(12f).Color(CyberTokens.TextMuted);
					}

					using (ui.Row($"lic_spdx_{lic.Id}").Height(24f).Pad(0f, 10f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(spdxCol.R, spdxCol.G, spdxCol.B, 34))
						.Border(1.1f, spdxCol).Radius(12f))
					{
						ui.Label($"lic_spt_{lic.Id}", lic.SpdxIdentifier).Bold().FontSize(11.5f).Color(spdxCol);
					}
				}

				ui.Label($"lic_cp_{lic.Id}", lic.CopyrightHolder)
					.Width(bodyW).FontSize(12.2f).Color(CyberTokens.CyanBright);
				ui.Label($"lic_us_{lic.Id}", lic.UsageInEgoPro)
					.Width(bodyW).FontSize(12.8f).Color(CyberTokens.TextPrimary);

				using (ui.Row($"lic_bot_{lic.Id}").Width(bodyW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label($"lic_cat_{lic.Id}", $"[{lic.CategoryLabel}]  {lic.UpstreamUrl}")
						.FontSize(11.4f).Color(CyberTokens.TextDim);
					ui.Label($"lic_act_{lic.Id}", "查阅许可证全文 ▸")
						.Bold().FontSize(12.2f).Color(hov ? EgoColor.White : CyberTokens.LimeBright);
				}

				if (card.Clicked())
				{
					state.SelectedLicenseId = lic.Id;
					state.ToastFeedback = "";
					state.LicenseModalScroll.ResetScroll();
				}
			}
		}
	}

	private static void RenderSectionHeading(EgoUi ui, string id, string title, string subtitle, float width, EgoColor accent, CyberIcon icon = CyberIcon.None)
	{
		using (ui.Column(id).Width(width).Shrink(0f).Pad(6f, 2f).Gap(3f))
		{
			using (ui.Row($"{id}_r").Gap(8f).Align(EgoAlign.Center))
			{
				using (ui.Div($"{id}_bar").Size(4f, 20f).Shrink(0f).Bg(accent)) { }
				if (icon != CyberIcon.None)
					CyberIcons.Render(ui, $"{id}_ic", icon, 18f, accent);
				ui.Label($"{id}_t", title).Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary);
			}
			ui.Label($"{id}_s", subtitle).Width(MathF.Max(160f, width - 12f)).FontSize(12.4f).Color(CyberTokens.TextMuted);
		}
	}

	/// <summary>
	/// 渲染居中高对比度「开源许可证全文检视弹窗」（内置独立 <see cref="EgoClampedScroll"/>，完全阻断底部滚轮穿透）。
	/// </summary>
	public static void RenderLicenseDetailModal(
		EgoUi ui,
		EgoGuiCanvasHost host,
		State state,
		string idPrefix = "lic_modal",
		int zIndex = 114)
	{
		var entry = OpenSourceCreditsCatalog.FindLicenseById(state.SelectedLicenseId);
		if (entry is null)
		{
			state.SelectedLicenseId = "";
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float boxW = Math.Clamp(vpW - 56f, 320f, 860f);
		float boxH = Math.Clamp(vpH - 56f, 280f, 660f);
		float boxX = (vpW - boxW) * 0.5f;
		float boxY = (vpH - boxH) * 0.5f;

		// Fullscreen Backdrop Scrim (blocks pointer & clicks outside close modal)
		using (var scrim = ui.Div($"{idPrefix}_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(zIndex)
			.Bg(EgoColor.FromRgba(2, 5, 12, 224))
			.Interactive().CapturePointer())
		{
			if (scrim.Clicked())
			{
				state.CloseOverlayIfOpen();
				return;
			}
		}

		EgoColor spdxCol = ResolveSpdxBadgeColor(entry.SpdxIdentifier, entry.IsBundledRuntime);

		using (ui.Column($"{idPrefix}_box")
			.Position(EgoPosition.Fixed).Inset(boxY, boxX).Size(boxW, boxH).ZIndex(zIndex + 1)
			.Pad(18f, 22f).Gap(10f)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 100f)
			.Border(1.8f, CyberTokens.CyanBright)
			.Chamfer(16f, 8f, 16f, 8f)
			.Shadow(0f, 12f, 44f, EgoColor.FromRgba(0, 0, 0, 235))
			.CapturePointer())
		{
			CyberPrimitives.TechCornerBrackets(ui, $"{idPrefix}_br", boxW, boxH, CyberTokens.LimeBright);
			float innerW = boxW - 44f;

			// Header
			using (ui.Row($"{idPrefix}_hdr").Width(innerW).Height(40f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				using (ui.Row($"{idPrefix}_hl").Gap(10f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
				{
					ui.Label($"{idPrefix}_nm", entry.Name).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
					using (ui.Row($"{idPrefix}_sp").Height(24f).Pad(0f, 10f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(spdxCol.R, spdxCol.G, spdxCol.B, 38))
						.Border(1.2f, spdxCol).Radius(12f))
					{
						ui.Label($"{idPrefix}_spt", entry.SpdxIdentifier).Bold().FontSize(11.5f).Color(spdxCol);
					}
				}

				if (CyberPrimitives.CircleCloseButton(ui, $"{idPrefix}_x", 36f))
				{
					state.CloseOverlayIfOpen();
					return;
				}
			}

			CyberPrimitives.CyanGlowDivider(ui, $"{idPrefix}_div", innerW);

			// Metadata & Utility Actions Strip
			using (ui.Column($"{idPrefix}_meta").Width(innerW).Shrink(0f).Pad(10f, 12f).Gap(4f)
				.Bg(EgoColor.FromRgba(5, 10, 18, 224))
				.Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
			{
				ui.Label($"{idPrefix}_m1", $"组件范围：{entry.VersionOrScope}   |   分类：{entry.CategoryLabel}")
					.Width(innerW - 24f).FontSize(12.2f).Color(CyberTokens.TextMuted);
				ui.Label($"{idPrefix}_m2", entry.CopyrightHolder)
					.Bold().Width(innerW - 24f).FontSize(12.5f).Color(CyberTokens.CyanBright);
				ui.Label($"{idPrefix}_m3", $"用途说明：{entry.UsageInEgoPro}")
					.Width(innerW - 24f).FontSize(12.5f).Color(CyberTokens.TextPrimary);

				using (ui.Row($"{idPrefix}_acts").Width(innerW - 24f).Wrap().Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label($"{idPrefix}_url", entry.UpstreamUrl).FontSize(11.5f).Color(CyberTokens.TextDim);

					using (ui.Row($"{idPrefix}_btns").Gap(8f).Align(EgoAlign.Center))
					{
						if (!string.IsNullOrEmpty(state.ToastFeedback))
							ui.Label($"{idPrefix}_ok", "✓ " + state.ToastFeedback).Bold().FontSize(11.8f).Color(CyberTokens.LimeBright);

						if (CyberPrimitives.OvalPillButton(ui, $"{idPrefix}_cp_txt", "复制许可证全文", 122f, 28f, borderOverride: CyberTokens.Lime, fontSize: 11.8f))
						{
							CopyToClipboardSafe(entry.FullLicenseText);
							state.ToastFeedback = "已复制完整许可证文本";
						}
						if (CyberPrimitives.OvalPillButton(ui, $"{idPrefix}_open_u", "上游仓库 ↗", 96f, 28f, borderOverride: CyberTokens.CyanBright, fontSize: 11.8f))
							OpenUrlSafe(entry.UpstreamUrl);
					}
				}
			}

			// Clamped Scrollable Verbatim License Text Well
			float scrollBoxH = MathF.Max(110f, boxH - 252f);
			using (ui.Column($"{idPrefix}_well").Width(innerW).Height(scrollBoxH).Shrink(0f).Pad(10f, 12f)
				.Bg(EgoColor.FromRgba(4, 8, 15, 246))
				.Border(1.2f, CyberTokens.CyanHairline).Radius(5f))
			{
				EgoClampedScroll.Render(
					ui,
					host,
					$"{idPrefix}_scr",
					state.LicenseModalScroll,
					innerW - 24f,
					scrollBoxH - 20f,
					(u, cw) =>
					{
						u.Label($"{idPrefix}_full", entry.FullLicenseText)
							.Width(MathF.Max(140f, cw - 8f))
							.FontSize(13f)
							.Color(CyberTokens.TextPrimary);
					},
					wheelStepPx: 48f,
					acceptUnconsumedGlobalWheel: true);
			}

			// Footer Close Button
			using (ui.Row($"{idPrefix}_foot").Width(innerW).Height(38f).Shrink(0f).Justify(EgoJustify.End).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, $"{idPrefix}_done", "返回名录", 164f, 36f, primary: true, fontSize: 13.2f, keyHint: "ESC"))
					state.CloseOverlayIfOpen();
			}
		}
	}

	private static EgoColor ResolveSpdxBadgeColor(string spdx, bool isBundledRuntime)
	{
		if (!isBundledRuntime)
			return CyberTokens.Violet;
		if (spdx.Contains("Public Domain", StringComparison.OrdinalIgnoreCase) || spdx.Contains("blessing", StringComparison.OrdinalIgnoreCase))
			return CyberTokens.Gold;
		if (spdx.Contains("Apache", StringComparison.OrdinalIgnoreCase) || spdx.Contains("FTL", StringComparison.OrdinalIgnoreCase))
			return CyberTokens.CyanBright;
		return CyberTokens.Mint;
	}

	private static void CopyToClipboardSafe(string text)
	{
		if (Engine.IsEditorHint() || string.IsNullOrEmpty(text))
			return;
		DisplayServer.ClipboardSet(text);
	}

	private static void OpenUrlSafe(string rawUrl)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(rawUrl))
			return;
		foreach (string part in rawUrl.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (part.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				OS.ShellOpen(part);
				break;
			}
		}
	}
}
