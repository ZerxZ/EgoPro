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
	private static EgoColor BorderGold => CyberTokens.Gold;
	private static EgoColor ColorSelf => CyberTokens.CyanBright;
	private static EgoColor ColorOpp => CyberTokens.Danger;
	private static EgoColor ColorLime => CyberTokens.LimeBright;
	private static EgoColor PrimaryBtnBorder => CyberTokens.LimeBright;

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
		float slideX = ui.Input.ReducedMotion
			? 0f
			: ((1f - inEase) * (s.TurnBannerIsSelf ? -160f : 160f) + (1f - outEase) * (s.TurnBannerIsSelf ? 140f : -140f));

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
						? ViewText.Format("ui.duel.duel_hud_flow_overlays.turn_change_banner.main_title", ("actor_tag", actorTag))
						: (s.TurnBannerIsSelf
							? ViewText.Format("ui.duel.duel_hud_flow_overlays.turn_change_banner.main_title.2", ("value", $"{(s.IsTagDuel ? actorTag : "")}"))
							: ViewText.Format("ui.duel.duel_hud_flow_overlays.turn_change_banner.main_title.3", ("value", $"{(s.IsTagDuel ? actorTag : "")}")));
					string subTitle = !string.IsNullOrWhiteSpace(s.TurnBannerSubOverride)
						? s.TurnBannerSubOverride
						: (isTeammate
							? ViewText.Get("ui.duel.duel_hud_flow_overlays.turn_change_banner.sub_title")
							: (s.TurnBannerIsSelf ? ViewText.Get("ui.duel.duel_hud_flow_overlays.turn_change_banner.sub_title.2") : ViewText.Get("ui.duel.duel_hud_flow_overlays.turn_change_banner.sub_title.3")));
					if (s.IsSpectator)
					{
						mainTitle = ViewText.Format("duel.watch.turn", ("team", SpectatorLabels.Team(s.TurnBannerIsSelf)));
						subTitle = ViewText.Get(s.IsTagDuel ? "duel.watch.tag" : "duel.watch.single");
					}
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

		EgoEdges sa = ui.Input.SafeArea;
		float usableW = MathF.Max(320f, vpW - sa.Left - sa.Right - 28f);
		float usableH = MathF.Max(220f, vpH - sa.Top - sa.Bottom - 24f);
		float mw = MathF.Min(650f, usableW);
		float mh = MathF.Min(296f, usableH);

		using (ui.Column("rps_result_card")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.45f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(14f, 18f).Gap(10f).ZIndex(92)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.FromFloats(0.04f, 0.06f, 0.12f, 0.96f * alpha))
			.Border(2.5f, EgoColor.FromFloats(panelBorder.Rf, panelBorder.Gf, panelBorder.Bf, alpha))
			.Radius(14f).Chamfer(0f, 20f, 0f, 20f).Shadow(0f, 16f, 36f))
		{
			ui.Label("rps_hdr", ViewText.Format("ui.duel.duel_hud_flow_overlays.rps_result_overlay.rps_hdr", ("rps_result_round", s.RpsResultRound))).Bold().FontSize(15f)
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
		string crest = hand switch { 1 => ViewText.Get("ui.duel.duel_hud_flow_overlays.rps_hand_tile.crest"), 2 => ViewText.Get("ui.duel.duel_hud_flow_overlays.rps_hand_tile.crest.2"), 3 => ViewText.Get("ui.duel.duel_hud_flow_overlays.rps_hand_tile.crest.3"), _ => "?" };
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
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		int count = Math.Min(8, s.RevealCards.Count);
		int perRow = Math.Min(5, count);
		float maxW = MathF.Max(320f, vpW - sa.Left - sa.Right - 48f);
		float mw = Math.Clamp(perRow * 144f + 84f, MathF.Min(440f, maxW), MathF.Min(860f, maxW));
		float topY = sa.Top + (s.ActiveChains.Count > 0 ? 112f : 68f);

		if (s.RevealToastHold)
		{
			using (var scrim = ui.Div("rv_hold_scrim")
				.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(81)
				.Bg(CyberTokens.BackdropDim.WithAlpha(0.26f)).CapturePointer().Interactive())
			{
				if (scrim.Clicked())
				{
					s.RevealToastHold = false;
					s.RevealToastTimer = 0f;
					cb.EmitHudAction("dismiss_reveal_hold");
				}
			}
		}

		using (ui.Column("reveal_toast")
			.Position(EgoPosition.Fixed).Inset(topY, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Width(mw).Pad(0f).Gap(0f).ZIndex(82)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(s.RevealToastHold ? 2f : 1.5f, s.RevealToastHold ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
			.Chamfer(10f, 10f, 10f, 10f).Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			EgoColor hdrBg = CyberTokens.BgHeaderBar;
			EgoColor titleCol = (s.RevealToastHold ? CyberTokens.LimeBright : CyberTokens.Gold).EnsureReadableOn(hdrBg, 4.5f);
			using (ui.Row("rv_hdr").Width(mw).Pad(9f, 16f).Gap(8f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(hdrBg))
			{
				ui.Label("rv_title", s.RevealToastTitle).Bold().FontSize(15.5f).Color(titleCol).Grow(1f);
				if (s.RevealToastHold)
				{
					if (CyberPrimitives.ChamferSlashButton(ui, "rv_ack", ViewText.Get("ui.duel.duel_hud_flow_overlays.reveal_toast.rv_ack"), 186f, 34f, primary: true, fontSize: 13f, icon: CyberIcon.Check, keyHint: "Enter"))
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
					ui.Label("rv_hint", ViewText.Get("ui.duel.duel_hud_flow_overlays.reveal_toast.rv_hint"))
						.FontSize(12f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f)).Shrink(0f);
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
									ui.Image("rv_img", item.TextureId).Size(w, h);
							}
							ui.Label("rv_name", item.Name).Bold().Width(118f).FontSize(12.5f).Color(EgoColor.White);
							if ((tile.ContainsPointer() || tile.Clicked()) && item.CardData.Count > 0)
							{
								s.InspectorOverviewMode = false;
								if (vpW >= 960f || tile.Clicked())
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

		bool watching = s.IsSpectator;
		string sideA = watching ? SpectatorLabels.Team(true) : s.SelfName;
		string sideB = watching ? SpectatorLabels.Team(false) : s.OppName;
		bool isDraw = s.DuelResultDraw;
		bool won = !isDraw && s.DuelResultWon;
		EgoColor heroCol = isDraw
			? CyberTokens.SilverBorder
			: (won ? CyberTokens.CyanBright : CyberTokens.CrimsonStripe);
		EgoColor heroGlow = isDraw
			? EgoColor.FromRgba(180, 198, 224, 110)
			: (won ? CyberTokens.CyanGlow : EgoColor.FromRgba(235, 52, 72, 140));
		string heroWord = isDraw ? "DRAW" : (won ? "VICTORY" : "DEFEAT");
		string heroCn = isDraw ? ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.hero_cn") : (won ? ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.hero_cn.2") : ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.hero_cn.3"));

		if (watching)
		{
			heroWord = ViewText.Get(s.IsTagDuel ? "duel.watch.tag" : "duel.watch.single");
			heroCn = isDraw ? ViewText.Get("duel.watch.draw")
				: ViewText.Format("duel.watch.victory", ("team", won ? sideA : sideB));
		}

		string rawReason = (s.DuelResultReason ?? "").Trim();
		bool isGenericResult = string.IsNullOrWhiteSpace(rawReason)
			|| rawReason.Equals("Victory", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Defeat", StringComparison.OrdinalIgnoreCase)
			|| rawReason.Equals("Draw", StringComparison.OrdinalIgnoreCase);
		string subline = !isGenericResult
			? rawReason
			: (isDraw
				? ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.subline")
				: (won ? ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.subline.2") : ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.subline.3")));

		EgoEdges sa = ui.Input.SafeArea;
		bool compactH = vpH < 520f;
		float mw = MathF.Min(760f, MathF.Max(340f, vpW - 36f - sa.Left - sa.Right));
		float mh = MathF.Min(compactH ? vpH - 24f - sa.Top - sa.Bottom : 496f, vpH - 28f - sa.Top - sa.Bottom);
		EgoColor heroTextCol = heroCol.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f);

		using (ui.Column("duel_result_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(compactH ? 12f : 22f, compactH ? 16f : 26f).Gap(compactH ? 8f : 14f).ZIndex(97)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.6f, heroCol).Chamfer(16f, 16f, 16f, 16f)
			.Shadow(0f, 18f, 44f, heroGlow).CapturePointer())
		{
			using (ui.Scroll("res_scroll").Grow(1f).Width(mw - (compactH ? 32f : 52f)).Gap(compactH ? 8f : 14f).Align(EgoAlign.Center))
			{
				float innerW = mw - (compactH ? 40f : 60f);
				// Hero Typography Header
				using (ui.Column("res_hero").Width(innerW).Gap(compactH ? 2f : 4f).Shrink(0f).Align(EgoAlign.Center))
				{
					ui.Label("res_en", heroWord).Bold().FontSize(compactH ? 32f : 50f).Color(CyberTokens.TextPrimary);
					ui.Label("res_cn", $"✦ {heroCn} ✦").Bold().FontSize(compactH ? 14f : 16f).Color(heroTextCol);
					if (!watching || !isDraw) ui.Label("res_sub", subline).FontSize(compactH ? 12.2f : 13.8f).Color(CyberTokens.TextMuted);
				}

				CyberPrimitives.CyanGlowDivider(ui, "res_div", innerW);

				// Chamfered Duelist Plates (Player Left Cyan vs Opponent Right Crimson + Winner Crown!)
				float plateW = MathF.Max(150f, (innerW - 56f) * 0.5f);
				using (ui.Row("res_lp_row").Width(innerW).Gap(compactH ? 10f : 16f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					RenderResultDuelistPlate(
						ui, "res_self", sideA, s.PlayerAvatarTexId, s.DuelResultSelfLp,
						CyberTokens.CyanBright, isWinner: won, isLeft: true, plateW, compactH);

					ui.Label("res_vs", "VS").Bold().FontSize(compactH ? 15f : 18f).Color(CyberTokens.Gold.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f));

					RenderResultDuelistPlate(
						ui, "res_opp", sideB, s.Opp1AvatarTexId, s.DuelResultOppLp,
						CyberTokens.CrimsonStripe, isWinner: !isDraw && !won, isLeft: false, plateW, compactH);
				}

				// Compact Match Stat Pills
				using (ui.Row("res_stats").Width(innerW).Gap(8f).Shrink(0f).Justify(EgoJustify.Center))
				{
					RenderStatPill(ui, "st_t", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.st_t"), $"{s.DuelResultTurns}");
					RenderStatPill(ui, "st_s", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.st_s"), $"{s.DuelResultSummons}");
					RenderStatPill(ui, "st_c", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.st_c"), $"{s.DuelResultChains}");
					RenderStatPill(ui, "st_a", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.st_a"), $"{s.DuelResultAttacks}");
					if (s.HasExternalEraScript && !watching)
						RenderStatPill(ui, "st_f", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.st_f"), $"♥{s.DuelResultAriaFavor}");
				}

				// Bottom Chamfered Slash CTA Row
				using (ui.Row("res_btns").Width(innerW).Wrap().Gap(10f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (s.IsWorldDuel)
					{
						string backTxt = s.IsDungeonTowerDuel ? ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.back_txt") : ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.back_txt.2");
						if (CyberPrimitives.ChamferSlashButton(ui, "res_world_back", backTxt, 186f, compactH ? 38f : 44f, primary: true, fontSize: compactH ? 13.5f : 15f, icon: CyberIcon.ArrowLeft))
						{
							s.DuelResultOpen = false;
							cb.EmitHudAction("open_main_lobby");
						}
						if (CyberPrimitives.OvalPillButton(ui, "res_view", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_view"), 108f, compactH ? 36f : 40f, fontSize: 13f, icon: CyberIcon.Eye))
						{
							s.DuelResultOpen = false;
						}
					}
					else
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "res_rematch", ViewText.Get(watching ? "duel.watch.again" : "ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_rematch"), watching ? 126f : 156f, compactH ? 38f : 44f, primary: true, fontSize: compactH ? 13.5f : 15f, icon: CyberIcon.RefreshCw))
						{
							s.DuelResultOpen = false;
							cb.EmitHudAction(watching ? "rematch_spectate" : "rematch");
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "res_decks", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_decks"), 174f, compactH ? 36f : 42f, primary: false, fontSize: compactH ? 13f : 14f, icon: CyberIcon.Settings))
						{
							s.DuelResultOpen = false;
							s.SettingsOpen = true;
						}
						if (CyberPrimitives.OvalPillButton(ui, "res_spec", ViewText.Get(watching ? "duel.watch.play" : "ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_spec"), 98f, compactH ? 36f : 40f, borderOverride: CyberTokens.CyanRule, fontSize: 13f, icon: watching ? CyberIcon.Swords : CyberIcon.Eye))
						{
							s.DuelResultOpen = false;
							cb.EmitHudAction(watching ? "rematch" : "rematch_spectate");
						}
						if (CyberPrimitives.OvalPillButton(ui, "res_lobby", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_lobby"), 98f, compactH ? 36f : 40f, borderOverride: CyberTokens.Gold, fontSize: 13f, icon: CyberIcon.Home))
						{
							s.DuelResultOpen = false;
							cb.EmitHudAction("open_main_lobby");
						}
						if (CyberPrimitives.OvalPillButton(ui, "res_view", ViewText.Get("ui.duel.duel_hud_flow_overlays.duel_result_overlay.res_view"), 98f, compactH ? 36f : 40f, fontSize: 13f, icon: CyberIcon.Eye))
						{
							s.DuelResultOpen = false;
						}
					}
				}
			}
		}

		// Bottom-Right Floating Circular Duel Log Button right over the Result Screen!
		using (ui.Row("res_log_fab")
			.Position(EgoPosition.Fixed).Inset(vpH - 68f - sa.Bottom, vpW - 68f - sa.Right).Size(52f, 52f).ZIndex(98))
		{
			if (CyberPrimitives.CircleIconOrb(ui, "res_log_btn", CyberIcon.ScrollText, 50f, activeLime: s.LogOpen, iconSize: 22f))
				s.LogOpen = !s.LogOpen;
		}
	}

	private static void RenderResultDuelistPlate(
		EgoUi ui, string id, string name, ulong avatarTexId, int finalLp,
		EgoColor stripeCol, bool isWinner, bool isLeft, float width, bool compact = false)
	{
		float avSz = compact ? 40f : 54f;
		EgoColor winCol = CyberTokens.Gold.EnsureReadableOn(CyberTokens.BgSettingCard, 4.5f);
		EgoColor lpCol = isWinner
			? CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgSettingCard, 4.5f)
			: CyberTokens.TextPrimary;

		using (ui.Row(id).Width(width).Pad(compact ? 7f : 10f, compact ? 10f : 12f).Gap(compact ? 8f : 10f).Align(EgoAlign.Center)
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
				using (ui.Div($"{id}_av").Size(avSz + 4f, avSz + 4f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.6f, isWinner ? CyberTokens.Gold : stripeCol)
					.Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
				{
					ui.Image($"{id}_avi", avatarTexId).Size(avSz, avSz);
				}
			}

			using (ui.Column($"{id}_info").Grow(1f).Gap(2f).Align(isLeft ? EgoAlign.Start : EgoAlign.End))
			{
				if (isWinner)
				{
					using (ui.Row($"{id}_win_r").Gap(5f).Align(EgoAlign.Center))
					{
						CyberIcons.Render(ui, $"{id}_win_ic", CyberIcon.Crown, 14f, winCol);
						ui.Label($"{id}_win", "WINNER").Bold().FontSize(11.5f).Color(winCol).NoWrap();
					}
				}
				ui.Label($"{id}_n", name).Bold().FontSize(compact ? 13f : 14.5f).Color(CyberTokens.TextPrimary);
				ui.Label($"{id}_lp", $"LP {finalLp}").Bold().FontSize(compact ? 18f : 22f).Color(lpCol).NoWrap();
			}

			if (!isLeft && avatarTexId != 0UL)
			{
				using (ui.Div($"{id}_av").Size(avSz + 4f, avSz + 4f).Pad(2f).Shrink(0f)
					.Bg(CyberTokens.BgBlackBtn).Border(1.6f, isWinner ? CyberTokens.Gold : stripeCol)
					.Chamfer(10f, 10f, 10f, 10f).Overflow(EgoOverflow.Hidden))
				{
					ui.Image($"{id}_avi", avatarTexId).Size(avSz, avSz);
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
