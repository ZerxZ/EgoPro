using EgoGui.Core;
using EgoGui.Widgets;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 多主题可复用组件库（融合 EgoGui HeroUI v3 原语与电竞斜切美学，零第三方素材）：
/// 包含圆形返回/关闭/图标球、45° 主题强调斜切按钮、椭圆胶囊、左侧分类栏、右侧副菜单行、
/// 设置页主题滑块卡 / 值选择卡 / 物理弹簧开关卡、主题外观工坊选择墙、快捷键帽（Kbd）、
/// 居中满高单选列表弹窗（RadioSheet）与科技角标确认框。
/// </summary>
public static class CyberPrimitives
{
	public readonly record struct RadioOption(string Key, string Label, string? SubHint = null);

	// =========================================================================
	// 1. Circular Buttons, Glowing HUD Orbs & Theme Swatch Pills
	// =========================================================================

	public static void KeyCap(EgoUi ui, string id, string keyText, EgoSize size = EgoSize.Sm) =>
		EgoKbd.Key(ui, id, keyText, size);

	/// <summary>顶栏/工具条紧凑 3 色主题色板切换胶囊（显示当前主题 3 色圆点与名称，点击循环或打开主题工坊）。</summary>
	public static bool ThemeQuickPill(EgoUi ui, string id, float height = 36f)
	{
		EgoProThemePalette cur = EgoProThemes.Current;
		using var pill = ui.Row(id).Height(height).Pad(0f, 12f).Gap(7f).Shrink(0f)
			.Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn)
			.Border(1f, CyberTokens.SilverBorderDim)
			.Radius(7f)
			.HoverScale(1.02f).ActiveScale(0.97f).Transition(0.14f, EgoEase.OutCubic)
			.Interactive();

