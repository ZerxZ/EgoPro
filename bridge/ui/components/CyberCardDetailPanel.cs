using EgoGui.Core;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// EgoPro 全局统一怪兽 / 卡片详情面板组件（复用于决斗左侧检视器、高清放大灯箱与卡组编辑器左栏）：
/// 对齐参考图 1/2/3/5：
/// - 顶部按真实卡种渐变的卡名栏 + 右侧圆形属性徽章（光/暗/炎/水/风/地/神/魔/陷）
/// - 左卡图（点击直接高清放大）+ 右大字号图标化数值栈（★等级/☆阶级/LINK + ◈超量素材数 + ⚔ATK + 🛡DEF + 四性别/位置徽标）
/// - 效果无效红条 / 指示物金条 / 可点击超量素材列表
/// - 金属质感【种族/类别/效果】分隔栏 + 可点击 @系列 标签 + 可滚动清晰卡文区（自动按 ①②③ 段落排版）
/// </summary>
public static class CyberCardDetailPanel
{
	public readonly record struct OverlayChip(string Name, int Index);

	public sealed class Model
	{
		public int CardCode;
		public string Title = "";
		public int CardType;
		public int Attribute;
		public int Race;
		public int Level;
		public int BaseLevel;
		public int LinkMarker;
		public int LScale;
		public int RScale;
		public bool HasStats;
		public string AtkDisplay = "";
		public int AtkTrend; // +1 green, -1 red, 0 white
		public string DefDisplay = "";
		public int DefTrend;
		public int OverlayCount;
		public string GenderLabel = "";
		public string LocationBadge = "";
		public bool IsFaceDownOnField;
		public bool IsDisabled;
		public string TreatedAsName = "";
		public string CountersSummary = "";
		public string MetaFallback = "";
		public string Description = "";
		public ulong ArtTexId;
		public float ArtAspect = 0.69f;
		public byte FoilRarity;

		// Optional Deck-Editor specific metadata
		public bool ShowDeckCopyBadge;
		public int CopiesInDeck;
		public int LimitCopies = 3;
		public string FooterNote = "";
		public IReadOnlyList<string>? ArchetypeTags;
		public IReadOnlyList<OverlayChip>? OverlayChips;
	}

	public readonly record struct Interaction(
		bool ArtClicked,
		int ClickedOverlayIndex,
		string? ClickedArchetype);

