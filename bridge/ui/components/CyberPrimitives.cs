using EgoGui.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 赛博电竞风可复用组件库（纯 EgoGui 即时模式组件，零第三方素材）：
/// 包含圆形返回/关闭/图标球、45° 酸柠绿斜切按钮、椭圆胶囊、左侧分类栏标签、右侧副菜单行、
/// 设置页酸柠绿滑块卡 / 值选择卡 / 开关卡、居中满高单选列表弹窗（RadioSheet）与科技角标确认框。
/// </summary>
public static class CyberPrimitives
{
	public readonly record struct RadioOption(string Key, string Label, string? SubHint = null);

	// =========================================================================
	// 1. Circular Buttons & Glowing HUD Orbs
	// =========================================================================

	public static bool CircleBackButton(EgoUi ui, string id, float size = 38f)
	{
		using var btn = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(2.2f, CyberTokens.Lime).Radius(size * 0.5f)
			.Shadow(0f, 0f, 10f, EgoColor.FromRgba(184, 238, 24, 90))
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = EgoColor.FromRgba(34, 52, 10, 246);
			st.BorderColor = CyberTokens.LimeBright;
		}
		CyberIcons.Render(ui, $"{id}_ico", CyberIcon.ChevronLeft, size * 0.58f, hov ? CyberTokens.LimeBright : CyberTokens.Lime);
		return btn.Clicked();
	}

	public static bool CircleCloseButton(EgoUi ui, string id, float size = 40f)
	{
		using var btn = ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(2.2f, CyberTokens.Lime).Radius(size * 0.5f)
			.Shadow(0f, 0f, 12f, EgoColor.FromRgba(184, 238, 24, 105))
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = EgoColor.FromRgba(36, 54, 10, 248);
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
		EgoColor bg = activeLime ? CyberTokens.LimeSelectedTint : EgoColor.FromRgba(6, 16, 32, 240);
		EgoColor glow = activeLime ? CyberTokens.LimeGlow : EgoColor.FromRgba(ring.R, ring.G, ring.B, 120);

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
			st.BorderColor = activeLime ? CyberTokens.LimeBright : EgoColor.White;
		}

		float sz = iconSize > 0f ? iconSize : size * 0.48f;
		CyberIcons.Render(ui, $"{id}_ico", icon, sz, hov ? EgoColor.White : ring);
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
		EgoColor bg = activeLime ? CyberTokens.LimeSelectedTint : EgoColor.FromRgba(6, 16, 32, 240);
		EgoColor glow = activeLime ? CyberTokens.LimeGlow : EgoColor.FromRgba(ring.R, ring.G, ring.B, 120);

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
			st.BorderColor = activeLime ? CyberTokens.LimeBright : EgoColor.White;
		}

		float fs = glyphSize > 0f ? glyphSize : (glyph.Length <= 1 ? size * 0.46f : size * 0.26f);
		ui.Label($"{id}_g", glyph).Bold().FontSize(fs).Color(hov ? EgoColor.White : ring);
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
		EgoColor iCol = enabled ? (iconColor ?? EgoColor.White) : CyberTokens.TextDim;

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
			.Bg(EgoColor.FromRgba(16, 104, 178, 210))
			.Grad(ui, CyberTokens.CyanBright, 0f)
			.Shadow(0f, 0f, 10f, CyberTokens.CyanGlow))
		{ }
	}

	public static void TechCornerBrackets(EgoUi ui, string id, float width, float height, EgoColor? col = null)
	{
		EgoColor c = col ?? EgoColor.FromRgba(168, 194, 224, 210);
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
		CyberIcon icon = CyberIcon.None)
	{
		EgoColor slashCol = danger ? CyberTokens.Danger : CyberTokens.LimeBright;
		EgoColor borderCol = danger ? CyberTokens.Danger : (primary ? CyberTokens.Lime : CyberTokens.SilverBorder);
		EgoColor textCol = danger ? EgoColor.FromHex("#FFD4CC") : (primary ? CyberTokens.LimeBright : CyberTokens.Lime);

		using var btn = ui.Row(id).Size(width, height).Shrink(0f)
			.Pad(0f, 16f).Gap(icon != CyberIcon.None ? 6f : 0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(primary ? EgoColor.FromRgba(18, 30, 12, 248) : CyberTokens.BgBlackBtn)
			.Border(primary ? 1.8f : 1.3f, borderCol)
			.Chamfer(13f, 4f, 13f, 4f)
			.Overflow(EgoOverflow.Hidden)
			.Interactive();

		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = danger ? EgoColor.FromRgba(74, 22, 30, 248) : EgoColor.FromRgba(34, 54, 16, 248);
			st.BorderColor = danger ? CyberTokens.Danger : CyberTokens.LimeBright;
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, danger ? EgoColor.FromRgba(240, 98, 86, 110) : CyberTokens.LimeGlow);
		}
		else if (primary)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 0f, 10f, 0f, EgoColor.FromRgba(184, 238, 24, 85));
		}

		using (ui.Div($"{id}_sl1")
			.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(15f, 15f)
			.Bg(slashCol).Chamfer(0f, 0f, 15f, 0f))
		{ }

		EgoColor fg = hov ? EgoColor.White : textCol;
		if (icon != CyberIcon.None)
			CyberIcons.Render(ui, $"{id}_ic", icon, MathF.Max(14f, fontSize + 1.5f), fg);

		ui.Label($"{id}_lbl", label).Bold().FontSize(fontSize).Color(fg);
		return btn.Clicked();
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
		float radius = height * 0.5f;
		using var btn = ui.Row(id).Size(width, height).Shrink(0f)
			.Gap(icon != CyberIcon.None ? 5f : 0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(activeLime ? CyberTokens.LimeBright : CyberTokens.BgBlackBtn)
			.Border(activeLime ? 1.8f : 1.3f, activeLime ? CyberTokens.LimeBright : (borderOverride ?? CyberTokens.SilverBorder))
			.Radius(radius)
			.Interactive();

		if (activeLime)
		{
			btn.Grad(ui, CyberTokens.LimeDark, 90f);
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow);
		}
		else if (btn.Result().Hovered)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.BgBlackBtnHover;
			st.BorderColor = CyberTokens.Lime;
		}

		EgoColor fg = activeLime ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary;
		if (icon != CyberIcon.None)
			CyberIcons.Render(ui, $"{id}_ic", icon, MathF.Max(13f, fontSize + 1f), activeLime ? CyberTokens.LimeTextDark : (borderOverride ?? fg));

		ui.Label($"{id}_t", label).Bold().FontSize(fontSize).Color(fg);
		return btn.Clicked();
	}

	/// <summary>设置页左侧分类导航按钮（未激活：深钢蓝 + 3.5px 酸柠绿左竖条；激活：实心酸柠绿渐变辉光 + 深黑粗字）。</summary>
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
			.Bg(active ? CyberTokens.LimeBright : CyberTokens.BgSubmenuRow)
			.Border(active ? 1.8f : 1f, active ? CyberTokens.LimeBright : EgoColor.FromRgba(62, 98, 128, 155))
			.Interactive();

		bool hov = row.Result().Hovered;
		if (active)
		{
			row.Grad(ui, CyberTokens.LimeDark, 90f);
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, CyberTokens.LimeGlow);
		}
		else if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = CyberTokens.BgSubmenuRowHover;
			st.BorderColor = CyberTokens.Lime;
		}

		if (!active)
		{
			using (ui.Div($"{id}_bar")
				.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(3.5f, height)
				.Bg(hov ? CyberTokens.LimeBright : CyberTokens.Lime))
			{ }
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
			.Pad(0f, 16f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(accentPrimary ? EgoColor.FromRgba(24, 54, 48, 246) : CyberTokens.BgSubmenuRow)
			.Border(1f, EgoColor.FromRgba(62, 98, 128, 155))
			.Interactive();

		bool hov = row.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(row.NodeIndex).Style;
			st.Background = accentPrimary ? EgoColor.FromRgba(32, 74, 62, 250) : CyberTokens.BgSubmenuRowHover;
			st.BorderColor = CyberTokens.Lime;
		}

		using (ui.Div($"{id}_bar")
			.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(3.5f, height)
			.Bg(hov ? CyberTokens.LimeBright : CyberTokens.Lime))
		{ }

		ui.Label($"{id}_lbl", label).Bold().FontSize(15f).Color(accentPrimary ? CyberTokens.LimeBright : CyberTokens.TextPrimary);

		using (ui.Row($"{id}_r").Gap(8f).Align(EgoAlign.Center))
		{
			if (!string.IsNullOrEmpty(rightHint))
				ui.Label($"{id}_h", rightHint).FontSize(12.5f).Color(CyberTokens.TextMuted);
			ui.Label($"{id}_ch", "›").Bold().FontSize(20f).Color(hov ? CyberTokens.LimeBright : CyberTokens.TextMuted);
		}
		return row.Clicked();
	}

	// =========================================================================
	// 4. Master-Style Settings Cards (Sliders, Pickers, Toggles)
	// =========================================================================

	/// <summary>设置页交互式音量/数值滑块卡（对应参考图 3 的荧光绿滑轨 + 白色大圆滑块，支持点击与拖动）。</summary>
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
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, EgoColor.FromRgba(184, 238, 24, 65));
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

			// Interactive slider track (click or drag anywhere along track)
			using (var track = ui.Div($"{id}_tr").Size(trackW, 28f).Shrink(0f).Interactive())
			{
				EgoRect trRect = ui.GetLastRect(ui.Arena.Get(track.NodeIndex).Id);
				if ((track.Result().Active || track.Clicked()) && trRect.Width > 1f)
				{
					float nextVal = Math.Clamp((ui.Input.PointerPos.X - trRect.X) / trRect.Width, 0f, 1f);
					if (MathF.Abs(nextVal - value01) > 0.004f)
					{
						value01 = nextVal;
						changed = true;
					}
				}

				float fillW = MathF.Max(2f, trackW * value01);
				// Background rail
				using (ui.Div($"{id}_rail").Position(EgoPosition.Absolute).Inset(12f, 0f).Size(trackW, 4f)
					.Bg(EgoColor.FromRgba(52, 68, 88, 220)).Radius(2f))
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

	/// <summary>设置页选项卡片（左白字标题 + 右荧光绿当前值与 &gt; 箭头 + 底部说明，点击弹出居中单选弹窗）。</summary>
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
			st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, EgoColor.FromRgba(184, 238, 24, 95));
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

	/// <summary>设置页开关卡片（点击即刻切换，右侧显示酸柠绿「有/开启」或银灰「否/关闭」）。</summary>
	public static bool SettingToggleCard(
		EgoUi ui,
		string id,
		string title,
		bool isOn,
		string onLabel,
		string offLabel,
		string description,
		float width,
		float indentPx = 0f) =>
		SettingValueCard(
			ui, id, title,
			isOn ? onLabel : offLabel,
			description, width, indentPx,
			showChevron: false,
			valueColor: isOn ? CyberTokens.LimeBright : CyberTokens.TextMuted);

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
			.Bg(selected ? CyberTokens.LimeBright : CyberTokens.BgBlackBtn)
			.Border(selected ? 2f : 1.3f, selected ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
			.Radius(radius)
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
			st.Background = EgoColor.FromRgba(18, 30, 22, 248);
			st.BorderColor = CyberTokens.Lime;
			st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, EgoColor.FromRgba(184, 238, 24, 90));
		}

		// Left Acid-Lime Radio Circle Indicator (✓ when selected)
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
					.Color(selected ? EgoColor.FromHex("#1D2E08") : CyberTokens.TextMuted);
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

		using (var scrim = ui.Div($"{id}_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(zIndex - 1).Interactive().CapturePointer())
		{
			if (scrim.Clicked())
				cancelled = true;
		}

		float mw = MathF.Min(540f, vpW - 40f);
		float mh = MathF.Min(MathF.Max(420f, options.Count * 58f + 190f), vpH - 24f);
		float topY = (vpH - mh) * 0.5f;
		float leftX = (vpW - mw) * 0.5f;

		using (ui.Column(id)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).ZIndex(zIndex)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorderDim)
			.Shadow(0f, 16f, 44f, EgoColor.FromRgba(0, 0, 0, 225))
			.CapturePointer())
		{
			using (ui.Row($"{id}_hdr").Size(mw, 56f).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(10, 18, 28, 240)))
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
				.Bg(EgoColor.FromRgba(5, 10, 18, 238))
				.Border(1f, CyberTokens.CyanHairline))
			{
				if (ChamferSlashButton(ui, $"{id}_cancel", "取消", MathF.Min(340f, mw - 56f), 44f, primary: false, fontSize: 15f))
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

		using (ui.Div($"{id}_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).ZIndex(zIndex - 1).CapturePointer())
		{ }

		float mw = MathF.Min(600f, vpW - 60f);
		float mh = 264f;
		float leftX = (vpW - mw) * 0.5f;
		float topY = (vpH - mh) * 0.48f;

		using (ui.Column(id)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).ZIndex(zIndex)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 42f, EgoColor.FromRgba(0, 0, 0, 230)).CapturePointer())
		{
			using (ui.Row($"{id}_hdr").Size(mw, 54f).Shrink(0f).Gap(10f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(12, 18, 26, 240)))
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

			using (ui.Column($"{id}_body").Grow(1f).Pad(16f, 24f).Gap(18f).Align(EgoAlign.Center).Justify(EgoJustify.Center))
			{
				float boxW = mw - 48f;
				float boxH = 84f;
				using (ui.Div($"{id}_msg_wrap").Size(boxW, boxH).Shrink(0f)
					.Bg(EgoColor.FromRgba(18, 30, 44, 155)))
				{
					using (ui.Scroll($"{id}_scr").Position(EgoPosition.Absolute).Inset(10f, 14f).Size(boxW - 28f, boxH - 20f))
					{
						ui.Label($"{id}_msg", message).Width(boxW - 36f).Bold().FontSize(15f).Color(CyberTokens.TextPrimary);
					}
					TechCornerBrackets(ui, $"{id}_br", boxW, boxH);
				}

				float btnW = string.IsNullOrEmpty(secondaryLabel)
					? MathF.Min(260f, boxW * 0.6f)
					: MathF.Min(230f, (boxW - 20f) * 0.5f);
				using (ui.Row($"{id}_btns").Gap(20f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (!string.IsNullOrEmpty(secondaryLabel) &&
						ChamferSlashButton(ui, $"{id}_sec", secondaryLabel, btnW, 44f, primary: false, fontSize: 15f))
						secondaryClicked = true;

					if (ChamferSlashButton(ui, $"{id}_pri", primaryLabel, btnW, 44f, primary: true, fontSize: 15f))
						primaryClicked = true;
				}
			}
		}
	}
}
