using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>高清程序化卡面的离屏绘制。</summary>
public static partial class CyberProceduralCardRenderer
{
	private static Color ToGodot(EgoColor c) => new(c.Rf, c.Gf, c.Bf, c.Af);

	/// <summary>
	/// Transient offscreen <see cref="Control"/> that draws the 720×1048 Procedural Composite Full Card
	/// using Godot's crisp HarfBuzz text shaping and anti-aliased geometry.
	/// </summary>
	private sealed partial class ExportCardCanvasControl : Control
	{
		private readonly CardRenderSpec _spec;
		private readonly Texture2D? _artTex;
		private readonly Font _regFont;
		private readonly Font _boldFont;
		private readonly Font _monoFont;
		private readonly CardSkinFonts _fonts;

		public ExportCardCanvasControl(CardRenderSpec spec, Texture2D? artTex, EgoGuiCanvasHost host)
		{
			_spec = spec;
			_artTex = artTex;
			_fonts = host.CardSkin.Fonts;
			var (reg, bold, mono) = host.GetActiveFonts();
			_regFont = reg ?? ThemeDB.FallbackFont;
			_boldFont = bold ?? _regFont;
			_monoFont = mono ?? _regFont;
		}

		public override void _Draw()
		{
			const float w = ExportWidth;
			const float h = ExportHeight;
			CardFramePalette pal = ResolveFramePalette(_spec.CardType);
			bool isMonster = (_spec.CardType & (int)CardType.Monster) != 0;
			bool isXyz = (_spec.CardType & (int)CardType.Xyz) != 0;
			bool isLink = (_spec.CardType & (int)CardType.Link) != 0;
			bool isSpell = (_spec.CardType & (int)CardType.Spell) != 0;
			bool isTrap = (_spec.CardType & (int)CardType.Trap) != 0;

			// 1. Outer obsidian border
			DrawRect(new Rect2(0, 0, w, h), new Color("#12151E"), filled: true);
			DrawRect(new Rect2(3, 3, w - 6, h - 6), ToGodot(pal.TrimDark), filled: false, width: 3f);

			// 2. Inner gradient card body
			const float b = 24f;
			var inner = new Rect2(b, b, w - b * 2f, h - b * 2f);
			DrawVerticalGradientRect(inner, ToGodot(pal.BodyTop), ToGodot(pal.BodyBot));
			if (pal.IsPendulum)
			{
				float splitY = inner.Position.Y + inner.Size.Y * 0.52f;
				DrawVerticalGradientRect(
					new Rect2(inner.Position.X, splitY, inner.Size.X, inner.End.Y - splitY),
					ToGodot(pal.LowerPendulumTop),
					ToGodot(pal.LowerPendulumBot));
			}
			DrawRect(inner, ToGodot(pal.TrimBright.WithAlpha(0.85f)), filled: false, width: 2.5f);

			// 3. Nameplate + Attribute Orb
			float padX = 32f;
			float nameX = inner.Position.X + padX;
			float nameY = inner.Position.Y + 24f;
			float nameW = inner.Size.X - padX * 2f;
			float nameH = 82f;
			var nameRect = new Rect2(nameX, nameY, nameW, nameH);
			DrawRect(nameRect, ToGodot(pal.NameplateBg), filled: true);
			DrawRect(nameRect, ToGodot(pal.TrimBright.WithAlpha(0.9f)), filled: false, width: 2.2f);

			string cardName = string.IsNullOrWhiteSpace(_spec.Name) ? $"Card #{_spec.Code}" : _spec.Name;
			DrawTextBox(new Rect2(nameX + 18f, nameY + 6f, nameW - 96f, nameH - 12f),
				Styled(cardName.ReplaceLineEndings(" "), EgoFontRole.Heading), ToGodot(pal.NameplateText), 40, 20);

			(string attrGlyph, EgoColor attrBg, EgoColor attrRim) = CyberTokens.ResolveAttributeVisual(_spec.CardType, _spec.Attribute);
			Vector2 attrCenter = new(nameRect.End.X - 38f, nameY + nameH * 0.5f);
			DrawCircle(attrCenter, 28f, ToGodot(attrBg));
			DrawArc(attrCenter, 28f, 0f, Mathf.Tau, 40, ToGodot(attrRim), 3f, antialiased: true);
			DrawTextBox(new Rect2(attrCenter.X - 24f, attrCenter.Y - 24f, 48f, 48f),
				new ExportRun(attrGlyph, _boldFont), Colors.White, 30, 16, HorizontalAlignment.Center);

			// 4. Stars / Ranks / Link / Spell-Trap Subtitle
			float subY = nameRect.End.Y + 14f;
			float subH = 44f;
			if (isMonster && !isLink)
			{
				int lv = Math.Clamp(_spec.Level & 0xFF, 0, 13);
				float r = lv > 10 ? 15f : 18f;
				float step = r * 2f + 8f;
				float startX = isXyz
					? (nameX + r + 4f)
					: (nameRect.End.X - r - 4f - Math.Max(0, lv - 1) * step);
				Color orbFill = isXyz ? new Color("#141824") : new Color("#C83E1A");
				Color orbRim = new Color("#FFE066");
				for (int i = 0; i < lv; i++)
				{
					Vector2 sc = new(startX + i * step, subY + subH * 0.5f);
					DrawCircle(sc, r, orbFill);
					DrawArc(sc, r, 0f, Mathf.Tau, 28, orbRim, 2.2f, antialiased: true);
					_boldFont.DrawString(GetCanvasItem(), new Vector2(sc.X - r, sc.Y + r * 0.42f), "★", HorizontalAlignment.Center, r * 2f, (int)(r * 1.25f), orbRim);
				}
			}
			else if (isLink || isSpell || isTrap)
			{
				string subtitle = isLink
					? ViewText.Format("ui.components.cyber_procedural_card_renderer.draw", ("value", _spec.Level & 0xFF))
					: CyberTokens.FormatRaceBracket(_spec.CardType, _spec.Race);
				DrawTextBox(new Rect2(nameX, subY, nameW, subH), Styled(subtitle, EgoFontRole.Subtitle),
					isLink ? new Color("#D4F2FF") : Colors.White, 24, 15, HorizontalAlignment.Right);
			}

			// 5. Artwork Frame
			float artW = 540f;
			float artH = pal.IsPendulum ? 430f : 500f;
			float artX = (w - artW) * 0.5f;
			float artY = subY + subH + 10f;
			var bezelRect = new Rect2(artX - 8f, artY - 8f, artW + 16f, artH + 16f);
			DrawRect(bezelRect, new Color("#141926"), filled: true);
			DrawRect(bezelRect, ToGodot(pal.TrimDark), filled: false, width: 4f);

			var artRect = new Rect2(artX, artY, artW, artH);
			if (_artTex is not null)
			{
				float tw = MathF.Max(1f, _artTex.GetWidth());
				float th = MathF.Max(1f, _artTex.GetHeight());
				float aspect = tw / th;
				// 从原始插画或整卡的插画区域居中裁取，保持长宽比。
				var src = aspect is >= 0.60f and < 0.82f
					? new Rect2(tw * 0.13f, th * 0.21f, tw * 0.74f, th * 0.48f)
					: new Rect2(0, 0, tw, th);
				float scale = MathF.Min(src.Size.X / artW, src.Size.Y / artH);
				Vector2 crop = artRect.Size * scale;
				DrawTextureRectRegion(_artTex, artRect, new Rect2(src.GetCenter() - crop * 0.5f, crop));
			}
			else
			{
				DrawRect(artRect, ToGodot(pal.BodyBot), filled: true);
			}

			if (isLink)
				DrawExportLinkArrows(bezelRect, _spec.LinkMarker);

			float cursorY = bezelRect.End.Y + 18f;
			var description = SplitDescription(in _spec);

			// 6. Optional Pendulum Scale Strip
			if (pal.IsPendulum)
			{
				float pH = 92f;
				float scW = 76f;
				var pRect = new Rect2(nameX, cursorY, nameW, pH);
				DrawRect(pRect, new Color(0.95f, 0.93f, 0.88f, 0.94f), filled: true);
				DrawRect(new Rect2(nameX, cursorY, scW, pH), new Color("#1A5598"), filled: true);
				DrawRect(new Rect2(pRect.End.X - scW, cursorY, scW, pH), new Color("#9C2434"), filled: true);
				DrawRect(pRect, ToGodot(pal.TrimBright), filled: false, width: 2f);

				DrawTextBox(new Rect2(nameX + 3f, cursorY, scW - 6f, pH), Styled(_spec.LScale.ToString(), EgoFontRole.Numeric),
					Colors.White, 34, 16, HorizontalAlignment.Center);
				DrawTextBox(new Rect2(pRect.End.X - scW + 3f, cursorY, scW - 6f, pH), Styled(_spec.RScale.ToString(), EgoFontRole.Numeric),
					Colors.White, 34, 16, HorizontalAlignment.Center);
				DrawTextBox(new Rect2(nameX + scW + 10f, cursorY + 8f, nameW - scW * 2f - 20f, pH - 16f),
					Styled(description.Pendulum, EgoFontRole.Body), new Color("#1A1E28"), 19, 13, wrap: true);
				cursorY += pH + 12f;
			}

			// 7. Effect Box + ATK / DEF
			var descRect = new Rect2(nameX, cursorY, nameW, inner.End.Y - cursorY - 42f);
			DrawEffectBox(descRect, description.Body, ToGodot(pal.TrimDark), isMonster, isLink);

			// 8. Footer Passcode & Neutral EgoPro Mark
			Color microCol = pal.IsLightFrame ? new Color("#1E2430") : new Color(0.92f, 0.94f, 0.98f, 0.85f);
			string passcode = _spec.Code > 0 ? _spec.Code.ToString("D8") : "00000000";
			var footer = new Rect2(nameX, descRect.End.Y + 3f, nameW, 36f);
			DrawTextBox(footer, Styled(passcode, EgoFontRole.Serial), microCol, 20, 14);
			DrawTextBox(footer, new ExportRun("EgoPro", _boldFont), microCol, 18, 14, HorizontalAlignment.Right);
		}

