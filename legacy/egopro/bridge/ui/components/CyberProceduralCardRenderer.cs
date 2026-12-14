using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 实时预览使用卡面包图层，图层不完整时使用程序化版式。
/// PNG 导出独立使用程序化版式或原始卡图。
/// </summary>
public static partial class CyberProceduralCardRenderer
{
	public const float StandardAspect = 59f / 86f;
	public const int ExportWidth = 720;
	public const int ExportHeight = 1048;

	public readonly record struct CardRenderSpec(
		int Code,
		int Alias,
		string Name,
		string Description,
		int CardType,
		int Attribute,
		int Race,
		int Level,
		int Attack,
		int Defense,
		int LinkMarker,
		int LScale,
		int RScale,
		int Ot,
		ulong ArtTextureId,
		float ArtAspect,
		string? OverrideAtkText = null,
		string? OverrideDefText = null,
		byte FoilRarity = 0,
		float FoilTiltX = 0f,
		float FoilTiltY = 0f);

	// =========================================================================
	// 1. Live EgoGui preview
	// =========================================================================

	public static void RenderInEgoGui(EgoUi ui, string id, float w, float h, in CardRenderSpec spec, EgoGuiCanvasHost? host = null)
	{
		if (host is not null && CardSkinPreview.TryRender(ui, host, id, w, h, in spec))
			return;

		CardFramePalette pal = ResolveFramePalette(spec.CardType);
		bool isMonster = (spec.CardType & (int)CardType.Monster) != 0;
		bool isXyz = (spec.CardType & (int)CardType.Xyz) != 0;
		bool isLink = (spec.CardType & (int)CardType.Link) != 0;
		bool isSpell = (spec.CardType & (int)CardType.Spell) != 0;
		bool isTrap = (spec.CardType & (int)CardType.Trap) != 0;
		var description = SplitDescription(in spec);

		float bezel = MathF.Max(4f, w * 0.032f);
		float innerW = MathF.Max(20f, w - bezel * 2f);
		float innerH = MathF.Max(20f, h - bezel * 2f);

		EgoColor outerRim = spec.FoilRarity > 0
			? CyberPrimitives.ResolveRarityStyle(spec.FoilRarity).Rim
			: pal.TrimDark;

		using (ui.Div(id).Size(w, h).Shrink(0f)
			.Bg(EgoColor.FromHex("#12151E")).Border(spec.FoilRarity > 0 ? 2.1f : 1.5f, outerRim).Radius(6f)
			.Overflow(EgoOverflow.Hidden))
		{
			// Inner Metallic Frame Body (supports split Pendulum lower emerald gradient)
			using (ui.Div($"{id}_body")
				.Position(EgoPosition.Absolute).Inset(bezel, bezel).Size(innerW, innerH)
				.Bg(pal.BodyTop).Grad(ui, pal.BodyBot, 145f)
				.Border(1.1f, pal.TrimBright.WithAlpha(0.75f)).Radius(3f)
				.Overflow(EgoOverflow.Hidden))
			{
				if (pal.IsPendulum)
				{
					float splitY = innerH * 0.52f;
					using (ui.Div($"{id}_pend_bg")
						.Position(EgoPosition.Absolute).Inset(splitY, 0f).Size(innerW, innerH - splitY)
						.Bg(pal.LowerPendulumTop).Grad(ui, pal.LowerPendulumBot, 160f))
					{ }
				}

				// Subtle diagonal celestial sheen strip (pure procedural EgoPro motif)
				using (ui.Div($"{id}_sheen")
					.Position(EgoPosition.Absolute).Inset(0f, 0f).Size(innerW, innerH * 0.22f)
					.Bg(EgoColor.FromRgba(255, 255, 255, 18)).Grad(ui, EgoColor.FromRgba(255, 255, 255, 0), 90f))
				{ }

				// 1) Top Nameplate Bar + Circular Attribute Emblem
				float padX = innerW * 0.045f;
				float nameY = innerH * 0.026f;
				float nameW = innerW - padX * 2f;
				float nameH = MathF.Max(20f, innerH * 0.088f);
				float attrSize = MathF.Max(16f, nameH * 0.78f);

				using (ui.Row($"{id}_nameplate")
					.Position(EgoPosition.Absolute).Inset(nameY, padX).Size(nameW, nameH)
					.Pad(0f, 6f).Gap(4f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(pal.NameplateBg).Border(1.1f, pal.TrimBright.WithAlpha(0.85f)).Radius(2.5f))
				{
					float nameFont = Math.Clamp(nameH * 0.50f, 9.5f, 15.5f);
					ui.Label($"{id}_nm", string.IsNullOrWhiteSpace(spec.Name) ? $"Card #{spec.Code}" : spec.Name)
						.Grow(1f).Bold().Typeface(EgoFontRole.Heading).FontSize(nameFont).Color(pal.NameplateText).Ellipsis(1);

					CyberPrimitives.AttributeBadge(ui, $"{id}_attr", spec.CardType, spec.Attribute, attrSize);
				}

				// 2) Star / Rank / Link / Spell-Trap Subtitle Strip
				float subY = nameY + nameH + innerH * 0.012f;
				float subH = MathF.Max(13f, innerH * 0.052f);
				using (ui.Row($"{id}_sub")
					.Position(EgoPosition.Absolute).Inset(subY, padX + 2f).Size(nameW - 4f, subH)
					.Justify(isXyz ? EgoJustify.Start : EgoJustify.End).Align(EgoAlign.Center).Gap(2.2f))
				{
					if (isMonster && !isLink)
					{
						int lv = Math.Clamp(spec.Level & 0xFF, 0, 13);
						float starSz = MathF.Min(subH * 0.88f, (nameW - 10f) / Math.Max(1, lv) - 2.2f);
						starSz = Math.Clamp(starSz, 8.5f, 15.5f);
						EgoColor orbBg = isXyz ? EgoColor.FromHex("#141824") : EgoColor.FromHex("#C83E1A");
						EgoColor orbRim = EgoColor.FromHex("#FFE066");
						for (int i = 0; i < lv; i++)
						{
							using (ui.Row($"{id}_st_{i}").Size(starSz, starSz).Shrink(0f)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(orbBg).Border(1f, orbRim).Radius(starSz * 0.5f))
							{
								ui.Label($"{id}_stg_{i}", "★").Bold().FontSize(MathF.Max(7.5f, starSz * 0.64f)).Color(orbRim);
							}
						}
					}
					else if (isLink)
					{
						int rating = Math.Clamp(spec.Level & 0xFF, 1, 8);
						ui.Label($"{id}_lk_sub", ViewText.Format("ui.components.cyber_procedural_card_renderer.in_ego_gui", ("rating", rating))).Bold()
							.Typeface(EgoFontRole.Subtitle).FontSize(Math.Clamp(subH * 0.68f, 9f, 12.5f)).Color(EgoColor.FromHex("#D4F2FF"));
					}
					else if (isSpell || isTrap)
					{
						string stLabel = CyberTokens.FormatRaceBracket(spec.CardType, spec.Race);
						ui.Label($"{id}_st_sub", stLabel).Bold().Typeface(EgoFontRole.Subtitle)
							.FontSize(Math.Clamp(subH * 0.68f, 9f, 12.5f)).Color(EgoColor.White);
					}
				}

				// 3) Central Artwork Window (Square 1:1 framed window + optional 8-way Link arrows)
				float artPadX = innerW * 0.072f;
				float artW = innerW - artPadX * 2f;
				float artH = MathF.Min(artW, innerH * (pal.IsPendulum ? 0.435f : 0.485f));
				float artX = (innerW - artW) * 0.5f;
				float artY = subY + subH + innerH * 0.010f;

				using (ui.Div($"{id}_art_bezel")
					.Position(EgoPosition.Absolute).Inset(artY - 2f, artX - 2f).Size(artW + 4f, artH + 4f)
					.Bg(EgoColor.FromHex("#141926")).Border(1.6f, pal.TrimDark).Radius(2f)
					.Shadow(0f, 2f, 6f, EgoColor.FromRgba(0, 0, 0, 150)))
				{
					using (ui.Div($"{id}_art_clip")
						.Position(EgoPosition.Absolute).Inset(2f, 2f).Size(artW, artH)
						.Bg(EgoColor.FromHex("#0D1322")).Overflow(EgoOverflow.Hidden))
					{
						if (spec.ArtTextureId != 0UL)
						{
							CardPreviewArt.Illustration(ui, artW, artH, in spec, pal.TrimBright, pal.IsPendulum);
						}
						else
						{
							using (ui.Column($"{id}_art_ph").Size(artW, artH)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(6f)
								.Bg(pal.BodyBot.WithAlpha(0.72f)))
							{
								CyberIcons.Render(ui, $"{id}_art_ico", CyberIcon.Sparkles, MathF.Min(42f, artW * 0.22f), pal.TrimBright);
								ui.Label($"{id}_art_id", $"#{spec.Code}").Bold().FontSize(11f).Color(pal.TrimBright);
							}
						}
					}

					if (isLink)
						RenderEgoGuiLinkArrows(ui, $"{id}_la", artW + 4f, artH + 4f, spec.LinkMarker);
				}

				float cursorY = artY + artH + innerH * 0.018f;

				// 4) Optional Pendulum Scale Strip
				if (pal.IsPendulum)
				{
					float pH = MathF.Max(28f, innerH * 0.088f);
					float scW = MathF.Max(22f, nameW * 0.125f);
					using (ui.Row($"{id}_pend_strip")
						.Position(EgoPosition.Absolute).Inset(cursorY, padX).Size(nameW, pH)
						.Bg(EgoColor.FromRgba(242, 238, 224, 232)).Border(1.1f, pal.TrimBright).Radius(2f))
					{
						using (ui.Column($"{id}_pl").Size(scW, pH).Shrink(0f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(EgoColor.FromHex("#1A5598")))
						{
							ui.Label($"{id}_plt", "◀").FontSize(8.5f).Color(EgoColor.FromHex("#92D8FF"));
							ui.Label($"{id}_plv", spec.LScale.ToString()).Bold().FontSize(Math.Clamp(pH * 0.42f, 10f, 14f)).Color(EgoColor.White);
						}

						using (ui.Div($"{id}_pm").Grow(1f).Height(pH).Pad(2f, 4f).Overflow(EgoOverflow.Hidden))
						{
							ui.Label($"{id}_pmt", description.Pendulum).Typeface(EgoFontRole.Body)
								.Width(MathF.Max(20f, nameW - scW * 2f - 8f))
								.FontSize(Math.Clamp(pH * 0.25f, 7.5f, 9.5f))
								.Color(EgoColor.FromHex("#1A1E28")).Ellipsis(3);
						}

						using (ui.Column($"{id}_pr").Size(scW, pH).Shrink(0f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(EgoColor.FromHex("#9C2434")))
						{
							ui.Label($"{id}_prt", "▶").FontSize(8.5f).Color(EgoColor.FromHex("#FF9EA8"));
							ui.Label($"{id}_prv", spec.RScale.ToString()).Bold().FontSize(Math.Clamp(pH * 0.42f, 10f, 14f)).Color(EgoColor.White);
						}
					}
					cursorY += pH + innerH * 0.012f;
				}

				// 5) Lower Effect Text Box + ATK / DEF Footer
				float footerReserve = innerH * 0.044f;
				float boxH = MathF.Max(36f, innerH - cursorY - footerReserve);
				using (ui.Div($"{id}_desc_box")
					.Position(EgoPosition.Absolute).Inset(cursorY, padX).Size(nameW, boxH)
					.Bg(EgoColor.FromRgba(242, 236, 220, 238))
					.Border(1.2f, pal.TrimDark).Radius(2f)
					.Overflow(EgoOverflow.Hidden))
				{
					float dPad = MathF.Max(4f, nameW * 0.032f);
					float innerBoxW = MathF.Max(20f, nameW - dPad * 2f);
					float statLineH = isMonster ? MathF.Max(14f, boxH * 0.19f) : 0f;

					using (ui.Column($"{id}_desc_col")
						.Position(EgoPosition.Absolute).Inset(dPad * 0.75f, dPad)
						.Size(innerBoxW, MathF.Max(16f, boxH - dPad * 1.5f - statLineH)).Gap(2f)
						.Overflow(EgoOverflow.Hidden))
					{
						string typeHeader = CyberTokens.FormatRaceBracket(spec.CardType, spec.Race);
						if (!string.IsNullOrEmpty(typeHeader))
						{
							ui.Label($"{id}_th", typeHeader).Bold().Typeface(EgoFontRole.Subtitle)
								.FontSize(Math.Clamp(w * 0.036f, 8.2f, 10.8f))
								.Color(EgoColor.FromHex("#151924")).Ellipsis(1);
						}

						string bodyText = string.IsNullOrWhiteSpace(description.Body) ? ViewText.Get("ui.components.cyber_procedural_card_renderer.in_ego_gui.body_text") : description.Body;
						float bodyFont = bodyText.Length > 150
							? Math.Clamp(w * 0.029f, 7.2f, 8.8f)
							: Math.Clamp(w * 0.032f, 7.8f, 9.6f);
						int maxLines = Math.Clamp((int)((boxH - statLineH - 18f) / (bodyFont * 1.32f)), 2, 8);
						ui.Label($"{id}_db", bodyText).Typeface(DescriptionFace(spec.CardType))
							.Width(innerBoxW).FontSize(bodyFont)
							.Color(EgoColor.FromHex("#1D2230")).Ellipsis(maxLines);
					}

					if (isMonster)
					{
						float ruleY = boxH - statLineH - 2f;
						using (ui.Div($"{id}_st_rule")
							.Position(EgoPosition.Absolute).Inset(ruleY, dPad).Size(innerBoxW, 1f)
							.Bg(EgoColor.FromHex("#3A3428").WithAlpha(0.65f)))
						{ }

						using (ui.Row($"{id}_stat_foot")
							.Position(EgoPosition.Absolute).Inset(ruleY + 1f, dPad).Size(innerBoxW, statLineH)
							.Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(6f))
						{
							var stats = StatSegments(in spec, isLink);
							float statSize = Math.Clamp(w * 0.037f, 8.5f, 11.2f);
							var ink = EgoColor.FromHex("#121520");
							ui.Label($"{id}_sf_t", stats.Attack).Bold().Typeface(EgoFontRole.Numeric).FontSize(statSize).NoWrap().Color(ink);
							ui.Label($"{id}_sf_r", stats.DefenseOrLink).Bold().Typeface(isLink ? EgoFontRole.Rating : EgoFontRole.Numeric)
								.FontSize(statSize).NoWrap().Color(ink);
						}
					}
				}

				// 6) Bottom Micro Passcode & Neutral EgoPro Footer
				float microY = innerH - footerReserve + 2f;
				EgoColor microCol = pal.IsLightFrame ? EgoColor.FromHex("#1E2430") : EgoColor.FromRgba(235, 240, 250, 215);
				using (ui.Row($"{id}_micro")
					.Position(EgoPosition.Absolute).Inset(microY, padX).Size(nameW, footerReserve - 2f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					string codeStr = spec.Code > 0 ? spec.Code.ToString("D8") : "00000000";
					ui.Label($"{id}_mc_id", codeStr).Typeface(EgoFontRole.Serial).FontSize(Math.Clamp(w * 0.029f, 7.5f, 9.2f)).Color(microCol);
					ui.Label($"{id}_mc_mk", "EgoPro").Bold().FontSize(Math.Clamp(w * 0.028f, 7.2f, 8.8f)).Color(microCol.WithAlpha(0.78f));
				}
			}
		}
	}

	internal static string FormatStats(in CardRenderSpec spec, bool isLink)
	{
		var stats = StatSegments(in spec, isLink);
		return $"{stats.Attack}   {stats.DefenseOrLink}";
	}

	internal static (string Attack, string DefenseOrLink) StatSegments(in CardRenderSpec spec, bool isLink)
	{
		static string Stat(string? live, int value) => !string.IsNullOrWhiteSpace(live) ? live : value < 0 ? "?" : value.ToString();
		string right = isLink ? $"LINK-{spec.Level & 0xFF}" : $"DEF/{Stat(spec.OverrideDefText, spec.Defense)}";
		return ($"ATK/{Stat(spec.OverrideAtkText, spec.Attack)}", right);
	}

	private static void RenderEgoGuiLinkArrows(EgoUi ui, string prefix, float boxW, float boxH, int mask)
	{
		// Bit layout: 0x001 BL, 0x002 B, 0x004 BR, 0x008 L, 0x020 R, 0x040 TL, 0x080 T, 0x100 TR
		ReadOnlySpan<(int Bit, float Nx, float Ny, string Glyph)> arrows =
		[
			(0x040, 0.02f, 0.02f, "◤"),
			(0x080, 0.50f, 0.01f, "▲"),
			(0x100, 0.98f, 0.02f, "◥"),
			(0x008, 0.01f, 0.50f, "◀"),
			(0x020, 0.99f, 0.50f, "▶"),
			(0x001, 0.02f, 0.98f, "◣"),
			(0x002, 0.50f, 0.99f, "▼"),
			(0x004, 0.98f, 0.98f, "◢"),
		];
		float sz = Math.Clamp(boxW * 0.088f, 12f, 18f);
		for (int i = 0; i < arrows.Length; i++)
		{
			var a = arrows[i];
			bool on = (mask & a.Bit) != 0;
			if (!on)
				continue;
			float ax = Math.Clamp(a.Nx * boxW - sz * 0.5f, -2f, boxW - sz + 2f);
			float ay = Math.Clamp(a.Ny * boxH - sz * 0.5f, -2f, boxH - sz + 2f);
			using (ui.Row($"{prefix}_{i}").Position(EgoPosition.Absolute).Inset(ay, ax).Size(sz, sz)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(12, 20, 38, 210)).Border(1f, EgoColor.FromHex("#FF5E52")).Radius(sz * 0.25f))
			{
				ui.Label($"{prefix}_g_{i}", a.Glyph).Bold().FontSize(sz * 0.68f).Color(EgoColor.FromHex("#FF7852"));
			}
		}
	}

	private static readonly string[] MonsterHeaders =
		["[怪兽效果]", "【怪兽效果】", "[怪兽描述]", "【怪兽描述】", "[怪獸效果]", "【怪獸效果】",
		 "[Monster Effect]", "[Monster Text]", "【モンスター効果】", "【モンスター情報】"];

	// 仅拆分已提供的可见卡片文本。未标明分界时，完整说明只在下方绘制一次。
	internal static (string Pendulum, string Body) SplitDescription(in CardRenderSpec spec)
	{
		string text = spec.Description ?? "";
		if ((spec.CardType & (int)CardType.Pendulum) != 0)
		{
			foreach (string header in MonsterHeaders)
			{
				int split = text.IndexOf(header, StringComparison.OrdinalIgnoreCase);
				if (split >= 0)
					return (text[..split].Trim(), text[(split + header.Length)..].Trim());
			}
		}
		return ("", text);
	}

	private static EgoFontRole DescriptionFace(int cardType) =>
		((CardType)cardType & (CardType.Monster | CardType.Normal | CardType.Effect)) == (CardType.Monster | CardType.Normal)
			? EgoFontRole.Italic : EgoFontRole.Body;
}
