using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 100% 原创、零第三方版权素材的程序化完整卡面合成渲染器与高清 PNG 导出器：
/// <para>
/// • 实时预览路径：通过纯 <see cref="EgoUi"/> 底层指令（圆角渐变卡框、属性圆徽、星级/阶级排布、8 向连接箭头、灵摆刻度、效果框与 8 位密码）零 GC 绘制完整 59:86 卡面；
/// • 高清导出路径：通过离屏 <see cref="SubViewport"/>（720×1048）复用同一套原创程序化版式与系统 CJK 字体渲染并保存为高清 PNG，亦支持直接导出原始高分卡图。
/// </para>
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

	public readonly record struct CardFramePalette(
		EgoColor BodyTop,
		EgoColor BodyBot,
		EgoColor LowerPendulumTop,
		EgoColor LowerPendulumBot,
		EgoColor TrimBright,
		EgoColor TrimDark,
		EgoColor NameplateBg,
		EgoColor NameplateText,
		EgoColor AccentRule,
		bool IsLightFrame,
		bool IsPendulum);

	public readonly record struct RaceVisual(string Name, CyberIcon Icon, EgoColor Bg, EgoColor Rim);

	public static CardFramePalette ResolveFramePalette(int cardType)
	{
		bool isPendulum = (cardType & (int)CardType.Pendulum) != 0;
		EgoColor pendTop = EgoColor.FromHex("#1A7F6E");
		EgoColor pendBot = EgoColor.FromHex("#0E4E46");

		if ((cardType & (int)CardType.Spell) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#188573"), EgoColor.FromHex("#0E5449"), pendTop, pendBot,
				EgoColor.FromHex("#6FF2CE"), EgoColor.FromHex("#0A3830"),
				EgoColor.FromRgba(12, 58, 50, 224), EgoColor.White,
				EgoColor.FromHex("#4EE0B8"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Trap) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#9A2D6C"), EgoColor.FromHex("#5C163E"), pendTop, pendBot,
				EgoColor.FromHex("#F492D4"), EgoColor.FromHex("#3A0C26"),
				EgoColor.FromRgba(78, 18, 54, 228), EgoColor.White,
				EgoColor.FromHex("#EC7EC8"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Link) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#1A559E"), EgoColor.FromHex("#0D2F60"), pendTop, pendBot,
				EgoColor.FromHex("#60C8FF"), EgoColor.FromHex("#081B3A"),
				EgoColor.FromRgba(14, 42, 86, 232), EgoColor.White,
				EgoColor.FromHex("#58B8FF"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Xyz) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#272B38"), EgoColor.FromHex("#0E1018"), pendTop, pendBot,
				EgoColor.FromHex("#E6C682"), EgoColor.FromHex("#07090F"),
				EgoColor.FromRgba(18, 22, 32, 238), EgoColor.White,
				EgoColor.FromHex("#C8D4E6"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Synchro) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#DCE3EE"), EgoColor.FromHex("#A5B1C2"), pendTop, pendBot,
				EgoColor.FromHex("#FFFFFF"), EgoColor.FromHex("#5C687A"),
				EgoColor.FromRgba(242, 246, 252, 228), EgoColor.FromHex("#141923"),
				EgoColor.FromHex("#E8F2FF"), IsLightFrame: true, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Fusion) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#7D4BA2"), EgoColor.FromHex("#4B246C"), pendTop, pendBot,
				EgoColor.FromHex("#CFA0FF"), EgoColor.FromHex("#2E1248"),
				EgoColor.FromRgba(62, 28, 92, 228), EgoColor.White,
				EgoColor.FromHex("#C88CFF"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Ritual) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#4373B8"), EgoColor.FromHex("#244880"), pendTop, pendBot,
				EgoColor.FromHex("#92C8FF"), EgoColor.FromHex("#152D54"),
				EgoColor.FromRgba(28, 56, 102, 228), EgoColor.White,
				EgoColor.FromHex("#7CB6F8"), IsLightFrame: false, IsPendulum: isPendulum);
		}
		if ((cardType & (int)CardType.Token) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#6B7686"), EgoColor.FromHex("#404856"), pendTop, pendBot,
				EgoColor.FromHex("#C6D2E2"), EgoColor.FromHex("#262C36"),
				EgoColor.FromRgba(52, 58, 70, 226), EgoColor.White,
				EgoColor.FromHex("#AAB8CC"), IsLightFrame: false, IsPendulum: false);
		}
		if ((cardType & (int)CardType.Effect) != 0)
		{
			return new CardFramePalette(
				EgoColor.FromHex("#BF723E"), EgoColor.FromHex("#884920"), pendTop, pendBot,
				EgoColor.FromHex("#F4B274"), EgoColor.FromHex("#4E260D"),
				EgoColor.FromRgba(118, 62, 24, 224), EgoColor.White,
				EgoColor.FromHex("#E49A58"), IsLightFrame: false, IsPendulum: isPendulum);
		}

		// Normal Monster (Warm Metallic Gold)
		return new CardFramePalette(
			EgoColor.FromHex("#D6B668"), EgoColor.FromHex("#A48036"), pendTop, pendBot,
			EgoColor.FromHex("#F8E4A4"), EgoColor.FromHex("#5C4416"),
			EgoColor.FromRgba(234, 214, 152, 226), EgoColor.FromHex("#1D1608"),
			EgoColor.FromHex("#E6C672"), IsLightFrame: true, IsPendulum: isPendulum);
	}

	public static RaceVisual ResolveRaceVisual(int race) => race switch
	{
		0x1 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual"), CyberIcon.Swords, EgoColor.FromHex("#6B3624"), EgoColor.FromHex("#F09C70")),
		0x2 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.2"), CyberIcon.Sparkles, EgoColor.FromHex("#3B2878"), EgoColor.FromHex("#B596FF")),
		0x4 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.3"), CyberIcon.Star, EgoColor.FromHex("#7A641E"), EgoColor.FromHex("#FFE88A")),
		0x8 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.4"), CyberIcon.Flame, EgoColor.FromHex("#5E1B3A"), EgoColor.FromHex("#F06AA2")),
		0x10 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.5"), CyberIcon.Hourglass, EgoColor.FromHex("#342A48"), EgoColor.FromHex("#A696D2")),
		0x20 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.6"), CyberIcon.Settings, EgoColor.FromHex("#2C4256"), EgoColor.FromHex("#8CC4EE")),
		0x40 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.7"), CyberIcon.Compass, EgoColor.FromHex("#16527E"), EgoColor.FromHex("#62CCFF")),
		0x80 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.8"), CyberIcon.Flame, EgoColor.FromHex("#8E281A"), EgoColor.FromHex("#FF8266")),
		0x100 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.9"), CyberIcon.Shield, EgoColor.FromHex("#5C4A34"), EgoColor.FromHex("#D4B892")),
		0x200 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.10"), CyberIcon.Compass, EgoColor.FromHex("#1A6648"), EgoColor.FromHex("#6CEAB2")),
		0x400 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.11"), CyberIcon.Sparkles, EgoColor.FromHex("#1F6A34"), EgoColor.FromHex("#74E88E")),
		0x800 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.12"), CyberIcon.Zap, EgoColor.FromHex("#46641A"), EgoColor.FromHex("#B8E658")),
		0x1000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.13"), CyberIcon.Zap, EgoColor.FromHex("#7C6812"), EgoColor.FromHex("#FFE85A")),
		0x2000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.14"), CyberIcon.Crown, EgoColor.FromHex("#1E5E36"), EgoColor.FromHex("#6EE890")),
		0x4000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.15"), CyberIcon.Shield, EgoColor.FromHex("#704822"), EgoColor.FromHex("#E6AA6A")),
		0x8000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.16"), CyberIcon.Swords, EgoColor.FromHex("#783C1E"), EgoColor.FromHex("#F29C64")),
		0x10000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.17"), CyberIcon.Flame, EgoColor.FromHex("#6E4E1E"), EgoColor.FromHex("#E6BE68")),
		0x20000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.18"), CyberIcon.Compass, EgoColor.FromHex("#185C8A"), EgoColor.FromHex("#6CD2FF")),
		0x40000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.19"), CyberIcon.Crown, EgoColor.FromHex("#164A88"), EgoColor.FromHex("#66B8FF")),
		0x80000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.20"), CyberIcon.Eye, EgoColor.FromHex("#2E5E38"), EgoColor.FromHex("#82DA90")),
		0x100000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.21"), CyberIcon.Eye, EgoColor.FromHex("#4C2A84"), EgoColor.FromHex("#C294FF")),
		0x200000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.22"), CyberIcon.Crown, EgoColor.FromHex("#886614"), EgoColor.FromHex("#FFE87A")),
		0x400000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.23"), CyberIcon.Crown, EgoColor.FromHex("#926E16"), EgoColor.FromHex("#FFF29C")),
		0x800000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.24"), CyberIcon.Gem, EgoColor.FromHex("#225E66"), EgoColor.FromHex("#6CE8EE")),
		0x1000000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.25"), CyberIcon.Zap, EgoColor.FromHex("#124E82"), EgoColor.FromHex("#48D8FF")),
		0x2000000 => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.26"), CyberIcon.Eye, EgoColor.FromHex("#58287C"), EgoColor.FromHex("#DA8EFF")),
		_ => new(ViewText.Get("ui.components.cyber_procedural_card_renderer.race_visual.27"), CyberIcon.Star, EgoColor.FromHex("#334155"), EgoColor.FromHex("#94A3B8")),
	};

	// =========================================================================
	// 1. Live Zero-GC EgoGui Procedural Full-Card Renderer
	// =========================================================================

	public static void RenderInEgoGui(EgoUi ui, string id, float w, float h, in CardRenderSpec spec)
	{
		CardFramePalette pal = ResolveFramePalette(spec.CardType);
		bool isMonster = (spec.CardType & (int)CardType.Monster) != 0;
		bool isXyz = (spec.CardType & (int)CardType.Xyz) != 0;
		bool isLink = (spec.CardType & (int)CardType.Link) != 0;
		bool isSpell = (spec.CardType & (int)CardType.Spell) != 0;
		bool isTrap = (spec.CardType & (int)CardType.Trap) != 0;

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
						.Grow(1f).Bold().FontSize(nameFont).Color(pal.NameplateText).Ellipsis(1);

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
							.FontSize(Math.Clamp(subH * 0.68f, 9f, 12.5f)).Color(EgoColor.FromHex("#D4F2FF"));
					}
					else if (isSpell || isTrap)
					{
						string stLabel = CyberTokens.FormatRaceBracket(spec.CardType, spec.Race);
						ui.Label($"{id}_st_sub", stLabel).Bold()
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
							// If source is a 59:86 full-card image, auto-zoom to its central illustration crop so we never nest a frame inside a frame!
							if (spec.ArtAspect > 0.1f && spec.ArtAspect < 0.82f)
							{
								float fullW = artW / 0.77f;
								float fullH = fullW / Math.Clamp(spec.ArtAspect, 0.55f, 0.80f);
								float offX = -fullW * 0.115f;
								float offY = -fullH * 0.185f;
								using (ui.Div($"{id}_art_crop_box")
									.Position(EgoPosition.Absolute).Inset(offY, offX).Size(fullW, fullH))
								{
									ui.Image($"{id}_art_img", spec.ArtTextureId).Size(fullW, fullH)
										.Foil(spec.FoilRarity, pal.TrimBright, isSquareArt: false, tiltX: spec.FoilTiltX, tiltY: spec.FoilTiltY);
								}
							}
							else
							{
								ui.Image($"{id}_art_img", spec.ArtTextureId).Size(artW, artH)
									.Foil(spec.FoilRarity, pal.TrimBright, isSquareArt: true, tiltX: spec.FoilTiltX, tiltY: spec.FoilTiltY);
							}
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
							ui.Label($"{id}_pmt", ExtractPendulumSummary(spec.Description))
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
							ui.Label($"{id}_th", typeHeader).Bold()
								.FontSize(Math.Clamp(w * 0.036f, 8.2f, 10.8f))
								.Color(EgoColor.FromHex("#151924")).Ellipsis(1);
						}

						string bodyText = string.IsNullOrWhiteSpace(spec.Description) ? ViewText.Get("ui.components.cyber_procedural_card_renderer.in_ego_gui.body_text") : spec.Description;
						float bodyFont = bodyText.Length > 150
							? Math.Clamp(w * 0.029f, 7.2f, 8.8f)
							: Math.Clamp(w * 0.032f, 7.8f, 9.6f);
						int maxLines = Math.Clamp((int)((boxH - statLineH - 18f) / (bodyFont * 1.32f)), 2, 8);
						ui.Label($"{id}_db", bodyText)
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

						string atkStr = !string.IsNullOrEmpty(spec.OverrideAtkText)
							? spec.OverrideAtkText!
							: (spec.Attack < 0 ? "?" : spec.Attack.ToString());
						string rightStat = isLink
							? $"LINK-{spec.Level & 0xFF}"
							: $"DEF/{(!string.IsNullOrEmpty(spec.OverrideDefText) ? spec.OverrideDefText! : (spec.Defense < 0 ? "?" : spec.Defense.ToString()))}";

						using (ui.Row($"{id}_stat_foot")
							.Position(EgoPosition.Absolute).Inset(ruleY + 1f, dPad).Size(innerBoxW, statLineH)
							.Justify(EgoJustify.End).Align(EgoAlign.Center))
						{
							ui.Label($"{id}_sf_t", $"ATK/{atkStr}   {rightStat}").Bold().Monospace()
								.FontSize(Math.Clamp(w * 0.037f, 8.5f, 11.2f))
								.Color(EgoColor.FromHex("#121520"));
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
					ui.Label($"{id}_mc_id", codeStr).Monospace().FontSize(Math.Clamp(w * 0.029f, 7.5f, 9.2f)).Color(microCol);
					ui.Label($"{id}_mc_mk", "EgoPro").Bold().FontSize(Math.Clamp(w * 0.028f, 7.2f, 8.8f)).Color(microCol.WithAlpha(0.78f));
				}
			}
		}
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

	private static string ExtractPendulumSummary(string desc)
	{
		if (string.IsNullOrWhiteSpace(desc))
			return "";
		int idx = desc.IndexOf("[怪兽效果]", StringComparison.Ordinal);
		if (idx < 0) idx = desc.IndexOf("【怪兽效果】", StringComparison.Ordinal);
		if (idx < 0) idx = desc.IndexOf("[怪兽描述]", StringComparison.Ordinal);
		string raw = idx > 4 ? desc[..idx] : desc;
		return raw.Replace('\r', ' ').Replace('\n', ' ').Trim();
	}

	// =========================================================================
	// 2. High-Resolution 720×1048 PNG Export (Full Procedural Card OR Raw Art)
	// =========================================================================

	public static void RequestSaveCardImage(
		EgoGuiCanvasHost host,
		ExternalDataMount? mount,
		string savesRoot,
		in CardRenderSpec spec,
		bool exportCompositeFullCard,
		Action<bool, string> onCompleted)
	{
		if (Engine.IsEditorHint())
		{
			onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false"));
			return;
		}

		string exportDir = Path.Combine(
			string.IsNullOrWhiteSpace(savesRoot) ? OS.GetUserDataDir() : savesRoot,
			"exported_cards");
		try { Directory.CreateDirectory(exportDir); } catch { }

		string safeName = SanitizeFileName(string.IsNullOrWhiteSpace(spec.Name) ? $"card_{spec.Code}" : spec.Name);
		string suffix = exportCompositeFullCard ? "card" : "art";
		string defaultFileName = $"{spec.Code}_{safeName}_{suffix}.png";
		string fallbackPath = Path.Combine(exportDir, defaultFileName);

		CardRenderSpec capturedSpec = spec;
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				exportCompositeFullCard ? ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.2") : ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.3"),
				exportDir,
				defaultFileName,
				false,
				DisplayServer.FileDialogMode.SaveFile,
				[ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.4")],
				Callable.From<bool, string[], int>((status, paths, _) =>
				{
					if (!status || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0]))
						return;
					string targetPath = paths[0].EndsWith(".png", StringComparison.OrdinalIgnoreCase)
						? paths[0]
						: paths[0] + ".png";
					Callable.From(() =>
						ExecuteExportToPath(host, mount, in capturedSpec, exportCompositeFullCard, targetPath, onCompleted)).CallDeferred();
				}));
			return;
		}

		ExecuteExportToPath(host, mount, in capturedSpec, exportCompositeFullCard, fallbackPath, onCompleted);
	}

	private static void ExecuteExportToPath(
		EgoGuiCanvasHost host,
		ExternalDataMount? mount,
		in CardRenderSpec spec,
		bool exportCompositeFullCard,
		string destPath,
		Action<bool, string> onCompleted)
	{
		try
		{
			string? parent = Path.GetDirectoryName(destPath);
			if (!string.IsNullOrEmpty(parent))
				Directory.CreateDirectory(parent);

			Image? artImage = LoadFullResArtworkImage(host, mount, in spec);

			if (!exportCompositeFullCard)
			{
				if (artImage is null || artImage.IsEmpty())
				{
					onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.execute_export_to_path.false"));
					return;
				}
				Error err = artImage.SavePng(destPath);
				onCompleted(err == Error.Ok, err == Error.Ok ? ViewText.Format("ui.components.cyber_procedural_card_renderer.execute_export_to_path", ("dest_path", destPath)) : ViewText.Format("ui.components.cyber_procedural_card_renderer.execute_export_to_path.2", ("err", err)));
				return;
			}

			// Render crisp 720×1048 Procedural Composite Full Card via transient offscreen SubViewport (1 GPU frame!)
			Texture2D? artTex = artImage is not null && !artImage.IsEmpty()
				? ImageTexture.CreateFromImage(artImage)
				: (host.TryGetRegisteredTexture(spec.ArtTextureId, out Texture2D? existingTex) ? existingTex : null);

			(Font? regularFont, Font? boldFont, Font? monoFont) = host.GetActiveFonts();

			var vp = new SubViewport
			{
				Size = new Vector2I(ExportWidth, ExportHeight),
				TransparentBg = true,
				Disable3D = true,
				RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
				RenderTargetClearMode = SubViewport.ClearMode.Always,
			};

			var drawer = new ExportCardCanvasControl(spec, artTex, regularFont, boldFont, monoFont);
			drawer.Size = new Vector2(ExportWidth, ExportHeight);
			vp.AddChild(drawer);
			host.AddChild(vp);
			drawer.QueueRedraw();

			SceneTree? tree = host.GetTree();
			if (tree is null)
			{
				vp.QueueFree();
				onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.execute_export_to_path.false.2"));
				return;
			}

			_ = CaptureSubViewportAfterFrameAsync(tree, vp, destPath, onCompleted);
		}
		catch (Exception ex)
		{
			onCompleted(false, $"导出卡图异常：{ex.Message}");
		}
	}

	private static async Task CaptureSubViewportAfterFrameAsync(
		SceneTree tree,
		SubViewport vp,
		string destPath,
		Action<bool, string> onCompleted)
	{
		try
		{
			await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

			if (!GodotObject.IsInstanceValid(vp))
				return;

			using Image? img = vp.GetTexture()?.GetImage();
			if (img is null || img.IsEmpty())
			{
				onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async.false"));
				return;
			}

			Error err = img.SavePng(destPath);
			onCompleted(err == Error.Ok, err == Error.Ok ? ViewText.Format("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async", ("dest_path", destPath)) : ViewText.Format("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async.2", ("err", err)));
		}
		catch (Exception ex)
		{
			onCompleted(false, $"导出卡图异常：{ex.Message}");
		}
		finally
		{
			if (GodotObject.IsInstanceValid(vp))
				vp.QueueFree();
		}
	}

	private static Image? LoadFullResArtworkImage(EgoGuiCanvasHost host, ExternalDataMount? mount, in CardRenderSpec spec)
	{
		if (mount is not null && spec.Code > 0)
		{
			try
			{
				string? path = mount.ResolveCardArtPath(spec.Code, spec.Alias);
				if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
				{
					byte[] bytes = File.ReadAllBytes(path);
					if (bytes.Length > 16)
					{
						var img = new Image();
						string ext = Path.GetExtension(path).ToLowerInvariant();
						Error err = ext switch
						{
							".png" => img.LoadPngFromBuffer(bytes),
							".webp" => img.LoadWebpFromBuffer(bytes),
							".bmp" => img.LoadBmpFromBuffer(bytes),
							_ => img.LoadJpgFromBuffer(bytes),
						};
						if (err != Error.Ok || img.IsEmpty())
							err = img.LoadPngFromBuffer(bytes);
						if (err != Error.Ok || img.IsEmpty())
							err = img.LoadJpgFromBuffer(bytes);
						if (err == Error.Ok && !img.IsEmpty())
							return img;
					}
				}
			}
			catch
			{
			}
		}

		if (host.TryGetRegisteredTexture(spec.ArtTextureId, out Texture2D? tex) && tex is not null)
		{
			Image? fallback = tex.GetImage();
			if (fallback is not null && !fallback.IsEmpty())
				return fallback;
		}
		return null;
	}

	private static string SanitizeFileName(string raw)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		Span<char> buf = stackalloc char[Math.Min(48, raw.Length)];
		int len = 0;
		for (int i = 0; i < raw.Length && len < buf.Length; i++)
		{
			char ch = raw[i];
			buf[len++] = Array.IndexOf(invalid, ch) >= 0 || char.IsWhiteSpace(ch) ? '_' : ch;
		}
		return len > 0 ? new string(buf[..len]) : "card";
	}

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

		public ExportCardCanvasControl(CardRenderSpec spec, Texture2D? artTex, Font? reg, Font? bold, Font? mono)
		{
			_spec = spec;
			_artTex = artTex;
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
			_boldFont.DrawString(
				GetCanvasItem(),
				new Vector2(nameX + 18f, nameY + nameH * 0.68f),
				cardName,
				HorizontalAlignment.Left,
				nameW - 96f,
				36,
				ToGodot(pal.NameplateText));

			(string attrGlyph, EgoColor attrBg, EgoColor attrRim) = CyberTokens.ResolveAttributeVisual(_spec.CardType, _spec.Attribute);
			Vector2 attrCenter = new(nameRect.End.X - 38f, nameY + nameH * 0.5f);
			DrawCircle(attrCenter, 28f, ToGodot(attrBg));
			DrawArc(attrCenter, 28f, 0f, Mathf.Tau, 40, ToGodot(attrRim), 3f, antialiased: true);
			_boldFont.DrawString(
				GetCanvasItem(),
				new Vector2(attrCenter.X - 24f, attrCenter.Y + 11f),
				attrGlyph,
				HorizontalAlignment.Center,
				48f,
				30,
				Colors.White);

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
			else if (isLink)
			{
				_boldFont.DrawString(
					GetCanvasItem(),
					new Vector2(nameX, subY + 32f),
					ViewText.Format("ui.components.cyber_procedural_card_renderer.draw", ("value", _spec.Level & 0xFF)),
					HorizontalAlignment.Right,
					nameW,
					24,
					new Color("#D4F2FF"));
			}
			else if (isSpell || isTrap)
			{
				_boldFont.DrawString(
					GetCanvasItem(),
					new Vector2(nameX, subY + 32f),
					CyberTokens.FormatRaceBracket(_spec.CardType, _spec.Race),
					HorizontalAlignment.Right,
					nameW,
					24,
					Colors.White);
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
				if (aspect < 0.82f)
				{
					var srcRegion = new Rect2(tw * 0.115f, th * 0.185f, tw * 0.77f, th * 0.47f);
					DrawTextureRectRegion(_artTex, artRect, srcRegion);
				}
				else
				{
					DrawTextureRect(_artTex, artRect, tile: false);
				}
			}
			else
			{
				DrawRect(artRect, ToGodot(pal.BodyBot), filled: true);
			}

			if (isLink)
				DrawExportLinkArrows(bezelRect, _spec.LinkMarker);

			float cursorY = bezelRect.End.Y + 18f;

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

				_boldFont.DrawString(GetCanvasItem(), new Vector2(nameX, cursorY + 62f), _spec.LScale.ToString(), HorizontalAlignment.Center, scW, 34, Colors.White);
				_boldFont.DrawString(GetCanvasItem(), new Vector2(pRect.End.X - scW, cursorY + 62f), _spec.RScale.ToString(), HorizontalAlignment.Center, scW, 34, Colors.White);

				var pPara = new TextParagraph { Width = nameW - scW * 2f - 20f, BreakFlags = EgoGuiLowLevelDrawer.CjkBreakFlags };
				pPara.AddString(ExtractPendulumSummary(_spec.Description), _regFont, 18);
				pPara.Draw(GetCanvasItem(), new Vector2(nameX + scW + 10f, cursorY + 10f), new Color("#1A1E28"));
				cursorY += pH + 12f;
			}

			// 7. Effect Box + ATK / DEF
			float bottomMargin = 42f;
			float boxH = MathF.Max(140f, inner.End.Y - cursorY - bottomMargin);
			var descRect = new Rect2(nameX, cursorY, nameW, boxH);
			DrawRect(descRect, new Color(0.95f, 0.925f, 0.865f, 0.95f), filled: true);
			DrawRect(descRect, ToGodot(pal.TrimDark), filled: false, width: 3f);

			string typeHdr = CyberTokens.FormatRaceBracket(_spec.CardType, _spec.Race);
			float textTop = cursorY + 14f;
			if (!string.IsNullOrEmpty(typeHdr))
			{
				_boldFont.DrawString(GetCanvasItem(), new Vector2(nameX + 16f, textTop + 20f), typeHdr, HorizontalAlignment.Left, nameW - 32f, 22, new Color("#151924"));
				textTop += 30f;
			}

			string descBody = string.IsNullOrWhiteSpace(_spec.Description) ? ViewText.Get("ui.components.cyber_procedural_card_renderer.draw.desc_body") : _spec.Description;
			int bodyPx = descBody.Length > 180 ? 17 : (descBody.Length > 110 ? 19 : 21);
			var bodyPara = new TextParagraph
			{
				Width = nameW - 32f,
				BreakFlags = EgoGuiLowLevelDrawer.CjkBreakFlags,
				MaxLinesVisible = Math.Clamp((int)((boxH - (isMonster ? 84f : 44f)) / (bodyPx * 1.32f)), 3, 10),
				TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			};
			bodyPara.AddString(descBody, _regFont, bodyPx);
			bodyPara.Draw(GetCanvasItem(), new Vector2(nameX + 16f, textTop), new Color("#1C2230"));

			if (isMonster)
			{
				float lineY = descRect.End.Y - 40f;
				DrawLine(new Vector2(nameX + 16f, lineY), new Vector2(descRect.End.X - 16f, lineY), new Color(0.22f, 0.20f, 0.16f, 0.7f), 2f);
				string atkStr = !string.IsNullOrEmpty(_spec.OverrideAtkText)
					? _spec.OverrideAtkText!
					: (_spec.Attack < 0 ? "?" : _spec.Attack.ToString());
				string rightStat = isLink
					? $"LINK-{_spec.Level & 0xFF}"
					: $"DEF/{(!string.IsNullOrEmpty(_spec.OverrideDefText) ? _spec.OverrideDefText! : (_spec.Defense < 0 ? "?" : _spec.Defense.ToString()))}";
				_monoFont.DrawString(
					GetCanvasItem(),
					new Vector2(nameX + 16f, descRect.End.Y - 12f),
					$"ATK/{atkStr}   {rightStat}",
					HorizontalAlignment.Right,
					nameW - 32f,
					23,
					new Color("#121520"));
			}

			// 8. Footer Passcode & Neutral EgoPro Mark
			Color microCol = pal.IsLightFrame ? new Color("#1E2430") : new Color(0.92f, 0.94f, 0.98f, 0.85f);
			string passcode = _spec.Code > 0 ? _spec.Code.ToString("D8") : "00000000";
			_monoFont.DrawString(GetCanvasItem(), new Vector2(nameX, inner.End.Y - 10f), passcode, HorizontalAlignment.Left, nameW, 18, microCol);
			_boldFont.DrawString(GetCanvasItem(), new Vector2(nameX, inner.End.Y - 10f), "EgoPro", HorizontalAlignment.Right, nameW, 18, microCol);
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
