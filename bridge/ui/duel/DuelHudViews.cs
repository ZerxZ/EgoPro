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

	private static readonly string[] WaitingDots = [".", "..", "..."];
	private static readonly (string Key, string Label, CyberIcon Icon)[] QuickPhaseDefs =
	[
		("Battle", "战阶", CyberIcon.Swords),
		("Main2", "主阶2", CyberIcon.Play),
		("End", "结束", CyberIcon.SkipForward),
	];
	private static readonly (string Key, CyberIcon Icon, string En, string Cn)[] WheelPhaseDefs =
	[
		("Draw", CyberIcon.SquareStack, "DP", "抽卡"),
		("Standby", CyberIcon.Hourglass, "SP", "准备"),
		("Main1", CyberIcon.Layers, "M1", "主阶1"),
		("Battle", CyberIcon.Swords, "BP", "战斗"),
		("Main2", CyberIcon.Layers, "M2", "主阶2"),
		("End", CyberIcon.SkipForward, "EP", "结束"),
	];

	private static bool IsMobileCompact(EgoUi ui) => ui.Input.ViewportSize.X < 1024f || ui.Input.ViewportSize.Y < 520f;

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
		if (s.HasPendingConfirm && !s.SettingsOpen) RenderPendingConfirmDialog(ui, s, in cb);
		if (s.HoverTooltipVisible) RenderHoverTooltip(ui, s);
	}

	internal static void RenderPendingConfirmDialog(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		CyberPrimitives.RenderConfirmDialog(
			ui,
			"duel_confirm_dlg",
			s.PendingConfirmTitle,
			s.PendingConfirmMessage,
			s.PendingConfirmPrimaryLabel,
			"取消",
			out bool confirmClicked,
			out bool cancelClicked,
			isErrorAlert: s.PendingConfirmDanger,
			zIndex: 102);

		if (cancelClicked)
		{
			s.ClearConfirm();
			return;
		}
		if (confirmClicked)
		{
			string act = s.PendingConfirmAction;
			s.ClearConfirm();
			if (act is "surrender" or "open_main_lobby")
			{
				s.SettingsActivePicker = "";
				s.SettingsOpen = false;
			}
			if (act == "restart_duel" || act == "spectate_duel")
			{
				s.SettingsActivePicker = "";
				s.SettingsOpen = false;
				string pid = s.PlayerDecks.Count > 0 ? s.PlayerDecks[Math.Clamp(s.SelectedPlayerDeckIdx, 0, s.PlayerDecks.Count - 1)].Id : "builtin:starlight_aria";
				string bid = s.BotDecks.Count > 0 ? s.BotDecks[Math.Clamp(s.SelectedBotDeckIdx, 0, s.BotDecks.Count - 1)].Id : "builtin:vanguard_leon";
				cb.StartDuel(pid, bid, act == "spectate_duel");
			}
			else
			{
				cb.EmitHudAction(act);
			}
		}
	}

	/// <summary>
	/// MDPro3 DamageFrame: crimson/heal screen-edge border flash on self LP change + low-LP warning pulse (honors ReducedMotion).
	/// </summary>
	private static void RenderDamageFrame(EgoUi ui, DuelHudState s)
	{
		float alpha = 0f;
		EgoColor col = EgoColor.FromRgba(235, 42, 42, 0);

		if (s.DamageFlashTimer > 0f && !ui.Input.ReducedMotion)
		{
			float norm = Math.Clamp(s.DamageFlashTimer / 0.65f, 0f, 1f);
			alpha = norm * norm * 0.72f * s.DamageFlashIntensity;
			col = s.DamageFlashHeal
				? EgoColor.FromFloats(0.22f, 0.86f, 0.68f, alpha)
				: EgoColor.FromFloats(0.95f, 0.16f, 0.18f, alpha);
		}
		else if (s.SelfLpTarget > 0 && s.SelfLpTarget <= Math.Max(2000, s.StartLp / 4))
		{
			alpha = ui.Input.ReducedMotion ? 0.22f : (0.18f + 0.16f * MathF.Abs(MathF.Sin(s.LowLpPulseClock)));
			col = EgoColor.FromFloats(0.92f, 0.14f, 0.18f, alpha);
		}

		if (alpha <= 0.01f) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		float thickness = ui.Input.ReducedMotion ? 4f : (s.DamageFlashTimer > 0f ? 14f : 8f);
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
		EgoEdges sa = ui.Input.SafeArea;
		float w = Math.Clamp(vpW * 0.34f, 290f, MathF.Min(468f, vpW - sa.Left - sa.Right - 28f));
		float hdrH = MathF.Max(18f, ui.MeasureText(s.SpiritCalloutSpeaker, 11.2f, bold: true).Y + 2f);
		float lineH = MathF.Max(18f, ui.MeasureText("测", 12.2f, bold: false).Y);
		float h = MathF.Max(s.SpiritCalloutIsCombo ? 84f : 74f, hdrH + lineH * 2f + 22f);
		float slideOffset = ui.Input.ReducedMotion ? 0f : ((1f - fadeIn) * 26f);
		float x = MathF.Max(14f, sa.Left + 14f) - slideOffset;
		float y = MathF.Max(108f, sa.Top + 108f);

		EgoColor bgTop = CyberTokens.IsLight
			? (s.SpiritCalloutIsCombo ? CyberTokens.BgModalTop.WithAlpha(0.95f * alpha) : CyberTokens.PanelGlass.WithAlpha(0.96f * alpha))
			: (s.SpiritCalloutIsCombo
				? EgoColor.FromRgba(26, 22, 12, (byte)(232 * alpha))
				: EgoColor.FromRgba(9, 17, 36, (byte)(226 * alpha)));
		EgoColor bgBot = CyberTokens.IsLight
			? (s.SpiritCalloutIsCombo ? CyberTokens.LimeSelectedTint.WithAlpha(0.96f * alpha) : CyberTokens.BgModalBot.WithAlpha(0.97f * alpha))
			: (s.SpiritCalloutIsCombo
				? EgoColor.FromRgba(16, 18, 36, (byte)(238 * alpha))
				: EgoColor.FromRgba(14, 24, 48, (byte)(234 * alpha)));
		accent = accent.EnsureReadableOn(bgTop, minRatio: 4.5f);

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
			new EgoRect(r.X + 18f, r.Y + 8f, r.Width * 0.54f, hdrH),
			badgeSlice, 10.6f, accent.WithAlpha(alpha), bold: true, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 43);

		var spkSlice = ui.TextArena.Alloc(s.SpiritCalloutSpeaker);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + r.Width * 0.52f, r.Y + 8f, r.Width * 0.44f, hdrH),
			spkSlice, 11.2f, CyberTokens.TextPrimary.WithAlpha(alpha), bold: true, textAlign: EgoAlign.End, textOverflow: EgoTextOverflow.Ellipsis, maxLines: 1, zIndex: 43);

		// Spoken Kojo Line (wraps cleanly to 2 lines)
		var lineSlice = ui.TextArena.Alloc(s.SpiritCalloutText);
		ui.DrawBuffer.AddText(
			new EgoRect(r.X + 18f, r.Y + 10f + hdrH, r.Width - 28f, MathF.Max(26f, r.Height - hdrH - 16f)),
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
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		float baseTop = vpW < 1360f ? (sa.Top + (mobile ? 68f : 78f)) : (sa.Top + 12f);
		float topY = s.ActiveChains.Count > 0 ? (baseTop + 44f) : baseTop;
		float pulse = ui.Input.ReducedMotion ? 0.90f : (0.68f + 0.32f * MathF.Abs(MathF.Sin(s.WaitingPulseClock)));
		int dotsIdx = ui.Input.ReducedMotion ? 2 : (((int)(s.WaitingPulseClock * 1.4f)) % 3);
		string waitTxt;
		EgoColor pillBg;
		EgoColor pillBorder;
		EgoColor pillText;

		if (isPartnerTurn)
		{
			string pname = string.IsNullOrWhiteSpace(s.PartnerName) ? "搭档" : s.PartnerName;
			waitTxt = $"✦ {pname} 行动中{WaitingDots[dotsIdx]}";
			pillBg = CyberTokens.IsLight ? CyberTokens.BgModalTop.WithAlpha(0.95f) : EgoColor.FromFloats(0.05f, 0.22f, 0.20f, 0.88f);
			pillBorder = CyberTokens.IsLight ? CyberTokens.Mint : EgoColor.FromFloats(0.26f, 0.88f, 0.72f, pulse);
			pillText = (CyberTokens.IsLight ? CyberTokens.Mint : EgoColor.FromHex("#C8FFF0")).EnsureReadableOn(pillBg, 4.5f);
		}
		else
		{
			string ename = (s.IsTagDuel && !string.IsNullOrWhiteSpace(s.ActiveActorName)) ? s.ActiveActorName : "对手";
			waitTxt = $"◆ {ename} 操作中{WaitingDots[dotsIdx]}";
			pillBg = CyberTokens.IsLight ? CyberTokens.BgModalTop.WithAlpha(0.95f) : EgoColor.FromFloats(0.20f, 0.08f, 0.10f, 0.86f);
			pillBorder = CyberTokens.IsLight ? CyberTokens.Danger : EgoColor.FromFloats(0.96f, 0.44f, 0.36f, pulse);
			pillText = (CyberTokens.IsLight ? CyberTokens.Danger : EgoColor.FromHex("#FFD6C8")).EnsureReadableOn(pillBg, 4.5f);
		}

		EgoVec2 tm = ui.MeasureText(waitTxt, 13f, bold: true);
		float wWait = Math.Clamp(tm.X + 36f, 200f, MathF.Min(360f, vpW - sa.Left - sa.Right - 28f));
		float hWait = MathF.Max(34f, MathF.Ceiling(tm.Y + 12f));
		using (ui.Row("opp_wait_pill")
			.Position(EgoPosition.Fixed).Inset(topY, sa.Left + (vpW - sa.Left - sa.Right - wWait) * 0.5f).Width(wWait).Height(hWait).Pad(4f, 14f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(35)
			.Bg(pillBg).Border(1.4f, pillBorder).Radius(hWait * 0.5f))
		{
			ui.Label("ow_txt", waitTxt).Bold().FontSize(13f).Color(pillText).NoWrap();
		}
	}

	/// <summary>
	/// MDPro3 PlaceCount floating cursor tooltip when hovering Deck / Extra / Graveyard / Banished.
	/// </summary>
	private static void RenderHoverTooltip(EgoUi ui, DuelHudState s)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		EgoVec2 tm = ui.MeasureText(s.HoverTooltipText, 12.5f, bold: false);
		float tw = MathF.Min(vpW - sa.Left - sa.Right - 24f, MathF.Max(110f, tm.X + 28f));
		float th = MathF.Max(34f, MathF.Ceiling(tm.Y + 12f));
		float x = Math.Clamp(s.HoverTooltipPos.X + 16f, sa.Left + 12f, MathF.Max(sa.Left + 12f, vpW - sa.Right - tw - 12f));
		float y = Math.Clamp(s.HoverTooltipPos.Y - th - 8f, sa.Top + 14f, MathF.Max(sa.Top + 14f, vpH - sa.Bottom - th - 14f));
		EgoColor tipBg = CyberTokens.IsLight ? CyberTokens.BgModalTop.WithAlpha(0.96f) : EgoColor.FromRgba(10, 16, 28, 240);
		EgoColor tipTxt = BorderGold.EnsureReadableOn(tipBg, 4.5f);

		using (ui.Row("place_tooltip")
			.Position(EgoPosition.Fixed).Inset(y, x).Height(th).Pad(5f, 12f).ZIndex(99)
			.Align(EgoAlign.Center)
			.Bg(tipBg).Border(1.2f, BorderGold).Radius(7f))
		{
			ui.Label("pt_txt", s.HoverTooltipText).FontSize(12.5f).Color(tipTxt).NoWrap();
		}
	}

	/// <summary>
	/// Spacious Master Duel / MDPro3 top corners ONLY (streamlined zero-duplication top-left utility cluster + opponent plate):
	/// Top-Left = Settings gear + 2D/3D view toggle + Inspector toggle (Home &amp; Deck Editor live cleanly in Settings);
	/// Top-Right = Opponent Nameplate + large high-contrast LP bar (mirror of Bottom-Left Player LP).
	/// </summary>
	private static void RenderCornerChrome(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		float orbSz = mobile ? 36f : 44f;
		float pillH = mobile ? 32f : 36f;
		float topPad = mobile ? 8f : 12f;

		// Top-Left iconic Master-style circular glowing gear button + sleek streamlined utility cluster
		using (ui.Row("tl_tools")
			.Position(EgoPosition.Fixed).Inset(topPad + sa.Top, (mobile ? 8f : 14f) + sa.Left).Height(orbSz + 2f).Gap(mobile ? 6f : 8f)
			.Align(EgoAlign.Center).ZIndex(42))
		{
			if (CyberPrimitives.CircleIconOrb(ui, "btn_set", CyberIcon.Settings, orbSz, activeLime: s.SettingsOpen, iconSize: mobile ? 18f : 21f))
				s.SettingsOpen = !s.SettingsOpen;

			if (CyberPrimitives.OvalPillButton(ui, "btn_view", s.Is2DView ? "2D" : "3D", mobile ? 44f : 54f, pillH, activeLime: s.Is2DView, borderOverride: CyberTokens.CyanRule, fontSize: mobile ? 12.2f : 13.5f))
				cb.EmitHudAction("toggle_view_2d");

			if (CyberPrimitives.OvalPillButton(ui, "btn_insp", s.InspectorOpen ? "关详情" : "详情", mobile ? 56f : 68f, pillH, activeLime: s.InspectorOpen, fontSize: mobile ? 12.2f : 13.5f))
				s.InspectorOpen = !s.InspectorOpen;

			if (s.IsSolitaireHandTest)
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "btn_sol_ret", mobile ? "回卡组" : "返回卡组编辑", mobile ? 92f : 156f, pillH, primary: true, fontSize: mobile ? 12f : 13.5f, icon: CyberIcon.ArrowLeft))
					cb.EmitHudAction("return_to_deck_editor");
				if (CyberPrimitives.OvalPillButton(ui, "btn_sol_re", mobile ? "重洗" : "重洗试手", mobile ? 66f : 98f, pillH, borderOverride: BorderGold, fontSize: mobile ? 12f : 13.5f, icon: CyberIcon.RefreshCw))
					cb.EmitHudAction("restart_solitaire");
			}
			else if (s.IsMatchDuel)
			{
				EgoColor bBg = CyberTokens.BgBlackBtn;
				EgoColor bCol = BorderGold.EnsureReadableOn(bBg, 4.5f);
				using (ui.Row("tl_match_badge").Height(pillH - 4f).Pad(0f, 10f).Gap(5f).Align(EgoAlign.Center)
					.Bg(bBg).Border(1.4f, BorderGold).Chamfer(8f, 8f, 8f, 8f))
				{
					CyberIcons.Render(ui, "tl_match_ic", CyberIcon.Swords, 14f, bCol);
					ui.Label("tl_match_txt", "MATCH Bo3").Bold().FontSize(12f).Color(bCol).NoWrap();
				}
			}
			else if (s.IsTagDuel)
			{
				EgoColor bBg = CyberTokens.BgBlackBtn;
				EgoColor bCol = CyberTokens.LimeBright.EnsureReadableOn(bBg, 4.5f);
				using (ui.Row("tl_tag_badge").Height(pillH - 4f).Pad(0f, 10f).Gap(5f).Align(EgoAlign.Center)
					.Bg(bBg).Border(1.4f, CyberTokens.Lime).Chamfer(8f, 8f, 8f, 8f))
				{
					CyberIcons.Render(ui, "tl_tag_ic", CyberIcon.Users, 14f, bCol);
					ui.Label("tl_tag_txt", "2v2 TAG").Bold().FontSize(12f).Color(bCol).NoWrap();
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
		EgoEdges sa = ui.Input.SafeArea;

		float d = Math.Clamp(depth01, 0f, 1f);
		bool isFront = d < 0.5f;
		bool mobile = IsMobileCompact(ui);
		bool compactDesktop = !mobile && vpW < 1380f;

		// Smooth perspective size & stacked depth offset (compact on mobile/1280px so Hand Card Fan has ample room!)
		float frontW = mobile ? 248f : (compactDesktop ? 310f : 368f);
		float backW = mobile ? 224f : (compactDesktop ? 282f : 332f);
		float plateW = Lerp(frontW, backW, d);

		float nameFz = mobile ? (isFront ? 12.2f : 11f) : (isFront ? 14f : 12.2f);
		float lpFz = mobile ? 21f : (compactDesktop ? 24f : 26f);
		float minFrontH = MathF.Max(mobile ? 58f : 76f, MathF.Ceiling(ui.MeasureText("决斗者", nameFz, bold: true).Y + ui.MeasureText("8000", lpFz, bold: true).Y + 18f));
		float plateH = Lerp(minFrontH, mobile ? 50f : 62f, d);
		float marginX = mobile ? 8f : 12f;
		float marginY = mobile ? 6f : 10f;
		float leftX = isSelfSide
			? Lerp(marginX + sa.Left, marginX + 16f + sa.Left, d) + swingX
			: vpW - plateW - Lerp(marginX + sa.Right, marginX + 16f + sa.Right, d) + swingX;
		float topY = isSelfSide
			? Lerp(vpH - plateH - marginY - sa.Bottom, vpH - plateH - 46f - marginY - sa.Bottom, d)
			: Lerp(marginY + sa.Top, marginY + 50f + sa.Top, d);
		int zIndex = isFront ? 43 : 41;

		// Theme-Adaptive Chamfered LP Plate (Obsidian Glass on Dark / Warm Frosted Parchment on Ivory Light!)
		float bgAlpha = Lerp(0.95f, 0.88f, d);
		EgoColor plateBg;
		EgoColor plateGradEnd;
		if (CyberTokens.IsLight)
		{
			plateBg = isFront
				? CyberTokens.BgModalTop.WithAlpha(bgAlpha)
				: CyberTokens.BgSubmenuRow.WithAlpha(bgAlpha);
			plateGradEnd = isFront
				? CyberTokens.BgModalBot.WithAlpha(bgAlpha)
				: CyberTokens.BgTabInactive.WithAlpha(bgAlpha);
		}
		else
		{
			plateBg = isFront
				? EgoColor.FromFloats(0.025f + swapFlash01 * 0.06f, 0.035f + swapFlash01 * 0.07f, 0.06f + swapFlash01 * 0.06f, bgAlpha)
				: EgoColor.FromFloats(0.04f, 0.055f, 0.09f, bgAlpha);
			plateGradEnd = EgoColor.FromFloats(0.05f, 0.07f, 0.12f, bgAlpha);
		}

		EgoColor stripeAccent = isSelfSide ? CyberTokens.CyanBright : CyberTokens.CrimsonStripe;
		if (s.IsTagDuel && accentColor != BorderCyan && accentColor != ColorOpp)
			stripeAccent = accentColor;
		EgoColor plateBorder = isFront
			? (swapFlash01 > 0.08f
				? LerpColor(stripeAccent, CyberTokens.LimeBright, swapFlash01)
				: (isTurnHighlighted ? LerpColor(stripeAccent, CyberTokens.LimeBright, 0.25f) : CyberTokens.SilverBorderDim))
			: EgoColor.FromFloats(stripeAccent.Rf * 0.65f, stripeAccent.Gf * 0.65f, stripeAccent.Bf * 0.65f, 0.78f);
		float borderW = isFront ? (1.6f + swapFlash01 * 1.2f) : 1.1f;

		float avSize = MathF.Round(Lerp(mobile ? 38f : 52f, mobile ? 26f : 32f, d));
		EgoAlign rowAlign = isFront ? EgoAlign.Center : (isSelfSide ? EgoAlign.Start : EgoAlign.End);
		float padV = isFront ? (mobile ? 5f : 7f) : 4f;
		bool isLowLp = isSelfSide && isFront && lpDisplay > 0f && lpDisplay <= MathF.Max(2000f, maxLp * 0.25f);

		var plate = ui.Row(plateId)
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(plateW).Height(plateH).Pad(padV, mobile ? 8f : 12f).Gap(mobile ? 7f : 10f)
			.Align(rowAlign).ZIndex(zIndex)
			.Bg(plateBg).Grad(ui, plateGradEnd, 0f)
			.Border(borderW, isLowLp ? CyberTokens.Danger : plateBorder)
			.Chamfer(isSelfSide ? 0f : 14f, isSelfSide ? 14f : 0f, isSelfSide ? 12f : 0f, isSelfSide ? 0f : 12f)
			.Shadow(0f, isFront ? 8f : 3f, isFront ? 20f : 10f)
			.CapturePointer();

		using (plate)
		{
			// Signature Top Glowing Red (Opponent) / Electric-Cyan (Self) Accent Bar!
			if (isFront)
			{
				using (ui.Div($"{plateId}_top_stripe")
					.Position(EgoPosition.Absolute).Inset(0f, isSelfSide ? 10f : 16f)
					.Size(MathF.Max(50f, plateW - 26f), 3f)
					.Bg(isLowLp ? CyberTokens.Danger : stripeAccent)
					.Shadow(0f, 0f, 8f, EgoColor.FromRgba(stripeAccent.R, stripeAccent.G, stripeAccent.B, 145)))
				{ }
			}

			if (isSelfSide)
			{
				RenderInlineAvatarFrame(ui, plateId, avatarTexId, avSize, stripeAccent, isFront && isTurnHighlighted, s);
			}

			using (ui.Column($"{plateId}_info").Grow(1f).Gap(isFront ? 1f : 0f))
			{
				using (ui.Row($"{plateId}_hdr").Gap(5f).Align(EgoAlign.Center))
				{
					if (!isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, stripeAccent);

					EgoColor nameCol = isFront
						? CyberTokens.TextPrimary
						: CyberTokens.TextMuted;
					ui.Label($"{plateId}_name", duelistName).Bold().FontSize(nameFz).Color(nameCol).Grow(1f).Ellipsis();

					if (isSelfSide && !string.IsNullOrEmpty(roleTag))
						RenderRolePill(ui, $"{plateId}_role", roleTag, isFront, stripeAccent);
					else if (isFront && isTurnHighlighted && !s.IsTagDuel && !mobile)
					{
						EgoColor tBg = stripeAccent.WithAlpha(CyberTokens.IsLight ? 0.16f : 0.24f);
						EgoColor tFg = stripeAccent.EnsureReadableOn(plateBg, 4.5f);
						using (ui.Row($"{plateId}_trn").Pad(1f, 5f).Shrink(0f).Align(EgoAlign.Center).Bg(tBg).Border(1f, stripeAccent).Radius(4f))
							ui.Label($"{plateId}_trnt", "回合中").Bold().FontSize(9.5f).Color(tFg).NoWrap();
					}

					if (isFront && lpDeltaTimer > 0f)
					{
						EgoColor deltaCol = (lpDeltaHeal ? ColorHeal : CyberTokens.Danger).EnsureReadableOn(plateBg, 4.5f);
						ui.Label($"{plateId}_delta", lpDeltaText).Bold().FontSize(mobile ? 12f : 14f).Color(deltaCol).NoWrap();
					}
				}

				if (isFront)
				{
					using (ui.Row($"{plateId}_lp_row").Gap(6f).Align(EgoAlign.Center))
					{
						ui.Label($"{plateId}_lp_tag", "LP").Bold().FontSize(mobile ? 12.5f : 14.5f).Color(CyberTokens.TextMuted).NoWrap();
						EgoColor lpNumCol = isLowLp
							? CyberTokens.Danger.EnsureReadableOn(plateBg, 4.5f)
							: CyberTokens.TextPrimary;
						ui.Label($"{plateId}_lp_num", $"{(int)MathF.Round(lpDisplay)}").Bold().FontSize(lpFz).Color(lpNumCol).Grow(1f).NoWrap();
						if (isLowLp)
						{
							using (ui.Row($"{plateId}_low").Pad(1f, 5f).Shrink(0f).Align(EgoAlign.Center).Bg(CyberTokens.DangerBg).Border(1f, CyberTokens.Danger).Radius(4f))
								ui.Label($"{plateId}_lowt", "⚠危").Bold().FontSize(10f).Color(CyberTokens.Danger.EnsureReadableOn(CyberTokens.DangerBg, 4.5f)).NoWrap();
						}
						ui.ProgressBar($"{plateId}_lp_bar", Math.Clamp(lpDisplay / maxLp, 0f, 1f)).Width(mobile ? 46f : 66f).Height(5f).Fill(isLowLp ? CyberTokens.Danger : stripeAccent);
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
			.Bg(CyberTokens.BgBlackBtn)
			.Border(glowing ? 2.4f : 1.6f, glowing ? CyberTokens.LimeBright : borderCol)
			.Chamfer(ch, ch, ch, ch)
			.Overflow(EgoOverflow.Hidden))
		{
			if (texId != 0UL)
				ui.Image($"av_img_{id}", texId).Size(size, size);
			if (box.Clicked())
			{
				// Jump straight to "卡组与头像" (Tab 2) when clicking any duelist avatar frame!
				s.SettingsActiveTab = 2;
				s.SettingsOpen = true;
			}
		}
	}

	private static void RenderRolePill(EgoUi ui, string id, string tag, bool isFront, EgoColor accent)
	{
		EgoColor pillBg = isFront
			? (CyberTokens.IsLight ? CyberTokens.LimeSelectedTint : EgoColor.FromFloats(accent.Rf * 0.30f, accent.Gf * 0.30f, accent.Bf * 0.30f, 0.92f))
			: CyberTokens.BgBlackBtn;
		EgoColor pillBd = isFront ? ColorLime : CyberTokens.SilverBorderDim;
		EgoColor pillTxt = (isFront ? ColorLime : CyberTokens.TextMuted).EnsureReadableOn(pillBg, 4.5f);
		using (ui.Row(id).Pad(2f, 6f).Shrink(0f).Align(EgoAlign.Center).Bg(pillBg).Border(1f, pillBd).Radius(6f))
		{
			ui.Label(id + "_t", isFront ? $"★ {tag}" : tag).Bold().FontSize(10f).Color(pillTxt).NoWrap();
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
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		float midY = sa.Top + (vpH - sa.Top - sa.Bottom) * 0.50f;

		// 1. Left-Flank Circular Turn Timer Ring (MDPro3 Timer_c001 style — default unlimited / hidden unless configured in Settings!)
		if (s.TurnTimerSeconds > 0 && s.RemainingTimeSeconds >= 0)
		{
			float timerSz = mobile ? 54f : 70f;
			float timerCenterX = mobile
				? (sa.Left + timerSz * 0.5f + 10f)
				: MathF.Max(334f + sa.Left, vpW * 0.218f);
			bool lowTime = s.RemainingTimeSeconds <= 30;
			EgoColor ringCol = lowTime ? EgoColor.FromHex("#FF4E5B") : EgoColor.FromHex("#E6C05C");
			EgoColor timerBg = CyberTokens.IsLight ? CyberTokens.BgModalTop.WithAlpha(0.95f) : EgoColor.FromRgba(8, 12, 20, 232);
			EgoColor timerTxt = (lowTime ? CyberTokens.Danger : CyberTokens.TextPrimary).EnsureReadableOn(timerBg, 4.5f);
			using (ui.Column("flank_timer")
				.Position(EgoPosition.Fixed).Inset(midY - timerSz * 0.5f, timerCenterX - timerSz * 0.5f)
				.Size(timerSz, timerSz).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(40)
				.Bg(timerBg).Border(3.0f, ringCol).Radius(timerSz * 0.5f).Shadow(0f, 4f, 16f))
			{
				string secStr = $"{s.RemainingTimeSeconds}";
				float secFz = mobile ? 17f : 22f;
				float mw = ui.MeasureText(secStr, secFz, bold: true).X;
				if (mw > timerSz - 12f && mw > 1f) secFz = MathF.Max(11f, secFz * ((timerSz - 12f) / mw));
				ui.Label("ft_sec", secStr).Bold().FontSize(secFz).Color(timerTxt).NoWrap();
			}
		}

		// 2. Right-Flank Circular Gold-Bezel Sapphire Phase Coin Medallion (auto-fits text at 1.58x & glides smoothly beside right drawers!)
		float orbSz = mobile ? 82f : 108f;
		float pileW = (s.PileThreeCol && vpW >= 1000f) ? 462f : (s.PileThreeCol ? 326f : 230f);
		float logW = mobile ? 302f : 346f;
		float rightDrawerReserve = MathF.Max(s.PileSlide01 * pileW, s.LogSlide01 * logW);
		float orbCenterX = vpW < 1380f
			? MathF.Min(vpW - orbSz * 0.5f - 14f - sa.Right - rightDrawerReserve, vpW * 0.875f)
			: MathF.Min(vpW - MathF.Max(356f, rightDrawerReserve + orbSz * 0.5f + 16f) - sa.Right, vpW * 0.778f);
		orbCenterX = MathF.Max(sa.Left + orbSz * 0.5f + 16f, orbCenterX);

		bool canSwitchPhase = s.IsSelfTurn && s.PhaseTransitions.Count > 0 && !s.ModalOpen;
		bool isBattle = MatchesPhaseChip(s.Phase, "Battle");
		bool isDmgStep = s.Phase is "Damage" or "DamageCal";
		float pulse = (canSwitchPhase && !ui.Input.ReducedMotion) ? (0.78f + 0.22f * MathF.Abs(MathF.Sin(s.WaitingPulseClock * 2.4f))) : 1f;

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

		// Fit Turn & Phase labels strictly inside circle chord width so 1.58x font scale never wraps "Main 1" into "Mai\n1"!
		string turnTxt = s.IsSelfTurn ? $"我方 · T{s.TurnCount}" : $"对手 · T{s.TurnCount}";
		float turnFz = mobile ? 10.5f : 12.2f;
		float maxTurnW = orbSz - 18f;
		float turnW = ui.MeasureText(turnTxt, turnFz, bold: true).X;
		if (turnW > maxTurnW && turnW > 1f) turnFz = MathF.Max(8.5f, turnFz * (maxTurnW / turnW));

		float phaseFz = mobile ? 15.5f : 19.5f;
		float maxPhaseW = orbSz - (isDmgStep || s.Phase == "BattleStep" ? 32f : 16f);
		float phaseW = ui.MeasureText(phaseShort, phaseFz, bold: true).X;
		if (phaseW > maxPhaseW && phaseW > 1f) phaseFz = MathF.Max(10f, phaseFz * (maxPhaseW / phaseW));

		using (var orbScope = ui.Column("flank_phase_orb")
			.Position(EgoPosition.Fixed).Inset(midY - orbSz * 0.5f, orbCenterX - orbSz * 0.5f)
			.Size(orbSz, orbSz).Pad(5f).Gap(1f).Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(42).Interactive()
			.Bg(orbTop).Grad(ui, orbBot, 135f)
			.Border(canSwitchPhase ? 4.2f : 3.2f, orbRim).Radius(orbSz * 0.5f)
			.Shadow(0f, 0f, 20f, EgoColor.FromRgba(orbRim.R, orbRim.G, orbRim.B, 110)).CapturePointer())
		{
			ui.Label("orb_turn", turnTxt).Bold().FontSize(turnFz)
				.Color(s.IsSelfTurn ? EgoColor.FromHex("#E6F6FF") : EgoColor.FromHex("#FFD6D6")).NoWrap();
			using (ui.Row("orb_ph_row").Gap(3f).Align(EgoAlign.Center).Justify(EgoJustify.Center))
			{
				if (isDmgStep)
					CyberIcons.Render(ui, "orb_ph_ic", s.Phase == "DamageCal" ? CyberIcon.Flame : CyberIcon.Swords, mobile ? 13f : 15f, EgoColor.FromHex("#D6FF5A"));
				else if (s.Phase == "BattleStep")
					CyberIcons.Render(ui, "orb_ph_ic", CyberIcon.Swords, mobile ? 13f : 15f, EgoColor.FromHex("#D6FF5A"));
				ui.Label("orb_phase", phaseShort).Bold().FontSize(phaseFz)
					.Color(isBattle ? EgoColor.FromHex("#D6FF5A") : EgoColor.White).NoWrap();
			}
			if (isDmgStep)
				ui.Label("orb_dmg", s.Phase == "DamageCal" ? "DMG CALC" : "DMG STEP").Bold().FontSize(9.5f).Color(EgoColor.FromHex("#FFD6A5")).NoWrap();
			else if (canSwitchPhase && !mobile)
				ui.Label("orb_tip", "切换阶段").Bold().FontSize(10.5f).Color(EgoColor.FromHex("#FFE082")).NoWrap();

			if (orbScope.Clicked() && canSwitchPhase)
				s.PhaseModalOpen = !s.PhaseModalOpen;
		}

		// 1-Click inline quick phase pills neatly stacked ABOVE the Phase Orb (strictly below Opponent LP plate!)
		if (canSwitchPhase && !mobile)
		{
			int visibleQuick = 0;
			for (int qi = 0; qi < QuickPhaseDefs.Length; qi++)
				if (s.PhaseTransitions.ContainsKey(QuickPhaseDefs[qi].Key)) visibleQuick++;

			if (visibleQuick > 0)
			{
				const float stripW = 104f;
				float btnH = ui.Input.IsTouchMode ? 36f : 30f;
				float gapY = ui.Input.IsTouchMode ? 8f : 5f;
				float stripH = visibleQuick * btnH + Math.Max(0, visibleQuick - 1) * gapY;
				float stripX = orbCenterX - stripW * 0.5f;
				float oppSafeBottom = sa.Top + (s.IsTagDuel ? 148f : 96f);
				float stripY = MathF.Max(oppSafeBottom, midY - orbSz * 0.5f - stripH - 10f);
				using (ui.Column("flank_phase_quick")
					.Position(EgoPosition.Fixed).Inset(stripY, stripX).Width(stripW).Pad(0f).Gap(gapY).ZIndex(43))
				{
					for (int qi = 0; qi < QuickPhaseDefs.Length; qi++)
					{
						var (pk, plbl, pico) = QuickPhaseDefs[qi];
						if (!s.PhaseTransitions.TryGetValue(pk, out int actIdx))
							continue;
						EgoColor pbd = pk == "Battle" ? CyberTokens.Gold : (pk == "Main2" ? CyberTokens.CyanBright : CyberTokens.CrimsonStripe);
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

		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);

		// Contextual glowing actionable-pile chip ONLY when Extra/GY/Banished actually has an available activation!
		if (s.SelfExtraActionable || s.SelfGraveActionable || s.SelfBanishedActionable)
		{
			float chipRowW = MathF.Min(428f, vpW - sa.Left - sa.Right - 24f);
			float chipY = vpH - (mobile ? 88f : 104f) - sa.Bottom;
			using (ui.Row("self_act_piles")
				.Position(EgoPosition.Fixed).Inset(chipY, vpW - chipRowW - (mobile ? 8f : 14f) - sa.Right).Width(chipRowW).Height(32f).Gap(6f)
				.Justify(EgoJustify.End).Align(EgoAlign.Center).ZIndex(42))
			{
				EgoColor exBg = EgoColor.FromHex("#7A520F");
				EgoColor gyBg = EgoColor.FromHex("#14497F");
				EgoColor bnBg = EgoColor.FromHex("#7B2460");
				EgoColor chipFg = EgoColor.FromHex("#FFF7D6");
				if (s.SelfExtraActionable && ui.Button("act_ex", $"✦ 额外可发({s.SelfExtraCount})").Bold()
					.Bg(exBg).Border(1.4f, EgoColor.FromHex("#F5D36C")).Color(chipFg).FontSize(mobile ? 11f : 12f).Pad(4f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:EX");
				if (s.SelfGraveActionable && ui.Button("act_gy", $"✦ 墓地可发({s.SelfGraveCount})").Bold()
					.Bg(gyBg).Border(1.4f, EgoColor.FromHex("#7CE8FF")).Color(EgoColor.White).FontSize(mobile ? 11f : 12f).Pad(4f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:GY");
				if (s.SelfBanishedActionable && ui.Button("act_ban", $"✦ 除外可发({s.SelfBanishedCount})").Bold()
					.Bg(bnBg).Border(1.4f, EgoColor.FromHex("#F4A4E8")).Color(EgoColor.White).FontSize(mobile ? 11f : 12f).Pad(4f).Radius(12f).Clicked())
					cb.EmitHudAction("open_pile:self:BAN");
			}
		}

		// Bottom-Right iconic Master Duel circular glowing icon cluster (ℹ Info / Chain / Log) + compact speed/auto/pause pills!
		float orbSz = mobile ? 40f : 48f;
		float pillH = mobile ? 30f : 34f;
		float pillFz = mobile ? 11.8f : 13f;
		float actRowW = MathF.Min(mobile ? 430f : 560f, vpW - sa.Left - sa.Right - (mobile ? 264f : 400f));
		actRowW = MathF.Max(240f, actRowW);
		using (ui.Row("bottom_actions")
			.Position(EgoPosition.Fixed).Inset(vpH - (mobile ? 52f : 64f) - sa.Bottom, vpW - actRowW - (mobile ? 8f : 14f) - sa.Right).Width(actRowW).Height(orbSz + 6f).Gap(mobile ? 5f : 8f)
			.Justify(EgoJustify.End).Align(EgoAlign.Center).ZIndex(42))
		{
			if (CyberPrimitives.OvalPillButton(ui, "btn_spd", s.IsFast ? "2x" : "1x", mobile ? 40f : 50f, pillH, activeLime: s.IsFast, fontSize: pillFz))
				cb.EmitHudAction("toggle_speed");

			if (CyberPrimitives.OvalPillButton(ui, "btn_auto", "托管", mobile ? 46f : 58f, pillH, fontSize: pillFz))
				cb.EmitHudAction("auto_step");

			if (s.HasExternalEraScript && CyberPrimitives.OvalPillButton(ui, "btn_talk", "伙伴", mobile ? 46f : 58f, pillH, borderOverride: CyberTokens.Violet, fontSize: pillFz))
				cb.EmitHudAction("gal_talk");

			if (CyberPrimitives.OvalPillButton(ui, "btn_pause", s.IsPaused ? "继续" : "暂停", mobile ? 46f : 58f, pillH, activeLime: s.IsPaused, fontSize: pillFz))
				cb.EmitHudAction("toggle_pause");

			// Circle 1: Field Overview / Inspector Toggle (cleanly toggles Inspector open/closed or switches to 6-Zone Overview!)
			if (CyberPrimitives.CircleIconOrb(ui, "btn_info_orb", CyberIcon.Info, orbSz, activeLime: s.InspectorOpen && s.InspectorOverviewMode, iconSize: mobile ? 18f : 22f))
			{
				if (!s.InspectorOpen)
				{
					s.InspectorOpen = true;
					s.InspectorOverviewMode = true;
				}
				else if (!s.InspectorOverviewMode)
				{
					s.InspectorOverviewMode = true;
				}
				else
				{
					s.InspectorOverviewMode = false;
					s.InspectorOpen = false;
				}
			}

			// Circle 2: Chain Timing Toggle (AUTO / ON / OFF — compact short text inside circle so 1.58x never wraps!)
			bool hasHoldOverride = !string.IsNullOrEmpty(s.ChainHoldOverride);
			EgoColor chainBorder = hasHoldOverride
				? CyberTokens.CrimsonStripe
				: (string.Equals(s.ChainMode, "on", StringComparison.OrdinalIgnoreCase)
					? CyberTokens.LimeBright
					: (string.Equals(s.ChainMode, "off", StringComparison.OrdinalIgnoreCase) ? CyberTokens.SilverBorderDim : CyberTokens.CyanBright));
			string chainShort = hasHoldOverride
				? (s.ChainHoldOverride.Contains("ON", StringComparison.OrdinalIgnoreCase) ? "ON*" : "OFF*")
				: (string.Equals(s.ChainMode, "on", StringComparison.OrdinalIgnoreCase) ? "ON" : (string.Equals(s.ChainMode, "off", StringComparison.OrdinalIgnoreCase) ? "OFF" : "AUTO"));
			if (CyberPrimitives.CircleIconOrb(ui, "btn_chain", chainShort, orbSz, activeLime: !hasHoldOverride && string.Equals(s.ChainMode, "on", StringComparison.OrdinalIgnoreCase), accentOverride: chainBorder, glyphSize: mobile ? 10.5f : 12.2f))
				cb.EmitHudAction("cycle_chain");

			// Circle 3: Duel Log Drawer (SVG ScrollText)
			if (CyberPrimitives.CircleIconOrb(ui, "btn_log", CyberIcon.ScrollText, orbSz, activeLime: s.LogOpen, iconSize: mobile ? 18f : 21f))
			{
				s.LogOpen = !s.LogOpen;
				if (s.LogOpen) s.PileModalOpen = false;
			}
		}
	}

	private static float ComputeTopCenterBarY(EgoUi ui, DuelHudState s, float barW)
	{
		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		// Check whether top-left toolbar + top-right opponent plate leave enough clear corridor for a top-row center bar!
		float leftOccupied = sa.Left + (mobile ? 180f : (s.IsSolitaireHandTest ? 480f : 260f));
		float rightOccupied = sa.Right + (mobile ? 264f : (vpW < 1380f ? 326f : 388f));
		float freeSpan = vpW - leftOccupied - rightOccupied - 24f;
		if (freeSpan >= barW)
			return sa.Top + (mobile ? 8f : 12f);
		// Drop cleanly below corner chrome so zero overlap occurs on 900x412 and 1280x720!
		return sa.Top + (mobile ? 68f : 84f);
	}

	private static void RenderChainStackOverlay(EgoUi ui, DuelHudState s)
	{
		bool hasActive = s.ActiveChains.Count > 0;
		bool hasSolveFlash = s.ChainSolveTimer > 0f && s.SolvingChainIndex > 0;
		if (!hasActive && !hasSolveFlash) return;

		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		float maxW = MathF.Max(280f, vpW - sa.Left - sa.Right - (mobile ? 24f : 80f));
		float w = MathF.Min(mobile ? 560f : 720f, maxW);
		float topY = ComputeTopCenterBarY(ui, s, w);
		// If dropped below top chrome on narrow viewports while Left Inspector is open, stay clear of the Inspector!
		float availLeft = sa.Left + (mobile ? 8f : 24f);
		float availRight = vpW - sa.Right - (mobile ? 8f : 24f);
		if (topY >= sa.Top + 46f && s.InspectorSlide01 > 0.05f)
			availLeft = MathF.Max(availLeft, sa.Left + (mobile ? 302f : 360f));
		float availSpan = MathF.Max(220f, availRight - availLeft);
		w = MathF.Min(w, availSpan);
		float barLeft = availLeft + (availSpan - w) * 0.5f;

		EgoColor barBg = CyberTokens.IsLight ? CyberTokens.BgModalTop.WithAlpha(0.95f) : EgoColor.FromRgba(10, 16, 30, 244);
		EgoColor borderCol = s.ChainSolveNegated ? CyberTokens.Danger : (hasSolveFlash ? ColorLime : BorderGold);
		EgoColor hdrCol = borderCol.EnsureReadableOn(barBg, 4.5f);

		using (ui.Row("chain_stack")
			.Position(EgoPosition.Fixed).Inset(topY, barLeft).Width(w).Pad(5f, 12f).Gap(8f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(44)
			.Bg(barBg).Border(1.8f, borderCol).Radius(9f).Overflow(EgoOverflow.Hidden))
		{
			string hdrTxt = s.ChainSolveNegated
				? "✖ 连锁无效:"
				: (hasSolveFlash ? $"▶ 逆序结算 C{s.SolvingChainIndex}:" : $"连锁栈 ({s.ActiveChains.Count}):");
			ui.Label("ch_hdr", hdrTxt).Bold().FontSize(mobile ? 11.5f : 13f).Color(hdrCol).NoWrap();

			if (hasActive)
			{
				for (int i = 0; i < s.ActiveChains.Count; i++)
				{
					var ch = s.ActiveChains[i];
					bool isSelf = string.Equals(ch.Side, "self", StringComparison.OrdinalIgnoreCase);
					bool isSolvingThis = hasSolveFlash && ch.ChainIndex == s.SolvingChainIndex;
					EgoColor chipBg = isSolvingThis
						? (CyberTokens.IsLight ? CyberTokens.LimeSelectedTint : EgoColor.FromRgba(78, 60, 16, 240))
						: (CyberTokens.IsLight
							? (isSelf ? EgoColor.FromRgba(214, 236, 248, 255) : EgoColor.FromRgba(252, 224, 228, 255))
							: (isSelf ? EgoColor.FromRgba(18, 48, 72, 230) : EgoColor.FromRgba(68, 22, 28, 230)));
					EgoColor chipBorder = isSolvingThis ? ColorLime : (isSelf ? ColorSelf : ColorOpp);
					EgoColor txtCol = chipBorder.EnsureReadableOn(chipBg, 4.5f);
					using (ui.Key(ch.ChainIndex))
					using (ui.Row("ch_pill").Pad(3f, 7f).Gap(5f).Align(EgoAlign.Center)
						.Bg(chipBg).Border(isSolvingThis ? 1.8f : 1.1f, chipBorder).Radius(6f))
					{
						if (ch.TextureId != 0)
							ui.Image("ch_img", ch.TextureId).Size(20f, 20f);
						string sideTag = isSelf ? "我" : "敌";
						ui.Label("c", $"[C{ch.ChainIndex}·{sideTag}] {ch.CardName}").Bold().FontSize(mobile ? 11f : 12.2f).Color(txtCol).NoWrap();
					}
				}
			}
			else if (hasSolveFlash && !string.IsNullOrWhiteSpace(s.ChainSolveCardName))
			{
				EgoColor solCol = (s.ChainSolveNegated ? CyberTokens.Danger : ColorLime).EnsureReadableOn(barBg, 4.5f);
				ui.Label("ch_sol_only", $"[C{s.SolvingChainIndex}] {s.ChainSolveCardName}")
					.Bold().FontSize(13.5f).Color(solCol).NoWrap();
			}
		}
	}

	private static void RenderStepBanner(EgoUi ui, DuelHudState s)
	{
		if (s.BannerTimer <= 0f || string.IsNullOrWhiteSpace(s.BannerText) || s.BoardPromptVisible)
			return;

		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		float total = MathF.Max(0.25f, s.BannerTotalDuration);
		float elapsed = Math.Clamp(total - s.BannerTimer, 0f, total);
		float inFrac = Math.Clamp(elapsed / MathF.Max(0.08f, total * 0.16f), 0f, 1f);
		float outFrac = Math.Clamp(s.BannerTimer / MathF.Max(0.10f, total * 0.22f), 0f, 1f);
		float inEase = 1f - (1f - inFrac) * (1f - inFrac);
		float outEase = 1f - (1f - outFrac) * (1f - outFrac);
		float slideOffsetX = ui.Input.ReducedMotion ? 0f : ((1f - inEase) * -120f + (1f - outEase) * 120f);
		float alpha = MathF.Min(inEase, outEase);

		float bw = MathF.Min(520f, MathF.Max(280f, vpW - sa.Left - sa.Right - 36f));
		float leftX = sa.Left + (vpW - sa.Left - sa.Right - bw) * 0.5f + slideOffsetX;
		float baseY = ComputeTopCenterBarY(ui, s, bw);
		float topY = s.ActiveChains.Count > 0 ? (baseY + 46f) : baseY;
		EgoColor banBg = CyberTokens.IsLight
			? CyberTokens.BgModalTop.WithAlpha(0.95f * alpha)
			: EgoColor.FromFloats(0.06f, 0.10f, 0.17f, 0.90f * alpha);
		EgoColor banBorder = BorderGold.WithAlpha(alpha);
		EgoColor banTxt = (CyberTokens.IsLight ? BorderGold : EgoColor.FromHex("#F5DA85")).EnsureReadableOn(banBg, 4.5f).WithAlpha(alpha);

		using (ui.Row("step_banner")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(bw).Pad(7f, 16f)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(40)
			.Bg(banBg).Border(1.4f, banBorder)
			.Radius(8f).Chamfer(10f, 0f, 10f, 0f))
		{
			ui.Label("banner_txt", s.BannerText).Bold().FontSize(14f).Color(banTxt);
		}
	}

	private static void RenderBoardPromptBar(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		if (!s.BoardPromptVisible) return;

		float vpW = ui.Input.ViewportSize.X;
		EgoEdges sa = ui.Input.SafeArea;
		float maxW = MathF.Max(320f, vpW - sa.Left - sa.Right - 32f);
		float barW = MathF.Min(760f, maxW);
		float topY = ComputeTopCenterBarY(ui, s, barW);

		// Master Duel Sleek Theme-Adaptive Chamfered Instruction Banner (zero white-on-ivory!)
		using (ui.Row("board_prompt")
			.Position(EgoPosition.Fixed).Inset(topY, sa.Left + (vpW - sa.Left - sa.Right - barW) * 0.5f).Width(barW).Pad(8f, 18f).Gap(10f)
			.Align(EgoAlign.Center).ZIndex(45)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 10f, 10f, 10f)
			.Shadow(0f, 8f, 24f, EgoColor.FromRgba(0, 0, 0, 195)).CapturePointer())
		{
			ui.Label("bp_txt", s.BoardPromptText).Bold().FontSize(14.5f).Color(CyberTokens.TextPrimary).Grow(1f);
			if (s.BoardPromptCanSwitchList && CyberPrimitives.OvalPillButton(ui, "bp_list", "列表视图", 92f, 34f, fontSize: 13f))
				cb.EmitHudAction("switch_select_to_modal");
			if (s.BoardPromptShowConfirm)
			{
				if (CyberPrimitives.ChamferSlashButton(ui, "bp_ok", s.BoardPromptConfirmLabel, 128f, 36f, primary: s.BoardPromptConfirmEnabled, fontSize: 13.5f, enabled: s.BoardPromptConfirmEnabled))
					cb.EmitHudAction("board_confirm");
			}
			if (s.BoardPromptCancelIdx != -999 && CyberPrimitives.OvalPillButton(ui, "bp_cancel", "取消", 74f, 34f, borderOverride: CyberTokens.CyanBright, fontSize: 13f))
				cb.SubmitSingle(s.BoardPromptId, s.BoardPromptCancelIdx);
		}
	}

	private static void RenderContextMenu(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		// Master Duel Iconic Floating Circular Glowing Action Orbs above the selected card (crisp 1-line measured labels + dismiss scrim!)
		int count = s.ContextActions.Count;
		if (count <= 0) return;

		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		using (var scrim = ui.Div("ctx_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(79)
			.Bg(EgoColor.FromRgba(0, 0, 0, 28)).CapturePointer().Interactive())
		{
			if (scrim.Clicked())
				s.ContextVisible = false;
		}

		const float orbSz = 60f;
		const float gap = 10f;
		float colW = 92f;
		for (int i = 0; i < count; i++)
			colW = MathF.Max(colW, MathF.Ceiling(ui.MeasureText(s.ContextActions[i].Verb, 12.2f, bold: true).X + 20f));
		colW = MathF.Min(138f, colW);
		float lblH = MathF.Max(24f, MathF.Ceiling(ui.MeasureText("发动", 12.2f, bold: true).Y + 8f));
		float rowW = MathF.Max(130f, count * colW + Math.Max(0, count - 1) * gap + 20f);
		float rowH = orbSz + lblH + 22f;
		float x = Math.Clamp(s.ContextAnchor.X - rowW * 0.5f, 12f + sa.Left, MathF.Max(12f + sa.Left, vpW - rowW - 12f - sa.Right));
		float y = Math.Clamp(s.ContextAnchor.Y - rowH - 18f, 54f + sa.Top, MathF.Max(54f + sa.Top, vpH - rowH - 20f - sa.Bottom));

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

					using (ui.Row("ctx_lbl_bg").Width(colW).Height(lblH).Pad(0f, 6f)
						.Justify(EgoJustify.Center).Align(EgoAlign.Center)
						.Bg(EgoColor.FromRgba(5, 8, 16, 224))
						.Border(1.1f, EgoColor.FromRgba(ringCol.R, ringCol.G, ringCol.B, hov ? (byte)230 : (byte)155))
						.Radius(lblH * 0.5f))
					{
						ui.Label("ctx_l", act.Verb).Bold().FontSize(12.2f).Color(hov ? ringCol : EgoColor.White).NoWrap();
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
		EgoEdges sa = ui.Input.SafeArea;
		float mw = MathF.Min(780f, MathF.Max(340f, vpW - 28f - sa.Left - sa.Right));
		float mh = MathF.Min(276f, MathF.Max(220f, vpH - 24f - sa.Top - sa.Bottom));

		using (ui.Div("phase_scrim")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH).ZIndex(89)
			.Bg(CyberTokens.BackdropDim.WithAlpha(0.55f)).CapturePointer())
		{ }

		using (ui.Column("phase_modal")
			.Position(EgoPosition.Fixed).Inset(sa.Top + (vpH - sa.Top - sa.Bottom - mh) * 0.50f, sa.Left + (vpW - sa.Left - sa.Right - mw) * 0.5f).Size(mw, mh).Pad(0f).Gap(0f).ZIndex(90)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
			.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)).CapturePointer())
		{
			using (ui.Row("pm_hdr_row").Width(mw).Height(46f).Pad(0f, 20f).Shrink(0f)
				.Justify(EgoJustify.SpaceBetween).Align(EgoAlign.Center)
				.Bg(CyberTokens.BgHeaderBar))
			{
				ui.Label("pm_hdr", $"TURN {s.TurnCount} · 阶段切换").Bold().FontSize(17.5f).Color(CyberTokens.TextPrimary);
				ui.Label("pm_sub", "点击高亮「可切」阶段圆环立即进入").FontSize(12.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f));
			}
			CyberPrimitives.CyanGlowDivider(ui, "pm_div", mw);

			using (ui.Column("pm_body").Grow(1f).Pad(12f, 16f).Gap(14f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
			{
				float circleSz = mw < 640f ? 70f : 88f;
				float connW = mw < 640f ? 12f : 24f;

				using (ui.Row("pm_wheel").Shrink(0f).Gap(0f).Justify(EgoJustify.Center).Align(EgoAlign.Center))
				{
					for (int i = 0; i < WheelPhaseDefs.Length; i++)
					{
						var (phaseKey, phaseIcon, enLbl, cnLbl) = WheelPhaseDefs[i];
						bool isCurrent = MatchesPhaseChip(s.Phase, phaseKey);
						bool canSwitch = s.PhaseTransitions.TryGetValue(phaseKey, out int actIdx);

						if (i > 0)
						{
							EgoColor railCol = (isCurrent || canSwitch)
								? CyberTokens.LimeBright.WithAlpha(0.65f)
								: CyberTokens.SilverBorderDim.WithAlpha(0.50f);
							using (ui.Div($"pm_conn_{i}").Size(connW, 2.5f).Shrink(0f).Bg(railCol)) { }
						}

						EgoColor bgTop = isCurrent
							? EgoColor.FromRgba(30, 108, 174, 248)
							: (canSwitch
								? (CyberTokens.IsLight ? CyberTokens.LimeSelectedTint : EgoColor.FromRgba(44, 70, 14, 244))
								: (CyberTokens.IsLight ? CyberTokens.BgSubmenuRow : EgoColor.FromRgba(10, 15, 25, 200)));
						EgoColor bgBot = isCurrent
							? EgoColor.FromRgba(10, 38, 76, 250)
							: (canSwitch
								? (CyberTokens.IsLight ? CyberTokens.BgModalTop : EgoColor.FromRgba(16, 28, 6, 248))
								: (CyberTokens.IsLight ? CyberTokens.BgTabInactive : EgoColor.FromRgba(6, 10, 18, 210)));
						EgoColor rimCol = isCurrent
							? CyberTokens.Gold
							: (canSwitch ? CyberTokens.LimeBright : CyberTokens.SilverBorderDim);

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
								st.BorderColor = CyberTokens.IsLight ? CyberTokens.AccentBright : EgoColor.White;
								st.Shadow = new EgoShadow(0f, 0f, 20f, 0f, CyberTokens.LimeGlow);
							}
							else if (isCurrent || canSwitch)
							{
								ref EgoNodeStyle st = ref ui.Arena.Get(node.NodeIndex).Style;
								st.Shadow = new EgoShadow(0f, 0f, 14f, 0f, isCurrent ? EgoColor.FromRgba(244, 204, 96, 120) : EgoColor.FromRgba(184, 238, 24, 110));
							}

							EgoColor txtCol = isCurrent
								? EgoColor.White
								: (canSwitch
									? (hov && !CyberTokens.IsLight ? EgoColor.White : CyberTokens.LimeBright.EnsureReadableOn(bgTop, 4.5f))
									: CyberTokens.TextDim);

							CyberIcons.Render(ui, "pm_ico", phaseIcon, 14f, isCurrent ? EgoColor.FromHex("#FFE082") : txtCol);
							ui.Label("pm_en", enLbl).Bold().FontSize(14f).Color(txtCol).NoWrap();
							string subLbl = isCurrent ? "当前" : (canSwitch ? $"▶{cnLbl}" : cnLbl);
							ui.Label("pm_cn", subLbl).Bold().FontSize(10.2f).Color(isCurrent ? EgoColor.FromHex("#FFE082") : (canSwitch ? CyberTokens.TextPrimary.EnsureReadableOn(bgTop, 4.5f) : CyberTokens.TextDim)).NoWrap();

							if (node.Clicked() && canSwitch)
							{
								s.PhaseModalOpen = false;
								cb.SubmitSingle(s.PhasePromptId, actIdx);
							}
						}
					}
				}

				if (CyberPrimitives.ChamferSlashButton(ui, "pm_cancel", "取消", 210f, 38f, primary: false, fontSize: 14f, keyHint: "ESC"))
					s.PhaseModalOpen = false;
			}
		}
	}

	/// <summary>
	/// Android 专属「所有文件访问权限」显式申请弹窗（统一赛博电竞弹窗组件风格，横屏短视口自动滚动不裁切）。
	/// </summary>
	private static void RenderAndroidPermissionModal(EgoUi ui, DuelHudState s, in Callbacks cb)
	{
		float vpW = ui.Input.ViewportSize.X;
		float vpH = ui.Input.ViewportSize.Y;
		EgoEdges sa = ui.Input.SafeArea;
		float usableW = MathF.Max(320f, vpW - 32f - sa.Left - sa.Right);
		float maxH = MathF.Max(240f, vpH - 24f - sa.Top - sa.Bottom);
		float mw = MathF.Min(760f, usableW);
		float textW = mw - 84f;

		using (ui.Column("android_perm_backdrop")
			.Position(EgoPosition.Fixed).Inset(0f, 0f).Size(vpW, vpH)
			.Justify(EgoJustify.Center).Align(EgoAlign.Center).ZIndex(96)
			.Bg(CyberTokens.BackdropDim).CapturePointer())
		{
			using (ui.Column("android_perm_card")
				.Width(mw).MaxHeight(maxH).Pad(0f).Gap(0f)
				.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
				.Border(1.6f, CyberTokens.SilverBorder).Chamfer(12f, 12f, 12f, 12f)
				.Shadow(0f, 16f, 38f, EgoColor.FromRgba(0, 0, 0, 225)))
			{
				using (ui.Row("ap_hdr").Width(mw).Pad(10f, 20f).Gap(10f).Shrink(0f).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgHeaderBar))
				{
					ui.Label("ap_title", "✦ 申请文件访问权限").Bold().FontSize(18f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f)).Grow(1f);
					using (ui.Row("ap_badge").Pad(4f, 10f).Align(EgoAlign.Center)
						.Bg(CyberTokens.BgBlackBtn).Border(1.2f, CyberTokens.CyanRule).Radius(12f))
					{
						ui.Label("ap_badge_txt", "Android 所有文件访问").Bold().FontSize(11.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgBlackBtn, 4.5f)).NoWrap();
					}
				}
				CyberPrimitives.CyanGlowDivider(ui, "ap_div", mw);

				using (ui.Scroll("ap_content").Grow(1f).Pad(14f, 20f).Gap(12f))
				{
					using (ui.Column("ap_body").Pad(12f, 14f).Gap(8f)
						.Bg(CyberTokens.BgSettingCard).Border(1.2f, CyberTokens.SilverBorderDim).Radius(4f))
					{
						ui.Label("ap_l1", "检测到系统尚未向 EgoPro 授予「所有文件访问权限」，当前无法读取手机中的 YGOMobile / YGOPro / MDPro3 资源：")
							.Bold().Width(textW).FontSize(14.5f).Color(CyberTokens.TextPrimary);
						ui.Label("ap_l2", "• /storage/emulated/0/YGOMobile（cards.cdb 卡库 · pics.zip 高清卡图 · 卡组 · 音效）")
							.Width(textW).FontSize(13.5f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgSettingCard, 4.5f));
						ui.Label("ap_l3", "点击下方【立即授予文件权限】将打开 Android「所有文件访问」开关页；开启 EgoPro 开关后按返回键，游戏会自动加载全部卡库与卡图。")
							.Width(textW).FontSize(13.2f).Color(CyberTokens.TextPrimary);
						ui.Label("ap_l4", "手动路径：设置 → 应用 → EgoPro → 权限 → 所有文件访问（部分机型在「特殊应用权限」中）")
							.Bold().Width(textW).FontSize(12.8f).Color(CyberTokens.Gold.EnsureReadableOn(CyberTokens.BgSettingCard, 4.5f));

						if (!string.IsNullOrWhiteSpace(s.AndroidPermissionStatusNote))
						{
							ui.Label("ap_note", s.AndroidPermissionStatusNote)
								.Bold().Width(textW).FontSize(13.2f).Color(CyberTokens.Gold.EnsureReadableOn(CyberTokens.BgSettingCard, 4.5f));
						}
					}

					using (ui.Row("ap_btns").Wrap().Gap(10f).Justify(EgoJustify.End).Align(EgoAlign.Center))
					{
						if (CyberPrimitives.OvalPillButton(ui, "ap_later", "暂不授权（先用内置）", 174f, 38f, fontSize: 13.5f))
						{
							s.AndroidPermissionModalOpen = false;
							cb.EmitHudAction("dismiss_android_permission_modal");
						}
						if (CyberPrimitives.OvalPillButton(ui, "ap_recheck", "我已开启，立即扫描", 168f, 38f, borderOverride: CyberTokens.CyanBright, fontSize: 13.5f))
						{
							cb.EmitHudAction("recheck_android_storage_permission");
						}
						if (CyberPrimitives.ChamferSlashButton(ui, "ap_grant", "✦ 立即授予文件权限", 204f, 40f, primary: true, fontSize: 14.5f))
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
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		float t = Math.Clamp(s.InspectorSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float drawerW = mobile ? 286f : 342f;
		float leftX = -(drawerW + 14f) + ((mobile ? 8f : 10f) - -(drawerW + 14f)) * ease;
		float topY = (mobile ? 48f : 62f) + sa.Top;
		float bottomReserve = (mobile ? (s.IsTagDuel ? 116f : 72f) : (s.IsTagDuel ? 156f : 98f)) + sa.Bottom;
		float drawerH = MathF.Max(220f, vpH - topY - bottomReserve);

		using (ui.Column("inspector_drawer")
			.Position(EgoPosition.Fixed).Inset(topY, leftX + sa.Left).Width(drawerW).Height(drawerH).Pad(0f).Gap(0f).ZIndex(zIndexOverride)
			.Bg(CyberTokens.BgSteelTop).Grad(ui, CyberTokens.BgSteelBot, 90f)
			.Border(1.5f, CyberTokens.SilverBorder).Chamfer(6f, 6f, 6f, 6f)
			.Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			if (s.InspectorOverviewMode)
			{
				using (ui.Row("insp_ov_hdr").Width(drawerW).Height(38f).Pad(4f, 10f).Gap(6f).Shrink(0f).Align(EgoAlign.Center)
					.Bg(CyberTokens.BgHeaderBar).Border(1f, CyberTokens.CyanRule))
				{
					ui.Label("insp_ov_t", "✦ 6区公开监控墙").Bold().FontSize(14.5f).Color(CyberTokens.LimeBright.EnsureReadableOn(CyberTokens.BgHeaderBar, 4.5f)).Grow(1f);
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
		EgoColor navBg = CyberTokens.IsLight ? CyberTokens.BgHeaderBar : EgoColor.FromRgba(10, 16, 28, 232);
		using (ui.Row("insp_nav_bar").Width(width).Height(30f).Pad(2f, 6f).Gap(5f).Shrink(0f).Align(EgoAlign.Center)
			.Bg(navBg).Border(1f, CyberTokens.SilverBorderDim).Radius(4f))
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
			ui.Label("insp_hcnt", histLbl).FontSize(11f).Color(CyberTokens.TextMuted.EnsureReadableOn(navBg, 4.5f)).NoWrap();
			if (CyberPrimitives.CompactIconButton(ui, "insp_hnext", CyberIcon.ChevronRight, 24f, 22f,
				borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 14f, enabled: canNext))
			{
				s.InspectorOverviewMode = false;
				cb.EmitHudAction("inspect_history_next");
			}
			ui.Div("insp_nav_sp").Grow(1f).Dispose();
			if (CyberPrimitives.OvalPillButton(ui, "insp_6z", s.InspectorOverviewMode ? "回卡详" : "6区总览 [O]", 86f, 24f, activeLime: s.InspectorOverviewMode, borderOverride: CyberTokens.Gold, fontSize: 10.8f))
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
		EgoColor secBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(14, 21, 35, 228);
		EgoColor titleCol = accent.EnsureReadableOn(secBg, 4.5f);
		using (ui.Column(id).Shrink(0f).Pad(6f, 7f).Gap(5f)
			.Bg(secBg).Border(1.1f, EgoColor.FromFloats(accent.Rf, accent.Gf, accent.Bf, 0.65f)).Radius(6f))
		{
			using (ui.Row(id + "_h").Align(EgoAlign.Center).Gap(6f))
			{
				if (icon != CyberIcon.None)
					CyberIcons.Render(ui, id + "_ic", icon, 14f, titleCol);
				ui.Label(id + "_t", title).Bold().FontSize(12f).Color(titleCol).Grow(1f);
				if (!string.IsNullOrEmpty(pileKey) && items.Count > 0 && ui.Button(id + "_open", "展开").FontSize(10.8f).Pad(3f)
					.Bg(BtnSurface).Border(1f, BtnBorder).Color(CyberTokens.TextPrimary).Clicked())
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
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		bool hasActionablePiles = s.SelfExtraActionable || s.SelfGraveActionable || s.SelfBanishedActionable;
		int colCount = s.PileThreeCol ? (vpW < 1000f ? 2 : 3) : 1;
		float drawerW = colCount == 3 ? 448f : (colCount == 2 ? 312f : 216f);
		float topY = (mobile ? 72f : (s.IsTagDuel ? 148f : 96f)) + sa.Top;
		float bottomReserve = (mobile ? (hasActionablePiles ? 98f : 62f) : (hasActionablePiles ? 116f : 78f)) + sa.Bottom;
		float drawerH = MathF.Max(200f, vpH - topY - bottomReserve);
		float targetX = MathF.Max(16f + sa.Left, vpW - drawerW - (mobile ? 8f : 10f) - sa.Right);
		float t = Math.Clamp(s.PileSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;

		using (ui.Column("pile_drawer")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Size(drawerW, drawerH).Pad(10f).Gap(7f).ZIndex(65)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 0f, 0f, 10f)
			.Shadow(0f, 10f, 26f, EgoColor.FromRgba(0, 0, 0, 210)).CapturePointer())
		{
			using (ui.Row("pm_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("pm_title", s.PileTitle).Bold().FontSize(15f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f)).Grow(1f);
				if (CyberPrimitives.CompactIconButton(ui, "pm_layout", s.PileThreeCol ? CyberIcon.List : CyberIcon.LayoutGrid, 28f, 26f, borderColor: CyberTokens.SilverBorder, iconColor: CyberTokens.TextPrimary, iconSize: 15f))
					s.PileThreeCol = !s.PileThreeCol;
				if (CyberPrimitives.CompactIconButton(ui, "pm_close_x", CyberIcon.X, 28f, 26f, borderColor: CyberTokens.Lime, iconColor: CyberTokens.LimeBright, iconSize: 15f))
					s.PileModalOpen = false;
			}

			if (colCount >= 2 && !string.IsNullOrWhiteSpace(s.PileSubtitle))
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
					var cols = EgoGridTemplate.RepeatFr(colCount);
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
							EgoColor filterBg = s.PileActionableOnly ? PrimaryBtnBg : (CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromHex("#4A3912"));
							EgoColor filterFg = (s.PileActionableOnly ? ColorLime : BorderGold).EnsureReadableOn(filterBg, 4.5f);
							if (ui.Button("pm_only_act", s.PileActionableOnly ? $"✦ 仅看可操作 ({actionableTotal}) · 显示全部" : $"✦ 可操作置顶 ({actionableTotal}) · 仅看可操作")
								.Bold().FontSize(11.8f).Pad(4f)
								.Bg(filterBg)
								.Border(1.4f, s.PileActionableOnly ? PrimaryBtnBorder : BorderGold)
								.Color(filterFg).Clicked())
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
								if (item.TextureId != 0)
								{
									bool isSq = item.TextureAspect >= 0.85f;
									float cw = colCount >= 2 ? (isSq ? 92f : 82f) : (isSq ? 128f : 108f);
									float ch = colCount >= 2 ? (isSq ? 92f : 118f) : (isSq ? 128f : 154f);
									using (ui.Div("pile_art_bg").Size(cw + 4f, ch + 4f).Pad(2f)
										.Bg(EgoColor.FromRgba(6, 10, 18, 232)).Border(1.1f, cardBorder).Radius(4f))
									{
										ui.Image("art", item.TextureId).Size(cw, ch);
									}
								}

								// Clean borderless nameplate integrated directly into card frame
								float lblW = colCount >= 2 ? 118f : 170f;
								using (ui.Column("pile_name_band").Width(lblW).Pad(3f, 3f).Gap(2f).Align(EgoAlign.Center)
									.Bg(EgoColor.FromRgba(6, 10, 18, 172)).Radius(4f))
								{
									ui.Label("card_name", item.Name).Bold().Width(lblW - 4f).FontSize(colCount >= 2 ? 11.2f : 13.5f).Color(EgoColor.White);
									if (!string.IsNullOrEmpty(item.Meta))
										ui.Label("meta", item.Meta).Bold().Width(lblW - 4f).FontSize(10.8f).Color(EgoColor.FromHex("#FFE89C"));
								}

								bool hoveredAnywhere = cardTile.ContainsPointer();
								bool clickedAnywhere = cardTile.Clicked();
								if ((hoveredAnywhere && vpW >= 960f) || clickedAnywhere)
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
											EgoColor actBg = isAct ? EgoColor.FromHex("#8A5B0E") : EgoColor.FromHex("#1A5A46");
											EgoColor actBd = isAct ? EgoColor.FromHex("#F5D36C") : EgoColor.FromHex("#7CE8C8");
											if (ui.Button("pile_act", act.Verb).Bold().Bg(actBg).Border(1.5f, actBd).Color(EgoColor.White).Pad(4f).Clicked())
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
		EgoColor bg = active
			? EgoColor.FromHex("#1D6F9E")
			: (actionable ? EgoColor.FromHex("#6B4E10") : BtnSurface);
		EgoColor fg = active || actionable
			? EgoColor.White
			: CyberTokens.TextPrimary.EnsureReadableOn(bg, 4.5f);
		var btn = ui.Button(zoneKey, txt).Pad(4f)
			.Bg(bg)
			.Border(actionable ? 1.8f : 1.3f, actionable ? EgoColor.FromHex("#F5D36C") : (active ? ColorSelf : BtnBorder))
			.Color(fg);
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
		EgoEdges sa = ui.Input.SafeArea;
		bool mobile = IsMobileCompact(ui);
		bool hasActionablePiles = !s.DuelResultOpen && (s.SelfExtraActionable || s.SelfGraveActionable || s.SelfBanishedActionable);
		float t = Math.Clamp(s.LogSlide01, 0f, 1f);
		float ease = 1f - (1f - t) * (1f - t);
		float drawerW = mobile ? 290f : 334f;
		float topY = (mobile ? 72f : (s.IsTagDuel ? 148f : 96f)) + sa.Top;
		float bottomReserve = (mobile ? (hasActionablePiles ? 98f : 62f) : (hasActionablePiles ? 116f : 78f)) + sa.Bottom;
		float drawerH = MathF.Max(200f, vpH - topY - bottomReserve);
		float targetX = vpW - (drawerW + (mobile ? 8f : 10f)) - sa.Right;
		float leftX = (vpW + 18f) + (targetX - (vpW + 18f)) * ease;

		using (ui.Column("log_drawer")
			.Position(EgoPosition.Fixed).Inset(topY, leftX).Width(drawerW).Height(drawerH).Pad(8f).Gap(6f).ZIndex(zIndexOverride)
			.Bg(CyberTokens.BgModalTop).Grad(ui, CyberTokens.BgModalBot, 90f)
			.Border(1.4f, CyberTokens.SilverBorder).Chamfer(10f, 0f, 0f, 10f)
			.Shadow(0f, 12f, 28f, EgoColor.FromRgba(0, 0, 0, 215)).CapturePointer())
		{
			using (ui.Row("log_hdr").Gap(6f).Shrink(0f).Align(EgoAlign.Center))
			{
				ui.Label("log_title", $"战报与卡差 ({s.LogItems.Count})").Bold().FontSize(15f).Color(CyberTokens.CyanBright.EnsureReadableOn(CyberTokens.BgModalTop, 4.5f)).Grow(1f);
				if (CyberPrimitives.CircleCloseButton(ui, "log_x", 28f)) s.LogOpen = false;
			}
			CyberPrimitives.CyanGlowDivider(ui, "log_div", drawerW - 16f);

			// P2 YGOPro2 实时战况与卡差总览条（资源卡差 / 手牌 / 场面 / 血差 — 100% 深浅高对比！）
			int selfField = s.SelfMonsterCount + s.SelfSpellCount;
			int oppField = s.OppMonsterCount + s.OppSpellCount;
			int cardAdv = (s.SelfHandCount + selfField) - (s.OppHandCount + oppField);
			int lpDiff = s.SelfLpTarget - s.OppLpTarget;
			EgoColor advBoxBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(14, 22, 38, 236);
			EgoColor advCol = (cardAdv > 0 ? CyberTokens.Mint : (cardAdv < 0 ? CyberTokens.Danger : CyberTokens.TextPrimary)).EnsureReadableOn(advBoxBg, 4.5f);
			EgoColor lpCol = (lpDiff > 0 ? ColorSelf : (lpDiff < 0 ? ColorOpp : CyberTokens.TextPrimary)).EnsureReadableOn(advBoxBg, 4.5f);
			EgoColor handCol = ColorSelf.EnsureReadableOn(advBoxBg, 4.5f);
			EgoColor fldCol = BorderGold.EnsureReadableOn(advBoxBg, 4.5f);
			EgoColor grvCol = ColorMuted.EnsureReadableOn(advBoxBg, 4.5f);

			using (ui.Column("log_adv_box").Shrink(0f).Pad(6f, 8f).Gap(4f)
				.Bg(advBoxBg).Border(1.2f, BorderCyan).Radius(6f))
			{
				using (ui.Row("log_adv_r1").Gap(6f).Align(EgoAlign.Center))
				{
					ui.Label("adv_card", $"卡差 {(cardAdv > 0 ? "+" : "")}{cardAdv}").Bold().FontSize(12.8f).Color(advCol).Grow(1f);
					ui.Label("adv_lp", $"血差 {(lpDiff > 0 ? "+" : "")}{lpDiff}").Bold().FontSize(12.2f).Color(lpCol);
				}
				using (ui.Row("log_adv_r2").Gap(8f).Align(EgoAlign.Center))
				{
					ui.Label("adv_h", $"手牌 {s.SelfHandCount}:{s.OppHandCount}").FontSize(11.5f).Color(handCol).Grow(1f);
					ui.Label("adv_f", $"场上 {selfField}:{oppField}").FontSize(11.5f).Color(fldCol);
					ui.Label("adv_g", $"墓 {s.SelfGraveCount}:{s.OppGraveCount}").FontSize(11.5f).Color(grvCol);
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

			EgoColor hdrRowBg = CyberTokens.IsLight ? CyberTokens.BgHeaderBar : EgoColor.FromRgba(26, 36, 54, 235);
			EgoColor hdrRowFg = BorderGold.EnsureReadableOn(hdrRowBg, 4.5f);
			EgoColor itemRowBg = CyberTokens.IsLight ? CyberTokens.BgSettingCard : EgoColor.FromRgba(16, 22, 34, 230);
			EgoColor itemSubFg = (CyberTokens.IsLight ? CyberTokens.TextMuted : EgoColor.FromHex("#9CBCE2")).EnsureReadableOn(itemRowBg, 4.5f);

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
							using (ui.Row("lh").Shrink(0f).Pad(4f, 8f).Align(EgoAlign.Center)
								.Bg(hdrRowBg).Border(1f, BorderGold.WithAlpha(0.75f)).Radius(4f))
							{
								ui.Label("lht", item.CardTitle).Bold().Width(drawerW - 38f).FontSize(11.5f).Color(hdrRowFg);
							}
							continue;
						}

						bool isSelf = string.Equals(item.Side, "self", StringComparison.OrdinalIgnoreCase);
						EgoColor stripeCol = isSelf ? ColorSelf : ColorOpp;
						float indentPad = item.IsChainIndent ? 10f : 0f;
						bool hasCard = !string.IsNullOrWhiteSpace(item.CardTitle) && item.TextureId != 0;
						float textW = MathF.Max(120f, drawerW - 46f - indentPad - (hasCard ? 44f : 38f));

						// Auto-height row (no rigid 56px clamp!) so 1.58x font scale wraps cleanly with zero clipped lines!
						using (var rowScope = ui.Row("lr").Shrink(0f).Pad(5f, 7f).Gap(6f).Align(EgoAlign.Center).Interactive()
							.Bg(itemRowBg).Border(1f, CyberTokens.SilverBorderDim).Radius(5f))
						{
							if (indentPad > 0f)
								ui.Div("ind").Width(indentPad).Shrink(0f).Dispose();

							ui.Div("stripe").Width(3.5f).Height(hasCard ? 36f : 24f).Bg(stripeCol).Radius(2f).Shrink(0f).Dispose();

							if (hasCard)
							{
								bool isSq = item.TextureAspect >= 0.85f;
								ui.Image("lart", item.TextureId).Size(isSq ? 34f : 26f, isSq ? 34f : 38f).Shrink(0f);
							}
							else
							{
								bool isLp = item.Summary.Contains("LP", StringComparison.Ordinal);
								string badgeTxt = isLp ? "LP" : (isSelf ? "我" : "敌");
								EgoColor badgeBg = isLp
									? (item.Summary.Contains('+') ? EgoColor.FromHex("#1D5C48") : EgoColor.FromHex("#7A2830"))
									: (isSelf ? EgoColor.FromHex("#1A4F7A") : EgoColor.FromHex("#7A332A"));
								using (ui.Row("lbadge").Size(30f, 24f).Justify(EgoJustify.Center).Align(EgoAlign.Center).Bg(badgeBg).Radius(4f).Shrink(0f))
									ui.Label("lbt", badgeTxt).Bold().FontSize(10.8f).Color(EgoColor.White).NoWrap();
							}

							using (ui.Column("ltxt").Width(textW).Gap(2f).Grow(1f))
							{
								string sidePrefix = isSelf ? "我·" : "敌·";
								if (!string.IsNullOrWhiteSpace(item.CardTitle))
								{
									string titleLine = string.IsNullOrEmpty(item.ZoneTag)
										? $"{sidePrefix}{item.CardTitle}"
										: $"[{sidePrefix}{item.ZoneTag}] {item.CardTitle}";
									ui.Label("lt1", titleLine).Bold().Width(textW).FontSize(11.8f).Color(CyberTokens.TextPrimary);
									ui.Label("lt2", item.Summary).Width(textW).FontSize(11.2f).Color(itemSubFg);
								}
								else
								{
									string sideLbl = isSelf ? "我方" : "对手";
									ui.Label("lt1", $"{sideLbl} · {item.Summary}").Bold().Width(textW).FontSize(12f).Color(CyberTokens.TextPrimary);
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
