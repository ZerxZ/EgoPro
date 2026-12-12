using EgoGui.Core;
using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 全局统一的赛博电竞风 3D 卡盒 + 3 卡扇形封面牌组方卡组件：
/// 复用于卡组编辑器「我的牌组」大厅（<see cref="DeckHubViews"/>）与游戏设置「卡组可视化选择墙」（<see cref="DuelSettingsModal"/>）。
/// 100% 程序化几何与渐变绘制，零第三方版权资产。
/// </summary>
public static class CyberDeckBoxCard
{
	public readonly record struct CardVisual(ulong TexId, int CardType);

	public static EgoColor ResolveDeckCaseColor(DeckCosmeticsCatalog? catalog, string deckId, int explicitCaseId = -1)
	{
		if (catalog is not null)
		{
			if (explicitCaseId >= 0)
				return EgoColor.FromHex(catalog.ResolveCase(explicitCaseId).AccentHex);

			DeckCustomAppearanceOverride ov = catalog.GetDeckOverride(deckId);
			if (!string.IsNullOrWhiteSpace(ov.AccentHex))
				return EgoColor.FromHex(ov.AccentHex);
		}

		int hash = Math.Abs(StringComparer.OrdinalIgnoreCase.GetHashCode(deckId ?? ""));
		return (hash % 6) switch
		{
			0 => EgoColor.FromHex("#4BA8E8"),
			1 => EgoColor.FromHex("#C06CF0"),
			2 => EgoColor.FromHex("#E85D4A"),
			3 => EgoColor.FromHex("#46C98C"),
			4 => EgoColor.FromHex("#E9B854"),
			_ => EgoColor.FromHex("#6C88F0"),
		};
	}

	public static (string Label, EgoColor Color) ResolveSourceBadge(string sourceKind) => (sourceKind ?? "").Trim().ToLowerInvariant() switch
	{
		"local" => (ViewText.Get("ui.components.cyber_deck_box_card.source_badge"), CyberTokens.LimeBright),
		"external_user" => (ViewText.Get("ui.components.cyber_deck_box_card.source_badge.2"), CyberTokens.CyanBright),
		"external_ai" => (ViewText.Get("ui.components.cyber_deck_box_card.source_badge.3"), CyberTokens.Violet),
		"builtin" => (ViewText.Get("ui.components.cyber_deck_box_card.source_badge.4"), CyberTokens.Gold),
		_ => (ViewText.Get("ui.components.cyber_deck_box_card.source_badge.5"), CyberTokens.SilverBorder),
	};

	/// <summary>
	/// 渲染一张完整的 45° 斜切黑底牌组选择方卡（含顶部状态/来源徽章、中间 3 卡扇形 + 3D 卡盒展台、底部卡组名与主/额/副张数）。
	/// </summary>
	public static bool RenderTile(
		EgoUi ui,
		string id,
		string deckId,
		string displayName,
		string sourceKind,
		int mainCount,
		int extraCount,
		int sideCount,
		IReadOnlyList<int> pickupCodes,
		DeckCosmeticsCatalog? cosmetics,
		Func<int, CardVisual> resolveCard,
		float cw,
		float ch,
		bool isSelected = false,
		string? topLeftTag = null,
		bool interactive = true)
	{
		using var tile = ui.Column(id)
			.Size(cw, ch).Shrink(0f).Pad(10f, 10f).Gap(4f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn)
			.Border(1.4f, CyberTokens.SilverBorder)
			.Chamfer(13f, 13f, 13f, 13f)
			.Interactive();

		EgoWidgetResult res = tile.Result();
		bool hov = interactive && res.Hovered;
		bool activeGlow = hov || isSelected;
		if (activeGlow)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(tile.NodeIndex).Style;
			st.Background = CyberTokens.LimeTileTop;
			st.GradientEnd = CyberTokens.LimeTileBot;
			st.GradientAngleDeg = 90f;
			st.BorderWidth = hov ? 2.4f : 2.0f;
			st.BorderColor = hov ? CyberTokens.LimeBright : CyberTokens.Lime;
			st.Shadow = new EgoShadow(0f, 0f, 16f, 0f, CyberTokens.LimeGlow);
		}

