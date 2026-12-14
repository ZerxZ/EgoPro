using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 赛博电竞主界面与大厅可复用组件库（纯 EgoGui 即时模式组件，零第三方版权资产）：
/// 包含：
/// - <see cref="HeroNavButton"/>（主界面左侧主题色竖条导航项：DUEL / DECK / SOLO / BYOD）
/// - <see cref="LimeHeroCtaButton"/>（底部宽幅主题色斜切主行动按钮：DUEL / 玩 / 开始挑战）
/// - <see cref="BannerFeatureCard"/>（单人模式 / 故事传送门横幅方卡）
/// - <see cref="ProgressMilestoneRow"/>（任务与里程碑水平进度条 + 右侧奖励方盒）
/// - <see cref="ChapterTimelineNode"/>（章节推进横轨上的斜切节点卡片，带星级/完成钩/头像锚点）
/// - <see cref="TopIconAction"/>（顶栏紧凑图标+文字操作按钮，可选红点计数徽章）
/// - <see cref="AlertBadge"/>（圆形红点 / 数字提醒徽章）
/// </summary>
public static class CyberLobbyWidgets
{
	public static void AlertBadge(EgoUi ui, string id, string text = "!", float size = 22f)
	{
		using (ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.CrimsonStripe)
			.Border(1.4f, EgoColor.FromHex("#FF9AA8"))
			.Radius(size * 0.5f)
			.Shadow(0f, 0f, 8f, EgoColor.FromRgba(235, 52, 72, 160)))
		{
			ui.Label($"{id}_t", text).Bold().FontSize(text.Length <= 1 ? size * 0.56f : size * 0.46f).Color(EgoColor.White);
		}
	}

	/// <summary>主界面顶部右侧紧凑矢量 SVG 图标动作（如 任务 / 角色 / 热载 / 观战 / 致谢 / 设置 / 副菜单）。</summary>
	public static bool TopIconAction(
		EgoUi ui,
		string id,
		CyberIcon icon,
		string label,
		float width = 68f,
		bool active = false,
		string? badgeText = null)
	{
		using var box = ui.Column(id).Size(width, 50f).Shrink(0f).Gap(3f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
			.Border(active ? 1.4f : 1f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(6f)
			.Interactive();

		bool hov = box.Result().Hovered;
		if (hov && !active)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(box.NodeIndex).Style;
			st.Background = CyberTokens.PanelGlassHover;
			st.BorderColor = CyberTokens.CyanBright;
		}

		EgoColor col = active ? CyberTokens.LimeBright : (hov ? CyberTokens.AccentBright : CyberTokens.TextPrimary);
		CyberIcons.Render(ui, $"{id}_ico", icon, 19f, col);
		ui.Label($"{id}_l", label).Bold().FontSize(10.5f).Color(active ? CyberTokens.LimeBright : CyberTokens.TextMuted);

		if (!string.IsNullOrEmpty(badgeText))
		{
			using (ui.Div($"{id}_bw").Position(EgoPosition.Absolute).Inset(-4f, width - 16f).Size(18f, 18f))
				AlertBadge(ui, $"{id}_b", badgeText, 18f);
		}

		return box.Clicked();
	}

	/// <summary>主界面顶部右侧紧凑文字图标动作（兼容重载）。</summary>
	public static bool TopIconAction(
		EgoUi ui,
		string id,
		string glyph,
		string label,
		float width = 68f,
		bool active = false,
		string? badgeText = null)
	{
		using var box = ui.Column(id).Size(width, 50f).Shrink(0f).Gap(2f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
			.Border(active ? 1.4f : 1f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(6f)
			.Interactive();

		bool hov = box.Result().Hovered;
		if (hov && !active)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(box.NodeIndex).Style;
			st.Background = CyberTokens.PanelGlassHover;
			st.BorderColor = CyberTokens.CyanBright;
		}

		EgoColor col = active ? CyberTokens.LimeBright : (hov ? CyberTokens.AccentBright : CyberTokens.TextPrimary);
		ui.Label($"{id}_g", glyph).Bold().FontSize(18f).Color(col);
		ui.Label($"{id}_l", label).Bold().FontSize(10.5f).Color(active ? CyberTokens.LimeBright : CyberTokens.TextMuted);

		if (!string.IsNullOrEmpty(badgeText))
		{
			using (ui.Div($"{id}_bw").Position(EgoPosition.Absolute).Inset(-4f, width - 16f).Size(18f, 18f))
				AlertBadge(ui, $"{id}_b", badgeText, 18f);
		}

		return box.Clicked();
	}

	/// <summary>主界面左侧大字号导航项（左侧 3.5px 竖条 + 大号主标题 + 中文副标 + 可选红点 / 自定义高度与强调色）。</summary>
	public static bool HeroNavButton(
		EgoUi ui,
		string id,
		string titleEn,
		string subtitleCn,
		float width,
		bool emphasized = false,
		string? alertBadge = null,
		float? customHeight = null,
		EgoColor? accentOverride = null)
	{
		float height = customHeight ?? (emphasized ? 60f : 44f);
		EgoColor accentBar = accentOverride ?? CyberTokens.LimeBright;
		EgoColor accentIdle = accentOverride ?? CyberTokens.Lime;
		using var row = ui.Row(id).Size(width, height).Shrink(0f).Pad(4f, 10f).Gap(11f)
			.Align(EgoAlign.Center)
			.Bg(emphasized ? CyberTokens.PanelGlass : CyberTokens.PanelGlass.WithAlpha(CyberTokens.IsLight ? 0.78f : 0.45f))
			.Border(1f, emphasized ? accentBar.WithAlpha(0.70f) : CyberTokens.SilverBorderDim.WithAlpha(0.55f))
			.Chamfer(0f, 10f, 0f, 0f)
			.Interactive();

		bool hov = row.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = CyberTokens.LimeSelectedTint;
			st.BorderColor = accentBar;
			st.BorderWidth = 1.6f;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, accentBar.WithAlpha(0.45f));
		}

		// Optional alert dot on the far left
		if (!string.IsNullOrEmpty(alertBadge))
			AlertBadge(ui, $"{id}_al", alertBadge, 20f);

		// Signature vertical accent bar
		using (ui.Div($"{id}_vbar").Size(hov || emphasized ? 4f : 3f, MathF.Max(22f, height - 18f)).Shrink(0f)
			.Bg(hov || emphasized ? accentBar : accentIdle)
			.Shadow(0f, 0f, hov ? 10f : 4f, accentBar.WithAlpha(0.55f)))
		{ }

		float titleFz = emphasized ? (height >= 54f ? 22f : 19f) : 19.5f;
		using (ui.Row($"{id}_txts").Grow(1f).MinWidth(0f).Gap(9f).Align(EgoAlign.Center))
		{
			ui.Label($"{id}_en", titleEn).Bold().FontSize(titleFz).Shrink(0f).NoWrap()
				.Color(hov ? accentBar : CyberTokens.TextPrimary);
			ui.Label($"{id}_cn", subtitleCn).Bold().FontSize(emphasized ? 12.6f : 12.0f).Grow(1f).MinWidth(0f).Ellipsis(1)
				.Color(hov ? CyberTokens.TextPrimary : CyberTokens.TextMuted);
		}

		if (hov)
			CyberIcons.Render(ui, $"{id}_arr", CyberIcon.ChevronRight, 17f, accentBar);

		return row.Clicked();
	}

	/// <summary>宽幅斜切主行动按钮。</summary>
	public static bool LimeHeroCtaButton(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height = 56f,
		float fontSize = 22f)
	{
		using var btn = ui.Row(id).Size(width, height).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.Accent).Grad(ui, CyberTokens.AccentDark, 115f)
			.Border(1f, MainLobbyViews.Sky)
			.Chamfer(0f, 0f, 12f, 0f).Radius(7f)
			.Shadow(0f, 3f, 8f, MainLobbyViews.Shade)
			.Overflow(EgoOverflow.Hidden)
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.AccentHover;
			st.BorderColor = EgoColor.White;
			st.Shadow = new EgoShadow(0f, 0f, 30f, 0f, CyberTokens.LimeGlow);
		}

		// Subtle inner geometric accent stripes left & right
		using (ui.Div($"{id}_lacc").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(24f, height)
			.Bg(EgoColor.FromRgba(255, 255, 255, 34)).Chamfer(0f, 18f, 0f, 0f))
		{ }
		using (ui.Div($"{id}_racc").Position(EgoPosition.Absolute).Inset(0f, MathF.Max(0f, width - 24f)).Size(24f, height)
			.Bg(EgoColor.FromRgba(0, 0, 0, 28)).Chamfer(18f, 0f, 0f, 0f))
		{ }

		ui.Label($"{id}_lbl", label).Bold().FontSize(fontSize).Color(CyberTokens.LimeTextDark);
		return btn.Clicked();
	}

	/// <summary>单人模式 / 故事传送门横幅卡片（顶部卡名条 + 主体渐层/卡图展区 + 主题色选中高亮）。</summary>
	public static bool BannerFeatureCard(
		EgoUi ui,
		string id,
		string title,
		string subtitle,
		float width,
		float height,
		EgoColor accentTop,
		EgoColor accentBot,
		ulong artTexId = 0UL,
		bool selected = false,
		string? tag = null,
		bool hasAlert = false)
	{
		using var card = ui.Column(id).Size(width, height).Shrink(0f).Pad(0f).Gap(0f)
			.Bg(CyberTokens.BgBlackBtn)
			.Border(selected ? 2.4f : 1.3f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Chamfer(10f, 10f, 10f, 10f)
			.Overflow(EgoOverflow.Hidden)
			.Interactive();

		bool hov = card.Result().Hovered;
		if (selected || hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.BorderWidth = selected ? 2.6f : 2.0f;
			st.BorderColor = CyberTokens.LimeBright;
			st.Shadow = new EgoShadow(0f, 0f, 18f, 0f, CyberTokens.LimeGlow);
		}

		// Top header strip
		const float hdrH = 30f;
		using (ui.Row($"{id}_h").Size(width, hdrH).Pad(0f, hasAlert ? 32f : 10f, 0f, 10f).Gap(8f).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(selected ? CyberTokens.Accent : CyberTokens.BgHeaderBar))
		{
			ui.Label($"{id}_t", title).Bold().FontSize(13f)
				.Color(selected ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary).Grow(1f).MinWidth(0).Ellipsis(1);
			if (!string.IsNullOrEmpty(tag) && width >= 340f)
				ui.Label($"{id}_tg", tag).Bold().FontSize(10.5f).Ellipsis(1)
					.Color(selected ? CyberTokens.LimeTextDark : CyberTokens.CyanBright);
		}

		// Visual banner canvas
		float bodyH = MathF.Max(48f, height - hdrH);
		using (ui.Row($"{id}_b").Size(width, bodyH).Pad(8f, 12f).Gap(10f).Align(EgoAlign.Center)
			.Bg(EgoColor.Lerp(CyberTokens.BgSettingCard, accentTop, 0.045f))
			.Grad(ui, EgoColor.Lerp(CyberTokens.BgModalBot, accentBot, 0.07f), 135f)
			.Overflow(EgoOverflow.Hidden))
		{
			if (artTexId != 0UL)
			{
				float ah = Math.Clamp(bodyH - 20f, 42f, MathF.Max(42f, width * 0.64f));
				float aw = MathF.Floor(ah * 0.72f);
				using (ui.Div($"{id}_af").Size(aw + 4f, ah + 4f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgVoid).Border(1.2f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorder).Radius(4f))
				{
					ui.Image($"{id}_ai", artTexId).Size(aw, ah);
				}
			}
			else
			{
				// Procedural geometric emblem when no art texture is loaded yet
				using (ui.Row($"{id}_em").Size(44f, 44f).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgInputDark).Border(1.4f, CyberTokens.CyanBright)
					.Chamfer(10f, 10f, 10f, 10f))
				{
					CyberIcons.Render(ui, $"{id}_emg", CyberIcon.Sparkles, 22f, CyberTokens.LimeBright);
				}
			}

			if (!string.IsNullOrWhiteSpace(subtitle))
			{
				float txtW = MathF.Max(60f, width - (artTexId != 0UL ? (MathF.Min(bodyH - 20f, width * 0.64f) * 0.72f + 38f) : 82f));
				ui.Label($"{id}_sub", subtitle).Width(txtW).FontSize(12f).Color(CyberTokens.TextPrimary);
			}
		}

		if (hasAlert)
		{
			using (ui.Div($"{id}_alw").Position(EgoPosition.Absolute).Inset(4f, width - 22f).Size(18f, 18f))
				AlertBadge(ui, $"{id}_al", "!", 18f);
		}

		return card.Clicked();
	}

	/// <summary>任务倒计时、进度条和奖励。</summary>
	public static bool ProgressMilestoneRow(
		EgoUi ui,
		string id,
		string title,
		int current,
		int target,
		string rewardGlyph,
		string rewardText,
		string rightMeta,
		float width,
		bool claimed = false)
	{
		bool completed = current >= target && target > 0;
		bool claimable = completed && !claimed;
		float ratio = target > 0 ? Math.Clamp((float)current / target, 0f, 1f) : 0f;

		using var card = ui.Column(id).Width(width).Shrink(0f).Pad(0f).Gap(0f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(claimable ? 1.8f : 1.2f, claimable ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim)
			.Radius(4f)
			.Interactive();

		if (claimable)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 3f, 8f, 0f, MainLobbyViews.Shade);
		}

		// Top Steel Title Header
		using (ui.Row($"{id}_hdr").Width(width).Height(36f).Pad(0f, 14f).Gap(8f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSubmenuRow))
		{
			using (ui.Row($"{id}_hl").Gap(8f).Align(EgoAlign.Center).Grow(1f))
			{
				if (claimable)
					AlertBadge(ui, $"{id}_dot", "✓", 18f);
				else if (!completed)
					AlertBadge(ui, $"{id}_dot", "!", 18f);
				ui.Label($"{id}_t", $"{title} ({Math.Min(current, target)}/{target})").Bold().FontSize(14f).Color(CyberTokens.TextPrimary).MinWidth(0f).Ellipsis().MaxLines(1);
			}
			if (!string.IsNullOrWhiteSpace(rightMeta))
				ui.Label($"{id}_rm", rightMeta).FontSize(12f).Color(claimable ? CyberTokens.LimeBright : CyberTokens.TextMuted);
		}

		// Bottom Progress Track + Right Reward Box
		float bodyH = 74f;
		float rewardW = MathF.Min(width * 0.62f, MathF.Max(132f, ui.MeasureText(rewardText.AsSpan(), 12.5f, bold: true).X + 42f));
		float trackW = MathF.Max(12f, width - rewardW - 56f);
		using (ui.Row($"{id}_body").Width(width).Height(bodyH).Pad(10f, 20f).Gap(16f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			// Left glowing milestone rail
			using (ui.Div($"{id}_rail_wrap").Size(trackW, 24f).Shrink(0f))
			{
				using (ui.Div($"{id}_rail_bg").Position(EgoPosition.Absolute).Inset(10f, 8f).Size(MathF.Max(10f, trackW - 8f), 4f)
					.Bg(CyberTokens.RailTrackBg).Radius(2f))
				{ }

				float fillW = MathF.Max(0f, (trackW - 8f) * ratio);
				if (fillW > 1f)
				{
					using (ui.Div($"{id}_rail_fg").Position(EgoPosition.Absolute).Inset(9.5f, 8f).Size(fillW, 5f)
						.Bg(CyberTokens.Lime).Grad(ui, CyberTokens.LimeBright, 0f).Radius(2.5f)
						.Shadow(0f, 0f, 10f, CyberTokens.LimeGlow))
					{ }
				}

				// Starting circle node
				using (ui.Div($"{id}_node0").Position(EgoPosition.Absolute).Inset(4f, 0f).Size(16f, 16f)
					.Bg(ratio > 0f ? CyberTokens.LimeBright : CyberTokens.SilverBorder).Radius(8f))
				{ }
			}

			// Right Reward Box (glows accent when claimable!)
			using (ui.Column($"{id}_rew").Size(rewardW, 56f).Shrink(0f).Pad(0f).Gap(0f)
				.Bg(CyberTokens.BgSubmenuPanel)
				.Border(claimable ? 2f : 1.2f, claimable ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
				.Chamfer(6f, 6f, 6f, 6f)
				.Shadow(0f, 0f, claimable ? 14f : 0f, CyberTokens.LimeGlow))
			{
				using (ui.Row($"{id}_rw_h").Size(rewardW, 23f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(claimable ? CyberTokens.Accent : CyberTokens.BgTabInactive))
				{
					ui.Label($"{id}_rw_ht", claimed ? ViewText.Get("ui.components.cyber_lobby_widgets.progress_milestone_row") : (claimable ? ViewText.Get("ui.components.cyber_lobby_widgets.progress_milestone_row.2") : $"{target}"))
						.Bold().FontSize(10.5f).Color(claimable ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary);
				}
				using (ui.Row($"{id}_rw_b").Grow(1f).Gap(6f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					CyberIcon rwIcon = ResolveGlyphIcon(rewardGlyph);
					CyberIcons.Render(ui, $"{id}_rw_g", rwIcon, 16f, claimable ? CyberTokens.LimeBright : CyberTokens.CyanBright);
					ui.Label($"{id}_rw_v", rewardText).Bold().FontSize(12.5f).Color(CyberTokens.TextPrimary).MinWidth(0f).Ellipsis().MaxLines(1);
				}
			}
		}

		return claimable && card.Clicked();
	}

	/// <summary>单人章节推进横轨上的节点卡（对齐参考图 7/8：剧情 / 练习 / 决斗节点 + 难度星级 + 主题色激活边 + 完成对勾）。</summary>
	public static bool ChapterTimelineNode(
		EgoUi ui,
		string id,
		string kindLabel,
		string glyph,
		int difficultyStars,
		bool selected,
		bool completed,
		ulong playerAvatarTexId = 0UL,
		float width = 108f,
		float height = 148f)
	{
		using var node = ui.Column(id).Size(width, height).Shrink(0f).Pad(0f).Gap(0f)
			.Bg(selected ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass)
			.Border(selected ? 2.4f : 1.4f, selected ? CyberTokens.LimeBright : (completed ? CyberTokens.Lime : CyberTokens.SilverBorderDim))
			.Chamfer(0f, 12f, 0f, 12f)
			.Interactive();

		bool hov = node.Result().Hovered;
		if (selected || hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(node.NodeIndex).Style;
			st.BorderColor = CyberTokens.LimeBright;
			st.BorderWidth = 2.6f;
			st.Shadow = new EgoShadow(0f, 0f, 18f, 0f, CyberTokens.LimeGlow);
		}

		// Top Kind Header Bar
		using (ui.Row($"{id}_top").Size(width, 26f).Pad(0f, 8f).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(selected ? CyberTokens.Accent : CyberTokens.BgTabInactive))
		{
			ui.Label($"{id}_k", kindLabel).Bold().FontSize(12f)
				.Color(selected ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary);
			if (difficultyStars > 0)
			{
				EgoColor stCol = selected ? CyberTokens.LimeTextDark : CyberTokens.Gold;
				using (ui.Row($"{id}_st_r").Gap(2f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, $"{id}_sti", CyberIcon.Star, 11f, stCol);
					ui.Label($"{id}_st", difficultyStars.ToString()).Bold().FontSize(11f).Color(stCol);
				}
			}
		}

		// Center Large Vector Emblem
		using (ui.Column($"{id}_mid").Grow(1f).Width(width).Justify(EgoJustify.Center).Align(EgoAlign.Center))
		{
			CyberIcon nodeIcon = ResolveGlyphIcon(glyph);
			CyberIcons.Render(ui, $"{id}_g", nodeIcon, 36f,
				selected ? CyberTokens.LimeBright : (completed ? CyberTokens.CyanBright : CyberTokens.TextMuted));
		}

		// Bottom-Right Completed Checkmark Badge
		if (completed)
		{
			using (ui.Row($"{id}_chk").Position(EgoPosition.Absolute).Inset(height - 26f, width - 26f).Size(22f, 22f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.LimeTextDark).Border(1.6f, CyberTokens.LimeBright).Radius(11f))
			{
				CyberIcons.Render(ui, $"{id}_chkt", CyberIcon.Check, 13f, CyberTokens.LimeBright);
			}
		}

		// Bottom-Left Player Avatar Marker on the active selected node (matches Reference Images 7 & 8!)
		if (selected && playerAvatarTexId != 0UL)
		{
			using (ui.Div($"{id}_av").Position(EgoPosition.Absolute).Inset(height - 34f, -8f).Size(36f, 36f).Pad(2f)
				.Bg(CyberTokens.BgBlackBtn).Border(1.6f, CyberTokens.LimeBright)
				.Chamfer(8f, 8f, 8f, 8f).Overflow(EgoOverflow.Hidden))
			{
				ui.Image($"{id}_avi", playerAvatarTexId).Size(32f, 32f);
			}
		}

		return node.Clicked();
	}

	private static CyberIcon ResolveGlyphIcon(string glyph) => (glyph ?? "").Trim() switch
	{
		"📖" or "story" or "book" => CyberIcon.BookOpen,
		"⚔" or "duel" or "practice" or "swords" => CyberIcon.Swords,
		"👑" or "boss" or "crown" => CyberIcon.Crown,
		"🎓" or "tutorial" or "edu" => CyberIcon.GraduationCap,
		"▤" or "deck" or "layers" => CyberIcon.Layers,
		"♥" or "heart" => CyberIcon.Heart,
		"★" or "star" => CyberIcon.Star,
		"✦" or "sparkles" => CyberIcon.Sparkles,
		_ => CyberIcon.Gem,
	};
}
