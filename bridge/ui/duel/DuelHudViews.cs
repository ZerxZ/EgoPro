using EgoGui.Core;
using EgoGui.Widgets;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Modular, composable <see cref="EgoUi"/> view components for the Duel HUD.
/// Replaces the old 864-line monolithic DuelHudEgoUiHost draw logic with focused, readable functions.
/// </summary>
public static class DuelHudViews
{
	private static readonly EgoColor BgGlass = EgoColor.FromRgba(12, 18, 30, 236);
	private static readonly EgoColor BgCard = EgoColor.FromRgba(26, 38, 58, 244);
	private static readonly EgoColor BtnSurface = EgoColor.FromHex("#2A3E5E");
	private static readonly EgoColor BtnBorder = EgoColor.FromHex("#729DD4");
	private static readonly EgoColor PrimaryBtnBg = EgoColor.FromHex("#145C6E");
	private static readonly EgoColor PrimaryBtnBorder = EgoColor.FromHex("#6FF2C6");
	private static readonly EgoColor ColorLime = EgoColor.FromHex("#E2FF70");
	private static readonly EgoColor BorderCyan = EgoColor.FromHex("#4EA8DE");
	private static readonly EgoColor BorderGold = EgoColor.FromHex("#E9C46A");
	private static readonly EgoColor ColorSelf = EgoColor.FromHex("#56CFE1");
	private static readonly EgoColor ColorOpp = EgoColor.FromHex("#F4845F");
	private static readonly EgoColor ColorHeal = EgoColor.FromHex("#52B788");
	private static readonly EgoColor ColorMuted = EgoColor.FromHex("#A8BCD8");

	public readonly record struct Callbacks(
		Action<string> EmitHudAction,
		Action<int, int> SubmitSingle,
		Action<int, IReadOnlyCollection<int>> SubmitMulti,
		Action<string, string, bool> StartDuel,
		Action<Godot.Collections.Dictionary> InspectCard,
		Action<string> HoverPromptZone);

	public static void RenderAll(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		RenderDamageFrame(ui, s);
		RenderCornerChrome(ui, s, in cb);
		RenderFlankOrbs(ui, s, in cb);
		RenderBottomHud(ui, s, in cb);
		RenderChainStackOverlay(ui, s);
		RenderStepBanner(ui, s);
		DuelHudFlowOverlays.RenderTurnChangeBanner(ui, s);
		DuelHudFlowOverlays.RenderRpsResultOverlay(ui, s);
		DuelHudPrompts.RenderSummonCutIn(ui, s);
		DuelHudFlowOverlays.RenderBattleCallout(ui, s);
		DuelHudFlowOverlays.RenderRevealToast(ui, s, in cb);
		RenderOpponentWaitingPill(ui, s);
		RenderBoardPromptBar(ui, s, in cb);

		if (s.InspectorSlide01 > 0.02f) RenderInspectorDrawer(ui, s, in cb);
		if (s.PileSlide01 > 0.02f) RenderCardListDrawer(ui, s, in cb);
		if (s.LogSlide01 > 0.02f) RenderLogDrawer(ui, s, in cb);
		if (s.ContextVisible) RenderContextMenu(ui, s, in cb);
		if (s.PhaseModalOpen) RenderPhaseModal(ui, s, in cb);
		if (s.ModalOpen) DuelHudPrompts.RenderDecisionModal(ui, s, in cb);
		if (s.SettingsOpen) RenderSettingsModal(ui, s, in cb);
		if (s.AndroidPermissionModalOpen) RenderAndroidPermissionModal(ui, s, in cb);
		if (s.CardDetailLightboxOpen) RenderCardDetailLightbox(ui, s);
		if (s.DuelResultOpen) DuelHudFlowOverlays.RenderDuelResultOverlay(ui, s, in cb);
		if (s.HoverTooltipVisible) RenderHoverTooltip(ui, s);
	}

	/// <summary>
	/// MDPro3 DamageFrame: crimson/heal screen-edge border flash on self LP change + low-LP warning pulse.
	/// </summary>
	private static void RenderDamageFrame(EgoUi ui, DuelHudState s)
	{
		float alpha = 0f;
		EgoColor col = EgoColor.FromRgba(235, 42, 42, 0);

		if (s.DamageFlashTimer > 0f)
		{
			float norm = Math.Clamp(s.DamageFlashTimer / 0.65f, 0f, 1f);
			alpha = norm * norm * 0.72f * s.DamageFlashIntensity;
			col = s.DamageFlashHeal
				? EgoColor.FromFloats(0.22f, 0.86f, 0.68f, alpha)
				: EgoColor.FromFloats(0.95f, 0.16f, 0.18f, alpha);
		}
		else if (s.SelfLpTarget > 0 && s.SelfLpTarget <= Math.Max(2000, s.StartLp / 4))
		{
			alpha = 0.18f + 0.16f * MathF.Abs(MathF.Sin(s.LowLpPulseClock));
			col = EgoColor.FromFloats(0.92f, 0.14f, 0.18f, alpha);
		}

		if (alpha <= 0.01f) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float thickness = s.DamageFlashTimer > 0f ? 14f : 8f;
		using (ui.Div("dmg_frame")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Border(thickness, col).ZIndex(10))
		{
		}
	}

	/// <summary>
	/// Subtle waiting pill at top center while Opponent OR 2v2 Partner AI is acting (stays 100% open during human player turns!).
	/// </summary>
	private static void RenderOpponentWaitingPill(EgoUi ui, DuelHudState s)
	{
		bool isPartnerTurn = s.IsTagDuel && s.IsSelfTurn && string.Equals(s.CurrentTurnRelation, "teammate", StringComparison.OrdinalIgnoreCase);
		bool isOppTurn = !s.IsSelfTurn;
		if ((!isOppTurn && !isPartnerTurn) || s.HasPendingAction || s.BannerTimer > 0f || s.TurnBannerTimer > 0f || s.RevealToastTimer > 0f || s.BoardPromptVisible || s.ModalOpen || s.DuelResultOpen)
			return;

		float vpW = ui.Input.ViewportSize.X;
		float topY = s.ActiveChains.Count > 0 ? 60f : 12f;
		float pulse = 0.68f + 0.32f * MathF.Abs(MathF.Sin(s.WaitingPulseClock));
		int dots = ((int)(s.WaitingPulseClock * 1.4f)) % 3 + 1;
		string waitTxt;
		EgoColor pillBg;
		EgoColor pillBorder;
		EgoColor pillText;

		if (isPartnerTurn)
		{
			string pname = string.IsNullOrWhiteSpace(s.PartnerName) ? "搭档" : s.PartnerName;
			waitTxt = $"✦ {pname} 行动中{new string('.', dots)}";
			pillBg = EgoColor.FromFloats(0.05f, 0.22f, 0.20f, 0.88f);
			pillBorder = EgoColor.FromFloats(0.26f, 0.88f, 0.72f, pulse);
			pillText = EgoColor.FromHex("#C8FFF0");
		}
		else
		{
			string ename = (s.IsTagDuel && !string.IsNullOrWhiteSpace(s.ActiveActorName)) ? s.ActiveActorName : "对手";
			waitTxt = $"◆ {ename} 操作中{new string('.', dots)}";
			pillBg = EgoColor.FromFloats(0.20f, 0.08f, 0.10f, 0.86f);
			pillBorder = EgoColor.FromFloats(0.96f, 0.44f, 0.36f, pulse);
			pillText = EgoColor.FromHex("#FFD6C8");
		}

		float wWait = s.IsTagDuel ? 344f : 284f;
		using (ui.Row("opp_wait_pill")
			.Position(EgoPosition.Fixed).Inset(topY, (vpW - wWait) * 0.5f).Width(wWait).Height(34f).Pad(4f, 14f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(35)
			.Bg(pillBg).Border(1.4f, pillBorder).Radius(16f))
		{
			ui.Label("ow_txt", waitTxt).Bold().FontSize(13f).Color(pillText);
		}
	}

	/// <summary>
	/// MDPro3 PlaceCount floating cursor tooltip when hovering Deck / Extra / Graveyard / Banished.
	/// </summary>
	private static void RenderHoverTooltip(EgoUi ui, DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float x = Math.Clamp(s.HoverTooltipPos.X + 16f, 12f, MathF.Max(12f, vpW - 320f));
		float y = Math.Clamp(s.HoverTooltipPos.Y - 38f, 18f, MathF.Max(18f, vpH - 52f));

		using (ui.Row("place_tooltip")
			.Position(EgoPosition.Fixed).Inset(y, x).Height(34f).Pad(5f, 12f).ZIndex(99)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(10, 16, 28, 240)).Border(1.2f, BorderGold).Radius(7f))
		{
			ui.Label("pt_txt", s.HoverTooltipText).FontSize(12.5f).Color(BorderGold);
		}
	}

