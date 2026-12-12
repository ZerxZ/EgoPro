using EgoGui.Core;
using EgoGui.Widgets;
using EgoPro.Backend;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 双页赛博角色档案卡实时预览组件（借鉴双页角色卡信息层次：第 1 页「基础池与五维归类特质」+ 第 2 页「F~Ex 能力矩阵·刻印·经历」）：
/// 直接消费 <see cref="ErcCharacterRecord"/>，支持代表卡图/立绘舞台、零值特质自动折叠与上下角色快速翻阅。
/// </summary>
public static class CharacterProfilePreviewView
{
	public readonly record struct PreviewCallbacks(
		Func<int, CyberDeckBoxCard.CardVisual> ResolveCardArt,
		Func<int, NamedCard?> LookupCard,
		Action OnExitPreview,
		Action<int> OnStepCharacter);

	public static void Render(
		EgoUi ui,
		EgoGuiCanvasHost host,
		CharacterEditorState s,
		float width,
		float height,
		in PreviewCallbacks cb)
	{
		var c = s.Draft;
		var catMeta = ErcCharacterSchemaCatalog.GetCharacterCategory(c.Category);
		EgoColor accent = CyberTokens.ReadableAccent(ParseSafeHex(c.ColorHex, CyberTokens.CyanBright));
		bool compact = width < 820f;
		float stageW = compact ? MathF.Min(230f, width * 0.34f) : Math.Clamp(width * 0.30f, 240f, 320f);
		float rightW = MathF.Max(260f, width - stageW - 18f);
		float contentH = MathF.Max(220f, height - 58f);

		using (ui.Column("cprev_root").Size(width, height).Gap(10f))
		{
			// Main Split: Left Portrait / Card Stage + Right Paginated Character Archive Sheet
			using (ui.Row("cprev_body").Size(width, contentH).Gap(18f).Align(EgoAlign.Stretch))
			{
				RenderLeftPortraitStage(ui, s, c, catMeta, accent, stageW, contentH, in cb);

				using (ui.Column("cprev_sheet").Size(rightW, contentH).Pad(16f, 18f).Gap(10f)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 110f)
					.Border(1.5f, EgoColor.FromRgba(accent.R, accent.G, accent.B, 175))
					.Chamfer(14f, 6f, 14f, 6f))
				{
					CyberPrimitives.TechCornerBrackets(ui, "cprev_br", rightW, contentH, accent);
					float innerW = rightW - 36f;

					// Sheet Header: Name + CallName + Gender + Page Pills
					using (ui.Row("cprev_sh_hdr").Width(innerW).Height(42f).Shrink(0f)
						.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
					{
						using (ui.Row("cprev_sh_l").Grow(1f).MinWidth(0f).Gap(10f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
						{
							ui.Label("cprev_nm", string.IsNullOrWhiteSpace(c.Name) ? c.Key : c.Name)
								.Bold().FontSize(21f).Color(CyberTokens.TextPrimary).Ellipsis().MaxLines(1);
							if (!string.IsNullOrWhiteSpace(c.CallName) && c.CallName != c.Name)
								ui.Label("cprev_cn", $"「{c.CallName}」").Bold().FontSize(14f).Color(CyberTokens.LimeBright).NoWrap();
							RenderGenderPill(ui, "cprev_gd", c.Gender);
						}

						using (ui.Row("cprev_pg_tabs").Gap(6f).Align(EgoAlign.Center))
						{
							if (CyberPrimitives.OvalPillButton(ui, "cprev_p0", ViewText.Get("ui.character.character_profile_preview_view.render.cprev_p0"), 136f, 30f, activeLime: s.ProfilePreviewPage == 0, fontSize: 12f))
							{
								s.ProfilePreviewPage = 0;
								s.ProfilePreviewScroll.ResetScroll();
							}
							if (CyberPrimitives.OvalPillButton(ui, "cprev_p1", ViewText.Get("ui.character.character_profile_preview_view.render.cprev_p1"), 136f, 30f, activeLime: s.ProfilePreviewPage == 1, fontSize: 12f))
							{
								s.ProfilePreviewPage = 1;
								s.ProfilePreviewScroll.ResetScroll();
							}
						}
					}

					CyberPrimitives.CyanGlowDivider(ui, "cprev_div", innerW);

					float scrollH = MathF.Max(140f, contentH - 94f);
					var cbLocal = cb;
					EgoClampedScroll.Render(
						ui, host, "cprev_scr", s.ProfilePreviewScroll, innerW, scrollH,
						(u, cw) =>
						{
							float rowW = MathF.Max(180f, cw - 8f);
							using (u.Column("cprev_p_col").Width(cw).Pad(2f, 4f).Gap(12f))
							{
								if (s.ProfilePreviewPage == 0)
									RenderPage1IdentityAndTalents(u, c, rowW, in cbLocal);
								else
									RenderPage2AbilitiesAndHistory(u, c, rowW);
							}
						},
						wheelStepPx: 50f,
						allowScroll: !s.HasModalOpen);
				}
			}

			// Bottom Control Bar (Prev / Page Switch / Back to Form / Next)
			using (ui.Row("cprev_foot").Size(width, 46f).Pad(4f, 12f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar).Border(1.2f, CyberTokens.CyanHairline).Radius(6f))
			{
				using (ui.Row("cprev_fl").Gap(8f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.OvalPillButton(ui, "cprev_prev_c", ViewText.Get("ui.character.character_profile_preview_view.render.cprev_prev_c"), 108f, 34f, fontSize: 12.5f, icon: CyberIcon.ChevronLeft))
						cb.OnStepCharacter(-1);
					if (CyberPrimitives.OvalPillButton(ui, "cprev_next_c", ViewText.Get("ui.character.character_profile_preview_view.render.cprev_next_c"), 108f, 34f, fontSize: 12.5f, icon: CyberIcon.ChevronRight))
						cb.OnStepCharacter(1);
				}

				ui.Label("cprev_hint", ViewText.Format("ui.character.character_profile_preview_view.render.cprev_hint", ("key", c.Key), ("label", catMeta.Label), ("value", s.ProfilePreviewPage + 1)))
					.FontSize(12.2f).Color(CyberTokens.TextMuted);

				using (ui.Row("cprev_fr").Gap(8f).Align(EgoAlign.Center))
				{
					if (CyberPrimitives.OvalPillButton(ui, "cprev_flip", s.ProfilePreviewPage == 0 ? ViewText.Get("ui.character.character_profile_preview_view.render.cprev_flip") : ViewText.Get("ui.character.character_profile_preview_view.render.cprev_flip.2"), 122f, 34f, borderOverride: CyberTokens.CyanBright, fontSize: 12.5f, icon: s.ProfilePreviewPage == 0 ? CyberIcon.ChevronRight : CyberIcon.ChevronLeft))
					{
						s.ProfilePreviewPage = s.ProfilePreviewPage == 0 ? 1 : 0;
						s.ProfilePreviewScroll.ResetScroll();
					}
					if (CyberPrimitives.ChamferSlashButton(ui, "cprev_exit", ViewText.Get("ui.character.character_profile_preview_view.render.cprev_exit"), 154f, 36f, primary: true, fontSize: 13f, icon: CyberIcon.Pencil))
						cb.OnExitPreview();
				}
			}
		}
	}

	private static void RenderLeftPortraitStage(
		EgoUi ui,
		CharacterEditorState s,
		ErcCharacterRecord c,
		ErcCharacterSchemaCatalog.CategoryMeta catMeta,
		EgoColor accent,
		float stageW,
		float stageH,
		in PreviewCallbacks cb)
	{
		using (ui.Column("cprev_stage").Size(stageW, stageH).Pad(14f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSettingCard).Grad(ui, CyberTokens.BgSteelBot, 145f)
			.Border(1.6f, accent).Chamfer(18f, 6f, 18f, 6f)
			.Shadow(0f, 4f, CyberTokens.IsLight ? 18f : 26f, EgoColor.FromRgba(accent.R, accent.G, accent.B, (byte)(CyberTokens.IsLight ? 36 : 72))))
		{
			// Top Category & ID Strip
			using (ui.Row("cprev_st_top").Width(stageW - 28f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				using (ui.Row("cprev_cat_b").Height(24f).Pad(0f, 10f).Align(EgoAlign.Center)
					.Bg(accent.WithAlpha(CyberTokens.IsLight ? 0.12f : 0.16f))
					.Border(1.1f, accent).Radius(12f))
				{
					ui.Label("cprev_cat_t", catMeta.Label).Bold().FontSize(11.5f).Color(accent).NoWrap();
				}
				ui.Label("cprev_id_t", $"No.{c.Id}").Bold().FontSize(12.5f).Color(CyberTokens.TextMuted).NoWrap();
			}

			// Visual Portrait / Per-Expression Image / Bound Card Art Frame
			float artBoxW = stageW - 36f;
			float artBoxH = MathF.Max(140f, MathF.Min(artBoxW * 1.24f, stageH - 216f));
			ulong portraitTex = s.ResolveActivePortraitTextureId();
			ulong cardTex = c.PrimaryCardCode > 0 ? cb.ResolveCardArt(c.PrimaryCardCode).TexId : 0UL;
			ulong showTex = portraitTex != 0UL ? portraitTex : cardTex;

			bool showLiveSpine = portraitTex == 0UL
				&& s.SpinePreviewInstance is not null
				&& s.SpinePreviewCardCode == c.PrimaryCardCode;

			using (ui.Column("cprev_art_frame").Size(artBoxW, artBoxH).Shrink(0f)
				.Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgVoid).Border(1.5f, showLiveSpine ? CyberTokens.LimeBright : CyberTokens.CyanHairline)
				.Chamfer(12f, 12f, 12f, 12f).Overflow(EgoOverflow.Hidden))
			{
				if (showLiveSpine)
				{
					ui.CustomDraw("cprev_spine", s.SpinePreviewDrawer).Size(artBoxW - 6f, artBoxH - 6f);
				}
				else if (showTex != 0UL)
				{
					ui.Image("cprev_img", showTex).Size(artBoxW - 6f, artBoxH - 6f);
				}
				else
				{
					CyberIcons.Render(ui, "cprev_glyph", CyberIcon.UserRound, 46f, accent);
					ui.Label("cprev_g_sub", ViewText.Get("ui.character.character_profile_preview_view.left_portrait_stage.cprev_g_sub")).FontSize(12f).Color(CyberTokens.TextMuted);
				}
			}

			// Live Expression Switcher Strip on Profile Stage
			if (c.Expressions.Count > 0)
			{
				using (ui.Row("cprev_exprs").Width(stageW - 28f).Wrap().Gap(4f).Justify(EgoJustify.Center))
				{
					foreach (string ex in c.Expressions.Take(6))
					{
						bool act = string.Equals(s.ActivePreviewExpression, ex, StringComparison.OrdinalIgnoreCase);
						bool hasOwnImg = c.ExpressionPortraits.ContainsKey(ex);
						if (CyberPrimitives.OvalPillButton(ui, $"cprev_ex_{ex}", hasOwnImg ? $"●{ex}" : ex, 66f, 22f, activeLime: act, fontSize: 9.8f))
							s.ActivePreviewExpression = ex;
					}
				}
			}

			// Title, Height, Origin & Favor Grade Footer
			var favGrade = ErcCharacterSchemaCatalog.EvaluateFavorGrade(c.InitialFavor);
			EgoColor favCol = CyberTokens.ReadableAccent(ParseSafeHex(favGrade.ColorHex, CyberTokens.Gold));
			using (ui.Column("cprev_st_meta").Width(stageW - 28f).Gap(4f))
			{
				if (!string.IsNullOrWhiteSpace(c.Title))
					ui.Label("cprev_ttl", c.Title).Bold().Width(stageW - 28f).FontSize(13.5f).Color(CyberTokens.Gold);

				string metaLine = c.HeightCm > 0 ? ViewText.Format("ui.character.character_profile_preview_view.left_portrait_stage.meta_line", ("height_cm", $"{c.HeightCm:0.#}")) : ViewText.Get("ui.character.character_profile_preview_view.left_portrait_stage.meta_line.2");
				if (!string.IsNullOrWhiteSpace(c.Origin))
					metaLine += $"  ·  {c.Origin}";
				ui.Label("cprev_ml", metaLine).Width(stageW - 28f).FontSize(11.8f).Color(CyberTokens.TextMuted);

				using (ui.Row("cprev_fav_row").Width(stageW - 28f).Height(30f).Pad(0f, 10f)
					.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgBlackBtn).Border(1.1f, favCol).Radius(6f))
				{
					using (ui.Row("cprev_fl_r").Gap(6f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, "cprev_fic", CyberIcon.Heart, 14f, favCol);
						ui.Label("cprev_flbl", ViewText.Format("ui.character.character_profile_preview_view.left_portrait_stage.cprev_flbl", ("initial_favor", c.InitialFavor))).Bold().FontSize(12.5f).Color(CyberTokens.TextPrimary).NoWrap();
					}
					ui.Label("cprev_fgrd", favGrade.Rank).Bold().FontSize(14f).Color(favCol).NoWrap();
				}
			}
		}
	}

	private static void RenderPage1IdentityAndTalents(
		EgoUi ui, ErcCharacterRecord c, float width, in PreviewCallbacks cb)
	{
		// 1. Base Pool Progress Bars (Stamina / Energy / Sanity)
		using (ui.Column("cp1_bars").Width(width).Shrink(0f).Pad(12f, 14f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("cp1_bh", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_bh")).Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);
			RenderStatBarRow(ui, "cp1_sta", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_sta"), c.BaseStats.GetValueOrDefault("stamina", 1200), 3000, CyberTokens.ReadableAccent(EgoColor.FromHex("#22C55E")), width - 28f);
			RenderStatBarRow(ui, "cp1_ene", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_ene"), c.BaseStats.GetValueOrDefault("energy", 1000), 3000, CyberTokens.ReadableAccent(EgoColor.FromHex("#3B82F6")), width - 28f);
			if (c.BaseStats.TryGetValue("sanity", out int san) && san > 0)
				RenderStatBarRow(ui, "cp1_san", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_san"), san, 200, CyberTokens.ReadableAccent(EgoColor.FromHex("#A855F7")), width - 28f);
		}

		// 2. Bound OCG Cards & Deck Strip
		if (c.CardCodes.Count > 0 || !string.IsNullOrWhiteSpace(c.PrimaryDeck))
		{
			using (ui.Column("cp1_duel").Width(width).Shrink(0f).Pad(12f, 14f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.CyanHairline).Radius(5f))
			{
				ui.Label("cp1_dh", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_dh")).Bold().FontSize(13.5f).Color(CyberTokens.LimeBright);
				if (!string.IsNullOrWhiteSpace(c.PrimaryDeck))
					ui.Label("cp1_dk", ViewText.Format("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_dk", ("primary_deck", c.PrimaryDeck))).FontSize(12.5f).Color(CyberTokens.TextPrimary);

				if (c.CardCodes.Count > 0)
				{
					using (ui.Row("cp1_cds").Width(width - 28f).Wrap().Gap(8f))
					{
						foreach (int code in c.CardCodes)
						{
							string cardNm = cb.LookupCard(code)?.Name ?? $"Card #{code}";
							using (ui.Row($"cp1_c_{code}").Height(26f).Pad(0f, 10f).Align(EgoAlign.Center)
								.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.Gold).Radius(5f))
							{
								ui.Label($"cp1_ct_{code}", $"◈ {cardNm} ({code})").Bold().FontSize(11.8f).Color(CyberTokens.Gold).NoWrap();
							}
						}
					}
				}
			}
		}

		// 3. Five Categorized Talent Sections (Zero-default hiding for crisp readability!)
		using (ui.Column("cp1_tals").Width(width).Shrink(0f).Pad(12f, 14f).Gap(10f)
			.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("cp1_th", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_th")).Bold().FontSize(14f).Color(CyberTokens.TextPrimary);

			int totalShown = 0;
			foreach (var cat in ErcCharacterSchemaCatalog.TalentCategories)
			{
				var chips = CollectActiveTalentChipsForCategory(c, cat.Key);
				if (chips.Count == 0)
					continue;
				totalShown += chips.Count;

				EgoColor catCol = CyberTokens.ReadableAccent(ParseSafeHex(cat.AccentHex, CyberTokens.CyanBright));
				using (ui.Column($"cp1_tc_{cat.Key}").Width(width - 28f).Gap(5f))
				{
					ui.Label($"cp1_tcl_{cat.Key}", $"【{cat.Label}】").Bold().FontSize(12.5f).Color(catCol);
					using (ui.Row($"cp1_tcr_{cat.Key}").Width(width - 28f).Wrap().Gap(6f))
					{
						for (int i = 0; i < chips.Count; i++)
						{
							string chipTxt = chips[i];
							using (ui.Row($"cp1_ch_{cat.Key}_{i}").Height(25f).Pad(0f, 10f).Align(EgoAlign.Center)
								.Bg(catCol.WithAlpha(CyberTokens.IsLight ? 0.11f : 0.14f))
								.Border(1.1f, catCol).Radius(12f))
							{
								ui.Label($"cp1_cht_{cat.Key}_{i}", chipTxt).Bold().FontSize(11.6f)
									.Color(CyberTokens.IsLight ? catCol : CyberTokens.TextPrimary).NoWrap();
							}
						}
					}
				}
			}

			if (totalShown == 0)
				ui.Label("cp1_t_empty", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_t_empty")).FontSize(12.2f).Color(CyberTokens.TextMuted);
		}

		// 4. Bio & Tags (RichText rendering!)
		if (!string.IsNullOrWhiteSpace(c.Bio) || c.Tags.Count > 0)
		{
			using (ui.Column("cp1_bio").Width(width).Shrink(0f).Pad(12f, 14f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
			{
				ui.Label("cp1_bio_h", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_bio_h")).Bold().FontSize(13.5f).Color(CyberTokens.Gold);
				if (!string.IsNullOrWhiteSpace(c.Bio))
				{
					EgoRichText.Render(
						ui, "cp1_bio_rt", c.Bio, width - 28f,
						out _,
						baseFontSize: 13f,
						defaultColor: CyberTokens.TextPrimary);
				}
				if (c.Tags.Count > 0)
					ui.Label("cp1_tags", ViewText.Get("ui.character.character_profile_preview_view.page1_identity_and_talents.cp1_tags") + string.Join("  ·  ", c.Tags.Select(static t => "#" + t)))
						.Width(width - 28f).FontSize(11.8f).Color(CyberTokens.CyanBright);
			}
		}
	}

	private static void RenderPage2AbilitiesAndHistory(EgoUi ui, ErcCharacterRecord c, float width)
	{
		// 0. Compact Multi-Axis Ability Radar Polygon Summary
		if (ErcCharacterSchemaCatalog.Abilities.Count >= 3)
		{
			var radarAxes = new EgoRadarChart.AxisItem[Math.Min(8, ErcCharacterSchemaCatalog.Abilities.Count)];
			for (int i = 0; i < radarAxes.Length; i++)
			{
				var ab = ErcCharacterSchemaCatalog.Abilities[i];
				int lv = Math.Clamp(c.Abilities.GetValueOrDefault(ab.Key, 0), 0, 9);
				radarAxes[i] = new EgoRadarChart.AxisItem(ab.Name, lv / 9f);
			}
			using (ui.Row("cp2_radar_box").Width(width).Shrink(0f).Pad(10f, 14f).Gap(12f).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.CyanHairline).Radius(5f))
			{
				EgoRadarChart.Render(
					ui, "cp2_radar", radarAxes,
					accentColor: ParseSafeHex(c.ColorHex, CyberTokens.CyanBright),
					size: MathF.Min(210f, width * 0.44f));
				using (ui.Column("cp2_radar_info").Grow(1f).Gap(4f))
				{
					ui.Label("cp2_ri_t", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_ri_t")).Bold().FontSize(13.5f).Color(CyberTokens.CyanBright);
					ui.Label("cp2_ri_s", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_ri_s"))
						.FontSize(11.6f).Color(CyberTokens.TextMuted);
				}
			}
		}

		// 1. Categorized 0–9 Abilities with F~Ex Rank Badges
		foreach (var grp in ErcCharacterSchemaCatalog.AbilityGroups)
		{
			EgoColor gCol = CyberTokens.ReadableAccent(ParseSafeHex(grp.AccentHex, CyberTokens.CyanBright));
			using (ui.Column($"cp2_ag_{grp.Key}").Width(width).Shrink(0f).Pad(12f, 14f).Gap(8f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, EgoColor.FromRgba(gCol.R, gCol.G, gCol.B, 140)).Radius(5f))
			{
				ui.Label($"cp2_agh_{grp.Key}", $"【{grp.Label}】").Bold().FontSize(13.8f).Color(gCol);

				int cols = width >= 540f ? 2 : 1;
				using (ui.Grid($"cp2_agg_{grp.Key}", EgoGridTemplate.RepeatFr(cols)).Width(width - 28f).Gap(8f))
				{
					foreach (var meta in ErcCharacterSchemaCatalog.Abilities.Where(a => a.GroupKey == grp.Key))
					{
						int lv = c.Abilities.GetValueOrDefault(meta.Key, 0);
						var badge = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
						EgoColor bCol = CyberTokens.ReadableAccent(ParseSafeHex(badge.ColorHex, CyberTokens.TextMuted));

						using (ui.Row($"cp2_ab_{meta.Key}").Height(32f).Pad(0f, 10f)
							.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn).Border(1f, lv > 0 ? bCol : CyberTokens.SilverBorderDim).Radius(5f))
						{
							ui.Label($"cp2_abn_{meta.Key}", meta.Name).Bold().FontSize(12.5f).Color(CyberTokens.TextPrimary).NoWrap();
							using (ui.Row($"cp2_abr_{meta.Key}").Gap(8f).Align(EgoAlign.Center))
							{
								ui.Label($"cp2_abv_{meta.Key}", $"Lv.{lv}").FontSize(12f).Color(CyberTokens.TextMuted).NoWrap();
								ui.Label($"cp2_abb_{meta.Key}", badge.Rank).Bold().FontSize(14f).Color(bCol).NoWrap();
							}
						}
					}
				}
			}
		}

		// 2. Marks & Experience Counters
		using (ui.Column("cp2_exp_mk").Width(width).Shrink(0f).Pad(12f, 14f).Gap(8f)
			.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
		{
			ui.Label("cp2_emh", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_emh")).Bold().FontSize(13.8f).Color(CyberTokens.Gold);

			using (ui.Row("cp2_mks").Width(width - 28f).Wrap().Gap(8f))
			{
				foreach (var mk in ErcCharacterSchemaCatalog.Marks)
				{
					int v = Math.Clamp(c.Marks.GetValueOrDefault(mk.Key, 0), 0, 3);
					string stars = new string('★', v) + new string('☆', 3 - v);
					using (ui.Row($"cp2_mk_{mk.Key}").Height(28f).Pad(0f, 10f).Gap(6f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, v > 0 ? CyberTokens.Gold : CyberTokens.SilverBorderDim).Radius(5f))
					{
						ui.Label($"cp2_mkl_{mk.Key}", mk.Name).FontSize(12f).Color(CyberTokens.TextPrimary);
						ui.Label($"cp2_mks_{mk.Key}", stars).Bold().FontSize(12.5f).Color(v > 0 ? CyberTokens.Gold : CyberTokens.TextDim);
					}
				}
			}

			using (ui.Row("cp2_exps").Width(width - 28f).Wrap().Gap(8f))
			{
				foreach (var ex in ErcCharacterSchemaCatalog.Experiences)
				{
					long v = c.Experiences.GetValueOrDefault(ex.Key, 0L);
					using (ui.Row($"cp2_ex_{ex.Key}").Height(28f).Pad(0f, 10f).Gap(6f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.CyanHairline).Radius(5f))
					{
						ui.Label($"cp2_exl_{ex.Key}", $"{ex.Name}：{v}").Bold().FontSize(12f)
							.Color(v > 0 ? CyberTokens.CyanBright : CyberTokens.TextMuted);
					}
				}
			}
		}

		// 3. Relations & Daily Schedule
		if (c.Relations.Count > 0 || c.Schedule.Count > 0)
		{
			using (ui.Column("cp2_rel_sch").Width(width).Shrink(0f).Pad(12f, 14f).Gap(6f)
				.Bg(CyberTokens.BgSettingCard).Border(1.1f, CyberTokens.SilverBorderDim).Radius(5f))
			{
				ui.Label("cp2_rsh", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_rsh")).Bold().FontSize(13.5f).Color(CyberTokens.Mint);
				if (c.Relations.Count > 0)
				{
					string relStr = string.Join("   |   ", c.Relations.Select(static kv => $"{kv.Key}: {kv.Value}%"));
					ui.Label("cp2_rel_t", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_rel_t") + relStr).Width(width - 28f).FontSize(12.4f).Color(CyberTokens.LimeBright);
				}
				if (c.Schedule.Count > 0)
				{
					string schStr = string.Join("   ·   ", c.Schedule.Select(static kv => $"{kv.Key} → {kv.Value}"));
					ui.Label("cp2_sch_t", ViewText.Get("ui.character.character_profile_preview_view.page2_abilities_and_history.cp2_sch_t") + schStr).Width(width - 28f).FontSize(12.2f).Color(CyberTokens.TextPrimary);
				}
			}
		}
	}

	private static List<string> CollectActiveTalentChipsForCategory(ErcCharacterRecord c, string catKey)
	{
		var list = new List<string>();
		foreach (var meta in ErcCharacterSchemaCatalog.Talents.Where(t => t.CategoryKey == catKey))
		{
			switch (meta.Kind)
			{
				case EraScript.Semantics.EraTalentKind.Bool:
					if (c.BoolTalents.Contains(meta.Key))
						list.Add(meta.Name);
					break;
				case EraScript.Semantics.EraTalentKind.Graded:
				{
					int v = c.GradedTalents.GetValueOrDefault(meta.Key, meta.DefaultInt);
					if (!meta.HideWhenDefault || v != meta.DefaultInt)
						list.Add($"{meta.Name}：{ErcCharacterSchemaCatalog.FormatTalentValueLabel(meta, v)}");
					break;
				}
				case EraScript.Semantics.EraTalentKind.Enum:
				{
					string ev = c.EnumTalents.GetValueOrDefault(meta.Key, meta.DefaultEnum);
					if (!string.IsNullOrWhiteSpace(ev) && (!meta.HideWhenDefault || ev != meta.DefaultEnum))
						list.Add($"{meta.Name}：{ErcCharacterSchemaCatalog.FormatTalentEnumLabel(meta, ev)}");
					break;
				}
			}
		}
		return list;
	}

	private static void RenderStatBarRow(EgoUi ui, string id, string label, int value, int scaleMax, EgoColor barCol, float width)
	{
		float ratio = scaleMax > 0 ? Math.Clamp((float)value / scaleMax, 0.04f, 1f) : 0.5f;
		const float labelW = 48f;
		const float valueW = 104f;
		float trackW = MathF.Max(80f, width - labelW - valueW - 20f);

		using (ui.Row(id).Width(width).Height(22f).Gap(10f).Align(EgoAlign.Center))
		{
			ui.Label($"{id}_l", label).Bold().Width(labelW).FontSize(12.5f).Color(CyberTokens.TextPrimary).NoWrap();
			using (ui.Div($"{id}_trk").Size(trackW, 12f).Shrink(0f)
				.Bg(CyberTokens.RecessedTrackBg).Border(1f, CyberTokens.SilverBorderDim).Radius(6f)
				.Overflow(EgoOverflow.Hidden))
			{
				using (ui.Div($"{id}_fill").Size(trackW * ratio, 10f).Bg(barCol).Radius(5f)) { }
			}
			ui.Label($"{id}_v", $"{value} / {value}").Bold().Width(valueW).FontSize(12f).Color(barCol).NoWrap();
		}
	}

	internal static void RenderGenderPill(EgoUi ui, string id, EraGender g)
	{
		EgoColor col = CyberTokens.ReadableAccent(g switch
		{
			EraGender.Female => EgoColor.FromHex("#EC4899"),
			EraGender.Male => CyberTokens.CyanBright,
			EraGender.Futanari => CyberTokens.Violet,
			_ => CyberTokens.TextMuted,
		});
		using (ui.Row(id).Height(22f).Pad(0f, 9f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(col.WithAlpha(CyberTokens.IsLight ? 0.10f : 0.15f))
			.Border(1.1f, col).Radius(11f))
		{
			ui.Label($"{id}_t", g.ToDisplayName()).Bold().FontSize(11.4f).Color(col).NoWrap();
		}
	}

	internal static EgoColor ParseSafeHex(string? hex, EgoColor fallback)
	{
		if (string.IsNullOrWhiteSpace(hex))
			return fallback;
		string s = hex.Trim();
		if (!s.StartsWith('#'))
			s = "#" + s;
		if (s.Length is 7 or 9)
		{
			for (int i = 1; i < s.Length; i++)
			{
				char ch = s[i];
				if (!((ch is >= '0' and <= '9') || (ch is >= 'a' and <= 'f') || (ch is >= 'A' and <= 'F')))
					return fallback;
			}
			return EgoColor.FromHex(s);
		}
		return fallback;
	}
}