		bool hov = pill.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(pill.NodeIndex).Style;
			st.Background = CyberTokens.BgBlackBtnHover;
			st.BorderColor = CyberTokens.AccentBright;
			st.Shadow = new EgoShadow(0f, 0f, 10f, 0f, CyberTokens.AccentGlow);
		}

		// 3-dot live theme swatch preview
		using (ui.Row($"{id}_sw").Gap(3f).Align(EgoAlign.Center))
		{
			using (ui.Div($"{id}_s1").Size(8f, 8f).Radius(4f).Bg(cur.BgCyberTop).Border(1f, CyberTokens.SilverBorder)) { }
			using (ui.Div($"{id}_s2").Size(8f, 8f).Radius(4f).Bg(cur.Accent)) { }
			using (ui.Div($"{id}_s3").Size(8f, 8f).Radius(4f).Bg(cur.CyanRule)) { }
		}

		ui.Label($"{id}_nm", cur.Name).Bold().FontSize(12.2f).Color(hov ? CyberTokens.AccentBright : CyberTokens.TextPrimary);
		return pill.Clicked();
	}

	/// <summary>设置页可视化「主题外观工坊」卡片网格（带实时双色预览条、3 色色板、使用状态与勾选高亮）。</summary>
	public static bool ThemePresetGrid(EgoUi ui, string id, float width, out string? pickedThemeId)
	{
		pickedThemeId = null;
		IReadOnlyList<EgoProThemePalette> presets = EgoProThemes.Presets;
		string activeId = EgoProThemes.ActiveId;

		float minCard = MathF.Max(184f, ui.MeasureText("晴空蓝主题预览".AsSpan(), 14f, bold: true).X + 52f);
		const float gap = 10f;
		int cols = Math.Clamp((int)((width + gap) / (minCard + gap)), 1, 4);
		float cardW = MathF.Floor((width - gap * (cols - 1)) / cols);

		using (ui.Column(id).Width(width).Gap(10f).Shrink(0f))
		{
			using (ui.Row($"{id}_hdr").Width(width).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				using (ui.Row($"{id}_hl").Gap(8f).Align(EgoAlign.Center))
				{
					CyberIcons.Render(ui, $"{id}_ico", CyberIcon.Sparkles, 18f, CyberTokens.AccentBright);
					ui.Label($"{id}_t", ViewText.Get("ui.components.cyber_primitives.theme_preset_grid")).Bold().FontSize(16f).Color(CyberTokens.TextPrimary);
				}
				EgoBadge.Text(ui, $"{id}_cur", ViewText.Format("ui.components.cyber_primitives.theme_preset_grid.false", ("name", EgoProThemes.Current.Name)), EgoStatusIntent.Info, solid: false, size: EgoSize.Sm);
			}

			int rows = (presets.Count + cols - 1) / cols;
			for (int r = 0; r < rows; r++)
			{
				using (ui.Row($"{id}_r_{r}").Width(width).Gap(gap).Shrink(0f))
				{
					for (int c = 0; c < cols; c++)
					{
						int idx = r * cols + c;
						if (idx >= presets.Count)
							break;

						EgoProThemePalette p = presets[idx];
						bool selected = string.Equals(p.Id, activeId, StringComparison.OrdinalIgnoreCase);

						using var card = ui.Column($"{id}_p_{idx}")
							.Size(cardW, MathF.Max(114f, 67f + ui.MeasureText("色".AsSpan(), 14f, bold: true).Y * 2f)).Shrink(0f).Pad(0f).Gap(0f)
							.Bg(CyberTokens.BgSettingCard)
							.Border(selected ? 2.2f : 1.2f, selected ? p.AccentBright : CyberTokens.SilverBorderDim)
							.Radius(8f)
							.Overflow(EgoOverflow.Hidden)
							.Interactive();

						bool hov = card.Result().Hovered;
						if (selected || hov)
						{
							ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
							st.BorderColor = p.AccentBright;
							st.BorderWidth = selected ? 2.4f : 1.8f;
							st.Shadow = new EgoShadow(0f, 3f, 7f, 0f, MainLobbyViews.Shade);
						}

						// Mini live theme canvas preview strip
						using (ui.Row($"{id}_pv_{idx}").Size(cardW, 44f).Shrink(0f).Pad(6f, 10f).Gap(6f)
							.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(p.BgCyberTop).Grad(ui, p.BgCyberBot, 135f))
						{
							// Mini mock HUD bars in theme colors
							using (ui.Row($"{id}_mk_{idx}").Gap(5f).Align(EgoAlign.Center))
							{
								using (ui.Div($"{id}_b1_{idx}").Size(4f, 24f).Radius(2f).Bg(p.AccentBright)) { }
								using (ui.Column($"{id}_bc_{idx}").Gap(3f))
								{
									using (ui.Div($"{id}_l1_{idx}").Size(54f, 6f).Radius(3f).Bg(p.TextPrimary.WithAlpha(0.9f))) { }
									using (ui.Div($"{id}_l2_{idx}").Size(36f, 4f).Radius(2f).Bg(p.CyanBright.WithAlpha(0.85f))) { }
								}
							}

							// 强调色预览
							using (ui.Row($"{id}_sw_{idx}").Gap(4f).Align(EgoAlign.Center))
							{
								using (ui.Div($"{id}_d1_{idx}").Size(11f, 11f).Radius(5.5f).Bg(p.Accent).Border(1f, p.TextPrimary.WithAlpha(0.45f))) { }
								using (ui.Div($"{id}_d2_{idx}").Size(11f, 11f).Radius(5.5f).Bg(p.PanelGlass).Border(1f, p.TextPrimary.WithAlpha(0.45f))) { }
								using (ui.Div($"{id}_d3_{idx}").Size(11f, 11f).Radius(5.5f).Bg(p.Gold).Border(1f, p.TextPrimary.WithAlpha(0.45f))) { }
							}
						}

						// Bottom meta row
						using (ui.Column($"{id}_bd_{idx}").Grow(1f).Width(cardW).Pad(8f, 10f).Gap(3f).Justify(EgoJustify.Center))
						{
							using (ui.Row($"{id}_bt_{idx}").Width(cardW - 20f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
							{
								using (ui.Row($"{id}_bn_{idx}").Gap(5f).Align(EgoAlign.Center))
								{
									ui.Label($"{id}_nm_{idx}", p.Name).Bold().FontSize(14f).MinWidth(0).Ellipsis(1).Color(selected ? CyberTokens.CyanBright : CyberTokens.TextPrimary);
									string status = selected ? ViewText.Get("ui.components.cyber_primitives.theme_preset_grid.status") : ViewText.Get("ui.components.cyber_primitives.theme_preset_grid.status.2");
									if (ui.MeasureText(p.Name, 14f, bold: true).X + ui.MeasureText(status, 10f, bold: true).X + (selected ? 60f : 38f) <= cardW)
									{
										using (ui.Row($"{id}_md_{idx}").Pad(1f, 5f).Radius(999f)
											.Bg(p.AccentSelectedTint))
										{
											ui.Label($"{id}_ml_{idx}", status).FontSize(10f).Bold().Color(p.TextPrimary);
										}
									}
								}
								if (selected)
								{
									using (ui.Row($"{id}_ck_{idx}").Size(18f, 18f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
										.Radius(9f).Bg(CyberTokens.Accent))
									{
										CyberIcons.Render(ui, $"{id}_cki_{idx}", CyberIcon.Check, 11f, CyberTokens.TextOnAccent);
									}
								}
							}
							ui.Label($"{id}_sb_{idx}", p.Subtitle).Width(cardW - 20f).FontSize(11f).Color(CyberTokens.TextMuted).Ellipsis();
						}

						if (card.Clicked() && !selected)
							pickedThemeId = p.Id;
					}
				}
			}
		}

		return !string.IsNullOrEmpty(pickedThemeId);
	}

	/// <summary>统一的深蓝标题条，内容由各页面的安全区容器约束。</summary>
	public static EgoNodeScope SectionRibbon(EgoUi ui, string id, float h)
	{
		var bar = ui.Row(id).Height(h).MinWidth(0).Pad(0f, 26f, 0f, 5f).Gap(12f)
			.Align(EgoAlign.Center).Bg(MainLobbyViews.Navy).Chamfer(0f, 0f, h * 0.34f, 0f).Radius(6f);
		using (ui.Div($"{id}_stripe").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(4f, h)
			.Bg(MainLobbyViews.Sky)) { }
		return bar;
	}

	public static bool CircleBackButton(EgoUi ui, string id, float size = 38f)
	{
		using var btn = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(7f)
			.Shadow(0f, 2f, 5f, MainLobbyViews.Shade)
			.HoverScale(1.06f).ActiveScale(0.93f).Transition(0.14f, EgoEase.OutCubic)
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.LimeSelectedTint;
			st.BorderColor = CyberTokens.LimeBright;
		}
		CyberIcons.Render(ui, $"{id}_ico", CyberIcon.ChevronLeft, size * 0.58f, hov ? CyberTokens.LimeBright : CyberTokens.Lime);
		return btn.Clicked();
	}

	public static bool CircleCloseButton(EgoUi ui, string id, float size = 40f)
	{
		using var btn = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(7f)
			.Shadow(0f, 2f, 5f, MainLobbyViews.Shade)
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.LimeSelectedTint;
			st.BorderColor = CyberTokens.LimeBright;
		}
		CyberIcons.Render(ui, $"{id}_ico", CyberIcon.X, size * 0.52f, hov ? CyberTokens.LimeBright : CyberTokens.Lime);
		return btn.Clicked();
	}

	/// <summary>通用发光圆环图标按钮（SVG 矢量图标版：用于左上设置/主页、右下详情/日志等 HUD 圆钮）。</summary>
	public static bool CircleIconOrb(
		EgoUi ui,
		string id,
		CyberIcon icon,
		float size = 48f,
		bool activeLime = false,
		EgoColor? accentOverride = null,
		float iconSize = 0f)
	{
		EgoColor ring = activeLime ? CyberTokens.LimeBright : (accentOverride ?? CyberTokens.CyanBright);
		EgoColor bg = activeLime ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass;
		EgoColor glow = activeLime ? CyberTokens.LimeGlow : EgoColor.FromRgba(ring.R, ring.G, ring.B, 110);

		using var orb = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bg).Border(2.2f, ring).Radius(size * 0.5f)
			.Shadow(0f, 0f, 12f, glow)
			.Interactive();

		bool hov = orb.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(orb.NodeIndex).Style;
			st.BorderWidth = 2.8f;
			st.BorderColor = activeLime ? CyberTokens.LimeBright : CyberTokens.TextPrimary;
		}

		float sz = iconSize > 0f ? iconSize : size * 0.48f;
		CyberIcons.Render(ui, $"{id}_ico", icon, sz, hov ? CyberTokens.TextPrimary : ring);
		return orb.Clicked();
	}

	/// <summary>通用发光圆环文字钮（用于 AUTO / ON / OFF 等短英文状态球）。</summary>
	public static bool CircleIconOrb(
		EgoUi ui,
		string id,
		string glyph,
		float size = 48f,
		bool activeLime = false,
		EgoColor? accentOverride = null,
		float glyphSize = 0f)
	{
		EgoColor ring = activeLime ? CyberTokens.LimeBright : (accentOverride ?? CyberTokens.CyanBright);
		EgoColor bg = activeLime ? CyberTokens.LimeSelectedTint : CyberTokens.PanelGlass;
		EgoColor glow = activeLime ? CyberTokens.LimeGlow : EgoColor.FromRgba(ring.R, ring.G, ring.B, 110);

		using var orb = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bg).Border(2.2f, ring).Radius(size * 0.5f)
			.Shadow(0f, 0f, 12f, glow)
			.Interactive();

		bool hov = orb.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(orb.NodeIndex).Style;
			st.BorderWidth = 2.8f;
			st.BorderColor = activeLime ? CyberTokens.LimeBright : CyberTokens.TextPrimary;
		}

		float fs = glyphSize > 0f ? glyphSize : (glyph.Length <= 1 ? size * 0.46f : size * 0.26f);
		// Auto-shrink short text inside fixed circular orb so 1.58x font scale never wraps "AUTO" into "AUT\nO"!
		float maxTextW = MathF.Max(16f, size - 8f);
		float measuredW = ui.MeasureText(glyph, fs, bold: true).X;
		if (measuredW > maxTextW && measuredW > 1f)
			fs = MathF.Max(7.5f, fs * (maxTextW / measuredW));
		EgoColor fg = (hov ? CyberTokens.TextPrimary : ring).EnsureReadableOn(bg, 4.5f);
		ui.Label($"{id}_g", glyph).Bold().FontSize(fs).Color(fg).NoWrap();
		return orb.Clicked();
	}

	/// <summary>紧凑方形矢量图标按钮（用于轮播左右翻页、搜索清空、数值微调与历史前后退）。</summary>
	public static bool CompactIconButton(
		EgoUi ui,
		string id,
		CyberIcon icon,
		float width,
		float height,
		EgoColor? borderColor = null,
		EgoColor? iconColor = null,
		float iconSize = 0f,
		bool enabled = true,
		float radius = 4f)
	{
		EgoColor bCol = enabled ? (borderColor ?? CyberTokens.SilverBorderDim) : CyberTokens.SilverBorderDim;
		EgoColor iCol = enabled ? (iconColor ?? CyberTokens.TextPrimary) : CyberTokens.TextDim;

		using var btn = ui.Row(id).Size(width, height).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1f, bCol).Radius(radius)
			.Interactive();

		bool hov = enabled && btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.BgBlackBtnHover;
			st.BorderColor = CyberTokens.LimeBright;
		}

		float sz = iconSize > 0f ? iconSize : MathF.Min(width, height) * 0.58f;
		CyberIcons.Render(ui, $"{id}_ico", icon, sz, hov ? CyberTokens.LimeBright : iCol);
		return enabled && btn.Clicked();
	}

	// =========================================================================
	// 2. Dividers, Tech Corner Brackets & Attribute Badges
	// =========================================================================

	public static void CyanGlowDivider(EgoUi ui, string id, float width)
	{
		using (ui.Div(id).Size(width, 2f).Shrink(0f)
			.Bg(MainLobbyViews.Sky).Grad(ui, CyberTokens.CyanHairline, 0f))
		{ }
	}

	public static void TechCornerBrackets(EgoUi ui, string id, float width, float height, EgoColor? col = null)
	{
		EgoColor c = col ?? CyberTokens.SilverBorder.WithAlpha(0.85f);
		const float len = 12f;
		const float t = 1.6f;

		using (ui.Div($"{id}_tlh").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(len, t).Bg(c)) { }
		using (ui.Div($"{id}_tlv").Position(EgoPosition.Absolute).Inset(0f, 0f).Size(t, len).Bg(c)) { }
		using (ui.Div($"{id}_trh").Position(EgoPosition.Absolute).Inset(0f, MathF.Max(0f, width - len)).Size(len, t).Bg(c)) { }
		using (ui.Div($"{id}_trv").Position(EgoPosition.Absolute).Inset(0f, MathF.Max(0f, width - t)).Size(t, len).Bg(c)) { }
		using (ui.Div($"{id}_blh").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, height - t), 0f).Size(len, t).Bg(c)) { }
		using (ui.Div($"{id}_blv").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, height - len), 0f).Size(t, len).Bg(c)) { }
		using (ui.Div($"{id}_brh").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, height - t), MathF.Max(0f, width - len)).Size(len, t).Bg(c)) { }
		using (ui.Div($"{id}_brv").Position(EgoPosition.Absolute).Inset(MathF.Max(0f, height - len), MathF.Max(0f, width - t)).Size(t, len).Bg(c)) { }
	}

	public static void AttributeBadge(EgoUi ui, string id, NamedCard card, float size = 26f) =>
		AttributeBadge(ui, id, card.Type, card.Attribute, size);

	public static void AttributeBadge(EgoUi ui, string id, int cardType, int attribute, float size = 26f)
	{
		(string glyph, EgoColor bg, EgoColor rim) = CyberTokens.ResolveAttributeVisual(cardType, attribute);
		using (ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bg).Border(1.5f, rim).Radius(size * 0.5f))
		{
			ui.Label($"{id}_g", glyph).Bold().FontSize(size * 0.54f).Color(EgoColor.White);
		}
	}

	// =========================================================================
	// 3. Signature Master-Style Buttons & Navigation Rows
	// =========================================================================

	public static bool ChamferSlashButton(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height,
		bool primary = false,
		bool danger = false,
		float fontSize = 14.5f,
		CyberIcon icon = CyberIcon.None,
		string? keyHint = null,
		bool enabled = true)
	{
		bool emphasized = primary && enabled && !danger;
		EgoColor bgCol = !enabled ? CyberTokens.BgTabInactive
			: danger ? CyberTokens.DangerBg : emphasized ? CyberTokens.Accent : CyberTokens.BgBlackBtn;
		EgoColor borderCol = !enabled ? CyberTokens.SilverBorderDim
			: danger ? CyberTokens.Danger : emphasized ? CyberTokens.Accent : CyberTokens.SilverBorderDim;
		EgoColor textCol = !enabled ? CyberTokens.TextDim
			: danger ? CyberTokens.Danger : emphasized ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary;

		float iconSz = icon != CyberIcon.None ? MathF.Max(13f, fontSize + 1f) : 0f;
		float gap = (icon != CyberIcon.None || !string.IsNullOrEmpty(keyHint)) ? 5f : 0f;
		float padH = width > 0f && width < 96f ? 9f : 12f;
		EgoVec2 labelM = ui.MeasureText(label, fontSize, bold: true);
		float keyW = !string.IsNullOrEmpty(keyHint) ? (ui.MeasureText(keyHint, 10f, bold: true).X + 14f) : 0f;
		float minReqW = MathF.Ceiling(labelM.X + iconSz + keyW + (icon != CyberIcon.None ? gap : 0f) + (!string.IsNullOrEmpty(keyHint) ? gap : 0f) + padH * 2f + 4f);
		float finalW = MathF.Max(width, minReqW);
		float finalH = MathF.Max(height, MathF.Ceiling(labelM.Y + 10f));

		var btnScope = ui.Row(id).Size(finalW, finalH).Shrink(0f)
			.Pad(0f, padH).Gap(gap)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bgCol)
			.Border(1f, borderCol).Radius(7f)
			.Chamfer(0f, 0f, emphasized ? 12f : 0f, 0f)
			.Overflow(EgoOverflow.Hidden);
		if (enabled)
			btnScope.HoverScale(1.015f).ActiveScale(0.97f).Transition(0.14f, EgoEase.OutCubic).Interactive();
		else
			btnScope.Disabled();

		using var btn = btnScope;
		bool hov = enabled && btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = danger ? CyberTokens.DangerBg : emphasized ? CyberTokens.AccentHover : CyberTokens.BgBlackBtnHover;
			st.BorderColor = danger ? CyberTokens.Danger : CyberTokens.Accent;
		}
		if (enabled)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 3f, 6f, 0f, MainLobbyViews.Shade);
		}
		EgoColor fg = textCol;
		if (icon != CyberIcon.None)
			CyberIcons.Render(ui, $"{id}_ic", icon, iconSz, fg);

		ui.Label($"{id}_lbl", label).Bold().FontSize(fontSize).Color(fg).NoWrap();
		if (!string.IsNullOrEmpty(keyHint))
			KeyCap(ui, $"{id}_kbd", keyHint, EgoSize.Xs);
		return enabled && btn.Clicked();
	}

	public static bool OvalPillButton(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height,
		bool activeLime = false,
		EgoColor? borderOverride = null,
		float fontSize = 14.5f,
		CyberIcon icon = CyberIcon.None)
	{
		float iconSz = icon != CyberIcon.None ? MathF.Max(12.5f, fontSize + 0.5f) : 0f;
		float gap = icon != CyberIcon.None ? 5f : 0f;
		float padH = height <= 26f ? 7f : 10f;
		EgoVec2 labelM = ui.MeasureText(label, fontSize, bold: true);
		float minReqW = MathF.Ceiling(labelM.X + iconSz + gap + padH * 2f + 2f);
		float finalW = MathF.Max(width, minReqW);
		float finalH = MathF.Max(height, MathF.Ceiling(labelM.Y + 8f));
		float radius = MathF.Min(7f, finalH * 0.5f);

		using var btn = ui.Row(id).Size(finalW, finalH).Shrink(0f)
			.Pad(0f, padH).Gap(gap)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(activeLime ? CyberTokens.Accent : CyberTokens.BgBlackBtn)
			.Border(1f, activeLime ? CyberTokens.Accent : CyberTokens.SilverBorderDim)
			.Radius(radius)
			.HoverScale(1.02f).ActiveScale(0.97f).Transition(0.14f, EgoEase.OutCubic)
			.Interactive();

		if (activeLime)
		{
			btn.Grad(ui, CyberTokens.LimeDark, 90f);
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 3f, 7f, 0f, MainLobbyViews.Shade);
		}
		else if (btn.Result().Hovered)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.BgBlackBtnHover;
			st.BorderColor = CyberTokens.Lime;
		}

		EgoColor fg = activeLime ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary;
		if (icon != CyberIcon.None)
			CyberIcons.Render(ui, $"{id}_ic", icon, iconSz, activeLime ? CyberTokens.LimeTextDark : (borderOverride ?? fg));

		ui.Label($"{id}_t", label).Bold().FontSize(fontSize).Color(fg).NoWrap();
		return btn.Clicked();
	}

	/// <summary>设置、任务和分类页共享的左侧导航。</summary>
	public static bool SidebarCategoryButton(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height = 46f,
		bool active = false)
	{
		using var row = ui.Row(id).Size(width, height).Shrink(0f)
			.Pad(0f, 16f).Justify(EgoJustify.Start).Align(EgoAlign.Center)
			.Bg(active ? CyberTokens.Accent : EgoColor.Transparent).Radius(7f)
			.ActiveScale(0.98f).Transition(0.14f, EgoEase.OutCubic)
			.Interactive();

		bool hov = row.Result().Hovered;
		if (active)
		{
			row.Grad(ui, CyberTokens.AccentDark, 15f);
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 3f, 7f, 0f, MainLobbyViews.Shade);
		}
		else if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = CyberTokens.BgSubmenuRowHover;
			st.BorderColor = CyberTokens.Lime;
		}

		if (active)
		{
			using (ui.Div($"{id}_bar").Position(EgoPosition.Absolute).Inset(6f, 0f)
				.Size(5f, height - 12f).Bg(MainLobbyViews.Highlight).Radius(2f)) { }
			using (ui.Div($"{id}_end").Position(EgoPosition.Absolute).Inset(0f, width - 25f)
				.Size(18f, height).Bg(MainLobbyViews.Sky.WithAlpha(0.38f)).Chamfer(12f, 0f, 12f, 0f)) { }
		}

		ui.Label($"{id}_lbl", label).Bold().FontSize(15f)
			.Color(active ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary);
		return row.Clicked();
	}

	public static bool SubmenuRow(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height = 50f,
		string? rightHint = null,
		bool accentPrimary = false)
	{
		using var row = ui.Row(id).Size(width, height).Shrink(0f)
			.Pad(0f, 16f).Gap(8f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(accentPrimary ? CyberTokens.LimeSelectedTint : CyberTokens.BgSubmenuRow)
			.Border(1f, accentPrimary ? CyberTokens.Lime : CyberTokens.SilverBorderDim)
			.Interactive();

		bool hov = row.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = accentPrimary ? CyberTokens.LimeSelectedTint : CyberTokens.BgSubmenuRowHover;
			st.BorderColor = CyberTokens.Lime;
		}

		using (ui.Div($"{id}_bar")
			.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(3.5f, height)
			.Bg(hov ? CyberTokens.LimeBright : CyberTokens.Lime))
		{ }

		ui.Label($"{id}_lbl", label).MinWidth(0).Ellipsis(1).Bold().FontSize(15f).Color(accentPrimary ? CyberTokens.LimeBright : CyberTokens.TextPrimary);

		using (ui.Row($"{id}_r").Gap(8f).Align(EgoAlign.Center))
		{
			if (!string.IsNullOrEmpty(rightHint))
				ui.Label($"{id}_h", rightHint).MaxWidth(width * 0.42f).Ellipsis(1).FontSize(12.5f).Color(CyberTokens.TextMuted);
			ui.Label($"{id}_ch", "›").Bold().FontSize(20f).Color(hov ? CyberTokens.LimeBright : CyberTokens.TextMuted);
		}
		return row.Clicked();
	}

	// =========================================================================
	// 4. Master-Style Settings Cards (Sliders, Pickers, Toggles)
	// =========================================================================

	/// <summary>设置页交互式音量/数值滑块卡（支持点击与拖动）。</summary>
	public static bool SettingSliderCard(
		EgoUi ui,
		string id,
		string title,
		ref float value01,
		float width,
		string? rightValueLabel = null)
	{
		bool changed = false;
		value01 = Math.Clamp(value01, 0f, 1f);
		float trackW = MathF.Max(140f, width - 136f);
		string valText = rightValueLabel ?? $"{(int)MathF.Round(value01 * 100f)}%";

		using var card = ui.Column(id).Width(width).Shrink(0f).Pad(12f, 18f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.2f, CyberTokens.SilverBorderDim).Radius(3f);

		bool cardHov = card.ContainsPointer();
		if (cardHov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.Background = CyberTokens.BgSettingCardHover;
			st.BorderColor = CyberTokens.Lime;
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, CyberTokens.LimeGlow.WithAlpha(0.42f));
		}

		using (ui.Row($"{id}_hdr").Width(width - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			ui.Label($"{id}_t", title).Bold().FontSize(15f).Color(CyberTokens.TextPrimary);
			ui.Label($"{id}_v", valText).Bold().FontSize(14f).Color(CyberTokens.LimeBright);
		}

		using (ui.Row($"{id}_row").Width(width - 36f).Height(30f).Gap(14f).Align(EgoAlign.Center))
		{
			using (var muteBtn = ui.Row($"{id}_m").Size(26f, 26f).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive())
			{
				CyberIcons.Render(ui, $"{id}_mi", value01 <= 0.01f ? CyberIcon.VolumeX : CyberIcon.Volume1, 17f,
					value01 <= 0.01f ? CyberTokens.Danger : CyberTokens.TextMuted);
				if (muteBtn.Clicked())
				{
					value01 = value01 > 0.01f ? 0f : 0.75f;
					changed = true;
				}
			}

			// Interactive slider track (click/drag with pointer, or Left/Right/Accept with keyboard & gamepad!)
			using (var track = ui.Div($"{id}_tr").Size(trackW, 28f).Shrink(0f).Interactive().CapturesHorizontalNav())
			{
				EgoRect trRect = ui.GetLastRect(ui.Arena.Get(track.NodeIndex).Id);
				EgoWidgetResult trRes = track.Result();
				bool pointerEditing = (trRes.Active && ui.Input.PointerDown) || (trRes.Clicked && ui.Input.PointerReleased);
				if (pointerEditing && trRect.Width > 1f)
				{
					float nextVal = Math.Clamp((ui.Input.PointerPos.X - trRect.X) / trRect.Width, 0f, 1f);
					if (MathF.Abs(nextVal - value01) > 0.004f)
					{
						value01 = nextVal;
						changed = true;
					}
				}
				else if (ui.FocusRingVisible && trRes.Focused)
				{
					int dirStep = 0;
					if (ui.Input.NavDir == EgoNavDir.Left || ui.Input.PressedKey == EgoKey.Left)
						dirStep = -1;
					else if (ui.Input.NavDir == EgoNavDir.Right || ui.Input.PressedKey == EgoKey.Right)
						dirStep = 1;

					if (dirStep != 0)
					{
						float step = (ui.Input.Modifiers & EgoKeyModifiers.Shift) != 0 ? 0.10f : 0.05f;
						float nextVal = Math.Clamp(MathF.Round((value01 + dirStep * step) * 20f) / 20f, 0f, 1f);
						if (MathF.Abs(nextVal - value01) > 0.004f)
						{
							value01 = nextVal;
							changed = true;
						}
					}
					else if (trRes.Clicked && !ui.Input.PointerReleased)
					{
						value01 = value01 >= 0.99f ? 0f : Math.Clamp(MathF.Round((value01 + 0.10f) * 10f) / 10f, 0f, 1f);
						changed = true;
					}
				}

				float fillW = MathF.Max(2f, trackW * value01);
				// Background rail
				using (ui.Div($"{id}_rail").Position(EgoPosition.Absolute).Inset(12f, 0f).Size(trackW, 4f)
					.Bg(CyberTokens.RailTrackBg).Radius(2f))
				{ }
				// Acid-Lime filled rail
				using (ui.Div($"{id}_fill").Position(EgoPosition.Absolute).Inset(11.5f, 0f).Size(fillW, 5f)
					.Bg(CyberTokens.Lime).Grad(ui, CyberTokens.LimeBright, 0f).Radius(2.5f)
					.Shadow(0f, 0f, 8f, CyberTokens.LimeGlow))
				{ }
				// Crisp white circular thumb
				const float thumbSz = 22f;
				float thumbX = Math.Clamp(fillW - thumbSz * 0.5f, 0f, MathF.Max(0f, trackW - thumbSz));
				using (ui.Div($"{id}_th").Position(EgoPosition.Absolute).Inset(3f, thumbX).Size(thumbSz, thumbSz)
					.Bg(EgoColor.White).Border(2f, CyberTokens.LimeBright).Radius(thumbSz * 0.5f)
					.Shadow(0f, 2f, 8f, EgoColor.FromRgba(0, 0, 0, 175)))
				{ }
			}

			using (var maxBtn = ui.Row($"{id}_x").Size(26f, 26f).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive())
			{
				CyberIcons.Render(ui, $"{id}_xi", CyberIcon.Volume2, 17f, CyberTokens.TextPrimary);
				if (maxBtn.Clicked() && value01 < 0.99f)
				{
					value01 = 1f;
					changed = true;
				}
			}
		}

		return changed;
	}

	/// <summary>设置页选项卡片（标题 + 当前值与 &gt; 箭头 + 底部说明，点击弹出居中单选弹窗）。</summary>
	public static bool SettingValueCard(
		EgoUi ui,
		string id,
		string title,
		string currentValue,
		string description,
		float width,
		float indentPx = 0f,
		bool showChevron = true,
		EgoColor? valueColor = null)
	{
		float cardW = MathF.Max(220f, width - indentPx);
		using var wrap = ui.Row($"{id}_w").Width(width).Shrink(0f).Justify(EgoJustify.End);

		using var card = ui.Column(id).Width(cardW).Shrink(0f).Pad(13f, 18f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.2f, CyberTokens.SilverBorderDim).Radius(3f)
			.Interactive();

		bool hov = card.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.Background = CyberTokens.BgSettingCardHover;
			st.BorderColor = CyberTokens.LimeBright;
			st.BorderWidth = 1.6f;
			st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow.WithAlpha(0.55f));
		}

		using (ui.Row($"{id}_top").Width(cardW - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(12f))
		{
			ui.Label($"{id}_t", title).Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary).Grow(1f);
			using (ui.Row($"{id}_val").Gap(10f).Align(EgoAlign.Center).Shrink(0f))
			{
				ui.Label($"{id}_v", currentValue).Bold().FontSize(15f).Color(valueColor ?? CyberTokens.LimeBright);
				if (showChevron)
					ui.Label($"{id}_ch", "›").Bold().FontSize(22f).Color(hov ? CyberTokens.LimeBright : CyberTokens.TextPrimary);
			}
		}

		if (!string.IsNullOrWhiteSpace(description))
		{
			ui.Label($"{id}_d", description).Width(cardW - 36f).FontSize(12.8f).Color(CyberTokens.TextMuted);
		}

		return card.Clicked();
	}

	/// <summary>设置页物理弹簧开关卡片（融合 EgoGui HeroUI 弹簧 Switch + 语义状态标签，点击整卡即刻切换）。</summary>
	public static bool SettingToggleCard(
		EgoUi ui,
		string id,
		string title,
		bool isOn,
		string onLabel,
		string offLabel,
		string description,
		float width,
		float indentPx = 0f)
	{
		float cardW = MathF.Max(220f, width - indentPx);
		using var wrap = ui.Row($"{id}_w").Width(width).Shrink(0f).Justify(EgoJustify.End);

		using var card = ui.Column(id).Width(cardW).Shrink(0f).Pad(13f, 18f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard)
			.Border(1.2f, CyberTokens.SilverBorderDim).Radius(4f)
			.Interactive();

		bool hov = card.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(card.NodeIndex).Style;
			st.Background = CyberTokens.BgSettingCardHover;
			st.BorderColor = CyberTokens.LimeBright;
			st.BorderWidth = 1.6f;
			st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow.WithAlpha(0.55f));
		}

		float knobProgress = ui.UseSpring(isOn ? 1f : 0f, stiffness: 420f, damping: 30f);

		using (ui.Row($"{id}_top").Width(cardW - 36f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(12f))
		{
			ui.Label($"{id}_t", title).Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary).Grow(1f);
			using (ui.Row($"{id}_val").Gap(10f).Align(EgoAlign.Center).Shrink(0f))
			{
				ui.Label($"{id}_v", isOn ? onLabel : offLabel).Bold().FontSize(14f)
					.Color(isOn ? CyberTokens.LimeBright : CyberTokens.TextMuted);

				const float trW = 42f;
				const float trH = 22f;
				const float knSz = 16f;
				float t = Math.Clamp(knobProgress, 0f, 1f);
				float knX = 3f + t * (trW - knSz - 6f);
				using (ui.Div($"{id}_sw_tr").Size(trW, trH).Shrink(0f).Radius(trH * 0.5f)
					.Bg(EgoColor.Lerp(CyberTokens.RailTrackBg, CyberTokens.Lime, t))
					.Border(1.2f, isOn ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim))
				{
					using (ui.Div($"{id}_sw_kn").Position(EgoPosition.Absolute).Inset(3f, knX).Size(knSz, knSz).Radius(knSz * 0.5f)
						.Bg(EgoColor.White).Shadow(0f, 1f, 4f, EgoColor.FromRgba(0, 0, 0, 120)))
					{ }
				}
			}
		}

		if (!string.IsNullOrWhiteSpace(description))
			ui.Label($"{id}_d", description).Width(cardW - 36f).FontSize(12.8f).Color(CyberTokens.TextMuted);

		return card.Clicked();
	}

	// =========================================================================
	// 5. Centered Full-Height Radio Option Sheet (Exact Reference Images 4 & 6!)
	// =========================================================================

	public static bool RadioPillRow(
		EgoUi ui,
		string id,
		string label,
		float width,
		float height,
		bool selected,
		string? subHint = null)
	{
		float radius = height * 0.5f;
		using var row = ui.Row(id).Size(width, height).Shrink(0f)
			.Pad(0f, 14f).Align(EgoAlign.Center)
			.Bg(selected ? CyberTokens.Accent : CyberTokens.BgBlackBtn)
			.Border(selected ? 2f : 1.3f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
			.Radius(radius)
			.InitialFocus(selected)
			.Interactive();

		bool hov = row.Result().Hovered;
		if (selected)
		{
			row.Grad(ui, CyberTokens.LimeDark, 90f);
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, CyberTokens.LimeGlow);
		}
		else if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = CyberTokens.LimeSelectedTint;
			st.BorderColor = CyberTokens.Lime;
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, CyberTokens.LimeGlow.WithAlpha(0.55f));
		}

		// Left Theme-Accent Radio Circle Indicator (✓ when selected)
		float circ = MathF.Min(30f, height - 14f);
		using (ui.Row($"{id}_rad").Size(circ, circ).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(selected ? CyberTokens.LimeTextDark : CyberTokens.BgBlackBtn)
			.Border(2f, selected ? CyberTokens.LimeBright : CyberTokens.Lime)
			.Radius(circ * 0.5f))
		{
			if (selected)
				CyberIcons.Render(ui, $"{id}_chk", CyberIcon.Check, circ * 0.65f, CyberTokens.LimeBright);
		}

		// Centered Label (+ optional subtle hint)
		using (ui.Column($"{id}_c").Grow(1f).Align(EgoAlign.Center).Justify(EgoJustify.Center).Gap(1f))
		{
			ui.Label($"{id}_l", label).Bold().FontSize(15.5f)
				.Color(selected ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary);
			if (!string.IsNullOrWhiteSpace(subHint))
				ui.Label($"{id}_s", subHint).FontSize(11.5f)
					.Color(selected ? CyberTokens.LimeTextDark.WithAlpha(0.82f) : CyberTokens.TextMuted);
		}

		// Balance right spacing to keep label optically dead-center
		ui.Div($"{id}_sp").Size(circ, 1f).Shrink(0f).Dispose();
		return row.Clicked();
	}

	/// <summary>居中满高单选列表弹窗（对应参考图 4 / 图 6 的「质量」「语言」选择弹窗，使用严密滚轮隔离与边界限位）。</summary>
	public static void RenderRadioSheetModal(
		EgoUi ui,
		string id,
		string title,
		IReadOnlyList<RadioOption> options,
		string selectedKey,
		out string? pickedKey,
		out bool cancelled,
		int zIndex = 99,
		EgoGuiCanvasHost? host = null,
		EgoClampedScrollState? scrollState = null)
	{
		pickedKey = null;
		cancelled = false;
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;

		using (var scrim = ui.Div($"{id}_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(zIndex - 1).Interactive().CapturePointer())
		{
			if (scrim.Clicked())
				cancelled = true;
		}

		float availW = MathF.Max(280f, vpW - sa.Horizontal);
		float availH = MathF.Max(240f, vpH - sa.Vertical);
		float mw = MathF.Min(540f, MathF.Max(260f, availW - 40f));
		float mh = MathF.Min(MathF.Max(420f, options.Count * 58f + 190f), MathF.Max(220f, availH - 24f));
		float topY = sa.Top + (availH - mh) * 0.5f;
		float leftX = sa.Left + (availW - mw) * 0.5f;

		using (ui.Column(id)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).ZIndex(zIndex)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorderDim)
			.Shadow(0f, 16f, 44f, EgoColor.FromRgba(0, 0, 0, 225))
			.CapturePointer())
		{
			using (ui.Row($"{id}_hdr").Size(mw, 56f).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label($"{id}_title", title).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
			}

			CyanGlowDivider(ui, $"{id}_div", mw);

			float bodyH = MathF.Max(120f, mh - 56f - 2f - 72f);
			string? localPicked = null;

			if (host is not null && scrollState is not null)
			{
				using (ui.Column($"{id}_body_wrap").Size(mw, bodyH).Pad(14f, 20f).Shrink(0f))
				{
					EgoClampedScroll.Render(ui, host, $"{id}_scr", scrollState, mw - 40f, bodyH - 28f, (u, cw) =>
					{
						using (u.Column($"{id}_list").Width(cw).Gap(10f).Pad(4f, 4f))
						{
							float pillW = cw - 8f;
							for (int i = 0; i < options.Count; i++)
							{
								RadioOption opt = options[i];
								bool isSel = string.Equals(opt.Key, selectedKey, StringComparison.OrdinalIgnoreCase);
								if (RadioPillRow(u, $"{id}_o_{i}", opt.Label, pillW, 48f, isSel, opt.SubHint))
									localPicked = opt.Key;
							}
						}
					}, wheelStepPx: 54f);
				}
				host.ScrollConsumedThisFrame = true;
			}
			else
			{
				float pillW = mw - 56f;
				using (ui.Scroll($"{id}_scr").Grow(1f).Pad(18f, 28f).Gap(10f))
				{
					for (int i = 0; i < options.Count; i++)
					{
						RadioOption opt = options[i];
						bool isSel = string.Equals(opt.Key, selectedKey, StringComparison.OrdinalIgnoreCase);
						if (RadioPillRow(ui, $"{id}_o_{i}", opt.Label, pillW, 48f, isSel, opt.SubHint))
							localPicked = opt.Key;
					}
				}
			}

			pickedKey = localPicked;

			using (ui.Row($"{id}_foot").Size(mw, 72f).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar)
				.Border(1f, CyberTokens.CyanHairline))
			{
				if (ChamferSlashButton(ui, $"{id}_cancel", ViewText.Get("ui.components.cyber_primitives.radio_sheet_modal.false"), MathF.Min(340f, mw - 56f), 44f, primary: false, fontSize: 15f, keyHint: "ESC"))
					cancelled = true;
			}
		}
	}

	// =========================================================================
	// 6. Master-Style Tech Corner Confirm / Alert Dialog (Exact Reference Image 8!)
	// =========================================================================

	public static void RenderConfirmDialog(
		EgoUi ui,
		string id,
		string title,
		string message,
		string primaryLabel,
		string? secondaryLabel,
		out bool primaryClicked,
		out bool secondaryClicked,
		bool isErrorAlert = false,
		int zIndex = 98)
	{
		primaryClicked = false;
		secondaryClicked = false;
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;

		using (ui.Div($"{id}_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(zIndex - 1).CapturePointer())
		{ }

		float mw = MathF.Min(600f, MathF.Max(320f, vpW - 40f - sa.Left - sa.Right));
		float mh = MathF.Min(268f, MathF.Max(216f, vpH - 28f - sa.Top - sa.Bottom));
		float leftX = sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f;
		float topY = sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f;

		using (ui.Column(id)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).ZIndex(zIndex)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, isErrorAlert ? CyberTokens.Danger : CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 42f, EgoColor.FromRgba(0, 0, 0, 230)).CapturePointer())
		{
			using (ui.Row($"{id}_hdr").Size(mw, 50f).Shrink(0f).Gap(10f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				if (isErrorAlert)
				{
					using (ui.Row($"{id}_err_i").Size(26f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(CyberTokens.CrimsonStripe).Radius(13f))
					{
						ui.Label($"{id}_err_g", "!").Bold().FontSize(16f).Color(EgoColor.White);
					}
				}
				ui.Label($"{id}_title", title).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
			}

			CyanGlowDivider(ui, $"{id}_div", mw);

			using (ui.Column($"{id}_body").Grow(1f).Pad(14f, 22f).Gap(14f).Align(EgoAlign.Center).Justify(EgoJustify.Center))
			{
				float boxW = mw - 44f;
				float boxH = MathF.Max(64f, mh - 144f);
				using (ui.Div($"{id}_msg_wrap").Size(boxW, boxH).Shrink(0f)
					.Bg(CyberTokens.PanelGlass))
				{
					using (ui.Scroll($"{id}_scr").Position(EgoPosition.Absolute).Inset(10f, 14f).Size(boxW - 28f, boxH - 20f))
					{
						ui.Label($"{id}_msg", message).Width(boxW - 36f).Bold().FontSize(15f).Color(CyberTokens.TextPrimary);
					}
					TechCornerBrackets(ui, $"{id}_br", boxW, boxH);
				}

				float btnW = string.IsNullOrEmpty(secondaryLabel)
					? MathF.Min(260f, boxW * 0.6f)
					: MathF.Min(220f, (boxW - 18f) * 0.5f);
				using (ui.Row($"{id}_btns").Gap(18f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (!string.IsNullOrEmpty(secondaryLabel) &&
						ChamferSlashButton(ui, $"{id}_sec", secondaryLabel, btnW, 42f, primary: false, fontSize: 14.8f, keyHint: "ESC"))
						secondaryClicked = true;

					if (ChamferSlashButton(ui, $"{id}_pri", primaryLabel, btnW, 42f, primary: !isErrorAlert, danger: isErrorAlert, fontSize: 14.8f))
						primaryClicked = true;
				}
			}
		}
	}

	/// <summary>
	/// 卡牌罕贵度 / 箔膜着色器四联盾形切换栏（<c>R</c> 面闪 / <c>UR</c> 钻碎 / <c>GR</c> 黄金 / <c>MR</c> 千年虹彩）。
	/// 再次点击当前已激活档位可还原为普通无箔膜（<c>Normal</c>）。
	/// </summary>
	public static void RaritySelectorBar(
		EgoUi ui,
		string id,
		byte activeRarity,
		float width,
		Action<byte> onToggleRarity,
		float orbSize = 42f)
	{
		ReadOnlySpan<byte> tiers = [1, 2, 3, 4];
		using (ui.Row(id).Width(width).Height(orbSize + 4f).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Pad(2f, 4f))
		{
			for (int i = 0; i < tiers.Length; i++)
			{
				byte tier = tiers[i];
				bool active = activeRarity == tier;
				(string label, EgoColor rimCol, EgoColor topCol, EgoColor botCol, EgoColor glowCol) = ResolveRarityStyle(tier);

				using var orb = ui.Row($"{id}_r{tier}")
					.Size(orbSize, orbSize).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(7, 10, 16, 246))
					.Border(active ? 2.2f : 1.3f, active ? rimCol : EgoColor.FromRgba(175, 192, 214, 155))
					.Radius(orbSize * 0.5f)
					.HoverScale(1.06f).ActiveScale(0.95f).Transition(0.12f, EgoEase.OutCubic)
					.Interactive();

				bool hov = orb.Result().Hovered;
				if (active || hov)
				{
					ref EgoNodeStyle st = ref ui.Arena.Get(orb.NodeIndex).Style;
					st.BorderColor = active ? EgoColor.White : rimCol;
					st.Shadow = new EgoShadow(0f, 0f, active ? 14f : 9f, 0f, glowCol.WithAlpha(active ? 0.78f : 0.45f));
				}

				float badgeSz = orbSize - 9f;
				float alphaScale = active ? 1f : (hov ? 0.92f : 0.78f);
				using (ui.Column($"{id}_sh{tier}")
					.Size(badgeSz, badgeSz).Shrink(0f)
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(topCol.WithAlpha(topCol.Af * alphaScale))
					.Grad(ui, botCol.WithAlpha(botCol.Af * alphaScale), 135f)
					.Border(active ? 1.8f : 1.3f, rimCol.WithAlpha(alphaScale))
					.Chamfer(badgeSz * 0.34f, badgeSz * 0.34f, 4f, 4f))
				{
					ui.Label($"{id}_lb{tier}", label)
						.Bold().FontSize(label.Length == 1 ? orbSize * 0.40f : orbSize * 0.34f)
						.Color(active ? EgoColor.White : EgoColor.FromRgba(235, 242, 250, hov ? (byte)255 : (byte)222))
						.NoWrap();

					using (ui.Div($"{id}_pip{tier}")
						.Position(EgoPosition.Absolute).Inset(badgeSz - 5.5f, (badgeSz - 8f) * 0.5f)
						.Size(8f, 3f).Bg(rimCol.WithAlpha(active ? 1f : 0.7f)).Radius(1.5f))
					{ }
				}

				if (orb.Clicked())
					onToggleRarity(tier);
			}
		}
	}

	public static (string Label, EgoColor Rim, EgoColor Top, EgoColor Bot, EgoColor Glow) ResolveRarityStyle(byte rarity) => rarity switch
	{
		1 => ("R", EgoColor.FromHex("#48D8FF"), EgoColor.FromRgba(22, 76, 138, 242), EgoColor.FromRgba(10, 26, 62, 248), EgoColor.FromHex("#38C8FF")),
		2 => ("UR", EgoColor.FromHex("#D69BFF"), EgoColor.FromRgba(92, 48, 152, 244), EgoColor.FromRgba(34, 18, 66, 248), EgoColor.FromHex("#C580FF")),
		3 => ("GR", EgoColor.FromHex("#FFE066"), EgoColor.FromRgba(158, 124, 24, 244), EgoColor.FromRgba(62, 46, 10, 248), EgoColor.FromHex("#FFD248")),
		4 => ("MR", EgoColor.FromHex("#FF8EC6"), EgoColor.FromRgba(158, 42, 98, 244), EgoColor.FromRgba(58, 14, 42, 248), EgoColor.FromHex("#FF6CB4")),
		_ => ("N", EgoColor.FromHex("#94A3B8"), EgoColor.FromRgba(26, 36, 52, 220), EgoColor.FromRgba(14, 20, 32, 232), EgoColor.FromHex("#64748B")),
	};
}
