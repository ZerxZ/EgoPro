using EgoGui.Core;
using EgoPro.Backend;
using YGOProSharp.Core.Cards;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// P1 双模式卡组试手与深度构筑分析弹窗：
/// - Tab 0：轻量 5+1 起手模拟器 + 可实操单人展开试手（内嵌 OCG 零干扰木桩对手，支持不洗牌/先后攻/起手张数，一键返回保留编辑态）；
/// - Tab 1：精确超几何起手概率计算器（支持自定义勾选「初动点/手坑」组合实时算先手5张/后手6张 P(≥1)/P(≥2)/P(=0)）+ 等级分布曲线 + 系列/职能画像。
/// </summary>
public static class DeckTestHandModal
{
	private static readonly EgoColor Backdrop = EgoColor.FromRgba(4, 8, 16, 184);
	private static readonly EgoColor ModalBg = EgoColor.FromRgba(12, 18, 32, 250);
	private static readonly EgoColor PanelBg = EgoColor.FromRgba(18, 28, 46, 240);
	private static readonly EgoColor CardBg = EgoColor.FromRgba(24, 36, 56, 244);
	private static readonly EgoColor BtnBg = EgoColor.FromHex("#243652");
	private static readonly EgoColor BtnActiveBg = EgoColor.FromHex("#1A5D75");
	private static readonly EgoColor BtnBorder = EgoColor.FromHex("#5C84B8");
	private static readonly EgoColor BorderCyan = EgoColor.FromHex("#54C4EE");
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#E9C46A");
	private static readonly EgoColor BorderMint = EgoColor.FromHex("#6FF2C6");
	private static readonly EgoColor BorderDanger = EgoColor.FromHex("#E76F51");
	private static readonly EgoColor TextMuted = EgoColor.FromHex("#C2D6F2");

	public static void Render(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float modalW = Math.Clamp(vpW - 44f, 360f, 1080f);
		float modalH = Math.Clamp(vpH - 44f, 400f, 760f);
		float x = (vpW - modalW) * 0.5f;
		float y = (vpH - modalH) * 0.5f;

		using (ui.Div("th_backdrop").Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).Bg(Backdrop).ZIndex(76).CapturePointer())
		{
			if (host.LeftPressedThisFrame && !new EgoRect(x, y, modalW, modalH).Contains(host.PointerPosCanvas))
				s.TestHandModalOpen = false;
		}

		using (ui.Column("th_modal")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(modalW, modalH).Pad(14f).Gap(10f).ZIndex(78)
			.Bg(ModalBg).Border(2f, BorderCyan).Radius(12f).Shadow(0f, 12f, 28f).CapturePointer())
		{
			float innerW = modalW - 28f;

			// Header + 2-Tab switcher
			using (ui.Row("th_hdr").Width(innerW).Height(42f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(8f))
			{
				ui.Label("th_ttl", $"✦ 试手与构筑分析 · {Truncate(s.Session?.DeckName ?? "当前卡组", 16)}").Bold().FontSize(16.5f).Color(BorderGold);

				using (ui.Row("th_tabs").Gap(8f).Align(EgoAlign.Center))
				{
					if (ui.Button("th_t0", "起手试手 & 单人展开").Height(34f).Pad(8f).Bold().FontSize(13.5f)
						.Bg(s.TestHandTab == 0 ? BtnActiveBg : BtnBg)
						.Border(1.4f, s.TestHandTab == 0 ? BorderMint : BtnBorder)
						.Color(s.TestHandTab == 0 ? BorderMint : EgoColor.White).Radius(6f).Clicked())
						s.TestHandTab = 0;

					if (ui.Button("th_t1", "超几何概率 & 曲线").Height(34f).Pad(8f).Bold().FontSize(13.5f)
						.Bg(s.TestHandTab == 1 ? BtnActiveBg : BtnBg)
						.Border(1.4f, s.TestHandTab == 1 ? BorderGold : BtnBorder)
						.Color(s.TestHandTab == 1 ? BorderGold : EgoColor.White).Radius(6f).Clicked())
						s.TestHandTab = 1;

					if (ui.Button("th_close", "关闭").Height(34f).Pad(8f).Bold().FontSize(13.5f)
						.Bg(BtnBg).Border(1.3f, BtnBorder).Color(EgoColor.White).Radius(6f).Clicked())
						s.TestHandModalOpen = false;
				}
			}

			float bodyH = MathF.Max(220f, modalH - 80f);
			if (s.TestHandTab == 0)
				RenderHandTestAndSolitaireTab(ui, s, cb, innerW, bodyH);
			else
				RenderAnalyticsAndProbabilityTab(ui, host, s, cb, innerW, bodyH);
		}
	}