		// Top Row: Selected badge (left) + Source cyber badge (right)
		using (ui.Row($"{id}_top").Width(cw - 20f).Height(22f).Shrink(0f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
		{
			string? leftText = !string.IsNullOrEmpty(topLeftTag) ? topLeftTag : (isSelected ? ViewText.Get("ui.components.cyber_deck_box_card.tile.left_text") : null);
			if (!string.IsNullOrEmpty(leftText))
				ui.Label($"{id}_cur", leftText).Bold().FontSize(11.5f).Color(CyberTokens.LimeBright);
			else
				using (ui.Div($"{id}_sp").Size(4f, 4f)) { }

			(string badgeLbl, EgoColor badgeCol) = ResolveSourceBadge(sourceKind);
			using (ui.Row($"{id}_bdg").Height(20f).Pad(0f, 7f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(12, 26, 46, 210)).Border(1f, badgeCol).Radius(10f))
			{
				ui.Label($"{id}_bdgt", badgeLbl).Bold().FontSize(10.5f).Color(badgeCol);
			}
		}

		// Center: 3-Card Fan + Procedural 3D Deck Case Showcase
		float showcaseW = cw - 24f;
		float showcaseH = MathF.Max(40f, ch - 108f);
		EgoColor caseCol = ResolveDeckCaseColor(cosmetics, deckId);
		RenderShowcaseGraphic(ui, $"{id}_gfx", showcaseW, showcaseH, caseCol, pickupCodes, resolveCard);

		// Bottom: Centered Clean Deck Name + Main/Extra/Side counts
		using (ui.Column($"{id}_bot").Width(cw - 16f).Shrink(0f).Align(EgoAlign.Center).Gap(1f))
		{
			string cleanName = CleanDeckLabel(displayName);
			ui.Label($"{id}_nm", cleanName).Bold().FontSize(13.8f).MaxWidth(cw - 20f).Ellipsis(1)
				.Color(CyberTokens.TextPrimary);

			string cntStr = (mainCount + extraCount + sideCount) > 0
				? ViewText.Format("ui.components.cyber_deck_box_card.tile.cnt_str", ("main_count", mainCount), ("extra_count", extraCount), ("side_count", sideCount))
				: ViewText.Get("ui.components.cyber_deck_box_card.tile.cnt_str.2");
			ui.Label($"{id}_cnt", cntStr)
				.FontSize(11f).MaxWidth(cw - 20f).Ellipsis(1).Color(activeGlow ? CyberTokens.LimeBright : CyberTokens.TextMuted);
		}

		return interactive && res.Clicked;
	}

	/// <summary>渲染 3 卡扇形封面展台 + 程序化 3D 斜角卡盒。</summary>
	public static void RenderShowcaseGraphic(
		EgoUi ui,
		string id,
		float w,
		float h,
		EgoColor caseColor,
		IReadOnlyList<int> pickupCodes,
		Func<int, CardVisual> resolveCard)
	{
		using (ui.Div(id).Size(w, h).Shrink(0f).Overflow(EgoOverflow.Hidden))
		{
			EgoColor boxDark = EgoColor.FromRgba((byte)(caseColor.R / 3), (byte)(caseColor.G / 3), (byte)(caseColor.B / 3), 248);
			EgoColor boxMid = EgoColor.FromRgba((byte)(caseColor.R * 2 / 3), (byte)(caseColor.G * 2 / 3), (byte)(caseColor.B * 2 / 3), 248);

			bool hasPickups = pickupCodes is { Count: > 0 };
			if (hasPickups)
			{
				float centerW = MathF.Min(w * 0.42f, h * 0.56f);
				float centerH = centerW * 1.44f;
				float sideW = centerW * 0.86f;
				float sideH = sideW * 1.44f;
				float cx = (w - centerW) * 0.5f;
				float cy = MathF.Max(2f, h * 0.08f);

				if (pickupCodes.Count >= 2)
					RenderMiniShowcaseCard(ui, $"{id}_c1", pickupCodes[1], cx - sideW * 0.56f, cy + 10f, sideW, sideH, resolveCard, isHero: false);
				if (pickupCodes.Count >= 3)
					RenderMiniShowcaseCard(ui, $"{id}_c2", pickupCodes[2], cx + centerW - sideW * 0.44f, cy + 10f, sideW, sideH, resolveCard, isHero: false);
				RenderMiniShowcaseCard(ui, $"{id}_c0", pickupCodes[0], cx, cy, centerW, centerH, resolveCard, isHero: true);

				float caseW = MathF.Min(w * 0.44f, 64f);
				float caseH = MathF.Min(h * 0.34f, 44f);
				float bx = (w - caseW) * 0.5f;
				float by = h - caseH - 2f;
				RenderProceduralDeckBox(ui, $"{id}_bx", bx, by, caseW, caseH, boxMid, boxDark, caseColor);
			}
			else
			{
				float caseW = MathF.Min(w * 0.50f, 74f);
				float caseH = MathF.Min(h * 0.72f, 94f);
				float bx = (w - caseW) * 0.5f;
				float by = (h - caseH) * 0.5f + 2f;
				RenderProceduralDeckBox(ui, $"{id}_bx", bx, by, caseW, caseH, boxMid, boxDark, caseColor);
			}
		}
	}

	private static void RenderMiniShowcaseCard(
		EgoUi ui, string id, int code, float x, float y, float w, float h, Func<int, CardVisual> resolveCard, bool isHero)
	{
		CardVisual vis = resolveCard(code);
		EgoColor frameBg = CyberTokens.ResolveCardFrameBg(vis.CardType);
		EgoColor borderCol = isHero ? CyberTokens.LimeBright : CyberTokens.SilverBorder;

		using (ui.Div(id).Position(EgoPosition.Absolute).Inset(y, x).Size(w, h)
			.Pad(1.5f)
			.Bg(frameBg).Border(isHero ? 1.8f : 1.1f, borderCol).Radius(3f)
			.Shadow(0f, 4f, 10f, EgoColor.FromRgba(0, 0, 0, 175)))
		{
			if (vis.TexId != 0UL)
			{
				ui.Image($"{id}_i", vis.TexId).Size(MathF.Max(8f, w - 3f), MathF.Max(10f, h - 3f));
			}
			else
			{
				using (ui.Row($"{id}_ph").Size(MathF.Max(8f, w - 3f), MathF.Max(10f, h - 3f))
					.Justify(EgoJustify.Center).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(12, 20, 34, 210)))
				{
					ui.Label($"{id}_ph_g", "◆").FontSize(12f).Color(borderCol);
				}
			}
		}
	}