	public static Interaction Render(
		EgoUi ui,
		string id,
		Model m,
		float width,
		float availHeight,
		bool compactArt = false,
		bool hideHeader = false,
		Action? renderHeaderRight = null,
		Action<string>? renderSubHeader = null,
		Action? renderStatsBottom = null,
		EgoGuiCanvasHost? hostForWheelScroll = null,
		EgoClampedScrollState? externalDescScroll = null,
		bool acceptGlobalWheel = false,
		bool allowScroll = true)
	{
		bool artClicked = false;
		int clickedOverlay = -1;
		string? clickedArchetype = null;

		bool isMonster = (m.CardType & (int)CardType.Monster) != 0;
		bool isXyz = (m.CardType & (int)CardType.Xyz) != 0;
		bool isLink = (m.CardType & (int)CardType.Link) != 0;
		bool isPendulum = (m.CardType & (int)CardType.Pendulum) != 0;

		(EgoColor hdrStart, EgoColor hdrEnd, EgoColor hdrBorder) = CyberTokens.ResolveCardHeaderGradient(m.CardType);
		EgoColor frameBg = CyberTokens.ResolveCardFrameBg(m.CardType);
		EgoColor frameBorder = CyberTokens.ResolveCardFrameBorder(m.CardType);

		// 1. Card-Type Gradient Nameplate + Circular Attribute Badge
		if (!hideHeader)
		{
			using (ui.Row($"{id}_hdr").Width(width).Height(40f).Shrink(0f).Pad(4f, 10f).Gap(6f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(hdrStart).Grad(ui, hdrEnd, 0f)
				.Border(1.3f, hdrBorder).Radius(4f))
			{
				string cleanTitle = TruncateTitle(m.Title, width < 310f ? 12 : (renderHeaderRight is not null ? 13 : 16));
				ui.Label($"{id}_title", cleanTitle).Grow(1f).Bold().FontSize(15.5f).Color(EgoColor.White);

				if (m.IsFaceDownOnField)
				{
					using (ui.Row($"{id}_fd").Height(20f).Pad(0f, 6f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(44, 24, 68, 240)).Border(1f, CyberTokens.Violet).Radius(4f))
					{
						ui.Label($"{id}_fdt", ViewText.Get("ui.components.cyber_card_detail_panel.render")).Bold().FontSize(10.5f).Color(CyberTokens.Violet);
					}
				}

				if (m.CardType != 0)
					CyberPrimitives.AttributeBadge(ui, $"{id}_attr", m.CardType, m.Attribute, 26f);

				renderHeaderRight?.Invoke();
			}
		}

		renderSubHeader?.Invoke(id);

		// 2. Left Clickable Art + Right Iconized Master-Duel Stat Stack
		bool isSq = m.ArtAspect >= 0.85f;
		bool ultraShort = availHeight > 1f && availHeight < 330f;
		float artW = ultraShort
			? (isSq ? 66f : 56f)
			: (compactArt
				? (isSq ? 102f : 98f)
				: (isSq ? Math.Clamp(width * 0.40f, 106f, 128f) : Math.Clamp(width * 0.39f, 104f, 134f)));
		float artH = isSq ? artW : MathF.Floor(artW * 1.44f);
		// 2D 常驻栏上方已显示卡面。无攻防的牌只保留实际需要的说明高度。
		if (m.ArtTexId == 0 && !isMonster && renderStatsBottom is null)
			artH = ui.MeasureText("M", 15f, bold: true).Y * 2f + (string.IsNullOrEmpty(m.LocationBadge) ? 10f : 34f);
		float statsW = MathF.Max(110f, width - (m.ArtTexId != 0UL ? (artW + 14f) : 0f));

		using (ui.Row($"{id}_split").Width(width).Height(artH + 6f).Shrink(0f).Gap(10f).Align(EgoAlign.Start))
		{
			if (m.ArtTexId != 0UL)
			{
				using (var artBox = ui.Div($"{id}_art_clk").Size(artW + 4f, artH + 4f).Pad(2f).Shrink(0f).Interactive()
					.Bg(frameBg).Border(1.5f, frameBorder).Radius(4f))
				{
					bool hov = artBox.Result().Hovered;
					if (hov)
					{
						ref EgoNodeStyle st = ref ui.Arena.Get(artBox.NodeIndex).Style;
						st.BorderColor = CyberTokens.LimeBright;
						st.BorderWidth = 2.2f;
						st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, CyberTokens.LimeGlow);
					}

					ui.Image($"{id}_art", m.ArtTexId).Size(artW, artH).Foil(m.FoilRarity, frameBorder, isSq);

					if (m.FoilRarity > 0)
					{
						(string rLbl, EgoColor rRim, EgoColor rTop, _, _) = CyberPrimitives.ResolveRarityStyle(m.FoilRarity);
						using (ui.Row($"{id}_rar").Position(EgoPosition.Absolute).Inset(4f, artW - 26f).Size(24f, 17f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(rTop.WithAlpha(0.92f)).Border(1.1f, rRim).Radius(3f))
						{
							ui.Label($"{id}_rart", rLbl).Bold().FontSize(9.8f).Color(EgoColor.White).NoWrap();
						}
					}

					// Optional Banlist Limit Badge (top-left on art when LimitCopies < 3 in Deck Editor)
					if (m.ShowDeckCopyBadge && m.LimitCopies is >= 0 and < 3)
					{
						EgoColor limBg = m.LimitCopies == 0 ? EgoColor.FromHex("#C82632") : (m.LimitCopies == 1 ? EgoColor.FromHex("#D64028") : EgoColor.FromHex("#CC8C18"));
						using (ui.Row($"{id}_lim").Position(EgoPosition.Absolute).Inset(4f, 4f).Size(22f, 22f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(limBg).Border(1.5f, EgoColor.White).Radius(11f))
						{
							if (m.LimitCopies == 0)
								CyberIcons.Render(ui, $"{id}_lim_x", CyberIcon.X, 13f, EgoColor.White);
							else
								ui.Label($"{id}_lim_t", m.LimitCopies.ToString()).Bold().FontSize(12f).Color(EgoColor.White);
						}
					}

					// Optional Deck Copy Count Square (Deck Editor) OR Subtle Zoom Hint Pill on Hover (Duel)
					if (m.ShowDeckCopyBadge)
					{
						using (ui.Row($"{id}_cnt").Position(EgoPosition.Absolute).Inset(artH - 20f, artW - 22f).Size(22f, 20f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(CyberTokens.BgBlackBtn)
							.Border(1.2f, m.CopiesInDeck > 0 ? CyberTokens.LimeBright : CyberTokens.SilverBorder).Radius(3f))
						{
							ui.Label($"{id}_cnt_t", m.CopiesInDeck.ToString()).Bold().FontSize(12.5f)
								.Color(m.CopiesInDeck > 0 ? CyberTokens.LimeBright : CyberTokens.TextMuted);
						}
					}
					else if (hov)
					{
						using (ui.Row($"{id}_zh").Position(EgoPosition.Absolute).Inset(artH - 20f, 4f).Size(artW - 4f, 18f)
							.Gap(4f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(EgoColor.FromRgba(6, 12, 22, 215)).Radius(3f))
						{
							CyberIcons.Render(ui, $"{id}_zhi", CyberIcon.ZoomIn, 12f, CyberTokens.LimeBright);
							ui.Label($"{id}_zht", ViewText.Get("ui.components.cyber_card_detail_panel.render.2")).Bold().FontSize(10.5f).Color(CyberTokens.LimeBright);
						}
					}

					if (artBox.Clicked())
						artClicked = true;
				}
			}

			// Right Column: Crisp Iconized Stats matching Master Duel Reference Images 1, 2, 3, 5!
			using (ui.Column($"{id}_stats").Size(statsW, artH + 4f).Justify(EgoJustify.SpaceBetween).Gap(4f))
			{
				using (ui.Column($"{id}_st_top").Width(statsW).Gap(5f))
				{
					if (isMonster)
					{
						// Row 1: Level / Rank / Link Orb + Large Value + 4-Gender Micro Tag
						int lv = m.Level & 0xFF;
						int baseLv = m.BaseLevel & 0xFF;
						CyberIcon lvIcon = isLink ? CyberIcon.Link2 : (isXyz ? CyberIcon.Sparkles : CyberIcon.Star);
						EgoColor lvBg = isLink
							? EgoColor.FromHex("#1458A8")
							: (isXyz ? EgoColor.FromHex("#181C26") : EgoColor.FromHex("#C68A12"));
						EgoColor lvRim = isLink ? CyberTokens.CyanBright : CyberTokens.Gold;
						string lvPrefix = (baseLv > 0 && lv != baseLv) ? (lv > baseLv ? "▲" : "▼") : "";
						string lvText = (baseLv > 0 && lv > 0 && lv != baseLv)
							? (isLink ? $"LINK-{lv}" : ViewText.Format("ui.components.cyber_card_detail_panel.render.lv_text", ("lv_prefix", lvPrefix), ("lv", lv), ("base_lv", baseLv)))
							: (isLink ? $"LINK-{lv}" : lv.ToString());
						EgoColor lvNumCol = (baseLv > 0 && lv != baseLv)
							? ResolveTrendColor(lv > baseLv ? 1 : -1)
							: CyberTokens.TextPrimary;

						using (ui.Row($"{id}_lv_r").Width(statsW).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(4f))
						{
							using (ui.Row($"{id}_lv_l").Gap(6f).Align(EgoAlign.Center))
							{
								RenderStatIconOrb(ui, $"{id}_lv_i", lvIcon, lvBg, lvRim, ultraShort ? 19f : 23f);
								ui.Label($"{id}_lv_n", lvText).Bold().FontSize(ultraShort ? 14.5f : 17.5f).Color(lvNumCol).NoWrap();
							}

							if (!string.IsNullOrWhiteSpace(m.GenderLabel))
							{
								using (ui.Row($"{id}_gen").Height(20f).Pad(0f, 6f).Align(EgoAlign.Center)
									.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
								{
									ui.Label($"{id}_gt", m.GenderLabel).FontSize(10.8f).Color(CyberTokens.TextMuted).NoWrap();
								}
							}
						}

						// Row 2 (Xyz Only): Overlay Materials Count Orb (Exact Images 2, 3, 5!)
						if (m.OverlayCount > 0)
						{
							using (ui.Row($"{id}_ov_r").Gap(6f).Align(EgoAlign.Center))
							{
								RenderStatIconOrb(ui, $"{id}_ov_i", CyberIcon.Layers, EgoColor.FromHex("#2A2210"), CyberTokens.Gold, ultraShort ? 19f : 23f, CyberTokens.Gold);
								ui.Label($"{id}_ov_n", m.OverlayCount.ToString()).Bold().FontSize(ultraShort ? 14.5f : 17f).Color(CyberTokens.Gold.EnsureReadableOn(CyberTokens.BgSteelTop, 4.5f));
								ui.Label($"{id}_ov_s", ViewText.Get("ui.components.cyber_card_detail_panel.render.3")).FontSize(11.5f).Color(CyberTokens.TextMuted);
							}
						}

						// Row 3: ATK Icon Orb + Large Bold Value (+ colorblind-safe ▲/▼ trend prefix)
						if (!string.IsNullOrWhiteSpace(m.AtkDisplay))
						{
							string atkDisp = m.AtkTrend > 0 ? $"▲{m.AtkDisplay}" : (m.AtkTrend < 0 ? $"▼{m.AtkDisplay}" : m.AtkDisplay);
							using (ui.Row($"{id}_atk_r").Gap(6f).Align(EgoAlign.Center))
							{
								RenderStatIconOrb(ui, $"{id}_atk_i", CyberIcon.Swords, EgoColor.FromRgba(34, 44, 62, 240), CyberTokens.SilverBorder, ultraShort ? 19f : 23f);
								ui.Label($"{id}_atk_v", atkDisp).Bold().FontSize(ultraShort ? 14.5f : 17.5f).Color(ResolveTrendColor(m.AtkTrend)).NoWrap();
							}
						}

						// Row 4: DEF Icon Orb (or Link Arrows for Link Monsters)
						if (isLink)
						{
							string arrows = CyberTokens.FormatLinkArrowsCompact(m.LinkMarker);
							if (!string.IsNullOrEmpty(arrows))
							{
								using (ui.Row($"{id}_lnk_r").Gap(6f).Align(EgoAlign.Center))
								{
									RenderStatIconOrb(ui, $"{id}_lnk_i", CyberIcon.Link2, EgoColor.FromHex("#123C6E"), CyberTokens.CyanBright, ultraShort ? 19f : 23f, CyberTokens.CyanBright);
									ui.Label($"{id}_lnk_v", arrows).Bold().FontSize(14f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgSteelTop, 4.5f));
								}
							}
						}
						else if (!string.IsNullOrWhiteSpace(m.DefDisplay))
						{
							string defDisp = m.DefTrend > 0 ? $"▲{m.DefDisplay}" : (m.DefTrend < 0 ? $"▼{m.DefDisplay}" : m.DefDisplay);
							using (ui.Row($"{id}_def_r").Gap(6f).Align(EgoAlign.Center))
							{
								RenderStatIconOrb(ui, $"{id}_def_i", CyberIcon.Shield, EgoColor.FromRgba(34, 44, 62, 240), CyberTokens.SilverBorder, ultraShort ? 19f : 23f);
								ui.Label($"{id}_def_v", defDisp).Bold().FontSize(ultraShort ? 14.5f : 17.5f).Color(ResolveTrendColor(m.DefTrend)).NoWrap();
							}
						}

						if (isPendulum)
						{
							ui.Label($"{id}_psc", ViewText.Format("ui.components.cyber_card_detail_panel.render.4", ("lscale", m.LScale), ("rscale", m.RScale))).Bold().FontSize(12f).Color(CyberTokens.CyanBright);
						}
					}
					else
					{
						string bracket = CyberTokens.FormatRaceBracket(m.CardType, m.Race);
						if (!string.IsNullOrEmpty(bracket))
							ui.Label($"{id}_st_t", bracket.Trim('【', '】')).Bold().FontSize(15f).Color(hdrBorder.EnsureReadableOn(CyberTokens.BgSteelTop, 4.5f));
						string subKind = (m.CardType & (int)CardType.Spell) != 0
							? ViewText.Get("duel.card.spell")
							: ((m.CardType & (int)CardType.Trap) != 0 ? ViewText.Get("duel.card.trap") : "");
						if (!string.IsNullOrEmpty(subKind) && subKind != bracket.Trim('【', '】'))
							ui.Label($"{id}_st_s", subKind).Bold().FontSize(11f).Color(CyberTokens.TextMuted);
					}
				}

				// Bottom compact location badge or deck-copy note
				using (ui.Column($"{id}_st_bot").Width(statsW).Gap(3f))
				{
					if (!string.IsNullOrWhiteSpace(m.LocationBadge))
					{
						EgoColor locBg = CyberTokens.IsLight ? CyberTokens.BgBlackBtn : EgoColor.FromRgba(16, 36, 56, 230);
						using (ui.Row($"{id}_loc_b").Height(21f).Pad(0f, 8f).Align(EgoAlign.Center)
							.Bg(locBg).Border(1f, CyberTokens.CyanHairline).Radius(4f))
						{
							ui.Label($"{id}_loc_t", m.LocationBadge).Bold().FontSize(11f).Color(CyberTokens.CyanBright.EnsureReadableOn(locBg, 4.5f)).NoWrap();
						}
					}
					if (!string.IsNullOrWhiteSpace(m.FooterNote))
					{
						ui.Label($"{id}_fn", m.FooterNote).FontSize(11.2f).Color(CyberTokens.TextMuted);
					}
					renderStatsBottom?.Invoke();
				}
			}
		}

		// 3. Tactical Status Alerts (Treated-As Card Name / Negated / Counters / Interactive Xyz Material Chips)
		if (!string.IsNullOrWhiteSpace(m.TreatedAsName))
		{
			EgoColor aliasBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(14, 42, 66, 236);
			using (ui.Row($"{id}_alias").Width(width).Pad(5f, 10f).Shrink(0f)
				.Bg(aliasBg).Border(1.2f, CyberTokens.CyanBright).Radius(4f))
			{
				ui.Label($"{id}_alias_t", ViewText.Format("ui.components.cyber_card_detail_panel.render.5", ("treated_as_name", m.TreatedAsName))).Bold().Width(width - 22f).FontSize(12f).Color(CyberTokens.CyanBright.EnsureReadableOn(aliasBg, 4.5f));
			}
		}

		if (m.IsDisabled)
		{
			using (ui.Row($"{id}_dis").Width(width).Pad(5f, 10f).Shrink(0f)
				.Bg(CyberTokens.DangerBg).Border(1.2f, CyberTokens.Danger).Radius(4f))
			{
				ui.Label($"{id}_dis_t", ViewText.Get("ui.components.cyber_card_detail_panel.render.6")).Bold().FontSize(12f).Color(CyberTokens.IsLight ? CyberTokens.Danger.EnsureReadableOn(CyberTokens.DangerBg, 4.5f) : EgoColor.FromHex("#FFE0E2"));
			}
		}

		if (!string.IsNullOrWhiteSpace(m.CountersSummary))
		{
			EgoColor cntBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(56, 44, 12, 232);
			using (ui.Row($"{id}_cnt_b").Width(width).Pad(5f, 10f).Shrink(0f)
				.Bg(cntBg).Border(1.1f, CyberTokens.Gold).Radius(4f))
			{
				ui.Label($"{id}_cnt_t", $"◈ {m.CountersSummary}").Bold().Width(width - 22f).FontSize(11.8f).Color(CyberTokens.Gold.EnsureReadableOn(cntBg, 4.5f));
			}
		}

		if (m.OverlayChips is { Count: > 0 })
		{
			EgoColor ovBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(18, 16, 34, 232);
			using (ui.Column($"{id}_ov_box").Width(width).Shrink(0f).Pad(6f, 8f).Gap(4f)
				.Bg(ovBg).Border(1.2f, CyberTokens.Gold).Radius(4f))
			{
				ui.Label($"{id}_ov_h", ViewText.Format("ui.components.cyber_card_detail_panel.render.7", ("count", m.OverlayChips.Count))).Bold().FontSize(11.5f).Color(CyberTokens.Gold.EnsureReadableOn(ovBg, 4.5f));
				using (ui.Row($"{id}_ov_row").Wrap().Gap(4f))
				{
					for (int i = 0; i < m.OverlayChips.Count; i++)
					{
						OverlayChip chip = m.OverlayChips[i];
						using (ui.Key(i))
						{
							string nm = chip.Name.Length > 7 ? chip.Name[..7] + "…" : chip.Name;
							if (ui.Button("ov_ch", nm).FontSize(11f).Pad(3f)
								.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.Gold).Color(CyberTokens.TextPrimary).Radius(4f).Clicked())
								clickedOverlay = chip.Index;
						}
					}
				}
			}
		}

		// 4. Metallic Card-Type Colored 【Race / Subtype / Effect】 Divider Strip (Exact Images 1, 2, 3, 5!)
		string raceBracket = CyberTokens.FormatRaceBracket(m.CardType, m.Race);
		if (string.IsNullOrEmpty(raceBracket))
			raceBracket = m.MetaFallback;

		if (!string.IsNullOrWhiteSpace(raceBracket) || (m.ArchetypeTags is { Count: > 0 }))
		{
			EgoColor raceGradEnd = CyberTokens.IsLight ? hdrEnd : EgoColor.FromRgba(12, 18, 28, 240);
			using (ui.Column($"{id}_race_bar").Width(width).Shrink(0f).Pad(ultraShort ? 4f : 6f, 10f).Gap(4f)
				.Bg(hdrStart).Grad(ui, raceGradEnd, 0f)
				.Border(1f, EgoColor.FromRgba(hdrBorder.R, hdrBorder.G, hdrBorder.B, 155)).Radius(3f))
			{
				if (!string.IsNullOrWhiteSpace(raceBracket))
					ui.Label($"{id}_rb_t", raceBracket).Bold().Width(width - 20f).FontSize(ultraShort ? 12.0f : 13.2f).Color(EgoColor.White);

				if (m.ArchetypeTags is { Count: > 0 })
				{
					using (ui.Row($"{id}_arch").Width(width - 20f).Wrap().Gap(5f))
					{
						for (int i = 0; i < m.ArchetypeTags.Count; i++)
						{
							string tag = m.ArchetypeTags[i];
							using (ui.Key(i))
							{
								if (ui.Button("ar_b", $"@{tag}").Height(22f).Pad(2f).FontSize(10.8f)
									.Bg(CyberTokens.BgBlackBtn).Border(1f, CyberTokens.CyanHairline)
									.Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgBlackBtn, 4.5f)).Radius(4f).Clicked())
									clickedArchetype = tag;
							}
						}
					}
				}
			}
		}

		// 5. 可滚动的卡片效果说明
		float descW = width - 22f;
		string formattedDesc = FormatEffectParagraphs(m.Description);
		EgoColor descWellBg = CyberTokens.IsLight
			? CyberTokens.BgInputDark
			: EgoColor.FromRgba(6, 11, 20, 228);
		if (externalDescScroll is not null)
		{
			float setsExtraH = m.ArchetypeTags is { Count: > 0 } ? 28f : 0f;
			float hdrUsedH = hideHeader ? 0f : 44f;
			float usedH = hdrUsedH + (artH + 10f) + (36f + setsExtraH) + 20f;
			float scrollH = MathF.Max(84f, availHeight - usedH);

			using (ui.Column($"{id}_desc_box").Width(width).Height(scrollH).Shrink(0f).Pad(8f, 10f)
				.Bg(descWellBg)
				.Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
			{
				if (hostForWheelScroll is not null)
				{
					EgoClampedScroll.Render(ui, hostForWheelScroll, $"{id}_desc_scr", externalDescScroll, width - 20f, scrollH - 16f, (u, cw) =>
					{
						u.Label($"{id}_desc", formattedDesc).Width(cw).FontSize(13.8f).Color(CyberTokens.TextPrimary);
					}, allowScroll: allowScroll, acceptUnconsumedGlobalWheel: acceptGlobalWheel);
				}
				else
				{
					using (ui.Scroll($"{id}_desc_scr2").Size(width - 20f, scrollH - 16f))
					{
						ui.Label($"{id}_desc2", formattedDesc).Width(width - 24f).FontSize(13.8f).Color(CyberTokens.TextPrimary);
					}
				}
			}
		}
		else
		{
			using (ui.Scroll($"{id}_desc_scr").Grow(1f).Pad(8f, 10f)
				.Bg(descWellBg)
				.Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
			{
				ui.Label($"{id}_desc", formattedDesc).Width(descW).FontSize(ultraShort ? 12.4f : 13.5f).Color(CyberTokens.TextPrimary);
			}
		}

		return new Interaction(artClicked, clickedOverlay, clickedArchetype);
	}

	private static void RenderStatIconOrb(EgoUi ui, string id, CyberIcon icon, EgoColor bg, EgoColor rim, float size, EgoColor? iconTint = null)
	{
		using (ui.Row(id).Size(size, size).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bg).Border(1.3f, rim).Radius(size * 0.5f))
		{
			CyberIcons.Render(ui, $"{id}_g", icon, size * 0.60f, iconTint ?? EgoColor.White);
		}
	}

	private static EgoColor ResolveTrendColor(int trend)
	{
		EgoColor raw = trend > 0
			? (CyberTokens.IsLight ? EgoColor.FromHex("#117A42") : EgoColor.FromHex("#6BFF8E"))
			: (trend < 0
				? (CyberTokens.IsLight ? EgoColor.FromHex("#B8202E") : EgoColor.FromHex("#FF5C5C"))
				: CyberTokens.TextPrimary);
		return raw.EnsureReadableOn(CyberTokens.BgSteelTop, 4.5f);
	}

	private static string FormatEffectParagraphs(string raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return ViewText.Get("ui.components.cyber_card_detail_panel.effect_paragraphs");
		return raw.Replace("\r\n", "\n").Trim();
	}

	private static string TruncateTitle(string s, int maxLen) =>
		string.IsNullOrEmpty(s) ? "" : (s.Length <= maxLen ? s : s[..Math.Max(1, maxLen - 1)] + "…");
}