	/// <summary>
	/// Spacious Master Duel / MDPro3 top corners ONLY (zero top-center clutter!):
	/// Top-Left = compact circular utility controls (Settings / 3D-2D / Inspector);
	/// Top-Right = Opponent Nameplate + large high-contrast LP bar (mirror of Bottom-Left Player LP).
	/// </summary>
	private static void RenderCornerChrome(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;

		// Top-Left minimal icon/pill cluster (matches real MD top-left gear corner + Android notch safe area!)
		using (ui.Row("tl_tools")
			.Position(EgoPosition.Fixed).Inset(10f + s.SafeTop, 12f + s.SafeLeft).Height(46f).Gap(8f)
			.Align(EgoAlign.Center).ZIndex(42))
		{
			if (ui.Button("btn_set", "设置").Bold().FontSize(15.5f)
				.Bg(EgoColor.FromRgba(14, 22, 36, 232)).Border(1.6f, BorderCyan).Color(EgoColor.FromHex("#EAF4FF")).Pad(10f).Radius(20f).Clicked())
				s.SettingsOpen = !s.SettingsOpen;
			if (ui.Button("btn_deck_ed", "卡组").Bold().FontSize(15.5f)
				.Bg(EgoColor.FromRgba(20, 38, 60, 232)).Border(1.6f, BorderGold).Color(BorderGold).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("open_deck_editor");
			if (ui.Button("btn_view", s.Is2DView ? "2D" : "3D").Bold().FontSize(15.5f)
				.Bg(s.Is2DView ? EgoColor.FromHex("#1A6B64") : EgoColor.FromRgba(18, 34, 54, 232))
				.Border(1.5f, s.Is2DView ? EgoColor.FromHex("#6FF2D8") : BtnBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("toggle_view_2d");
			if (ui.Button("btn_insp", s.InspectorOpen ? "关详情" : "详情").Bold().FontSize(15f)
				.Bg(s.InspectorOpen ? EgoColor.FromHex("#244E78") : EgoColor.FromRgba(14, 22, 36, 224))
				.Border(1.5f, s.InspectorOpen ? ColorSelf : BtnBorder).Color(EgoColor.FromHex("#DCEBFC")).Pad(10f).Radius(20f).Clicked())
				s.InspectorOpen = !s.InspectorOpen;
			if (s.IsSolitaireHandTest)
			{
				if (ui.Button("btn_sol_ret", "← 返回卡组编辑").Bold().FontSize(15f)
					.Bg(EgoColor.FromHex("#145C6E")).Border(1.7f, EgoColor.FromHex("#6FF2C6")).Color(EgoColor.FromHex("#6FF2C6")).Pad(10f).Radius(20f).Clicked())
					cb.EmitHudAction("return_to_deck_editor");
				if (ui.Button("btn_sol_re", "重洗试手").Bold().FontSize(15f)
					.Bg(EgoColor.FromHex("#2A4268")).Border(1.5f, BorderGold).Color(BorderGold).Pad(10f).Radius(20f).Clicked())
					cb.EmitHudAction("restart_solitaire");
			}
			else if (s.IsTagDuel)
			{
				using (ui.Row("tl_tag_badge").Pad(5f, 11f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(18, 66, 58, 236)).Border(1.5f, EgoColor.FromHex("#5AE0C8")).Radius(15f))
				{
					ui.Label("tl_tag_txt", "2v2 TAG").Bold().FontSize(13f).Color(ColorLime);
				}
			}
		}

		// Top-Right Opponent Plate(s):
		// 1v1 = single framed avatar plate;
		// 2v2 = TWO stacked overlapping front/back plates with smooth curved depth-swap transition when active enemy changes!
		float maxLp = MathF.Max(1f, s.StartLp);
		if (s.IsTagDuel)
		{
			float p = Math.Clamp(s.OppTagActiveAnim01, 0f, 1f);
			float ease = p * p * (3f - 2f * p);
			float arc = MathF.Sin(p * MathF.PI);
			float flash = Math.Clamp(s.OppTagSwapFlashTimer / 0.65f, 0f, 1f);

			// Always draw BACK card FIRST, FRONT card SECOND so the active foreground card ALWAYS overlaps cleanly in front!
			void DrawOpp0() => RenderDuelistCornerPlate(
				ui, "opp_p0", isSelfSide: false, depth01: ease, swingX: arc * 26f,
				swapFlash01: ease < 0.5f ? flash : 0f,
				duelistName: ShortDuelistName(s.OppName),
				roleTag: ease < 0.5f ? "执子" : "待机",
				avatarTexId: s.Opp1AvatarTexId,
				accentColor: ColorOpp,
				lpBarColor: ColorOpp,
				lpDisplay: s.OppLpDisplay, maxLp: maxLp,
				lpDeltaText: s.OppLpDeltaText, lpDeltaHeal: s.OppLpDeltaHeal, lpDeltaTimer: s.OppLpDeltaTimer,
				isTurnHighlighted: !s.IsSelfTurn && ease < 0.5f,
				s: s);

			void DrawOpp1() => RenderDuelistCornerPlate(
				ui, "opp_p1", isSelfSide: false, depth01: 1f - ease, swingX: -arc * 34f,
				swapFlash01: (1f - ease) <= 0.5f ? flash : 0f,
				duelistName: ShortDuelistName(s.Opp2Name),
				roleTag: (1f - ease) <= 0.5f ? "执子" : "待机",
				avatarTexId: s.Opp2AvatarTexId,
				accentColor: EgoColor.FromHex("#D46CF0"),
				lpBarColor: EgoColor.FromHex("#D46CF0"),
				lpDisplay: s.OppLpDisplay, maxLp: maxLp,
				lpDeltaText: s.OppLpDeltaText, lpDeltaHeal: s.OppLpDeltaHeal, lpDeltaTimer: s.OppLpDeltaTimer,
				isTurnHighlighted: !s.IsSelfTurn && (1f - ease) <= 0.5f,
				s: s);

			if (ease < 0.5f) { DrawOpp1(); DrawOpp0(); }
			else { DrawOpp0(); DrawOpp1(); }
		}
		else
		{
			RenderDuelistCornerPlate(
				ui, "opp_plate", isSelfSide: false, depth01: 0f, swingX: 0f, swapFlash01: 0f,
				duelistName: s.OppName,
				roleTag: "",
				avatarTexId: s.Opp1AvatarTexId,
				accentColor: ColorOpp,
				lpBarColor: ColorOpp,
				lpDisplay: s.OppLpDisplay, maxLp: maxLp,
				lpDeltaText: s.OppLpDeltaText, lpDeltaHeal: s.OppLpDeltaHeal, lpDeltaTimer: s.OppLpDeltaTimer,
				isTurnHighlighted: !s.IsSelfTurn,
				s: s);
		}
	}

	private static void RenderDuelistCornerPlate(
		EgoUi ui,
		string plateId,
		bool isSelfSide,
		float depth01,
		float swingX,
		float swapFlash01,
		string duelistName,
		string roleTag,
		ulong avatarTexId,
		EgoColor accentColor,
		EgoColor lpBarColor,
		float lpDisplay,
		float maxLp,
		string lpDeltaText,
		bool lpDeltaHeal,
		float lpDeltaTimer,
		bool isTurnHighlighted,
		DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		float d = Math.Clamp(depth01, 0f, 1f);
		bool isFront = d < 0.5f;

		// Smooth perspective size & stacked depth offset (front card floats cleanly in front of back standby card + safe area)
		bool compactW = vpW < 1280f;
		float plateW = Lerp(compactW ? 336f : 384f, compactW ? 306f : 346f, d);
		float plateH = Lerp(78f, 64f, d);
		float leftX = isSelfSide
			? Lerp(12f + s.SafeLeft, 28f + s.SafeLeft, d) + swingX
			: vpW - plateW - Lerp(12f + s.SafeRight, 28f + s.SafeRight, d) + swingX;
		float topY = isSelfSide
			? Lerp(vpH - 86f - s.SafeBottom, vpH - 130f - s.SafeBottom, d)
			: Lerp(10f + s.SafeTop, 62f + s.SafeTop, d);
		int zIndex = isFront ? 43 : 41;

		// Visual depth separation: front = deep luminous glass + drop shadow; back = crisp recessed slate card tucked behind
		float bgAlpha = Lerp(0.95f, 0.88f, d);
		EgoColor plateBg = isFront
			? EgoColor.FromFloats(0.03f + swapFlash01 * 0.06f, 0.05f + swapFlash01 * 0.08f, 0.09f + swapFlash01 * 0.08f, bgAlpha)
			: EgoColor.FromFloats(0.05f, 0.07f, 0.12f, bgAlpha);
		EgoColor plateBorder = isFront
			? (swapFlash01 > 0.08f
				? LerpColor(accentColor, ColorLime, swapFlash01)
				: (isTurnHighlighted ? LerpColor(accentColor, ColorLime, 0.35f) : accentColor))
			: EgoColor.FromFloats(accentColor.Rf * 0.62f, accentColor.Gf * 0.62f, accentColor.Bf * 0.62f, 0.82f);
		float borderW = isFront ? (1.7f + swapFlash01 * 1.4f) : 1.2f;

		float avSize = MathF.Round(Lerp(50f, 30f, d));
		EgoAlign rowAlign = isFront ? EgoAlign.Center : (isSelfSide ? EgoAlign.Start : EgoAlign.End);
		float padV = isFront ? 6f : 5f;

		var plate = ui.Row(plateId)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(plateW).Height(plateH).Pad(padV, 11f).Gap(9f)
			.Align(rowAlign).ZIndex(zIndex)
			.Bg(plateBg).Border(borderW, plateBorder).Radius(8f)
			.Chamfer(isSelfSide ? 0f : 14f, isSelfSide ? 14f : 0f, 0f, 0f)
			.Shadow(0f, isFront ? 8f : 3f, isFront ? 22f : 10f)
			.CapturePointer();

		using (plate)
		{
			if (isSelfSide)
			{
				RenderInlineAvatarFrame(ui, plateId, avatarTexId, avSize, plateBorder, isFront && isTurnHighlighted, s);
			}

			using (ui.Column($"{plateId}_info").Grow(1f).Gap(isFront ? 3f : 0f))
			{
				using (ui.Row($"{plateId}_hdr").Gap(6f).Align(EgoAlign.Center))
				{
					if (!isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, accentColor);

					EgoColor nameCol = isFront
						? (isSelfSide ? EgoColor.FromHex("#E2F3FF") : EgoColor.FromHex("#FFE4DA"))
						: EgoColor.FromHex("#A8BCD6");
					ui.Label($"{plateId}_name", duelistName).Bold().FontSize(isFront ? 14f : 12.5f).Color(nameCol).Grow(1f);

					if (isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, accentColor);

					if (isFront && lpDeltaTimer > 0f)
						ui.Label($"{plateId}_delta", lpDeltaText).Bold().FontSize(13.5f).Color(lpDeltaHeal ? ColorHeal : EgoColor.FromHex("#FF6E6E"));
				}

				if (isFront)
				{
					using (ui.Row($"{plateId}_lp_row").Gap(7f).Align(EgoAlign.Center))
					{
						ui.Label($"{plateId}_lp_tag", "LP").Bold().FontSize(13.5f).Color(lpBarColor);
						ui.Label($"{plateId}_lp_num", $"{(int)MathF.Round(lpDisplay)}").Bold().FontSize(24.5f).Color(EgoColor.White).Grow(1f);
						ui.ProgressBar($"{plateId}_lp_bar", Math.Clamp(lpDisplay / maxLp, 0f, 1f)).Width(84f).Height(6f).Fill(lpBarColor);
					}
				}
			}

			if (!isSelfSide)
			{
				RenderInlineAvatarFrame(ui, plateId, avatarTexId, avSize, plateBorder, isFront && isTurnHighlighted, s);
			}
		}
	}

	private static void RenderInlineAvatarFrame(
		EgoUi ui, string id, ulong texId, float size, EgoColor borderCol, bool glowing, DuelHudState s)
	{
		using (var box = ui.Div($"av_box_{id}").Size(size + 4f, size + 4f).Pad(2f).Shrink(0f).Interactive()
			.Bg(EgoColor.FromRgba(6, 10, 18, 240)).Border(glowing ? 2.2f : 1.4f, glowing ? ColorLime : borderCol).Radius(7f))
		{
			if (texId != 0UL)
				ui.Image($"av_img_{id}", texId).Size(size, size);
			if (box.Clicked())
				s.SettingsOpen = true;
		}
	}

	private static void RenderRolePill(EgoUi ui, string id, string tag, bool isFront, EgoColor accent)
	{
		EgoColor pillBg = isFront
			? EgoColor.FromFloats(accent.Rf * 0.30f, accent.Gf * 0.30f, accent.Bf * 0.30f, 0.92f)
			: EgoColor.FromRgba(26, 36, 52, 210);
		EgoColor pillBd = isFront ? ColorLime : EgoColor.FromRgba(92, 114, 146, 175);
		EgoColor pillTxt = isFront ? ColorLime : EgoColor.FromHex("#9CB2CE");
		using (ui.Row(id).Pad(2f, 6f).Shrink(0f).Align(EgoAlign.Center).Bg(pillBg).Border(1f, pillBd).Radius(6f))
		{
			ui.Label(id + "_t", isFront ? $"★ {tag}" : tag).Bold().FontSize(10f).Color(pillTxt);
		}
	}

	private static float Lerp(float a, float b, float t) => a + (b - a) * t;

	private static EgoColor LerpColor(EgoColor a, EgoColor b, float t) => EgoColor.FromFloats(
		a.Rf + (b.Rf - a.Rf) * t,
		a.Gf + (b.Gf - a.Gf) * t,
		a.Bf + (b.Bf - a.Bf) * t,
		a.Af + (b.Af - a.Af) * t);

	private static string ShortDuelistName(string? name)
	{
		if (string.IsNullOrWhiteSpace(name)) return "决斗者";
		string s = name.Replace(" (WindBot)", "", StringComparison.OrdinalIgnoreCase)
			.Replace("(WindBot)", "", StringComparison.OrdinalIgnoreCase)
			.Trim();
		return s.Length > 12 ? s[..12] : s;
	}

	/// <summary>
	/// Iconic Master Duel / MDPro3 Mid-Flank Circular Phase Orb (right of board) + Circular Turn Timer Ring (left of board).
	/// Leaves top-center 100% open and sits cleanly between the 5 main columns and the slim side drawers!
	/// </summary>
	private static void RenderFlankOrbs(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		// Hide both mid-flank Timer & Turn/Phase orbs during 3D summon close-up cinematics so the monster & rings stay 100% unobstructed!
		if (s.HideFlankOrbs)
			return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float midY = vpH * 0.50f;

		// 1. Left-Flank Circular Turn Timer Ring (MDPro3 Timer_c001 style — default unlimited / hidden unless configured in Settings!)
		if (s.TurnTimerSeconds > 0 && s.RemainingTimeSeconds >= 0)
		{
			const float timerSz = 70f;
			float timerCenterX = MathF.Max(334f, vpW * 0.218f);
			bool lowTime = s.RemainingTimeSeconds <= 30;
			EgoColor ringCol = lowTime ? EgoColor.FromHex("#FF4E5B") : EgoColor.FromHex("#E6C05C");
			using (ui.Column("flank_timer")
				.Position(EgoPosition.Fixed).Inset(midY - timerSz * 0.5f, timerCenterX - timerSz * 0.5f)
				.Size(timerSz, timerSz).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(40)
				.Bg(EgoColor.FromRgba(8, 12, 20, 232)).Border(3.2f, ringCol).Radius(timerSz * 0.5f).Shadow(0f, 4f, 16f))
			{
				ui.Label("ft_sec", $"{s.RemainingTimeSeconds}").Bold().FontSize(22f)
					.Color(lowTime ? EgoColor.FromHex("#FF8A92") : EgoColor.White);
			}
		}

		// 2. Right-Flank Circular Gold-Bezel Phase Orb (Master Duel iconic "Turn N / Battle" button + P2 DMG STEP sub-phase clarity!)
		const float orbSz = 112f;
		float orbCenterX = vpW < 1380f
			? MathF.Min(vpW - 68f - s.SafeRight, vpW * 0.875f)
			: MathF.Min(vpW - 356f, vpW * 0.778f);
		bool canSwitchPhase = s.IsSelfTurn && s.PhaseTransitions.Count > 0 && !s.ModalOpen;
		bool isBattle = MatchesPhaseChip(s.Phase, "Battle");
		bool isDmgStep = s.Phase is "Damage" or "DamageCal";
		float pulse = canSwitchPhase ? (0.76f + 0.24f * MathF.Abs(MathF.Sin(s.WaitingPulseClock * 2.4f))) : 1f;

		EgoColor orbBg = !s.IsSelfTurn
			? EgoColor.FromRgba(92, 22, 34, 240)
			: (isDmgStep ? EgoColor.FromRgba(148, 42, 18, 246) : (isBattle ? EgoColor.FromRgba(124, 84, 16, 244) : EgoColor.FromRgba(18, 66, 118, 242)));
		EgoColor orbRim = !s.IsSelfTurn
			? EgoColor.FromHex("#E05A5A")
			: (canSwitchPhase
				? EgoColor.FromFloats(0.98f, 0.84f, 0.34f, pulse)
				: (isDmgStep ? EgoColor.FromHex("#FF6E5A") : (isBattle ? BorderGold : ColorSelf)));

		string phaseShort = s.Phase switch
		{
			"Draw" => "Draw",
			"Standby" => "Standby",
			"Main1" => "Main 1",
			"Main2" => "Main 2",
			"End" => "End",
			"BattleStep" => "⚔ 战步",
			"Damage" => "⚔ DMG",
			"DamageCal" => "💥 伤计",
			_ when isBattle => "Battle",
			_ => s.Phase,
		};

		using (var orbScope = ui.Column("flank_phase_orb")
			.Position(EgoPosition.Fixed).Inset(midY - orbSz * 0.5f, orbCenterX - orbSz * 0.5f)
			.Size(orbSz, orbSz).Pad(6f).Gap(1f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(42).Interactive()
			.Bg(orbBg).Border(canSwitchPhase ? 4.0f : 3.0f, orbRim).Radius(orbSz * 0.5f).Shadow(0f, 6f, 22f).CapturePointer())
		{
			ui.Label("orb_turn", $"Turn {s.TurnCount}").Bold().FontSize(13f)
				.Color(s.IsSelfTurn ? EgoColor.FromHex("#DDF4FF") : EgoColor.FromHex("#FFD6D6"));
			ui.Label("orb_phase", phaseShort).Bold().FontSize(18f)
				.Color(isBattle ? ColorLime : EgoColor.White);
			if (isDmgStep)
				ui.Label("orb_dmg", s.Phase == "DamageCal" ? "DMG CALC" : "DMG STEP").Bold().FontSize(10.5f).Color(EgoColor.FromHex("#FFD6A5"));
			else if (canSwitchPhase)
				ui.Label("orb_tip", "切换阶段").Bold().FontSize(11.5f).Color(BorderGold);

			if (orbScope.Clicked() && canSwitchPhase)
				s.PhaseModalOpen = !s.PhaseModalOpen;
		}

		// P1: YGOPro2-style 1-Click inline quick phase buttons right beneath the Phase Orb (zero blocking modal!)
		if (canSwitchPhase)
		{
			float stripW = 114f;
			float stripX = orbCenterX - stripW * 0.5f;
			float stripY = midY + orbSz * 0.5f + 8f;
			using (ui.Column("flank_phase_quick")
				.Position(EgoPosition.Fixed).Inset(stripY, stripX).Width(stripW).Pad(0f).Gap(5f).ZIndex(43))
			{
				(string Key, string Label, EgoColor Bg, EgoColor Bd)[] quickPhases =
				[
					("Battle", "⚔ 战阶", EgoColor.FromHex("#7B4B10"), BorderGold),
					("Main2", "▶ M2", EgoColor.FromHex("#1A557A"), BorderCyan),
					("End", "⏭ 结束", EgoColor.FromHex("#5C2438"), EgoColor.FromHex("#F4845F")),
				];
				foreach (var (pk, plbl, pbg, pbd) in quickPhases)
				{
					if (!s.PhaseTransitions.TryGetValue(pk, out int actIdx))
						continue;
					if (ui.Button($"qph_{pk}", plbl).Bold().FontSize(12.5f).Pad(5f)
						.Bg(pbg).Border(1.5f, pbd).Color(ColorLime).Clicked())
					{
						s.PhaseModalOpen = false;
						cb.SubmitSingle(s.PhasePromptId, actIdx);
					}
				}
			}
		}
	}

	private static void RenderBottomHud(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		// Bottom-Left Self Plate(s):
		// 1v1 = single framed avatar plate;
		// 2v2 = TWO stacked overlapping front/back plates (Player <-> Partner) with smooth curved depth-swap transition!
		float maxLp = MathF.Max(1f, s.StartLp);
		string selfTitle = s.HasExternalEraScript
			? $"{s.SelfName} [{s.PlayerGenderLabel}] · ♥{s.AriaFavor}"
			: $"{s.SelfName} [{s.PlayerGenderLabel}]";

		if (s.IsTagDuel)
		{
			float p = Math.Clamp(s.SelfTagActiveAnim01, 0f, 1f);
			float ease = p * p * (3f - 2f * p);
			float arc = MathF.Sin(p * MathF.PI);
			float flash = Math.Clamp(s.SelfTagSwapFlashTimer / 0.65f, 0f, 1f);

			// Always draw BACK card FIRST, FRONT card SECOND so the active foreground card ALWAYS overlaps cleanly in front!
			void DrawSelf0() => RenderDuelistCornerPlate(
				ui, "self_p0", isSelfSide: true, depth01: ease, swingX: -arc * 26f,
				swapFlash01: ease < 0.5f ? flash : 0f,
				duelistName: selfTitle,
				roleTag: ease < 0.5f ? "执子" : "待机",
				avatarTexId: s.PlayerAvatarTexId,
				accentColor: BorderCyan,
				lpBarColor: ColorSelf,
				lpDisplay: s.SelfLpDisplay, maxLp: maxLp,
				lpDeltaText: s.SelfLpDeltaText, lpDeltaHeal: s.SelfLpDeltaHeal, lpDeltaTimer: s.SelfLpDeltaTimer,
				isTurnHighlighted: s.IsSelfTurn && ease < 0.5f,
				s: s);

			void DrawSelf1() => RenderDuelistCornerPlate(
				ui, "self_p1", isSelfSide: true, depth01: 1f - ease, swingX: arc * 34f,
				swapFlash01: (1f - ease) <= 0.5f ? flash : 0f,
				duelistName: ShortDuelistName(s.PartnerName),
				roleTag: (1f - ease) <= 0.5f ? "搭档执子" : "搭档待机",
				avatarTexId: s.PartnerAvatarTexId,
				accentColor: EgoColor.FromHex("#3CD099"),
				lpBarColor: EgoColor.FromHex("#3CD099"),
				lpDisplay: s.SelfLpDisplay, maxLp: maxLp,
				lpDeltaText: s.SelfLpDeltaText, lpDeltaHeal: s.SelfLpDeltaHeal, lpDeltaTimer: s.SelfLpDeltaTimer,
				isTurnHighlighted: s.IsSelfTurn && (1f - ease) <= 0.5f,
				s: s);

			if (ease < 0.5f) { DrawSelf1(); DrawSelf0(); }
			else { DrawSelf0(); DrawSelf1(); }
		}
		else
		{
			RenderDuelistCornerPlate(
				ui, "self_plate", isSelfSide: true, depth01: 0f, swingX: 0f, swapFlash01: 0f,
				duelistName: selfTitle,
				roleTag: "",
				avatarTexId: s.PlayerAvatarTexId,
				accentColor: BorderCyan,
				lpBarColor: ColorSelf,
				lpDisplay: s.SelfLpDisplay, maxLp: maxLp,
				lpDeltaText: s.SelfLpDeltaText, lpDeltaHeal: s.SelfLpDeltaHeal, lpDeltaTimer: s.SelfLpDeltaTimer,
				isTurnHighlighted: s.IsSelfTurn,
				s: s);
		}

		// Contextual glowing actionable-pile chip ONLY when Extra/GY/Banished actually has an available activation!
		if (s.SelfExtraActionable || s.SelfGraveActionable || s.SelfBanishedActionable)
		{
			using (ui.Row("self_act_piles")
				.Position(EgoPosition.Fixed).Inset(vpH - 104f - s.SafeBottom, vpW - 440f - s.SafeRight).Width(428f).Height(32f).Gap(7f)
				.Justify(EgoJustify.End).Align(EgoAlign.Center).ZIndex(42))
			{
				if (s.SelfExtraActionable && ui.Button("act_ex", $"✦ 额外可发({s.SelfExtraCount})").Bold()
					.Bg(EgoColor.FromHex("#8F6416")).Border(1.4f, ColorLime).Color(ColorLime).FontSize(12f).Pad(5f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:EX");
				if (s.SelfGraveActionable && ui.Button("act_gy", $"✦ 墓地可发({s.SelfGraveCount})").Bold()
					.Bg(EgoColor.FromHex("#1D558F")).Border(1.4f, ColorLime).Color(ColorLime).FontSize(12f).Pad(5f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:GY");
				if (s.SelfBanishedActionable && ui.Button("act_ban", $"✦ 除外可发({s.SelfBanishedCount})").Bold()
					.Bg(EgoColor.FromHex("#8A2E6E")).Border(1.4f, ColorLime).Color(ColorLime).FontSize(12f).Pad(5f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:BAN");
			}
		}

		// Bottom-Right single clean row of circular/pill controls (real Master Duel bottom-right cluster + safe area!)
		float actRowW = MathF.Min(560f, vpW * 0.48f);
		using (ui.Row("bottom_actions")
			.Position(EgoPosition.Fixed).Inset(vpH - 68f - s.SafeBottom, vpW - actRowW - 12f - s.SafeRight).Width(actRowW).Height(58f).Gap(8f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center).ZIndex(42))
		{
			bool hasHoldOverride = !string.IsNullOrEmpty(s.ChainHoldOverride);
			EgoColor chainBg = hasHoldOverride
				? EgoColor.FromHex("#85222E")
				: s.ChainMode.ToLowerInvariant() switch
				{
					"on" => EgoColor.FromHex("#8F6416"),
					"off" => EgoColor.FromHex("#2E384B"),
					_ => EgoColor.FromHex("#14587A"),
				};
			EgoColor chainBorder = hasHoldOverride
				? EgoColor.FromHex("#FF7B85")
				: s.ChainMode.ToLowerInvariant() switch
				{
					"on" => BorderGold,
					"off" => EgoColor.FromHex("#7B8CA8"),
					_ => ColorSelf,
				};
			string chainLabel = hasHoldOverride ? s.ChainHoldOverride : s.ChainMode.ToUpperInvariant();
			if (ui.Button("btn_chain", chainLabel).Bold().FontSize(14.5f).Bg(chainBg).Border(1.8f, chainBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("cycle_chain");

			if (ui.Button("btn_log", s.LogOpen ? "关战报" : "战报").Bold().FontSize(14.5f)
				.Bg(s.LogOpen ? EgoColor.FromHex("#1C628F") : EgoColor.FromRgba(16, 28, 46, 236))
				.Border(1.6f, s.LogOpen ? ColorSelf : BtnBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
			{
				s.LogOpen = !s.LogOpen;
				if (s.LogOpen) s.PileModalOpen = false;
			}

			if (ui.Button("btn_spd", s.IsFast ? "2x" : "1x").Bold().FontSize(14.5f)
				.Bg(s.IsFast ? EgoColor.FromHex("#785518") : EgoColor.FromRgba(16, 28, 46, 236))
				.Border(1.5f, s.IsFast ? BorderGold : BtnBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("toggle_speed");

			if (ui.Button("btn_auto", "托管").Bold().FontSize(14.5f)
				.Bg(EgoColor.FromRgba(16, 28, 46, 236)).Border(1.5f, BtnBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("auto_step");

			if (s.HasExternalEraScript && ui.Button("btn_talk", "伙伴").Bold().FontSize(14.5f)
				.Bg(EgoColor.FromHex("#5C3878")).Border(1.5f, EgoColor.FromHex("#C896F0")).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("gal_talk");

			if (ui.Button("btn_pause", s.IsPaused ? "继续" : "暂停").Bold().FontSize(14.5f)
				.Bg(s.IsPaused ? PrimaryBtnBg : EgoColor.FromRgba(16, 28, 46, 236))
				.Border(1.5f, s.IsPaused ? PrimaryBtnBorder : BtnBorder).Color(EgoColor.White).Pad(10f).Radius(20f).Clicked())
				cb.EmitHudAction("toggle_pause");
		}
	}

	private static void RenderChainStackOverlay(EgoUi ui, DuelHudState s)
	{
		bool hasActive = s.ActiveChains.Count > 0;
		bool hasSolveFlash = s.ChainSolveTimer > 0f && s.SolvingChainIndex > 0;
		if (!hasActive && !hasSolveFlash) return;

		float vpW = ui.Input.ViewportSize.X;
		float w = MathF.Min(720f, vpW - 140f);
		EgoColor borderCol = s.ChainSolveNegated ? EgoColor.FromHex("#FF5263") : (hasSolveFlash ? ColorLime : BorderGold);

		using (ui.Row("chain_stack")
			.Position(EgoPosition.Fixed).Inset(12f, (vpW - w) * 0.5f).Width(w).Height(38f).Pad(4f, 12f).Gap(8f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(44)
			.Bg(EgoColor.FromRgba(10, 16, 30, 244)).Border(1.8f, borderCol).Radius(9f))
		{
			string hdrTxt = s.ChainSolveNegated
				? "✖ 连锁无效:"
				: (hasSolveFlash ? $"▶ 逆序结算 C{s.SolvingChainIndex}:" : $"连锁栈 ({s.ActiveChains.Count}):");
			ui.Label("ch_hdr", hdrTxt).Bold().FontSize(13f).Color(borderCol);

			if (hasActive)
			{
				for (int i = 0; i < s.ActiveChains.Count; i++)
				{
					var ch = s.ActiveChains[i];
					bool isSolvingThis = hasSolveFlash && ch.ChainIndex == s.SolvingChainIndex;
					using (ui.Key(ch.ChainIndex))
					using (ui.Row("ch_pill").Pad(3f, 7f).Gap(5f).Align(EgoAlign.Center)
						.Bg(isSolvingThis
							? EgoColor.FromRgba(78, 60, 16, 240)
							: (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase)
								? EgoColor.FromRgba(18, 48, 72, 230)
								: EgoColor.FromRgba(68, 22, 28, 230)))
						.Border(isSolvingThis ? 1.8f : 1.1f, isSolvingThis ? ColorLime : (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase) ? ColorSelf : ColorOpp))
						.Radius(6f))
					{
						if (ch.TextureId != 0)
							ui.Image("ch_img", ch.TextureId).Size(22f, 22f);
						EgoColor txtCol = isSolvingThis
							? ColorLime
							: (string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase) ? ColorSelf : ColorOpp);
						ui.Label("c", $"[C{ch.ChainIndex}] {ch.CardName}").Bold().FontSize(12.5f).Color(txtCol);
					}
				}
			}
			else if (hasSolveFlash && !string.IsNullOrWhiteSpace(s.ChainSolveCardName))
			{
				ui.Label("ch_sol_only", $"[C{s.SolvingChainIndex}] {s.ChainSolveCardName}")
					.Bold().FontSize(13.5f).Color(s.ChainSolveNegated ? EgoColor.FromHex("#FF7B85") : ColorLime);
			}
		}
	}

	private static void RenderStepBanner(EgoUi ui, DuelHudState s)
	{
		if (s.BannerTimer <= 0f || string.IsNullOrWhiteSpace(s.BannerText) || s.BoardPromptVisible)
			return;

		float vpW = ui.Input.ViewportSize.X;
		float total = MathF.Max(0.25f, s.BannerTotalDuration);
		float elapsed = Math.Clamp(total - s.BannerTimer, 0f, total);
		float inFrac = Math.Clamp(elapsed / MathF.Max(0.08f, total * 0.16f), 0f, 1f);
		float outFrac = Math.Clamp(s.BannerTimer / MathF.Max(0.10f, total * 0.22f), 0f, 1f);
		float inEase = 1f - (1f - inFrac) * (1f - inFrac);
		float outEase = 1f - (1f - outFrac) * (1f - outFrac);
		float slideOffsetX = (1f - inEase) * -120f + (1f - outEase) * 120f;
		float alpha = MathF.Min(inEase, outEase);

		float bw = 520f;
		float leftX = (vpW - bw) * 0.5f + slideOffsetX;
		float topY = s.ActiveChains.Count > 0 ? 60f : 12f;
		using (ui.Row("step_banner")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(bw).Height(40f).Pad(5f, 16f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(40)
			.Bg(EgoColor.FromFloats(0.06f, 0.10f, 0.17f, 0.90f * alpha))
			.Border(1.4f, EgoColor.FromFloats(0.91f, 0.77f, 0.42f, alpha))
			.Radius(8f).Chamfer(10f, 0f, 10f, 0f))
		{
			ui.Label("banner_txt", s.BannerText).Bold().FontSize(14.5f).Color(EgoColor.FromFloats(0.96f, 0.85f, 0.52f, alpha));
		}
	}

	private static void RenderBoardPromptBar(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		if (!s.BoardPromptVisible) return;

		float vpW = ui.Input.ViewportSize.X;
		float barW = MathF.Min(740f, vpW - 420f);
		if (barW < 400f) barW = MathF.Min(620f, vpW - 100f);
		using (ui.Row("board_prompt")
			.Position(EgoPosition.Fixed).Inset(12f, (vpW - barW) * 0.5f).Width(barW).Height(50f).Pad(6f, 16f).Gap(10f)
			.Align(EgoAlign.Center).ZIndex(45)
			.Bg(EgoColor.FromRgba(9, 14, 25, 246)).Border(1.8f, BorderGold).Radius(10f).CapturePointer())
		{
			ui.Label("bp_txt", s.BoardPromptText).Bold().FontSize(14.5f).Color(BorderGold).Grow(1f);
			if (s.BoardPromptCanSwitchList && ui.Button("bp_list", "列表视图").Bold()
				.Bg(BtnSurface).Border(1.4f, BtnBorder).Color(EgoColor.White).Pad(6f).Clicked())
				cb.EmitHudAction("switch_select_to_modal");
			if (s.BoardPromptShowConfirm && ui.Button("bp_ok", s.BoardPromptConfirmLabel).Bold()
				.Bg(s.BoardPromptConfirmEnabled ? PrimaryBtnBg : EgoColor.FromHex("#243045"))
				.Border(1.6f, s.BoardPromptConfirmEnabled ? PrimaryBtnBorder : EgoColor.FromHex("#526480"))
				.Color(s.BoardPromptConfirmEnabled ? ColorLime : ColorMuted).Pad(6f).Clicked())
			{
				if (s.BoardPromptConfirmEnabled) cb.EmitHudAction("board_confirm");
			}
			if (s.BoardPromptCancelIdx != -999 && ui.Button("bp_cancel", "取消").Bold()
				.Bg(EgoColor.FromHex("#3A4761")).Border(1.4f, EgoColor.FromHex("#8FA5C9")).Color(EgoColor.White).Pad(6f).Clicked())
				cb.SubmitSingle(s.BoardPromptId, s.BoardPromptCancelIdx);
		}
	}

	private static void RenderContextMenu(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float menuW = 268f;
		float estH = 66f + s.ContextActions.Count * 52f;
		float x = Math.Clamp(s.ContextAnchor.X - menuW * 0.5f, 12f + s.SafeLeft, MathF.Max(12f, ui.Input.ViewportSize.X - menuW - 12f - s.SafeRight));
		float y = Math.Clamp(s.ContextAnchor.Y - estH * 0.55f, 58f + s.SafeTop, MathF.Max(58f, ui.Input.ViewportSize.Y - estH - 16f - s.SafeBottom));

		using (ui.Column("ctx_menu")
			.Position(EgoPosition.Fixed).Inset(y, x).Width(menuW).Pad(12f).Gap(8f).ZIndex(80)
			.Bg(BgGlass).Border(1.8f, BorderGold).Radius(10f).Shadow(0f, 8f, 20f).CapturePointer())
		{
			ui.Label("ctx_title", s.ContextTitle).Bold().FontSize(15f).Color(BorderGold);
			for (int i = 0; i < s.ContextActions.Count; i++)
			{
				var act = s.ContextActions[i];
				using (ui.Key(act.ActionIndex))
				{
					// MDPro3 DuelButton color coding by action kind with crisp glowing border
					EgoColor btnBg = act.Kind switch
					{
						"activate" => EgoColor.FromHex("#926412"),
						"attack" => EgoColor.FromHex("#992428"),
						"summon" or "spsummon" or "flipsummon" or "pendulum_summon" => EgoColor.FromHex("#1A5F90"),
						"set" or "set_monster" or "set_spell" or "mset" or "sset" => EgoColor.FromHex("#553880"),
						"to_attack" or "to_defense" or "reposition" => EgoColor.FromHex("#1B6E6E"),
						_ => BtnSurface,
					};
					EgoColor btnBd = act.Kind switch
					{
						"activate" => BorderGold,
						"attack" => EgoColor.FromHex("#FF8086"),
						"summon" or "spsummon" or "flipsummon" or "pendulum_summon" => ColorSelf,
						"set" or "set_monster" or "set_spell" or "mset" or "sset" => EgoColor.FromHex("#BFA0F5"),
						_ => BtnBorder,
					};
					if (ui.Button("act", act.Verb).Bold().FontSize(15.5f).Bg(btnBg).Border(1.6f, btnBd).Color(EgoColor.White).Pad(11f).Radius(8f).Clicked())
					{
						s.ContextVisible = false;
						cb.SubmitSingle(s.ContextPromptId, act.ActionIndex);
					}
				}
			}
		}
	}

	private static void RenderPhaseModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float mw = MathF.Min(740f, vpW - 28f - s.SafeLeft - s.SafeRight);
		using (ui.Column("phase_modal")
			.Position(EgoPosition.Fixed).Inset(vpH * 0.50f - 78f, (vpW - mw) * 0.5f).Width(mw).Pad(16f, 18f).Gap(12f).ZIndex(90)
			.Bg(EgoColor.FromRgba(8, 13, 24, 248)).Border(2f, BorderGold).Radius(12f).Shadow(0f, 12f, 28f).CapturePointer())
		{
			using (ui.Row("pm_hdr_row").Align(EgoAlign.Center))
			{
				ui.Label("pm_hdr", $"✦ 回合 {s.TurnCount} · 选择要切换的阶段").Bold().FontSize(16.5f).Color(BorderGold).Grow(1f);
				if (ui.Button("pm_close", "关闭").Bold().FontSize(14.5f).Bg(BtnSurface).Border(1.4f, BtnBorder).Color(EgoColor.White).Pad(9f).Clicked())
					s.PhaseModalOpen = false;
			}
			using (ui.Row("pm_btns").Gap(8f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				foreach (var (phaseKey, shortLabel) in DuelHudState.PhaseChips)
				{
					bool isCurrent = MatchesPhaseChip(s.Phase, phaseKey);
					bool canSwitch = s.PhaseTransitions.TryGetValue(phaseKey, out int actIdx);
					string btnTxt = phaseKey switch
					{
						"Battle" => "⚔ BP 战斗",
						"Main2" => "M2 主阶2",
						"End" => "EP 结束回合",
						_ => shortLabel,
					};
					var b = ui.Button(phaseKey, btnTxt).FontSize(15f).Pad(10f);
					if (isCurrent)
						b.Bold().Bg(BorderGold).Border(1.6f, EgoColor.White).Color(EgoColor.FromHex("#101622"));
					else if (canSwitch)
						b.Bold().Bg(phaseKey == "Battle" ? EgoColor.FromHex("#9A5B14") : EgoColor.FromHex("#186496"))
							.Border(1.6f, phaseKey == "Battle" ? ColorLime : ColorSelf).Color(EgoColor.White);
					else
						b.Bg(EgoColor.FromRgba(20, 28, 44, 190)).Border(1f, EgoColor.FromRgba(68, 86, 118, 120)).Color(ColorMuted);

					if (b.Clicked() && canSwitch)
					{
						s.PhaseModalOpen = false;
						cb.SubmitSingle(s.PhasePromptId, actIdx);
					}
				}
			}
		}
	}

	private static readonly (string Key, string Label)[] GenderChoices =
	[
		("male", "男性"),
		("female", "女性"),
		("futanari", "扶她"),
		("genderless", "无性别"),
	];

	private static readonly (int Seconds, string Label)[] TurnTimerChoices =
	[
		(0, "无限(默认)"),
		(180, "180秒"),
		(240, "240秒"),
		(300, "300秒"),
		(480, "480秒"),
	];

	private static readonly (int Fps, string Label)[] FpsCapChoices =
	[
		(30, "30 FPS (低温省电)"),
		(60, "60 FPS (流畅推荐)"),
		(0, "不限 (高刷)"),
	];

	private static void RenderSettingsModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float mw = MathF.Min(920f, vpW - 32f - s.SafeLeft - s.SafeRight);
		float mh = MathF.Min(780f, vpH - 28f - s.SafeTop - s.SafeBottom);
		using (ui.Column("settings_modal")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.5f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(18f).Gap(10f).ZIndex(96)
			.Bg(EgoColor.FromRgba(9, 14, 25, 252)).Border(2f, BorderCyan).Radius(12f).Shadow(0f, 14f, 34f).CapturePointer())
		{
			ui.Label("set_title", "✦ EgoPro 启动器设置 · 1v1 / 2v2 双打 / 头像 / 卡组 / 外部素材").Bold().FontSize(17.5f).Color(BorderGold).Shrink(0f);

			using (ui.Scroll("set_scroll").Grow(1f).Gap(9f))
			{
				// 1. 决斗模式切换（1v1 单打 / 2v2 双打 Tag Force）
				using (ui.Column("mode_box").Shrink(0f).Pad(9f, 12f).Gap(6f)
					.Bg(EgoColor.FromRgba(14, 24, 42, 245))
					.Border(1.5f, s.SettingsTagMode ? EgoColor.FromHex("#5AE0C8") : BorderCyan).Radius(8f))
				{
					using (ui.Row("mode_row").Gap(8f).Align(EgoAlign.Center))
					{
						ui.Label("ml", "决斗模式:").Bold().FontSize(13.5f).Color(EgoColor.White).Grow(1f);

						bool is1v1 = !s.SettingsTagMode;
						var b1 = ui.Button("mode_1v1", "1v1 单打 (8000 LP)").FontSize(12.5f).Pad(6f)
							.Bg(is1v1 ? PrimaryBtnBg : BtnSurface)
							.Border(1.5f, is1v1 ? PrimaryBtnBorder : BtnBorder)
							.Color(is1v1 ? ColorLime : EgoColor.White);
						if (is1v1) b1.Bold();
						if (b1.Clicked())
						{
							s.SettingsTagMode = false;
							cb.EmitHudAction("set_duel_mode:single_1v1");
						}

						bool is2v2 = s.SettingsTagMode;
						var b2 = ui.Button("mode_2v2", "✦ 2v2 双打 Tag (16000 LP)").FontSize(12.5f).Pad(6f)
							.Bg(is2v2 ? EgoColor.FromHex("#146358") : BtnSurface)
							.Border(1.5f, is2v2 ? EgoColor.FromHex("#6FF2D8") : BtnBorder)
							.Color(is2v2 ? ColorLime : EgoColor.White);
						if (is2v2) b2.Bold();
						if (b2.Clicked())
						{
							s.SettingsTagMode = true;
							cb.EmitHudAction("set_duel_mode:tag_2v2");
						}
					}
					if (s.SettingsTagMode)
					{
						ui.Label("mode_2v2_hint", "2v2 Tag Force：你与 AI 搭档共享 16000 LP、怪兽/魔陷区、墓地与除外区，轮流执子对抗敌方双人组！")
							.Width(mw - 68f).FontSize(11.6f).Color(EgoColor.FromHex("#9CF2E0"));
					}

					using (ui.Row("engine_row").Gap(8f).Align(EgoAlign.Center))
					{
						ui.Label("el", "规则核心:").Bold().FontSize(13.5f).Color(EgoColor.White).Grow(1f);

						bool isNative = !string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase);
						var bn = ui.Button("eng_native", "OCGCore (原生 C++)").FontSize(12.5f).Pad(6f)
							.Bg(isNative ? PrimaryBtnBg : BtnSurface)
							.Border(1.5f, isNative ? PrimaryBtnBorder : BtnBorder)
							.Color(isNative ? ColorLime : EgoColor.White);
						if (isNative) bn.Bold();
						if (bn.Clicked())
						{
							s.SettingsOcgEngine = "native";
							cb.EmitHudAction("set_ocg_engine:native");
						}

						bool isEgo = !isNative;
						var be = ui.Button("eng_egoocg", "✦ EgoOcg (纯 C# 引擎)").FontSize(12.5f).Pad(6f)
							.Bg(isEgo ? EgoColor.FromHex("#4B2880") : BtnSurface)
							.Border(1.5f, isEgo ? EgoColor.FromHex("#C69DFF") : BtnBorder)
							.Color(isEgo ? ColorLime : EgoColor.White);
						if (isEgo) be.Bold();
						if (be.Clicked())
						{
							s.SettingsOcgEngine = "ego_ocg";
							cb.EmitHudAction("set_ocg_engine:ego_ocg");
						}
					}
					if (string.Equals(s.SettingsOcgEngine, "ego_ocg", StringComparison.OrdinalIgnoreCase))
					{
						ui.Label("eng_ego_hint", "EgoOcg：纯 C# 零原生库 OCG 规则核心（支持 1v1 / 2v2 Tag + EraScript .ers/.erc + 传统 Lua 卡脚，开局即生效）")
							.Width(mw - 68f).FontSize(11.6f).Color(EgoColor.FromHex("#D9B8FF"));
					}
				}

				// 2. 决斗者头像配置（内置 100% 原创头像 + 支持导入本地 PNG / JPG / WEBP 居中裁切）
				using (ui.Column("avatar_box").Shrink(0f).Pad(9f, 12f).Gap(7f)
					.Bg(EgoColor.FromRgba(13, 21, 36, 245)).Border(1.4f, BorderGold).Radius(8f))
				{
					ui.Label("av_hdr", "◆ 决斗者头像（支持导入本地 PNG / JPG / WEBP · 自动持久化保存）").Bold().FontSize(13f).Color(BorderGold).Shrink(0f);
					using (ui.Grid("av_grid", EgoGridTemplate.RepeatFr(4)).Shrink(0f).Gap(8f))
					{
						RenderAvatarSettingCard(ui, "player", "我方 · 玩家", s.PlayerAvatarTexId, !string.IsNullOrWhiteSpace(s.PlayerAvatarPath), BorderCyan, in cb);
						RenderAvatarSettingCard(ui, "partner", "2v2 搭档", s.PartnerAvatarTexId, !string.IsNullOrWhiteSpace(s.PartnerAvatarPath), EgoColor.FromHex("#3CD099"), in cb);
						RenderAvatarSettingCard(ui, "opp1", "对手 1", s.Opp1AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp1AvatarPath), ColorOpp, in cb);
						RenderAvatarSettingCard(ui, "opp2", "2v2 对手 2", s.Opp2AvatarTexId, !string.IsNullOrWhiteSpace(s.Opp2AvatarPath), EgoColor.FromHex("#D46CF0"), in cb);
					}
				}

				// 3. 卡组选择（1v1 双卡组 / 2v2 四席位全卡组）
				string pName = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Name : "星光默认卡组";
				string bName = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Name : "试作型卡组";
				string pIdx = s.PlayerDecks.Count > 0 ? $"({s.SelectedPlayerDeckIdx + 1}/{s.PlayerDecks.Count})" : "";
				string bIdx = s.BotDecks.Count > 0 ? $"({s.SelectedBotDeckIdx + 1}/{s.BotDecks.Count})" : "";

				using (ui.Column("deck_box").Shrink(0f).Pad(9f, 12f).Gap(6f)
					.Bg(EgoColor.FromRgba(13, 21, 36, 236)).Border(1.2f, EgoColor.FromRgba(78, 126, 178, 185)).Radius(8f))
				{
					using (ui.Row("p_deck_row").Gap(6f).Align(EgoAlign.Center))
					{
						ui.Label("pl", $"我方卡组 {pIdx}: {pName}").FontSize(12.8f).Grow(1f);
						if (s.PlayerDecks.Count > 1)
						{
							if (ui.Button("p_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
								s.SelectedPlayerDeckIdx = (s.SelectedPlayerDeckIdx - 1 + s.PlayerDecks.Count) % s.PlayerDecks.Count;
							if (ui.Button("p_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
								s.SelectedPlayerDeckIdx = (s.SelectedPlayerDeckIdx + 1) % s.PlayerDecks.Count;
						}
					}

					if (s.SettingsTagMode)
					{
						string ptName = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPartnerDeckIdx].Name : pName;
						string ptIdx = s.PlayerDecks.Count > 0 ? $"({s.SelectedPartnerDeckIdx + 1}/{s.PlayerDecks.Count})" : "";
						using (ui.Row("pt_deck_row").Gap(6f).Align(EgoAlign.Center))
						{
							ui.Label("ptl", $"搭档卡组 {ptIdx}: {ptName}").FontSize(12.8f).Color(EgoColor.FromHex("#9CF2E0")).Grow(1f);
							if (s.PlayerDecks.Count > 1)
							{
								if (ui.Button("pt_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
									s.SelectedPartnerDeckIdx = (s.SelectedPartnerDeckIdx - 1 + s.PlayerDecks.Count) % s.PlayerDecks.Count;
								if (ui.Button("pt_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
									s.SelectedPartnerDeckIdx = (s.SelectedPartnerDeckIdx + 1) % s.PlayerDecks.Count;
							}
						}
					}

					using (ui.Row("b_deck_row").Gap(6f).Align(EgoAlign.Center))
					{
						string oppLbl = s.SettingsTagMode ? "对手1卡组" : "对手卡组";
						ui.Label("bl", $"{oppLbl} {bIdx}: {bName}").FontSize(12.8f).Grow(1f);
						if (s.BotDecks.Count > 1)
						{
							if (ui.Button("b_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
								s.SelectedBotDeckIdx = (s.SelectedBotDeckIdx - 1 + s.BotDecks.Count) % s.BotDecks.Count;
							if (ui.Button("b_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
								s.SelectedBotDeckIdx = (s.SelectedBotDeckIdx + 1) % s.BotDecks.Count;
						}
					}

					if (s.SettingsTagMode)
					{
						string b2Name = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedOpp2DeckIdx].Name : bName;
						string b2Idx = s.BotDecks.Count > 0 ? $"({s.SelectedOpp2DeckIdx + 1}/{s.BotDecks.Count})" : "";
						using (ui.Row("b2_deck_row").Gap(6f).Align(EgoAlign.Center))
						{
							ui.Label("b2l", $"对手2卡组 {b2Idx}: {b2Name}").FontSize(12.8f).Color(EgoColor.FromHex("#F4C4F8")).Grow(1f);
							if (s.BotDecks.Count > 1)
							{
								if (ui.Button("b2_prev", "◀").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
									s.SelectedOpp2DeckIdx = (s.SelectedOpp2DeckIdx - 1 + s.BotDecks.Count) % s.BotDecks.Count;
								if (ui.Button("b2_next", "▶ 下一套").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(4f).Clicked())
									s.SelectedOpp2DeckIdx = (s.SelectedOpp2DeckIdx + 1) % s.BotDecks.Count;
							}
						}
					}
				}

				// 4. 玩家性别 / 计时器 / 语种
				using (ui.Row("gender_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("gl", $"{s.SelfName}性别:").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
					foreach (var (gKey, gLabel) in GenderChoices)
					{
						bool active = string.Equals(s.PlayerGender, gKey, StringComparison.OrdinalIgnoreCase);
						var gBtn = ui.Button($"g_{gKey}", gLabel).FontSize(12.2f).Pad(5f)
							.Bg(active ? PrimaryBtnBg : BtnSurface)
							.Border(1.4f, active ? PrimaryBtnBorder : BtnBorder)
							.Color(active ? ColorLime : EgoColor.White);
						if (active) gBtn.Bold();
						if (gBtn.Clicked())
						{
							s.PlayerGender = gKey;
							s.PlayerGenderLabel = gLabel;
							cb.EmitHudAction("set_player_gender:" + gKey);
						}
					}
				}

				using (ui.Row("timer_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("tl", "思考计时器:").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
					foreach (var (sec, tLabel) in TurnTimerChoices)
					{
						bool active = s.TurnTimerSeconds == sec;
						var tBtn = ui.Button($"tm_{sec}", tLabel).FontSize(12f).Pad(5f)
							.Bg(active ? PrimaryBtnBg : BtnSurface)
							.Border(1.3f, active ? PrimaryBtnBorder : BtnBorder)
							.Color(active ? ColorLime : EgoColor.White);
						if (active) tBtn.Bold();
						if (tBtn.Clicked())
						{
							s.TurnTimerSeconds = sec;
							if (sec <= 0) s.RemainingTimeSeconds = -1;
							cb.EmitHudAction($"set_turn_timer:{sec}");
						}
					}
				}

				using (ui.Row("fps_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("fpsl", "帧率 / 省电:").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
					foreach (var (fps, fLabel) in FpsCapChoices)
					{
						bool active = s.TargetMaxFps == fps;
						var fBtn = ui.Button($"fps_{fps}", fLabel).FontSize(12f).Pad(5f)
							.Bg(active ? PrimaryBtnBg : BtnSurface)
							.Border(1.3f, active ? PrimaryBtnBorder : BtnBorder)
							.Color(active ? ColorLime : EgoColor.White);
						if (active) fBtn.Bold();
						if (fBtn.Clicked())
						{
							s.TargetMaxFps = fps;
							cb.EmitHudAction($"set_max_fps:{fps}");
						}
					}
				}

				// P2: Global UI Font Size Selector (instant live scaling across all HUD panels!)
				using (ui.Row("font_scale_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("fsl", "界面字体大小:").Bold().FontSize(13.5f).Color(EgoColor.White).Grow(1f);
					(float ScaleVal, string Lbl)[] fontOpts =
					[
						(1.00f, "紧凑 100%"),
						(0.00f, "舒适(推荐)"),
						(1.42f, "大号 142%"),
						(1.58f, "超大 158%"),
					];
					foreach (var (fv, flbl) in fontOpts)
					{
						bool active = fv <= 0.05f
							? (s.UiFontScale <= 0.05f || MathF.Abs(s.UiFontScale - EgoGuiCanvasHost.DefaultAutoFontScale) < 0.05f)
							: MathF.Abs(s.UiFontScale - fv) < 0.05f;
						var fsBtn = ui.Button($"fs_{(int)MathF.Round(fv * 100f)}", flbl).FontSize(12.5f).Pad(5f)
							.Bg(active ? PrimaryBtnBg : BtnSurface)
							.Border(1.4f, active ? PrimaryBtnBorder : BtnBorder)
							.Color(active ? ColorLime : EgoColor.White);
						if (active) fsBtn.Bold();
						if (fsBtn.Clicked())
						{
							s.UiFontScale = fv;
							cb.EmitHudAction($"set_ui_font_scale:{fv:0.00}");
						}
					}
				}

				// P1/P2: YGOPro2-inspired Duel Pacing & Zero-Friction Ergonomics
				using (ui.Row("cutin_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("cutl", "召唤名牌特写:").Bold().FontSize(13.5f).Color(EgoColor.White).Grow(1f);
					(string Key, string Lbl)[] cutinOpts = [("ace", "仅王牌(推荐)"), ("all", "全部"), ("off", "关闭(极速)")];
					foreach (var (ck, clbl) in cutinOpts)
					{
						bool active = string.Equals(s.SummonCutinMode, ck, StringComparison.OrdinalIgnoreCase);
						var cBtn = ui.Button($"cut_{ck}", clbl).FontSize(12.5f).Pad(5f)
							.Bg(active ? PrimaryBtnBg : BtnSurface)
							.Border(1.3f, active ? PrimaryBtnBorder : BtnBorder)
							.Color(active ? ColorLime : EgoColor.White);
						if (active) cBtn.Bold();
						if (cBtn.Clicked())
						{
							s.SummonCutinMode = ck;
							cb.EmitHudAction("set_summon_cutin_mode:" + ck);
						}
					}
				}

				using (ui.Row("ergo_row").Wrap().Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("ergol", "打牌快捷减负:").Bold().FontSize(13.5f).Color(EgoColor.White).Grow(1f);
					var smartBtn = ui.Button("smart_sel", s.SmartAutoSelect ? "✓ 智能免点" : "智能免点:关").FontSize(12.5f).Pad(5f)
						.Bg(s.SmartAutoSelect ? PrimaryBtnBg : BtnSurface)
						.Border(1.3f, s.SmartAutoSelect ? PrimaryBtnBorder : BtnBorder)
						.Color(s.SmartAutoSelect ? ColorLime : EgoColor.White);
					if (s.SmartAutoSelect) smartBtn.Bold();
					if (smartBtn.Clicked())
					{
						s.SmartAutoSelect = !s.SmartAutoSelect;
						cb.EmitHudAction(s.SmartAutoSelect ? "set_smart_auto_select:1" : "set_smart_auto_select:0");
					}

					var placeBtn = ui.Button("auto_pl", s.AutoPlaceZone ? "✓ 居中自动选格" : "自动选格:关").FontSize(12.5f).Pad(5f)
						.Bg(s.AutoPlaceZone ? PrimaryBtnBg : BtnSurface)
						.Border(1.3f, s.AutoPlaceZone ? PrimaryBtnBorder : BtnBorder)
						.Color(s.AutoPlaceZone ? ColorLime : EgoColor.White);
					if (s.AutoPlaceZone) placeBtn.Bold();
					if (placeBtn.Clicked())
					{
						s.AutoPlaceZone = !s.AutoPlaceZone;
						cb.EmitHudAction(s.AutoPlaceZone ? "set_auto_place_zone:1" : "set_auto_place_zone:0");
					}

					var holdBtn = ui.Button("confirm_hold", s.ConfirmHoldPause ? "✓ 翻牌停留确认" : "翻牌停留:关").FontSize(12.5f).Pad(5f)
						.Bg(s.ConfirmHoldPause ? PrimaryBtnBg : BtnSurface)
						.Border(1.3f, s.ConfirmHoldPause ? PrimaryBtnBorder : BtnBorder)
						.Color(s.ConfirmHoldPause ? ColorLime : EgoColor.White);
					if (s.ConfirmHoldPause) holdBtn.Bold();
					if (holdBtn.Clicked())
					{
						s.ConfirmHoldPause = !s.ConfirmHoldPause;
						cb.EmitHudAction(s.ConfirmHoldPause ? "set_confirm_hold_pause:1" : "set_confirm_hold_pause:0");
					}
				}

				using (ui.Row("locale_row").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("ll", "本地化语种:").Bold().FontSize(13f).Color(EgoColor.White).Grow(1f);
					foreach (string loc in s.AvailableLocales.Take(5))
					{
						bool active = string.Equals(s.ActiveLocale, loc, StringComparison.OrdinalIgnoreCase);
						var lBtn = ui.Button($"loc_{loc}", loc).FontSize(12f).Pad(5f)
							.Bg(active ? EgoColor.FromHex("#5B3EA8") : BtnSurface)
							.Border(1.3f, active ? EgoColor.FromHex("#C8A8FF") : BtnBorder)
							.Color(EgoColor.White);
						if (active) lBtn.Bold();
						if (lBtn.Clicked())
						{
							s.ActiveLocale = loc;
							cb.EmitHudAction("set_locale:" + loc);
						}
					}
					if (ui.Button("btn_hot_reload", "热重载 F5").Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(12f).Pad(5f).Clicked())
						cb.EmitHudAction("hot_reload_project");
				}

				// 5. BYOD YGOMobile / MDPro3 / YGOPro / .ypk 外部素材导入与挂载区
				EgoColor extBorder = s.HasExternalData ? EgoColor.FromHex("#3CD099") : EgoColor.FromHex("#4EA8DE");
				using (ui.Column("ext_mount_box").Shrink(0f).Pad(10f, 12f).Gap(6f)
					.Bg(EgoColor.FromRgba(14, 23, 39, 245)).Border(1.4f, extBorder).Radius(8f))
				{
					string badgeTxt = s.HasExternalData
						? $"◆ BYOD 外部素材已挂载：{s.ExternalClientKind}"
						: "◆ BYOD 外部素材（YGOMobile / MDPro3 / YGOPro / .ypk）· 当前内置原创";
					ui.Label("eh_t", badgeTxt).Bold().FontSize(13.5f)
						.Color(s.HasExternalData ? ColorLime : BorderGold);

					ui.Label("set_mount", s.MountStatus).Width(mw - 76f).FontSize(12.5f).Color(EgoColor.FromHex("#D8E7FF"));
					if (s.IsAndroidPlatform)
					{
						string permBadge = s.AndroidHasStoragePermission
							? "✓ Android「所有文件访问权限」：已授予（可直接读取 /storage/emulated/0/YGOMobile）"
							: "⚠ Android「所有文件访问权限」：未授予（请点击下方绿色按钮前往系统设置开启）";
						ui.Label("set_android_perm", permBadge).Bold().Width(mw - 76f).FontSize(12.6f)
							.Color(s.AndroidHasStoragePermission ? EgoColor.FromHex("#6FF2C6") : EgoColor.FromHex("#FFD166"));
					}
					if (!string.IsNullOrWhiteSpace(s.ExternalMountStats))
						ui.Label("set_ext_stats", s.ExternalMountStats).Width(mw - 76f).FontSize(12f).Color(ColorSelf);
					if (!string.IsNullOrWhiteSpace(s.ExternalMountFeedback))
						ui.Label("set_ext_fb", s.ExternalMountFeedback).Width(mw - 76f).FontSize(12.2f).Color(BorderGold);

					using (ui.Row("ext_actions").Wrap().Gap(7f).Align(EgoAlign.Center))
					{
						if (ui.Button("btn_scan_ygomobile", "✦ 一键读取 YGOMobile / 授权存储")
							.Bold().Bg(PrimaryBtnBg).Border(1.6f, PrimaryBtnBorder).Color(ColorLime).FontSize(13f).Pad(8f).Clicked())
							cb.EmitHudAction("scan_mobile_ygomobile");

						if (ui.Button("btn_pick_ext_dir", "选择目录...")
							.Bold().Bg(EgoColor.FromHex("#1D4E89")).Border(1.4f, EgoColor.FromHex("#74C7FF")).FontSize(13f).Pad(8f).Clicked())
							cb.EmitHudAction("pick_external_data_folder");

						if (ui.Button("btn_pick_ypk", "导入 .ypk / .zip...")
							.Bold().Bg(EgoColor.FromHex("#1D5C54")).Border(1.4f, EgoColor.FromHex("#5AE0C8")).FontSize(13f).Pad(8f).Clicked())
							cb.EmitHudAction("pick_external_archive");

						if (ui.Button("btn_rescan_ext", "重新扫描")
							.Bg(BtnSurface).Border(1.3f, BtnBorder).FontSize(13f).Pad(8f).Clicked())
							cb.EmitHudAction("reload_external_data");

						if (s.HasExternalData &&
							ui.Button("btn_clear_ext", "恢复内置原创")
								.Bg(EgoColor.FromHex("#4B2A32")).Border(1.3f, EgoColor.FromHex("#E07A8C")).FontSize(12f).Pad(5f).Clicked())
							cb.EmitHudAction("clear_external_data");
					}
				}

				ui.Label("mon_gender_hint", "怪兽默认性别：无性别（可由外部 EraScript 项目覆写） · 外部脚本：" +
					(s.HasExternalEraScript ? "已挂载外部 EraScript 项目" : "纯净启动器模式（无内置剧情）"))
					.Width(mw - 52f).FontSize(11.5f).Color(ColorSelf).Shrink(0f);

				// 6. 合规与免费学习声明框
				using (ui.Column("notice_box").Shrink(0f).Pad(7f, 10f).Gap(2f)
					.Bg(EgoColor.FromRgba(14, 22, 38, 240)).Border(1.2f, EgoColor.FromRgba(233, 196, 106, 150)).Radius(7f))
				{
					ui.Label("nt_hdr", "✦ 合规声明（仅供学习与免费游玩 · 配置保存在 saves/launcher_settings.json）").Bold().FontSize(11.8f).Color(BorderGold);
					ui.Label("nt_body", s.LauncherNotice).Width(mw - 76f).FontSize(11.4f).Color(EgoColor.FromHex("#DCEAFF"));
				}
			}

			// Pinned bottom action bar (always visible without scrolling!)
			using (ui.Row("set_btns").Gap(8f).Shrink(0f).Justify(EgoJustify.End))
			{
				if (ui.Button("btn_open_deck_ed", "▤ 卡组编辑器").Bold().Bg(EgoColor.FromHex("#1D395A")).Border(1.5f, BorderGold).Color(BorderGold).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					cb.EmitHudAction("open_deck_editor");
				}
				string startLabel = s.SettingsTagMode ? "✓ 应用并开始 2v2 双打" : "✓ 应用并开始 1v1";
				if (ui.Button("btn_restart", startLabel).Bold().Bg(PrimaryBtnBg).Border(1.6f, PrimaryBtnBorder).Color(ColorLime).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
					string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
					cb.StartDuel(pid, bid, false);
				}
				string specLabel = s.SettingsTagMode ? "2v2 AI 观战" : "AI 观战";
				if (ui.Button("btn_spectate", specLabel).Bold().Bg(BtnSurface).Border(1.4f, BtnBorder).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[s.SelectedPlayerDeckIdx].Id : "builtin:starlight_aria";
					string bid = s.BotDecks.Count > 0 ? s.BotDecks[s.SelectedBotDeckIdx].Id : "builtin:vanguard_leon";
					cb.StartDuel(pid, bid, true);
				}
				if (ui.Button("btn_surrender", "投降").Bold().Bg(EgoColor.FromHex("#8F262C")).Border(1.4f, EgoColor.FromHex("#FF8086")).Pad(8f).Clicked())
				{
					s.SettingsOpen = false;
					cb.EmitHudAction("surrender");
				}
				if (ui.Button("btn_close_set", "关闭").Bold().Bg(BtnSurface).Border(1.4f, BtnBorder).Pad(8f).Clicked())
					s.SettingsOpen = false;
			}
		}
	}

	/// <summary>
	/// Android 专属「所有文件访问权限」显式申请弹窗：
	/// 既会在启动时自动弹出引导，也能在部分国产 ROM 拦截冷启动跳设置页时，通过用户的真实点击手势 100% 稳定调起系统授权页。
	/// </summary>
	private static void RenderAndroidPermissionModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float usableW = MathF.Max(320f, vpW - 40f - s.SafeLeft - s.SafeRight);
		float mw = MathF.Min(760f, usableW);
		float textW = mw - 92f;

		using (ui.Column("android_perm_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(96)
			.Bg(EgoColor.FromRgba(4, 8, 16, 204)).CapturePointer())
		{
			using (ui.Column("android_perm_card")
				.Width(mw).Pad(20f, 24f).Gap(12f)
				.Bg(EgoColor.FromRgba(12, 20, 34, 250))
				.Border(2.2f, PrimaryBtnBorder).Radius(14f).Shadow(0f, 14f, 32f))
			{
				using (ui.Row("ap_hdr").Gap(10f).Align(EgoAlign.Center))
				{
					ui.Label("ap_title", "✦ 申请文件访问权限").Bold().FontSize(20f).Color(ColorLime).Grow(1f);
					using (ui.Row("ap_badge").Pad(5f, 11f).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(16, 68, 62, 240)).Border(1.4f, PrimaryBtnBorder).Radius(14f))
					{
						ui.Label("ap_badge_txt", "Android 所有文件访问").Bold().FontSize(12.5f).Color(EgoColor.FromHex("#C8FFF0"));
					}
				}

				using (ui.Column("ap_body").Pad(14f, 16f).Gap(8f)
					.Bg(EgoColor.FromRgba(17, 28, 46, 244)).Border(1.3f, BorderCyan).Radius(10f))
				{
					ui.Label("ap_l1", "检测到系统尚未向 EgoPro 授予「所有文件访问权限」，当前无法读取手机中的 YGOMobile / YGOPro / MDPro3 资源：")
						.Bold().Width(textW).FontSize(15f).Color(EgoColor.White);
					ui.Label("ap_l2", "• /storage/emulated/0/YGOMobile（cards.cdb 卡库 · pics.zip 高清卡图 · 卡组 · 音效）")
						.Width(textW).FontSize(14f).Color(ColorSelf);
					ui.Label("ap_l3", "点击下方【立即授予文件权限】将打开 Android「所有文件访问」开关页；开启 EgoPro 开关后按返回键，游戏会自动加载全部卡库与卡图。")
						.Width(textW).FontSize(13.8f).Color(EgoColor.FromHex("#DCEAFF"));
					ui.Label("ap_l4", "手动路径：设置 → 应用 → EgoPro → 权限 → 所有文件访问（部分机型在「特殊应用权限」中）")
						.Bold().Width(textW).FontSize(13.2f).Color(BorderGold);

					if (!string.IsNullOrWhiteSpace(s.AndroidPermissionStatusNote))
					{
						ui.Label("ap_note", s.AndroidPermissionStatusNote)
							.Bold().Width(textW).FontSize(13.5f).Color(EgoColor.FromHex("#FFD166"));
					}
				}

				using (ui.Row("ap_btns").Wrap().Gap(10f).Justify(EgoJustify.End).Align(EgoAlign.Center))
				{
					if (ui.Button("ap_grant", "✦ 立即授予文件权限")
						.Bold().FontSize(16f).Pad(12f)
						.Bg(PrimaryBtnBg).Border(2f, PrimaryBtnBorder).Color(ColorLime).Radius(10f).Clicked())
					{
						cb.EmitHudAction("request_android_storage_permission");
					}

					if (ui.Button("ap_recheck", "我已开启，立即扫描")
						.Bold().FontSize(15f).Pad(12f)
						.Bg(EgoColor.FromHex("#1D4E89")).Border(1.6f, EgoColor.FromHex("#74C7FF")).Color(EgoColor.White).Radius(10f).Clicked())
					{
						cb.EmitHudAction("recheck_android_storage_permission");
					}

					if (ui.Button("ap_later", "暂不授权（先用内置卡组）")
						.Bold().FontSize(14.5f).Pad(12f)
						.Bg(BtnSurface).Border(1.4f, BtnBorder).Color(EgoColor.FromHex("#DCEAFF")).Radius(10f).Clicked())
					{
						s.AndroidPermissionModalOpen = false;
						cb.EmitHudAction("dismiss_android_permission_modal");
					}
				}
			}
		}
	}

	private static void RenderAvatarSettingCard(
		EgoUi ui, string slot, string label, ulong texId, bool hasCustom, EgoColor accent, in Callbacks cb)
	{
		using (ui.Column($"av_card_{slot}").Height(112f).Shrink(0f).Pad(6f).Gap(5f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(16, 26, 44, 232)).Border(1.2f, accent).Radius(8f))
		{
			using (ui.Div($"av_prev_{slot}").Size(50f, 50f).Pad(2f).Shrink(0f)
				.Bg(EgoColor.FromRgba(6, 10, 18, 240)).Border(1.5f, accent).Radius(7f))
			{
				if (texId != 0UL)
					ui.Image($"av_pimg_{slot}", texId).Size(46f, 46f);
			}
			ui.Label($"av_plbl_{slot}", label).Bold().FontSize(11.5f).Color(EgoColor.White).Shrink(0f);
			using (ui.Row($"av_pbtns_{slot}").Gap(4f).Shrink(0f).Justify(EgoJustify.Center))
			{
				if (ui.Button($"av_pick_{slot}", "更换").Bold().Bg(EgoColor.FromHex("#1D4E89")).Border(1.2f, BorderCyan).FontSize(11f).Pad(4f).Clicked())
					cb.EmitHudAction("pick_avatar:" + slot);
				if (hasCustom && ui.Button($"av_clr_{slot}", "默认").Bg(EgoColor.FromHex("#442834")).Border(1.2f, EgoColor.FromHex("#D88296")).FontSize(11f).Pad(4f).Clicked())
					cb.EmitHudAction("clear_avatar:" + slot);
			}
		}
	}

	private static bool MatchesPhaseChip(string currentPhase, string chipKey)
	{
		if (string.Equals(currentPhase, chipKey, StringComparison.OrdinalIgnoreCase))
			return true;
		if (string.Equals(chipKey, "Battle", StringComparison.OrdinalIgnoreCase))
		{
			return currentPhase.StartsWith("Battle", StringComparison.OrdinalIgnoreCase) ||
				   currentPhase.StartsWith("Damage", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static void RenderInspectorDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.InspectorSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		const float drawerW = 336f;
		float leftX = -(drawerW + 14f) + (10f - -(drawerW + 14f)) * ease;
		EgoColor frameBg = s.InspectorOverviewMode ? EgoColor.FromRgba(18, 34, 56, 246) : DuelHudPrompts.GetCardFrameBg(s.CardArtType);
		EgoColor frameBorder = s.InspectorOverviewMode ? BorderGold : DuelHudPrompts.GetCardFrameBorder(s.CardArtType);

		float inspReserveBottom = (s.IsTagDuel ? 204f : 158f) + s.SafeTop + s.SafeBottom;
		using (ui.Column("inspector_drawer")
			.Position(EgoPosition.Fixed).Inset(62f + s.SafeTop, leftX + s.SafeLeft).Width(drawerW).Height(MathF.Max(240f, vpH - inspReserveBottom)).Pad(0f).Gap(0f).ZIndex(60)
			.Bg(EgoColor.FromRgba(8, 12, 20, 242)).Border(1.6f, frameBorder).Radius(8f).Shadow(0f, 10f, 24f).CapturePointer())
		{
			// Master Duel style colored Card Name header bar
			using (ui.Row("insp_hdr").Pad(8f, 10f).Gap(6f).Shrink(0f).Align(EgoAlign.Center).Bg(frameBg))
			{
				string hdrTitle = s.InspectorOverviewMode ? "✦ 6区公开监控墙" : s.CardTitle;
				ui.Label("insp_title", hdrTitle).Bold().FontSize(14.5f).Color(EgoColor.White).Grow(1f);
				if (!s.InspectorOverviewMode && s.CardArtTextureId != 0 && ui.Button("insp_zoom", "大图").Bg(EgoColor.FromRgba(12, 18, 30, 190)).Border(1.1f, EgoColor.FromRgba(255, 255, 255, 110)).Color(EgoColor.White).FontSize(11f).Pad(3f).Clicked())
					s.CardDetailLightboxOpen = true;
				if (ui.Button("insp_x", "X").Bg(EgoColor.FromRgba(24, 16, 28, 200)).Border(1.1f, EgoColor.FromHex("#D68DA4")).Color(EgoColor.White).FontSize(11f).Pad(3f).Clicked())
					s.InspectorOpen = false;
			}

			// P2 YGOPro2 查卡历史翻页（最多 300 条）+ 一键切换 6 区公开监控墙工具栏
			using (ui.Row("insp_nav_bar").Pad(5f, 9f).Gap(5f).Shrink(0f).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(14, 20, 34, 240)).Border(1f, EgoColor.FromRgba(68, 92, 128, 150)))
			{
				bool canPrev = s.InspectHistoryIndex > 0 && s.InspectHistory.Count > 1;
				bool canNext = s.InspectHistoryIndex >= 0 && s.InspectHistoryIndex + 1 < s.InspectHistory.Count;
				if (ui.Button("insp_hprev", "◀").FontSize(11.5f).Pad(3f)
					.Bg(canPrev ? BtnSurface : EgoColor.FromRgba(18, 24, 38, 180))
					.Border(1f, canPrev ? BtnBorder : EgoColor.FromRgba(58, 72, 96, 120))
					.Color(canPrev ? EgoColor.White : ColorMuted).Clicked() && canPrev)
				{
					s.InspectorOverviewMode = false;
					cb.EmitHudAction("inspect_history_prev");
				}
				string histLbl = s.InspectHistory.Count > 0 ? $"史 {s.InspectHistoryIndex + 1}/{s.InspectHistory.Count}" : "历史 0";
				ui.Label("insp_hcnt", histLbl).FontSize(11f).Color(ColorMuted);
				if (ui.Button("insp_hnext", "▶").FontSize(11.5f).Pad(3f)
					.Bg(canNext ? BtnSurface : EgoColor.FromRgba(18, 24, 38, 180))
					.Border(1f, canNext ? BtnBorder : EgoColor.FromRgba(58, 72, 96, 120))
					.Color(canNext ? EgoColor.White : ColorMuted).Clicked() && canNext)
				{
					s.InspectorOverviewMode = false;
					cb.EmitHudAction("inspect_history_next");
				}
				ui.Div("insp_nav_sp").Grow(1f).Dispose();
				if (ui.Button("insp_6z", s.InspectorOverviewMode ? "回卡详" : "6区总览 [O]").Bold().FontSize(11.5f).Pad(4f)
					.Bg(s.InspectorOverviewMode ? PrimaryBtnBg : EgoColor.FromHex("#3A3218"))
					.Border(1.2f, s.InspectorOverviewMode ? PrimaryBtnBorder : BorderGold)
					.Color(s.InspectorOverviewMode ? ColorLime : BorderGold).Clicked())
				{
					s.InspectorOverviewMode = !s.InspectorOverviewMode;
				}
			}

			if (s.InspectorOverviewMode)
			{
				RenderSixZoneOverviewWall(ui, s, drawerW, in cb);
				return;
			}

			using (ui.Column("insp_body").Grow(1f).Pad(10f).Gap(8f))
			{
				using (ui.Row("insp_top").Gap(10f).Shrink(0f).Align(EgoAlign.Start))
				{
					if (s.CardArtTextureId != 0)
					{
						bool isSq = s.CardArtAspect >= 0.85f;
						float artW = isSq ? 104f : 96f;
						float artH = isSq ? 104f : 138f;
						using (ui.Div("insp_art_frame").Size(artW + 6f, artH + 6f).Pad(3f).Shrink(0f)
							.Bg(frameBg).Border(1.4f, frameBorder).Radius(5f))
						{
							if (ui.Image("insp_art", s.CardArtTextureId).Size(artW, artH).Interactive().Clicked())
								s.CardDetailLightboxOpen = true;
						}
					}

					float statColW = s.CardArtTextureId != 0 ? (drawerW - 20f - (s.CardArtAspect >= 0.85f ? 120f : 112f)) : (drawerW - 20f);
					using (ui.Column("insp_stats").Width(statColW).Gap(6f))
					{
						if (!string.IsNullOrWhiteSpace(s.CardAtkText) || !string.IsNullOrWhiteSpace(s.CardDefText))
						{
							static EgoColor TrendColor(int tr) => tr > 0
								? EgoColor.FromHex("#6BFF8E")
								: (tr < 0 ? EgoColor.FromHex("#FF5C5C") : EgoColor.White);
							using (ui.Column("insp_stat_pill").Pad(6f, 8f).Gap(3f)
								.Bg(EgoColor.FromRgba(16, 24, 38, 225)).Border(1f, EgoColor.FromRgba(96, 128, 174, 150)).Radius(5f))
							{
								if (!string.IsNullOrWhiteSpace(s.CardAtkText))
									ui.Label("insp_atk", s.CardAtkText).Bold().Width(statColW - 18f).FontSize(13.2f).Color(TrendColor(s.CardAtkTrend));
								if (!string.IsNullOrWhiteSpace(s.CardDefText))
									ui.Label("insp_def", s.CardDefText).Bold().Width(statColW - 18f).FontSize(13.2f).Color(TrendColor(s.CardDefTrend));
							}
						}
						else if (!string.IsNullOrWhiteSpace(s.CardStatBadge))
						{
							EgoColor statCol = s.CardStatTrend > 0
								? EgoColor.FromHex("#4CEBFF")
								: (s.CardStatTrend < 0 ? EgoColor.FromHex("#FF5C5C") : EgoColor.White);
							using (ui.Column("insp_stat_pill").Pad(6f, 8f).Gap(3f)
								.Bg(EgoColor.FromRgba(16, 24, 38, 225)).Border(1f, EgoColor.FromRgba(96, 128, 174, 150)).Radius(5f))
							{
								string[] statLines = s.CardStatBadge.Split(" / ", StringSplitOptions.RemoveEmptyEntries);
								for (int si = 0; si < statLines.Length; si++)
									ui.Label($"insp_st_{si}", statLines[si].Trim()).Bold().Width(statColW - 18f).FontSize(13.5f).Color(statCol);
							}
						}
						if (s.CardArtTextureId != 0 && ui.Button("insp_detail_btn", "放大卡图").Bold()
							.Bg(EgoColor.FromRgba(20, 44, 68, 228)).Border(1.2f, BorderCyan).Color(EgoColor.FromHex("#DCEEFF")).FontSize(11.5f).Pad(5f).Clicked())
							s.CardDetailLightboxOpen = true;
					}
				}

				// P1: Effect-Disabled warning banner & Counter list strip
				if (s.CardIsDisabled)
				{
					using (ui.Row("insp_dis_bar").Pad(4f, 8f).Shrink(0f)
						.Bg(EgoColor.FromRgba(110, 18, 28, 232)).Border(1.2f, EgoColor.FromHex("#FF5C66")).Radius(4f))
					{
						ui.Label("insp_dis_txt", "✖ 当前卡片效果已被无效化").Bold().FontSize(12f).Color(EgoColor.FromHex("#FFE0E2"));
					}
				}
				if (!string.IsNullOrWhiteSpace(s.CardCountersSummary))
				{
					using (ui.Row("insp_cnt_bar").Pad(4f, 8f).Shrink(0f)
						.Bg(EgoColor.FromRgba(56, 44, 12, 230)).Border(1.1f, BorderGold).Radius(4f))
					{
						ui.Label("insp_cnt_txt", $"◈ {s.CardCountersSummary}").Bold().Width(drawerW - 38f).FontSize(11.8f).Color(ColorLime);
					}
				}

				// P1: Interactive Xyz Overlay Material strip (click any attached material to inspect its full card!)
				if (s.CardOverlays.Count > 0)
				{
					using (ui.Column("insp_ov_box").Shrink(0f).Pad(5f, 7f).Gap(4f)
						.Bg(EgoColor.FromRgba(18, 16, 34, 228)).Border(1.2f, BorderGold).Radius(5f))
					{
						ui.Label("insp_ov_hdr", $"✦ 超量素材 ({s.CardOverlays.Count} 张 · 点击检视)").Bold().FontSize(11.5f).Color(BorderGold);
						using (ui.Row("insp_ov_row").Wrap().Gap(4f))
						{
							for (int oi = 0; oi < s.CardOverlays.Count; oi++)
							{
								var ov = s.CardOverlays[oi];
								using (ui.Key(oi))
								{
									string shortNm = ov.Name.Length > 7 ? ov.Name[..7] + "…" : ov.Name;
									if (ui.Button("ov_chip", shortNm).FontSize(11f).Pad(3f)
										.Bg(EgoColor.FromRgba(34, 30, 58, 240)).Border(1f, BorderGold).Color(EgoColor.White).Clicked())
									{
										cb.InspectCard(ov.CardData);
									}
								}
							}
						}
					}
				}

				// Master Duel steel-gray [Race / Subtype / Level / Gender] divider strip
				if (!string.IsNullOrWhiteSpace(s.CardMeta))
				{
					using (ui.Row("insp_meta_bar").Pad(5f, 8f).Shrink(0f)
						.Bg(EgoColor.FromRgba(28, 36, 50, 232)).Border(1f, EgoColor.FromRgba(90, 114, 148, 140)).Radius(4f))
					{
						ui.Label("insp_meta", s.CardMeta).Bold().Width(drawerW - 38f).FontSize(11.8f).Color(EgoColor.FromHex("#E6EFFB"));
					}
				}

				using (ui.Scroll("insp_desc_scroll").Grow(1f).Pad(4f)
					.Bg(EgoColor.FromRgba(12, 18, 28, 180)).Radius(5f))
				{
					ui.Label("insp_desc", s.CardDesc).Width(drawerW - 32f).FontSize(13.2f).Color(EgoColor.FromHex("#EAF0FA"));
				}
			}
		}
	}

	/// <summary>
	/// P2 YGOPro2 风格「6 区全局公开监控墙」+ 对手已暴露公开情报：
	/// 在左侧抽屉内免切页签同屏一览双方墓地 / 除外 / 表侧额外与对手已暴露情报，点击任意缩略图直看详情。
	/// </summary>
	private static void RenderSixZoneOverviewWall(EgoUi ui, DuelHudState s, float drawerW, in Callbacks cb)
	{
		using (ui.Scroll("insp_6z_scroll").Grow(1f).Pad(8f).Gap(8f))
		{
			if (s.OverviewOppExposed.Count > 0)
			{
				RenderOverviewZoneSection(
					ui, s, "ov_opp_exp", $"👁 对手已暴露情报 ({s.OverviewOppExposed.Count})",
					"", EgoColor.FromHex("#FFD166"), s.OverviewOppExposed, reverseOrder: true, in cb);
			}

			RenderOverviewZoneSection(ui, s, "ov_s_gy", $"我方墓地 ({s.SelfGraveCount})", "self:GY", ColorSelf, s.OverviewSelfGy, reverseOrder: true, in cb);
			RenderOverviewZoneSection(ui, s, "ov_o_gy", $"对手墓地 ({s.OppGraveCount})", "oppo:GY", ColorOpp, s.OverviewOppGy, reverseOrder: true, in cb);
			RenderOverviewZoneSection(ui, s, "ov_s_ban", $"我方除外 ({s.SelfBanishedCount})", "self:BAN", EgoColor.FromHex("#D68CE8"), s.OverviewSelfBan, reverseOrder: true, in cb);
			RenderOverviewZoneSection(ui, s, "ov_o_ban", $"对手除外 ({s.OppBanishedCount})", "oppo:BAN", EgoColor.FromHex("#F48FB1"), s.OverviewOppBan, reverseOrder: true, in cb);
			RenderOverviewZoneSection(ui, s, "ov_s_ex", $"我方额外 ({s.SelfExtraCount})", "self:EX", BorderGold, s.OverviewSelfEx, reverseOrder: false, in cb);
			RenderOverviewZoneSection(ui, s, "ov_o_ex", $"对手表侧额外 ({s.OverviewOppEx.Count}/{s.OppExtraCount})", "oppo:EX", EgoColor.FromHex("#F4A261"), s.OverviewOppEx, reverseOrder: false, in cb);
		}
	}

	private static void RenderOverviewZoneSection(
		EgoUi ui, DuelHudState s, string id, string title, string pileKey, EgoColor accent,
		List<DuelHudState.PileItem> items, bool reverseOrder, in Callbacks cb)
	{
		using (ui.Column(id).Shrink(0f).Pad(6f, 7f).Gap(5f)
			.Bg(EgoColor.FromRgba(14, 21, 35, 228)).Border(1.1f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, 0.65f)).Radius(6f))
		{
			using (ui.Row(id + "_h").Align(EgoAlign.Center).Gap(6f))
			{
				ui.Label(id + "_t", title).Bold().FontSize(12f).Color(accent).Grow(1f);
				if (!string.IsNullOrEmpty(pileKey) && items.Count > 0 && ui.Button(id + "_open", "展开").FontSize(10.8f).Pad(2f)
					.Bg(BtnSurface).Border(1f, BtnBorder).Color(EgoColor.White).Clicked())
				{
					cb.EmitHudAction("open_pile:" + pileKey);
				}
			}

			if (items.Count == 0)
			{
				ui.Label(id + "_empty", "暂无公开卡片").FontSize(11f).Color(ColorMuted);
				return;
			}

			int showCount = Math.Min(items.Count, 12);
			using (ui.Grid(id + "_grid", EgoGridTemplate.RepeatFr(4)).Gap(4f))
			{
				for (int n = 0; n < showCount; n++)
				{
					int idx = reverseOrder ? (items.Count - 1 - n) : n;
					var it = items[idx];
					using (ui.Key(idx))
					using (var cell = ui.Column("ov_c").Pad(2f).Gap(2f).Align(EgoAlign.Center).Interactive()
						.Bg(DuelHudPrompts.GetCardFrameBg(it.CardType, it.IsHidden))
						.Border(1.2f, DuelHudPrompts.GetCardFrameBorder(it.CardType, it.IsHidden)).Radius(4f))
					{
						if (it.TextureId != 0)
						{
							bool sq = it.TextureAspect >= 0.85f;
							ui.Image("ov_i", it.TextureId).Size(sq ? 54f : 44f, sq ? 54f : 62f);
						}
						string shortN = it.Name.Length > 4 ? it.Name[..4] : it.Name;
						ui.Label("ov_n", shortN).FontSize(10f).Color(EgoColor.White);
						if (!string.IsNullOrEmpty(it.Meta) && string.IsNullOrEmpty(pileKey))
							ui.Label("ov_m", it.Meta).FontSize(9.5f).Color(ColorLime);
						if (cell.Clicked() && !it.IsHidden && it.CardData.Count > 0)
						{
							s.InspectorOverviewMode = false;
							cb.InspectCard(it.CardData);
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// MDPro3 CardDescription.ShowDetail(): Full HD enlarged card preview Lightbox (aspect-accurate 1:1 / 59:86 art + top-aligned scrollable text).
	/// </summary>
	private static void RenderCardDetailLightbox(EgoUi ui, DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float mw = MathF.Min(860f, vpW - 80f);
		float mh = MathF.Min(490f, vpH - 110f);
		bool isSq = s.CardArtAspect >= 0.85f;
		float artW = isSq ? 380f : 292f;
		float artH = isSq ? 380f : 424f;
		float infoW = MathF.Max(260f, mw - 36f - (s.CardArtTextureId != 0 ? (artW + 24f) : 0f));

		using (ui.Row("detail_lightbox")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.5f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(18f).Gap(18f).ZIndex(98)
			.Align(EgoAlign.Stretch)
			.Bg(EgoColor.FromRgba(10, 16, 28, 248)).Border(2f, BorderGold).Radius(12f).Chamfer(0f, 18f, 0f, 0f).Shadow(0f, 16f, 36f).CapturePointer())
		{
			if (s.CardArtTextureId != 0)
			{
				using (ui.Column("lb_art_col").Width(artW + 12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				using (ui.Div("lb_art_frame").Size(artW + 12f, artH + 12f).Pad(6f)
					.Bg(DuelHudPrompts.GetCardFrameBg(s.CardArtType))
					.Border(2f, DuelHudPrompts.GetCardFrameBorder(s.CardArtType)).Radius(8f))
				{
					ui.Image("lb_art", s.CardArtTextureId).Size(artW, artH);
				}
			}

			using (ui.Column("lb_info").Width(infoW).Grow(1f).Gap(10f))
			{
				using (ui.Row("lb_hdr").Gap(8f).Shrink(0f).Align(EgoAlign.Center))
				{
					ui.Label("lb_title", s.CardTitle).Bold().FontSize(21f).Color(BorderGold).Grow(1f);
					if (ui.Button("lb_close", "关闭 (ESC / 右键)").Pad(6f).Clicked())
						s.CardDetailLightboxOpen = false;
				}
				ui.Label("lb_meta", s.CardMeta).Width(infoW).FontSize(14f).Color(ColorSelf);
				if (!string.IsNullOrWhiteSpace(s.CardStatBadge))
				{
					EgoColor statCol = s.CardStatTrend > 0
						? EgoColor.FromHex("#4CEBFF")
						: (s.CardStatTrend < 0 ? EgoColor.FromHex("#FF5C5C") : BorderGold);
					ui.Label("lb_stats", s.CardStatBadge).Bold().Width(infoW).FontSize(17f).Color(statCol);
				}
				using (ui.Scroll("lb_desc_scroll").Grow(1f).Pad(4f)
					.Bg(EgoColor.FromRgba(16, 24, 40, 190)).Border(1f, EgoColor.FromRgba(78, 168, 222, 85)).Radius(6f))
				{
					ui.Label("lb_desc", s.CardDesc).Width(infoW - 14f).FontSize(15.5f).Color(EgoColor.FromHex("#F1F5FD"));
				}
			}
		}
	}

	/// <summary>
	/// MDPro3 / Master Duel style right-side CardList drawer:
	/// Never blocks the center 3D duel field or left Card Inspector; supports 1-col / 3-col toggle & instant zone switching.
	/// </summary>
	private static void RenderCardListDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float drawerW = s.PileThreeCol ? 448f : 216f;
		float drawerH = MathF.Max(280f, vpH - 164f);
		float targetX = MathF.Max(16f, vpW - drawerW - 10f);
		float t = Math.Clamp(s.PileSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;

		using (ui.Column("pile_drawer")
			.Position(EgoPosition.Fixed).Inset(80f, leftX).Size(drawerW, drawerH).Pad(10f).Gap(7f).ZIndex(65)
			.Bg(EgoColor.FromRgba(8, 12, 20, 240)).Border(1.5f, BorderGold).Radius(8f).Shadow(0f, 8f, 22f).CapturePointer())
		{
			using (ui.Row("pm_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("pm_title", s.PileTitle).Bold().FontSize(15.5f).Color(BorderGold).Grow(1f);
				if (ui.Button("pm_layout", s.PileThreeCol ? "1列" : "3列").Bold().Bg(BtnSurface).Border(1.3f, BtnBorder).Pad(4f).Clicked())
					s.PileThreeCol = !s.PileThreeCol;
				if (ui.Button("pm_close_x", "X").Bold().Bg(EgoColor.FromHex("#3D2B3D")).Border(1.3f, EgoColor.FromHex("#B87A90")).Pad(4f).Clicked())
					s.PileModalOpen = false;
			}

			if (s.PileThreeCol && !string.IsNullOrWhiteSpace(s.PileSubtitle))
				ui.Label("pm_sub", s.PileSubtitle).FontSize(11.5f).Color(ColorMuted).Shrink(0f);

			// Quick zone switcher pills (MDPro3 / YGOPro2 style — crisp elevated borders)
			using (ui.Row("pm_tabs").Wrap().Shrink(0f).Gap(4f))
			{
				RenderPileTab(ui, s, "self:GY", $"墓{s.SelfGraveCount}", in cb);
				RenderPileTab(ui, s, "self:BAN", $"除{s.SelfBanishedCount}", in cb);
				RenderPileTab(ui, s, "self:EX", $"额{s.SelfExtraCount}", in cb);
				RenderPileTab(ui, s, "self:DECK", $"主{s.SelfDeckCount}", in cb);
				RenderPileTab(ui, s, "oppo:GY", $"敌墓{s.OppGraveCount}", in cb);
				RenderPileTab(ui, s, "oppo:BAN", $"敌除{s.OppBanishedCount}", in cb);
				RenderPileTab(ui, s, "oppo:EX", $"敌额{s.OppExtraCount}", in cb);
			}

			using (ui.Scroll("pm_scroll").Grow(1f).Gap(6f))
			{
				if (s.PileItems.Count == 0)
				{
					string emptyMsg = s.ActivePileKey == "oppo:EX"
						? "对手额外卡组暂无表侧公开卡片（战争迷雾保护）。"
						: "该区域当前没有卡片。";
					ui.Label("pm_empty", emptyMsg).FontSize(13f).Color(ColorMuted);
				}
				else
				{
					// MDPro3 CardList renders Graveyard/Banished newest-on-top; Extra/Deck in order.
					// P1 YGOPro2 smart priority: pin actionable (prefered) cards to the top & offer 1-click "仅可发动" filter!
					bool reverseOrder = s.ActivePileKey.EndsWith(":GY", StringComparison.Ordinal) ||
										s.ActivePileKey.EndsWith(":BAN", StringComparison.Ordinal);
					var cols = s.PileThreeCol ? EgoGridTemplate.RepeatFr(3) : EgoGridTemplate.RepeatFr(1);
					bool isSelfActionablePile = s.ActivePileKey is "self:EX" or "self:GY" or "self:BAN";

					var orderedEntries = new List<(int OrigIdx, DuelHudState.PileItem Item, List<DuelHudState.ContextAction>? Acts)>(s.PileItems.Count);
					int actionableTotal = 0;
					for (int n = 0; n < s.PileItems.Count; n++)
					{
						int idx = reverseOrder ? (s.PileItems.Count - 1 - n) : n;
						var item = s.PileItems[idx];
						int cardCode = item.CardData.ContainsKey("code") ? item.CardData["code"].AsInt32() : 0;
						int cardSeq = item.CardData.ContainsKey("sequence") ? item.CardData["sequence"].AsInt32() : -1;
						List<DuelHudState.ContextAction>? cardActs = null;
						if (isSelfActionablePile && cardCode > 0)
						{
							if (cardSeq >= 0)
								s.PileActionsByZoneSeq.TryGetValue($"{s.ActivePileKey}|{cardCode}|{cardSeq}", out cardActs);
							if ((cardActs is null || cardActs.Count == 0) && (s.ActivePileKey == "self:EX" || cardSeq < 0))
								s.PileActionsByZoneCode.TryGetValue($"{s.ActivePileKey}|{cardCode}", out cardActs);
						}
						if (cardActs is { Count: > 0 }) actionableTotal++;
						orderedEntries.Add((idx, item, cardActs));
					}

					if (actionableTotal > 0)
					{
						orderedEntries.Sort(static (a, b) =>
						{
							bool ha = a.Acts is { Count: > 0 };
							bool hb = b.Acts is { Count: > 0 };
							return ha == hb ? 0 : (ha ? -1 : 1);
						});
						using (ui.Row("pm_act_filter").Shrink(0f).Gap(6f).Align(EgoAlign.Center))
						{
							if (ui.Button("pm_only_act", s.PileActionableOnly ? $"✦ 仅看可操作 ({actionableTotal}) · 显示全部" : $"✦ 可操作置顶 ({actionableTotal}) · 仅看可操作")
								.Bold().FontSize(11.8f).Pad(4f)
								.Bg(s.PileActionableOnly ? PrimaryBtnBg : EgoColor.FromHex("#4A3912"))
								.Border(1.4f, s.PileActionableOnly ? PrimaryBtnBorder : ColorLime)
								.Color(ColorLime).Clicked())
							{
								s.PileActionableOnly = !s.PileActionableOnly;
							}
						}
					}
					else if (s.PileActionableOnly)
					{
						s.PileActionableOnly = false;
					}

					using (ui.Grid("pm_grid", cols).Gap(6f))
					{
						for (int n = 0; n < orderedEntries.Count; n++)
						{
							var (idx, item, cardActs) = orderedEntries[n];
							bool hasActions = cardActs is { Count: > 0 };
							if (s.PileActionableOnly && !hasActions)
								continue;

							EgoColor cardBg = DuelHudPrompts.GetCardFrameBg(item.CardType, item.IsHidden);
							EgoColor cardBorder = hasActions
								? ColorLime
								: DuelHudPrompts.GetCardFrameBorder(item.CardType, item.IsHidden);

							using (ui.Key(idx))
							using (var cardTile = ui.Column("pile_card").Pad(5f).Gap(4f).Align(EgoAlign.Center).Interactive()
								.Bg(cardBg).Border(hasActions ? 2.5f : 1.6f, cardBorder).Radius(7f))
							{
								bool imgHovered = false;
								bool imgClicked = false;
								if (item.TextureId != 0)
								{
									bool isSq = item.TextureAspect >= 0.85f;
									float cw = s.PileThreeCol ? (isSq ? 92f : 82f) : (isSq ? 128f : 108f);
									float ch = s.PileThreeCol ? (isSq ? 92f : 118f) : (isSq ? 128f : 154f);
									using (ui.Div("pile_art_bg").Size(cw + 4f, ch + 4f).Pad(2f)
										.Bg(EgoColor.FromRgba(6, 10, 18, 232)).Border(1.1f, cardBorder).Radius(4f))
									{
										var ih = ui.Image("art", item.TextureId).Size(cw, ch).Interactive();
										imgHovered = ih.Hovered();
										imgClicked = ih.Clicked();
									}
								}

								// Clean borderless nameplate integrated directly into card frame (NO ugly dark button box!)
								float lblW = s.PileThreeCol ? 118f : 170f;
								using (ui.Column("pile_name_band").Width(lblW).Pad(3f, 3f).Gap(2f).Align(EgoAlign.Center)
									.Bg(EgoColor.FromRgba(6, 10, 18, 118)).Radius(4f))
								{
									ui.Label("card_name", item.Name).Bold().Width(lblW - 4f).FontSize(s.PileThreeCol ? 11.2f : 13.5f).Color(EgoColor.White);
									if (!string.IsNullOrEmpty(item.Meta))
										ui.Label("meta", item.Meta).Bold().Width(lblW - 4f).FontSize(10.8f).Color(EgoColor.FromHex("#FFE89C"));
								}

								bool hoveredAnywhere = cardTile.ContainsPointer() || imgHovered;
								bool clickedAnywhere = imgClicked || cardTile.Clicked();
								if (hoveredAnywhere || clickedAnywhere)
								{
									s.InspectorOverviewMode = false;
									s.InspectorOpen = true;
									cb.InspectCard(item.CardData);
								}

								if (hasActions && cardActs is not null)
								{
									for (int a = 0; a < cardActs.Count; a++)
									{
										var act = cardActs[a];
										using (ui.Key(act.ActionIndex))
										{
											bool isAct = act.Kind == "activate";
											EgoColor actBg = isAct ? EgoColor.FromHex("#9B6C12") : PrimaryBtnBg;
											EgoColor actBd = isAct ? ColorLime : PrimaryBtnBorder;
											if (ui.Button("pile_act", act.Verb).Bold().Bg(actBg).Border(1.5f, actBd).Color(ColorLime).Pad(4f).Clicked())
											{
												s.PileModalOpen = false;
												cb.SubmitSingle(s.PileActionPromptId, act.ActionIndex);
											}
										}
									}
								}
							}
						}
					}
				}
			}
		}
	}

	private static void RenderPileTab(EgoUi ui, DuelHudState s, string zoneKey, string label, in Callbacks cb)
	{
		bool active = string.Equals(s.ActivePileKey, zoneKey, StringComparison.Ordinal);
		bool actionable = (zoneKey == "self:EX" && s.SelfExtraActionable)
			|| (zoneKey == "self:GY" && s.SelfGraveActionable)
			|| (zoneKey == "self:BAN" && s.SelfBanishedActionable);
		string txt = actionable ? $"✦{label}" : label;
		var btn = ui.Button(zoneKey, txt).Pad(4f)
			.Bg(active ? EgoColor.FromHex("#1D6F9E") : (actionable ? EgoColor.FromHex("#5C4410") : BtnSurface))
			.Border(actionable ? 1.8f : 1.3f, actionable ? ColorLime : (active ? ColorSelf : BtnBorder))
			.Color(actionable ? ColorLime : (active ? EgoColor.White : EgoColor.FromHex("#DDE9FA")));
		if (active || actionable) btn.Bold();
		if (btn.Clicked()) cb.EmitHudAction("open_pile:" + zoneKey);
	}

	/// <summary>
	/// Master Duel / MDPro3 slim right-edge DuelLog drawer + P2 Real-Time Advantage Scoreboard (卡差/场差/血差).
	/// </summary>
	private static void RenderLogDrawer(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.LogSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		const float drawerW = 330f;
		float targetX = vpW - (drawerW + 10f);
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;
		using (ui.Column("log_drawer")
			.Position(EgoPosition.Fixed).Inset(80f, leftX).Width(drawerW).Height(MathF.Max(280f, vpH - 166f)).Pad(8f).Gap(6f).ZIndex(60)
			.Bg(EgoColor.FromRgba(8, 12, 20, 240)).Border(1.4f, EgoColor.FromRgba(78, 122, 168, 210)).Radius(8f).CapturePointer())
		{
			using (ui.Row("log_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("log_title", $"战报与卡差 ({s.LogItems.Count})").Bold().FontSize(14f).Color(BorderGold).Grow(1f);
				if (ui.Button("log_x", "X").Bg(EgoColor.FromHex("#3D2B3D")).Border(1.2f, EgoColor.FromHex("#B87A90")).FontSize(11.5f).Pad(3f).Clicked()) s.LogOpen = false;
			}

			// P2 YGOPro2 实时战况与卡差总览条（资源卡差 / 手牌 / 场面 / 血差）
			int selfField = s.SelfMonsterCount + s.SelfSpellCount;
			int oppField = s.OppMonsterCount + s.OppSpellCount;
			int cardAdv = (s.SelfHandCount + selfField) - (s.OppHandCount + oppField);
			int lpDiff = s.SelfLpTarget - s.OppLpTarget;
			EgoColor advCol = cardAdv > 0 ? EgoColor.FromHex("#6BFF8E") : (cardAdv < 0 ? EgoColor.FromHex("#FF6E6E") : EgoColor.White);
			EgoColor lpCol = lpDiff > 0 ? ColorSelf : (lpDiff < 0 ? ColorOpp : EgoColor.White);

			using (ui.Column("log_adv_box").Shrink(0f).Pad(6f, 8f).Gap(4f)
				.Bg(EgoColor.FromRgba(14, 22, 38, 236)).Border(1.2f, BorderCyan).Radius(6f))
			{
				using (ui.Row("log_adv_r1").Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("adv_card", $"卡差 {(cardAdv > 0 ? "+" : "")}{cardAdv}").Bold().FontSize(12.8f).Color(advCol).Grow(1f);
					ui.Label("adv_lp", $"血差 {(lpDiff > 0 ? "+" : "")}{lpDiff}").Bold().FontSize(12.2f).Color(lpCol);
				}
				using (ui.Row("log_adv_r2").Gap(8f).Align(EgoAlign.Center))
				{
					ui.Label("adv_h", $"手牌 {s.SelfHandCount}:{s.OppHandCount}").FontSize(11.5f).Color(ColorSelf).Grow(1f);
					ui.Label("adv_f", $"场上 {selfField}:{oppField}").FontSize(11.5f).Color(BorderGold);
					ui.Label("adv_g", $"墓 {s.SelfGraveCount}:{s.OppGraveCount}").FontSize(11.5f).Color(ColorMuted);
				}
				if (s.OverviewOppExposed.Count > 0)
				{
					if (ui.Button("adv_exp_btn", $"👁 对手已暴露情报 ({s.OverviewOppExposed.Count} 张 · 点此查看)")
						.Bold().FontSize(11.2f).Pad(4f)
						.Bg(EgoColor.FromHex("#523C12")).Border(1.1f, BorderGold).Color(ColorLime).Clicked())
					{
						s.InspectorOpen = true;
						s.InspectorOverviewMode = true;
					}
				}
			}

			using (ui.Scroll("log_scroll").Grow(1f).Gap(4f))
			{
				int count = Math.Min(s.LogItems.Count, 120);
				for (int idx = 0; idx < count; idx++)
				{
					var item = s.LogItems[idx];
					using (ui.Key(idx))
					{
						if (item.IsHeader)
						{
							using (ui.Row("lh").Height(28f).Shrink(0f).Pad(2f, 7f).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(26, 36, 54, 235)).Border(1f, EgoColor.FromRgba(208, 174, 92, 175)).Radius(4f))
							{
								ui.Label("lht", item.CardTitle).Bold().FontSize(11.5f).Color(BorderGold);
							}
							continue;
						}

						bool isSelf = string.Equals(item.Side, "self", StringComparison.OrdinalIgnoreCase);
						EgoColor stripeCol = isSelf ? ColorSelf : ColorOpp;
						float indentPad = item.IsChainIndent ? 10f : 0f;
						bool hasCard = !string.IsNullOrWhiteSpace(item.CardTitle) && item.TextureId != 0;
						float rowH = !string.IsNullOrWhiteSpace(item.CardTitle) ? 56f : 40f;
						float textW = drawerW - 42f - indentPad - (hasCard ? 44f : 38f);

						using (var rowScope = ui.Row("lr").Height(rowH).Shrink(0f).Pad(4f, 6f).Gap(6f).Align(EgoAlign.Center).Interactive()
							.Bg(EgoColor.FromRgba(16, 22, 34, 230)).Border(1f, EgoColor.FromRgba(56, 78, 110, 145)).Radius(5f))
						{
							if (indentPad > 0f)
								ui.Div("ind").Width(indentPad).Shrink(0f).Dispose();

							ui.Div("stripe").Width(3.5f).Height(rowH - 12f).Bg(stripeCol).Radius(2f).Shrink(0f).Dispose();

							if (hasCard)
							{
								bool isSq = item.TextureAspect >= 0.85f;
								ui.Image("lart", item.TextureId).Size(isSq ? 36f : 27f, isSq ? 36f : 40f).Shrink(0f);
							}
							else
							{
								bool isLp = item.Summary.Contains("LP", StringComparison.Ordinal);
								string badgeTxt = isLp ? "LP" : (isSelf ? "我" : "敌");
								EgoColor badgeBg = isLp
									? (item.Summary.Contains('+') ? EgoColor.FromHex("#1D5C48") : EgoColor.FromHex("#7A2830"))
									: (isSelf ? EgoColor.FromHex("#1A4F7A") : EgoColor.FromHex("#7A332A"));
								using (ui.Row("lbadge").Size(30f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Bg(badgeBg).Radius(4f).Shrink(0f))
									ui.Label("lbt", badgeTxt).Bold().FontSize(10.8f).Color(EgoColor.White);
							}

							using (ui.Column("ltxt").Width(textW).Gap(2f).Grow(1f))
							{
								if (!string.IsNullOrWhiteSpace(item.CardTitle))
								{
									string titleLine = string.IsNullOrEmpty(item.ZoneTag)
										? item.CardTitle
										: $"[{item.ZoneTag}] {item.CardTitle}";
									ui.Label("lt1", titleLine).Bold().Width(textW).FontSize(11.8f).Color(EgoColor.White);
									ui.Label("lt2", item.Summary).Width(textW).FontSize(11.2f).Color(EgoColor.FromHex("#9CBCE2"));
								}
								else
								{
									string sideLbl = isSelf ? "我方" : "对手";
									ui.Label("lt1", $"{sideLbl} · {item.Summary}").Bold().Width(textW).FontSize(12f).Color(EgoColor.FromHex("#EAF2FF"));
								}
							}

							if (rowScope.Clicked() && item.CardData.Count > 0)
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
}