		private void DrawVerticalGradientRect(Rect2 r, Color top, Color bot)
		{
			Vector2[] pts = [r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y)];
			Color[] cols = [top, top, bot, bot];
			DrawPolygon(pts, cols);
		}

		private void DrawExportLinkArrows(Rect2 bezel, int mask)
		{
			ReadOnlySpan<(int Bit, float Nx, float Ny, string Glyph)> arrows =
			[
				(0x040, 0.02f, 0.02f, "◤"),
				(0x080, 0.50f, 0.00f, "▲"),
				(0x100, 0.98f, 0.02f, "◥"),
				(0x008, 0.00f, 0.50f, "◀"),
				(0x020, 1.00f, 0.50f, "▶"),
				(0x001, 0.02f, 0.98f, "◣"),
				(0x002, 0.50f, 1.00f, "▼"),
				(0x004, 0.98f, 0.98f, "◢"),
			];
			const float sz = 36f;
			for (int i = 0; i < arrows.Length; i++)
			{
				var a = arrows[i];
				if ((mask & a.Bit) == 0)
					continue;
				var rr = new Rect2(
					bezel.Position.X + a.Nx * bezel.Size.X - sz * 0.5f,
					bezel.Position.Y + a.Ny * bezel.Size.Y - sz * 0.5f,
					sz, sz);
				DrawRect(rr, new Color(0.05f, 0.08f, 0.15f, 0.88f), filled: true);
				DrawRect(rr, new Color("#FF5E52"), filled: false, width: 2.2f);
				_boldFont.DrawString(GetCanvasItem(), new Vector2(rr.Position.X, rr.Position.Y + sz * 0.76f), a.Glyph, HorizontalAlignment.Center, sz, 24, new Color("#FF7852"));
			}
		}
	}
}
