using EgoGui.Core;
using YGOProSharp.Abstractions.Ocg.Enums;
using CardSpec = EgoPro.GodotBridge.UI.CyberProceduralCardRenderer.CardRenderSpec;

namespace EgoPro.GodotBridge.UI;

/// <summary>按 1394 × 2031 空白卡面的开窗定位。缩略图只显示可容纳的行，完整效果仍由详情栏提供。</summary>
internal readonly struct CardSkinPreview(EgoUi ui, EgoGuiCanvasHost host, float sx, float sy)
{
	private static readonly EgoColor Ink = EgoColor.FromHex("#0A0D13");

	internal static bool TryRender(EgoUi ui, EgoGuiCanvasHost host, string id, float w, float h, in CardSpec card)
	{
		if (card.Code <= 0 || card.ArtTextureId == 0 || w <= 0f || h <= 0f) return false;
		CardType type = (CardType)card.CardType;
		Span<ulong> arrows = type.HasFlag(CardType.Link) ? stackalloc ulong[CardSkinLayers.Arrows.Length] : [];
		if (!CardSkinLayers.TryResolve(host.CardSkin, in card, arrows, out var layers)) return false;

		using var face = ui.Div(id).Size(w, h).Shrink(0f).Overflow(EgoOverflow.Hidden);
		ui.Image("frame", layers.Frame).Size(w, h);
		var preview = new CardSkinPreview(ui, host, w / 1394f, h / 2031f);
		preview.Art(in card, layers);
		for (int i = 0; i < arrows.Length; i++)
		{
			var arrow = CardSkinLayers.Arrows[i];
			preview.Image(arrow.Direction, arrows[i], arrow.Bounds);
		}
		preview.Heading(in card, type, layers);
		preview.Effect(in card, type);
		return true;
	}

	private void Art(in CardSpec card, CardSkinLayers layers)
	{
		bool pendulum = layers.Pendulum != 0;
		EgoRect art = pendulum ? new(90, 362, 1214, 902) : new(169, 374, 1056, 1056);
		using (Box("artwork", art).Overflow(EgoOverflow.Hidden))
		{
			var tint = CyberProceduralCardRenderer.ResolveFramePalette(card.CardType).TrimBright;
			CardPreviewArt.Illustration(ui, art.Width * sx, art.Height * sy, in card, tint, pendulum);
		}
		Image("art_border", layers.ArtBorder, pendulum ? new(68, 341, 1257, 914) : new(116, 321, 1162, 1162));
		if (!pendulum) return;

		Image("pendulum", layers.Pendulum, new(68, 1250, 1257, 681));
		Line("left_scale", card.LScale.ToString(), new(87, 1382, 112, 111), EgoFontRole.Numeric, 78, Ink, EgoAlign.Center);
		Line("right_scale", card.RScale.ToString(), new(1195, 1382, 112, 111), EgoFontRole.Numeric, 78, Ink, EgoAlign.Center);
	}

	private void Heading(in CardSpec card, CardType type, CardSkinLayers layers)
	{
		bool spellTrap = (type & (CardType.Spell | CardType.Trap)) != 0;
		bool rank = type.HasFlag(CardType.Xyz);
		bool dark = spellTrap || rank || (type & (CardType.Fusion | CardType.Ritual | CardType.Link | CardType.Token)) != 0;
		EgoColor nameColor = dark ? EgoColor.White : Ink;
		string title = string.IsNullOrWhiteSpace(card.Name) ? $"#{card.Code}" : card.Name;
		Line("name", title, new(107, 76, 1035, 155), EgoFontRole.Heading, 117, nameColor);
		Image("attribute", layers.Attribute, new(1166, 95, 128, 128));
		Line("passcode", card.Code.ToString("D8"), new(99, 1910, 550, 90), EgoFontRole.Serial, 50, nameColor);

		if (spellTrap)
		{
			bool subtype = layers.Symbol != 0;
			Line("subtype", CyberTokens.FormatRaceBracket(card.CardType, card.Race),
				new(118, 236, subtype ? 1060 : 1150, 105), EgoFontRole.Subtitle, 72, Ink, EgoAlign.End);
			if (subtype) Image("subtype_icon", layers.Symbol, new(1190, 250, 72, 72));
		}
		else if (layers.Symbol != 0)
		{
			int count = Math.Min(13, card.Level & 0xFF);
			float start = count == 13 ? 102f : rank ? 148f : 1246f - count * 92f;
			for (int i = 0; i < count; i++)
				Image($"star_{i}", layers.Symbol, new(start + i * 92, 245, 88, 88));
		}
	}

	private void Effect(in CardSpec card, CardType type)
	{
		var description = CyberProceduralCardRenderer.SplitDescription(in card);
		if (type.HasFlag(CardType.Pendulum))
			Body("pendulum_text", description.Pendulum, new(217, 1280, 960, 207), EgoFontRole.Body);

		bool monster = type.HasFlag(CardType.Monster);
		float top = 1527, bottom = 1904;
		if (monster)
		{
			// 给英文下伸部和标点留出与攻守分隔线之间的空隙。
			bottom = Stats(in card, type.HasFlag(CardType.Link), bottom) - 12f;
			string race = CyberTokens.FormatRaceBracket(card.CardType, card.Race);
			float height = MathF.Max(88f, host.MeasureStyledLineHeight(race, FontSize(63), true, EgoFontRole.Subtitle) / sy);
			Line("race", race, new(104, top, 1186, height), EgoFontRole.Subtitle, 63, Ink);
			top += height;
		}
		bool flavor = monster && type.HasFlag(CardType.Normal) && !type.HasFlag(CardType.Effect);
		Body("effect", description.Body, new(113, top, 1168, bottom - top), flavor ? EgoFontRole.Italic : EgoFontRole.Body);
	}

	private float Stats(in CardSpec card, bool link, float bottom)
	{
		var stats = CyberProceduralCardRenderer.StatSegments(in card, link);
		var role = link ? EgoFontRole.Rating : EgoFontRole.Numeric;
		float size = FontSize(69);
		var right = host.MeasureStyledText(stats.DefenseOrLink, size, true, float.PositiveInfinity, role);
		float height = MathF.Max(98f, MathF.Max(right.Y, host.MeasureStyledLineHeight(stats.Attack, size, true, EgoFontRole.Numeric)) / sy);
		float y = bottom - height;
		float width = Math.Clamp(right.X / sx + 8f, 210, 555);
		float rule = y - 1f / sy;
		using (Box("rule", new(117, rule, 1160, 1f / sy)).Bg(Ink)) { }
		Line("attack", stats.Attack, new(117, y, 1110 - width, height), EgoFontRole.Numeric, 69, Ink, EgoAlign.End);
		Line("defense", stats.DefenseOrLink, new(1277 - width, y, width, height), role, 69, Ink, EgoAlign.End);
		return rule;
	}

	private void Body(string id, string text, EgoRect box, EgoFontRole role)
	{
		if (string.IsNullOrWhiteSpace(text) || box.Height <= 0) return;
		// 绘制器按整数像素折行。卡面放大时优先容纳完整短文，缩略图不再压小已有的小字。
		float width = MathF.Floor(box.Width * sx);
		float available = box.Height * sy;
		float font = FontSize(56);
		float minimum = MathF.Max(12f / host.UiFontScale, FontSize(42));
		float height = host.MeasureStyledText(text, font, false, width, role).Y;
		while (height > available && font > minimum)
		{
			font = MathF.Max(minimum, font - 4f * sx / host.UiFontScale);
			height = host.MeasureStyledText(text, font, false, width, role).Y;
		}

		int lines = 0;
		if (height > available)
		{
			const float gap = EgoGuiLowLevelDrawer.LineGapPx;
			float line = host.MeasureStyledLineHeight(text, font, false, role);
			lines = (int)((available + gap) / (line + gap));
			if (lines == 0) return;
			height = lines * line + (lines - 1) * gap;
		}
		using var area = Box(id, box).Overflow(EgoOverflow.Hidden);
		var label = ui.Label("body", text).Size(width, height).Color(Ink).Typeface(role).FontSize(font);
		if (lines > 0) label.Ellipsis(lines);
	}

	private float FontSize(float size) => MathF.Max(10f, size * sx) / host.UiFontScale;

	private void Line(string id, string text, EgoRect box, EgoFontRole role, float size, EgoColor color,
		EgoAlign align = EgoAlign.Start)
	{
		bool bold = role != EgoFontRole.Serial;
		float width = box.Width * sx, height = box.Height * sy;
		float font = FontSize(size);
		float minimum = FontSize(size * 0.66f);
		// 同一个名字换语言或回退字体后字宽会变。按实际字形缩到可读下限，再由单行控件省略。
		var measured = host.MeasureStyledText(text, font, bold, float.PositiveInfinity, role);
		while (font > minimum && (measured.X > width || measured.Y > height))
		{
			float fit = MathF.Min(width / measured.X, height / measured.Y);
			font = MathF.Max(minimum, MathF.Min(font - 0.5f, font * fit));
			measured = host.MeasureStyledText(text, font, bold, float.PositiveInfinity, role);
		}
		float lineHeight = MathF.Max(height, measured.Y);
		using var area = ui.Div(id).Position(EgoPosition.Absolute)
			.Inset(box.Y * sy + (height - lineHeight) / 2f, box.X * sx)
			.Size(width, lineHeight).Overflow(EgoOverflow.Hidden);
		ui.Label("text", text).Size(width, lineHeight).Typeface(role).Bold(bold)
			.TextAlign(align).Color(color).FontSize(font).Ellipsis(1);
	}

	private void Image(string id, ulong texture, EgoRect box)
	{
		using var area = Box(id, box);
		ui.Image("texture", texture).Size(box.Width * sx, box.Height * sy);
	}

	private EgoNodeScope Box(string id, EgoRect box) => ui.Div(id)
		.Position(EgoPosition.Absolute).Inset(box.Y * sy, box.X * sx).Size(box.Width * sx, box.Height * sy);
}
