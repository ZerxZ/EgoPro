using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 赛博电竞风高清卡片灯箱（精准还原图 8：酸柠绿右上圆关闭钮 + 左右历史切卡大箭头 + 科技角标框「┌ ┐ └ ┘」+ 左下斜切「相关卡片」）
/// 与卡组饰品/封面展台弹窗（#pickup 3 卡扇形展台 + #case/#protector/#field/#mate）。
/// </summary>
public static class DeckCosmeticsModal
{
	public static void RenderCardExpandLightbox(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		NamedCard? card = s.InspectedCardCode > 0 ? cb.LookupCard(s.InspectedCardCode) : null;
		if (card is null)
		{
			s.CardExpandOpen = false;
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool wide = vpW >= 820f;

		// Fullscreen deep cyber-violet backdrop (Screenshot 8!)
		using (ui.Div("ce_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(EgoColor.FromRgba(6, 9, 22, 240)).Grad(ui, EgoColor.FromRgba(12, 16, 38, 244), 135f)
			.ZIndex(86).CapturePointer())
		{
			DeckEditorTheme.RenderCyberBackdrop(ui, vpW, vpH, "ce_bg");

			// Top-Right Signature Acid-Lime Circular "✕" Close Button (Screenshot 8!)
			using (ui.Row("ce_top_close")
				.Position(EgoPosition.Absolute).Inset(18f + s.SafeTop, vpW - 64f - s.SafeRight)
				.Size(44f, 44f).ZIndex(92))
			{
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "ce_close_x", 42f))
					s.CardExpandOpen = false;
			}

			// Far-Left & Far-Right Large Navigation Chevrons (Inspect History Back / Forward!)
			if (wide)
			{
				using (var prevBtn = ui.Row("ce_prev_chev")
					.Position(EgoPosition.Absolute).Inset((vpH - 80f) * 0.5f, 18f + s.SafeLeft)
					.Size(46f, 80f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(90).Interactive())
				{
					ui.Label("ce_pl", "‹").Bold().FontSize(52f)
						.Color(s.CanHistoryBack ? (prevBtn.Result().Hovered ? DeckEditorTheme.LimeBright : EgoColor.White) : DeckEditorTheme.TextDim);
					if (prevBtn.Clicked() && s.CanHistoryBack)
						s.HistoryBack();
				}

				using (var nextBtn = ui.Row("ce_next_chev")
					.Position(EgoPosition.Absolute).Inset((vpH - 80f) * 0.5f, vpW - 64f - s.SafeRight)
					.Size(46f, 80f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(90).Interactive())
				{
					ui.Label("ce_nl", "›").Bold().FontSize(52f)
						.Color(s.CanHistoryForward ? (nextBtn.Result().Hovered ? DeckEditorTheme.LimeBright : EgoColor.White) : DeckEditorTheme.TextDim);
					if (nextBtn.Clicked() && s.CanHistoryForward)
						s.HistoryForward();
				}
			}

			// Centered Master-Style Stage
			float stageW = Math.Clamp(vpW - (wide ? 160f : 32f), 340f, 1080f);
			float stageH = Math.Clamp(vpH - 96f, 420f, 640f);
			float sx = (vpW - stageW) * 0.5f;
			float sy = (vpH - stageH) * 0.5f + 8f;

			(EgoColor hdrStart, EgoColor hdrEnd, EgoColor hdrBorder) = DeckEditorTheme.ResolveCardHeaderGradient(card.Type);
			EgoColor frameBg = DuelHudPrompts.GetCardFrameBg(card.Type);
			EgoColor frameBorder = DuelHudPrompts.GetCardFrameBorder(card.Type);
			ulong artTex = cb.RequestArtTexture(card.Id, card.Alias, card.Type, card.Attribute, true);
			int limit = s.Session?.GetCardLimit(card.Id) ?? 3;
			int copies = s.Session?.CountEquivalentCopies(card.Id) ?? 0;

			float artW = wide ? Math.Clamp(stageW * 0.29f, 240f, 300f) : 160f;
			float artH = MathF.Floor(artW * 1.44f);
			float normX = Math.Clamp((host.PointerPosCanvas.X - (sx + artW * 0.5f)) / MathF.Max(120f, artW), -1f, 1f);
			float normY = Math.Clamp((host.PointerPosCanvas.Y - (sy + stageH * 0.5f)) / MathF.Max(140f, artH), -1f, 1f);
			float tiltOffX = normX * 5f;
			float tiltOffY = normY * 5f;
			float glintY = (normY * 0.5f + 0.5f) * (artH - 34f);

			using (ui.Row("ce_stage_row")
				.Position(EgoPosition.Absolute).Inset(sy, sx).Size(stageW, stageH)
				.Gap(wide ? 28f : 14f).Align(EgoAlign.Center).ZIndex(88))
			{
				// LEFT COLUMN: Interactive HD Card Art + Signature Chamfered Slash "相关卡片" Button Below!
				using (ui.Column("ce_art_col").Width(artW + 16f).Shrink(0f).Align(EgoAlign.Center).Gap(14f))
				{
					using (ui.Div("ce_stage").Size(artW + 16f, artH + 16f).Overflow(EgoOverflow.Hidden))
					{
						using (ui.Div("ce_card_float")
							.Position(EgoPosition.Absolute).Inset(8f + tiltOffY, 8f + tiltOffX).Size(artW, artH)
							.Shadow(tiltOffX * -0.8f, 12f - tiltOffY * 0.5f, 28f, EgoColor.FromRgba(0, 0, 0, 210)))
						{
							DeckEditorViews.RenderArtCardBox(
								ui, "ce_art", artW, artH, artTex, frameBg, frameBorder, limit, -1, -1,
								borderW: 2.2f, overlayCard: card, cardInfoMode: s.CardInfoMode);

							using (ui.Div("ce_glint")
								.Position(EgoPosition.Absolute).Inset(glintY, 2f).Size(artW - 4f, 28f)
								.Bg(EgoColor.FromRgba(255, 250, 224, 24)).Radius(4f))
							{ }
						}
					}

					if (!s.IsChangeSideMode)
					{
						if (DeckEditorTheme.RenderChamferSlashButton(ui, "ce_rel_btn", "相关卡片", artW, 42f, primary: false, fontSize: 15f))
						{
							s.CardExpandOpen = false;
							cb.ShowRelatedCards(card.Id);
						}
					}
				}

				// RIGHT COLUMN: Signature Tech-Corner-Bracketed Cards (EXACTLY like Screenshot 8!)
				float infoW = MathF.Max(220f, stageW - artW - (wide ? 44f : 30f));
				using (ui.Column("ce_info").Width(infoW).Height(MathF.Min(stageH, artH + 62f)).Gap(12f))
				{
					// Block 1: Card-Type Gradient Nameplate inside Tech Corner Brackets
					const float nameH = 54f;
					using (ui.Div("ce_b1_wrap").Size(infoW, nameH).Shrink(0f))
					{
						using (ui.Row("ce_name_bar").Position(EgoPosition.Absolute).Inset(5f, 6f).Size(infoW - 12f, nameH - 10f)
							.Pad(0f, 14f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(hdrStart).Grad(ui, hdrEnd, 0f).Border(1.2f, hdrBorder).Radius(3f))
						{
							ui.Label("ce_name", card.Name).Grow(1f).Bold().FontSize(21f).Color(EgoColor.White);
							DeckEditorTheme.RenderAttributeBadge(ui, "ce_attr", card, 30f);
						}
						DeckEditorTheme.RenderTechCornerBrackets(ui, "ce_br1", infoW, nameH);
					}

					// Block 2: Stats Tech-Bracket Box (Star/Rank/Link + Gender / ATK + DEF)
					float statsH = card.HasType(CardType.Monster) ? 94f : 56f;
					using (ui.Div("ce_b2_wrap").Size(infoW, statsH).Shrink(0f)
						.Bg(EgoColor.FromRgba(6, 12, 22, 206)))
					{
						using (ui.Column("ce_st_in").Position(EgoPosition.Absolute).Inset(8f, 16f)
							.Size(infoW - 32f, statsH - 16f).Justify(EgoJustify.Center).Gap(8f))
						{
							if (card.HasType(CardType.Monster))
							{
								int lv = card.Level & 0xFF;
								bool isXyz = card.HasType(CardType.Xyz);
								bool isLink = card.HasType(CardType.Link);
								CyberIcon lvIcon = isLink ? CyberIcon.Link2 : (isXyz ? CyberIcon.Sparkles : CyberIcon.Star);
								EgoColor lvBg = isLink ? EgoColor.FromHex("#1458A8") : (isXyz ? EgoColor.FromHex("#181C26") : EgoColor.FromHex("#C68A12"));

								using (ui.Row("ce_st_r1").Width(infoW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									using (ui.Row("ce_lv_g").Gap(10f).Align(EgoAlign.Center))
									{
										using (ui.Row("ce_lv_c").Size(26f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
											.Bg(lvBg).Border(1.3f, DeckEditorTheme.Gold).Radius(13f))
											CyberIcons.Render(ui, "ce_lv_s", lvIcon, 15f, EgoColor.White);
										ui.Label("ce_lv_n", lv.ToString()).Bold().FontSize(22f).Color(EgoColor.White);

										EraGender g = cb.ResolveMonsterGender(card.Id);
										using (ui.Row("ce_gen_p").Height(24f).Pad(0f, 8f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
											.Bg(DeckEditorTheme.BgBlackBtn).Border(1f, DeckEditorTheme.SilverBorder).Radius(12f))
											ui.Label("ce_gen_t", $"性别: {g.ToDisplayName()}").FontSize(12f).Color(DeckEditorTheme.TextMuted);
									}

									ui.Label("ce_meta_id", $"已投入 {copies}/{limit}  ·  #{card.Id}").FontSize(13f).Color(DeckEditorTheme.TextMuted);
								}

								using (ui.Div("ce_st_ln").Size(infoW - 32f, 1f).Bg(DeckEditorTheme.SilverBorderDim)) { }

								string atk = card.Attack < 0 ? "?" : card.Attack.ToString();
								using (ui.Row("ce_st_r2").Gap(28f).Align(EgoAlign.Center))
								{
									using (ui.Row("ce_atk_r").Gap(8f).Align(EgoAlign.Center))
									{
										CyberIcons.Render(ui, "ce_atk_i", CyberIcon.Swords, 20f, CyberTokens.SilverBorder);
										ui.Label("ce_atk", atk).Bold().FontSize(21f).Color(EgoColor.White);
									}
									if (isLink)
									{
										string arr = DeckEditorViews.FormatLinkArrowsCompact(card.LinkMarker);
										using (ui.Row("ce_def_r").Gap(8f).Align(EgoAlign.Center))
										{
											CyberIcons.Render(ui, "ce_def_i", CyberIcon.Link2, 18f, DeckEditorTheme.CyanBright);
											ui.Label("ce_def", $"LINK-{lv}  {arr}").Bold().FontSize(18f).Color(DeckEditorTheme.CyanBright);
										}
									}
									else
									{
										string def = card.Defense < 0 ? "?" : card.Defense.ToString();
										using (ui.Row("ce_def_r").Gap(8f).Align(EgoAlign.Center))
										{
											CyberIcons.Render(ui, "ce_def_i", CyberIcon.Shield, 20f, CyberTokens.SilverBorder);
											ui.Label("ce_def", def).Bold().FontSize(21f).Color(EgoColor.White);
										}
									}
									if (card.HasType(CardType.Pendulum))
										ui.Label("ce_psc", $"刻度 {card.LScale}/{card.RScale}").Bold().FontSize(16f).Color(DeckEditorTheme.CyanBright);
								}
							}
							else
							{
								using (ui.Row("ce_st_st").Width(infoW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									ui.Label("ce_st_t", DeckEditorViews.FormatCardTypeLine(card)).Bold().FontSize(16.5f).Color(hdrBorder);
									ui.Label("ce_st_id", $"已投入 {copies}/{limit}  ·  #{card.Id}").FontSize(13f).Color(DeckEditorTheme.TextMuted);
								}
							}
						}
						DeckEditorTheme.RenderTechCornerBrackets(ui, "ce_br2", infoW, statsH);
					}

					// Block 3: Effect Text Tech-Bracket Box (Screenshot 8!)
					float footerH = s.IsChangeSideMode ? 0f : 48f;
					float descBoxH = MathF.Max(140f, MathF.Min(stageH, artH + 62f) - nameH - statsH - footerH - 32f);
					string desc = string.IsNullOrWhiteSpace(card.Description) ? "（暂无卡片效果文本）" : card.Description;
					IReadOnlyList<string> sets = cb.ResolveSetcodes(card.Setcode);

					using (ui.Div("ce_b3_wrap").Size(infoW, descBoxH).Shrink(0f)
						.Bg(EgoColor.FromRgba(6, 12, 22, 214)))
					{
						using (ui.Column("ce_d_in").Position(EgoPosition.Absolute).Inset(12f, 16f)
							.Size(infoW - 32f, descBoxH - 24f).Gap(8f))
						{
							using (ui.Row("ce_race_row").Width(infoW - 32f).Wrap().Gap(8f).Align(EgoAlign.Center))
							{
								ui.Label("ce_race_t", DeckEditorViews.FormatMasterRaceBracket(card)).Bold().FontSize(15.5f).Color(EgoColor.White);
								if (!s.IsChangeSideMode)
								{
									for (int i = 0; i < sets.Count; i++)
									{
										string sn = sets[i];
										if (ui.Button($"ces_{i}", $"@{sn}").Height(24f).Pad(5f).Bold().FontSize(12f)
											.Bg(DeckEditorTheme.BgBlackBtn).Border(1f, DeckEditorTheme.CyanRule)
											.Color(DeckEditorTheme.CyanBright).Radius(4f).Clicked())
										{
											s.CardExpandOpen = false;
											cb.QuickSearchArchetype(sn);
										}
									}
								}
							}

							using (ui.Div("ce_d_ln").Size(infoW - 32f, 1f).Shrink(0f).Bg(DeckEditorTheme.SilverBorderDim)) { }

							float scH = MathF.Max(68f, descBoxH - 72f);
							EgoClampedScroll.Render(ui, host, "ce_desc_sc", s.CardExpandDescScroll, infoW - 32f, scH, (u, cw) =>
							{
								u.Label("ce_desc_t", desc).Width(cw).FontSize(15.5f).Color(DeckEditorTheme.TextPrimary);
							});
						}
						DeckEditorTheme.RenderTechCornerBrackets(ui, "ce_br3", infoW, descBoxH);
					}

					// Quick Action Strip (Normal Mode only)
					if (!s.IsChangeSideMode)
					{
						bool isBk = cb.IsCardBookmarked(card.Id);
						bool isPk = s.Session?.IsPickupCard(card.Id) ?? false;
						using (ui.Row("ce_acts").Width(infoW).Height(40f).Shrink(0f).Gap(10f).Align(EgoAlign.Center))
						{
							if (DeckEditorTheme.RenderOvalPillButton(ui, "ce_add_m", "+1 加入卡组", 122f, 38f, activeLime: true, fontSize: 13.5f))
								cb.AddCard(card.Id, DeckZoneKind.Main, -1);

							if (DeckEditorTheme.RenderOvalPillButton(ui, "ce_add_s", "+1 副卡组", 110f, 38f, fontSize: 13.5f))
								cb.AddCard(card.Id, DeckZoneKind.Side, -1);

							if (DeckEditorTheme.RenderOvalPillButton(ui, "ce_bk", isBk ? "已收藏" : "收藏", 104f, 38f, activeLime: isBk, fontSize: 13.5f, icon: CyberIcon.Star))
								cb.ToggleBookmark(card.Id, null);

							if (s.Session?.IsEditable == true)
							{
								if (DeckEditorTheme.RenderOvalPillButton(ui, "ce_pk", isPk ? "封面" : "设为封面", 104f, 38f, activeLime: isPk, fontSize: 13.5f, icon: isPk ? CyberIcon.Star : CyberIcon.Layers))
									cb.TogglePickupCard(card.Id);
							}
						}
					}
				}
			}
		}
	}

	// =========================================================================
	// Master-Style "饰品变更" Modal
	// =========================================================================

	public static void RenderCosmeticsModal(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		DeckEditSession? sess = s.Session;
		DeckCosmeticsCatalog? catalog = cb.GetCosmeticsCatalog();
		if (sess is null || catalog is null)
		{
			s.CosmeticsModalOpen = false;
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 56f, 360f, 940f);
		float modalH = Math.Clamp(vpH - 48f, 420f, 720f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

		using (ui.Div("co_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(DeckEditorTheme.BackdropDim).ZIndex(78).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.CosmeticsModalOpen = false;
		}

		DeckExtendedMetadata meta = sess.Metadata;
		CosmeticPresetOption curCase = catalog.ResolveCase(meta.CaseId);
		EgoColor caseAccent = EgoColor.FromHex(curCase.AccentHex);

		using (ui.Column("co_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(18f).Gap(10f).ZIndex(80)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.6f, DeckEditorTheme.CyanRule).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 36f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			float innerW = modalW - 36f;

			using (ui.Row("co_hdr").Width(innerW).Height(40f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
			{
				ui.Label("co_ttl", $"饰品与封面变更 · {sess.DeckName}").Bold().FontSize(18.5f).Color(DeckEditorTheme.TextPrimary);
				if (DeckEditorTheme.RenderCircleCloseButton(ui, "co_close", 34f))
					s.CosmeticsModalOpen = false;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "co_div", innerW);

			// Top Banner: 3-Card #pickup Stepped Fan Showcase
			using (ui.Row("co_fan_box").Width(innerW).Height(164f).Shrink(0f).Pad(10f, 16f).Gap(16f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba((byte)(caseAccent.R / 6), (byte)(caseAccent.G / 6), (byte)(caseAccent.B / 6), 236))
				.Border(1.4f, caseAccent).Chamfer(10f, 10f, 10f, 10f))
			{
				int[] pickups = meta.PickupCodes;
				int[] visualOrder = [1, 0, 2];
				using (ui.Row("co_fan_cards").Height(144f).Shrink(0f).Gap(10f).Align(EgoAlign.End))
				{
					for (int vi = 0; vi < visualOrder.Length; vi++)
					{
						int slotIdx = visualOrder[vi];
						bool isCenter = slotIdx == 0;
						float cw = isCenter ? 84f : 72f;
						float ch = MathF.Floor(cw * 1.44f);
						int code = slotIdx < pickups.Length ? pickups[slotIdx] : 0;

						using (ui.Key(slotIdx))
						using (ui.Column("co_pk_col").Width(cw).Height(isCenter ? 144f : 130f)
							.Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(3f))
						{
							if (code > 0)
							{
								NamedCard? nc = cb.LookupCard(code);
								ulong tex = cb.RequestArtTexture(code, nc?.Alias ?? 0, nc?.Type ?? 0, nc?.Attribute ?? 0, true);
								using var clk = ui.Div("co_pk_clk").Size(cw, ch).Interactive();
								DeckEditorViews.RenderArtCardBox(
									ui, "co_pk_art", cw, ch, tex,
									DuelHudPrompts.GetCardFrameBg(nc?.Type ?? 0),
									isCenter ? DeckEditorTheme.LimeBright : caseAccent,
									3, -1, -1, borderW: isCenter ? 2.2f : 1.5f, topRightTag: "★");
								if (clk.Clicked())
									cb.TogglePickupCard(code);
							}
							else
							{
								using (ui.Row("co_pk_emp").Size(cw, ch).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(DeckEditorTheme.BgBlackBtn).Border(1.2f, DeckEditorTheme.SilverBorderDim).Radius(4f))
									ui.Label("co_pk_et", $"封面 {slotIdx + 1}").FontSize(12f).Color(DeckEditorTheme.TextMuted);
							}
						}
					}
				}

				using (ui.Column("co_fan_info").Grow(1f).Gap(6f))
				{
					ui.Label("cfi_1", $"当前卡盒：{curCase.Name}").Bold().FontSize(15.5f).Color(caseAccent);
					ui.Label("cfi_2", $"卡套：{catalog.ResolveProtector(meta.ProtectorId).Name}   ·   场地：{catalog.ResolveField(meta.FieldId).Name}")
						.FontSize(13.5f).Color(DeckEditorTheme.TextPrimary);
					ui.Label("cfi_3", $"桌宠标记：{catalog.ResolveMate(meta.MateId).Name}").FontSize(13f).Color(DeckEditorTheme.TextMuted);
					ui.Label("cfi_4", "提示：点击左侧已设置的封面卡可移除；在主界面卡片详情点「设为封面」可指定最多 3 张封面卡（随 .ydk #pickup 保存）。")
						.Width(MathF.Max(180f, innerW - 290f)).FontSize(12f).Color(DeckEditorTheme.TextMuted);
				}
			}

			// Scrollable 4-Category Preset Grid
			float scH = MathF.Max(160f, modalH - 298f);
			EgoClampedScroll.Render(ui, host, "co_scroll", s.CosmeticsScroll, innerW, scH, (u, cw) =>
			{
				using (u.Column("co_body").Width(cw).Shrink(0f).Gap(12f))
				{
					RenderOptionSection(u, "case", "卡盒配色 (#case)", catalog.Cases, meta.CaseId, cw, id =>
						cb.ApplyCosmetics(id, meta.ProtectorId, meta.FieldId, meta.MateId));

					RenderOptionSection(u, "prot", "卡套 / 卡背 (#protector · 自动识别 BYOD)", catalog.Protectors, meta.ProtectorId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, id, meta.FieldId, meta.MateId));

					RenderOptionSection(u, "fld", "决斗场地 / 桌布 (#field · 自动识别 BYOD)", catalog.Fields, meta.FieldId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, meta.ProtectorId, id, meta.MateId));

					RenderOptionSection(u, "mate", "桌宠 / 搭档标记 (#mate)", catalog.Mates, meta.MateId, cw, id =>
						cb.ApplyCosmetics(meta.CaseId, meta.ProtectorId, meta.FieldId, id));
				}
			});

			using (ui.Row("co_ft").Width(innerW).Justify(EgoJustify.Center))
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "co_done", "确认完成", 220f, 40f, primary: true, fontSize: 14.5f))
					s.CosmeticsModalOpen = false;
			}
		}
	}

	private static void RenderOptionSection(
		EgoUi ui,
		string key,
		string title,
		IReadOnlyList<CosmeticPresetOption> options,
		int selectedId,
		float width,
		Action<int> onSelect)
	{
		ui.Label($"cos_h_{key}", title).Bold().FontSize(14f).Color(DeckEditorTheme.CyanBright);
		using (ui.Row($"cos_r_{key}").Width(width).Wrap().Gap(8f))
		{
			for (int i = 0; i < options.Count; i++)
			{
				CosmeticPresetOption opt = options[i];
				bool active = opt.Id == selectedId;
				EgoColor accent = EgoColor.FromHex(opt.AccentHex);
				using (ui.Key(i))
				using (var btn = ui.Row($"cos_{key}").Height(38f).Pad(0f, 12f).Gap(8f)
					.Align(EgoAlign.Center)
					.Bg(active ? DeckEditorTheme.LimeSelectedTint : DeckEditorTheme.BgBlackBtn)
					.Border(active ? 2f : 1.1f, active ? DeckEditorTheme.LimeBright : DeckEditorTheme.SilverBorderDim)
					.Radius(5f).Interactive())
				{
					using (ui.Div($"csw_{key}").Size(14f, 14f).Bg(accent).Border(1f, EgoColor.White).Radius(3f)) { }
					ui.Label($"clb_{key}", opt.Name).Bold().FontSize(13f)
						.Color(active ? DeckEditorTheme.LimeBright : DeckEditorTheme.TextPrimary);
					if (btn.Clicked())
						onSelect(opt.Id);
				}
			}
		}
	}
}
