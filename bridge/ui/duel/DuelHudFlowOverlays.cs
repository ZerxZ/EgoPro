using EgoGui.Core;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// MDPro3 / Master Duel duel-flow presentation overlays:
/// <list type="bullet">
/// <item><description>Turn Transition Slash Banner (<c>DuelTurnChange00 / 01</c>)</description></item>
/// <item><description>Direct Attack &amp; Final Blow Dramatic Callout (<c>DuelFinalBlow</c>)</description></item>
/// <item><description>ConfirmCards / Opponent Revealed Card Showcase Strip</description></item>
/// <item><description>Victory / Defeat / Draw Settlement Screen (<c>ShowDuelResultText</c>)</description></item>
/// </list>
/// </summary>
public static class DuelHudFlowOverlays
{
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#E9C46A");
	private static readonly EgoColor ColorSelf = EgoColor.FromHex("#56CFE1");
	private static readonly EgoColor ColorOpp = EgoColor.FromHex("#F4845F");
	private static readonly EgoColor ColorLime = EgoColor.FromHex("#E2FF70");
	private static readonly EgoColor PrimaryBtnBg = EgoColor.FromHex("#145C6E");
	private static readonly EgoColor PrimaryBtnBorder = EgoColor.FromHex("#6FF2C6");
	private static readonly EgoColor SecondaryBtnBg = EgoColor.FromHex("#2E4366");
	private static readonly EgoColor SecondaryBtnBorder = EgoColor.FromHex("#7FA6DB");

