using EgoGui.Core;
using EgoGui.Spine;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// MDPro3 / Master Duel / YGOPro2 specialized prompt modals &amp; Boss Summon Cut-In overlay.
/// Modeled directly on MDPro3's <c>PopupDuelSelectCard.prefab</c>, <c>PopupDuelSelectCardItem.prefab</c>,
/// <c>PopupDuelYesOrNo.prefab</c>, and <c>PopupDuelPosition.prefab</c>.
/// </summary>
public static class DuelHudPrompts
{
	private static EgoColor BgScrim => CyberTokens.BackdropDim.WithAlpha(0.55f);
	private static EgoColor BgCard => CyberTokens.BgSubmenuRow;
	private static EgoColor BgWell => CyberTokens.IsLight ? CyberTokens.BgInputDark : CyberTokens.BgSettingCard;
	private static EgoColor BgEffectWell => CyberTokens.IsLight ? CyberTokens.BgInputDark : EgoColor.FromRgba(6, 12, 22, 226);
	private static EgoColor BorderCyan => CyberTokens.CyanRule;
	private static EgoColor BorderGold => CyberTokens.Gold;
	private static EgoColor ColorSelf => CyberTokens.CyanBright;
	private static EgoColor ColorSubBright => CyberTokens.TextPrimary;
	private static EgoColor ColorMuted => CyberTokens.TextMuted;
	private static EgoColor ColorLime => CyberTokens.LimeBright;
	private static EgoColor PrimaryBtnBg => CyberTokens.LimeSelectedTint;
	private static EgoColor PrimaryBtnBorder => CyberTokens.LimeBright;
	private static EgoColor SecondaryBtnBg => CyberTokens.BgSubmenuRow;
	private static EgoColor SecondaryBtnBorder => CyberTokens.SilverBorder;

	public static EgoColor GetCardFrameBg(int cardType, bool hidden = false)
	{
		if (hidden || cardType == 0) return BgCard;
		if ((cardType & 0x4) != 0) return EgoColor.FromRgba(94, 30, 70, 246);        // Trap (品红紫)
		if ((cardType & 0x2) != 0) return EgoColor.FromRgba(18, 76, 66, 246);        // Spell (翠青绿)
		if ((cardType & 0x4000000) != 0) return EgoColor.FromRgba(17, 52, 102, 248); // Link (连接蓝)
		if ((cardType & 0x800000) != 0) return EgoColor.FromRgba(24, 28, 42, 250);   // Xyz (超量黑)
		if ((cardType & 0x2000) != 0) return EgoColor.FromRgba(74, 84, 102, 246);    // Synchro (同调银白)
		if ((cardType & 0x40) != 0) return EgoColor.FromRgba(72, 36, 114, 248);      // Fusion (融合紫)
		if ((cardType & 0x80) != 0) return EgoColor.FromRgba(28, 58, 108, 248);      // Ritual (仪式蓝)
		if ((cardType & 0x20) != 0) return EgoColor.FromRgba(92, 52, 26, 248);       // Effect Monster (效果橙棕)
		return EgoColor.FromRgba(96, 78, 34, 248);                                   // Normal Monster (通常金黄)
	}

	public static EgoColor GetCardFrameBorder(int cardType, bool hidden = false)
	{
		if (hidden || cardType == 0) return BorderCyan;
		if ((cardType & 0x4) != 0) return EgoColor.FromHex("#E675BA");
		if ((cardType & 0x2) != 0) return EgoColor.FromHex("#44E0C0");
		if ((cardType & 0x4000000) != 0) return EgoColor.FromHex("#4AC8FF");
		if ((cardType & 0x800000) != 0) return EgoColor.FromHex("#F4CF72");
		if ((cardType & 0x2000) != 0) return EgoColor.FromHex("#E2ECFA");
		if ((cardType & 0x40) != 0) return EgoColor.FromHex("#C68CFF");
		if ((cardType & 0x80) != 0) return EgoColor.FromHex("#78B8FF");
		if ((cardType & 0x20) != 0) return EgoColor.FromHex("#F2A358");
		return EgoColor.FromHex("#F0CD6E");
	}

	private static float MeasureSlashButtonWidth(EgoUi ui, string label, float fontSize = 14f, float minWidth = 144f)
	{
		if (string.IsNullOrEmpty(label)) return minWidth;
		float textW = ui.MeasureText(label, fontSize, bold: true).X;
		return MathF.Max(minWidth, MathF.Ceiling(textW + 44f));
	}

	private static float ComputeCenteredModalLeft(EgoUi ui, DuelHudState s, float mw, float edgeMargin = 32f)
	{
		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		float usableLeft = sa.Left + edgeMargin;
		float usableRight = vpW - sa.Right - edgeMargin;
		float centered = sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f;

		// Keep modal centered on ultrawide (2560x1080); only nudge right if it would overlap the Left Card Inspector!
		bool inspectorBeside = s.InspectorSlide01 > 0.05f && vpW >= 960f;
		float minLeft = inspectorBeside ? (362f + sa.Left) : usableLeft;
		float maxLeft = MathF.Max(usableLeft, usableRight - mw);
		return Math.Clamp(MathF.Max(centered, minLeft), usableLeft, maxLeft);
	}

	private static float ComputeModalMaxWidth(EgoUi ui, DuelHudState s, float edgeMargin = 32f)
	{
		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		bool inspectorBeside = s.InspectorSlide01 > 0.05f && vpW >= 960f;
		float left = inspectorBeside ? (362f + sa.Left) : (sa.Left + edgeMargin);
		float right = vpW - sa.Right - edgeMargin;
		return MathF.Max(320f, right - left);
	}

	private static bool RenderPeekBoardButton(EgoUi ui, string id)
	{
		EgoVec2 tm = ui.MeasureText("查看场地", 12.5f, bold: true);
		float h = MathF.Max(30f, MathF.Ceiling(tm.Y + 10f));
		using var btn = ui.Row(id).Height(h).Pad(0f, 10f).Gap(5f).Shrink(0f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center)
			.Bg(CyberTokens.BgBlackBtn).Border(1.3f, CyberTokens.CyanBright).Radius(4f).Interactive();
		bool hov = btn.Result().Hovered;
		if (hov)
		{
			ref EgoNodeStyle st = ref ui.Arena.Get(btn.NodeIndex).Style;
			st.Background = CyberTokens.BgBlackBtnHover;
			st.BorderColor = CyberTokens.LimeBright;
		}
		EgoColor bg = hov ? CyberTokens.BgBlackBtnHover : CyberTokens.BgBlackBtn;
		EgoColor col = (hov ? CyberTokens.LimeBright : CyberTokens.CyanBright).EnsureReadableOn(bg, 4.5f);
		CyberIcons.Render(ui, $"{id}_ic", CyberIcon.Eye, 14f, col);
		ui.Label($"{id}_t", "查看场地").Bold().FontSize(12.5f).Color(col).NoWrap();
		return btn.Clicked();
	}

	private static void RenderModalScrim(EgoUi ui)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		using (ui.Div("modal_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(92)
			.Bg(BgScrim).CapturePointer())
		{
		}
	}