	private static void RenderHandTestAndSolitaireTab(EgoUi ui, DeckEditorState s, DeckEditorViews.Callbacks cb, float width, float height)
	{
		int mainTotal = s.Session?.Main.Count ?? 0;
		int extraTotal = s.Session?.Extra.Count ?? 0;

		using (ui.Column("th_tab0").Size(width, height).Gap(12f))
		{
			// Section A: Lightweight 5+1 Opening Hand Simulator
			float simH = MathF.Max(220f, height - 210f);
			using (ui.Column("th_sim_box").Size(width, simH).Shrink(0f).Pad(12f).Gap(10f)
				.Bg(PanelBg).Border(1.4f, EgoColor.FromRgba(84, 152, 210, 200)).Radius(10f))
			{
				float innerW = width - 24f;
				int shown = Math.Clamp(s.TestHandDrawnCount, 0, s.TestHandOrder.Length);

				using (ui.Row("th_sim_hdr").Width(innerW).Height(36f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("th_sim_ttl", $"轻量模拟起手（已抽 {shown} / 主卡组 {mainTotal} 张）").Bold().FontSize(15f).Color(BorderCyan);
					using (ui.Row("th_sim_btns").Gap(8f).Align(EgoAlign.Center))
					{
						if (ui.Button("th_reshuf", "↻ 洗牌重抽 5 张").Height(34f).Pad(8f).Bold().FontSize(13.5f)
							.Bg(BtnActiveBg).Border(1.4f, BorderMint).Color(BorderMint).Radius(6f).Clicked())
							cb.RedrawTestHand();

						bool canDrawMore = shown < s.TestHandOrder.Length && shown < 10;
						if (ui.Button("th_draw1", "+1 抽牌").Height(34f).Pad(8f).Bold().FontSize(13.5f)
							.Bg(canDrawMore ? BtnBg : ModalBg)
							.Border(1.3f, canDrawMore ? BorderGold : BtnBorder)
							.Color(canDrawMore ? BorderGold : TextMuted).Radius(6f).Clicked() && canDrawMore)
						{
							s.TestHandDrawnCount = Math.Min(s.TestHandOrder.Length, shown + 1);
						}

						if (shown > 5)
						{
							if (ui.Button("th_rst5", "回 5 张").Height(34f).Pad(8f).FontSize(13f)
								.Bg(BtnBg).Border(1.1f, BtnBorder).Color(TextMuted).Radius(6f).Clicked())
								s.TestHandDrawnCount = Math.Min(5, s.TestHandOrder.Length);
						}
					}
				}

				if (mainTotal == 0 || shown == 0)
				{
					using (ui.Column("th_empty").Size(innerW, MathF.Max(120f, simH - 72f)).Justify(EgoJustify.Center).Align(EgoAlign.Center))
						ui.Label("th_et", "当前主卡组为空，请先加入卡片后再试手。").FontSize(14.5f).Color(TextMuted);
				}
				else
				{
					float cardGap = 10f;
					int maxPerRow = shown <= 5 ? 5 : Math.Min(shown, 7);
					float cardW = Math.Clamp((innerW - cardGap * (maxPerRow - 1)) / maxPerRow, 74f, 134f);
					float cardH = MathF.Floor(cardW * 1.44f);

					using (ui.Row("th_cards_row").Width(innerW).Grow(1f).Wrap().Gap(cardGap).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					{
						for (int i = 0; i < shown; i++)
						{
							int code = s.TestHandOrder[i];
							NamedCard? card = cb.LookupCard(code);
							int ct = card?.Type ?? 0;
							ulong tex = cb.RequestArtTexture(code, card?.Alias ?? 0, ct, card?.Attribute ?? 0, true);
							int lim = s.Session?.GetCardLimit(code) ?? 3;
							string tag = i >= 5 ? $"+{i - 4}" : null!;

							using (ui.Key(i))
							using (var tile = ui.Column("th_c").Size(cardW, cardH + 24f).Shrink(0f).Gap(3f).Interactive())
							{
								if (tile.Result().Hovered)
									s.InspectCard(code, pushHistory: false);

								DeckEditorViews.RenderArtCardBox(
									ui, "th_cart", cardW, cardH, tex,
									DuelHudPrompts.GetCardFrameBg(ct),
									i >= 5 ? BorderGold : DuelHudPrompts.GetCardFrameBorder(ct),
									lim, -1, -1,
									borderW: i >= 5 ? 2f : 1.5f,
									overlayCard: card,
									cardInfoMode: s.CardInfoMode,
									topRightTag: i >= 5 ? tag : null);
								ui.Label("th_cnm", Truncate(card?.Name ?? $"#{code}", 9)).Width(cardW).Height(20f).Shrink(0f).Bold().FontSize(12.5f)
									.Color(i >= 5 ? BorderGold : EgoColor.White);
							}
						}
					}
				}
			}

			// Section B: Mode B — Playable Solitaire Hand Test (In-Memory OCG Server + Passive Zero-Disruption Dummy)
			using (ui.Column("th_sol_box").Width(width).Grow(1f).Pad(14f).Gap(10f)
				.Bg(EgoColor.FromRgba(16, 36, 48, 240)).Border(1.6f, BorderMint).Radius(10f))
			{
				float innerW = width - 28f;
				ui.Label("th_sol_ttl", "✦ 模式 B：可实操单人展开试手（内嵌 OCG 规则引擎 · 零干扰木桩对手）")
					.Bold().FontSize(15f).Color(BorderMint);
				ui.Label("th_sol_desc", $"直接用当前编辑中的卡组（主 {mainTotal} / 额 {extraTotal}，含未保存修改）进入真实 3D/2D 决斗场练习展开；对手自动跳过猜拳、连锁与回合，随时点左上角「← 返回卡组编辑」无缝回到当前编辑状态。")
					.Width(innerW).FontSize(13f).Color(TextMuted);

				// Solitaire options bar
				using (ui.Row("th_sol_opts").Width(innerW).Wrap().Gap(10f).Align(EgoAlign.Center))
				{
					ui.Label("tso_l1", "洗牌:").Bold().FontSize(13f).Color(BorderGold);
					if (RenderToggleChip(ui, "tso_shuf0", "随机洗牌", !s.SolitaireNoShuffle, BorderCyan))
						s.SolitaireNoShuffle = false;
					if (RenderToggleChip(ui, "tso_shuf1", "不洗牌(按主卡组序)", s.SolitaireNoShuffle, BorderGold))
						s.SolitaireNoShuffle = true;

					ui.Label("tso_l2", "先后攻:").Bold().FontSize(13f).Color(BorderGold);
					if (RenderToggleChip(ui, "tso_go1", "先攻 (T1)", s.SolitaireGoFirst, BorderMint))
						s.SolitaireGoFirst = true;
					if (RenderToggleChip(ui, "tso_go2", "后攻 (T2+战阶)", !s.SolitaireGoFirst, BorderCyan))
						s.SolitaireGoFirst = false;

					ui.Label("tso_l3", "起手:").Bold().FontSize(13f).Color(BorderGold);
					foreach (int hcnt in new[] { 5, 6, 7 })
					{
						if (RenderToggleChip(ui, $"tso_h{hcnt}", $"{hcnt}张", s.SolitaireStartHand == hcnt, BorderMint))
							s.SolitaireStartHand = hcnt;
					}
				}

				using (ui.Row("th_sol_go_row").Width(innerW).Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(10f))
				{
					bool canLaunch = mainTotal >= 5;
					if (!canLaunch)
						ui.Label("th_sol_warn", "主卡组至少需 5 张卡才可启动实操试手").FontSize(12.5f).Color(BorderDanger);

					if (ui.Button("th_sol_launch", "✦ 启动可实操单人展开试手").Height(40f).Pad(12f).Bold().FontSize(14.5f)
						.Bg(canLaunch ? EgoColor.FromHex("#14786A") : CardBg)
						.Border(1.8f, canLaunch ? BorderMint : BtnBorder)
						.Color(canLaunch ? EgoColor.White : TextMuted).Radius(8f).Clicked() && canLaunch)
					{
						s.TestHandModalOpen = false;
						cb.LaunchSolitaireHandTest(s.SolitaireNoShuffle, s.SolitaireStartHand, s.SolitaireGoFirst);
					}
				}
			}
		}
	}

	private static void RenderAnalyticsAndProbabilityTab(EgoUi ui, EgoGuiCanvasHost host, DeckEditorState s, DeckEditorViews.Callbacks cb, float width, float height)
	{
		DeckAnalyticsReport? rep = s.Analytics;
		if (rep is null)
		{
			using (ui.Column("an_empty").Size(width, height).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				ui.Label("an_et", "暂无卡组分析数据。").FontSize(14f).Color(TextMuted);
			return;
		}

		bool sideBySide = width >= 760f;
		float topH = sideBySide ? 248f : 310f;
		float bottomH = MathF.Max(150f, height - topH - 10f);

		using (ui.Column("th_tab1").Size(width, height).Gap(10f))
		{
			// Top Row: Level Curve & Composition (Left) + Custom Group Hypergeometric Calculator (Right)
			using (ui.Row("an_top").Size(width, topH).Shrink(0f).Gap(10f).Align(EgoAlign.Stretch))
			{
				float leftW = sideBySide ? MathF.Floor(width * 0.52f) : width;
				float rightW = sideBySide ? MathF.Max(260f, width - leftW - 10f) : 0f;

				// Left Panel: Level Curve Bar Chart + Breakdown + Archetypes
				using (ui.Column("an_curve_box").Size(leftW, topH).Pad(10f).Gap(6f)
					.Bg(PanelBg).Border(1.3f, EgoColor.FromRgba(78, 126, 178, 200)).Radius(9f))
				{
					float cw = leftW - 20f;
					DeckBreakdownStats b = rep.Breakdown;
					ui.Label("an_c_ttl", $"构筑曲线 · 主 {b.MainTotal}（怪{b.MainMonsters} / 魔{b.MainSpells} / 陷{b.MainTraps}）· 额 {b.ExtraTotal}")
						.Bold().FontSize(13.5f).Color(BorderCyan);

					// Vertical Bar Chart for Main Deck Monster Levels ★1..★9+
					int maxCnt = 1;
					for (int i = 0; i < rep.MainLevelCurve.Count; i++)
						if (rep.MainLevelCurve[i].Count > maxCnt) maxCnt = rep.MainLevelCurve[i].Count;

					float chartH = 104f;
					using (ui.Row("an_bars").Size(cw, chartH).Shrink(0f).Gap(6f).Align(EgoAlign.End)
						.Pad(6f, 8f).Bg(EgoColor.FromRgba(8, 13, 24, 224)).Border(1f, BtnBorder).Radius(7f))
					{
						int buckets = rep.MainLevelCurve.Count;
						float colW = MathF.Max(24f, (cw - 16f - 6f * Math.Max(0, buckets - 1)) / Math.Max(1, buckets));
						for (int i = 0; i < buckets; i++)
						{
							CurveBucket bk = rep.MainLevelCurve[i];
							float barMaxH = 54f;
							float barH = bk.Count > 0 ? MathF.Max(6f, (bk.Count / (float)maxCnt) * barMaxH) : 2f;
							using (ui.Key(i))
							using (ui.Column("cb_col").Width(colW).Height(chartH - 12f).Justify(EgoJustify.End).Align(EgoAlign.Center).Gap(2f))
							{
								ui.Label("cb_n", bk.Count > 0 ? bk.Count.ToString() : "").FontSize(11.5f).Bold().Color(BorderGold);
								using (ui.Div("cb_bar").Size(MathF.Max(12f, colW - 8f), barH).Shrink(0f)
									.Bg(bk.Count > 0 ? BorderCyan : EgoColor.FromRgba(60, 78, 102, 100)).Radius(3f))
								{ }
								ui.Label("cb_l", bk.Label).FontSize(11f).Color(TextMuted);
							}
						}
					}

					// Top Archetypes & Effect Role Profile
					if (rep.TopArchetypes.Count > 0)
					{
						string archLine = "主要系列: " + string.Join(" · ", rep.TopArchetypes.Take(5).Select(static a => $"{a.Name}({a.Count})"));
						ui.Label("an_arch", archLine).Width(cw).FontSize(12.5f).Color(BorderGold);
					}
					if (rep.EffectProfileTags.Count > 0)
					{
						string roleLine = "效果职能: " + string.Join(" · ", rep.EffectProfileTags.Take(5).Select(static r => $"{r.Tag}({r.Count})"));
						ui.Label("an_role", roleLine).Width(cw).FontSize(12.5f).Color(BorderMint);
					}
				}

				// Right Panel: Interactive Custom Group Hypergeometric Calculator
				if (sideBySide)
					RenderCustomGroupOddsCard(ui, s, rep, rightW, topH);
			}

			if (!sideBySide)
				RenderCustomGroupOddsCard(ui, s, rep, width, 166f);

			// Bottom: Virtualized Per-Card Exact Opening Odds Table (click to include in Custom Group!)
			using (ui.Column("an_odds_box").Size(width, bottomH).Pad(10f).Gap(6f)
				.Bg(PanelBg).Border(1.3f, EgoColor.FromRgba(78, 126, 178, 200)).Radius(9f))
			{
				float ow = width - 20f;
				using (ui.Row("an_ohdr").Width(ow).Height(28f).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center))
				{
					ui.Label("an_ot1", "主卡组单卡精确起手上手率（勾选左侧复选框加入右上「自定义初动/手坑组合」计算）")
						.Bold().FontSize(13f).Color(BorderGold);
					ui.Label("an_ot2", "张数   |   先手5张≥1   |   后手6张≥1   |   5张≥2")
						.Bold().FontSize(12.5f).Color(TextMuted);
				}

				float listH = MathF.Max(84f, bottomH - 54f);
				IReadOnlyList<CardOpeningOddsEntry> rows = rep.MainCardOdds;
				if (rows.Count == 0)
				{
					using (ui.Column("an_no_rows").Size(ow, listH).Justify(EgoJustify.Center).Align(EgoAlign.Center))
						ui.Label("an_nrt", "主卡组为空。").FontSize(13.5f).Color(TextMuted);
				}
				else
				{
					EgoVirtualGrid.Render(
						ui, host, "an_odds_vg", s.OddsListScroll,
						totalItemCount: rows.Count,
						columnCount: 1,
						cellHeight: 46f,
						rowGap: 5f,
						colGap: 0f,
						viewportWidth: ow,
						viewportHeight: listH,
						renderCell: (u, idx, cw, ch) =>
						{
							CardOpeningOddsEntry item = rows[idx];
							bool selected = s.CustomOddsCodes.Contains(item.Code);
							NamedCard? nc = cb.LookupCard(item.Code);
							ulong tex = cb.RequestArtTexture(item.Code, nc?.Alias ?? 0, nc?.Type ?? 0, nc?.Attribute ?? 0, false);

							using var row = u.Row("od_row").Size(cw, ch).Shrink(0f).Pad(4f, 8f).Gap(8f)
								.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
								.Bg(selected ? EgoColor.FromRgba(24, 64, 86, 246) : CardBg)
								.Border(1.2f, selected ? BorderMint : EgoColor.FromRgba(70, 96, 136, 180))
								.Radius(6f).Interactive();

							if (row.Result().Clicked)
							{
								if (selected) s.CustomOddsCodes.Remove(item.Code);
								else s.CustomOddsCodes.Add(item.Code);
							}

							using (u.Row("od_l").Grow(1f).Gap(8f).Align(EgoAlign.Center).Overflow(EgoOverflow.Hidden))
							{
								using (u.Row("od_ck").Size(24f, 24f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
									.Bg(selected ? BtnActiveBg : ModalBg).Border(1.3f, selected ? BorderMint : BtnBorder).Radius(4f))
									u.Label("od_ckt", selected ? "✓" : "").Bold().FontSize(13f).Color(BorderMint);

								DeckEditorViews.RenderArtCardBox(
									u, "od_art", 26f, 36f, tex,
									DuelHudPrompts.GetCardFrameBg(nc?.Type ?? 0),
									DuelHudPrompts.GetCardFrameBorder(nc?.Type ?? 0),
									3, -1, -1, borderW: 1f);

								u.Label("od_nm", item.Name).Bold().FontSize(13.5f).Color(selected ? BorderMint : EgoColor.White);
							}

							using (u.Row("od_r").Shrink(0f).Gap(16f).Align(EgoAlign.Center))
							{
								u.Label("od_cp", $"×{item.Copies}").Width(34f).Bold().FontSize(13.5f).Color(BorderGold);
								u.Label("od_p5", $"{item.Prob5AtLeast1 * 100.0:0.1}%").Width(78f).Bold().FontSize(13.5f).Color(BorderMint);
								u.Label("od_p6", $"{item.Prob6AtLeast1 * 100.0:0.1}%").Width(78f).Bold().FontSize(13.5f).Color(BorderCyan);
								u.Label("od_p52", $"{item.Prob5AtLeast2 * 100.0:0.1}%").Width(62f).FontSize(13f).Color(TextMuted);
							}
						});
				}
			}
		}
	}

	private static void RenderCustomGroupOddsCard(EgoUi ui, DeckEditorState s, DeckAnalyticsReport rep, float width, float height)
	{
		int deckSize = rep.Breakdown.MainTotal;
		int groupCopies = 0;
		for (int i = 0; i < rep.MainCardOdds.Count; i++)
		{
			if (s.CustomOddsCodes.Contains(rep.MainCardOdds[i].Code))
				groupCopies += rep.MainCardOdds[i].Copies;
		}
		CustomGroupOdds odds = DeckAnalyticsService.ComputeCustomGroupOdds(deckSize, groupCopies);

		using (ui.Column("an_grp_box").Size(width, height).Pad(10f).Gap(8f)
			.Bg(EgoColor.FromRgba(18, 30, 50, 244)).Border(1.4f, BorderGold).Radius(9f))
		{
			float innerW = width - 20f;
			using (ui.Row("an_ghdr").Width(innerW).Shrink(0f).Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center).Gap(6f))
			{
				ui.Label("an_gt", $"自定义组合概率（已选 {groupCopies}/{deckSize} 张）").Bold().FontSize(13.5f).Color(BorderGold);
				using (ui.Row("an_gacts").Gap(5f))
				{
					if (ui.Button("an_sel3", "全选满3").Height(26f).Pad(5f).Bold().FontSize(11.5f)
						.Bg(BtnBg).Border(1.1f, BorderCyan).Color(EgoColor.White).Radius(5f).Clicked())
					{
						s.CustomOddsCodes.Clear();
						foreach (CardOpeningOddsEntry e in rep.MainCardOdds)
							if (e.Copies >= 3) s.CustomOddsCodes.Add(e.Code);
					}
					if (s.CustomOddsCodes.Count > 0)
					{
						if (ui.Button("an_sclr", "清空").Height(26f).Pad(5f).FontSize(11.5f)
							.Bg(EgoColor.FromHex("#522430")).Border(1.1f, BorderDanger).Color(EgoColor.FromHex("#FFE0D6")).Radius(5f).Clicked())
							s.CustomOddsCodes.Clear();
					}
				}
			}

			if (groupCopies == 0)
			{
				using (ui.Column("an_gempty").Width(innerW).Grow(1f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
					ui.Label("an_get", "在下方列表中勾选「初动点」或「手坑」卡片，\n实时计算先手 5 张 / 后手 6 张上手率与卡手率。")
						.Width(innerW - 12f).FontSize(13f).Color(TextMuted);
			}
			else
			{
				// Row 1: Going First (5 cards)
				RenderOddsMetricRow(ui, "m5", innerW, "先手 5 张", odds.Prob5AtLeast1, odds.Prob5AtLeast2, odds.Prob5Zero, BorderMint);
				// Row 2: Going Second (6 cards)
				RenderOddsMetricRow(ui, "m6", innerW, "后手 6 张", odds.Prob6AtLeast1, odds.Prob6AtLeast2, odds.Prob6Zero, BorderCyan);
			}
		}
	}

	private static void RenderOddsMetricRow(EgoUi ui, string key, float width, string label, double p1, double p2, double p0, EgoColor accent)
	{
		using (ui.Row($"om_{key}").Width(width).Height(68f).Shrink(0f).Pad(8f, 10f).Gap(10f)
			.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(10, 16, 28, 232)).Border(1.2f, EgoColor.FromRgba(accent.R, accent.G, accent.B, 160)).Radius(7f))
		{
			ui.Label($"oml_{key}", label).Width(74f).Shrink(0f).Bold().FontSize(13.5f).Color(accent);

			using (ui.Column($"omp1_{key}").Grow(1f).Align(EgoAlign.Center).Gap(2f))
			{
				ui.Label($"omp1_t_{key}", "≥1 张上手").FontSize(11.5f).Color(TextMuted);
				ui.Label($"omp1_v_{key}", $"{p1 * 100.0:0.2}%").Bold().FontSize(17f).Color(accent);
			}
			using (ui.Column($"omp2_{key}").Grow(1f).Align(EgoAlign.Center).Gap(2f))
			{
				ui.Label($"omp2_t_{key}", "≥2 张复数").FontSize(11.5f).Color(TextMuted);
				ui.Label($"omp2_v_{key}", $"{p2 * 100.0:0.2}%").Bold().FontSize(15f).Color(BorderGold);
			}
			using (ui.Column($"omp0_{key}").Grow(1f).Align(EgoAlign.Center).Gap(2f))
			{
				ui.Label($"omp0_t_{key}", "0 张(断档)").FontSize(11.5f).Color(TextMuted);
				ui.Label($"omp0_v_{key}", $"{p0 * 100.0:0.2}%").Bold().FontSize(15f).Color(BorderDanger);
			}
		}
	}

	private static bool RenderToggleChip(EgoUi ui, string id, string label, bool active, EgoColor accent) =>
		ui.Button(id, label).Height(32f).Pad(7f).Bold().FontSize(13f)
			.Bg(active ? EgoColor.FromRgba(accent.R, accent.G, accent.B, 84) : CardBg)
			.Border(active ? 1.5f : 1.1f, active ? accent : BtnBorder)
			.Color(active ? EgoColor.White : TextMuted).Radius(6f).Clicked();

	private static string Truncate(string s, int maxChars) =>
		string.IsNullOrEmpty(s) || s.Length <= maxChars ? s : s[..Math.Max(1, maxChars - 1)] + "…";
}
