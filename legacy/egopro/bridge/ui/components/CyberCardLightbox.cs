using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 统一复用于「卡组编辑器」与「决斗舞台」的高清卡图详情灯箱：
/// <para>
/// • 透底半透明遮罩（柔和透出底层卡组编辑器或决斗场）+ 右上角关闭钮 <c>✕</c> + 左右切卡大箭头；<br/>
/// • 左侧支持切换卡面预览和原图。卡面包图层仅用于预览，保存仍使用原有导出器。<br/>
/// • 右侧：三段科技角标框（<c>┌ ┐ └ ┘</c>）+ 卡种同色高光分隔线 + <c>OCG / TCG / 简中 / 原创 / G:xx</c> 彩色徽章 + 滚轮穿透效果文区。
/// </para>
/// </summary>
public static class CyberCardLightbox
{
	public sealed record Model(
		int Code,
		int Alias,
		string Name,
		string Description,
		int CardType,
		int Attribute,
		int Race,
		int Level,
		int BaseLevel,
		int Attack,
		int Defense,
		int LinkMarker,
		int LScale,
		int RScale,
		int Ot,
		ulong ArtTextureId,
		float ArtAspect,
		int BanlistLimit,
		int GenesysPoints,
		string GenderLabel,
		IReadOnlyList<string> ArchetypeNames,
		bool CanPrev,
		bool CanNext,
		bool CompositeMode,
		// Optional live-duel / deck-editor enrichment fields
		string? OverrideAtkText = null,
		int AtkTrend = 0,
		string? OverrideDefText = null,
		int DefTrend = 0,
		string? ContextRightHint = null,
		string? StatusBanner = null,
		int CopiesInDeck = -1,
		bool ShowDeckActions = false,
		bool IsBookmarked = false,
		bool IsPickupCover = false,
		bool IsReadOnlyDeck = false,
		float SafeLeft = 0f,
		float SafeTop = 0f,
		float SafeRight = 0f,
		float SafeBottom = 0f,
		int BaseZIndex = 96,
		byte FoilRarity = 0);

	public readonly struct Callbacks
	{
		public required Action Close { get; init; }
		public Action? NavigatePrev { get; init; }
		public Action? NavigateNext { get; init; }
		public required Action ToggleCompositeMode { get; init; }
		public required Action SaveCardImage { get; init; }
		public Action<string>? QuickSearchArchetype { get; init; }
		public Action? ShowRelatedCards { get; init; }
		public Action? ToggleBookmark { get; init; }
		public Action? TogglePickupCover { get; init; }
		public Action? AddCopy { get; init; }
		public Action? RemoveCopy { get; init; }
		public Action<byte>? ToggleCardRarity { get; init; }
	}