	private static void RenderProceduralDeckBox(
		EgoUi ui, string id, float x, float y, float w, float h, EgoColor topCol, EgoColor botCol, EgoColor rimCol)
	{
		using (ui.Div($"{id}_sp")
			.Position(EgoPosition.Absolute).Inset(y + 4f, x - 5f).Size(8f, MathF.Max(12f, h - 6f))
			.Bg(botCol).Border(1f, EgoColor.FromRgba(rimCol.R, rimCol.G, rimCol.B, 140))
			.Chamfer(4f, 0f, 0f, 4f))
		{ }

		using (ui.Div($"{id}_f")
			.Position(EgoPosition.Absolute).Inset(y, x).Size(w, h)
			.Bg(topCol).Grad(ui, botCol, 125f)
			.Border(1.5f, rimCol).Chamfer(6f, 6f, 4f, 4f)
			.Shadow(2f, 6f, 14f, EgoColor.FromRgba(0, 0, 0, 165)))
		{
			float lidH = MathF.Max(10f, h * 0.24f);
			using (ui.Div($"{id}_lid")
				.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(w, lidH)
				.Bg(EgoColor.FromRgba(255, 255, 255, 26))
				.Border(1f, EgoColor.FromRgba(rimCol.R, rimCol.G, rimCol.B, 120))
				.Chamfer(5f, 5f, 0f, 0f))
			{ }

			float embW = MathF.Max(14f, w * 0.34f);
			float embH = MathF.Max(8f, h * 0.16f);
			using (ui.Row($"{id}_emb")
				.Position(EgoPosition.Absolute).Inset(lidH - embH * 0.45f, (w - embW) * 0.5f)
				.Size(embW, embH).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgBlackBtn).Border(1.2f, rimCol).Chamfer(4f, 4f, 4f, 4f))
			{
				ui.Label($"{id}_et", "◆").FontSize(MathF.Max(7f, embH * 0.6f)).Color(rimCol);
			}
		}
	}

	public static string CleanDeckLabel(string raw)
	{
		string s = (raw ?? "").Trim();
		if (s.StartsWith("★ ", StringComparison.Ordinal))
			s = s[2..].Trim();
		if (s.StartsWith('[') && s.IndexOf(']') is int end && end > 0 && end < s.Length - 1)
			s = s[(end + 1)..].Trim();
		return string.IsNullOrEmpty(s) ? (raw ?? ViewText.Get("ui.components.cyber_deck_box_card.clean_deck_label")) : s;
	}
}
