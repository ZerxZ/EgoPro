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
		bool inspectorBeside = s.InspectorOpen && vpW >= 960f;
		float minLeft = inspectorBeside ? (362f + sa.Left) : usableLeft;
		float maxLeft = MathF.Max(usableLeft, usableRight - mw);
		return Math.Clamp(MathF.Max(centered, minLeft), usableLeft, maxLeft);
	}

	private static float ComputeModalMaxWidth(EgoUi ui, DuelHudState s, float edgeMargin = 32f)
	{
		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		bool inspectorBeside = s.InspectorOpen && vpW >= 960f;
		float left = inspectorBeside ? (362f + sa.Left) : (sa.Left + edgeMargin);
		float right = vpW - sa.Right - edgeMargin;
		return MathF.Max(320f, right - left);
	}

	private static bool RenderPeekBoardButton(EgoUi ui, string id)
	{
		string label = ViewText.Get("ui.duel.duel_hud_prompts.peek_board_button");
		EgoVec2 tm = ui.MeasureText(label, 12.5f, bold: true);
		float h = MathF.Max(38f, MathF.Ceiling(tm.Y + 10f));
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
		ui.Label($"{id}_t", label).Bold().FontSize(12.5f).Color(col).NoWrap();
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
		// 每次询问都从新的交互范围开始，旧指针和滚动位置不能传给下一个询问。
		using var revision = ui.Key(s.ModalRevision);
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;

		if (s.ModalPeeking)
		{
			EgoEdges sa = ui.Input.SafeArea;
			using (ui.Row("peek_bar")
				.Position(EgoPosition.Fixed).Inset(vpH - 126f - sa.Bottom, sa.Left + (vpW - sa.Left - sa.Right - 260f) * 0.5f).Width(260f).Height(48f).ZIndex(95))
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_unpeek", ViewText.Get("ui.duel.duel_hud_prompts.decision_modal.btn_unpeek"), 260f, 46f, primary: true, fontSize: 14.5f, icon: CyberIcon.ChevronUp))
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
			.Shadow(0f, 16f, 38f, MainLobbyViews.Shade).CapturePointer())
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
			.Shadow(0f, 16f, 36f, MainLobbyViews.Shade).CapturePointer())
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
					if (s.ModalCancelIdx != -999 && DeckEditorTheme.RenderChamferSlashButton(ui, "yn_no", ViewText.Get("ui.duel.duel_hud_prompts.yes_no_modal.yn_no"), btnW, 42f, primary: false, fontSize: 15f, keyHint: "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (DeckEditorTheme.RenderChamferSlashButton(ui, "yn_yes", ViewText.Get("ui.duel.duel_hud_prompts.yes_no_modal.yn_yes"), btnW, 42f, primary: true, fontSize: 15f, keyHint: "Enter"))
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
			.Shadow(0f, 16f, 36f, MainLobbyViews.Shade).CapturePointer())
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
					bool isDef = item.Position.EndsWith("Defence", StringComparison.Ordinal);
					bool isDown = item.Position.StartsWith("FaceDown", StringComparison.Ordinal);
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
							.Bg(MainLobbyViews.Navy).Border(1.2f, tint).Radius(6f))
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
			.Shadow(0f, 16f, 38f, MainLobbyViews.Shade).CapturePointer())
		{
			using (ui.Row("rps_m_hdr").Pad(11f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("rps_m_title", ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.rps_m_title")).Bold().FontSize(19.5f).Color(CyberTokens.TextPrimary).Grow(1f);
				ui.Label("rps_m_hk", ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.rps_m_hk")).FontSize(13.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f));
			}
			CyberPrimitives.CyanGlowDivider(ui, "rps_m_div", mw);

			using (ui.Column("rps_m_body").Grow(1f).Pad(14f, 18f).Gap(10f).Align(EgoAlign.Center))
			{
				if (hasRecap)
				{
					using (ui.Row("rps_recap_bar").Width(mw - 40f).Pad(7f, 14f).Gap(6f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(CyberTokens.LimeSelectedTint).Border(1.5f, BorderGold).Radius(8f))
					{
						CyberIcons.Render(ui, "rps_recap_ic", CyberIcon.Zap, 16f, ColorLime);
						ui.Label("rps_recap_txt", s.ModalContext).Bold().FontSize(14.5f).Color(ColorLime);
					}
				}

				ui.Label("rps_m_rule", ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.rps_m_rule"))
					.FontSize(14f).Color(ColorMuted);

				using (ui.Row("rps_cards").Grow(1f).Gap(16f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					for (int i = 0; i < s.ModalChoices.Count; i++)
					{
						var item = s.ModalChoices[i];
						string crest = i switch { 0 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.crest"), 1 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.crest.2"), _ => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.crest.3") };
						string cnName = i switch { 0 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.cn_name"), 1 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.cn_name.2"), _ => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.crest.3") };
						string enName = i switch { 0 => "SCISSORS", 1 => "ROCK", _ => "PAPER" };
						string beats = i switch { 0 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.beats"), 1 => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.beats.2"), _ => ViewText.Get("ui.duel.duel_hud_prompts.rps_modal.beats.3") };
						EgoColor accent = i switch { 0 => CyberTokens.Accent, 1 => CyberTokens.Gold, _ => CyberTokens.Mint };
						EgoColor cardBg = CyberTokens.BgSettingCard;

						using (ui.Key(item.ActionIndex))
						using (var tile = ui.Column("rps_choice").Width(186f).Height(196f).Pad(12f).Gap(7f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive()
							.Bg(cardBg).Border(2.2f, accent).Radius(12f))
						{
							using (ui.Row("rc_disc").Size(76f, 76f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(accent).Border(2.2f, accent).Radius(38f))
							{
								ui.Label("rc_cr", crest).Bold().FontSize(36f).Color(EgoColor.White);
							}

							ui.Label("rc_name", $"[{i + 1}] {cnName}").Bold().FontSize(18.5f).Color(CyberTokens.TextPrimary);
							ui.Label("rc_en", enName).Bold().FontSize(12.5f).Color(accent);
							ui.Label("rc_beats", beats).FontSize(13.5f).Color(CyberTokens.TextMuted);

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
			.Shadow(0f, 16f, 38f, MainLobbyViews.Shade).CapturePointer())
		{
			using (ui.Row("tp_hdr").Pad(11f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("tp_title", ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.tp_title")).Bold().FontSize(18.5f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f)).Grow(1f);
				ui.Label("tp_hk", ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.tp_hk")).FontSize(12.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f));
			}
			CyberPrimitives.CyanGlowDivider(ui, "tp_div", mw);

			using (ui.Column("tp_body").Grow(1f).Pad(14f, 18f).Gap(12f).Align(EgoAlign.Center))
			{
				if (hasRecap)
				{
					using (ui.Row("tp_recap").Width(mw - 40f).Pad(7f, 14f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(CyberTokens.LimeSelectedTint).Border(1.4f, PrimaryBtnBorder).Radius(8f))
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
						EgoColor accent = isFirst ? CyberTokens.Accent : CyberTokens.Danger;
						EgoColor cardBg = CyberTokens.BgSettingCard;
						string crest = isFirst ? ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.crest") : ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.crest.2");
						string title = isFirst ? ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.title") : ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.title.2");
						string sub = isFirst ? "GO FIRST" : "GO SECOND";
						string rule = isFirst ? ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.rule") : ViewText.Get("ui.duel.duel_hud_prompts.turn_order_modal.rule.2");

						using (ui.Key(item.ActionIndex))
						using (var tile = ui.Column("tp_choice").Width(240f).Height(176f).Pad(14f).Gap(7f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center).Interactive()
							.Bg(cardBg).Border(2f, accent).Radius(12f))
						{
							using (ui.Row("tp_disc").Size(60f, 60f).Justify(EgoJustify.Center).Align(EgoAlign.Center)
								.Bg(accent).Border(2f, accent).Radius(30f))
							{
								ui.Label("tp_cr", crest).Bold().FontSize(28f).Color(EgoColor.White);
							}
							ui.Label("tp_n", title).Bold().FontSize(18f).Color(CyberTokens.TextPrimary);
							ui.Label("tp_en", sub).Bold().FontSize(11f).Color(accent);
							ui.Label("tp_r", rule).Width(212f).FontSize(12f).Color(CyberTokens.TextMuted);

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
			return s.MeetsSelectionBounds;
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

	internal static bool CanCardJoinLegalSum(DuelHudState s, int candidateActionIdx)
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

		// 依据实际字高调整候选宽度，大字号下预留完整序号与数值行。
		float availW = ComputeModalMaxWidth(ui, s, 28f);
		float cardW = Math.Clamp(ui.MeasureText("M", 13f, bold: true).Y * 8.5f, 182f, 256f);
		float singleRowW = count * cardW + Math.Max(0, count - 1) * 14f + 56f;
		float mw = count > 0 && count <= 6 && !s.ModalSearchActive
			? Math.Clamp(singleRowW + 36f, MathF.Min(620f, availW), MathF.Min(1080f, availW))
			: MathF.Min(1080f, availW);
		bool useCenteredRow = !s.ModalSearchActive && count > 0 && singleRowW <= mw;

		float extraBarH = (s.ModalSumActive || s.ModalSearchActive) ? 50f : 0f;
		float maxModalH = MathF.Max(260f, vpH - sa.Top - sa.Bottom - 28f);
		float lineHeight = ui.MeasureText(s.ModalTitle, 16f, bold: true).Y;
		float mh = MathF.Min((useCenteredRow ? 450f : 520f) + extraBarH + Math.Max(0f, lineHeight - 22f) * 6f, maxModalH);
		float leftX = ComputeCenteredModalLeft(ui, s, mw, 28f);
		float topY = MathF.Max(sa.Top + 14f, sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.50f);

		int preSelectedCount = isUnselect ? s.ModalChoices.Count(static c => c.PreSelected) : 0;
		string progressTitle;
		if (s.ModalSortActive)
		{
			progressTitle = s.ModalSortIsChain ? ViewText.Get("duel.hud.sort_chain") : ViewText.Get("duel.hud.sort_cards");
		}
		else if (s.ModalSumActive)
		{
			string cmp = s.ModalSumExact ? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.cmp") : ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.cmp.2");
			progressTitle = ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.2", ("modal_title", s.ModalTitle), ("cmp", cmp), ("modal_sum_target", s.ModalSumTarget));
		}
		else if (s.ModalCounterActive)
		{
			progressTitle = ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.3", ("modal_title", s.ModalTitle), ("modal_counter_required", s.ModalCounterRequired));
		}
		else if (s.ModalSearchActive)
		{
			progressTitle = ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.4", ("count", count));
		}
		else if (s.ModalMulti && s.ModalPromptType == "select_tribute")
		{
			progressTitle = ViewText.Format("duel.tribute.progress", ("value", s.SelectionValue),
				("min", s.ModalMinSel), ("count", s.ModalSelected.Count), ("max", s.ModalMaxSel));
		}
		else if (s.ModalMulti)
		{
			progressTitle = s.ModalTitle;
		}
		else
		{
			progressTitle = isUnselect && preSelectedCount > 0 ? ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.5", ("modal_title", s.ModalTitle), ("pre_selected_count", preSelectedCount)) : s.ModalTitle;
		}

		// Accurate sub-instruction (never promise a finish button when select_unselect hasn't unlocked finish yet!)
		string subLine = s.ModalSub;
		if (isUnselect)
		{
			subLine = s.ModalFinishIdx != -999
				? ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.6", ("pre_selected_count", preSelectedCount))
				: ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.7");
		}
		else if (s.ModalSortActive)
		{
			subLine = ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.8");
		}
		else if (s.ModalCounterActive)
		{
			subLine = s.ModalMulti ? ViewText.Get("duel.hud.counter_allocate") : ViewText.Get("duel.hud.counter_hint");
		}
		else if (s.ModalSearchActive)
		{
			subLine = ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.10");
		}

		string hoveredZoneThisFrame = "";
		s.ModalSearchBoxRect = default;

		using (ui.Column("card_strip_modal")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 38f, MainLobbyViews.Shade).CapturePointer())
		{
			// Crisp Master-Style Top Header Bar + Blue "查看场地" Tab (100% Theme-Adaptive!)
			using (ui.Row("cs_hdr").Pad(10f, 18f).Gap(10f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("cs_title", progressTitle).Bold().FontSize(17f).Color(CyberTokens.TextPrimary).Grow(1f).Ellipsis();
				if (s.ModalMulti && s.ModalPromptType != "select_tribute")
					RenderProgress(ui, s);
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
						? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.must_text") + string.Join("、", s.ModalSumMustCards.Select(m => $"{m.Name}({m.Val1}{(m.Val2 > 0 ? $"/{m.Val2}" : "")})"))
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
						ui.Label("sum_cur", ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.sum_cur", ("sum_text", sumText), ("value", $"{(s.ModalSumExact ? "=" : "≥")}"), ("modal_sum_target", s.ModalSumTarget), ("must_text", mustText)))
							.Bold().FontSize(13.5f).Color(sumFg).Grow(1f);
						ui.Label("sum_st", sumOk ? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.sum_st") : ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.sum_st.2", ("count", s.ModalSelected.Count)))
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
						if (CyberPrimitives.OvalPillButton(ui, "search_clear", ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.search_clear"), 68f, slotH, fontSize: 13f))
						{
							s.ModalSearchQuery = "";
							cb.EmitHudAction("announce_search_clear");
						}
					}
				}

				// 查询变化只重置卡片区。原生输入框保留焦点和输入法组合状态。
				using (ui.Key(s.ModalResultsRevision))
				using (ui.Scroll("cs_scroll").Grow(1f).Pad(4f))
				{
					if (count == 0 && s.ModalSearchActive)
					{
						ui.Label("search_empty", ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.search_empty"))
							.FontSize(14f).Color(ColorMuted).Pad(24f);
					}
					else if (useCenteredRow)
					{
						using (ui.Row("cs_center_row").Gap(14f).Justify(EgoJustify.Center).Align(EgoAlign.Start))
						{
							for (int i = 0; i < count; i++)
								DuelChoiceTile.Render(ui, s, i, isUnselect, cardW, in cb, ref hoveredZoneThisFrame);
						}
					}
					else
					{
						var cols = EgoGridTemplate.AutoFill(cardW);
						using (ui.Grid("cs_grid", cols).Gap(10f))
						{
							for (int i = 0; i < count; i++)
								DuelChoiceTile.Render(ui, s, i, isUnselect, cardW, in cb, ref hoveredZoneThisFrame);
						}
					}
				}

				// Master Duel / YGOPro2 convention: DO NOT duplicate full card description inside the modal
				// (full card details live in the Left Card Inspector beside this modal, and distinct effect tags live on each card tile!).

				// Always-clear Footer Bar with dynamically-sized Master-Style Chamfered Buttons (zero text wrap or slash overlap!)
				using (ui.Row("cs_footer").Wrap().Gap(10f).Shrink(0f).Justify(EgoJustify.End).Align(EgoAlign.Center))
				{
					if (s.ModalMulti) RenderUndo(ui, s);
					if (s.ModalSortActive)
					{
						if (CyberPrimitives.ChamferSlashButton(ui, "sort_reset", ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.sort_reset"), 104f, 40f, fontSize: 13.5f, enabled: s.ModalSelectedOrder.Count > 0))
							DuelModalSelection.Clear(s);
						if (s.ModalSortKeepDefaultIdx != -999 && CyberPrimitives.OvalPillButton(ui, "sort_default", ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.sort_default"), 124f, 38f, fontSize: 13.5f))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalSortKeepDefaultIdx);
						}
						bool sortReady = DuelModalSelection.CanConfirmMulti(s);
						string sortOkTxt = ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.sort_ok_txt", ("count", s.ModalSelectedOrder.Count), ("count2", count));
						if (CyberPrimitives.ChamferSlashButton(ui, "sort_ok", sortOkTxt, MeasureSlashButtonWidth(ui, sortOkTxt, 14f, 168f) + 42f, 40f, primary: sortReady, fontSize: 14f, keyHint: "Enter", enabled: sortReady))
						{
							s.ModalOpen = false;
							cb.SubmitMulti(s.ModalPromptId, s.ModalSelectedOrder.ToArray());
						}
					}
					else if (s.ModalMulti)
					{
						if (s.ModalCounterActive && CyberPrimitives.OvalPillButton(ui, "fill_counter", ViewText.Get("duel.hud.counter_fill"), 124f, 38f, fontSize: 13.5f))
							DuelModalSelection.FillCounters(s);
						bool ready = DuelModalSelection.CanConfirmMulti(s);
						string confirmLbl = s.ModalCounterActive
							? ViewText.Format("duel.hud.counter_confirm", ("count", s.ModalCounterRequired))
							: s.ModalSumActive
							? ViewText.Format("ui.duel.duel_hud_prompts.card_strip_modal.confirm_lbl", ("count", s.ModalSelected.Count))
							: ViewText.Get("duel.hud.confirm");
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_confirm_m", confirmLbl, MeasureSlashButtonWidth(ui, confirmLbl, 14f, 156f), 40f, primary: ready, fontSize: 14f, keyHint: "Enter", enabled: ready))
						{
							s.ModalOpen = false;
							cb.SubmitMulti(s.ModalPromptId, DuelModalSelection.Response(s));
						}
					}
					else if (!isUnselect && s.ModalSinglePickedIdx >= 0)
					{
						string confirmTxt = s.ModalCounterActive
							? ViewText.Format("duel.hud.counter_confirm", ("count", s.ModalCounterRequired))
							: isChain
							? (count == 1 ? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.confirm_txt") : ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.confirm_txt.2"))
							: (s.ModalSearchActive ? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.confirm_txt.3") : ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.confirm_txt.4"));
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_confirm_s", confirmTxt, MeasureSlashButtonWidth(ui, confirmTxt, 14f, 152f) + 42f, 40f, primary: true, fontSize: 14f, keyHint: "Enter"))
						{
							s.ModalOpen = false;
							cb.SubmitSingle(s.ModalPromptId, s.ModalSinglePickedIdx);
						}
					}
					else if (!isUnselect && !s.ModalMulti)
					{
						ui.Label("cs_pick_tip", isChain ? ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.cs_pick_tip") : ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.cs_pick_tip.2"))
							.Bold().FontSize(12.5f).Color(ColorSubBright).Grow(1f);
					}
					else if (isUnselect && s.ModalFinishIdx == -999)
					{
						ui.Label("cs_pick_tip", ViewText.Get("ui.duel.duel_hud_prompts.card_strip_modal.cs_pick_tip.3")).Bold().FontSize(13f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgModalBot, 4.5f)).Grow(1f);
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
						if (CyberPrimitives.ChamferSlashButton(ui, "cs_cancel", cancelTxt, MeasureSlashButtonWidth(ui, cancelTxt, 14f, 136f) + 36f, 40f, primary: false, fontSize: 14f, keyHint: s.ModalSelectedOrder.Count > 0 ? null : "ESC"))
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

	private static void RenderProgress(EgoUi ui, DuelHudState s)
	{
		bool ready = DuelModalSelection.CanConfirmMulti(s);
		var bg = ready ? CyberTokens.Accent : CyberTokens.BgBlackBtn;
		var fg = ready ? CyberTokens.TextOnAccent : CyberTokens.TextPrimary;
		using var progress = ui.Row("selection_progress").Shrink(0f).Gap(6f).Pad(6f, 10f)
			.Align(EgoAlign.Center).Bg(bg).Radius(6f);
		if (ready) CyberIcons.Render(ui, "check", CyberIcon.Check, 15f, fg);
		ui.Label("count", ViewText.Format("duel.hud.selection_progress",
			("count", s.ModalSelectedOrder.Count), ("max", s.ModalSortActive ? s.ModalChoices.Count : s.ModalMaxSel)))
			.Bold().FontSize(13.5f).Color(fg).NoWrap();
	}

	private static void RenderUndo(EgoUi ui, DuelHudState s)
	{
		if (CyberPrimitives.ChamferSlashButton(ui, "undo", ViewText.Get("duel.hud.undo"), 110f, 40f,
			fontSize: 13.5f, icon: CyberIcon.Undo2, keyHint: "ESC", enabled: s.ModalSelectedOrder.Count > 0))
			DuelModalSelection.Undo(s);
	}

	/// <summary>
	/// Master Duel 风格效果选择与选项列表弹窗：
	/// - 当为 <c>select_option</c>（1~6 项效果选择）时：采用编号斜切标签栏（1 | 2 | 3，选中态主题色实心 + 主题色下横线）+ 科技角标全效果文框 + 主题色斜切 OK 按钮；
	/// - 其余选项（宣言属性/种族/数字/多选）采用赛博电竞单选胶囊列表 + 发光青线分隔。
	/// </summary>
	private static void RenderOptionListModal(EgoUi ui, DuelHudState s, in DuelHudViews.Callbacks cb)
	{
		RenderModalScrim(ui);

		if (s.IsTabbedOption)
		{
			RenderTabbedSelectOptionModal(ui, s, in cb);
			return;
		}

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float mw = MathF.Min(640f, MathF.Max(320f, vpW - sa.Left - sa.Right - 44f));
		float maxHeight = MathF.Min(600f, vpH - sa.Top - sa.Bottom - 36f);
		float mh = Math.Clamp(200f + s.ModalChoices.Count * 54f, MathF.Min(260f, maxHeight), maxHeight);

		using (ui.Column("opt_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.48f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(95)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 16f, 38f, MainLobbyViews.Shade).CapturePointer())
		{
			using (ui.Row("opt_hdr").Pad(10f, 18f).Gap(8f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("opt_title", s.ModalTitle).Bold().FontSize(18f).Color(CyberTokens.TextPrimary).Grow(1f).Ellipsis();
				if (s.ModalMulti) RenderProgress(ui, s);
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
						string prefix = i < 6 ? $"[{i + 1}] " : "";
						bool blocked = !picked && DuelModalSelection.AtLimit(s);
						using (ui.Key(item.ActionIndex))
						{
							float h = MathF.Max(46f, ui.MeasureText(item.Label, 15.5f, bold: true).Y + 16f);
							if (blocked)
							{
								using var disabled = ui.Row("opt_r").Size(itemW, h).Shrink(0f).Pad(0f, 14f).Gap(10f)
									.Bg(CyberTokens.BgTabInactive).Radius(7f).Align(EgoAlign.Center).Disabled();
								CyberIcons.Render(ui, "lock", CyberIcon.Lock, 14f, ColorMuted);
								ui.Label("option", item.Label).FontSize(15f).Color(ColorMuted).Grow(1f).Ellipsis();
								continue;
							}
							if (CyberPrimitives.RadioPillRow(ui, "opt_r", $"{prefix}{item.Label}", itemW, selected: picked, height: h))
							{
								if (s.ModalMulti)
									DuelModalSelection.Toggle(s, item.ActionIndex);
								else
								{
									s.ModalOpen = false;
									cb.SubmitSingle(s.ModalPromptId, item.ActionIndex);
								}
							}
						}
					}
				}

				using (ui.Row("opt_footer").Wrap().Gap(12f).Shrink(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					if (s.ModalMulti) RenderUndo(ui, s);
					if (s.ModalCancelIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "opt_cancel", s.ModalCancelLabel, MeasureSlashButtonWidth(ui, s.ModalCancelLabel, 14f, 140f), 40f, primary: false, fontSize: 14f, keyHint: s.ModalSelectedOrder.Count > 0 ? null : "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (s.ModalFinishIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "opt_finish", s.ModalFinishLabel,
						156f, 40f, primary: true, fontSize: 14f, keyHint: "Enter"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalFinishIdx);
					}
					if (s.ModalMulti)
					{
						bool ready = DuelModalSelection.CanConfirmMulti(s);
						string okLbl = ViewText.Get("duel.hud.confirm");
						if (CyberPrimitives.ChamferSlashButton(ui, "opt_ok", okLbl, MeasureSlashButtonWidth(ui, okLbl, 14f, 156f), 40f, primary: ready, fontSize: 14f, keyHint: "Enter", enabled: ready))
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
				ui.Label("ott_title", string.IsNullOrWhiteSpace(s.ModalTitle) ? ViewText.Get("ui.duel.duel_hud_prompts.tabbed_select_option_modal.ott_title") : s.ModalTitle)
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
								.Bg(active ? CyberTokens.Accent : CyberTokens.BgBlackBtn)
								.Border(active ? 1.8f : 1.2f, active ? CyberTokens.LimeBright : CyberTokens.SilverBorder)
								.Chamfer(10f, 10f, 0f, 0f).InitialFocus(active).Interactive())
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
					using (ui.Key(activeItem.ActionIndex))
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
					if (s.ModalCancelIdx != -999 && CyberPrimitives.ChamferSlashButton(ui, "ott_cancel", ViewText.Get("ui.duel.duel_hud_prompts.tabbed_select_option_modal.ott_cancel"), 168f, 42f, primary: false, fontSize: 14.5f, keyHint: "ESC"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, s.ModalCancelIdx);
					}
					if (CyberPrimitives.ChamferSlashButton(ui, "ott_ok", ViewText.Get("ui.duel.duel_hud_prompts.tabbed_select_option_modal.ott_ok"), 224f, 42f, primary: true, fontSize: 15.5f, keyHint: "Enter"))
					{
						s.ModalOpen = false;
						cb.SubmitSingle(s.ModalPromptId, activeItem.ActionIndex);
					}
				}
			}
		}
	}
}