	/// <summary>
	/// Master Duel / MDPro3 dramatic diagonal Summon Cut-In banner for Fusion/Synchro/Xyz/Link/Ritual/Pendulum/Ace summons.
	/// </summary>
	public static void RenderSummonCutIn(EgoUi ui, DuelHudState s)
	{
		if (s.SummonCutInTimer <= 0f || string.IsNullOrWhiteSpace(s.SummonCutInName))
			return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float total = MathF.Max(0.45f, s.SummonCutInDuration);
		float elapsed = Math.Clamp(total - s.SummonCutInTimer, 0f, total);
		float inF = Math.Clamp(elapsed / MathF.Max(0.10f, total * 0.18f), 0f, 1f);
		float outF = Math.Clamp(s.SummonCutInTimer / MathF.Max(0.12f, total * 0.22f), 0f, 1f);
		float inEase = 1f - (1f - inF) * (1f - inF);
		float outEase = 1f - (1f - outF) * (1f - outF);
		float alpha = MathF.Min(inEase, outEase);
		float slideX = ui.Input.ReducedMotion ? 0f : ((1f - inEase) * -180f + (1f - outEase) * 180f);

		EgoColor accent = s.SummonCutInCategory switch
		{
			"fusion" => EgoColor.FromHex("#C77DFF"),
			"synchro" => EgoColor.FromHex("#5CE8B6"),
			"xyz" => EgoColor.FromHex("#F4C95D"),
			"link" => EgoColor.FromHex("#38C8FF"),
			"ritual" => EgoColor.FromHex("#5E9EFF"),
			"pendulum" => EgoColor.FromHex("#3EE6C4"),
			"tribute_high" or "tribute_mid" => EgoColor.FromHex("#F4A261"),
			_ => BorderGold,
		};

		EgoEdges sa = ui.Input.SafeArea;
		float bw = MathF.Min(680f, MathF.Max(320f, vpW - sa.Left - sa.Right - 48f));
		float topY = MathF.Max(sa.Top + 62f, vpH * 0.25f);
		float leftX = sa.Left + (vpW - sa.Left - sa.Right - bw) * 0.5f + slideX;

		using (ui.Row("summon_cutin")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(bw).Pad(12f, 20f).Gap(16f).ZIndex(88)
			.Align(EgoAlign.Center)
			.Bg(EgoColor.FromFloats(0.04f, 0.07f, 0.14f, 0.96f * alpha))
			.Border(2.5f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, alpha))
			.Radius(10f).Chamfer(24f, 0f, 24f, 0f))
		{
			if (s.SummonCutInSpine is not null)
			{
				using (ui.Div("sc_spine_box").Size(112f, 112f).Shrink(0f).Overflow(EgoOverflow.Hidden)
					.Bg(EgoColor.FromFloats(0.06f, 0.09f, 0.18f, alpha))
					.Border(1.5f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, alpha)).Radius(4f))
				{
					var opts = new EgoSpineDrawOptions(
						FitMode: EgoSpineFitMode.Contain,
						FillRatio: 0.92f,
						Tint: EgoColor.FromFloats(1f, 1f, 1f, alpha),
						FlipY: true);
					ui.Spine("sc_spine_live", s.SummonCutInSpine, opts).Size(112f, 112f);
				}
			}
			else if (s.SummonCutInTexId != 0)
			{
				bool sq = s.SummonCutInAspect >= 0.85f;
				float aw = sq ? 106f : 76f;
				float ah = sq ? 106f : 110f;
				using (ui.Div("sc_art_box").Size(aw + 4f, ah + 4f).Pad(2f).Shrink(0f)
					.Bg(EgoColor.FromFloats(0.06f, 0.09f, 0.18f, alpha))
					.Border(1.5f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, alpha)).Radius(4f))
				{
					ui.Image("sc_art", s.SummonCutInTexId).Size(aw, ah);
				}
			}

			using (ui.Column("sc_txt").Grow(1f).Gap(5f))
			{
				ui.Label("sc_badge", s.SummonCutInBadge).Bold().FontSize(15f).Color(EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, alpha));
				ui.Label("sc_name", s.SummonCutInName).Bold().FontSize(24f).Color(EgoColor.FromFloats(1f, 0.98f, 0.92f, alpha));
				if (!string.IsNullOrWhiteSpace(s.SummonCutInStats))
					ui.Label("sc_stats", s.SummonCutInStats).Bold().FontSize(16f).Color(EgoColor.FromFloats(0.76f, 0.93f, 1f, alpha));
			}
		}
	}

	public static void RenderDecisionModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		if (s.ModalPeeking)
		{
			EgoEdges sa = ui.Input.SafeArea;
			using (ui.Row("peek_bar")
				.Position(EgoPosition.Fixed).Inset(vpH - 126f - sa.Bottom, sa.Left + (vpW - sa.Left - sa.Right - 260f) * 0.5f).Width(260f).Height(48f).ZIndex(95))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_unpeek", "返回选择窗口", 260f, 46f, primary: true, fontSize: 14.5f, icon: CyberIcon.ChevronUp))
					s.ModalPeeking = false;
			}
			return;
		}

		switch (s.ModalMode)
		{
			case "effect_yn":
				RenderEffectYnModal(ui, s, in cb);
				break;
			case "yes_no":
				RenderYesNoModal(ui, s, in cb);
				break;
			case "position":
				RenderPositionModal(ui, s, in cb);
				break;
			case "rps":
				RenderRpsModal(ui, s, in cb);
				break;
			case "turn_order":
				RenderTurnOrderModal(ui, s, in cb);
				break;
			case "option_list":
				RenderOptionListModal(ui, s, in cb);
				break;
			default:
				RenderCardStripModal(ui, s, in cb);
				break;
		}
	}

	/// <summary>
	/// MDPro3 / Master Duel SelectEffectYn: ONE crisp highlighted card + effect text + explicit [发动效果] / [不发动] buttons.
	/// </summary>
	private static void RenderEffectYnModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		if (s.ModalChoices.Count == 0) return;
		RenderModalScrim(ui);

		var card = s.ModalChoices[0];
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float availW = ComputeModalMaxWidth(ui, s, 32f);
		float mw = MathF.Min(720f, availW);
		float mh = MathF.Min(368f, MathF.Max(260f, vpH - sa.Top - sa.Bottom - 28f));
		float leftX = ComputeCenteredModalLeft(ui, s, mw, 32f);
		float topY = sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.50f;
		bool compactH = mh < 310f;
		bool isSq = card.TextureAspect >= 0.85f;
		float artW = compactH ? (isSq ? 116f : 86f) : (isSq ? 168f : 124f);
		float artH = compactH ? (isSq ? 116f : 124f) : (isSq ? 168f : 180f);
		float rightW = MathF.Max(180f, mw - 36f - artW - 26f);

		using (ui.Column("eff_yn_modal")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			using (ui.Row("eyn_hdr").Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("eyn_title", s.ModalTitle).Bold().FontSize(18f).Color(CyberTokens.TextPrimary).Grow(1f);
				if (RenderPeekBoardButton(ui, "eyn_peek"))
					s.ModalPeeking = true;
			}
			CyberPrimitives.CyanGlowDivider(ui, "eyn_div", mw);

			using (ui.Row("eyn_body").Grow(1f).Pad(compactH ? 10f : 14f, 18f).Gap(16f).Align(EgoAlign.Stretch))
			{
				using (var artCol = ui.Column("eyn_art_col").Width(artW + 12f).Shrink(0f).Gap(6f).Align(EgoAlign.Center))
				{
					if (!string.IsNullOrEmpty(card.Badge))
					{
						EgoColor pillBg = card.IsOpponent ? EgoColor.FromHex("#B02830") : EgoColor.FromHex("#1D5F9C");
						using (ui.Row("eyn_loc").Pad(3f, 10f).Justify(EgoJustify.Center).Bg(pillBg).Radius(5f))
							ui.Label("eyn_loc_t", card.Badge).Bold().FontSize(12f).Color(EgoColor.White);
					}
					using (ui.Div("eyn_frame").Size(artW + 8f, artH + 8f).Pad(4f)
						.Bg(GetCardFrameBg(card.CardType)).Border(2f, GetCardFrameBorder(card.CardType)).Radius(4f))
					{
						if (card.TextureId != 0)
							ui.Image("eyn_img", card.TextureId).Size(artW, artH);
					}
					if (artCol.ContainsPointer() && card.CardDetail.Count > 0 && vpW >= 960f)
					{
						s.InspectorOpen = true;
						cb.InspectCard(card.CardDetail);
					}
				}

				using (ui.Column("eyn_info").Width(rightW).Grow(1f).Gap(8f))
				{
					ui.Label("eyn_name", card.Label).Bold().Width(rightW).FontSize(compactH ? 16.5f : 19f).Color(CyberTokens.TextPrimary);
					if (!string.IsNullOrEmpty(card.StatLine))
						ui.Label("eyn_stat", card.StatLine).Bold().Width(rightW).FontSize(14f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f));
					using (ui.Scroll("eyn_scroll").Grow(1f).Pad(8f)
						.Bg(BgEffectWell).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
					{
						string descTxt = !string.IsNullOrWhiteSpace(s.ModalContext)
							? s.ModalContext
							: (!string.IsNullOrWhiteSpace(card.HoverDesc) ? card.HoverDesc : s.ModalSub);
						ui.Label("eyn_desc", descTxt).Width(rightW - 22f).FontSize(14.5f).Color(CyberTokens.TextPrimary);
					}

					using (ui.Row("eyn_btns").Wrap().Gap(10f).Shrink(0f).Justify(EgoJustify.End))
					{
						const string noText = "否 · 不发动";
						const string yesText = "是 · 发动效果";
						if (s.ModalCancelIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "eyn_no", noText, MeasureSlashButtonWidth(ui, noText, 14f, 152f) + 34f, 40f, primary: false, fontSize: 14f, keyHint: "ESC"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "eyn_yes", yesText, MeasureSlashButtonWidth(ui, yesText, 14f, 174f) + 42f, 40f, primary: true, fontSize: 14f, keyHint: "Enter"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, card.ActionIndex);
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// MDPro3 PopupDuelYesOrNo / YGOPro2 RMSshow_yesOrNo: compact opaque Yes/No confirmation box.
	/// </summary>
	private static void RenderYesNoModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float mw = MathF.Min(560f, MathF.Max(320f, vpW - sa.Left - sa.Right - 48f));
		float mh = MathF.Min(236f, MathF.Max(200f, vpH - sa.Top - sa.Bottom - 28f));
		int yesIdx = s.ModalChoices.Count > 0 ? s.ModalChoices[0].ActionIndex : 0;

		// Master Duel Signature Yes/No Dialog with Tech Corner Brackets + Wide Chamfered Slash "否" / Glowing Lime "是"!
		using (ui.Column("yn_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.5f, DeckEditorTheme.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 36f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			using (ui.Row("yn_hdr").Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("yn_title", s.ModalTitle).Bold().FontSize(17.5f).Color(DeckEditorTheme.TextPrimary).Grow(1f);
				if (RenderPeekBoardButton(ui, "yn_peek"))
					s.ModalPeeking = true;
			}
			DeckEditorTheme.RenderCyanGlowDivider(ui, "yn_div", mw);

			using (ui.Column("yn_body").Grow(1f).Pad(14f, 22f).Gap(14f).Align(EgoAlign.Center))
			{
				float boxW = mw - 44f;
				float boxH = 82f;
				using (ui.Div("yn_msg_wrap").Size(boxW, boxH).Shrink(0f))
				{
					using (ui.Scroll("yn_scroll").Position(EgoPosition.Absolute).Inset(10f, 14f).Size(boxW - 28f, boxH - 20f))
					{
						ui.Label("yn_txt", string.IsNullOrWhiteSpace(s.ModalContext) ? s.ModalSub : s.ModalContext)
							.Width(boxW - 36f).Bold().FontSize(15.5f).Color(DeckEditorTheme.TextPrimary);
					}
					DeckEditorTheme.RenderTechCornerBrackets(ui, "yn_br", boxW, boxH);
				}

				float btnW = MathF.Min(210f, (boxW - 18f) * 0.5f);
				using (ui.Row("yn_btns").Gap(18f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (s.ModalCancelIdx != -999 && DeckEditorTheme.RenderChamferSlashButton(ui, "yn_no", "否", btnW, 42f, primary: false, fontSize: 15f, keyHint: "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "yn_yes", "是", btnW, 42f, primary: true, fontSize: 15f, keyHint: "Enter"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, yesIdx);
					}
				}
			}
		}
	}

	/// <summary>
	/// MDPro3 PopupDuelPosition / YGOPro2 RMSshow_position: visual upright Attack / 90° horizontal Defense / Set card tiles.
	/// </summary>
	private static void RenderPositionModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float mw = MathF.Min(MathF.Max(460f, s.ModalChoices.Count * 204f + 64f), MathF.Max(340f, vpW - sa.Left - sa.Right - 48f));
		float mh = MathF.Min(330f, MathF.Max(250f, vpH - sa.Top - sa.Bottom - 28f));

		using (ui.Column("pos_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.50f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 36f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			using (ui.Row("pos_hdr").Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("pos_title", s.ModalTitle).Bold().FontSize(18f).Color(CyberTokens.TextPrimary).Grow(1f);
				if (RenderPeekBoardButton(ui, "pos_peek"))
					s.ModalPeeking = true;
			}
			CyberPrimitives.CyanGlowDivider(ui, "pos_div", mw);

			using (ui.Row("pos_row").Grow(1f).Pad(16f).Gap(18f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				for (int i = 0; i < s.ModalChoices.Count; i++)
				{
					var item = s.ModalChoices[i];
					bool isDef = item.Badge.Contains("守备", StringComparison.Ordinal);
					bool isDown = item.Badge.Contains("里侧", StringComparison.Ordinal);
					EgoColor tint = isDown
						? EgoColor.FromHex("#B794FF")
						: (isDef ? ColorSelf : EgoColor.FromHex("#FF966E"));

					bool isSquareArt = item.TextureAspect >= 0.85f && item.TextureAspect <= 1.15f;
					float artW = isSquareArt ? 116f : (isDef ? 148f : 102f);
					float artH = isSquareArt ? 116f : (isDef ? 102f : 148f);
					float boxW = artW + 6f;
					float boxH = artH + 6f;

					using (ui.Key(item.ActionIndex))
					using (var tile = ui.Column("pos_tile").Width(186f).Height(232f).Pad(10f).Gap(12f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive()
						.Bg(GetCardFrameBg(item.CardType, isDown)).Border(2f, tint).Radius(10f))
					{
						bool imgClicked = false;
						using (ui.Div("pos_orient").Size(boxW, boxH).Pad(3f)
							.Bg(EgoColor.FromRgba(8, 12, 22, 235)).Border(1.5f, tint).Radius(5f))
						{
							if (item.TextureId != 0)
								imgClicked = ui.Image("pos_img", item.TextureId).Size(artW, artH).Interactive().Clicked();
						}

						using (ui.Row("pos_pill").Pad(5f, 10f).Justify(EgoJustify.Center)
							.Bg(EgoColor.FromRgba(12, 18, 32, 240)).Border(1.2f, tint).Radius(6f))
						{
							ui.Label("pos_lbl", $"[{i + 1}] {item.Badge}").Bold().FontSize(13.5f).Color(tint);
						}

						if (tile.ContainsPointer() && item.CardDetail.Count > 0 && vpW >= 960f)
						{
							s.InspectorOpen = true;
							cb.InspectCard(item.CardDetail);
						}
						if (tile.Clicked() || imgClicked)
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// Tactile 3-card Rock-Paper-Scissors chooser with explicit matchup hints &amp; previous-round tie recap banner!
	/// </summary>
	private static void RenderRpsModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		bool hasRecap = !string.IsNullOrWhiteSpace(s.ModalContext);
		float mw = MathF.Min(660f, MathF.Max(340f, vpW - 36f - sa.Left - sa.Right));
		float mh = MathF.Min(hasRecap ? 372f : 332f, MathF.Max(260f, vpH - 24f - sa.Top - sa.Bottom));

		using (ui.Column("rps_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.6f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("rps_m_hdr").Pad(11f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("rps_m_title", "✦ 猜拳决定先后攻选择权").Bold().FontSize(19.5f).Color(CyberTokens.TextPrimary).Grow(1f);
				ui.Label("rps_m_hk", "点击选择 / [1-3]").FontSize(13.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f));
			}
			CyberPrimitives.CyanGlowDivider(ui, "rps_m_div", mw);

			using (ui.Column("rps_m_body").Grow(1f).Pad(14f, 18f).Gap(10f).Align(EgoAlign.Center))
			{
				if (hasRecap)
				{
					using (ui.Row("rps_recap_bar").Width(mw - 40f).Pad(7f, 14f).Gap(6f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(68, 46, 12, 238)).Border(1.5f, BorderGold).Radius(8f))
					{
						CyberIcons.Render(ui, "rps_recap_ic", CyberIcon.Zap, 16f, ColorLime);
						ui.Label("rps_recap_txt", s.ModalContext).Bold().FontSize(14.5f).Color(ColorLime);
					}
				}

				ui.Label("rps_m_rule", "规则：剪刀克布 · 石头克剪刀 · 布克石头 · 同出平局重猜")
					.FontSize(14f).Color(ColorMuted);

				using (ui.Row("rps_cards").Grow(1f).Gap(16f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					for (int i = 0; i < s.ModalChoices.Count; i++)
					{
						var item = s.ModalChoices[i];
						string crest = i switch { 0 => "剪", 1 => "石", _ => "布" };
						string cnName = i switch { 0 => "剪刀", 1 => "石头", _ => "布" };
						string enName = i switch { 0 => "SCISSORS", 1 => "ROCK", _ => "PAPER" };
						string beats = i switch { 0 => "克制：布", 1 => "克制：剪刀", _ => "克制：石头" };
						EgoColor accent = i switch
						{
							0 => ColorSelf,
							1 => EgoColor.FromHex("#FFB74D"),
							_ => EgoColor.FromHex("#7CE8A8"),
						};
						EgoColor cardBg = i switch
						{
							0 => EgoColor.FromRgba(16, 42, 62, 244),
							1 => EgoColor.FromRgba(56, 36, 16, 244),
							_ => EgoColor.FromRgba(18, 52, 40, 244),
						};

						using (ui.Key(item.ActionIndex))
						using (var tile = ui.Column("rps_choice").Width(186f).Height(196f).Pad(12f).Gap(7f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive()
							.Bg(cardBg).Border(2.2f, accent).Radius(12f))
						{
							using (ui.Row("rc_disc").Size(76f, 76f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(8, 14, 24, 240)).Border(2.2f, accent).Radius(38f))
							{
								ui.Label("rc_cr", crest).Bold().FontSize(36f).Color(EgoColor.White);
							}

							ui.Label("rc_name", $"[{i + 1}] {cnName}").Bold().FontSize(18.5f).Color(EgoColor.White);
							ui.Label("rc_en", enName).Bold().FontSize(12.5f).Color(accent);
							ui.Label("rc_beats", beats).FontSize(13.5f).Color(EgoColor.FromHex("#DCE8FA"));

							if (tile.Clicked())
							{
								s.ModalOpen = false;
								cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
							}
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// Tactile 2-card First / Second Turn Order chooser with winning RPS recap!
	/// </summary>
	private static void RenderTurnOrderModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		bool hasRecap = !string.IsNullOrWhiteSpace(s.ModalContext);
		float mw = MathF.Min(560f, MathF.Max(340f, vpW - sa.Left - sa.Right - 48f));
		float mh = MathF.Min(hasRecap ? 314f : 272f, MathF.Max(230f, vpH - sa.Top - sa.Bottom - 24f));

		using (ui.Column("tp_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.6f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("tp_hdr").Pad(11f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("tp_title", "✦ 猜拳获胜 · 请选择先攻或后攻").Bold().FontSize(18.5f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f)).Grow(1f);
				ui.Label("tp_hk", "快捷键 [1 / 2]").FontSize(12.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f));
			}
			CyberPrimitives.CyanGlowDivider(ui, "tp_div", mw);

			using (ui.Column("tp_body").Grow(1f).Pad(14f, 18f).Gap(12f).Align(EgoAlign.Center))
			{
				if (hasRecap)
				{
					using (ui.Row("tp_recap").Width(mw - 40f).Pad(7f, 14f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(16, 54, 48, 236)).Border(1.4f, PrimaryBtnBorder).Radius(8f))
					{
						ui.Label("tp_recap_t", $"★ {s.ModalContext}").Bold().FontSize(13.5f).Color(ColorLime);
					}
				}

				using (ui.Row("tp_cards").Grow(1f).Gap(18f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					for (int i = 0; i < s.ModalChoices.Count; i++)
					{
						var item = s.ModalChoices[i];
						bool isFirst = i == 0;
						EgoColor accent = isFirst ? ColorSelf : EgoColor.FromHex("#FF8A65");
						EgoColor cardBg = isFirst ? EgoColor.FromRgba(14, 44, 68, 242) : EgoColor.FromRgba(62, 26, 22, 242);
						string crest = isFirst ? "先" : "后";
						string title = isFirst ? "[1] 先攻" : "[2] 后攻";
						string sub = isFirst ? "GO FIRST" : "GO SECOND";
						string rule = isFirst ? "率先展开与布阵 · 首回合不抽卡/不攻击" : "首回合即可抽卡并发动攻击";

						using (ui.Key(item.ActionIndex))
						using (var tile = ui.Column("tp_choice").Width(240f).Height(176f).Pad(14f).Gap(7f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive()
							.Bg(cardBg).Border(2f, accent).Radius(12f))
						{
							using (ui.Row("tp_disc").Size(60f, 60f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(EgoColor.FromRgba(8, 14, 24, 242)).Border(2f, accent).Radius(30f))
							{
								ui.Label("tp_cr", crest).Bold().FontSize(28f).Color(EgoColor.White);
							}
							ui.Label("tp_n", title).Bold().FontSize(18f).Color(EgoColor.White);
							ui.Label("tp_en", sub).Bold().FontSize(11f).Color(accent);
							ui.Label("tp_r", rule).Width(212f).FontSize(12f).Color(EgoColor.FromHex("#DCE8FA"));

							if (tile.Clicked())
							{
								s.ModalOpen = false;
								cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
							}
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// 校验当前 <c>select_sum</c> 已选卡片（含必选卡）是否已满足目标和（支持双数值 Val1 / Val2，按选区版本缓存避免每帧 DP 分配）。
	/// </summary>
	public static bool IsCurrentSumSelectionValid(DuelHudState s)
	{
		if (!s.ModalSumActive)
			return s.ModalSelected.Count >= s.ModalMinSel && s.ModalSelected.Count <= s.ModalMaxSel;
		EnsureSelectSumCache(s);
		return s.ModalSumCachedValid;
	}

	private static void EnsureSelectSumCache(DuelHudState s)
	{
		if (s.ModalSumComputedVersion == s.ModalSumCacheVersion)
			return;
		s.ModalSumComputedVersion = s.ModalSumCacheVersion;
		s.ModalSumCachedValues.Clear();
		s.ModalSumCachedJoinable.Clear();

		var computed = ComputeSelectedSumValues(s);
		s.ModalSumCachedValues.AddRange(computed);

		if (s.ModalSelected.Count < s.ModalMinSel || s.ModalSelected.Count > s.ModalMaxSel)
		{
			s.ModalSumCachedValid = false;
		}
		else
		{
			s.ModalSumCachedValid = s.ModalSumExact
				? s.ModalSumCachedValues.Contains(s.ModalSumTarget)
				: s.ModalSumCachedValues.Any(v => v >= s.ModalSumTarget);
		}

		for (int i = 0; i < s.ModalChoices.Count; i++)
		{
			int actIdx = s.ModalChoices[i].ActionIndex;
			if (CanCardJoinLegalSumCore(s, actIdx))
				s.ModalSumCachedJoinable.Add(actIdx);
		}
	}

	private static bool CanCardJoinLegalSum(DuelHudState s, int candidateActionIdx)
	{
		if (!s.ModalSumActive || s.ModalSelected.Contains(candidateActionIdx))
			return true;
		EnsureSelectSumCache(s);
		return s.ModalSumCachedJoinable.Contains(candidateActionIdx);
	}

	private static List<int> ComputeSelectedSumValues(DuelHudState s)
	{
		var sums = new HashSet<int> { 0 };
		foreach (var mc in s.ModalSumMustCards)
			CombineSumValue(ref sums, mc.Val1, mc.Val2);
		for (int i = 0; i < s.ModalChoices.Count; i++)
		{
			var c = s.ModalChoices[i];
			if (!s.ModalSelected.Contains(c.ActionIndex)) continue;
			CombineSumValue(ref sums, c.SumVal1, c.SumVal2);
		}
		var list = sums.ToList();
		list.Sort();
		return list;
	}

	private static void CombineSumValue(ref HashSet<int> sums, int v1, int v2)
	{
		var next = new HashSet<int>();
		foreach (int prev in sums)
		{
			next.Add(prev + v1);
			if (v2 > 0 && v2 != v1)
				next.Add(prev + v2);
		}
		sums = next;
	}

	/// <summary>
	/// 移植 YGOPro2 <c>Ocgcore.checkSum</c> 实时合法剪枝：判断将指定候选卡加入已选集合后，
	/// 能否在 <c>[ModalMinSel, ModalMaxSel]</c> 范围内继续凑出满足目标和的合法组合。
	/// </summary>
	private static bool CanCardJoinLegalSumCore(DuelHudState s, int candidateActionIdx)
	{
		if (!s.ModalSumActive || s.ModalSelected.Contains(candidateActionIdx))
			return true;
		if (s.ModalSelected.Count >= s.ModalMaxSel)
			return false;

		DuelHudState.ModalChoiceItem? cand = null;
		var remaining = new List<(int V1, int V2)>(s.ModalChoices.Count);
		var baseSums = new HashSet<int> { 0 };
		foreach (var mc in s.ModalSumMustCards)
			CombineSumValue(ref baseSums, mc.Val1, mc.Val2);

		foreach (var c in s.ModalChoices)
		{
			if (c.ActionIndex == candidateActionIdx)
				cand = c;
			else if (s.ModalSelected.Contains(c.ActionIndex))
				CombineSumValue(ref baseSums, c.SumVal1, c.SumVal2);
			else
				remaining.Add((c.SumVal1, c.SumVal2));
		}
		if (cand is null) return false;
		CombineSumValue(ref baseSums, cand.SumVal1, cand.SumVal2);

		int pickedAfter = s.ModalSelected.Count + 1;
		int minMore = Math.Max(0, s.ModalMinSel - pickedAfter);
		int maxMore = Math.Min(remaining.Count, s.ModalMaxSel - pickedAfter);

		if (minMore == 0)
		{
			bool okNow = s.ModalSumExact
				? baseSums.Contains(s.ModalSumTarget)
				: baseSums.Any(v => v >= s.ModalSumTarget);
			if (okNow) return true;
		}
		if (maxMore <= 0)
			return false;

		// 候选数过多时用快速上下界估算防止高开销
		if (remaining.Count > 18)
		{
			if (!s.ModalSumExact) return true;
			int minBase = baseSums.Min();
			if (minBase > s.ModalSumTarget) return false;
			int maxAdd = remaining.Sum(static r => Math.Max(r.V1, r.V2));
			return baseSums.Max() + maxAdd >= s.ModalSumTarget;
		}

		// 精确 DP: dp[k] = 额外选择 k 张后所有可达和（精确模式下剪掉 > targetSum 的分支）
		var dp = new HashSet<int>[maxMore + 1];
		dp[0] = baseSums;
		for (int k = 1; k <= maxMore; k++) dp[k] = [];

		foreach ((int v1, int v2) in remaining)
		{
			for (int k = maxMore - 1; k >= 0; k--)
			{
				if (dp[k].Count == 0) continue;
				foreach (int prev in dp[k])
				{
					int s1 = prev + v1;
					if (!s.ModalSumExact || s1 <= s.ModalSumTarget)
						dp[k + 1].Add(s1);
					if (v2 > 0 && v2 != v1)
					{
						int s2 = prev + v2;
						if (!s.ModalSumExact || s2 <= s.ModalSumTarget)
							dp[k + 1].Add(s2);
					}
				}
			}
		}

		for (int k = minMore; k <= maxMore; k++)
		{
			if (s.ModalSumExact ? dp[k].Contains(s.ModalSumTarget) : dp[k].Any(v => v >= s.ModalSumTarget))
				return true;
		}
		return false;
	}

	/// <summary>
	/// MDPro3 <c>PopupDuelSelectCard.prefab</c> + <c>PopupDuelSelectCardItem.prefab</c> + YGOPro2 Sum/Sort/Counter/Announce Search:
	/// Opaque high-contrast panel, centered card strip (no empty black void!), borderless crisp card titles,
	/// clear ATK/DEF/Level badges, hover-to-aim field reticle, and vivid Master Duel lime-cyan confirm buttons.
	/// </summary>
	private static void RenderCardStripModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		bool isUnselect = string.Equals(s.ModalPromptType, "select_unselect", StringComparison.Ordinal);
		bool isChain = string.Equals(s.ModalPromptType, "select_chain", StringComparison.Ordinal);
		int count = s.ModalChoices.Count;

		// Master Duel / YGOPro2: centered on ultrawide, cleanly beside Left Card Inspector on desktop, full width on mobile!
		float availW = ComputeModalMaxWidth(ui, s, 28f);
		float mw = count > 0 && count <= 6 && !s.ModalSearchActive
			? Math.Clamp(count * 176f + 156f, MathF.Min(580f, availW), MathF.Min(1080f, availW))
			: MathF.Min(1080f, availW);
		// Only render single non-wrapping row when all cards genuinely fit inside mw (prevents 6-card clipping on 1280x720 & 900x412!)
		bool useCenteredRow = !s.ModalSearchActive && count > 0 && count <= 6 && (count * 158f + Math.Max(0, count - 1) * 14f + 56f <= mw);

		float extraBarH = (s.ModalSumActive || s.ModalSearchActive || s.ModalCounterActive) ? 50f : 0f;
		float maxModalH = MathF.Max(260f, vpH - sa.Top - sa.Bottom - 28f);
		float mh = MathF.Min((useCenteredRow ? 426f : 498f) + extraBarH, maxModalH);
		float leftX = ComputeCenteredModalLeft(ui, s, mw, 28f);
		float topY = MathF.Max(sa.Top + 14f, sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.50f);

		int preSelectedCount = isUnselect ? s.ModalChoices.Count(static c => c.PreSelected) : 0;
		string progressTitle;
		if (s.ModalSortActive)
		{
			progressTitle = $"{(s.ModalSortIsChain ? "排列连锁发动顺序" : "排列卡片顺序")}  (已排 {s.ModalSelectedOrder.Count} / {count})";
		}
		else if (s.ModalSumActive)
		{
			string cmp = s.ModalSumExact ? "恰好等于" : "至少达到";
			progressTitle = $"{s.ModalTitle} · 目标 {cmp} {s.ModalSumTarget}";
		}
		else if (s.ModalCounterActive)
		{
			progressTitle = $"{s.ModalTitle} · 需取除 {s.ModalCounterRequired} 个指示物";
		}
		else if (s.ModalSearchActive)
		{
			progressTitle = $"宣言卡名（全卡库检索 · 命中 {count} 张）";
		}
		else if (s.ModalMulti)
		{
			progressTitle = $"{s.ModalTitle}  ({s.ModalSelected.Count} / {(s.ModalMinSel == s.ModalMaxSel ? $"{s.ModalMaxSel}" : $"{s.ModalMinSel}~{s.ModalMaxSel}")})";
		}
		else
		{
			progressTitle = isUnselect && preSelectedCount > 0 ? $"{s.ModalTitle}  (已选 {preSelectedCount} 张)" : s.ModalTitle;
		}

		// Accurate sub-instruction (never promise a finish button when select_unselect hasn't unlocked finish yet!)
		string subLine = s.ModalSub;
		if (isUnselect)
		{
			subLine = s.ModalFinishIdx != -999
				? $"已选 {preSelectedCount} 张：可继续点击增减素材，或点击右下角【完成选择】立即确认"
				: "请直接点击下方卡片选入素材 / 目标（悬停可在左侧查看完整效果）";
		}
		else if (s.ModalSortActive)
		{
			subLine = "按先后顺序依次点击卡片编号（#1 为最先/最顶，再点已编号卡可撤销）；也可点击下方【保持默认顺序】";
		}
		else if (s.ModalCounterActive)
		{
			subLine = $"点击起始卡片开始依次取除共 {s.ModalCounterRequired} 个指示物（各卡持有量已标在卡面下方）";
		}
		else if (s.ModalSearchActive)
		{
			subLine = "在上方搜索框输入卡名关键词或卡密 ID 实时过滤全卡库，双击或选中后按【Enter】直接宣言";
		}

		string hoveredZoneThisFrame = "";
		s.ModalSearchBoxRect = default;

		using (ui.Column("card_strip_modal")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 220)).CapturePointer())
		{
			// Crisp Master-Style Top Header Bar + Blue "查看场地" Tab (100% Theme-Adaptive!)
			using (ui.Row("cs_hdr").Pad(10f, 18f).Gap(10f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("cs_title", progressTitle).Bold().FontSize(17f).Color(CyberTokens.TextPrimary).Grow(1f).Ellipsis();
				if (RenderPeekBoardButton(ui, "cs_peek"))
					s.ModalPeeking = true;
			}
			CyberPrimitives.CyanGlowDivider(ui, "cs_div", mw);

			using (ui.Column("cs_inner").Grow(1f).Pad(10f, 16f).Gap(8f))
			{
				if (!string.IsNullOrWhiteSpace(subLine))
					ui.Label("cs_sub", subLine).Width(mw - 36f).FontSize(13.5f).Color(ColorSubBright).Shrink(0f);

				// P0: SelectSum live target/running sum + must-select chips banner (cached — zero per-frame DP allocs!)
				if (s.ModalSumActive)
				{
					EnsureSelectSumCache(s);
					var curSums = s.ModalSumCachedValues;
					bool sumOk = s.ModalSumCachedValid;
					string sumText = curSums.Count == 0 ? "0" : string.Join(" / ", curSums.Take(4));
					string mustText = s.ModalSumMustCards.Count > 0
						? "  |  必选：" + string.Join("、", s.ModalSumMustCards.Select(m => $"{m.Name}({m.Val1}{(m.Val2 > 0 ? $"/{m.Val2}" : "")})"))
						: "";
					EgoColor sumBg = sumOk
						? (CyberTokens.IsLight ? CyberTokens.LimeSelectedTint : EgoColor.FromRgba(16, 72, 68, 245))
						: BgWell;
					EgoColor sumFg = (sumOk ? ColorLime : CyberTokens.TextPrimary).EnsureReadableOn(sumBg, 4.5f);
					EgoColor stFg = (sumOk ? ColorLime : BorderGold).EnsureReadableOn(sumBg, 4.5f);
					using (ui.Row("sum_bar").Pad(7f, 12f).Gap(10f).Shrink(0f).Align(EgoAlign.Center)
						.Bg(sumBg)
						.Border(1.5f, sumOk ? PrimaryBtnBorder : BorderCyan).Radius(7f))
					{
						ui.Label("sum_cur", $"当前总和：{sumText}  /  目标：{(s.ModalSumExact ? "=" : "≥")} {s.ModalSumTarget}{mustText}")
							.Bold().FontSize(13.5f).Color(sumFg).Grow(1f);
						ui.Label("sum_st", sumOk ? "✓ 已达成" : $"已选 {s.ModalSelected.Count} 张")
							.Bold().FontSize(13f).Color(stFg).NoWrap();
					}
				}

				// P0: AnnounceCard live search slot (exact layout rect captured via GetLastRect for SyncNativeLineEdit!)
				if (s.ModalSearchActive)
				{
					float slotH = 38f;
					using (ui.Row("announce_search_row").Height(slotH).Gap(8f).Shrink(0f).Align(EgoAlign.Center))
					{
						using (var slot = ui.Div("search_slot_bg").Grow(1f).Height(slotH)
							.Bg(BgEffectWell).Border(1.5f, BorderCyan).Radius(7f))
						{
							EgoId slotId = ui.Arena.Get(slot.NodeIndex).Id;
							s.ModalSearchBoxRect = ui.GetLastRect(slotId);
						}
						if (CyberPrimitives.OvalPillButton(ui, "search_clear", "清空", 68f, slotH, fontSize: 13f))
						{
							s.ModalSearchQuery = "";
							cb.EmitHudAction("announce_search_clear");
						}
					}
				}

				using (ui.Scroll("cs_scroll").Grow(1f).Pad(4f))
				{
					if (count == 0 && s.ModalSearchActive)
					{
						ui.Label("search_empty", "未找到匹配且符合本次宣言条件的卡片，请尝试更换关键词或卡密 ID。")
							.FontSize(14f).Color(ColorMuted).Pad(24f);
					}
					else if (useCenteredRow)
					{
						using (ui.Row("cs_center_row").Gap(14f).Justify(EgoJustify.Center).Align(EgoAlign.Start))
						{
							for (int i = 0; i < count; i++)
								RenderChoiceCardTile(ui, s, i, isUnselect, 158f, in cb, ref hoveredZoneThisFrame);
						}
					}
					else
					{
						var cols = EgoGridTemplate.AutoFill(154f);
						using (ui.Grid("cs_grid", cols).Gap(10f))
						{
							for (int i = 0; i < count; i++)
								RenderChoiceCardTile(ui, s, i, isUnselect, 0f, in cb, ref hoveredZoneThisFrame);
						}
					}
				}

				// Master Duel / YGOPro2 convention: DO NOT duplicate full card description inside the modal
				// (full card details live in the Left Card Inspector beside this modal, and distinct effect tags live on each card tile!).

				// Always-clear Footer Bar with dynamically-sized Master-Style Chamfered Buttons (zero text wrap or slash overlap!)
				using (ui.Row("cs_footer").Wrap().Gap(10f).Shrink(0f).Justify(EgoJustify.End).Align(EgoAlign.Center))
				{
					if (s.ModalSortActive)
					{
						if (s.ModalSelectedOrder.Count > 0 && CyberPrimitives.OvalPillButton(ui, "sort_reset", "↺ 清空重排", 104f, 38f, fontSize: 13.5f))
						{
							s.ModalSelected.Clear();
							s.ModalSelectedOrder.Clear();
							s.InvalidateSelectSumCache();
						}
						if (s.ModalSortKeepDefaultIdx != -999 && CyberPrimitives.OvalPillButton(ui, "sort_default", "保持默认顺序", 124f, 38f, fontSize: 13.5f))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalSortKeepDefaultIdx);
						}
						bool sortReady = s.ModalSelectedOrder.Count == count && count > 0;
						string sortOkTxt = $"✓ 确认排列 ({s.ModalSelectedOrder.Count}/{count})";
						if (CyberPrimitives.ChamferSlashButton(ui, "sort_ok", sortOkTxt, MeasureSlashButtonWidth(ui, sortOkTxt, 14f, 168f) + 42f, 40f, primary: sortReady, fontSize: 14f, keyHint: "Enter", enabled: sortReady))
						{
							s.ModalOpen = false;
							cb.SubmitMulti(s.ModalPromptId, s.ModalSelectedOrder.ToArray());
						}
					}
					else if (s.ModalMulti)
					{
						bool ready = s.ModalSumActive
							? IsCurrentSumSelectionValid(s)
							: (s.ModalSelected.Count >= s.ModalMinSel && s.ModalSelected.Count <= s.ModalMaxSel);
						string confirmLbl = s.ModalSumActive
							? $"确认凑和 ({s.ModalSelected.Count} 张)"
							: $"选择 ({s.ModalSelected.Count}/{s.ModalMinSel})";
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_confirm_m", confirmLbl, MeasureSlashButtonWidth(ui, confirmLbl, 14f, 156f), 40f, primary: ready, fontSize: 14f, enabled: ready))
						{
							s.ModalOpen = false;
							cb.SubmitMulti(s.ModalPromptId, s.ModalSelectedOrder.ToArray());
						}
					}
					else if (!isUnselect && s.ModalSinglePickedIdx >= 0)
					{
						string confirmTxt = isChain
							? (count == 1 ? "发动连锁" : "发动选中效果")
							: (s.ModalSearchActive ? "宣言此卡名" : "选择");
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_confirm_s", confirmTxt, MeasureSlashButtonWidth(ui, confirmTxt, 14f, 152f) + 42f, 40f, primary: true, fontSize: 14f, keyHint: "Enter"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalSinglePickedIdx);
						}
					}
					else if (!isUnselect && !s.ModalMulti)
					{
						ui.Label("cs_pick_tip", isChain ? "单击选中预览，再次点击或按 Enter 发动连锁" : "单击选中预览，再次点击或按 Enter 确认")
							.Bold().FontSize(12.5f).Color(ColorSubBright).Grow(1f);
					}
					else if (isUnselect && s.ModalFinishIdx == -999)
					{
						ui.Label("cs_pick_tip", "点击上方卡片立即选入").Bold().FontSize(13f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgModalBot, 4.5f)).Grow(1f);
					}

					if (s.ModalFinishIdx != -999)
					{
						string finishTxt = s.ModalFinishLabel;
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_finish", finishTxt, MeasureSlashButtonWidth(ui, finishTxt, 14f, 144f) + 42f, 40f, primary: true, fontSize: 14f, keyHint: "Enter"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalFinishIdx);
						}
					}

					if (s.ModalCancelIdx != -999)
					{
						string cancelTxt = s.ModalCancelLabel;
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_cancel", cancelTxt, MeasureSlashButtonWidth(ui, cancelTxt, 14f, 136f) + 36f, 40f, primary: false, fontSize: 14f, keyHint: "ESC"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
						}
					}
				}
			}
		}

		if (!string.Equals(hoveredZoneThisFrame, s.ModalLastHoveredZone, StringComparison.Ordinal))
		{
			s.ModalLastHoveredZone = hoveredZoneThisFrame;
			cb.HoverPromptZone(hoveredZoneThisFrame);
		}
	}

	private static void RenderChoiceCardTile(
		EgoUi ui,
		DuelHudState s,
		int i,
		bool isUnselect,
		float fixedWidth,
		in DuelHudViews.Callbacks cb,
		ref string hoveredZoneThisFrame)
	{
		var item = s.ModalChoices[i];
		bool isMultiBehavior = s.ModalMulti || s.ModalSortActive;
		bool picked = isMultiBehavior
			? s.ModalSelected.Contains(item.ActionIndex)
			: (s.ModalSinglePickedIdx == item.ActionIndex || item.PreSelected);
		int orderNum = isMultiBehavior ? (s.ModalSelectedOrder.IndexOf(item.ActionIndex) + 1) : 0;
		bool sumBlocked = s.ModalSumActive && !picked && !CanCardJoinLegalSum(s, item.ActionIndex);

		EgoColor frameBg = sumBlocked ? EgoColor.FromRgba(16, 20, 30, 210) : GetCardFrameBg(item.CardType);
		EgoColor frameBorder = picked
			? DeckEditorTheme.LimeBright
			: (sumBlocked
				? EgoColor.FromHex("#3A475E")
				: (item.PreSelected ? DeckEditorTheme.Lime : GetCardFrameBorder(item.CardType)));

		using (ui.Key(item.ActionIndex))
		{
			var tileScope = ui.Column("choice_card").Pad(7f).Gap(5f).Align(EgoAlign.Center).Interactive()
				.Bg(picked ? DeckEditorTheme.LimeSelectedTint : frameBg)
				.Border(picked ? 2.8f : 1.6f, frameBorder).Radius(6f);
			if (picked)
				tileScope.Shadow(0f, 0f, 14f, DeckEditorTheme.LimeGlow);
			if (fixedWidth > 0f) tileScope.Width(fixedWidth).Shrink(0f);

			using (tileScope)
			{
				// MDPro3 PopupDuelSelectCardItem top location header pill (Blue=Self, Red=Opponent)
				if (!string.IsNullOrEmpty(item.Badge))
				{
					EgoColor pillBg = item.IsOpponent ? EgoColor.FromHex("#B5242E") : EgoColor.FromHex("#195E9E");
					using (ui.Row("loc_pill").Pad(3f, 8f).Justify(EgoJustify.Center).Bg(pillBg).Radius(5f))
						ui.Label("loc_t", item.Badge).Bold().FontSize(11.5f).Color(EgoColor.White);
				}

				if (s.ModalSortActive && orderNum > 0)
					ui.Label("ord_lbl", $"✦ 顺序 #{orderNum}").Bold().FontSize(12.5f).Color(ColorLime);
				else if (item.PreSelected)
					ui.Label("pre_lbl", "✓ 已选 · 点此取消").Bold().FontSize(11.5f).Color(ColorLime);
				else if (orderNum > 0)
					ui.Label("ord_lbl", $"✓ 已选 #{orderNum}").Bold().FontSize(12f).Color(ColorLime);
				else if (sumBlocked)
					ui.Label("blk_lbl", "不可凑和").Bold().FontSize(11.5f).Color(ColorMuted);

				if (item.TextureId != 0)
				{
					bool isSq = item.TextureAspect >= 0.85f;
					float aw = isSq ? 104f : 84f;
					float ah = isSq ? 104f : 120f;
					using (ui.Div("art_well").Size(aw + 4f, ah + 4f).Pad(2f)
						.Bg(EgoColor.FromRgba(6, 10, 18, 238)).Border(1.2f, frameBorder).Radius(5f))
					{
						ui.Image("art", item.TextureId).Size(aw, ah);
					}
				}

				// Clean borderless nameplate integrated directly into the card frame (ZERO dark button box!)
				string keyPrefix = (!isMultiBehavior && !s.ModalSearchActive && i < 6) ? $"[{i + 1}] " : "";
				float nameW = fixedWidth > 0f ? (fixedWidth - 18f) : 138f;
				EgoColor bandBg = EgoColor.FromRgba(6, 10, 18, 172);
				using (ui.Column("name_band").Width(nameW).Pad(3f, 4f).Gap(2f).Align(EgoAlign.Center)
					.Bg(bandBg).Radius(4f))
				{
					ui.Label("card_title", $"{keyPrefix}{item.Label}").Bold().Width(nameW - 6f).FontSize(13f)
						.Color(sumBlocked ? EgoColor.FromHex("#8FA4C0") : EgoColor.White);
					if (!string.IsNullOrEmpty(item.StatLine))
						ui.Label("stat", item.StatLine).Bold().Width(nameW - 6f).FontSize(12f)
							.Color(s.ModalSumActive || s.ModalCounterActive ? EgoColor.FromHex("#D6FF5A") : EgoColor.FromHex("#FFE89C"));
					if (!string.IsNullOrEmpty(item.ShortEffect))
						ui.Label("eff_tag", item.ShortEffect).Width(nameW - 6f).FontSize(11f).Color(EgoColor.FromHex("#7CE8FF"));
				}

				bool isHoveringCard = tileScope.ContainsPointer();
				if (isHoveringCard)
				{
					if (item.CardDetail.Count > 0 && ui.Input.ViewportSize.X >= 960f)
					{
						s.InspectorOpen = true;
						cb.InspectCard(item.CardDetail);
					}
					if (!string.IsNullOrEmpty(item.ZoneKey)) hoveredZoneThisFrame = item.ZoneKey;
				}

				bool isClickedCard = tileScope.Clicked();
				if (isClickedCard && !sumBlocked)
				{
					if (isUnselect)
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
					}
					else if (isMultiBehavior)
					{
						if (s.ModalSelected.Add(item.ActionIndex))
						{
							int limitMax = s.ModalSortActive ? s.ModalChoices.Count : s.ModalMaxSel;
							if (s.ModalSelected.Count > limitMax)
							{
								int oldest = s.ModalSelectedOrder[0];
								s.ModalSelectedOrder.RemoveAt(0);
								s.ModalSelected.Remove(oldest);
							}
							s.ModalSelectedOrder.Add(item.ActionIndex);
						}
						else
						{
							s.ModalSelected.Remove(item.ActionIndex);
							s.ModalSelectedOrder.Remove(item.ActionIndex);
						}
						s.InvalidateSelectSumCache();
					}
					else if (s.ModalSinglePickedIdx == item.ActionIndex)
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
					}
					else
					{
						s.ModalSinglePickedIdx = item.ActionIndex;
						if (item.CardDetail.Count > 0 && ui.Input.ViewportSize.X >= 960f)
						{
							s.InspectorOpen = true;
							cb.InspectCard(item.CardDetail);
						}
					}
				}
			}
		}
	}

	/// <summary>
	/// Master Duel 风格效果选择与选项列表弹窗：
	/// - 当为 <c>select_option</c>（1~6 项效果选择）时：采用编号斜切标签栏（1 | 2 | 3，选中态酸柠绿实心 + 酸柠绿下横线）+ 科技角标全效果文框 + 酸柠绿斜切 OK 按钮；
	/// - 其余选项（宣言属性/种族/数字/多选）采用赛博电竞单选胶囊列表 + 发光青线分隔。
	/// </summary>
	private static void RenderOptionListModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		bool isTabbedEffectPicker = string.Equals(s.ModalPromptType, "select_option", StringComparison.Ordinal)
			&& !s.ModalMulti
			&& s.ModalChoices.Count is >= 1 and <= 6;

		if (isTabbedEffectPicker)
		{
			RenderTabbedSelectOptionModal(ui, s, in cb);
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float mw = MathF.Min(560f, MathF.Max(320f, vpW - sa.Left - sa.Right - 44f));
		float mh = Math.Clamp(172f + s.ModalChoices.Count * 54f, MathF.Min(260f, vpH - sa.Top - sa.Bottom - 24f), MathF.Min(560f, vpH - sa.Top - sa.Bottom - 36f));

		using (ui.Column("opt_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("opt_hdr").Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("opt_title", s.ModalTitle).Bold().FontSize(18f).Color(CyberTokens.TextPrimary).Grow(1f);
				if (RenderPeekBoardButton(ui, "opt_peek"))
					s.ModalPeeking = true;
			}
			CyberPrimitives.CyanGlowDivider(ui, "opt_div", mw);

			using (ui.Column("opt_body").Grow(1f).Pad(12f, 18f).Gap(10f))
			{
				if (!string.IsNullOrWhiteSpace(s.ModalSub))
					ui.Label("opt_sub", s.ModalSub).FontSize(13.5f).Color(ColorSubBright).Shrink(0f);

				float itemW = mw - 44f;
				using (ui.Scroll("opt_scroll").Grow(1f).Gap(8f))
				{
					for (int i = 0; i < s.ModalChoices.Count; i++)
					{
						var item = s.ModalChoices[i];
						bool picked = s.ModalMulti && s.ModalSelected.Contains(item.ActionIndex);
						string prefix = (!s.ModalMulti && i < 6) ? $"[{i + 1}] " : "";
						using (ui.Key(item.ActionIndex))
						{
							if (CyberPrimitives.RadioPillRow(ui, "opt_r", $"{prefix}{item.Label}", itemW, selected: picked, height: 46f))
							{
								if (s.ModalMulti)
								{
									if (s.ModalSelected.Add(item.ActionIndex)) s.ModalSelectedOrder.Add(item.ActionIndex);
									else { s.ModalSelected.Remove(item.ActionIndex); s.ModalSelectedOrder.Remove(item.ActionIndex); }
								}
								else
								{
									s.ModalOpen = false;
									cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
								}
							}
						}
					}
				}

				using (ui.Row("opt_footer").Gap(12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (s.ModalCancelIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "opt_cancel", s.ModalCancelLabel, MeasureSlashButtonWidth(ui, s.ModalCancelLabel, 14f, 140f), 40f, primary: false, fontSize: 14f, keyHint: "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (s.ModalMulti)
					{
						bool ready = s.ModalSelected.Count >= s.ModalMinSel && s.ModalSelected.Count <= s.ModalMaxSel;
						string okLbl = $"确认 ({s.ModalSelected.Count}/{s.ModalMinSel})";
						if (CyberPrimitives.ChamferSlashButton(ui, "opt_ok", okLbl, MeasureSlashButtonWidth(ui, okLbl, 14f, 156f), 40f, primary: ready, fontSize: 14f, enabled: ready))
						{
							s.ModalOpen = false;
							cb.SubmitMulti(s.ModalPromptId, s.ModalSelectedOrder.ToArray());
						}
					}
				}
			}
		}
	}

	private static void RenderTabbedSelectOptionModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		int count = s.ModalChoices.Count;
		s.ModalOptionTabIdx = Math.Clamp(s.ModalOptionTabIdx, 0, count - 1);
		var activeItem = s.ModalChoices[s.ModalOptionTabIdx];

		float mw = MathF.Min(640f, MathF.Max(320f, vpW - sa.Left - sa.Right - 44f));
		float mh = MathF.Min(356f, MathF.Max(260f, vpH - sa.Top - sa.Bottom - 28f));

		using (ui.Column("opt_tab_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 40f, EgoColor.FromRgba(0, 0, 0, 230)).CapturePointer())
		{
			using (ui.Row("ott_hdr").Width(mw).Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("ott_title", string.IsNullOrWhiteSpace(s.ModalTitle) ? "请选择发动的效果" : s.ModalTitle)
					.Bold().FontSize(18f).Color(CyberTokens.TextPrimary).Grow(1f);
				if (RenderPeekBoardButton(ui, "ott_peek"))
					s.ModalPeeking = true;
			}
			CyberPrimitives.CyanGlowDivider(ui, "ott_div", mw);

			using (ui.Column("ott_body").Grow(1f).Pad(14f, 22f).Gap(12f).Align(EgoAlign.Center))
			{
				float innerW = mw - 44f;

				// Horizontal Numbered Chamfered Folder Tabs (1 | 2 | 3 ... active = solid acid-lime!)
				using (ui.Column("ott_tab_grp").Width(innerW).Shrink(0f).Gap(0f))
				{
					float tabGap = 6f;
					float tabW = MathF.Min(138f, (innerW - tabGap * Math.Max(0, count - 1)) / count);
					using (ui.Row("ott_tabs").Width(innerW).Height(38f).Gap(tabGap).Justify(EgoJustify.Center).Align(EgoAlign.End))
					{
						for (int i = 0; i < count; i++)
						{
							bool active = i == s.ModalOptionTabIdx;
							using (ui.Key(i))
							using (var tab = ui.Row("ott_t").Size(tabW, active ? 38f : 33f).Shrink(0f)
								.Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(active ? CyberTokens.LimeBright : CyberTokens.BgBlackBtn)
								.Border(active ? 1.8f : 1.2f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
								.Chamfer(10f, 10f, 0f, 0f).Interactive())
							{
								if (active)
								{
									tab.Grad(ui, CyberTokens.LimeDark, 90f);
									ref EgoNodeStyle st = ref ui.Arena.Get(tab.NodeIndex).Style;
									st.Shadow = new EgoShadow(0f, 0f, 12f, 0f, CyberTokens.LimeGlow);
								}
								else if (tab.Result().Hovered)
								{
									ref EgoNodeStyle st = ref ui.Arena.Get(tab.NodeIndex).Style;
									st.BorderColor = CyberTokens.Lime;
								}
								ui.Label("ott_tl", $"{i + 1}").Bold().FontSize(16.5f)
									.Color(active ? CyberTokens.LimeTextDark : CyberTokens.TextPrimary);
								if (tab.Clicked())
									s.ModalOptionTabIdx = i;
							}
						}
					}
					// Continuous acid-lime baseline under active tabs
					using (ui.Div("ott_line").Size(innerW, 2.5f).Shrink(0f)
						.Bg(CyberTokens.LimeBright).Shadow(0f, 0f, 8f, CyberTokens.LimeGlow))
					{ }
				}

				// Tech Corner-Bracketed Effect Description Well (100% Theme-Adaptive!)
				float boxH = MathF.Max(88f, mh - 208f);
				using (ui.Div("ott_desc_wrap").Size(innerW, boxH).Shrink(0f)
					.Bg(BgEffectWell))
				{
					using (ui.Scroll("ott_scroll").Position(EgoPosition.Absolute).Inset(12f, 16f).Size(innerW - 32f, boxH - 24f))
					{
						string effTxt = !string.IsNullOrWhiteSpace(activeItem.HoverDesc)
							&& activeItem.HoverDesc.Length > activeItem.Label.Length
							&& !activeItem.HoverDesc.Contains(activeItem.Label, StringComparison.Ordinal)
							? $"{activeItem.Label}\n\n{activeItem.HoverDesc}"
							: activeItem.Label;
						ui.Label("ott_txt", effTxt).Width(innerW - 40f).Bold().FontSize(15.2f).Color(CyberTokens.TextPrimary);
					}
					CyberPrimitives.TechCornerBrackets(ui, "ott_br", innerW, boxH);
				}

				// Bottom Centered Acid-Lime Chamfered OK (and optional Cancel)
				using (ui.Row("ott_btns").Gap(16f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (s.ModalCancelIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "ott_cancel", "取消", 168f, 42f, primary: false, fontSize: 14.5f, keyHint: "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (CyberPrimitives.ChamferSlashButton(ui, "ott_ok", "确认", 224f, 42f, primary: true, fontSize: 15.5f, keyHint: "Enter"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, activeItem.ActionIndex);
					}
				}
			}
		}
	}
}