	/// <summary>
	/// Master Duel full-width dramatic Turn Change slash band (<c>YOUR TURN</c> blue vs <c>OPPONENT'S TURN</c> crimson).
	/// </summary>
	public static void RenderTurnChangeBanner(EgoUi ui, DuelHudState s)
	{
		if (s.TurnBannerTimer <= 0f) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float total = MathF.Max(0.35f, s.TurnBannerDuration);
		float elapsed = Math.Clamp(total - s.TurnBannerTimer, 0f, total);
		float inF = Math.Clamp(elapsed / MathF.Max(0.10f, total * 0.18f), 0f, 1f);
		float outF = Math.Clamp(s.TurnBannerTimer / MathF.Max(0.12f, total * 0.24f), 0f, 1f);
		float inEase = 1f - (1f - inF) * (1f - inF);
		float outEase = 1f - (1f - outF) * (1f - outF);
		float alpha = MathF.Min(inEase, outEase);
		float slideX = (1f - inEase) * (s.TurnBannerIsSelf ? -160f : 160f) + (1f - outEase) * (s.TurnBannerIsSelf ? 140f : -140f);

		bool isTeammate = s.TurnBannerIsSelf && s.TurnBannerIsTeammate;
		EgoColor accent = isTeammate
			? EgoColor.FromHex("#3CD099")
			: (s.TurnBannerIsSelf ? ColorSelf : ColorOpp);
		EgoColor bandBg = isTeammate
			? EgoColor.FromFloats(0.05f, 0.22f, 0.20f, 0.90f * alpha)
			: (s.TurnBannerIsSelf
				? EgoColor.FromFloats(0.05f, 0.14f, 0.26f, 0.90f * alpha)
				: EgoColor.FromFloats(0.24f, 0.06f, 0.09f, 0.90f * alpha));

		float bh = 88f;
		float topY = vpH * 0.36f;

		using (ui.Row("turn_slash_band")
			.Position(EgoPosition.Fixed).Inset(topY, 0f).Size(vpW, bh).ZIndex(84)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bandBg)
			.Border(2f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, 0.92f * alpha)))
		{
			using (ui.Row("turn_slash_inner").Pad(0f, 24f).Gap(22f).Align(EgoAlign.Center))
			{
				// Turn counter crest
				using (ui.Row("turn_crest").Pad(6f, 16f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromFloats(0.03f, 0.06f, 0.12f, 0.92f * alpha))
					.Border(1.5f, EgoColor.FromFloats(0.91f, 0.77f, 0.42f, alpha)).Radius(8f))
				{
					ui.Label("tc_num", $"TURN {s.TurnBannerNumber}").Bold().FontSize(22f)
						.Color(EgoColor.FromFloats(0.95f, 0.84f, 0.48f, alpha));
				}

				using (ui.Column("turn_titles").Gap(2f).Align(EgoAlign.Start))
				{
					string actorTag = !string.IsNullOrWhiteSpace(s.TurnBannerActorName) ? $" · {s.TurnBannerActorName}" : "";
					string mainTitle = isTeammate
						? $"PARTNER'S TURN · 搭档回合{actorTag}"
						: (s.TurnBannerIsSelf
							? $"YOUR TURN · 我方回合{(s.IsTagDuel ? actorTag : "")}"
							: $"OPPONENT'S TURN · 对手回合{(s.IsTagDuel ? actorTag : "")}");
					string subTitle = !string.IsNullOrWhiteSpace(s.TurnBannerSubOverride)
						? s.TurnBannerSubOverride
						: (isTeammate
							? "2v2 搭档执子 · 共享场面与 16000 LP"
							: (s.TurnBannerIsSelf ? "我方主导权 · 准备抽卡与展开" : "对手回合 · 留意连锁响应时点"));
					ui.Label("tt_main", mainTitle).Bold().FontSize(26f)
						.Color(EgoColor.FromFloats(1f, 0.98f, 0.94f, alpha));
					ui.Label("tt_sub", subTitle).FontSize(13.5f)
						.Color(EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, alpha));
				}
			}
		}

		// Subtle horizontal accent streak that tracks slideX
		if (MathF.Abs(slideX) > 1f)
		{
			using (ui.Div("turn_streak")
				.Position(EgoPosition.Fixed).Inset(topY + bh - 4f, MathF.Max(0f, vpW * 0.15f + slideX)).Size(vpW * 0.7f, 4f).ZIndex(85)
				.Bg(EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, 0.85f * alpha)))
			{
			}
		}
	}

	/// <summary>
	/// Rock-Paper-Scissors VS Clash Reveal Showcase: explicitly displays Self Hand vs Opponent Hand, win/lose/draw verdict, and why!
	/// </summary>
	public static void RenderRpsResultOverlay(EgoUi ui, DuelHudState s)
	{
		if (s.RpsResultTimer <= 0f) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float total = MathF.Max(0.45f, s.RpsResultDuration);
		float elapsed = Math.Clamp(total - s.RpsResultTimer, 0f, total);
		float inF = Math.Clamp(elapsed / MathF.Max(0.08f, total * 0.14f), 0f, 1f);
		float outF = Math.Clamp(s.RpsResultTimer / MathF.Max(0.10f, total * 0.18f), 0f, 1f);
		float alpha = MathF.Min(1f - (1f - inF) * (1f - inF), 1f - (1f - outF) * (1f - outF));

		bool isWin = string.Equals(s.RpsOutcome, "win", StringComparison.OrdinalIgnoreCase);
		bool isLose = string.Equals(s.RpsOutcome, "lose", StringComparison.OrdinalIgnoreCase);
		EgoColor verdictCol = isWin ? ColorLime : (isLose ? EgoColor.FromHex("#FF5E6C") : BorderGold);
		EgoColor panelBorder = isWin ? PrimaryBtnBorder : (isLose ? EgoColor.FromHex("#FF5E6C") : BorderGold);

		float mw = MathF.Min(650f, vpW - 60f);
		float mh = 296f;

		using (ui.Column("rps_result_card")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.45f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(16f, 20f).Gap(12f).ZIndex(92)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.FromFloats(0.04f, 0.06f, 0.12f, 0.96f * alpha))
			.Border(2.5f, EgoColor.FromFloats(panelBorder.Rf, panelBorder.Gf, panelBorder.Bf, alpha))
			.Radius(14f).Chamfer(0f, 20f, 0f, 20f).Shadow(0f, 16f, 36f))
		{
			ui.Label("rps_hdr", $"✦ 第 {s.RpsResultRound} 轮 · 猜拳开牌结果").Bold().FontSize(15f)
				.Color(EgoColor.FromFloats(0.92f, 0.80f, 0.44f, alpha));

			using (ui.Row("rps_clash_row").Gap(18f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				RenderRpsHandTile(ui, "self", s.SelfName, s.RpsSelfHand, s.RpsSelfLabel, isWinner: isWin, isSelfSide: true, alpha);

				using (ui.Column("rps_mid").Width(176f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("rps_vs", "VS").Bold().FontSize(22f)
						.Color(EgoColor.FromFloats(0.95f, 0.85f, 0.52f, alpha));
					using (ui.Row("rps_verdict_pill").Pad(6f, 14f).Justify(EgoJustify.Center)
						.Bg(isWin
							? EgoColor.FromFloats(0.10f, 0.34f, 0.28f, 0.95f * alpha)
							: (isLose ? EgoColor.FromFloats(0.42f, 0.10f, 0.14f, 0.95f * alpha) : EgoColor.FromFloats(0.36f, 0.26f, 0.08f, 0.95f * alpha)))
						.Border(1.6f, EgoColor.FromFloats(verdictCol.Rf, verdictCol.Gf, verdictCol.Bf, alpha)).Radius(8f))
					{
						ui.Label("rps_vtxt", s.RpsVerdict).Bold().FontSize(17.5f)
							.Color(EgoColor.FromFloats(verdictCol.Rf, verdictCol.Gf, verdictCol.Bf, alpha));
					}
					if (!string.IsNullOrWhiteSpace(s.RpsNextHint))
						ui.Label("rps_next", s.RpsNextHint).FontSize(12.5f)
							.Color(EgoColor.FromFloats(0.86f, 0.93f, 1f, alpha));
				}

				RenderRpsHandTile(ui, "oppo", s.OppName, s.RpsOppHand, s.RpsOppLabel, isWinner: isLose, isSelfSide: false, alpha);
			}

			using (ui.Row("rps_reason_bar").Pad(7f, 16f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromFloats(0.08f, 0.12f, 0.20f, 0.92f * alpha))
				.Border(1.2f, EgoColor.FromFloats(verdictCol.Rf, verdictCol.Gf, verdictCol.Bf, 0.78f * alpha)).Radius(8f))
			{
				ui.Label("rps_reason_txt", s.RpsReason).Bold().FontSize(14.5f)
					.Color(EgoColor.FromFloats(0.98f, 0.97f, 0.94f, alpha));
			}
		}
	}

	private static void RenderRpsHandTile(
		EgoUi ui, string id, string ownerName, int hand, string handLabel, bool isWinner, bool isSelfSide, float alpha)
	{
		string crest = hand switch { 1 => "剪", 2 => "石", 3 => "布", _ => "?" };
		string eng = hand switch { 1 => "SCISSORS", 2 => "ROCK", 3 => "PAPER", _ => "" };
		EgoColor sideCol = isSelfSide ? ColorSelf : ColorOpp;
		EgoColor borderCol = isWinner ? ColorLime : sideCol;
		EgoColor bgCol = isWinner
			? (isSelfSide ? EgoColor.FromFloats(0.08f, 0.28f, 0.36f, 0.94f * alpha) : EgoColor.FromFloats(0.36f, 0.12f, 0.16f, 0.94f * alpha))
			: EgoColor.FromFloats(0.08f, 0.12f, 0.20f, 0.92f * alpha);

		using (ui.Column($"rps_tile_{id}").Width(178f).Pad(10f, 12f).Gap(6f).Align(EgoAlign.Center)
			.Bg(bgCol)
			.Border(isWinner ? 2.4f : 1.5f, EgoColor.FromFloats(borderCol.Rf, borderCol.Gf, borderCol.Bf, alpha))
			.Radius(10f))
		{
			ui.Label($"rps_own_{id}", isWinner ? $"★ {ownerName}" : ownerName).Bold().FontSize(12.5f)
				.Color(EgoColor.FromFloats(borderCol.Rf, borderCol.Gf, borderCol.Bf, alpha));

			using (ui.Row($"rps_disc_{id}").Size(66f, 66f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
				.Bg(EgoColor.FromFloats(0.04f, 0.08f, 0.15f, 0.95f * alpha))
				.Border(2.2f, EgoColor.FromFloats(borderCol.Rf, borderCol.Gf, borderCol.Bf, alpha)).Radius(33f))
			{
				ui.Label($"rps_cr_{id}", crest).Bold().FontSize(30f)
					.Color(EgoColor.FromFloats(1f, 0.98f, 0.92f, alpha));
			}

			ui.Label($"rps_lbl_{id}", $"{handLabel} · {eng}").Bold().FontSize(13.5f)
				.Color(EgoColor.FromFloats(1f, 1f, 1f, alpha));
		}
	}

	/// <summary>
	/// Master Duel Direct Attack &amp; Final Blow dramatic center callout (<c>DuelFinalBlow</c>).
	/// </summary>
	public static void RenderBattleCallout(EgoUi ui, DuelHudState s)
	{
		if (s.BattleCalloutTimer <= 0f || string.IsNullOrWhiteSpace(s.BattleCalloutTitle)) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float total = MathF.Max(0.35f, s.BattleCalloutDuration);
		float elapsed = Math.Clamp(total - s.BattleCalloutTimer, 0f, total);
		float inF = Math.Clamp(elapsed / MathF.Max(0.08f, total * 0.18f), 0f, 1f);
		float outF = Math.Clamp(s.BattleCalloutTimer / MathF.Max(0.10f, total * 0.22f), 0f, 1f);
		float alpha = MathF.Min(1f - (1f - inF) * (1f - inF), 1f - (1f - outF) * (1f - outF));

		bool lethal = s.BattleCalloutIsFinalBlow;
		EgoColor borderCol = lethal ? EgoColor.FromHex("#FFD166") : EgoColor.FromHex("#FF5C5C");
		EgoColor bgCol = lethal
			? EgoColor.FromFloats(0.30f, 0.05f, 0.06f, 0.94f * alpha)
			: EgoColor.FromFloats(0.18f, 0.05f, 0.08f, 0.92f * alpha);

		float bw = lethal ? MathF.Min(640f, vpW - 100f) : MathF.Min(480f, vpW - 120f);
		float bh = lethal ? 100f : 74f;
		float topY = vpH * 0.34f;

		using (ui.Column("battle_callout")
			.Position(EgoPosition.Fixed).Inset(topY, (vpW - bw) * 0.5f).Size(bw, bh).Pad(10f, 22f).Gap(4f).ZIndex(87)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(bgCol)
			.Border(lethal ? 3f : 2f, EgoColor.FromFloats(borderCol.Rf, borderCol.Gf, borderCol.Bf, alpha))
			.Radius(10f).Chamfer(20f, 0f, 20f, 0f))
		{
			ui.Label("bc_title", s.BattleCalloutTitle).Bold().FontSize(lethal ? 26f : 20f)
				.Color(EgoColor.FromFloats(lethal ? 1f : 1f, lethal ? 0.88f : 0.94f, lethal ? 0.36f : 0.90f, alpha));
			if (!string.IsNullOrWhiteSpace(s.BattleCalloutSub))
				ui.Label("bc_sub", s.BattleCalloutSub).Bold().FontSize(14f)
					.Color(EgoColor.FromFloats(1f, 0.92f, 0.86f, alpha));
		}
	}

	/// <summary>
	/// MDPro3 / YGOPro2 <c>GameMessage.ConfirmCards</c> reveal strip: showcases newly revealed opponent/searched cards with OCG frame, hover inspection &amp; P2 hold-until-ack pause mode!
	/// </summary>
	public static void RenderRevealToast(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		if ((!s.RevealToastHold && s.RevealToastTimer <= 0f) || s.RevealCards.Count == 0) return;

		float vpW = ui.Input.ViewportSize.X;
		int count = Math.Min(8, s.RevealCards.Count);
		int perRow = Math.Min(5, count);
		float mw = Math.Clamp(perRow * 144f + 84f, 440f, MathF.Min(860f, vpW - 100f));
		float topY = s.ActiveChains.Count > 0 ? 112f : 68f;
		EgoColor borderCol = s.RevealToastHold ? PrimaryBtnBorder : BorderGold;

		using (ui.Column("reveal_toast")
			.Position(EgoPosition.Fixed).Inset(topY, (vpW - mw) * 0.5f).Width(mw).Pad(12f, 16f).Gap(9f).ZIndex(82)
			.Bg(EgoColor.FromRgba(8, 13, 24, 248)).Border(s.RevealToastHold ? 2.4f : 2f, borderCol).Radius(11f).Shadow(0f, 12f, 26f).CapturePointer())
		{
			using (ui.Row("rv_hdr").Gap(8f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("rv_title", $"✦ {s.RevealToastTitle}").Bold().FontSize(15f).Color(s.RevealToastHold ? ColorLime : BorderGold).Grow(1f);
				if (s.RevealToastHold)
				{
					if (ui.Button("rv_ack", "✓ 确认继续 [右键/Enter]").Bold().FontSize(13.5f)
						.Bg(PrimaryBtnBg).Border(1.6f, PrimaryBtnBorder).Color(ColorLime).Pad(6f).Clicked())
					{
						s.RevealToastHold = false;
						s.RevealToastTimer = 0f;
						cb.EmitHudAction("dismiss_reveal_hold");
					}
				}
				else if (ui.Button("rv_close", "关闭").Bg(SecondaryBtnBg).Border(1.2f, SecondaryBtnBorder).Pad(5f).Clicked())
				{
					s.RevealToastTimer = 0f;
				}
			}

			if (s.RevealToastHold)
			{
				ui.Label("rv_hint", "翻牌停留确认中 · 悬停或点击卡片查详情 · 点击确认 / 右键 / Enter / 空地继续演进")
					.FontSize(12f).Color(ColorSelf).Shrink(0f);
			}

			using (ui.Row("rv_row").Wrap().Gap(10f).Justify(EgoJustify.Center).Align(EgoAlign.Start))
			{
				for (int i = 0; i < count; i++)
				{
					var item = s.RevealCards[i];
					using (ui.Key(i))
					using (var tile = ui.Column("rv_card").Width(132f).Pad(6f).Gap(5f).Align(EgoAlign.Center).Interactive()
						.Bg(DuelHudPrompts.GetCardFrameBg(item.CardType))
						.Border(1.6f, DuelHudPrompts.GetCardFrameBorder(item.CardType)).Radius(6f))
					{
						if (item.TextureId != 0)
						{
							bool sq = item.TextureAspect >= 0.85f;
							float w = sq ? 102f : 80f;
							float h = sq ? 102f : 114f;
							using (ui.Div("rv_img_w").Size(w + 4f, h + 4f).Pad(2f).Bg(EgoColor.FromRgba(6, 10, 18, 235)).Radius(4f))
								ui.Image("rv_img", item.TextureId).Size(w, h).Interactive();
						}
						ui.Label("rv_name", item.Name).Bold().Width(118f).FontSize(12.5f).Color(EgoColor.White);
						if ((tile.ContainsPointer() || tile.Clicked()) && item.CardData.Count > 0)
						{
							s.InspectorOverviewMode = false;
							s.InspectorOpen = true;
							cb.InspectCard(item.CardData);
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// Master Duel / MDPro3 Full Settlement Screen (<c>VICTORY</c> / <c>DEFEAT</c> / <c>DRAW</c>) with match stats &amp; 1-click Rematch!
	/// </summary>
	public static void RenderDuelResultOverlay(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		if (!s.DuelResultOpen) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		// Full-screen dim scrim
		using (ui.Div("result_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(96)
			.Bg(EgoColor.FromRgba(3, 6, 14, 178)).CapturePointer())
		{
		}

		EgoColor crestAccent = s.DuelResultDraw
			? EgoColor.FromHex("#B8C9E0")
			: (s.DuelResultWon ? EgoColor.FromHex("#FFD166") : EgoColor.FromHex("#FF5C6C"));
		string headline = s.DuelResultDraw
			? "DRAW · 平局"
			: (s.DuelResultWon ? "VICTORY · 决斗胜利" : "DEFEAT · 决斗败北");
		string rawReason = (s.DuelResultReason ?? "").Trim();
		bool isGenericResult = string.IsNullOrWhiteSpace(rawReason)
			|| rawReason.Equals("Victory", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Defeat", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Draw", StringComparison.OrdinalIgnoreCase);
		string subline = !isGenericResult
			? rawReason
			: (s.DuelResultDraw
				? "势均力敌的决斗，双方握手言和！"
				: (s.DuelResultWon ? "精彩的操作与连锁决断，赢得本场决斗！" : "胜负乃决斗常事，调整策略再来一战！"));

		float mw = MathF.Min(600f, vpW - 80f);
		float mh = 352f;

		using (ui.Column("duel_result_modal")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.48f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(22f).Gap(14f).ZIndex(97)
			.Bg(EgoColor.FromRgba(9, 14, 26, 252))
			.Border(2.5f, crestAccent).Radius(14f).Chamfer(0f, 22f, 0f, 22f).Shadow(0f, 18f, 40f).CapturePointer())
		{
			// Crest Banner
			using (ui.Column("res_crest").Pad(14f, 18f).Gap(5f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(s.DuelResultWon
					? EgoColor.FromRgba(52, 40, 14, 210)
					: (s.DuelResultDraw ? EgoColor.FromRgba(26, 36, 54, 210) : EgoColor.FromRgba(62, 16, 24, 210)))
				.Border(1.5f, crestAccent).Radius(10f))
			{
				ui.Label("res_head", headline).Bold().FontSize(30f).Color(crestAccent);
				ui.Label("res_sub", subline).FontSize(14f).Color(EgoColor.FromHex("#EEF4FF"));
			}

			// Final LP Comparison Bar
			using (ui.Row("res_lp_row").Gap(12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				using (ui.Column("res_self_lp").Grow(1f).Pad(10f).Gap(3f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(16, 34, 52, 235)).Border(1.5f, ColorSelf).Radius(8f))
				{
					ui.Label("rsl_n", s.SelfName).FontSize(12.5f).Color(ColorSelf);
					ui.Label("rsl_v", $"LP {s.DuelResultSelfLp}").Bold().FontSize(22f).Color(EgoColor.White);
				}

				ui.Label("res_vs", "VS").Bold().FontSize(16f).Color(BorderGold);

				using (ui.Column("res_opp_lp").Grow(1f).Pad(10f).Gap(3f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(48, 20, 26, 235)).Border(1.5f, ColorOpp).Radius(8f))
				{
					ui.Label("rol_n", s.OppName).FontSize(12.5f).Color(ColorOpp);
					ui.Label("rol_v", $"LP {s.DuelResultOppLp}").Bold().FontSize(22f).Color(EgoColor.White);
				}
			}

			// Duel Stats Summary Strip
			using (ui.Row("res_stats").Gap(8f).Shrink(0f).Justify(EgoJustify.Center))
			{
				RenderStatPill(ui, "st_t", "总回合", $"{s.DuelResultTurns}");
				RenderStatPill(ui, "st_s", "召唤次数", $"{s.DuelResultSummons}");
				RenderStatPill(ui, "st_c", "连锁发动", $"{s.DuelResultChains}");
				RenderStatPill(ui, "st_a", "攻击宣言", $"{s.DuelResultAttacks}");
				RenderStatPill(ui, "st_f", "羁绊好感", $"♥{s.DuelResultAriaFavor}");
			}

			// Action Footer Buttons (MDPro3 high-contrast primary + secondary buttons)
			using (ui.Row("res_btns").Gap(12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				if (ui.Button("res_rematch", "✦ 再来一局 (Rematch)").Bold()
					.Bg(PrimaryBtnBg).Border(1.8f, PrimaryBtnBorder).Color(ColorLime).Pad(10f).Clicked())
				{
					s.DuelResultOpen = false;
					cb.EmitHudAction("rematch");
				}
				if (ui.Button("res_decks", "更换卡组").Bold()
					.Bg(SecondaryBtnBg).Border(1.5f, SecondaryBtnBorder).Color(EgoColor.White).Pad(10f).Clicked())
				{
					s.DuelResultOpen = false;
					s.SettingsOpen = true;
				}
				if (ui.Button("res_spec", "AI 观战").Bold()
					.Bg(SecondaryBtnBg).Border(1.5f, SecondaryBtnBorder).Color(EgoColor.White).Pad(10f).Clicked())
				{
					s.DuelResultOpen = false;
					cb.EmitHudAction("rematch_spectate");
				}
				if (ui.Button("res_view", "查看终局盘面")
					.Bg(EgoColor.FromHex("#24334C")).Border(1.2f, EgoColor.FromHex("#6B89B4")).Color(EgoColor.FromHex("#DCE8F8")).Pad(10f).Clicked())
				{
					s.DuelResultOpen = false;
				}
			}
		}
	}

	private static void RenderStatPill(EgoUi ui, string id, string label, string value)
	{
		using (ui.Column(id).Grow(1f).Pad(6f, 8f).Gap(2f).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(18, 28, 46, 235)).Border(1f, EgoColor.FromRgba(92, 134, 188, 170)).Radius(7f))
		{
			ui.Label("l", label).FontSize(11.5f).Color(EgoColor.FromHex("#A8C0E0"));
			ui.Label("v", value).Bold().FontSize(15.5f).Color(EgoColor.White);
		}
	}
}
