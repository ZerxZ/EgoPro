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

		using (ui.Column("reveal_toast")
			.Position(EgoPosition.Fixed).Inset(topY, (vpW - mw) * 0.5f).Width(mw).Pad(0f).Gap(0f).ZIndex(82)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(s.RevealToastHold ? 2f : 1.5f, s.RevealToastHold ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
			.Chamfer(10f, 10f, 10f, 10f).Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			using (ui.Row("rv_hdr").Width(mw).Pad(9f, 16f).Gap(8f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(5, 10, 18, 240)))
			{
				ui.Label("rv_title", s.RevealToastTitle).Bold().FontSize(15.5f).Color(s.RevealToastHold ? CyberTokens.LimeBright : CyberTokens.Gold).Grow(1f);
				if (s.RevealToastHold)
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "rv_ack", "确认继续 [Enter]", 186f, 34f, primary: true, fontSize: 13f, icon: CyberIcon.Check))
					{
						s.RevealToastHold = false;
						s.RevealToastTimer = 0f;
						cb.EmitHudAction("dismiss_reveal_hold");
					}
				}
				else if (CyberPrimitives.CircleCloseButton(ui, "rv_close", 28f))
				{
					s.RevealToastTimer = 0f;
				}
			}
			CyberPrimitives.CyanGlowDivider(ui, "rv_div", mw);

			using (ui.Column("rv_body").Pad(10f, 14f).Gap(8f))
			{
				if (s.RevealToastHold)
				{
					ui.Label("rv_hint", "翻牌停留确认中 · 悬停或点击卡片查详情 · 点击确认 / 右键 / Enter / 空地继续演进")
						.FontSize(12f).Color(CyberTokens.CyanBright).Shrink(0f);
				}

				using (ui.Row("rv_row").Wrap().Gap(10f).Justify(EgoJustify.Center).Align(EgoAlign.Start))
				{
					for (int i = 0; i < count; i++)
					{
						var item = s.RevealCards[i];
						using (ui.Key(i))
						using (var tile = ui.Column("rv_card").Width(132f).Pad(6f).Gap(5f).Align(EgoAlign.Center).Interactive()
							.Bg(CyberTokens.ResolveCardFrameBg(item.CardType))
							.Border(1.6f, CyberTokens.ResolveCardFrameBorder(item.CardType)).Radius(6f))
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
	}

	/// <summary>
	/// Master Duel Full Settlement Screen (<c>VICTORY</c> / <c>DEFEAT</c> / <c>DRAW</c>):
	/// Huge radiant hero headline, golden Winner Crown + chamfered Player (cyan stripe) vs Opponent (red stripe) avatar plates,
	/// compact match stat strip, chamfered slash footer buttons, and bottom-right circular Duel Log toggle!
	/// </summary>
	public static void RenderDuelResultOverlay(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		if (!s.DuelResultOpen) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		// Full-screen cyber backdrop scrim
		using (ui.Div("result_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(96)
			.Bg(EgoColor.FromRgba(3, 7, 16, 206)).CapturePointer())
		{
			CyberTokens.RenderCyberBackdrop(ui, vpW, vpH, "res_bg");
		}

		bool isDraw = s.DuelResultDraw;
		bool won = !isDraw && s.DuelResultWon;
		EgoColor heroCol = isDraw
			? CyberTokens.SilverBorder
			: (won ? CyberTokens.CyanBright : CyberTokens.CrimsonStripe);
		EgoColor heroGlow = isDraw
			? EgoColor.FromRgba(180, 198, 224, 110)
			: (won ? CyberTokens.CyanGlow : EgoColor.FromRgba(235, 52, 72, 140));
		string heroWord = isDraw ? "DRAW" : (won ? "VICTORY" : "DEFEAT");
		string heroCn = isDraw ? "决斗平局" : (won ? "决斗胜利" : "决斗败北");

		string rawReason = (s.DuelResultReason ?? "").Trim();
		bool isGenericResult = string.IsNullOrWhiteSpace(rawReason)
			|| rawReason.Equals("Victory", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Defeat", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Draw", StringComparison.OrdinalIgnoreCase);
		string subline = !isGenericResult
			? rawReason
			: (isDraw
				? "势均力敌的决斗，双方握手言和"
				: (won ? "精彩的操作与连锁决断，赢得本场决斗！" : "胜负乃决斗常事，调整策略再来一战！"));

		float mw = MathF.Min(760f, vpW - 48f - s.SafeLeft - s.SafeRight);
		float mh = MathF.Min(480f, vpH - 56f - s.SafeTop - s.SafeBottom);

		using (ui.Column("duel_result_modal")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.48f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(24f, 28f).Gap(16f).ZIndex(97)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.6f, heroCol).Chamfer(16f, 16f, 16f, 16f)
			.Shadow(0f, 18f, 44f, heroGlow).CapturePointer())
		{
			// Hero Typography Header
			using (ui.Column("res_hero").Width(mw - 56f).Gap(4f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("res_en", heroWord).Bold().FontSize(52f).Color(EgoColor.White);
				ui.Label("res_cn", $"✦ {heroCn} ✦").Bold().FontSize(16f).Color(heroCol);
				ui.Label("res_sub", subline).FontSize(13.8f).Color(CyberTokens.TextMuted);
			}

			CyberPrimitives.CyanGlowDivider(ui, "res_div", mw - 56f);

			// Chamfered Duelist Plates (Player Left Cyan vs Opponent Right Crimson + Winner Crown!)
			float plateW = MathF.Max(200f, (mw - 116f) * 0.5f);
			using (ui.Row("res_lp_row").Width(mw - 56f).Gap(16f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				RenderResultDuelistPlate(
					ui, "res_self", s.SelfName, s.PlayerAvatarTexId, s.DuelResultSelfLp,
					CyberTokens.CyanBright, isWinner: won, isLeft: true, plateW);

				ui.Label("res_vs", "VS").Bold().FontSize(18f).Color(CyberTokens.Gold);

				RenderResultDuelistPlate(
					ui, "res_opp", s.OppName, s.Opp1AvatarTexId, s.DuelResultOppLp,
					CyberTokens.CrimsonStripe, isWinner: !isDraw && !won, isLeft: false, plateW);
			}

			// Compact Match Stat Pills
			using (ui.Row("res_stats").Width(mw - 56f).Gap(8f).Shrink(0f).Justify(EgoJustify.Center))
			{
				RenderStatPill(ui, "st_t", "总回合", $"{s.DuelResultTurns}");
				RenderStatPill(ui, "st_s", "召唤", $"{s.DuelResultSummons}");
				RenderStatPill(ui, "st_c", "连锁", $"{s.DuelResultChains}");
				RenderStatPill(ui, "st_a", "攻击", $"{s.DuelResultAttacks}");
				if (s.HasExternalEraScript)
					RenderStatPill(ui, "st_f", "羁绊", $"♥{s.DuelResultAriaFavor}");
			}

			// Bottom Chamfered Slash CTA Row
			using (ui.Row("res_btns").Wrap().Gap(12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "res_rematch", "再来一局", 168f, 44f, primary: true, fontSize: 15f, icon: CyberIcon.RefreshCw))
				{
					s.DuelResultOpen = false;
					cb.EmitHudAction("rematch");
				}
				if (CyberPrimitives.ChamferSlashButton(ui, "res_decks", "游戏设置 / 换卡组", 184f, 42f, primary: false, fontSize: 14f, icon: CyberIcon.Settings))
				{
					s.DuelResultOpen = false;
					s.SettingsOpen = true;
				}
				if (CyberPrimitives.OvalPillButton(ui, "res_spec", "AI 观战", 104f, 40f, borderOverride: CyberTokens.CyanRule, fontSize: 13.5f, icon: CyberIcon.Eye))
				{
					s.DuelResultOpen = false;
					cb.EmitHudAction("rematch_spectate");
				}
				if (CyberPrimitives.OvalPillButton(ui, "res_lobby", "主界面", 104f, 40f, borderOverride: CyberTokens.Gold, fontSize: 13.5f, icon: CyberIcon.Home))
				{
					s.DuelResultOpen = false;
					cb.EmitHudAction("open_main_lobby");
				}
				if (CyberPrimitives.OvalPillButton(ui, "res_view", "查看盘面", 106f, 40f, fontSize: 13.5f, icon: CyberIcon.Eye))
				{
					s.DuelResultOpen = false;
				}
			}
		}

		// Bottom-Right Floating Circular Duel Log Button right over the Result Screen!
		using (ui.Row("res_log_fab")
			.Position(EgoPosition.Fixed).Inset(vpH - 68f - s.SafeBottom, vpW - 68f - s.SafeRight).Size(52f, 52f).ZIndex(98))
		{
			if (CyberPrimitives.CircleIconOrb(ui, "res_log_btn", CyberIcon.ScrollText, 50f, activeLime: s.LogOpen, iconSize: 22f))
				s.LogOpen = !s.LogOpen;
		}
	}

	private static void RenderResultDuelistPlate(
		EgoUi ui, string id, string name, ulong avatarTexId, int finalLp,
		EgoColor stripeCol, bool isWinner, bool isLeft, float width)
	{
		using (ui.Row(id).Width(width).Height(90f).Pad(10f, 12f).Gap(10f).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSettingCard)
			.Border(isWinner ? 2f : 1.3f, isWinner ? CyberTokens.Gold : stripeCol)
			.Chamfer(isLeft ? 0f : 14f, isLeft ? 14f : 0f, isLeft ? 12f : 0f, isLeft ? 0f : 12f)
			.Shadow(0f, 6f, 18f, isWinner ? EgoColor.FromRgba(244, 204, 96, 115) : EgoColor.FromRgba(0, 0, 0, 140)))
		{
			// Top Glow Accent Stripe
			using (ui.Div($"{id}_stripe").Position(EgoPosition.Absolute).Inset(0f, 10f).Size(MathF.Max(40f, width - 20f), 3f)
				.Bg(stripeCol))
			{ }

			if (isLeft && avatarTexId != 0UL)
			{
				using (ui.Div($"{id}_av").Size(58f, 58f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.6f, isWinner ? CyberTokens.Gold : stripeCol)
					.Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
				{
					ui.Image($"{id}_avi", avatarTexId).Size(54f, 54f);
				}
			}

			using (ui.Column($"{id}_info").Grow(1f).Gap(3f).Align(isLeft ? EgoAlign.Start : EgoAlign.End))
			{
				if (isWinner)
				{
					using (ui.Row($"{id}_win_r").Gap(5f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, $"{id}_win_ic", CyberIcon.Crown, 15f, CyberTokens.Gold);
						ui.Label($"{id}_win", "WINNER").Bold().FontSize(12f).Color(CyberTokens.Gold);
					}
				}
				ui.Label($"{id}_n", name).Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary);
				ui.Label($"{id}_lp", $"LP {finalLp}").Bold().FontSize(22f).Color(isWinner ? CyberTokens.LimeBright : EgoColor.White);
			}

			if (!isLeft && avatarTexId != 0UL)
			{
				using (ui.Div($"{id}_av").Size(58f, 58f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.6f, isWinner ? CyberTokens.Gold : stripeCol)
					.Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
				{
					ui.Image($"{id}_avi", avatarTexId).Size(54f, 54f);
				}
			}
		}
	}

	private static void RenderStatPill(EgoUi ui, string id, string label, string value)
	{
		using (ui.Column(id).Grow(1f).Pad(7f, 8f).Gap(2f).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgSettingCard).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
		{
			ui.Label("l", label).FontSize(11.5f).Color(CyberTokens.TextMuted);
			ui.Label("v", value).Bold().FontSize(15.5f).Color(CyberTokens.TextPrimary);
		}
	}
}