	public static void Render(
		EgoUi ui,
		EgoGuiCanvasHost host,
		EgoClampedScrollState descScroll,
		in Model m,
		in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		bool wide = vpW >= 820f;
		int zBase = m.BaseZIndex;

		// 1. Translucent frosted scrim (softly reveals underlying Deck Editor / Duel Board!)
		using (ui.Div("ccl_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Bg(CyberTokens.BackdropDim).Grad(ui, MainLobbyViews.Navy, 135f)
			.ZIndex(zBase).CapturePointer())
		{
			// Top-Right Signature Acid-Lime Circular "✕" Close Button
			using (ui.Row("ccl_top_close")
				.Position(EgoPosition.Absolute).Inset(16f + m.SafeTop, vpW - 62f - m.SafeRight)
				.Size(44f, 44f).ZIndex(zBase + 6))
			{
				if (CyberPrimitives.CircleCloseButton(ui, "ccl_close_x", 42f))
					cb.Close();
			}

			// Far-Left & Far-Right Large Navigation Chevrons (< / >)
			if (wide)
			{
				using (var prevBtn = ui.Row("ccl_prev_chev")
					.Position(EgoPosition.Absolute).Inset((vpH - 88f) * 0.5f, 16f + m.SafeLeft)
					.Size(48f, 88f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(zBase + 5).Interactive())
				{
					bool active = m.CanPrev && cb.NavigatePrev is not null;
					EgoColor col = active
						? (prevBtn.Result().Hovered ? MainLobbyViews.Sky : EgoColor.White)
						: EgoColor.FromRgba(140, 155, 180, 95);
					CyberIcons.Render(ui, "ccl_pl_i", CyberIcon.ChevronLeft, 42f, col);
					if (prevBtn.Clicked() && active)
						cb.NavigatePrev!();
				}

				using (var nextBtn = ui.Row("ccl_next_chev")
					.Position(EgoPosition.Absolute).Inset((vpH - 88f) * 0.5f, vpW - 64f - m.SafeRight)
					.Size(48f, 88f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(zBase + 5).Interactive())
				{
					bool active = m.CanNext && cb.NavigateNext is not null;
					EgoColor col = active
						? (nextBtn.Result().Hovered ? MainLobbyViews.Sky : EgoColor.White)
						: EgoColor.FromRgba(140, 155, 180, 95);
					CyberIcons.Render(ui, "ccl_nl_i", CyberIcon.ChevronRight, 42f, col);
					if (nextBtn.Clicked() && active)
						cb.NavigateNext!();
				}
			}

			// Centered Master Lightbox Stage
			float stageW = Math.Clamp(vpW - (wide ? 156f : 28f), 340f, 1140f);
			float stageH = Math.Clamp(vpH - 88f, 430f, 650f);
			float sx = (vpW - stageW) * 0.5f;
			float sy = (vpH - stageH) * 0.5f + 6f;

			(EgoColor hdrStart, EgoColor hdrEnd, EgoColor hdrBorder) = CyberTokens.ResolveCardHeaderGradient(m.CardType);
			EgoColor frameBg = CyberTokens.ResolveCardFrameBg(m.CardType);
			EgoColor frameBorder = CyberTokens.ResolveCardFrameBorder(m.CardType);
			EgoColor cardAccentRule = hdrBorder.WithAlpha(0.88f);

			float cardW = wide ? Math.Clamp(stageW * 0.275f, 250f, 306f) : 168f;
			float cardH = MathF.Floor(cardW / CyberProceduralCardRenderer.StandardAspect);

			float normX = Math.Clamp((host.PointerPosCanvas.X - (sx + cardW * 0.5f)) / MathF.Max(120f, cardW), -1f, 1f);
			float normY = Math.Clamp((host.PointerPosCanvas.Y - (sy + stageH * 0.5f)) / MathF.Max(140f, cardH), -1f, 1f);
			float tiltOffX = normX * 4.5f;
			float tiltOffY = normY * 4.5f;
			float glintY = (normY * 0.5f + 0.5f) * (cardH - 34f);

			using (ui.Row("ccl_stage_row")
				.Position(EgoPosition.Absolute).Inset(sy, sx).Size(stageW, stageH)
				.Gap(wide ? 28f : 14f).Align(EgoAlign.Center).ZIndex(zBase + 2))
			{
				// =============================================================
				// LEFT COLUMN: Composite Full Card / Raw Art + Banlist Circle + 「保存卡图」
				// =============================================================
				using (ui.Column("ccl_art_col").Width(cardW + 24f).Shrink(0f).Align(EgoAlign.Center).Gap(12f))
				{
					using (ui.Div("ccl_card_slot").Size(cardW + 24f, cardH + 22f))
					{
						using (ui.Div("ccl_card_float")
							.Position(EgoPosition.Absolute).Inset(10f + tiltOffY, 12f + tiltOffX).Size(cardW, cardH)
							.Shadow(tiltOffX * -0.7f, 14f - tiltOffY * 0.4f, 30f, MainLobbyViews.Shade))
						{
							if (m.CompositeMode)
							{
								var spec = new CyberProceduralCardRenderer.CardRenderSpec(
									Code: m.Code,
									Alias: m.Alias,
									Name: m.Name,
									Description: m.Description,
									CardType: m.CardType,
									Attribute: m.Attribute,
									Race: m.Race,
									Level: m.Level,
									Attack: m.Attack,
									Defense: m.Defense,
									LinkMarker: m.LinkMarker,
									LScale: m.LScale,
									RScale: m.RScale,
									Ot: m.Ot,
									ArtTextureId: m.ArtTextureId,
									ArtAspect: m.ArtAspect,
									OverrideAtkText: m.OverrideAtkText,
									OverrideDefText: m.OverrideDefText,
									FoilRarity: m.FoilRarity,
									FoilTiltX: normX,
									FoilTiltY: normY);
								CyberProceduralCardRenderer.RenderInEgoGui(ui, "ccl_proc", cardW, cardH, in spec, host);
							}
							else
							{
								EgoColor rawBorder = m.FoilRarity > 0
									? CyberPrimitives.ResolveRarityStyle(m.FoilRarity).Rim
									: frameBorder;
								using (ui.Div("ccl_raw_box").Size(cardW, cardH)
									.Bg(frameBg).Border(m.FoilRarity > 0 ? 2.4f : 2.2f, rawBorder).Radius(5f).Overflow(EgoOverflow.Hidden))
								{
									if (m.ArtTextureId != 0UL)
									{
										CardPreviewArt.Fit(ui, "ccl_raw_img", cardW, cardH, m.ArtTextureId,
											m.ArtAspect, m.FoilRarity, frameBorder, normX, normY);
									}
									else
									{
										using (ui.Column("ccl_raw_ph").Size(cardW, cardH)
											.Justify(EgoJustify.Center).Align(EgoAlign.Center).Gap(8f))
										{
											CyberIcons.Render(ui, "ccl_raw_ico", CyberIcon.Sparkles, 42f, frameBorder);
											ui.Label("ccl_raw_id", $"#{m.Code}").Bold().FontSize(13f).Color(frameBorder);
										}
									}
								}
							}

							// Subtle interactive foil sheen bar
							using (ui.Div("ccl_glint")
								.Position(EgoPosition.Absolute).Inset(glintY, 2f).Size(cardW - 4f, 26f)
								.Bg(EgoColor.FromRgba(255, 250, 224, 22)).Radius(4f))
							{ }
						}

						// Overlapping Top-Left Banlist Limit Circle (exact screenshot position!)
						if (m.BanlistLimit is >= 0 and <= 2)
						{
							string badgeTxt = m.BanlistLimit == 0 ? "⊘" : m.BanlistLimit.ToString();
							EgoColor rim = m.BanlistLimit == 0
								? EgoColor.FromHex("#FF3B47")
								: (m.BanlistLimit == 1 ? EgoColor.FromHex("#FF4A32") : EgoColor.FromHex("#FFA828"));
							using (ui.Row("ccl_ban_orb")
								.Position(EgoPosition.Absolute).Inset(1f + tiltOffY, 2f + tiltOffX)
								.Size(32f, 32f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(12, 10, 14, 244)).Border(2.4f, rim).Radius(16f)
								.Shadow(0f, 3f, 8f, EgoColor.FromRgba(0, 0, 0, 190)))
							{
								ui.Label("ccl_ban_t", badgeTxt).Bold().FontSize(17.5f).Color(EgoColor.FromHex("#FFE066"));
							}
						}
					}

					// Primary Chamfered Slash 「保存卡图」 Button directly below the card (exact screenshot placement!)
					if (CyberPrimitives.ChamferSlashButton(
						ui, "ccl_save_art_btn", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_save_art_btn"), cardW, 40f,
						primary: false, fontSize: 15.5f, icon: CyberIcon.Save))
					{
						cb.SaveCardImage();
					}

					// Compact Composite Full-Card vs Raw Art View Switcher Row
					using (ui.Row("ccl_mode_row").Width(cardW).Justify(EgoJustify.Center).Gap(6f))
					{
						if (CyberPrimitives.OvalPillButton(
							ui, "ccl_mode_comp", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_mode_comp"), (cardW - 6f) * 0.5f, 28f,
							activeLime: m.CompositeMode, fontSize: 12.2f))
						{
							if (!m.CompositeMode) cb.ToggleCompositeMode();
						}
						if (CyberPrimitives.OvalPillButton(
							ui, "ccl_mode_raw", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_mode_raw"), (cardW - 6f) * 0.5f, 28f,
							activeLime: !m.CompositeMode, fontSize: 12.2f))
						{
							if (m.CompositeMode) cb.ToggleCompositeMode();
						}
					}

					// 4-Pentagon Card Foil Rarity Selector (R / UR / GR / MR — toggles back to Normal on re-click)
					if (cb.ToggleCardRarity is not null)
					{
						CyberPrimitives.RaritySelectorBar(ui, "ccl_rar_bar", m.FoilRarity, cardW, cb.ToggleCardRarity, orbSize: 40f);
					}
				}

				// =============================================================
				// RIGHT COLUMN: 3 Stacked Tech-Corner-Bracketed Panels (┌ ┐ └ ┘)
				// =============================================================
				float infoW = MathF.Max(260f, stageW - cardW - (wide ? 54f : 36f));
				float totalInfoH = MathF.Min(stageH, cardH + 92f);
				// 详情沿用界面字体。浅色主题的正文色通常很深，需按面板实际底色校正。
				EgoColor detailText = CyberTokens.TextPrimary.EnsureReadableOn(MainLobbyViews.Navy, 7f);
				EgoColor detailMuted = CyberTokens.TextMuted.EnsureReadableOn(MainLobbyViews.Navy);
				EgoColor detailAccent = CyberTokens.CyanBright.EnsureReadableOn(MainLobbyViews.Navy);

				using (ui.Column("ccl_info").Width(infoW).Height(totalInfoH).Gap(10f))
				{
					// --- BLOCK 1: Card-Type Gradient Nameplate + Circular Attribute Emblem ---
					const float nameH = 54f;
					using (ui.Div("ccl_b1_wrap").Size(infoW, nameH).Shrink(0f))
					{
						using (ui.Row("ccl_name_bar")
							.Position(EgoPosition.Absolute).Inset(5f, 6f).Size(infoW - 12f, nameH - 10f)
							.Pad(0f, 14f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
							.Bg(hdrStart).Grad(ui, hdrEnd, 0f).Border(1.2f, hdrBorder).Radius(3f))
						{
							ui.Label("ccl_name", string.IsNullOrWhiteSpace(m.Name) ? $"Card #{m.Code}" : m.Name)
								.Grow(1f).Bold().FontSize(21f).Color(EgoColor.White).Ellipsis(1);
							if (m.CardType != 0)
								CyberPrimitives.AttributeBadge(ui, "ccl_attr", m.CardType, m.Attribute, 30f);
						}
						CyberPrimitives.TechCornerBrackets(ui, "ccl_br1", infoW, nameH);
					}

					// --- BLOCK 2: Stats + Race Crest + Card-Color Divider + ATK/DEF & OCG/TCG/简中/G:xx Badges ---
					bool isMonster = (m.CardType & (int)CardType.Monster) != 0;
					float statsH = isMonster ? 98f : 62f;
					using (ui.Div("ccl_b2_wrap").Size(infoW, statsH).Shrink(0f)
						.Bg(MainLobbyViews.Navy))
					{
						using (ui.Column("ccl_st_in")
							.Position(EgoPosition.Absolute).Inset(8f, 16f)
							.Size(infoW - 32f, statsH - 16f).Justify(EgoJustify.Center).Gap(7f))
						{
							if (isMonster)
							{
								int lv = m.Level & 0xFF;
								bool isXyz = (m.CardType & (int)CardType.Xyz) != 0;
								bool isLink = (m.CardType & (int)CardType.Link) != 0;
								CyberIcon lvIcon = isLink ? CyberIcon.Link2 : (isXyz ? CyberIcon.Sparkles : CyberIcon.Star);
								EgoColor lvBg = isLink ? EgoColor.FromHex("#1458A8") : (isXyz ? EgoColor.FromHex("#181C26") : EgoColor.FromHex("#C83E1A"));
								EgoColor lvNumCol = (m.BaseLevel > 0 && lv != m.BaseLevel)
									? (lv > m.BaseLevel ? detailAccent : EgoColor.FromHex("#FF7868"))
									: EgoColor.White;

								// Sub-Row 1: Star/Rank/Link + Original Race Emblem Crest + Gender Pill + Right Context Hint
								using (ui.Row("ccl_st_r1").Width(infoW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									using (ui.Row("ccl_lv_g").Gap(10f).Align(EgoAlign.Center))
									{
										using (ui.Row("ccl_lv_c").Size(26f, 26f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
											.Bg(lvBg).Border(1.4f, CyberTokens.Gold).Radius(13f))
										{
											CyberIcons.Render(ui, "ccl_lv_s", lvIcon, 15f, EgoColor.FromHex("#FFE87A"));
										}
										ui.Label("ccl_lv_n", lv.ToString()).Bold().Monospace().FontSize(22f).Color(lvNumCol);

										// Original Procedural Race Crest Emblem (zero copyright sprites!)
										CyberProceduralCardRenderer.RaceVisual rv = CyberProceduralCardRenderer.ResolveRaceVisual(m.Race);
										using (ui.Row("ccl_race_chip").Height(26f).Pad(0f, 8f).Gap(5f).Align(EgoAlign.Center)
											.Bg(rv.Bg.WithAlpha(0.85f)).Border(1.2f, rv.Rim).Radius(6f))
										{
											CyberIcons.Render(ui, "ccl_race_i", rv.Icon, 14f, rv.Rim);
											ui.Label("ccl_race_l", rv.Name).Bold().FontSize(12.2f).Color(EgoColor.White);
										}

										if (!string.IsNullOrWhiteSpace(m.GenderLabel))
										{
											using (ui.Row("ccl_gen_p").Height(24f).Pad(0f, 8f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
												.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(12f))
											{
												ui.Label("ccl_gen_t", ViewText.Format("ui.components.cyber_card_lightbox.render.ccl_gen_t", ("gender_label", m.GenderLabel))).FontSize(11.5f).Color(CyberTokens.TextMuted);
											}
										}
									}

									if (!string.IsNullOrWhiteSpace(m.ContextRightHint))
										ui.Label("ccl_ctx_r", m.ContextRightHint).FontSize(12.2f).Color(detailMuted);
								}

								// Card-Type-Colored Luminous Horizontal Divider (matches screenshot's amber/frame bar!)
								using (ui.Div("ccl_st_ln").Size(infoW - 32f, 1.6f).Shrink(0f)
									.Bg(cardAccentRule).Grad(ui, cardAccentRule.WithAlpha(0.25f), 0f))
								{ }

								// Sub-Row 2: Left = ATK / DEF (or LINK + Scales); Right = OCG / TCG / 简中 / 原创 / G:xx Badges
								using (ui.Row("ccl_st_r2").Width(infoW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									using (ui.Row("ccl_atk_def_grp").Gap(24f).Align(EgoAlign.Center))
									{
										string atk = !string.IsNullOrEmpty(m.OverrideAtkText)
											? m.OverrideAtkText!
											: (m.Attack < 0 ? "?" : m.Attack.ToString());
										EgoColor atkCol = m.AtkTrend > 0
											? CyberTokens.LimeBright
											: (m.AtkTrend < 0 ? EgoColor.FromHex("#FF5C5C") : EgoColor.White);
										using (ui.Row("ccl_atk_r").Gap(7f).Align(EgoAlign.Center))
										{
											using (ui.Row("ccl_atk_c").Size(24f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
												.Bg(MainLobbyViews.Navy).Border(1.2f, CyberTokens.SilverBorder).Radius(12f))
											{
												CyberIcons.Render(ui, "ccl_atk_i", CyberIcon.Swords, 14f, EgoColor.White);
											}
											ui.Label("ccl_atk", atk).Bold().Monospace().FontSize(22f).Color(atkCol.EnsureReadableOn(MainLobbyViews.Navy));
										}

										if (isLink)
										{
											string arr = DeckEditorViews.FormatLinkArrowsCompact(m.LinkMarker);
											using (ui.Row("ccl_def_r").Gap(7f).Align(EgoAlign.Center))
											{
												CyberIcons.Render(ui, "ccl_def_i", CyberIcon.Link2, 18f, detailAccent);
												ui.Label("ccl_def", $"LINK-{lv}  {arr}").Bold().Monospace().FontSize(17.5f).Color(detailAccent);
											}
										}
										else
										{
											string def = !string.IsNullOrEmpty(m.OverrideDefText)
												? m.OverrideDefText!
												: (m.Defense < 0 ? "?" : m.Defense.ToString());
											EgoColor defCol = m.DefTrend > 0
												? CyberTokens.LimeBright
												: (m.DefTrend < 0 ? EgoColor.FromHex("#FF5C5C") : EgoColor.White);
											using (ui.Row("ccl_def_r").Gap(7f).Align(EgoAlign.Center))
											{
												using (ui.Row("ccl_def_c").Size(24f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
													.Bg(MainLobbyViews.Navy).Border(1.2f, CyberTokens.SilverBorder).Radius(12f))
												{
													CyberIcons.Render(ui, "ccl_def_i", CyberIcon.Shield, 14f, EgoColor.White);
												}
												ui.Label("ccl_def", def).Bold().Monospace().FontSize(22f).Color(defCol.EnsureReadableOn(MainLobbyViews.Navy));
											}
										}

										if ((m.CardType & (int)CardType.Pendulum) != 0)
											ui.Label("ccl_psc", ViewText.Format("ui.components.cyber_card_lightbox.render.ccl_psc", ("lscale", m.LScale), ("rscale", m.RScale))).Bold().Monospace().FontSize(15f).Color(detailAccent);
									}

									RenderFormatAndGenesysBadges(ui, "ccl_fmt", m.Ot, m.GenesysPoints);
								}
							}
							else
							{
								using (ui.Row("ccl_st_st").Width(infoW - 32f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
								{
									ui.Label("ccl_st_t", CyberTokens.FormatRaceBracket(m.CardType, m.Race)).Bold().FontSize(16.5f).Color(hdrBorder.EnsureReadableOn(MainLobbyViews.Navy));
									RenderFormatAndGenesysBadges(ui, "ccl_fmt_st", m.Ot, m.GenesysPoints);
								}
							}
						}
						CyberPrimitives.TechCornerBrackets(ui, "ccl_br2", infoW, statsH);
					}

					// --- BLOCK 3: 【种族/效果】【系列名】【卡号】 + Card-Color Divider + Scrollable Description ---
					float footerH = m.ShowDeckActions ? 44f : 0f;
					float descBoxH = MathF.Max(150f, totalInfoH - nameH - statsH - footerH - (m.ShowDeckActions ? 30f : 20f));
					string desc = string.IsNullOrWhiteSpace(m.Description) ? ViewText.Get("ui.components.cyber_card_lightbox.render.desc") : m.Description;

					using (ui.Div("ccl_b3_wrap").Size(infoW, descBoxH).Shrink(0f)
						.Bg(MainLobbyViews.Navy))
					{
						using (ui.Column("ccl_d_in")
							.Position(EgoPosition.Absolute).Inset(12f, 16f)
							.Size(infoW - 32f, descBoxH - 24f).Gap(8f))
						{
							// Header Metadata Line: 【龙族/效果】【深渊之兽】【6637331】
							using (ui.Row("ccl_race_row").Width(infoW - 32f).Wrap().Gap(8f).Align(EgoAlign.Center))
							{
								string raceBracket = CyberTokens.FormatRaceBracket(m.CardType, m.Race);
								if (!string.IsNullOrEmpty(raceBracket))
									ui.Label("ccl_race_t", raceBracket).Bold().FontSize(16.5f).Color(EgoColor.White.EnsureReadableOn(MainLobbyViews.Navy));

								if (m.ArchetypeNames is { Count: > 0 })
								{
									for (int i = 0; i < m.ArchetypeNames.Count; i++)
									{
										string sn = m.ArchetypeNames[i];
										if (cb.QuickSearchArchetype is not null)
										{
											if (ui.Button($"ccl_set_{i}", $"【{sn}】").Height(24f).Pad(0f, 6f).Bold().FontSize(13.8f)
												.Bg(MainLobbyViews.Navy).Border(1f, hdrBorder.WithAlpha(0.45f))
												.Color(EgoColor.FromHex("#F0F6FF")).Radius(4f).Clicked())
											{
												cb.Close();
												cb.QuickSearchArchetype(sn);
											}
										}
										else
										{
											ui.Label($"ccl_set_l_{i}", $"【{sn}】").Bold().FontSize(14.5f).Color(detailAccent);
										}
									}
								}

								if (m.Code > 0)
									ui.Label("ccl_code_t", $"【{m.Code}】").Bold().Monospace().FontSize(14.5f).Color(detailMuted);
							}

							// Card-Type-Colored Horizontal Divider
							using (ui.Div("ccl_d_ln").Size(infoW - 32f, 1.6f).Shrink(0f)
								.Bg(cardAccentRule).Grad(ui, cardAccentRule.WithAlpha(0.22f), 0f))
							{ }

							if (!string.IsNullOrWhiteSpace(m.StatusBanner))
							{
								using (ui.Row("ccl_st_ban").Width(infoW - 32f).Pad(4f, 8f).Shrink(0f)
									.Bg(MainLobbyViews.Navy).Border(1f, CyberTokens.CyanRule.WithAlpha(0.6f)).Radius(4f))
								{
									ui.Label("ccl_st_bt", m.StatusBanner).Bold().FontSize(12.2f).Color(detailAccent);
								}
							}

							float scH = MathF.Max(70f, descBoxH - 76f - (string.IsNullOrWhiteSpace(m.StatusBanner) ? 0f : 32f));
							EgoClampedScroll.Render(ui, host, "ccl_desc_sc", descScroll, infoW - 32f, scH, (u, cw) =>
							{
								u.Label("ccl_desc_t", desc).Width(cw).FontSize(16f).Color(detailText);
							});
						}
						CyberPrimitives.TechCornerBrackets(ui, "ccl_br3", infoW, descBoxH);
					}

					// --- OPTIONAL FOOTER ACTION ROW (Deck Editor Quick Actions) ---
					if (m.ShowDeckActions)
					{
						using (ui.Row("ccl_foot").Width(infoW).Height(40f).Shrink(0f)
							.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(8f))
						{
							using (ui.Row("ccl_foot_l").Gap(8f).Align(EgoAlign.Center))
							{
								if (cb.ShowRelatedCards is not null &&
									CyberPrimitives.OvalPillButton(ui, "ccl_rel", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_rel"), 104f, 36f, fontSize: 13.5f, icon: CyberIcon.Link2))
								{
									cb.Close();
									cb.ShowRelatedCards();
								}

								if (cb.ToggleBookmark is not null &&
									CyberPrimitives.OvalPillButton(ui, "ccl_bm", m.IsBookmarked ? ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_bm") : ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_bm.2"), 96f, 36f, activeLime: m.IsBookmarked, fontSize: 13.2f))
								{
									cb.ToggleBookmark();
								}

								if (cb.TogglePickupCover is not null &&
									CyberPrimitives.OvalPillButton(ui, "ccl_pk", m.IsPickupCover ? ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_pk") : ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_pk.2"), 96f, 36f, activeLime: m.IsPickupCover, fontSize: 13.2f))
								{
									cb.TogglePickupCover();
								}
							}

							if (!m.IsReadOnlyDeck && cb.AddCopy is not null && cb.RemoveCopy is not null)
							{
								using (ui.Row("ccl_foot_r").Gap(8f).Align(EgoAlign.Center))
								{
									if (CyberPrimitives.OvalPillButton(ui, "ccl_rm", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_rm"), 88f, 36f, borderOverride: CyberTokens.Danger, fontSize: 13.5f))
										cb.RemoveCopy();
									if (CyberPrimitives.ChamferSlashButton(ui, "ccl_ad", ViewText.Get("ui.components.cyber_card_lightbox.render.ccl_ad"), 126f, 36f, primary: true, fontSize: 14f))
										cb.AddCopy();
								}
							}
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// Renders the authentic colored format/Genesys badges (<c>OCG</c>, <c>TCG</c>, <c>简中</c>, <c>原创</c>, <c>G:xx</c>)
	/// matching the screenshot's bottom-right stats row.
	/// </summary>
	private static void RenderFormatAndGenesysBadges(EgoUi ui, string prefix, int ot, int genesysPoints)
	{
		bool isOcg = (ot & 0x1) != 0;
		bool isTcg = (ot & 0x2) != 0;
		bool isDiy = (ot & 0x4) != 0;
		bool isSc = (ot & 0x8) != 0;

		using (ui.Row(prefix).Gap(6f).Align(EgoAlign.Center))
		{
			if (isOcg)
				RenderFormatPill(ui, $"{prefix}_ocg", "OCG", EgoColor.FromHex("#F59E0B"), EgoColor.FromHex("#FFD166"));
			if (isTcg)
				RenderFormatPill(ui, $"{prefix}_tcg", "TCG", EgoColor.FromHex("#22C55E"), EgoColor.FromHex("#6EE7B7"));
			if (isSc)
				RenderFormatPill(ui, $"{prefix}_sc", ViewText.Get("ui.components.cyber_card_lightbox.format_and_genesys_badges"), EgoColor.FromHex("#F43F5E"), EgoColor.FromHex("#FDE047"));
			if (isDiy && !isOcg && !isTcg)
				RenderFormatPill(ui, $"{prefix}_diy", ViewText.Get("ui.components.cyber_card_lightbox.format_and_genesys_badges.2"), EgoColor.FromHex("#38BDF8"), EgoColor.FromHex("#BAE6FD"));
			if (genesysPoints > 0)
				RenderFormatPill(ui, $"{prefix}_gen", $"G:{genesysPoints}", EgoColor.FromHex("#C084FC"), EgoColor.FromHex("#FDE68A"));
		}
	}

	private static void RenderFormatPill(EgoUi ui, string id, string text, EgoColor border, EgoColor textCol)
	{
		float w = MathF.Max(46f, text.Length * 11f + 16f);
		using (ui.Row(id).Size(w, 25f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(MainLobbyViews.Navy).Border(1.7f, border).Radius(5f))
		{
			ui.Label($"{id}_t", text).Bold().Monospace().FontSize(12.2f).Color(textCol);
		}
	}
}
