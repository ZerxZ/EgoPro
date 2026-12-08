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
	private static EgoColor BgGlass => CyberTokens.PanelGlass;
	private static EgoColor BgCard => CyberTokens.BgSubmenuRow;
	private static EgoColor BtnSurface => CyberTokens.BgTabInactive;
	private static EgoColor BtnBorder => CyberTokens.SilverBorder;
	private static EgoColor PrimaryBtnBg => CyberTokens.LimeSelectedTint;
	private static EgoColor PrimaryBtnBorder => CyberTokens.LimeBright;
	private static EgoColor ColorLime => CyberTokens.LimeBright;
	private static EgoColor BorderCyan => CyberTokens.CyanRule;
	private static EgoColor BorderGold => CyberTokens.Gold;
	private static EgoColor ColorSelf => CyberTokens.CyanBright;
	private static EgoColor ColorOpp => CyberTokens.Danger;
	private static EgoColor ColorHeal => CyberTokens.Mint;
	private static EgoColor ColorMuted => CyberTokens.TextMuted;

	public readonly record struct Callbacks(
		Action<string> EmitHudAction,
		Action<int, int> SubmitSingle,
		Action<int, IReadOnlyCollection<int>> SubmitMulti,
		Action<string, string, bool> StartDuel,
		Action<Godot.Collections.Dictionary> InspectCard,
		Action<string> HoverPromptZone,
		Func<int, CyberDeckBoxCard.CardVisual>? ResolveDeckCoverArt = null,
		Func<EgoPro.Backend.DeckCosmeticsCatalog?>? GetDeckCosmetics = null,
		Func<int, YGOProSharp.Core.Cards.NamedCard?>? LookupCard = null,
		Func<long, IReadOnlyList<string>>? ResolveSetcodes = null,
		Func<int, int, int>? ResolveGenesysPoints = null,
		Action<CyberProceduralCardRenderer.CardRenderSpec, bool>? SaveCardImage = null,
		Func<int, EgoPro.Backend.CardFoilRarity>? ResolveCardRarity = null,
		Action<int, EgoPro.Backend.CardFoilRarity>? ToggleCardRarity = null);

	public static void RenderAll(EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, in Callbacks cb)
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
		RenderSpiritCalloutBanner(ui, s);
		DuelHudFlowOverlays.RenderRevealToast(ui, s, in cb);
		RenderOpponentWaitingPill(ui, s);
		RenderBoardPromptBar(ui, s, in cb);

		bool elevateInspectorForModal = s.ModalOpen && !s.ModalPeeking && !s.SettingsOpen && !s.DuelResultOpen && !s.CardDetailLightboxOpen;
		if (!s.SettingsOpen)
		{
			if (!elevateInspectorForModal && s.InspectorSlide01 > 0.02f) RenderInspectorDrawer(ui, s, in cb);
			if (s.PileSlide01 > 0.02f) RenderCardListDrawer(ui, s, in cb);
			if (!s.DuelResultOpen && s.LogSlide01 > 0.02f) RenderLogDrawer(ui, s, in cb);
		}
		if (s.ContextVisible) RenderContextMenu(ui, s, in cb);
		if (s.PhaseModalOpen) RenderPhaseModal(ui, s, in cb);
		if (s.ModalOpen) DuelHudPrompts.RenderDecisionModal(ui, s, in cb);
		// Master Duel / YGOPro2: keep Left Card Detail Inspector crisp & scrollable above modal scrim (ZIndex 94 > scrim 92)
		if (elevateInspectorForModal && s.InspectorSlide01 > 0.02f) RenderInspectorDrawer(ui, s, in cb, zIndexOverride: 94);
		if (s.SettingsOpen) DuelSettingsModal.Render(ui, host, s, in cb);
		if (s.AndroidPermissionModalOpen) RenderAndroidPermissionModal(ui, s, in cb);
		if (s.CardDetailLightboxOpen) RenderCardDetailLightbox(ui, host, s, in cb);
		if (s.DuelResultOpen) DuelHudFlowOverlays.RenderDuelResultOverlay(ui, s, in cb);
		if (s.DuelResultOpen && s.LogSlide01 > 0.02f) RenderLogDrawer(ui, s, in cb, zIndexOverride: 99);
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
	/// Non-blocking Era ↔ Duel live Card Spirit &amp; Specific-Material Combo Callout Toast (ZIndex 42, zero pointer capture).
	/// </summary>
	private static void RenderSpiritCalloutBanner(EgoUi ui, DuelHudState s)
	{
		if (s.SpiritCalloutTimer <= 0f || string.IsNullOrEmpty(s.SpiritCalloutText) || s.DuelResultOpen)
			return;

		float dur = MathF.Max(0.5f, s.SpiritCalloutDuration);
		float elapsed = dur - s.SpiritCalloutTimer;
		float fadeIn = Math.Clamp(elapsed / 0.22f, 0f, 1f);
		float fadeOut = Math.Clamp(s.SpiritCalloutTimer / 0.35f, 0f, 1f);
		float alpha = MathF.Min(fadeIn, fadeOut);
		if (alpha <= 0.02f)
			return;

		EgoColor accent = EgoColor.FromHex(s.SpiritCalloutAccentHex, BorderCyan);
		if (s.SpiritCalloutIsCombo)
			accent = BorderGold;

		float vpW = ui.Input.ViewportSize.X;
		float w = Math.Clamp(vpW * 0.34f, 320f, 468f);
		float h = s.SpiritCalloutIsCombo ? 84f : 74f;
		float slideOffset = (1f - fadeIn) * 26f;
		float x = MathF.Max(14f, s.SafeLeft + 14f) - slideOffset;
		float y = MathF.Max(108f, s.SafeTop + 108f);

		EgoColor bgTop = s.SpiritCalloutIsCombo
			? EgoColor.FromRgba(26, 22, 12, (byte)(232 * alpha))
			: EgoColor.FromRgba(9, 17, 36, (byte)(226 * alpha));
		EgoColor bgBot = s.SpiritCalloutIsCombo
			? EgoColor.FromRgba(16, 18, 36, (byte)(238 * alpha))
			: EgoColor.FromRgba(14, 24, 48, (byte)(234 * alpha));

		var r = new EgoRect(x, y, w, h);
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = r,
			FillColor = bgTop,
			GradientEndColor = bgBot,
			GradientAngleDeg = 135f,
			BorderColor = accent.WithAlpha(0.88f * alpha),
			BorderWidth = s.SpiritCalloutIsCombo ? 1.8f : 1.2f,
			Radius = EgoCornerRadii.All(12f),
			ZIndex = 42,
		});

		// Crisp vertical accent rule
		ui.DrawBuffer.AddRect(new EgoDrawCmd
		{
			Kind = EgoDrawCmdKind.SdfRect,
			Rect = new EgoRect(r.X + 8f, r.Y + 10f, 3.5f, r.Height - 20f),
			FillColor = accent.WithAlpha(alpha),
			Radius = EgoCornerRadii.All(2f),
			ZIndex = 43,
		});

		// Badge + Speaker Row
		var badgeSlice = ui.TextArena.Alloc(s.SpiritCalloutBadge);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 18f, r.Y + 8f, r.Width * 0.54f, 16f),
			badgeSlice, 10.6f, accent.WithAlpha(alpha), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 43);

		var spkSlice = ui.TextArena.Alloc(s.SpiritCalloutSpeaker);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + r.Width * 0.52f, r.Y + 8f, r.Width * 0.44f, 16f),
			spkSlice, 11.2f, CyberTokens.TextPrimary.WithAlpha(alpha), bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 43);

		// Spoken Kojo Line (wraps cleanly to 2 lines)
		var lineSlice = ui.TextArena.Alloc(s.SpiritCalloutText);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 18f, r.Y + 28f, r.Width - 28f, r.Height - 34f),
			lineSlice, 12.2f, CyberTokens.TextPrimary.WithAlpha(alpha), bold: false, textOverflow: EgoTextOverflow.Wrap, maxLines: 2, zIndex: 43);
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

		// Top-Left iconic Master-style circular glowing gear button + sleek compact utility cluster
		using (ui.Row("tl_tools")
			.Position(EgoPosition.Fixed).Inset(12f + s.SafeTop, 14f + s.SafeLeft).Height(46f).Gap(8f)
			.Align(EgoAlign.Center).ZIndex(42))
		{
			if (CyberPrimitives.CircleIconOrb(ui, "btn_set", CyberIcon.Settings, 44f, activeLime: s.SettingsOpen, iconSize: 21f))
				s.SettingsOpen = !s.SettingsOpen;

			if (CyberPrimitives.CircleIconOrb(ui, "btn_home", CyberIcon.Home, 40f, activeLime: false, iconSize: 19f))
				cb.EmitHudAction("open_main_lobby");

			if (CyberPrimitives.OvalPillButton(ui, "btn_deck_ed", "卡组", 82f, 36f, borderOverride: CyberTokens.Gold, fontSize: 13.5f, icon: CyberIcon.Layers))
				cb.EmitHudAction("open_deck_editor");

			if (CyberPrimitives.OvalPillButton(ui, "btn_view", s.Is2DView ? "2D" : "3D", 54f, 36f, activeLime: s.Is2DView, borderOverride: CyberTokens.CyanRule, fontSize: 13.5f))
				cb.EmitHudAction("toggle_view_2d");

			if (CyberPrimitives.OvalPillButton(ui, "btn_insp", s.InspectorOpen ? "关详情" : "详情", 68f, 36f, activeLime: s.InspectorOpen, fontSize: 13.5f))
				s.InspectorOpen = !s.InspectorOpen;

			if (s.IsSolitaireHandTest)
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_sol_ret", "返回卡组编辑", 156f, 36f, primary: true, fontSize: 13.5f, icon: CyberIcon.ArrowLeft))
					cb.EmitHudAction("return_to_deck_editor");
				if (CyberPrimitives.OvalPillButton(ui, "btn_sol_re", "重洗试手", 98f, 36f, borderOverride: BorderGold, fontSize: 13.5f, icon: CyberIcon.RefreshCw))
					cb.EmitHudAction("restart_solitaire");
			}
			else if (s.IsMatchDuel)
			{
				using (ui.Row("tl_match_badge").Height(32f).Pad(0f, 12f).Gap(6f).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1.4f, BorderGold).Chamfer(8f, 8f, 8f, 8f))
				{
					CyberIcons.Render(ui, "tl_match_ic", CyberIcon.Swords, 14f, BorderGold);
					ui.Label("tl_match_txt", "MATCH Bo3").Bold().FontSize(12.5f).Color(BorderGold);
				}
			}
			else if (s.IsTagDuel)
			{
				using (ui.Row("tl_tag_badge").Height(32f).Pad(0f, 12f).Gap(6f).Align(EgoAlign.Center)
					.Bg(DeckEditorTheme.BgBlackBtn).Border(1.4f, DeckEditorTheme.Lime).Chamfer(8f, 8f, 8f, 8f))
				{
					CyberIcons.Render(ui, "tl_tag_ic", CyberIcon.Users, 14f, DeckEditorTheme.LimeBright);
					ui.Label("tl_tag_txt", "2v2 TAG").Bold().FontSize(12.5f).Color(DeckEditorTheme.LimeBright);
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

		// Master Duel Signature Obsidian-Black Chamfered LP Plate + Glowing Top Accent Stripe + Octagonal/Hex Avatar!
		float bgAlpha = Lerp(0.94f, 0.86f, d);
		EgoColor plateBg = isFront
			? EgoColor.FromFloats(0.025f + swapFlash01 * 0.06f, 0.035f + swapFlash01 * 0.07f, 0.06f + swapFlash01 * 0.06f, bgAlpha)
			: EgoColor.FromFloats(0.04f, 0.055f, 0.09f, bgAlpha);
		EgoColor stripeAccent = isSelfSide ? DeckEditorTheme.CyanBright : EgoColor.FromHex("#EB3448");
		if (s.IsTagDuel && accentColor != BorderCyan && accentColor != ColorOpp)
			stripeAccent = accentColor;
		EgoColor plateBorder = isFront
			? (swapFlash01 > 0.08f
				? LerpColor(stripeAccent, DeckEditorTheme.LimeBright, swapFlash01)
				: (isTurnHighlighted ? LerpColor(stripeAccent, DeckEditorTheme.LimeBright, 0.25f) : DeckEditorTheme.SilverBorderDim))
			: EgoColor.FromFloats(stripeAccent.Rf * 0.55f, stripeAccent.Gf * 0.55f, stripeAccent.Bf * 0.55f, 0.78f);
		float borderW = isFront ? (1.5f + swapFlash01 * 1.2f) : 1.1f;

		float avSize = MathF.Round(Lerp(54f, 32f, d));
		EgoAlign rowAlign = isFront ? EgoAlign.Center : (isSelfSide ? EgoAlign.Start : EgoAlign.End);
		float padV = isFront ? 7f : 5f;

		var plate = ui.Row(plateId)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(plateW).Height(plateH).Pad(padV, 12f).Gap(10f)
			.Align(rowAlign).ZIndex(zIndex)
			.Bg(plateBg).Grad(ui, EgoColor.FromFloats(0.05f, 0.07f, 0.12f, bgAlpha), 0f)
			.Border(borderW, plateBorder)
			.Chamfer(isSelfSide ? 0f : 16f, isSelfSide ? 16f : 0f, isSelfSide ? 14f : 0f, isSelfSide ? 0f : 14f)
			.Shadow(0f, isFront ? 8f : 3f, isFront ? 22f : 10f)
			.CapturePointer();

		using (plate)
		{
			// Signature Top Glowing Red (Opponent) / Electric-Cyan (Self) Accent Bar!
			if (isFront)
			{
				using (ui.Div($"{plateId}_top_stripe")
					.Position(EgoPosition.Absolute).Inset(0f, isSelfSide ? 12f : 18f)
					.Size(MathF.Max(60f, plateW - 30f), 3f)
					.Bg(stripeAccent)
					.Shadow(0f, 0f, 8f, EgoColor.FromRgba(stripeAccent.R, stripeAccent.G, stripeAccent.B, 145)))
				{ }
			}

			if (isSelfSide)
			{
				RenderInlineAvatarFrame(ui, plateId, avatarTexId, avSize, stripeAccent, isFront && isTurnHighlighted, s);
			}

			using (ui.Column($"{plateId}_info").Grow(1f).Gap(isFront ? 2f : 0f))
			{
				using (ui.Row($"{plateId}_hdr").Gap(6f).Align(EgoAlign.Center))
				{
					if (!isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, stripeAccent);

					EgoColor nameCol = isFront ? EgoColor.White : EgoColor.FromHex("#A8BCD6");
					ui.Label($"{plateId}_name", duelistName).Bold().FontSize(isFront ? 14.5f : 12.5f).Color(nameCol).Grow(1f);

					if (isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, stripeAccent);

					if (isFront && lpDeltaTimer > 0f)
						ui.Label($"{plateId}_delta", lpDeltaText).Bold().FontSize(14f).Color(lpDeltaHeal ? ColorHeal : EgoColor.FromHex("#FF5E6C"));
				}

				if (isFront)
				{
					using (ui.Row($"{plateId}_lp_row").Gap(8f).Align(EgoAlign.Center))
					{
						ui.Label($"{plateId}_lp_tag", "LP").Bold().FontSize(15f).Color(DeckEditorTheme.TextMuted);
						ui.Label($"{plateId}_lp_num", $"{(int)MathF.Round(lpDisplay)}").Bold().FontSize(28f).Color(EgoColor.White).Grow(1f);
						ui.ProgressBar($"{plateId}_lp_bar", Math.Clamp(lpDisplay / maxLp, 0f, 1f)).Width(68f).Height(5f).Fill(stripeAccent);
					}
				}
			}

			if (!isSelfSide)
			{
				RenderInlineAvatarFrame(ui, plateId, avatarTexId, avSize, stripeAccent, isFront && isTurnHighlighted, s);
			}
		}
	}

	private static void RenderInlineAvatarFrame(
		EgoUi ui, string id, ulong texId, float size, EgoColor borderCol, bool glowing, DuelHudState s)
	{
		float ch = MathF.Round(size * 0.24f);
		using (var box = ui.Div($"av_box_{id}").Size(size + 6f, size + 6f).Pad(3f).Shrink(0f).Interactive()
			.Bg(DeckEditorTheme.BgBlackBtn)
			.Border(glowing ? 2.4f : 1.6f, glowing ? DeckEditorTheme.LimeBright : borderCol)
			.Chamfer(ch, ch, ch, ch)
			.Overflow(EgoOverflow.Hidden))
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

		// 2. Right-Flank Circular Gold-Bezel Sapphire Phase Coin Medallion (matches Master Duel golden "Turn 2 / Main 1" coin!)
		const float orbSz = 108f;
		float orbCenterX = vpW < 1380f
			? MathF.Min(vpW - 68f - s.SafeRight, vpW * 0.875f)
			: MathF.Min(vpW - 356f, vpW * 0.778f);
		bool canSwitchPhase = s.IsSelfTurn && s.PhaseTransitions.Count > 0 && !s.ModalOpen;
		bool isBattle = MatchesPhaseChip(s.Phase, "Battle");
		bool isDmgStep = s.Phase is "Damage" or "DamageCal";
		float pulse = canSwitchPhase ? (0.78f + 0.22f * MathF.Abs(MathF.Sin(s.WaitingPulseClock * 2.4f))) : 1f;

		EgoColor orbTop = !s.IsSelfTurn
			? EgoColor.FromRgba(122, 24, 38, 246)
			: (isDmgStep ? EgoColor.FromRgba(168, 48, 20, 248) : (isBattle ? EgoColor.FromRgba(150, 96, 18, 246) : EgoColor.FromRgba(34, 114, 184, 248)));
		EgoColor orbBot = !s.IsSelfTurn
			? EgoColor.FromRgba(52, 10, 18, 248)
			: (isBattle ? EgoColor.FromRgba(62, 34, 8, 248) : EgoColor.FromRgba(10, 38, 78, 248));
		EgoColor orbRim = !s.IsSelfTurn
			? EgoColor.FromHex("#EE5464")
			: EgoColor.FromFloats(0.95f, 0.80f, 0.30f, pulse);

		string phaseShort = s.Phase switch
		{
			"Draw" => "Draw",
			"Standby" => "Standby",
			"Main1" => "Main 1",
			"Main2" => "Main 2",
			"End" => "End",
			"BattleStep" => "战步",
			"Damage" => "DMG",
			"DamageCal" => "伤计",
			_ when isBattle => "Battle",
			_ => s.Phase,
		};

		// Optional Master-Style Circular Cyan "CANCEL" Orb right next to the Phase Coin during board selection!
		if (s.BoardPromptVisible && s.BoardPromptCancelIdx != -999)
		{
			const float canSz = 74f;
			using (var cancelOrb = ui.Column("flank_cancel_orb")
				.Position(EgoPosition.Fixed).Inset(midY - canSz * 0.5f, orbCenterX - orbSz * 0.5f - canSz - 16f)
				.Size(canSz, canSz).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(44).Interactive()
				.Bg(EgoColor.FromRgba(8, 20, 40, 242)).Grad(ui, EgoColor.FromRgba(4, 10, 24, 246), 90f)
				.Border(2.5f, DeckEditorTheme.CyanBright).Radius(canSz * 0.5f)
				.Shadow(0f, 0f, 16f, DeckEditorTheme.CyanGlow).CapturePointer())
			{
				ui.Label("fco_t", "CANCEL").Bold().FontSize(13f).Color(DeckEditorTheme.CyanBright);
				if (cancelOrb.Clicked())
					cb.SubmitSingle(s.BoardPromptId, s.BoardPromptCancelIdx);
			}
		}

		using (var orbScope = ui.Column("flank_phase_orb")
			.Position(EgoPosition.Fixed).Inset(midY - orbSz * 0.5f, orbCenterX - orbSz * 0.5f)
			.Size(orbSz, orbSz).Pad(6f).Gap(1f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(42).Interactive()
			.Bg(orbTop).Grad(ui, orbBot, 135f)
			.Border(canSwitchPhase ? 4.5f : 3.5f, orbRim).Radius(orbSz * 0.5f)
			.Shadow(0f, 0f, 20f, EgoColor.FromRgba(orbRim.R, orbRim.G, orbRim.B, 110)).CapturePointer())
		{
			ui.Label("orb_turn", $"Turn {s.TurnCount}").Bold().FontSize(13.5f)
				.Color(s.IsSelfTurn ? EgoColor.FromHex("#E6F6FF") : EgoColor.FromHex("#FFD6D6"));
			using (ui.Row("orb_ph_row").Gap(4f).Align(EgoAlign.Center).Justify(EgoJustify.Center))
			{
				if (isDmgStep)
					CyberIcons.Render(ui, "orb_ph_ic", s.Phase == "DamageCal" ? CyberIcon.Flame : CyberIcon.Swords, 16f, DeckEditorTheme.LimeBright);
				else if (s.Phase == "BattleStep")
					CyberIcons.Render(ui, "orb_ph_ic", CyberIcon.Swords, 16f, DeckEditorTheme.LimeBright);
				ui.Label("orb_phase", phaseShort).Bold().FontSize(20f)
					.Color(isBattle ? DeckEditorTheme.LimeBright : EgoColor.White);
			}
			if (isDmgStep)
				ui.Label("orb_dmg", s.Phase == "DamageCal" ? "DMG CALC" : "DMG STEP").Bold().FontSize(10.5f).Color(EgoColor.FromHex("#FFD6A5"));
			else if (canSwitchPhase)
				ui.Label("orb_tip", "切换阶段").Bold().FontSize(11f).Color(DeckEditorTheme.Gold);

			if (orbScope.Clicked() && canSwitchPhase)
				s.PhaseModalOpen = !s.PhaseModalOpen;
		}

		// 1-Click inline quick phase pills neatly stacked ABOVE the Phase Orb (never overlaps Banished/Graveyard circles below!)
		if (canSwitchPhase)
		{
			(string Key, string Label, EgoColor Border, CyberIcon Icon)[] quickPhases =
			[
				("Battle", "战阶", CyberTokens.Gold, CyberIcon.Swords),
				("Main2", "主阶2", CyberTokens.CyanBright, CyberIcon.Play),
				("End", "结束", CyberTokens.CrimsonStripe, CyberIcon.SkipForward),
			];
			int visibleQuick = 0;
			foreach (var qp in quickPhases)
				if (s.PhaseTransitions.ContainsKey(qp.Key)) visibleQuick++;

			if (visibleQuick > 0)
			{
				const float stripW = 104f;
				const float btnH = 29f;
				const float gapY = 5f;
				float stripH = visibleQuick * btnH + Math.Max(0, visibleQuick - 1) * gapY;
				float stripX = orbCenterX - stripW * 0.5f;
				float stripY = MathF.Max(68f + s.SafeTop, midY - orbSz * 0.5f - stripH - 10f);
				using (ui.Column("flank_phase_quick")
					.Position(EgoPosition.Fixed).Inset(stripY, stripX).Width(stripW).Pad(0f).Gap(gapY).ZIndex(43))
				{
					foreach (var (pk, plbl, pbd, pico) in quickPhases)
					{
						if (!s.PhaseTransitions.TryGetValue(pk, out int actIdx))
							continue;
						if (CyberPrimitives.OvalPillButton(ui, $"qph_{pk}", plbl, stripW, btnH, borderOverride: pbd, fontSize: 12.5f, icon: pico))
						{
							s.PhaseModalOpen = false;
							cb.SubmitSingle(s.PhasePromptId, actIdx);
						}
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

		// Bottom-Right iconic Master Duel circular glowing blue icon cluster (ℹ Info / ((!)) Chain / ≡ Log) + compact speed/auto/pause pills!
		float actRowW = MathF.Min(560f, vpW * 0.48f);
		using (ui.Row("bottom_actions")
			.Position(EgoPosition.Fixed).Inset(vpH - 66f - s.SafeBottom, vpW - actRowW - 14f - s.SafeRight).Width(actRowW).Height(56f).Gap(8f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center).ZIndex(42))
		{
			if (DeckEditorTheme.RenderOvalPillButton(ui, "btn_spd", s.IsFast ? "2x" : "1x", 50f, 34f, activeLime: s.IsFast, fontSize: 13f))
				cb.EmitHudAction("toggle_speed");

			if (DeckEditorTheme.RenderOvalPillButton(ui, "btn_auto", "托管", 58f, 34f, fontSize: 13f))
				cb.EmitHudAction("auto_step");

			if (s.HasExternalEraScript && DeckEditorTheme.RenderOvalPillButton(ui, "btn_talk", "伙伴", 58f, 34f, borderOverride: DeckEditorTheme.Violet, fontSize: 13f))
				cb.EmitHudAction("gal_talk");

			if (DeckEditorTheme.RenderOvalPillButton(ui, "btn_pause", s.IsPaused ? "继续" : "暂停", 58f, 34f, activeLime: s.IsPaused, fontSize: 13f))
				cb.EmitHudAction("toggle_pause");

			// Circle 1: Field Overview / Inspector (SVG Info)
			if (CyberPrimitives.CircleIconOrb(ui, "btn_info_orb", CyberIcon.Info, 48f, activeLime: s.InspectorOpen && s.InspectorOverviewMode, iconSize: 22f))
			{
				s.InspectorOpen = true;
				s.InspectorOverviewMode = !s.InspectorOverviewMode;
			}

			// Circle 2: Chain Timing Toggle (AUTO / ON / OFF)
			bool hasHoldOverride = !string.IsNullOrEmpty(s.ChainHoldOverride);
			EgoColor chainBorder = hasHoldOverride
				? CyberTokens.CrimsonStripe
				: s.ChainMode.ToLowerInvariant() switch
				{
					"on" => CyberTokens.LimeBright,
					"off" => CyberTokens.SilverBorderDim,
					_ => CyberTokens.CyanBright,
				};
			string chainShort = hasHoldOverride ? s.ChainHoldOverride : s.ChainMode.ToUpperInvariant();
			if (CyberPrimitives.CircleIconOrb(ui, "btn_chain", chainShort, 48f, activeLime: !hasHoldOverride && string.Equals(s.ChainMode, "on", StringComparison.OrdinalIgnoreCase), accentOverride: chainBorder, glyphSize: 12.2f))
				cb.EmitHudAction("cycle_chain");

			// Circle 3: Duel Log Drawer (SVG ScrollText)
			if (CyberPrimitives.CircleIconOrb(ui, "btn_log", CyberIcon.ScrollText, 48f, activeLime: s.LogOpen, iconSize: 21f))
			{
				s.LogOpen = !s.LogOpen;
				if (s.LogOpen) s.PileModalOpen = false;
			}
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
		float barW = MathF.Min(760f, vpW - 420f);
		if (barW < 400f) barW = MathF.Min(640f, vpW - 100f);

		// Master Duel Sleek Dark Steel Chamfered Instruction Banner (matches "选择怪兽成为超量素材。")
		using (ui.Row("board_prompt")
			.Position(EgoPosition.Fixed).Inset(14f + s.SafeTop, (vpW - barW) * 0.5f).Width(barW).Height(52f).Pad(6f, 20f).Gap(10f)
			.Align(EgoAlign.Center).ZIndex(45)
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.4f, DeckEditorTheme.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 8f, 24f, EgoColor.FromRgba(0, 0, 0, 195)).CapturePointer())
		{
			ui.Label("bp_txt", s.BoardPromptText).Bold().FontSize(15f).Color(EgoColor.White).Grow(1f);
			if (s.BoardPromptCanSwitchList && DeckEditorTheme.RenderOvalPillButton(ui, "bp_list", "列表视图", 92f, 34f, fontSize: 13f))
				cb.EmitHudAction("switch_select_to_modal");
			if (s.BoardPromptShowConfirm)
			{
				if (DeckEditorTheme.RenderChamferSlashButton(ui, "bp_ok", s.BoardPromptConfirmLabel, 128f, 36f, primary: s.BoardPromptConfirmEnabled, fontSize: 13.5f) && s.BoardPromptConfirmEnabled)
					cb.EmitHudAction("board_confirm");
			}
			if (s.BoardPromptCancelIdx != -999 && DeckEditorTheme.RenderOvalPillButton(ui, "bp_cancel", "取消", 74f, 34f, borderOverride: DeckEditorTheme.CyanBright, fontSize: 13f))
				cb.SubmitSingle(s.BoardPromptId, s.BoardPromptCancelIdx);
		}
	}

	private static void RenderContextMenu(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		// Master Duel Iconic Floating Circular Glowing Action Orbs above the selected card (crisp 1-line labels, never wraps!)
		int count = s.ContextActions.Count;
		if (count <= 0) return;

		const float orbSz = 64f;
		const float colW = 92f;
		const float gap = 12f;
		float rowW = MathF.Max(130f, count * colW + Math.Max(0, count - 1) * gap + 20f);
		float rowH = orbSz + 42f;
		float x = Math.Clamp(s.ContextAnchor.X - rowW * 0.5f, 12f + s.SafeLeft, MathF.Max(12f, ui.Input.ViewportSize.X - rowW - 12f - s.SafeRight));
		float y = Math.Clamp(s.ContextAnchor.Y - rowH - 18f, 58f + s.SafeTop, MathF.Max(58f, ui.Input.ViewportSize.Y - rowH - 22f - s.SafeBottom));

		using (ui.Row("ctx_menu")
			.Position(EgoPosition.Fixed).Inset(y, x).Size(rowW, rowH).Pad(6f, 10f).Gap(gap)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(80).CapturePointer())
		{
			for (int i = 0; i < count; i++)
			{
				var act = s.ContextActions[i];
				bool isPrimaryOrb = act.Kind is "activate" or "attack" or "summon" or "spsummon" or "flipsummon" or "pendulum_summon";
				bool isDangerOrb = act.Kind == "attack";
				EgoColor ringCol = isDangerOrb
					? CyberTokens.CrimsonStripe
					: (isPrimaryOrb ? CyberTokens.LimeBright : CyberTokens.CyanBright);
				EgoColor coreTop = isDangerOrb
					? EgoColor.FromRgba(158, 28, 38, 244)
					: (isPrimaryOrb ? EgoColor.FromRgba(98, 146, 18, 244) : EgoColor.FromRgba(16, 68, 114, 244));
				EgoColor coreBot = isDangerOrb
					? EgoColor.FromRgba(64, 10, 18, 248)
					: (isPrimaryOrb ? EgoColor.FromRgba(30, 52, 8, 248) : EgoColor.FromRgba(6, 26, 52, 248));
				CyberIcon orbIcon = act.Kind switch
				{
					"activate" => CyberIcon.Zap,
					"attack" => CyberIcon.Swords,
					"summon" => CyberIcon.ArrowUp,
					"spsummon" or "flipsummon" or "pendulum_summon" => CyberIcon.Sparkles,
					"set" or "set_monster" or "set_spell" or "mset" or "sset" => CyberIcon.ArrowDownToLine,
					"repos" or "to_attack" or "to_defense" or "reposition" => CyberIcon.RotateCw,
					_ => CyberIcon.Gem,
				};

				using (ui.Key(act.ActionIndex))
				using (var orbCol = ui.Column("ctx_orb_col").Width(colW).Shrink(0f).Gap(6f)
					.Align(EgoAlign.Center).Interactive())
				{
					bool hov = orbCol.Result().Hovered;
					using (ui.Row("ctx_orb").Size(orbSz, orbSz).Shrink(0f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(coreTop).Grad(ui, coreBot, 135f)
						.Border(hov ? 3.5f : 2.6f, hov ? EgoColor.White : ringCol)
						.Radius(orbSz * 0.5f)
						.Shadow(0f, 0f, hov ? 22f : 14f, EgoColor.FromRgba(ringCol.R, ringCol.G, ringCol.B, 165)))
					{
						CyberIcons.Render(ui, "ctx_g", orbIcon, 28f, EgoColor.White);
					}

					using (ui.Row("ctx_lbl_bg").Width(colW).Height(24f).Pad(0f, 6f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(5, 8, 16, 224))
						.Border(1.1f, EgoColor.FromRgba(ringCol.R, ringCol.G, ringCol.B, hov ? (byte)230 : (byte)155))
						.Radius(12f))
					{
						ui.Label("ctx_l", act.Verb).Bold().FontSize(12.2f).Color(hov ? ringCol : EgoColor.White);
					}

					if (orbCol.Clicked())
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
		// Exact Master Duel 6-Circle Horizontal Phase Wheel (Draw — Standby — Main1 — Battle — Main2 — End)
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float mw = MathF.Min(780f, vpW - 28f - s.SafeLeft - s.SafeRight);
		const float mh = 258f;

		using (ui.Div("phase_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(89)
			.Bg(EgoColor.FromRgba(2, 5, 12, 140)).CapturePointer())
		{ }

		using (ui.Column("phase_modal")
			.Position(EgoPosition.Fixed).Inset((vpH - mh) * 0.50f, (vpW - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(90)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("pm_hdr_row").Width(mw).Height(46f).Pad(0f, 20f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(EgoColor.FromRgba(5, 10, 18, 240)))
			{
				ui.Label("pm_hdr", $"TURN {s.TurnCount} · 阶段切换").Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary);
				ui.Label("pm_sub", "点击高亮阶段圆环立即进入").FontSize(12.5f).Color(CyberTokens.CyanBright);
			}
			CyberPrimitives.CyanGlowDivider(ui, "pm_div", mw);

			using (ui.Column("pm_body").Grow(1f).Pad(16f, 18f).Gap(18f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				float circleSz = mw < 640f ? 70f : 86f;
				float connW = mw < 640f ? 14f : 26f;

				using (ui.Row("pm_wheel").Shrink(0f).Gap(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					(string Key, CyberIcon Icon, string En, string Cn)[] wheelPhases =
					[
						("Draw", CyberIcon.SquareStack, "DP", "抽卡"),
						("Standby", CyberIcon.Hourglass, "SP", "准备"),
						("Main1", CyberIcon.Layers, "M1", "主阶1"),
						("Battle", CyberIcon.Swords, "BP", "战斗"),
						("Main2", CyberIcon.Layers, "M2", "主阶2"),
						("End", CyberIcon.SkipForward, "EP", "结束"),
					];

					for (int i = 0; i < wheelPhases.Length; i++)
					{
						var (phaseKey, phaseIcon, enLbl, cnLbl) = wheelPhases[i];
						bool isCurrent = MatchesPhaseChip(s.Phase, phaseKey);
						bool canSwitch = s.PhaseTransitions.TryGetValue(phaseKey, out int actIdx);

						if (i > 0)
						{
							EgoColor railCol = (isCurrent || canSwitch)
								? EgoColor.FromRgba(184, 238, 24, 145)
								: EgoColor.FromRgba(68, 86, 114, 115);
							using (ui.Div($"pm_conn_{i}").Size(connW, 2.5f).Shrink(0f).Bg(railCol)) { }
						}

						EgoColor bgTop = isCurrent
							? EgoColor.FromRgba(30, 108, 174, 248)
							: (canSwitch ? EgoColor.FromRgba(44, 70, 14, 244) : EgoColor.FromRgba(10, 15, 25, 200));
						EgoColor bgBot = isCurrent
							? EgoColor.FromRgba(10, 38, 76, 250)
							: (canSwitch ? EgoColor.FromRgba(16, 28, 6, 248) : EgoColor.FromRgba(6, 10, 18, 210));
						EgoColor rimCol = isCurrent
							? CyberTokens.Gold
							: (canSwitch ? CyberTokens.LimeBright : EgoColor.FromRgba(64, 78, 102, 130));

						using (ui.Key(phaseKey))
						using (var node = ui.Column("pm_node").Size(circleSz, circleSz).Shrink(0f).Gap(1f)
							.Justify(EgoJustify.Center).Align(EgoAlign.Center)
							.Bg(bgTop).Grad(ui, bgBot, 135f)
							.Border(isCurrent ? 3.2f : (canSwitch ? 2.6f : 1.2f), rimCol)
							.Radius(circleSz * 0.5f)
							.Interactive())
						{
							bool hov = canSwitch && node.Result().Hovered;
							if (hov)
							{
								ref EgoNodeStyle st = ref ui.Arena.Get(node.NodeIndex).Style;
								st.BorderWidth = 3.6f;
								st.BorderColor = EgoColor.White;
								st.Shadow = new EgoShadow(0f, 0f, 20f, 0f, CyberTokens.LimeGlow);
							}
							else if (isCurrent || canSwitch)
							{
								ref EgoNodeStyle st = ref ui.Arena.Get(node.NodeIndex).Style;
								st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, isCurrent ? EgoColor.FromRgba(244, 204, 96, 120) : EgoColor.FromRgba(184, 238, 24, 110));
							}

							EgoColor txtCol = isCurrent
								? EgoColor.White
								: (canSwitch ? (hov ? EgoColor.White : CyberTokens.LimeBright) : CyberTokens.TextDim);

							CyberIcons.Render(ui, "pm_ico", phaseIcon, 16f, isCurrent ? CyberTokens.Gold : txtCol);
							ui.Label("pm_en", enLbl).Bold().FontSize(15.5f).Color(txtCol);
							ui.Label("pm_cn", cnLbl).Bold().FontSize(11f).Color(isCurrent ? CyberTokens.Gold : (canSwitch ? CyberTokens.TextPrimary : CyberTokens.TextDim));

							if (node.Clicked() && canSwitch)
							{
								s.PhaseModalOpen = false;
								cb.SubmitSingle(s.PhasePromptId, actIdx);
							}
						}
					}
				}

				if (CyberPrimitives.ChamferSlashButton(ui, "pm_cancel", "取消", 210f, 40f, primary: false, fontSize: 14.5f, keyHint: "ESC"))
					s.PhaseModalOpen = false;
			}
		}
	}

	/// <summary>
	/// Android 专属「所有文件访问权限」显式申请弹窗（统一赛博电竞弹窗组件风格）。
	/// </summary>
	private static void RenderAndroidPermissionModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float usableW = MathF.Max(320f, vpW - 40f - s.SafeLeft - s.SafeRight);
		float mw = MathF.Min(760f, usableW);
		float textW = mw - 84f;

		using (ui.Column("android_perm_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(96)
			.Bg(EgoColor.FromRgba(2, 5, 12, 206)).CapturePointer())
		{
			using (ui.Column("android_perm_card")
				.Width(mw).Pad(0f).Gap(0f)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
				.Border(1.6f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
				.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)))
			{
				using (ui.Row("ap_hdr").Width(mw).Pad(12f, 20f).Gap(10f).Align(EgoAlign.Center)
					.Bg(EgoColor.FromRgba(5, 10, 18, 240)))
				{
					ui.Label("ap_title", "✦ 申请文件访问权限").Bold().FontSize(19f).Color(CyberTokens.LimeBright).Grow(1f);
					using (ui.Row("ap_badge").Pad(4f, 10f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1.2f, CyberTokens.CyanRule).Radius(12f))
					{
						ui.Label("ap_badge_txt", "Android 所有文件访问").Bold().FontSize(12f).Color(CyberTokens.CyanBright);
					}
				}
				CyberPrimitives.CyanGlowDivider(ui, "ap_div", mw);

				using (ui.Column("ap_content").Pad(16f, 20f).Gap(14f))
				{
					using (ui.Column("ap_body").Pad(14f, 16f).Gap(8f)
						.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(4f))
					{
						ui.Label("ap_l1", "检测到系统尚未向 EgoPro 授予「所有文件访问权限」，当前无法读取手机中的 YGOMobile / YGOPro / MDPro3 资源：")
							.Bold().Width(textW).FontSize(14.8f).Color(CyberTokens.TextPrimary);
						ui.Label("ap_l2", "• /storage/emulated/0/YGOMobile（cards.cdb 卡库 · pics.zip 高清卡图 · 卡组 · 音效）")
							.Width(textW).FontSize(13.8f).Color(CyberTokens.CyanBright);
						ui.Label("ap_l3", "点击下方【立即授予文件权限】将打开 Android「所有文件访问」开关页；开启 EgoPro 开关后按返回键，游戏会自动加载全部卡库与卡图。")
							.Width(textW).FontSize(13.5f).Color(CyberTokens.TextPrimary);
						ui.Label("ap_l4", "手动路径：设置 → 应用 → EgoPro → 权限 → 所有文件访问（部分机型在「特殊应用权限」中）")
							.Bold().Width(textW).FontSize(13f).Color(CyberTokens.Gold);

						if (!string.IsNullOrWhiteSpace(s.AndroidPermissionStatusNote))
						{
							ui.Label("ap_note", s.AndroidPermissionStatusNote)
								.Bold().Width(textW).FontSize(13.5f).Color(CyberTokens.Gold);
						}
					}

					using (ui.Row("ap_btns").Wrap().Gap(10f).Justify(EgoJustify.End).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.OvalPillButton(ui, "ap_later", "暂不授权（先用内置）", 174f, 40f, fontSize: 13.5f))
						{
							s.AndroidPermissionModalOpen = false;
							cb.EmitHudAction("dismiss_android_permission_modal");
						}
						if (CyberPrimitives.OvalPillButton(ui, "ap_recheck", "我已开启，立即扫描", 168f, 40f, borderOverride: CyberTokens.CyanBright, fontSize: 13.8f))
						{
							cb.EmitHudAction("recheck_android_storage_permission");
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "ap_grant", "✦ 立即授予文件权限", 204f, 42f, primary: true, fontSize: 14.8f))
						{
							cb.EmitHudAction("request_android_storage_permission");
						}
					}
				}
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

	private static void RenderInspectorDrawer(EgoUi ui, DuelHudState s, in Callbacks cb, int zIndexOverride = 60)
	{
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.InspectorSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		const float drawerW = 342f;
		float leftX = -(drawerW + 14f) + (10f - -(drawerW + 14f)) * ease;
		float inspReserveBottom = (s.IsTagDuel ? 204f : 158f) + s.SafeTop + s.SafeBottom;
		float drawerH = MathF.Max(260f, vpH - inspReserveBottom);

		using (ui.Column("inspector_drawer")
			.Position(EgoPosition.Fixed).Inset(62f + s.SafeTop, leftX + s.SafeLeft).Width(drawerW).Height(drawerH).Pad(0f).Gap(0f).ZIndex(zIndexOverride)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(6f, 6f, 6f, 6f)
			.Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			if (s.InspectorOverviewMode)
			{
				using (ui.Row("insp_ov_hdr").Width(drawerW).Height(40f).Pad(4f, 10f).Gap(6f).Shrink(0f).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 0f).Border(1f, CyberTokens.CyanRule))
				{
					ui.Label("insp_ov_t", "✦ 6区公开监控墙").Bold().FontSize(15f).Color(CyberTokens.LimeBright).Grow(1f);
					if (CyberPrimitives.CircleCloseButton(ui, "insp_ov_x", 26f))
						s.InspectorOpen = false;
				}
				RenderInspectorNavToolbar(ui, s, drawerW, in cb);
				RenderSixZoneOverviewWall(ui, s, drawerW, in cb);
				return;
			}

			// Build unified CyberCardDetailPanel model from live DuelHudState (zero [里侧盖放] title pollution, iconized ★/◈/⚔/🛡!)
			string atkClean = StripStatPrefix(s.CardAtkText, "ATK");
			string defClean = StripStatPrefix(s.CardDefText, "DEF");
			if (string.IsNullOrEmpty(atkClean) && !string.IsNullOrEmpty(s.CardStatBadge))
			{
				string[] parts = s.CardStatBadge.Split(" / ", StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length > 0) atkClean = StripStatPrefix(parts[0], "ATK");
				if (parts.Length > 1) defClean = StripStatPrefix(parts[1].Split('·')[0], "DEF");
			}

			List<CyberCardDetailPanel.OverlayChip>? ovChips = null;
			if (s.CardOverlays.Count > 0)
			{
				ovChips = new List<CyberCardDetailPanel.OverlayChip>(s.CardOverlays.Count);
				for (int oi = 0; oi < s.CardOverlays.Count; oi++)
					ovChips.Add(new CyberCardDetailPanel.OverlayChip(s.CardOverlays[oi].Name, oi));
			}

			var detailModel = new CyberCardDetailPanel.Model
			{
				CardCode = s.CardCode,
				Title = s.CardTitle,
				CardType = s.CardArtType,
				Attribute = s.CardAttribute,
				Race = s.CardRace,
				Level = s.CardLevel,
				BaseLevel = s.CardBaseLevel,
				LinkMarker = s.CardLinkMarker,
				LScale = s.CardLScale,
				RScale = s.CardRScale,
				HasStats = (s.CardArtType & 0x1) != 0,
				AtkDisplay = atkClean,
				AtkTrend = s.CardAtkTrend != 0 ? s.CardAtkTrend : s.CardStatTrend,
				DefDisplay = defClean,
				DefTrend = s.CardDefTrend != 0 ? s.CardDefTrend : s.CardStatTrend,
				OverlayCount = Math.Max(s.CardOverlayCount, s.CardOverlays.Count),
				GenderLabel = s.CardGenderLabel,
				LocationBadge = s.CardLocationBadge,
				IsFaceDownOnField = s.CardIsFaceDownOnField,
				IsDisabled = s.CardIsDisabled,
				TreatedAsName = s.CardTreatedAsName,
				CountersSummary = s.CardCountersSummary,
				MetaFallback = s.CardMeta,
				Description = s.CardDesc,
				ArtTexId = s.CardArtTextureId,
				ArtAspect = s.CardArtAspect,
				FoilRarity = s.CardCode > 0 ? (byte)(cb.ResolveCardRarity?.Invoke(s.CardCode) ?? EgoPro.Backend.CardFoilRarity.Normal) : (byte)0,
				OverlayChips = ovChips,
			};

			var cbLocal = cb;
			using (ui.Column("insp_body_wrap").Grow(1f).Pad(8f).Gap(7f))
			{
				CyberCardDetailPanel.Interaction inter = CyberCardDetailPanel.Render(
					ui,
					"duel_insp",
					detailModel,
					width: drawerW - 16f,
					availHeight: drawerH - 16f,
					compactArt: true,
					hideHeader: false,
					renderHeaderRight: () =>
					{
						if (CyberPrimitives.CircleCloseButton(ui, "insp_x", 24f))
							s.InspectorOpen = false;
					},
					renderSubHeader: _ => RenderInspectorNavToolbar(ui, s, drawerW - 16f, in cbLocal));

				if (inter.ArtClicked && s.CardArtTextureId != 0)
					s.CardDetailLightboxOpen = true;
				if (inter.ClickedOverlayIndex >= 0 && inter.ClickedOverlayIndex < s.CardOverlays.Count)
					cb.InspectCard(s.CardOverlays[inter.ClickedOverlayIndex].CardData);
			}
		}
	}

	private static void RenderInspectorNavToolbar(EgoUi ui, DuelHudState s, float width, in Callbacks cb)
	{
		using (ui.Row("insp_nav_bar").Width(width).Height(30f).Pad(2f, 6f).Gap(5f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(EgoColor.FromRgba(10, 16, 28, 232)).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
		{
			bool canPrev = s.InspectHistoryIndex > 0 && s.InspectHistory.Count > 1;
			bool canNext = s.InspectHistoryIndex >= 0 && s.InspectHistoryIndex + 1 < s.InspectHistory.Count;
			if (CyberPrimitives.CompactIconButton(ui, "insp_hprev", CyberIcon.ChevronLeft, 24f, 22f,
				borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f, enabled: canPrev))
			{
				s.InspectorOverviewMode = false;
				cb.EmitHudAction("inspect_history_prev");
			}
			string histLbl = s.InspectHistory.Count > 0 ? $"史 {s.InspectHistoryIndex + 1}/{s.InspectHistory.Count}" : "历史 0";
			ui.Label("insp_hcnt", histLbl).FontSize(11f).Color(CyberTokens.TextMuted);
			if (CyberPrimitives.CompactIconButton(ui, "insp_hnext", CyberIcon.ChevronRight, 24f, 22f,
				borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f, enabled: canNext))
			{
				s.InspectorOverviewMode = false;
				cb.EmitHudAction("inspect_history_next");
			}
			ui.Div("insp_nav_sp").Grow(1f).Dispose();
			if (CyberPrimitives.OvalPillButton(ui, "insp_6z", s.InspectorOverviewMode ? "回卡详" : "6区总览 [O]", 96f, 24f, activeLime: s.InspectorOverviewMode, borderOverride: CyberTokens.Gold, fontSize: 11f))
				s.InspectorOverviewMode = !s.InspectorOverviewMode;
		}
	}

	private static string StripStatPrefix(string raw, string prefix)
	{
		if (string.IsNullOrWhiteSpace(raw)) return "";
		string s = raw.Trim();
		if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			s = s[prefix.Length..].Trim();
		return s;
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
					ui, s, "ov_opp_exp", $"对手已暴露情报 ({s.OverviewOppExposed.Count})",
					"", EgoColor.FromHex("#FFD166"), s.OverviewOppExposed, reverseOrder: true, in cb, icon: CyberIcon.Eye);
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
		List<DuelHudState.PileItem> items, bool reverseOrder, in Callbacks cb, CyberIcon icon = CyberIcon.None)
	{
		using (ui.Column(id).Shrink(0f).Pad(6f, 7f).Gap(5f)
			.Bg(EgoColor.FromRgba(14, 21, 35, 228)).Border(1.1f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, 0.65f)).Radius(6f))
		{
			using (ui.Row(id + "_h").Align(EgoAlign.Center).Gap(6f))
			{
				if (icon != CyberIcon.None)
					CyberIcons.Render(ui, id + "_ic", icon, 14f, accent);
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
	/// 统一复用于决斗舞台的高清卡图灯箱（与卡组编辑器一致的三段科技角标框 + 卡种同色分隔线 + 合成卡面/原画切换 + 保存卡图 PNG）。
	/// </summary>
	private static void RenderCardDetailLightbox(EgoUi ui, EgoGuiCanvasHost host, DuelHudState s, in Callbacks cb)
	{
		YGOProSharp.Core.Cards.NamedCard? named = s.CardCode > 0 ? cb.LookupCard?.Invoke(s.CardCode) : null;
		int cardType = s.CardArtType != 0 ? s.CardArtType : (named?.Type ?? 0);
		int attr = s.CardAttribute != 0 ? s.CardAttribute : (named?.Attribute ?? 0);
		int race = s.CardRace != 0 ? s.CardRace : (named?.Race ?? 0);
		int level = s.CardLevel != 0 ? s.CardLevel : (named?.Level ?? 0);
		int baseLevel = s.CardBaseLevel != 0 ? s.CardBaseLevel : (named?.Level ?? level);
		int ot = named?.Ot ?? 0x4;
		int alias = named?.Alias ?? 0;
		int genesysPts = s.CardCode > 0 ? (cb.ResolveGenesysPoints?.Invoke(s.CardCode, alias) ?? 0) : 0;
		IReadOnlyList<string> sets = named is not null && named.Setcode != 0 && cb.ResolveSetcodes is not null
			? cb.ResolveSetcodes(named.Setcode)
			: Array.Empty<string>();

		string atkText = StripStatPrefix(s.CardAtkText, "ATK");
		string defText = StripStatPrefix(s.CardDefText, "DEF");
		int baseAtk = named?.Attack ?? -1;
		int baseDef = named?.Defense ?? -1;

		// Build live duel status banner if card has active location / treated-as / counters / negate / overlays
		string statusBanner = "";
		if (!string.IsNullOrWhiteSpace(s.CardTreatedAsName))
			statusBanner = $"卡名视为：{s.CardTreatedAsName}";
		if (s.CardIsDisabled)
			statusBanner = string.IsNullOrEmpty(statusBanner) ? "效果无效化中" : $"{statusBanner}  ·  效果无效化中";
		if (!string.IsNullOrWhiteSpace(s.CardCountersSummary))
			statusBanner = string.IsNullOrEmpty(statusBanner) ? s.CardCountersSummary : $"{statusBanner}  ·  {s.CardCountersSummary}";
		if (s.CardOverlayCount > 0)
			statusBanner = string.IsNullOrEmpty(statusBanner) ? $"超量素材 {s.CardOverlayCount} 枚" : $"{statusBanner}  ·  超量素材 {s.CardOverlayCount} 枚";

		bool canPrev = s.InspectHistoryIndex > 0 && s.InspectHistory.Count > 1;
		bool canNext = s.InspectHistoryIndex >= 0 && s.InspectHistoryIndex + 1 < s.InspectHistory.Count;

		var model = new CyberCardLightbox.Model(
			Code: s.CardCode,
			Alias: alias,
			Name: s.CardTitle,
			Description: s.CardDesc,
			CardType: cardType,
			Attribute: attr,
			Race: race,
			Level: level,
			BaseLevel: baseLevel,
			Attack: baseAtk,
			Defense: baseDef,
			LinkMarker: s.CardLinkMarker != 0 ? s.CardLinkMarker : (named?.LinkMarker ?? 0),
			LScale: s.CardLScale != 0 ? s.CardLScale : (named?.LScale ?? 0),
			RScale: s.CardRScale != 0 ? s.CardRScale : (named?.RScale ?? 0),
			Ot: ot,
			ArtTextureId: s.CardArtTextureId,
			ArtAspect: s.CardArtAspect,
			BanlistLimit: 3,
			GenesysPoints: genesysPts,
			GenderLabel: s.CardGenderLabel,
			ArchetypeNames: sets,
			CanPrev: canPrev,
			CanNext: canNext,
			CompositeMode: s.LightboxCompositeMode,
			OverrideAtkText: string.IsNullOrWhiteSpace(atkText) ? null : atkText,
			AtkTrend: s.CardAtkTrend,
			OverrideDefText: string.IsNullOrWhiteSpace(defText) ? null : defText,
			DefTrend: s.CardDefTrend,
			ContextRightHint: s.CardLocationBadge,
			StatusBanner: statusBanner,
			ShowDeckActions: false,
			SafeLeft: s.SafeLeft,
			SafeTop: s.SafeTop,
			SafeRight: s.SafeRight,
			SafeBottom: s.SafeBottom,
			BaseZIndex: 97,
			FoilRarity: s.CardCode > 0 ? (byte)(cb.ResolveCardRarity?.Invoke(s.CardCode) ?? EgoPro.Backend.CardFoilRarity.Normal) : (byte)0);

		DuelHudViews.Callbacks capturedCb = cb;
		var lightCb = new CyberCardLightbox.Callbacks
		{
			Close = () => s.CardDetailLightboxOpen = false,
			ToggleCardRarity = (s.CardCode > 0 && capturedCb.ToggleCardRarity is not null)
				? tier => capturedCb.ToggleCardRarity(s.CardCode, (EgoPro.Backend.CardFoilRarity)tier)
				: null,
			NavigatePrev = canPrev ? () =>
			{
				s.LightboxDescScroll.ResetScroll();
				capturedCb.EmitHudAction("inspect_history_prev");
			} : null,
			NavigateNext = canNext ? () =>
			{
				s.LightboxDescScroll.ResetScroll();
				capturedCb.EmitHudAction("inspect_history_next");
			} : null,
			ToggleCompositeMode = () => s.LightboxCompositeMode = !s.LightboxCompositeMode,
			SaveCardImage = () =>
			{
				var spec = new CyberProceduralCardRenderer.CardRenderSpec(
					Code: model.Code,
					Alias: model.Alias,
					Name: model.Name,
					Description: model.Description,
					CardType: model.CardType,
					Attribute: model.Attribute,
					Race: model.Race,
					Level: model.Level,
					Attack: model.Attack,
					Defense: model.Defense,
					LinkMarker: model.LinkMarker,
					LScale: model.LScale,
					RScale: model.RScale,
					Ot: model.Ot,
					ArtTextureId: model.ArtTextureId,
					ArtAspect: model.ArtAspect,
					OverrideAtkText: model.OverrideAtkText,
					OverrideDefText: model.OverrideDefText);
				capturedCb.SaveCardImage?.Invoke(spec, s.LightboxCompositeMode);
			},
		};

		CyberCardLightbox.Render(ui, host, s.LightboxDescScroll, in model, in lightCb);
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
			.Bg(DeckEditorTheme.BgModalTop).Grad(ui, DeckEditorTheme.BgModalBot, 90f)
			.Border(1.4f, DeckEditorTheme.SilverBorder).Chamfer(10f, 0f, 0f, 10f)
			.Shadow(0f, 10f, 26f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			using (ui.Row("pm_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("pm_title", s.PileTitle).Bold().FontSize(15f).Color(DeckEditorTheme.CyanBright).Grow(1f);
				if (CyberPrimitives.CompactIconButton(ui, "pm_layout", s.PileThreeCol ? CyberIcon.List : CyberIcon.LayoutGrid, 28f, 26f, borderColor: DeckEditorTheme.SilverBorder, iconColor: EgoColor.White, iconSize: 15f))
					s.PileThreeCol = !s.PileThreeCol;
				if (CyberPrimitives.CompactIconButton(ui, "pm_close_x", CyberIcon.X, 28f, 26f, borderColor: DeckEditorTheme.Lime, iconColor: DeckEditorTheme.LimeBright, iconSize: 15f))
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
	private static void RenderLogDrawer(EgoUi ui, DuelHudState s, in Callbacks cb, int zIndexOverride = 60)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float t = Math.Clamp(s.LogSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		const float drawerW = 334f;
		float targetX = vpW - (drawerW + 10f);
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;
		using (ui.Column("log_drawer")
			.Position(EgoPosition.Fixed).Inset(80f, leftX).Width(drawerW).Height(MathF.Max(280f, vpH - 166f)).Pad(8f).Gap(6f).ZIndex(zIndexOverride)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 0f, 0f, 10f)
			.Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 215)).CapturePointer())
		{
			using (ui.Row("log_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("log_title", $"战报与卡差 ({s.LogItems.Count})").Bold().FontSize(15f).Color(CyberTokens.CyanBright).Grow(1f);
				if (CyberPrimitives.CircleCloseButton(ui, "log_x", 28f)) s.LogOpen = false;
			}
			CyberPrimitives.CyanGlowDivider(ui, "log_div", drawerW - 16f);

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
					if (CyberPrimitives.OvalPillButton(ui, "adv_exp_btn", $"对手已暴露情报 ({s.OverviewOppExposed.Count} 张)", drawerW - 36f, 26f, borderOverride: BorderGold, fontSize: 11.2f, icon: CyberIcon.Eye))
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
